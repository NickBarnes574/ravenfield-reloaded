using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class LoadoutScreenTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL LoadoutScreenTests " + what); } }
    static string Join(IEnumerable<int> l) { return string.Join(",", l.Select(i => i.ToString()).ToArray()); }

    public static int Run()
    {
        check(Join(LoadoutModel.Slots(false, true, true)) == "0,1,2,3,4,5,6", "every slot");
        check(Join(LoadoutModel.Slots(true, false, true)) == "0,1,2,3,6", "large gear takes slot 5, grenade slot off");
        var s = LoadoutModel.Slots(true, true, true);
        check(LoadoutModel.Step(s, 3, 1) == 5 && LoadoutModel.Step(s, 0, -1) == 6 && LoadoutModel.Step(s, 6, 1) == 0, "slots go round and skip what isn't there");
        check(LoadoutModel.Step(s, 4, 1) == 0, "a slot that is gone goes to the first");
        check(LoadoutModel.SlotName(3, true) == "GEAR 4 + 5" && LoadoutModel.SlotName(5, false) == "GRENADE", "slot names");

        // The part tiles, three in a row, and the wide one under them.
        check(LoadoutModel.Tile(0, 9, -1, 0) == -1 && LoadoutModel.Tile(3, 9, -1, 0) == -1 && LoadoutModel.Tile(4, 9, -1, 0) == 3, "left leaves the tiles only from the first column");
        check(LoadoutModel.Tile(2, 9, 1, 0) == 2 && LoadoutModel.Tile(1, 9, 1, 0) == 2, "right stops at the last column");
        check(LoadoutModel.Tile(1, 9, 0, 1) == 4 && LoadoutModel.Tile(7, 9, 0, 1) == 9 && LoadoutModel.Tile(1, 9, 0, -1) == 1, "up and down stay in the column");
        check(LoadoutModel.Tile(4, 8, 0, 1) == 7 && LoadoutModel.Tile(5, 8, 0, 1) == 7, "down into a short last row");
        check(LoadoutModel.Tile(6, 9, 0, 1) == 9 && LoadoutModel.Tile(8, 9, 0, 1) == 9 && LoadoutModel.Tile(9, 9, 0, -1) == 6 && LoadoutModel.Tile(9, 9, -1, 0) == -1 && LoadoutModel.Tile(9, 9, 1, 0) == 9 && LoadoutModel.Tile(9, 9, 0, 1) == 9, "the wide tile under the parts");
        check(LoadoutModel.Tile(7, 8, 1, 0) == 7 && LoadoutModel.Tile(7, 8, 0, 1) == 8 && LoadoutModel.Tile(8, 8, 0, -1) == 6 && LoadoutModel.Tile(8, 8, -1, 0) == -1, "a gun with eight choices");
        check(LoadoutModel.TileRows(9) == 3 && LoadoutModel.TileRows(7) == 3 && LoadoutModel.TileRows(6) == 2, "rows of tiles");

        // Large gear picked for the third or fifth slot lands in the fourth.
        var after = new Loadout<string> { Primary = "gun", Gear2 = "launcher" };
        check(LoadoutModel.Landed(after, 2, "launcher") == 3 && LoadoutModel.Landed(after, 3, "launcher") == 3 && LoadoutModel.Landed(after, 0, "gun") == 0 && LoadoutModel.Landed(after, 2, null) == 2, "where a pick ends up");

        var rifle = new EquipItem { Name = "RIFLE", Tags = { "Rifles" }, Damage = 30, FireRate = 600, Magazine = 30, Reload = 3f, Equipped = true };
        var smg = new EquipItem { Name = "SMG", Tags = { "SMGs" }, Pack = "Pack A", Damage = 20, FireRate = 900, Magazine = 30, Reload = 2f, Favorite = true };
        var no = new EquipItem { Name = "NO", Tags = { "Rifles" }, Restricted = true };
        var all = new List<EquipItem> { new EquipItem { Name = "NOTHING", Nothing = true }, rifle, smg, no };
        var f = LoadoutModel.Filters(all, new[] { "Rifles", "SMGs", "Snipers" });
        check(string.Join("|", f.Select(x => x.Name + x.Count).ToArray()) == "Everything2|Favorites1|Rifles1|SMGs1|From Vanilla1|From Pack A1", "the filter list: " + string.Join("|", f.Select(x => x.Name + x.Count).ToArray()));
        check(f[0].Any && !f[1].Any && f[0].Same(new LoadoutFilter()) && !f[0].Same(null), "comparing filters");

        var facts = LoadoutModel.Facts(smg, rifle, true);
        check(facts.First(x => x.Name == "Damage").Better == -1 && facts.First(x => x.Name == "Fire rate").Better == 1 && facts.First(x => x.Name == "Reload").Better == 1, "better and worse, a short reload is better");
        check(facts.First(x => x.Name == "Magazine").Was == null, "the same number is shown once");
        check(facts.First(x => x.Name == "Fire rate").Was == "600" && facts.First(x => x.Name == "Fire rate").Now == "900 rpm", "the unit is said once");
        check(LoadoutModel.Facts(rifle, rifle, true).All(x => x.Was == null) && LoadoutModel.Facts(smg, rifle, false).All(x => x.Was == null) && LoadoutModel.Facts(all[0], rifle, true).Count == 0, "nothing to compare with");
        check(LoadoutModel.Empty(null, "abc").Contains("abc") && LoadoutModel.Empty(f[1], "") != LoadoutModel.Empty(null, ""), "what an empty list says");

        Console.WriteLine("LoadoutScreenTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
