# ADR-0013 — Dossier scellé, version illimitée liée au PC serveur

Date : 17/12/2026 · Statut : **Accepté** — demande de l'utilisateur du 17/12/2026 (« corrige et ameliore la protection de limite »). Complète l'ADR-0012, qui reste en vigueur : aucune clé, aucun code.

## Contexte
L'ADR-0012 laissait deux portes ouvertes : changer la date de l'essai dans un fichier texte suffisait pour le prolonger, et une version illimitée se recopiait sans limite. L'utilisateur veut une meilleure protection, sans rien de plus à saisir (16/12/2026) et sans serveur OVH pour l'instant.

## Décision
- **Le dossier est scellé à la construction** (`scripts/sceller.mjs`). L'API construite est rendue illisible (minifiée, sans commentaires ni fichiers de débogage), puis le dernier jour, la date de construction et l'empreinte de chaque fichier de l'API sont signés (Ed25519) dans `api/dist/sceau`. La clé privée est créée pour ce dossier et jetée aussitôt : rien à garder, rien à voler.
- **L'API vérifie le sceau à son démarrage** (`src/seal.ts`). Date changée, fichier modifié ou sceau absent : l'application se verrouille. Lancée depuis le code source (développement, tests), elle ne vérifie rien.
- **La version illimitée se lie seule au premier PC serveur** où elle démarre, dans les 30 jours de sa construction (H85). Le PC est reconnu par une empreinte de l'identifiant de Windows (`MachineGuid`), gardée dans `settings.trial`. Sur ce PC, elle ne se verrouille jamais, même si l'horloge est fausse.
- **Sur un autre PC**, elle marche 15 jours en l'annonçant à l'écran de connexion, puis se verrouille. Un magasin dont le PC tombe en panne restaure sa sauvegarde ailleurs et continue de vendre, le temps de recevoir une version reconstruite.
- **Une version reconstruite** se lie au PC où elle est installée : c'est ainsi qu'un magasin change de PC serveur.
- **Dans le doute, on ne bloque pas celui qui a payé** : identifiant de Windows illisible, pas de verrou.

## Conséquences
- `version.txt` porte la date et l'heure de construction : la fenêtre du magasin voit toute reconstruction comme une mise à jour.
- Après l'achat, installer dans les 30 jours ; sinon, reconstruire le dossier.
- Réinstaller Windows change l'identifiant : c'est un autre PC, donc 15 jours pour reconstruire.
- Ce que cela n'empêche pas : copier et installer une version illimitée ailleurs pendant ses 30 premiers jours ; cloner le disque entier ; un informaticien qui réécrit la vérification. Seul un contrôle en ligne fermerait ces portes : à reprendre avec le serveur OVH.

## Alternatives écartées
- Clé par PC (ADR-0010) : refusée par l'utilisateur, trop compliquée.
- Programme compilé en un seul `.exe` ou code brouillé : dépendance de plus et pannes difficiles à comprendre, pour un gain faible contre un informaticien.
- Verrou immédiat sur un autre PC : un magasin en panne ne pourrait plus vendre.
