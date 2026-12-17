using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;

namespace VenteWebAtelier
{
    // Un point vérifié : Ok, Alerte (on peut continuer) ou Critique (l'installation est refusée).
    internal sealed class Controle
    {
        public string Titre;
        public Ton Ton;
        public string Detail;
        public string Lien;         // page à ouvrir pour régler le problème, ou null
        public string TexteLien;
        public bool NouvelleAdresse; // bouton « Prendre la nouvelle adresse » : services.ps1 -Action adresse (T-109)
    }

    // Vérification de ce PC : à l'ouverture de la fenêtre, à la demande et après une installation.
    internal static class Verification
    {
        // Programme de Microsoft qui fournit vcruntime140.dll et msvcp140.dll ; le dossier les porte déjà (scripts/dist.mjs).
        private const string VisualCpp = "https://aka.ms/vs/17/release/vc_redist.x64.exe";
        private const long PlaceMinimale = 5L * 1024 * 1024 * 1024;
        private static readonly string[] Fichiers =
        {
            @"node\node.exe", @"pgsql\bin\initdb.exe", @"pgsql\bin\postgres.exe", @"pgsql\bin\psql.exe", @"pgsql\bin\pg_dump.exe",
            @"pgsql\bin\pg_restore.exe", @"caddy\caddy.exe", "winsw.exe", @"api\dist\index.js", @"web\index.html",
            @"scripts\installer.ps1", @"scripts\services.ps1", @"scripts\adresse.ps1", @"scripts\sauvegarder.ps1", @"scripts\restaurer.ps1"
        };

        [DllImport("kernel32.dll")]
        private static extern uint SetErrorMode(uint mode);

        public static List<Controle> Faire()
        {
            List<Controle> liste = new List<Controle>();
            bool installe = Serveur.Etat(Serveur.Api).HasValue;
            Dictionary<string, string> parametres = Serveur.Parametres();
            liste.Add(Windows());
            liste.Add(Emplacement());
            Controle programmes = Programmes();
            liste.Add(programmes);
            if (programmes.Ton == Ton.Ok) liste.Add(Demarrages());
            liste.Add(Parametres(parametres));
            liste.Add(Place());
            liste.Add(Ports(Serveur.Valeur(parametres, "APP_DOMAIN").Length > 0, Serveur.Valeur(parametres, "LAN_IP")));
            if (installe) liste.Add(Adresse(Serveur.Valeur(parametres, "LAN_IP"), Serveur.Valeur(parametres, "APP_DOMAIN").Length > 0));
            string disque = Serveur.Valeur(parametres, "BACKUP_DISK");
            if (disque.Length > 0) liste.Add(Disque(disque));
            if (installe) liste.Add(Services());
            if (installe) liste.Add(Sauvegarde());
            return liste;
        }

        public static Ton Pire(List<Controle> liste)
        {
            Ton pire = Ton.Ok;
            foreach (Controle c in liste) if (c.Ton > pire) pire = c.Ton;
            return pire;
        }

        private static Controle Resultat(string titre, Ton ton, string detail)
        {
            Controle c = new Controle();
            c.Titre = titre;
            c.Ton = ton;
            c.Detail = detail;
            return c;
        }

        private static Controle Windows()
        {
            bool convient = Environment.Is64BitOperatingSystem && Environment.OSVersion.Version.Major >= 10;
            return convient ? Resultat("Windows", Ton.Ok, "Windows 10 ou 11, 64 bits.")
                : Resultat("Windows", Ton.Critique, "L'application demande Windows 10 ou 11 en 64 bits. Choisissez un autre PC comme serveur.");
        }

        private static Controle Emplacement()
        {
            string racine = Path.GetPathRoot(Serveur.Dossier);
            bool fixe;
            try { fixe = new DriveInfo(racine).DriveType == DriveType.Fixed; }
            catch (ArgumentException) { fixe = false; }     // dossier réseau
            if (!fixe)
            {
                return Resultat("Emplacement du dossier", Ton.Critique, "L'application tourne depuis ce dossier : il doit rester sur ce PC. " +
                    "Copiez le dossier entier sur le disque, par exemple dans C:\\VenteWeb, puis ouvrez « Gestion du magasin » depuis la copie.");
            }
            string profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (Serveur.Dossier.StartsWith(profil + "\\", StringComparison.OrdinalIgnoreCase))
            {
                return Resultat("Emplacement du dossier", Ton.Alerte, "Ce dossier est dans les documents d'un utilisateur : il risque d'être " +
                    "déplacé ou supprimé par erreur. Avant d'installer, copiez-le plutôt dans C:\\VenteWeb.");
            }
            return Resultat("Emplacement du dossier", Ton.Ok, Serveur.Dossier);
        }

        private static Controle Programmes()
        {
            List<string> manquants = new List<string>();
            foreach (string fichier in Fichiers) if (!File.Exists(Path.Combine(Serveur.App, fichier))) manquants.Add("app\\" + fichier);
            if (manquants.Count == 0) return Resultat("Programmes fournis", Ton.Ok, "Tous présents : rien à télécharger.");
            return Resultat("Programmes fournis", Ton.Critique, "Il manque " + string.Join(", ", manquants.ToArray()) + ". La copie du dossier est " +
                "incomplète, ou un antivirus a retiré un fichier. Recopiez le dossier entier reçu du vendeur (dézippé).");
        }

        // Chaque programme est lancé pour de vrai : seule preuve que ses bibliothèques sont là.
        private static Controle Demarrages()
        {
            // Pas de boîte « DLL introuvable » de Windows : le résultat est montré dans la fenêtre. Les programmes lancés en héritent.
            SetErrorMode(0x8001);
            string sortie;
            List<string> refus = new List<string>();
            bool bibliotheque = false;
            string[][] essais =
            {
                new[] { "Node.js", @"node\node.exe", "--version", "" },
                new[] { "PostgreSQL", @"pgsql\bin\postgres.exe", "--version", "" },
                new[] { "Caddy", @"caddy\caddy.exe", "version", "" },
                new[] { "mots de passe (argon2)", @"node\node.exe", "-e \"require('@node-rs/argon2')\"", "api" }
            };
            foreach (string[] essai in essais)
            {
                int code = Essayer(Path.Combine(Serveur.App, essai[1]), essai[2], Path.Combine(Serveur.App, essai[3]), out sortie);
                if (code == 0) continue;
                refus.Add(essai[0]);
                // 0xC0000135 : une DLL manque au programme ; ERR_DLOPEN_FAILED : elle manque à un module de Node.
                if (code == unchecked((int)0xC0000135) || sortie.Contains("ERR_DLOPEN_FAILED")) bibliotheque = true;
            }
            if (refus.Count == 0) return Resultat("Démarrage des programmes", Ton.Ok, "Node.js, PostgreSQL et Caddy démarrent sur ce PC.");
            Controle c = Resultat("Démarrage des programmes", Ton.Critique, "Ne démarre pas : " + string.Join(", ", refus.ToArray()) + ". ");
            if (bibliotheque)
            {
                c.Detail += "Il manque « Microsoft Visual C++ Redistributable » (gratuit, de Microsoft). Cliquez sur le bouton : le fichier " +
                    "VC_redist.x64.exe se télécharge. Ouvrez-le, cochez l'acceptation, « Installer », puis « Vérifier à nouveau » ici.";
                c.Lien = VisualCpp;
                c.TexteLien = "Télécharger chez Microsoft";
            }
            else c.Detail += "Un antivirus le bloque peut-être : autorisez le dossier " + Serveur.App + ", puis vérifiez à nouveau.";
            return c;
        }

        private static int Essayer(string programme, string arguments, string dossier, out string sortie)
        {
            StringBuilder lignes = new StringBuilder();
            sortie = "";
            try
            {
                using (Process p = Execution.Demarrer(Execution.Commande(programme, arguments, dossier),
                    delegate(string ligne) { lock (lignes) lignes.AppendLine(ligne); }))
                {
                    if (!p.WaitForExit(20000))
                    {
                        Execution.ArreterArbre(p);
                        return -1;
                    }
                    p.WaitForExit();
                    lock (lignes) sortie = lignes.ToString();
                    return p.ExitCode;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return -1; }
        }

        private static Controle Parametres(Dictionary<string, string> parametres)
        {
            // LAN_IP n'en est plus : l'installation la trouve sur ce PC (T-109).
            List<string> cles = new List<string>();
            if (Serveur.Valeur(parametres, "APP_DOMAIN").Length > 0)
                cles.AddRange(new[] { "OVH_APPLICATION_KEY", "OVH_APPLICATION_SECRET", "OVH_CONSUMER_KEY" });
            cles.RemoveAll(delegate(string cle) { return Serveur.Valeur(parametres, cle).Length > 0; });
            if (cles.Count == 0) return Resultat("Paramètres du magasin", Ton.Ok, "Complets.");
            return Resultat("Paramètres du magasin", Ton.Critique, "Il manque " + string.Join(", ", cles.ToArray()) + ". Ce dossier sert à mettre à " +
                "jour un serveur déjà installé. Pour un nouveau serveur, demandez au vendeur le dossier de première installation.");
        }

        private static Controle Place()
        {
            DriveInfo disque = new DriveInfo(Path.GetPathRoot(Serveur.Donnees));
            string libre = (disque.AvailableFreeSpace / (1024.0 * 1024 * 1024)).ToString("0.0") + " Go libres sur " + disque.Name;
            return disque.AvailableFreeSpace >= PlaceMinimale ? Resultat("Place sur le disque", Ton.Ok, libre + ".")
                : Resultat("Place sur le disque", Ton.Alerte, libre + " : il en faut au moins 5. Libérez de la place avant d'installer.");
        }

        // Un port déjà pris empêche l'application de démarrer ; ceux que tiennent nos propres services sont normaux.
        private static Controle Ports(bool domaine, string adresse)
        {
            Dictionary<int, string> voulus = new Dictionary<int, string>();
            voulus[80] = Serveur.Caddy;
            voulus[443] = Serveur.Caddy;
            voulus[3000] = Serveur.Api;
            voulus[5432] = Serveur.Base;
            if (domaine) voulus[53] = Serveur.Dns;
            string netstat = Execution.Lire(Execution.Commande(Path.Combine(Environment.SystemDirectory, "netstat.exe"), "-ano", Serveur.Dossier));
            SortedDictionary<int, string> pris = new SortedDictionary<int, string>();
            foreach (string ligne in (netstat ?? "").Split('\n'))
            {
                string[] mots = ligne.Split(new[] { ' ', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                // TCP en écoute : l'adresse distante finit par « :0 » (le mot LISTENING change avec la langue) ; UDP : « *:* ».
                bool tcp = mots.Length == 5 && mots[0] == "TCP" && mots[2].EndsWith(":0");
                bool udp = mots.Length == 4 && mots[0] == "UDP" &&
                    (mots[1].StartsWith("0.0.0.0:") || mots[1].StartsWith(adresse + ":"));
                if (!tcp && !udp) continue;
                int port, pid;
                if (!int.TryParse(mots[1].Substring(mots[1].LastIndexOf(':') + 1), out port) || !voulus.ContainsKey(port)) continue;
                if (udp != (port == 53) || !int.TryParse(mots[mots.Length - 1], out pid)) continue;
                if (Serveur.Etat(voulus[port]) == ServiceControllerStatus.Running) continue;
                pris[port] = Programme(pid);
            }
            if (pris.Count == 0) return Resultat("Ports réseau", Ton.Ok, "Libres pour l'application.");
            List<string> noms = new List<string>();
            foreach (KeyValuePair<int, string> p in pris) noms.Add("port " + p.Key + " pris par " + p.Value);
            return Resultat("Ports réseau", Ton.Critique, "Un autre programme occupe la place : " + string.Join(", ", noms.ToArray()) +
                ". Fermez ou désinstallez ce programme, puis vérifiez à nouveau.");
        }

        private static string Programme(int pid)
        {
            if (pid == 4) return "Windows (serveur web IIS ou partage web)";
            try
            {
                using (Process p = Process.GetProcessById(pid)) return p.ProcessName + ".exe";
            }
            catch (ArgumentException) { return "un programme inconnu"; }
        }

        // L'adresse que l'application sert, comparée à celles de ce PC (mêmes cartes que scripts/adresse.ps1).
        // 127.0.0.1 : installée sans réseau, elle s'ouvre sur ce PC seulement.
        private static Controle Adresse(string attendue, bool domaine)
        {
            List<string> adresses = new List<string>();
            foreach (NetworkInterface carte in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (carte.OperationalStatus != OperationalStatus.Up || carte.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (UnicastIPAddressInformation a in carte.GetIPProperties().UnicastAddresses)
                {
                    string texte = a.Address.ToString();
                    if (a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !texte.StartsWith("169.254.")) adresses.Add(texte);
                }
            }
            if (adresses.Contains(attendue)) return Resultat("Adresse du serveur", Ton.Ok, "Ce PC a bien l'adresse " + attendue + ".");
            if (attendue == "127.0.0.1" && adresses.Count == 0)
                return Resultat("Adresse du serveur", Ton.Ok, "Aucun réseau : l'application s'ouvre sur ce PC seulement, avec tous les comptes.");
            Controle c = Resultat("Adresse du serveur", Ton.Alerte, attendue == "127.0.0.1"
                ? "Ce PC est maintenant relié à un réseau (" + string.Join(", ", adresses.ToArray()) + "). Prenez cette adresse pour que " +
                    "les tablettes trouvent l'application."
                : "L'application sert encore l'adresse " + attendue + ", mais ce PC a maintenant " + (adresses.Count == 0
                    ? "aucun réseau : elle reste ouverte sur ce PC." : string.Join(", ", adresses.ToArray()) + ". Prenez la nouvelle adresse, " +
                    (domaine ? "puis donnez-la à la box comme DNS." : "puis tapez-la sur les tablettes.")) +
                    " Pour qu'elle ne change plus, réservez-la à ce PC dans la page de réglage de la box.");
            c.NouvelleAdresse = adresses.Count > 0;
            return c;
        }

        private static Controle Disque(string dossier)
        {
            return Directory.Exists(Path.GetPathRoot(dossier)) ? Resultat("Disque de sauvegarde", Ton.Ok, "Branché (" + dossier + ").")
                : Resultat("Disque de sauvegarde", Ton.Alerte, "Le disque externe " + Path.GetPathRoot(dossier) + " n'est pas branché : les " +
                    "sauvegardes restent sur ce PC seulement.");
        }

        private static Controle Services()
        {
            List<string> arretes = Serveur.ServicesArretes();
            if (arretes.Count > 0) return Resultat("Application", Ton.Alerte, "Arrêtée (" + string.Join(", ", arretes.ToArray()) +
                "). Elle se démarre depuis « Ouvrir ou arrêter l'application ».");
            return Execution.Repond(EtatMagasin.AdresseApi) ? Resultat("Application", Ton.Ok, "En marche.")
                : Resultat("Application", Ton.Alerte, "Démarrée, mais elle ne répond pas. Arrêtez-la puis démarrez-la ; si cela continue, envoyez au " +
                    "vendeur le dossier " + Path.Combine(Serveur.Donnees, "journaux") + ".");
        }

        private static Controle Sauvegarde()
        {
            DateTime? derniere = Serveur.DerniereSauvegarde();
            if (!derniere.HasValue) return Resultat("Sauvegardes", Ton.Alerte, "Aucune sauvegarde complète pour l'instant.");
            string quand = "Dernière sauvegarde complète : " + derniere.Value.ToString("dd/MM/yyyy à HH:mm") + ".";
            return DateTime.Now - derniere.Value < TimeSpan.FromHours(24) ? Resultat("Sauvegardes", Ton.Ok, quand)
                : Resultat("Sauvegardes", Ton.Alerte, quand + " Lancez-en une depuis « Sauvegarder et restaurer ».");
        }
    }
}
