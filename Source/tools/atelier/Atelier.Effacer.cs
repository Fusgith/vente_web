using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VenteWebAtelier
{
    // Tuile « Effacer l'installation de ce PC » (T-117, H91) : une version client installée sur ce PC pour l'essayer garde
    // ses services Windows en marche depuis son dossier, qui ne s'efface plus à la main. desinstaller.ps1 retire tout :
    // services, tâche de sauvegarde, pare-feu, certificat, raccourci, C:\ProgramData\VenteWeb (bases de ventes,
    // sauvegardes) et le dossier de l'installation.
    internal sealed partial class Atelier
    {
        private static readonly string DonneesInstallees = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "VenteWeb");
        private Tuile tuileEffacer;

        private Tuile ConstruireEffacer()
        {
            tuileEffacer = new Tuile("Effacer l'installation de ce PC", "", delegate { EffacerInstallation(); });
            tuileEffacer.Visible = false;
            return tuileEffacer;
        }

        // Dossier de l'installation trouvée sur ce PC ; "" si seules ses données ou ses services restent ; null si rien.
        private static string LireInstallation()
        {
            try
            {
                string fichier = Path.Combine(DonneesInstallees, "installation.txt");
                if (File.Exists(fichier))
                {
                    string[] lignes = File.ReadAllText(fichier).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    if (lignes.Length >= 2) return Path.GetDirectoryName(lignes[1].Trim().TrimEnd('\\')) ?? "";
                }
                using (RegistryKey cle = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\VenteWeb-PostgreSQL"))
                {
                    Match m = Regex.Match(cle == null ? "" : Convert.ToString(cle.GetValue("ImagePath")),
                        @"^""?(.+?)\\app\\pgsql\\bin\\pg_ctl\.exe", RegexOptions.IgnoreCase);
                    if (m.Success) return m.Groups[1].Value;
                    if (cle != null) return "";
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (ArgumentException) { }
            return Directory.Exists(DonneesInstallees) ? "" : null;
        }

        private void AppliquerEffacer(EtatAtelier e, bool connu)
        {
            bool installee = connu && e.Installation != null;
            tuileEffacer.Visible = installee;   // rien d'installé : le choix disparaît de l'accueil
            if (!installee) return;
            tuileEffacer.Changer("Effacer l'installation de ce PC", (e.Installation.Length > 0 ? "Version client installée " +
                "ici, dans " + e.Installation + ". " : "Des restes d'une version client sont sur ce PC. ") + "Retire ses " +
                "services, son dossier et toutes ses bases de données, pour repartir d'un PC propre.");
            tuileEffacer.Signaler("Installée", Ton.Alerte);
        }

        private void EffacerInstallation()
        {
            if (occupe) return;
            string dossier = LireInstallation();   // l'état peut dater de 20 s : relu au moment du clic
            if (dossier == null) return;
            DialogResult choix = MessageBox.Show(this, "Tout ce que la version client a mis sur ce PC va être effacé :\n\n" +
                (dossier.Length > 0 ? "• le dossier " + dossier + " ;\n" : "") +
                "• toutes ses bases de données (ventes, factures, comptes, articles) ;\n" +
                "• ses sauvegardes et ses paramètres (" + DonneesInstallees + ") ;\n" +
                "• ses services Windows, sa sauvegarde automatique, son certificat et son raccourci du Bureau.\n\n" +
                "Ce n'est pas réversible. Les copies faites ailleurs (clé USB, cloud) ne sont pas touchées ; la base de " +
                "développement de l'atelier non plus.\n\nWindows demandera ensuite votre accord (« Oui »).\n\nTout effacer ?",
                Nom, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (choix != DialogResult.Yes) return;
            string script = Path.Combine(Depot.Source, @"tools\atelier\desinstaller.ps1");
            Etape[] etapes =
            {
                new Etape("Effacement de l'installation…", Execution.Commande(
                    Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                    "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\"", Depot.Source),
                    "L'effacement de l'installation n'a pas abouti."),
            };
            Lancer("Effacer l'installation de ce PC", 60, etapes, null, null);
        }
    }
}
