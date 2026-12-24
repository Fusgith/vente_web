# Dist

Livrables construits depuis `Source/` ; contenu reproductible, non versionné (voir `.gitignore`),
jamais modifié à la main.

- `<nom-simplifié>/` — dossier Windows tout-en-un d'un magasin (ADR-0007, T-080), construit par
  l'outil de distribution (bouton de l'atelier, `Ouvrir l'atelier.vbs`, T-102) ou par
  `pnpm dist --nom "…" [--nom-court "…"] [--client <paramètres>]
  [--illimitee | --fin-essai AAAA-MM-JJ]` depuis `Source/`.
  Sans `--illimitee`, c’est une version d’essai de 30 jours (ADR-0012).
  Le dossier est scellé : ne rien y modifier à la main, l’application se verrouillerait (ADR-0013).
  Au magasin : double-clic sur `Gestion du magasin.exe` (ADR-0011) ; mode d'emploi : `LISEZ-MOI.txt`.
  Avec `--client` (modèle : `Source/infra/windows/client.env.example`), il contient les secrets
  du magasin : à transporter tel quel, jamais à partager.
- `<nom-simplifié>-mac-<AAAA-MM-JJ-HHhMM>.zip` — version Mac du même magasin (ADR-0015, T-110) : `<Nom>.app` et
  `LISEZ-MOI.txt`, faits à partir du dossier Windows par la case « Aussi la version Mac » de l’outil
  ou par `node scripts/dist-mac.mjs --dossier <nom-simplifié>`.
- `.telechargements/` — programmes tiers (Node.js, PostgreSQL, Caddy, WinSW, WireGuard ; pour le Mac : Node.js, PostgreSQL, Caddy, argon2), téléchargés
  une fois et vérifiés par empreinte SHA-256 (`Source/scripts/dist.mjs`) ; Caddy avec son module OVH
  n'a pas de version officielle : il est compilé une fois (commande donnée par `pnpm dist` s'il manque).
- `.outil/` — ce que garde l'outil de distribution : logo de l'application, et par magasin ses noms,
  ses paramètres (secrets), son logo et le choix essai ou illimitée.
