// UX-02 stage C (0.76.3 pilot): the new Settings information architecture, as data. Pure (no Unity), so
// tests/SettingsLayoutTests.cs can prove every Controls/Camera setting is placed exactly once and nothing from the old
// CONTROLS / AIMING / VEHICLES categories is lost. Approved IA (package DESIGN_SPECIFICATION, decision 1):
// Gameplay, Controls, Camera, HUD & Interface, Graphics, Audio + the Support utility. Pilot (Nick 11 Dec): Controls and
// Camera are rebuilt; the other categories keep today's rows under their new names until the pilot is approved.
// Advanced tuning expands in place inside its own group (decision 2: contextual, progressive disclosure); a route
// opens a different page (vehicle type tuning, overrides, button layout) and B comes back one level.
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum PageItemKind { Header, Setting, Route, Expander, Special }

    internal sealed class PageItem
    {
        public PageItemKind Kind;
        public string Text;       // header text, label override, route/expander label
        public string Id;         // setting id (Setting) / special name (Special)
        public string Page;       // route target
        public string Group;      // expander group: advanced rows of this group show while it is expanded
        public bool Advanced;     // shown only while its group's expander is open
        public override string ToString() => Kind + " " + (Id ?? Page ?? Text);
    }

    // One setting's dependency: changeable only while another setting has a given value. The value is kept (spec:
    // "do not reset disabled dependent values"); the row shows LOCKED and A explains.
    internal sealed class SettingDependency
    {
        public string On;         // the setting it depends on
        public object Needs;      // the value it needs (bools; enums compared by name)
        public string Reason;
    }

    internal static class SettingsLayout
    {
        public const string Gameplay = "GAMEPLAY", Controls = "CONTROLS", Camera = "CAMERA", Hud = "HUD & INTERFACE", Graphics = "GRAPHICS", Audio = "AUDIO";
        public const string Support = "SUPPORT & TROUBLESHOOTING";
        public static readonly string[] Categories = { Gameplay, Controls, Camera, Hud, Graphics, Audio, Support };
        public static bool IsPilot(string cat) => cat == Controls || cat == Camera;

        // Pages: a category's root page has the category's name; sub-pages are "<CATEGORY>/<NAME>".
        public const string CameraTypes = "CAMERA/VEHICLE TYPE TUNING", CameraOverrides = "CAMERA/INDIVIDUAL VEHICLE OVERRIDES", ControlsLayout = "CONTROLS/BUTTON LAYOUT";
        public static string Parent(string page) { int i = page.LastIndexOf('/'); return i < 0 ? null : page.Substring(0, i); }
        public static string Title(string page) { int i = page.LastIndexOf('/'); return i < 0 ? page : page.Substring(i + 1); }
        public static string Crumb(string page) => page.Replace("/", "  ›  ");

        // Pilot rows that leave the old Controls/Aiming/Vehicles categories for another new category (CSV "Proposed location").
        public static readonly Dictionary<string, string> Relocated = new Dictionary<string, string>
        {
            { "Controls.GrenadeSlot", Gameplay }, { "Controls.BinocularSlot", Gameplay },
            { "Controls.ButtonHints", Hud },
            { "Markers.Enabled", Hud }, { "Markers.MaxMarkers", Hud }, { "Markers.ShowDistance", Hud }, { "Markers.MarkVehicles", Hud }, { "Markers.MarkerLifetime", Hud },
            { "Controls.TacticalMap", Support }, { "Sticks.IgnoreWhenUnfocused", Support },
        };

        // Where today's categories go while the other four wait for stage D (their rows unchanged).
        public static readonly Dictionary<string, string[]> Interim = new Dictionary<string, string[]>
        {
            { Gameplay, new[] { "GAME", "MATCHES" } },
            { Hud, new[] { "HUD & RETICLES", "INTERFACE" } },
            { Graphics, new[] { "VIDEO" } },
            { Audio, new[] { "AUDIO & MUSIC" } },
            { Support, new[] { "ABOUT" } },
        };

        // The game's own options the pilot moves out of GAME / CONTROLS (MOUSE).
        public static readonly HashSet<string> PilotNative = new HashSet<string>
        {
            "game.slider.Fov", "game.toggle.ToggleAim", "game.toggle.ToggleCrouch", "game.toggle.ToggleSprint",
            "game.slider.MouseSensitivity", "game.slider.HelicopterSensitivity", "game.slider.PlaneSensitivity",
        };

        public static readonly Dictionary<string, SettingDependency> Dependencies = new Dictionary<string, SettingDependency>
        {
            { "Look.AimAssistStrength", new SettingDependency { On = "Look.AimAssist", Needs = true, Reason = "Turn on Aim assist to change its strength" } },
            { "Rumble.Strength", new SettingDependency { On = "Rumble.Enabled", Needs = true, Reason = "Turn on Vibration to change its strength" } },
            { "Controls.TacticalSnapDistance", new SettingDependency { On = "Controls.TacticalSnapping", Needs = true, Reason = "Turn on Cursor snapping to change its distance" } },
            { "Controls.MapButton", new SettingDependency { On = "Controls.TacticalMap", Needs = false, Reason = "Reloaded's tactical map opens with a press; this applies to Ravenfield's own map (Support > compatibility)" } },
        };

        static PageItem H(string t) => new PageItem { Kind = PageItemKind.Header, Text = t };
        static PageItem S(string id, string label = null) => new PageItem { Kind = PageItemKind.Setting, Id = id, Text = label };
        static PageItem A(string group, string id, string label = null) => new PageItem { Kind = PageItemKind.Setting, Id = id, Text = label, Group = group, Advanced = true };
        static PageItem X(string group, string label) => new PageItem { Kind = PageItemKind.Expander, Group = group, Text = label };
        static PageItem R(string page, string label) => new PageItem { Kind = PageItemKind.Route, Page = page, Text = label };
        static PageItem Sp(string name, string label = null) => new PageItem { Kind = PageItemKind.Special, Id = name, Text = label };

        public static List<PageItem> Page(string page)
        {
            switch (page)
            {
                case Controls: return new List<PageItem>
                {
                    H("CONTROLLER PROFILES"),
                    S("Controls.PerControllerProfiles", "Separate controller profiles"),
                    Sp("ProfileEditing", "Editing"),
                    H("CONTROLLER AIMING"),
                    S("Look.YawSpeed", "Horizontal look speed"),
                    S("Look.PitchSpeed", "Vertical look speed"),
                    S("Look.InvertY", "Invert look"),
                    S("Look.AimAssist", "Aim assist"),
                    S("Look.AimAssistStrength", "Aim assist strength"),
                    S("Sticks.SwapSticks", "Swap sticks"),
                    X("aiming", "Advanced aiming & calibration"),
                    A("aiming", "Look.ResponseCurve", "Response curve"),
                    A("aiming", "Look.AimDownSightsMultiplier", "Look speed while aiming"),
                    A("aiming", "Look.TurnBoost", "Turn boost"),
                    A("aiming", "Look.TurnBoostDelay", "Turn boost delay"),
                    A("aiming", "Look.TurnBoostRampTime", "Turn boost ramp time"),
                    A("aiming", "Sticks.Deadzone", "Stick deadzone"),
                    A("aiming", "Sticks.OuterDeadzone", "Outer deadzone"),
                    H("CONTROLLER BUTTONS"),
                    S("Controls.AimButton", "Aim (controller)"),
                    S("Controls.CrouchButton", "Crouch (controller)"),
                    S("Controls.HoldCrouchForProne", "Hold crouch to go prone"),
                    S("Controls.SprintAutoHold", "Click to keep sprinting"),
                    S("Controls.AutoSprint", "Sprint at full stick"),
                    S("Controls.LeanButtons", "Lean"),
                    S("Controls.MapButton", "Map button"),
                    X("buttons", "Advanced button timing"),
                    A("buttons", "Controls.WheelHoldTime", "Wheel hold time"),
                    H("VIBRATION"),
                    S("Rumble.Enabled", "Vibration"),
                    S("Rumble.Strength", "Vibration strength"),
                    H("VEHICLE CONTROLS"),
                    S("Vehicles.PlaneControls", "Plane controls"),
                    S("Vehicles.HelicopterControls", "Helicopter controls"),
                    S("Vehicles.LandVehicleControls", "Ground vehicle controls"),
                    S("Vehicles.InvertFlightPitch", "Invert flight pitch"),
                    X("vehicles", "Advanced vehicle tuning"),
                    A("vehicles", "Vehicles.PlaneAssistStrength", "Plane assist strength"),
                    A("vehicles", "Vehicles.LandTurretTraverseSpeed", "Turret traverse speed"),
                    A("vehicles", "Vehicles.LandTurretElevationSpeed", "Turret elevation speed"),
                    H("TACTICAL MAP"),
                    S("Controls.TacticalCursorSpeed", "Cursor speed"),
                    S("Controls.TacticalSnapping", "Cursor snapping"),
                    X("tactical", "Advanced cursor tuning"),
                    A("tactical", "Controls.TacticalCursorDeadzone", "Cursor deadzone"),
                    A("tactical", "Controls.TacticalSnapDistance", "Snap distance"),
                    H("MOUSE & KEYBOARD"),
                    S("game.slider.MouseSensitivity", "Mouse sensitivity"),
                    S("game.slider.HelicopterSensitivity", "Helicopter mouse sensitivity"),
                    S("game.slider.PlaneSensitivity", "Plane mouse sensitivity"),
                    S("game.toggle.ToggleAim", "Toggle aim (keyboard & mouse)"),
                    S("game.toggle.ToggleCrouch", "Toggle crouch (keyboard & mouse)"),
                    S("game.toggle.ToggleSprint", "Toggle sprint (keyboard & mouse)"),
                    Sp("KeyBindings", "Key bindings"),
                    H("BUTTON REFERENCE"),
                    R(ControlsLayout, "Button layout"),
                };
                case ControlsLayout: return new List<PageItem> { Sp("LayoutShowing", "Showing") };
                case Camera: return new List<PageItem>
                {
                    H("INFANTRY"),
                    S("game.slider.Fov", "Field of view"),
                    H("VEHICLE CAMERAS"),
                    S("Camera.Framing", "Camera framing"),
                    S("Camera.SmoothTransitions", "Smooth camera switches"),
                    S("Camera.ChaseLag", "Chase camera lag"),
                    R(CameraTypes, "Vehicle type tuning"),
                    R(CameraOverrides, "Individual vehicle overrides"),
                    X("chase", "Advanced chase tuning"),
                    A("chase", "Vehicles.AircraftCameraLag", "Aircraft camera lag"),
                    A("chase", "Vehicles.LandCameraLag", "Ground vehicle camera lag"),
                    A("chase", "Vehicles.ChaseCameraRecenterDelay", "Recenter delay"),
                };
                case CameraTypes: return new List<PageItem>
                {
                    S("Camera.Editing", "Vehicle type"),
                    Sp("CameraTypeRows"),
                    X("typeaim", "Advanced aim camera"),
                };
                case CameraOverrides: return new List<PageItem> { Sp("CameraOverrideRows") };
            }
            return new List<PageItem>();
        }

        public static readonly string[] AllPages = { Controls, ControlsLayout, Camera, CameraTypes, CameraOverrides };

        // Every setting id the pilot pages name (type rows are added by the CameraTypeRows special).
        public static HashSet<string> PilotIds()
        {
            var s = new HashSet<string>();
            foreach (var p in AllPages) foreach (var it in Page(p)) if (it.Kind == PageItemKind.Setting) s.Add(it.Id);
            return s;
        }

        // Camera type rows (Camera.<Type>Cam<Row>, Camera.HeliFollowTravel): the CameraTypeRows special shows them;
        // the advanced aim rows sit under the "typeaim" expander.
        public static bool IsCameraTypeRow(string id) => id.StartsWith("Camera.") && CameraModel.TypeOfKey(id.Substring(7)) != null;
        public static bool IsCameraTypeAdvanced(string id) => IsCameraTypeRow(id) && (id.EndsWith("CamAimDistance") || id.EndsWith("CamAimHeight"));

        // The new category a Reloaded setting belongs to (null: not shown). oldCategory = ModSettings.CategoryOf.
        public static string CategoryFor(string id, string oldCategory)
        {
            if (oldCategory == null) return null;
            string to;
            if (Relocated.TryGetValue(id, out to)) return to;
            if (IsCameraTypeRow(id)) return Camera;
            foreach (var p in AllPages)
                foreach (var it in Page(p)) if (it.Kind == PageItemKind.Setting && it.Id == id) return p.StartsWith(Camera) ? Camera : Controls;
            foreach (var kv in Interim) if (kv.Value.Contains(oldCategory)) return kv.Key;
            return null;
        }

        // Dependency check against current values (bools; anything else compared by its text).
        public static string Blocked(string id, System.Func<string, object> valueOf)
        {
            SettingDependency d;
            if (!Dependencies.TryGetValue(id, out d)) return null;
            var v = valueOf(d.On);
            if (v == null) return null;
            bool ok = d.Needs is bool ? (v is bool && (bool)v == (bool)d.Needs) : string.Equals(v.ToString(), d.Needs.ToString());
            return ok ? null : d.Reason;
        }
    }
}
