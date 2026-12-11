using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RavenfieldController;

// UX-02 stage C (0.76.3): the pilot information architecture. Every Controls/Camera row of the reconciled inventory
// is placed exactly once, nothing from the old CONTROLS / AIMING / VEHICLES categories is lost, advanced rows sit
// under an expander of their own group, routes lead to real pages, and dependencies point at real settings.
static class SettingsLayoutTests
{
    // SETTINGS_RECONCILED.csv rows with Proposed location Controls / ... or Camera / ... (type tuning rows aside).
    static readonly string[] Expected =
    {
        "game.slider.Fov", "game.toggle.ToggleAim", "game.toggle.ToggleCrouch", "game.toggle.ToggleSprint",
        "game.slider.MouseSensitivity", "game.slider.HelicopterSensitivity", "game.slider.PlaneSensitivity",
        "Controls.SprintAutoHold", "Controls.MapButton", "Controls.LeanButtons", "Controls.WheelHoldTime", "Controls.AimButton",
        "Controls.CrouchButton", "Controls.HoldCrouchForProne", "Controls.AutoSprint", "Controls.PerControllerProfiles",
        "Controls.TacticalCursorSpeed", "Controls.TacticalCursorDeadzone", "Controls.TacticalSnapping", "Controls.TacticalSnapDistance",
        "Rumble.Enabled", "Rumble.Strength", "Look.YawSpeed", "Look.PitchSpeed", "Look.ResponseCurve", "Look.AimDownSightsMultiplier",
        "Look.TurnBoost", "Look.TurnBoostDelay", "Look.TurnBoostRampTime", "Look.InvertY", "Look.AimAssist", "Look.AimAssistStrength",
        "Sticks.Deadzone", "Sticks.OuterDeadzone", "Sticks.SwapSticks", "Camera.Framing", "Camera.SmoothTransitions", "Camera.Editing",
        "Camera.ChaseLag", "Vehicles.InvertFlightPitch", "Vehicles.PlaneControls", "Vehicles.HelicopterControls",
        "Vehicles.PlaneAssistStrength", "Vehicles.AircraftCameraLag", "Vehicles.LandVehicleControls", "Vehicles.LandCameraLag",
        "Vehicles.ChaseCameraRecenterDelay", "Vehicles.LandTurretTraverseSpeed", "Vehicles.LandTurretElevationSpeed",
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
        foreach (var id in Expected) eq(true, placed.ContainsKey(id), id + " placed in the pilot");
        eq(Expected.Length, placed.Count, "pilot names exactly the inventory's Controls/Camera rows");
        foreach (var id in SettingsMeta.PadAllowlist) eq(SettingsLayout.Controls, SettingsLayout.CategoryFor(id, ModSettings.CategoryOf(id.Split('.')[0], id.Split('.')[1])), id + " (controller setting) in Controls");

        // Nothing from the old categories is lost, every shown key has a new home.
        string fixture = Path.Combine(src, "..", "..", "tests", "config-keys.txt");
        int moved = 0, typeRows = 0;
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
            if (old == "CONTROLS" || old == "AIMING" || old == "VEHICLES")
            {
                bool ok = placed.ContainsKey(id) || SettingsLayout.Relocated.ContainsKey(id) || SettingsLayout.IsCameraTypeRow(id);
                eq(true, ok, id + " from " + old + " is in the pilot or relocated");
                if (SettingsLayout.IsCameraTypeRow(id)) { typeRows++; eq(SettingsLayout.Camera, to, id + " type row in Camera"); }
                if (SettingsLayout.Relocated.ContainsKey(id)) moved++;
            }
        }
        eq(55, typeRows, "6 types x 9 rows + heli follow travel");
        eq(SettingsLayout.Relocated.Count, moved, "every relocated key exists");
        eq(true, SettingsLayout.IsCameraTypeAdvanced("Camera.HelicopterCamAimDistance"), "aim distance is advanced");
        eq(false, SettingsLayout.IsCameraTypeAdvanced("Camera.HelicopterCamDistance"), "distance is not advanced");

        // Dependencies.
        foreach (var kv in SettingsLayout.Dependencies)
        {
            eq(true, placed.ContainsKey(kv.Key), "dependent " + kv.Key + " is in the pilot");
            eq(true, placed.ContainsKey(kv.Value.On) || SettingsLayout.Relocated.ContainsKey(kv.Value.On), "dependency " + kv.Value.On + " exists");
        }
        var vals = new Dictionary<string, object> { { "Look.AimAssist", false }, { "Controls.TacticalMap", true }, { "Rumble.Enabled", true } };
        Func<string, object> get = k => vals.ContainsKey(k) ? vals[k] : null;
        eq(true, SettingsLayout.Blocked("Look.AimAssistStrength", get) != null, "assist strength blocked while assist off");
        eq(null, SettingsLayout.Blocked("Rumble.Strength", get), "vibration strength free while vibration on");
        eq(true, SettingsLayout.Blocked("Controls.MapButton", get) != null, "map button blocked while tactical map on");
        eq(null, SettingsLayout.Blocked("Look.YawSpeed", get), "no dependency");
        eq(null, SettingsLayout.Blocked("Controls.TacticalSnapDistance", get), "unknown value = not blocked");

        // Page names.
        eq("CAMERA", SettingsLayout.Parent(SettingsLayout.CameraTypes), "parent");
        eq("VEHICLE TYPE TUNING", SettingsLayout.Title(SettingsLayout.CameraTypes), "title");
        eq(null, SettingsLayout.Parent("CAMERA"), "root has no parent");
        eq(7, SettingsLayout.Categories.Length, "six categories + support");

        Console.WriteLine("SettingsLayout: " + (run - failed) + "/" + run);
        return failed;
    }
}
