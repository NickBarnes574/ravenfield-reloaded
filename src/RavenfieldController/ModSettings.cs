// Reloaded's own settings (BepInEx config entries) as registry Settings. The config file, its sections,
// keys and saved values are unchanged: a Setting reads and writes the same ConfigEntry, so BepInEx keeps
// saving them exactly as before. Category, group, Advanced and "takes effect" metadata live here, once,
// for every settings screen. BepInEx only (no Unity), so tests/SettingsTests.cs can load it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace RavenfieldController
{
    internal static class ModSettings
    {
        // Settings screen categories, in order. Ravenfield's own options join GAME, VIDEO, AUDIO & MUSIC and CONTROLS.
        public static readonly string[] Categories = { "GAME", "VIDEO", "AUDIO & MUSIC", "CONTROLS", "AIMING", "VEHICLES", "HUD & RETICLES", "INTERFACE", "MATCHES" };
        public static readonly HashSet<string> ReloadedOnly = new HashSet<string> { "AIMING", "VEHICLES", "HUD & RETICLES", "INTERFACE", "MATCHES" };

        static readonly string[] MusicKeys = { "CustomMenuMusic", "MenuMusicVolume", "MenuSoundVolume" };

        // Fine-tuning settings, hidden unless Advanced is on.
        static readonly HashSet<string> Advanced = new HashSet<string>
        {
            "Look.ResponseCurve", "Look.AimDownSightsMultiplier", "Look.TurnBoost", "Look.TurnBoostDelay", "Look.TurnBoostRampTime",
            "Sticks.Deadzone", "Sticks.OuterDeadzone",
            "Controls.SprintAutoHold", "Controls.WheelHoldTime",
            "Vehicles.HelicopterZoomFOV", "Vehicles.PlaneZoomFOV", "Vehicles.AircraftCameraLag", "Vehicles.LandCameraLag",
            "Vehicles.LandCameraHeight", "Vehicles.ChaseCameraRecenterDelay", "Vehicles.LandTurretTraverseSpeed",
            "Vehicles.LandTurretElevationSpeed", "Vehicles.PlaneAssistStrength",
            "Markers.MaxMarkers", "Markers.MarkerLifetime",
            "Reticles.ReticleOpacity", "Reticles.ShowReloadProgress",
        };

        // When a change applies (everything else: straight away).
        static readonly Dictionary<string, SettingTakesEffect> Effect = new Dictionary<string, SettingTakesEffect>
        {
            { "Controls.GrenadeSlot", SettingTakesEffect.NextSpawn },
            { "Controls.BinocularSlot", SettingTakesEffect.NextSpawn },
            { "Interface.ReloadedSplash", SettingTakesEffect.NextLaunch },
            { "Interface.SplashSeconds", SettingTakesEffect.NextLaunch },
            { "Interface.IntroVideo", SettingTakesEffect.NextLaunch },
        };

        // Settings that change the screens you're using right now, so they're main-menu only.
        static readonly HashSet<string> MenuOnly = new HashSet<string> { "Interface.ReloadedFrontend", "Interface.ModernMatchSetup" };

        public static bool IsAdvanced(ConfigEntryBase e) => Advanced.Contains(Id(e));
        public static string Id(ConfigEntryBase e) => e.Definition.Section + "." + e.Definition.Key;

        public static string CategoryOf(ConfigEntryBase e) => CategoryOf(e.Definition.Section, e.Definition.Key);

        // Sections that hold stored data or keyboard keys, never shown as settings rows.
        public static readonly HashSet<string> HiddenSections = new HashSet<string> { "Game", "Loadout", "Keyboard", "Debug", "Settings", "Profiles", "Layout" };

        // Replaced by the per-class Camera section (v0.67.11): kept in the file for the one-time carry-over only.
        // Deliberately hidden single entries (stored data or superseded settings).
        public static readonly HashSet<string> HiddenKeys = new HashSet<string>
        {
            "Vehicles.CustomHelicopterFOV", "Vehicles.HelicopterFOV", "Vehicles.HelicopterZoomFOV", "Vehicles.CustomPlaneFOV", "Vehicles.PlaneFOV", "Vehicles.PlaneZoomFOV",
            "Vehicles.AircraftChaseCameraDistance", "Vehicles.LandChaseCameraDistance", "Vehicles.LandCameraHeight", "Camera.Migrated",
            "Camera.AdaptiveMigrated", "Camera.PreAdaptive", "Camera.TypesMigrated",
        };

        public static string CategoryOf(string s, string k)
        {
            switch (s)
            {
                case "Controls": case "Rumble": return "CONTROLS";
                case "Look": case "Sticks": return "AIMING";
                case "Vehicles": return HiddenKeys.Contains("Vehicles." + k) ? null : "VEHICLES";
                case "Markers": return "VEHICLES";
                case "Camera": return HiddenKeys.Contains("Camera." + k) || CameraModel.IsOldKey(k) ? null : "VEHICLES";
                case "Reticles": case "Hud": return "HUD & RETICLES";
                case "Interface": return MusicKeys.Contains(k) ? "AUDIO & MUSIC" : "INTERFACE";
                case "MapLists": return "MATCHES";
            }
            return null; // Game, Loadout, Keyboard, Debug, Settings, Profiles...: stored data or keys, not shown
        }

        // Friendlier groups inside a category.
        public static string GroupOf(ConfigEntryBase e)
        {
            string k = e.Definition.Key;
            switch (e.Definition.Section)
            {
                case "Controls":
                    if (k.StartsWith("Tactical")) return "Tactical map";
                    if (k.Contains("Wheel")) return "Wheels";
                    if (k.Contains("Profile") || k.Contains("Hints")) return "Controller";
                    if (k.Contains("Sprint") || k.Contains("Crouch") || k.Contains("Prone")) return "Movement";
                    if (k.EndsWith("Slot")) return "Extra loadout slots";
                    return "Buttons";
                case "Look": return k.StartsWith("AimAssist") ? "Aim assist" : "Look speed";
                case "Sticks": return "Sticks";
                case "Vehicles":
                    if (k.StartsWith("Helicopter") || k.StartsWith("CustomHelicopter")) return "Helicopters";
                    if (k.StartsWith("Plane") || k.StartsWith("CustomPlane")) return "Planes";
                    if (k.StartsWith("Land")) return "Ground vehicles and boats";
                    if (k.StartsWith("Aircraft") || k.StartsWith("SmoothAircraft")) return "Aircraft";
                    return "General";
                case "Markers": return "Markers (aircraft and binoculars)";
                case "Camera":
                    {
                        var t = CameraModel.TypeOfKey(k);
                        if (t != null) return CameraModel.TypeName(t.Value);
                        return k == "ChaseLag" ? "All vehicles" : "Camera";
                    }
                case "Rumble": return "Vibration";
                case "Interface": return MusicKeys.Contains(k) ? "Menu music" : "Menus";
                case "MapLists": return "Map lists";
                case "Reticles": return k.EndsWith("Reticle") || k == "Crosshair" ? "Reticle style" : "Appearance";
                case "Hud":
                    if (k == "ReloadedHud") return "HUD";
                    if (k.StartsWith("Mission") || k == "RadioComms" || k == "RadioScript") return "Spec Ops objectives";
                    if (k == "DeathCard" || k == "KillCamPicture") return "Death screen";
                    if (k.StartsWith("Coop")) return "Co-op teammates";
                    if (k.StartsWith("Map")) return "Map markers";
                    if (k == "HudPreset" || k == "VehicleHud" || k == "HudScale" || k == "HudOpacity" || k == "SafeArea") return "HUD layout";
                    return "HUD elements";
            }
            return e.Definition.Section;
        }

        // Per-element HUD opacity and size are fine-tuning: shown with Advanced (the Show rows are always there).
        static bool IsHudElementTuning(ConfigEntryBase e)
        {
            string k = e.Definition.Key;
            return e.Definition.Section == "Hud" && k != "HudOpacity" && k != "HudScale" && (k.EndsWith("Opacity") || k.EndsWith("Scale"));
        }

        static bool Shown(Type t) => t == typeof(bool) || t == typeof(float) || t == typeof(int) || t.IsEnum;

        // Every shown config entry as a Setting (call again after more entries are bound).
        public static void Register(SettingsRegistry reg, ConfigFile cfg)
        {
            reg.RemoveWhere(s => s.Reloaded);
            foreach (var e in cfg.Keys.Select(k => cfg[k]))
            {
                if (!Shown(e.SettingType) || CategoryOf(e) == null) continue;
                reg.Add(From(e));
            }
        }

        // Display name of an enum choice. LandMode keeps its config names (Smooth, Modern) so saved files load,
        // but shows Nick's names since v0.67.0.
        public static string OptionLabel(object o)
        {
            if (o != null && o.GetType().Name == "LandMode")
            {
                string n = o.ToString();
                if (n == "Smooth") return "Standard";
                if (n == "Modern") return "War Thunder";
            }
            if (o != null && o.GetType().Name == "EdgeSmoothingLevel" && o.ToString()[0] == 'X') return o.ToString().Substring(1) + "x";   // X4 = "4x"; by name: the tests build without that file
            return Setting.Pretty(o != null ? o.ToString() : "");
        }

        public static Setting From(ConfigEntryBase e)
        {
            var id = Id(e);
            var t = e.SettingType;
            var s = new Setting
            {
                Id = id,
                Label = Setting.Pretty(e.Definition.Key),
                Help = e.Description != null ? e.Description.Description ?? "" : "",
                Category = CategoryOf(e),
                Group = GroupOf(e),
                Reloaded = true,
                Advanced = Advanced.Contains(id) || IsHudElementTuning(e),
                Default = e.DefaultValue,
                Store = e,
                Get = () => e.BoxedValue,
                Set = v => e.BoxedValue = v,
                TakesEffect = Effect.TryGetValue(id, out var fx) ? fx : SettingTakesEffect.Now,
                Where = MenuOnly.Contains(id) ? SettingWhere.MenuOnly : SettingWhere.Anywhere,
                Preview = e.Definition.Section == "Reticles" ? "reticle" : null,
            };
            if (e.Definition.Section == "Camera")
            {
                // CAM-3: one vehicle type's rows at a time (the Editing row picks it); labels without the type prefix.
                string ck = e.Definition.Key;
                var ct = CameraModel.TypeOfKey(ck);
                if (ct != null) { var only = ct.Value; s.Visible = () => CameraModel.EditingType() == only; }
                if (ck == "Editing") s.Rebuilds = true;
                string lk = ct != null && ck != "HeliFollowTravel" ? ck.Substring(ct.Value.ToString().Length) : ck;
                string lab; if (CameraModel.Labels.TryGetValue(lk, out lab)) s.Label = lab;
                if (lk == "CamAimDistance" || lk == "CamAimHeight" || lk == "CamAimAngle") s.Advanced = true;
            }
            if (t == typeof(bool)) { s.Kind = SettingKind.Toggle; s.Options = new object[] { false, true }; s.OptionNames = new[] { "Off", "On" }; }
            else if (t.IsEnum)
            {
                s.Kind = SettingKind.Choice;
                s.Options = Enum.GetValues(t).Cast<object>().ToArray();
                s.OptionNames = s.Options.Select(o => OptionLabel(o)).ToArray();
                if (t == typeof(VehCategory)) s.OptionNames = s.Options.Select(o => CameraModel.TypeName((VehCategory)o)).ToArray();
                // UX-02 (package: "remove duplicate Detailed option ... only if identical to Standard"): HudLayout.Shows
                // treats Detailed exactly like Standard, so it is no longer offered; Hud.Bind moves a stored Detailed to Standard.
                if (t == typeof(HudPreset)) { s.Options = s.Options.Where(o => (HudPreset)o != HudPreset.Detailed).ToArray(); s.OptionNames = s.Options.Select(o => OptionLabel(o)).ToArray(); }
            }
            else
            {
                s.Kind = SettingKind.Number;
                s.Whole = t == typeof(int);
                var av = e.Description != null ? e.Description.AcceptableValues : null;
                if (av is AcceptableValueRange<float> rf) { s.Min = rf.MinValue; s.Max = rf.MaxValue; s.HasRange = true; }
                else if (av is AcceptableValueRange<int> ri) { s.Min = ri.MinValue; s.Max = ri.MaxValue; s.HasRange = true; }
                else if (s.Whole) { s.Min = 0; s.Max = 100; s.HasRange = true; }
                else { s.Min = 0; s.Max = 1; s.HasRange = true; } // same as the old panels: a float with no range is 0-1
                if (s.Whole) s.Step = 1;
                string k = e.Definition.Key;
                s.FormatValue = v => FormatFloat(k, v);
            }
            return s;
        }

        // Value text with units, as the Mod Settings panel showed it.
        public static string FormatFloat(string k, object o)
        {
            if (o is int && (k.EndsWith("Opacity") || k.EndsWith("Scale") || k == "SafeArea")) return o + "%";
            if (!(o is float)) return Convert.ToString(o, CultureInfo.InvariantCulture);
            float f = (float)o;
            var c = CultureInfo.InvariantCulture;
            if (k.EndsWith("CamSide")) return f == 0f ? "Centered" : Math.Abs(f).ToString("0.0", c) + " m " + (f > 0f ? "right" : "left");
            if (k.EndsWith("CamFirstAimZoom")) return Math.Abs(f - 1f) < 0.001f ? "Native" : "Native ×" + f.ToString("0.0", c);
            if (k.EndsWith("CamMotion") || k.EndsWith("CamThirdMotion")) { int m = (int)Math.Round(f); return m <= 0 ? "Off" : m == 1 ? "Low" : m == 2 ? "Medium" : "High"; }
            if (k.EndsWith("CamAimAngle")) return f == 0f ? "0°" : Math.Abs(f).ToString("0", c) + "° " + (f > 0f ? "higher" : "lower");
            if (k.EndsWith("CamFirstPersonFOV")) return f == 0f ? "Native" : "Native " + (f > 0f ? "+" : "") + f.ToString("0", c) + "°";
            if (k.EndsWith("CamDistance") || k.EndsWith("CamAimDistance") || k.EndsWith("CamAimZoom")) return (f * 100f).ToString("0", c) + "%";
            if (f == 0f && k.EndsWith("FOV")) return "Game default";
            if (k.EndsWith("Height") && k != "LandCameraHeight") return (f > 0f ? "+" : "") + f.ToString("0.0", c) + " m";
            if (k.EndsWith("MusicVolume")) return (f * 100f).ToString("0", c) + "%";   // 0-1 volume, shown like the game's sliders
            if (k == "MarkerLifetime") return f == 0f ? "Never" : f.ToString("0", c) + " s";
            if (k.EndsWith("FOV")) return f.ToString("0", c) + "°";
            if (k == "LandCameraHeight") return f.ToString("0.0", c) + " m";
            if (k.EndsWith("ThirdPersonDistance") || k.EndsWith("AimDistance2") || k.EndsWith("AimDistance")) return (f * 100f).ToString("0", c) + "%";   // share of the automatic / third-person distance (CAM-2)
            if (k.Contains("Distance") && !k.Contains("Show")) return f.ToString("0.0", c) + "×";
            if (k.EndsWith("Delay") || k.EndsWith("Lag") || k.EndsWith("Time") || k.EndsWith("Ramp")) return f.ToString("0.00", c) + " s";
            if (k.Contains("Speed") && f >= 20f) return f.ToString("0", c) + "°/s";
            return f >= 20f ? f.ToString("0", c) : f.ToString("0.00", c);
        }
    }

    // UX-02 save guard (0.76.1.1, Nick 11 Dec): Live previews sit in the ConfigEntries, so ANY save of the config file
    // (another system's Cfg.Save, BepInEx's own save-on-set, a controller profile) would write them before Apply.
    // Every such save runs through WithCommitted: the committed values go back into the entries silently (no
    // SettingChanged event, no save-on-set), the save runs, the previews come back. Stored data and other systems'
    // values are never touched, because only pending Live settings are swapped.
    internal static class ConfigSaveGuard
    {
        static readonly Dictionary<Type, FieldInfo> fields = new Dictionary<Type, FieldInfo>();
        [ThreadStatic] static int depth;
        public static bool InGuard => depth > 0;
        public static ConfigFile Target;     // Reloaded's config file (set when Settings opens)
        public static bool Applying;         // Settings Apply is writing: its saves hold the new values

        // Whether a save of this file must hold the committed values instead of what is in memory.
        public static bool Guards(ConfigFile f) => f != null && f == Target && !Applying && !InGuard && Setting.Draft != null && Setting.Draft.Dirty;

        public static void SilentSet(ConfigEntryBase e, object v)
        {
            var t = e.GetType();
            FieldInfo f;
            if (!fields.TryGetValue(t, out f)) { f = t.GetField("_typedValue", BindingFlags.Instance | BindingFlags.NonPublic); fields[t] = f; }
            if (f == null) throw new MissingFieldException(t.Name, "_typedValue");   // BepInEx changed: refuse rather than save previews
            f.SetValue(e, v);
        }

        // Runs save with the committed values in place of the pending Live previews.
        public static void WithCommitted(SettingsDraft d, Action save)
        {
            if (d == null || !d.Dirty || depth > 0) { save(); return; }
            var swapped = new List<KeyValuePair<ConfigEntryBase, object>>();
            depth++;
            try
            {
                foreach (var kv in d.LiveCommitted())
                {
                    var e = kv.Key.Store as ConfigEntryBase;
                    if (e == null) continue;
                    swapped.Add(new KeyValuePair<ConfigEntryBase, object>(e, e.BoxedValue));
                    SilentSet(e, kv.Value);
                }
                save();
            }
            finally
            {
                for (int i = swapped.Count - 1; i >= 0; i--) { try { SilentSet(swapped[i].Key, swapped[i].Value); } catch { } }
                depth--;
            }
        }
    }

    // UX-02: every save of Reloaded's config file goes through the guard while Settings has unapplied changes
    // (another system's explicit Cfg.Save included); Apply's own saves pass straight through. Patched in Plugin.
    [HarmonyPatch(typeof(ConfigFile), nameof(ConfigFile.Save))]
    internal static class ConfigFileSavePatch
    {
        static bool Prefix(ConfigFile __instance)
        {
            if (!ConfigSaveGuard.Guards(__instance)) return true;
            ConfigSaveGuard.WithCommitted(Setting.Draft, __instance.Save);   // re-enters with InGuard: the original save runs
            return false;
        }
    }
}
