#!/bin/sh
# build.sh <game dir> [out dir]: the FX lab developer plugin (see FxLab.cs)
M="$1/ravenfield_Data/Managed"; R=""
for d in mscorlib netstandard System System.Core Assembly-CSharp UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.ImageConversionModule UnityEngine.AudioModule; do R="$R -r:$M/$d.dll"; done
mcs -langversion:latest -nostdlib -target:library -out:"${2:-.}/FxLab.dll" $R -r:"$1/BepInEx/core/BepInEx.dll" -r:"$1/BepInEx/core/0Harmony.dll" "$(dirname "$0")/FxLab.cs"
