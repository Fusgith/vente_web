#!/bin/bash
# The shop's management and launch window on a Mac (ADR-0015), opened by a double-click on the
# .app: checks the Mac, starts the shop, then offers open, stop, check, save and the guide.
# Never a Terminal window: every message is a macOS window (dialogues.sh).
export PATH=/usr/bin:/bin:/usr/sbin:/sbin
export LANG=fr_FR.UTF-8 LC_ALL=fr_FR.UTF-8

OUTILS="$(cd "$(dirname "$0")" && pwd)"
RES="$(dirname "$OUTILS")"
BUNDLE="$(cd "$RES/../.." && pwd)"
SRC="$RES/app"
DATA="$HOME/VenteWeb"
APP="$DATA/app"
ENV_FILE="$DATA/.env"
NODE="$SRC/node/node"
APP_TITLE="$(cat "$RES/nom.txt" 2>/dev/null)"
[ -n "$APP_TITLE" ] || APP_TITLE="Gestion du magasin"

. "$OUTILS/dialogues.sh"
. "$OUTILS/serveur.sh"
. "$OUTILS/verifier.sh"

A_OPEN="Ouvrir l'application"
A_START="Démarrer le magasin"
A_ADMIN="Créer le compte administrateur"
A_STOP="Arrêter le magasin"
A_ADDRESS="Adresse pour les tablettes et les autres postes"
A_CHECK="Vérifier"
A_SAVE="Sauvegarder maintenant"
A_GUIDE="Guide d'utilisation"

# Run from a download, macOS moves the .app to a hidden read-only place: it must be moved first.
case "$BUNDLE" in
  */AppTranslocation/*)
    dlg_buttons "Glissez d'abord « $(basename "$BUNDLE") » dans le dossier Applications, puis ouvrez-la de nouveau depuis ce dossier." "OK" >/dev/null
    exit 0
    ;;
esac
# The user allowed this application once (clic droit > Ouvrir): its programs are allowed too.
xattr -dr com.apple.quarantine "$BUNDLE" 2>/dev/null

action_start() {
  if start_shop; then
    trust_cert
    action_admin
    return 0
  fi
  stop_shop # nothing left half running behind a window that says « arrêté »
  dlg_buttons "Le magasin n'a pas démarré. $FAIL" "OK" >/dev/null
  MSG="Le magasin n'a pas démarré."
  return 1
}

# Without this account nobody can log in: the window says so and keeps offering to create it.
action_admin() {
  if first_admin; then
    MSG="Le magasin est en marche."
  else
    MSG="Il manque le compte administrateur : choisissez « $A_ADMIN »."
  fi
}

action_address() {
  local ip choice
  ip="$(env_get LAN_IP)"
  if [ -z "$ip" ] || [ "$ip" = 127.0.0.1 ]; then
    dlg_buttons "Ce Mac n'est relié à aucun réseau : le magasin s'ouvre seulement ici, à $(shop_url localhost). Reliez-le au Wi-Fi ou au câble du magasin, puis cliquez « Démarrer le magasin »." "OK" >/dev/null
    return
  fi
  choice="$(dlg_buttons "Sur chaque tablette ou poste du magasin, la première fois : ouvrez $(cert_url "$ip") et suivez la page pour installer le certificat. Ensuite, l'application s'ouvre à :

$(shop_url "$ip")

Si l'adresse de ce Mac change, rouvrez cette fenêtre : elle la retrouve au démarrage." "Fermer" "Copier l'adresse")"
  [ "$choice" = "Copier l'adresse" ] && shop_url "$ip" | pbcopy
}

action_save() {
  if ! pg_running; then
    dlg_buttons "Démarrez d'abord le magasin : la sauvegarde lit la base en marche." "OK" >/dev/null
    return
  fi
  notify "Sauvegarde en cours…"
  if save_now; then
    [ "$(dlg_buttons "Sauvegarde faite dans le dossier VenteWeb/sauvegardes de votre dossier personnel. Copiez-le aussi ailleurs (Time Machine, disque externe)." "Fermer" "Ouvrir le dossier")" = "Ouvrir le dossier" ] &&
      open "$DATA/sauvegardes"
  else
    dlg_buttons "La sauvegarde a échoué. Détail : $LOGS/sauvegarde.log" "OK" >/dev/null
  fi
}

# Leaving the window: the shop keeps serving the tablets unless the user stops it.
close_window() {
  shop_up || exit 0
  [ "$(dlg_buttons "Le magasin reste en marche pour les tablettes et les autres postes. Rouvrez cette application pour l'arrêter ou le gérer." "Arrêter le magasin" "Laisser en marche")" = "Arrêter le magasin" ] &&
    stop_shop
  exit 0
}

# At launch: anything in the way is shown with its fix; otherwise the shop starts by itself.
run_checks
if [ "$BLOCKED" = 1 ]; then
  show_checks
  run_checks
  [ "$BLOCKED" = 1 ] && exit 0
fi
MSG=""
{ shop_up && version_applied; } || action_start
shop_up && [ -n "$MSG" ] && admin_made && open "$(shop_url localhost)"

while :; do
  if shop_up; then
    STATE="Le magasin est en marche. Sur ce Mac : $(shop_url localhost)"
    CHOICES=("$A_OPEN" "$A_ADDRESS" "$A_SAVE" "$A_CHECK" "$A_GUIDE" "$A_STOP")
    admin_made || CHOICES=("$A_ADMIN" "${CHOICES[@]}")
  else
    STATE="Le magasin est arrêté."
    CHOICES=("$A_START" "$A_CHECK" "$A_GUIDE")
  fi
  [ -n "$MSG" ] && STATE="$MSG"$'\n'"$STATE"
  MSG=""
  CHOICE="$(dlg_menu "$STATE"$'\n\n'"Version $(cat "$SRC/version.txt" 2>/dev/null)" "${CHOICES[@]}")"
  case "$CHOICE" in
    "$A_OPEN") open "$(shop_url localhost)" ;;
    "$A_START") action_start && admin_made && open "$(shop_url localhost)" ;;
    "$A_ADMIN") action_admin && admin_made && open "$(shop_url localhost)" ;;
    "$A_STOP")
      stop_shop
      MSG="Le magasin est arrêté : les tablettes ne peuvent plus l'ouvrir."
      ;;
    "$A_ADDRESS") action_address ;;
    "$A_CHECK") show_checks ;;
    "$A_SAVE") action_save ;;
    "$A_GUIDE") open "$SRC/web/guide.html" ;;
    *) close_window ;;
  esac
done
