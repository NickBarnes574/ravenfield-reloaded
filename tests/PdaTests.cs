// PDA command view (PdaModel.cs) and fire support (FireSupportModel.cs) rules.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using F = RavenfieldController.FireSupportModel;
using M = RavenfieldController.PdaModel;

static class PdaTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL Pda " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static bool Near(float a, float b, float by) { return Math.Abs(a - b) <= by; }

    public static int Run()
    {
        // Raising it: the camera waits for the tablet, then ends exactly in the screen.
        Eq(0f, M.Dolly(M.RaiseSeconds), "starts after the raise"); Eq(1f, M.Dolly(M.OpenSeconds), "ends in the screen"); Eq(1f, M.Dolly(9f), "clamped");

        // Zoom and pan.
        Eq(true, M.Zoom(60f, 1f, 0.1f, 300f) < 60f, "right trigger zooms in"); Eq(true, M.Zoom(60f, -1f, 0.1f, 300f) > 60f, "left trigger zooms out");
        Eq(M.HalfMin, M.Zoom(20f, 1f, 5f, 300f), "closest"); Eq(300f, M.Zoom(290f, -1f, 5f, 300f), "widest");
        float back = M.Zoom(M.Zoom(60f, 1f, 0.2f, 300f), -1f, 0.2f, 300f); Eq(true, Near(back, 60f, 0.01f), "in and out again");
        Eq(80f, M.HalfMax(30f), "tiny map"); Eq(M.HalfMaxLimit, M.HalfMax(2000f), "huge map");
        Eq(true, Near(M.Height(60f) * (float)Math.Tan(15 * Math.PI / 180), 60f, 0.01f), "height fits the view");
        Eq(0f, M.Pan(0.05f, 0.05f, 1f, 60f, 0.1f).Length, "stick drift"); Eq(true, Near(M.Pan(1f, 0f, 1f, 60f, 0.1f).X, 60f * M.PanPerSecond, 0.01f), "full stick");
        Eq(true, M.Pan(0.5f, 0f, 1f, 60f, 0.1f).X < 0.5f * M.Pan(1f, 0f, 1f, 60f, 0.1f).X, "gentle in the middle");

        // Who: whole squad, then each soldier, around.
        Eq("1,2,0,2", string.Join(",", new[] { M.Cycle(0, 1, 2), M.Cycle(1, 1, 2), M.Cycle(2, 1, 2), M.Cycle(0, -1, 2) }.Select(x => x.ToString()).ToArray()), "cycle");
        Eq(0, M.Cycle(0, 1, 0), "nobody left");

        Eq(SquadTacticsModel.DefaultRadius, M.SurroundRadius(1f), "not dragged: usual ring"); Eq(SquadTacticsModel.MinRadius, M.SurroundRadius(6f), "never too tight"); Eq(40f, M.SurroundRadius(40f), "as drawn");
        Eq(true, M.NextLeg(true, 9f, 0f), "squad there"); Eq(false, M.NextLeg(false, 9f, 0f), "a soldier goes closer"); Eq(true, M.NextLeg(false, 90f, M.GiveUpSeconds), "can't get there");

        Eq(null, M.Block(true, false, true, false, false, null), "opens"); Eq("Radio operator down", M.Block(true, false, true, false, false, "Radio operator down"), "needs the radio");
        Eq(true, M.Block(false, false, true, false, false, null) != null, "switched off"); Eq(true, M.Block(true, true, true, false, false, null) != null, "co-op");
        Eq("On foot only", M.Block(true, false, true, true, false, null), "in a vehicle"); Eq(true, M.Block(true, false, false, false, false, null) != null, "dead");
        Eq(true, So01Settings.From(null).Pda, "default on"); Eq(false, So01Settings.From(new Dictionary<string, string> { { M.KOn, "0" } }).Pda, "can be off");

        // Budget.
        var d = FireSettings.From(null);
        Eq(false, d.On, "fire support is off by default"); Eq("1,2,1", string.Join(",", d.Calls.Select(x => x.ToString()).ToArray()), "default budget");
        var s = FireSettings.From(new Dictionary<string, string> { { FireSettings.KOn, "1" }, { FireSettings.KArtillery, "99" }, { FireSettings.KSmoke, "-3" }, { FireSettings.KStrike, "x" } });
        Eq("True 5,0,1", s.On + " " + string.Join(",", s.Calls.Select(x => x.ToString()).ToArray()), "never unlimited"); Eq(6, s.Total, "total");

        // Smoke line.
        Eq("0", string.Join(",", F.Canisters(0f).Select(x => x.ToString()).ToArray()), "a point is one canister");
        Eq(7, F.Canisters(500f).Count, "longest line"); Eq(F.SmokeMax, F.Canisters(500f).Last(), "ends at the limit");
        var line = F.Canisters(30f); Eq(true, line.Count == 5 && line[0] == 0f && Near(line[4], 30f, 0.01f), "both ends covered");
        Eq(true, Enumerable.Range(1, line.Count - 1).All(i => line[i] - line[i - 1] <= F.CanisterGap + 0.01f), "no holes");

        // Artillery stays in its circle, and a friendly outside the danger distance is outside every blast (7 m).
        var rng = new Random(3);
        Eq(true, Enumerable.Range(0, 500).All(i => F.Scatter(rng.NextDouble(), rng.NextDouble()).Length <= F.Spread + 0.01f), "scatter"); Eq(true, F.DangerArtillery > F.Spread + 7f, "danger distance");

        // The bomb: fall time, and steering lands it on the spot even when the target moves.
        Eq(true, Near(F.FallTime(4.905f, 0f, 9.81f), 1f, 0.001f), "falls 4.9 m in a second"); Eq(0f, F.FallTime(-1f, 0f, 9.81f), "already there");
        Eq(F.SteerMax, (float)Math.Round(F.Steer(1000f, 0f, 1f).Length, 2), "limited turn"); Eq(true, F.Steer(5f, 5f, 0f).Length <= F.SteerMax, "no time left");
        float x0 = -500f, y0 = 165f, vy = -4f, tx = 0f, t0 = 0f;
        while (y0 > 0f && t0 < 20f) { const float dt = 1f / 60f; tx = t0 * 3f; x0 += F.Steer(tx - x0, 0f, F.FallTime(y0, vy, 9.81f)).X * dt; vy -= 9.81f * dt; y0 += vy * dt; t0 += dt; }
        Eq(true, Math.Abs(tx - x0) < 1.5f, "hits a moving target (" + (tx - x0).ToString("0.0") + " m off)"); Eq(true, Math.Abs(F.ReleaseAt + t0 - F.PlaneOver) < 1.5f, "lands as the plane passes (" + t0.ToString("0.0") + " s)");

        // Who may call what.
        Eq(null, F.Problem(FireKind.Artillery, true, 1, null, true, true, false, false), "artillery from the PDA"); Eq(true, F.Problem(FireKind.Strike, true, 1, null, true, true, false, false) != null, "a strike needs the laser");
        Eq(null, F.Problem(FireKind.Strike, true, 1, null, true, true, false, true), "with the laser"); Eq("None left", F.Problem(FireKind.Smoke, true, 0, null, true, true, false, false), "used up");
        Eq("no radio", F.Problem(FireKind.Smoke, true, 1, "no radio", true, true, false, false), "needs the radio"); Eq(true, F.Problem(FireKind.Smoke, true, 1, null, false, true, false, false) != null, "no ground");
        Eq("True,False,True", string.Join(",", new[] { F.Combat(FireKind.Artillery), F.Combat(FireKind.Smoke), F.Combat(FireKind.Strike) }.Select(x => x.ToString()).ToArray()), "smoke keeps a stealth win possible");

        // Scan lines sit on whole pixels, and the band starts and ends out of sight.
        Eq("2,2,4,4,6,8", string.Join(",", new[] { 480, 720, 1080, 1200, 1600, 2160 }.Select(h => PdaModel.ScanPeriod(h).ToString()).ToArray()), "scan line period");
        Eq(true, Near(PdaModel.BandTop(0f), -PdaModel.BandHeight, 0.001f) && PdaModel.BandTop(PdaModel.BandSeconds * 0.999f) > 0.99f, "band rolls off the screen");

        Console.WriteLine("Pda: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
