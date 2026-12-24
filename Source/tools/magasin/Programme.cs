using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    internal static class Programme
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr fenetre);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr fenetre, int mode);

        // Le programme d'installation gardé sur ce PC (T-113) réécrit les fichiers qui manquent (T-114) ; false s'il n'y est pas.
        private static bool Remettre()
        {
            string installateur = System.IO.Path.Combine(Serveur.Donnees, "installateur.exe");
            if (!System.IO.File.Exists(installateur)) return false;
            try
            {
                using (Form attente = new Form())
                using (Process p = Process.Start(Execution.Commande(installateur, "--reparer \"" + Serveur.Dossier + "\"", Serveur.Donnees)))
                {
                    attente.Text = "Gestion du magasin";
                    attente.FormBorderStyle = FormBorderStyle.FixedDialog;
                    attente.StartPosition = FormStartPosition.CenterScreen;
                    attente.ClientSize = new Size(420, 90);
                    attente.ControlBox = false;
                    attente.Controls.Add(new Label { Text = "Remise en place des fichiers de l'application… (quelques minutes)",
                        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });
                    attente.Show();
                    DateTime limite = DateTime.Now.AddMinutes(10);
                    while (!p.WaitForExit(200) && DateTime.Now < limite) Application.DoEvents();
                    if (!p.HasExited)
                    {
                        p.Kill();
                        return false;
                    }
                    return p.ExitCode == 0;
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }

        [STAThread]
        private static void Main(string[] arguments)
        {
            // Une fenêtre par dossier : celle d'une nouvelle version s'ouvre même si celle de l'ancienne est restée ouverte.
            bool seul;
            using (new Mutex(true, @"Local\VenteWeb-Magasin-" + Serveur.Dossier.ToLowerInvariant().Replace('\\', '/'), out seul))
            {
                if (!seul)
                {
                    MontrerAutre();
                    return;
                }
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                string nom = Serveur.Nom();
                if (nom == null && Remettre()) nom = Serveur.Nom();
                if (nom == null)
                {
                    MessageBox.Show("Le dossier « app » manque à côté de ce programme. Double-cliquez sur le fichier « … - Installation (date).exe » " +
                        "reçu du vendeur, puis « Installer » : il remet tout en place, sans toucher aux ventes.", "Gestion du magasin",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Echelle = g.DpiX / 96f;
                Theme.Magasin();
                // « --installer » : ouverte par le programme d'installation (T-113), directement sur la page qui termine l'installation.
                Application.Run(new Magasin(nom, Array.IndexOf(arguments, "--installer") >= 0));
            }
        }

        private static void MontrerAutre()
        {
            Process moi = Process.GetCurrentProcess();
            foreach (Process autre in Process.GetProcessesByName(moi.ProcessName))
            {
                if (autre.Id == moi.Id || autre.MainWindowHandle == IntPtr.Zero) continue;
                if (!string.Equals(autre.MainModule.FileName, moi.MainModule.FileName, StringComparison.OrdinalIgnoreCase)) continue;
                ShowWindow(autre.MainWindowHandle, 9);
                SetForegroundWindow(autre.MainWindowHandle);
            }
        }
    }
}
