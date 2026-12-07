// Map list data and its text format, Unity-free (tests/run.sh checks it).
// Since v0.41 a list owns complete defaults: a copy of the MATCH settings taken when the list is made
// (or when it is migrated), changed only from the list itself. Each map's overrides sit on top of them.
// Before v0.41 (format version 1) the defaults were only the differences from whatever the MATCH tab
// held at the time of play, so editing MATCH silently changed every saved list.
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal class MapListEntry
    {
        public string Map;
        public MatchSettings Over = new MatchSettings();
        public MapListEntry Clone() => new MapListEntry { Map = Map, Over = Over.Clone() };
    }

    internal class MapList
    {
        public const int CurrentVersion = 2;
        public string Name = "", File;
        public int Version = CurrentVersion;
        public MatchSettings Defaults = new MatchSettings();
        public List<MapListEntry> Entries = new List<MapListEntry>();
        public bool Shuffle, Repeat;
        public MapList Clone() => new MapList { Name = Name, File = File, Version = Version, Defaults = Defaults.Clone(), Entries = Entries.Select(e => e.Clone()).ToList(), Shuffle = Shuffle, Repeat = Repeat };

        // A new list starts from a copy of the current match settings.
        public static MapList Create(string name, MatchSettings match) => new MapList { Name = name, Defaults = (match ?? new MatchSettings()).Clone() };

        // What a map is played with: the list's defaults, then that map's own changes.
        public MatchSettings Effective(MapListEntry e) => MatchSettings.Merge(Defaults, e != null ? e.Over : null);

        // Old lists: fold the match settings of the moment into the defaults, so the list plays exactly as it
        // did before and stops following MATCH from now on. Returns true when the list changed (save it).
        public bool OwnDefaults(MatchSettings match)
        {
            if (Version >= CurrentVersion) return false;
            Defaults = MatchSettings.Merge(match, Defaults);
            Version = CurrentVersion;
            return true;
        }
    }

    internal static class MapListFormat
    {
        public static MapList Parse(string[] fileLines, string f, string fallbackName)
        {
            var l = new MapList { File = f, Name = fallbackName, Version = 1 };   // no version line = before v0.41
            MapListEntry cur = null;
            foreach (var raw in fileLines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                if (k == "name") l.Name = v;
                else if (k == "version") { int n; if (int.TryParse(v, out n)) l.Version = n; }
                else if (k == "shuffle") l.Shuffle = v == "1";
                else if (k == "repeat") l.Repeat = v == "1";
                else if (k == "entry") { cur = new MapListEntry { Map = v }; l.Entries.Add(cur); }
                else if (k == "map")   // old Playlists format: map=<scene>|<mode>
                {
                    var parts = v.Split('|');
                    cur = new MapListEntry { Map = parts[0].Trim() };
                    if (parts.Length > 1 && parts[1].Trim().Length > 0) cur.Over.Mode = parts[1].Trim();
                    l.Entries.Add(cur);
                }
                else if (k.StartsWith("default.")) l.Defaults.Read(k.Substring(8), v);
                else if (k.StartsWith("entry.") && cur != null) cur.Over.Read(k.Substring(6), v);
            }
            return l;
        }

        public static List<string> Lines(MapList l)
        {
            var lines = new List<string> { "# Ravenfield: Reloaded map list", "name=" + l.Name, "version=" + l.Version };
            if (l.Shuffle) lines.Add("shuffle=1");
            if (l.Repeat) lines.Add("repeat=1");
            l.Defaults.Write(lines, "default.");
            foreach (var e in l.Entries) { lines.Add("entry=" + e.Map); e.Over.Write(lines, "entry."); }
            return lines;
        }
    }
}
