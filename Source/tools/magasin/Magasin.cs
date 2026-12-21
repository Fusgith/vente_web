using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // « Gestion du magasin » (T-104, ADR-0011) : installer, ouvrir, arrêter, vérifier, sauvegarder et restaurer le serveur du
    // magasin, sans terminal. Le cadre, les cartes et le lancement des commandes viennent de tools\atelier.
    internal sealed partial class Magasin : FenetreActions
    {
        private readonly Timer minuteur = new Timer();
        private readonly string version = Serveur.Version();
        private EtatMagasin etat;               // null tant que la première lecture n'est pas finie
        private List<Controle> controles;       // null tant que la première vérification n'est pas finie
        private bool lecture, verification;
        private bool reparationsCoupees;   // --installer : rien à réparer avant que l'installation ait tourné
        private Control[] accueil, pageAppli, pageInstaller, pageVerifier, pageSauver, pageGuide, pageActive;
        private Tuile tuileAppli, tuileInstaller, tuileVerifier, tuileSauver;

        public Magasin(string nom, bool installer) : base("Gestion du magasin", nom, "Serveur du magasin, version " + Serveur.Version() + ".")
        {
            reparationsCoupees = installer;
            ConstruireAccueil();
            ConstruireAppli();
            ConstruireInstaller();
            ConstruireSauver();
            ConstruireGuide();
            ConstruireVerifier();
            minuteur.Interval = 20000;
            minuteur.Tick += delegate { Rafraichir(); };
            Annoncer("Vérification de ce PC…", Ton.Info);
            Ouvrir(installer ? pageInstaller : accueil);
        }

        private void ConstruireAccueil()
        {
            tuileAppli = new Tuile("Ouvrir ou arrêter l'application", "L'ouvrir sur ce PC, voir l'adresse à taper sur les tablettes, " +
                "l'arrêter ou la redémarrer.", delegate { Ouvrir(pageAppli); });
            tuileInstaller = new Tuile("Installer ou mettre à jour", "Mettre en place l'application de ce dossier sur ce PC. Les ventes " +
                "déjà enregistrées sont gardées.", delegate { Ouvrir(pageInstaller); });
            tuileVerifier = new Tuile("Vérifier ce PC", "Contrôler que rien ne manque : programmes, place, réseau, sauvegardes. Chaque " +
                "problème est expliqué, avec ce qu'il faut faire.", delegate { Ouvrir(pageVerifier); });
            tuileSauver = new Tuile("Sauvegarder et restaurer", "Faire une sauvegarde tout de suite, ou remettre la base à une date passée.",
                delegate { Ouvrir(pageSauver); });
            accueil = new Control[]
            {
                new Intitule("Que voulez-vous faire ?", "Chaque choix ouvre ses étapes, dans l'ordre.", null),
                tuileAppli, tuileInstaller, tuileVerifier, tuileSauver,
                new Tuile("Guide", "Le guide d'utilisation de l'application et le guide d'installation.", delegate { Ouvrir(pageGuide); })
            };
        }

        private void ConstruireGuide()
        {
            Carte utilisation = new Carte(0, "Guide d'utilisation");
            utilisation.AjouterTexte("Pas à pas, métier par métier, avec des images. Chaque employé l'ouvre aussi dans l'application, par le bouton Guide.");
            utilisation.AjouterBouton("Ouvrir le guide d'utilisation", delegate { OuvrirDehors(Path.Combine(Serveur.App, @"web\guide.html")); }).Principal = true;
            Carte installation = new Carte(0, "Guide d'installation");
            installation.AjouterTexte("Première installation, réglage de la box, mise à jour, sauvegardes, serveur perdu.");
            installation.AjouterBouton("Ouvrir le guide d'installation", delegate { OuvrirDehors(Path.Combine(Serveur.Dossier, "LISEZ-MOI.txt")); });
            pageGuide = new Control[]
            {
                new Intitule("Guide", "Les deux documents s'ouvrent dans une autre fenêtre.", RetourAccueil), utilisation, installation
            };
        }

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

        // Cette fenêtre a les droits d'administrateur : le navigateur passe par l'explorateur pour ne pas les recevoir.
        private void OuvrirDehors(string cible)
        {
            if (cible.Contains(":\\") && !File.Exists(cible))
            {
                Annoncer("Fichier absent : " + cible + ". Relancez le fichier « … - Installation.exe » reçu du vendeur : il remet les fichiers manquants.", Ton.Alerte);
                return;
            }
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + cible + "\"");
        }

        protected override void Rafraichir()
        {
            if (lecture) return;
            lecture = true;
            Task.Run(() => EtatMagasin.Lire()).ContinueWith(delegate(Task<EtatMagasin> t)
            {
                lecture = false;
                if (IsDisposed) return;
                if (t.IsFaulted) Journaliser("Lecture de l'état impossible : " + t.Exception.GetBaseException().Message);
                else etat = t.Result;
                Appliquer();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // Met à jour l'accueil et toutes les pages, affichées ou non : le retour à une page la montre déjà à jour.
        protected override void Appliquer()
        {
            EtatMagasin e = etat ?? new EtatMagasin();
            bool connu = etat != null;
            string marche = !connu ? "Lecture…" : !e.Installe ? "Pas installée" : e.EnMarche ? "En marche" : "Arrêtée";
            Ton ton = !e.Installe ? Ton.Neutre : e.EnMarche ? Ton.Ok : Ton.Alerte;
            tuileAppli.Signaler(marche, ton);
            etatGeneral.Afficher(marche, ton);
            PlacerPastille();
            AppliquerAppli(e, connu, marche, ton);
            AppliquerInstaller(e, connu);
            AppliquerVerifier();
            AppliquerSauver(e, connu);
            Patienter(occupe || !connu || verification);
            AjusterLargeur();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Rafraichir();
            Verifier();
            minuteur.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!occupe && secretsAffiches && e.CloseReason == CloseReason.UserClosing &&
                !Confirmer("Avez-vous noté le mot de passe affiché ? Il ne sera plus montré.\n\nFermer la fenêtre ?"))
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
            if (!e.Cancel) minuteur.Stop();
        }
    }
}
