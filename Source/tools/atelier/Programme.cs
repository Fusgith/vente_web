using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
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
            bool seul;
            using (Mutex unique = new Mutex(true, @"Local\VenteWeb-Atelier", out seul))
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
                Theme.Atelier();
                if (!File.Exists(Path.Combine(Depot.Source, "package.json")))
                {
                    MessageBox.Show("VenteWeb-Atelier.exe doit rester dans le dossier Source\\tools\\atelier du code de Vente Web.",
                        "Vente Web — Atelier", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                Application.Run(new Atelier());
            }
        }

        // L'atelier est déjà ouvert : le ramener devant au lieu d'en ouvrir un second.
        private static void MontrerAutre()
        {
            Process moi = Process.GetCurrentProcess();
            foreach (Process autre in Process.GetProcessesByName(moi.ProcessName))
            {
                if (autre.Id == moi.Id || autre.MainWindowHandle == IntPtr.Zero) continue;
                ShowWindow(autre.MainWindowHandle, 9);
                SetForegroundWindow(autre.MainWindowHandle);
            }
        }
    }
}
