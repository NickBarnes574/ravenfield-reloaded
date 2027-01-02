// What each helicopter's pilot sees, as the real one has it (Nick, 2 Jan 2027: "a HUD that's unique to each helicopter ... don't make it complex"):
//   Huey          no display: one white mark, and the sight that comes down (VehicleSightModel.Reflex)
//   Little Bird   none either: the mark, the flight path and the level, white (Nick). Black Hawk: the same without a mark, it has nothing to fire
//   SuperCobra    its head-up display's glass: reticle, flight path, heading, height and distance in green, nothing outside the glass
//   Mi-24         the glass of its gun sight (ASP-17): only the mark with its distance arc, no flight data
//   Apache        no glass: what the helmet shows before the right eye, so it goes with the head; green
//   others        the game's own helicopters: everything over the view, as before
// Pure, tested by tests/PilotLooksTests.cs. Places are in units (VehicleSightModel), mil = a thousandth in units.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum PilotLook { Full, Bare, Open, Cobra, Hind, Eye }

    internal static class PilotLooks
    {
        public static readonly float[] Green = { 0.45f, 1f, 0.55f };
        public static PilotLook Of(string id)
        {
            switch (id) { case "huey": return PilotLook.Bare; case "littlebird": case "blackhawk": return PilotLook.Open; case "cobra": return PilotLook.Cobra; case "mi24": return PilotLook.Hind; case "apache": return PilotLook.Eye; default: return PilotLook.Full; }
        }
        public static bool OnGlass(PilotLook k) { return k == PilotLook.Cobra || k == PilotLook.Hind; }
        static float Wide(ScopePicture p, float mil) { return Math.Max(0.5f * mil, p.Soft * 0.6f); }

        // Everything put in since `from`, moved.
        static void Move(ScopePicture p, int from, float x, float y) { for (int i = from; i < p.Points.Count; i++) { var q = p.Points[i]; q.X += x; q.Y += y; p.Points[i] = q; } }

        // Thin light needs a dark edge over bright ground.
        static void Lit(ScopePicture p, float x0, float y0, float x1, float y1, float w, float[] c, float a = 1f) { p.Line(x0, y0, x1, y1, w + Edge(p), VehicleSightModel.Dark, 0.45f * a); p.Line(x0, y0, x1, y1, w, c, a); }
        static void Ring(ScopePicture p, float r, float from, float to, float w, float[] c) { p.Arc(r, from, to, w + Edge(p), VehicleSightModel.Dark, 0.35f); p.Arc(r, from, to, w, c); }
        static void Spot(ScopePicture p, float r, float[] c) { p.Dot(0f, 0f, r + Edge(p), VehicleSightModel.Dark, 0.45f); p.Dot(0f, 0f, r, c); }
        static float Edge(ScopePicture p) { return Math.Max(0.0018f, p.Soft * 0.8f); }
        // Where the weapon hits. Guns: a small ring; rockets: a larger one with four ticks. While it loads the ring is as long as it is ready.
        public static void Aim(ScopePicture p, float mil, float x, float y, bool rocket, float ready, float[] c)
        {
            int n = p.Points.Count; float w = Wide(p, mil), r = (rocket ? 22f : 12f) * mil; ready = Math.Max(0.02f, Math.Min(1f, ready));
            Ring(p, r, (float)Math.PI / 2f, (float)Math.PI / 2f - 2f * (float)Math.PI * ready, w, c); Spot(p, Math.Max(1.1f * mil, p.Soft), c);
            if (rocket) foreach (int s in new[] { -1, 1 }) { Lit(p, s * r, 0f, s * (r + 9f * mil), 0f, w, c); Lit(p, 0f, s * r, 0f, s * (r + 9f * mil), w, c); }
            Move(p, n, x, y);
        }
        // The Mi-24's: two cross lines with a gap, a dot, and the distance as an arc from 12 o'clock, a quarter turn for 2000 m (0 = none). Loading: the lines are faint.
        public const float ArcRange = 2000f;
        public static void Asp(ScopePicture p, float mil, float x, float y, float range, float ready, float[] c)
        {
            int n = p.Points.Count; float w = Wide(p, mil), a = ready >= 0.999f ? 1f : 0.45f;
            foreach (int s in new[] { -1, 1 }) { Lit(p, s * 9f * mil, 0f, s * 24f * mil, 0f, w, c, a); Lit(p, 0f, s * 9f * mil, 0f, s * 24f * mil, w, c, a); }
            Spot(p, Math.Max(1.3f * mil, p.Soft), c);
            if (range > 0f) { float top = (float)Math.PI / 2f; Ring(p, 30f * mil, top, top - top * Math.Max(0.03f, Math.Min(1f, range / ArcRange)), w * 1.5f, c); }
            Move(p, n, x, y);
        }
        // Where you really fly: a small circle with wings, as thin as the rest of the display.
        public static void Path(ScopePicture p, float mil, float x, float y, float[] c)
        {
            int n = p.Points.Count; float w = Wide(p, mil), r = 6f * mil; Ring(p, r, 0f, 2f * (float)Math.PI, w, c); foreach (int s in new[] { -1, 1 }) Lit(p, s * r, 0f, s * 2.4f * r, 0f, w, c); Lit(p, 0f, r, 0f, 1.9f * r, w, c); Move(p, n, x, y);
        }
        // The level: the true horizon left and right of the nose, its short ends to the ground. at: as for VehicleSightModel.Pilot.
        public static void Level(ScopePicture p, Func<float, float, float[]> at, float[] c, bool dark)
        {
            float w = Math.Max(0.0021f, p.Soft * 0.5f);
            foreach (int k in new[] { -1, 1 })
            {
                var a = at(k * 7f, 0f); var b = at(k * 14f, 0f); var e = at(k * 7f, -1f); if (a == null || b == null || e == null || Math.Abs(a[0]) > 1.1f || Math.Abs(a[1]) > 0.62f) continue;
                if (dark) p.Line(a[0], a[1], b[0], b[1], w + 0.0015f, VehicleSightModel.Dark, 0.5f); p.Line(a[0], a[1], b[0], b[1], w, c, 0.9f); p.Line(a[0], a[1], e[0], e[1], w, c, 0.9f);
            }
        }

        // ---- the Apache's helmet: fixed to the view
        public const float TapeY = 0.40f, TapeWide = 0.27f, TapeDegrees = 30f, SideX = 0.46f, BarX = 0.36f, StoresY = -0.40f;
        public static void Helmet(ScopePicture p, float heading, float climb, float[] c)
        {
            float w = Math.Max(0.0019f, p.Soft * 0.5f);
            for (int d = (int)Math.Ceiling((heading - TapeDegrees) / 10f) * 10; d <= heading + TapeDegrees; d += 10) { float x = (d - heading) / TapeDegrees * TapeWide; Lit(p, x, TapeY, x, TapeY + (d % 30 == 0 ? 0.022f : 0.012f), w, c); }
            Lit(p, 0f, TapeY - 0.008f, 0.010f, TapeY - 0.026f, w, c); Lit(p, 0f, TapeY - 0.008f, -0.010f, TapeY - 0.026f, w, c);
            foreach (float y in new[] { -0.12f, -0.06f, 0f, 0.06f, 0.12f }) Lit(p, BarX - 0.012f, y, BarX, y, w, c, 0.8f);      // climbing or sinking, 10 m/s to the end
            float v = Math.Max(-1f, Math.Min(1f, climb / 10f)) * 0.12f; Lit(p, BarX + 0.006f, v, BarX + 0.022f, v + 0.010f, w, c); Lit(p, BarX + 0.006f, v, BarX + 0.022f, v - 0.010f, w, c);
        }
        // Where the nose is while the head looks elsewhere: an open diamond.
        public static void Nose(ScopePicture p, float x, float y, float[] c)
        {
            if (x * x + y * y < 0.06f * 0.06f) return; const float R = 0.022f; float w = Math.Max(0.0019f, p.Soft * 0.5f); Lit(p, x - R, y, x, y + R, w, c); Lit(p, x, y + R, x + R, y, w, c); Lit(p, x + R, y, x, y - R, w, c); Lit(p, x, y - R, x - R, y, w, c);
        }
        // The words on the tape: every 30 degrees within it, and how far from its middle (units).
        public static List<KeyValuePair<string, float>> Tape(float heading)
        {
            var l = new List<KeyValuePair<string, float>>(); for (int d = (int)Math.Ceiling((heading - TapeDegrees) / 30f) * 30; d <= heading + TapeDegrees; d += 30) l.Add(new KeyValuePair<string, float>(Mark(d), (d - heading) / TapeDegrees * TapeWide)); return l;
        }
        static string Mark(int d) { d = (d % 360 + 360) % 360; return d == 0 ? "N" : d == 90 ? "E" : d == 180 ? "S" : d == 270 ? "W" : (d / 10).ToString("00"); }
        public static string Heading(float d) { int n = (int)Math.Round(d); return ((n % 360 + 360) % 360).ToString("000"); }

        // ---- the glass
        // Only what lies inside the outline stays: convex, its corners in order, either way round.
        public static ScopePicture Clip(ScopePicture p, float[][] edge)
        {
            var o = new ScopePicture { Soft = p.Soft }; if (edge == null || edge.Length < 3) return o; float area = 0f; for (int i = 0; i < edge.Length; i++) { var a = edge[i]; var b = edge[(i + 1) % edge.Length]; area += a[0] * b[1] - b[0] * a[1]; } if (Math.Abs(area) < 1e-7f) return o; float way = Math.Sign(area);
            var now = new List<ScopePoint>(); var next = new List<ScopePoint>();
            for (int t = 0; t + 2 < p.Triangles.Count; t += 3)
            {
                now.Clear(); for (int i = 0; i < 3; i++) now.Add(p.Points[p.Triangles[t + i]]);
                for (int e = 0; e < edge.Length && now.Count > 0; e++)
                {
                    var a = edge[e]; var b = edge[(e + 1) % edge.Length]; float nx = -(b[1] - a[1]) * way, ny = (b[0] - a[0]) * way; next.Clear();
                    for (int i = 0; i < now.Count; i++)
                    {
                        var q = now[i]; var r = now[(i + 1) % now.Count]; float dq = (q.X - a[0]) * nx + (q.Y - a[1]) * ny, dr = (r.X - a[0]) * nx + (r.Y - a[1]) * ny; if (dq >= 0f) next.Add(q); if (dq >= 0f != dr >= 0f) next.Add(Between(q, r, dq / (dq - dr)));
                    }
                    var swap = now; now = next; next = swap;
                }
                if (now.Count < 3) continue; int first = o.Points.Count; o.Points.AddRange(now); for (int i = 1; i + 1 < now.Count; i++) { o.Triangles.Add(first); o.Triangles.Add(first + i); o.Triangles.Add(first + i + 1); }
            }
            return o;
        }
        static ScopePoint Between(ScopePoint a, ScopePoint b, float t) { a.X += (b.X - a.X) * t; a.Y += (b.Y - a.Y) * t; a.R += (b.R - a.R) * t; a.G += (b.G - a.G) * t; a.B += (b.B - a.B) * t; a.A += (b.A - a.A) * t; return a; }
        // Left, bottom, right, top of the glass.
        public static float[] Around(float[][] edge) { var r = new[] { 9f, 9f, -9f, -9f }; foreach (var q in edge) { r[0] = Math.Min(r[0], q[0]); r[1] = Math.Min(r[1], q[1]); r[2] = Math.Max(r[2], q[0]); r[3] = Math.Max(r[3], q[1]); } return r; }
    }
}
