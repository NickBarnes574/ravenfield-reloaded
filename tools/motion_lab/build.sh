#!/bin/sh
# build.sh <game dir> [out dir]: the developer plugins MotionLab (the game's own poses) and MovesLab (our movement in a battle)
M="$1/ravenfield_Data/Managed"; R=""
for d in mscorlib netstandard System System.Core Assembly-CSharp UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.ImageConversionModule UnityEngine.AudioModule UnityEngine.ScreenCaptureModule UnityEngine.AnimationModule UnityEngine.InputLegacyModule UnityEngine.UI UnityEngine.UIModule; do R="$R -r:$M/$d.dll"; done
for l in MotionLab MovesLab; do
mcs -langversion:latest -nostdlib -target:library -out:"${2:-.}/$l.dll" $R -r:"$1/BepInEx/core/BepInEx.dll" -r:"$1/BepInEx/core/0Harmony.dll" "$(dirname "$0")/$l.cs"
done
