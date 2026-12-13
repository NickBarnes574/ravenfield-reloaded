#!/bin/sh
# Ravenfield: Reloaded + co-op (RavenM fork) updater for Linux: native Steam build, or the Windows build under Proton.
# Installs the latest TEST build published on the "dist" branch of github.com/NickBarnes574/ravenfield-reloaded.
#
# Usage:  curl -fsSLO https://raw.githubusercontent.com/NickBarnes574/ravenfield-reloaded/dist/reloaded-update.sh
#         sh reloaded-update.sh                  (finds the Steam game folder itself)
#         sh reloaded-update.sh /path/to/Ravenfield
# Options: --no-coop  skip RavenM.dll    --check  only show installed vs latest
#
# What it does: downloads manifest.json, the Reloaded zip and RavenM.dll, checks every file's SHA-256,
# backs up the current plugin files, removes the pre-rename RavenfieldController folders, installs.
# Under Proton (ravenfield.exe in the game folder) it also makes sure the Windows BepInEx loader (winhttp.dll,
# doorstop_config.ini) and SDL2.dll are there, from the pinned upstream releases, checksum-checked.
# Your settings (BepInEx/config), profiles, map lists and images are never touched.
set -e
BASE="${RELOADED_DIST:-https://raw.githubusercontent.com/NickBarnes574/ravenfield-reloaded/dist/latest}"
COOP=1; CHECK=0; GAME=""
for a in "$@"; do
    case "$a" in
        --no-coop) COOP=0 ;;
        --check) CHECK=1 ;;
        -h|--help) sed -n 2,13p "$0"; exit 0 ;;
        *) GAME="$a" ;;
    esac
done

say() { printf '%s\n' "$*"; }
die() { say "ERROR: $*"; exit 1; }
for t in curl unzip sha256sum python3; do command -v $t >/dev/null 2>&1 || die "needs '$t' installed"; done

if [ -z "$GAME" ]; then
    for g in "$HOME/.local/share/Steam/steamapps/common/Ravenfield" \
             "$HOME/.steam/steam/steamapps/common/Ravenfield" \
             "$HOME/.steam/debian-installation/steamapps/common/Ravenfield" \
             "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common/Ravenfield"; do
        { [ -f "$g/ravenfield.x86_64" ] || [ -f "$g/ravenfield.exe" ]; } && GAME="$g" && break
    done
    # Other Steam library folders (e.g. a second drive)
    if [ -z "$GAME" ]; then
        for vdf in "$HOME/.local/share/Steam/steamapps/libraryfolders.vdf" "$HOME/.steam/steam/steamapps/libraryfolders.vdf" \
                   "$HOME/.steam/debian-installation/steamapps/libraryfolders.vdf"; do
            [ -f "$vdf" ] || continue
            for lib in $(grep '"path"' "$vdf" | sed 's/.*"path"[[:space:]]*"\(.*\)"/\1/'); do
                g="$lib/steamapps/common/Ravenfield"
                { [ -f "$g/ravenfield.x86_64" ] || [ -f "$g/ravenfield.exe" ]; } && GAME="$g" && break 2
            done
        done
    fi
fi
[ -n "$GAME" ] || die "Ravenfield not found. Run: sh reloaded-update.sh /path/to/Ravenfield"
# Which build Steam installed: the Windows one (Proton) wins if both are somehow present.
if [ -f "$GAME/ravenfield.exe" ]; then MODE=proton
elif [ -f "$GAME/ravenfield.x86_64" ]; then MODE=native
else die "$GAME has neither ravenfield.x86_64 nor ravenfield.exe"; fi
say "Game folder: $GAME ($([ $MODE = proton ] && echo 'Windows build under Proton' || echo 'native Linux build'))"

TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
Q=""; case "$BASE" in http*) Q="?t=$(date +%s)" ;; esac   # skip CDN caches
curl -fsSL "$BASE/manifest.json$Q" -o "$TMP/manifest.json" || die "could not download the manifest from $BASE"

field() { python3 -c "import json,sys; m=json.load(open(sys.argv[1])); print(m$1)" "$TMP/manifest.json"; }
fileinfo() { python3 -c "import json,sys; m=json.load(open(sys.argv[1])); f=[x for x in m['files'] if x['name']==sys.argv[2]][0]; print(f['sha256'])" "$TMP/manifest.json" "$1"; }

LATEST_RELOADED=$(field "['reloaded']['version']"); LATEST_COOP=$(field "['coop']['commit']")
say "Latest build: Reloaded $LATEST_RELOADED, co-op $LATEST_COOP ($(field "['published']"))"
say "  $(field "['notes']")"

have() { [ -f "$1" ] && sha256sum "$1" | cut -c1-12 || echo "none"; }
say "Installed: RavenfieldReloaded.dll $(have "$GAME/BepInEx/plugins/RavenfieldReloaded/RavenfieldReloaded.dll"), RavenM.dll $(have "$GAME/BepInEx/plugins/RavenM.dll")"
[ "$CHECK" = 1 ] && exit 0

if pgrep -f "ravenfield[.](x86_64|exe)" >/dev/null 2>&1; then die "Ravenfield is running. Quit the game, then run this again."; fi

get() {
    curl -fsSL "$BASE/$1$Q" -o "$TMP/$1" || die "download failed: $1"
    want=$(fileinfo "$1"); got=$(sha256sum "$TMP/$1" | cut -d' ' -f1)
    [ "$want" = "$got" ] || die "$1 checksum mismatch (expected $want, got $got). Nothing was installed."
    say "  $1 ok (sha256 ${got%"${got#????????????}"})"
}
say "Downloading..."
get RavenfieldReloaded-linux.zip
[ "$COOP" = 1 ] && get RavenM.dll && get RavenM-LICENSE.txt

# Backup what is there now
BK="$GAME/BepInEx/Reloaded/backup-update-$(date +%Y%m%d-%H%M%S)"; mkdir -p "$BK"
for f in plugins/RavenfieldReloaded/RavenfieldReloaded.dll patchers/RavenfieldReloaded/RavenfieldReloaded.Patcher.dll \
         plugins/RavenfieldController/RavenfieldController.dll plugins/RavenM.dll; do
    [ -f "$GAME/BepInEx/$f" ] && cp "$GAME/BepInEx/$f" "$BK/" || true
done
say "Backup: $BK"

# Pre-rename folders would load an old second copy
rm -rf "$GAME/BepInEx/plugins/RavenfieldController" "$GAME/BepInEx/patchers/RavenfieldController"

unzip -o -q "$TMP/RavenfieldReloaded-linux.zip" -d "$GAME"
chmod +x "$GAME/bepinex_steam.sh" 2>/dev/null || true
if [ "$COOP" = 1 ]; then
    cp "$TMP/RavenM.dll" "$GAME/BepInEx/plugins/RavenM.dll"
    cp "$TMP/RavenM-LICENSE.txt" "$GAME/BepInEx/plugins/RavenM-LICENSE.txt"
fi
if [ "$MODE" = proton ]; then
    # Windows BepInEx loader + SDL2 for the controller. Pinned upstream releases, checked before anything is copied.
    BEP_ZIP=https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.3/BepInEx_win_x64_5.4.23.3.zip
    BEP_SHA=41a089e5b1b1f0713b331346baf6677b1184c69eabebf51101097954e854c749
    SDL_ZIP=https://github.com/libsdl-org/SDL/releases/download/release-2.32.10/SDL2-2.32.10-win32-x64.zip
    SDL_SHA=6cf9706eefd0a4a06dc764007934d428afaf029fabdd408a9e646048c91e18fb
    pinned() {
        curl -fsSL "$1" -o "$TMP/$3" || die "download failed: $1"
        [ "$(sha256sum "$TMP/$3" | cut -d' ' -f1)" = "$2" ] || die "$3 checksum mismatch. The plugin was updated, the Proton loader was not."
    }
    if [ ! -f "$GAME/winhttp.dll" ] || [ ! -f "$GAME/doorstop_config.ini" ]; then
        pinned "$BEP_ZIP" "$BEP_SHA" bep-win.zip
        unzip -o -q "$TMP/bep-win.zip" winhttp.dll doorstop_config.ini .doorstop_version -d "$GAME"
        say "  Windows BepInEx loader installed (winhttp.dll)"
    fi
    P="$GAME/BepInEx/plugins/RavenfieldReloaded"
    if [ ! -f "$P/SDL2.dll" ]; then
        pinned "$SDL_ZIP" "$SDL_SHA" sdl-win.zip
        unzip -o -q -j "$TMP/sdl-win.zip" SDL2.dll -d "$P"
        unzip -p "$TMP/sdl-win.zip" README-SDL.txt > "$P/SDL2-README.txt"
        say "  SDL2.dll installed (controller input)"
    fi
fi
say "Installed: RavenfieldReloaded.dll $(have "$GAME/BepInEx/plugins/RavenfieldReloaded/RavenfieldReloaded.dll"), RavenM.dll $(have "$GAME/BepInEx/plugins/RavenM.dll")"
if [ "$MODE" = proton ]; then
    say "Done. Steam > Ravenfield > Properties: Compatibility = Proton, launch option must be:"
    say '  WINEDLLOVERRIDES="winhttp=n,b" %command%'
else
    say "Done. Steam launch option must be:  sh ./bepinex_steam.sh %command%"
fi
