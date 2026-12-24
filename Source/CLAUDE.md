# Source/ — monorepo (guide court)

Lire d'abord `../CLAUDE.md`. Ici : commandes et structure. Détail : `../Docs/02-cdc-technique.md`.

## Commandes (depuis `Source/`)

- `pnpm install` — dépendances (Node ≥ 22.12 ; version de pnpm pilotée par `packageManager`). Sans droits admin
  sous Windows : `corepack enable --install-directory "%APPDATA%\npm" pnpm` crée le shim `pnpm` dans le PATH utilisateur.
- `pnpm demarrer` (ou bouton « Démarrer » de l’atelier) — tout en un : Docker Desktop, `.env` depuis `.env.example` s'il manque, base, migrations, seed, `pnpm dev`, navigateur.
- `pnpm dev` — API (`tsx watch`, port 3000) + PWA (Vite, port 5173, proxy `/api` et `/socket.io`).
- `pnpm db:up` / `pnpm db:down` — PostgreSQL 16 de dev (`infra/docker-compose.yml`, lit `.env`).
- Pré-commit (T-010b) : Prettier + ESLint sur les fichiers indexés de `Source/` (`.githooks/pre-commit`, activé par `pnpm install`).
- `pnpm lint` · `pnpm typecheck` · `pnpm test` · `pnpm format:check` · `pnpm build` ; `pnpm check` enchaîne tout.
- `pnpm dist --nom "Épicerie Rasoa" --nom-court "Rasoa"` — installation au nom voulu : un seul fichier `../Dist/<Nom> - Installation <AAAA-MM-JJ HHhMM>.exe` (ADR-0006, ADR-0017), construit depuis `../Dist/.construction/<nom-simplifié>/` ; sans `--nom`, le nom par défaut (`packages/shared/src/brand.json`).
- Outil de distribution (`scripts/outil.mjs`, T-102), ouvert depuis l’atelier — la même chose sans terminal, dans le navigateur : logos, paramètres du magasin, construction, version d’essai ou illimitée (ADR-0012). `dist.mjs` scelle l’API livrée (`scripts/sceller.mjs`, ADR-0013) : un fichier modifié à la main verrouille l’application.
- `node scripts/dist-mac.mjs --dossier <nom-simplifié>` (T-110, ADR-0015) — après `pnpm dist`, version Mac `../Dist/<nom-simplifié>-mac-<AAAA-MM-JJ-HHhMM>.zip` (`.app`, kit `infra/mac`) ; c’est la case « Aussi la version Mac » de l’outil. Ouverte de n’importe où, l’application s’installe et se met à jour seule (`outils/installation.sh`, T-125, H93). Premier essai sur un vrai Mac (M1) le 23/12/2026 (H86, T-119).
- Double-clic sur `../Ouvrir l'atelier.vbs` (`tools/atelier`, T-103) — atelier du concepteur : démarrer/arrêter, comptes et mots de passe de démonstration, remise des comptes (`pnpm --filter @vente-web/api db:demo-accounts`), repartir de zéro, outil de distribution, GitHub, effacer une version client installée sur ce PC (`desinstaller.ps1`, T-117).
- `tools/installateur` (T-113, ADR-0017) — programme de l’installation en un seul fichier, emballé par `scripts/installateur.mjs`.
- `tools/magasin` (T-104, ADR-0011) — fenêtre du magasin `Gestion du magasin.exe`, compilée par `scripts/fenetre-magasin.mjs` pendant `pnpm dist` ; elle partage avec l’atelier les fichiers listés dans ce script (C# 5, `csc` de Windows). Jamais de `.cmd` ni de terminal pour l’utilisateur.
- `pnpm --filter @vente-web/api <script>` pour cibler un paquet ; `pnpm test:watch` en développement.

## Structure

- `apps/api` — Fastify 5 ; `src/index.ts` (démarrage), `src/app.ts` (`buildApp`, testable avec `inject`), `src/env.ts` (zod), `src/routes/*`.
- `apps/web` — React 19 + Vite + PWA + Tailwind v4 ; libellés français dans `src/labels.ts`, jamais dans la logique.
- `packages/shared` — règles pures (formats RG-FMT-01, remises, numérotation…) sans base ni réseau ; compilé en `dist/` (`tsc -b`), consommé en source (`development`) par Vite/tsx.
- `packages/config` — `tsconfig.base.json`, ESLint (flat), Prettier.
- `infra/` — Docker Compose dev ; prod, Caddy, sauvegardes : T-080/T-081.
- `apps/web/guide` — guide d’utilisation (T-107) : `index.html` + captures, réunis en un seul `guide.html` par `plugin.ts`. Un écran qui change → refaire ses captures : `GUIDE_CAPTURES=1 DATABASE_URL=… pnpm e2e guide-captures`.
- Tests : Vitest à la racine (`vitest.config.ts` → projets `shared`, `api`, `web`) ; bout-en-bout : `DATABASE_URL=… pnpm e2e` (Playwright, `e2e/`, T-083) recrée `<base>_e2e`, lance l’API (port 3100) et Vite (port 5180).

## Conventions

- Code en anglais selon `../Docs/glossaire.md` ; commentaires : le _pourquoi_ + la règle `RG-*` citée.
- Fichiers < 400 lignes ; `any` interdit sans justification ; imports de type avec `import type`.
- `.env` jamais commité ; variables documentées dans `.env.example` et validées dans `apps/api/src/env.ts`.
- Nouvelle dépendance → justification dans `../Docs/journal.md`.
