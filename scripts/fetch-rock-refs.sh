#!/bin/zsh
# Copies the assemblies the plugin compiles against from the dev Rock site
# (mounted by CloudMounter) into lib/rock. Re-run after every Rock upgrade on dev.
# Nothing in lib/rock is shipped: Rock already has all of these in its bin folder.
set -euo pipefail

ROOT="${0:A:h:h}"
SITE="${ROCK_DEV_SITE:-$HOME/Library/CloudStorage/CloudMounter-RockDevSFTP/wwwroot_20261120}"
BIN="$SITE/bin"
DEST="$ROOT/lib/rock"

[[ -f "$BIN/Rock.dll" ]] || { echo "Rock.dll not found in $BIN (is CloudMounter connected?)" >&2; exit 1; }
mkdir -p "$DEST"

for dll in \
  Rock.dll Rock.Rest.dll Rock.Common.dll Rock.Enums.dll Rock.ViewModels.dll \
  Rock.Lava.Shared.dll \
  EntityFramework.dll EntityFramework.SqlServer.dll \
  System.Web.Http.dll Newtonsoft.Json.dll Quartz.dll \
  SixLabors.ImageSharp.dll Microsoft.Owin.dll \
  System.Memory.dll System.Buffers.dll System.Numerics.Vectors.dll \
  System.Runtime.CompilerServices.Unsafe.dll
do
  cp -p "$BIN/$dll" "$DEST/"
  echo "copied $dll"
done
