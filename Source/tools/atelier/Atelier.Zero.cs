using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Carte « Repartir de zéro » : efface toute la base de développement, puis remet les tables et les données de
    // démonstration (sans elles, aucun compte pour se connecter). Ne touche ni au code, ni aux versions des clients.
    internal sealed partial class Atelier
    {
        private Bouton boutonZero;

        private Carte ConstruireZero()
        {
            Carte carte = new Carte(0, "Repartir de zéro");
            carte.AjouterTexte("Efface toute la base de développement : comptes, articles, ventes, factures et tout ce que " +
                "vous y avez saisi. Les données de démonstration sont ensuite remises, comme au premier jour. Le code et les " +
                "versions préparées pour les clients ne sont pas touchés.");
            boutonZero = carte.AjouterBouton("Tout effacer et repartir de zéro", delegate { RepartirDeZero(); });
            return carte;
        }

        private void AppliquerZero(bool connu)
        {
            boutonZero.Enabled = !occupe && connu;
        }

        private void RepartirDeZero()
        {
            DialogResult choix = MessageBox.Show(this, "Toute la base de développement va être effacée : comptes, articles, " +
                "ventes, factures et saisies. Ce n'est pas réversible.\n\nLes données de démonstration seront remises ensuite." +
                "\n\nTout effacer ?", Nom, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (choix != DialogResult.Yes) return;
            // Nom de la base et de l'utilisateur lus dans le conteneur ; « with (force) » coupe les connexions de l'API.
            string effacer = "exec " + Depot.Conteneur + " sh -c \"psql -v ON_ERROR_STOP=1 -U $POSTGRES_USER -d postgres " +
                "-c 'drop database if exists '$POSTGRES_DB' with (force)' -c 'create database '$POSTGRES_DB\"";
            Etape[] etapes =
            {
                new Etape("Démarrage de la base de développement…", Depot.Pnpm("db:up"),
                    "La base de développement ne démarre pas : lancez Docker Desktop, attendez qu'il soit prêt, puis réessayez."),
                new Etape("Effacement de la base de développement…", Depot.Docker(effacer), "L'effacement de la base n'a pas abouti."),
                new Etape("Création des tables…", Depot.Pnpm("--filter @vente-web/api db:deploy"),
                    "La base est vide mais les tables n'ont pas pu être créées."),
                new Etape("Remise des données de démonstration…", Depot.Pnpm("--filter @vente-web/api db:seed"),
                    "Les tables sont créées mais les données de démonstration n'ont pas pu être remises."),
            };
            empreinteComptes = "";
            Lancer("Repartir de zéro", 90, etapes, "Base de développement remise à zéro, avec les données de démonstration. " +
                "Reconnectez-vous dans le navigateur.", null);
        }
    }
}
