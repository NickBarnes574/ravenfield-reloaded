// Spec Ops deploy briefing text rules (BriefingModel.cs).
using System;
using RavenfieldController;

static class BriefingTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        string n, s;
        BriefingModel.Split("Destroy Ammo Crates 0/3", false, false, out n, out s);
        Eq("Destroy Ammo Crates", n, "count removed from name"); Eq("0 / 3 destroyed", s, "destroy count");
        BriefingModel.Split("Neutralize Patrols (2/4)", false, false, out n, out s);
        Eq("Neutralize Patrols", n, "bracketed count"); Eq("2 / 4 neutralized", s, "eliminate count");
        BriefingModel.Split("Clear Outpost", false, false, out n, out s);
        Eq("Clear Outpost", n, "plain name"); Eq("Untracked", s, "untracked");
        BriefingModel.Split("Clear Outpost", false, false, out n, out s, true); Eq("Current", s, "current");
        BriefingModel.Split("Clear Outpost", true, false, out n, out s); Eq("Completed", s, "completed");
        BriefingModel.Split("Destroy Ammo Crates 3/3", false, true, out n, out s); Eq("Failed", s, "failed wins over count");
        BriefingModel.Split(null, false, false, out n, out s); Eq("", n, "null text");
        Eq("0 / 4", BriefingModel.Progress(0, 4), "progress");
        Eq(0.25f, BriefingModel.ProgressFraction(1, 4), "fraction");
        Eq(0f, BriefingModel.ProgressFraction(0, 0), "no objectives");
        Eq("3 squad members", BriefingModel.SquadTitle(3), "squad title");
        Eq("1 squad member", BriefingModel.SquadTitle(1), "one member");
        Eq("No squad", BriefingModel.SquadTitle(0), "no squad");
        Eq("Ready", BriefingModel.SquadLine(3, 0), "all ready");
        Eq("2 ready  ·  1 down", BriefingModel.SquadLine(3, 1), "one down");
        Eq("Your squad inserts at the arrow  ·  nearest objective 420 m", BriefingModel.InsertionLine(420.7f), "nearest");
        Eq("Your squad inserts at the arrow on the map", BriefingModel.InsertionLine(-1f), "no positions");
        Eq("INSERT", BriefingModel.DeployLabel(false), "insert");
        Eq("RESPAWN", BriefingModel.DeployLabel(true), "alive keeps respawn");
        Console.WriteLine("Briefing: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
