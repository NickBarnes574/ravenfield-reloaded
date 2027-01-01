using System;
using System.Collections.Generic;
using RavenfieldController;

// Time of day on our own maps: the setting, the looks and the shapes in the sky.
static class SkyTests
{
    static int run, failed;
    static void True(bool b, string what) { run++; if (!b) { failed++; Console.WriteLine("FAIL SkyTests " + what); } }

    // How far along the ray the triangle is hit, or -1.
    static float Hit(Dir d, Dir a, Dir b, Dir c)
    {
        Dir e = b - a, f = c - a, p = d.Cross(f); float det = e.Dot(p); if (Math.Abs(det) < 1e-9f) return -1f; var t = a * -1f; float u = t.Dot(p) / det; if (u < 0f || u > 1f) return -1f;
        var q = t.Cross(e); float v = d.Dot(q) / det; if (v < 0f || u + v > 1f) return -1f; return f.Dot(q) / det;
    }

    public static int Run()
    {
        // the setting
        var s = new MatchSettings(); True(s.Time == Daytime.Day && s.TimeWord(true) == "Day", "day by default");
        foreach (Daytime t in Enum.GetValues(typeof(Daytime)))
        {
            s.SetTime(t); True(s.Time == t && s.Night == (t == Daytime.Night), t + " and the game's night"); True(s.TimeWord(false) == (t == Daytime.Night ? "Night" : "Day"), t + " on other maps");
            var lines = new List<string>(); s.Write(lines, ""); var r = new MatchSettings(); foreach (var l in lines) { int i = l.IndexOf('='); r.Read(l.Substring(0, i), l.Substring(i + 1)); } True(r.Time == t, t + " saved and loaded");
        }
        var old = new MatchSettings(); old.Read("night", "0"); True(old.Time == Daytime.Day, "an old day stays a day"); old.Read("night", "1"); True(old.Time == Daytime.Night, "an old night stays a night");
        var eve = new MatchSettings(); eve.SetTime(Daytime.Evening); var day = new MatchSettings(); day.SetTime(Daytime.Day);
        True(MatchSettings.Merge(eve, day).Time == Daytime.Day, "a map set to day beats an evening list"); True(MatchSettings.Merge(eve, new MatchSettings()).Time == Daytime.Evening, "nothing set keeps the evening");
        True(MatchSettings.Diff(day, eve).Time == Daytime.Evening && !MatchSettings.Diff(eve, eve.Clone()).Night.HasValue, "only a difference is kept");

        foreach (Daytime t in Enum.GetValues(typeof(Daytime)))
        {
            var k = SkyLook.Of(t); True(k.Time == t && k.Name == t.ToString(), t + " name"); True(Math.Abs(k.To.Length - 1f) < 1e-4f && k.To.Y > 0.15f, t + " light from above the mountains");
            var low = k.SkyAt(new Dir(0f, 0f, 1f)); var haze = k.HazeAt(0f, 1f); True(Math.Abs(low.Bright - haze.Bright) < 0.12f, t + " the sky meets the haze");
            SkyShape clouds = SkyShapes.Clouds(k, 11), streaks = SkyShapes.Streaks(k, 11), disc = SkyShapes.Disc(k), stars = SkyShapes.Stars(k, 11);
            foreach (var o in new[] { clouds, streaks, disc, stars })
            {
                bool fine = o.At.Count == o.Color.Count && o.At.Count == o.Alpha.Count, above = true; for (int i = 0; i < o.At.Count; i++) { var p = o.At[i]; float all = p.X + p.Y + p.Z + o.Color[i].Bright; if (float.IsNaN(all) || float.IsInfinity(all)) fine = false; if (p.Y < 0f) above = false; } True(fine, t + " numbers"); True(above, t + " above the horizon");
            }
            True(clouds.Triangles < 40000, t + " clouds: " + clouds.Triangles + " triangles"); True((stars.Triangles > 0) == (t == Daytime.Night), t + " stars only at night");

            // drawn one after the other, the last triangle on a line of sight must be the nearest one
            var rng = new Random(3); int seen = 0, wrong = 0;
            for (int i = 0; i < 400; i++)
            {
                int pick = rng.Next(clouds.Triangles) * 3; double u = rng.NextDouble(), v = rng.NextDouble() * (1 - u); var d = (clouds.At[pick] * (float)(1 - u - v) + clouds.At[pick + 1] * (float)u + clouds.At[pick + 2] * (float)v).Unit; float near = float.MaxValue, last = -1f;
                for (int j = 0; j < clouds.At.Count; j += 3) { float h = Hit(d, clouds.At[j], clouds.At[j + 1], clouds.At[j + 2]); if (h > 0f) { last = h; if (h < near) near = h; } }
                if (last > 0f) { seen++; if (last > near * 1.001f) wrong++; }
            }
            True(seen > 380 && wrong == 0, t + " clouds from back to front: " + wrong + " of " + seen + " wrong");
        }
        True(SkyLook.Of(Daytime.Morning).Above < 25f && SkyLook.Of(Daytime.Evening).Above < 25f, "low sun, long shadows"); True(SkyLook.Of(Daytime.Morning).To.X > 0f && SkyLook.Of(Daytime.Evening).To.X < 0f, "sun up in the east, down in the west");
        for (int f = 0; f < 6; f++) { var d = SkyLook.Texel(f, 0f, 0f); True(new[] { d.X, -d.X, d.Y, -d.Y, d.Z, -d.Z }[f] == 1f, "cube side " + f); }
        Console.WriteLine("SkyTests: " + (run - failed) + "/" + run); return failed;
    }
}
