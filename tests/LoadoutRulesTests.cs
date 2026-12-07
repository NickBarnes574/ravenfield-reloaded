// Automated tests for the Unity-free loadout logic (LoadoutRules.cs). Run: ./tests/run.sh (Main.cs runs every suite)
// Cases follow the game's LoadoutUi.WeaponSelected (EA40), which LoadoutRules mirrors.
using System;
using System.Collections.Generic;
using RavenfieldController;

static class LoadoutRulesTests
{
    // Test weapons: name -> kind.
    static readonly Dictionary<string, SlotKind> Kinds = new Dictionary<string, SlotKind>
    {
        { "RIFLE", SlotKind.Primary }, { "PISTOL", SlotKind.Secondary },
        { "FRAG", SlotKind.Gear }, { "SMOKE", SlotKind.Gear }, { "MEDKIT", SlotKind.Gear }, { "AMMO", SlotKind.Gear },
        { "AT4", SlotKind.LargeGear }, { "DAGGER", SlotKind.LargeGear },
    };
    static SlotKind? K(string s) => s == null ? (SlotKind?)null : Kinds[s];
    static string N(string s) => s ?? "NOTHING";

    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }
    static Loadout<string> L(string p, string s, string g1, string g2, string g3) =>
        new Loadout<string> { Primary = p, Secondary = s, Gear1 = g1, Gear2 = g2, Gear3 = g3 };
    static void Pick(string name, Loadout<string> start, int slot, string entry, Loadout<string> want, int wantSaved)
    {
        var l = start.Clone();
        int saved = LoadoutRules.Apply(l, slot, entry, K);
        Eq(want.Describe(N), l.Describe(N), name);
        Eq(wantSaved, saved, name + " (saved slot)");
    }

    public static int Run()
    {
        var std = L("RIFLE", "PISTOL", "FRAG", "SMOKE", "MEDKIT");
        var big = L("RIFLE", "PISTOL", "FRAG", "AT4", null);

        Pick("primary swap", std, 0, "RIFLE", std, 0);
        Pick("primary to nothing", std, 0, null, L(null, "PISTOL", "FRAG", "SMOKE", "MEDKIT"), 0);
        Pick("secondary to nothing", std, 1, null, L("RIFLE", null, "FRAG", "SMOKE", "MEDKIT"), 1);
        Pick("gear 3 small", std, 2, "AMMO", L("RIFLE", "PISTOL", "AMMO", "SMOKE", "MEDKIT"), 2);
        Pick("gear 4 small", std, 3, "AMMO", L("RIFLE", "PISTOL", "FRAG", "AMMO", "MEDKIT"), 3);
        Pick("gear 5 small", std, 4, "AMMO", L("RIFLE", "PISTOL", "FRAG", "SMOKE", "AMMO"), 4);
        Pick("gear 4 large clears 5", std, 3, "AT4", L("RIFLE", "PISTOL", "FRAG", "AT4", null), 3);
        Pick("gear 5 large lands in 4", std, 4, "AT4", L("RIFLE", "PISTOL", "FRAG", "AT4", null), 3);
        Pick("gear 3 large moves gear 4 to 3", std, 2, "AT4", L("RIFLE", "PISTOL", "SMOKE", "AT4", null), 3);
        Pick("gear 3 large, 4 empty, moves 5", L("RIFLE", "PISTOL", "FRAG", null, "MEDKIT"), 2, "AT4", L("RIFLE", "PISTOL", "MEDKIT", "AT4", null), 3);
        Pick("gear 3 large over large", big, 2, "DAGGER", L("RIFLE", "PISTOL", null, "DAGGER", null), 3);
        Pick("large slot back to small", big, 3, "SMOKE", L("RIFLE", "PISTOL", "FRAG", "SMOKE", null), 3);
        Pick("large slot to nothing", big, 3, null, L("RIFLE", "PISTOL", "FRAG", null, null), 3);
        Pick("extra-slot pick changes nothing", std, -1, "FRAG", std, -1);

        Eq(true, LoadoutRules.Eligible(2, SlotKind.LargeGear), "gear slot takes large gear");
        Eq(false, LoadoutRules.Eligible(0, SlotKind.Secondary), "primary refuses pistol");
        Eq(false, LoadoutRules.Eligible(3, SlotKind.Primary), "gear refuses rifle");
        Eq(false, LoadoutRules.Eligible(-1, SlotKind.Gear), "no target slot");

        Eq("", LoadoutRules.Effect(std, 3, "AMMO", K, N), "effect: plain swap");
        Eq("Large: takes gear slots 4 + 5, removes MEDKIT", LoadoutRules.Effect(std, 3, "AT4", K, N), "effect: large in 4");
        Eq("Large: takes gear slots 4 + 5, removes FRAG, moves SMOKE to GEAR 3, removes MEDKIT", LoadoutRules.Effect(std, 2, "AT4", K, N), "effect: large from 3");
        Eq("", LoadoutRules.Effect(std, 0, "RIFLE", K, N), "effect: primary");

        Console.WriteLine("LoadoutRules: " + (failed == 0 ? run + " checks passed" : failed + " of " + run + " checks FAILED"));
        return failed;
    }
}
