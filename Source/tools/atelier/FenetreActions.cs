using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Une étape d'une opération : sa commande, ce qu'on annonce avant, ce qu'on dit si elle échoue.
    internal sealed class Etape
    {
        public readonly string Annonce;
        public readonly ProcessStartInfo Commande;
        public readonly string Echec;

        public Etape(string annonce, ProcessStartInfo commande, string echec)
        {
            Annonce = annonce;
            Commande = commande;
            Echec = echec;
        }
    }

    // Fenêtre dont les boutons lancent des commandes sans fenêtre et suivent leurs messages dans la barre du bas.
    internal abstract class FenetreActions : Cadre
    {
        protected bool occupe;
        private string enCours = "";
        private string derniereErreur;
        private string echecEtape;

        protected FenetreActions(string nom, string titre, string sousTitre) : base(nom, titre, sousTitre)
        {
        }

        // Met les pages à jour d'après le dernier état lu.
        protected abstract void Appliquer();

        // Relit l'état de ce PC, puis met les pages à jour.
        protected abstract void Rafraichir();

        // Ligne à ne montrer nulle part ailleurs (mot de passe) : true si la fenêtre s'en est chargée.
        protected virtual bool Intercepter(string ligne)
        {
            return false;
        }

        // Lance les étapes l'une après l'autre ; s'arrête à la première qui échoue. duree : secondes annoncées tant que
        // l'opération n'a jamais été mesurée sur ce PC. reussite : message final (sinon, le dernier message reste affiché).
        // Vrai pour une opération que personne n'a demandée (réparation automatique, T-114) : un échec s'affiche dans la
        // fenêtre, sans boîte de dialogue à chaque ouverture.
        protected bool sansAlerte;

        protected void Lancer(string titre, int duree, Etape[] etapes, string reussite, Action<bool> fin)
        {
            if (occupe) return;
            occupe = true;
            enCours = titre;
            derniereErreur = null;
            echecEtape = null;
            Journaliser("");
            Journaliser("=== " + titre + " (" + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + ") ===");
            Annoncer(titre + "…", Ton.Info);
            Commencer(titre, duree);
            Appliquer();
            Task.Run(delegate
            {
                foreach (Etape etape in etapes)
                {
                    Recevoir("::Cyan::" + etape.Annonce);
                    if (Executer(etape) == 0) continue;
                    echecEtape = etape.Echec;
                    return false;
                }
                return true;
            }).ContinueWith(delegate(Task<bool> t) { Terminer(t, reussite, fin); }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private int Executer(Etape etape)
        {
            try
            {
                return Execution.Executer(etape.Commande, Recevoir);
            }
            catch (Win32Exception erreur)
            {
                Recevoir("Lancement impossible : " + erreur.Message);
                return -1;
            }
        }

        // Appelé depuis le fil de lecture : la ligne est traitée par la fenêtre.
        private void Recevoir(string ligne)
        {
            try
            {
                if (!IsDisposed) BeginInvoke(new Action<string>(TraiterLigne), ligne);
            }
            catch (InvalidOperationException) { }
        }

        // « ::Couleur::texte » ou « ✔ texte » : message à montrer ; les autres lignes vont seulement dans les détails.
        private void TraiterLigne(string ligne)
        {
            if (Intercepter(ligne)) return;
            string couleur, texte;
            bool annonce = Execution.Decouper(Execution.Masquer(ligne), out couleur, out texte);
            Journaliser(texte);
            texte = texte.Trim();
            if (!annonce || texte.Length == 0) return;
            if (couleur == "Red") derniereErreur = texte;
            Jalonner(texte);
            Annoncer(texte, TonDe(couleur));
        }

        private void Terminer(Task<bool> tache, string reussite, Action<bool> fin)
        {
            if (IsDisposed) return;
            bool reussi = !tache.IsFaulted && tache.Result;
            if (tache.IsFaulted) Journaliser(tache.Exception.GetBaseException().Message);
            occupe = false;
            Finir(reussi);
            if (!reussi) derniereErreur = derniereErreur ?? echecEtape ?? (enCours + " : l'opération n'a pas abouti.");
            if (reussi && reussite != null) Annoncer(reussite, Ton.Ok);
            if (!reussi) Annoncer(derniereErreur, Ton.Critique);
            if (fin != null) fin(reussi);
            Appliquer();
            Rafraichir();
            bool alerter = !sansAlerte;
            sansAlerte = false;
            if (!reussi && alerter)
            {
                MessageBox.Show(this, derniereErreur + "\n\nLe lien « Afficher les détails », en bas de la fenêtre, montre ce " +
                    "qui s'est passé.", Nom, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (occupe && e.CloseReason == CloseReason.UserClosing)
            {
                DialogResult choix = MessageBox.Show(this, "Une opération est en cours : " + enCours.ToLowerInvariant() +
                    ".\n\nFermer quand même ? Elle sera interrompue.", Nom, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (choix != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
                Execution.Interrompre();
            }
            base.OnFormClosing(e);
        }

        protected static Ton TonDe(string couleur)
        {
            switch (couleur)
            {
                case "Green": return Ton.Ok;
                case "Yellow": return Ton.Alerte;
                case "Red": return Ton.Critique;
                case "Cyan": return Ton.Info;
                default: return Ton.Neutre;
            }
        }
    }
}
