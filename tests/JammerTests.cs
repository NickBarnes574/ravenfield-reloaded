// Drone jammers and C4 (JammerModel.cs): how many, which objectives, the link near one, the charges, texts.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using D = RavenfieldController.DemolitionModel;
using M = RavenfieldController.JammerModel;

static class JammerTests
{
    static int run, failed;
    static void Eq(object want, object got, string what) { run++; if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL JammerTests " + what + ": want [" + want + "] got [" + got + "]"); } }
    static void True(bool b, string what) { Eq(true, b, what); }

    public static int Run()
    {
        // The switch: on by default, off with "0".
        True(So05Settings.From(null).Jammers && So05Settings.From(new Dictionary<string, string>()).Jammers, "default on");
        True(!So05Settings.From(new Dictionary<string, string> { { So05Settings.KJam, "0" } }).Jammers, "switched off");

        // The link: nothing far away, static at the edge, none inside, never better when closer.
        foreach (float reach in new[] { 90f, 160f })
        {
            Eq(1f, So05DroneModel.Signal(M.Units(reach * M.Edge + 1f, reach)), "clear outside");
            float half = So05DroneModel.Signal(M.Units(reach * (1f + (M.Edge - 1f) / 2f), reach)); True(half > 0.4f && half < 0.6f, "static at the edge " + half);
            Eq(0f, So05DroneModel.Signal(M.Units(reach, reach)), "gone at the line"); Eq(0f, So05DroneModel.Signal(M.Units(0f, reach)), "gone at the jammer");
            float last = 2f; for (float d = reach * 2f; d >= 0f; d -= 1f) { float s = So05DroneModel.Signal(M.Units(d, reach)); True(s <= last, "never better closer in"); last = s; }
            // A drone that lost the link gets it back further out than where it lost it: no flicker on the line.
            float back = Enumerable.Range(0, 400).Select(i => reach + i * 0.25f).First(d => M.Units(d, reach) <= So05DroneModel.SignalBack); True(back > reach + 5f && back < reach * M.Edge, "back at " + back);
        }
        Eq(M.ReachMin, M.Reach(50f), "small map"); Eq(M.ReachMax, M.Reach(2000f), "large map"); True(M.Reach(400f) < 400f, "you never start inside one");

        // Which objectives: never more than wanted, one stays open below Brutal, none inside another's circle.
        for (int seed = 0; seed < 300; seed++)
            for (int density = 0; density < 3; density++)
            {
                var rng = new Random(seed); int n = 1 + rng.Next(6);
                var at = Enumerable.Range(0, n).Select(i => new[] { (float)rng.NextDouble() * 900f, (float)rng.NextDouble() * 900f }).ToList(); var reach = at.Select(p => 90f + (float)rng.NextDouble() * 70f).ToList();
                var got = M.Choose(at, reach, M.Wanted(density), M.KeepOpen(density), new Random(seed));
                True(got.Count <= M.Wanted(density) && got.Distinct().Count() == got.Count, "at most " + M.Wanted(density));
                Func<int, bool> open = o => got.All(g => Math.Sqrt(Math.Pow(at[g][0] - at[o][0], 2) + Math.Pow(at[g][1] - at[o][1], 2)) > reach[g]);
                if (density < 2) True(Enumerable.Range(0, n).Any(open), "something left for drones");
                else True(got.Count > 0, "Brutal always has one");
            }
        Eq(0, M.Choose(new[] { new[] { 0f, 0f } }, new[] { 120f }, 2, 1, new Random(1)).Count, "one objective: stays open");
        Eq(2, M.Choose(new[] { new[] { 0f, 0f }, new[] { 400f, 0f }, new[] { 800f, 0f } }, new[] { 120f, 120f, 120f }, 2, 1, new Random(1)).Count, "three far apart: two covered");
        Eq(0, M.Choose(new List<float[]>(), new List<float>(), 2, 1, new Random(1)).Count, "no objectives");

        // Where it stands.
        Eq(null, M.SpotProblem(0.5f, false, 0f, 0.3f, true), "good"); Eq("water", M.SpotProblem(0.5f, true, 0f, 0.3f, true), "water"); Eq("under a roof", M.SpotProblem(0f, false, 5f, 0f, true), "roof");
        Eq("not flat", M.SpotProblem(0f, false, 0f, 3f, true), "slope"); Eq("no room", M.SpotProblem(0f, false, 0f, 0f, false), "room"); Eq("no walkable ground", M.SpotProblem(-1f, false, 0f, 0f, true), "ground");

        // C4 is the quick way, the hand the slow one.
        True(M.CutSeconds >= 4f * M.C4Seconds, "C4 is much faster"); True(D.Clear > SideOpsModel.BlastRange * 1.3f, "he gets out of the blast");
        Eq(null, D.Problem(null, true, true, 0f, 1), "you have it"); Eq(null, D.Problem(null, true, false, 20f, 1), "he is near"); Eq("Your demolition soldier is too far away", D.Problem(null, true, false, 80f, 1), "far");
        Eq("No C4 left", D.Problem(null, true, true, 0f, 0), "used up"); Eq("Pick up the C4 first", D.Problem(SquadRolesModel.Block(SquadJob.Demolition, true, false, false, false), false, false, 0f, 3), "on the ground");
        Eq(null, D.Sending(null, true, false, false, false, 2, 60f), "goes"); Eq("busy", D.Sending(null, true, false, true, false, 2, 60f), "busy"); Eq("in a vehicle", D.Sending(null, true, false, false, true, 2, 60f), "seated"); Eq("too far away", D.Sending(null, true, false, false, false, 2, 300f), "too far");
        True(SquadRolesModel.Recoverable(SquadJob.Demolition), "C4 is equipment: it can be picked up");

        // The models: closed the right way round, small enough, inside the colliders' reach and the ground that was checked.
        foreach (var part in new[] { new KeyValuePair<string, GearMesh>("base", JammerMesh.Base()), new KeyValuePair<string, GearMesh>("mast", JammerMesh.Mast()), new KeyValuePair<string, GearMesh>("ropes", JammerMesh.Ropes()), new KeyValuePair<string, GearMesh>("charge", JammerMesh.Charge()) })
        {
            var g = part.Value; double vol = 0; for (int i = 0; i < g.T.Count; i += 3) vol += V3.Dot(g.V[g.T[i]], V3.Cross(g.V[g.T[i + 1]], g.V[g.T[i + 2]])) / 6.0;
            True(vol > 0, part.Key + ": faces look outward"); True(g.V.Count < 65000, part.Key + ": fits one mesh, " + g.V.Count); True(g.V.All(v => Math.Sqrt(v.X * v.X + v.Z * v.Z) < M.Ring), part.Key + ": on checked ground");
            Console.WriteLine("JammerTests: " + part.Key + " " + g.T.Count / 3 + " triangles");
        }

        // Words.
        Eq("Drone jammer at A", M.Brief(new[] { "A" }), "one"); Eq("Drone jammers at A, B and C", M.Brief(new[] { "A", "B", "C" }), "three"); Eq("", M.Brief(new string[0]), "none");
        Eq("Optional: Get away from the jammer, 12 s", M.Text(JammerEnd.Standing, 11.2f, "A"), "fuse"); Eq("Optional: Drone jammer at A is off", M.Text(JammerEnd.Cut, -1f, "A"), "cut");
        Console.WriteLine("JammerTests: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
