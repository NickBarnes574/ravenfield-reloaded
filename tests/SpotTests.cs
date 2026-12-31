// Spotting indicators (SpotModel.cs): direction, filling, red and fading, which arrows show.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.SpotModel;

static class SpotTests
{
    static int run, failed;
    static void Eq(object want, object got, string what) { run++; if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL SpotTests " + what + ": want [" + want + "] got [" + got + "]"); } }
    static void True(bool b, string what) { Eq(true, b, what); }
    static void Near(float want, float got, string what) { run++; if (Math.Abs(want - got) > 0.01f) { failed++; Console.WriteLine("FAIL SpotTests " + what + ": want " + want + " got " + got); } }
    static SpotEntry E(SpotKind k, float sure, bool you = true, float now = 10f) { var e = new SpotEntry { Kind = k }; e.Hear(sure, you, now); return e; }
    static string Pick(float now, SpotEntry[] e, params float[] a) { return string.Join(",", M.Pick(e, a, now).Select(i => i.ToString()).ToArray()); }

    public static int Run()
    {
        // Clockwise from straight ahead, whichever way you look.
        Near(0f, M.Angle(0f, 1f, 0f, 5f), "ahead"); Near(90f, M.Angle(0f, 1f, 5f, 0f), "right"); Near(-90f, M.Angle(0f, 1f, -5f, 0f), "left");
        Near(180f, Math.Abs(M.Angle(0f, 1f, 0f, -5f)), "behind"); Near(-90f, M.Angle(1f, 0f, 0f, 5f), "looking east, he is north");
        Near(20f, M.Angle((float)Math.Sin(-3.0), (float)Math.Cos(-3.0), (float)Math.Sin(-3.0 + 20 * Math.PI / 180), (float)Math.Cos(-3.0 + 20 * Math.PI / 180)), "across the back");

        // Fills from the middle, never shrinks as it gets surer, whole at 1.
        Near(0f, M.HalfFill(0f), "empty"); Near(0.5f, M.HalfFill(1f), "full"); Near(0.5f, M.HalfFill(3f), "no more than full");
        for (int i = 1; i <= 100; i++) True(M.HalfFill(i / 100f) > M.HalfFill((i - 1) / 100f), "fill grows at " + i);

        // Noticing: comes in, amber, fades when the reports stop.
        var c = E(SpotKind.Camera, 0.4f);
        True(c.Step(10.05f, 0.05f) && c.Alpha > 0f && !c.Red(10.05f), "noticing"); Near(0.4f, c.Fill(10.05f), "as full as it is sure");
        c.Step(10.2f, 1f); Near(1f, c.Alpha, "fully in");
        True(c.Step(11f, 0.1f) && c.Alpha < 1f, "reports stopped: fading"); True(!c.Step(12f, 1f), "gone");
        // Seen: red and full, then away.
        var s = E(SpotKind.Soldier, 1f); True(s.Red(10f) && s.Red(11.3f) && !s.Red(11.5f), "red for a moment"); Near(1f, s.Fill(11f), "red is full"); True(s.Step(11.3f, 0.1f), "stays while red");
        s.Step(11.5f, 0.1f); True(!s.Step(12f, 1f), "then goes");
        // A camera that keeps seeing you stays red; one that lost you turns amber and shrinks.
        var k = E(SpotKind.Camera, 1f); k.Hear(1f, true, 15f); True(k.Red(16f), "still in view"); k.Hear(0.6f, false, 17f); True(!k.Red(17f) && k.You, "lost you, still about you"); Near(0.6f, k.Fill(17f), "shrinks");
        k.Hear(0.7f, false, 17.1f); True(!k.You, "surer of somebody else");
        // Next to nothing doesn't show.
        True(!E(SpotKind.Camera, 0.01f).Step(10f, 0.1f), "below the least");

        // Which arrows.
        Eq("1,0", Pick(10f, new[] { E(SpotKind.Soldier, 0.3f), E(SpotKind.Soldier, 0.8f) }, 0f, 90f), "surest first");
        Eq("1", Pick(10f, new[] { E(SpotKind.Soldier, 0.3f), E(SpotKind.Soldier, 0.8f) }, -4f, 5f), "same direction, one arrow");
        Eq("1", Pick(10f, new[] { E(SpotKind.Soldier, 0.3f), E(SpotKind.Vehicle, 0.8f) }, 179f, -179f), "also behind you");
        Eq("1,0", Pick(10f, new[] { E(SpotKind.Soldier, 0.3f), E(SpotKind.Camera, 0.8f) }, 0f, 0f), "a camera never hides an enemy");
        Eq("0", Pick(10f, new[] { E(SpotKind.Camera, 0.3f), E(SpotKind.Camera, 0.8f, false) }, 0f, 90f), "not about you: no arrow");
        Eq(M.Most, M.Pick(Enumerable.Range(0, 12).Select(i => E(SpotKind.Soldier, 0.5f)).ToArray(), Enumerable.Range(0, 12).Select(i => i * 30f).ToArray(), 10f).Count, "no more than five");

        foreach (var n in new[] { "assets/art/spot-enemy.png", "assets/art/spot-enemy-back.png", "assets/art/spot-sensor.png", "assets/art/spot-sensor-back.png", "assets/icons/security-camera.png", "assets/icons/tactical/marker-enemy-line.png" })
            True(System.IO.File.Exists(n), n);
        Console.WriteLine("SpotTests: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
