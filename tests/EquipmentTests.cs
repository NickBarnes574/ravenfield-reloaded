using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class EquipmentTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }
    static string Names(IEnumerable<EquipItem> l) => string.Join(",", l.Select(i => i.Nothing ? "-" : i.Name).ToArray());

    static EquipItem W(string name, string pack, string tag, int order, float? dmg = null, float? rpm = null, int? mag = null, float? reload = null)
        => new EquipItem { Name = name, Pack = pack, Tags = new List<string> { tag }, Order = order, Damage = dmg, FireRate = rpm, Magazine = mag, Reload = reload };

    public static int Run()
    {
        var nothing = new EquipItem { Name = "NOTHING", Nothing = true, Order = -1 };
        var ak = W("AK-5C", "Vanilla", "Rifles", 0, 38, 700, 30, 2.1f);
        var jaeger = W("308 Jaeger", "Vanilla", "Rifles", 1, 70, 300, 10, 2.5f);
        var sig = W("SIG-AR", "Modern Arms", "Carbines", 2, null, 800, 30, null);
        var kv = W("Kv-SMG", "Modern Arms", "SMGs", 3, 25, 900, 40, 1.6f);
        var m1 = W("M1 Carbine", "Vanilla", "Carbines", 4, 45, 400, 15, 2f);
        m1.Restricted = true; m1.RestrictReason = "Not allowed for EAGLE";
        var all = new List<EquipItem> { nothing, ak, jaeger, sig, kv, m1 };
        var tags = new[] { "Rifles", "Carbines", "SMGs", "Snipers" };

        // Tabs.
        Eq("ALL,Rifles,Carbines,SMGs", string.Join(",", EquipmentQuery.Tabs(all, tags).ToArray()), "no favorites/recent: All then tags present");
        sig.Favorite = true; kv.RecentRank = 1; jaeger.RecentRank = 0;
        Eq("★ FAVORITES,RECENT,ALL,Rifles,Carbines,SMGs", string.Join(",", EquipmentQuery.Tabs(all, tags).ToArray()), "favorites and recent tabs first");
        m1.Favorite = true;
        Eq(true, EquipmentQuery.Tabs(all, tags).Contains(EquipmentQuery.FavTab), "favorites tab still there");
        Eq("ALL PACKS,Vanilla,Modern Arms", string.Join(",", EquipmentQuery.Packs(all).ToArray()), "packs in first-seen order");

        // Filter + sort.
        Eq("-,AK-5C,308 Jaeger,SIG-AR,Kv-SMG", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "", EquipSort.Default, false)), "all: NOTHING first, restricted hidden");
        Eq("-,AK-5C,308 Jaeger,SIG-AR,Kv-SMG,M1 Carbine", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "", EquipSort.Default, true)), "restricted shown last");
        Eq("-,SIG-AR", Names(EquipmentQuery.Filter(all, "Carbines", "ALL PACKS", "", EquipSort.Default, false)), "tag tab");
        Eq("SIG-AR", Names(EquipmentQuery.Filter(all, EquipmentQuery.FavTab, "ALL PACKS", "", EquipSort.Default, false)), "favorites: no NOTHING, restricted favorite hidden");
        Eq("308 Jaeger,Kv-SMG", Names(EquipmentQuery.Filter(all, EquipmentQuery.RecentTab, "ALL PACKS", "", EquipSort.Default, false)), "recent: most recent first");
        Eq("-,SIG-AR,Kv-SMG", Names(EquipmentQuery.Filter(all, "ALL", "Modern Arms", "", EquipSort.Default, false)), "pack filter");
        Eq("Kv-SMG", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "smg", EquipSort.Default, false)), "search by name, any case, no NOTHING");
        Eq("SIG-AR,Kv-SMG", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "modern", EquipSort.Default, false)), "search by pack");
        Eq("SIG-AR", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "modern carb", EquipSort.Default, false)), "every word must match");
        Eq("-,308 Jaeger,AK-5C,Kv-SMG,SIG-AR", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "", EquipSort.Name, false)), "sort by name");
        Eq("-,308 Jaeger,AK-5C,Kv-SMG,SIG-AR", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "", EquipSort.Damage, false)), "sort by damage, not listed last");
        Eq("-,Kv-SMG,SIG-AR,AK-5C,308 Jaeger", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "", EquipSort.FireRate, false)), "sort by fire rate");
        Eq("-,Kv-SMG,AK-5C,308 Jaeger,SIG-AR", Names(EquipmentQuery.Filter(all, "ALL", "ALL PACKS", "", EquipSort.Reload, false)), "sort by reload: fastest first, not listed last");
        Eq("Kv-SMG,308 Jaeger", Names(EquipmentQuery.Filter(all, EquipmentQuery.RecentTab, "ALL PACKS", "", EquipSort.FireRate, false)), "recent tab honors an explicit sort");
        Eq(EquipSort.Default, EquipmentQuery.NextSort(EquipSort.Reload), "sort cycle wraps");
        Eq(1, EquipmentQuery.RestrictedCount(all), "restricted count");

        // Stats text.
        Eq("not listed", EquipmentQuery.DamageText(sig), "missing damage says not listed");
        Eq("38", EquipmentQuery.DamageText(ak), "damage");
        var sg = W("Shotgun", "Vanilla", "Shotguns", 9, 12, 60, 6, 4); sg.Pellets = 8; sg.Auto = false;
        Eq("12 × 8", EquipmentQuery.DamageText(sg), "pellets");
        Eq("60 rpm · semi", EquipmentQuery.FireRateText(sg), "fire rate with mode");
        Eq("2.1 s", EquipmentQuery.ReloadText(ak), "reload");
        Eq("not listed", EquipmentQuery.ReloadText(sig), "reload not listed");
        Eq(0.5f, EquipmentQuery.Bar(35, 70), "bar fraction");
        Eq(0f, EquipmentQuery.Bar(null, 70), "missing value has no bar");
        Eq(true, EquipmentQuery.Bar(1f, 4f, true) > EquipmentQuery.Bar(3f, 4f, true), "faster reload, longer bar");

        // Compare.
        Eq("Compared with 308 Jaeger: −46% damage, +2.3× fire rate, +3× magazine, −16% reload (faster)", EquipmentQuery.Compare(ak, jaeger), "compare line");
        Eq("", EquipmentQuery.Compare(jaeger, jaeger), "no compare with itself");
        Eq("", EquipmentQuery.Compare(ak, nothing), "no compare with NOTHING");
        // Compatible kinds only (UX-04c P2): type tags come from vanilla items; pack-name tags don't count.
        var bag = W("Ammo Bag", "Vanilla", "Equipment", 20, null, 300, 1, 2f);
        var tube = W("Tube", "Vanilla", "Anti Armor", 21, 500, 60, 1, 4f);
        var natoRifle = W("NATO Rifle", "Cold War", "Rifles", 22, 40, 600, 30, 2.3f); natoRifle.Tags.Add("NATO");
        var natoTube = W("NATO Tube", "Cold War", "NATO", 23, 450, 60, 1, 4f);
        var types = EquipmentQuery.TypeTags(new List<EquipItem> { nothing, ak, jaeger, bag, tube, natoRifle, natoTube });
        Eq(3, types.Count, "type tags = tags on vanilla items (Rifles, Equipment, Anti Armor)");
        Eq(false, types.Contains("NATO"), "pack tag is not a type tag");
        Eq(true, EquipmentQuery.TypeTags(new List<EquipItem> { ak, W("PKM", "Reloaded", "SUPPORT", 24, 52, 650, 100, 5f) }).Contains("SUPPORT"), "the game's own types count on our guns too");
        Eq(true, EquipmentQuery.Comparable(ak, jaeger, types), "same type compares");
        Eq(false, EquipmentQuery.Comparable(bag, tube, types), "ammo bag vs launcher: no comparison");
        Eq("", EquipmentQuery.Compare(tube, bag, types), "incompatible compare line is empty");
        Eq(true, EquipmentQuery.Comparable(natoRifle, ak, types), "Workshop rifle shares the Rifles type");
        Eq(true, EquipmentQuery.Comparable(natoTube, tube, types), "no type tag: can't tell, still compares");
        Eq(false, EquipmentQuery.Comparable(ak, nothing, types), "never with NOTHING");

        // Recent.
        Eq("b|a", EquipmentQuery.AddRecent("a", "b"), "recent: newest first");
        Eq("a|b", EquipmentQuery.AddRecent("b|a", "a"), "recent: moves to front");
        string r = ""; for (int i = 0; i < 15; i++) r = EquipmentQuery.AddRecent(r, "w" + i);
        Eq(10, EquipmentQuery.ParseRecent(r).Count, "recent keeps 10");
        Eq("w14", EquipmentQuery.ParseRecent(r)[0], "recent newest kept");

        // UX-04c list browser: collection and tag are separate dimensions.
        foreach (var x in all) { x.Favorite = false; x.RecentRank = -1; }
        Eq("ALL TAGS,Rifles,Carbines,SMGs", string.Join(",", EquipmentQuery.TagList(all, tags).ToArray()), "tag rail: All tags then present tags in game order");
        Eq("-,AK-5C,308 Jaeger,SIG-AR,Kv-SMG", Names(EquipmentQuery.List(all, "ALL", "ALL TAGS", "ALL PACKS", "", EquipSort.Default, false)), "list: everything allowed, NOTHING first");
        Eq("-,SIG-AR", Names(EquipmentQuery.List(all, "ALL", "Carbines", "ALL PACKS", "", EquipSort.Default, false)), "list: one tag");
        Eq("SIG-AR,Kv-SMG", Names(EquipmentQuery.List(all, "ALL", "ALL TAGS", "Modern Arms", "", EquipSort.Default, false)), "list: source filter drops NOTHING");
        sig.Favorite = true; kv.Favorite = true; ak.RecentRank = 0;
        Eq("SIG-AR", Names(EquipmentQuery.List(all, EquipmentQuery.FavTab, "Carbines", "ALL PACKS", "", EquipSort.Default, false)), "favorites AND tag combine");
        Eq("AK-5C", Names(EquipmentQuery.List(all, EquipmentQuery.RecentTab, "ALL TAGS", "ALL PACKS", "", EquipSort.Default, false)), "recent collection");
        Eq(2, EquipmentQuery.CollectionCount(all, EquipmentQuery.FavTab), "favorites count");
        Eq(4, EquipmentQuery.CollectionCount(all, "ALL"), "all count excludes NOTHING and restricted");
        Eq("-,AK-5C,308 Jaeger,SIG-AR,Kv-SMG,M1 Carbine", Names(EquipmentQuery.List(all, "ALL", "ALL TAGS", "ALL PACKS", "", EquipSort.Default, true)), "restricted last when shown");
        jaeger.Equipped = true;
        var shownCarb = EquipmentQuery.List(all, "ALL", "Carbines", "ALL PACKS", "", EquipSort.Default, false);
        Eq(true, EquipmentQuery.EquippedHidden(all, shownCarb), "equipped hidden by the tag filter");
        Eq(false, EquipmentQuery.EquippedHidden(all, EquipmentQuery.List(all, "ALL", "Rifles", "ALL PACKS", "", EquipSort.Default, false)), "equipped visible");
        jaeger.Equipped = false;
        Eq(false, EquipmentQuery.Filtered("ALL", "ALL TAGS", "ALL PACKS", " "), "no filters");
        Eq(true, EquipmentQuery.Filtered("ALL", "Rifles", "ALL PACKS", ""), "tag is a filter");
        Eq("Nothing matches \"zz\"", EquipmentQuery.EmptyText("ALL", "ALL TAGS", "ALL PACKS", "zz", 0)[0], "empty: search");
        Eq("No favorites yet", EquipmentQuery.EmptyText(EquipmentQuery.FavTab, "ALL TAGS", "ALL PACKS", "", 0)[0], "empty: favorites");
        Eq("Nothing picked recently", EquipmentQuery.EmptyText(EquipmentQuery.RecentTab, "ALL TAGS", "ALL PACKS", "", 0)[0], "empty: recent");
        Eq("Nothing from Modern Arms here", EquipmentQuery.EmptyText("ALL", "Rifles", "Modern Arms", "", 0)[0], "empty: source");
        Eq("Nothing allowed here", EquipmentQuery.EmptyText("ALL", "Snipers", "ALL PACKS", "", 2)[0], "empty: only restricted");
        // Facts: real values with units; unknown fields left out (no bars, no ratings).
        Eq("Damage=38 per hit|Fire rate=700 rpm|Magazine=30 rounds|Reload=2.1 s", string.Join("|", EquipmentQuery.Facts(ak).Select(f => f.Key + "=" + f.Value).ToArray()), "facts with units");
        Eq("Fire rate=800 rpm|Magazine=30 rounds", string.Join("|", EquipmentQuery.Facts(sig).Select(f => f.Key + "=" + f.Value).ToArray()), "unknown damage/reload omitted");
        sg.Spare = 24; sg.Zoom = 1.5f;
        Eq("Damage=12 × 8 pellets|Fire rate=60 rpm|Fire mode=Semi-automatic|Magazine=6 rounds|Spare ammo=24 rounds|Reload=4.0 s|Zoom=1.5×", string.Join("|", EquipmentQuery.Facts(sg).Select(f => f.Key + "=" + f.Value).ToArray()), "all facts");
        Eq(0, EquipmentQuery.Facts(nothing).Count, "NOTHING has no facts");
        Eq("4 items", EquipmentQuery.ItemsLine(EquipmentQuery.List(all, "ALL", "ALL TAGS", "ALL PACKS", "", EquipSort.Default, false)), "items line");
        Eq("4 items · 1 not allowed", EquipmentQuery.ItemsLine(EquipmentQuery.List(all, "ALL", "ALL TAGS", "ALL PACKS", "", EquipSort.Default, true)), "items line with restricted");

        Eq("4 weapons · 1 hidden by team rules", EquipmentQuery.CountLine(4, 1, false), "count line");

        Console.WriteLine("Equipment: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
