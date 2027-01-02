// The two marks of a turret you turn by looking (TurretSightModel.cs).
using System;
using System.Collections.Generic;
using RavenfieldController;
using C = RavenfieldController.CrosshairModel;
using M = RavenfieldController.TurretSightModel;

static class TurretSightTests
{
    static int run, failed;
    static void True(bool b, string what) { run++; if (!b) { failed++; Console.WriteLine("FAIL TurretSightTests " + what); } }
    static void Near(float want, float got, float by, string what) { True(Math.Abs(want - got) <= by, what + ": want " + want + " got " + got); }

    public static int Run()
    {
        // Closes near the middle, opens only further out.
        True(M.Laid(false, 4f) && !M.Laid(false, 7f) && M.Laid(true, 7f) && !M.Laid(true, 10f), "on target, with slack");
        float a = 0f; for (int i = 0; i < 30; i++) a = M.Close(a, true, 1f / 60f); True(a > 0.99f, "closes in half a second"); True(M.GapStep(0f) == 0 && M.GapStep(1f) == M.GapSteps && M.GapStep(2f) == M.GapSteps, "gap steps");
        True(M.LoadStep(0f) == 0 && M.LoadStep(0.5f) == M.LoadSteps / 2 && M.LoadStep(1f) == M.LoadSteps - 1, "load steps");

        // A wall in front of the gun counts, the hill far behind your target does not.
        Near(20f, M.Reach(20f, 300f), 0f, "wall"); Near(300f, M.Reach(900f, 300f), 0f, "beyond"); Near(1000f, M.Reach(2000f, 1000f), 0f, "sky");

        True(!M.Outside(960, 540, 10, 1920, 1080, 24) && M.Outside(10, 540, 10, 1920, 1080, 24) && M.Outside(960, 1070, 10, 1920, 1080, 24) && M.Outside(960, 540, -1, 1920, 1080, 24), "out of the picture");
        Near(0f, M.PointerAngle(1f, 0f, 0.1f), 0.01f, "right"); Near(-90f, M.PointerAngle(0f, 1f, 0.1f), 0.01f, "up"); Near(180f, M.PointerAngle(-0.1f, 0.9f, -1f), 0.01f, "behind, left"); Near(0f, M.PointerAngle(0.1f, -0.9f, -1f), 0.01f, "behind, right");

        // The ring lies between the lines without touching them, edges included; everything is clear of the spotting arrows.
        True(M.Ring + C.Line / 2f + C.Edge < M.Ticks - C.Edge - 2f, "air between ring and lines"); True(M.Ticks + M.TickLength + C.Edge < M.RangeAt && M.Ticks + M.TickLength + C.Edge < M.Pointer - M.PointerSize, "air outside the lines"); True(M.Pointer + M.PointerSize < C.Room, "inside the spotting arrows");
        foreach (float s in new[] { 0.667f, 1f, 1.333f, 2f })
        {
            var l = new List<CrosshairBox>(); M.AimBoxes(s, l); True(l.Count == 4, "four lines"); Near(0f, l[0].X + l[1].X + l[1].W, 0.001f, "left = right at " + s); Near(0f, l[2].Y + l[3].Y + l[3].H, 0.001f, "up = down at " + s); Near(0f, l[0].Y + l[0].H / 2f, 0.001f, "level at " + s);
        }

        // The ring: open on the axes, closed when laid; the rim is wider.
        float r = M.Ring, d = r * 0.7071f;
        Near(0f, M.Quarters(r, 0f, r, 3f, 0f, M.OpenHalf), 0f, "gap to the right"); Near(1f, M.Quarters(d, d, r, 3f, 0f, M.OpenHalf), 0f, "quarter"); Near(1f, M.Quarters(r, 0f, r, 3f, 0f, M.ClosedHalf), 0f, "closed"); Near(0f, M.Quarters(0f, 0f, r, 3f, 0f, M.ClosedHalf), 0f, "empty middle");
        Near(0f, M.Quarters(r + 2.5f, 0f, r, 3f, 0f, M.ClosedHalf), 0f, "no rim"); Near(0.5f, M.Quarters(r + 2.5f, 0f, r, 3f, 1f, M.ClosedHalf), 0.001f, "rim");
        // Loading: clockwise from the top.
        Near(1f, M.Loaded(r, 0f, r, 3f, 0.3f), 0f, "a quarter in"); Near(0f, M.Loaded(0f, r, r, 3f, 0.3f), 0f, "not yet at the bottom"); Near(0f, M.Loaded(-r, 0f, r, 3f, 0.6f), 0f, "left is last"); Near(1f, M.Loaded(-r, 0f, r, 3f, 0.8f), 0f, "left comes"); Near(0f, M.Loaded(r, 0f, r, 3f, 0f), 0f, "empty");
        // The arrow: its tip to the right, the same above and below.
        Near(1f, M.Arrow(4.5f, 0f, 9f, 3f, 0f), 0f, "tip"); Near(0f, M.Arrow(-2f, 0f, 9f, 3f, 0f), 0f, "hollow"); Near(M.Arrow(0f, 4f, 9f, 3f, 0f), M.Arrow(0f, -4f, 9f, 3f, 0f), 0f, "symmetric");

        Console.WriteLine("TurretSightTests: " + (run - failed) + "/" + run); return failed;
    }
}
