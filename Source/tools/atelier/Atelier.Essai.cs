using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Page « Essayer l'application » : démarrer Vente Web, l'ouvrir, les comptes, repartir de zéro, arrêter.
    internal sealed partial class Atelier
    {
        private Control[] pageEssai;
        private Carte carteDemarrer, carteOuvrir;
        private Label texteAppli, texteFin;
        private Bouton boutonDemarrer, boutonOuvrir, boutonArreter;

        private void ConstruireEssai()
        {
            carteDemarrer = new Carte(1, "Démarrer l'application");
            texteAppli = carteDemarrer.AjouterTexte("");
            boutonDemarrer = carteDemarrer.AjouterBouton("Démarrer", delegate { DemarrerAppli(); });

            carteOuvrir = new Carte(2, "Ouvrir dans le navigateur");
            carteOuvrir.AjouterTexte("Vente Web s'ouvre sur " + Depot.AdresseAppli + " (sur une tablette du même réseau : " +
                "l'adresse de ce PC, port 5173). Les comptes pour se connecter et leur mot de passe sont juste en dessous.");
            boutonOuvrir = carteOuvrir.AjouterBouton("Ouvrir dans le navigateur", delegate { OuvrirLien(Depot.AdresseAppli); });

            Carte fin = new Carte(4, "Quand vous avez fini");
            texteFin = fin.AjouterTexte("");
            boutonArreter = fin.AjouterBouton("Arrêter l'application", delegate { ArreterAppli(); });

            pageEssai = new Control[]
            {
                new Intitule("Essayer l'application", "Suivez les étapes dans l'ordre : le bouton bleu indique la prochaine " +
                    "chose à faire.", RetourAccueil),
                carteDemarrer, carteOuvrir, ConstruireComptes(), ConstruireZero(), fin
            };
        }

        private void AppliquerEssai(EtatAtelier e, bool connu)
        {
            bool lancee = dev != null;
            bool repond = e.AppliRepond;
            if (repond && demarrage != null)
            {
                demarrage = null;
                if (lancee && !occupe) Finir(true);
                if (lancee) Annoncer("Vente Web est en marche : connectez-vous avec un compte de l'étape 3.", Ton.Ok);
            }
            bool bloquee = lancee && !repond && !AppliDemarre();
            string libelle;
            Ton ton;
            if (!connu) { libelle = "Lecture…"; ton = Ton.Neutre; }
            else if (repond && lancee) { libelle = "En marche"; ton = Ton.Ok; }
            else if (repond) { libelle = "Lancée ailleurs"; ton = Ton.Info; }
            else if (AppliDemarre()) { libelle = "Démarrage…"; ton = Ton.Info; }
            else if (lancee) { libelle = "Ne répond pas"; ton = Ton.Alerte; }
            else { libelle = "Arrêtée"; ton = Ton.Neutre; }
            etatGeneral.Afficher("Application : " + libelle.ToLowerInvariant(), ton);
            PlacerPastille();
            carteDemarrer.Etat.Afficher(libelle, ton);
            carteDemarrer.Faite = repond;
            if (connu) tuileEssayer.Signaler(libelle, ton);
            else tuileEssayer.Signaler(null, Ton.Neutre);

            texteAppli.Text = !connu ? "Lecture de l'état…"
                : repond && lancee ? "Vente Web fonctionne sur ce PC, avec la base de développement. Passez à l'étape 2."
                : repond ? "Vente Web fonctionne déjà, lancé en dehors de l'atelier (« Lancer Vente Web » ou un terminal) : " +
                    "vous pouvez passer à l'étape 2."
                : AppliDemarre() ? "Démarrage : Docker Desktop, base de développement, mise à jour des tables, comptes de " +
                    "démonstration, puis Vente Web (1 à 5 minutes). Le navigateur s'ouvre tout seul à la fin."
                : lancee ? "Vente Web ne répond pas. « Afficher les détails », en bas, montre pourquoi ; arrêtez-le (étape 4), " +
                    "puis cliquez de nouveau sur « Démarrer »."
                : "Cliquez sur « Démarrer » : Docker Desktop est lancé s'il ne l'est pas, puis la base de développement, puis " +
                    "Vente Web (1 à 5 minutes). Le navigateur s'ouvre tout seul à la fin.";
            boutonDemarrer.Visible = !connu || (!lancee && !repond);
            boutonDemarrer.Enabled = !occupe && connu;
            boutonOuvrir.Enabled = repond;

            texteFin.Text = lancee ? "Arrêtez l'application pour libérer le PC. Fermer l'atelier l'arrête aussi (la base de " +
                    "développement reste en marche, avec vos essais)."
                : repond ? "Vente Web a été lancé en dehors de l'atelier : « Arrêter l'application » l'arrête quand même."
                : "Rien à arrêter : Vente Web n'est pas en marche.";
            boutonArreter.Visible = lancee || repond;
            boutonArreter.Enabled = !occupe;

            Principal(repond ? boutonOuvrir : bloquee ? boutonArreter : boutonDemarrer,
                boutonDemarrer, boutonOuvrir, boutonArreter);
        }
    }
}
