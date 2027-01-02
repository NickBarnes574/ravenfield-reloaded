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
        check(Join(LoadoutModel.Three(true, true)) == "0,7,1,5,6" && Join(LoadoutModel.Three(false, false)) == "0,7,1", "Spec Ops: three weapons, then grenade and binoculars");
        check(LoadoutModel.CategoryName(1, false, true) == "Handgun" && LoadoutModel.CategoryName(LoadoutModel.Back, false, true) == "Secondary weapon" && LoadoutModel.CategoryName(1, false) == "Secondary weapon", "their names, and a battle keeps its own");
        check(LoadoutModel.ArmoryLine(new[] { "WEAPONS", "SQUAD" }) == "Weapons and squad" && LoadoutModel.ArmoryLine(new[] { "WEAPONS", "SQUAD", "VEHICLES" }) == "Weapons, squad and vehicles", "the armory says what is in it");
        var s = LoadoutModel.Slots(true, true, true);
        check(LoadoutModel.Step(s, 3, 1) == 5 && LoadoutModel.Step(s, 0, -1) == 6 && LoadoutModel.Step(s, 6, 1) == 0, "slots go round and skip what isn't there");
        check(LoadoutModel.Step(s, 4, 1) == 0, "a slot that is gone goes to the first");
        check(LoadoutModel.SlotName(3, true) == "GEAR 4 + 5" && LoadoutModel.SlotName(5, false) == "GRENADE", "slot names");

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

        // The list by type, and the highlight that skips the headings.
        var dmr = new EquipItem { Name = "DMR", Tags = { "Rifles", "Snipers" }, Pack = "Pack A" };
        var g = LoadoutModel.Groups(new List<EquipItem> { all[0], rifle, smg, dmr }, new[] { "Rifles", "SMGs", "Snipers" }, new HashSet<string> { "Rifles", "SMGs", "Snipers" }, i => i == dmr);
        check(string.Join("|", g.Select(x => x.Key + ":" + string.Join(",", x.Value.Select(i => i.Name).ToArray())).ToArray()) == ":NOTHING|Rifles:DMR,RIFLE|SMGs:SMG", "each weapon once, by type, guns with parts first");
        check(LoadoutModel.Groups(new List<EquipItem> { all[0], rifle, dmr }, new[] { "Rifles" }, new HashSet<string> { "Rifles" }, i => false).All(x => x.Key == ""), "no heading for a single type");
        Func<int, bool> head = i => i == 1 || i == 4;      // nothing, RIFLES, two rifles, SMGS, one smg
        check(LoadoutModel.Next(6, head, 0, 1) == 2 && LoadoutModel.Next(6, head, 2, -1) == 0 && LoadoutModel.Next(6, head, 3, 1) == 5 && LoadoutModel.Next(6, head, 5, 1) == 5 && LoadoutModel.Next(6, head, 0, -1) == 0, "the highlight skips headings and stops at the ends");
        check(LoadoutModel.JumpGroup(6, head, 0, 1) == 2 && LoadoutModel.JumpGroup(6, head, 3, 1) == 5 && LoadoutModel.JumpGroup(6, head, 5, 1) == 5, "to the next type");
        check(LoadoutModel.JumpGroup(6, head, 5, -1) == 2 && LoadoutModel.JumpGroup(6, head, 3, -1) == 2 && LoadoutModel.JumpGroup(6, head, 2, -1) == 0, "back to the start of the type, then the one before");
        var mine = new GunBuild(); check(LoadoutModel.BuildLine(mine) == "Standard parts", "the plain gun"); mine.Fit(GunSlot.Paint, GunKitModel.For(GunSlot.Paint).First(x => x.Id != mine[GunSlot.Paint]).Id); check(LoadoutModel.BuildLine(mine) == "Your build: 1 part changed", "one part changed");
        check(LoadoutModel.CategoryName(3, true) == "Gear 4 and 5" && LoadoutModel.CategoryName(2, false) == "Gear 3" && LoadoutModel.CategoryName(0, false) == "Primary weapon", "category names");
        check(LoadoutModel.Empty(null, "abc").Contains("abc") && LoadoutModel.Empty(f[1], "") != LoadoutModel.Empty(null, ""), "what an empty list says");

        Console.WriteLine("LoadoutScreenTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
