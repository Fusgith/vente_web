# ADR-0017 — L'installation du magasin tient dans un seul fichier .exe

Date : 21/12/2026 · Statut : **Accepté** — demande de l'utilisateur du 21/12/2026 (« des fichiers d'installation .EXE autonomes avec proposition de création de raccourci au bureau, au lieu de me faire un dossier de l'entreprise »). Complète l'ADR-0007 et l'ADR-0011 sans les remplacer.

## Contexte
`pnpm dist` livrait un dossier `Dist/<nom>/` de plusieurs milliers de fichiers, à copier tel quel sur le PC serveur. Copié à moitié, déplacé ou vidé par une manipulation, il perdait des fichiers (cas vu le 21/12 : `app\api\dist` disparu) et « Vérifier ce PC » ne savait que le signaler.

## Décision
- `pnpm dist` construit le dossier dans `Dist/.construction/<nom>/`, puis l'emballe dans **`Dist/<Nom> - Installation.exe`** : le programme `tools/installateur` (C# 5, `csc` de Windows, comme la fenêtre du magasin), puis le dossier en zip (`scripts/archives.mjs`), puis 16 octets : début du zip (8 octets) et `VWINST01`. Aucune dépendance ajoutée : .NET Framework 4.5 de Windows lit le zip (`System.IO.Compression`).
- Le programme demande les droits d'administrateur, propose le dossier (celui déjà installé, sinon `C:\VenteWeb\<nom>`) et la case **raccourci sur le Bureau**, arrête les services, remplace `app\` (jamais les données de `C:\ProgramData\VenteWeb`), puis ouvre « Gestion du magasin » sur « Installer ou mettre à jour ». Case décochée : le marqueur `app\sans-raccourci-bureau` empêche `installer.ps1` de poser le raccourci.
- Il se garde dans `C:\ProgramData\VenteWeb\installateur.exe`. `installateur.exe --reparer <dossier>` réécrit sans fenêtre les fichiers manquants : la fenêtre du magasin s'en servira pour réparer au lieu d'afficher « Il manque… » (T-114).
- La version Mac se construit depuis `Dist/.construction/<nom>/` (ADR-0015).

## Conséquences
- Le vendeur envoie un seul fichier ; la mise à jour se fait de la même façon (double-clic sur la nouvelle installation).
- Un exe construit avec les paramètres du magasin contient ses secrets : jamais partagé hors du magasin, comme le dossier avant lui.
- Taille limitée à 4 Go (zip sans zip64 de décalage) ; le dossier actuel en fait bien moins.
- « Éditeur inconnu » reste affiché par Windows : l'exe n'est pas signé.
