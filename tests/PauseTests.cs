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

        Console.WriteLine("Pause: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
