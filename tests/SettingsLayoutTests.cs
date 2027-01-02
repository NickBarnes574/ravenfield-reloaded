using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RavenfieldController;

// UX-02 stages C + D (0.76.3 pilot, 0.76.4 the rest): the information architecture. Every row of the reconciled
// inventory is placed exactly once, nothing from any old category is lost, advanced rows sit
// under an expander of their own group, routes lead to real pages, and dependencies point at real settings.
static class SettingsLayoutTests
{
    // Every SETTINGS_RECONCILED.csv row (202) except the 43 camera type rows the CameraTypeRows special shows
    // (0.76.4: all categories are pages; native ids as game.<toggle|dropdown|slider>.<id>).
    static readonly string[] Expected =
    {
        "game.dropdown.Difficulty", "game.dropdown.BotNames", "game.slider.Fov", "game.dropdown.BloodSplats", "game.toggle.Hitmarkers",
        "game.toggle.KillIndicator", "game.toggle.ControlHints", "game.toggle.ToggleAim", "game.toggle.ToggleCrouch", "game.toggle.ToggleSprint",
        "game.toggle.AutoReload", "game.toggle.NeverendingBattles", "game.toggle.AutoLoadLastVehicleMod", "game.slider.SfxVolume", "game.slider.MusicVolume",
        "game.slider.MusicStingVolume", "game.dropdown.AudioMix", "game.dropdown.AudioVoiceCount", "game.dropdown.Quality", "game.toggle.FullScreen",
        "game.toggle.VSync", "game.toggle.HDR", "game.dropdown.AntiAliasing", "game.dropdown.DrawDistance", "game.dropdown.TerrainQuality",
        "game.dropdown.VegetationDensity", "game.dropdown.VegetationDrawDistance", "game.dropdown.MuzzleFlashLight", "game.toggle.WeatherEffects", "game.toggle.ClothPhysics",
        "game.toggle.ColorCorrection", "game.toggle.AmbientOcclusion", "game.dropdown.Bloom", "game.slider.MouseSensitivity", "game.slider.HelicopterSensitivity",
        "game.slider.PlaneSensitivity", "Controls.SprintAutoHold", "Controls.MapButton", "Controls.WheelHoldTime", "Controls.WheelDeadzone",
        "Controls.AimButton", "Controls.CrouchButton", "Controls.HoldCrouchForProne", "Controls.AutoSprint", "Controls.GrenadeSlot",
        "Controls.BinocularSlot", "Controls.ButtonHints", "Controls.PerControllerProfiles", "Controls.TacticalMap", "Controls.TacticalCursorSpeed",
        "Controls.TacticalCursorDeadzone", "Controls.TacticalSnapping", "Controls.TacticalSnapDistance", "Rumble.Enabled", "Rumble.Strength",
        "Look.YawSpeed", "Look.PitchSpeed", "Look.ResponseCurve", "Look.AimDownSightsMultiplier", "Look.TurnBoost",
        "Look.TurnBoostDelay", "Look.TurnBoostRampTime", "Look.InvertY", "Look.AimAssist", "Look.AimAssistStrength",
        "Sticks.IgnoreWhenUnfocused", "Sticks.Deadzone", "Sticks.OuterDeadzone", "Sticks.SwapSticks", "Camera.Framing",
        "Camera.SmoothTransitions", "Camera.Editing", "Camera.ChaseLag", "Markers.Enabled", "Markers.MaxMarkers",
        "Markers.ShowDistance", "Markers.MarkVehicles", "Markers.MarkerLifetime", "Vehicles.InvertFlightPitch", "Vehicles.PlaneControls",
        "Vehicles.HelicopterControls", "Vehicles.PlaneAssistStrength", "Vehicles.AircraftCameraLag", "Vehicles.LandVehicleControls", "Vehicles.RidingHelp", "Vehicles.LandCameraLag",
        "Vehicles.ChaseCameraRecenterDelay", "Vehicles.LandTurretTraverseSpeed", "Vehicles.LandTurretElevationSpeed", "Hud.ReloadedHud", "Hud.HudPreset",
        "Hud.HudScale", "Hud.HudOpacity", "Hud.SafeArea", "Hud.VehicleHud", "Hud.ShowHealth",
        "Hud.HealthOpacity", "Hud.HealthScale", "Hud.ShowWeapon", "Hud.WeaponOpacity", "Hud.WeaponScale",
        "Hud.ShowObjectives", "Hud.ObjectivesOpacity", "Hud.ObjectivesScale", "Hud.ShowSquad", "Hud.SquadOpacity",
        "Hud.SquadScale", "Hud.ShowExtras", "Hud.ExtrasOpacity", "Hud.ExtrasScale", "Hud.ShowCompass", "Hud.CompassOpacity", "Hud.CompassScale", "Hud.HqRadio", "Hud.FirstTimeHints", "Hud.QuietPanels", "Hud.ShowPrompts",
        "Hud.PromptsOpacity", "Hud.PromptsScale", "Hud.ShowHitmarker", "Hud.HitmarkerOpacity", "Hud.HitmarkerScale",
        "Hud.MissionPreset", "Hud.MissionPanel", "Hud.MissionNotifications", "Hud.MissionAutoTrack", "Hud.MissionMarkers",
        "Hud.RadioComms", "Hud.RadioScript", "Hud.CoopNameTags", "Hud.CoopMarkerDistance", "Hud.CoopMarkerShowDistance",
        "Hud.CoopMarkersThroughObstacles", "Hud.MapPlayerMarkers", "Hud.MapVehicleIcons", "Hud.DeathCard", "Hud.KillCamPicture",
        "Reticles.AimReticle", "Reticles.GunReticle", "Reticles.ThirdPersonUnzoomed", "Reticles.LockMarkers", "Reticles.ReticleColor", "Reticles.ReticleSize", "Reticles.ReticleOpacity",
        "Reticles.ShowReloadProgress", "Reticles.VehicleSights", "Reticles.SightScreenLook", "Reticles.ShowVehicleStatus", "Reticles.ShowRange", "Reticles.Crosshair", "Reticles.OnFootReticleWhenAiming",
        "Interface.ModernMenus", "Interface.MenuButtonPrompts", "Interface.RebuiltScreens", "Interface.DeployMapLayout", "Interface.DeploySpawnPreview", "Interface.ReloadedSplash",
        "Interface.SplashSeconds", "Interface.IntroVideo", "Interface.ReloadedLoading", "Interface.AfterActionReport", "Interface.StartupDetails", "Interface.FasterModLoading", "Interface.RoleGear", "Interface.SoldierMotion", "Interface.LowPolyEffects", "Interface.EdgeSmoothing", "Interface.LongShadows", "Game.CustomGuns", "Interface.ReloadedStartup",
        "Interface.ModernMatchSetup", "Interface.MenuAnimations", "Interface.ReloadedFrontend", "Interface.MenuScale", "Interface.ModernWeaponPicker",
        "Interface.CustomMenuMusic", "Interface.MenuMusicVolume", "Interface.MenuSoundVolume", "MapLists.AutoAdvance", "MapLists.CountdownSeconds",
    };

    public static int Run(string src)
    {
        int run = 0, failed = 0;
        Action<object, object, string> eq = (w, g, what) => { run++; if (!Equals(w, g)) { failed++; Console.WriteLine("FAIL SettingsLayout " + what + ": want " + w + " got " + g); } };

        var placed = new Dictionary<string, int>();
        foreach (var p in SettingsLayout.AllPages)
        {
            var items = SettingsLayout.Page(p);
            eq(true, items.Count > 0, p + " has rows");
            var expanders = new HashSet<string>();
            foreach (var it in items)
            {
                if (it.Kind == PageItemKind.Setting) { int n; placed.TryGetValue(it.Id, out n); placed[it.Id] = n + 1; }
                string[] both;
                if (it.Kind == PageItemKind.Special && SettingsLayout.Combined.TryGetValue(it.Id, out both))
                    foreach (var b in both) { int n; placed.TryGetValue(b, out n); placed[b] = n + 1; }
                if (it.Kind == PageItemKind.Expander) eq(true, expanders.Add(it.Group), p + ": one expander per group " + it.Group);
                if (it.Advanced) eq(true, expanders.Contains(it.Group), p + ": " + it.Id + " under an expander above it");
                if (it.Kind == PageItemKind.Route)
                {
                    eq(true, SettingsLayout.AllPages.Contains(it.Page), p + ": route to a real page " + it.Page);
                    eq(p, SettingsLayout.Parent(it.Page), "route " + it.Page + " is a child of " + p);
                }
                if (it.Kind == PageItemKind.Setting && it.Text != null) eq(true, it.Text.Trim().Length > 0, it.Id + " label");
            }
        }
        foreach (var kv in placed) eq(1, kv.Value, kv.Key + " placed once");
        foreach (var id in Expected) eq(true, placed.ContainsKey(id), id + " placed on a page");
        eq(Expected.Length, placed.Count, "pages name exactly the inventory's rows");
        foreach (var id in Expected) eq(true, SettingsLayout.PageOf(id) != null && SettingsLayout.Categories.Contains(SettingsLayout.Root(SettingsLayout.PageOf(id))), id + " has a page in a category");
        foreach (var id in SettingsLayout.NativeHelp.Keys) eq(true, placed.ContainsKey(id), "native help for a placed option " + id);
        foreach (var id in Expected.Where(x => x.StartsWith("game.") && !SettingsLayout.PilotNative.Contains(x) && !SettingsLayout.Combined.Values.Any(v => v.Contains(x)))) eq(true, SettingsLayout.NativeHelp.ContainsKey(id), id + " has help");
        foreach (var c in SettingsLayout.Categories) eq(true, SettingsLayout.AllPages.Contains(c), c + " has a root page");
        foreach (var id in SettingsMeta.PadAllowlist) eq(SettingsLayout.Controls, SettingsLayout.CategoryFor(id, ModSettings.CategoryOf(id.Split('.')[0], id.Split('.')[1])), id + " (controller setting) in Controls");

        // Nothing from the old categories is lost, every shown key has a new home.
        string fixture = Path.Combine(src, "..", "..", "tests", "config-keys.txt");
        int typeRows = 0;
        foreach (var line in File.ReadAllLines(fixture))
        {
            var id = line.Trim();
            if (id.Length == 0 || id.StartsWith("#")) continue;
            int dot = id.IndexOf('.');
            string old = ModSettings.CategoryOf(id.Substring(0, dot), id.Substring(dot + 1));
            var scope = SettingsMeta.ScopeOf(id);
            if (old == null || scope == SettingScope.Orphan || scope == SettingScope.Legacy || scope == SettingScope.StoredData) continue;
            string to = SettingsLayout.CategoryFor(id, old);
            eq(true, to != null, id + " (" + old + ") has a new category");
            {
                bool ok = placed.ContainsKey(id) || SettingsLayout.IsCameraTypeRow(id);
                eq(true, ok, id + " from " + old + " is on a page");
                if (placed.ContainsKey(id)) eq(SettingsLayout.Root(SettingsLayout.PageOf(id)), to, id + " category = its page's");
                if (SettingsLayout.IsCameraTypeRow(id)) { typeRows++; eq(SettingsLayout.Camera, to, id + " type row in Camera"); }
            }
        }
        eq(67, typeRows, "6 types x 11 rows + heli follow travel");
        foreach (var kv in SettingsLayout.Relocated) eq(kv.Value, SettingsLayout.Root(SettingsLayout.PageOf(kv.Key) ?? "?"), kv.Key + " relocated to its page's category");
        eq(true, SettingsLayout.IsCameraTypeAdvanced("Camera.HelicopterCamAimDistance"), "aim distance is advanced");
        eq(true, SettingsLayout.IsCameraTypeAdvanced("Camera.PlaneCamAimAngle"), "aim angle is advanced");
        eq(false, SettingsLayout.IsCameraTypeAdvanced("Camera.HelicopterCamDistance"), "distance is not advanced");

        // Dependencies.
        foreach (var kv in SettingsLayout.Dependencies)
        {
            eq(true, placed.ContainsKey(kv.Key), "dependent " + kv.Key + " is on a page");
            eq(true, placed.ContainsKey(kv.Value.On), "dependency " + kv.Value.On + " exists");
        }
        var vals = new Dictionary<string, object> { { "Look.AimAssist", false }, { "Controls.TacticalMap", true }, { "Rumble.Enabled", true } };
        Func<string, object> get = k => vals.ContainsKey(k) ? vals[k] : null;
        eq(true, SettingsLayout.Blocked("Look.AimAssistStrength", get) != null, "assist strength blocked while assist off");
        eq(null, SettingsLayout.Blocked("Rumble.Strength", get), "vibration strength free while vibration on");
        eq(true, SettingsLayout.Blocked("Controls.MapButton", get) != null, "map button blocked while tactical map on");
        eq(null, SettingsLayout.Blocked("Look.YawSpeed", get), "no dependency");
        eq(null, SettingsLayout.Blocked("Controls.TacticalSnapDistance", get), "unknown value = not blocked");
        vals["Hud.CoopNameTags"] = NameTags.Off; vals["MapLists.AutoAdvance"] = true;
        eq(true, SettingsLayout.Blocked("Hud.CoopMarkerDistance", get) != null, "teammate range blocked while markers off");
        vals["Hud.CoopNameTags"] = NameTags.Contextual;
        eq(null, SettingsLayout.Blocked("Hud.CoopMarkerDistance", get), "teammate range free while markers on");
        eq(null, SettingsLayout.Blocked("MapLists.CountdownSeconds", get), "countdown free while auto advance on");
        vals["MapLists.AutoAdvance"] = false;
        eq(true, SettingsLayout.Blocked("MapLists.CountdownSeconds", get) != null, "countdown blocked while auto advance off");

        // Combined rows: two stores each, one native and one Reloaded, never placed on their own.
        foreach (var kv in SettingsLayout.Combined)
        {
            eq(2, kv.Value.Length, kv.Key + " has two stores");
            eq(true, kv.Value[0].StartsWith("game.toggle.") && !kv.Value[1].StartsWith("game."), kv.Key + " = native + Reloaded");
        }
        eq(false, SettingsMeta.BothGates(true, false), "hitmarker shows only with both gates");

        // HUD preset: Detailed is identical to Standard, so it can go.
        bool[] showAll = Enumerable.Repeat(true, HudLayout.Count).ToArray(); int[] hundred = Enumerable.Repeat(100, HudLayout.Count).ToArray();
        foreach (HudElement e in Enum.GetValues(typeof(HudElement))) eq(HudLayout.Shows(HudPreset.Standard, e), HudLayout.Shows(HudPreset.Detailed, e), "Detailed == Standard for " + e);
        eq(HudPreset.Standard, HudLayout.Detect(HudPreset.Standard, showAll, hundred, hundred), "full HUD detects Standard");

        // Slider (0.76.5): a point on the track maps to a legal, stepped value; the ends are exactly Min and Max.
        var sl = new Setting { Id = "T.S", Kind = SettingKind.Number, Min = 0, Max = 100, HasRange = true, Whole = true, Step = 5, Default = 50 };
        eq(0, sl.AtFraction(0), "slider left end = min");
        eq(100, sl.AtFraction(1), "slider right end = max");
        eq(50, sl.AtFraction(0.51), "slider snaps to the step");
        eq(55, sl.AtFraction(0.53), "slider snaps up");
        eq(0, sl.AtFraction(-2), "slider clamps below");
        var sf = new Setting { Id = "T.F", Kind = SettingKind.Number, Min = 0.2, Max = 3, HasRange = true, Default = 1f };
        eq(3f, sf.AtFraction(1), "float slider right end = max");
        eq(0.2f, sf.AtFraction(0), "float slider left end = min");
        eq(true, sf.AtFraction(0.5) is float, "float slider keeps the type");

        // Page names.
        eq("CAMERA", SettingsLayout.Parent(SettingsLayout.CameraTypes), "parent");
        eq("VEHICLE TYPE TUNING", SettingsLayout.Title(SettingsLayout.CameraTypes), "title");
        eq(null, SettingsLayout.Parent("CAMERA"), "root has no parent");
        eq(7, SettingsLayout.Categories.Length, "six categories + support");

        Console.WriteLine("SettingsLayout: " + (run - failed) + "/" + run);
        return failed;
    }
}
