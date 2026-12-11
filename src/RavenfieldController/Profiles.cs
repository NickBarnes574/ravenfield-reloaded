// Separate controller settings per controller model (UX-02 B2, 0.76.2): only the 31 controller settings
// (SettingsMeta.PadAllowlist) follow the controller; everything else (favorites, loadouts, HUD, interface, keyboard,
// camera...) is global. When a different controller connects, its file is loaded (a new controller starts from
// _shared.txt). Schema and migration: ProfileStore.cs. Nothing runs until the one-time migration has finished.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Configuration;

namespace RavenfieldController
{
    internal static class Profiles
    {
        static ConfigEntry<bool> on;
        static ConfigEntry<int> schema;
        static ConfigFile cfg;
        public static string Active { get; private set; }
        public static bool Ready { get; private set; }     // migrated (or migration not possible: profiles stay off)
        public static MigrationResult LastMigration { get; private set; }
        static int attempts;
        static string Dir => Path.Combine(Paths.ConfigPath, "nick.ravenfield.controller.profiles");

        public static void Bind(ConfigFile c)
        {
            cfg = c;
            on = c.Bind("Controls", "PerControllerProfiles", true, "Keep separate controller settings (look, sticks, rumble, buttons) for each controller model (Xbox, PlayStation, 8BitDo...). Changes apply to the controller that's connected.");
            schema = c.Bind("Profiles", "Schema", 1, "Controller profile file format. 2 = only controller settings per controller (UX-02). Written after the migration is validated; don't edit.");
        }

        public static bool IsPad(string id) => SettingsMeta.ScopeOf(id) == SettingScope.Pad;
        static bool Included(ConfigEntryBase e) => IsPad(e.Definition.Section + "." + e.Definition.Key);
        static string FileFor(string name) => Path.Combine(Dir, ProfileStore.SafeName(name) + ".txt");
        static string SharedFile => Path.Combine(Dir, ProfileStore.SharedName + ".txt");

        static ConfigEntryBase Entry(string sk)
        {
            int t = sk.IndexOf('\t');
            if (t < 0) return null;
            var def = new ConfigDefinition(sk.Substring(0, t), sk.Substring(t + 1));
            return cfg.ContainsKey(def) ? cfg[def] : null;
        }

        public static bool Valid(string sk, string value)
        {
            var e = Entry(sk);
            if (e == null) return false;
            try { TomlTypeConverter.ConvertToValue(value, e.SettingType); return true; } catch { return false; }
        }

        static Dictionary<string, string> CurrentPad()
        {
            var d = new Dictionary<string, string>();
            foreach (var e in cfg.Keys.Select(k => cfg[k]).Where(Included))
                d[ProfileStore.KeyOf(e.Definition.Section, e.Definition.Key)] = e.GetSerializedValue();
            return d;
        }

        static void Apply(Dictionary<string, string> values)
        {
            foreach (var kv in values)
            {
                var e = Entry(kv.Key);
                if (e != null && Included(e)) e.SetSerializedValue(kv.Value);
            }
        }

        // From Plugin.Update, once the game's Options have loaded (the migration needs its Toggle Aim/Crouch/Sprint).
        static void Migrate()
        {
            if (schema.Value >= 2) { Ready = true; return; }
            if (Options.instance == null || attempts > 0 || UnityEngine.Time.frameCount < 10) return;
            attempts++;
            var native = new ProfileStore.NativeToggles();
            try
            {
                native.Aim = Options.GetToggle(OptionToggle.Id.ToggleAim);
                native.Crouch = Options.GetToggle(OptionToggle.Id.ToggleCrouch);
                native.Sprint = Options.GetToggle(OptionToggle.Id.ToggleSprint);
            }
            catch (Exception ex) { Plugin.Log.LogWarning("Profile migration: game options not readable yet (" + ex.Message + ")"); attempts = 0; return; }
            var env = new MigrationEnv
            {
                ConfigDir = Paths.ConfigPath,
                ConfigFile = cfg.ConfigFilePath,
                ProfilesDir = Dir,
                ExtraFiles = new[] { Path.Combine(Paths.ConfigPath, "RavenfieldReloaded.vehicle-cameras.json") },
                Stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture),
                Native = native,
                IsPad = IsPad,
                Valid = Valid,
                CurrentPad = CurrentPad,
                ApplyToConfig = Apply,
                SaveConfig = () => cfg.Save(),
                MarkerDone = () => schema.Value >= 2,
                WriteMarker = () => { schema.Value = 2; cfg.Save(); },
                NativeJson = () => "{\"ToggleAim\": " + (native.Aim ? 1 : 0) + ", \"ToggleCrouch\": " + (native.Crouch ? 1 : 0) + ", \"ToggleSprint\": " + (native.Sprint ? 1 : 0) + "}\n",
            };
            var r = ProfileMigration.Run(env);
            LastMigration = r;
            try { File.WriteAllText(Path.Combine(Paths.BepInExRootPath, "ux02-migration.txt"), "Reloaded " + Plugin.Version + " " + env.Stamp + " UTC\n" + string.Join("\n", r.Log.ToArray()) + "\n"); } catch { }
            foreach (var l in r.Log) Plugin.Log.LogInfo("[Profiles] " + l);
            if (r.Ok) { Ready = true; return; }
            // Profiles stay off this launch (the config keeps its values); the next launch starts over from the backup.
            Plugin.Log.LogWarning("[Profiles] migration failed at " + r.Stage + ": " + r.Error + ". Controller profiles are off until it succeeds.");
            Toast.Show("CONTROLLER PROFILES OFF: SETTINGS MIGRATION FAILED (SEE LOG)");
        }

        static ProfileSwitcher sw;
        static ProfileSwitcher Switcher
        {
            get
            {
                if (sw == null) sw = new ProfileSwitcher
                {
                    Dir = Dir, IsPad = IsPad, Valid = Valid, CurrentPad = CurrentPad, Apply = Apply,
                    // UX-02: a profile written while Settings has unapplied changes holds the committed values.
                    Guard = a => ConfigSaveGuard.WithCommitted(ConfigSaveGuard.Applying ? null : Setting.Draft, a),
                    Log = m => Plugin.Log.LogInfo(m),
                    Warn = m => Plugin.Log.LogWarning(m),
                    Notify = n => Toast.Show(n == ProfileStore.SharedName ? "SHARED CONTROLLER SETTINGS" : "CONTROLLER SETTINGS: " + n.Replace('_', ' ').ToUpperInvariant()),
                };
                return sw;
            }
        }

        public static void Tick(Gamepad pad)
        {
            if (!Ready) { Migrate(); if (!Ready) return; }
            var s = Switcher;
            s.Tick(on != null && on.Value, pad.Connected ? pad.Name : null, SettingsSession.Dirty);
            Active = s.Active;
        }

        // What Settings' controller rows edit right now (UX-02 3.3): the connected controller, or the shared settings.
        public static string EditingLabel
        {
            get
            {
                if (!Ready) return "Controller settings (profiles start after the settings migration)";
                if (on == null || !on.Value || Active == null || Active == ProfileStore.SharedName) return "Shared controller settings";
                return Active.Replace('_', ' ');
            }
        }

        public static void SaveActive() { SaveActive(false); }

        // strict: a failed write throws (Settings Apply reports it and rolls back) instead of only logging.
        public static void SaveActive(bool strict) { if (Ready) Switcher.SaveActive(strict); }
    }
}
