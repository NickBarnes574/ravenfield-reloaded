// Service Record rules (0.85.20.79, approved by Nick 27 Dec 2026). Pure: no Unity, tested by tests/ServiceTests.cs.
// One line per finished match in BepInEx/Reloaded/service-record.txt; everything the card and the screen show is
// counted from those lines, so removing a match also takes it out of the totals.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RavenfieldController
{
    internal class ServiceEntry
    {
        public DateTime When;                 // local time the match ended
        public string Scene = "", Map = "", Mode = "";
        public AarOutcome Outcome = AarOutcome.Draw;
        public float Seconds = -1f;           // < 0 = unknown
        public bool Night, Coop;
        public bool HasStats;                 // the game's own counters were read
        public int Kills, Deaths, Streak, Vehicles;
        public int Done, Objectives;          // 0 objectives = the mode has none
        public List<KeyValuePair<string, int>> Weapons = new List<KeyValuePair<string, int>>();   // kills per weapon, most first

        public bool Won => AarModel.Good(Outcome);
        public bool Lost => AarModel.Bad(Outcome);
    }

    internal class ServiceTotals
    {
        public int Matches, Won, Lost, Kills, Deaths, Streak, Vehicles;
        public float Seconds;
        public DateTime Since;
        public string Weapon = ""; public int WeaponKills;              // "" = no kill had a weapon yet
        public string MapScene = "", MapName = ""; public int MapMatches, MapWon;
        // Draws count as matches, but neither as won nor as lost.
        public string Rate => Won + Lost > 0 ? (int)Math.Round(100.0 * Won / (Won + Lost)) + "%" : "-";
    }

    internal static class ServiceModel
    {
        public const string Header = "# Ravenfield: Reloaded service record, one finished match per line";
        public const int FormLength = 10, MaxTabs = 4;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string Stamp = "yyyy-MM-ddTHH:mm:ss";

        public static ServiceEntry From(MatchRecord r, string scene, bool night, bool coop, DateTime when, IDictionary<string, int> weapons)
        {
            var e = new ServiceEntry
            {
                When = when, Scene = scene ?? "", Map = r.Map ?? "", Mode = r.Mode ?? "", Outcome = AarModel.Outcome(r), Seconds = r.Seconds,
                Night = night, Coop = coop, HasStats = r.HasTracker, Kills = r.Kills, Deaths = r.Deaths, Streak = r.Streak, Vehicles = r.Vehicles,
                Objectives = r.Objectives.Count, Done = r.Objectives.Count(o => o.Done)
            };
            if (weapons != null) e.Weapons = Sorted(weapons);
            return e;
        }

        static List<KeyValuePair<string, int>> Sorted(IEnumerable<KeyValuePair<string, int>> w)
            => w.Where(k => !string.IsNullOrEmpty(k.Key) && k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.OrdinalIgnoreCase).ToList();

        // ---------- file ----------
        public static string Line(ServiceEntry e)
        {
            var p = new List<string> { "when=" + e.When.ToString(Stamp, Inv), "scene=" + Esc(e.Scene), "map=" + Esc(e.Map), "mode=" + Esc(e.Mode), "result=" + e.Outcome };
            if (e.Seconds >= 0f) p.Add("seconds=" + ((int)e.Seconds).ToString(Inv));
            if (e.Night) p.Add("night=1");
            if (e.Coop) p.Add("coop=1");
            if (e.HasStats) p.Add("stats=" + e.Kills + "," + e.Deaths + "," + e.Streak + "," + e.Vehicles);
            if (e.Objectives > 0) p.Add("objectives=" + e.Done + "," + e.Objectives);
            foreach (var w in e.Weapons) p.Add("weapon=" + w.Value + "," + Esc(w.Key));
            return string.Join("\t", p.ToArray());
        }

        // Names come from mods: a tab, line break or backslash in one must not break the line.
        static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n");
        static string Unesc(string s)
        {
            var b = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '\\' || i + 1 >= s.Length) { b.Append(s[i]); continue; }
                char c = s[++i];
                b.Append(c == 't' ? '\t' : c == 'n' ? '\n' : c);
            }
            return b.ToString();
        }

        // null = not a match (comment, empty or damaged line).
        public static ServiceEntry Parse(string line)
        {
            if (string.IsNullOrEmpty(line) || line[0] == '#') return null;
            var e = new ServiceEntry(); bool when = false, result = false;
            foreach (var part in line.Split('\t'))
            {
                int q = part.IndexOf('=');
                if (q <= 0) continue;
                string k = part.Substring(0, q), v = part.Substring(q + 1);
                int[] n;
                switch (k)
                {
                    case "when": when = DateTime.TryParseExact(v, Stamp, Inv, DateTimeStyles.None, out e.When); break;
                    case "scene": e.Scene = Unesc(v); break;
                    case "map": e.Map = Unesc(v); break;
                    case "mode": e.Mode = Unesc(v); break;
                    case "result": result = Enum.TryParse(v, out e.Outcome) && Enum.IsDefined(typeof(AarOutcome), e.Outcome); break;
                    case "seconds": int s; if (int.TryParse(v, NumberStyles.Integer, Inv, out s)) e.Seconds = s; break;
                    case "night": e.Night = v == "1"; break;
                    case "coop": e.Coop = v == "1"; break;
                    case "stats": n = Ints(v, 4); if (n != null) { e.HasStats = true; e.Kills = n[0]; e.Deaths = n[1]; e.Streak = n[2]; e.Vehicles = n[3]; } break;
                    case "objectives": n = Ints(v, 2); if (n != null) { e.Done = n[0]; e.Objectives = n[1]; } break;
                    case "weapon":
                        int c = v.IndexOf(','), kills;
                        if (c > 0 && int.TryParse(v.Substring(0, c), NumberStyles.Integer, Inv, out kills)) e.Weapons.Add(new KeyValuePair<string, int>(Unesc(v.Substring(c + 1)), kills));
                        break;
                }
            }
            return when && result ? e : null;
        }

        static int[] Ints(string v, int count)
        {
            var p = v.Split(',');
            if (p.Length != count) return null;
            var r = new int[count];
            for (int i = 0; i < count; i++) if (!int.TryParse(p[i], NumberStyles.Integer, Inv, out r[i])) return null;
            return r;
        }

        // Newest first. OrderBy is stable, so matches of the same second keep the later line first.
        public static List<ServiceEntry> Read(IEnumerable<string> lines)
            => lines.Select(Parse).Where(e => e != null).Reverse().OrderByDescending(e => e.When).ToList();

        // ---------- counting ----------
        public static List<ServiceEntry> Of(IEnumerable<ServiceEntry> all, string mode)
            => all.Where(e => mode == null || string.Equals(e.Mode, mode, StringComparison.OrdinalIgnoreCase)).ToList();

        // Tabs: null (all), then the modes played, most played first. A single mode needs no tabs.
        public static List<string> Modes(IEnumerable<ServiceEntry> all)
        {
            var r = new List<string>();
            var modes = all.Where(e => e.Mode.Length > 0).GroupBy(e => e.Mode, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase).Select(g => g.Key).ToList();
            if (modes.Count < 2) return r;
            r.Add(null);
            r.AddRange(modes.Take(MaxTabs - 1));
            return r;
        }

        // list: newest first (Read).
        public static ServiceTotals Totals(List<ServiceEntry> list)
        {
            var t = new ServiceTotals { Matches = list.Count };
            var weapons = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in list)
            {
                if (e.Won) t.Won++; else if (e.Lost) t.Lost++;
                t.Kills += e.Kills; t.Deaths += e.Deaths; t.Vehicles += e.Vehicles; t.Streak = Math.Max(t.Streak, e.Streak);
                if (e.Seconds > 0f) t.Seconds += e.Seconds;
                foreach (var w in e.Weapons) { int n; weapons.TryGetValue(w.Key, out n); weapons[w.Key] = n + w.Value; }
            }
            if (list.Count == 0) return t;
            t.Since = list[list.Count - 1].When;
            var top = Sorted(weapons);
            if (top.Count > 0) { t.Weapon = top[0].Key; t.WeaponKills = top[0].Value; }
            // GroupBy keeps the order of the list, so of two maps played equally often the more recent one is shown.
            var map = list.GroupBy(e => e.Scene.Length > 0 ? e.Scene : e.Map, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).First();
            t.MapScene = map.First().Scene; t.MapName = map.First().Map; t.MapMatches = map.Count(); t.MapWon = map.Count(e => e.Won);
            return t;
        }

        // ---------- words ----------
        public static string Count(int n, string one) => n + " " + (n == 1 ? one : one.EndsWith("ch") ? one + "es" : one + "s");
        public static string Date(DateTime d, DateTime now) => d.ToString(d.Year == now.Year ? "d MMM" : "d MMM yyyy", Inv);
        public static string Since(ServiceTotals t, DateTime now) => t.Matches == 0 ? "" : Count(t.Matches, "match") + " since " + Date(t.Since, now);

        // In the list: the time for today, else the day.
        public static string WhenShort(DateTime d, DateTime now)
            => d.Date == now.Date ? d.ToString("HH:mm", Inv) : d.Date == now.Date.AddDays(-1) ? "Yesterday" : Date(d, now);
        public static string WhenLong(DateTime d, DateTime now)
            => (d.Date == now.Date ? "Today" : d.Date == now.Date.AddDays(-1) ? "Yesterday" : Date(d, now)) + " " + d.ToString("HH:mm", Inv);

        public static string Played(float s)
        {
            int m = (int)Math.Round(Math.Max(0f, s) / 60f);
            return m >= 60 ? m / 60 + " h " + m % 60 + " min" : m + " min";
        }
        // The card's big number.
        public static string PlayedShort(float s) => s < 3570f ? Played(s) : s < 35820f ? (s / 3600f).ToString("0.0", Inv) + " h" : (int)Math.Round(s / 3600f) + " h";

        public static string About(ServiceEntry e, DateTime now)
        {
            var p = new List<string>();
            if (e.Mode.Length > 0) p.Add(e.Mode);
            p.Add(e.Night ? "Night" : "Day");
            if (e.Coop) p.Add("Co-op");
            p.Add(WhenLong(e.When, now));
            return string.Join("  ·  ", p.ToArray());
        }

        // Only what the game reported.
        public static List<KeyValuePair<string, string>> Facts(ServiceEntry e)
        {
            var l = new List<KeyValuePair<string, string>>();
            if (e.Seconds >= 0f) l.Add(Fact("Time", e.Seconds < 60f ? "Under 1 min" : Played(e.Seconds)));
            if (e.Objectives > 0) l.Add(Fact("Objectives", e.Done + " of " + e.Objectives));
            if (e.HasStats)
            {
                l.Add(Fact("Kills", e.Kills.ToString())); l.Add(Fact("Deaths", e.Deaths.ToString()));
                l.Add(Fact("Longest streak", e.Streak.ToString())); l.Add(Fact("Vehicles destroyed", e.Vehicles.ToString()));
            }
            return l;
        }

        public static List<KeyValuePair<string, string>> Facts(ServiceTotals t) => new List<KeyValuePair<string, string>>
        {
            Fact("Kills", t.Kills.ToString()), Fact("Deaths", t.Deaths.ToString()), Fact("Longest streak", t.Streak.ToString()),
            Fact("Vehicles destroyed", t.Vehicles.ToString()), Fact("Time played", Played(t.Seconds)),
        };
        static KeyValuePair<string, string> Fact(string k, string v) => new KeyValuePair<string, string>(k, v);
    }
}
