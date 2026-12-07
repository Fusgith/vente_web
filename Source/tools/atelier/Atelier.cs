using System;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // « Vente Web — Atelier » : un tableau de bord (essayer l'application, préparer la version d'un client, GitHub),
    // puis les étapes de la tâche choisie, sans terminal. Cadre, cartes et tuiles repris de l'atelier de Process.
    internal sealed partial class Atelier : Cadre
    {
        private readonly Timer minuteur = new Timer();
        private Control[] accueil, pageActive;
        private Tuile tuileEssayer, tuileLivrer, tuileGitHub;

        public Atelier() : base("Vente Web — Atelier", "Vente Web — Atelier",
            "Outil du concepteur, sur ce PC seulement : il ne part jamais chez le client.")
        {
            ConstruireAccueil();
            ConstruireEssai();
            ConstruireGitHub();
            minuteur.Interval = 20000;
            minuteur.Tick += delegate { Rafraichir(); };
            Annoncer("Le lien « Afficher les détails », à droite, montre tout ce que font les outils.", Ton.Neutre);
            Ouvrir(accueil);
        }

        private void ConstruireAccueil()
        {
            tuileEssayer = new Tuile("Essayer l'application", "Lancer Vente Web sur ce PC et l'ouvrir dans le navigateur, " +
                "avec la liste des comptes et leur mot de passe. Un compte bloqué ou oublié se répare ici.",
                delegate { Ouvrir(pageEssai); });
            tuileLivrer = new Tuile("Préparer la version d'un client", "Ouvrir l'outil de distribution dans le navigateur : " +
                "nom et logo du magasin, construction du dossier à installer, clé de licence.", delegate { OuvrirOutil(); });
            tuileGitHub = new Tuile("Sauvegarder sur GitHub", "Envoyer ce qui est enregistré sur ce PC vers le dépôt GitHub.",
                delegate { Ouvrir(pageGitHub); });
            accueil = new Control[]
            {
                new Intitule("Tableau de bord", "Que voulez-vous faire ? Chaque choix ouvre ses étapes, dans l'ordre.", null),
                tuileEssayer, tuileLivrer, tuileGitHub
            };
        }

        // Affiche une page (l'accueil ou une tâche) à la place de la précédente.
        private void Ouvrir(Control[] page)
        {
            pageActive = page;
            Montrer(page);
            Appliquer();
        }

        private void RetourAccueil(object source, EventArgs e)
        {
            Ouvrir(accueil);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // La liste des comptes est refaite une fois la fenêtre affichée (largeur des colonnes juste).
            empreinteComptes = null;
            Appliquer();
            Rafraichir();
            minuteur.Start();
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
                Depot.Interrompre();
            }
            minuteur.Stop();
            ArreterAppliSilencieusement();
            ArreterOutil();
            base.OnFormClosing(e);
        }
    }
}
