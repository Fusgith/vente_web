using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace VenteWebAtelier
{
    // Page « Sauvegarder et restaurer ».
    internal sealed partial class Magasin
    {
        private const string MotRestaurer = "RESTAURER";
        private const string ChoixCoffre = "La plus récente du coffre OVH (Internet)";
        private Carte carteSauver, carteRestaurer;
        private Label texteSauver, texteEnveloppe;
        private ComboBox choixSauvegarde;
        private TextBox enveloppe, confirmation;
        private Bouton boutonSauver, boutonParcourir, boutonRestaurer;
        private string empreinteSauvegardes;

        private void ConstruireSauver()
        {
            carteSauver = new Carte(0, "Sauvegarder");
            texteSauver = carteSauver.AjouterTexte("");
            boutonSauver = carteSauver.AjouterBouton("Sauvegarder maintenant", delegate
            {
                Lancer("Sauvegarde", 60, new[] { new Etape("Sauvegarde en cours", Serveur.Script("sauvegarder.ps1", ""),
                    "La sauvegarde n'a pas abouti.") }, null, null);
            });
            boutonSauver.Principal = true;
            carteSauver.AjouterBouton("Ouvrir le dossier des sauvegardes", delegate
            {
                if (Directory.Exists(Serveur.Sauvegardes)) OuvrirLien(Serveur.Sauvegardes);
                else Annoncer("Aucune sauvegarde sur ce PC pour l'instant.", Ton.Alerte);
            });

            carteRestaurer = new Carte(0, "Restaurer");
            carteRestaurer.AjouterTexte("Remplace toute la base par une sauvegarde : les ventes faites depuis cette sauvegarde disparaissent. La base " +
                "actuelle est d'abord mise de côté dans la liste (« avant une restauration »).");
            choixSauvegarde = new ComboBox();
            choixSauvegarde.DropDownStyle = ComboBoxStyle.DropDownList;
            choixSauvegarde.Font = Theme.Texte;
            choixSauvegarde.Width = Theme.Px(540);   // tient dans la plus petite fenêtre (640)
            choixSauvegarde.AccessibleName = "Sauvegarde à restaurer";
            choixSauvegarde.Margin = new Padding(0, 0, 0, Theme.Px(12));
            choixSauvegarde.SelectedIndexChanged += delegate { ActiverRestaurer(); };
            carteRestaurer.Contenu.Controls.Add(choixSauvegarde);
            texteEnveloppe = carteRestaurer.AjouterTexte("Mot de passe de l'enveloppe scellée (seulement si ce PC remplace l'ancien serveur)");
            enveloppe = Champ(carteRestaurer, "Mot de passe de l'enveloppe scellée");
            enveloppe.MaxLength = 200;
            carteRestaurer.AjouterTexte("Pour confirmer, tapez " + MotRestaurer);
            confirmation = Champ(carteRestaurer, "Confirmation");
            confirmation.TextChanged += delegate { ActiverRestaurer(); };
            boutonRestaurer = carteRestaurer.AjouterBouton("Restaurer", delegate { Restaurer(); });
            boutonParcourir = carteRestaurer.AjouterBouton("Choisir un autre fichier…", delegate { Parcourir(); });
            pageSauver = new Control[]
            {
                new Intitule("Sauvegarder et restaurer", "Une sauvegarde se fait toute seule toutes les 15 minutes.", RetourAccueil),
                carteSauver, carteRestaurer
            };
        }

        private void Parcourir()
        {
            using (OpenFileDialog dialogue = new OpenFileDialog())
            {
                dialogue.Title = "Choisir une sauvegarde";
                dialogue.Filter = "Sauvegardes (*.dump)|*.dump";
                if (dialogue.ShowDialog(this) != DialogResult.OK) return;
                choixSauvegarde.SelectedIndex = choixSauvegarde.Items.Add(new FichierSauvegarde(new FileInfo(dialogue.FileName), "fichier choisi"));
            }
        }

        private void Restaurer()
        {
            FichierSauvegarde fichier = choixSauvegarde.SelectedItem as FichierSauvegarde;
            ProcessStartInfo commande = Serveur.Script("restaurer.ps1", "");
            commande.EnvironmentVariables["VW_SAUVEGARDE"] = fichier == null ? "OVH" : fichier.Chemin;
            commande.EnvironmentVariables["VW_ENVELOPPE"] = fichier == null ? enveloppe.Text.Trim() : "";
            confirmation.Text = enveloppe.Text = "";
            Lancer("Restauration", 120, new[] { new Etape("Restauration de la base", commande, "La restauration n'a pas abouti.") }, null,
                delegate { Verifier(); });
        }

        private void AppliquerSauver(EtatMagasin e, bool connu)
        {
            bool recente = e.DerniereSauvegarde.HasValue && DateTime.Now - e.DerniereSauvegarde.Value < TimeSpan.FromHours(24);
            string situation = !connu ? "Lecture…" : !e.Installe ? "Pas installée" : recente ? "À jour" : "À faire";
            Ton ton = !e.Installe ? Ton.Neutre : recente ? Ton.Ok : Ton.Alerte;
            tuileSauver.Signaler(situation, ton);
            carteSauver.Etat.Afficher(situation, ton);
            texteSauver.Text = !e.Installe ? "Disponible une fois l'application installée." : !e.DerniereSauvegarde.HasValue ?
                "Aucune sauvegarde complète pour l'instant." :
                "Dernière sauvegarde complète : " + e.DerniereSauvegarde.Value.ToString("dd/MM/yyyy à HH:mm") + ".";
            boutonSauver.Enabled = e.Installe && !occupe;
            choixSauvegarde.Enabled = enveloppe.Enabled = confirmation.Enabled = boutonParcourir.Enabled = e.Installe && !occupe;
            RemplirSauvegardes(e);
            ActiverRestaurer();
        }

        private void ActiverRestaurer()
        {
            // Le libellé d'abord : Windows range les éléments dans l'ordre où ils apparaissent.
            bool coffre = choixSauvegarde.SelectedItem is string;
            texteEnveloppe.Visible = coffre;
            enveloppe.Visible = coffre;
            boutonRestaurer.Enabled = etat != null && etat.Installe && !occupe && choixSauvegarde.SelectedItem != null &&
                confirmation.Text.Trim() == MotRestaurer;
        }

        // La liste n'est refaite que si elle a changé : le choix en cours reste en place.
        private void RemplirSauvegardes(EtatMagasin e)
        {
            List<object> choix = new List<object>();
            if (e.Sauvegardes != null) choix.AddRange(e.Sauvegardes.ToArray());
            if (e.Coffre) choix.Add(ChoixCoffre);
            string empreinte = string.Join("\n", choix.ConvertAll(delegate(object o) { return o.ToString(); }).ToArray());
            if (empreinte == empreinteSauvegardes) return;
            empreinteSauvegardes = empreinte;
            object retenu = choixSauvegarde.SelectedItem;
            choixSauvegarde.Items.Clear();
            choixSauvegarde.Items.AddRange(choix.ToArray());
            if (retenu == null) return;
            int place = choix.FindIndex(delegate(object o) { return o.ToString() == retenu.ToString(); });
            // Un fichier choisi à la main n'est pas dans la liste relue : il y reste.
            choixSauvegarde.SelectedIndex = place >= 0 ? place : choixSauvegarde.Items.Add(retenu);
        }
    }
}
