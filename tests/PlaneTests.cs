using System;
using System.IO;
using System.Linq;
using RavenfieldController;

static class PlaneTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL PlaneTests " + what); } }
    static float Size(GunPiece p, int axis, bool most) { var v = Enumerable.Range(0, p.Count).Select(i => p.Pos[i * 3 + axis]); return most ? v.Max() : v.Min(); }

    public static int Run(string src)
    {
        foreach (var s in PlaneSpec.All)
        {
            var g = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + s.Model + ".bin")));
            check(g.Rgb.Count <= 28, s.Id + ": colors fit the paint picture"); check(g.Pieces.ContainsKey("hull") && g.Pieces.ContainsKey("prop") == s.Hubs.Length > 0, s.Id + ": its pieces");
            var h = g.Pieces["hull"]; float l = Size(h, 0, false), r = Size(h, 0, true);
            check(Math.Abs(l + r) < .05f && Math.Abs(r - l - (s == PlaneSpec.An26 ? 29.2f : 17.5f)) < .2f, s.Id + ": the real one's span"); check(Math.Abs((Size(h, 1, true) + Size(h, 1, false)) / 2f - s.Down) < 1.8f, s.Id + ": hangs about the middle of the flight path");
            check(g.Pieces.Values.Sum(p => p.Tris.Length / 3) < 20000, s.Id + ": not too many triangles"); check(g.Pieces.Values.All(p => p.Tris.All(i => i < p.Count)), s.Id + ": triangles whole");
            if (s.Hubs.Length == 0) continue;
            var b = g.Pieces["prop"]; check(Math.Abs(Size(b, 0, true) - s.Radius) < .05f && Math.Abs(Size(b, 1, true) - s.Radius) < .05f, s.Id + ": propeller as large as its blur");
            check(s.Hubs.All(p => p.Y - s.Radius > 0f && p.Z > Size(h, 2, false) && p.Z < Size(h, 2, true)) && Math.Abs(s.Hubs[0].X + s.Hubs[1].X) < .001f, s.Id + ": hubs");
        }
        check(PlaneSpec.An26.Pitch < PlaneSpec.A10.Pitch, "jets sound higher");
        Console.WriteLine("PlaneTests: " + (run - failed) + "/" + run); return failed;
    }
}
