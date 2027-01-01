using System;
using System.IO;
using System.Linq;
using RavenfieldController;

static class ScopeTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL ScopeTests " + what); } }

    public static int Run()
    {
        var z = new ScopeZoom(new[] { 5f, 8f, 12f, 18f, 25f });
        check(z.At == 5f && z.Variable && !z.Step(-1) && z.Step(1) && z.To == 8f && z.At == 5f, "zoom: one step at a time, the view follows");
        float last = z.At; int n = 0; while (z.Tick(1f / 60f) && n++ < 200) { if (z.At < last || z.At > 8f) check(false, "zoom: it never goes back or past the step"); last = z.At; }
        check(z.At == 8f && n > 5 && n < 30, "zoom: a step takes about a quarter of a second, not a jump: " + n);
        z.Turn(1, 1f); check(z.To > 12f && z.To < 25f, "zoom: held down it turns on"); z.Turn(1, 9f); check(z.To == 25f && !z.Step(1) && z.Step(-1) && z.To == 18f, "zoom: it stops at the end, steps work from anywhere");
        var one = new ScopeZoom(new[] { 10f }); one.Turn(1, 1f); check(!one.Variable && !one.Step(1) && one.To == 10f, "zoom: a fixed scope stays");

        var lever = new ScopeZoom(new[] { 2f, 5f }, true); lever.Turn(1, 1f); check(lever.To == 2f && lever.Step(1) && lever.To == 5f && !lever.Step(1), "zoom: a lever only has its settings");

        // Red dots and the holographic sight: drawn the same size on every screen, never thinner than it can show.
        foreach (var id in new[] { "holo", "holomag", "reddot", "micro", "kobra", "m2a1" }) foreach (var lines in new[] { 720, 1080, 2160 })
        {
            float px = ScopeModel.Pixel(30f, lines); var p = ScopeModel.Floating(id, px); double most = p.Points.Max(v => Math.Sqrt(v.X * v.X + v.Y * v.Y));
            check(p.Triangles.All(t => t < p.Points.Count) && p.Points.All(v => v.A >= 0f && v.A <= 1f) && most < (id == "m2a1" ? 0.053 : 0.035) && most > 4 * px, "sights: " + id + " at " + lines);
            if (id.StartsWith("holo")) check(Math.Abs(most - 0.0265) < 0.004, "sights: the ring stays its size at " + lines + ": " + most);
        }
        foreach (var square in new[] { true, false }) { var g = ScopeModel.Glass(square); check(g.Points.All(v => Math.Abs(v.X) <= 1.001f && Math.Abs(v.Y) <= 1.001f) && g.Points.Where(v => Math.Abs(v.X) < 0.01f && Math.Abs(v.Y) < 0.01f).All(v => v.A < 0.1f), "sights: the glass is clear in the middle"); }

        check(ScopeModel.OnGlass(false, 0f, 0.9f) == 1f && ScopeModel.OnGlass(false, 0.8f, 0.8f) == 0f && ScopeModel.OnGlass(true, 0.8f, 0.8f) == 1f && ScopeModel.OnGlass(true, 1.01f, 0f) == 0f, "sights: the mark ends where the glass does, round or square");

        check(Math.Abs(ScopeModel.Mil(2f * 180f / (float)Math.PI * (float)Math.Atan(0.01 / 0.92)) - 0.1f) < 1e-4f, "marks: a mil is a thousandth of the distance");
        check(ScopeModel.Edge(0f, 1f, 0f) == 1f && Math.Abs(ScopeModel.Edge(0.5f, 1f, 0f) - 1.5f) < 1e-5f, "lens: one circle, or two side by side");
        foreach (var s in GunKitModel.For(GunSlot.Sight).Where(s => s.Scope || s.Magnifier)) foreach (var x in s.Zoom)
        {
            var p = ScopeModel.Marks(s.Id, GunKitModel.Fov(x));
            check(p.Triangles.Count > 60 && p.Points.Count < 20000 && p.Triangles.All(t => t < p.Points.Count) && p.Points.All(v => Math.Abs(v.X) < 1.05f && Math.Abs(v.Y) < 1.05f && v.A >= 0f && v.A <= 1f), "marks: " + s.Id + " at " + x + " stays in the lens: " + p.Points.Count);
        }
        foreach (var p in new[] { ScopeModel.Housing(), ScopeModel.Shadow(), ScopeModel.Housing(0.6f) }) check(p.Points.Any(v => v.X > 4f) && p.Triangles.All(t => t < p.Points.Count), "eyepiece: it covers the corners");

        foreach (var p in new[] { ScopeModel.WindowHousing(ScopeModel.ThermalWide, ScopeModel.ThermalHigh, ScopeModel.ThermalCorner), ScopeModel.WindowShadow(ScopeModel.ThermalWide, ScopeModel.ThermalHigh, ScopeModel.ThermalCorner) }) check(p.Points.Any(v => v.X > 4f) && p.Triangles.All(t => t < p.Points.Count), "heat sight: its frame covers the corners");
        check(Math.Abs(ScopeModel.ThermalWide / ScopeModel.ThermalHigh - 4f / 3f) < 1e-3f && ScopeModel.ThermalHigh < 1f / ScopeModel.LensHeight && ScopePicture.Long("WFOV", 1f) > ScopePicture.Long("WHT", 1f), "heat sight: a 4 to 3 screen that fits");
        check(ScopeModel.Marks("pas13", GunKitModel.Fov(3.3f)).Points.Count != ScopeModel.Marks("pas13", GunKitModel.Fov(10f)).Points.Count, "heat sight: the wide and the narrow setting look different");

        // SCOPES_OUT=folder writes the pictures as triangles, for looking at them without the game (tools/scope_preview.py).
        var dir = Environment.GetEnvironmentVariable("SCOPES_OUT");
        if (dir != null)
        {
            Dump(dir, "housing", ScopeModel.Housing()); Dump(dir, "shadow", ScopeModel.Shadow()); Dump(dir, "pas13-housing", ScopeModel.WindowHousing(ScopeModel.ThermalWide, ScopeModel.ThermalHigh, ScopeModel.ThermalCorner)); Dump(dir, "pas13-shadow", ScopeModel.WindowShadow(ScopeModel.ThermalWide, ScopeModel.ThermalHigh, ScopeModel.ThermalCorner));
            foreach (var id in new[] { "holo", "reddot", "micro", "kobra", "m2a1" }) Dump(dir, "float-" + id, ScopeModel.Floating(id, ScopeModel.Pixel(30f, 720))); Dump(dir, "glass-square", ScopeModel.Glass(true)); Dump(dir, "glass-round", ScopeModel.Glass(false));
            foreach (var s in GunKitModel.For(GunSlot.Sight).Where(s => s.Scope || s.Magnifier)) foreach (var x in s.Zoom) Dump(dir, s.Id + "-" + x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), ScopeModel.Marks(s.Id, GunKitModel.Fov(x), 1f / 500f));
        }
        Console.WriteLine("ScopeTests: " + run + " checks, " + failed + " failed");
        return failed;
    }
    static void Dump(string dir, string name, ScopePicture p)
    {
        using (var w = new BinaryWriter(File.Create(Path.Combine(dir, name + ".tri"))))
        {
            w.Write(p.Points.Count); w.Write(p.Triangles.Count);
            foreach (var v in p.Points) { w.Write(v.X); w.Write(v.Y); w.Write(v.R); w.Write(v.G); w.Write(v.B); w.Write(v.A); }
            foreach (var t in p.Triangles) w.Write(t);
        }
    }
}
