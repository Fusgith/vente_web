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

        [STAThread]
        private static void Main()
        {
            string nom = Serveur.Nom();
            if (nom == null)
            {
                MessageBox.Show("Le dossier « app » manque à côté de ce programme. Recopiez le dossier entier reçu du vendeur (dézippé), puis " +
                    "ouvrez « Gestion du magasin » depuis cette copie.", "Gestion du magasin", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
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
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Echelle = g.DpiX / 96f;
                Application.Run(new Magasin(nom));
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
