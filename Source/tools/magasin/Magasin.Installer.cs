using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Page « Installer ou mettre à jour » : le premier compte admin, l'installation, puis les mots de passe à noter.
    internal sealed partial class Magasin
    {
        private Carte carteAdmin, carteInstaller, carteNoter;
        private TextBox identifiant, nomAdmin;
        private Label texteInstaller, avertInstaller, motAdmin, titreCoffre, motCoffre;
        private Bouton boutonInstaller, copierAdmin, copierCoffre;
        private string secretAdmin;
        private bool secretsAffiches;

        private void ConstruireInstaller()
        {
            carteAdmin = new Carte(0, "Le premier compte administrateur");
            carteAdmin.AjouterTexte("La personne qui créera les autres comptes. Son mot de passe provisoire s'affichera ici à la fin.");
            carteAdmin.AjouterTexte("Identifiant, sans espace (exemple : admin)");
            identifiant = Champ(carteAdmin, "Identifiant");
            carteAdmin.AjouterTexte("Nom complet");
            nomAdmin = Champ(carteAdmin, "Nom complet");

            carteInstaller = new Carte(0, "Installation");
            texteInstaller = carteInstaller.AjouterTexte("");
            avertInstaller = carteInstaller.AjouterAvertissement(Ton.Critique);
            avertInstaller.Text = "Un problème empêche l'installation. Il est expliqué dans « Vérifier ce PC ».";
            boutonInstaller = carteInstaller.AjouterBouton("Installer", delegate { Installer(); });
            boutonInstaller.Principal = true;

            carteNoter = new Carte(0, "À noter maintenant");
            carteNoter.AjouterTexte("Ce qui suit ne sera plus affiché.");
            motAdmin = carteNoter.AjouterValeur();
            titreCoffre = carteNoter.AjouterTexte("Mot de passe des sauvegardes chiffrées (coffre OVH). Gardez-le dans une enveloppe scellée hors du " +
                "magasin : sans lui, ces sauvegardes sont illisibles.");
            motCoffre = carteNoter.AjouterValeur();
            copierAdmin = carteNoter.AjouterBouton("Copier le mot de passe de l'admin", delegate { Copier(secretAdmin, "Mot de passe copié."); });
            copierCoffre = carteNoter.AjouterBouton("Copier celui des sauvegardes", delegate { Copier(motCoffre.Text, "Mot de passe copié."); });
            carteNoter.AjouterBouton("C'est noté", delegate { OublierSecrets(); });
            pageInstaller = new Control[]
            {
                new Intitule("Installer ou mettre à jour", "Tout est fourni dans ce dossier. Comptez quelques minutes, sans éteindre ce PC.",
                    RetourAccueil), carteNoter, carteAdmin, carteInstaller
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

        private void Installer()
        {
            string login = identifiant.Text.Trim(), nom = nomAdmin.Text.Trim();
            bool loginBon = Regex.IsMatch(login, @"^[^\s""\\]+$"), nomBon = Regex.IsMatch(nom, @"^[^""\\]+$");
            if (!etat.AdminCree && !(loginBon && nomBon))
            {
                Annoncer("Remplissez d'abord l'identifiant (sans espace) et le nom complet de l'administrateur.", Ton.Alerte);
                (loginBon ? nomAdmin : identifiant).Focus();
                return;
            }
            if (etat.Installe && !Confirmer("L'application sera arrêtée quelques minutes : prévenez les vendeurs et la caisse. La base est " +
                "sauvegardée avant toute modification.\n\nContinuer ?")) return;
            ProcessStartInfo commande = Serveur.Script("installer.ps1", "");
            commande.EnvironmentVariables["VW_ADMIN_ID"] = login;
            commande.EnvironmentVariables["VW_ADMIN_NAME"] = nom;
            Lancer(etat.Installe ? "Mise à jour" : "Installation", 240, new[] { new Etape("Préparation", commande,
                "L'installation n'a pas abouti. Elle peut être relancée sans rien perdre.") }, null, delegate(bool ok) { if (ok) reparationsCoupees = false; Verifier(); });
        }

        // Mots de passe émis par installer.ps1 : montrés dans la carte, jamais dans les détails.
        protected override bool Intercepter(string ligne)
        {
            Match m = Regex.Match(ligne, "^::Secret-(admin|coffre)::(.+)$");
            if (!m.Success) return false;
            string secret = m.Groups[2].Value.Trim();
            if (m.Groups[1].Value == "admin")
            {
                secretAdmin = secret;
                motAdmin.Text = "Identifiant : " + identifiant.Text.Trim() + "\nMot de passe provisoire : " + secret;
            }
            else motCoffre.Text = secret;
            secretsAffiches = true;
            Appliquer();
            return true;
        }

        private void OublierSecrets()
        {
            secretAdmin = null;
            motAdmin.Text = motCoffre.Text = "";
            secretsAffiches = false;
            Appliquer();
        }

        private void AppliquerInstaller(EtatMagasin e, bool connu)
        {
            bool meme = e.Installe && e.VersionInstallee == version;
            bool bloque = controles != null && Verification.Pire(controles) == Ton.Critique;
            string situation = !connu ? "Lecture…" : !e.Installe ? "À faire" : meme ? "À jour" : "Mise à jour prête";
            Ton ton = !connu ? Ton.Neutre : meme ? Ton.Ok : Ton.Info;
            tuileInstaller.Signaler(situation, ton);
            carteInstaller.Etat.Afficher(situation, ton);
            carteAdmin.Visible = connu && !e.AdminCree;
            identifiant.Enabled = nomAdmin.Enabled = !occupe;
            texteInstaller.Text = !e.Installe ? "Installe la version " + version + " sur ce PC, qui devient le serveur du magasin. Il doit rester " +
                "allumé pendant les ventes." : meme ? "La version " + version + " est déjà installée. La réinstaller répare l'application ; " +
                "les données restent." : "Version installée : " + (e.VersionInstallee ?? "inconnue") + ". Version de ce dossier : " + version +
                ". Les données restent, et la base est sauvegardée avant.";
            boutonInstaller.Text = !e.Installe ? "Installer" : meme ? "Réinstaller" : "Mettre à jour";
            avertInstaller.Visible = bloque;
            boutonInstaller.Enabled = connu && controles != null && !verification && !bloque && !occupe;
            carteNoter.Visible = secretsAffiches;
            motAdmin.Visible = copierAdmin.Visible = secretAdmin != null;
            bool avecCoffre = motCoffre.Text.Length > 0;
            titreCoffre.Visible = avecCoffre;   // le titre d'abord : Windows range les éléments dans l'ordre où ils apparaissent
            motCoffre.Visible = copierCoffre.Visible = avecCoffre;
        }
    }
}
