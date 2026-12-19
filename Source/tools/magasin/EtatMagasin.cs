using System;
using System.Collections.Generic;
using System.IO;

namespace VenteWebAtelier
{
    // Ce que la fenêtre relit régulièrement sur ce PC.
    internal sealed class EtatMagasin
    {
        public bool Installe;                // le service de l'application existe sur ce PC
        public string VersionInstallee;      // null : installée avant cette fenêtre, ou pas installée
        public bool EnMarche;
        public bool AdminCree;               // le premier compte admin existe : l'installation ne le demande plus
        public bool Coffre;                  // le magasin a un coffre OVH
        public string AdresseIci = "";       // https://… pour ouvrir l'application sur ce PC
        public string Adresse = "";          // https://… des tablettes ; vide sans réseau
        public bool SansReseau;              // réseau local sans aucun réseau : ce PC seulement (T-109)
        public string AdresseCertificat;     // réseau local sans domaine : page où chaque appareil prend le certificat
        public DateTime? DerniereSauvegarde;
        public List<FichierSauvegarde> Sauvegardes;

        public static EtatMagasin Lire()
        {
            EtatMagasin e = new EtatMagasin();
            Dictionary<string, string> parametres = Serveur.Parametres();
            string[] installation = Serveur.Installation();
            string domaine = Serveur.Valeur(parametres, "APP_DOMAIN"), ip = Serveur.Valeur(parametres, "LAN_IP");
            e.Installe = Serveur.Etat(Serveur.Api).HasValue;
            e.VersionInstallee = e.Installe && installation != null && installation.Length > 0 ? installation[0] : null;
            e.EnMarche = e.Installe && Execution.Repond(AdresseApi(parametres)) && Serveur.ServicesArretes().Count == 0;
            e.AdminCree = File.Exists(Path.Combine(Serveur.Donnees, @"services\premier-admin.ok"));
            e.Coffre = Serveur.Valeur(parametres, "BACKUP_S3_BUCKET").Length > 0;
            // Sans domaine, ce PC ouvre toujours https://localhost : son adresse sur le réseau peut changer
            // ou manquer, l'application s'ouvre quand même (T-109).
            // Un port pris par un autre programme est remplacé par l'installation (T-111) : il fait alors partie de l'adresse.
            string https = Suffixe(parametres, "HTTPS_PORT", "443"), http = Suffixe(parametres, "HTTP_PORT", "80");
            if (domaine.Length > 0) e.Adresse = e.AdresseIci = "https://" + domaine + https;
            else
            {
                e.AdresseIci = "https://localhost" + https;
                e.SansReseau = ip == "127.0.0.1";
                if (ip.Length > 0 && !e.SansReseau)
                {
                    e.Adresse = "https://" + ip + https;
                    e.AdresseCertificat = "http://" + ip + http;
                }
            }
            e.DerniereSauvegarde = Serveur.DerniereSauvegarde();
            e.Sauvegardes = FichierSauvegarde.Lister(Serveur.Valeur(parametres, "BACKUP_DISK"));
            return e;
        }

        // L'API répond sur le port que l'installation a pris libre (T-111) ; 3000 avant elle.
        public static string AdresseApi(Dictionary<string, string> parametres)
        {
            string port = Serveur.Valeur(parametres, "API_PORT");
            return "http://127.0.0.1:" + (port.Length > 0 ? port : "3000") + "/healthz";
        }

        // « :8443 » quand le port n'est pas l'usuel, rien sinon : c'est ce qu'on tape après l'adresse.
        private static string Suffixe(Dictionary<string, string> parametres, string cle, string usuel)
        {
            string port = Serveur.Valeur(parametres, cle);
            return port.Length == 0 || port == usuel ? "" : ":" + port;
        }
    }

    // Une sauvegarde de la base, proposée à la restauration.
    internal sealed class FichierSauvegarde
    {
        public readonly string Chemin;
        private readonly DateTime date;
        private readonly string texte;

        public FichierSauvegarde(FileInfo fichier, string lieu)
        {
            Chemin = fichier.FullName;
            date = fichier.LastWriteTime;
            string genre = fichier.Name.StartsWith("avant-mise-a-jour") ? "avant une mise à jour"
                : fichier.Name.StartsWith("avant-restauration") ? "avant une restauration" : "automatique";
            texte = date.ToString("dd/MM/yyyy à HH:mm") + " — " + genre + ", " + lieu + " (" +
                (fichier.Length / 1048576.0).ToString("0.0") + " Mo)";
        }

        public override string ToString()
        {
            return texte;
        }

        // Les 30 plus récentes de ce PC et du disque externe.
        public static List<FichierSauvegarde> Lister(string disque)
        {
            List<FichierSauvegarde> liste = new List<FichierSauvegarde>();
            Ajouter(liste, Serveur.Sauvegardes, "sur ce PC");
            if (disque.Length > 0) Ajouter(liste, Path.Combine(disque, "sauvegardes"), "disque externe");
            liste.Sort(delegate(FichierSauvegarde a, FichierSauvegarde b) { return b.date.CompareTo(a.date); });
            if (liste.Count > 30) liste.RemoveRange(30, liste.Count - 30);
            return liste;
        }

        private static void Ajouter(List<FichierSauvegarde> liste, string dossier, string lieu)
        {
            try
            {
                foreach (FileInfo fichier in new DirectoryInfo(dossier).GetFiles("*.dump")) liste.Add(new FichierSauvegarde(fichier, lieu));
            }
            catch (IOException) { }                     // dossier absent ou disque débranché
            catch (UnauthorizedAccessException) { }
        }
    }
}
