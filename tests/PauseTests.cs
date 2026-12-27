// Tests for the pause menu's match info text (PauseModel.cs). Run: ./tests/run.sh
using System;
using System.Linq;
using RavenfieldController;

static class PauseTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }

    public static int Run()
    {
        Eq("0:05", PauseModel.Time(5.9f), "time under a minute");
        Eq("12:34", PauseModel.Time(754f), "minutes");
        Eq("1:02:03", PauseModel.Time(3723f), "hours");
        Eq(null, PauseModel.Time(-1f), "unknown time");

        var f = new PauseFacts { Map = "Island", Mode = "Battle", Seconds = 61f, Flags = new[] { 3, 2 }, Neutral = 1, Score = new[] { "2 armies, 80 tickets", "1 army, 12 tickets" } };
        var rows = PauseModel.Rows(f);
        Eq("Map,Mode,Score,Flags,Time", string.Join(",", rows.Select(r => r.Key)), "rows without a map list");
        Eq("Eagle 3   ·   Raven 2   ·   neutral 1", rows.First(r => r.Key == "Flags").Value, "flags line");
        Eq("Eagle 2 armies, 80 tickets   ·   Raven 1 army, 12 tickets", rows.First(r => r.Key == "Score").Value, "score line");

        f.Night = true; f.ListName = "Weekend"; f.ListIndex = 1; f.ListCount = 5; f.NextMap = "Desert"; f.NextMode = "Point Match";
        rows = PauseModel.Rows(f);
        Eq("Island  (night)", rows[0].Value, "night shown with the map");
        Eq("Weekend  ·  map 2 of 5", rows.First(r => r.Key == "Map list").Value, "map list position");
        Eq("Desert  ·  Point Match", rows.First(r => r.Key == "Next").Value, "next map");
        f.NextMap = null;
        Eq("Last map", PauseModel.Rows(f).First(r => r.Key == "Next").Value, "last map");

        var bare = PauseModel.Rows(new PauseFacts { Map = "Island", Flags = new[] { 0, 0 } });
        Eq("Map", string.Join(",", bare.Select(r => r.Key)), "unknown facts and empty flag counts are left out");

        var c = new PauseContext { FromDeploy = true, SpecOps = true };
        Eq("RESUME DEPLOYMENT", PauseModel.ResumeLabel(c), "resume from deploy");
        Eq("RESTART MISSION", PauseModel.RestartLabel(c), "spec ops restart");
        Eq("END MISSION", PauseModel.EndLabel(c), "spec ops end");
        c = new PauseContext();
        Eq("RESUME GAME", PauseModel.ResumeLabel(c), "resume in play");
        Eq("END MATCH", PauseModel.EndLabel(c), "end match");
        Eq("End match?", PauseModel.EndConfirm(c)[0], "end confirm heading");
        Eq("Your current match progress is lost. Your match setup and saved presets are kept.", PauseModel.EndConfirm(c)[1], "end confirm text");
        c = new PauseContext { ListRunning = true, ListIndex = 1, ListCount = 5 };
        Eq("END MAP LIST", PauseModel.EndLabel(c), "end map list label");
        Eq("End map list?", PauseModel.EndConfirm(c)[0], "end list heading");
        Eq(true, PauseModel.EndConfirm(c)[1].Contains("session ends at map 2 of 5"), "end list says where");
        Eq(true, PauseModel.RestartConfirm(c)[1].EndsWith("The map list stays on this map."), "restart keeps the list position");
        Eq("Quit game", PauseModel.QuitConfirm(c)[2], "quit action");

        foreach (var k in new[] { "Resume", "Controls Button", "Camera Button", "Settings Button", "Objectives Button", "Restart", "Next Map Button", "Menu", "Quit" })
            Eq(true, PauseModel.Icon(k) != null, k + " has an icon");
        Eq(true, PauseModel.Icon("Some Mod Button") == null, "a button we don't know has none");
        Eq(0, PauseModel.Group("Resume"), "resume group");
        Eq(0, PauseModel.Group("Controls Button"), "controls group");
        Eq(0, PauseModel.Group("Objectives Button"), "objectives group");
        Eq(1, PauseModel.Group("Restart"), "restart group");
        Eq(1, PauseModel.Group("Menu"), "end match group");
        Eq(1, PauseModel.Group("SomethingNew"), "unknown game button: middle group");
        Eq(PauseModel.QuitGroup, PauseModel.Group("Quit"), "quit group");
        // UX-V01c extra-section provider: SANDBOX sits after the session group and before QUIT GAME
        PauseModel.ClearExtras();
        Eq(null, PauseModel.Section(PauseModel.SandboxGroup), "no extras, no caption");
        PauseModel.RegisterExtra(new PauseExtra { Key = "Vehicle Spawner Button", Section = "SANDBOX" });
        Eq(PauseModel.SandboxGroup, PauseModel.Group("Vehicle Spawner Button"), "spawner in the sandbox group");
        Eq(true, PauseModel.Group("Menu") < PauseModel.Group("Vehicle Spawner Button") && PauseModel.Group("Vehicle Spawner Button") < PauseModel.Group("Quit"), "after END, before QUIT");
        Eq("SANDBOX", PauseModel.Section(PauseModel.SandboxGroup), "sandbox caption");
        Eq(null, PauseModel.Section(PauseModel.SessionGroup), "no caption elsewhere");
        PauseModel.RegisterExtra(new PauseExtra { Key = "Vehicle Spawner Button", Section = "SANDBOX", Group = PauseModel.MainGroup, Order = 9 });
        Eq(1, PauseModel.Extras.Count, "re-register replaces (UX-05f can move it)");
        Eq(PauseModel.MainGroup, PauseModel.Group("Vehicle Spawner Button"), "moved group");
        Eq(9, PauseModel.Order("Vehicle Spawner Button"), "moved order");
        Eq(PauseModel.SessionGroup, PauseModel.Group("SomethingNew"), "unregistered keys unchanged");
        PauseModel.ClearExtras();
        Eq(true, PauseModel.Order("Controls Button") < PauseModel.Order("Settings Button"), "controls before settings");
        Eq(true, PauseModel.Order("Resume") < PauseModel.Order("Controls Button"), "resume first");
        Eq(true, PauseModel.Order("Restart") < PauseModel.Order("Menu"), "restart before end");
        Eq(true, PauseModel.Order("Next Map Button") < PauseModel.Order("Menu"), "next map before end map list");
        Eq(1, PauseModel.Group("Next Map Button"), "next map with restart/end");
        var nc = new PauseContext { ListRunning = true, ListIndex = 0, ListCount = 2 };
        Eq("Go to the next map?", PauseModel.NextConfirm(nc, "Citadel")[0], "next confirm heading");
        Eq(true, PauseModel.NextConfirm(nc, "Citadel")[1].Contains("Citadel (map 2 of 2)"), "next confirm says where");
        Eq("Next map", PauseModel.NextConfirm(nc, "Citadel")[2], "next confirm action");
        Console.WriteLine("Pause: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
