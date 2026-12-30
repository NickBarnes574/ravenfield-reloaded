using System;
using System.IO;
using System.Linq;
using RavenfieldController;

static class BinocularTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL BinocularTests " + what); } }

    public static int Run(string src)
    {
        var z = new ScopeZoom(BinocularModel.Zoom);
        check(z.Variable && z.Least == 4f && z.Most == 12f, "zoom: 4 to 12 times");
        foreach (var x in BinocularModel.Zoom)
        {
            var p = BinocularModel.Marks(GunKitModel.Fov(x), 0.003f);
            check(p.Triangles.Count > 60 && p.Points.Count < 12000 && p.Triangles.All(t => t < p.Points.Count), "marks: a sane picture at " + x + ": " + p.Points.Count);
            check(p.Points.All(v => Math.Sqrt(v.X * v.X + v.Y * v.Y) < ScopeModel.Edge(BinocularModel.Apart, v.X, v.Y) && v.A >= 0f && v.A <= 1f), "marks: inside the glass at " + x);
        }
        foreach (float r in new[] { -1f, 0f, 7f, 88f, 412f, 1250f, 99999f }) foreach (float x in new[] { 4f, 12f })
        {
            var p = BinocularModel.Display(r, x, 0.003f);
            check(p.Triangles.Count > 0 && p.Triangles.All(t => t < p.Points.Count), "display: " + r + " m");
            check(p.Points.All(v => { double l = Math.Sqrt(v.X * v.X + v.Y * v.Y); return l < ScopeModel.Edge(BinocularModel.Apart, (float)(v.X / l), (float)(v.Y / l)) - 0.03; }), "display: inside the glass, " + r + " m at " + x);
        }
        var d = BinocularModel.Display(1250f, 12f, 0.003f); float lit = d.Points.Where(v => v.X < 0.3f).Max(v => v.X), side = d.Points.Where(v => v.X > 0.3f).Min(v => v.X);
        check(side - lit > 0.1f, "display: the distance and the zoom don't touch");

        // Held: out of sight, before the chest, at the eyes. No jump between two frames.
        HoldPose away = BinocularModel.Hold(0f, 0f, 0f), chest = BinocularModel.Hold(1f, 0f, 0f), eyes = BinocularModel.Hold(1f, 1f, 0f), runs = BinocularModel.Hold(1f, 0f, 1f);
        check(away.Y < -0.4f && chest.Y > -0.2f && chest.Z > 0.25f, "held: up from below"); check(Math.Abs(eyes.X) < 0.001f && Math.Abs(eyes.Turn) < 0.001f && eyes.Y < 0.001f && eyes.Y > -0.03f, "held: straight before the eyes");
        check(runs.Y < chest.Y - 0.05f, "held: lower while you run"); check(BinocularModel.Hold(1f, 1f, 1f).Y == eyes.Y, "held: at the eyes nothing pulls them down");
        for (int i = 0; i < 100; i++) { var a = BinocularModel.Hold(1f, i / 100f, 0f); var b = BinocularModel.Hold(1f, (i + 1) / 100f, 0f); if (Math.Abs(a.Y - b.Y) > 0.01f || Math.Abs(a.Down - b.Down) > 1f) check(false, "held: a jump at " + i); }

        // The model, in metres: about as large as the real thing, every face turned outwards as its normal says.
        var file = Path.Combine(src, "..", "..", "assets", "weapons", "binoculars.bin"); var g = GunModelFile.Read(File.ReadAllBytes(file)); var m = g.Pieces["binoculars"]; int wrong = 0;
        var other = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "..", "..", "assets", "weapons", "attachments.bin")));
        check(g.Colors.All(c => other.Colors[c.Key] == c.Value), "model: the colors of the guns");
        foreach (var name in new[] { "glove_r", "glove_l", "binoculars" }) { m = g.Pieces[name]; for (int i = 0; i < m.Tris.Length; i += 3)
        {
            Func<int, int, float> at = (k, c) => m.Pos[m.Tris[i + k] * 3 + c]; var e = new float[3]; var f = new float[3]; for (int c = 0; c < 3; c++) { e[c] = at(1, c) - at(0, c); f[c] = at(2, c) - at(0, c); }
            float dot = 0f; for (int c = 0; c < 3; c++) dot += (e[(c + 1) % 3] * f[(c + 2) % 3] - e[(c + 2) % 3] * f[(c + 1) % 3]) * m.Normal[m.Tris[i] * 3 + c]; if (dot < 0f) wrong++;
        } }
        var hand = g.Pieces["glove_r"]; float cuff = Enumerable.Range(0, hand.Count).Min(i => (float)Math.Sqrt(Math.Pow(hand.Pos[i * 3] - 0.092, 2) + Math.Pow(hand.Pos[i * 3 + 1] + 0.074, 2) + Math.Pow(hand.Pos[i * 3 + 2] + 0.058, 2))); check(cuff < 0.03f && hand.Tris.Length == g.Pieces["glove_l"].Tris.Length, "gloves: the wrist of Binoculars.cs is inside the cuff, " + cuff);
        check(wrong == 0, "model: " + wrong + " faces turned inside out");
        float wide = Enumerable.Range(0, m.Count).Max(i => m.Pos[i * 3]) - Enumerable.Range(0, m.Count).Min(i => m.Pos[i * 3]); check(wide > 0.12f && wide < 0.2f && m.Tris.Length / 3 < 9000, "model: size " + wide + ", " + m.Tris.Length / 3 + " triangles");

        var dir = Environment.GetEnvironmentVariable("SCOPES_OUT");
        if (!string.IsNullOrEmpty(dir)) foreach (var x in BinocularModel.Zoom) { Save(Path.Combine(dir, "binoculars-" + x.ToString("0.0") + ".tri"), BinocularModel.Marks(GunKitModel.Fov(x), 0.003f)); Save(Path.Combine(dir, "display-" + x.ToString("0.0") + ".tri"), BinocularModel.Display(x == 4f ? 1238f : 642f, x, 0.003f)); }
        if (!string.IsNullOrEmpty(dir)) { Save(Path.Combine(dir, "shadow2.tri"), ScopeModel.Shadow(BinocularModel.Apart)); Save(Path.Combine(dir, "housing2.tri"), ScopeModel.Housing(BinocularModel.Apart)); }
        Console.WriteLine("BinocularTests: " + run + " checks, " + failed + " failed"); return failed;
    }

    static void Save(string path, ScopePicture p)
    {
        using (var w = new BinaryWriter(File.Create(path))) { w.Write(p.Points.Count); w.Write(p.Triangles.Count); foreach (var v in p.Points) { w.Write(v.X); w.Write(v.Y); w.Write(v.R); w.Write(v.G); w.Write(v.B); w.Write(v.A); } foreach (int t in p.Triangles) w.Write(t); }
    }
}
