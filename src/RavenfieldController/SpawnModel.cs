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
        public static string Kind(string spawnType) => spawnType != null && kinds.TryGetValue(spawnType, out var k) ? k : (spawnType ?? "Vehicle");

        // "2 Tanks  ·  1 Jeep": grouped by type, most first, then in the order they were listed.
        public static string Vehicles(IList<string> spawnTypes)
        {
            if (spawnTypes == null || spawnTypes.Count == 0) return "No vehicles waiting";
            var groups = spawnTypes.Select((t, i) => new { k = Kind(t), i }).GroupBy(g => g.k)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Min(e => e.i))
                .Select(g => g.Count() + " " + (g.Count() == 1 ? g.Key : Plural(g.Key)));
            return string.Join("  ·  ", groups.ToArray());
        }

        static string Plural(string s) => s.EndsWith("s") ? s : s + "s";

        // ---------- header ----------

        // "Battle  ·  Island  ·  Night  ·  Weekend, map 2 of 5, next: Desert"
        public static string Subtitle(PauseFacts f)
        {
            var p = new List<string>();
            if (!string.IsNullOrEmpty(f.Mode)) p.Add(f.Mode);
            if (!string.IsNullOrEmpty(f.Map)) p.Add(f.Map);
            if (f.Night) p.Add("Night");
            if (f.ListName != null)
                p.Add(f.ListName + ", map " + (f.ListIndex + 1) + " of " + f.ListCount + ", " + (f.NextMap == null ? "last map" : "next: " + f.NextMap));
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

        // The game's own label stays the action word (DEPLOY when dead, RESPAWN while alive); this is the target on the right.
        public static string Target(string letter, string name, bool alive)
        {
            if (alive || string.IsNullOrEmpty(letter)) return "";
            return "AT  " + letter + "  ·  " + (name ?? "").ToUpperInvariant();
        }

        // ---------- layout ----------

        // Left (loadout) and right (spawn list) column edges as fractions of the screen width.
        // Wide screens give the extra width to the map; narrow ones keep the side columns readable.
        public static void Columns(float aspect, out float left, out float right)
        {
            if (aspect >= 2.1f) { left = 0.21f; right = 0.78f; }        // 21:9 and wider
            else if (aspect >= 1.7f) { left = 0.27f; right = 0.71f; }  // 16:9
            else { left = 0.30f; right = 0.68f; }                      // 16:10, 4:3
        }

        // Slot rows top to bottom as (top, bottom) fractions of the column, measured from the top.
        // A large gear slot spans two rows (it takes gear 4 and 5).
        public static List<KeyValuePair<float, float>> SlotRows(IList<bool> large)
        {
            float total = 0f;
            foreach (var l in large) total += l ? 2f : 1f;
            var r = new List<KeyValuePair<float, float>>();
            float at = 0f;
            foreach (var l in large)
            {
                float h = (l ? 2f : 1f) / total;
                r.Add(new KeyValuePair<float, float>(at, at + h));
                at += h;
            }
            return r;
        }

        // ---------- zoom ----------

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
