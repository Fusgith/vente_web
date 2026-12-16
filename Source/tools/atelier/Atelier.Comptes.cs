using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Un compte de la base de développement : ce qu'il faut pour se connecter et savoir à quoi il sert.
    internal sealed class CompteTest
    {
        public string Identifiant, Personne, Role, Statut;
    }

    // Carte « Comptes pour se connecter » : les comptes de la base de développement, lus en direct, et le mot de passe de
    // démonstration de chacun (lu dans apps\api\prisma\seed\data.ts au moment du clic, jamais écrit dans les détails).
    internal sealed partial class Atelier
    {
        // Une ligne « s » donne le nombre d'appareils appairés, les lignes « u » les comptes.
        private const string Requete = "select 'u', username, full_name, array_to_string(roles, ','), case when not is_active " +
            "then 'inactif' when locked_until > now() then 'bloque' when password_change_required then 'changer' else 'actif' " +
            "end from users union all select 's', count(*)::text, '', '', '' from stations where pairing_hash is not null and " +
            "is_active order by 1, 2";
        private const string Cache = "••••••••••";
        private static readonly string Graines = Path.Combine(Depot.Source, @"apps\api\prisma\seed\data.ts");

        private Carte carteComptes;
        private ListView listeComptes;
        private Label texteComptes, valeurMotDePasse, alerteAppairage;
        private Bouton boutonCopierId, boutonVoirMdp, boutonCopierMdp, boutonRemettre;
        private string empreinteComptes, compteAffiche;

        private Carte ConstruireComptes()
        {
            carteComptes = new Carte(3, "Comptes pour se connecter");
            texteComptes = carteComptes.AjouterTexte("");
            listeComptes = new ListView();
            listeComptes.View = View.Details;
            listeComptes.FullRowSelect = true;
            listeComptes.MultiSelect = false;
            listeComptes.HideSelection = false;
            listeComptes.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            listeComptes.BorderStyle = BorderStyle.FixedSingle;
            listeComptes.Font = Theme.Texte;
            listeComptes.ForeColor = Theme.Encre;
            listeComptes.Margin = new Padding(0, 0, 0, Theme.Px(10));
            listeComptes.Height = Theme.Px(260);
            listeComptes.Columns.Add("Identifiant");
            listeComptes.Columns.Add("Personne");
            listeComptes.Columns.Add("Rôle");
            listeComptes.Columns.Add("État");
            listeComptes.SelectedIndexChanged += delegate { Appliquer(); };
            listeComptes.DoubleClick += delegate { CopierIdentifiant(); };
            carteComptes.Contenu.Controls.Add(listeComptes);
            carteComptes.AjouterTexte("Mot de passe du compte choisi :");
            valeurMotDePasse = carteComptes.AjouterValeur();
            valeurMotDePasse.Text = Cache;
            alerteAppairage = carteComptes.AjouterAvertissement(Ton.Alerte);
            carteComptes.AjouterTexte("Connexion refusée (mot de passe changé ou oublié, compte bloqué après 5 essais, « appareil " +
                "non appairé ») : « Remettre les comptes de démonstration » remet leur mot de passe, les débloque et annule les " +
                "appairages d'appareils. Les ventes et autres saisies ne sont pas touchées.");
            boutonCopierId = carteComptes.AjouterBouton("Copier l'identifiant", delegate { CopierIdentifiant(); });
            boutonVoirMdp = carteComptes.AjouterBouton("Afficher le mot de passe", delegate { BasculerMotDePasse(); });
            boutonCopierMdp = carteComptes.AjouterBouton("Copier le mot de passe", delegate { CopierMotDePasse(); });
            boutonRemettre = carteComptes.AjouterBouton("Remettre les comptes de démonstration", delegate { RemettreComptes(); });
            carteComptes.SizeChanged += delegate { AjusterListe(); };
            return carteComptes;
        }

        // Lu avec l'état (fil de fond) : null si la base de développement ne répond pas (Docker ou base arrêtés).
        private static List<CompteTest> LireComptes(out int appairages)
        {
            appairages = 0;
            string sortie = Execution.Lire(Depot.Docker("exec " + Depot.Conteneur + " sh -c \"psql -U \\\"$POSTGRES_USER\\\" -d " +
                "\\\"$POSTGRES_DB\\\" -AtF '|' -c \\\"" + Requete + "\\\"\""));
            if (sortie == null) return null;
            List<CompteTest> comptes = new List<CompteTest>();
            foreach (string ligne in sortie.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] champs = ligne.Split('|');
                if (champs.Length < 5) continue;
                if (champs[0] == "s") int.TryParse(champs[1], out appairages);
                else comptes.Add(new CompteTest { Identifiant = champs[1], Personne = champs[2], Role = Roles(champs[3]),
                    Statut = Statut(champs[4]) });
            }
            return comptes;
        }

        private static string Roles(string codes)
        {
            List<string> noms = new List<string>();
            foreach (string code in codes.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                switch (code)
                {
                    case "admin": noms.Add("Administration"); break;
                    case "manager": noms.Add("Responsable"); break;
                    case "sales": noms.Add("Commercial"); break;
                    case "cashier": noms.Add("Caisse"); break;
                    case "warehouse": noms.Add("Magasinier"); break;
                    case "owner": noms.Add("Boss"); break;
                    default: noms.Add(code); break;
                }
            }
            return noms.Count == 0 ? "Aucun rôle" : string.Join(" + ", noms);
        }

        private static string Statut(string code)
        {
            switch (code)
            {
                case "actif": return "Actif";
                case "inactif": return "Désactivé";
                case "bloque": return "Bloqué (trop d'essais)";
                case "changer": return "Doit changer son mot de passe";
                default: return code;
            }
        }

        private void AppliquerComptes(EtatAtelier e, bool connu)
        {
            List<CompteTest> comptes = e.Comptes;
            string empreinte = comptes == null ? null : Empreinte(comptes);
            if (empreinte != empreinteComptes)
            {
                empreinteComptes = empreinte;
                string choisi = Selection();
                listeComptes.BeginUpdate();
                listeComptes.Items.Clear();
                if (comptes != null)
                {
                    foreach (CompteTest c in comptes)
                    {
                        ListViewItem ligne = new ListViewItem(new[] { c.Identifiant, c.Personne, c.Role, c.Statut });
                        ligne.Selected = c.Identifiant == choisi;
                        listeComptes.Items.Add(ligne);
                    }
                }
                listeComptes.EndUpdate();
            }
            // Un autre compte choisi : son mot de passe est de nouveau caché.
            if (compteAffiche != null && compteAffiche != Selection()) CacherMotDePasse();

            bool vide = comptes == null || comptes.Count == 0;
            listeComptes.Visible = !vide;
            AjusterListe();
            int bloques = 0;
            if (comptes != null) foreach (CompteTest c in comptes) if (c.Statut != "Actif") bloques++;
            if (!connu) carteComptes.Etat.Afficher("Lecture…", Ton.Neutre);
            else if (comptes == null) carteComptes.Etat.Afficher("Base arrêtée", Ton.Neutre);
            else if (bloques > 0 || e.Appairages > 0) carteComptes.Etat.Afficher("À remettre", Ton.Alerte);
            else carteComptes.Etat.Afficher(Pluriel(comptes.Count, "compte"), comptes.Count > 0 ? Ton.Ok : Ton.Alerte);
            texteComptes.Text = !connu ? "Lecture des comptes…"
                : comptes == null ? "La base de développement est arrêtée : cliquez sur « Démarrer » (étape 1), la liste " +
                    "apparaîtra ici."
                : vide ? "Aucun compte : cliquez sur « Remettre les comptes de démonstration » ou, en bas, « Tout effacer et " +
                    "repartir de zéro »."
                : "Choisissez un compte, puis « Copier l'identifiant » (ou double-cliquez sur la ligne) et « Copier le mot de " +
                    "passe », et collez-les dans Vente Web. Comptes d'essai, sur ce PC seulement.";
            alerteAppairage.Visible = connu && e.Appairages > 0;
            alerteAppairage.Text = Pluriel(e.Appairages, "appareil") + " appairé" + (e.Appairages > 1 ? "s" : "") + " : les " +
                "comptes du magasin (responsable, commercial, caisse, magasinier) ne s'ouvrent que sur " +
                (e.Appairages > 1 ? "eux" : "lui") + ". Ailleurs, la connexion est refusée tant que les appairages ne sont pas " +
                "annulés.";
            bool unCompte = Selection() != null;
            boutonCopierId.Enabled = unCompte;
            boutonVoirMdp.Enabled = unCompte;
            boutonCopierMdp.Enabled = unCompte;
            boutonRemettre.Enabled = !occupe && connu && comptes != null;
            Principal(connu && comptes != null && (bloques > 0 || e.Appairages > 0) ? boutonRemettre : null,
                boutonCopierId, boutonVoirMdp, boutonCopierMdp, boutonRemettre);
        }

        private static string Empreinte(List<CompteTest> comptes)
        {
            StringBuilder s = new StringBuilder();
            foreach (CompteTest c in comptes) s.Append(c.Identifiant).Append('|').Append(c.Personne).Append('|').Append(c.Role)
                .Append('|').Append(c.Statut).Append('\n');
            return s.ToString();
        }

        private string Selection()
        {
            return listeComptes.SelectedItems.Count == 0 ? null : listeComptes.SelectedItems[0].Text;
        }

        private void AjusterListe()
        {
            int largeur = carteComptes.Contenu.MaximumSize.Width;
            if (largeur <= 0) return;
            listeComptes.MinimumSize = new System.Drawing.Size(largeur, Theme.Px(260));
            listeComptes.Size = listeComptes.MinimumSize;
            int utile = largeur - SystemInformation.VerticalScrollBarWidth - Theme.Px(6);
            int[] parts = { 18, 28, 26, 28 };
            for (int i = 0; i < parts.Length; i++) listeComptes.Columns[i].Width = utile * parts[i] / 100;
        }

        private void CopierIdentifiant()
        {
            string identifiant = Selection();
            if (identifiant != null)
                Copier(identifiant, "Identifiant « " + identifiant + " » copié : collez-le dans Vente Web (Ctrl+V).");
        }

        private void BasculerMotDePasse()
        {
            if (compteAffiche != null)
            {
                CacherMotDePasse();
                return;
            }
            string identifiant = Selection();
            string mdp = MotDePasseDemo(identifiant);
            if (mdp == null) return;
            valeurMotDePasse.Text = mdp;
            compteAffiche = identifiant;
            boutonVoirMdp.Text = "Cacher le mot de passe";
        }

        private void CacherMotDePasse()
        {
            valeurMotDePasse.Text = Cache;
            compteAffiche = null;
            boutonVoirMdp.Text = "Afficher le mot de passe";
        }

        private void CopierMotDePasse()
        {
            string identifiant = Selection();
            Copier(MotDePasseDemo(identifiant), "Mot de passe de « " + identifiant + " » copié : collez-le dans Vente Web (Ctrl+V).");
        }

        // Mot de passe que les données de démonstration donnent à ce compte (DEMO_PASSWORDS de seed\data.ts).
        private string MotDePasseDemo(string identifiant)
        {
            if (identifiant == null) return null;
            string texte;
            try { texte = File.ReadAllText(Graines, Encoding.UTF8); }
            catch (IOException) { texte = null; }
            catch (UnauthorizedAccessException) { texte = null; }
            if (texte == null)
            {
                Annoncer("Fichier des données de démonstration introuvable : " + Graines, Ton.Critique);
                return null;
            }
            string cle = null;
            foreach (Match m in Regex.Matches(texte, @"username:\s*'([^']+)'[^}]*?password:\s*DEMO_PASSWORDS\.(\w+)",
                RegexOptions.Singleline))
            {
                if (m.Groups[1].Value == identifiant) cle = m.Groups[2].Value;
            }
            Match bloc = Regex.Match(texte, @"DEMO_PASSWORDS\s*=\s*\{(.*?)\}", RegexOptions.Singleline);
            if (cle != null && bloc.Success)
            {
                foreach (Match m in Regex.Matches(bloc.Groups[1].Value, @"(\w+):\s*'([^']*)'"))
                {
                    if (m.Groups[1].Value == cle) return m.Groups[2].Value;
                }
            }
            Annoncer("« " + identifiant + " » n'est pas un compte de démonstration : son mot de passe a été choisi dans Vente " +
                "Web, l'atelier ne le connaît pas.", Ton.Alerte);
            return null;
        }

        private void RemettreComptes()
        {
            if (!Confirmer("Remettre les comptes de démonstration comme au premier jour ?\n\nLeur mot de passe, leurs rôles et " +
                "leur déblocage sont remis, et les appairages d'appareils sont annulés. Les ventes et autres saisies restent.")) return;
            Etape etape = new Etape("Remise des comptes de démonstration…", Depot.Pnpm("--filter @vente-web/api db:demo-accounts"),
                "Les comptes n'ont pas pu être remis : la base de développement est-elle démarrée (étape 1) ?");
            empreinteComptes = "";
            Lancer("Remise des comptes de démonstration", 20, new[] { etape }, "Comptes remis : reconnectez-vous dans le " +
                "navigateur avec l'identifiant et le mot de passe affichés ici.", null);
        }
    }
}
