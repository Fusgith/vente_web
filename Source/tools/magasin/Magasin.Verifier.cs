using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Page « Réparer un problème » : un problème par carte, avec sa solution ; tout ce qui va bien dans une seule carte ; en dernier
    // recours, réinstaller (T-116).
    internal sealed partial class Magasin
    {
        private Bouton boutonVerifier, boutonReinstaller;
        private Carte carteReinstaller;
        private readonly HashSet<string> reparationsTentees = new HashSet<string>();   // une tentative automatique par problème

        private void ConstruireVerifier()
        {
            List<Control> page = new List<Control>();
            page.Add(new Intitule("Réparer un problème", "Ce PC est contrôlé à chaque ouverture de cette fenêtre ; ce qui peut se réparer " +
                "seul est réparé tout de suite.", RetourAccueil));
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
                bool aReparer = c.Reparation != null && !reparationsCoupees && !reparationsTentees.Contains(c.Titre);
                if (aReparer) carte.Etat.Afficher("Réparation automatique", Ton.Info);
                else carte.Etat.Afficher(c.Ton == Ton.Critique ? "À régler avant d'installer" : c.Ton == Ton.Info ? "Réglé par l'installation" :
                    "À surveiller", c.Ton);
                carte.AjouterTexte(aReparer ? c.Reparation.Annonce + "…" : c.Detail);
                if (c.Lien != null)
                {
                    string lien = c.Lien;
                    carte.AjouterBouton(c.TexteLien, delegate { OuvrirDehors(lien); }).Principal = true;
                }
                if (c.Reparation != null && !aReparer)
                {
                    Etape etape = c.Reparation;
                    carte.AjouterBouton("Réessayer la réparation", delegate { Lancer(etape.Annonce, 60, new[] { etape }, null,
                        delegate { Verifier(); }); });
                }
                page.Add(carte);
            }
            boutonVerifier = resume.AjouterBouton("Vérifier à nouveau", delegate { Verifier(); });
            page.Add(resume);
            carteReinstaller = new Carte(0, "Si l'application ne marche toujours pas");
            carteReinstaller.AjouterTexte("La réinstaller remet tous ses fichiers et ses services en place. Les ventes, les comptes et les " +
                "sauvegardes ne sont pas touchés. Comptez 3 à 5 minutes.");
            boutonReinstaller = carteReinstaller.AjouterBouton("Réinstaller l'application", delegate
            {
                if (etat.AdminCree) Installer(false);
                else Ouvrir(pageInstaller);
            });
            page.Add(carteReinstaller);
            pageVerifier = page.ToArray();
        }

        // Répare au lieu d'afficher (T-114) : le premier problème réparable pas encore tenté ; la vérification qui suit lance le
        // suivant. Un message seulement si la réparation échoue. Jamais pendant une installation : elle remplace les fichiers.
        private bool Reparer()
        {
            if (occupe || reparationsCoupees) return false;
            foreach (Controle c in controles)
            {
                if (c.Reparation == null || reparationsTentees.Contains(c.Titre)) continue;
                reparationsTentees.Add(c.Titre);
                Journaliser("Réparation automatique : " + c.Titre);
                sansAlerte = true;
                Lancer(c.Reparation.Annonce, 60, new[] { c.Reparation }, "Réparé : " + c.Titre.ToLowerInvariant() + ".", delegate { Verifier(); });
                return true;
            }
            return false;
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
            if (Reparer())
            {
                if (pageActive == ancienne) Ouvrir(pageVerifier);
                foreach (Control c in ancienne) c.Dispose();
                return;
            }
            // Un problème bloquant se montre de lui-même à l'ouverture.
            if (pageActive == ancienne || (premiere && pire == Ton.Critique && pageActive == accueil)) Ouvrir(pageVerifier);
            else Appliquer();
            foreach (Control c in ancienne) c.Dispose();
            Finir();
            if (occupe) return;
            if (pire == Ton.Critique) Annoncer("Un problème est à régler sur ce PC : voir « Réparer un problème ».", Ton.Critique);
            else if (premiere) Annoncer(pire == Ton.Alerte ? "Ce PC convient. Un point est à surveiller dans « Réparer un problème »." :
                "Ce PC a tout ce qu'il faut.", pire);
        }

        private void AppliquerVerifier()
        {
            bool enCours = verification || controles == null;
            Ton pire = enCours ? Ton.Neutre : Verification.Pire(controles);
            tuileVerifier.Signaler(enCours ? "En cours…" : pire == Ton.Critique ? "À régler" : pire == Ton.Alerte ? "À surveiller" :
                "Tout va bien", pire);
            boutonVerifier.Enabled = !verification && !occupe;
            carteReinstaller.Visible = etat != null && etat.Installe;
            boutonReinstaller.Enabled = !verification && !occupe && controles != null && pire != Ton.Critique;
        }
    }
}
