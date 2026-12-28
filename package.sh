#!/bin/sh
# Build ready-to-unzip packages for Windows, macOS and Linux into dist/.
# Each zip is extracted straight into the Ravenfield game folder and includes BepInEx 5,
# this mod, and (Windows/macOS) the SDL2 library it needs.
# Usage: ./package.sh /path/to/Ravenfield   (a game folder with BepInEx/core, used for building)
set -e
ROOT="$(cd "$(dirname "$0")" && pwd)"
GAME="${1:?usage: ./package.sh /path/to/Ravenfield}"
BEP_VER=5.4.23.3
SDL_VER=2.32.10
VER=$(grep -o 'Version = "[^"]*"' "$ROOT/src/RavenfieldController/Plugin.cs" | cut -d'"' -f2)
CACHE="$ROOT/.cache"; DIST="$ROOT/dist"; STAGE="$ROOT/.stage"
mkdir -p "$CACHE" "$DIST"

fetch() { [ -f "$CACHE/$2" ] || curl -sSLf -o "$CACHE/$2" "$1"; }
for os in win_x64 macos_x64 linux_x64; do
    fetch "https://github.com/BepInEx/BepInEx/releases/download/v$BEP_VER/BepInEx_${os}_$BEP_VER.zip" "BepInEx_$os.zip"
done
fetch "https://github.com/libsdl-org/SDL/releases/download/release-$SDL_VER/SDL2-$SDL_VER-win32-x64.zip" sdl-win.zip
fetch "https://github.com/libsdl-org/SDL/releases/download/release-$SDL_VER/SDL2-$SDL_VER.dmg" sdl-mac.dmg
[ -f "$CACHE/SDL2.dll" ] || unzip -o -q -j "$CACHE/sdl-win.zip" SDL2.dll -d "$CACHE"
if [ ! -f "$CACHE/libSDL2.dylib" ]; then
    rm -rf "$CACHE/dmg"; 7z x -y -o"$CACHE/dmg" "$CACHE/sdl-mac.dmg" >/dev/null 2>&1 || true
    cp "$CACHE/dmg/SDL2/SDL2.framework/Versions/A/SDL2" "$CACHE/libSDL2.dylib"
    cp "$CACHE/dmg/SDL2/License.txt" "$CACHE/SDL2-License.txt"
fi

"$ROOT/build.sh" "$GAME" >/dev/null

for os in windows macos linux; do
    rm -rf "$STAGE"; mkdir -p "$STAGE"
    case $os in windows) b=win_x64;; macos) b=macos_x64;; linux) b=linux_x64;; esac
    unzip -q "$CACHE/BepInEx_$b.zip" -d "$STAGE"
    rm -f "$STAGE/changelog.txt"
    P="$STAGE/BepInEx/plugins/RavenfieldReloaded"; mkdir -p "$P" "$STAGE/BepInEx/patchers/RavenfieldReloaded"
    cp "$ROOT/build/RavenfieldReloaded.dll" "$ROOT/build/intro.webm" "$ROOT/build/menu-music.ogg" "$P/"; cp "$ROOT/assets/CREDITS.txt" "$P/CREDITS.txt"; cp "$ROOT/assets/icons/LICENSE" "$P/LUCIDE-LICENSE.txt"; cp "$ROOT/assets/fonts/BARLOW-OFL.txt" "$P/BARLOW-LICENSE.txt"
    cp "$ROOT/build/RavenfieldReloaded.Patcher.dll" "$STAGE/BepInEx/patchers/RavenfieldReloaded/"
    case $os in
        windows) cp "$CACHE/SDL2.dll" "$P/"; cp "$CACHE/SDL2-License.txt" "$P/" 2>/dev/null || true ;;
        macos)   cp "$CACHE/libSDL2.dylib" "$P/"; cp "$CACHE/SDL2-License.txt" "$P/"
                 python3 "$ROOT/packaging/macos_arm_patch.py" "$STAGE/run_bepinex.sh"; chmod +x "$STAGE/run_bepinex.sh" ;;
        linux)   rm -f "$STAGE/run_bepinex.sh"; cp "$ROOT/launcher/bepinex_steam.sh" "$STAGE/"; chmod +x "$STAGE/bepinex_steam.sh" ;;
    esac
    cp "$ROOT/packaging/INSTALL-$os.txt" "$STAGE/INSTALL-RavenfieldReloaded.txt"
    out="$DIST/RavenfieldReloaded-$VER-$os.zip"; rm -f "$out"
    (cd "$STAGE" && zip -q -r -X "$out" .)
    echo "$out"
done
rm -rf "$STAGE"
