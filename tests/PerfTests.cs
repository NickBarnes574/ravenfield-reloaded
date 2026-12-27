using System;
using System.Collections.Generic;
using RavenfieldController;

static class PerfTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL Perf " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static void BoostTests()
    {
        var b = new LoadBoostModel { TimeoutMs = 1000 };
        Eq(false, b.Active, "boost off at start");
        Eq(true, b.Begin("content", 0), "first reason turns on");
        Eq(false, b.Begin("level", 10), "second reason keeps on");
        Eq(false, b.End("content"), "one reason left");
        Eq(true, b.Active, "still on");
        Eq(false, b.End("nope"), "unknown reason");
        Eq(true, b.End("level"), "last reason turns off");
        Eq(false, b.End("level"), "end twice");
        b.Begin("level", 100);
        Eq(false, b.Expire(1000), "not yet expired");
        var ex = new List<string>();
        Eq(true, b.Expire(1200, ex), "expired turns off");
        Eq("level", string.Join(",", ex), "expired reason named");
        b.Begin("content", 2000); b.Begin("content", 2900);
        Eq(false, b.Expire(3500), "begin again restarts the clock");
        Eq(-1, LoadBoostModel.Priority("Game"), "Game = leave it");
        Eq(-1, LoadBoostModel.Priority(null), "null = leave it");
        Eq(2, LoadBoostModel.Priority("normal"), "Normal");
        Eq(4, LoadBoostModel.Priority(" High "), "High");
        Eq(50, LoadBoostModel.SliceMs(4), "High slice");
        Eq(4, LoadBoostModel.SliceMs(1), "BelowNormal slice");
    }

    public static int Run()
    {
        BoostTests();
        var m = new PerfModel { StallMs = 50 };

        // Stages: open, nested in time, wall time, restart.
        m.BeginStage("LevelLoad", 1000);
        m.BeginStage("StartGame", 1500);
        Eq(2, m.OpenStages.Count, "two open");
        Eq(true, m.IsOpen("StartGame"), "open");
        Eq(700.0, m.EndStage("StartGame", 2200), "wall");
        Eq(-1.0, m.EndStage("StartGame", 2300), "end twice");
        Eq(-1.0, m.EndStage("Nope", 2300), "unknown stage");

        // Probes: outer counts toward frame work, nested does not; both are charged to open stages.
        m.BeginProbe("GameManager.StartGame", 3000);
        m.BeginProbe("ProjectilePoolManager.InitializePools", 3100);
        Eq("GameManager.StartGame > ProjectilePoolManager.InitializePools", m.OpenProbes(), "open probes");
        Eq(400.0, m.EndProbe("ProjectilePoolManager.InitializePools", 3500, "pools 40"), "nested ms");
        Eq(900.0, m.EndProbe("GameManager.StartGame", 3900), "outer ms");
        Eq("nothing timed", m.OpenProbes(), "no open probes");
        Eq(900.0, m.TotalProbedMs, "only outer counted");
        Eq(900.0, m.Stage("LevelLoad").ProbedMs, "stage probed outer only");
        Eq(400.0, m.Stage("LevelLoad").Probes["ProjectilePoolManager.InitializePools"].TotalMs, "stage keeps nested");
        Eq(false, m.Stage("StartGame").Probes.ContainsKey("GameManager.StartGame"), "closed stage not charged");

        // A frame over the stall limit becomes a stall with its stages, probes (largest first) and gc counts.
        var st = m.Frame(950, 3950, 1, 0, 0);
        Eq(true, st != null, "stall made");
        Eq("LevelLoad,StartGame", st.Stages, "stall stages (StartGame ran inside the frame)");
        Eq("GameManager.StartGame", st.Probes[0].Key, "largest probe first");
        Eq(900.0, st.ProbedMs, "stall probed");
        Eq(true, PerfModel.StallLine(st).Contains("stall 950 ms  stages [LevelLoad,StartGame]  probed 900 ms  gc 1/0/0  top GameManager.StartGame 900"), "stall line");
        Eq(1, m.Stage("LevelLoad").Over250, "stage over 250");
        Eq(950.0, m.Stage("LevelLoad").LongestFrameMs, "stage longest");

        // Frame probe totals reset after each frame.
        Eq(null, m.Frame(16, 3966), "short frame no stall");
        var st2 = m.Frame(60, 4026);
        Eq(0, st2.Probes.Count, "probes reset per frame");

        // Probe left open by an exception deeper in: ending the outer one closes it.
        m.BeginProbe("A", 5000); m.BeginProbe("B", 5010);
        Eq(30.0, m.EndProbe("A", 5030), "outer closes inner");
        Eq(0, m.ProbeDepth, "stack empty");
        Eq(-1.0, m.EndProbe("B", 5040), "inner already closed");
        Eq(null, m.Probe("B"), "inner never recorded");

        // Percentiles from the 1 ms histogram.
        var p = new PerfModel();
        for (int i = 0; i < 90; i++) p.Frame(16, i * 16);
        for (int i = 0; i < 9; i++) p.Frame(40, 2000 + i);
        p.Frame(3000, 5000);
        Eq(16, p.Percentile(50), "p50");
        Eq(16, p.Percentile(90), "p90");
        Eq(40, p.Percentile(99), "p99");
        Eq(PerfModel.Histogram - 1, p.Percentile(100), "max bucket capped");
        Eq(1, p.Over1000, "over 1000");
        Eq(0, new PerfModel().Percentile(50), "no frames");

        // Recent frames, oldest first.
        var r = new PerfModel();
        for (int i = 0; i < PerfModel.RecentFrames + 5; i++) r.Frame(i, i);
        var ro = r.RecentOrdered();
        Eq(5f, ro[0], "oldest");
        Eq((float)(PerfModel.RecentFrames + 4), ro[PerfModel.RecentFrames - 1], "newest");

        // Log lines and summary.
        var lines = m.Drain();
        Eq(true, lines[0].EndsWith("stage+ LevelLoad"), "first line");
        Eq(true, lines.Exists(l => l.Contains("probe ProjectilePoolManager.InitializePools 400 ms (nested)  pools 40")), "nested probe line");
        Eq(0, m.Drain().Count, "drained");
        var sum = m.Summary(6000);
        Eq(true, sum.Contains("stage LevelLoad  runs 1"), "summary stage");
        Eq(true, sum.Contains("(open)"), "summary open");
        Eq(true, sum.Contains("GameManager.StartGame  x1  total 900 ms  max 900 ms  avg 900 ms"), "summary probe");
        Eq("GameManager.StartGame", m.TopProbes(1)[0].Name, "top probe");
        Eq(1, m.TopProbes(1).Count, "top n");

        // Restarting an open stage closes the old run first.
        var q = new PerfModel();
        q.BeginStage("ContentLoad", 0); q.BeginStage("ContentLoad", 100);
        Eq(2, q.Stage("ContentLoad").Runs, "runs");
        Eq(100.0, q.Stage("ContentLoad").WallMs, "restart wall");
        Eq(1, q.OpenStages.Count, "one open");

        // A stage that begins and ends inside one long frame still owns that frame (StartGame).
        var a = new PerfModel();
        a.Frame(16, 16);
        a.BeginStage("StartGame", 20); a.EndStage("StartGame", 1200); a.BeginStage("DeployScreen", 1200);
        var sa = a.Frame(1300, 1316);
        Eq("StartGame,DeployScreen", sa.Stages, "stall names both stages");
        Eq(1300.0, a.Stage("StartGame").LongestFrameMs, "closed stage owns its frame");
        Eq(1, a.Stage("StartGame").Frames, "one frame");
        a.Frame(16, 1332);
        Eq(1, a.Stage("StartGame").Frames, "not after it closed");
        Eq(2, a.Stage("DeployScreen").Frames, "open stage keeps counting");

        Eq("perf-20261211-130431-v1.log", PerfModel.FileName(new DateTime(2026, 12, 11, 13, 4, 31), "v1"), "file name");
        Eq("perf-20261211-130431-badtag.log", PerfModel.FileName(new DateTime(2026, 12, 11, 13, 4, 31), "bad/../tag"), "tag cleaned");
        Eq("perf-20261211-130431.log", PerfModel.FileName(new DateTime(2026, 12, 11, 13, 4, 31), ""), "no tag");
        Eq("r1", PerfModel.TagFrom(new[] { "game", "-reloaded-perf-tag", "r1" }, "cfg"), "tag from args");
        Eq("cfg", PerfModel.TagFrom(new[] { "game", "-reloaded-perf-tag" }, "cfg"), "tag missing value");
        Eq("", PerfModel.TagFrom(null, null), "no tag anywhere");
        Eq("12.3", PerfModel.Ms(12.34), "ms small");
        Eq("123", PerfModel.Ms(123.4), "ms big");

        Console.WriteLine("Perf: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
