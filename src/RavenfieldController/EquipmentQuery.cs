// Equipment browser model (pure C#, no Unity): what the browser lists, in what order, and how a weapon's
// stats read. The screens (LoadoutScreen, EquipmentList) and the game glue (WeaponPicker) turn game weapons into
// EquipItems and draw the result. Tested by tests/EquipmentTests.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    public class EquipItem
    {
        public string Name = "", Pack = "Vanilla", Shown = "";      // Shown: what the lists call it, if not Name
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
        public int Burst;                                // rounds a pull, 0 = as long as you hold the trigger
        public bool? Auto;
        public string Sound;                              // "Silenced", "Loud, takes a silencer", "Loud"; null = no gun
        public object Ref;                                // the game entry
        public string Note;                               // overrides the card's state line (team mode: rarity)
        public float? ShotDamage => Damage.HasValue ? Damage * Math.Max(1, Pellets) : null;
        // UX-V01b-1: browser items that are not weapons (vehicles). CustomFacts replaces the weapon stat rows;
        // Seats / Health feed their sorts. Key = stable identity for favorites / recent (weapons keep names).
        public List<KeyValuePair<string, string>> CustomFacts;
        public int? Seats; public float? Health;
        public string Key;
        public object Look;                               // whose picture it shows, if not Ref's
    }

    // Weapons cycle Default..Reload (NextSort); vehicles cycle their own list (NextSort(s, cycle)).
    public enum EquipSort { Default, Name, Damage, FireRate, Magazine, Reload, Source, Seats, Health }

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
            string hay = (i.Name + " " + i.Shown + " " + i.Pack + " " + string.Join(" ", i.Tags.ToArray())).ToLowerInvariant();
            foreach (var w in search.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (!hay.Contains(w)) return false;
            return true;
        }

        // ---------- UX-04c list browser: collection and game tag are separate dimensions ----------
        // Collection (All / Favorites / Recent) and native game tag (All tags / one tag) filter independently;
        // source pack, search and sort stay separate controls. Tags are the game's own; none are invented.
        public const string AllTags = "ALL TAGS";
        public static readonly string[] Collections = { AllTab, FavTab, RecentTab };

        public static string CollectionName(string c) => c == FavTab ? "Favorites" : c == RecentTab ? "Recent" : "All";

        // Allowed items in a collection (what its rail row counts).
        public static int CollectionCount(IList<EquipItem> items, string c) =>
            items.Count(i => !i.Nothing && !i.Restricted && (c == FavTab ? i.Favorite : c == RecentTab ? i.RecentRank >= 0 : true));

        // The tag rail: All tags, then each tag in the game's order that at least one item carries.
        public static List<string> TagList(IList<EquipItem> items, IList<string> tagOrder)
        {
            var l = new List<string> { AllTags };
            foreach (var t in tagOrder)
                if (!l.Contains(t) && items.Any(i => !i.Nothing && i.Tags.Contains(t))) l.Add(t);
            return l;
        }

        // What the list shows: NOTHING first (only in All / All tags without a search or source filter),
        // then allowed items in the chosen order, then (showRestricted) the restricted ones last.
        public static List<EquipItem> List(IList<EquipItem> items, string collection, string tag, string pack, string search, EquipSort sort, bool showRestricted)
        {
            bool anyTag = string.IsNullOrEmpty(tag) || tag == AllTags || tag == AllTab;
            Func<EquipItem, bool> inColl = i =>
                collection == FavTab ? i.Favorite :
                collection == RecentTab ? i.RecentRank >= 0 : true;
            bool anyPack = pack == AllPacks || string.IsNullOrEmpty(pack);
            var hits = items.Where(i => !i.Nothing && inColl(i) && (anyTag || i.Tags.Contains(tag)) && (anyPack || i.Pack == pack) && Matches(i, search)).ToList();
            var ok = Sort(hits.Where(i => !i.Restricted).ToList(), collection == RecentTab && sort == EquipSort.Default ? null : (EquipSort?)sort);
            var list = new List<EquipItem>();
            bool plain = string.IsNullOrEmpty(search) || search.Trim().Length == 0;
            if (plain && anyPack && collection != FavTab && collection != RecentTab) list.AddRange(items.Where(i => i.Nothing));
            list.AddRange(ok);
            if (showRestricted) list.AddRange(Sort(hits.Where(i => i.Restricted).ToList(), sort));
            return list;
        }

        // The equipped item exists but the filters hide it (the list then offers Clear filters, spec: no
        // inaccessible filtered equipped item).
        public static bool EquippedHidden(IList<EquipItem> items, IList<EquipItem> shown)
        {
            var eq = items.FirstOrDefault(i => i.Equipped);
            return eq != null && !shown.Contains(eq);
        }

        public static bool Filtered(string collection, string tag, string pack, string search) =>
            (collection != null && collection != AllTab) || (tag != null && tag != AllTags) || (pack != null && pack != AllPacks) || !string.IsNullOrEmpty((search ?? "").Trim());

        // The list's empty state: title + reason, from the filter that emptied it (most specific first).
        public static string[] EmptyText(string collection, string tag, string pack, string search, int restrictedHidden) =>
            EmptyText(collection, tag, pack, search, restrictedHidden, "Equipment you equip shows up here.");

        public static string[] EmptyText(string collection, string tag, string pack, string search, int restrictedHidden, string recentHint)
        {
            string s = (search ?? "").Trim();
            if (s.Length > 0) return new[] { "Nothing matches \"" + s + "\"", "Change the search, or clear the filters." };
            if (collection == FavTab && (tag == null || tag == AllTags) && (pack == null || pack == AllPacks))
                return new[] { "No favorites yet", "Mark the focused item as a favorite with R3 or a right-click." };
            if (collection == RecentTab && (tag == null || tag == AllTags) && (pack == null || pack == AllPacks))
                return new[] { "Nothing picked recently", recentHint };
            if (pack != null && pack != AllPacks) return new[] { "Nothing from " + pack + " here", "Choose another source, or clear the filters." };
            if (restrictedHidden > 0) return new[] { "Nothing allowed here", restrictedHidden + " not allowed by the team's rules. View shows them." };
            return new[] { "Nothing here", "Clear the filters to see everything." };
        }

        // Details: the stats the weapon actually lists, label + value with units. Unknown fields are left out.
        public static List<KeyValuePair<string, string>> Facts(EquipItem i)
        {
            var l = new List<KeyValuePair<string, string>>();
            if (i == null || i.Nothing) return l;
            if (i.CustomFacts != null) { l.AddRange(i.CustomFacts); return l; }
            Action<string, string> add = (k, v) => l.Add(new KeyValuePair<string, string>(k, v));
            if (i.Damage.HasValue) add("Damage", Math.Round(i.Damage.Value).ToString(inv) + (i.Pellets > 1 ? " × " + i.Pellets + " pellets" : " per hit"));
            if (i.FireRate.HasValue) add("Fire rate", Math.Round(i.FireRate.Value).ToString(inv) + " rpm");
            if (i.Auto.HasValue && i.FireRate.HasValue) add("Fire mode", i.Burst > 0 ? i.Burst + " round burst" : i.Auto.Value ? "Automatic" : "Semi-automatic");
            if (!string.IsNullOrEmpty(i.Sound)) add("Sound", i.Sound);
            if (i.Magazine.HasValue) add("Magazine", i.Magazine.Value.ToString(inv) + (i.Magazine.Value == 1 ? " round" : " rounds"));
            if (i.Spare.HasValue && i.Spare.Value > 0) add("Spare ammo", i.Spare.Value.ToString(inv) + (i.Spare.Value == 1 ? " round" : " rounds"));
            if (i.Reload.HasValue) add("Reload", i.Reload.Value.ToString("0.0", inv) + " s");
            if (i.Zoom.HasValue) add("Zoom", i.Zoom.Value.ToString("0.0", inv) + "×");
            return l;
        }

        // List header count: "7 items" (+ "· 2 not allowed" while those are shown).
        public static string ItemsLine(IList<EquipItem> shown)
        {
            int n = shown.Count(i => !i.Nothing && !i.Restricted), r = shown.Count(i => i.Restricted);
            return n + (n == 1 ? " item" : " items") + (r > 0 ? " · " + r + " not allowed" : "");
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
                case EquipSort.Name: o = l.OrderBy(i => i.Shown.Length > 0 ? i.Shown : i.Name, StringComparer.OrdinalIgnoreCase); break;
                case EquipSort.Damage: o = l.OrderBy(i => i.ShotDamage.HasValue ? 0 : 1).ThenByDescending(i => i.ShotDamage ?? 0f); break;
                case EquipSort.FireRate: o = l.OrderBy(i => i.FireRate.HasValue ? 0 : 1).ThenByDescending(i => i.FireRate ?? 0f); break;
                case EquipSort.Magazine: o = l.OrderBy(i => i.Magazine.HasValue ? 0 : 1).ThenByDescending(i => i.Magazine ?? 0); break;
                case EquipSort.Reload: o = l.OrderBy(i => i.Reload.HasValue ? 0 : 1).ThenBy(i => i.Reload ?? 0f); break;
                case EquipSort.Source: o = l.OrderBy(i => i.Pack, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Shown.Length > 0 ? i.Shown : i.Name, StringComparer.OrdinalIgnoreCase); break;
                case EquipSort.Seats: o = l.OrderBy(i => i.Seats.HasValue ? 0 : 1).ThenByDescending(i => i.Seats ?? 0); break;
                case EquipSort.Health: o = l.OrderBy(i => i.Health.HasValue ? 0 : 1).ThenByDescending(i => i.Health ?? 0f); break;
                default: o = l.OrderBy(i => i.Order); break;
            }
            return o.ThenBy(i => i.Order).ToList();
        }

        public static EquipSort NextSort(EquipSort s) => (EquipSort)(((int)s + 1) % 6);
        public static EquipSort NextSort(EquipSort s, EquipSort[] cycle)
        {
            if (cycle == null || cycle.Length == 0) return NextSort(s);
            int i = Array.IndexOf(cycle, s);
            return cycle[(i + 1) % cycle.Length];
        }

        public static string SortName(EquipSort s)
        {
            switch (s)
            {
                case EquipSort.Name: return "Name";
                case EquipSort.Damage: return "Damage";
                case EquipSort.FireRate: return "Fire rate";
                case EquipSort.Magazine: return "Magazine";
                case EquipSort.Reload: return "Reload";
                case EquipSort.Source: return "Source";
                case EquipSort.Seats: return "Seats";
                case EquipSort.Health: return "Health";
                default: return "Default";
            }
        }

        // ---------- stats ----------
        public const string NotListed = "not listed";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        public static string DamageText(EquipItem i) => i.Damage.HasValue ? Math.Round(i.Damage.Value).ToString(inv) + (i.Pellets > 1 ? " × " + i.Pellets : "") : NotListed;
        public static string FireRateText(EquipItem i) => i.FireRate.HasValue ? Math.Round(i.FireRate.Value).ToString(inv) + " rpm" + (i.Auto.HasValue ? (i.Burst > 0 ? " · burst" : i.Auto.Value ? " · auto" : " · semi") : "") : NotListed;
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

        // UX-04c P2 (Nick 13 Dec): no comparison between fundamentally different kinds of equipment (an ammo bag vs a
        // launcher). The kind is only reliable from the game's own type tags, i.e. tags that vanilla items use (Workshop
        // packs add pack-name tags like "NATO" that say nothing about the kind). Different type tags = incompatible;
        // an item without any type tag can't be told apart, so it still compares.
        // The game's own types count on any weapon: all its machine guns are ours now, so no vanilla one has SUPPORT any more.
        static readonly string[] GameTypes = { "ASSAULT", "MARKSMAN", "CLOSE QUARTERS", "SUPPORT", "STEALTH", "HANDGUNS", "PDW", "GRENADES", "ANTI ARMOR", "EQUIPMENT" };
        public static HashSet<string> TypeTags(IEnumerable<EquipItem> items)
        {
            var set = new HashSet<string>();
            foreach (var i in items) if (!i.Nothing) foreach (var t in i.Tags) if (i.Pack == "Vanilla" || Array.IndexOf(GameTypes, t) >= 0) set.Add(t);
            return set;
        }

        public static bool Comparable(EquipItem a, EquipItem b, HashSet<string> typeTags)
        {
            if (a == null || b == null || a.Nothing || b.Nothing) return false;
            if (typeTags == null || typeTags.Count == 0) return true;
            var ta = a.Tags.Where(typeTags.Contains).ToList();
            var tb = b.Tags.Where(typeTags.Contains).ToList();
            return ta.Count == 0 || tb.Count == 0 || ta.Intersect(tb).Any();
        }

        public static string Compare(EquipItem a, EquipItem equipped, HashSet<string> typeTags) => Comparable(a, equipped, typeTags) ? Compare(a, equipped) : "";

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
