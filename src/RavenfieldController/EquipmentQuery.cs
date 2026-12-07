// Equipment browser model (pure C#, no Unity): what the browser lists, in what order, and how a weapon's
// stats read. The browser screen (EquipmentBrowser) and the game glue (WeaponPicker) turn game weapons into
// EquipItems and draw the result. Tested by tests/EquipmentTests.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    public class EquipItem
    {
        public string Name = "", Pack = "Vanilla";
        public List<string> Tags = new List<string>();   // the game's weapon tags (category tabs)
        public bool Nothing;                              // the "leave the slot empty" card
        public bool Favorite, Equipped;
        public bool Restricted; public string RestrictReason = "";   // not allowed by the team's rules
        public int RecentRank = -1;                       // 0 = picked most recently, -1 = not recent
        public int Order;                                 // the game's own order (default sort)
        // Stats; null = the weapon doesn't list it (modded weapons often don't). Never shown as 0.
        public float? Damage, FireRate, Reload, Zoom;     // damage per projectile, rounds per minute, seconds, ×
        public int? Magazine, Spare;
        public int Pellets = 1;
        public bool? Auto;
        public object Ref;                                // the game entry
        public string Note;                               // overrides the card's state line (team mode: rarity)
        public float? ShotDamage => Damage.HasValue ? Damage * Math.Max(1, Pellets) : null;
    }

    public enum EquipSort { Default, Name, Damage, FireRate, Magazine, Reload }

    public static class EquipmentQuery
    {
        public const string AllTab = "ALL", FavTab = "★ FAVORITES", RecentTab = "RECENT", AllPacks = "ALL PACKS";
        public const int RecentMax = 10;

        // Tabs: Favorites and Recent when they have something, then All, then each tag in the game's order.
        public static List<string> Tabs(IList<EquipItem> items, IList<string> tagOrder)
        {
            var tabs = new List<string>();
            var allowed = items.Where(i => !i.Restricted && !i.Nothing).ToList();
            if (allowed.Any(i => i.Favorite)) tabs.Add(FavTab);
            if (allowed.Any(i => i.RecentRank >= 0)) tabs.Add(RecentTab);
            tabs.Add(AllTab);
            foreach (var t in tagOrder)
                if (!tabs.Contains(t) && items.Any(i => !i.Nothing && i.Tags.Contains(t))) tabs.Add(t);
            return tabs;
        }

        public static List<string> Packs(IList<EquipItem> items)
        {
            var p = new List<string> { AllPacks };
            foreach (var i in items) if (!i.Nothing && !p.Contains(i.Pack)) p.Add(i.Pack);
            return p;
        }

        // Every word of the search must appear in the name, the pack or a tag (any case).
        public static bool Matches(EquipItem i, string search)
        {
            if (string.IsNullOrEmpty(search) || string.IsNullOrEmpty(search.Trim())) return true;
            if (i.Nothing) return false;
            string hay = (i.Name + " " + i.Pack + " " + string.Join(" ", i.Tags.ToArray())).ToLowerInvariant();
            foreach (var w in search.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (!hay.Contains(w)) return false;
            return true;
        }

        // What the grid shows: NOTHING first (unless searching or on Favorites/Recent), then the allowed items
        // in the chosen order, then (only with showRestricted) the restricted ones, dimmed, last.
        public static List<EquipItem> Filter(IList<EquipItem> items, string tab, string pack, string search, EquipSort sort, bool showRestricted)
        {
            Func<EquipItem, bool> inTab = i =>
                tab == FavTab ? i.Favorite :
                tab == RecentTab ? i.RecentRank >= 0 :
                tab == AllTab || string.IsNullOrEmpty(tab) || i.Tags.Contains(tab);
            var hits = items.Where(i => !i.Nothing && inTab(i) && (pack == AllPacks || string.IsNullOrEmpty(pack) || i.Pack == pack) && Matches(i, search)).ToList();
            var ok = Sort(hits.Where(i => !i.Restricted).ToList(), tab == RecentTab && sort == EquipSort.Default ? null : (EquipSort?)sort);
            var list = new List<EquipItem>();
            bool plain = string.IsNullOrEmpty(search) || search.Trim().Length == 0;
            if (plain && tab != FavTab && tab != RecentTab) list.AddRange(items.Where(i => i.Nothing));
            list.AddRange(ok);
            if (showRestricted) list.AddRange(Sort(hits.Where(i => i.Restricted).ToList(), sort));
            return list;
        }

        public static int RestrictedCount(IList<EquipItem> items) => items.Count(i => i.Restricted);

        // Stable sorts. Missing stats always go last. A null sort = most recent first (the Recent tab).
        static List<EquipItem> Sort(List<EquipItem> l, EquipSort? sort)
        {
            IOrderedEnumerable<EquipItem> o;
            switch (sort)
            {
                case null: o = l.OrderBy(i => i.RecentRank); break;
                case EquipSort.Name: o = l.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase); break;
                case EquipSort.Damage: o = l.OrderBy(i => i.ShotDamage.HasValue ? 0 : 1).ThenByDescending(i => i.ShotDamage ?? 0f); break;
                case EquipSort.FireRate: o = l.OrderBy(i => i.FireRate.HasValue ? 0 : 1).ThenByDescending(i => i.FireRate ?? 0f); break;
                case EquipSort.Magazine: o = l.OrderBy(i => i.Magazine.HasValue ? 0 : 1).ThenByDescending(i => i.Magazine ?? 0); break;
                case EquipSort.Reload: o = l.OrderBy(i => i.Reload.HasValue ? 0 : 1).ThenBy(i => i.Reload ?? 0f); break;
                default: o = l.OrderBy(i => i.Order); break;
            }
            return o.ThenBy(i => i.Order).ToList();
        }

        public static EquipSort NextSort(EquipSort s) => (EquipSort)(((int)s + 1) % 6);

        public static string SortName(EquipSort s)
        {
            switch (s)
            {
                case EquipSort.Name: return "Name";
                case EquipSort.Damage: return "Damage";
                case EquipSort.FireRate: return "Fire rate";
                case EquipSort.Magazine: return "Magazine";
                case EquipSort.Reload: return "Reload";
                default: return "Default";
            }
        }

        // ---------- stats ----------
        public const string NotListed = "not listed";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        public static string DamageText(EquipItem i) => i.Damage.HasValue ? Math.Round(i.Damage.Value).ToString(inv) + (i.Pellets > 1 ? " × " + i.Pellets : "") : NotListed;
        public static string FireRateText(EquipItem i) => i.FireRate.HasValue ? Math.Round(i.FireRate.Value).ToString(inv) + " rpm" + (i.Auto.HasValue ? (i.Auto.Value ? " · auto" : " · semi") : "") : NotListed;
        public static string MagazineText(EquipItem i) => i.Magazine.HasValue ? i.Magazine.Value.ToString(inv) + (i.Spare.HasValue && i.Spare.Value > 0 ? " / " + i.Spare.Value + " spare" : "") : NotListed;
        public static string ReloadText(EquipItem i) => i.Reload.HasValue ? i.Reload.Value.ToString("0.0", inv) + " s" : NotListed;
        public static string ZoomText(EquipItem i) => i.Zoom.HasValue ? i.Zoom.Value.ToString("0.0", inv) + "×" : "none";

        // Bar length 0..1 against the largest value in the list (reload: shorter is better, so it's inverted).
        public static float Bar(float? v, float max, bool lowerIsBetter = false)
        {
            if (!v.HasValue || max <= 0f) return 0f;
            float f = Math.Max(0f, Math.Min(1f, v.Value / max));
            return lowerIsBetter ? 1f - 0.9f * f : f;   // the slowest reload still shows a sliver
        }

        // "Compared with 308 Jaeger: +2.3× fire rate, −45% damage" (only the stats both list; "" when equal or n/a).
        public static string Compare(EquipItem a, EquipItem equipped)
        {
            if (a == null || equipped == null || a == equipped || a.Nothing || equipped.Nothing) return "";
            var parts = new List<string>();
            Delta(parts, "damage", a.ShotDamage, equipped.ShotDamage, false);
            Delta(parts, "fire rate", a.FireRate, equipped.FireRate, false);
            Delta(parts, "magazine", a.Magazine, equipped.Magazine, false);
            Delta(parts, "reload", a.Reload, equipped.Reload, true);
            return parts.Count == 0 ? "" : "Compared with " + equipped.Name + ": " + string.Join(", ", parts.ToArray());
        }

        static void Delta(List<string> parts, string what, float? a, float? b, bool lowerIsBetter)
        {
            if (!a.HasValue || !b.HasValue || b.Value <= 0f) return;
            float r = a.Value / b.Value;
            if (Math.Abs(r - 1f) < 0.05f) return;
            string s = r >= 1.95f ? "+" + r.ToString("0.#", inv) + "× " : (r > 1f ? "+" : "−") + Math.Round(Math.Abs(r - 1f) * 100f).ToString(inv) + "% ";
            parts.Add(s + what + (lowerIsBetter ? (r < 1f ? " (faster)" : " (slower)") : ""));
        }

        // ---------- recent picks ----------
        // Stored as "name|name|..." most recent first; picking moves the name to the front.
        public static List<string> ParseRecent(string stored) => (stored ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();

        public static string AddRecent(string stored, string picked)
        {
            var l = ParseRecent(stored);
            if (string.IsNullOrEmpty(picked)) return string.Join("|", l.ToArray());
            l.Remove(picked); l.Insert(0, picked);
            if (l.Count > RecentMax) l.RemoveRange(RecentMax, l.Count - RecentMax);
            return string.Join("|", l.ToArray());
        }

        // Subtitle count: "42 weapons · 3 hidden by team rules".
        public static string CountLine(int shown, int restricted, bool showRestricted)
        {
            string s = shown + (shown == 1 ? " weapon" : " weapons");
            if (restricted > 0) s += showRestricted ? " · " + restricted + " not allowed (shown dimmed)" : " · " + restricted + " hidden by team rules";
            return s;
        }
    }
}
