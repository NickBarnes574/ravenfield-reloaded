using System;
using System.Collections.Generic;
using RavenfieldController;

static class AboutTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL About " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var f = new AboutFacts { Version = "0.66.0", Os = "Linux", BepInEx = "5.4.23.3", SdlOk = true, SdlVersion = "2.32.10", PadConnected = true, PadName = "Xbox Series X Controller", PadType = "Xbox One",
            GameBuild = 28, ModsOn = 14, ContentFiles = 26, LoadSeconds = 17.94f, LogPath = "/x/BepInEx/LogOutput.log" };
        Eq("Build 28", AboutModel.GameLine(f), "game line");
        Eq("Unknown", AboutModel.GameLine(new AboutFacts()), "game unknown");
        f.GameBeta = true; Eq("Build 28  ·  beta branch", AboutModel.GameLine(f), "beta"); f.GameBeta = false;
        Eq("Linux  ·  BepInEx 5.4.23.3", AboutModel.SystemLine(f), "system");
        Eq("SDL 2.32.10  ·  working", AboutModel.SdlLine(f), "sdl ok");
        Eq("Xbox Series X Controller  ·  in use", AboutModel.PadsLine(f), "pad");
        Eq("14  ·  26 files  ·  loaded in 17.9 s", AboutModel.ModsLine(f), "mods");
        Eq("Not loaded yet", AboutModel.ModsLine(new AboutFacts()), "mods unknown");
        Eq("1  ·  1 file", AboutModel.ModsLine(new AboutFacts { ModsOn = 1, ContentFiles = 1 }), "one file");
        var bad = new AboutFacts { SdlError = "SDL2 not found. Tried: a, b" };
        Eq("Not working", AboutModel.SdlLine(bad), "sdl bad");
        Eq("Can't be read without SDL2", AboutModel.PadsLine(bad), "no pads without sdl");
        Eq("None connected", AboutModel.PadsLine(new AboutFacts { SdlOk = true }), "no pad");
        Eq(true, AboutModel.SdlHelp(bad).Contains("SDL2 not found"), "help names the error");

        var l = new List<string>();
        for (int i = 0; i < 25; i++) AboutModel.AddProblem(l, "line " + i + "\nsecond");
        Eq(AboutModel.MaxProblems, l.Count, "problems capped");
        Eq("line 5 second", l[0], "oldest dropped, one line");
        AboutModel.AddProblem(l, ""); Eq(AboutModel.MaxProblems, l.Count, "empty ignored");

        f.Mods.Add("WW2 Pack"); f.Problems.Add("[Warning: HUD] something");
        var r = AboutModel.Report(f, new DateTime(2026, 12, 8, 17, 30, 0));
        Eq(true, r.StartsWith("Ravenfield: Reloaded problem report  ·  2026-12-08 17:30"), "report header");
        Eq(true, r.Contains("Controller: Xbox Series X Controller  ·  in use  [Xbox One]"), "report pad");
        Eq(true, r.Contains("  - WW2 Pack"), "report mods");
        Eq(true, r.Contains("Recent warnings and errors (1):"), "report problems");
        Eq(true, AboutModel.Report(new AboutFacts(), DateTime.Now).Contains("  none"), "report none");

        Eq(true, AboutModel.ShowSdlBar(false, false), "bar shows");
        Eq(false, AboutModel.ShowSdlBar(false, true), "dismissed");
        Eq(false, AboutModel.ShowSdlBar(true, false), "sdl ok no bar");

        Console.WriteLine("About: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
