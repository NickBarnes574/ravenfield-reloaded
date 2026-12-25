// SO-08 enemy convoy (So08ConvoyModel.cs): gating, chance, route choice, path length and position, vehicle choice,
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

        // Routes: flags on a line, index * 400 m apart.
        Func<int, int, float> dist = (a, b) => Math.Abs(a - b) * 400f;
        Func<int, int, bool> yes = (a, b) => true;
        var flags = new List<So01Flag> { F(0, 100), F(1, 200), F(2, 600), F(3, 1000, true), F(4, 1400), F(5, 1800, false, false) };
        var r = So08ConvoyModel.Routes(flags, dist, yes, new Random(3), null);
        True(r.Count > 0 && r.All(x => x.From == 2 || x.From == 4), "starts: active, 300 m+ from insertion, no main objective");
        True(r.All(x => x.To != 0 && x.To != 5 && x.To != x.From), "ends: active, 150 m+ from insertion");
        int firstScen = r.FindIndex(x => x.ToScenario);
        True(firstScen > 0 && r.Skip(firstScen).All(x => x.ToScenario), "main objective destinations come last");
        Eq(string.Join(",", r.Select(x => x.From + ">" + x.To).ToArray()), string.Join(",", So08ConvoyModel.Routes(flags, dist, yes, new Random(3), null).Select(x => x.From + ">" + x.To).ToArray()), "seeded order repeats");
        var notes = new List<string>();
        Eq("0", So08ConvoyModel.Routes(flags, dist, (a, b) => false, new Random(3), notes).Count.ToString(), "no road, no route");
        True(notes.Count == 1 && notes[0].StartsWith("no route"), "reason noted");
        Eq("0", So08ConvoyModel.Routes(flags, (a, b) => 100f, yes, new Random(3), null).Count.ToString(), "too close");
        Eq("0", So08ConvoyModel.Routes(flags, (a, b) => 5000f, yes, new Random(3), null).Count.ToString(), "too far");
        True(So08ConvoyModel.Routes(Enumerable.Range(0, 12).Select(i => F(i, 900)).ToList(), (a, b) => 900f, yes, new Random(1), null).Count == So08ConvoyModel.MaxPairs, "bounded number of path requests");

        // Path: an L, 600 m east then 400 m north.
        var path = new List<float[]> { P(0, 0), P(600, 0), P(600, 400) };
        Eq("1000", So08ConvoyModel.Length(path).ToString(), "length");
        True(So08ConvoyModel.PathProblem(path) == null, "good length");
        Eq("no path", So08ConvoyModel.PathProblem(null), "null path");
        Eq("route only 300 m", So08ConvoyModel.PathProblem(new List<float[]> { P(0, 0), P(300, 0) }), "short");
        Eq("route 4000 m", So08ConvoyModel.PathProblem(new List<float[]> { P(0, 0), P(4000, 0) }), "long");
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
        Eq("-1", So08ConvoyModel.EscortsThatFit(2, 55, 56).ToString(), "no room");

        // States.
        Eq("Parked", So08ConvoyModel.Next(So08State.Parked, false, false, true, false, 900f).ToString(), "parked");
        Eq("Moving", So08ConvoyModel.Next(So08State.Parked, false, false, true, true, 900f).ToString(), "leaves");
        Eq("Arrived", So08ConvoyModel.Next(So08State.Moving, false, false, true, true, 20f).ToString(), "arrives");
        Eq("Moving", So08ConvoyModel.Next(So08State.Moving, false, false, false, true, 20f).ToString(), "a dead crew can't deliver");
        Eq("Destroyed", So08ConvoyModel.Next(So08State.Parked, true, false, true, false, 900f).ToString(), "destroyed while parked counts");
        Eq("Captured", So08ConvoyModel.Next(So08State.Moving, false, true, false, true, 20f).ToString(), "taken");
        Eq("Arrived", So08ConvoyModel.Next(So08State.Arrived, true, false, false, true, 0f).ToString(), "destroying it after arrival is too late");

        // Texts.
        Eq("2:00", So08ConvoyModel.Clock(111f), "10 s steps");
        Eq("0:00", So08ConvoyModel.Clock(-3f), "never negative");
        Eq("Optional: Destroy the convoy, leaves FARM in 1:30", So08ConvoyModel.Text(So08State.Parked, "FARM", "PORT", 88f, 0f, false), "parked text");
        Eq("Optional: Destroy the convoy, 750 m from PORT", So08ConvoyModel.Text(So08State.Moving, "FARM", "PORT", 0f, 712f, false), "moving text");
        Eq("Optional: Destroy or take the convoy's cargo vehicle", So08ConvoyModel.Text(So08State.Moving, "FARM", "PORT", 0f, 712f, true), "crew down");
        Eq("Optional: The convoy reached PORT", So08ConvoyModel.Text(So08State.Arrived, "FARM", "PORT", 0f, 0f, false), "missed");
        Eq("cas", string.Join(",", So02RewardModel.Earned("convoy", true).ToArray()), "reward: air support");
        Eq("paras", string.Join(",", So02RewardModel.Earned("convoy", false).ToArray()), "no attack helicopter: paratroopers");

        Console.WriteLine("So08ConvoyTests: " + run + " run, " + failed + " failed");
        return failed;
    }
}
