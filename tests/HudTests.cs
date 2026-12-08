// Infantry HUD formatting (HudModel.cs).
using System;
using System.Linq;
using RavenfieldController;

static class HudTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var f = new HudFacts { Health = 0.4f };
        Eq("1", HudModel.HealthText(f.Health), "alive shows at least 1");
        Eq("85", HudModel.HealthText(85.9f), "health truncates like the game");
        Eq("True", HudModel.HealthLow(new HudFacts { Health = 29f }).ToString(), "under 30 is low");
        Eq("False", HudModel.HealthLow(new HudFacts { Health = 30f }).ToString(), "30 is not low");
        Eq("0.5", HudModel.HealthFraction(new HudFacts { Health = 100f, MaxHealth = 200f }).ToString(), "fraction uses max health");
        Eq("1", HudModel.HealthFraction(new HudFacts { Health = 150f }).ToString(), "fraction clamps");

        Eq("∞", HudModel.MagText(new HudFacts { Mag = -1 }), "infinite magazine");
        Eq("/ ∞", HudModel.SpareText(new HudFacts { Spare = 40, InfiniteSpare = true }), "infinite spare flag");
        Eq("/ ∞", HudModel.SpareText(new HudFacts { Spare = -1 }), "negative spare is infinite");
        Eq("/ 28", HudModel.SpareText(new HudFacts { Spare = 28 }), "spare");
        Eq("True", HudModel.MagLow(new HudFacts { Mag = 7, MagSize = 30 }).ToString(), "7 of 30 is low");
        Eq("False", HudModel.MagLow(new HudFacts { Mag = 8, MagSize = 30 }).ToString(), "8 of 30 is not low");
        Eq("False", HudModel.MagLow(new HudFacts { Mag = 0, MagSize = 1 }).ToString(), "launchers never low");
        Eq("False", HudModel.MagLow(new HudFacts { Mag = -1, MagSize = 30 }).ToString(), "infinite never low");
        Eq("True", HudModel.MagEmpty(new HudFacts { Mag = 0 }).ToString(), "empty");

        Eq("AUTO", HudModel.ModeText(new HudFacts { MagSize = 30, Auto = true }), "auto");
        Eq("SEMI", HudModel.ModeText(new HudFacts { MagSize = 10 }), "semi");
        Eq("", HudModel.ModeText(new HudFacts { MagSize = 1 }), "single shot: no mode");
        Eq("4X SCOPE", HudModel.ModeText(new HudFacts { MagSize = 30, Auto = true, Sight = "4x scope" }), "sight mode wins");

        var s = new HudFacts { Slots = new[] { "Rifle", null, "Medkit", "", "A very long weapon name" } };
        var strip = HudModel.SlotStrip(s);
        Eq("1 Rifle|3 Medkit|5 A very long w…", string.Join("|", strip.Select(x => x.Value).ToArray()), "slot strip skips empty, cuts long");
        Eq("0,2,4", string.Join(",", strip.Select(x => x.Key.ToString()).ToArray()), "slot strip keeps slot index");

        Eq("Frag  ×2", HudModel.GrenadeText(new HudFacts { Grenade = "Frag", GrenadeCount = 2 }), "grenades");
        Eq("Frag  ×∞", HudModel.GrenadeText(new HudFacts { Grenade = "Frag", GrenadeCount = -1 }), "infinite grenades");
        Eq("null", HudModel.GrenadeText(new HudFacts()) ?? "null", "no grenade slot");
        Eq("null", HudModel.BinocularsText(new HudFacts()) ?? "null", "no binoculars");
        Eq("Binoculars", HudModel.BinocularsText(new HudFacts { Binoculars = " Binoculars " }), "binoculars trimmed");
        Eq("", HudModel.Short(null, 5), "null name");

        Eq("SQUAD  ·  FOLLOW", HudModel.SquadTitle(new HudFacts { SquadOrder = 0 }), "squad follow");
        Eq("SQUAD  ·  GO TO", HudModel.SquadTitle(new HudFacts { SquadOrder = 1 }), "squad go to");
        Eq("SQUAD  ·  HOLD", HudModel.SquadTitle(new HudFacts { SquadOrder = 2 }), "squad hold");
        Eq("3", HudModel.SquadShown(new HudFacts { SquadCount = 3 }).ToString(), "squad shown");
        Eq("8", HudModel.SquadShown(new HudFacts { SquadCount = 11 }).ToString(), "squad capped at 8");
        Eq("+3", HudModel.SquadExtra(new HudFacts { SquadCount = 11 }), "squad extra");
        Eq("null", HudModel.SquadExtra(new HudFacts { SquadCount = 8 }) ?? "null", "no extra at 8");

        Console.WriteLine("HUD: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
