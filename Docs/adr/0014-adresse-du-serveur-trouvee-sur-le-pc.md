# ADR-0014 — Adresse du serveur trouvée sur le PC, application ouverte aussi à https://localhost

Date : 17/12/2026 · Statut : **Accepté** — demandes de l'utilisateur du 17/12/2026 (« Et si le PC serveur du client n'est pas cette adresse ? » ; « Si le client veut juste tester sur un seul PC, et créer tous les comptes sur ce seul PC, fait en sorte que l'appli se lance qd meme »). Complète ADR-0009 sans le remplacer ; seule la phrase « seul `LAN_IP` est obligatoire » ne vaut plus.

## Contexte
ADR-0009 sert le magasin sans domaine à `https://<LAN_IP>`, adresse saisie dans l'outil de distribution avant la construction. Le vendeur ne la connaît pas toujours ; si elle est fausse, ou si la box en donne une autre, Caddy n'a pas de certificat pour l'adresse tapée et l'application ne s'ouvre nulle part, pas même sur le serveur. Un client qui veut seulement essayer sur un PC, sans réseau, ne peut rien faire.

## Décision
- **`LAN_IP` n'est plus un paramètre** de construction : l'installateur prend l'adresse IPv4 du PC (`adresse.ps1` : celle de la carte qui a une passerelle, sinon la première, sinon `127.0.0.1`) et l'écrit dans le `.env` des données.
- **Chaque démarrage** (`services.ps1 demarrer`) la reprend si elle a changé et redémarre Caddy et le DNS local, qui la lisent. « Vérifier ce PC » signale l'écart et propose « Prendre la nouvelle adresse » sans redémarrer le PC.
- **Sans domaine**, Caddy sert aussi `https://localhost` (même autorité interne, déjà approuvée sur le serveur) et n'est plus lié à une adresse : l'application s'ouvre toujours sur le serveur, même sans réseau. La fenêtre du magasin ouvre cette adresse-là ; elle affiche celle des tablettes à part, ou « Aucun réseau ».
- **Avec un domaine**, rien ne change pour les appareils ; seule l'adresse locale suit le PC (la box doit toujours donner le serveur comme DNS).
- Essai sur un seul PC : aucun code nouveau. Tant qu'aucun poste n'est déclaré (H71), tous les rôles se connectent depuis ce PC.

## Conséquences
- Rien à saisir sur l'adresse à la construction. Réserver l'adresse sur la box reste conseillé : si elle change, les tablettes doivent ouvrir la nouvelle ; le certificat d'autorité qu'elles ont installé reste valable (Caddy signe un nouveau certificat pour la nouvelle adresse).
- `https://localhost` et `https://<LAN_IP>` sont deux origines : sessions et données hors ligne du navigateur séparées sur le serveur.
- Tâche : T-109.
