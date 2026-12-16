using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace VenteWebAtelier
{
    // Commandes lancées sans fenêtre, et lecture de leurs messages. Partagé par l'atelier du concepteur et par la fenêtre
    // de gestion du magasin (Source/tools/magasin).
    internal static class Execution
    {
        private static readonly Regex Couleurs = new Regex(@"\x1B\[[0-9;?]*[A-Za-z]");
        private static readonly Regex Secret = new Regex(@"((?:mot[ _]de[ _]passe|password|secret|passphrase)[^:=\r\n]*[:=][ \t]*)(\S+)",
            RegexOptions.IgnoreCase);
        private static readonly Regex Adresse = new Regex(@"://[^:/@\s]+:[^@\s]+@");
        private static readonly Regex Message = new Regex(@"^::([A-Za-z]+)::(.*)$");
        private static Process actif;

        public static ProcessStartInfo Commande(string programme, string arguments, string dossier)
        {
            ProcessStartInfo info = new ProcessStartInfo(programme, arguments);
            info.CreateNoWindow = true;
            info.UseShellExecute = false;
            info.RedirectStandardInput = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            info.WorkingDirectory = dossier;
            info.EnvironmentVariables["NO_COLOR"] = "1";
            info.EnvironmentVariables["FORCE_COLOR"] = "0";
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            return info;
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

        public static void ArreterArbre(int pid)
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
    }
}
