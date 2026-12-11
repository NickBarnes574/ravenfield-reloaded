// Separate settings per controller model: when a different controller connects, the current
// settings are saved for the old one and the new one's saved settings are loaded.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;

namespace RavenfieldController
{
    internal static class Profiles
    {
        static ConfigEntry<bool> on;
        static ConfigFile cfg;
        public static string Active { get; private set; }
        static string Dir => Path.Combine(Paths.ConfigPath, "nick.ravenfield.controller.profiles");

        public static void Bind(ConfigFile c)
        {
            cfg = c;
            on = c.Bind("Controls", "PerControllerProfiles", true, "Keep separate settings for each controller model (Xbox, PlayStation, 8BitDo...). Changes apply to the controller that's connected.");
        }

        static bool Included(ConfigEntryBase e)
        {
            string s = e.Definition.Section;
            return s != "Settings" && s != "Debug" && s != "Camera" && e.Definition.Key != "PerControllerProfiles";   // camera settings are global (CAM-3, Nick 11 Dec)
        }

        static string FileFor(string name)
        {
            var safe = new string(name.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_').ToArray());
            if (safe.Length > 60) safe = safe.Substring(0, 60);
            return Path.Combine(Dir, safe + ".txt");
        }

        public static void Tick(Gamepad pad)
        {
            if (on == null || !on.Value) { Active = null; return; }
            if (!pad.Connected || string.IsNullOrEmpty(pad.Name) || pad.Name == Active) return;
            if (SettingsSession.Dirty) return;   // UX-02: no profile swap under unapplied changes; it switches after Apply/Discard
            if (Active != null) Save(Active);
            Active = pad.Name;
            if (File.Exists(FileFor(Active))) Load(Active); else Save(Active);
        }

        public static void SaveActive() { SaveActive(false); }

        // strict: a failed write throws (Settings Apply reports it and rolls back) instead of only logging.
        public static void SaveActive(bool strict) { if (on != null && on.Value && Active != null) Save(Active, strict); }

        static void Save(string name) { Save(name, false); }

        static void Save(string name, bool strict)
        {
            // UX-02: a profile written while Settings has unapplied changes holds the committed values.
            ConfigSaveGuard.WithCommitted(ConfigSaveGuard.Applying ? null : Setting.Draft, () => SaveNow(name, strict));
        }

        static void SaveNow(string name, bool strict)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var lines = cfg.Keys.Select(k => cfg[k]).Where(Included)
                    .Select(e => e.Definition.Section + "\t" + e.Definition.Key + "\t" + e.GetSerializedValue());
                File.WriteAllLines(FileFor(name), lines.ToArray());
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning("Saving controller profile failed: " + e.Message);
                if (strict) throw;
            }
        }

        static void Load(string name)
        {
            try
            {
                var map = new Dictionary<string, string>();
                foreach (var line in File.ReadAllLines(FileFor(name)))
                {
                    var parts = line.Split('\t');
                    if (parts.Length == 3) map[parts[0] + "\t" + parts[1]] = parts[2];
                }
                foreach (var e in cfg.Keys.Select(k => cfg[k]).Where(Included).ToList())
                    if (map.TryGetValue(e.Definition.Section + "\t" + e.Definition.Key, out var v)) e.SetSerializedValue(v);
                Plugin.Log.LogInfo("Loaded settings profile for " + name);
                Toast.Show("SETTINGS: " + name.ToUpperInvariant());
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Loading controller profile failed: " + e.Message); }
        }
    }
}
