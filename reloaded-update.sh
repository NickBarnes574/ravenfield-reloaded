#!/bin/sh
# Ravenfield: Reloaded + co-op (RavenM fork) updater for Linux (native Steam build).
# Installs the latest TEST build published on the "dist" branch of github.com/NickBarnes574/ravenfield-reloaded.
#
# Usage:  curl -fsSLO https://raw.githubusercontent.com/NickBarnes574/ravenfield-reloaded/dist/reloaded-update.sh
#         sh reloaded-update.sh                  (finds the Steam game folder itself)
#         sh reloaded-update.sh /path/to/Ravenfield
# Options: --no-coop  skip RavenM.dll    --check  only show installed vs latest
#
# What it does: downloads manifest.json, the Reloaded zip and RavenM.dll, checks every file's SHA-256,
# backs up the current plugin files, removes the pre-rename RavenfieldController folders, installs.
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
        [ -f "$g/ravenfield.x86_64" ] && GAME="$g" && break
    done
    # Other Steam library folders (e.g. a second drive)
    if [ -z "$GAME" ]; then
        for vdf in "$HOME/.local/share/Steam/steamapps/libraryfolders.vdf" "$HOME/.steam/steam/steamapps/libraryfolders.vdf" \
                   "$HOME/.steam/debian-installation/steamapps/libraryfolders.vdf"; do
            [ -f "$vdf" ] || continue
            for lib in $(grep '"path"' "$vdf" | sed 's/.*"path"[[:space:]]*"\(.*\)"/\1/'); do
                [ -f "$lib/steamapps/common/Ravenfield/ravenfield.x86_64" ] && GAME="$lib/steamapps/common/Ravenfield" && break 2
            done
        done
    fi
fi
[ -n "$GAME" ] || die "Ravenfield not found. Run: sh reloaded-update.sh /path/to/Ravenfield"
[ -f "$GAME/ravenfield.x86_64" ] || die "$GAME has no ravenfield.x86_64 (native Linux build needed; untick Proton in Steam > Properties > Compatibility)"
say "Game folder: $GAME"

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

if pgrep "ravenfield.x86" >/dev/null 2>&1; then die "Ravenfield is running. Quit the game, then run this again."; fi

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
say "Installed: RavenfieldReloaded.dll $(have "$GAME/BepInEx/plugins/RavenfieldReloaded/RavenfieldReloaded.dll"), RavenM.dll $(have "$GAME/BepInEx/plugins/RavenM.dll")"
say "Done. Steam launch option must be:  sh ./bepinex_steam.sh %command%"
