using System;
using RavenfieldController;
using M = RavenfieldController.RopeModel;

static class RopeTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL RopeTests " + what); } }
    public static int Run()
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
        Console.WriteLine("RopeTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
