# Starting and stopping the shop on a Mac (ADR-0015), loaded by gestion.sh: the same steps as the
# Windows installer (installer.ps1), with the Mac's own tools. Everything stays in the user's own
# folder: ~/VenteWeb for the data, the application itself inside the .app.
# Uses SRC (the .app's app folder), DATA, APP, ENV_FILE and NODE, set by gestion.sh.

LOGS="$DATA/journaux"

env_get() { [ -f "$ENV_FILE" ] && sed -n "s/^$1=//p" "$ENV_FILE" | tail -1; }

env_set() {
  local tmp="$ENV_FILE.tmp"
  { grep -v "^$1=" "$ENV_FILE" 2>/dev/null; printf '%s=%s\n' "$1" "$2"; } >"$tmp" &&
    chmod 600 "$tmp" && mv -f "$tmp" "$ENV_FILE"
}

# Not 5432: a PostgreSQL already installed on this Mac keeps its port. Chosen free at each start (T-111).
PG_PORT="$(env_get DB_PORT)"
PG_PORT="${PG_PORT:-55432}"

# Taken when something answers there, a program of the system included (lsof sees only the user's).
port_free() { ! nc -z -G 1 127.0.0.1 "$1" >/dev/null 2>&1; }

# pick_port <key> <ports…>: the port already chosen while it stays free, otherwise the first free
# one. A port another program holds never stops the shop (T-111), as on Windows (installer.ps1).
pick_port() {
  local key="$1" port
  shift
  for port in $(env_get "$key") "$@"; do
    if port_free "$port"; then
      env_set "$key" "$port"
      return 0
    fi
  done
  FAIL="Aucun port libre de $1 à ${*: -1}."
  return 1
}

# Our own programs keep theirs: only a stopped one gets a new port.
choose_ports() {
  pg_running || pick_port DB_PORT $(seq 55432 55531) || return 1
  PG_PORT="$(env_get DB_PORT)"
  PG_PORT="${PG_PORT:-55432}"
  is_alive api || pick_port API_PORT $(seq 13000 13099) || return 1
  is_alive caddy && return 0
  pick_port HTTPS_PORT 443 $(seq 8443 8542) && pick_port HTTP_PORT 80 $(seq 8080 8179)
}

# The shop's address on a host, with its port when it is not the usual one.
shop_url() {
  local port
  port="$(env_get HTTPS_PORT)"
  case "$port" in "" | 443) printf 'https://%s' "$1" ;; *) printf 'https://%s:%s' "$1" "$port" ;; esac
}
cert_url() {
  local port
  port="$(env_get HTTP_PORT)"
  case "$port" in "" | 80) printf 'http://%s' "$1" ;; *) printf 'http://%s:%s' "$1" "$port" ;; esac
}

# This Mac's address on the shop's network, found again at each start (T-109); 127.0.0.1
# without any network, so the shop still opens at https://localhost on this Mac alone.
lan_ip() {
  local itf ip
  itf="$(route -n get default 2>/dev/null | awk '/interface:/ {print $2}')"
  [ -n "$itf" ] && ip="$(ipconfig getifaddr "$itf" 2>/dev/null)"
  [ -z "$ip" ] && ip="$(ipconfig getifaddr en0 2>/dev/null)"
  [ -z "$ip" ] && ip="$(ipconfig getifaddr en1 2>/dev/null)"
  printf '%s' "${ip:-127.0.0.1}"
}

pg() { local program="$1"; shift; "$APP/pgsql/bin/$program" "$@"; }

# Our own processes only, found by their command line, which names this shop's .env (T-120): a pid
# written in a file named a shell instead of the API, or another program after a restart of the Mac.
# One pid per line: the backups have two, the loop and the backup under way.
pid_of() {
  local env_re
  env_re="$(printf '%s' "$ENV_FILE" | sed 's/[][\.*^$+?(){}|]/\\&/g')"
  case "$1" in
    api) pgrep -U "$(id -u)" -f "env-file=$env_re api/dist/index\.js" ;;
    caddy) pgrep -U "$(id -u)" -f "caddy run .*envfile $env_re" ;;
    sauvegarde) pgrep -U "$(id -u)" -f "$env_re .*scripts/sauvegarde\.mjs" ;;
  esac
}
is_alive() { [ -n "$(pid_of "$1")" ]; }

api_healthy() {
  local port
  port="$(env_get API_PORT)"
  [ -n "$port" ] && curl -fsS -o /dev/null -m 3 "http://127.0.0.1:$port/healthz"
}
# PostgreSQL keeps its own pid file; after a sudden stop of the Mac, another program may have that pid.
pg_pid() { head -1 "$DATA/pgdata/postmaster.pid" 2>/dev/null; }
pg_running() {
  local pid
  pid="$(pg_pid)"
  [ -n "$pid" ] || return 1
  case "$(ps -ww -p "$pid" -o args= 2>/dev/null)" in *postgres*"$DATA/pgdata"*) return 0 ;; esac
  return 1
}

# The whole shop: the base, the API and the web server. One of them alone is a shop to restart.
shop_up() { pg_running && is_alive caddy && ! port_free "$(env_get HTTPS_PORT)" && api_healthy; }
# False once the .app was replaced or moved: the running programs are still the old ones.
version_applied() { [ "$APP" -ef "$SRC" ] && [ "$(cat "$SRC/version.txt" 2>/dev/null)" = "$(cat "$DATA/version-installee.txt" 2>/dev/null)" ]; }

# Folders, link to the application, .env and its secrets; FAIL says what went wrong.
prepare_folders() {
  mkdir -p "$DATA/fichiers" "$DATA/sauvegardes" "$DATA/caddy" "$LOGS" || {
    FAIL="Impossible de créer le dossier $DATA."
    return 1
  }
  # Caddy's settings name paths without quotes: the link keeps them free of spaces, wherever
  # the .app is (« Applications », a USB key…), and follows it after an update.
  if [ -e "$APP" ] && [ ! -L "$APP" ]; then
    FAIL="$APP existe déjà et n'est pas un lien vers l'application : renommez-le puis rouvrez."
    return 1
  fi
  ln -sfn "$SRC" "$APP"
  [ -f "$DATA/fichiers/logo-client.png" ] || cp "$SRC/logo-client.png" "$DATA/fichiers/" 2>/dev/null
  touch "$ENV_FILE" && chmod 600 "$ENV_FILE"
  if [ -z "$(env_get POSTGRES_PASSWORD)" ]; then
    "$NODE" "$APP/scripts/secrets.mjs" >>"$ENV_FILE" || {
      FAIL="Création des mots de passe de la base impossible."
      return 1
    }
  fi
  local ip api owner
  ip="$(lan_ip)"
  api="$(env_get API_PASSWORD)"
  owner="$(env_get OWNER_PASSWORD)"
  env_set LAN_IP "$ip"
  [ -n "$(env_get VAPID_SUBJECT)" ] || env_set VAPID_SUBJECT "https://$ip"
  env_set NODE_ENV production
  env_set APP_NAME "\"$APP_TITLE\""
  env_set API_HOST 127.0.0.1
  env_set TZ Indian/Antananarivo
  env_set LOG_LEVEL info
  env_set FILES_DIR "$DATA/fichiers"
  env_set BACKUP_STATUS_FILE "$DATA/derniere-sauvegarde.txt"
  choose_ports || return 1
  env_set DATABASE_URL "postgresql://vente_web_api:$api@127.0.0.1:$PG_PORT/vente_web"
  env_set MIGRATION_DATABASE_URL "postgresql://vente_web:$owner@127.0.0.1:$PG_PORT/vente_web"
}

# A new base the first time, with the same settings as on Windows (installer.ps1).
create_base() {
  [ -f "$DATA/pgdata/PG_VERSION" ] && return 0
  local pw="$DATA/.pg-init" log="$LOGS/postgresql-creation.log"
  printf '%s' "$(env_get POSTGRES_PASSWORD)" >"$pw" && chmod 600 "$pw"
  pg initdb -D "$DATA/pgdata" -U postgres --pwfile="$pw" -E UTF8 --locale=C \
    --locale-provider=icu --icu-locale=fr -A scram-sha-256 >>"$log" 2>&1 ||
    # Without ICU in this PostgreSQL, French sorting is lost but the shop still opens.
    pg initdb -D "$DATA/pgdata" -U postgres --pwfile="$pw" -E UTF8 --locale=C \
      -A scram-sha-256 >>"$log" 2>&1
  local rc=$?
  rm -f "$pw"
  if [ $rc -ne 0 ]; then
    FAIL="Création de la base impossible (journal : $log)."
    return 1
  fi
  # Only this Mac reaches the base: the API, the backups and nothing else.
  printf "\nlisten_addresses = '127.0.0.1'\nport = %s\nunix_socket_directories = ''\n" \
    "$PG_PORT" >>"$DATA/pgdata/postgresql.conf"
}

start_base() {
  pg_running && return 0
  # PostgreSQL refuses to start while the pid it left belongs to a living program, whichever it is.
  case "$(ps -ww -p "$(pg_pid)" -o args= 2>/dev/null)" in
    "" | *postgres*) ;;
    *) rm -f "$DATA/pgdata/postmaster.pid" ;;
  esac
  # The port on the command line wins over postgresql.conf, written once at creation.
  pg pg_ctl -D "$DATA/pgdata" -o "-p $PG_PORT" -l "$LOGS/postgresql.log" -w -t 60 start >/dev/null 2>&1 || {
    FAIL="La base ne démarre pas (journal : $LOGS/postgresql.log)."
    return 1
  }
}

as_postgres() {
  local program="$1"
  shift
  PGPASSWORD="$(env_get POSTGRES_PASSWORD)" pg "$program" -h 127.0.0.1 -p "$PG_PORT" -U postgres "$@"
}

# The tables are there: a version noted as installed is not enough (T-122).
base_filled() {
  [ -n "$(as_postgres psql -d vente_web -tAc "SELECT to_regclass('public.users')" 2>/dev/null)" ]
}

# After a new version of the application: a dump first, then roles, rights and migrations.
update_base() {
  local version stamp
  version="$(cat "$APP/version.txt" 2>/dev/null)"
  [ -n "$version" ] && [ "$version" = "$(cat "$DATA/version-installee.txt" 2>/dev/null)" ] &&
    base_filled && return 0
  if [ -n "$(as_postgres psql -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = 'vente_web'" 2>/dev/null)" ]; then
    stamp="$(date +%Y%m%d-%H%M%S)"
    as_postgres pg_dump -Fc -f "$DATA/sauvegardes/avant-mise-a-jour-$stamp.dump" vente_web \
      2>>"$LOGS/mise-a-jour.log" || {
      FAIL="Sauvegarde avant mise à jour impossible : rien n'a été changé."
      return 1
    }
  fi
  as_postgres psql -d postgres -q -v ON_ERROR_STOP=1 >>"$LOGS/mise-a-jour.log" 2>&1 <<SQL || {
SELECT 'CREATE ROLE vente_web LOGIN' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'vente_web') \gexec
SELECT 'CREATE ROLE vente_web_api LOGIN' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'vente_web_api') \gexec
ALTER ROLE vente_web PASSWORD '$(env_get OWNER_PASSWORD)';
ALTER ROLE vente_web_api PASSWORD '$(env_get API_PASSWORD)';
SELECT 'CREATE DATABASE vente_web OWNER vente_web' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'vente_web') \gexec
REVOKE ALL ON DATABASE vente_web FROM PUBLIC;
GRANT CONNECT ON DATABASE vente_web TO vente_web_api;
SQL
    FAIL="Préparation de la base impossible (journal : $LOGS/mise-a-jour.log)."
    return 1
  }
  "$NODE" --env-file="$ENV_FILE" "$APP/api/dist/cli/migrate.js" >>"$LOGS/mise-a-jour.log" 2>&1 || {
    FAIL="Mise à jour de la base impossible (journal : $LOGS/mise-a-jour.log)."
    return 1
  }
  base_filled || {
    FAIL="Les tables de la base n'ont pas été créées (journal : $LOGS/mise-a-jour.log)."
    return 1
  }
  printf '%s' "$version" >"$DATA/version-installee.txt"
}

# launch <log> <program> <arguments…>: a program that outlives this window. In a session of its own:
# macOS may stop everything left in an application's process group when that application quits.
launch() {
  "$NODE" -e '
    const [log, program, ...args] = process.argv.slice(1);
    const out = require("node:fs").openSync(log, "a");
    const options = { detached: true, stdio: ["ignore", out, out] };
    require("node:child_process").spawn(program, args, options).unref();
  ' "$@" 2>>"$1"
}

start_services() {
  export VW_APP="$APP" VW_DATA="$DATA" PGPORT="$PG_PORT"
  if ! is_alive api; then
    (cd "$APP" && launch "$LOGS/api.log" "$NODE" --env-file="$ENV_FILE" api/dist/index.js)
  fi
  if ! is_alive caddy; then
    launch "$LOGS/caddy.log" "$APP/caddy/caddy" run --adapter caddyfile \
      --config "$APP/caddy/Caddyfile-local" --envfile "$ENV_FILE"
  fi
  if ! is_alive sauvegarde; then
    # Every 15 minutes, like the Windows scheduled task (T-081).
    launch "$LOGS/sauvegarde-boucle.log" /bin/bash -c \
      'while :; do "$0" --env-file="$1" "$2"; sleep 900; done' \
      "$NODE" "$ENV_FILE" "$APP/scripts/sauvegarde.mjs"
  fi
  local try
  for try in $(seq 1 30); do
    api_healthy && break
    sleep 1
    is_alive api || break
  done
  if ! api_healthy; then
    FAIL="L'application ne répond pas (journal : $LOGS/api.log)."
    return 1
  fi
  for try in $(seq 1 10); do
    shop_up && return 0
    sleep 1
    is_alive caddy || break
  done
  FAIL="Le serveur web ne démarre pas (journal : $LOGS/caddy.log)."
  return 1
}

# From a clean state each time: whatever a half-stopped shop or an older version left is stopped first.
start_shop() {
  FAIL=""
  notify "Démarrage du magasin…"
  stop_shop
  prepare_folders && create_base && start_base && update_base && start_services
}

# Caddy waits for the tablets' open connections before it ends: 5 seconds, then it is stopped for good.
stop_one() {
  rm -f "$DATA/$1.pid" # written by versions before T-120
  is_alive "$1" || return 0
  kill $(pid_of "$1") 2>/dev/null
  for _ in 1 2 3 4 5; do is_alive "$1" || return 0; sleep 1; done
  kill -9 $(pid_of "$1") 2>/dev/null
}

stop_shop() {
  stop_one sauvegarde
  stop_one caddy
  stop_one api
  # Not through the link: it may still point to an .app that was moved or deleted.
  pg_running && "$SRC/pgsql/bin/pg_ctl" -D "$DATA/pgdata" -m fast -w stop >/dev/null 2>&1
}

# Caddy's own authority, which Safari must trust once for https://localhost.
root_cert() { printf '%s' "$DATA/caddy/pki/authorities/local/root.crt"; }
cert_trusted() { security verify-cert -q -L -p basic -c "$(root_cert)" >/dev/null 2>&1; }

trust_cert() {
  local crt
  crt="$(root_cert)"
  for _ in $(seq 1 20); do [ -f "$crt" ] && break; sleep 1; done
  [ -f "$crt" ] || return 1
  cert_trusted && return 0
  [ "$(dlg_buttons "Pour que Safari ouvre le magasin sans alerte, ce Mac doit approuver son certificat, une seule fois. macOS va demander votre mot de passe de session." "Plus tard" "Approuver")" = "Approuver" ] ||
    return 1
  security add-trusted-cert -r trustRoot -k "$HOME/Library/Keychains/login.keychain-db" "$crt" \
    >>"$LOGS/certificat.log" 2>&1
}

admin_made() { [ -f "$DATA/premier-admin.ok" ]; }

# The first administrator, once: the provisional password shows in a box it can be copied from.
first_admin() {
  admin_made && return 0
  local login name out pw log="$LOGS/premier-admin.log"
  login="$(dlg_input "Premier lancement : choisissez l'identifiant de l'administrateur (sans espace)." "Suivant" "admin")"
  [ -n "$login" ] || return 1
  name="$(dlg_input "Nom complet de l'administrateur :" "Créer le compte")"
  [ -n "$name" ] || return 1
  out="$(cd "$APP" && "$NODE" --env-file="$ENV_FILE" api/dist/cli/admin-bootstrap.js \
    --identifiant "$login" --nom "$name" 2>&1)"
  pw="$(printf '%s\n' "$out" | sed -n 's/^Mot de passe provisoire[^:]*: //p' | tail -1)"
  case "$out" in *"existe déjà"*) : >"$DATA/premier-admin.ok"; return 0 ;; esac # a restored base
  if [ -z "$pw" ]; then
    # No password in it: none was made. A program crash says nothing useful to the user.
    printf '%s\n%s\n' "$(date)" "$out" >>"$log"
    case "$out" in
      *"Node.js v"*)
        [ "$(dlg_buttons "Le compte n'a pas été créé : erreur du programme. Envoyez le fichier « premier-admin.log » à la personne qui vous a fourni l'application." "Fermer" "Montrer le fichier")" = "Montrer le fichier" ] &&
          open -R "$log"
        ;;
      *) dlg_buttons "Le compte n'a pas été créé : $(printf '%s' "$out" | tail -2)" "OK" >/dev/null ;;
    esac
    return 1
  fi
  : >"$DATA/premier-admin.ok"
  dlg_input "Compte « $login » créé. Notez ce mot de passe provisoire : il ne sera plus affiché. L'application demandera d'en choisir un autre à la première connexion." "C'est noté" "$pw" >/dev/null
}

save_now() {
  export VW_APP="$APP" VW_DATA="$DATA" PGPORT="$PG_PORT"
  "$NODE" --env-file="$ENV_FILE" "$APP/scripts/sauvegarde.mjs" >>"$LOGS/sauvegarde-boucle.log" 2>&1
}
