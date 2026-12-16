using System.IO;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Page « Sauvegarder sur GitHub » : récupérer ce qui est déjà sur GitHub, puis y envoyer les enregistrements de ce PC.
    internal sealed partial class Atelier
    {
        private Control[] pageGitHub;
        private Carte carteEnvoyer;
        private Label texteSauvegarde, alerteSauvegarde;
        private Bouton boutonEnvoyer;

        private void ConstruireGitHub()
        {
            carteEnvoyer = new Carte(1, "Envoyer sur GitHub");
            texteSauvegarde = carteEnvoyer.AjouterTexte("");
            alerteSauvegarde = carteEnvoyer.AjouterAvertissement(Ton.Alerte);
            boutonEnvoyer = carteEnvoyer.AjouterBouton("Envoyer sur GitHub", delegate { EnvoyerSurGitHub(); });

            pageGitHub = new Control[]
            {
                new Intitule("Sauvegarder sur GitHub", "Seul ce qui est enregistré sur ce PC part sur GitHub. Ce qui y est " +
                    "déjà (envoyé d'un autre PC, par exemple) est récupéré d'abord.", RetourAccueil),
                carteEnvoyer
            };
        }

        private void AppliquerGitHub(EtatAtelier e, bool connu)
        {
            bool aJour = connu && e.Commits == 0;
            if (!connu || e.Commits < 0) carteEnvoyer.Etat.Visible = false;
            else if (aJour) carteEnvoyer.Etat.Afficher("À jour", Ton.Ok);
            else carteEnvoyer.Etat.Afficher(e.Commits + " à envoyer", Ton.Alerte);
            carteEnvoyer.Faite = aJour;
            if (!connu || e.Commits < 0) tuileGitHub.Signaler(null, Ton.Neutre);
            else if (aJour) tuileGitHub.Signaler("À jour", Ton.Ok);
            else tuileGitHub.Signaler(e.Commits + " à envoyer", Ton.Alerte);

            texteSauvegarde.Text = !connu ? "Lecture de l'état…"
                : e.Commits < 0 ? "Impossible de comparer avec GitHub pour l'instant. Le code est enregistré sur ce PC."
                : aJour ? "Tout ce qui est enregistré sur ce PC est aussi sur GitHub."
                : Pluriel(e.Commits, "enregistrement") + " de ce PC pas encore sur GitHub.";
            alerteSauvegarde.Visible = connu && e.Modifies > 0;
            alerteSauvegarde.Text = Pluriel(e.Modifies, "fichier") + " modifié" + (e.Modifies > 1 ? "s" : "") +
                " mais pas encore enregistré" + (e.Modifies > 1 ? "s" : "") + " : " + (e.Modifies > 1 ? "ils" : "il") +
                " ne partir" + (e.Modifies > 1 ? "ont" : "a") + " pas sur GitHub.";
            boutonEnvoyer.Visible = connu && !aJour;
            boutonEnvoyer.Enabled = !occupe;
            Principal(boutonEnvoyer, boutonEnvoyer);
        }

        private void EnvoyerSurGitHub()
        {
            int modifies = etat != null ? etat.Modifies : 0;
            string question = "Envoyer sur GitHub ce qui est enregistré sur ce PC ?" + (modifies > 0
                ? "\n\nLes fichiers modifiés mais pas encore enregistrés (" + modifies + ") ne partiront pas." : "");
            if (!Confirmer(question)) return;
            Etape[] etapes =
            {
                new Etape("Récupération de ce qui est déjà sur GitHub…", Depot.Git("pull --no-rebase --no-edit origin main"),
                    "Ce qui est sur GitHub n'a pas pu être récupéré : vérifiez la connexion à Internet. Si un fichier a été " +
                    "modifié des deux côtés, demandez à l'agent de le régler."),
                new Etape("Envoi sur GitHub…", Depot.Git("push origin main"),
                    "L'envoi sur GitHub n'a pas abouti : vérifiez la connexion à Internet, puis réessayez."),
            };
            Lancer("Envoi sur GitHub", 30, etapes, "Envoyé sur GitHub.", delegate(bool reussi)
            {
                // Une fusion arrêtée en route (même fichier modifié des deux côtés) est annulée : le PC reste comme avant.
                if (!reussi && File.Exists(Path.Combine(Depot.Racine, @".git\MERGE_HEAD")))
                    Execution.Lire(Depot.Git("merge --abort"));
            });
        }

        private static string Pluriel(int nombre, string mot)
        {
            return nombre + " " + mot + (nombre > 1 ? "s" : "");
        }
    }
}
