// Tests for the deploy screen's text and layout math (SpawnModel.cs). Run: ./tests/run.sh
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class SpawnTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }
    static void Near(float want, float got, string what) => Eq(true, Math.Abs(want - got) < 1e-4f * Math.Max(1f, Math.Abs(want)), what + " (" + got + ")");

    public static int Run()
    {
        // Letters: left to right, ties top first.
        var l = SpawnModel.Letters(new[] { 0.8f, 0.1f, 0.5f, 0.5f }, new[] { 0.5f, 0.5f, 0.2f, 0.9f });
        Eq("D,A,C,B", string.Join(",", l), "letters left to right, top first on ties");
        var many = SpawnModel.Letters(Enumerable.Range(0, 28).Select(i => (float)i).ToList(), Enumerable.Repeat(0f, 28).ToList());
        Eq("Z", many[25], "26th letter");
        Eq("27", many[26], "past Z uses numbers");
        var best = new[] { 0, 0 };
        Near(1f, SpawnModel.ScoreBar(new[] { 60, 60 }, best, 0, true), "tickets: full at start");
        Near(0.5f, SpawnModel.ScoreBar(new[] { 30, 45 }, best, 0, true), "tickets: half of the most seen");
        Near(0.75f, SpawnModel.ScoreBar(new[] { 30, 45 }, best, 1, true), "tickets: other team");
        Near(0.5f, SpawnModel.ScoreBar(new[] { 50, 100 }, null, 0, false), "points: against the leader");
        Near(0f, SpawnModel.ScoreBar(new[] { 0, 0 }, null, 0, false), "points: none yet");
        Near(-1f, SpawnModel.ScoreBar(null, best, 0, true), "no score: no bar");
        Near(0.2f, SpawnModel.PresetShare(1.6f), "presets column 16:10");
        Near(0.2f - (16f / 9f - 1.6f) * 0.15f, SpawnModel.PresetShare(16f / 9f), "presets column 16:9");
        Near(0.15f, SpawnModel.PresetShare(21f / 9f), "presets column 21:9 floor");
        Near(0.21f, SpawnModel.PresetShare(1.25f), "presets column 5:4 cap");
        Eq(true, SpawnModel.PresetShare(16f / 9f) + SpawnModel.ListShare(16f / 9f) < 0.5f, "map keeps over half the width at 16:9");

        // Status.
        var f = new SpawnFacts { Name = "Farm", Owner = 0, PlayerTeam = 0, FrontLine = true };
        Eq("Eagle (yours)  ·  Front line", SpawnModel.Info(f), "own front line");
        f.Contested = true;
        Eq("Eagle (yours)  ·  CONTESTED", SpawnModel.Info(f), "contested wins over front line");
        f = new SpawnFacts { Owner = 1, PlayerTeam = 0, OwnerName = "Red Army", FrontLine = true };
        Eq("Red Army", SpawnModel.Info(f), "enemy front line is not shown");
        Eq(false, SpawnModel.CanDeploy(f), "cannot deploy at enemy point");
        Eq("Neutral", SpawnModel.Info(new SpawnFacts { Owner = -1 }), "neutral");
        f = new SpawnFacts { Owner = 0, PlayerTeam = 0, Vehicles = { "Tank", "Jeep", "Tank" } };
        Eq("Eagle (yours)  ·  3 vehicles", SpawnModel.Info(f), "vehicle count");

        // Vehicles grouped by type.
        Eq("2 Tanks  ·  1 Jeep", SpawnModel.Vehicles(new[] { "Jeep", "Tank", "Tank" }), "most first");
        Eq("1 Armed jeep  ·  1 RHIB", SpawnModel.Vehicles(new[] { "JeepMachineGun", "Rhib" }), "ties in listed order, readable names");
        Eq("2 APCs", SpawnModel.Vehicles(new[] { "Apc", "Apc" }), "plural");
        Eq("No vehicles waiting", SpawnModel.Vehicles(new string[0]), "none");
        Eq("Hovercraft", SpawnModel.Kind("Hovercraft"), "unknown type kept");

        // Header.
        var p = new PauseFacts { Map = "Island", Mode = "Battle", Night = true, Seconds = 75f, Flags = new[] { 3, 2 }, Neutral = 1, Score = new[] { "80 tickets", "12 tickets" } };
        Eq("Battle  ·  Island  ·  Night", SpawnModel.Subtitle(p), "subtitle");
        Eq("Island  ·  Night", SpawnModel.ReadyLine(p), "get ready, night");
        Eq("Mountain Base  ·  Day  ·  Seen at 40 m", SpawnModel.ReadyLine(new PauseFacts { Map = "Mountain Base" }, "", "Seen at 40 m", null), "get ready, empty notes left out");
        Eq("Mountain Base  ·  Dusk", SpawnModel.ReadyLine(new PauseFacts { Map = "Mountain Base", Time = "Dusk" }), "get ready, time of day");
        Eq("EAGLE   80 tickets  ·  3 flags|RAVEN   12 tickets  ·  2 flags|1:15", string.Join("|", SpawnModel.Score(p)), "score strip");
        p.ListName = "Weekend"; p.ListIndex = 1; p.ListCount = 5; p.NextMap = "Desert";
        Eq("Battle  ·  Island  ·  Night  ·  Weekend, map 2 of 5, next: Desert", SpawnModel.Subtitle(p), "subtitle with map list");
        p.NextMap = null;
        Eq(true, SpawnModel.Subtitle(p).EndsWith("last map"), "last map in list");
        Eq("", string.Join("|", SpawnModel.Score(new PauseFacts { Flags = new[] { 0, 0 } })), "nothing known, empty strip");

        // Row chips and panel status.
        Func<SpawnFacts, string> chips = x => string.Join(",", SpawnModel.RowChips(x).Select(c => c.Key + (c.Value ? "!" : "")));
        Eq("Front line,2 vehicles", chips(new SpawnFacts { Owner = 0, PlayerTeam = 0, FrontLine = true, Vehicles = { "Jeep", "Tank" } }), "own front line chips");
        Eq("Safe", chips(new SpawnFacts { Owner = 0, PlayerTeam = 0 }), "rear base is safe");
        Eq("Contested!", chips(new SpawnFacts { Owner = 0, PlayerTeam = 0, Contested = true, FrontLine = true }), "contested replaces front line");
        Eq("Raven", chips(new SpawnFacts { Owner = 1, PlayerTeam = 0, Vehicles = { "Tank" } }), "enemy shows owner only");
        Eq("Contested!", chips(new SpawnFacts { Owner = -1, PlayerTeam = 0, Contested = true }), "contested neutral");
        Eq("Eagle owned  ·  front line", SpawnModel.Status(new SpawnFacts { Owner = 0, PlayerTeam = 0, FrontLine = true }), "panel status");
        Eq("Neutral  ·  can't deploy here", SpawnModel.Status(new SpawnFacts { Owner = -1, PlayerTeam = 0 }), "panel status neutral");
        Eq("2 Tanks|1 Jeep", string.Join("|", SpawnModel.VehicleGroups(new[] { "Tank", "Jeep", "Tank" })), "vehicle chips");

        // Deploy button and score pill.
        Eq("DEPLOY AT B", SpawnModel.Label("B", false), "deploy label");
        Eq("RESPAWN", SpawnModel.Label("B", true), "respawn while alive");
        Eq("DEPLOY", SpawnModel.Label(null, false), "no spawn yet");
        Eq("Frag ×3", SpawnModel.WithCount("Frag", 3), "grenade count");
        Eq("Smoke", SpawnModel.WithCount("Smoke", 1), "single grenade has no count");
        Eq("Red Base", SpawnModel.TitleCase("RED BASE"), "capital names become title case");
        Eq("Hill-Top (North)", SpawnModel.TitleCase("HILL-TOP (NORTH)"), "title case after - and (");
        Eq("McKinley Base", SpawnModel.TitleCase("McKinley Base"), "mixed case names kept");
        Eq("", SpawnModel.TitleCase(null), "null name");
        var pill = new PauseFacts { Short = new[] { "312", "288" } };
        Eq("EAGLE  312", SpawnModel.PillLeft(pill), "pill left");
        Eq("288  RAVEN", SpawnModel.PillRight(pill), "pill right");
        Eq("RAVEN", SpawnModel.PillRight(new PauseFacts()), "pill without score");

        // Layout.
        SpawnModel.Columns(16f / 9f, out float a, out float b);
        float M = SpawnModel.Margin, W = 1920f - 2f * M;
        Near(M + 0.25f * W, a * 1920f, "16:9 left column is 25% of the content");
        Near(M + 0.73f * W, b * 1920f, "16:9 map is 48% of the content");
        SpawnModel.Columns(21f / 9f, out float a2, out float b2); Eq(true, a2 < a, "21:9 margin is a smaller fraction");
        Near(0.48f, (b2 - a2) / (1f - 2f * M / (1080f * 21f / 9f)), "21:9 keeps the 48% share");
        var S = SpawnModel.Slot.Normal; var L = SpawnModel.Slot.Large; var H = SpawnModel.Slot.Half;
        var rows = SpawnModel.SlotLayout(new[] { S, S, S, L, H, H });
        Near(SpawnModel.RowH + SpawnModel.Gap, rows[1].Top, "row 2 top");
        Near(52f, SpawnModel.Margin, "page inset is the token (52)"); Near(8f, SpawnModel.Gap, "card gap is the token (8)"); Near(SpawnModel.HalfH, rows[4].Height, "half cells are shorter"); Near(SpawnModel.LargeH, rows[3].Height, "large row taller");
        Near(rows[4].Top, rows[5].Top, "grenade and binoculars share a row");
        Near(0.5f, rows[4].X1, "half cell left"); Near(0.5f, rows[5].X0, "half cell right");
        rows = SpawnModel.SlotLayout(new[] { S, H });
        Near(1f, rows[1].X1, "a lone half cell takes the full width");

        // Chip wrapping (selected-location vehicles).
        var cl = SpawnModel.ChipLines(new float[] { 60, 150, 80, 50, 130 }, 300, 6);
        Eq("0,0,1,1,1", string.Join(",", cl), "chips wrap onto a second line");
        Eq("0,1", string.Join(",", SpawnModel.ChipLines(new float[] { 400, 400 }, 300, 6)), "oversized chips get their own line");
        Eq("0,0", string.Join(",", SpawnModel.ChipLines(new float[] { 100, 100 }, 0, 6)), "unknown width keeps one line");

        // Zoom.
        Eq(1.5f, SpawnModel.ZoomStep(1f, 1), "zoom in");
        Eq(3f, SpawnModel.ZoomStep(3f, 1), "zoom in at max");
        Eq(1f, SpawnModel.ZoomStep(1f, -1), "zoom out at min");
        Eq(2f, SpawnModel.ZoomStep(3f, -1), "zoom out");
        Near(0f, SpawnModel.Shift(0.9f, 1f, 0.5f), "no shift at zoom 1");
        Near(-0.4f, SpawnModel.Shift(0.7f, 2f, 0.5f), "centre pivot, point 0.7 at 2x");
        Near(-0.5f, SpawnModel.Shift(1f, 2f, 0.5f), "edge clamped: right edge stays at view edge");
        Near(0.5f, SpawnModel.Shift(0f, 2f, 0.5f), "edge clamped: left edge");
        // With a pivot at 0 the shift still puts the centre point in the middle: q + (c-q)z + s = 0.5.
        float s = SpawnModel.Shift(0.6f, 2f, 0f); Near(0.5f, 0f + 0.6f * 2f + s, "pivot 0");

        Console.WriteLine("Spawn: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
