// The weapon list's rules (Nick, 29 Dec 2026): which categories there are, how the list is grouped by type and how the
// highlight moves in it, and what the find list offers. Pure and tested
// (tests/LoadoutScreenTests.cs); the screen is LoadoutScreen.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    // One choice in the filter list: a collection, a kind of weapon (the game's tag) or a pack.
    internal class LoadoutFilter
    {
        public string Name = "", Collection = EquipmentQuery.AllTab, Tag = EquipmentQuery.AllTags, Pack = EquipmentQuery.AllPacks;
        public int Count;
        public bool Same(LoadoutFilter o) { return o != null && o.Collection == Collection && o.Tag == Tag && o.Pack == Pack; }
        public bool Any { get { return Collection == EquipmentQuery.AllTab && Tag == EquipmentQuery.AllTags && Pack == EquipmentQuery.AllPacks; } }
    }

    internal static class LoadoutModel
    {
        public const int Grenade = 5, Binoculars = 6;      // after the game's five slots, as ExtraSlots has them
        public const int Back = 7;                         // Spec Ops: the second long gun, on your back (Nick 30 Dec, "whatever MGS5 does")

        // Spec Ops: a primary, a secondary on your back and a handgun. Launchers, bags and tools come with a soldier's job.
        public static List<int> Three(bool grenade, bool binoculars)
        {
            var l = new List<int> { 0, Back, 1 };
            if (grenade) l.Add(Grenade); if (binoculars) l.Add(Binoculars);
            return l;
        }

        // The slots you can fill now, in order. Large gear takes slots 4 and 5.
        public static List<int> Slots(bool large, bool grenade, bool binoculars)
        {
            var l = new List<int> { 0, 1, 2, 3 };
            if (!large) l.Add(4);
            if (grenade) l.Add(Grenade); if (binoculars) l.Add(Binoculars);
            return l;
        }

        // ARMORY's second line on the main menu, from its tabs: "Weapons, squad and vehicles".
        public static string ArmoryLine(IEnumerable<string> tabs)
        {
            var l = tabs.Select(t => t.ToLowerInvariant()).ToList(); if (l.Count == 0) return "";
            string s = l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1]; return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        public static string SlotName(int slot, bool large)
        {
            if (slot == Grenade) return "GRENADE"; if (slot == Binoculars) return "BINOCULARS";
            return large && slot == LoadoutRules.Gear2 ? "GEAR 4 + 5" : LoadoutRules.SlotLabel(slot);
        }

        public static int Step(IList<int> slots, int slot, int dir)
        {
            int i = slots.IndexOf(slot); if (i < 0) return slots[0];
            return slots[(i + dir + slots.Count) % slots.Count];
        }

        // Where the pick ended up: large gear picked for slot 3 or 5 lands in slot 4.
        public static int Landed<T>(Loadout<T> after, int slot, T entry) where T : class
        {
            if (after == null || entry == null || slot > LoadoutRules.Gear3 || after.Get(slot) == entry) return slot;
            for (int s = LoadoutRules.Gear1; s <= LoadoutRules.Gear3; s++) if (after.Get(s) == entry) return s;
            return slot;
        }

        // The category's name over the list.
        public static string CategoryName(int slot, bool large, bool three = false)
        {
            if (three && slot == 1) return "Handgun";
            switch (slot)
            {
                case Back: return "Secondary weapon";
                case 0: return "Primary weapon"; case 1: return "Secondary weapon"; case Grenade: return "Grenade"; case Binoculars: return "Binoculars";
                default: return large && slot == LoadoutRules.Gear2 ? "Gear 4 and 5" : "Gear " + (slot + 1);
            }
        }

        // The list by type, in the game's order of types: each weapon once, under the first type it has. Guns with parts come first in
        // their type. An empty name = no heading ("leave empty", and everything when there is only one kind).
        public static List<KeyValuePair<string, List<EquipItem>>> Groups(IList<EquipItem> items, IList<string> tagOrder, ICollection<string> types, Func<EquipItem, bool> parts)
        {
            var l = new List<KeyValuePair<string, List<EquipItem>>>(); var order = tagOrder.Distinct().Where(types.Contains).ToList(); var none = items.Where(i => i.Nothing).ToList();
            var rest = items.Where(i => !i.Nothing).ToList(); if (none.Count > 0) l.Add(new KeyValuePair<string, List<EquipItem>>("", none));
            var by = rest.GroupBy(i => order.FirstOrDefault(i.Tags.Contains) ?? "Other").OrderBy(g => { int n = order.IndexOf(g.Key); return n < 0 ? order.Count : n; }).ToList();
            foreach (var g in by) l.Add(new KeyValuePair<string, List<EquipItem>>(by.Count == 1 ? "" : g.Key, g.OrderBy(i => parts(i) ? 0 : 1).ToList()));
            return l;
        }

        // The next line that is no heading; the same when there is none.
        public static int Next(int count, Func<int, bool> heading, int i, int dir) { for (int n = i + dir; n >= 0 && n < count; n += dir) if (!heading(n)) return n; return i; }

        // The first weapon of the next type; back goes to the start of this type first, then to the one before.
        public static int JumpGroup(int count, Func<int, bool> heading, int i, int dir)
        {
            for (int n = i + (dir > 0 ? 1 : -2); n >= 0 && n < count; n += dir) if (heading(n) && n + 1 < count) return n + 1;
            return dir < 0 && count > 0 && !heading(0) ? 0 : i;
        }

        // How much of the gun is yours: the parts that differ from the plain gun.
        public static string BuildLine(GunBuild b, bool yours = true)
        {
            var plain = new GunBuild(b.Gun); int n = b.Gun.Slots().Count(s => b[s] != plain[s]); return n == 0 ? "Standard parts" : (yours ? "Your build: " : "") + n + (n == 1 ? " part" : " parts") + " changed";
        }

        // Everything, favorites, recent, the game's kinds, then the packs. Empty ones are left out.
        public static List<LoadoutFilter> Filters(IList<EquipItem> items, IList<string> tagOrder)
        {
            var ok = items.Where(i => !i.Nothing && !i.Restricted).ToList(); var l = new List<LoadoutFilter> { new LoadoutFilter { Name = "Everything", Count = ok.Count } };
            foreach (var c in new[] { EquipmentQuery.FavTab, EquipmentQuery.RecentTab }) { int n = EquipmentQuery.CollectionCount(items, c); if (n > 0) l.Add(new LoadoutFilter { Name = EquipmentQuery.CollectionName(c), Collection = c, Count = n }); }
            foreach (var t in tagOrder.Distinct()) { int n = ok.Count(i => i.Tags.Contains(t)); if (n > 0) l.Add(new LoadoutFilter { Name = t, Tag = t, Count = n }); }
            var packs = ok.Select(i => i.Pack).Distinct().ToList();
            if (packs.Count > 1) foreach (var p in packs) l.Add(new LoadoutFilter { Name = "From " + p, Pack = p, Count = ok.Count(i => i.Pack == p) });
            return l;
        }

        // What the list says when nothing is left in it.
        public static string Empty(LoadoutFilter f, string search)
        {
            string s = (search ?? "").Trim();
            return s.Length > 0 ? "Nothing matches \"" + s + "\"" : f != null && !f.Any ? "Nothing here with this filter" : "Nothing your team may carry here";
        }
    }
}
