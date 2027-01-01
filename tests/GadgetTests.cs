using System;
using System.IO;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.GadgetModel;

static class GadgetTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL GadgetTests " + what); } }
    static bool Near(float a, float b) { return Math.Abs(a - b) < 0.01f; }

    public static int Run(string src)
    {
        // The mine's fan: deadly in front, thinner at its edges, nothing behind.
        check(Near(M.Ahead(M.Kill, 0f, 0f), GrenadeSpec.Soldier) && M.Ahead(M.Kill - 1f, 0f, 0f) > GrenadeSpec.Soldier && M.Ahead(M.Kill + 1f, 0f, 0f) < GrenadeSpec.Soldier, "deadly to Kill and no further");
        check(M.Ahead(M.End, 0f, 0f) == 0f && M.Ahead(M.End - 1f, 0f, 0f) > 0f, "over at End");
        check(Near(M.Ahead(10f, M.Half, 0f), M.Ahead(10f, 0f, 0f)) && Near(M.Ahead(10f, -12f, 0f), M.Ahead(10f, 12f, 0f)), "the same all over the fan, both sides");
        check(M.Ahead(10f, M.Half + M.Fade / 2f, 0f) < M.Ahead(10f, M.Half, 0f) && M.Ahead(10f, M.Half + M.Fade, 0f) == 0f && M.Ahead(4f, 180f, 0f) == 0f && M.Ahead(4f, 90f, 0f) == 0f, "thins out at the edge, none beside or behind");
        check(M.Ahead(10f, 0f, 3f) > 0f && M.Ahead(10f, 0f, 6f) == 0f && M.Ahead(10f, 0f, -6f) == 0f, "low over the ground: not the floor above or below");
        for (float d = 0.5f; d < 40f; d += 0.5f) if (M.Ahead(d + 0.5f, 0f, 0f) > M.Ahead(d, 0f, 0f) || M.Around(d + 0.5f) > M.Around(d)) check(false, "more damage further out at " + d);
        check(M.Around(0f) == M.Damage && Near(M.Around(M.BackKill), GrenadeSpec.Soldier) && M.Around(M.BackEnd) == 0f, "the blast itself: close to it only");
        check(M.PushEnd > M.BackEnd && M.Friends < 0.5f, "pushes further than it hurts; your side gets less");

        // What sets it off by itself.
        check(!M.Trips(1f, 3f, 0f, 0f) && M.Trips(M.Arms, 3f, 0f, 0f), "only once it is armed");
        check(M.Trips(9f, M.TripTo, M.TripHalf, 0f) && !M.Trips(9f, M.TripTo + 0.1f, 0f, 0f) && !M.Trips(9f, 3f, M.TripHalf + 1f, 0f) && !M.Trips(9f, 3f, 180f, 0f) && !M.Trips(9f, 3f, 0f, 3f), "in front, close, on the same floor");
        check(M.TripTo < M.Kill && M.TripHalf < M.Half, "whoever sets it off is inside its deadly part");

        // The log's reasons agree with the rules.
        for (float d = 0f; d < 40f; d += 2f) for (float a = 0f; a <= 180f; a += 10f) for (float up = -8f; up <= 8f; up += 2f)
            if ((M.Spared(d, a, up) == null) != (M.Share(d, a, up) > 0f) || (M.Ignored(d, a, up) == null) != M.Trips(M.Arms, d, a, up)) check(false, "reason at " + d + " m, " + a + " degrees, " + up + " m up");
        check(M.Spared(40f, 0f, 0f) == "too far" && M.Spared(10f, 90f, 0f) == "beside the fan" && M.Spared(10f, 0f, 9f) == "too high or too low" && M.NoStand(true, 1f, false, false) == null && M.NoStand(true, 0.5f, false, false) == "too steep", "reasons by name");

        // Where it stands.
        check(M.Holds(true, 1f, false, false) && M.Holds(true, 0.75f, false, false) && !M.Holds(true, 0.5f, false, false) && !M.Holds(false, 1f, false, false) && !M.Holds(true, 1f, true, false) && !M.Holds(true, 1f, false, true), "flat enough, dry, nothing in between");
        check(M.Reach[0] < M.BackKill && M.Reach.SequenceEqual(M.Reach.OrderByDescending(x => x)), "as far as your arm goes first, then closer");

        check(M.OwnPrefab.StartsWith(GunSpec.OwnPrefab) && M.Name(GadgetKind.C4) == "C4" && M.Name(GadgetKind.Claymore) == "Claymore", "names");
        check(!GunSpec.All.Any(g => g.Name == M.Claymore || g.Name == M.C4 || g.Prefab == M.OwnPrefab), "no gun has them");
        check(M.Lit(0f) && !M.Lit(0.5f), "the lamp blinks");

        // Turned, never mirrored: a mirrored model would be inside out, and FRONT TOWARD ENEMY unreadable.
        foreach (GadgetKind k in Enum.GetValues(typeof(GadgetKind))) foreach (var s in new[] { M.InHand(k), M.Placed(k) }) check(s.Length == 6 && s[0] * s[1] * s[2] == 1f, k + " is turned, not mirrored");
        check(M.Placed(GadgetKind.Claymore)[2] == 1f && M.InHand(GadgetKind.C4)[2] == 1f, "front ahead on the ground, the receiver to you in the hand");

        // The models, in metres: about the size of the real ones, every face turned outwards.
        var file = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "..", "..", "assets", "weapons", "gadgets.bin"))); int all = 0;
        foreach (var name in new[] { "c4", "c4_lamp", "c4_det", "c4_detlamp", "c4_lever", "clay", "clay_legs", "clay_folded", "clay_det", "clay_lever" })
        {
            check(file.Pieces.ContainsKey(name), name + " is in the file"); if (!file.Pieces.ContainsKey(name)) continue; var m = file.Pieces[name]; int wrong = 0; all += m.Tris.Length / 3;
            for (int i = 0; i < m.Tris.Length; i += 3)
            {
                Func<int, int, float> at = (k, c) => m.Pos[m.Tris[i + k] * 3 + c]; var e = new float[3]; var f = new float[3]; for (int c = 0; c < 3; c++) { e[c] = at(1, c) - at(0, c); f[c] = at(2, c) - at(0, c); }
                float dot = 0f; for (int c = 0; c < 3; c++) dot += (e[(c + 1) % 3] * f[(c + 2) % 3] - e[(c + 2) % 3] * f[(c + 1) % 3]) * m.Normal[m.Tris[i] * 3 + c]; if (dot < 0f) wrong++;
            }
            check(wrong == 0, name + ": " + wrong + " faces against their normal");
        }
        Func<string, int, float[]> span = (n, c) => { var q = Enumerable.Range(0, file.Pieces[n].Count).Select(i => file.Pieces[n].Pos[i * 3 + c]).ToArray(); return new[] { q.Min(), q.Max() }; };
        check(span("clay", 0)[1] - span("clay", 0)[0] > 0.20f && span("clay", 0)[1] - span("clay", 0)[0] < 0.24f, "the mine is 21.6 cm wide");
        check(span("clay_legs", 1)[0] < -M.Stands && span("clay", 1)[0] > -M.Stands, "its legs reach into the ground, the body stays above it");
        check(-span("c4", 2)[0] <= -M.Placed(GadgetKind.C4)[5] + 0.0005f, "C4 lies flush on the wall");
        check(all < 8000, "light enough: " + all + " triangles");
        check(File.Exists(Path.Combine(src, "..", "..", "assets", "art", "c4.png")) && File.Exists(Path.Combine(src, "..", "..", "assets", "art", "claymore.png")), "pictures for the lists");

        Console.WriteLine("Gadgets: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
