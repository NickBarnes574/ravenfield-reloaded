// Writes the sky of SkyModel.cs for the preview: SkyDump <folder>. Build: mcs -out:SkyDump.exe SkyDump.cs ../../src/RavenfieldController/SkyModel.cs
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using RavenfieldController;
static class SkyDump
{
    static void Shape(string file, SkyShape s) { using (var w = new BinaryWriter(File.Create(file))) for (int i = 0; i < s.At.Count; i++) { w.Write(s.At[i].X); w.Write(s.At[i].Y); w.Write(s.At[i].Z); w.Write(s.Color[i].R); w.Write(s.Color[i].G); w.Write(s.Color[i].B); w.Write(s.Alpha[i]); } }
    static string C(Rgb c) { return "[" + F(c.R) + "," + F(c.G) + "," + F(c.B) + "]"; }
    static string F(float f) { return f.ToString("R", CultureInfo.InvariantCulture); }
    static void Main(string[] a)
    {
        foreach (Daytime t in Enum.GetValues(typeof(Daytime)))
        {
            var k = SkyLook.Of(t); string p = Path.Combine(a[0], k.Name.ToLowerInvariant()); const int W = 1024, H = 512; var d = k.To;
            using (var w = new BinaryWriter(File.Create(p + ".sky"))) for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { var c = k.SkyAt(Dir.Toward((x + .5f) * 360f / W, 90f - (y + .5f) * 180f / H)); w.Write(c.R); w.Write(c.G); w.Write(c.B); }
            using (var w = new BinaryWriter(File.Create(p + ".haze"))) for (int x = 0; x < 360; x++) { var q = Dir.Toward(x, 0f); var c = k.HazeAt(q.X, q.Z); w.Write(c.R); w.Write(c.G); w.Write(c.B); }
            Shape(p + ".clouds", SkyShapes.Clouds(k, 11)); Shape(p + ".streaks", SkyShapes.Streaks(k, 11)); Shape(p + ".disc", SkyShapes.Disc(k)); Shape(p + ".stars", SkyShapes.Stars(k, 11));
            File.WriteAllText(p + ".json", "{\"sun\":[" + F(d.X) + "," + F(d.Y) + "," + F(d.Z) + "],\"light\":" + C(k.Light * k.Power) + ",\"sky\":" + C(k.Sky) + ",\"side\":" + C(k.Side) + ",\"ground\":" + C(k.Ground) + ",\"haze\":" + F(k.Haze) + ",\"shadow\":" + F(k.Shadow) + ",\"reach\":" + F(k.Reach) + ",\"warm\":" + F(k.Warm) + ",\"tint\":" + F(k.Tint) + ",\"sat\":" + F(k.Saturation) + ",\"bright\":" + F(k.Brightness) + ",\"contrast\":" + F(k.Contrast) + ",\"bloom\":" + F(k.Bloom) + ",\"from\":" + F(k.BloomFrom) + "}");
            Console.WriteLine(k.Name + ": clouds " + SkyShapes.Clouds(k, 11).Triangles + ", streaks " + SkyShapes.Streaks(k, 11).Triangles + ", disc " + SkyShapes.Disc(k).Triangles + ", stars " + SkyShapes.Stars(k, 11).Triangles);
        }
    }
}
