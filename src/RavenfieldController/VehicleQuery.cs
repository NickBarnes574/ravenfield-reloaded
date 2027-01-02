// UX-V01b-1 (Nick 14 Dec): pure rules for the vehicle roster and the vehicle browser (no Unity types; tested in
// tests/VehicleQueryTests.cs). Native model (EA41, see docs/UX-V01a_AUDIT.md section 2): every army slot is a POOL
// of vehicles, each with a rarity tier; a map spawner rolls one per spawn using its own tier and fallback rule.
// Nothing here invents probabilities, stats or compatibility: only counts, tiers and facts the prefab lists.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    // One vehicle in a slot's pool. Tier: 0 Common, 1 Uncommon, 2 Rare (RarityTier order).
    public class PoolEntry
    {
        public string Key = "", Name = "";
        public int Tier;
        public PoolEntry() { }
        public PoolEntry(string key, string name, int tier) { Key = key; Name = name; Tier = tier; }
    }

    public enum AssignKind { Same, Direct, Confirm }

    // Prefab facts the browser shows (null / empty = the prefab doesn't list it; never shown as 0).
    public class PrefabFacts
    {
        public string OurMaps, GameMaps;      // the menus: one of the game's that ours stand in for
        public string Category = "", MadeFor = "", Source = "";
        public bool Aircraft, Watercraft, Amphibious, Turret;
        public int? Seats, Weapons;
        public float? Health;
        public int? DamagedBy;     // Vehicle.ArmorRating: 0 small arms, 1 heavy arms, 2 anti-tank
    }

    public class CopyRow { public string Slot = "", Before = "", After = ""; public bool Changed, Turret; }

    public static class VehicleQuery
    {
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        public static readonly string[] Tiers = { "Common", "Uncommon", "Rare" };
        public static readonly EquipSort[] Sorts = { EquipSort.Default, EquipSort.Name, EquipSort.Source, EquipSort.Seats, EquipSort.Health };

        // ---------- identity (D4: source-aware, like the game's team files: prefab name + source) ----------
        // "prefab@ws:123456" for Workshop content, "prefab@dir:folder" for local mods, "prefab@official" otherwise.
        public static string Key(string prefab, ulong workshopId, string directory, bool official)
        {
            string p = Clean(prefab);
            if (official) return p + "@official";
            if (workshopId != 0) return p + "@ws:" + workshopId.ToString(inv);
            return p + "@dir:" + Clean(directory);
        }

        static string Clean(string s) => (s ?? "").Replace('|', '/').Trim();

        // Keys that more than one installed vehicle would produce (should be empty; the inventory dump checks).
        public static List<string> Collisions(IEnumerable<string> keys) =>
            keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();

        // ---------- pools ----------
        public static string TierName(int t) => Tiers[Math.Max(0, Math.Min(2, t))];

        // The roster card line, truthful about the native roll.
        public static string PoolLine(IList<PoolEntry> pool)
        {
            int n = pool == null ? 0 : pool.Count;
            if (n == 0) return "None · maps spawn nothing here";
            if (n == 1) return "Only this vehicle";
            return n + " vehicles · " + TierCounts(pool);
        }

        // "2 Common · 1 Rare" (tiers with nobody left out).
        public static string TierCounts(IList<PoolEntry> pool)
        {
            var parts = new List<string>();
            for (int t = 0; t < 3; t++) { int c = pool.Count(e => e.Tier == t); if (c > 0) parts.Add(c + " " + Tiers[t]); }
            return string.Join(" · ", parts.ToArray());
        }

        // The main vehicle the card shows: most common tier first, then pool order.
        public static PoolEntry MainOf(IList<PoolEntry> pool) =>
            pool == null || pool.Count == 0 ? null : pool.Select((e, i) => new { e, i }).OrderBy(x => x.e.Tier).ThenBy(x => x.i).First().e;

        // The game's fallback, in plain words (shown under a mixed or empty pool; no percentages).
        public const string RollNote = "Each map spawner asks for a rarity tier and picks one vehicle from that tier. If the tier is empty, the spawner's own fallback rule decides whether it tries another tier or spawns nothing.";

        // D1: the quick assignment replaces the pool with exactly this vehicle (Common). An empty or single-vehicle
        // pool is replaced at once; a mixed pool asks first; a pool that already is only this vehicle does nothing.
        public static AssignKind Assign(IList<PoolEntry> pool, string key)
        {
            int n = pool == null ? 0 : pool.Count;
            if (n == 1 && pool[0].Key == key && pool[0].Tier == 0) return AssignKind.Same;
            return n <= 1 ? AssignKind.Direct : AssignKind.Confirm;
        }

        // heading, body, confirm label (Cancel is always listed first by the dialog).
        public static string[] ReplaceConfirm(string slot, IList<PoolEntry> pool, string name)
        {
            var names = pool.Select(e => e.Name + " (" + TierName(e.Tier) + ")").ToArray();
            return new[] { "Replace " + pool.Count + " vehicles in " + slot + "?",
                slot + " has " + string.Join(", ", names) + ". Afterwards it has only " + name + " (Common). Use Add to mix to keep the others.",
                "Replace with " + name };
        }

        public static string[] ClearConfirm(string slot, int count, string team) =>
            new[] { "Clear " + slot + "?", "Removes all " + count + (count == 1 ? " vehicle" : " vehicles") + " from " + slot + ". Maps then spawn nothing in this slot for " + team + ".", "Clear slot" };

        public static string[] RemoveLastConfirm(string slot, string name, string team) =>
            new[] { "Remove " + name + "?", name + " is the only vehicle in " + slot + ". Maps then spawn nothing in this slot for " + team + ".", "Remove" };

        // ---------- copy roster (preview, Nick 14 Dec) ----------
        // src/dst: slot name -> pool; turrets: slot names that are turret slots. Rows in slot order.
        public static List<CopyRow> CopyPreview(IList<string> slots, ISet<string> turrets, IDictionary<string, IList<PoolEntry>> src, IDictionary<string, IList<PoolEntry>> dst, bool includeTurrets)
        {
            var rows = new List<CopyRow>();
            foreach (var s in slots)
            {
                bool t = turrets != null && turrets.Contains(s);
                IList<PoolEntry> a = dst.TryGetValue(s, out var x) ? x : new List<PoolEntry>();
                IList<PoolEntry> b = (!t || includeTurrets) && src.TryGetValue(s, out var y) ? y : a;
                rows.Add(new CopyRow { Slot = s, Turret = t, Before = Describe(a), After = Describe(b), Changed = !Same(a, b) });
            }
            return rows;
        }

        // One line for the browser's IN THIS SLOT NOW: up to two names, then "+N more".
        public static string Short(IList<PoolEntry> pool) =>
            pool == null || pool.Count <= 2 ? Describe(pool) : pool[0].Name + ", " + pool[1].Name + " +" + (pool.Count - 2) + " more";

        public static string Describe(IList<PoolEntry> pool) =>
            pool == null || pool.Count == 0 ? "None" : string.Join(", ", pool.Select(e => e.Name + (e.Tier > 0 ? " (" + TierName(e.Tier) + ")" : "")).ToArray());

        static bool Same(IList<PoolEntry> a, IList<PoolEntry> b)
        {
            if (a.Count != b.Count) return false;
            var sa = a.Select(e => e.Key + "#" + e.Tier).OrderBy(k => k, StringComparer.Ordinal);
            var sb = b.Select(e => e.Key + "#" + e.Tier).OrderBy(k => k, StringComparer.Ordinal);
            return sa.SequenceEqual(sb);
        }

        public static string CopySummary(IList<CopyRow> rows, string from, string to, bool includeTurrets)
        {
            int n = rows.Count(r => r.Changed);
            return n == 0 ? to + " already has the same vehicles as " + from + "." :
                "Copies " + from + "'s vehicles" + (includeTurrets ? " and turrets" : "") + " to " + to + ": " + n + (n == 1 ? " slot changes" : " slots change")
                + ". Names, colors, skins and infantry weapons stay as they are.";
        }

        // ---------- browser details ----------
        public static string DamagedBy(int r) => r <= 0 ? "Small arms and up" : r == 1 ? "Heavy arms and up" : "Anti-tank only";

        public static string ClassName(PrefabFacts f) =>
            f.Turret ? "Turret" : f.Aircraft ? "Aircraft" : f.Watercraft ? "Watercraft" : f.Amphibious ? "Amphibious" : "Ground";

        // Label/value rows, units included; unknown facts are left out.
        public static List<KeyValuePair<string, string>> Facts(PrefabFacts f)
        {
            var l = new List<KeyValuePair<string, string>>();
            if (f == null) return l;
            Action<string, string> add = (k, v) => { if (!string.IsNullOrEmpty(v)) l.Add(new KeyValuePair<string, string>(k, v)); };
            add("Our maps", f.OurMaps);
            add("The game's maps", f.GameMaps);
            add("Category", f.Category);
            add("Made for", f.MadeFor);
            add("Type", ClassName(f));
            if (f.Seats.HasValue && f.Seats.Value > 0) add("Seats", f.Seats.Value.ToString(inv));
            if (f.Weapons.HasValue) add("Mounted weapons", f.Weapons.Value.ToString(inv));
            if (f.Health.HasValue && f.Health.Value > 0) add("Health", Math.Round(f.Health.Value).ToString(inv));
            if (f.DamagedBy.HasValue) add("Damaged by", DamagedBy(f.DamagedBy.Value));
            add("Source", f.Source);
            return l;
        }

        // ---- vehicle picture crop (pure; VehicleArt feeds it the probe pixels) ----
        public static bool Differs(int r1, int g1, int b1, int r2, int g2, int b2) => Math.Abs(r1 - r2) + Math.Abs(g1 - g2) + Math.Abs(b1 - b2) >= 24;

        // Which of the 4 corner colors (r,g,b triples) is the background: the one most other corners agree with
        // (a vehicle reaching one corner must not become the background). Ties: the first.
        public static int Background(int[][] corners)
        {
            int best = 0, bestVotes = -1;
            for (int i = 0; i < corners.Length; i++)
            {
                int votes = 0;
                for (int j = 0; j < corners.Length; j++)
                    if (!Differs(corners[i][0], corners[i][1], corners[i][2], corners[j][0], corners[j][1], corners[j][2])) votes++;
                if (votes > bestVotes) { best = i; bestVotes = votes; }
            }
            return best;
        }

        // Crop {x, y, w, h} (0-1 of the probe) around pixels x0..x1, y0..y1 of a size x size probe, 10% margin, with
        // w / h = aspect (in probe units). Never zooms past 4x (tiny vehicles would blur). May reach past 0-1 when the
        // vehicle is tall for a wide picture (the texture clamps, extending the background); otherwise kept inside.
        public static float[] Crop(int x0, int y0, int x1, int y1, int size, float aspect)
        {
            if (aspect <= 0f) aspect = 1f;
            float w = (x1 - x0 + 1) * 1.2f, h = (y1 - y0 + 1) * 1.2f;
            if (w / h < aspect) w = h * aspect; else h = w / aspect;
            float minH = size * 0.25f / Math.Max(1f, aspect);
            if (h < minH) { h = minH; w = h * aspect; }
            float maxS = Math.Max(w, h) / (size * 1.6f);
            if (maxS > 1f) { w /= maxS; h /= maxS; }
            float cx = (x0 + x1 + 1) * 0.5f, cy = (y0 + y1 + 1) * 0.5f;
            float sx = cx - w * 0.5f, sy = cy - h * 0.5f;
            if (w <= size) sx = Math.Max(0f, Math.Min(sx, size - w));
            if (h <= size) sy = Math.Max(0f, Math.Min(sy, size - h));
            return new[] { sx / size, sy / size, w / size, h / size };
        }

        // Favorites as a stored set ("key|key|...").
        public static HashSet<string> ParseSet(string stored) => new HashSet<string>((stored ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
        public static string Toggle(string stored, string key, bool on)
        {
            var s = ParseSet(stored);
            if (on) s.Add(key); else s.Remove(key);
            return string.Join("|", s.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        }
    }
}
