// UX-02 (approved 11 Dec 2026): what each stored value IS, in one place. Scope says who owns it (a controller
// profile, the player globally, stored player data, developer switches, legacy or orphaned keys); Preview says
// whether a settings session may show a change live (and take it back on Discard) or must hold it until Apply.
// 0.76.0 only describes; later releases use it for the Apply/Discard transaction and the profile allowlist.
// Pure (no Unity, no BepInEx): tests/SettingsMetaTests.cs checks every config key has a scope.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum SettingScope { Global, Pad, StoredData, UiState, Developer, Legacy, Orphan }

    internal enum PreviewPolicy { Live, Deferred }

    internal static class SettingsMeta
    {
        // Controller-specific values, the only ones a controller profile may hold (UX-02 plan 3.3, Nick 11 Dec:
        // vehicle control MODES stay global because they also choose the camera style).
        public static readonly HashSet<string> PadAllowlist = new HashSet<string>
        {
            "Look.YawSpeed", "Look.PitchSpeed", "Look.ResponseCurve", "Look.AimDownSightsMultiplier", "Look.TurnBoost",
            "Look.TurnBoostDelay", "Look.TurnBoostRampTime", "Look.InvertY", "Look.AimAssist", "Look.AimAssistStrength",
            "Sticks.Deadzone", "Sticks.OuterDeadzone", "Sticks.SwapSticks",
            "Rumble.Enabled", "Rumble.Strength",
            "Controls.AimButton", "Controls.CrouchButton", "Controls.HoldCrouchForProne", "Controls.SprintAutoHold",
            "Controls.AutoSprint", "Controls.MapButton", "Controls.WheelHoldTime", "Controls.WheelDeadzone",
            "Controls.TacticalCursorSpeed", "Controls.TacticalCursorDeadzone", "Controls.TacticalSnapping", "Controls.TacticalSnapDistance",
            "Vehicles.InvertFlightPitch", "Vehicles.PlaneAssistStrength", "Vehicles.LandTurretTraverseSpeed", "Vehicles.LandTurretElevationSpeed",
        };

        // Player data kept in the config file: never a setting, never reset, never in a controller profile.
        static readonly HashSet<string> Stored = new HashSet<string>
        {
            "Game.DefaultConfiguration", "Game.SpecOpsCallsign", "Game.LastMapList", "Game.FavoriteMaps", "Game.RecentMaps",
            "Game.MapFilters", "Game.ModFilters", "Game.MutatorFilters", "Game.FavoriteWeapons", "Game.SquadSilencers", "Game.GunPatriot", "Game.SoldierGear", "Game.BlueSoldiers", "Game.RedSoldiers", "Game.RecentWeapons", "Game.SpecOpsInfil", "Game.FavoriteVehicles", "Game.RecentVehicles",
            "Loadout.GrenadeSlotWeapon", "Loadout.BinocularSlotWeapon", "Loadout.BackWeapon",
            "Camera.Migrated", "Camera.AdaptiveMigrated", "Camera.PreAdaptive", "Camera.TypesMigrated", "Profiles.Schema",   // migration markers/backup
        };

        // Keys still in players' files but no longer read by any code (kept untouched; no cleanup in UX-02).
        public static readonly HashSet<string> Orphans = new HashSet<string>
        {
            "Controls.SquadCallButton", "Debug.UiDump", "Debug.LoadoutDiagnostics", "Game.LastPlaylist", "Game.FavouriteWeapons", "Game.SilencedWeapons",
            "Hud.MissionMarker", "Look.SpeedX", "Look.SpeedY", "Movement.SprintToggle", "Playlists.AutoAdvance",
            "Playlists.CountdownSeconds", "Settings.LoadingPriority", "Vehicles.HeliAimHeight", "Vehicles.HeliAimDistance2",
            "Vehicles.HeliAimZoom2", "Vehicles.HeliAimDistance", "Vehicles.HeliAimZoom", "Vehicles.AircraftControls",
            "Vehicles.SmoothAircraftCamera", "Vehicles.SmoothLandCamera", "Vehicles.LandWarThunderCamera",
            "Vehicles.LandWarThunderAiming", "Vehicles.LandWarThunderDriving", "Vehicles.ThirdPersonCrosshair",
            "Vehicles.SmoothChaseCamera", "Vehicles.ChaseCameraLag", "Vehicles.CustomAircraftFOV", "Vehicles.AircraftFOV",
            "Vehicles.AircraftZoomFOV", "Controls.LeanButtons", "Reticles.OnFootReticle",
        };

        // Bound and read only to carry old values into their replacements (hidden rows).
        static readonly HashSet<string> LegacyKeys = new HashSet<string>
        {
            "Vehicles.CustomHelicopterFOV", "Vehicles.HelicopterFOV", "Vehicles.HelicopterZoomFOV", "Vehicles.CustomPlaneFOV",
            "Vehicles.PlaneFOV", "Vehicles.PlaneZoomFOV", "Vehicles.AircraftChaseCameraDistance", "Vehicles.LandChaseCameraDistance",
            "Vehicles.LandCameraHeight",
        };

        // Changes that swap whole screens, apply at the next launch, or switch stores: never previewed live,
        // they wait for Apply (UX-02 transaction contract).
        static readonly HashSet<string> DeferredKeys = new HashSet<string>
        {
            "Interface.ReloadedFrontend", "Interface.ModernMatchSetup", "Interface.ModernMenus", "Interface.RebuiltScreens",
            "Interface.DeployMapLayout", "Interface.DeploySpawnPreview", "Interface.ReloadedSplash", "Interface.SplashSeconds", "Interface.IntroVideo", "Interface.ReloadedLoading",
            "Interface.AfterActionReport", "Interface.ReloadedStartup", "Interface.StartupDetails", "Interface.FasterModLoading", "Interface.ModernWeaponPicker",
            "Hud.ReloadedHud", "Hud.RadioComms", "Hud.RadioScript", "Controls.TacticalMap", "Controls.PerControllerProfiles",
            "Controls.GrenadeSlot", "Controls.BinocularSlot",
        };

        public static string Section(string id) { int d = id.IndexOf('.'); return d < 0 ? id : id.Substring(0, d); }
        public static string Key(string id) { int d = id.IndexOf('.'); return d < 0 ? id : id.Substring(d + 1); }
        public static bool IsNative(string id) => id != null && id.StartsWith("game.", StringComparison.Ordinal);

        public static SettingScope ScopeOf(string id)
        {
            if (IsNative(id)) return SettingScope.Global;           // the game's own options (PlayerPrefs)
            if (Orphans.Contains(id)) return SettingScope.Orphan;
            if (Stored.Contains(id)) return SettingScope.StoredData;
            if (LegacyKeys.Contains(id) || (Section(id) == "Camera" && CameraModel.IsOldKey(Key(id)))) return SettingScope.Legacy;
            if (PadAllowlist.Contains(id)) return SettingScope.Pad;
            if (id == "Camera.Editing" || id == "Settings.ShowAdvanced") return SettingScope.UiState;
            switch (Section(id))
            {
                case "Debug": return SettingScope.Developer;
                case "Settings": return SettingScope.Developer;    // loading/performance switches (perf lane)
                case "Keyboard": return SettingScope.Global;
            }
            return SettingScope.Global;
        }

        public static PreviewPolicy PreviewOf(string id)
        {
            if (IsNative(id)) return PreviewPolicy.Deferred;        // the game applies its options in Options.Save
            if (DeferredKeys.Contains(id)) return PreviewPolicy.Deferred;
            var s = ScopeOf(id);
            if (s == SettingScope.Developer || s == SettingScope.StoredData || s == SettingScope.Legacy || s == SettingScope.Orphan) return PreviewPolicy.Deferred;
            return PreviewPolicy.Live;
        }

        // What today's (0.75.8) controller profile copies: everything except these sections and the switch itself.
        public static bool InLegacyProfile(string id)
        {
            string s = Section(id);
            return s != "Settings" && s != "Debug" && s != "Camera" && id != "Controls.PerControllerProfiles";
        }

        // ---------- effective behavior (UX-02 findings, used by the inventory dump and later by migration) ----------
        // The pad toggles aim/crouch/sprint when the game's own toggle is on, whatever Reloaded's row says (Plugin.cs).
        public static bool PadToggles(bool nativeToggle, bool reloadedToggle) => nativeToggle || reloadedToggle;
        // Custom menu music plays at the game's music volume times Reloaded's menu music volume.
        public static float MenuMusicVolume(float nativeMusic, float reloaded) => Math.Max(0f, nativeMusic) * Math.Max(0f, reloaded);
        // Reloaded's hitmarker and prompts show only while the game's own option is on too.
        public static bool BothGates(bool native, bool reloaded) => native && reloaded;
    }
}
