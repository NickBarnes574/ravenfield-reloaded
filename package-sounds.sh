#!/bin/sh
# Package the Ravenfield Sounds plugin into dist/RavenfieldSounds-<ver>.zip (same zip for all OSes:
# it is pure managed code and needs BepInEx 5, which the RavenfieldController zips include).
# Usage: ./package-sounds.sh /path/to/Ravenfield
set -e
ROOT="$(cd "$(dirname "$0")" && pwd)"
GAME="${1:?usage: ./package-sounds.sh /path/to/Ravenfield}"
VER=$(grep -o 'Version = "[^"]*"' "$ROOT/src/RavenfieldSounds/Plugin.cs" | cut -d'"' -f2)
STAGE="$ROOT/.stage-sounds"; DIST="$ROOT/dist"
"$ROOT/build-sounds.sh" "$GAME" >/dev/null
rm -rf "$STAGE"; P="$STAGE/BepInEx/plugins/RavenfieldSounds"; mkdir -p "$P/sounds" "$DIST"
cp "$ROOT/build/RavenfieldSounds.dll" "$P/"
cp "$ROOT/packaging/sounds/sounds-README.txt" "$P/sounds/README.txt"
[ -d "$ROOT/sounds" ] && cp -r "$ROOT/sounds/." "$P/sounds/"
cp "$ROOT/packaging/sounds/INSTALL-RavenfieldSounds.txt" "$STAGE/"
out="$DIST/RavenfieldSounds-$VER.zip"; rm -f "$out"
(cd "$STAGE" && zip -q -r -X "$out" .)
rm -rf "$STAGE"
echo "$out"
