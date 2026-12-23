#!/bin/bash
# Program of the shop's Mac application (Contents/MacOS/gestion, ADR-0015): opens the management
# and launch window. Never a Terminal window for the user.
CONTENTS="$(cd "$(dirname "$0")/.." && pwd)"
# On an Apple chip, never under Rosetta, even if macOS still remembers an older version (T-119).
if [ "$(sysctl -n hw.optional.arm64 2>/dev/null)" = 1 ]; then
  exec /usr/bin/arch -arm64 /bin/bash "$CONTENTS/Resources/outils/gestion.sh"
fi
exec /bin/bash "$CONTENTS/Resources/outils/gestion.sh"
