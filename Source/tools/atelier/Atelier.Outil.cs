using System.ComponentModel;
using System.Diagnostics;

namespace VenteWebAtelier
{
    // Tuile « Préparer la version d'un client » : l'outil de distribution (scripts\outil.mjs, T-102) tourne en fond et
    // s'ouvre dans le navigateur ; un second clic rouvre la même page. Il s'arrête avec l'atelier.
    internal sealed partial class Atelier
    {
        private const string Ouverture = "Outil de distribution ouvert dans le navigateur : ";
        private Process outil;
        private string adresseOutil;

        private void OuvrirOutil()
        {
            if (outil != null)
            {
                if (adresseOutil != null) OuvrirLien(adresseOutil);
                return;
            }
            Journaliser("");
            Journaliser("=== Outil de distribution ===");
            Annoncer("Ouverture de l'outil de distribution dans le navigateur…", Ton.Info);
            try
            {
                Process p = Execution.Demarrer(Depot.Node("scripts/outil.mjs"), delegate(string ligne)
                {
                    string propre = Execution.Masquer(ligne);
                    SurFil(delegate
                    {
                        Journaliser("outil | " + propre);
                        int debut = propre.IndexOf(Ouverture);
                        if (debut < 0) return;
                        adresseOutil = propre.Substring(debut + Ouverture.Length).Trim();
                        Annoncer("Outil de distribution ouvert dans le navigateur. Il reste disponible tant que l'atelier est " +
                            "ouvert.", Ton.Ok);
                        AppliquerOutil();
                    });
                });
                outil = p;
                p.Exited += delegate
                {
                    SurFil(delegate
                    {
                        if (outil != p) return;
                        outil = null;
                        adresseOutil = null;
                        Annoncer("L'outil de distribution s'est arrêté. « Afficher les détails » montre pourquoi.", Ton.Alerte);
                        AppliquerOutil();
                    });
                };
                AppliquerOutil();
            }
            catch (Win32Exception erreur)
            {
                Annoncer("L'outil de distribution n'a pas pu être lancé (Node.js est-il installé ?) : " + erreur.Message,
                    Ton.Critique);
            }
        }

        private void AppliquerOutil()
        {
            if (outil == null) tuileLivrer.Signaler(null, Ton.Neutre);
            else tuileLivrer.Signaler(adresseOutil != null ? "Ouvert" : "Ouverture…", adresseOutil != null ? Ton.Ok : Ton.Info);
        }

        private void ArreterOutil()
        {
            Process p = outil;
            outil = null;
            if (p != null) Execution.ArreterArbre(p);
        }
    }
}
