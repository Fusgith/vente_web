using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Page « Ouvrir ou arrêter l'application ».
    internal sealed partial class Magasin
    {
        private Carte carteMarche, carteAdresse;
        private Label texteMarche, adresse, texteCertificat;
        private Bouton boutonOuvrir, boutonDemarrer, boutonArreter, boutonCopier, boutonCertificat;

        private void ConstruireAppli()
        {
            carteMarche = new Carte(0, "L'application");
            texteMarche = carteMarche.AjouterTexte("");
            boutonOuvrir = carteMarche.AjouterBouton("Ouvrir sur ce PC", delegate { OuvrirDehors(etat.AdresseIci); });
            boutonDemarrer = carteMarche.AjouterBouton("Démarrer", delegate
            {
                Lancer("Démarrage de l'application", 30, new[] { new Etape("Démarrage de l'application",
                    Serveur.Script("services.ps1", "-Action demarrer"), "L'application n'a pas démarré.") }, null, null);
            });
            boutonArreter = carteMarche.AjouterBouton("Arrêter", delegate
            {
                if (!Confirmer("Les tablettes et les caisses ne pourront plus travailler.\n\nArrêter l'application ?")) return;
                Lancer("Arrêt de l'application", 15, new[] { new Etape("Arrêt de l'application",
                    Serveur.Script("services.ps1", "-Action arreter"), "L'application n'a pas pu être arrêtée.") }, null, null);
            });

            carteAdresse = new Carte(0, "Sur les tablettes, les téléphones et les autres PC");
            carteAdresse.AjouterTexte("Adresse à taper dans le navigateur (Chrome ou Edge) :");
            adresse = carteAdresse.AjouterGrand();
            texteCertificat = carteAdresse.AjouterTexte("");
            boutonCopier = carteAdresse.AjouterBouton("Copier l'adresse", delegate { Copier(adresse.Text, "Adresse copiée."); });
            boutonCertificat = carteAdresse.AjouterBouton("Voir la page du certificat", delegate { OuvrirDehors(etat.AdresseCertificat); });
            pageAppli = new Control[]
            {
                new Intitule("Ouvrir ou arrêter l'application", "Elle démarre toute seule avec ce PC : laissez-le allumé pendant les ventes. " +
                    "Cette fenêtre peut être fermée.", RetourAccueil), carteMarche, carteAdresse
            };
        }

        private void AppliquerAppli(EtatMagasin e, bool connu, string marche, Ton ton)
        {
            carteMarche.Etat.Afficher(marche, ton);
            texteMarche.Text = connu && !e.Installe ? "Elle n'est pas encore installée sur ce PC : revenez en arrière, puis « Installer ou " +
                "mettre à jour »." : connu && !e.EnMarche ? "Elle ne répond pas : démarrez-la." :
                "Les sauvegardes automatiques continuent même quand elle est arrêtée.";
            boutonOuvrir.Enabled = e.EnMarche && e.AdresseIci.Length > 0;
            boutonDemarrer.Enabled = e.Installe && !e.EnMarche && !occupe;
            boutonArreter.Enabled = e.Installe && e.EnMarche && !occupe;
            Principal(e.EnMarche ? boutonOuvrir : e.Installe ? boutonDemarrer : null, boutonOuvrir, boutonDemarrer, boutonArreter);
            carteAdresse.Visible = e.Installe && (e.Adresse.Length > 0 || e.SansReseau);
            adresse.Text = e.SansReseau ? "Aucun réseau" : e.Adresse;
            boutonCopier.Visible = !e.SansReseau;
            boutonCertificat.Visible = e.AdresseCertificat != null;
            boutonCertificat.Enabled = e.EnMarche;
            texteCertificat.Text = e.SansReseau ? "Ce PC n'est relié à aucun réseau : l'application s'ouvre sur ce PC seulement, avec tous " +
                "les comptes. Pour les tablettes, reliez-le à la box, puis « Vérifier ce PC »." :
                e.AdresseCertificat == null ? "Aucun réglage à faire sur les appareils." :
                "La première fois seulement, sur chaque appareil : ouvrir " + e.AdresseCertificat + " et installer le certificat du magasin, " +
                "comme l'explique la page.";
        }
    }
}
