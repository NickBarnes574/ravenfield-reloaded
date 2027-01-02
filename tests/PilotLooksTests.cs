using System;
using System.Linq;
using RavenfieldController;

static class PilotLooksTests
{
    static int run, failed;
    static void True(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL PilotLooks: " + what); } }
    static float Area(ScopePicture p) { float s = 0f; for (int t = 0; t < p.Triangles.Count; t += 3) { var a = p.Points[p.Triangles[t]]; var b = p.Points[p.Triangles[t + 1]]; var c = p.Points[p.Triangles[t + 2]]; s += Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) / 2f; } return s; }
    static void Sound(ScopePicture p, string what) { True(p.Triangles.Count > 0 && p.Triangles.Count % 3 == 0 && p.Triangles.All(i => i >= 0 && i < p.Points.Count) && p.Points.All(q => !float.IsNaN(q.X) && !float.IsNaN(q.Y)) && p.Points.Count < 65000, what); }

    public static int Run()
    {
        True(PilotLooks.Of("huey") == PilotLook.Bare && PilotLooks.Of("littlebird") == PilotLook.Open && PilotLooks.Of("blackhawk") == PilotLook.Open && PilotLooks.Of("cobra") == PilotLook.Cobra && PilotLooks.Of("mi24") == PilotLook.Hind && PilotLooks.Of("apache") == PilotLook.Eye && PilotLooks.Of(null) == PilotLook.Full, "each its own");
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
        Func<float, bool, ScopePicture> aim = (r, k) => { var p = new ScopePicture { Soft = 0.002f }; PilotLooks.Aim(p, 0.0019f, 0.1f, -0.1f, k, r, PilotLooks.Green); return p; }; Sound(aim(1f, true), "rocket mark"); Sound(aim(0f, false), "gun mark, empty"); True(Area(aim(0.4f, false)) < Area(aim(1f, false)), "fills");
        Func<float, ScopePicture> asp = m => { var p = new ScopePicture { Soft = 0.002f }; PilotLooks.Asp(p, 0.0019f, 0f, 0f, m, 1f, PilotLooks.Green); return p; }; Sound(asp(0f), "no distance"); True(Area(asp(0f)) < Area(asp(300f)) && Area(asp(300f)) < Area(asp(1500f)) && Math.Abs(Area(asp(2000f)) - Area(asp(9000f))) < 0.0001f, "distance arc");
        Func<float, float, float[]> at = (r, u) => new[] { r / 28f, u / 28f }; var l = new ScopePicture { Soft = 0.002f }; PilotLooks.Level(l, at, PilotLooks.Green, true); Sound(l, "level"); l = new ScopePicture(); PilotLooks.Level(l, (r, u) => null, PilotLooks.Green, true); True(l.Points.Count == 0, "level behind you");

        foreach (float d in new[] { -179f, -1f, 0f, 44f, 180f, 359f }) { var h = new ScopePicture { Soft = 0.002f }; PilotLooks.Helmet(h, d, -30f, PilotLooks.Green); Sound(h, "helmet " + d); var t = PilotLooks.Tape(d); True(t.Count >= 2 && t.Count <= 3 && t.All(q => Math.Abs(q.Value) <= PilotLooks.TapeWide + 0.001f), "tape " + d); }
        var n = PilotLooks.Tape(0f); True(n[0].Key == "33" && n[1].Key == "N" && n[1].Value == 0f && n[2].Key == "03", "north"); True(PilotLooks.Heading(-1f) == "359" && PilotLooks.Heading(359.7f) == "000" && PilotLooks.Heading(7f) == "007", "heading");
        var o = new ScopePicture(); PilotLooks.Nose(o, 0f, 0.01f, PilotLooks.Green); True(o.Points.Count == 0, "no diamond while he looks ahead"); PilotLooks.Nose(o, 0.3f, 0f, PilotLooks.Green); True(o.Points.Count > 0, "diamond while he looks away");
        Console.WriteLine("PilotLooksTests: " + (run - failed) + "/" + run); return failed;
    }
}
