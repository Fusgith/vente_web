using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Une étape d'une tâche : numéro (coche verte une fois faite), titre, pastille d'état, textes, puis boutons.
    // Numéro 0 : carte sans numéro, pour des cas au choix plutôt qu'une suite d'étapes.
    internal sealed class Carte : TableLayoutPanel, ILargeur
    {
        public readonly Pastille Etat = new Pastille();
        public readonly FlowLayoutPanel Contenu = Zone(FlowDirection.TopDown);
        public readonly FlowLayoutPanel Boutons = Zone(FlowDirection.LeftToRight);
        private readonly FlowLayoutPanel entete = Zone(FlowDirection.LeftToRight);
        private readonly int numero;
        private bool faite;

        public Carte(int numero, string titre)
        {
            this.numero = numero;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Fond;
            Padding = new Padding(Theme.Px(20), Theme.Px(18), Theme.Px(20), Theme.Px(12));
            Margin = new Padding(0, 0, 0, Theme.Px(16));
            ColumnCount = 2;
            RowCount = 3;
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Marge()));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < RowCount; i++) RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label libelle = new Label();
            libelle.AutoSize = true;
            libelle.Font = Theme.Titre;
            libelle.ForeColor = Theme.Encre;
            libelle.Text = titre;
            libelle.Margin = new Padding(0, 0, Theme.Px(12), Theme.Px(8));
            entete.Controls.Add(libelle);
            entete.Controls.Add(Etat);
            Contenu.WrapContents = false;
            Controls.Add(entete, 1, 0);
            Controls.Add(Contenu, 1, 1);
            Controls.Add(Boutons, 1, 2);
        }

        // Étape faite : le numéro laisse place à une coche verte.
        public bool Faite
        {
            get { return faite; }
            set
            {
                if (faite == value) return;
                faite = value;
                Invalidate();
            }
        }

        private int Marge()
        {
            return numero > 0 ? Theme.Px(48) : 0;
        }

        public Label AjouterTexte(string texte)
        {
            Label libelle = new Label();
            libelle.AutoSize = true;
            libelle.Font = Theme.Texte;
            libelle.ForeColor = Theme.EncreDouce;
            libelle.Text = texte;
            libelle.Margin = new Padding(0, 0, 0, Theme.Px(10));
            Contenu.Controls.Add(libelle);
            return libelle;
        }

        // Valeur à recopier (identifiant, mot de passe) : chiffres et lettres faciles à distinguer.
        public Label AjouterValeur()
        {
            Label libelle = AjouterTexte("");
            libelle.Font = Theme.Code;
            libelle.ForeColor = Theme.Encre;
            libelle.Margin = new Padding(0, 0, 0, Theme.Px(6));
            return libelle;
        }

        public Label AjouterGrand()
        {
            Label libelle = AjouterTexte("");
            libelle.Font = Theme.Adresse;
            libelle.ForeColor = Theme.Accent;
            return libelle;
        }

        public Label AjouterAvertissement(Ton ton)
        {
            Label libelle = AjouterTexte("");
            Color fond, encre;
            Theme.Couleurs(ton, out fond, out encre);
            libelle.BackColor = fond;
            libelle.ForeColor = encre;
            libelle.Padding = new Padding(Theme.Px(10), Theme.Px(8), Theme.Px(10), Theme.Px(8));
            libelle.Visible = false;
            return libelle;
        }

        public Bouton AjouterBouton(string texte, EventHandler clic)
        {
            Bouton bouton = new Bouton(texte);
            bouton.Click += clic;
            Boutons.Controls.Add(bouton);
            return bouton;
        }

        // Largeur imposée par la fenêtre ; les textes passent à la ligne à l'intérieur.
        public void AjusterLargeur(int largeur)
        {
            MinimumSize = new Size(largeur, 0);
            MaximumSize = new Size(largeur, 0);
            int interieur = Math.Max(Theme.Px(120), largeur - Padding.Horizontal - Marge());
            Size limite = new Size(interieur, 0);
            entete.MaximumSize = limite;
            Contenu.MaximumSize = limite;
            Boutons.MaximumSize = limite;
            Contenu.MinimumSize = limite;   // sinon la rangée de boutons, quand elle est la plus large, compte pour deux lignes
            // Une liste déroulante limitée en largeur compte pour zéro en hauteur : le champ suivant passerait dessus.
            foreach (Control enfant in Contenu.Controls)
                if (!(enfant is ComboBox)) enfant.MaximumSize = limite;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath chemin = Logo.Arrondi(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Px(10)))
            using (SolidBrush blanc = new SolidBrush(Theme.Surface))
            using (Pen bord = new Pen(Theme.Trait))
            {
                g.FillPath(blanc, chemin);
                g.DrawPath(bord, chemin);
            }
            if (numero <= 0) return;
            int d = Theme.Px(32);
            Rectangle rond = new Rectangle(Padding.Left, Padding.Top - Theme.Px(2), d, d);
            using (SolidBrush fond = new SolidBrush(faite ? Theme.OkFond : Theme.AccentFond)) g.FillEllipse(fond, rond);
            if (!faite)
            {
                TextRenderer.DrawText(g, numero.ToString(), Theme.TexteGras, rond, Theme.Accent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                return;
            }
            float u = d / 32f;
            using (Pen coche = new Pen(Theme.Ok, Theme.Px(3)))
            {
                coche.StartCap = LineCap.Round;
                coche.EndCap = LineCap.Round;
                coche.LineJoin = LineJoin.Round;
                g.DrawLines(coche, new[] { new PointF(rond.X + 9 * u, rond.Y + 16.5f * u), new PointF(rond.X + 14 * u, rond.Y + 21.5f * u),
                    new PointF(rond.X + 23 * u, rond.Y + 11 * u) });
            }
        }

        private static FlowLayoutPanel Zone(FlowDirection sens)
        {
            FlowLayoutPanel zone = new FlowLayoutPanel();
            zone.FlowDirection = sens;
            zone.AutoSize = true;
            zone.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            zone.WrapContents = true;
            zone.Margin = Padding.Empty;
            zone.Padding = Padding.Empty;
            zone.BackColor = Theme.Surface;
            return zone;
        }
    }
}
