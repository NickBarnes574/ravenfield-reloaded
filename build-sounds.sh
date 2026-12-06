#!/bin/sh
# Build the Ravenfield Sounds plugin (separate from the controller mod).
# Usage: ./build-sounds.sh /path/to/Ravenfield   (needs ravenfield_Data/Managed and BepInEx/core)
set -e
GAME="${1:?usage: ./build-sounds.sh /path/to/Ravenfield}"
M="$GAME/ravenfield_Data/Managed"
B="$GAME/BepInEx/core"
OUT="$(dirname "$0")/build"
mkdir -p "$OUT"
REFS=""
for d in mscorlib netstandard System System.Core UnityEngine UnityEngine.CoreModule UnityEngine.AudioModule \
         UnityEngine.UnityWebRequestModule UnityEngine.UnityWebRequestAudioModule UnityEngine.PhysicsModule \
         UnityEngine.InputLegacyModule Assembly-CSharp; do
    REFS="$REFS -r:$M/$d.dll"
done
mcs -langversion:latest -nostdlib -target:library -out:"$OUT/RavenfieldSounds.dll" \
    $REFS -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" src/RavenfieldSounds/*.cs
echo "Built $OUT/RavenfieldSounds.dll (install to BepInEx/plugins/RavenfieldSounds/)"
