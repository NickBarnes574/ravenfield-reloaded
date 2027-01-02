// Plays hits with BloodModel.cs outside the game and writes every frame for render.py (Blender).
// mcs -out:/tmp/bl/dump.exe tools/blood_preview/Dump.cs BloodModel.cs FxModel.cs SoldierKitModel.cs RoleGearModel.cs SquadRolesModel.cs (in src/RavenfieldController); mono dump.exe <out dir> assets/soldiers/soldiers.bin <fps> <seconds>
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using RavenfieldController;

static class Dump
{
    static readonly CultureInfo C = CultureInfo.InvariantCulture;
    const float Wall = 2.3f;      // a wall behind the left soldier, 2.3 m along +x
    // flat ground at 0, and the wall for z < 0
    static bool Solid(V3 f, V3 w, float len, out V3 at, out V3 n)
    {
        at = f; n = new V3(0, 1f, 0); float best = len + 1f;
        if (w.Y < -1e-5f) { float t = -f.Y / w.Y; if (t >= 0f && t < best) { best = t; at = f + w * t; } }
        if (w.X > 1e-5f && f.X < Wall) { float t = (Wall - f.X) / w.X; var p = f + w * t; if (t < best && p.Z < -.3f && p.Y > 0f && p.Y < 2.6f) { best = t; at = p; n = new V3(-1f, 0, 0); } }
        return best <= len;
    }
    struct Spot { public V3[] P; public BloodShape B; public float T, R; public bool Pool; }
    static void Main(string[] a)
    {
        string dir = a[0]; int fps = int.Parse(a[2]); float until = float.Parse(a[3], C); Directory.CreateDirectory(dir);
        var file = SoldierModelFile.Read(File.ReadAllBytes(a[1]));
        foreach (var who in new[] { "eagle,blue", "raven,red" })
            using (var w = new StreamWriter(dir + "/soldier-" + who.Split(',')[0] + ".txt"))
                foreach (var kv in SoldierBuild.Read(who).Pieces())
                {
                    SoldierPiece[] levels; if (!file.Pieces.TryGetValue(kv.Key, out levels)) continue; var g = levels[0]; var rgb = file.Colors[who.Split(',')[1]];
                    foreach (int i in g.Tris)
                    {
                        float x = g.Pos[i * 3], y = g.Pos[i * 3 + 1] + kv.Value, z = g.Pos[i * 3 + 2], ox = 0, oy = 0, oz = 0, sum = 0;
                        for (int k = 0; k < 4; k++) { float q0 = g.Weight[i * 4 + k] / 255f; if (q0 <= 0f) continue; var t = file.Pose[g.Bone[i * 4 + k]]; sum += q0; ox += q0 * (t[0] * x + t[1] * y + t[2] * z + t[3]); oy += q0 * (t[4] * x + t[5] * y + t[6] * z + t[7]); oz += q0 * (t[8] * x + t[9] * y + t[10] * z + t[11]); }
                        int at = (g.Color[i] * file.Shades + g.Shade[i] * file.Shades / 256) * 3; w.WriteLine(string.Format(C, "{0} {1} {2} {3} {4} {5}", ox / sum, oy / sum, oz / sum, rgb[at], rgb[at + 1], rgb[at + 2]));
                    }
                }
        using (var w = new StreamWriter(dir + "/meshes.txt"))
            for (int k = 0; k < 7; k++) { var m = k < 4 ? FxMesh.Lump(k + 1) : k == 4 ? FxMesh.Streak() : FxMesh.Shard(k - 1); w.WriteLine("mesh " + k); for (int i = 0; i < m.V.Length; i++) w.WriteLine(string.Format(C, "{0} {1} {2} {3} {4}", m.V[i].X, m.V[i].Y, m.V[i].Z, m.U[i / 3], m.Down[i / 3])); }
        var q = new FxSim(1500, 9); var spots = new List<Spot>(); var shapes = new BloodShape[12]; for (int i = 0; i < 12; i++) shapes[i] = BloodShape.Make(i + 1, i < 6 ? BloodMark.Splash : BloodMark.Spot); var pool = BloodShape.Make(3, BloodMark.Pool); int next = 0;
        // (time, where, how many of the game's drops)
        var hits = new List<float[]> { new[] { .3f, -1.2f, 4f }, new[] { 1.3f, -1.2f, 5f }, new[] { 1.43f, -1.2f, 5f }, new[] { .8f, 1.2f, 4f }, new[] { 2.1f, 1.2f, 8f } };
        float dt = 1f / Math.Max(60, fps); int frame = 0; bool pools = false;
        for (float t = 0f; t < until; t += dt)
        {
            foreach (var h in hits) if (t <= h[0] && t + dt > h[0])
            {
                var at = new V3(0f, 1.25f + .1f * (h[0] % .3f), h[1]); var d = new V3(1f, -.04f, .05f).Unit; int drops = (int)h[2]; float s = BloodModel.Strength(drops); BloodModel.Spray(q, Ramp.Blood, at, d, s, false);
                for (int i = 0; i < drops + 1; i++)
                {
                    var v = i == drops ? d * 14f : BloodModel.Throw(q, d, s); V3 l, n, sp, along; float tm; if (!BloodModel.Land(at, v, Solid, out l, out n, out tm, out sp) || i == drops && n.Y > .5f) continue; if (i < drops) BloodModel.Drop(q, Ramp.Blood, at, v, tm);
                    float st = BloodModel.Stretch(n, sp, out along); var b = shapes[next++ % 6 + (i == 0 || i == drops ? 0 : 6)]; var o = new V3[b.X.Length]; if (BloodModel.Lay(b, l, n, along, BloodModel.SpotSize(q, i == drops ? 0 : i, s), st, Solid, o, next)) spots.Add(new Spot { P = o, B = b, T = t + tm, R = .75f });
                }
            }
            if (!pools && t > 3.4f) { pools = true; var o = new V3[pool.X.Length]; BloodModel.Lay(pool, new V3(.95f, 0, 1.2f), new V3(0, 1f, 0), new V3(1f, 0, 0), .55f, 1f, Solid, o, 0); spots.Add(new Spot { P = o, B = pool, T = t, R = .85f, Pool = true }); }
            q.Step(dt);
            if (t * fps >= frame)
            {
                var c = new float[4];
                using (var w = new StreamWriter(dir + "/f" + frame.ToString("000") + ".txt"))
                {
                    for (int i = 0; i < q.Count; i++) { float s = FxSim.SizeAt(ref q.P[i]); if (s < .004f) continue; var f = q.P[i]; FxPaint.At(f.Ramp, f.Step, .5f, .5f, c); w.WriteLine(string.Format(C, "p {0} {1} {2} {3} {4} {5} {6} {7} {8} {9}", f.X, f.Y, f.Z, s, f.Turn, f.Tilt, f.Shape == FxShape.Puff ? f.Seed % 4 : f.Shape == FxShape.Shard ? 5u + f.Seed % 2 : 4u, c[0], c[1], c[2])); }
                    foreach (var s in spots)
                    {
                        if (t < s.T) continue; float k = s.Pool ? BloodModel.PoolShare(t - s.T) : 1f;
                        for (int i = 0; i < s.B.Tris.Length; i++) { FxPaint.At(Ramp.Blood, s.R, s.B.Tone[i / 3], .5f, c); var p = s.P[0] + (s.P[s.B.Tris[i]] - s.P[0]) * k; w.WriteLine(string.Format(C, "s {0} {1} {2} {3} {4} {5}", p.X, p.Y, p.Z, c[0], c[1], c[2])); }
                    }
                }
                frame++;
            }
        }
        Console.WriteLine(frame + " frames, " + spots.Count + " stains");
    }
}
