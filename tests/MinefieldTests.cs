// Mines (MinefieldModel.cs): whose mine goes off under whom, fields in front of objectives, where a soldier lays a pair.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.MinefieldModel;

static class MinefieldTests
{
    static int run, failed;
    static void True(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL " + what); } }
    static float[] P(float x, float z) { return new[] { x, 0f, z }; }
    static float D(float[] a, float[] b) { return So04EncounterModel.Ground(a, b); }

    public static int Run()
    {
        // Never its own side, never nobody.
        True(M.SetsOff(1, 0) && M.SetsOff(0, 1), "the other side sets it off");
        True(!M.SetsOff(1, 1) && !M.SetsOff(0, 0), "its own side doesn't");
        True(!M.SetsOff(1, -1), "nobody's vehicle doesn't");
        True(M.StepsAround(true, true, false), "squadmates walk around a noticed mine");
        True(!M.StepsAround(true, true, true), "you don't by yourself");
        True(!M.StepsAround(false, true, false) && !M.StepsAround(true, false, false), "unnoticed, or an enemy: steps on it");
        True(M.Clears(1, 0, 3.9f) && M.Clears(1, -1, 3.9f), "a blast from the other side or nobody clears it");
        True(!M.Clears(1, 1, 1f), "its own side's blast doesn't");
        True(!M.Clears(1, 0, 4.1f), "too far");

        // Click, jump, blast.
        True(M.Rise(0f) == 0f && M.Rise(M.Fuse) == 0f, "lies there during the click");
        True(M.Rise(M.Fuse + M.Jump * 0.5f) > 0.4f && M.Rise(M.Fuse + M.Jump * 0.5f) < 0.6f, "halfway up");
        True(M.Rise(5f) == 1f, "goes off at the top");
        True(6f * (M.Fuse + M.Jump) > M.DamageRange * 0.75f, "a sprint gets you most of the way out");

        // Fields: across your way in, in front of the objective.
        for (int seed = 0; seed < 50; seed++)
        {
            var f = M.Field(P(0, 0), P(400, 0), new Random(seed));
            True(f.Count == M.PerField, "mines per field");
            True(f.All(m => D(m, P(0, 0)) >= M.FieldNear - M.FieldDepth && D(m, P(0, 0)) <= M.FieldFar + M.FieldDepth + 6f), "distance from the objective, seed " + seed);
            True(f.All(m => D(m, P(400, 0)) < 400f), "on your side, seed " + seed);
            float closest = float.MaxValue;
            for (int i = 0; i < f.Count; i++) for (int j = i + 1; j < f.Count; j++) closest = Math.Min(closest, D(f[i], f[j]));
            True(closest >= M.FieldStep - 2 * M.FieldJitter - 0.01f, "room between them, seed " + seed);
        }
        True(M.Fields[0] <= M.Fields[1] && M.Fields[1] <= M.Fields[2] && M.Fields[0] > 0, "more fields with density, some always");

        // When a soldier lays which.
        True(M.Worth(MineKind.AntiTank, 200f, false) && !M.Worth(MineKind.AntiTank, 200f, true), "sees a vehicle farther than he hears it");
        True(M.Worth(MineKind.AntiTank, 100f, true), "hears one");
        True(!M.Worth(MineKind.AntiTank, 30f, false) && !M.Worth(MineKind.Bouncing, 20f, false), "too close");
        True(M.Worth(MineKind.Bouncing, 100f, false) && !M.Worth(MineKind.Bouncing, 200f, false), "soldiers");

        // Where: on the road if it is close, else ahead of him.
        float[] dir;
        var road = new List<IList<float[]>> { new List<float[]> { P(-500, 20), P(500, 20) } };
        var at = M.Spot(MineKind.AntiTank, P(0, 0), P(200, 20), road, out dir);
        True(Math.Abs(at[2] - 20f) < 0.01f && Math.Abs(dir[0]) > 0.99f, "anti-tank on the road, along it");
        var pair = M.Pair(at, dir, MineKind.AntiTank);
        True(pair.Count == 2 && Math.Abs(D(pair[0], pair[1]) - M.Gap(MineKind.AntiTank)) < 0.01f && Math.Abs(pair[0][0] - pair[1][0]) < 0.01f, "the pair lies across the road");
        at = M.Spot(MineKind.AntiTank, P(0, 0), P(10, 20), road, out dir);
        True(Math.Abs(at[2] - 20f) > 1f, "not under the vehicle's wheels");
        at = M.Spot(MineKind.AntiTank, P(0, -100), P(200, -100), road, out dir);
        True(Math.Abs(at[0] - M.AheadVehicle) < 0.01f && Math.Abs(at[2] + 100f) < 0.01f, "no road near: ahead of him");
        at = M.Spot(MineKind.Bouncing, P(0, 0), P(100, 0), road, out dir);
        True(Math.Abs(at[0] - M.AheadSoldiers) < 0.01f && Math.Abs(at[2]) < 0.01f, "bouncing mines ahead, road or not");

        True(M.Warning(true, true) != null && M.Warning(false, true) != null && M.Warning(false, false) == null, "radio says only what is there");
        foreach (MineKind k in Enum.GetValues(typeof(MineKind)))
        {
            var g = M.Build(k);
            True(g.V.Count > 0 && g.V.Max(v => v.Y) < 0.2f && g.V.Max(v => v.Y) > 0.1f && g.V.Max(v => v.X) < 0.25f, k + " model size");
        }
        Console.WriteLine("Minefields: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
