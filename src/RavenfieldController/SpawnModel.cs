// The deploy screen's text and layout math, Unity-free so tests/run.sh can check it.
// Deploy.cs reads the game into SpawnFacts / PauseFacts and draws what this returns.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal class SpawnFacts
    {
        public string Name;
        public int Owner = -1;            // team index, -1 = neutral
        public int PlayerTeam;
        public string OwnerName;          // army name of the owner, null = default
        public bool Contested, FrontLine;
        public List<string> Vehicles = new List<string>();   // VehicleSpawnType names of vehicles waiting there
    }

    internal static class SpawnModel
    {
        // ---------- letters ----------

        // Letters left to right across the map (ties: top first). Returns one letter per input point.
        public static string[] Letters(IList<float> x, IList<float> y)
        {
            var order = Enumerable.Range(0, x.Count).OrderBy(i => x[i]).ThenByDescending(i => y[i]).ToList();
            var r = new string[x.Count];
            for (int n = 0; n < order.Count; n++) r[order[n]] = n < 26 ? ((char)('A' + n)).ToString() : (n + 1).ToString();
            return r;
        }

        // ---------- status ----------

        public static string OwnerName(SpawnFacts f)
        {
            if (f.Owner < 0) return "Neutral";
            if (!string.IsNullOrEmpty(f.OwnerName)) return f.OwnerName;
            return f.Owner == 0 ? "Eagle" : f.Owner == 1 ? "Raven" : "Team " + (f.Owner + 1);
        }

        // Status chips in display order: who holds it, then contested or front line.
        public static List<string> Chips(SpawnFacts f)
        {
            var c = new List<string> { f.Owner == f.PlayerTeam ? OwnerName(f) + " (yours)" : OwnerName(f) };
            if (f.Contested) c.Add("CONTESTED");
            else if (f.Owner == f.PlayerTeam && f.FrontLine) c.Add("Front line");
            return c;
        }

        // One line for the spawn list row.
        public static string Info(SpawnFacts f)
        {
            var parts = Chips(f);
            int n = f.Vehicles.Count;
            if (n > 0) parts.Add(n == 1 ? "1 vehicle" : n + " vehicles");
            return string.Join("  ·  ", parts.ToArray());
        }

        public static bool CanDeploy(SpawnFacts f) => f.Owner == f.PlayerTeam;

        static readonly Dictionary<string, string> kinds = new Dictionary<string, string>
        {
            { "Jeep", "Jeep" }, { "JeepMachineGun", "Armed jeep" }, { "Quad", "Quad bike" }, { "Tank", "Tank" },
            { "AttackHelicopter", "Attack helicopter" }, { "AttackPlane", "Attack plane" }, { "Rhib", "RHIB" },
            { "AttackBoat", "Attack boat" }, { "BomberPlane", "Bomber" }, { "TransportHelicopter", "Transport helicopter" }, { "Apc", "APC" },
        };
        // "Frag ×3": a grenade slot shows how many you carry.
        // Map point names come in capitals ("RED BASE"); the spec shows them in title case ("Red Base").
        // Names with any lower case are left as the map maker wrote them.
        public static string TitleCase(string name)
        {
            if (string.IsNullOrEmpty(name) || name.ToUpperInvariant() != name) return name ?? "";
            var c = name.ToLowerInvariant().ToCharArray();
            bool start = true;
            for (int i = 0; i < c.Length; i++)
            {
                if (char.IsLetter(c[i])) { if (start) c[i] = char.ToUpperInvariant(c[i]); start = false; }
                else start = c[i] == ' ' || c[i] == '-' || c[i] == '/' || c[i] == '(';
            }
            return new string(c);
        }

        public static string WithCount(string name, int count) => count > 1 ? name + " ×" + count : name;

        public static string Kind(string spawnType) => spawnType != null && kinds.TryGetValue(spawnType, out var k) ? k : (spawnType ?? "Vehicle");

        // "2 Tanks", "1 Jeep": grouped by type, most first, then in the order they were listed.
        public static List<string> VehicleGroups(IList<string> spawnTypes)
        {
            if (spawnTypes == null) return new List<string>();
            return spawnTypes.Select((t, i) => new { k = Kind(t), i }).GroupBy(g => g.k)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Min(e => e.i))
                .Select(g => g.Count() + " " + (g.Count() == 1 ? g.Key : Plural(g.Key))).ToList();
        }

        public static string Vehicles(IList<string> spawnTypes)
        {
            var g = VehicleGroups(spawnTypes);
            return g.Count == 0 ? "No vehicles waiting" : string.Join("  ·  ", g.ToArray());
        }

        // Small chips on the right of a list row (text, highlighted). Kept short: the selected panel has the rest.
        public static List<KeyValuePair<string, bool>> RowChips(SpawnFacts f)
        {
            var c = new List<KeyValuePair<string, bool>>();
            if (f.Contested) c.Add(new KeyValuePair<string, bool>("Contested", true));
            if (f.Owner != f.PlayerTeam) { if (!f.Contested) c.Add(new KeyValuePair<string, bool>(OwnerName(f), false)); return c; }
            if (!f.Contested) c.Add(new KeyValuePair<string, bool>(f.FrontLine ? "Front line" : "Safe", false));
            int n = f.Vehicles.Count;
            if (n > 0) c.Add(new KeyValuePair<string, bool>(n == 1 ? "1 vehicle" : n + " vehicles", false));
            return c;
        }

        // Status line in the selected panel: "Eagle owned · front line", "Neutral · can't deploy here".
        public static string Status(SpawnFacts f)
        {
            var p = new List<string> { f.Owner < 0 ? "Neutral" : OwnerName(f) + " owned" };
            if (f.Contested) p.Add("contested");
            else if (f.Owner == f.PlayerTeam && f.FrontLine) p.Add("front line");
            if (!CanDeploy(f)) p.Add("can't deploy here");
            return string.Join("  ·  ", p.ToArray());
        }

        static string Plural(string s) => s.EndsWith("s") ? s : s + "s";

        // ---------- header ----------

        // "Battle  ·  Island  ·  Night  ·  Weekend, map 2 of 5, next: Desert"
        public static string Subtitle(PauseFacts f)
        {
            var p = new List<string>();
            if (!string.IsNullOrEmpty(f.Mode)) p.Add(f.Mode);
            if (!string.IsNullOrEmpty(f.Map)) p.Add(f.Map);
            if (f.Night) p.Add("Night"); else if (f.Time != null) p.Add(f.Time);
            if (f.ListName != null)
                p.Add(f.ListName + ", map " + (f.ListIndex + 1) + " of " + f.ListCount + ", " + (f.NextMap == null ? "last map" : "next: " + f.NextMap));
            return string.Join("  ·  ", p.ToArray());
        }

        // GET READY: the mission in one line, then what the squad should know (a note that is empty is left out).
        public static string ReadyLine(PauseFacts f, params string[] notes)
        {
            var p = new List<string>();
            if (!string.IsNullOrEmpty(f.Map)) p.Add(f.Map);
            p.Add(f.Night ? "Night" : f.Time ?? "Day");
            foreach (var n in notes) if (!string.IsNullOrEmpty(n)) p.Add(n);
            return string.Join("  ·  ", p.ToArray());
        }

        // Score strip, right of the title: per team score and flags, then time.
        public static List<string> Score(PauseFacts f)
        {
            var lines = new List<string>();
            for (int t = 0; t < 2; t++)
            {
                var p = new List<string>();
                if (f.Score != null && f.Score.Length == 2 && !string.IsNullOrEmpty(f.Score[t])) p.Add(f.Score[t]);
                if (f.Flags != null && f.Flags.Length == 2 && f.Flags[0] + f.Flags[1] + f.Neutral > 0) p.Add(f.Flags[t] == 1 ? "1 flag" : f.Flags[t] + " flags");
                if (p.Count > 0) lines.Add(f.Teams[t].ToUpperInvariant() + "   " + string.Join("  ·  ", p.ToArray()));
            }
            var time = PauseModel.Time(f.Seconds);
            if (time != null) lines.Add(time);
            return lines;
        }

        // ---------- deploy bar ----------

        // The button label: RESPAWN while alive (it kills you first), else DEPLOY AT <letter>.
        public static string Label(string letter, bool alive)
        {
            if (alive) return "RESPAWN";
            return string.IsNullOrEmpty(letter) ? "DEPLOY" : "DEPLOY AT " + letter;
        }

        // Score pill sides: "EAGLE 312" ... "288 RAVEN"; the number is left out when the mode has none.
        public static string PillLeft(PauseFacts f) => f.Teams[0].ToUpperInvariant() + (f.Short != null && !string.IsNullOrEmpty(f.Short[0]) ? "  " + f.Short[0] : "");
        public static string PillRight(PauseFacts f) => (f.Short != null && !string.IsNullOrEmpty(f.Short[1]) ? f.Short[1] + "  " : "") + f.Teams[1].ToUpperInvariant();

        // ---------- layout ----------

        // Column edges as fractions of the screen width: 25% loadout, 48% map, 27% deployment points of the
        // content width (the screen less a side margin, in reference pixels on a 1080-high canvas).
        public const float Margin = Tokens.Metrics.PageInset, LeftShare = 0.25f, MapShare = 0.48f;
        // UX-04 B2: the spawn list's share of the screen width (the map takes the rest): about 23% at 16:9, 27% at
        // 16:10, never under 20% (21:9) or over 30% (4:3).
        public static float ListShare(float aspect)
        {
            float v = 0.27f - (aspect - 1.6f) * 0.25f;
            return v < 0.2f ? 0.2f : v > 0.3f ? 0.3f : v;
        }

        // Share of the panels' width for the PRESETS column at the left (0.82.3): a little narrower than the spawn
        // list, narrower still on wide screens so the map keeps its height-limited square.
        public static float PresetShare(float aspect)
        {
            float v = 0.2f - (aspect - 1.6f) * 0.15f;
            return v < 0.15f ? 0.15f : v > 0.21f ? 0.21f : v;
        }

        // Header score bars (0.82.5): fill per team. Tickets count down, so a bar is the share of the most that team
        // has had this match (best[] keeps it); scores that count up are shown against the leader. -1 = no bar.
        public static float ScoreBar(int[] cur, int[] best, int team, bool countsDown)
        {
            if (cur == null || cur.Length < 2 || team < 0 || team > 1) return -1f;
            if (best != null && best.Length >= 2) for (int t = 0; t < 2; t++) if (cur[t] > best[t]) best[t] = cur[t];
            float den = countsDown ? (best != null ? best[team] : cur[team]) : Math.Max(cur[0], cur[1]);
            if (den <= 0f) return countsDown ? 0f : 0f;
            float v = cur[team] / den;
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }

        public static void Columns(float aspect, out float left, out float right)
        {
            float w = 1080f * (aspect > 0.1f ? aspect : 16f / 9f);
            float m = Margin / w, content = 1f - 2f * m;
            left = m + LeftShare * content;
            right = m + (LeftShare + MapShare) * content;
        }

        public enum Slot { Normal, Large, Half }
        public struct SlotRect { public float X0, X1, Top, Height; }   // X as fractions of the column, Top/Height in pixels

        // Loadout column, top to bottom: normal rows, a taller large-gear row (it takes gear 4 and 5), and
        // half-width cells (grenade, binoculars) paired side by side.
        public const float RowH = Tokens.Metrics.LoadoutCardHeight, LargeH = 120f, HalfH = 72f, Gap = Tokens.Metrics.CardGap;
        public static List<SlotRect> SlotLayout(IList<Slot> slots)
        {
            var r = new List<SlotRect>();
            float top = 0f;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == Slot.Half)
                {
                    bool pair = i + 1 < slots.Count && slots[i + 1] == Slot.Half;
                    r.Add(new SlotRect { X0 = 0f, X1 = pair ? 0.5f : 1f, Top = top, Height = HalfH });
                    if (pair) { r.Add(new SlotRect { X0 = 0.5f, X1 = 1f, Top = top, Height = HalfH }); i++; }
                    top += HalfH + Gap;
                    continue;
                }
                float h = slots[i] == Slot.Large ? LargeH : RowH;
                r.Add(new SlotRect { X0 = 0f, X1 = 1f, Top = top, Height = h });
                top += h + Gap;
            }
            return r;
        }

        // ---------- zoom ----------

        // Wraps chips onto lines: the line index for each chip, given their widths, the width available and the
        // gap between chips. A chip wider than a whole line gets a line of its own.
        public static int[] ChipLines(IList<float> widths, float avail, float gap)
        {
            var line = new int[widths.Count];
            int l = 0; float x = 0f;
            for (int i = 0; i < widths.Count; i++)
            {
                float need = x > 0f ? x + gap + widths[i] : widths[i];
                if (x > 0f && avail > 0f && need > avail) { l++; x = widths[i]; }
                else x = need;
                line[i] = l;
            }
            return line;
        }

        public static readonly float[] ZoomLevels = { 1f, 1.5f, 2f, 3f };

        public static float ZoomStep(float z, int dir)
        {
            int i = 0;
            for (int n = 0; n < ZoomLevels.Length; n++) if (Math.Abs(ZoomLevels[n] - z) < Math.Abs(ZoomLevels[i] - z)) i = n;
            i = Math.Max(0, Math.Min(ZoomLevels.Length - 1, i + Math.Sign(dir)));
            return ZoomLevels[i];
        }

        // The point the view centres on, clamped so the map edge never comes into view.
        public static float Centre(float p, float z)
        {
            if (z <= 1f) return 0.5f;
            float h = 0.5f / z;
            return Math.Max(h, Math.Min(1f - h, p));
        }

        // Shift (as a fraction of the map size) that puts point p in the middle of the view when the map
        // is scaled by z around its pivot q (all along one axis, 0..1).
        public static float Shift(float p, float z, float q)
        {
            float c = Centre(p, z);
            return 0.5f - q - (c - q) * z;
        }
    }
}
