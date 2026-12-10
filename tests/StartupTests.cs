// Startup / content loading screen rules (StartupModel.cs).
using System;
using System.Collections.Generic;
using RavenfieldController;

static class StartupTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var f = new StartupFacts();
        Eq(StartupStage.Idle, StartupModel.Next(f), "no menu yet");
        f.MenuUp = true;
        Eq(StartupStage.Loading, StartupModel.Next(f), "loading");
        f.SinceProgress = 50f;
        Eq(StartupStage.GiveUp, StartupModel.Next(f), "stalled loader hands back to the game");
        f.SinceProgress = 0f; f.ContentDone = true; f.SinceContentDone = 0.5f;
        Eq(StartupStage.Preparing, StartupModel.Next(f), "content done, Home not up");
        f.ProblemsPending = true;
        Eq(StartupStage.Problems, StartupModel.Next(f), "problems wait for the player");
        f.ProblemsAcked = true;
        Eq(StartupStage.Preparing, StartupModel.Next(f), "after Continue: preparing");
        f.HomeOpen = true;
        Eq(StartupStage.Done, StartupModel.Next(f), "Home up");
        var g = new StartupFacts { MenuUp = true, ContentDone = true, FrontendOn = false };
        Eq(StartupStage.Done, StartupModel.Next(g), "frontend off: done when content is");
        g = new StartupFacts { MenuUp = true, ContentDone = true, SinceContentDone = 11f };
        Eq(StartupStage.Done, StartupModel.Next(g), "Home never came: stop waiting");
        Eq(StartupStage.GiveUp, StartupModel.Next(new StartupFacts { Enabled = false, MenuUp = true }), "setting off");

        Eq(-1, StartupModel.Percent(0, 0), "no files: no percent");
        Eq(64, StartupModel.Percent(640, 1000), "64%");
        Eq(99, StartupModel.Percent(999, 1000), "floors, never rounds up to 100");
        Eq(100, StartupModel.Percent(1000, 1000), "done");

        Eq("31 of 48 files  ·  2.1 of 3.3 GB", StartupModel.FactsLine(31, 48, 2100000000L, 3300000000L), "facts GB");
        Eq("1 of 3 files  ·  120 of 450 MB", StartupModel.FactsLine(1, 3, 120000000L, 450000000L), "facts MB");
        Eq("", StartupModel.FactsLine(0, 0, 0, 0), "no files no line");
        Eq("0 of 1 file", StartupModel.FactsLine(0, 1, 0, 0), "singular, no size");

        Eq("Reading from disk", StartupModel.Friendly("ReadDisk"), "ReadDisk");
        Eq("Waiting for disk", StartupModel.Friendly("AwaitDisk"), "AwaitDisk");
        Eq("Loading assets", StartupModel.Friendly("LoadContent"), "LoadContent");

        Eq("Loading Desert Vehicles  ·  2 of 4 loading at once",
            StartupModel.Status(new[] { "ReadDisk", "LoadContent", "Idle", "Success" }, new[] { "Weapons", "Desert Vehicles", "", "" }), "status picks the furthest");
        Eq("Reading Weapons", StartupModel.Status(new[] { "ReadDisk", "Idle" }, new[] { "Weapons", "" }), "one busy");
        Eq("Starting", StartupModel.Status(new string[0], new string[0]), "no loaders yet");

        var mods = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("Workshop mod #123: Old Tanks", "Old Tanks") };
        var p = StartupModel.Parse("- Workshop mod #123: Old Tanks: Did not load vehicle prefab T-34, the prefab has no Vehicle component.", mods);
        Eq("Old Tanks", p.Mod, "parse mod");
        Eq("Did not load vehicle prefab T-34, the prefab has no Vehicle component.", p.Text, "parse text");
        Eq(true, p.Error, "skipped = error");
        p = StartupModel.Parse("- Workshop mod #123: Old Tanks: Third Person Transform not setup on AK, disabling AI from using this weapon.", mods);
        Eq(false, p.Error, "advice = warning");
        p = StartupModel.Parse("You are loading a lot of heavy mods at one time, so game performance may suffer.", mods);
        Eq("Memory", p.Mod, "memory note");
        Eq(false, p.Error, "memory = warning");
        p = StartupModel.Parse("- Staged mod: Foo: Could not load content mod at x.rfc", null);
        Eq("Staged mod", p.Mod, "unknown mod: up to the first colon");
        Eq(true, p.Error, "unknown mod error");

        Eq("LOADED WITH 3 PROBLEMS", StartupModel.ProblemsTitle(3), "title");
        Eq("2 items skipped  ·  1 warning  ·  the rest of your content loaded", StartupModel.ProblemsSummary(2, 1), "summary");
        Eq("RAVENFIELD EA40  ·  RELOADED v0.61.0", StartupModel.VersionLine(40, false, "0.61.0"), "version line");

        Eq("31 done  ·  17 waiting  ·  0 problems", StartupModel.DetailCounts(31, 48, 0), "details counts");
        Eq("48 done  ·  0 waiting  ·  1 problem", StartupModel.DetailCounts(48, 40, 1), "never negative waiting");
        Eq("Raw state: ReadDisk / LoadContent", StartupModel.RawLine(new List<string> { "ReadDisk", "LoadContent" }), "raw line");
        Eq("", StartupModel.RawLine(new List<string>()), "no loaders");
        var rl = new StartupFacts { MenuUp = true, Reload = true, HomeOpen = false };
        Eq(StartupStage.Loading, StartupModel.Next(rl), "reload: loading");
        rl.ContentDone = true; rl.SinceContentDone = 0.1f;
        Eq(StartupStage.Preparing, StartupModel.Next(rl), "reload: settle before done");
        rl.SinceContentDone = 0.5f;
        Eq(StartupStage.Done, StartupModel.Next(rl), "reload: done without Home");
        rl.ProblemsPending = true;
        Eq(StartupStage.Problems, StartupModel.Next(rl), "reload: problems still wait");
        var lv = new StartupFacts { MenuUp = false, Reload = true, ContentDone = true, SinceContentDone = 0.05f };
        Eq(StartupStage.Done, StartupModel.Next(lv), "reload: a match started before settle -> done, not stuck");
        lv.ContentDone = false;
        Eq(StartupStage.Idle, StartupModel.Next(lv), "reload: menu gone mid-load still waits");
        Eq(StartupStage.Idle, StartupModel.Next(new StartupFacts { MenuUp = false, ContentDone = true }), "launch: no menu yet");
        Eq("RELOADING CUSTOM CONTENT", StartupModel.Caption(StartupStage.Loading, true), "reload caption");
        Eq("LOADING CUSTOM CONTENT", StartupModel.Caption(StartupStage.Loading), "launch caption");
        Console.WriteLine("Startup: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
