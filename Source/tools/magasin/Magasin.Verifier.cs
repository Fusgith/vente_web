using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Page « Vérifier ce PC » : un problème par carte, avec sa solution ; tout ce qui va bien dans une seule carte.
    internal sealed partial class Magasin
    {
        private Bouton boutonVerifier;

        private void ConstruireVerifier()
        {
            List<Control> page = new List<Control>();
            page.Add(new Intitule("Vérifier ce PC", "La vérification se fait aussi à chaque ouverture de cette fenêtre.", RetourAccueil));
            Carte resume = new Carte(0, "Ce qui va bien");
            if (controles == null) resume.AjouterTexte("Vérification en cours…");
            foreach (Controle c in controles ?? new List<Controle>())
            {
                if (c.Ton == Ton.Ok)
                {
                    resume.AjouterTexte("✔  " + c.Titre + " : " + c.Detail);
                    continue;
                }
                Carte carte = new Carte(0, c.Titre);
                carte.Etat.Afficher(c.Ton == Ton.Critique ? "À régler avant d'installer" : c.Ton == Ton.Info ? "Réglé par l'installation" :
                    "À surveiller", c.Ton);
                carte.AjouterTexte(c.Detail);
                if (c.Lien != null)
                {
                    string lien = c.Lien;
                    carte.AjouterBouton(c.TexteLien, delegate { OuvrirDehors(lien); }).Principal = true;
                }
                if (c.NouvelleAdresse) carte.AjouterBouton("Prendre la nouvelle adresse", delegate { PrendreAdresse(); }).Principal = true;
                page.Add(carte);
            }
            boutonVerifier = resume.AjouterBouton("Vérifier à nouveau", delegate { Verifier(); });
            page.Add(resume);
            pageVerifier = page.ToArray();
        }

        // L'application sert l'adresse que ce PC a maintenant (T-109) ; l'adresse affichée se met à jour.
        private void PrendreAdresse()
        {
            Lancer("Nouvelle adresse", 20, new[] { new Etape("Nouvelle adresse du serveur", Serveur.Script("services.ps1", "-Action adresse"),
                "L'adresse n'a pas pu être changée.") }, null, delegate { Verifier(); });
        }

        private void Verifier()
        {
            if (verification || occupe) return;
            verification = true;
            Appliquer();
            Task.Run(() => Verification.Faire()).ContinueWith(delegate(Task<List<Controle>> t)
            {
                verification = false;
                if (IsDisposed) return;
                bool premiere = controles == null;
                if (t.IsFaulted)
                {
                    Controle erreur = new Controle();
                    erreur.Titre = "Vérification";
                    erreur.Ton = Ton.Alerte;
                    erreur.Detail = "Elle s'est arrêtée : " + t.Exception.GetBaseException().Message;
                    controles = new List<Controle>(new[] { erreur });
                }
                else controles = t.Result;
                foreach (Controle c in controles) Journaliser("[" + c.Ton + "] " + c.Titre + " : " + c.Detail);
                MontrerControles(premiere);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void MontrerControles(bool premiere)
        {
            Control[] ancienne = pageVerifier;
            Ton pire = Verification.Pire(controles);
            ConstruireVerifier();
            // Un problème bloquant se montre de lui-même à l'ouverture.
            if (pageActive == ancienne || (premiere && pire == Ton.Critique && pageActive == accueil)) Ouvrir(pageVerifier);
            else Appliquer();
            foreach (Control c in ancienne) c.Dispose();
            if (occupe) return;
            if (pire == Ton.Critique) Annoncer("Un problème est à régler sur ce PC : voir « Vérifier ce PC ».", Ton.Critique);
            else if (premiere) Annoncer(pire == Ton.Alerte ? "Ce PC convient. Un point est à surveiller dans « Vérifier ce PC »." :
                "Ce PC a tout ce qu'il faut.", pire);
        }

        private void AppliquerVerifier()
        {
            bool enCours = verification || controles == null;
            Ton pire = enCours ? Ton.Neutre : Verification.Pire(controles);
            tuileVerifier.Signaler(enCours ? "En cours…" : pire == Ton.Critique ? "À régler" : pire == Ton.Alerte ? "À surveiller" :
                "Tout va bien", pire);
            boutonVerifier.Enabled = !verification && !occupe;
        }
    }
}
