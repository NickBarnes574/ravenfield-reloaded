// Match presets: a whole MATCH setup (map, mode, every setting, and the armies & mutators preset)
// saved under a name in BepInEx/Reloaded/MatchPresets/<name>.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RavenfieldController
{
    internal static class MatchPresets
    {
        static string Folder => Path.Combine(Reloaded.Folder, "MatchPresets");

        static string PathOf(string name)
        {
            string safe = new string(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray()).Trim();
            return Path.Combine(Folder, (safe.Length > 0 ? safe : "Preset") + ".txt");
        }

        public static List<string> Names()
        {
            try { return Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.txt").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToList() : new List<string>(); }
            catch { return new List<string>(); }
        }

        public static void Save(string name, MatchSettings s, string map)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var lines = new List<string> { "# Ravenfield: Reloaded match preset", "map=" + (map ?? "") };
                s.Write(lines, "");
                File.WriteAllLines(PathOf(name), lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("Match preset save: " + e.Message); }
        }

        public static bool Load(string name, out MatchSettings s, out string map)
        {
            s = new MatchSettings(); map = null;
            try
            {
                foreach (var raw in File.ReadAllLines(PathOf(name)))
                {
                    int eq = raw.IndexOf('=');
                    if (eq < 0 || raw.StartsWith("#")) continue;
                    string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                    if (k == "map") map = v.Length > 0 ? v : null; else s.Read(k, v);
                }
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Match preset load: " + e.Message); return false; }
        }

        public static void Delete(string name)
        {
            try { File.Delete(PathOf(name)); } catch { }
        }
    }
}
