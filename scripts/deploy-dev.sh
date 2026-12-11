#!/bin/zsh
# Builds the plugin (Release) and copies it to the dev Rock site over CloudMounter:
#   - the DLL and PDB go to bin. That makes IIS restart Rock, which also runs any
#     new plugin migrations.
#   - web/ (Lava and JS) goes to Plugins/dev_uplands/PhotoGalleryPro. No restart.
# Pass --web to copy only web/ (no build, no restart).
# Dev only: never point this at production.
set -euo pipefail

ROOT="${0:A:h:h}"
SITE="${ROCK_DEV_SITE:-$HOME/Library/CloudStorage/CloudMounter-RockDevSFTP/wwwroot_20261120}"
PROJECT="$ROOT/src/dev.uplands.PhotoGalleryPro"
OUT="$PROJECT/bin/Release/net472"
WEB="$ROOT/web"
WEB_DEST="$SITE/Plugins/dev_uplands/PhotoGalleryPro"

case "$SITE" in
  *RockDev*) ;;
  *) echo "Refusing to deploy: $SITE is not a dev site" >&2; exit 1 ;;
esac
[[ -f "$SITE/bin/Rock.dll" ]] || { echo "Rock.dll not found in $SITE/bin (is CloudMounter connected?)" >&2; exit 1; }

if [[ "${1:-}" != "--web" ]]; then
  dotnet build "$PROJECT" -c Release -nologo -v quiet

  for f in dev.uplands.PhotoGalleryPro.dll dev.uplands.PhotoGalleryPro.pdb; do
    cp "$OUT/$f" "$SITE/bin/$f"
    echo "deployed $f"
  done
  echo "Rock on dev will restart now (about a minute)."
fi

if [[ -d "$WEB" ]] && [[ -n "$(ls -A "$WEB" 2>/dev/null)" ]]; then
  mkdir -p "$WEB_DEST"
  for f in "$WEB"/*(.N); do
    cp "$f" "$WEB_DEST/${f:t}"
    echo "deployed web/${f:t}"
  done
fi
