using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Élément de la zone centrale qui suit la largeur de la fenêtre (cartes, choix de l'accueil, intitulé d'une page).
    internal interface ILargeur
    {
        void AjusterLargeur(int largeur);
    }

    // Grand choix de l'écran d'accueil : titre, explication, pastille éventuelle et flèche ; tout le bloc se clique.
    internal sealed class Tuile : Control, ILargeur
    {
        private string description;
        private string signal;
        private Ton tonSignal;
        private bool survol;

        public Tuile(string titre, string description, EventHandler clic)
        {
            this.description = description;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = Theme.Fond;
            Text = titre;
            AccessibleName = titre;
            AccessibleDescription = description;
            AccessibleRole = AccessibleRole.PushButton;
            Margin = new Padding(0, 0, 0, Theme.Px(12));
            Click += clic;
        }

        // Pastille à droite du titre (« En marche », « À faire »…) ; null la cache.
        public void Signaler(string texte, Ton ton)
        {
            if (texte == signal && ton == tonSignal) return;
            signal = texte;
            tonSignal = ton;
            AccessibleDescription = texte == null ? description : texte + ". " + description;
            Invalidate();
        }

        // Titre et explication qui suivent la situation (« Installer l'application », « Terminer la mise à jour »).
        public void Changer(string titre, string explication)
        {
            if (titre == Text && explication == description) return;
            Text = AccessibleName = titre;
            description = explication;
            AccessibleDescription = signal == null ? description : signal + ". " + description;
            if (Width > 0) AjusterLargeur(Width);
            Invalidate();
        }

        public void AjusterLargeur(int largeur)
        {
            Size texte = TextRenderer.MeasureText(description, Theme.Texte, new Size(Interieur(largeur), int.MaxValue),
                TextFormatFlags.WordBreak);
            Size = new Size(largeur, Theme.Px(18) + Theme.Titre.Height + Theme.Px(4) + texte.Height + Theme.Px(18));
        }

        private static int Interieur(int largeur)
        {
            return Math.Max(Theme.Px(120), largeur - Theme.Px(24 + 64));
        }

        protected override void OnMouseEnter(EventArgs e) { survol = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { survol = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys touche)
        {
            return touche == Keys.Enter || touche == Keys.Space || base.IsInputKey(touche);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) return;
            e.Handled = true;
            OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool clavier = Focused && ShowFocusCues;
            bool actif = survol || clavier;
            using (GraphicsPath chemin = Logo.Arrondi(new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f), Theme.Px(10)))
            using (SolidBrush fond = new SolidBrush(actif ? Theme.AccentFond : Theme.Surface))
            using (Pen bord = new Pen(actif ? Theme.Accent : Theme.Trait, clavier ? Theme.Px(2) : 1f))
            {
                g.FillPath(fond, chemin);
                g.DrawPath(bord, chemin);
            }
            int x = Theme.Px(24);
            int y = Theme.Px(18);
            Size titre = TextRenderer.MeasureText(Text, Theme.Titre);
            TextRenderer.DrawText(g, Text, Theme.Titre, new Point(x, y), Theme.Encre, TextFormatFlags.NoPadding);
            if (signal != null) DessinerSignal(g, x + titre.Width + Theme.Px(10), y + titre.Height / 2);
            Rectangle zone = new Rectangle(x, y + Theme.Titre.Height + Theme.Px(4), Interieur(Width), Height);
            TextRenderer.DrawText(g, description, Theme.Texte, zone, Theme.EncreDouce, TextFormatFlags.WordBreak);

            int cx = Width - Theme.Px(34);
            int cy = Height / 2;
            int b = Theme.Px(7);
            using (Pen fleche = new Pen(Theme.Accent, Theme.Px(2)))
            {
                fleche.StartCap = LineCap.Round;
                fleche.EndCap = LineCap.Round;
                g.DrawLines(fleche, new[] { new Point(cx - b / 2, cy - b), new Point(cx + b / 2, cy), new Point(cx - b / 2, cy + b) });
            }
        }

        private void DessinerSignal(Graphics g, int x, int milieu)
        {
            Color fond, encre;
            Theme.Couleurs(tonSignal, out fond, out encre);
            Size taille = TextRenderer.MeasureText(signal, Theme.Petit);
            RectangleF pastille = new RectangleF(x, milieu - (taille.Height + Theme.Px(8)) / 2f, taille.Width + Theme.Px(16),
                taille.Height + Theme.Px(8));
            using (GraphicsPath chemin = Logo.Arrondi(pastille, pastille.Height / 2f))
            using (SolidBrush pinceau = new SolidBrush(fond))
                g.FillPath(pinceau, chemin);
            TextRenderer.DrawText(g, signal, Theme.Petit, Rectangle.Round(pastille), encre,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // Haut d'une page : lien de retour à l'accueil (sauf sur l'accueil), titre et explication.
    internal sealed class Intitule : FlowLayoutPanel, ILargeur
    {
        public Intitule(string titre, string explication, EventHandler retour)
        {
            FlowDirection = FlowDirection.TopDown;
            WrapContents = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = Theme.Fond;
            Margin = new Padding(0, 0, 0, Theme.Px(16));
            Padding = Padding.Empty;
            if (retour != null)
            {
                LinkLabel lien = new LinkLabel();
                lien.AutoSize = true;
                lien.Text = "← Retour à l'accueil";
                lien.LinkColor = Theme.Accent;
                lien.ActiveLinkColor = Theme.AccentSurvol;
                lien.VisitedLinkColor = Theme.Accent;
                lien.LinkBehavior = LinkBehavior.HoverUnderline;
                lien.Margin = new Padding(0, 0, 0, Theme.Px(10));
                lien.LinkClicked += delegate { retour(this, EventArgs.Empty); };
                Controls.Add(lien);
            }
            Controls.Add(Libelle(titre, Theme.GrandTitre, Theme.Encre, Theme.Px(4)));
            if (!string.IsNullOrEmpty(explication)) Controls.Add(Libelle(explication, Theme.Texte, Theme.EncreDouce, 0));
        }

        public void AjusterLargeur(int largeur)
        {
            MinimumSize = new Size(largeur, 0);
            MaximumSize = new Size(largeur, 0);
            foreach (Control enfant in Controls) enfant.MaximumSize = new Size(largeur, 0);
        }

        private static Label Libelle(string texte, Font police, Color couleur, int marge)
        {
            Label libelle = new Label();
            libelle.AutoSize = true;
            libelle.Font = police;
            libelle.ForeColor = couleur;
            libelle.Text = texte;
            libelle.Margin = new Padding(0, 0, 0, marge);
            return libelle;
        }
    }
}
