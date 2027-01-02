// Red low-poly blood (BloodModel.cs): color, sizes, where drops land, how stains lie.
using System;
using System.Linq;
using RavenfieldController;

static class BloodTests
{
    static int run, failed;
    static void True(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL BloodTests " + what); } }

    // A floor at 0 that ends at x = edge, and a wall at x = 2.
    static float edge = 99f;
    static bool World(V3 f, V3 w, float len, out V3 at, out V3 n)
    {
        at = f; n = new V3(0, 1f, 0); float best = len + 1f;
        if (w.Y < -1e-5f) { float t = -f.Y / w.Y; var p = f + w * t; if (t >= 0f && p.X < edge) { best = t; at = p; } }
        if (w.X > 1e-5f && f.X < 2f) { float t = (2f - f.X) / w.X; if (t < best) { best = t; at = f + w * t; n = new V3(-1f, 0, 0); } }
        return best <= len;
    }

    public static int Run()
    {
        var c = new float[4]; bool red = true;
        for (int s = 0; s <= 10; s++) { FxPaint.At(Ramp.Blood, s / 10f, .5f, .5f, c); red &= c[0] > .25f && c[0] > 10f * c[1] && c[0] > 10f * c[2]; }
        True(red, "blood is red from fresh to dry");
        for (int seed = 1; seed < 90; seed++)
            foreach (BloodMark k in Enum.GetValues(typeof(BloodMark)))
            {
                var b = BloodShape.Make(seed, k); float far = 0f; for (int i = 0; i < b.X.Length; i++) far = Math.Max(far, (float)Math.Sqrt(b.X[i] * b.X[i] + b.Y[i] * b.Y[i]));
                True(b.Faces <= BloodShape.MaxFaces && b.X.Length <= 80 && b.Tone.Length == b.Faces && b.Tris.All(i => i < b.X.Length) && far < 2.3f, k + " fits its place");
            }
        // a rifle round in the chest: short, small, mostly ahead of the bullet
        var q = new FxSim(1500, 4); BloodModel.Spray(q, Ramp.Blood, new V3(0, 1.3f, 0), new V3(1f, 0, 0), BloodModel.Strength(4), false); int n0 = q.Count; float reach = 0f, back = 0f;
        for (float t = 0f; t < .6f; t += .02f) { q.Step(.02f); for (int i = 0; i < q.Count; i++) { reach = Math.Max(reach, q.P[i].X); back = Math.Min(back, q.P[i].X); } }
        Console.WriteLine("  blood: " + n0 + " pieces, " + reach.ToString("0.0") + " m ahead, " + (-back).ToString("0.0") + " m back"); True(n0 < 60 && reach > .8f && reach < 3f && -back < reach * .7f && q.Count == 0, "a short spray, gone after half a second");
        // a drop ends where its mark appears
        V3 at, n, v; float time; var from = new V3(0, 1.3f, 0);
        for (int i = 0; i < 40; i++)
        {
            var go = BloodModel.Throw(q, new V3(1f, 0, 0), 1f); True(BloodModel.Land(from, go, World, out at, out n, out time, out v) && time > .05f && time < 1.3f, "every drop lands");
            var one = new FxSim(4, 1); BloodModel.Drop(one, Ramp.Blood, from, go, time + .05f); for (float t = 0f; t < time - .002f; t += .002f) one.Step(.002f); True(one.Count == 1 && (new V3(one.P[0].X, one.P[0].Y, one.P[0].Z) - at).Length < .12f, "the drop you see flies to its mark");
        }
        True(BloodModel.Land(from, new V3(14f, 0, 0), World, out at, out n, out time, out v) && n.X < -.9f, "a wall behind is hit");
        // stains lie on the ground and end at its edge
        V3 along; float st = BloodModel.Stretch(new V3(0, 1f, 0), new V3(4f, -3f, 0), out along); True(st > 1.3f && along.X > .99f, "a flat flight leaves a long mark"); var o = new V3[80]; edge = .1f;
        for (int k = 0; k < 20; k++)
        {
            var b = BloodShape.Make(k, BloodMark.Splash); True(BloodModel.Lay(b, new V3(0, 0, 0), new V3(0, 1f, 0), along, .3f, st, World, o, k), "lies down"); bool flat = true;
            for (int i = 0; i < b.X.Length; i++) if (!float.IsNaN(o[i].X)) flat &= o[i].Y > .01f && o[i].Y < .035f && (b.Hub[i] != 0 || o[i].X <= edge + .001f);
            True(flat, "on the ground, not over its edge");
        }
        edge = -5f; True(!BloodModel.Lay(BloodShape.Make(1, BloodMark.Splash), new V3(0, 0, 0), new V3(0, 1f, 0), along, .3f, 1f, World, o, 0), "nothing under it: no stain"); edge = 99f;
        True(BloodModel.Shown(BloodAmount.StainsOnly, 6) == 0 && BloodModel.Shown(BloodAmount.Full, 20) == 8 && !BloodModel.Pools(BloodAmount.HitsOnly) && !BloodModel.Pools(BloodAmount.None), "the game's blood setting holds");
        True(BloodModel.PoolShare(0f) == 0f && BloodModel.PoolShare(99f) == 1f, "a pool grows from nothing");
        Console.WriteLine("BloodTests: " + (run - failed) + "/" + run); return failed;
    }
}
