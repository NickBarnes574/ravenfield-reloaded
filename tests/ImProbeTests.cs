// IM-01 probe verdicts (ImProbeModel).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

internal static class ImProbeTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want '" + want + "', got '" + got + "'"); }
    }

    static ImFlight Flight(bool landing, float flat, float height, float speed)
    {
        var f = new ImFlight { Heli = "H", Landing = landing, Closest = 12f };
        for (int i = 0; i < 60; i++) f.Samples.Add(new ImFlightSample { T = i * 0.5f, Flat = flat, Height = height, Speed = speed });
        return f;
    }

    public static int Run()
    {
        // Cost per frame.
        var c = new ImCost("x");
        c.Add(1.0); c.Add(2.0); c.EndFrame(); c.EndFrame();
        Eq("1.5", c.AvgMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), "average counts idle frames");
        Eq("3", c.MaxMs.ToString("0"), "calls in one frame add up");
        Eq("1", c.CallsPerFrame.ToString("0"), "calls per frame");
        c.Clear(); Eq("0", c.AvgMs.ToString("0"), "cleared");

        // Guns: one per flag first.
        Eq("0:0 2:0 0:1", string.Join(" ", ImProbeModel.PickGuns(new[] { 3, 0, 1 }, 3).Select(k => k.Key + ":" + k.Value).ToArray()), "round robin");
        Eq("4", ImProbeModel.PickGuns(new[] { 3, 0, 1 }, 30).Count.ToString(), "all guns when few");
        Eq("0", ImProbeModel.PickGuns(new int[0], 30).Count.ToString(), "no flags");
        Func<bool, ImGunRun> good = walked => new ImGunRun { Walked = walked, Placed = true, Stayed = true, GotOut = true };
        Eq("OK on foot", ImProbeModel.GunVerdict(good(true)), "walked");
        Eq("OK only when placed", ImProbeModel.GunVerdict(good(false)), "placed");
        Eq("alerted while seated", ImProbeModel.GunVerdict(new ImGunRun { Placed = true, Stayed = true, GotOut = true, Alerted = true }), "alerted");
        Eq("can't be used", ImProbeModel.GunVerdict(new ImGunRun()), "locked gun");
        Eq("interrupted", ImProbeModel.GunVerdict(new ImGunRun { Interrupted = true }), "died");
        var guns = Enumerable.Range(0, 10).Select(i => good(i < 8)).ToList();
        Eq("True", ImProbeModel.GunSummary(guns).StartsWith("P1 guns: PASS on foot").ToString(), "8 of 10 on foot passes");
        guns[0] = good(false);
        Eq("True", ImProbeModel.GunSummary(guns).StartsWith("P1 guns: PASS only when placed").ToString(), "7 of 10 on foot");
        guns.Add(new ImGunRun { Interrupted = true });
        Eq("True", ImProbeModel.GunSummary(guns).Contains("10 tested").ToString(), "interrupted runs don't count");
        Eq("P1 guns: NO DATA", ImProbeModel.GunSummary(new List<ImGunRun>()), "nothing tested");

        // Withdrawal.
        var w = new ImWithdrawRun { WorstCreateMs = 3f, WorstRemoveMs = 1f };
        Eq("", ImProbeModel.WithdrawProblem(w) ?? "", "clean");
        w.AlertBefore = 2; w.AlertAfter = 1; Eq("", ImProbeModel.WithdrawProblem(w) ?? "", "a squad calming down is fine");
        w.KillsAfter = 1; Eq("kill count 0 to 1", ImProbeModel.WithdrawProblem(w), "counted as a kill");
        Eq("creating one soldier took 9.0 ms", ImProbeModel.WithdrawProblem(new ImWithdrawRun { WorstCreateMs = 9f }), "hitch");
        Eq("True", ImProbeModel.WithdrawSummary(new[] { w }).Contains("FAIL").ToString(), "summary fails");

        // Landings.
        var f = Flight(true, 1f, 2f, 0f); f.NativeLanded = true; Eq("landed", ImProbeModel.FlightVerdict(f), "native landing");
        f.Flipped = true; Eq("False landed (flipped on the way)", ImProbeModel.FlightOk(f) + " " + ImProbeModel.FlightVerdict(f), "a flip isn't a clean landing");
        Eq("on the ground, but the game never reported it", ImProbeModel.FlightVerdict(Flight(true, 1f, 2f, 0f)), "settled");
        Eq("True", ImProbeModel.FlightOk(Flight(true, 1f, 2f, 0f)).ToString(), "settled counts as landed");
        Eq("drifts around the spot, never holds it", ImProbeModel.FlightVerdict(Flight(true, 12f, 15f, 6f)), "drift");
        Eq("holds the spot but doesn't come down", ImProbeModel.FlightVerdict(Flight(true, 2f, 20f, 0f)), "hover");
        Eq("never reached the landing stage, closest 12 m", ImProbeModel.FlightVerdict(Flight(false, 80f, 40f, 3f)), "never close");
        f = Flight(true, 1f, 2f, 0f); f.Lost = true; Eq("helicopter lost", ImProbeModel.FlightVerdict(f), "lost");
        Eq("False", ImProbeModel.Settled(new List<ImFlightSample> { new ImFlightSample { T = 1f } }).ToString(), "one sample isn't settled");
        var ten = Enumerable.Range(0, 10).Select(i => Flight(true, i == 0 ? 12f : 1f, 2f, i == 0 ? 6f : 0f)).ToList();
        Eq("True", ImProbeModel.FlightSummary(ten)[0].Contains("PASS, 9 of 10").ToString(), "9 of 10 passes");
        Eq("True", ImProbeModel.FlightSummary(ten.Take(4).ToList())[0].Contains("TOO FEW").ToString(), "four flights prove nothing");
        var dry = new ImShoreRun { People = 4, Ashore = 4, Reached = true }; var wet = new ImShoreRun { People = 4, Ashore = 3, Reached = true };
        Eq("True,True,True,True", string.Join(",", new[] { ImProbeModel.ShoreSummary(new List<ImShoreRun>(), 0).Contains("none"), ImProbeModel.ShoreSummary(new List<ImShoreRun>(), 2).Contains("NO DATA"),
            ImProbeModel.ShoreSummary(Enumerable.Repeat(dry, 5).ToList(), 2).Contains("PASS"), ImProbeModel.ShoreSummary(new List<ImShoreRun> { dry, dry, dry, dry, wet }, 2).Contains("FAIL") }.Select(x => x.ToString()).ToArray()), "boats must put everybody ashore");
        Eq("0 1 0 1", string.Join(" ", ImProbeModel.FlightOrder(2, 2).Select(i => i.ToString()).ToArray()), "helicopters in turn");

        Console.WriteLine("ImProbeTests: " + run + " run, " + failed + " failed");
        return failed;
    }
}
