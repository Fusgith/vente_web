using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Programme d'installation du magasin, en un seul fichier (T-113, ADR-0017) : il propose un dossier et un raccourci sur le
    // Bureau, y écrit le programme, puis ouvre « Gestion du magasin » sur sa page « Installer ou mettre à jour ».
    internal sealed class Installateur : Form
    {
        private readonly Charge charge;
        private readonly TextBox dossier = new TextBox();
        private readonly CheckBox raccourci = new CheckBox();
        private readonly ProgressBar barre = new ProgressBar();
        private readonly Label message = new Label();
        private readonly Bouton installer = new Bouton("Installer");
        private readonly Bouton parcourir = new Bouton("Parcourir…");

        public Installateur(Charge charge)
        {
            this.charge = charge;
            Text = "Installer " + charge.Nom;
            Font = Theme.Texte;
            BackColor = Theme.Fond;
            ForeColor = Theme.Encre;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            int largeur = Theme.Px(560);

            Panel entete = new Panel { Dock = DockStyle.Top, Height = Theme.Px(78), BackColor = Theme.EnteteFond };
            entete.Controls.Add(new Label { Text = "Version " + charge.Version, Font = Theme.Texte, ForeColor = Theme.EnteteDouce, AutoSize = true,
                Location = new Point(Theme.Px(20), Theme.Px(46)) });
            entete.Controls.Add(new Label { Text = "Installer « " + charge.Nom + " »", Font = Theme.GrandTitre, ForeColor = Theme.EnteteEncre,
                AutoSize = true, Location = new Point(Theme.Px(18), Theme.Px(14)) });

            FlowLayoutPanel corps = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(Theme.Px(20), Theme.Px(16), Theme.Px(20), Theme.Px(12)) };
            corps.Controls.Add(Texte("Le programme du magasin s'installe dans ce dossier. Ses données restent à part, dans " +
                "C:\\ProgramData\\VenteWeb : une mise à jour ne les touche pas.", largeur));
            dossier.Text = Poste.DossierPropose(charge.Racine);
            dossier.Width = largeur - Theme.Px(140);
            dossier.Margin = new Padding(0, Theme.Px(6), Theme.Px(8), 0);
            parcourir.Click += delegate { Parcourir(); };
            FlowLayoutPanel ligne = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Theme.Px(8), 0, 0) };
            ligne.Controls.Add(dossier);
            ligne.Controls.Add(parcourir);
            corps.Controls.Add(ligne);
            raccourci.Text = "Créer un raccourci « Gestion du magasin » sur le Bureau";
            raccourci.Checked = true;
            raccourci.AutoSize = true;
            raccourci.Margin = new Padding(0, Theme.Px(4), 0, Theme.Px(12));
            corps.Controls.Add(raccourci);
            barre.Width = largeur;
            barre.Visible = false;
            corps.Controls.Add(barre);
            message.MaximumSize = new Size(largeur, 0);
            message.AutoSize = true;
            message.Margin = new Padding(0, Theme.Px(6), 0, Theme.Px(10));
            corps.Controls.Add(message);
            installer.Principal = true;
            installer.Click += delegate { Installer(); };
            Bouton fermer = new Bouton("Fermer");
            fermer.Click += delegate { Close(); };
            FlowLayoutPanel boutons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            boutons.Controls.Add(installer);
            boutons.Controls.Add(fermer);
            corps.Controls.Add(boutons);

            Controls.Add(corps);
            Controls.Add(entete);
            AcceptButton = installer;
            ClientSize = new Size(largeur + Theme.Px(40), Theme.Px(340));
        }

        private static Label Texte(string texte, int largeur)
        {
            return new Label { Text = texte, AutoSize = true, MaximumSize = new Size(largeur, 0), ForeColor = Theme.EncreDouce };
        }

        private void Parcourir()
        {
            using (FolderBrowserDialog choix = new FolderBrowserDialog())
            {
                choix.Description = "Dossier où installer le programme du magasin";
                choix.ShowNewFolderButton = true;
                if (Directory.Exists(dossier.Text)) choix.SelectedPath = dossier.Text;
                if (choix.ShowDialog(this) != DialogResult.OK) return;
                // Un dossier déjà rempli (Documents, Program Files…) reçoit le magasin dans un sous-dossier à son nom.
                string choisi = choix.SelectedPath;
                bool vide = Directory.GetFileSystemEntries(choisi).Length == 0;
                dossier.Text = vide || File.Exists(Path.Combine(choisi, "app", "version.txt")) ? choisi : Path.Combine(choisi, charge.Racine);
            }
        }

        private void Dire(string texte, Color couleur)
        {
            message.Text = texte;
            message.ForeColor = couleur;
        }

        private void Installer()
        {
            string cible = dossier.Text.Trim();
            string probleme = Poste.Probleme(cible, charge.Taille);
            if (probleme != null)
            {
                Dire(probleme, Theme.Critique);
                return;
            }
            bool avecRaccourci = raccourci.Checked;
            installer.Enabled = parcourir.Enabled = dossier.Enabled = raccourci.Enabled = false;
            barre.Visible = true;
            Dire("Arrêt de l'ancienne version, si elle tourne…", Theme.Accent);
            Thread travail = new Thread(delegate ()
            {
                try
                {
                    Poste.Vider(cible);
                    BeginInvoke((Action)delegate { Dire("Copie des fichiers…", Theme.Accent); });
                    charge.Extraire(cible, delegate (int pourcent) { BeginInvoke((Action)delegate { barre.Value = Math.Min(pourcent, 100); }); });
                    Poste.Garder();
                    string sans = Path.Combine(cible, "app", Poste.SansRaccourci);
                    if (avecRaccourci) Poste.Raccourci(cible);
                    else File.WriteAllText(sans, "Pas de raccourci sur le Bureau : choix fait à l'installation.\r\n");
                    BeginInvoke((Action)delegate { Fini(cible); });
                }
                catch (Exception erreur)
                {
                    BeginInvoke((Action)delegate { Echec(erreur); });
                }
            });
            travail.IsBackground = true;
            travail.Start();
        }

        private void Fini(string cible)
        {
            barre.Value = 100;
            Dire("Fichiers en place. La fenêtre « Gestion du magasin » s'ouvre : choisissez « Installer » pour terminer.", Theme.Ok);
            Process.Start(new ProcessStartInfo(Path.Combine(cible, Poste.Fenetre), "--installer") { WorkingDirectory = cible, UseShellExecute = true });
            System.Windows.Forms.Timer fin = new System.Windows.Forms.Timer { Interval = 2500 };
            fin.Tick += delegate { fin.Stop(); Close(); };
            fin.Start();
        }

        private void Echec(Exception erreur)
        {
            barre.Visible = false;
            Dire("Échec : " + erreur.Message + " Rien n'est perdu : les données du magasin ne sont pas touchées.", Theme.Critique);
            installer.Enabled = parcourir.Enabled = dossier.Enabled = raccourci.Enabled = true;
        }
    }

    internal static class Programme
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        // Sans fenêtre : « --extraire <dossier> » écrit tous les fichiers (vérification de la construction) ; « --reparer <dossier> »
        // remet seulement ceux qui manquent (appelé par la fenêtre du magasin).
        [STAThread]
        private static int Main(string[] arguments)
        {
            using (Charge charge = Charge.Ouvrir())
            {
                if (arguments.Length == 2 && (arguments[0] == "--extraire" || arguments[0] == "--reparer"))
                {
                    if (charge == null) return 2;
                    // Ne jamais mêler deux versions : une installation plus récente que ce programme se répare par la sienne.
                    string installee = Path.Combine(arguments[1], @"app\version.txt");
                    if (arguments[0] == "--reparer" && File.Exists(installee) && File.ReadAllText(installee).Trim() != charge.Version) return 3;
                    // Dossier « app » entier perdu : la version installée reste notée dans installation.txt (version, puis dossier).
                    string note = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"VenteWeb\installation.txt");
                    if (arguments[0] == "--reparer" && !File.Exists(installee) && File.Exists(note))
                    {
                        string[] lignes = File.ReadAllLines(note);
                        if (lignes.Length >= 2 && string.Equals(Path.GetFullPath(lignes[1].Trim()).TrimEnd('\\'),
                            Path.GetFullPath(arguments[1]).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && lignes[0].Trim() != charge.Version) return 3;
                    }
                    charge.Extraire(arguments[1], delegate { }, arguments[0] == "--reparer");
                    return 0;
                }
                if (charge == null)
                {
                    MessageBox.Show("Ce programme d'installation est incomplet. Recopiez-le en entier depuis le fichier reçu du vendeur.",
                        "Installation", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Echelle = g.DpiX / 96f;
                Application.Run(new Installateur(charge));
                return 0;
            }
        }
    }
}
