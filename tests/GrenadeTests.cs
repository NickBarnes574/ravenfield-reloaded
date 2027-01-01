using System;
using System.IO;
using System.Linq;
using RavenfieldController;

static class GrenadeTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL GrenadeTests " + what); } }

    public static int Run(string src)
    {
        // Who carries which.
        check(GrenadeModel.For(true, false, 0, 0) == GrenadeSpec.M67 && GrenadeModel.For(true, true, 1, 1) == GrenadeSpec.M67, "you: the M67 on any map, either side");
        check(GrenadeModel.For(false, true, 0, 0) == GrenadeSpec.M67 && GrenadeModel.For(false, true, 1, 1) == GrenadeSpec.M67, "your side: the M67");
        check(GrenadeModel.For(false, true, 1, 0) == GrenadeSpec.Rgd5 && GrenadeModel.For(false, true, 0, 1) == GrenadeSpec.Rgd5, "the enemy: the RGD-5");
        check(GrenadeModel.For(false, false, 1, 0) == null && GrenadeModel.For(false, true, 1, -1) == null && GrenadeModel.For(false, true, -1, 0) == null, "other maps, or no sides: the game's");

        foreach (var g in GrenadeSpec.All)
        {
            check(g.DamageAt(0f) == g.Damage && Math.Abs(g.DamageAt(g.Kill) - GrenadeSpec.Soldier) < 0.01f && g.DamageAt(g.End) == 0f, g.Name + ": full, deadly, over");
            check(g.DamageAt(g.Kill - 0.1f) > GrenadeSpec.Soldier && g.DamageAt(g.Kill + 0.1f) < GrenadeSpec.Soldier, g.Name + ": deadly to " + g.Kill + " m and no further");
            for (float d = 0f; d < 20f; d += 0.25f) if (g.DamageAt(d + 0.25f) > g.DamageAt(d)) check(false, g.Name + ": more damage further out at " + d);
            check(g.Fuse > 2.5f && g.PushEnd > g.End, g.Name + ": soldiers can run (they start 2 s before), and it pushes further than it hurts");
        }
        check(GrenadeSpec.M67.Kill > GrenadeSpec.Rgd5.Kill && GrenadeSpec.M67.Fuse > GrenadeSpec.Rgd5.Fuse, "the M67 is the heavier one with the longer fuse");

        // The models, in metres: size of the real ones, every face turned outwards, the pin's ring on the side the left hand comes from.
        var file = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "..", "..", "assets", "weapons", "grenades.bin")));
        foreach (var g in GrenadeSpec.All)
        {
            int wrong = 0, all = 0;
            foreach (var name in new[] { g.Piece, g.Lever, g.Pin })
            {
                var m = file.Pieces[name]; all += m.Tris.Length / 3;
                for (int i = 0; i < m.Tris.Length; i += 3)
                {
                    Func<int, int, float> at = (k, c) => m.Pos[m.Tris[i + k] * 3 + c]; var e = new float[3]; var f = new float[3]; for (int c = 0; c < 3; c++) { e[c] = at(1, c) - at(0, c); f[c] = at(2, c) - at(0, c); }
                    float dot = 0f; for (int c = 0; c < 3; c++) dot += (e[(c + 1) % 3] * f[(c + 2) % 3] - e[(c + 2) % 3] * f[(c + 1) % 3]) * m.Normal[m.Tris[i] * 3 + c]; if (dot < 0f) wrong++;
                }
            }
            check(wrong == 0, g.Name + ": " + wrong + " faces turned inside out"); check(all < 2500, g.Name + ": " + all + " triangles");
            var b = file.Pieces[g.Piece]; var y = Enumerable.Range(0, b.Count).Select(i => b.Pos[i * 3 + 1]).ToArray(); var z = Enumerable.Range(0, b.Count).Select(i => b.Pos[i * 3 + 2]).ToArray();
            float tall = y.Max() - y.Min(), wide = z.Max() - z.Min(); bool big = g == GrenadeSpec.M67;
            check(Math.Abs(tall - (big ? 0.090f : 0.117f)) < 0.005f && Math.Abs(wide - (big ? 0.064f : 0.059f)) < 0.005f, g.Name + ": " + tall + " m tall, " + wide + " m wide");
            var p = file.Pieces[g.Pin]; var seats = Enumerable.Range(0, p.Count).Select(i => GrenadeModel.Seat(p.Pos[i * 3], p.Pos[i * 3 + 1], p.Pos[i * 3 + 2])).ToArray();
            check(-seats.Min(s => s[0]) > seats.Max(s => s[0]) && seats.Min(s => s[2]) > 0f, g.Name + ": the ring is left of the fuze");
            var l = file.Pieces[g.Lever]; var up = Enumerable.Range(0, l.Count).Select(i => GrenadeModel.Seat(l.Pos[i * 3], l.Pos[i * 3 + 1], l.Pos[i * 3 + 2])[1]).ToArray(); check(up.Max() > 0.03f && up.Max() > -up.Min(), g.Name + ": the lever lies on top");
        }
        Console.WriteLine("GrenadeTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
