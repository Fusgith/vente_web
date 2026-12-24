using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Page « Installer l'application » : le nom du premier admin, l'installation, puis l'application qui s'ouvre (H95). Une mise à jour
    // ou une réinstallation se termine seule, sans clic (T-116, H90).
    internal sealed partial class Magasin
    {
        private Carte carteAdmin, carteInstaller, carteNoter;
        private TextBox nomAdmin;
        private Label texteInstaller, avertInstaller, motCoffre;
        private Bouton boutonInstaller;
        private bool secretsAffiches;
        private bool premiereOuverture;      // le compte vient d'être créé : ouvrir l'application dès qu'elle répond
        private bool installationDemandee;   // ouverte par « … - Installation (date).exe » : ses services sont arrêtés, à finir
        private bool finitionTentee;         // une seule finition automatique par ouverture

        private void ConstruireInstaller()
        {
            carteAdmin = new Carte(0, "Le premier compte administrateur");
            carteAdmin.AjouterTexte("La personne qui créera les autres comptes. Son identifiant sera « admin ». À la fin, l'application s'ouvre " +
                "et lui demande de créer son mot de passe.");
            carteAdmin.AjouterTexte("Son nom complet");
            nomAdmin = Champ(carteAdmin, "Nom complet");

            carteInstaller = new Carte(0, "Installation");
            texteInstaller = carteInstaller.AjouterTexte("");
            avertInstaller = carteInstaller.AjouterAvertissement(Ton.Critique);
            avertInstaller.Text = "Un problème empêche l'installation. Il est expliqué dans « Réparer un problème ».";
            boutonInstaller = carteInstaller.AjouterBouton("Installer", delegate { Installer(false); });
            boutonInstaller.Principal = true;

            carteNoter = new Carte(0, "À noter maintenant");
            carteNoter.AjouterTexte("Ce qui suit ne sera plus affiché.");
            carteNoter.AjouterTexte("Mot de passe des sauvegardes chiffrées (coffre OVH). Gardez-le dans une enveloppe scellée hors du " +
                "magasin : sans lui, ces sauvegardes sont illisibles.");
            motCoffre = carteNoter.AjouterValeur();
            carteNoter.AjouterBouton("Copier le mot de passe", delegate { Copier(motCoffre.Text, "Mot de passe copié."); });
            carteNoter.AjouterBouton("C'est noté", delegate { OublierSecrets(); });
            pageInstaller = new Control[]
            {
                new Intitule("Installer l'application", "Tout est fourni : rien à télécharger. Comptez 3 à 5 minutes, sans éteindre ce PC. " +
                    "Les ventes déjà enregistrées sont toujours gardées.", RetourAccueil), carteNoter, carteAdmin, carteInstaller
            };
        }

        private static TextBox Champ(Carte carte, string nom)
        {
            TextBox champ = new TextBox();
            champ.Font = Theme.Texte;
            champ.Width = Theme.Px(320);
            champ.MaxLength = 64;
            champ.AccessibleName = nom;
            champ.Margin = new Padding(0, 0, 0, Theme.Px(12));
            carte.Contenu.Controls.Add(champ);
            return champ;
        }

        // auto : finition d'une mise à jour ou d'une réinstallation, sans question (l'application est déjà arrêtée).
        private void Installer(bool auto)
        {
            string nom = nomAdmin.Text.Trim();
            bool premier = !etat.AdminCree;
            if (premier && !Regex.IsMatch(nom, @"^[^""\\]+$"))
            {
                Annoncer("Écrivez d'abord le nom complet de l'administrateur.", Ton.Alerte);
                nomAdmin.Focus();
                return;
            }
            if (etat.Installe && !auto && !Confirmer("L'application sera arrêtée quelques minutes : prévenez les vendeurs et la caisse. La base est " +
                "sauvegardée avant toute modification.\n\nContinuer ?")) return;
            finitionTentee = true; // une installation, même lancée à la main, vaut la finition de cette ouverture
            ProcessStartInfo commande = Serveur.Script("installer.ps1", "");
            commande.EnvironmentVariables["VW_ADMIN_NAME"] = nom;
            Lancer(etat.Installe ? "Mise à jour" : "Installation", 240, new[] { new Etape("Préparation", commande,
                "L'installation n'a pas abouti. Elle peut être relancée sans rien perdre.") }, null, delegate(bool ok)
                {
                    if (ok) reparationsCoupees = false;
                    premiereOuverture = ok && premier;
                    Verifier();
                });
        }

        // La première installation finit dans l'application, sur la création du mot de passe de l'admin (H95).
        private void OuvrirPremiereFois()
        {
            if (!premiereOuverture || occupe || etat == null || !etat.EnMarche || !etat.AdminCree) return;
            premiereOuverture = false;
            Annoncer("L'application s'ouvre dans le navigateur : créez-y le mot de passe de l'administrateur (identifiant : admin).", Ton.Ok);
            OuvrirDehors(etat.AdresseIci);
        }

        // Termine seule ce que le fichier « … - Installation (date).exe » a commencé (H90) : il a posé les fichiers et arrêté l'application ;
        // base, services et redémarrage suivent ici sans clic. Aussi pour une mise à jour interrompue (fichiers plus récents que la
        // version installée). Jamais sans le premier compte admin (il faut son nom), ni avec un problème bloquant.
        private void Finir()
        {
            if (finitionTentee || etat == null || controles == null || verification || occupe || !etat.Installe || !etat.AdminCree) return;
            if (!installationDemandee && etat.VersionInstallee == version) return;
            if (Verification.Pire(controles) == Ton.Critique) return;
            // Arrêtée exprès par « Arrêter » : on ne la relance pas sans qu'on le demande (H89).
            if (!installationDemandee && File.Exists(Path.Combine(Serveur.Donnees, "arret-volontaire"))) return;
            finitionTentee = true;
            Annoncer(etat.VersionInstallee == version ? "Remise en marche de l'application…" : "Fin de la mise à jour vers la version " +
                version + "…", Ton.Info);
            Installer(true);
        }

        // Mot de passe des sauvegardes émis par installer.ps1 : montré dans la carte, jamais dans les détails.
        protected override bool Intercepter(string ligne)
        {
            Match m = Regex.Match(ligne, "^::Secret-coffre::(.+)$");
            if (!m.Success) return false;
            motCoffre.Text = m.Groups[1].Value.Trim();
            secretsAffiches = true;
            Appliquer();
            return true;
        }

        private void OublierSecrets()
        {
            motCoffre.Text = "";
            secretsAffiches = false;
            Appliquer();
        }

        private void AppliquerInstaller(EtatMagasin e, bool connu)
        {
            bool meme = e.Installe && e.VersionInstallee == version;
            bool bloque = controles != null && Verification.Pire(controles) == Ton.Critique;
            string situation = !connu ? "Lecture…" : !e.Installe ? "À faire" : meme ? "À jour" : "À terminer";
            Ton ton = !connu ? Ton.Neutre : meme ? Ton.Ok : Ton.Info;
            tuileInstaller.Visible = connu && !meme;   // rien à installer : le choix disparaît de l'accueil
            if (!e.Installe) tuileInstaller.Changer("Installer l'application", "À faire une seule fois, sur le PC qui servira de serveur " +
                "au magasin. Comptez 3 à 5 minutes.");
            else tuileInstaller.Changer("Terminer la mise à jour", "Les fichiers de la version " + version + " sont arrivés ; il reste à " +
                "mettre la base à jour. Les ventes sont gardées. Comptez 3 à 5 minutes.");
            tuileInstaller.Signaler(situation, ton);
            carteInstaller.Etat.Afficher(situation, ton);
            carteAdmin.Visible = connu && !e.AdminCree;
            nomAdmin.Enabled = !occupe;
            texteInstaller.Text = !e.Installe ? "Installe la version " + version + " sur ce PC, qui devient le serveur du magasin. Il doit rester " +
                "allumé pendant les ventes." : meme ? "La version " + version + " est déjà installée. La réinstaller répare l'application ; " +
                "les données restent." : "Version installée : " + (e.VersionInstallee ?? "inconnue") + ". Version de ce dossier : " + version +
                ". Les données restent, et la base est sauvegardée avant.";
            boutonInstaller.Text = !e.Installe ? "Installer" : meme ? "Réinstaller" : "Mettre à jour";
            avertInstaller.Visible = bloque;
            boutonInstaller.Enabled = connu && controles != null && !verification && !bloque && !occupe;
            carteNoter.Visible = secretsAffiches;
        }
    }
}
