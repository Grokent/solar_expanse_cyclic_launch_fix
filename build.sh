#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Solar Expanse}"
DOTNET="${DOTNET:-dotnet}"

if ! command -v "$DOTNET" >/dev/null 2>&1; then
  echo "dotnet SDK not found. Set DOTNET=/path/to/dotnet." >&2
  exit 1
fi

"$DOTNET" build CyclicLaunchFix.csproj \
  -c Release \
  -p:GameDir="$GAME_DIR" \
  -p:Deploy=true

echo
echo "Installed to: $GAME_DIR/BepInEx/plugins/CyclicLaunchFix/"
echo "Workshop content folder + preview image are ready for the in-game Mods uploader."
