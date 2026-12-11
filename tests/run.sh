#!/bin/sh
# Unity-free unit tests (loadout rules, settings registry + BepInEx config round-trips).
# Needs mono-mcs + mono-runtime and the BepInEx core DLLs. Usage: ./tests/run.sh [BepInEx/core dir]
set -e
cd "$(dirname "$0")/.."
CORE="${1:-${BEPINEX_CORE:-/mnt/project-files/ravenfield-mod/game-refs/BepInExCore}}"
UNITY="$CORE/../Managed/UnityEngine.CoreModule.dll"
mkdir -p build/tests
cp "$CORE"/*.dll build/tests/
[ -f "$UNITY" ] && cp "$UNITY" build/tests/
mcs -langversion:latest -nowarn:618 -out:build/tests/tests.exe -r:build/tests/BepInEx.dll \
    tests/*.cs src/RavenfieldController/LoadoutRules.cs src/RavenfieldController/UiRules.cs src/RavenfieldController/KeyboardModel.cs src/RavenfieldController/MatchSettingsCore.cs src/RavenfieldController/MapListModel.cs src/RavenfieldController/PauseModel.cs src/RavenfieldController/SpawnModel.cs src/RavenfieldController/Tokens.cs src/RavenfieldController/PromptModel.cs src/RavenfieldController/EquipmentQuery.cs src/RavenfieldController/LoadoutPresets.cs src/RavenfieldController/CustomImagesCore.cs src/RavenfieldController/HudModel.cs src/RavenfieldController/ObjectiveModel.cs src/RavenfieldController/VehicleModel.cs src/RavenfieldController/WheelModel.cs src/RavenfieldController/TacticalModel.cs src/RavenfieldController/LoadingModel.cs src/RavenfieldController/BlackoutModel.cs src/RavenfieldController/AarModel.cs src/RavenfieldController/AarListModel.cs src/RavenfieldController/StartupModel.cs src/RavenfieldController/BriefingModel.cs src/RavenfieldController/MapQuery.cs src/RavenfieldController/FindModel.cs src/RavenfieldController/ArmyModel.cs src/RavenfieldController/ModsModel.cs src/RavenfieldController/AboutModel.cs src/RavenfieldController/SeatCapsModel.cs src/RavenfieldController/RadioScriptModel.cs src/RavenfieldController/CameraModel.cs src/RavenfieldController/VehicleFrameModel.cs src/RavenfieldController/SeatStepModel.cs src/RavenfieldController/CameraOverrideModel.cs src/RavenfieldController/ControlsRefModel.cs src/RavenfieldController/QueueModel.cs src/RavenfieldController/CoopEntryModel.cs src/RavenfieldController/CoopMatchModel.cs src/RavenfieldController/CoopLoadModel.cs src/RavenfieldController/CoopInsertModel.cs src/RavenfieldController/PlayerTagModel.cs src/RavenfieldController/MapMarkerModel.cs src/RavenfieldController/PerfModel.cs src/RavenfieldController/LoadBoostModel.cs src/RavenfieldController/SettingsCore.cs src/RavenfieldController/ModSettings.cs src/RavenfieldController/InteractionModel.cs
MONO_PATH=build/tests mono build/tests/tests.exe src/RavenfieldController
