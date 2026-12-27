#!/bin/sh
# One Windows zip for a player with only the base game: BepInEx 5, SDL2, Reloaded and the co-op mod.
# Uses finished DLLs exactly as given. Never rebuild RavenM for a package: co-op refuses to connect two players
# whose RavenM.dll differs, and every build differs.
# Usage: ./packaging/bundle-windows.sh RavenfieldReloaded.dll RavenfieldReloaded.Patcher.dll RavenM.dll RavenM-LICENSE.txt [out.zip]
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
[ $# -ge 4 ] || { sed -n 2,5p "$0"; exit 2; }
RELOADED="$1"; PATCHER="$2"; RAVENM="$3"; RAVENM_LICENSE="$4"
OUT="${5:-$ROOT/dist/RavenfieldReloaded-windows.zip}"
for f in "$RELOADED" "$PATCHER" "$RAVENM" "$RAVENM_LICENSE"; do [ -f "$f" ] || { echo "missing: $f"; exit 1; }; done

# The same pinned downloads as the Linux updater.
BEP_URL=https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.3/BepInEx_win_x64_5.4.23.3.zip
BEP_SHA=41a089e5b1b1f0713b331346baf6677b1184c69eabebf51101097954e854c749
SDL_URL=https://github.com/libsdl-org/SDL/releases/download/release-2.32.10/SDL2-2.32.10-win32-x64.zip
SDL_SHA=6cf9706eefd0a4a06dc764007934d428afaf029fabdd408a9e646048c91e18fb
CACHE="$ROOT/.cache"; mkdir -p "$CACHE" "$(dirname "$OUT")"
pinned() {
    [ -f "$CACHE/$3" ] || curl -sSLf -o "$CACHE/$3" "$1"
    [ "$(sha256sum "$CACHE/$3" | cut -d' ' -f1)" = "$2" ] || { echo "$3: checksum mismatch, delete $CACHE/$3 and try again"; exit 1; }
}
pinned "$BEP_URL" "$BEP_SHA" bep-win-5.4.23.3.zip
pinned "$SDL_URL" "$SDL_SHA" sdl-win-2.32.10.zip

STAGE="$(mktemp -d)"; trap 'rm -rf "$STAGE"' EXIT
unzip -q "$CACHE/bep-win-5.4.23.3.zip" -d "$STAGE"
rm -f "$STAGE/changelog.txt"
P="$STAGE/BepInEx/plugins/RavenfieldReloaded"; mkdir -p "$P" "$STAGE/BepInEx/patchers/RavenfieldReloaded"
cp "$RELOADED" "$P/RavenfieldReloaded.dll"
cp "$PATCHER" "$STAGE/BepInEx/patchers/RavenfieldReloaded/RavenfieldReloaded.Patcher.dll"
unzip -q -j "$CACHE/sdl-win-2.32.10.zip" SDL2.dll -d "$P"
unzip -p "$CACHE/sdl-win-2.32.10.zip" README-SDL.txt > "$P/SDL2-README.txt"
cp "$ROOT/assets/CREDITS.txt" "$P/CREDITS.txt"
cp "$ROOT/assets/icons/LICENSE" "$P/LUCIDE-LICENSE.txt"
cp "$RAVENM" "$STAGE/BepInEx/plugins/RavenM.dll"
cp "$RAVENM_LICENSE" "$STAGE/BepInEx/plugins/RavenM-LICENSE.txt"
sed 's/$/\r/' "$ROOT/packaging/INSTALL-windows.txt" > "$STAGE/INSTALL-RavenfieldReloaded.txt"
rm -f "$OUT"
(cd "$STAGE" && zip -q -r -X - .) > "$OUT"
sha256sum "$OUT"
