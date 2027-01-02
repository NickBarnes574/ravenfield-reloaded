using System;
using System.IO;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.KnifeModel;

static class KnifeTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL KnifeTests " + what); } }

    public static int Run(string src)
    {
        // Whom it reaches.
        check(M.Reaches(1.5f, 0f, 10f) && !M.Reaches(2.5f, 0f, 0f) && !M.Reaches(1.5f, 0f, 60f) && !M.Reaches(1f, 2.5f, 0f) && M.Reaches(0.3f, -0.4f, 80f), "right in front of you, or touching you");
        check(M.Reaches(1.5f, -1.2f, 0f), "one lying at your feet"); check(M.Rank(1f, 5f) < M.Rank(1.8f, 5f) && M.Rank(1.5f, 0f) < M.Rank(1.2f, 35f), "the one you look at");

        // One stab or two.
        check(M.Quiet(false, -1f) && M.Quiet(true, 1f) && !M.Quiet(true, -1f) && !M.Quiet(true, 0f), "quiet: he doesn't know, or from behind");
        check(M.Deadly(true, false) && M.Deadly(false, true) && !M.Deadly(false, false), "deadly: quiet, or he is down");
        check(M.Damage(true, 100f) > 100f && M.Damage(true, 300f) > 300f && M.Damage(false, 100f) < 100f && M.Damage(false, 100f) * 2f > 100f && M.Push > 100f, "facing you: knocked down, dead at the second"); check(M.Dog > So09DogModel.Health, "a dog dies at once");

        // Who notices: near ears don't count, eyes do.
        check(AiTacticsModel.Witness(4f, -1f, true, false) && !AiTacticsModel.Witness(4f, -1f, true, false, true) && AiTacticsModel.Witness(4f, 1f, true, false, true) && !AiTacticsModel.Witness(4f, 1f, false, false, true), "a quiet kill is seen, never heard");

        // The stab: over before the game gives your gun back, furthest forward when it hits, without jumps.
        check(M.Lasts < 0.7f && M.Hits < M.Lasts && Enumerable.Range(0, 63).Select(i => M.Pose(i * 0.01f)[2]).Max() <= M.Pose(M.Hits)[2] + 1e-5f, "furthest forward at the hit");
        check(M.Pose(0f)[1] < -0.3f && M.Pose(M.Lasts)[1] < -0.3f && M.Pose(5f)[1] < -0.3f, "starts and ends below the picture");
        float most = 0f; for (float t = 0f; t < M.Lasts; t += 0.005f) { var a = M.Pose(t); var b = M.Pose(t + 0.005f); for (int k = 0; k < 3; k++) most = Math.Max(most, Math.Abs(a[k] - b[k])); } check(most < 0.02f, "no jumps: " + most);

        check(M.Bones.Length == M.Turned.Length && M.Turned.Concat(new[] { M.GripTurned }).All(q => Math.Abs(q.Sum(x => x * x) - 1f) < 1e-3f), "the arm's bones, each turned"); check(File.Exists(Path.Combine(src, "..", "..", "assets", "art", M.Art.Substring(4))), "its picture");

        // The model, in metres.
        var file = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "..", "..", "assets", "weapons", M.File + ".bin"))); check(file.Pieces.ContainsKey(M.Piece), "in the file"); var m = file.Pieces[M.Piece]; int wrong = 0;
        for (int i = 0; i < m.Tris.Length; i += 3)
        {
            Func<int, int, float> at = (k, c) => m.Pos[m.Tris[i + k] * 3 + c]; var e = new float[3]; var f = new float[3]; for (int c = 0; c < 3; c++) { e[c] = at(1, c) - at(0, c); f[c] = at(2, c) - at(0, c); }
            float dot = 0f; for (int c = 0; c < 3; c++) dot += (e[(c + 1) % 3] * f[(c + 2) % 3] - e[(c + 2) % 3] * f[(c + 1) % 3]) * m.Normal[m.Tris[i] * 3 + c]; if (dot < -2e-7f) wrong++;
        }
        check(wrong == 0, wrong + " faces turned inside out"); check(m.Tris.Length / 3 < 4500, m.Tris.Length / 3 + " triangles");
        var z = Enumerable.Range(0, m.Count).Select(i => m.Pos[i * 3 + 2]).ToArray(); check(z.Max() - z.Min() > 0.29f && z.Max() - z.Min() < 0.32f && z.Max() > 0.2f, "30 cm long, the point ahead");
        Console.WriteLine("KnifeTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
