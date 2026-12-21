using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    internal enum Ton { Neutre, Info, Ok, Alerte, Critique }

    // Charte de Vente Web (apps/web/src/index.css) : encre, indigo, safran, coton.
    internal static class Theme
    {
        public static Color Fond = Rvb(0xf1f3f6);
        public static Color Surface = Rvb(0xffffff);
        public static Color Encre = Rvb(0x1b1e3f);
        public static Color EncreDouce = Rvb(0x5b6178);
        public static Color Trait = Rvb(0xd3d8e3);
        public static Color Accent = Rvb(0x2b3a92);
        public static Color AccentSurvol = Rvb(0x1f2b70);
        public static Color AccentFond = Rvb(0xe7eaf7);
        public static Color Ok = Rvb(0x27500a);
        public static Color OkFond = Rvb(0xeaf3de);
        public static Color Alerte = Rvb(0x633806);
        public static Color AlerteFond = Rvb(0xfff2cc);
        public static Color Critique = Rvb(0xb42318);
        public static Color CritiqueFond = Rvb(0xfcebeb);
        // En-tête sombre (encre) : la fenêtre ne se confond pas avec l'application elle-même.
        public static Color EnteteFond = Rvb(0x1b1e3f);
        public static Color EnteteEncre = Rvb(0xffffff);
        public static Color EnteteDouce = Rvb(0xc9cde3);
        public static Color EnteteTrait = Rvb(0x1b1e3f);
        public static bool Rayures;   // bande safran à rayures sous l'en-tête : la marque de l'atelier

        // « Gestion du magasin », chez le client : en-tête clair à liseré indigo, comme l'application (T-115).
        public static void Magasin()
        {
            EnteteFond = Surface;
            EnteteEncre = Encre;
            EnteteDouce = EncreDouce;
            EnteteTrait = Accent;
        }

        // L'atelier du concepteur ne ressemble pas à « Gestion du magasin », qui garde la charte (T-115) : vert d'atelier,
        // bande à rayures. À appeler avant de créer la première fenêtre.
        public static void Atelier()
        {
            Fond = Rvb(0xedf1ee);
            Trait = Rvb(0xcdd8d2);
            Accent = Rvb(0x1d6b57);
            AccentSurvol = Rvb(0x134d3e);
            AccentFond = Rvb(0xdfede7);
            EnteteFond = Rvb(0x163c34);
            EnteteDouce = Rvb(0xb7d1c6);
            EnteteTrait = Rvb(0x163c34);
            Rayures = true;
        }

        public static readonly Font Texte = new Font("Segoe UI", 10f);
        public static readonly Font TexteGras = new Font("Segoe UI Semibold", 10f);
        public static readonly Font Petit = new Font("Segoe UI Semibold", 9f);
        public static readonly Font Titre = new Font("Segoe UI Semibold", 13f);
        public static readonly Font GrandTitre = new Font("Segoe UI Semibold", 15f);
        public static readonly Font Adresse = new Font("Segoe UI Semibold", 20f);
        public static readonly Font Code = new Font("Consolas", 12f);
        public static readonly Font Journal = new Font("Consolas", 9f);

        // Rapport entre la résolution de l'écran et 96 ppp (125 % donne 1,25) : les tailles en pixels sont données à 100 %.
        public static float Echelle = 1f;

        public static int Px(int valeur)
        {
            return (int)(valeur * Echelle + 0.5f);
        }

        public static void Couleurs(Ton ton, out Color fond, out Color encre)
        {
            switch (ton)
            {
                case Ton.Info: fond = AccentFond; encre = Accent; break;
                case Ton.Ok: fond = OkFond; encre = Ok; break;
                case Ton.Alerte: fond = AlerteFond; encre = Alerte; break;
                case Ton.Critique: fond = CritiqueFond; encre = Critique; break;
                default: fond = Trait; encre = EncreDouce; break;
            }
        }


        private static Color Rvb(int valeur)
        {
            return Color.FromArgb(255, (valeur >> 16) & 0xff, (valeur >> 8) & 0xff, valeur & 0xff);
        }
    }

    // Bouton de la charte : principal (fond bleu, un seul visible à la fois) ou contour (fond blanc, bord bleu).
    internal sealed class Bouton : Button
    {
        private bool principal;

        public Bouton(string texte)
        {
            Text = texte;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FlatStyle = FlatStyle.Flat;
            Font = Theme.TexteGras;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            Padding = new Padding(Theme.Px(10), Theme.Px(4), Theme.Px(10), Theme.Px(4));
            Margin = new Padding(0, 0, Theme.Px(8), Theme.Px(8));
            MinimumSize = new Size(0, Theme.Px(38));
            FlatAppearance.BorderSize = 1;
            Peindre();
        }

        public bool Principal
        {
            get { return principal; }
            set { principal = value; Peindre(); }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Peindre();
        }

        private void Peindre()
        {
            if (!Enabled)
            {
                BackColor = Theme.Fond;
                FlatAppearance.BorderColor = Theme.Trait;
                return;
            }
            BackColor = principal ? Theme.Accent : Theme.Surface;
            ForeColor = principal ? Theme.Surface : Theme.Accent;
            FlatAppearance.BorderColor = Theme.Accent;
            FlatAppearance.MouseOverBackColor = principal ? Theme.AccentSurvol : Theme.AccentFond;
            FlatAppearance.MouseDownBackColor = principal ? Theme.AccentSurvol : Theme.AccentFond;
        }
    }

    // Pastille d'état (« En marche », « À faire »…) : fond et texte selon le ton.
    internal sealed class Pastille : Control
    {
        private Ton ton = Ton.Neutre;

        public Pastille()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent;
            Font = Theme.Petit;
            Margin = new Padding(0, Theme.Px(3), 0, Theme.Px(6));
            Visible = false;
        }

        public void Afficher(string texte, Ton nouveauTon)
        {
            if (Visible && texte == Text && nouveauTon == ton) return;
            Text = texte;
            AccessibleName = texte;
            ton = nouveauTon;
            Size taille = TextRenderer.MeasureText(texte, Font);
            Size = new Size(taille.Width + Theme.Px(16), taille.Height + Theme.Px(8));
            Visible = true;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color fond, encre;
            Theme.Couleurs(ton, out fond, out encre);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath chemin = Logo.Arrondi(new RectangleF(0, 0, Width - 1, Height - 1), (Height - 1) / 2f))
            using (SolidBrush pinceau = new SolidBrush(fond))
                e.Graphics.FillPath(pinceau, chemin);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, encre,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
