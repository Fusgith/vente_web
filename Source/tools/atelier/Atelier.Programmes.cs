using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // À l'ouverture : les programmes dont l'atelier a besoin. Pour chacun qui manque, une carte en tête du tableau de
    // bord dit à quoi il sert, où le prendre et comment l'installer, avec le bouton vers sa page (ou l'installation).
    internal sealed partial class Atelier
    {
        private sealed class Programme
        {
            public readonly string Nom, Role, Page;
            public readonly ProcessStartInfo Essai;

            public Programme(string nom, string role, string page, ProcessStartInfo essai)
            {
                Nom = nom;
                Role = role;
                Page = page;
                Essai = essai;
            }
        }

        private const string Pnpm = "pnpm";
        private bool verification;

        private static List<Programme> Manquants()
        {
            Programme[] programmes =
            {
                new Programme("Node.js", "Il fait tourner l'application sur ce PC.", "https://nodejs.org/fr/download",
                    Depot.Node("--version")),
                new Programme("Docker Desktop", "Il fait tourner la base de données d'essai.",
                    "https://www.docker.com/products/docker-desktop/", Depot.Docker("--version")),
                new Programme("Git", "Il envoie votre travail sur GitHub.", "https://git-scm.com/download/win",
                    Depot.Git("--version")),
                new Programme(Pnpm, "Il installe les modules de l'application.", null, Depot.Pnpm("--version"))
            };
            List<Programme> manquants = new List<Programme>();
            foreach (Programme p in programmes) if (Execution.Lire(p.Essai) == null) manquants.Add(p);
            return manquants;
        }

        private void VerifierProgrammes()
        {
            if (verification) return;
            verification = true;
            Task.Run(() => Manquants()).ContinueWith(delegate(Task<List<Programme>> t)
            {
                verification = false;
                if (IsDisposed) return;
                if (t.IsFaulted) Journaliser("Vérification des programmes impossible : " + t.Exception.GetBaseException().Message);
                else MontrerManquants(t.Result);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void MontrerManquants(List<Programme> manquants)
        {
            bool visible = pageActive == accueil;
            List<Control> page = new List<Control>();
            foreach (Programme p in manquants) page.Add(CarteProgramme(p, manquants));
            foreach (Control c in accueil) if (!(c is Carte)) page.Add(c);
            Control[] ancien = accueil;
            accueil = page.ToArray();
            if (visible) Ouvrir(accueil);
            foreach (Control c in ancien) if (c is Carte) c.Dispose();
            if (manquants.Count > 0) Annoncer("Il manque un programme sur ce PC : voir en haut du tableau de bord.", Ton.Critique);
            else Journaliser("Programmes nécessaires présents : Node.js, Docker Desktop, Git, pnpm.");
        }

        private Carte CarteProgramme(Programme p, List<Programme> manquants)
        {
            Carte carte = new Carte(0, "Il manque " + p.Nom);
            carte.Etat.Afficher("À installer", Ton.Critique);
            if (p.Nom == Pnpm)
            {
                bool sansNode = manquants.Exists(m => m.Nom == "Node.js");
                carte.AjouterTexte(p.Role + (sansNode ? " Il s'installe ici, une fois Node.js présent." :
                    " Cliquez sur « Installer » : l'atelier s'en charge (Internet nécessaire)."));
                Bouton installer = carte.AjouterBouton("Installer", delegate
                {
                    Lancer("Installation de pnpm", 30, new[] { new Etape("Installation de pnpm", Depot.Npm("install --global pnpm"),
                        "pnpm ne s'est pas installé.") }, "pnpm est installé.", delegate { VerifierProgrammes(); });
                });
                installer.Principal = true;
                installer.Enabled = !sansNode;
                return carte;
            }
            carte.AjouterTexte(p.Role + " Téléchargez la version pour Windows 64 bits, ouvrez le fichier et acceptez les " +
                "choix proposés. Puis fermez cette fenêtre et rouvrez-la.");
            carte.AjouterBouton("Télécharger " + p.Nom, delegate { OuvrirLien(p.Page); }).Principal = true;
            return carte;
        }
    }
}
