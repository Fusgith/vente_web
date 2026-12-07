using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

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
        private static readonly Regex Couleurs = new Regex(@"\x1B\[[0-9;?]*[A-Za-z]");
        private static readonly Regex Secret = new Regex(@"((?:mot[ _]de[ _]passe|password|secret|passphrase)[^:=\r\n]*[:=][ \t]*)(\S+)",
            RegexOptions.IgnoreCase);
        private static readonly Regex Adresse = new Regex(@"://[^:/@\s]+:[^@\s]+@");
        private static readonly Regex Message = new Regex(@"^::([A-Za-z]+)::(.*)$");
        private static Process actif;

        public static ProcessStartInfo Pnpm(string arguments)
        {
            return Base(Commande(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"pnpm " + arguments + "\""));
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

        // Lance la commande sans fenêtre ; chaque ligne affichée (sans codes de couleur) est passée à surLigne, depuis un autre fil.
        public static Process Demarrer(ProcessStartInfo info, Action<string> surLigne)
        {
            Process p = new Process();
            p.StartInfo = info;
            p.EnableRaisingEvents = true;
            DataReceivedEventHandler lire = delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data != null) surLigne(Couleurs.Replace(e.Data, "").Replace("﻿", ""));
            };
            p.OutputDataReceived += lire;
            p.ErrorDataReceived += lire;
            p.Start();
            // Aucune question ne peut attendre une réponse : l'entrée est fermée tout de suite.
            p.StandardInput.Close();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return p;
        }

        // Lance la commande et attend sa fin ; Interrompre l'arrête (fermeture de l'atelier).
        public static int Executer(ProcessStartInfo info, Action<string> surLigne)
        {
            using (Process p = Demarrer(info, surLigne))
            {
                actif = p;
                try { p.WaitForExit(); }
                finally { actif = null; }
                return p.ExitCode;
            }
        }

        public static void Interrompre()
        {
            Process p = actif;
            if (p != null) ArreterArbre(p);
        }

        // Arrête la commande et tout ce qu'elle a lancé (node, vite, tsx…).
        public static void ArreterArbre(Process p)
        {
            try
            {
                if (!p.HasExited) ArreterArbre(p.Id);
            }
            catch (InvalidOperationException) { }
        }

        private static void ArreterArbre(int pid)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"),
                    "/PID " + pid + " /T /F");
                info.CreateNoWindow = true;
                info.UseShellExecute = false;
                using (Process arret = Process.Start(info)) arret.WaitForExit(10000);
            }
            catch (System.ComponentModel.Win32Exception) { }
        }

        // Vente Web lancé ailleurs (« Lancer Vente Web.cmd », un terminal) ou resté orphelin : les programmes node qui
        // occupent les ports de l'API et de la PWA sont arrêtés, avec le node qui les surveille (tsx watch). Rien d'autre.
        public static int ArreterPorts(params int[] ports)
        {
            string sortie = Lire(Commande(Path.Combine(Environment.SystemDirectory, "netstat.exe"), "-ano"));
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
                if (arretes.Add(haut)) ArreterArbre(haut);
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

        // Sortie d'une commande courte (git, docker), ou null si elle échoue.
        public static string Lire(ProcessStartInfo info)
        {
            StringBuilder sortie = new StringBuilder();
            try
            {
                using (Process p = Demarrer(info, delegate(string ligne) { lock (sortie) sortie.AppendLine(ligne); }))
                {
                    if (!p.WaitForExit(30000))
                    {
                        ArreterArbre(p);
                        return null;
                    }
                    p.WaitForExit();
                    lock (sortie) return p.ExitCode == 0 ? sortie.ToString() : null;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        public static bool Repond(string adresse)
        {
            try
            {
                HttpWebRequest requete = (HttpWebRequest)WebRequest.Create(adresse);
                requete.Proxy = null;
                requete.Timeout = 2000;
                using (requete.GetResponse()) return true;
            }
            catch (WebException) { return false; }
        }

        public static string Masquer(string ligne)
        {
            return Adresse.Replace(Secret.Replace(ligne, "$1[masqué]"), "://[masqué]@");
        }

        // « ::Green::texte » (scripts de l'atelier) ou « ✔ texte » (pnpm demarrer) donnent la couleur et le texte ; les
        // autres lignes vont aux détails seulement.
        public static bool Decouper(string ligne, out string couleur, out string texte)
        {
            Match m = Message.Match(ligne);
            if (m.Success)
            {
                couleur = m.Groups[1].Value;
                texte = m.Groups[2].Value;
                return true;
            }
            string debut = ligne.TrimStart();
            couleur = debut.StartsWith("▶ ") ? "Cyan" : debut.StartsWith("✖ ") ? "Red" : debut.StartsWith("✔ ") ? "Green"
                : debut.StartsWith("⚠ ") ? "Yellow" : "";
            texte = couleur.Length > 0 ? debut.Substring(2) : ligne;
            return couleur.Length > 0;
        }

        public static ProcessStartInfo Commande(string programme, string arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo(programme, arguments);
            info.CreateNoWindow = true;
            info.UseShellExecute = false;
            info.RedirectStandardInput = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            info.WorkingDirectory = Source;
            info.EnvironmentVariables["NO_COLOR"] = "1";
            info.EnvironmentVariables["FORCE_COLOR"] = "0";
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            return info;
        }
    }
}
