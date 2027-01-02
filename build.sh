#!/bin/sh
# Build the plugin and preloader patcher with Mono's mcs (apt install mono-mcs).
# Usage: ./build.sh /path/to/Ravenfield
#   Needs the game's ravenfield_Data/Managed DLLs and BepInEx/core (BepInEx.dll, 0Harmony.dll, Mono.Cecil.dll).
#   DEBUG_BUILD=1 ./build.sh ... adds developer tracing (the [Loadout] lifecycle log); release builds leave it out.
set -e
DEFINES=""
[ "${DEBUG_BUILD:-0}" = "1" ] && DEFINES="-define:LOADOUT_DEBUG"
# SO01_PROBE=1 ./build.sh ... adds the SO-01a Spec Ops capability probe (developer-only, read only, writes BepInEx/so01/).
[ "${SO01_PROBE:-0}" = "1" ] && DEFINES="$DEFINES -define:SO01_PROBE"
# FS01_PROBE=1 ./build.sh ... adds the FS-01a fire support capability probe (developer-only, read only, writes BepInEx/fs01/).
[ "${FS01_PROBE:-0}" = "1" ] && DEFINES="$DEFINES -define:FS01_PROBE"
# IM01_PROBE=1 ./build.sh ... adds the IM-01 battlefield immersion probes (developer-only: timing always, tests on F5 twice; writes BepInEx/so01/im01-*.txt).
[ "${IM01_PROBE:-0}" = "1" ] && DEFINES="$DEFINES -define:IM01_PROBE"
GAME="${1:?usage: ./build.sh /path/to/Ravenfield}"
M="$GAME/ravenfield_Data/Managed"
B="$GAME/BepInEx/core"
OUT="$(dirname "$0")/build"
mkdir -p "$OUT"
REFS=""
for d in mscorlib netstandard System System.Core UnityEngine UnityEngine.CoreModule UnityEngine.IMGUIModule \
         UnityEngine.InputLegacyModule UnityEngine.TextRenderingModule UnityEngine.UI UnityEngine.UIModule \
         Unity.TextMeshPro Assembly-CSharp AstarPathfindingProject UnityEngine.PhysicsModule UnityEngine.AudioModule \
         UnityEngine.UnityWebRequestModule UnityEngine.UnityWebRequestAudioModule UnityEngine.JSONSerializeModule UnityEngine.AnimationModule UnityEngine.AssetBundleModule UnityEngine.VideoModule UnityEngine.ParticleSystemModule; do
    REFS="$REFS -r:$M/$d.dll"
done
# Button/controller art, Lucide icons and the title font are embedded (resource names like glyphs.xbox.A.png, pads.ps5.png, icons.search.png).
RES=""
ROOT="$(cd "$(dirname "$0")" && pwd)"
for f in $(cd "$ROOT/assets" && find glyphs pads splash slots portraits art icons fonts weapons soldiers -name "*.png" -o -name "*.jpg" -o -name "*.bundle" -o -name "*.bin"); do
    RES="$RES -resource:$ROOT/assets/$f,$(echo "$f" | tr '/' '.')"
done
RES="$RES -resource:$ROOT/assets/video/stare.pcm,video.stare.pcm"   # the buzz while the intro video stands still
mcs -langversion:latest -nostdlib -target:library -nowarn:414 $DEFINES -out:"$OUT/RavenfieldReloaded.dll" \
    $REFS -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" $RES src/RavenfieldController/*.cs
mcs -langversion:latest -nostdlib -target:library -out:"$OUT/RavenfieldReloaded.Patcher.dll" \
    -r:"$M/mscorlib.dll" -r:"$M/netstandard.dll" -r:"$M/System.dll" -r:"$M/System.Core.dll" \
    -r:"$B/BepInEx.dll" -r:"$B/Mono.Cecil.dll" src/Patcher/*.cs
cp "$ROOT/assets/music/menu-music.ogg" "$OUT/"
cp "$ROOT/assets/video/intro.webm" "$OUT/"   # the intro video ships as a file next to the plugin: VideoPlayer reads files
echo "Built into $OUT"
echo "Install: copy RavenfieldReloaded.dll, intro.webm and menu-music.ogg to BepInEx/plugins/RavenfieldReloaded/"
echo "         copy RavenfieldReloaded.Patcher.dll to BepInEx/patchers/RavenfieldReloaded/"
