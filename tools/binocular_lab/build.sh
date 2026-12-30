#!/bin/sh
# build.sh <game dir> [out dir]: the binocular lab developer plugin (see BinocularLab.cs)
M="$1/ravenfield_Data/Managed"; R=""
for d in mscorlib netstandard System System.Core Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.ImageConversionModule UnityEngine.AudioModule UnityEngine.ScreenCaptureModule UnityEngine.AnimationModule UnityEngine.InputLegacyModule UnityEngine.UI UnityEngine.UIModule; do R="$R -r:$M/$d.dll"; done
mcs -langversion:latest -nostdlib -target:library -out:"${2:-.}/BinocularLab.dll" $R -r:"$1/BepInEx/core/BepInEx.dll" -r:"$1/BepInEx/core/0Harmony.dll" "$(dirname "$0")/BinocularLab.cs"
