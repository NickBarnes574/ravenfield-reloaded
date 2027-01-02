// What a gunner's sight and a pilot's view show (VehicleSightModel.cs).
using System;
using System.IO;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.VehicleSightModel;

static class VehicleSightTests
{
    static int run, failed;
    static void True(bool b, string what) { run++; if (!b) { failed++; Console.WriteLine("FAIL VehicleSightTests " + what); } }
    static void Near(float want, float got, float by, string what) { True(Math.Abs(want - got) <= by, what + ": want " + want + " got " + got); }
    static void Sound(ScopePicture p, string what)
    {
        True(p.Triangles.Count > 0 && p.Triangles.Count % 3 == 0 && p.Triangles.All(i => i >= 0 && i < p.Points.Count), what + ": triangles"); True(p.Points.Count < 65000, what + ": fits one mesh");
        True(p.Points.All(q => !float.IsNaN(q.X) && !float.IsNaN(q.Y) && q.A >= 0f && q.A <= 1f), what + ": numbers");
    }

    public static int Run(string src)
    {
        // Every vehicle its own sight, with a picture to go round it.
        var all = SightStyle.Every.ToList(); True(all.Select(s => s.Id).Distinct().Count() == all.Count, "one sight a vehicle"); True(SightStyle.Of("t72").Glass == SightGlass.Round && SightStyle.Of("abrams").Glass == SightGlass.Window, "round and wide");
        True(all.Where(s => s.Tube).Select(s => s.Id).SequenceEqual(new[] { "abrams" }), "only the Abrams has the old screen"); True(SightStyle.Of(null).Id == "abrams" && SightStyle.Of("nothing").Id == "abrams", "the game's own vehicles");
        foreach (var s in all)
        {
            True(s.Open != File.Exists(Path.Combine(src, "..", "..", "assets", "art", "sight-" + s.Id + ".png")), s.Id + " has a picture, or none around an open one"); True(s.Names.Length == s.Choices + 1 && s.Names[0] == "1X" && s.Names.Length <= 5, s.Id + " names"); for (int i = 1; i < s.Steps.Length; i++) True(s.Steps[i] > s.Steps[i - 1], s.Id + " steps rise");
            True(!s.Heat || s.IsHeat(s.Choices - 1) && s.Zoom(s.Choices - 1) == s.Steps[s.Steps.Length - 1] && !s.IsHeat(0), s.Id + " heat is the last step");
        }
        // A camera that can't draw is found before it crashes the game: the BTR-80's had an empty picture.
        Func<float, float, float, float, float, string> cam = (size, angle, near, far, m) => M.Unusable(100f, 5f, -900f, 0f, -0.1f, 0.99f, 1f, size, 1f, angle, near, far, m, m * 1.78f, m == 0f ? 0f : -1f, m == 0f ? 0f : -0.5f, m == 0f ? 0f : -1f);
        True(cam(1f, 60f, 0.25f, 4000f, 0.97f) == null && cam(1f, 6f, 0.1f, 4000f, 10.7f) == null, "a good camera, zoomed in too"); True(cam(1f, 60f, 0.25f, 4000f, 0f) == "an empty picture" && cam(0f, 60f, 0.25f, 4000f, 0.97f) == "no size" && cam(1f, 0f, 0.25f, 4000f, 0.97f) == "a wrong angle" && cam(1f, 60f, 5f, 4f, 0.97f) == "wrong planes" && cam(1f, float.NaN, 0.25f, 4000f, 0.97f) == "not a number", "bad cameras");
        True(string.Join(" ", SightStyle.Of("abrams").Names) == "1X 3X 10X HEAT" && string.Join(" ", SightStyle.Of("t72").Names) == "1X 8X", "words");

        // The glass: nearly the whole height; the window nearly the whole width, on every screen.
        True(M.HoleRound * M.Near > 1.0f && M.HoleHigh * M.Near < 1.087f, "height"); foreach (float a in new[] { 1.6f, 1.7778f, 2.37f }) { float half = a / 0.92f, w = M.HoleWide * M.Stretch(SightGlass.Window, a) * M.Near; True(w < half && w > half * 0.86f, "width at " + a); } Near(1f, M.Stretch(SightGlass.Round, 2.37f), 0f, "a circle stays one");
        // The tube bends nothing in the middle and never looks past the picture where you see it.
        Near(1f, M.Bulge(0f, 0f), 0f, "middle"); foreach (float k in new[] { 0.5f, 1f, 1.5f }) { float w = M.HoleWide * M.Near, h = M.HoleHigh * M.Near; True(w * M.Bulge(w, 0f, k) < 1.932f && h * M.Bulge(0f, h, k) < 1.087f, "edge at " + k); }

        // A shell falls: twice as far, twice the angle; none without gravity.
        Near(0f, M.Drop(500f, 400f, 0f), 0f, "straight"); Near(2f, M.Drop(600f, 400f, 1f) / M.Drop(300f, 400f, 1f), 0.001f, "falls"); Near(0.5f * 9.81f * 0.5625f, M.Drop(300f, 400f, 1f) * 0.3f, 0.01f, "metres at 300");

        // The blow: at once, gone soon, and never there before a shot.
        float t, x, y, sm, du; M.Jolt(0.01f, out t, out x, out y, out sm, out du); True(t < -1f && y > 0.02f && sm > 0.9f && du > 0.9f, "jolt"); M.Jolt(3f, out t, out x, out y, out sm, out du); True(t == 0f && x == 0f && y == 0f && sm == 0f && du == 0f, "over"); M.Jolt(-1f, out t, out x, out y, out sm, out du); True(t == 0f && sm == 0f, "before");

        // The dark edge never turns inside out, however sharp the corner.
        foreach (float c in new[] { 0.05f, 0.075f, 0.21f, 1f }) { float h = Math.Max(c, M.HoleHigh); var s = M.Shade(SightGlass.Window, 1.69f, h, c); True(s.Points.Where((q, i) => i % 2 == 0).Take(11).All(q => q.X >= 1.69f - c - 0.0001f && q.Y >= h - c - 0.0001f), "corner " + c); }

        // Nothing else writes over the numbers.
        True(M.Covers(M.PilotWords, -0.68f, -0.05f, -0.58f, 0f) && M.Covers(M.PilotWords, 0.6f, 0f, 0.8f, 0.1f) && !M.Covers(M.PilotWords, -0.1f, -0.05f, 0.1f, 0f) && !M.Covers(M.PilotWords, -0.68f, 0.07f, -0.58f, 0.12f) && !M.Covers(null, 0f, 0f, 1f, 1f), "over the pilot's numbers");
        var gw = M.GunnerWords(4, 0.66f, -0.66f); True(M.Covers(gw, 0.3f, 0.62f, 0.4f, 0.66f) && M.Covers(gw, -0.05f, -0.7f, 0.05f, -0.66f) && !M.Covers(gw, -0.1f, -0.1f, 0.1f, 0.1f), "over the gunner's words");

        // Pictures: whole triangles, small enough; the round one's corner is the circle itself.
        foreach (SightGlass g in new[] { SightGlass.Window, SightGlass.Round }) { float w = M.HalfWide(g), h = M.HalfHigh(g), c = M.Corner(g); Sound(M.Shade(g, w, h, c), g + " edge"); Sound(M.Worn(g, w, h, 1f), g + " glass"); Sound(M.Lines(w, h, c, 0.001f, 1f), g + " lines at 4K"); for (int i = 0; i < 8; i++) { var b = M.Band(w, h, c, i / 8f, 1f); True(b.Points.All(q => Math.Abs(q.X) <= w + 0.001f && Math.Abs(q.Y) <= h + 0.001f), "band inside"); } }
        Sound(M.Smoke(), "smoke"); Sound(M.Dust(), "dust"); foreach (float l in new[] { 0f, 0.4f, 1f }) { Sound(M.Gunner(0.002f, ScopeModel.Mil(7.5f), 400f, 1f, l, false, new[] { 0f, -0.1f }), "marks " + l); Sound(M.Gunner(0.002f, ScopeModel.Mil(60f), 400f, 1f, l, true, null), "marks of a missile " + l); }

        // The Shilka's rings: twice as fast, twice the lead; they fit its glass at both steps.
        float mil2 = ScopeModel.Mil(30f), mil5 = ScopeModel.Mil(12f); Near(2f, M.LeadRing(50f, 970f, mil2) / M.LeadRing(25f, 970f, mil2), 0.001f, "lead"); Near(51.5f, AntiAirRadar.Lead(50f, 970f), 0.1f, "50 m/s, thousandths"); True(AntiAirRadar.Lead(50f, 0f) == 0f, "no speed, no lead");
        foreach (float l in new[] { 0f, 0.4f, 1f }) foreach (float z in new[] { mil2, mil5 }) { var fl = M.Flak(0.002f, z, 970f, l); Sound(fl, "lead rings " + l); True(fl.Points.All(q => Math.Sqrt(q.X * q.X + q.Y * q.Y) < M.HoleRound), "lead rings inside the glass"); } True(all.Where(s => s.Lead).Select(s => s.Id).SequenceEqual(new[] { "shilka" }), "only the Shilka leads aircraft");

        // The M163's leads by itself: the mark falls behind the barrels by as much as the aircraft flies on while the shell is under way, and only by the shell's drop on one that hangs still.
        True(all.Where(s => s.Open).Select(s => s.Id).SequenceEqual(new[] { "m163" }), "only the M163 has an open sight"); float lx, ly; LeadSight.Mark(0f, 0f, 300f, 1030f, 1f, out lx, out ly); Near(0f, lx, 0f, "a still one"); Near(-M.Drop(300f, 1030f, 1f), ly, 0.001f, "only the drop");
        LeadSight.Mark(50f / 300f * 1000f, 0f, 300f, 1030f, 0f, out lx, out ly); Near(-AntiAirRadar.Lead(50f, 1030f), lx, 0.1f, "50 m/s across at 300 m: as the Shilka's ring has it"); float fx; LeadSight.Mark(50f / 500f * 1000f, 0f, 500f, 1030f, 0f, out fx, out ly); Near(lx, fx, 0.1f, "the same at 500 m");
        LeadSight.Mark(9000f, -9000f, 600f, 1030f, 0f, out lx, out ly); Near(LeadSight.Most, (float)Math.Sqrt(lx * lx + ly * ly), 0.1f, "never out of sight"); True(lx < 0f && ly > 0f, "behind the barrels"); LeadSight.Mark(500f, 500f, 0f, 1030f, 1f, out lx, out ly); True(lx == 0f && ly == 0f, "no distance, no lead");
        foreach (float z in new[] { ScopeModel.Mil(60f), mil2 }) { True(M.Diamonds(100f, z) >= M.Diamonds(300f, z) && M.Diamonds(300f, z) >= M.Diamonds(600f, z) && M.Diamonds(20f, z) <= M.DiamondsMost && M.Diamonds(0f, z) == M.Plain, "the nearer the wider"); foreach (float l in new[] { 0f, 0.4f, 1f }) Sound(M.Gyro(0.002f, M.Diamonds(150f, z), l), "diamonds " + l); } Sound(M.Bore(0.002f), "barrels");

        // The horizon: level flight has it in the middle, and looking away it is where it is.
        var pane = new[] { -0.4f, -0.5f, 0.4f, 0.2f }; True(M.Beside(pane, 0f, 0.3f, -0.9f, -0.6f) == 0f, "message under the glass stays"); float aside = M.Beside(pane, 0f, 0.3f, -0.6f, -0.45f); True(aside + 0.3f < -0.4f, "message beside the glass"); True(M.Beside(pane, 0.2f, 0.3f, -0.6f, -0.45f) - 0.3f > 0.4f, "the nearer side");
        True(M.Same(new[] { 0.003f, 0.002f, 1f }, new[] { 0.003f, 0.002f, 1.0005f }) && !M.Same(new[] { 0.003f, 0.002f, 1f }, new[] { 0.003f, 0.002f, 1.001f }) && !M.Same(null, new[] { 0.003f }), "built again only when something moved");
        Func<float, float, float[]> at = (r, u) => new[] { r / 28f, u / 28f }; Sound(M.Pilot(0.002f, 0f, at, 0f), "pilot"); Sound(M.Pilot(0.002f, 85f, (r, u) => null, -20f), "looking back: only the climb bar");
        float a0 = 3f, b0 = 0f; M.Keep(ref a0, ref b0); Near(0.95f, a0, 0.001f, "kept in the picture"); a0 = 0.2f; b0 = -0.3f; M.Keep(ref a0, ref b0); Near(0.2f, a0, 0f, "untouched");

        // The Huey: no speed or height, and a sight that is down before the view goes in.
        True(!M.Covers(M.PlainWords, -0.68f, -0.05f, -0.58f, 0f) && M.Covers(M.PlainWords, 0.6f, -0.14f, 0.8f, -0.05f), "only its words");
        Near(0f, M.Down(0f), 0f, "up"); Near(0f, M.Into(0f), 0f, "not in"); Near(1f, M.Down(1f), 0f, "down"); Near(1f, M.Into(1f), 0f, "in"); for (float q = 0.05f; q < 1f; q += 0.05f) True(M.Down(q) >= M.Into(q) && M.Down(q) >= M.Down(q - 0.05f) && M.Into(q) >= M.Into(q - 0.05f), "sight before view " + q);
        Near((float)Math.Tan(30 * Math.PI / 180) / 2.5f, (float)Math.Tan(M.Zoomed(60f, 2.5f) * Math.PI / 360), 0.0001f, "2.5 times nearer"); Near(60f, M.Zoomed(60f, 1f), 0.001f, "no zoom");
        float zf = M.Zoomed(60f, M.SightZoom), mil = ScopeModel.Mil(zf); float glass = 125f * mil, ring = M.SightRing * mil;      // 5 cm at 40 cm
        Near(1f, M.InGlass(0f, glass, ring), 0f, "in the middle"); Near(1f, M.InGlass(glass * 0.7f, glass, ring), 0f, "still whole"); Near(0f, M.InGlass(glass, glass, ring), 0f, "past the rim"); Near(0f, M.InGlass(0f, ring * 0.5f, ring), 0f, "a glass too small");

        True(M.State(true, true, 5) == "LOADING" && M.State(false, true, 5) == "LOADED" && M.State(false, false, 1) == "1 ROUND" && M.State(false, false, 240) == "240 ROUNDS" && M.State(false, false, -1) == "READY", "state"); True(M.Range(0f) == "--- m" && M.Range(319.4f) == "319 m" && M.Range(2000f) == "--- m", "range");
        Console.WriteLine("VehicleSightTests: " + (run - failed) + "/" + run); return failed;
    }
}
