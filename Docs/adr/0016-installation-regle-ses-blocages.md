# ADR-0016 — L'installation règle elle-même ce qui la bloquait

Date : 17/12/2026 · Statut : **Accepté** — demande de l'utilisateur du 17/12/2026 (« je ne veux pas de ce genre de blocage […] il faut que l'installation règle le problème quel que soit le message de blocage »). Complète l'ADR-0007, l'ADR-0011 et l'ADR-0015 sans les remplacer.

## Contexte
« Vérifier ce PC » affichait « À régler avant d'installer » et le bouton d'installation restait grisé dans quatre cas :
- un port pris par un autre programme (5432 par un PostgreSQL déjà là, 3000, 80, 443, 53) ;
- un dossier ouvert depuis une clé USB, un partage réseau ou les documents d'un utilisateur ;
- un domaine sans ses clés OVH ;
- et, sur Mac, un port pris.

L'utilisateur ne veut plus de message de ce genre : l'installation doit régler le problème elle-même.

## Décision
- **Ports choisis libres et écrits dans le `.env`** (`DB_PORT`, `API_PORT`, `HTTPS_PORT`, `HTTP_PORT`) :
  - la base et l'API ne servent que ce PC : 15432 et plus pour la base, 13000 et plus pour l'API (sur Mac : 55432 et plus, 13000 et plus) ;
  - 443 et 80 d'abord, sinon 8443 et 8080 et plus : l'adresse porte alors son port, par exemple `https://192.168.1.20:8443` ;
  - un port déjà choisi est gardé tant qu'il est libre : les tablettes gardent leur adresse ;
  - les services de l'application sont arrêtés avant le choix des ports, pour que leurs propres ports soient vus libres.
  Caddy, l'API, la sauvegarde, la restauration et la fenêtre suivent ces variables. Sans elles, les anciennes valeurs restent la règle (443, 80, 3000, 5432).
- **Dossier copié sur le disque du PC** : ouvert depuis un disque qui n'est pas fixe, ou sous `C:\Users`, l'installateur copie le dossier dans `C:\VenteWeb\<nom>` et continue depuis la copie. Le raccourci du bureau ouvre la fenêtre de la copie ; le dossier d'origine peut être retiré.
- **Domaine sans clés OVH** : le magasin est installé sur son réseau local, comme sans domaine (ADR-0009). Le domaine viendra avec une mise à jour qui porte ces clés.
- **Port 53 pris** : pas de DNS local. La box doit renvoyer le domaine vers le PC.
- **« Vérifier ce PC »** dit « Réglé par l'installation » pour ces cas (ton Info, n'empêche pas d'installer). Ne restent « À régler avant d'installer » que les cas qu'aucun logiciel ne règle : Windows trop ancien, fichiers manquants dans le dossier, programme bloqué par l'antivirus.

## Conséquences
- Plus aucun port fixe dans les scripts du magasin, en dehors des valeurs par défaut des anciennes installations.
- Une ancienne installation passe à la mise à jour de la base sur 5432 à 15432. L'API garde 3000.
- L'accès à distance (ADR-0008) garde le port 443 sur l'adresse du tunnel : le relais OVH y renvoie toujours.
- Version Mac : mêmes règles au démarrage de l'application (`serveur.sh`), toujours jamais essayée sur un vrai Mac (H86).
