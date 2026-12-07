using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Avancement estimé d'une opération longue : durée mesurée la dernière fois sur ce PC (une durée par défaut la
    // première fois), recalée à chaque annonce d'étape déjà vue. Approximatif : la barre s'arrête à 95 % avant la fin.
    internal sealed class Avancement
    {
        // Une ligne par mesure : opération, annonce (vide pour la durée totale), secondes depuis le début.
        private static readonly string Fichier = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vente Web",
            "durees-" + Path.GetFileNameWithoutExtension(Application.ExecutablePath) + ".txt");

        private readonly string operation;
        private readonly DateTime debut = DateTime.Now;
        private readonly Dictionary<string, double> precedent;
        private readonly Dictionary<string, double> mesure = new Dictionary<string, double>();
        private readonly bool connu;
        private double total;
        private int pourcent;

        public Avancement(string operation, int secondesParDefaut)
        {
            this.operation = Nettoyer(operation);
            precedent = Lire(this.operation);
            connu = precedent.TryGetValue("", out total);
            if (!connu) total = secondesParDefaut;
        }

        private double Ecoule
        {
            get { return (DateTime.Now - debut).TotalSeconds; }
        }

        // Une étape commence : si elle avait été vue la dernière fois, l'avance ou le retard pris décale la fin prévue.
        public void Jalon(string annonce)
        {
            string cle = Nettoyer(annonce);
            if (cle.Length == 0 || mesure.ContainsKey(cle)) return;
            mesure[cle] = Ecoule;
            double avant;
            if (connu && precedent.TryGetValue(cle, out avant)) total = precedent[""] + Ecoule - avant;
        }

        // Ne recule jamais, même quand une étape plus lente repousse la fin prévue.
        public int Pourcent()
        {
            pourcent = Math.Max(pourcent, (int)Math.Min(95, 100 * Ecoule / Math.Max(1, total)));
            return pourcent;
        }

        public string Texte()
        {
            double reste = total - Ecoule;
            string suite = reste < -30 ? "plus long que prévu"
                : reste < 15 ? "presque fini"
                : reste < 60 ? "reste moins d'une minute"
                : "reste environ " + Math.Ceiling(reste / 60) + " min";
            return Pourcent() + " % · " + suite + (connu ? "" : " (estimation)");
        }

        // Seule une opération réussie sert de référence : un échec s'arrête en route.
        public void Finir(bool reussi)
        {
            if (!reussi) return;
            List<string> lignes = new List<string>();
            try
            {
                if (File.Exists(Fichier))
                {
                    foreach (string ligne in File.ReadAllLines(Fichier, Encoding.UTF8))
                    {
                        if (!ligne.StartsWith(operation + "\t", StringComparison.Ordinal)) lignes.Add(ligne);
                    }
                }
                lignes.Add(Ligne("", Ecoule));
                foreach (KeyValuePair<string, double> jalon in mesure) lignes.Add(Ligne(jalon.Key, jalon.Value));
                Directory.CreateDirectory(Path.GetDirectoryName(Fichier));
                File.WriteAllLines(Fichier, lignes, Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private string Ligne(string annonce, double secondes)
        {
            return operation + "\t" + annonce + "\t" + Math.Round(secondes).ToString(CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, double> Lire(string operation)
        {
            Dictionary<string, double> durees = new Dictionary<string, double>();
            try
            {
                if (!File.Exists(Fichier)) return durees;
                foreach (string ligne in File.ReadAllLines(Fichier, Encoding.UTF8))
                {
                    string[] champs = ligne.Split('\t');
                    double secondes;
                    if (champs.Length == 3 && champs[0] == operation &&
                        double.TryParse(champs[2], NumberStyles.Float, CultureInfo.InvariantCulture, out secondes))
                    {
                        durees[champs[1]] = secondes;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return durees;
        }

        private static string Nettoyer(string texte)
        {
            return (texte ?? "").Replace('\t', ' ').Trim();
        }
    }

    // Partie du cadre qui montre l'avancement : barre remplie et temps restant, mis à jour chaque seconde.
    internal partial class Cadre
    {
        private readonly Label duree = new Label();
        private readonly Timer horloge = new Timer();
        private Avancement avancement;

        private void ConstruireAvancement()
        {
            duree.AutoSize = true;
            duree.ForeColor = Theme.EncreDouce;
            duree.Visible = false;
            barre.Controls.Add(duree);
            horloge.Interval = 1000;
            horloge.Tick += delegate { Avancer(); };
        }

        // secondesParDefaut : durée annoncée tant que l'opération n'a jamais été mesurée sur ce PC.
        protected void Commencer(string operation, int secondesParDefaut)
        {
            avancement = new Avancement(operation, secondesParDefaut);
            progression.Style = ProgressBarStyle.Continuous;
            progression.Width = Theme.Px(160);
            horloge.Start();
            Avancer();
        }

        // Une annonce de l'opération en cours (début d'une étape) recale l'estimation.
        protected void Jalonner(string annonce)
        {
            if (avancement != null) avancement.Jalon(annonce);
        }

        protected void Finir(bool reussi)
        {
            if (avancement == null) return;
            avancement.Finir(reussi);
            avancement = null;
            horloge.Stop();
            progression.Style = ProgressBarStyle.Marquee;
            progression.Width = Theme.Px(110);
            duree.Visible = false;
            PlacerBarre();
        }

        private void Avancer()
        {
            if (avancement == null || IsDisposed) return;
            progression.Value = avancement.Pourcent();
            duree.Text = avancement.Texte();
            duree.Visible = progression.Visible;
            PlacerBarre();
        }
    }
}
