using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.ServiceProcess;
using System.Text;
using System.Web.Script.Serialization;

namespace VenteWebAtelier
{
    // Le dossier du magasin, zippé à la fin de ce programme (T-113, ADR-0017) : [programme][zip][début du zip, 8 octets][VWINST01].
    // Construit par Source/scripts/installateur.mjs ; toutes ses entrées sont sous un dossier racine, le nom simplifié du magasin.
    internal sealed class Charge : IDisposable
    {
        private const string Signature = "VWINST01";
        private readonly FileStream fichier;
        public readonly ZipArchive Zip;
        public readonly string Racine;
        public readonly string Nom;
        public readonly string Version;
        public readonly long Taille;

        private Charge(FileStream fichier, long debut)
        {
            this.fichier = fichier;
            Zip = new ZipArchive(new Tranche(fichier, debut, fichier.Length - 16 - debut), ZipArchiveMode.Read);
            string premiere = Zip.Entries[0].FullName;
            Racine = premiere.Substring(0, premiere.IndexOf('/'));
            Dictionary<string, object> nom = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Lire("app/nom.json"));
            Nom = (string)nom["name"];
            Version = Lire("app/version.txt").Trim();
            foreach (ZipArchiveEntry entree in Zip.Entries) Taille += entree.Length;
        }

        // null si ce programme n'a pas sa charge (copie tronquée, ou programme construit seul pour un essai).
        public static Charge Ouvrir()
        {
            FileStream fichier = new FileStream(Assembly.GetExecutingAssembly().Location, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                if (fichier.Length < 16) throw new InvalidDataException();
                byte[] fin = new byte[16];
                fichier.Seek(-16, SeekOrigin.End);
                if (fichier.Read(fin, 0, 16) != 16 || Encoding.ASCII.GetString(fin, 8, 8) != Signature) throw new InvalidDataException();
                long debut = BitConverter.ToInt64(fin, 0);
                if (debut <= 0 || debut >= fichier.Length - 16) throw new InvalidDataException();
                return new Charge(fichier, debut);
            }
            catch (Exception)
            {
                fichier.Dispose();
                return null;
            }
        }

        private string Lire(string chemin)
        {
            ZipArchiveEntry entree = Zip.GetEntry(Racine + "/" + chemin);
            using (StreamReader lecteur = new StreamReader(entree.Open(), new UTF8Encoding(false))) return lecteur.ReadToEnd();
        }

        // Écrit les fichiers dans le dossier ; avance reçoit le pourcentage à chaque point gagné. manquants : seulement ceux
        // qui n'y sont plus (réparation par la fenêtre du magasin, sans arrêter l'application).
        public void Extraire(string dossier, Action<int> avance, bool manquants = false)
        {
            string cible = Path.GetFullPath(dossier).TrimEnd('\\') + "\\";
            byte[] tampon = new byte[1 << 20];
            long fait = 0;
            int pourcent = -1;
            foreach (ZipArchiveEntry entree in Zip.Entries)
            {
                if (!entree.FullName.StartsWith(Racine + "/", StringComparison.Ordinal)) continue;
                string relatif = entree.FullName.Substring(Racine.Length + 1);
                if (relatif.Length == 0) continue;
                string chemin = Path.GetFullPath(Path.Combine(cible, relatif.Replace('/', '\\')));
                if (!chemin.StartsWith(cible, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Entrée hors du dossier : " + relatif);
                if (relatif.EndsWith("/", StringComparison.Ordinal))
                {
                    Directory.CreateDirectory(chemin);
                    continue;
                }
                if (manquants && File.Exists(chemin)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(chemin));
                using (Stream lecture = entree.Open())
                using (FileStream ecriture = new FileStream(chemin, FileMode.Create, FileAccess.Write))
                {
                    int lu;
                    while ((lu = lecture.Read(tampon, 0, tampon.Length)) > 0)
                    {
                        ecriture.Write(tampon, 0, lu);
                        fait += lu;
                        int nouveau = Taille == 0 ? 100 : (int)(fait * 100 / Taille);
                        if (nouveau != pourcent) avance(pourcent = nouveau);
                    }
                }
            }
        }

        public void Dispose()
        {
            Zip.Dispose();
            fichier.Dispose();
        }
    }

    // Une partie d'un fichier, vue comme un flux à part : le zip commence après le programme.
    internal sealed class Tranche : Stream
    {
        private readonly Stream source;
        private readonly long debut, longueur;
        private long position;

        public Tranche(Stream source, long debut, long longueur)
        {
            this.source = source;
            this.debut = debut;
            this.longueur = longueur;
        }

        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { return longueur; } }

        public override long Position
        {
            get { return position; }
            set { position = value; }
        }

        public override int Read(byte[] tampon, int decalage, int nombre)
        {
            if (position >= longueur) return 0;
            nombre = (int)Math.Min(nombre, longueur - position);
            source.Position = debut + position;
            int lu = source.Read(tampon, decalage, nombre);
            position += lu;
            return lu;
        }

        public override long Seek(long decalage, SeekOrigin origine)
        {
            position = origine == SeekOrigin.Begin ? decalage : origine == SeekOrigin.Current ? position + decalage : longueur + decalage;
            return position;
        }

        public override void Flush() { }
        public override void SetLength(long valeur) { throw new NotSupportedException(); }
        public override void Write(byte[] tampon, int decalage, int nombre) { throw new NotSupportedException(); }
    }

    // Ce que l'installation fait autour de l'extraction : dossier proposé, services arrêtés, raccourci.
    internal static class Poste
    {
        public const string Fenetre = "Gestion du magasin.exe";
        // Lu par installer.ps1 : l'utilisateur n'a pas voulu de raccourci sur le Bureau.
        public const string SansRaccourci = "sans-raccourci-bureau";
        private static readonly string[] Services = { "VenteWeb-Distant", "VenteWeb-Caddy", "VenteWeb-DNS", "VenteWeb-API", "VenteWeb-PostgreSQL" };

        // Le dossier de l'installation en place (C:\ProgramData\VenteWeb\installation.txt, écrit par installer.ps1), sinon C:\VenteWeb\<nom>.
        public static string DossierPropose(string racine)
        {
            try
            {
                string[] lignes = File.ReadAllLines(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "VenteWeb", "installation.txt"));
                string dossier = lignes.Length < 2 ? null : Path.GetDirectoryName(lignes[1].Trim());
                if (dossier != null && File.Exists(Path.Combine(dossier, Fenetre))) return dossier;
            }
            catch (Exception) { }
            return Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "VenteWeb", racine);
        }

        // Ce qui empêche d'installer dans ce dossier, ou null.
        public static string Probleme(string dossier, long taille)
        {
            if (!Path.IsPathRooted(dossier) || Path.GetPathRoot(dossier).TrimEnd('\\') == dossier.TrimEnd('\\'))
                return "Choisissez un dossier, par exemple C:\\VenteWeb\\magasin (pas la racine d'un disque).";
            if (Directory.Exists(dossier) && Directory.GetFileSystemEntries(dossier).Length > 0 &&
                !File.Exists(Path.Combine(dossier, "app", "version.txt")))
                return "Ce dossier contient déjà d'autres fichiers : choisissez un dossier vide ou nouveau.";
            if (new DriveInfo(Path.GetPathRoot(dossier)).AvailableFreeSpace < taille + (200L << 20))
                return "Place insuffisante sur ce disque : il faut " + ((taille >> 20) + 200) + " Mo libres.";
            if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Fenetre)).Length > 0)
                return "Fermez la fenêtre « Gestion du magasin », puis cliquez à nouveau « Installer ».";
            return null;
        }

        // Une mise à jour remplace le programme en place : ses services s'arrêtent d'abord, sinon ses fichiers restent verrouillés.
        // Les données sont ailleurs (C:\ProgramData\VenteWeb) : le dossier « app » ne contient que le programme.
        public static void Vider(string dossier)
        {
            string app = Path.Combine(dossier, "app");
            if (!Directory.Exists(app)) return;
            foreach (string id in Services)
            {
                using (ServiceController service = new ServiceController(id))
                {
                    try
                    {
                        if (service.Status == ServiceControllerStatus.Stopped) continue;
                        service.Stop();
                        service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(60));
                    }
                    catch (InvalidOperationException) { } // service absent sur ce PC
                }
            }
            for (int essai = 1; ; essai++)
            {
                try
                {
                    Directory.Delete(app, true);
                    return;
                }
                catch (Exception)
                {
                    if (essai == 5) throw new IOException("Un fichier de l'ancienne version reste ouvert dans " + app +
                        " : fermez ce qui l'utilise (ou redémarrez le PC), puis cliquez à nouveau « Installer ».");
                    System.Threading.Thread.Sleep(2000);
                }
            }
        }

        // Une copie de ce programme reste sur le PC : la fenêtre du magasin s'en sert pour remettre un fichier effacé
        // (antivirus, fausse manœuvre), sans rien demander à personne.
        public static string Copie
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "VenteWeb", "installateur.exe"); }
        }

        public static void Garder()
        {
            string moi = Path.GetFullPath(System.Reflection.Assembly.GetExecutingAssembly().Location);
            if (string.Equals(moi, Copie, StringComparison.OrdinalIgnoreCase)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(Copie));
            File.Copy(moi, Copie, true);
        }

        public static void Raccourci(string dossier)
        {
            Type type = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(type);
            string lien = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Gestion du magasin.lnk");
            object raccourci = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lien });
            Type genre = raccourci.GetType();
            genre.InvokeMember("TargetPath", BindingFlags.SetProperty, null, raccourci, new object[] { Path.Combine(dossier, Fenetre) });
            genre.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, raccourci, new object[] { dossier });
            genre.InvokeMember("Save", BindingFlags.InvokeMethod, null, raccourci, null);
        }
    }
}
