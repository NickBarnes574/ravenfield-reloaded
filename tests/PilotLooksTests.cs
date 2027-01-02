using System;
using System.Linq;
using RavenfieldController;

static class PilotLooksTests
{
    static int run, failed;
    static void True(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL PilotLooks: " + what); } }
    static float Area(ScopePicture p) { float s = 0f; for (int t = 0; t < p.Triangles.Count; t += 3) { var a = p.Points[p.Triangles[t]]; var b = p.Points[p.Triangles[t + 1]]; var c = p.Points[p.Triangles[t + 2]]; s += Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) / 2f; } return s; }
    static ScopePicture Lines(ScopePicture p) { var o = new ScopePicture { Soft = p.Soft }; o.Points.AddRange(p.Points); for (int t = 0; t < p.Triangles.Count; t += 3) if (p.Points[p.Triangles[t]].A > 0.95f && p.Points[p.Triangles[t + 1]].A > 0.95f && p.Points[p.Triangles[t + 2]].A > 0.95f) o.Triangles.AddRange(p.Triangles.GetRange(t, 3)); return o; }      // without the dark edge, the glow and what is faint
    static void Sound(ScopePicture p, string what) { True(p.Triangles.Count > 0 && p.Triangles.Count % 3 == 0 && p.Triangles.All(i => i >= 0 && i < p.Points.Count) && p.Points.All(q => !float.IsNaN(q.X) && !float.IsNaN(q.Y)) && p.Points.Count < 65000, what); }

    public static int Run()
    {
        True(PilotLooks.Of("huey") == PilotLook.Bare && PilotLooks.Of("littlebird") == PilotLook.Open && PilotLooks.Of("blackhawk") == PilotLook.Open && PilotLooks.Of("mi17") == PilotLook.Open && PilotLooks.Of("cobra") == PilotLook.Cobra && PilotLooks.Of("mi24") == PilotLook.Hind && PilotLooks.Of("apache") == PilotLook.Cobra && PilotLooks.Of(null) == PilotLook.Full, "each its own");
        True(PilotLooks.Ink("littlebird") == PilotLooks.Pale && PilotLooks.Ink("huey") == null && PilotLooks.Ink("blackhawk") == null, "the Little Bird in the Huey sight's color");
        foreach (var s in VehicleSpec.All) if (s.Heli != null) { var k = PilotLooks.Of(s.Id); True(k != PilotLook.Full, s.Id + " has a look"); True(PilotLooks.OnGlass(k) == (s.Heli.HudGlass != null), s.Id + " has its glass"); True((k == PilotLook.Bare) == (s.Heli.SightR > 0f), s.Id + " has its sight"); }
        // The glass is before the eye, and the line one degree down, where the guns point, goes through it.
        foreach (var s in VehicleSpec.All) if (s.Heli != null && s.Heli.HudGlass != null)
        {
            var e = s.Heli.PilotEye; var g = s.Heli.HudGlass.Select(q => new[] { (q.X - e.X) / (q.Z - e.Z), (q.Y - e.Y) / (q.Z - e.Z) }).ToArray(); True(s.Heli.HudGlass.All(q => q.Z > e.Z + 0.2f), s.Id + " glass in front"); var dot = new ScopePicture { Soft = 0.0001f }; dot.Dot(0f, -0.01746f, 0.02f, PilotLooks.Green); float was = Area(dot); True(Math.Abs(Area(PilotLooks.Clip(dot, g)) - was) < was * 0.01f, s.Id + " aim in the glass");
        }

        // Cut at the edge: a square twice as large as the glass leaves the glass, either way round; what is outside goes.
        var sq = new ScopePicture { Soft = 0.0001f }; sq.Line(-1f, 0f, 1f, 0f, 1f, PilotLooks.Green); var box = new[] { new[] { -0.5f, -0.4f }, new[] { 0.5f, -0.4f }, new[] { 0.5f, 0.4f }, new[] { -0.5f, 0.4f } };
        var cut = PilotLooks.Clip(sq, box); Sound(cut, "cut"); True(Math.Abs(Area(cut) - 0.8f) < 0.001f, "cut size " + Area(cut)); True(Math.Abs(Area(PilotLooks.Clip(sq, box.Reverse().ToArray())) - 0.8f) < 0.001f, "other way round"); True(cut.Points.All(q => Math.Abs(q.X) < 0.5001f && Math.Abs(q.Y) < 0.4001f), "nothing outside");
        var far = new ScopePicture(); far.Dot(2f, 2f, 0.1f, PilotLooks.Green); True(PilotLooks.Clip(far, box).Triangles.Count == 0 && PilotLooks.Clip(sq, null).Triangles.Count == 0 && PilotLooks.Clip(sq, new[] { box[0], box[0], box[0] }).Triangles.Count == 0, "outside or no glass");
        var ar = PilotLooks.Around(box); True(ar[0] == -0.5f && ar[1] == -0.4f && ar[2] == 0.5f && ar[3] == 0.4f, "around");

        // The marks: whole while ready, a part while loading, and the distance arc grows with the distance.
        Func<float, bool, ScopePicture> aim = (r, k) => { var p = new ScopePicture { Soft = 0.002f }; PilotLooks.Aim(p, 0.0019f, 0.1f, -0.1f, k, r, PilotLooks.Green); return p; }; Sound(aim(1f, true), "rocket mark"); Sound(aim(0f, false), "gun mark, empty"); True(Area(Lines(aim(0.2f, false))) < Area(Lines(aim(0.6f, false))) && Area(Lines(aim(0.6f, false))) < Area(Lines(aim(1f, false))), "fills");
        Func<float, bool, float, ScopePicture> asp = (m, k, r) => { var p = new ScopePicture { Soft = 0.0005f }; PilotLooks.Asp(p, 0.0019f, 0f, 0f, m, k, r, PilotLooks.Amber); return p; }; Sound(asp(0f, true, 1f), "no distance"); True(Area(asp(200f, false, 1f)) < Area(asp(600f, false, 1f)) && Area(asp(600f, false, 1f)) < Area(asp(1500f, false, 1f)) && Math.Abs(Area(asp(0f, false, 1f)) - Area(asp(9000f, false, 1f))) < 0.0001f, "distance arc");
        // The measures of both sights in Digital Combat Simulator, in mil: Mi-24 80 to the sides, 50 up, 95 down; Huey 50 across, and no light outside the glass. Neither is red.
        Func<ScopePicture, float[]> ends = p => { var lit = p.Points.Where(q => q.A > 0.95f).ToList(); return new[] { lit.Min(q => q.X) / 0.0019f, lit.Max(q => q.X) / 0.0019f, lit.Min(q => q.Y) / 0.0019f, lit.Max(q => q.Y) / 0.0019f }; }; var g1 = ends(asp(0f, true, 1f)).Select(q => q / PilotLooks.AspSize).ToArray(); True(Math.Abs(g1[0] + 79f) < 2f && Math.Abs(g1[1] - 79f) < 2f && Math.Abs(g1[2] + 95f) < 2f && Math.Abs(g1[3] - 51f) < 3f, "grid " + string.Join(" ", g1.Select(q => q.ToString("0.0")).ToArray()));
        var x60 = PilotLooks.Reflex(0.0005f, 0.0019f, 1f); Sound(x60, "lit ring"); True(ends(x60).All(q => Math.Abs(Math.Abs(q) - 25f) < 1.5f), "50 mil across"); True(PilotLooks.Reflex(0.002f, 0.0019f, 0f).Points.Count == 0, "dark"); foreach (var q in new[] { PilotLooks.Amber, PilotLooks.Pale }) True(q[1] > 0.8f * q[0] && q[2] < q[1], "not red");
        // Lines of light: never thinner than two pixels at 720 lines, the dark edge and the glow lie under every line, and a closed ring has no seam.
        var hl = new HudLight(0.003f); hl.Line(-0.1f, 0f, 0.1f, 0f, 0f, PilotLooks.Green); hl.Ring(0f, 0f, 0.05f, 0.003f, PilotLooks.Green); hl.Dot(0f, 0f, 0.001f, PilotLooks.Green); var hp = new ScopePicture { Soft = 0.003f }; hl.Into(hp); Sound(hp, "light"); True(hl.Wide(0f) * 2f >= 0.0045f, "never thinner");
        int lastDark = hp.Points.FindLastIndex(q => q.G < 0.1f), firstLit = hp.Points.FindIndex(q => q.A > 0.99f); True(lastDark >= 0 && lastDark < firstLit, "edges under the lines"); True(hp.Points.All(q => q.A >= 0f && q.A <= 1f), "alpha");
        var ring = new HudLight(0.003f); ring.Ring(0f, 0f, 0.1f, 0.003f, PilotLooks.Green); var rp = new ScopePicture { Soft = 0.003f }; ring.Into(rp); True(rp.Points.All(q => Math.Abs(Math.Sqrt(q.X * q.X + q.Y * q.Y) - 0.1) < 0.031), "round");
        Func<float, float, float[]> at = (r, u) => new[] { r / 28f, u / 28f }; var l = new ScopePicture { Soft = 0.002f }; PilotLooks.Level(l, at, PilotLooks.Green); Sound(l, "level"); l = new ScopePicture(); PilotLooks.Level(l, (r, u) => null, PilotLooks.Green); True(l.Points.Count == 0, "level behind you");

        True(PilotLooks.Heading(-1f) == "359" && PilotLooks.Heading(359.7f) == "000" && PilotLooks.Heading(7f) == "007", "heading");
        Console.WriteLine("PilotLooksTests: " + (run - failed) + "/" + run); return failed;
    }
}
