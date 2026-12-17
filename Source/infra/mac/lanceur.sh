#!/bin/bash
# Program of the shop's Mac application (Contents/MacOS/gestion, ADR-0015): opens the management
# and launch window. Never a Terminal window for the user.
CONTENTS="$(cd "$(dirname "$0")/.." && pwd)"
exec /bin/bash "$CONTENTS/Resources/outils/gestion.sh"
