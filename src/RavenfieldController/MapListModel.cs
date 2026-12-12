// Map list data and its text format, Unity-free (tests/run.sh checks it).
// Since v0.41 a list owns complete defaults: a copy of the MATCH settings taken when the list is made
// (or when it is migrated), changed only from the list itself. Each map's overrides sit on top of them.
// Before v0.41 (format version 1) the defaults were only the differences from whatever the MATCH tab
// held at the time of play, so editing MATCH silently changed every saved list.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal class MapListEntry
    {
        public string Map;
        public MatchSettings Over = new MatchSettings();
        public List<string> Extra = new List<string>();   // UX-03b: lines this version doesn't know, written back unchanged
        public MapListEntry Clone() => new MapListEntry { Map = Map, Over = Over.Clone(), Extra = new List<string>(Extra) };
    }

    // What happens after each match of a list (v0.62.6, boards Rules 1-3). Defaults play as before.
    internal enum ListStep { Next, Retry, Wait }

    internal class ListRules
    {
        public const int Global = 0, Off = -1;
        public int Countdown = Global;          // Global = the Map Lists countdown setting, Off = never counts down, else 5-60 s
        public ListStep AfterWin = ListStep.Next;
        public ListStep AfterLoss = ListStep.Next;
        public int Attempts = 3;                // Retry: attempts at one map before the list moves on
        public bool EndToMenu;                  // after the last map: back to Instant Action instead of the summary
        public static readonly int[] AttemptChoices = { 2, 3, 5 };

        public ListRules Clone() => (ListRules)MemberwiseClone();
        public bool IsDefault => Countdown == Global && AfterWin == ListStep.Next && AfterLoss == ListStep.Next && Attempts == 3 && !EndToMenu;

        // Short line for the list header: only what differs from the defaults.
        public string Summary()
        {
            var p = new List<string>();
            if (Countdown == Off) p.Add("no countdown"); else if (Countdown != Global) p.Add(Countdown + " s countdown");
            if (AfterWin == ListStep.Wait) p.Add("waits after a victory");
            if (AfterLoss == ListStep.Retry) p.Add("retries a defeat (" + Attempts + " attempts)");
            else if (AfterLoss == ListStep.Wait) p.Add("waits after a defeat");
            if (EndToMenu) p.Add("ends in Instant Action");
            return string.Join("  ·  ", p.ToArray());
        }

        public static string StepWord(ListStep s) => s == ListStep.Retry ? "Retry this map" : s == ListStep.Wait ? "Wait for me" : "Next map";
        static string Key(ListStep s) => s == ListStep.Retry ? "retry" : s == ListStep.Wait ? "wait" : "next";
        static ListStep Step(string v) => v == "retry" ? ListStep.Retry : v == "wait" ? ListStep.Wait : ListStep.Next;

        public bool Read(string k, string v)
        {
            int n;
            switch (k)
            {
                case "countdown": if (int.TryParse(v, out n)) Countdown = n == Off || n == Global ? n : Math.Max(5, Math.Min(60, n)); break;
                case "win": AfterWin = Step(v) == ListStep.Retry ? ListStep.Next : Step(v); break;   // no retry after a win
                case "loss": AfterLoss = Step(v); break;
                case "attempts": if (int.TryParse(v, out n)) Attempts = Math.Max(2, Math.Min(9, n)); break;
                case "end": EndToMenu = v == "menu"; break;
                default: return false;
            }
            return true;
        }

        public void Write(List<string> lines)
        {
            if (Countdown != Global) lines.Add("rule.countdown=" + Countdown);
            if (AfterWin != ListStep.Next) lines.Add("rule.win=" + Key(AfterWin));
            if (AfterLoss != ListStep.Next) lines.Add("rule.loss=" + Key(AfterLoss));
            if (Attempts != 3) lines.Add("rule.attempts=" + Attempts);
            if (EndToMenu) lines.Add("rule.end=menu");
        }
    }

    internal class MapList
    {
        public const int CurrentVersion = 2;
        public string Name = "", File;
        public int Version = CurrentVersion;
        public MatchSettings Defaults = new MatchSettings();
        public List<MapListEntry> Entries = new List<MapListEntry>();
        public bool Shuffle, Repeat;
        public ListRules Rules = new ListRules();
        public List<string> Extra = new List<string>();   // UX-03b: list-level lines this version doesn't know (kept on save)
        public MapList Clone() => new MapList { Name = Name, File = File, Version = Version, Defaults = Defaults.Clone(), Entries = Entries.Select(e => e.Clone()).ToList(), Shuffle = Shuffle, Repeat = Repeat, Rules = Rules.Clone(), Extra = new List<string>(Extra) };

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
                else if (k.StartsWith("rule.")) { if (!l.Rules.Read(k.Substring(5), v)) Keep(l, cur, line); }
                else if (k.StartsWith("default.")) { if (!l.Defaults.Read(k.Substring(8), v)) l.Extra.Add(line); }
                else if (k.StartsWith("entry.") && cur != null) { if (!cur.Over.Read(k.Substring(6), v)) cur.Extra.Add(line); }
                else Keep(l, cur, line);   // a key from a newer version: kept where it was, written back as is
            }
            return l;
        }

        static void Keep(MapList l, MapListEntry cur, string line) { if (cur != null) cur.Extra.Add(line); else l.Extra.Add(line); }

        public static List<string> Lines(MapList l)
        {
            var lines = new List<string> { "# Ravenfield: Reloaded map list", "name=" + l.Name, "version=" + l.Version };
            if (l.Shuffle) lines.Add("shuffle=1");
            if (l.Repeat) lines.Add("repeat=1");
            l.Rules.Write(lines);
            l.Defaults.Write(lines, "default.");
            lines.AddRange(l.Extra);
            foreach (var e in l.Entries) { lines.Add("entry=" + e.Map); e.Over.Write(lines, "entry."); lines.AddRange(e.Extra); }
            return lines;
        }
    }
}

namespace RavenfieldController
{
    // UX-03c: the saved-list file operations, I/O only (no game types) so tests can run them on a temp folder.
    // The text format is unchanged (MapListFormat). Saving writes a temp file and moves it into place, and a
    // rename deletes the old file only after the new one exists, so a failed write never loses a list.
    internal static class MapListFiles
    {
        public static string SafeName(string name)
        {
            var bad = System.IO.Path.GetInvalidFileNameChars();
            string safe = new string((name ?? "").Select(ch => bad.Contains(ch) ? '_' : ch).ToArray()).Trim();
            return safe.Length == 0 ? "Map list" : safe;
        }

        // Writes l into folder and returns the file it now lives in (also set as l.File). A different list's
        // file is never overwritten: a taken file name gets " 2", " 3" ... (names stay as typed inside).
        public static string Save(string folder, MapList l)
        {
            System.IO.Directory.CreateDirectory(folder);
            string target = System.IO.Path.Combine(folder, SafeName(l.Name) + ".txt");
            string old = l.File;
            if (!string.Equals(old, target, StringComparison.OrdinalIgnoreCase))
            {
                int n = 2;
                string stem = SafeName(l.Name);
                while (System.IO.File.Exists(target) && !string.Equals(target, old, StringComparison.OrdinalIgnoreCase))
                    target = System.IO.Path.Combine(folder, stem + " " + n++ + ".txt");
            }
            string tmp = target + ".tmp";
            System.IO.File.WriteAllLines(tmp, MapListFormat.Lines(l).ToArray());
            if (System.IO.File.Exists(target)) System.IO.File.Delete(target);
            System.IO.File.Move(tmp, target);
            if (old != null && !string.Equals(old, target, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(old)) System.IO.File.Delete(old);
            l.File = target;
            return target;
        }

        public static void Delete(MapList l)
        {
            if (l != null && l.File != null && System.IO.File.Exists(l.File)) System.IO.File.Delete(l.File);
        }
    }
}
