using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;

namespace VenteWebAtelier
{
    // Application de test : « node scripts\demarrer.mjs » (comme « pnpm demarrer ») gardé en marche. Il lance Docker
    // Desktop, la base, les tables, les comptes de démonstration, puis l'API et la PWA, et ouvre le navigateur.
    internal sealed partial class Atelier
    {
        private Process dev;            // démarrage lancé par l'atelier ; null sinon
        private DateTime? demarrage;    // début du démarrage, tant que Vente Web ne répond pas encore
        private bool arretDemande;
        private string erreurAppli;     // dernière ligne « ✖ » du démarrage

        private bool AppliDemarre()
        {
            return demarrage != null && DateTime.Now - demarrage.Value < TimeSpan.FromMinutes(6);
        }

        // Process lancé mais ne répond pas encore : la barre montre l'estimation.
        private bool DevEnDemarrage()
        {
            return dev != null && AppliDemarre();
        }

        private void DemarrerAppli()
        {
            if (dev != null) return;
            demarrage = DateTime.Now;
            erreurAppli = null;
            Journaliser("");
            Journaliser("=== Démarrage de Vente Web (" + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + ") ===");
            Annoncer("Démarrage de Vente Web…", Ton.Info);
            Commencer("Démarrage de Vente Web", 90);
            Appliquer();
            // Un Vente Web resté à moitié arrêté (node qui garde les ports 3000 ou 5173) empêcherait le démarrage.
            Task.Run(() => Depot.ArreterPorts(3000, 5173)).ContinueWith(delegate(Task<int> t)
            {
                if (IsDisposed) return;
                if (!t.IsFaulted && t.Result > 0) Journaliser("Ancien Vente Web arrêté (ports 3000 et 5173 libérés).");
                LancerDev();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void LancerDev()
        {
            try
            {
                Process p = Depot.Demarrer(Depot.Node("scripts/demarrer.mjs"), RecevoirAppli);
                dev = p;
                p.Exited += delegate { SurFil(delegate { AppliTerminee(p); }); };
                if (p.HasExited) AppliTerminee(p);
                else Appliquer();
            }
            catch (Win32Exception erreur)
            {
                demarrage = null;
                Finir(false);
                Annoncer("Vente Web n'a pas pu être lancé (Node.js est-il installé ?) : " + erreur.Message, Ton.Critique);
                Appliquer();
            }
        }

        private void ArreterAppli()
        {
            Process p = dev;
            arretDemande = true;
            Annoncer("Arrêt de Vente Web…", Ton.Info);
            if (p != null)
            {
                Task.Run(delegate { Depot.ArreterArbre(p); Depot.ArreterPorts(3000, 5173); });
                return;
            }
            // Lancé ailleurs : seuls les programmes node des ports 3000 et 5173 sont arrêtés.
            Task.Run(() => Depot.ArreterPorts(3000, 5173)).ContinueWith(delegate(Task<int> t)
            {
                arretDemande = false;
                if (IsDisposed) return;
                Annoncer(!t.IsFaulted && t.Result > 0 ? "Vente Web arrêté. Si la fenêtre noire « Lancer Vente Web » est " +
                    "encore ouverte, fermez-la." : "Rien à arrêter.", Ton.Ok);
                Rafraichir();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // Fermeture de l'atelier : Vente Web s'arrête avec lui (la base de développement reste en marche).
        private void ArreterAppliSilencieusement()
        {
            Process p = dev;
            dev = null;
            if (p != null) Depot.ArreterArbre(p);
        }

        private void AppliTerminee(Process p)
        {
            if (dev != p || IsDisposed) return;
            dev = null;
            bool enDemarrage = demarrage != null;
            demarrage = null;
            if (enDemarrage && !occupe) Finir(false);
            if (arretDemande) Annoncer("Vente Web arrêté.", Ton.Ok);
            else Annoncer("Vente Web s'est arrêté" + (erreurAppli != null ? " : " + erreurAppli : " tout seul") +
                ". « Afficher les détails » montre pourquoi.", Ton.Critique);
            arretDemande = false;
            p.Dispose();
            Appliquer();
            Rafraichir();
        }

        // Lignes du démarrage : toutes dans les détails (sans secret) ; « ▶ », « ✔ », « ⚠ », « ✖ » aussi dans la barre.
        private void RecevoirAppli(string ligne)
        {
            string propre = Depot.Masquer(ligne);
            SurFil(delegate
            {
                Journaliser("appli | " + propre);
                string couleur, texte;
                if (!Depot.Decouper(propre, out couleur, out texte) || occupe) return;
                // Consigne de la fenêtre « Lancer Vente Web » : ici, c'est « Arrêter l'application » qui arrête tout.
                texte = texte.Replace(" Fermez cette fenêtre pour tout arrêter.", "").Trim();
                if (texte.Length == 0) return;
                if (couleur == "Red") erreurAppli = texte;
                if (demarrage != null) Jalonner(texte);
                Annoncer(texte, TonDe(couleur));
            });
        }

        private void SurFil(Action action)
        {
            try
            {
                if (!IsDisposed) BeginInvoke(action);
            }
            catch (InvalidOperationException) { }
        }
    }
}
