// Runs the recipes of FxModel.cs outside the game and writes the puffs at chosen times, for render.py (Blender).
// mcs -out:/tmp/fx/dump.exe tools/fx_preview/Dump.cs FxModel.cs RoleGearModel.cs SquadRolesModel.cs (in src/RavenfieldController)
using System;
using System.Globalization;
using System.IO;
using RavenfieldController;

static class Dump
{
    static readonly CultureInfo C = CultureInfo.InvariantCulture;
    static void Main(string[] a)
    {
        string dir = a[0]; Directory.CreateDirectory(dir);
        using (var w = new StreamWriter(dir + "/meshes.txt"))
            for (int k = 0; k < 9; k++)
            {
                var m = k < 4 ? FxMesh.Lump(k + 1) : k < 6 ? FxMesh.Shard(k) : k == 6 ? FxMesh.Streak() : k == 7 ? FxMesh.Ring() : FxMesh.Spike();
                w.WriteLine("mesh " + k);
                for (int i = 0; i < m.V.Length; i++) w.WriteLine(string.Format(C, "{0} {1} {2} {3} {4}", m.V[i].X, m.V[i].Y, m.V[i].Z, m.U[i / 3], m.Down[i / 3]));
            }
        using (var w = new StreamWriter(dir + "/paint.txt"))
        {
            var o = new float[4];
            for (int r = 0; r < FxPaint.Ramps; r++) for (int s = 0; s < FxPaint.Steps; s++) for (int d = 0; d < 8; d++) for (int t = 0; t < 8; t++)
                { FxPaint.At((Ramp)r, (s + .5f) / FxPaint.Steps, (t + .5f) / 8f, (d + .5f) / 8f, o); w.WriteLine(string.Format(C, "{0} {1} {2} {3}", o[0], o[1], o[2], o[3])); }
        }
        foreach (var arg in a[1].Split(','))      // scene@time
        {
            var p = arg.Split('@'); float until = float.Parse(p[1], C); var q = new FxSim(1200, 5); float c1 = 0, c2 = 0, c3 = 0, c4 = 0; var four = new float[8]; const float dt = 1f / 50f;
            for (float t = 0f; t < until; t += dt)
            {
                switch (p[0])
                {
                    case "grenade": if (t == 0f) FxRecipes.Blast(q, BlastKind.Frag, 0, 0, 0, 0, 1, 0, FxRecipes.BlastSize(8f), true, false, false); break;
                    case "flash": if (t == 0f) FxRecipes.Blast(q, BlastKind.Flash, 0, .1f, 0, 0, 1, 0, 2.6f, true, false, false, 0f); break;
                    case "rocket": if (t == 0f) FxRecipes.Blast(q, BlastKind.Rocket, 0, 0, 0, -.94f, .34f, 0, FxRecipes.BlastSize(7f), true, false, false); break;
                    case "hydra": if (t == 0f) FxRecipes.Blast(q, BlastKind.Rocket, -.3f, 2f, 0, -.94f, .34f, 0, FxRecipes.SizeFor(BlastKind.Rocket, 8f), true, false, false, 0f); break;      // both at the wall of a house
                    case "missile": if (t == 0f) FxRecipes.Blast(q, BlastKind.Missile, -.3f, 2f, 0, -.94f, .34f, 0, FxRecipes.SizeFor(BlastKind.Missile, 5f), true, false, false, 0f); break;
                    case "shell": if (t == 0f) FxRecipes.Blast(q, BlastKind.Shell, 0, 0, 0, 0, 1, 0, FxRecipes.BlastSize(12f), true, false, false); break;
                    case "charge": if (t == 0f) FxRecipes.Blast(q, BlastKind.Charge, 0, 0, 0, 0, 1, 0, FxRecipes.BlastSize(16f), true, false, false); break;
                    case "vehicle": if (t == 0f) FxRecipes.Blast(q, BlastKind.Fuel, 0, .9f, 0, 0, 1, 0, 4.6f, true, false, false, 0f); break;
                    case "bomb": if (t == 0f) FxRecipes.Blast(q, BlastKind.Shell, 0, 0, 0, 0, 1, 0, 14f, true, false, false); break;
                    case "wreck": FxRecipes.Flames(q, 0, 1.0f, 0, 2.6f, dt, ref c1); FxRecipes.FireSmoke(q, 0, 1.0f, 0, 2.6f, dt, ref c2); break;
                    case "signal": FxRecipes.Signal(q, Ramp.Yellow, 0, 0, 0, 1f, dt, ref c3); FxRecipes.Screen(q, Ramp.White, 32, 0, 0, 7f, dt, t, ref c4); break;     // with a smoke grenade next to it
                    case "air": FxRecipes.Signal(q, Ramp.Yellow, 0, 0, 0, 1f, dt, ref c3); FxRecipes.Signal(q, Ramp.Green, -90, 0, 60, 1f, dt, ref c4); FxRecipes.Signal(q, Ramp.Purple, 110, 0, 40, 1f, dt, ref c1); break;
                    case "screen": FxRecipes.Screen(q, Ramp.White, 0, 0, 0, 6f, dt, t, ref c4); break;
                    case "damage": FxRecipes.DamageSmoke(q, 0, 1.4f, 0, 2.4f, .1f, dt, ref c1); break;
                    case "critical": FxRecipes.DamageSmoke(q, 0, 1.4f, 0, 2.4f, .95f, dt, ref c1); break;
                    case "stages": for (int k = 0; k < 4; k++) { float h = new[] { .45f, .30f, .18f, .05f }[k], b = 1f - 2f * h, f = FxRecipes.EngineFire(b); FxRecipes.DamageSmoke(q, -27f + 18f * k, 2f, 0, 2.4f, b, dt, ref four[k]); if (f > 0f) FxRecipes.Flames(q, -27f + 18f * k, 2f, 0, 2.4f * FxRecipes.FireSize(f), dt, ref four[4 + k]); } break;      // 45, 30, 18 and 5 % health
                    case "flying": { float sp = 12f, b = .9f; FxRecipes.DamageSmoke(q, -62f + sp * t, 14f, 0, 2.4f, b, dt * 3.3f, ref c1, sp); FxRecipes.Flames(q, -62f + sp * t, 14f, 0, 2.4f * FxRecipes.FireSize(FxRecipes.EngineFire(b)), dt * 2.4f, ref c2, sp); break; }
                    case "trail": FxRecipes.Trail(q, -20f + t * 40f, 2f + t * 2f, 0, .22f); break;
                }
                q.Step(dt);
            }
            using (var w = new StreamWriter(dir + "/" + p[0] + "@" + p[1] + ".txt"))
                for (int i = 0; i < q.Count; i++)
                {
                    float s = FxSim.SizeAt(ref q.P[i]); if (s <= .003f) continue; var f = q.P[i];
                    w.WriteLine(string.Format(C, "{0} {1} {2} {3} {4} {5} {6} {7}", f.X, f.Y, f.Z, s, f.Turn, f.Tilt, f.Shape == FxShape.Puff ? f.Seed % 4 : f.Shape == FxShape.Shard ? 4 + f.Seed % 2 : f.Shape == FxShape.Streak ? 6u : f.Shape == FxShape.Ring ? 7u : 8u, FxPaint.Tile(f.Ramp, f.Step)));
                }
            Console.WriteLine(arg + " " + q.Count);
        }
    }
}
