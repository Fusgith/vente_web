# ADR-0012 — Version d'essai sans clé : une case « Version illimitée », sinon une date de fin

Date : 16/12/2026 · Statut : **Accepté** — décision de l'utilisateur du 16/12/2026 (« Soit je coche juste version illimitée, soit ça devient un essai ne nécessitant pas une clé »). Remplace l'ADR-0010.

## Contexte
La demande du 28/10/2026 tient en deux points : limiter l'application dans le temps et éviter les copies, le tout réglé dans l'outil de distribution. L'ADR-0010 y répondait par une clé signée, propre à chaque PC serveur : le magasin lisait un code à l'écran, l'envoyait, attendait sa clé et la saisissait, même pour un essai. C'était trop compliqué pour faire goûter l'application.

## Décision
- **Le choix se fait à la construction**, dans l'outil de distribution : case « Version illimitée », sinon « Dernier jour de l'essai » (30 jours proposés). Sans choix explicite, `dist.mjs` construit un essai de 30 jours : un oubli ne donne jamais une version illimitée.
- **Rien à saisir au magasin**, ni code ni clé. `dist.mjs` écrit la date dans le module `trial-end.js` de l'API construite. Dans le code source la date est vide : le développement et les tests ne se verrouillent jamais.
- **Date fixe, et non un nombre de jours après l'installation** : recopier le dossier ou le réinstaller ne rallonge pas l'essai. Toute copie d'un essai s'arrête le même jour.
- **Après le dernier jour** (heure de Madagascar), toute l'application se verrouille ; l'écran dit de demander la version complète. Elle s'installe par-dessus et garde les données.
- **Horloge reculée** de plus d'un jour : verrou jusqu'à la remise à l'heure (H83, inchangée).

## Conséquences
- Une version **illimitée** peut être recopiée par celui qui l'a achetée. Une protection par PC demanderait soit une clé, soit un contrôle en ligne ; à reprendre avec le serveur OVH si le besoin se confirme.
- Un informaticien peut modifier les fichiers livrés et retirer la date : la protection vise l'usage normal, pas l'attaque.
- Prolonger un essai, c'est reconstruire le dossier avec une autre date et l'installer par-dessus.
- `version.txt` porte « (essai au JJ/MM/AAAA) » : la fenêtre du magasin voit ainsi la version complète comme une mise à jour.
- Aucune clé du vendeur à garder ni à sauvegarder. Aucune clé n'avait été émise.
- Tâche : T-105.
