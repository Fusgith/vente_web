using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;

namespace VenteWebAtelier
{
    // Le serveur du magasin, vu de ce PC : dossier de l'application, données, paramètres, services et scripts d'administration.
    internal static class Serveur
    {
        public const string Api = "VenteWeb-API";
        public const string Caddy = "VenteWeb-Caddy";
        public const string Base = "VenteWeb-PostgreSQL";
        public const string Dns = "VenteWeb-DNS";
        public static readonly string Dossier = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static readonly string App = Path.Combine(Dossier, "app");
        public static readonly string Donnees = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "VenteWeb");
        public static readonly string Sauvegardes = Path.Combine(Donnees, "sauvegardes");
        private static readonly string[] Services = { Base, Api, Caddy, Dns, "VenteWeb-Distant" };

        // Nom choisi pour ce magasin (RG-APP-01), écrit par « pnpm dist » dans nom.json ; null s'il manque.
        public static string Nom()
        {
            string texte = Texte(Path.Combine(App, "nom.json"));
            Match nom = Regex.Match(texte ?? "", "\"name\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return nom.Success ? Regex.Unescape(nom.Groups[1].Value) : null;
        }

        public static string Version()
        {
            return (Texte(Path.Combine(App, "version.txt")) ?? "").Trim();
        }

        // Écrit par installer.ps1 à la fin : version installée, puis dossier « app » d'où elle tourne.
        public static string[] Installation()
        {
            string texte = Texte(Path.Combine(Donnees, "installation.txt"));
            return texte == null ? null : texte.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        // Paramètres du magasin : ceux du serveur installé, complétés par ceux que porte ce dossier (première installation).
        public static Dictionary<string, string> Parametres()
        {
            Dictionary<string, string> valeurs = new Dictionary<string, string>();
            foreach (string fichier in new[] { Path.Combine(Donnees, ".env"), Path.Combine(App, "installation.env") })
            {
                foreach (string ligne in (Texte(fichier) ?? "").Split('\n'))
                {
                    Match m = Regex.Match(ligne, @"^\s*([A-Z0-9_]+)=(.*)$");
                    if (m.Success && m.Groups[2].Value.Trim().Length > 0) valeurs[m.Groups[1].Value] = m.Groups[2].Value.Trim();
                }
            }
            return valeurs;
        }

        public static string Valeur(Dictionary<string, string> parametres, string cle)
        {
            string valeur;
            return parametres.TryGetValue(cle, out valeur) ? valeur : "";
        }

        // null : service absent de ce PC.
        public static ServiceControllerStatus? Etat(string service)
        {
            try
            {
                using (ServiceController controle = new ServiceController(service)) return controle.Status;
            }
            catch (InvalidOperationException) { return null; }
        }

        public static List<string> ServicesArretes()
        {
            List<string> arretes = new List<string>();
            foreach (string service in Services)
            {
                ServiceControllerStatus? etat = Etat(service);
                if (etat.HasValue && etat.Value != ServiceControllerStatus.Running) arretes.Add(service);
            }
            return arretes;
        }

        // Date de la dernière sauvegarde complète, écrite par sauvegarde.mjs.
        public static DateTime? DerniereSauvegarde()
        {
            DateTime date;
            string texte = Texte(Path.Combine(Donnees, "derniere-sauvegarde.txt"));
            if (texte == null || !DateTime.TryParse(texte.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return null;
            return date;
        }

        // Script de app\scripts, lancé sans fenêtre avec les droits d'administrateur de cette fenêtre.
        public static ProcessStartInfo Script(string nom, string arguments)
        {
            return Execution.Commande(
                Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + Path.Combine(App, @"scripts\" + nom) + "\" " + arguments,
                App);
        }

        private static string Texte(string fichier)
        {
            try { return File.ReadAllText(fichier, Encoding.UTF8); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
