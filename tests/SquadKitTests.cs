using System;
using System.IO;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.SquadKitModel;

static class SquadKitTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL SquadKitTests " + what); } }

    public static int Run(string src)
    {
        // Which of the game's each stands in for, and who has it.
        check(M.Of("Smoke Grenade") == KitItem.Smoke && M.Of("Medic Bag") == KitItem.Medic && M.Of("Ammo Bag") == KitItem.Ammo && M.Of("Wrench") == KitItem.Tools && M.Of("Frag") == null && M.Of(null) == null, "the game's four and no other");
        check(M.Has(true, false) && M.Has(true, true) && M.Has(false, true) && !M.Has(false, false), "you everywhere, soldiers on our own maps");
        var kinds = (KitItem[])Enum.GetValues(typeof(KitItem));
        check(kinds.Select(M.Name).Distinct().Count() == 4 && kinds.Count(M.Bag) == 2, "names, two bags");
        foreach (var k in kinds) check(File.Exists(Path.Combine(src, "..", "..", "assets", "art", M.Picture(k).Substring(4))), M.Name(k) + ": its picture " + M.Picture(k));

        // Turned, never mirrored: a mirrored model would be inside out.
        foreach (var k in kinds)
        {
            var x = M.Seat(k, 1f, 0f, 0f); var y = M.Seat(k, 0f, 1f, 0f); var z = M.Seat(k, 0f, 0f, 1f);
            float det = x[0] * (y[1] * z[2] - y[2] * z[1]) - x[1] * (y[0] * z[2] - y[2] * z[0]) + x[2] * (y[0] * z[1] - y[1] * z[0]); check(Math.Abs(det - 1f) < 1e-5f, M.Name(k) + " turned, not mirrored: " + det);
        }

        // A thrown bag opens once, when it lies still; on a truck bed it takes longer.
        check(!M.Opens(0f, true) && M.Opens(M.OpensAfter, true) && !M.Opens(M.OpensAfter, false) && M.Opens(M.OpensAnyway, false), "opens when it lies still");
        // The tool box: comes along when he moves on, never where he stands.
        check(M.Comes(false, 0f) && !M.Comes(true, 1f) && M.Comes(true, M.ToolsNear + 0.1f), "one tool box each, comes along");
        check(M.ToolsAt.All(p => Math.Sqrt(p[0] * p[0] + p[1] * p[1]) > 0.6 && p[1] <= 0f && Math.Sqrt(p[0] * p[0] + p[1] * p[1]) < M.ToolsNear), "beside or behind him, not between him and the vehicle");

        // The models, in metres: sizes, every face turned outwards, and light enough.
        var file = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "..", "..", "assets", "weapons", "kit.bin")));
        var names = new[] { "m18", "m18_white", "m18_yellow", "m18_lever", "m18_pin", "can", "can_open", "bag", "bag_open", "wrench", "tools" };
        foreach (var name in names)
        {
            check(file.Pieces.ContainsKey(name), name + " is in the file"); if (!file.Pieces.ContainsKey(name)) continue;
            var m = file.Pieces[name]; int wrong = 0;
            for (int i = 0; i < m.Tris.Length; i += 3)
            {
                // Slivers under a tenth of a square millimetre don't count: nobody sees them.
                Func<int, int, float> at = (k, c) => m.Pos[m.Tris[i + k] * 3 + c]; var e = new float[3]; var f = new float[3]; for (int c = 0; c < 3; c++) { e[c] = at(1, c) - at(0, c); f[c] = at(2, c) - at(0, c); }
                float dot = 0f; for (int c = 0; c < 3; c++) dot += (e[(c + 1) % 3] * f[(c + 2) % 3] - e[(c + 2) % 3] * f[(c + 1) % 3]) * m.Normal[m.Tris[i] * 3 + c]; if (dot < -2e-5f) wrong++;
            }
            check(wrong == 0, name + ": " + wrong + " faces turned inside out"); check(m.Tris.Length / 3 < 4500, name + ": " + m.Tris.Length / 3 + " triangles");
        }
        Func<string, int, float[]> reach = (n, c) => { var p = file.Pieces[n]; var v = Enumerable.Range(0, p.Count).Select(i => p.Pos[i * 3 + c]).ToArray(); return new[] { v.Min(), v.Max() }; };
        check(reach("m18", 1)[1] - reach("m18", 1)[0] > 0.13f && reach("m18", 1)[1] - reach("m18", 1)[0] < 0.15f && reach("m18", 0)[1] - reach("m18", 0)[0] < 0.066f, "the M18's size (146 x 63 mm with its fuze)");
        foreach (var k in new[] { KitItem.Medic, KitItem.Ammo })
        {
            var s = M.Size(k); float foot = reach(M.Closed(k), 1)[0]; check(Math.Abs(foot - reach(M.Open(k), 1)[0]) < 0.002f, M.Name(k) + ": stands on the same foot open and closed");
            for (int c = 0; c < 3; c++) { var r = reach(M.Closed(k), c); check(s[c] <= r[1] - r[0] + 0.005f && s[c] > (r[1] - r[0]) * 0.85f, M.Name(k) + ": what it bumps with fits the model, side " + c + ": " + s[c] + " of " + (r[1] - r[0])); }
            check(reach(M.Open(k), 1)[1] > reach(M.Closed(k), 1)[1], M.Name(k) + ": higher when open");
        }
        check(Math.Abs(0.091f + reach("can", 1)[0]) < 0.002f && Math.Abs(0.091f + reach("bag", 1)[0]) < 0.002f, "the ground is looked for from their foot (SquadKit.Landing)");
        check(M.Mark(true) != M.Mark(false), "yellow for the vehicle");
        Console.WriteLine("SquadKitTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
