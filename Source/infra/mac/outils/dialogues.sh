# The Mac's windows (AppleScript), loaded by gestion.sh. Texts travel as arguments, never inside
# the script itself: no quote or accent of a shop name can break it.

# A message and up to 3 buttons, the last one the default; prints the button clicked, or nothing.
dlg_buttons() {
  osascript - "$APP_TITLE" "$@" 2>/dev/null <<'OSA'
on run argv
  set btns to items 3 thru -1 of argv
  activate
  try
    set r to display dialog (item 2 of argv) with title (item 1 of argv) buttons btns default button (count of btns)
    return button returned of r
  on error
    return ""
  end try
end run
OSA
}

# A text box: message, button, text already typed; prints what was typed, or nothing if cancelled.
dlg_input() {
  osascript - "$APP_TITLE" "$1" "$2" "${3:-}" 2>/dev/null <<'OSA'
on run argv
  activate
  try
    set r to display dialog (item 2 of argv) with title (item 1 of argv) default answer (item 4 of argv) buttons {"Annuler", (item 3 of argv)} default button 2
    return text returned of r
  on error
    return ""
  end try
end run
OSA
}

# The main window: a text and a list of actions; prints the action chosen, or nothing for « Fermer ».
dlg_menu() {
  osascript - "$APP_TITLE — gestion et lancement" "$@" 2>/dev/null <<'OSA'
on run argv
  set choices to items 3 thru -1 of argv
  activate
  set r to choose from list choices with title (item 1 of argv) with prompt (item 2 of argv) default items {item 1 of choices} OK button name "Faire" cancel button name "Fermer"
  if r is false then return ""
  return item 1 of r
end run
OSA
}

# A notification in the corner of the screen, while a long step runs.
notify() {
  osascript - "$APP_TITLE" "$1" >/dev/null 2>&1 <<'OSA'
on run argv
  display notification (item 2 of argv) with title (item 1 of argv)
end run
OSA
}
