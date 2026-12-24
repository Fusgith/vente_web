# The application installs and updates itself (T-125, H93), loaded by gestion.sh: opened from
# anywhere (Downloads, a USB key, the hidden read-only place macOS runs downloads from), it puts
# itself in Applications in place of the older one, then goes on from there. The user never drags,
# replaces or stops anything: the start that follows stops the old shop and updates its base.

SELF_PATH="Contents/Resources/outils/gestion.sh"

# The programs without which a copy cannot serve the shop.
app_complete() {
  local file
  for file in node/node pgsql/bin/pg_ctl pgsql/bin/postgres caddy/caddy api/dist/index.js web/index.html; do
    [ -e "$1/$file" ] || return 1
  done
}

# When an application was built, as a number that sorts (202612240839); 0 when it does not say.
build_key() {
  local key
  key="$(sed -n 's|.* du \(..\)/\(..\)/\(....\) \(..\):\(..\).*|\3\2\1\4\5|p' \
    "$1/Contents/Resources/app/version.txt" 2>/dev/null | head -1)"
  printf '%s' "${key:-0}"
}

all_processes() { ps -x -ww -U "$(id -u)" -o pid= -o ppid= -o args= 2>/dev/null; }

# Another window is copying, creating or migrating the base: never cut that short.
base_busy() {
  case "$(all_processes)" in
    *"$APP/api/dist/cli/migrate.js"* | *"$APP/pgsql/bin/initdb"* | *"$APP/pgsql/bin/pg_dump"* | *"ditto --noqtn "*) return 0 ;;
  esac
  return 1
}

# Closes the management windows left open, an older version's included: two of them would start
# and stop the same shop. The shop itself keeps running.
close_other_windows() {
  local list pid parent args bundle try others=""
  list="$(all_processes)"
  while read -r pid parent args; do
    # This window, and the copy of it that is reading the list.
    { [ "$pid" = "$$" ] || [ "$parent" = "$$" ]; } && continue
    case "$args" in "/bin/bash "*"/$SELF_PATH") ;; *) continue ;; esac
    bundle="${args#/bin/bash }"
    # Another application may be built the same way: only ours, by its identifier.
    grep -q 'mg\.venteweb\.' "${bundle%/$SELF_PATH}/Contents/Info.plist" 2>/dev/null || continue
    others="$others $pid"
  done <<<"$list"
  [ -n "$others" ] || return 0
  for try in $(seq 1 300); do base_busy || break; sleep 1; done
  local dialogs=""
  for pid in $others; do dialogs="$dialogs $(pgrep -P "$pid" osascript)"; done
  # The windows' programs first: closing a dialog alone would make them open the next one.
  kill $others 2>/dev/null
  [ -n "${dialogs// /}" ] && kill $dialogs 2>/dev/null
  return 0
}

# copy_app <destination>: a complete copy beside it first, then the swap; a failure at any step
# leaves the older application as it was.
copy_app() {
  local dest="$1" new old log="$LOGS/installation.log"
  new="$(dirname "$dest")/.$(basename "$dest" .app).nouveau"
  old="$(dirname "$dest")/.$(basename "$dest" .app).ancien"
  mkdir -p "$LOGS" "$(dirname "$dest")" 2>/dev/null
  rm -rf "$new" "$old" 2>/dev/null
  if ! ditto --noqtn "$BUNDLE" "$new" 2>>"$log" || ! app_complete "$new/Contents/Resources/app"; then
    rm -rf "$new" 2>/dev/null
    return 1
  fi
  if [ -e "$dest" ] && ! mv "$dest" "$old" 2>>"$log"; then
    rm -rf "$new" 2>/dev/null
    return 1
  fi
  if ! mv "$new" "$dest" 2>>"$log"; then
    [ -e "$old" ] && mv "$old" "$dest"
    rm -rf "$new" 2>/dev/null
    return 1
  fi
  rm -rf "$old" 2>/dev/null
  return 0
}

# Goes on as the installed application, in this same program: macOS has nothing more to allow.
continue_from() {
  xattr -dr com.apple.quarantine "$1" 2>/dev/null
  export VW_INSTALLED=1
  exec /bin/bash "$1/Contents/MacOS/gestion"
}

install_app() {
  [ -n "${VW_INSTALLED:-}" ] && return 0
  local name dest system="/Applications" own="$HOME/Applications" folder
  name="$(printf '%s' "$APP_TITLE" | tr '/:' '--').app"
  [ "$BUNDLE" -ef "$system/$name" ] && return 0
  [ "$BUNDLE" -ef "$own/$name" ] && return 0
  app_complete "$SRC" || return 0 # a damaged download: the checks that follow say it
  # Where it already is; otherwise Applications, or the user's own when that one is not theirs.
  if [ ! -e "$system/$name" ] && { [ -e "$own/$name" ] || [ ! -w "$system" ]; }; then
    folder="$own"
  else
    folder="$system"
  fi
  dest="$folder/$name"
  # An older download opened by mistake never replaces a newer application: that one opens.
  if app_complete "$dest/Contents/Resources/app" && [ "$(build_key "$dest")" -ge "$(build_key "$BUNDLE")" ]; then
    continue_from "$dest"
  fi
  notify "Installation en cours, une minute environ…"
  copy_app "$dest" && continue_from "$dest"
  if [ -e "$dest" ]; then
    # Never two versions side by side: the older one would be opened again one day.
    [ "$(dlg_buttons "macOS n'a pas permis de remplacer l'ancienne application. Mettez-la à la corbeille, puis ouvrez de nouveau celle-ci : vos ventes sont gardées." "Fermer" "Montrer l'ancienne application")" = "Montrer l'ancienne application" ] &&
      open -R "$dest"
  else
    dlg_buttons "L'application n'a pas pu s'installer. Vérifiez qu'il reste au moins 2 Go libres sur ce Mac, puis ouvrez-la de nouveau." "OK" >/dev/null
  fi
  exit 0
}
