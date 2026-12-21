using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Cadre de la fenêtre de l'atelier (repris de l'atelier de Process) : en-tête, page au centre
    // (accueil à grands choix ou étapes d'une tâche), barre du bas (avancement et message) et détails repliables.
    internal partial class Cadre : Form
    {
        protected readonly string Nom;
        protected readonly Pastille etatGeneral = new Pastille();
        protected readonly Panel defilement = new Panel();
        protected readonly FlowLayoutPanel pile = new FlowLayoutPanel();
        private readonly Panel entete = new Panel();
        private readonly Panel barre = new Panel();
        private readonly ProgressBar progression = new ProgressBar();
        private readonly Label message = new Label();
        private readonly LinkLabel lienDetails = new LinkLabel();
        private readonly TextBox journal = new TextBox();
        private readonly ToolTip bulle = new ToolTip();

        public Cadre(string nom, string titre, string sousTitre)
        {
            Nom = nom;
            Text = nom;
            Font = Theme.Texte;
            BackColor = Theme.Fond;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle ecran = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(Theme.Px(940), ecran.Width), Math.Min(Theme.Px(860), ecran.Height));
            MinimumSize = new Size(Math.Min(Theme.Px(640), ecran.Width), Math.Min(Theme.Px(480), ecran.Height));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (ArgumentException) { }

            ConstruireEntete(titre, sousTitre);
            ConstruireBarre();
            ConstruirePile();
            // Ordre d'ajout = ordre d'empilement : la zone des cartes prend la place laissée par les autres.
            Controls.Add(defilement);
            Controls.Add(journal);
            Controls.Add(barre);
            Controls.Add(entete);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            AjusterLargeur();
        }

        private void ConstruireEntete(string titre, string sousTitre)
        {
            entete.Dock = DockStyle.Top;
            entete.Height = Theme.Px(88);
            entete.BackColor = Theme.EnteteFond;
            entete.Paint += delegate(object s, PaintEventArgs e)
            {
                Logo.Dessiner(e.Graphics, new RectangleF(Theme.Px(24), Theme.Px(20), Theme.Px(48), Theme.Px(48)));
                int epaisseur = Theme.Px(3);
                using (SolidBrush trait = new SolidBrush(Theme.EnteteTrait)) e.Graphics.FillRectangle(trait, 0, entete.Height - epaisseur, entete.Width, epaisseur);
                if (Theme.Rayures) DessinerRayures(e.Graphics, entete.Width, entete.Height);
            };
            Label libelle = new Label();
            libelle.AutoSize = true;
            libelle.Font = Theme.GrandTitre;
            libelle.ForeColor = Theme.EnteteEncre;
            libelle.Text = titre;
            libelle.Location = new Point(Theme.Px(86), Theme.Px(16));
            Label sous = new Label();
            sous.AutoSize = true;
            sous.ForeColor = Theme.EnteteDouce;
            sous.Text = sousTitre;
            sous.Location = new Point(Theme.Px(88), Theme.Px(50));
            entete.Controls.Add(libelle);
            entete.Controls.Add(sous);
            entete.Controls.Add(etatGeneral);
            entete.Resize += delegate { PlacerPastille(); };
        }

        // Bande « chantier » au bas de l'en-tête de l'atelier : safran et vert en biais.
        private static void DessinerRayures(Graphics g, int largeur, int hauteur)
        {
            int h = Theme.Px(7), pas = Theme.Px(14);
            using (SolidBrush safran = new SolidBrush(Logo.Clair))
            using (SolidBrush sombre = new SolidBrush(Theme.EnteteFond))
            {
                g.FillRectangle(safran, 0, hauteur - h, largeur, h);
                System.Drawing.Drawing2D.SmoothingMode avant = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                for (int x = -h; x < largeur + h; x += pas)
                    g.FillPolygon(sombre, new[] { new Point(x, hauteur), new Point(x + pas / 2, hauteur), new Point(x + pas / 2 + h, hauteur - h),
                        new Point(x + h, hauteur - h) });
                g.SmoothingMode = avant;
            }
        }

        protected void PlacerPastille()
        {
            etatGeneral.Location = new Point(entete.Width - etatGeneral.Width - Theme.Px(24), (entete.Height - etatGeneral.Height) / 2);
        }

        private void ConstruireBarre()
        {
            barre.Dock = DockStyle.Bottom;
            barre.Height = Theme.Px(52);
            barre.BackColor = Theme.Surface;
            barre.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen trait = new Pen(Theme.Trait)) e.Graphics.DrawLine(trait, 0, 0, barre.Width, 0);
            };
            progression.Style = ProgressBarStyle.Marquee;
            progression.MarqueeAnimationSpeed = 30;
            progression.Size = new Size(Theme.Px(110), Theme.Px(10));
            progression.Visible = false;
            message.AutoEllipsis = true;
            message.TextAlign = ContentAlignment.MiddleLeft;
            lienDetails.AutoSize = true;
            lienDetails.Text = "Afficher les détails";
            lienDetails.LinkColor = Theme.Accent;
            lienDetails.ActiveLinkColor = Theme.AccentSurvol;
            lienDetails.VisitedLinkColor = Theme.Accent;
            lienDetails.LinkBehavior = LinkBehavior.HoverUnderline;
            lienDetails.LinkClicked += delegate { BasculerDetails(); };
            barre.Controls.Add(progression);
            barre.Controls.Add(message);
            barre.Controls.Add(lienDetails);
            barre.Resize += delegate { PlacerBarre(); };
            ConstruireAvancement();

            journal.Dock = DockStyle.Bottom;
            journal.Height = Theme.Px(180);
            journal.Multiline = true;
            journal.ReadOnly = true;
            journal.WordWrap = true;
            journal.ScrollBars = ScrollBars.Vertical;
            journal.Font = Theme.Journal;
            journal.BackColor = Theme.Surface;
            journal.ForeColor = Theme.Encre;
            journal.BorderStyle = BorderStyle.None;
            journal.Visible = false;
        }

        private void ConstruirePile()
        {
            defilement.Dock = DockStyle.Fill;
            defilement.AutoScroll = true;
            defilement.BackColor = Theme.Fond;
            pile.FlowDirection = FlowDirection.TopDown;
            pile.WrapContents = false;
            pile.AutoSize = true;
            pile.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            pile.BackColor = Theme.Fond;
            pile.Margin = Padding.Empty;
            pile.Padding = new Padding(0, 0, 0, Theme.Px(8));
            pile.Location = new Point(Theme.Px(24), Theme.Px(20));
            defilement.Controls.Add(pile);
            defilement.Resize += delegate { AjusterLargeur(); };
        }

        private void PlacerBarre()
        {
            int milieu = barre.Height / 2;
            int x = Theme.Px(24);
            if (progression.Visible)
            {
                progression.Location = new Point(x, milieu - progression.Height / 2);
                x += progression.Width + Theme.Px(14);
            }
            if (duree.Visible)
            {
                duree.Location = new Point(x, milieu - duree.Height / 2);
                x += duree.Width + Theme.Px(18);
            }
            lienDetails.Location = new Point(barre.Width - lienDetails.Width - Theme.Px(24), milieu - lienDetails.Height / 2);
            int ligne = message.Font.Height + Theme.Px(6);   // une seule ligne : « … » quand le texte est trop long
            message.SetBounds(x, milieu - ligne / 2, Math.Max(0, lienDetails.Left - x - Theme.Px(16)), ligne);
        }

        // Message de la barre du bas ; le texte complet reste lisible au survol.
        protected void Annoncer(string texte, Ton ton)
        {
            Color fond, encre;
            Theme.Couleurs(ton, out fond, out encre);
            message.ForeColor = ton == Ton.Neutre ? Theme.EncreDouce : encre;
            message.Font = ton == Ton.Neutre ? Theme.Texte : Theme.TexteGras;
            message.Text = texte;
            bulle.SetToolTip(message, texte);
        }

        protected void Patienter(bool actif)
        {
            progression.Visible = actif;
            duree.Visible = actif && avancement != null;
            PlacerBarre();
        }

        protected void Journaliser(string ligne)
        {
            if (journal.TextLength > 200000) journal.Text = journal.Text.Substring(100000);
            journal.AppendText(ligne + Environment.NewLine);
        }

        private void BasculerDetails()
        {
            journal.Visible = !journal.Visible;
            lienDetails.Text = journal.Visible ? "Masquer les détails" : "Afficher les détails";
            PlacerBarre();
            AjusterLargeur();
        }

        // Remplace le contenu de la zone centrale (accueil ou page d'une tâche) et revient en haut.
        protected void Montrer(params Control[] controles)
        {
            pile.SuspendLayout();
            pile.Controls.Clear();
            pile.Controls.AddRange(controles);
            AjusterLargeur();   // avant l'affichage : sinon une barre horizontale reste du premier calcul, textes non coupés
            pile.ResumeLayout();
            defilement.AutoScrollPosition = new Point(0, 0);
            AjusterLargeur();
            pile.SelectNextControl(null, true, true, true, false);
        }

        // Le contenu prend la largeur de la fenêtre (880 px au plus), centré.
        protected void AjusterLargeur()
        {
            int client = defilement.ClientSize.Width;
            int disponible = client - Theme.Px(48) - (defilement.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth);
            int largeur = Math.Max(Theme.Px(420), Math.Min(Theme.Px(880), disponible));
            foreach (Control enfant in pile.Controls)
            {
                ILargeur element = enfant as ILargeur;
                if (element != null) element.AjusterLargeur(largeur);
            }
            pile.Left = Math.Max(Theme.Px(24), (client - largeur) / 2) + defilement.AutoScrollPosition.X;
        }

        // Un seul bouton principal par page : la prochaine chose à faire (aucun si choisi est null).
        protected static void Principal(Bouton choisi, params Bouton[] groupe)
        {
            foreach (Bouton bouton in groupe) bouton.Principal = bouton == choisi;
        }

        protected bool Confirmer(string question)
        {
            return MessageBox.Show(this, question, Nom, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        // Adresse, dossier ou programme : ouvert comme par un double-clic.
        protected void OuvrirLien(string cible)
        {
            try { Process.Start(new ProcessStartInfo(cible) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception)
            {
                Annoncer("Impossible d'ouvrir " + cible + " sur ce PC.", Ton.Alerte);
            }
        }

        protected void Copier(string texte, string confirmation)
        {
            if (string.IsNullOrEmpty(texte)) return;
            try
            {
                Clipboard.SetText(texte);
                Annoncer(confirmation, Ton.Ok);
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                Annoncer("La copie n'a pas fonctionné : réessayez.", Ton.Alerte);
            }
        }
    }
}
