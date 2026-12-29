// The loadout screen's rules (Nick, 29 Dec 2026: "pick your weapons and attachments, then deploy"): which slots there are,
// how the highlight moves over the part tiles, what the filter list offers and how two weapons compare. Pure and tested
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

    // A fact with the equipped weapon's value beside it. Better: above 0 good, below 0 bad, 0 neither. Was null = nothing to compare.
    internal struct LoadoutFact { public string Name, Now, Was; public int Better; }

    internal static class LoadoutModel
    {
        public const int Grenade = 5, Binoculars = 6;      // after the game's five slots, as ExtraSlots has them
        public const int Columns = 3;                      // part tiles in a row

        // The slots you can fill now, in order. Large gear takes slots 4 and 5.
        public static List<int> Slots(bool large, bool grenade, bool binoculars)
        {
            var l = new List<int> { 0, 1, 2, 3 };
            if (!large) l.Add(4);
            if (grenade) l.Add(Grenade); if (binoculars) l.Add(Binoculars);
            return l;
        }

        public static string SlotName(int slot, bool large)
        {
            if (slot == Grenade) return "GRENADE"; if (slot == Binoculars) return "BINOCULARS";
            return large && slot == LoadoutRules.Gear2 ? "GEAR 4 + 5" : LoadoutRules.SlotLabel(slot);
        }

        public static string ListTitle(int slot) { return slot == 0 ? "PRIMARY WEAPONS" : slot == 1 ? "SECONDARY WEAPONS" : slot == Grenade ? "GRENADES" : slot == Binoculars ? "BINOCULARS" : "GEAR"; }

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

        public static int TileRows(int parts) { return (parts + Columns - 1) / Columns; }

        // The tile next to tile i. There are as many part tiles as the gun has choices, and under them, in a row of its own, the wide
        // one with number `parts`. -1 = out to the left (back to the list), i = stay.
        public static int Tile(int i, int parts, int dx, int dy)
        {
            if (i >= parts) return dx < 0 ? -1 : dy < 0 && parts > 0 ? (TileRows(parts) - 1) * Columns : parts;
            if (dx < 0) return i % Columns == 0 ? -1 : i - 1;
            if (dx > 0) return i % Columns == Columns - 1 || i + 1 >= parts ? i : i + 1;
            int to = i + dy * Columns;
            if (to < 0) return i;
            return to < parts ? to : i / Columns < TileRows(parts) - 1 ? parts - 1 : parts;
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

        // The weapon's own numbers; with the equipped one's beside them where both have the number and it differs.
        public static List<LoadoutFact> Facts(EquipItem i, EquipItem equipped, bool compare)
        {
            var l = new List<LoadoutFact>(); if (i == null || i.Nothing) return l;
            var e = compare && equipped != null && !equipped.Nothing && !ReferenceEquals(equipped, i) ? equipped : null;
            var was = e == null ? new List<KeyValuePair<string, string>>() : EquipmentQuery.Facts(e);
            foreach (var kv in EquipmentQuery.Facts(i))
            {
                string w = was.Where(k => k.Key == kv.Key).Select(k => k.Value).FirstOrDefault(); if (w == kv.Value || kv.Key == "Sound") w = null;      // the sound line is too long for two
                l.Add(new LoadoutFact { Name = kv.Key, Now = kv.Value, Was = Short(w, kv.Value), Better = w == null ? 0 : Better(kv.Key, i, e) });
            }
            return l;
        }

        // "20 rounds" before "30 rounds" is just "20": the unit is said once.
        static string Short(string was, string now)
        {
            if (was == null) return null;
            int a = was.IndexOf(' '), b = now.IndexOf(' ');
            return a > 0 && b > 0 && was.Substring(a) == now.Substring(b) ? was.Substring(0, a) : was;
        }

        static int Better(string fact, EquipItem a, EquipItem b)
        {
            switch (fact)
            {
                case "Damage": return Sign(a.ShotDamage, b.ShotDamage);
                case "Fire rate": return Sign(a.FireRate, b.FireRate);
                case "Magazine": return Sign(a.Magazine, b.Magazine);
                case "Spare ammo": return Sign(a.Spare, b.Spare);
                case "Reload": return -Sign(a.Reload, b.Reload);
                case "Zoom": return Sign(a.Zoom, b.Zoom);
                default: return 0;
            }
        }
        static int Sign(float? a, float? b) { return a.HasValue && b.HasValue ? Math.Sign(a.Value - b.Value) : 0; }
    }
}
