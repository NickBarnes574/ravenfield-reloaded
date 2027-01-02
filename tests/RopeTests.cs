using System;
using System.IO;
using RavenfieldController;
using M = RavenfieldController.RopeModel;

static class RopeTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL RopeTests " + what); } }
    public static int Run(string src)
    {
        check(M.Not(true, 10f, 12f, true, true, true) == null, "a good edge holds");
        check(M.Not(false, 0f, 0f, false, false, false) == M.NoEdge, "no edge is said first");
        check(M.Not(true, 24f, 25.5f, true, true, true) == M.TooHigh, "longer than the rope");
        check(M.Not(true, 2f, 2f, true, true, true) == M.TooLow, "too low");
        check(M.Not(true, 10f, 10f, false, true, true) == M.NoRoom, "a thin wall");
        check(M.Not(true, 10f, 10f, true, false, true) == M.NoFoot, "no foot");
        check(M.Not(true, 10f, 10f, true, true, false) == M.Blocked, "blocked");
        check(M.Input(0f) == 0f && M.Input(5f) == M.Input(1f), "stick is held to one");
        check(Math.Abs(M.Input(1f) * M.Game - M.Up) < 1e-4f && Math.Abs(M.Input(-1f) * M.Game + M.Down) < 1e-4f, "speeds");
        check(M.Seconds(20f, true) < 13f && M.Seconds(20f, false) < M.Seconds(20f, true), "20 m takes no longer than 13 s");
        // the line of soldiers never locks up: whoever is furthest along always moves, and two at the same height never both wait
        foreach (bool up in new[] { true, false })
        {
            float[] h = { 0f, 0f, 0f, 1f, 5f };
            for (int i = 0; i < h.Length; i++) for (int j = 0; j < h.Length; j++) if (i != j) check(!(M.Waits(h[i], i, h[j], j, up) && M.Waits(h[j], j, h[i], i, up)), "both wait " + i + " " + j + " " + up);
            int go = 0; for (int i = 0; i < h.Length; i++) { bool w = false; for (int j = 0; j < h.Length; j++) if (i != j) w |= M.Waits(h[i], i, h[j], j, up); if (!w) go++; } check(go >= 1, "somebody moves");
        }
        check(M.Waits(3f, 1, 4f, 2, true) && !M.Waits(3f, 1, 6f, 2, true) && !M.Waits(3f, 1, 2f, 2, true), "only who is close ahead counts");
        check(M.StepsOff(9.97f, 10f, 1f, 2f) && !M.StepsOff(9.97f, 10f, 0f, 2f) && !M.StepsOff(9f, 10f, 1f, 2f), "off at the top only when pushing on");
        check(M.StepsOff(0f, 10f, -1f, 2f) && !M.StepsOff(0f, 10f, -1f, 0.1f) && !M.StepsOff(0f, 10f, 1f, 2f), "off at the foot, not at once");
        // the throw
        check(M.Flight(3f) >= .5f && M.Flight(40f) <= 1.5f && M.Arc(20f, 0f) == 0f && Math.Abs(M.Arc(20f, 1f)) < 1e-4f && M.Arc(20f, .5f) > 2f, "flies in a bow that starts at the hand and ends at the edge");
        var clank = M.Clank(); float loud = 0f, end = 0f; for (int i = 0; i < clank.Length; i++) { float a = Math.Abs(clank[i]); loud = Math.Max(loud, a); if (i > clank.Length * 9 / 10) end = Math.Max(end, a); } check(loud > .4f && loud <= 1f && end < .03f, "the clank is heard and dies away " + loud + " " + end);
        // what it looks like
        var file = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "..", "..", "assets", "weapons", M.File + ".bin"))); foreach (var n in new[] { "hook", "rope_knot", "rope_bit" }) check(file.Pieces.ContainsKey(n), "piece " + n);
        foreach (var x in new[] { new { N = "rope_knot", L = .5f }, new { N = "rope_bit", L = .1f } }) { var p = file.Pieces[x.N]; float lo = 9f, hi = -9f; for (int i = 0; i < p.Count; i++) { lo = Math.Min(lo, p.Pos[i * 3 + 2]); hi = Math.Max(hi, p.Pos[i * 3 + 2]); } check(Math.Abs(lo) < .005f && Math.Abs(hi - x.L) < .005f, x.N + " fits end to end: " + lo + " to " + hi); }
        check(File.Exists(Path.Combine(src, "..", "..", "assets", "art", "hook.png")), "its picture");
        Console.WriteLine("RopeTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
