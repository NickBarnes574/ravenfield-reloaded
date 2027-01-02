// Runs every test suite. ./tests/run.sh builds and runs this.
using System;

static class TestMain
{
    static int Main(string[] args)
    {
        string src = args.Length > 0 ? args[0] : "src/RavenfieldController";
        int failed = FlashTests.Run(src) + PlaneTests.Run(src) + SquadKitTests.Run(src) + KnifeTests.Run(src) + LoadoutRulesTests.Run() + SettingsTests.Run(src) + UiRulesTests.Run(src) + KeyboardTests.Run() + MapListTests.Run() + PauseTests.Run() + SpawnTests.Run() + TokenTests.Run(src) + PromptTests.Run() + EquipmentTests.Run() + PresetTests.Run() + ArtTests.Run() + HudTests.Run() + ObjectiveTests.Run() + VehicleTests.Run() + WheelTests.Run() + TacticalTests.Run() + LoadingTests.Run() + AarTests.Run() + AarListTests.Run() + ServiceTests.Run() + StartupTests.Run() + BriefingTests.Run() + MapQueryTests.Run() + FindTests.Run() + ArmyTests.Run() + ModsTests.Run() + AboutTests.Run() + SeatCapsTests.Run() + RadioScriptTests.Run() + CameraTests.Run() + ControlsRefTests.Run() + QueueTests.Run() + WorkspaceTests.Run() + CoopEntryTests.Run() + CoopMatchTests.Run() + CoopLoadTests.Run() + CoopInsertTests.Run() + PlayerTagTests.Run() + MapMarkerTests.Run() + BlackoutTests.Run() + PictureCycleTests.Run() + IntroVideoTests.Run() + PerfTests.Run() + LoadProfileTests.Run() + LoadAheadTests.Run() + VehicleFrameTests.Run() + SeatStepTests.Run() + CamOverrideTests.Run() + MotionTests.Run() + InteractionTests.Run() + SettingsMetaTests.Run(src) + SettingsDraftTests.Run() + SettingsGuardTests.Run() + ProfileMigrationTests.Run() + SettingsLayoutTests.Run(src) + KitTests.Run(src) + StageDTests.Run() + CompassTests.Run() + DeployTests.Run() + TapHoldTests.Run() + VehicleQueryTests.Run() + VehicleSpawnTests.Run() + So01ProbeTests.Run() + FsProbeTests.Run() + TacticalArtTests.Run() + MortarTests.Run() + DepthTests.Run() + HudFrameTests.Run() + FolderTests.Run() + MusicTests.Run() + FxTests.Run() + BloodTests.Run() + GunFxTests.Run() + GunKitTests.Run(src) + ScopeTests.Run() + BinocularTests.Run(src) + JavelinTests.Run(src) + GrenadeTests.Run(src) + GadgetTests.Run(src) + SoldierKitTests.Run(src) + SoldierMotionTests.Run() + GunnerTests.Run() + LoadoutScreenTests.Run() + SquadPlanTests.Run() + SpotTests.Run() + CrosshairTests.Run() + TurretSightTests.Run() + VehicleSightTests.Run(src) + PilotLooksTests.Run() + ShotPathTests.Run() + BlastTests.Run() + SkyTests.Run() + MountTests.Run(src) + VehiclePartsTests.Run(src) + VehicleLooksTests.Run(src);
        Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " FAILED");
        return failed == 0 ? 0 : 1;
    }
}
