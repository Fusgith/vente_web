# What the window checks at each launch and on « Vérifier » (ADR-0015), loaded by gestion.sh.
# Everything the shop needs travels inside the .app: what can still be missing is the Mac itself
# (Apple chip, macOS version) or macOS's permission to run the programs. A port taken is not in the
# way: the next start takes another free one (serveur.sh, T-111).

# add_check <1|0> <label> <detail> [what to do] [fix]: REPORT for the window; the first fix kept.
add_check() {
  if [ "$1" = 1 ]; then
    REPORT="$REPORT[OK] $2 : $3"$'\n'
  else
    REPORT="$REPORT[À RÉGLER] $2 : $3"$'\n'"      → $4"$'\n'
    CHECKS_OK=0
    [ -z "$FIX" ] && FIX="${5:-}"
    # Only a stopped shop or a certificate to trust are not in the way of starting.
    case "${5:-}" in start | cert) ;; *) BLOCKED=1 ;; esac
  fi
}

# Who listens on a port: empty when free.
port_owner() { lsof -nP -iTCP:"$1" -sTCP:LISTEN -t 2>/dev/null | head -1; }

check_port() {
  local port="$1" ours="$2" pid
  pid="$(port_owner "$port")"
  if [ -z "$pid" ] || [ "$pid" = "$ours" ]; then
    add_check 1 "Port $port" "libre pour le magasin"
  else
    add_check 1 "Port $port" "pris par « $(ps -p "$pid" -o comm= 2>/dev/null | xargs basename 2>/dev/null) » : le magasin en prend un autre libre au démarrage"
  fi
}

run_checks() {
  REPORT=""
  CHECKS_OK=1
  BLOCKED=0
  FIX=""
  local version major minor
  if [ "$(sysctl -n hw.optional.arm64 2>/dev/null)" = 1 ]; then
    add_check 1 "Processeur" "puce Apple"
  else
    add_check 0 "Processeur" "Intel" \
      "Cette version demande un Mac à puce Apple (M1 ou plus récent). Menu Pomme > « À propos de ce Mac » indique la puce."
  fi
  # Node.js 24 is built for macOS 13.5 at least.
  version="$(sw_vers -productVersion 2>/dev/null)"
  major="${version%%.*}"
  minor="$(printf "%s" "$version" | cut -d. -f2)"
  if [ "${major:-0}" -gt 13 ] 2>/dev/null || { [ "${major:-0}" -eq 13 ] && [ "${minor:-0}" -ge 5 ]; } 2>/dev/null; then
    add_check 1 "macOS" "version $version"
  else
    add_check 0 "macOS" "version $version trop ancienne" \
      "Installez macOS 13.5 (Ventura) ou plus récent : Réglages > Mise à jour de logiciels." update
  fi
  local missing="" file
  for file in node/node pgsql/bin/pg_ctl pgsql/bin/postgres caddy/caddy api/dist/index.js web/index.html; do
    [ -e "$SRC/$file" ] || missing="$missing $file"
  done
  if [ -z "$missing" ]; then
    add_check 1 "Fichiers de l'application" "complets"
  else
    add_check 0 "Fichiers de l'application" "il manque$missing" \
      "Téléchargez de nouveau l'application et remplacez-la dans le dossier Applications."
  fi
  if "$NODE" --version >/dev/null 2>&1 && "$SRC/pgsql/bin/pg_ctl" --version >/dev/null 2>&1 &&
    "$SRC/caddy/caddy" version >/dev/null 2>&1; then
    add_check 1 "Programmes" "autorisés par macOS"
  else
    add_check 0 "Programmes" "bloqués par macOS" \
      "Réglages > Confidentialité et sécurité : cliquez « Ouvrir quand même », puis rouvrez l'application." security
  fi
  local api https http
  api="$(env_get API_PORT)"
  https="$(env_get HTTPS_PORT)"
  http="$(env_get HTTP_PORT)"
  check_port "$PG_PORT" "$(head -1 "$DATA/pgdata/postmaster.pid" 2>/dev/null)"
  check_port "${api:-13000}" "$(pid_of api)"
  check_port "${https:-443}" "$(pid_of caddy)"
  check_port "${http:-80}" "$(pid_of caddy)"
  if api_healthy; then
    add_check 1 "Magasin" "en marche, $(shop_url localhost) sur ce Mac"
  else
    add_check 0 "Magasin" "arrêté" "Cliquez « Démarrer »." start
  fi
  if [ -f "$(root_cert)" ]; then
    if cert_trusted; then
      add_check 1 "Certificat" "approuvé par ce Mac"
    else
      add_check 0 "Certificat" "pas encore approuvé : Safari affichera une alerte" \
        "Cliquez « Approuver le certificat » ; macOS demande votre mot de passe." cert
    fi
  fi
  if [ -f "$DATA/derniere-sauvegarde.txt" ]; then
    add_check 1 "Dernière sauvegarde" "$(head -1 "$DATA/derniere-sauvegarde.txt" | cut -c1-16 | tr T ' ') (heure universelle)"
  fi
}

# The report, with one button for the first thing to fix when there is a fix.
show_checks() {
  run_checks
  local head label choice
  if [ "$CHECKS_OK" = 1 ]; then head="Tout est prêt."; else head="Il reste quelque chose à régler."; fi
  case "$FIX" in
    update) label="Ouvrir la mise à jour" ;;
    security) label="Ouvrir les réglages de sécurité" ;;
    start) label="Démarrer" ;;
    cert) label="Approuver le certificat" ;;
    *) label="" ;;
  esac
  if [ -n "$label" ]; then
    choice="$(dlg_buttons "$head"$'\n\n'"$REPORT" "Fermer" "$label")"
  else
    choice="$(dlg_buttons "$head"$'\n\n'"$REPORT" "Fermer")"
  fi
  [ "$choice" = "$label" ] || return 0
  case "$FIX" in
    update) open "x-apple.systempreferences:com.apple.preferences.softwareupdate" ;;
    security) open "x-apple.systempreferences:com.apple.preference.security?General" ;;
    start) action_start ;;
    cert) trust_cert ;;
  esac
}
