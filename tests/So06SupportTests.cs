// SO-06 support flares (So06SupportModel.cs + the So01Settings SO-06 keys): settings, limits, what a flare calls,
// failures and double calls, SO-07 weights, landing spots, vehicle starts, radio lines.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.So06SupportModel;

static class So06SupportTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL So06 " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool c, string what) { Eq("True", c.ToString(), what); }

    static List<So06Call> Many(string[] eligible, bool native, int density, Func<string, float> w, string last, int slots, int n)
    {
        var rng = new Random(7);
        return Enumerable.Range(0, n).Select(i => M.Pick(eligible, native, density, w, last, slots, rng)).ToList();
    }
    static float Share(List<So06Call> l, Func<So06Call, bool> f) { return l.Count(f) / (float)l.Count; }

    public static int Run()
    {
        // Settings: on by default in Enhanced, "0" = off, own keys.
        var s = So01Settings.From(null);
        True(s.FlareParas && s.FlareVehicles && s.FlareAir, "default on");
        s = So01Settings.From(new Dictionary<string, string> { { So01Settings.KMission, "1" }, { So01Settings.KFlareVehicles, "0" } });
        True(s.FlareParas && !s.FlareVehicles && s.FlareAir, "vehicles off only");
        True(s.ToString().Contains("flares paras on vehicles off air on"), "summary");
        True(So01Settings.So06Keys.Length == 3 && So01Settings.So06Keys.All(k => k.StartsWith("x:so06.")), "keys");

        // Colors: red is the native flare; the others all differ and are named in their radio line.
        True(M.FlareColor(M.Patrols) == null, "red = native");
        Eq("4", new[] { M.Patrols, M.Paras, M.Vehicle, M.Air }.Select(M.ColorName).Distinct().Count().ToString(), "four colors");
        foreach (var k in M.Specials)
        {
            True(M.FlareColor(k) != null && M.FlareColor(k).Length == 3, k + " color");
            True(M.Line(k, true).ToLower().Contains(M.ColorName(k)) && M.Line(k, false).ToLower().Contains(M.ColorName(k)), k + " line names its color");
        }
        True(M.Line(M.Patrols, true) == null, "red keeps the game's own lines");

        // Limits.
        True(M.Problem(M.Paras, 0, true, 0, 0, 0, false) == null, "Light has paratroopers");
        Eq("Standard or Heavy only", M.Problem(M.Vehicle, 0, true, 0, 0, 0, false), "no vehicle on Light");
        Eq("Standard or Heavy only", M.Problem(M.Air, 0, true, 0, 0, 5, false), "extra calls never unlock a kind");
        Eq("off in Advanced", M.Problem(M.Paras, 2, false, 0, 0, 0, false), "off");
        Eq("exfil called", M.Problem(M.Paras, 2, true, 0, 0, 0, true), "no call after exfil");
        True(M.Problem(M.Paras, 1, true, 1, 1, 0, false) != null, "one paratrooper drop on Standard");
        True(M.Problem(M.Paras, 1, true, 1, 1, 1, false) == null, "an extra call allows another");
        True(M.Problem(M.Vehicle, 2, true, 1, 4, 0, false).Contains("4 calls"), "Heavy: 4 calls");
        for (int d = 0; d < 3; d++) True(M.Specials.All(k => M.KindMax(k, d) == 0 || M.Bots(k, d) <= M.Budget(d, 0)), "each kind fits the budget at density " + d);
        True(M.Budget(1, 2) == M.Budget(1, 0) + 2 * M.ExtraCallBudget && M.Budget(1, -3) == M.Budget(1, 0), "budget per extra call");

        // What a flare calls.
        var all = M.Specials;
        var l = Many(all, true, 2, null, null, 4, 4000);
        foreach (var k in new[] { M.Patrols, M.Paras, M.Vehicle, M.Air }) True(Share(l, c => c.Kinds[0] == k) > 0.1f, "Heavy calls " + k + " sometimes");
        True(l.All(c => c.Kinds.Count <= 2 && c.Kinds.Distinct().Count() == c.Kinds.Count), "one or two different kinds");
        float dbl = Share(l.Where(c => c.Kinds[0] != M.Patrols).ToList(), c => c.Kinds.Count == 2);
        True(dbl > 0.16f && dbl < 0.24f, "about 20% double on Heavy (" + dbl + ")");
        True(l.All(c => !c.Fails || c.Kinds.Count == 1), "a double call never fails");
        True(l.All(c => c.Kinds[0] != M.Patrols || !c.Fails), "red never fails");
        True(l.Any(c => c.Fails), "some fail");
        True(Many(all, true, 0, null, null, 1, 500).All(c => c.Kinds.Count == 1), "Light: no double");
        True(Many(all, true, 2, null, null, 1, 2000).All(c => c.Kinds.Count(k => k != M.Patrols) <= 1), "one call left: never two specials");
        True(Many(all, true, 2, null, null, 0, 200).All(c => c.Kinds[0] == M.Patrols), "no calls left: red");
        True(Many(new string[0], true, 2, null, null, 4, 50).All(c => c.Kinds[0] == M.Patrols), "nothing possible: red");
        True(Many(new string[0], false, 2, null, null, 4, 50).All(c => c == null), "a patrol fires nothing then");
        True(Many(all, false, 2, null, null, 1, 500).All(c => c.Kinds[0] != M.Patrols), "a patrol never fires a red flare");
        True(Share(Many(all, true, 2, null, M.Paras, 4, 4000), c => c.Kinds[0] == M.Paras) < 0.6f * Share(l, c => c.Kinds[0] == M.Paras), "the last kind is less likely");

        // SO-07 weights: 0 = never, a style can dominate, junk is ignored.
        True(Many(all, true, 2, k => k == M.Air ? 0f : 1f, null, 4, 1000).All(c => !c.Kinds.Contains(M.Air)), "weight 0 = never");
        True(Share(Many(all, true, 2, k => k == M.Paras ? 6f : 1f, null, 4, 2000), c => c.Kinds[0] == M.Paras) > 0.6f, "airborne style");
        True(Many(all, true, 2, k => 0f, null, 4, 50).All(c => c.Kinds[0] == M.Patrols), "all zero: native red");
        True(Many(all, true, 2, k => float.NaN, null, 4, 50).All(c => c.Kinds[0] == M.Patrols), "NaN weights are 0");
        var rngA = new Random(3); var rngB = new Random(3);
        Eq(M.Pick(all, true, 2, null, null, 4, rngA).ToString(), M.Pick(all, true, 2, null, null, 4, rngB).ToString(), "same seed, same call");

        // Timing.
        var r = new Random(1);
        for (int i = 0; i < 50; i++) { float w = M.WindUp(r); if (w < M.WindUpMin || w > M.WindUpMax) True(false, "wind-up in range"); }
        Eq("120", M.Cooldown(1f).ToString("0"), "native cooldown");
        Eq("60", M.Cooldown(0.5f).ToString("0"), "faster");
        Eq("30", M.Cooldown(0f).ToString("0"), "never under 30 s");
        Eq("120", M.Cooldown(float.NaN).ToString("0"), "junk scale = native");

        // Landing spots.
        for (int i = 0; i < 100; i++) { float d = M.Ground(M.DropCandidate(new[] { 10f, 0f, -5f }, r), new[] { 10f, 0f, -5f }); if (d < M.DropMin - 0.1f || d > M.DropMax + 0.1f) True(false, "ring"); }
        True(M.DropProblem(1f, false, 0f, 0f, 60f, 500f, 300f) == null, "open ground is fine");
        Eq("no walkable ground", M.DropProblem(-1f, false, 0f, 0f, 60f, 500f, 300f), "unknown navmesh");
        Eq("water", M.DropProblem(1f, true, 0f, 0f, 60f, 500f, 300f), "water");
        Eq("under a roof", M.DropProblem(1f, false, 9f, 0f, 60f, 500f, 300f), "roof");
        Eq("high ground under the jump line", M.DropProblem(1f, false, 0f, 30f, 60f, 500f, 300f), "hill");
        Eq("too close to the player", M.DropProblem(1f, false, 0f, 0f, 10f, 500f, 300f), "never on top of you");
        Eq("first minute near insertion", M.DropProblem(1f, false, 0f, 0f, 60f, 100f, 30f), "insertion");

        // Vehicle starts.
        Eq("2", M.VehicleStart(new[] { 100f, 650f, 300f, 900f }, new bool[4]).ToString(), "closest to the ideal distance");
        Eq("1", M.VehicleStart(new[] { 100f, 650f, 300f, 900f }, new[] { false, false, true, false }).ToString(), "next best when blocked");
        Eq("-1", M.VehicleStart(new[] { 100f, 900f }, new bool[2]).ToString(), "none in range");

        Console.WriteLine("So06SupportTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
