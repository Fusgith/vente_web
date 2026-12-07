using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace VenteWebAtelier
{
    // Icône de Vente Web (apps/web/public/icons/icon.svg) : lamba indigo, bordure safran, champ blanc et un brin de riz
    // indigo. Aussi compilée par construire-atelier.ps1 pour produire l'icône de l'exécutable.
    public static class Logo
    {
        public static Color Fond = Color.FromArgb(0x2B, 0x3A, 0x92);
        public static Color Clair = Color.FromArgb(0xF5, 0xB3, 0x01);

        public static void Dessiner(Graphics g, RectangleF zone)
        {
            float k = zone.Width / 96f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush indigo = new SolidBrush(Fond))
            using (SolidBrush safran = new SolidBrush(Clair))
            using (SolidBrush blanc = new SolidBrush(Color.White))
            {
                Remplir(g, indigo, zone, k, 0, 0, 96, 96, 22);
                Remplir(g, safran, zone, k, 8, 8, 80, 70, 12);
                Remplir(g, blanc, zone, k, 16, 16, 64, 54, 6);
                Grain(g, indigo, zone, k, 48f, 30f, 90f);
                Grain(g, indigo, zone, k, 39.5f, 45f, 58f);
                Grain(g, indigo, zone, k, 56.5f, 45f, -58f);
                Remplir(g, safran, zone, k, 28, 84, 40, 4, 2);
            }
            using (Pen tige = new Pen(Fond, 3f * k))
            {
                tige.StartCap = LineCap.Round;
                tige.EndCap = LineCap.Round;
                g.DrawLine(tige, zone.X + 48f * k, zone.Y + 42f * k, zone.X + 48f * k, zone.Y + 61f * k);
            }
        }

        private static void Remplir(Graphics g, Brush b, RectangleF z, float k, float x, float y, float l, float h, float r)
        {
            using (GraphicsPath chemin = Arrondi(new RectangleF(z.X + x * k, z.Y + y * k, l * k, h * k), r * k))
                g.FillPath(b, chemin);
        }

        // Grain de riz : ellipse 18 × 7,6 centrée en (cx, cy), tournée de « angle » degrés.
        private static void Grain(Graphics g, Brush b, RectangleF z, float k, float cx, float cy, float angle)
        {
            GraphicsState avant = g.Save();
            g.TranslateTransform(z.X + cx * k, z.Y + cy * k);
            g.RotateTransform(angle);
            g.FillEllipse(b, -9f * k, -3.8f * k, 18f * k, 7.6f * k);
            g.Restore(avant);
        }

        public static GraphicsPath Arrondi(RectangleF r, float rayon)
        {
            float d = rayon * 2f;
            GraphicsPath chemin = new GraphicsPath();
            chemin.AddArc(r.X, r.Y, d, d, 180, 90);
            chemin.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            chemin.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            chemin.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            chemin.CloseFigure();
            return chemin;
        }

        public static Bitmap Rendu(int taille)
        {
            Bitmap image = new Bitmap(taille, taille, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(image))
            {
                g.Clear(Color.Transparent);
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                Dessiner(g, new RectangleF(0, 0, taille, taille));
            }
            return image;
        }

        // Fichier .ico : 16, 32 et 48 px en bitmap 32 bits, 256 px en PNG.
        public static byte[] Ico()
        {
            int[] tailles = { 16, 32, 48, 256 };
            byte[][] donnees = new byte[tailles.Length][];
            for (int i = 0; i < tailles.Length; i++) donnees[i] = tailles[i] == 256 ? Png(256) : Dib(tailles[i]);
            using (MemoryStream flux = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(flux))
            {
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)tailles.Length);
                int position = 6 + 16 * tailles.Length;
                for (int i = 0; i < tailles.Length; i++)
                {
                    w.Write((byte)(tailles[i] % 256));
                    w.Write((byte)(tailles[i] % 256));
                    w.Write((byte)0);
                    w.Write((byte)0);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(donnees[i].Length);
                    w.Write(position);
                    position += donnees[i].Length;
                }
                foreach (byte[] d in donnees) w.Write(d);
                w.Flush();
                return flux.ToArray();
            }
        }

        private static byte[] Png(int taille)
        {
            using (Bitmap image = Rendu(taille))
            using (MemoryStream flux = new MemoryStream())
            {
                image.Save(flux, ImageFormat.Png);
                return flux.ToArray();
            }
        }

        // Bitmap d'icône : en-tête, pixels BGRA de bas en haut, puis masque de transparence (vide : l'alpha suffit).
        private static byte[] Dib(int taille)
        {
            using (Bitmap image = Rendu(taille))
            using (MemoryStream flux = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(flux))
            {
                int masque = ((taille + 31) / 32) * 4 * taille;
                w.Write(40);
                w.Write(taille);
                w.Write(taille * 2);
                w.Write((short)1);
                w.Write((short)32);
                w.Write(0);
                w.Write(taille * taille * 4 + masque);
                w.Write(0);
                w.Write(0);
                w.Write(0);
                w.Write(0);
                for (int y = taille - 1; y >= 0; y--)
                {
                    for (int x = 0; x < taille; x++)
                    {
                        Color c = image.GetPixel(x, y);
                        w.Write(c.B);
                        w.Write(c.G);
                        w.Write(c.R);
                        w.Write(c.A);
                    }
                }
                w.Write(new byte[masque]);
                w.Flush();
                return flux.ToArray();
            }
        }
    }
}
