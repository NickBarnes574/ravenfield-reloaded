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
        Eq("0 / 4", BriefingModel.Progress(0, 4), "progress");
        Eq(0.25f, BriefingModel.ProgressFraction(1, 4), "fraction");
        Eq(0f, BriefingModel.ProgressFraction(0, 0), "no objectives");
        Eq("3 squad members", BriefingModel.SquadTitle(3), "squad title");
        Eq("1 squad member", BriefingModel.SquadTitle(1), "one member");
        Eq("No squad", BriefingModel.SquadTitle(0), "no squad");
        Eq("Ready", BriefingModel.SquadLine(3, 0), "all ready");
        Eq("2 ready  ·  1 down", BriefingModel.SquadLine(3, 1), "one down");
        Eq("At the arrow  ·  nearest objective 420 m", BriefingModel.InsertionLine(420.7f), "nearest");
        Eq("At the arrow on the map", BriefingModel.InsertionLine(-1f), "no positions");
        Eq("INSERT", BriefingModel.DeployLabel(false), "insert");
        Eq("RESPAWN", BriefingModel.DeployLabel(true), "alive keeps respawn");
        Console.WriteLine("Briefing: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
