#!/bin/sh
# build.sh <game dir> [out dir]: the gun lab developer plugin (see GunLab.cs)
M="$1/ravenfield_Data/Managed"; R=""
for d in mscorlib netstandard System System.Core Assembly-CSharp AstarPathfindingProject Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.ImageConversionModule UnityEngine.AudioModule UnityEngine.ScreenCaptureModule UnityEngine.AnimationModule UnityEngine.InputLegacyModule UnityEngine.UI UnityEngine.UIModule UnityEngine.ParticleSystemModule; do R="$R -r:$M/$d.dll"; done
mcs -langversion:latest -nostdlib -target:library -out:"${2:-.}/GunLab.dll" $R -r:"$1/BepInEx/core/BepInEx.dll" -r:"$1/BepInEx/core/0Harmony.dll" "$(dirname "$0")/GunLab.cs"
