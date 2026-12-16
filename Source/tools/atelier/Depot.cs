using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text;

namespace VenteWebAtelier
{
    // Le dépôt du code de Vente Web : chemins, et commandes (pnpm, node, git, docker) lancées sans fenêtre.
    internal static class Depot
    {
        public static readonly string Source = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\.."));
        public static readonly string Racine = Path.GetFullPath(Path.Combine(Source, ".."));
        public const string AdresseAppli = "http://localhost:5173";
        public const string AdresseApi = "http://localhost:3000/healthz";
        public const string Conteneur = "vente-web-dev-postgres-1";

        public static ProcessStartInfo Pnpm(string arguments)
        {
            return Base(Commande(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"pnpm " + arguments + "\""));
        }

        public static ProcessStartInfo Npm(string arguments)
        {
            return Commande(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"npm " + arguments + "\"");
        }

        public static ProcessStartInfo Node(string arguments)
        {
            return Base(Commande("node", arguments));
        }

        public static ProcessStartInfo Git(string arguments)
        {
            return Commande("git", arguments);
        }

        public static ProcessStartInfo Docker(string arguments)
        {
            return Commande("docker", arguments);
        }

        private static ProcessStartInfo Commande(string programme, string arguments)
        {
            return Execution.Commande(programme, arguments, Source);
        }

        // Comme « pnpm demarrer » : l'adresse de la base est refaite à partir des réglages POSTGRES_* de Source\.env (mêmes
        // valeurs par défaut que infra\docker-compose.yml) ; une DATABASE_URL périmée dans .env ne peut pas égarer l'atelier.
        private static ProcessStartInfo Base(ProcessStartInfo info)
        {
            Dictionary<string, string> r = Reglages();
            info.EnvironmentVariables["DATABASE_URL"] = "postgresql://" + Uri.EscapeDataString(Valeur(r, "POSTGRES_USER", "vente")) +
                ":" + Uri.EscapeDataString(Valeur(r, "POSTGRES_PASSWORD", "vente")) + "@localhost:" +
                Valeur(r, "POSTGRES_PORT", "5433") + "/" + Uri.EscapeDataString(Valeur(r, "POSTGRES_DB", "vente_web"));
            return info;
        }

        private static Dictionary<string, string> Reglages()
        {
            Dictionary<string, string> r = new Dictionary<string, string>();
            string fichier = Path.Combine(Source, ".env");
            if (!File.Exists(fichier)) fichier = Path.Combine(Source, ".env.example");
            try
            {
                foreach (string ligne in File.ReadAllLines(fichier, Encoding.UTF8))
                {
                    int egal = ligne.IndexOf('=');
                    if (egal <= 0 || ligne.TrimStart().StartsWith("#")) continue;
                    r[ligne.Substring(0, egal).Trim()] = ligne.Substring(egal + 1).Trim().Trim('"', '\'');
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return r;
        }

        private static string Valeur(Dictionary<string, string> r, string cle, string defaut)
        {
            string v;
            return r.TryGetValue(cle, out v) && v.Length > 0 ? v : defaut;
        }

        // Vente Web lancé ailleurs (un terminal) ou resté orphelin : les programmes node qui
        // occupent les ports de l'API et de la PWA sont arrêtés, avec le node qui les surveille (tsx watch). Rien d'autre.
        public static int ArreterPorts(params int[] ports)
        {
            string sortie = Execution.Lire(Commande(Path.Combine(Environment.SystemDirectory, "netstat.exe"), "-ano"));
            if (sortie == null) return 0;
            HashSet<int> arretes = new HashSet<int>();
            foreach (string ligne in sortie.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] champs = ligne.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (champs.Length < 5 || champs[0] != "TCP" || champs[3] != "LISTENING") continue;
                int pid;
                if (!int.TryParse(champs[4], out pid) || !Ecoute(champs[1], ports) || !EstNode(pid)) continue;
                int haut = pid, parent;
                while ((parent = Parent(haut)) > 0 && EstNode(parent)) haut = parent;
                if (arretes.Add(haut)) Execution.ArreterArbre(haut);
            }
            return arretes.Count;
        }

        private static bool Ecoute(string adresse, int[] ports)
        {
            foreach (int port in ports) if (adresse.EndsWith(":" + port)) return true;
            return false;
        }

        private static bool EstNode(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                    return string.Equals(p.ProcessName, "node", StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        private static int Parent(int pid)
        {
            try
            {
                using (ManagementObjectSearcher recherche = new ManagementObjectSearcher(
                    "SELECT ParentProcessId FROM Win32_Process WHERE ProcessId = " + pid))
                {
                    foreach (ManagementBaseObject o in recherche.Get()) return Convert.ToInt32(o["ParentProcessId"]);
                }
            }
            catch (ManagementException) { }
            catch (System.Runtime.InteropServices.COMException) { }
            return 0;
        }

    }
}
