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
        // step 4: difficulty and support
        var f = new Dictionary<string, string>(); Func<int, string> cars = n => So03DropModel.EncodeSlots(new[] { "a", n > 1 ? "b" : "", n > 2 ? "c" : "" });
        Eq(1, MissionSetup.Level(f), "no choice = Standard"); Eq(1, MissionSetup.Support(f), "support: no choice = Standard"); Eq(true, MissionSetup.Untouched(f), "nobody chose");
        MissionSetup.SetLevel(f, 2); Eq(2, MissionSetup.Level(f), "Brutal"); MissionSetup.SetLevel(f, 1); Eq(0, f.Count, "Standard needs no rule");
        f[MissionSetup.KLevel] = "9"; Eq(2, MissionSetup.Level(f), "out of range"); f[MissionSetup.KLevel] = "x"; Eq(1, MissionSetup.Level(f), "nonsense"); f.Clear();
        f["x:so01.density"] = "2"; Eq(1, MissionSetup.Level(f), "the other maps' difficulty is another rule");
        foreach (int q in new[] { 2, 1, 0 }) { MissionSetup.SetSupport(f, q, cars); Eq(q, MissionSetup.Support(f), "support " + q); MissionSetup.SetSupport(f, q, n => ""); Eq(q, MissionSetup.Support(f), "without vehicles " + q); }
        Eq("2", f["x:so01.density"], "other rules stay"); Eq("None", MissionSetup.SupportLine(f), "nothing on"); Eq(false, MissionSetup.Untouched(f), "None was chosen");
        MissionSetup.SetSupport(f, 1, cars); Eq("6 strikes  ·  6 drones  ·  1 vehicle", MissionSetup.SupportLine(f), "Standard in one line");
        f[So03DropModel.KP1] = "tank"; Eq(1, MissionSetup.Support(f), "another vehicle is still Standard");
        f[So05Settings.KBomb] = "5"; Eq(3, MissionSetup.Support(f), "a mix of your own");
        MissionSetup.SetSupport(f, 2, cars); Eq("12 strikes  ·  12 drones  ·  3 vehicles", MissionSetup.SupportLine(f), "Full in one line");
        f.Remove(So03DropModel.KOn); Eq(3, MissionSetup.Support(f), "one switched off"); f.Remove(FireSettings.KOn); f.Remove(So05Settings.KOn); Eq(0, MissionSetup.Support(f), "all switched off by hand = None, also next time");
        Eq(0, MissionSetup.Next(3, 1), "from Custom"); Eq(2, MissionSetup.Next(3, -1), "from Custom back"); Eq(0, MissionSetup.Next(2, 1), "round"); Eq(2, MissionSetup.Next(0, -1), "round back");
        Eq(0, MissionSetup.Skill(0, 1), "Relaxed"); Eq(1, MissionSetup.Skill(1, 1), "Standard"); Eq(2, MissionSetup.Skill(2, 1), "Brutal"); Eq(2, MissionSetup.Skill(0, 2), "a veteran stays one"); Eq(3, MissionSetup.Skill(2, 3), "an elite too");
        Console.WriteLine("Mission: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
