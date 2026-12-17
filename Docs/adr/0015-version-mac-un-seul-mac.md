# ADR-0015 — Version Mac : une application .app qui sert le magasin depuis un seul Mac

Date : 17/12/2026 · Statut : **Accepté** — demande de l'utilisateur du 17/12/2026 (« peut tu faire aussi une version installable pour MAC en s'inspirant de cette appli "F:\Documents\Programmation\process_creator" »). Complète l'ADR-0007 et l'ADR-0011 sans les remplacer : le PC Windows reste la cible principale du magasin.

## Contexte
Le dossier livré (ADR-0007) ne tourne que sous Windows : services WinSW, scripts PowerShell, fenêtre de gestion en C#, WireGuard, DNS local. L'utilisateur veut aussi une version à installer sur Mac, comme `process_creator` : une application à double-cliquer, tous les programmes fournis, aucun terminal. Aucun Mac n'est disponible pour l'essayer.

## Décision
- **Option de l'outil de distribution** : « Aussi la version Mac ». Une fois le dossier Windows construit, `scripts/dist-mac.mjs --dossier <nom-simplifié>` produit `Dist/<nom-simplifié>-mac.zip`, qui contient `<Nom>.app` et `LISEZ-MOI.txt`.
- **Même construction que Windows** : le script reprend du dossier Windows l'API construite et scellée (ADR-0013), la PWA, le guide, les logos, le nom, la version et la date de fin d'essai (ou la version illimitée). Il remplace les programmes Windows par ceux du Mac :
  - Node.js 24.15.0 ;
  - Caddy 2.11.7 officiel (le module OVH ne sert pas sans domaine) ;
  - PostgreSQL 16.16 d'EDB ;
  - le module argon2 `darwin-arm64`.

  Il les télécharge une seule fois dans `Dist/.telechargements` et vérifie chacun par son empreinte. La lecture des archives et l'écriture du .zip (droits d'exécution, liens) se font en Node, sans nouvelle dépendance (`scripts/archives.mjs`).
- **Mac à puce Apple seulement, macOS 13.5 ou plus récent** : c'est le minimum de Node.js 24.
- **Sans domaine seulement** (ADR-0009, ADR-0014) : `Caddyfile-local` et l'autorité interne de Caddy.
  - Sur le Mac, l'application s'ouvre à `https://localhost`, même sans réseau.
  - Les tablettes l'ouvrent à l'adresse du Mac, reprise à chaque démarrage.
  - Ni accès à distance, ni DNS local, ni coffre OVH.
- **L'application est la fenêtre de gestion** (ADR-0011). Son menu s'affiche dans des fenêtres macOS (`osascript`) : ouvrir, arrêter, vérifier ce Mac avec un bouton de correction par problème, sauvegarder, guide, adresse des tablettes.
- **Premier lancement** : l'application prépare le dossier de données `~/VenteWeb` (base, fichiers émis, sauvegardes, certificats, journaux, `.env`), puis :
  - crée la base ;
  - fait approuver le certificat par le trousseau de la session (macOS demande le mot de passe) ;
  - crée le premier administrateur.
- **PostgreSQL écoute sur `127.0.0.1:55432`**, pour ne pas gêner un PostgreSQL déjà installé.
- **Sauvegardes** : `sauvegarde.mjs` tourne toutes les 15 minutes, comme sous Windows, mais garde les copies sur le Mac seulement (`~/VenteWeb/sauvegardes`). Le LISEZ-MOI demande de copier ce dossier ailleurs (Time Machine, disque externe). Les paramètres du magasin (disque externe, coffre, e-mails d'alerte) ne servent que sous Windows.
- **Pas de service système** : le magasin tourne tant que la session est ouverte. Après un redémarrage, il faut rouvrir l'application.
- **Application non signée** : la première fois, il faut faire clic droit > Ouvrir. L'application retire elle-même l'attribut de quarantaine de ses fichiers. Lancée depuis le dossier Téléchargements, elle demande d'abord d'être glissée dans Applications.
- **Version illimitée liée au Mac** (H85) : l'empreinte vient de l'`IOPlatformUUID` du Mac, comme du `MachineGuid` sous Windows.

## Conséquences
- Un seul clic dans l'outil construit les deux versions, à partir des mêmes fichiers. Une correction de l'API ou de l'interface vaut pour les deux.
- La version Mac n'a jamais été essayée sur un vrai Mac (⚠️ H86). Sa première installation tient lieu d'essai.
- Mac Intel, domaine OVH et démarrage avec le Mac : rien de tout cela n'est prévu. Le magasin qui en a besoin prend un PC Windows.
- Le Mac doit rester allumé, sans veille, la session ouverte.
- Tâche : T-110.
