// PDA command view (PdaModel.cs) and fire support (FireSupportModel.cs) rules.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using F = RavenfieldController.FireSupportModel;
using C = RavenfieldController.PdaFrameModel;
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

        // The casing: the picture's sizes are the code's, the map stays large and the crosshair in the middle of it.
        string art = System.IO.File.ReadAllText("tools/gen_pda.py");
        Eq(true, art.Contains("SIDE, TOP, BOTTOM, SCREEN_R, OUTER_R = " + C.Side + ", " + C.Top + ", " + C.Bottom + ", 10, " + C.OuterRadius) && art.Contains("CAP = 1920, 1080, " + C.Cap), "same sizes as the picture");
        Eq(true, C.MapShare(1920f, 1080f) > 0.86f && C.MapShare(1728f, 1080f) > 0.85f && C.MapShare(2520f, 1080f) > 0.87f, "the map keeps the screen");
        Eq(true, Math.Abs(C.Top + C.Status - C.Bottom) <= 6f, "crosshair in the middle"); Eq(true, 2f * C.Cap < 1440f, "fits 4:3");
        Eq(0f, C.Open(0f) + C.Backlight(C.DarkSeconds), "off at first"); Eq(2f, C.Open(C.OnSeconds) + C.Backlight(C.OnSeconds), "on"); Eq(true, C.OnSeconds < M.OpenSeconds, "on before the camera is there");
        bool faint = true; for (int i = 0; i <= 20; i++) for (int j = 0; j <= 20; j++) { float g = C.Glare(i / 20f, j / 20f); if (g < 0f || g > C.GlareMax) faint = false; }
        Eq(true, faint, "the reflection never hides the map");
        Eq("4,3,1,1", string.Join(",", new[] { C.Bars(10f, 500f), C.Bars(130f, 500f), C.Bars(499f, 500f), C.Bars(900f, 500f) }.Select(x => x.ToString()).ToArray()), "signal bars");
        Eq("5,10,50,100", string.Join(",", new[] { 18f, 60f, 200f, 550f }.Select(x => C.ScaleMeters(x).ToString()).ToArray()), "round scale");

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

        // Budget: per type and for the whole mission.
        var d = FireSettings.From(null);
        Eq(false, d.On, "fire support is off by default"); Eq("1,2,1,1,1,1,1,1,1,1,1", string.Join(",", d.Calls.Select(x => x.ToString()).ToArray()), "default budget"); Eq(6, d.Total, "but six calls in all");
        var s = FireSettings.From(new Dictionary<string, string> { { FireSettings.KOn, "1" }, { "x:fs01.arty", "99" }, { "x:fs01.smoke", "-3" }, { "x:fs01.strike", "x" }, { "x:fs01.missile", "2" }, { FireSettings.KMax, "999" } });
        Eq("True 5,0,1,2", s.On + " " + s.Calls[0] + "," + s.Calls[1] + "," + s.Calls[2] + "," + s.Calls[(int)FireKind.Missile], "never unlimited"); Eq(FireSettings.MaxLimit, s.Limit, "nor in all"); Eq(15, s.Total, "no more than the types add up to");
        Eq(1, FireSettings.From(new Dictionary<string, string> { { FireSettings.KMax, "0" } }).Limit, "at least one call");

        // Every type: its own key, word and icon, and a friendly outside the danger distance is outside every blast.
        Eq(FireSettings.Kinds.Length + 2, FireSettings.Keys.Distinct().Count(), "own keys");
        Eq(FireSettings.Kinds.Length, FireSettings.Kinds.Select(F.Word).Distinct().Count(), "own words"); Eq(FireSettings.Kinds.Length, FireSettings.Kinds.Select(F.Icon).Distinct().Count(), "own icons");
        foreach (var k in FireSettings.Kinds)
        {
            var spec = F.Spec(k);
            Eq(false, F.Word(k).Contains(" "), k + " has one word on the ring"); Eq(true, F.Detail(k).Length <= 85, k + " fits the plate");
            Eq(true, spec.Delay > 0f, k + " takes time");
            if (k != FireKind.Smoke && k != FireKind.DoorGuns) Eq(true, spec.Danger > spec.Spread + spec.Blast, k + " danger distance");
        }
        foreach (FireGroup g in Enum.GetValues(typeof(FireGroup))) { int n = FireSettings.Kinds.Count(k => F.Spec(k).Group == g); Eq(true, n >= 2 && n <= 8, g + " fits a ring"); }
        Eq("Artillery,Smoke,Strike,Missile,Buster", string.Join(",", FireSettings.Kinds.Where(k => !F.Spec(k).Mod).Select(k => k.ToString()).ToArray()), "what works without the Workshop mod");

        // Strafing run: the strip, and the heading that spares your side.
        Eq(true, Near(F.FromStrip(0f, 30f, 0), 30f, 0.01f), "beside the strip"); Eq(0f, F.FromStrip(100f, 0f, 0), "on it"); Eq(true, Near(F.FromStrip(230f, 0f, 0), 100f, 0.01f), "past its end"); Eq(true, Near(F.FromStrip(-270f, 0f, 0), 100f, 0.01f), "before its start");
        float near; double run1 = F.StrafeHeading(new[] { new V2(0f, -120f), new V2(8f, -118f) }, out near);
        Eq(true, near > 110f && Math.Abs(Math.Sin(run1)) < 0.3, "runs across, not over you (" + near.ToString("0") + " m)");
        F.StrafeHeading(new[] { new V2(5f, 5f) }, out near); Eq(true, near < F.Danger(FireKind.Strafe), "nothing helps when you stand on the point");
        F.StrafeHeading(new V2[0], out near); Eq(true, near > 1000f, "nobody around");

        // Bunker buster: floors under the roof.
        Eq("1,2", string.Join(",", F.Rooms(new[] { 10f, 6.8f, 3.5f, 3.2f }).Select(x => x.ToString()).ToArray()), "two floors, not the slab under the last");
        Eq(0, F.Rooms(new[] { 5f }).Count, "open ground"); Eq(0, F.Rooms(new[] { 5f, 4f }).Count, "a crate"); Eq(1, F.Rooms(new[] { 0f, -5f, -30f }).Count, "a bunker, no deeper than it reaches");
        Eq(F.MaxFloors, F.Rooms(Enumerable.Range(0, 9).Select(i => -1.8f * i).ToArray()).Count, "at most five");
        Eq(true, F.RoomHit(0f) > 300f && F.RoomHit(8f) >= 100f && F.RoomHit(F.RoomBlast) == 0f, "kills in the room"); Eq(true, F.Danger(FireKind.Buster) > F.RoomBlast, "and not outside the danger distance");
        Eq(true, F.Wreck(FireKind.Buster) > 0f && F.Wreck(FireKind.Missile) > F.Wreck(FireKind.Buster) && F.Wreck(FireKind.Artillery) == 0f, "only the missile and the buster destroy what they hit outright");
        Eq(true, F.Wreck(FireKind.Buster) < F.Spec(FireKind.Buster).Blast && F.Spec(FireKind.Buster).Blast < F.Danger(FireKind.Buster), "buster: hull reach, blast, danger distance");
        Eq(0f, F.Shake(500f), "far away: no shake"); Eq(true, F.Shake(50f) > F.Shake(200f), "closer shakes more"); Eq(true, F.MissileRange / F.MissileSpeed < F.Spec(FireKind.Buster).Delay, "flight fits the delay");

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
        Eq(null, F.Problem(FireKind.Artillery, true, 1, 5, null, true, true, false, false), "artillery from the PDA"); Eq(true, F.Problem(FireKind.Strike, true, 1, 5, null, true, true, false, false) != null, "a strike needs the laser");
        Eq(null, F.Problem(FireKind.Strike, true, 1, 5, null, true, true, false, true), "with the laser"); Eq("None left", F.Problem(FireKind.Smoke, true, 0, 5, null, true, true, false, false), "used up");
        Eq("no radio", F.Problem(FireKind.Smoke, true, 1, 5, "no radio", true, true, false, false), "needs the radio"); Eq(true, F.Problem(FireKind.Smoke, true, 1, 5, null, false, true, false, false) != null, "no ground");
        Eq("No calls left in this mission", F.Problem(FireKind.Missile, true, 1, 0, null, true, true, false, false), "mission limit"); Eq(F.NeedsMod, F.Problem(FireKind.Gunship, true, 1, 5, null, true, false, false, false), "says which mod it needs"); Eq(null, F.Problem(FireKind.Missile, true, 1, 5, null, true, true, false, false), "a missile from the PDA");
        Eq("True,False,True", string.Join(",", new[] { F.Combat(FireKind.Artillery), F.Combat(FireKind.Smoke), F.Combat(FireKind.Strike) }.Select(x => x.ToString()).ToArray()), "smoke keeps a stealth win possible");

        // Scan lines sit on whole pixels, and the band starts and ends out of sight.
        Eq("2,2,4,4,6,8", string.Join(",", new[] { 480, 720, 1080, 1200, 1600, 2160 }.Select(h => PdaModel.ScanPeriod(h).ToString()).ToArray()), "scan line period");
        Eq(true, Near(PdaModel.BandTop(0f), -PdaModel.BandHeight, 0.001f) && PdaModel.BandTop(PdaModel.BandSeconds * 0.999f) > 0.99f, "band rolls off the screen");

        // The beacon.
        Eq("500,320,240", string.Join(",", new[] { 971f, 400f, 200f }.Select(h => BeaconModel.Range(h).ToString("0")).ToArray()), "beacon range by map size");
        Eq(971f, BeaconModel.MapHalf(971f, 800f, 60f, 700f), "orthographic minimap"); Eq(1000f, (float)Math.Round(BeaconModel.MapHalf(0f, 1732.05f, 60f, 740f)), "perspective minimap");
        Eq(740f, BeaconModel.MapHalf(0f, 0f, 0f, 740f), "at least as far as the flags"); Eq(400f, BeaconModel.MapHalf(0f, 0f, 0f, 0f), "nothing known");
        Eq(BeaconAct.SetUp, BeaconModel.Act(BeaconState.Carried, 40f, 0f), "operator close enough"); Eq(BeaconAct.OperatorFar, BeaconModel.Act(BeaconState.Carried, 41f, 0f), "operator away");
        Eq(BeaconAct.PickUp, BeaconModel.Act(BeaconState.Linking, 999f, 4f), "pick up needs no operator"); Eq(BeaconAct.TooFar, BeaconModel.Act(BeaconState.Online, 0f, 6f), "walk to it");
        Eq(true, BeaconModel.Block(BeaconState.Carried, 0f, 250f, "hold P").Contains("hold P"), "says how"); Eq(true, BeaconModel.Block(BeaconState.Linking, 0f, 250f, "") != null, "linking");
        Eq(null, BeaconModel.Block(BeaconState.Online, 250f, 250f, ""), "in range"); Eq("The beacon is 251 m away, it reaches 250 m", BeaconModel.Block(BeaconState.Online, 250.4f, 250f, ""), "out of range");
        Eq(null, BeaconModel.Reach(BeaconState.Online, true, 250f, 250f), "lands in range"); Eq(true, BeaconModel.Reach(BeaconState.Online, true, 260f, 250f) != null, "too far"); Eq(true, BeaconModel.Reach(BeaconState.Carried, true, 0f, 250f) != null, "no beacon, no call");
        Eq(true, BeaconModel.AtHand(2.5f, -1f, 60f), "next to it"); Eq(false, BeaconModel.AtHand(2.6f, 0f, 0f), "too far to use"); Eq(false, BeaconModel.AtHand(2f, 0f, 61f), "looking away");
        Eq(true, BeaconModel.AtHand(0.5f, 0f, 170f), "standing on it"); Eq(false, BeaconModel.AtHand(1f, 2.1f, 0f), "a floor below");
        var grab = new BeaconGrab(); Eq(false, grab.Update(false, true), "pressed elsewhere"); Eq(false, grab.Update(true, true), "that press doesn't count"); Eq(false, grab.Update(true, false), "let go");
        Eq(true, grab.Update(true, true), "a new press picks it up"); Eq(true, grab.Spent && !grab.Update(true, true), "once"); Eq(false, grab.Update(false, false) || grab.Spent, "free again");
        var kept = BeaconModel.Keep(new V2(300f, 400f), 250f); Eq(true, Near(kept.X, 150f, 0.01f) && Near(kept.Y, 200f, 0.01f) && BeaconModel.Keep(new V2(3f, 4f), 250f).X == 3f, "view stays in the circle");

        Console.WriteLine("Pda: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
