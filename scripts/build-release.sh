#!/usr/bin/env bash
set -euo pipefail

VERSION="${1:-0.0.1}"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"
OUT="$ROOT/TFWRCoach.Plugin/bin/Release/net472"
STAGE="$ROOT/dist/staging"
ZIP="$ROOT/dist/TFWRCoach-v${VERSION}.zip"

if [ ! -x "$DOTNET" ]; then
  echo "dotnet not found at $DOTNET" >&2
  exit 1
fi

rm -rf "$STAGE" "$ZIP"
mkdir -p "$STAGE/BepInEx/plugins/TFWRCoach"

"$DOTNET" build "$ROOT/TFWRCoach.Plugin/TFWRCoach.Plugin.csproj" -c Release --nologo

for file in TFWRCoach.dll TFWRCoach.Core.dll Newtonsoft.Json.dll; do
  if [ ! -f "$OUT/$file" ]; then
    echo "Missing build output: $OUT/$file" >&2
    exit 1
  fi
  cp "$OUT/$file" "$STAGE/BepInEx/plugins/TFWRCoach/$file"
done

cp "$ROOT/README.md" "$STAGE/README.md"
cp "$ROOT/INSTALL-PROTON.md" "$STAGE/INSTALL-PROTON.md"
cp "$ROOT/CHANGELOG.md" "$STAGE/CHANGELOG.md"

( cd "$STAGE" && python3 -m zipfile -c "$ZIP" . )
echo "Created $ZIP"
python3 -m zipfile -l "$ZIP"
