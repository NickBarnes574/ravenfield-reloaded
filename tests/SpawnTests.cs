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
    static void Near(float want, float got, string what) => Eq(true, Math.Abs(want - got) < 1e-4f, what + " (" + got + ")");

    public static int Run()
    {
        // Letters: left to right, ties top first.
        var l = SpawnModel.Letters(new[] { 0.8f, 0.1f, 0.5f, 0.5f }, new[] { 0.5f, 0.5f, 0.2f, 0.9f });
        Eq("D,A,C,B", string.Join(",", l), "letters left to right, top first on ties");
        var many = SpawnModel.Letters(Enumerable.Range(0, 28).Select(i => (float)i).ToList(), Enumerable.Repeat(0f, 28).ToList());
        Eq("Z", many[25], "26th letter");
        Eq("27", many[26], "past Z uses numbers");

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
        Eq("EAGLE   80 tickets  ·  3 flags|RAVEN   12 tickets  ·  2 flags|1:15", string.Join("|", SpawnModel.Score(p)), "score strip");
        p.ListName = "Weekend"; p.ListIndex = 1; p.ListCount = 5; p.NextMap = "Desert";
        Eq("Battle  ·  Island  ·  Night  ·  Weekend, map 2 of 5, next: Desert", SpawnModel.Subtitle(p), "subtitle with map list");
        p.NextMap = null;
        Eq(true, SpawnModel.Subtitle(p).EndsWith("last map"), "last map in list");
        Eq("", string.Join("|", SpawnModel.Score(new PauseFacts { Flags = new[] { 0, 0 } })), "nothing known, empty strip");

        // Deploy bar.
        Eq("AT  B  ·  FARM", SpawnModel.Target("B", "Farm", false), "deploy target");
        Eq("", SpawnModel.Target("B", "Farm", true), "no target while alive (respawn)");
        Eq("", SpawnModel.Target(null, "Farm", false), "no target without a spawn");

        // Layout.
        SpawnModel.Columns(16f / 9f, out float a, out float b); Eq("0.27,0.71", a + "," + b, "16:9 columns");
        SpawnModel.Columns(21f / 9f, out a, out b); Eq(true, b - a > 0.5f, "21:9 map gets more width");
        SpawnModel.Columns(16f / 10f, out a, out b); Eq(true, a >= 0.27f && b <= 0.71f, "16:10 side columns at least as wide");
        var rows = SpawnModel.SlotRows(new[] { false, false, false, true });
        Near(0.2f, rows[1].Key, "row 2 top"); Near(0.6f, rows[3].Key, "large row top"); Near(1f, rows[3].Value, "large row fills to bottom");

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
