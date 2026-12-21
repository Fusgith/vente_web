using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace VenteWebAtelier
{
    // Ce que l'atelier lit sur ce PC : application de test, enregistrements Git, comptes de la base de développement.
    internal sealed class EtatAtelier
    {
        public bool AppliRepond;
        public int Commits = -1;            // enregistrements pas encore sur GitHub ; -1 si inconnu
        public int Modifies;                // fichiers modifiés pas encore enregistrés (commit)
        public List<CompteTest> Comptes;    // comptes de la base de développement ; null si elle ne répond pas
        public int Appairages;              // appareils appairés : les comptes du magasin ne s'ouvrent que sur eux
        public string Installation;         // version client installée sur ce PC (T-117) : son dossier ; "" si seuls des restes ; null si rien
    }

    // Lecture de l'état (toutes les 20 secondes, 2 pendant un démarrage) et mise à jour des pages.
    internal sealed partial class Atelier
    {
        private EtatAtelier etat;          // null tant que la première lecture n'est pas finie
        private bool lecture;

        protected override void Rafraichir()
        {
            if (lecture) return;
            lecture = true;
            Task.Run(() => LireEtat()).ContinueWith(delegate(Task<EtatAtelier> t)
            {
                lecture = false;
                if (IsDisposed) return;
                if (t.IsFaulted) Journaliser("Lecture de l'état impossible : " + t.Exception.GetBaseException().Message);
                else etat = t.Result;
                Appliquer();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private static EtatAtelier LireEtat()
        {
            EtatAtelier e = new EtatAtelier();
            // La PWA (Vite) et l'API : l'une sans l'autre, la connexion échoue.
            e.AppliRepond = Execution.Repond(Depot.AdresseAppli) && Execution.Repond(Depot.AdresseApi);
            int nombre;
            string compte = Execution.Lire(Depot.Git("rev-list --count origin/main..HEAD"));
            if (compte != null && int.TryParse(compte.Trim(), out nombre)) e.Commits = nombre;
            string statut = Execution.Lire(Depot.Git("status --porcelain"));
            if (statut != null) e.Modifies = statut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
            e.Comptes = LireComptes(out e.Appairages);
            e.Installation = LireInstallation();
            return e;
        }

        // Met à jour l'accueil et toutes les pages, affichées ou non : le retour à une page la montre déjà à jour.
        protected override void Appliquer()
        {
            EtatAtelier e = etat ?? new EtatAtelier();
            bool connu = etat != null;
            AppliquerEssai(e, connu);
            AppliquerComptes(e, connu);
            AppliquerZero(connu);
            AppliquerOutil();
            AppliquerGitHub(e, connu);
            AppliquerEffacer(e, connu);
            Patienter(occupe || !connu || DevEnDemarrage());
            minuteur.Interval = AppliDemarre() ? 2000 : 20000;
            AjusterLargeur();
        }
    }
}
