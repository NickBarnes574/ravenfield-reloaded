// SO-08 enemy convoy (So08ConvoyModel.cs): gating, chance, reachable flags, the loop, path length and position, vehicle choice,
// room under the defender cap, state changes, objective texts.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class So08ConvoyTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool b, string what) { Eq("True", b.ToString(), what); }

    static So01Settings Set(int density) { return new So01Settings { Enhanced = true, Density = density }; }
    static So01Flag F(int i, float ins, bool scen = false, bool active = true) { return new So01Flag { Index = i, Name = "F" + i, DistInsertion = ins, IsScenario = scen, Active = active }; }
    static So08Vehicle Car(string name, string slot, bool armored = false, bool armed = false, int seats = 4) { return new So08Vehicle { Name = name, Slot = slot, Armored = armored, Armed = armed, Seats = seats }; }
    static float[] P(float x, float z) { return new[] { x, 0f, z }; }

    static So08Stop S(string n, float x, float z, uint area, bool start) { return new So08Stop { Name = n, Pos = P(x, z), Area = area, Start = start }; }
    static string Names(List<So08Stop> l) { return string.Join(">", l.Select(x => x.Name).ToArray()); }
    static string Step(So08State now, bool gone, bool ours, bool crew, bool departed, float to, bool halts, bool over)
    {
        bool passed;
        var s = So08ConvoyModel.Next(now, gone, ours, crew, departed, to, halts, over, out passed);
        return s + (passed ? " passed" : "");
    }
    static float Side(float[] a, float[] b, float[] c) { return (b[0] - a[0]) * (c[2] - a[2]) - (b[2] - a[2]) * (c[0] - a[0]); }
    static bool Crosses(List<So08Stop> l)
    {
        int n = l.Count;
        for (int i = 0; i < n; i++)
            for (int k = i + 2; k < n; k++)
            {
                if ((k + 1) % n == i) continue;
                float[] a = l[i].Pos, b = l[i + 1].Pos, c = l[k].Pos, d = l[(k + 1) % n].Pos;
                if (Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f) return true;
            }
        return false;
    }

    public static int Run()
    {
        // Setting.
        True(So01Settings.From(new Dictionary<string, string>()).Convoy, "default on");
        True(!So01Settings.From(new Dictionary<string, string> { { So01Settings.KConvoy, "0" } }).Convoy, "key off");
        Eq("Mission is Native", So08ConvoyModel.Problem(new So01Settings { Density = 1 }, false, false), "native");
        Eq("off in Advanced", So08ConvoyModel.Problem(new So01Settings { Enhanced = true, Density = 1, Convoy = false }, false, false), "off");
        Eq("not available in co-op yet", So08ConvoyModel.Problem(Set(1), false, true), "co-op");
        Eq("Standard or Heavy density only", So08ConvoyModel.Problem(Set(0), false, false), "light");
        Eq("tiny map", So08ConvoyModel.Problem(Set(2), true, false), "tiny");
        True(So08ConvoyModel.Problem(Set(1), false, false) == null, "standard ok");

        // Chance.
        True(So08ConvoyModel.Chance(1, 1f) > 0.5f && So08ConvoyModel.Chance(1, 1f) < So08ConvoyModel.Chance(2, 1f), "heavier density, more likely");
        Eq("1", So08ConvoyModel.Chance(2, 5f).ToString(), "clamped at 1");
        Eq("0", So08ConvoyModel.Chance(2, 0f).ToString(), "style can rule it out");

        True(So08ConvoyModel.Chance(1, So07ThreatModel.ConvoyWeight(EnemyStyle.Armored)) > So08ConvoyModel.Chance(1, So07ThreatModel.ConvoyWeight(EnemyStyle.Airborne)), "armored style more often than airborne");

        // Which flags a car can pass.
        True(So08ConvoyModel.StopProblem(F(1, 400), 12f, 2f) == null, "flag beside a road");
        True(So08ConvoyModel.StopProblem(F(1, 400, true), 12f, 2f) == null, "a main objective flag can be on the loop");
        Eq("no road within 40 m", So08ConvoyModel.StopProblem(F(1, 400), 180f, 5f), "ship or island");
        Eq("road 25 m above or below", So08ConvoyModel.StopProblem(F(1, 400), 3f, 25f), "underground");
        Eq("no car navmesh", So08ConvoyModel.StopProblem(F(1, 400), -1f, 0f), "no navmesh");
        Eq("within 150 m of insertion", So08ConvoyModel.StopProblem(F(1, 90), 3f, 0f), "insertion");
        Eq("inactive flag", So08ConvoyModel.StopProblem(F(1, 400, false, false), 3f, 0f), "inactive");
        True(So08ConvoyModel.CanStart(F(1, 400)) && !So08ConvoyModel.CanStart(F(1, 200)) && !So08ConvoyModel.CanStart(F(1, 400, true)), "starts away from you and off the main objectives");

        // The loop.
        for (int s = 0; s < 40; s++)
        {
            var rng = new Random(s);
            var pts = Enumerable.Range(0, 8).Select(i => S("P" + i, rng.Next(-900, 900), rng.Next(-900, 900), 1, i == 2 || i == 5)).ToList();
            pts.Add(S("ISLAND", 5000, 5000, 2, true));
            var l = So08ConvoyModel.Loop(pts, new Random(s));
            bool spaced = l.All(a => l.All(b => a == b || Math.Sqrt(Math.Pow(a.Pos[0] - b.Pos[0], 2) + Math.Pow(a.Pos[2] - b.Pos[2], 2)) >= So08ConvoyModel.StopSpacing));
            if (l.Count < 2 || !l[0].Start || l.Any(x => x.Area != 1) || l.Distinct().Count() != l.Count || !spaced || Crosses(l)) { Eq("good loop", string.Join(" ", l.Select(x => x.Name).ToArray()), "seed " + s); break; }
        }
        run++;
        var many = Enumerable.Range(0, 20).Select(i => S("P" + i, i * 200, 0, 1, true)).ToList();
        Eq(So08ConvoyModel.MaxStops.ToString(), So08ConvoyModel.Loop(many, new Random(1)).Count.ToString(), "bounded number of stops");
        Eq(Names(So08ConvoyModel.Loop(many, new Random(9))), Names(So08ConvoyModel.Loop(many, new Random(9))), "seeded loop repeats");
        True(Enumerable.Range(0, 10).Select(i => Names(So08ConvoyModel.Loop(many, new Random(i)))).Distinct().Count() > 5, "different seeds, different loops");
        Eq("0", So08ConvoyModel.Loop(new List<So08Stop> { S("A", 0, 0, 1, true) }, new Random(1)).Count.ToString(), "one stop is no loop");
        Eq("0", So08ConvoyModel.Loop(new List<So08Stop> { S("A", 0, 0, 1, true), S("B", 500, 0, 2, true) }, new Random(1)).Count.ToString(), "not connected");
        Eq("0", So08ConvoyModel.Loop(new List<So08Stop> { S("A", 0, 0, 1, false), S("B", 500, 0, 1, false) }, new Random(1)).Count.ToString(), "nowhere to form up");
        Eq("0", So08ConvoyModel.Loop(new List<So08Stop>(), new Random(1)).Count.ToString(), "no stops");
        True(So08ConvoyModel.HaltsAt(1, 3) && So08ConvoyModel.HaltsAt(4, 6) && !So08ConvoyModel.HaltsAt(3, 6), "halts: every stop on a short loop, every second one on a longer loop");

        // Path: an L, 600 m east then 400 m north.
        var path = new List<float[]> { P(0, 0), P(600, 0), P(600, 400) };
        Eq("1000", So08ConvoyModel.Length(path).ToString(), "length");
        True(So08ConvoyModel.LegProblem(path) == null, "good leg");
        Eq("no road", So08ConvoyModel.LegProblem(null), "no path");
        Eq("a 6000 m detour", So08ConvoyModel.LegProblem(new List<float[]> { P(0, 0), P(6000, 0) }), "too long");
        float[] pos, dir;
        So08ConvoyModel.At(path, 100f, out pos, out dir);
        Eq("100,0 1,0", pos[0] + "," + pos[2] + " " + dir[0] + "," + dir[2], "first leg");
        So08ConvoyModel.At(path, 700f, out pos, out dir);
        Eq("600,100 0,1", pos[0] + "," + pos[2] + " " + dir[0] + "," + dir[2], "second leg");
        So08ConvoyModel.At(path, 5000f, out pos, out dir);
        Eq("600,400", pos[0] + "," + pos[2], "past the end = the end");
        Eq("1000", So08ConvoyModel.Remaining(path, P(-20, 5)).ToString(), "before the start");
        Eq("700", So08ConvoyModel.Remaining(path, P(300, 12)).ToString(), "beside the first leg");
        Eq("0", So08ConvoyModel.Remaining(path, P(600, 450)).ToString(), "past the end");

        // Vehicles.
        var army = new List<So08Vehicle> { Car("JEEP", "Jeep"), Car("Supply Truck", "Jeep"), Car("JEEP MG", "JeepMachineGun", false, true), Car("APC", "Apc", true, true) };
        for (int s = 0; s < 20; s++) if (So08ConvoyModel.PickCargo(army, new Random(s)) != 1) { Eq("1", "other", "truck preferred, seed " + s); break; }
        Eq("0", So08ConvoyModel.PickCargo(new List<So08Vehicle> { Car("JEEP", "Jeep"), Car("Armored Truck", "Apc", true, true) }, new Random(1)).ToString(), "ordinary weapons must be able to stop it");
        Eq("0", So08ConvoyModel.PickCargo(new List<So08Vehicle> { Car("APC", "Apc", true, true) }, new Random(1)).ToString(), "armored only as a last resort");
        Eq("-1", So08ConvoyModel.PickCargo(new List<So08Vehicle>(), new Random(1)).ToString(), "no vehicle");
        Eq("2", So08ConvoyModel.PickEscort(army, false, new Random(1)).ToString(), "armed jeep in front");
        Eq("3", So08ConvoyModel.PickEscort(army, true, new Random(1)).ToString(), "APC behind");
        Eq("-1", So08ConvoyModel.PickEscort(new List<So08Vehicle> { Car("JEEP", "Jeep") }, false, new Random(1)).ToString(), "nothing armed");

        // Defender cap.
        Eq("2", So08ConvoyModel.EscortsThatFit(2, 40, 56).ToString(), "all fit");
        Eq("1", So08ConvoyModel.EscortsThatFit(2, 50, 56).ToString(), "6 free: cargo + 1 escort");
        Eq("0", So08ConvoyModel.EscortsThatFit(2, 54, 56).ToString(), "cargo alone");
        Eq("True,False,False,False", string.Join(",", new[] { So08ConvoyModel.CanFree(200f, false, 250f, 3), So08ConvoyModel.CanFree(100f, false, 250f, 3), So08ConvoyModel.CanFree(200f, true, 250f, 3), So08ConvoyModel.CanFree(200f, false, 60f, 3) }.Select(x => x.ToString()).ToArray()), "a jammed convoy is only moved unnoticed");
        Eq("-1", So08ConvoyModel.EscortsThatFit(2, 55, 56).ToString(), "no room");

        // States: now, gone, ours, crew alive, departed, to the stop, halts there, halt over.
        Eq("Parked", Step(So08State.Parked, false, false, true, false, 900f, true, false), "parked");
        Eq("Parked", Step(So08State.Parked, false, false, true, false, 10f, false, false), "a near next stop doesn't matter while parked");
        Eq("Moving", Step(So08State.Parked, false, false, true, true, 900f, true, false), "leaves");
        Eq("Halted", Step(So08State.Moving, false, false, true, true, 20f, true, false), "halts at a stop");
        Eq("Moving passed", Step(So08State.Moving, false, false, true, true, 20f, false, false), "drives past the others");
        Eq("Moving passed", Step(So08State.Moving, false, false, true, true, 20f, true, true), "no halts under attack");
        Eq("Halted", Step(So08State.Halted, false, false, true, true, 20f, true, false), "waits");
        Eq("Moving passed", Step(So08State.Halted, false, false, true, true, 20f, true, true), "halt over");
        Eq("Moving", Step(So08State.Moving, false, false, false, true, 20f, true, true), "a dead crew goes nowhere");
        Eq("Destroyed", Step(So08State.Parked, true, false, true, false, 900f, true, false), "destroyed while parked counts");
        Eq("Captured", Step(So08State.Halted, false, true, false, true, 20f, true, false), "taken");
        Eq("Destroyed", Step(So08State.Destroyed, false, true, true, true, 0f, true, true), "final");

        // Texts.
        Eq("2:00", So08ConvoyModel.Clock(111f), "10 s steps");
        Eq("0:00", So08ConvoyModel.Clock(-3f), "never negative");
        Eq("Optional: Destroy the convoy, leaves FARM in 1:30", So08ConvoyModel.Text(So08State.Parked, "FARM", 88f, 0f, false), "parked text");
        Eq("Optional: Destroy the convoy, 750 m from PORT", So08ConvoyModel.Text(So08State.Moving, "PORT", 0f, 712f, false), "moving text");
        Eq("Optional: Destroy the convoy, stopped at PORT", So08ConvoyModel.Text(So08State.Halted, "PORT", 0f, 0f, false), "halted text");
        Eq("Optional: Destroy or take the convoy's cargo vehicle", So08ConvoyModel.Text(So08State.Moving, "PORT", 0f, 712f, true), "crew down");
        Eq("cas", string.Join(",", So02RewardModel.Earned("convoy", true).ToArray()), "reward: air support");
        Eq("paras", string.Join(",", So02RewardModel.Earned("convoy", false).ToArray()), "no attack helicopter: paratroopers");

        Console.WriteLine("So08ConvoyTests: " + run + " run, " + failed + " failed");
        return failed;
    }
}
