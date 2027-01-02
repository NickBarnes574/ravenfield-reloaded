using System;
using System.Collections.Generic;
using RavenfieldController;

// Menu rebuild step 2: what Home and Missions say about our own missions.
static class MissionTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL Mission " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var now = new DateTime(2027, 1, 2, 9, 0, 0);
        Eq("Not played yet", MissionModel.Line(null, false, now), "never played");
        Eq("Played today", MissionModel.Line(now.AddHours(-8), false, now), "today");
        Eq("Completed yesterday", MissionModel.Line(now.AddHours(-10), true, now), "before midnight is yesterday");
        Eq("Played 31 Dec 2026", MissionModel.Line(new DateTime(2026, 12, 31), false, now), "another year says so");
        Eq("Completed 1 Jan", MissionModel.Line(new DateTime(2027, 1, 1), true, now.AddDays(3)), "day and month");

        bool can;
        Eq("Mountain Base  ·  Night", MissionModel.Start("Mountain Base", true, "Night", "Mountain Base", false, out can), "the last mission");
        Eq(true, can, "can start");
        Eq("Mountain Base  ·  Day", MissionModel.Start(null, false, null, "Mountain Base", false, out can), "first start: our first mission");
        Eq("Mountain Base  ·  Day", MissionModel.Start("Old map", false, "Night", "Mountain Base", false, out can), "the last map is gone: our first mission");
        Eq("Old map isn't installed", MissionModel.Start("Old map", false, "Night", null, false, out can), "nothing to start");
        Eq(false, can, "can't start");
        MissionModel.Start("Mountain Base", true, "Day", null, true, out can);
        Eq(false, can, "not in a co-op session");

        var l = new List<string> { "a", "b" };
        Eq(1, MissionModel.First(l, "b"), "opens on the last mission");
        Eq(0, MissionModel.First(l, "dustbowl"), "last map isn't ours");
        Eq(2, MissionModel.Of("mountain base").Goals.Length, "the mission's goals");
        Eq(true, MissionModel.Of("Dustbowl") == null, "other maps have no text");
        Console.WriteLine("Mission: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
