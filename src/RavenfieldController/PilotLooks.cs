// What each helicopter's pilot sees, as the real one has it (Nick, 2 Jan 2027: "a HUD that's unique to each helicopter ... don't make it complex"):
//   Huey          no display: one white mark, and the sight that comes down with the reticle it has in Digital Combat Simulator (Nick's reference)
//   Little Bird   none either: the mark, the flight path and the level, white (Nick). Black Hawk: the same without a mark, it has nothing to fire
//   SuperCobra    and Apache (Nick chose a glass for it over the real one's eyepiece): the head-up display's glass: reticle, flight path, heading, height and distance in green, nothing outside the glass
//   Mi-24         the glass of its gun sight (ASP-17), its amber grid and cross with the distance arc as in Digital Combat Simulator, no flight data
//   others        the game's own helicopters: everything over the view, as before
// Pure, tested by tests/PilotLooksTests.cs. Places are in units (VehicleSightModel), mil = a thousandth in units.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum PilotLook { Full, Bare, Open, Cobra, Hind }

    internal static class PilotLooks
    {
        public static readonly float[] Green = { 0.45f, 1f, 0.55f };
        public static readonly float[] Amber = { 0.97f, 0.82f, 0.34f };      // the Mi-24's, and the Huey's pale one: read from pictures of Digital Combat Simulator (Nick: "too red" before)
        public static readonly float[] Pale = { 1f, 0.91f, 0.76f };
        public static PilotLook Of(string id)
        {
            switch (id) { case "huey": return PilotLook.Bare; case "littlebird": case "blackhawk": return PilotLook.Open; case "cobra": case "apache": return PilotLook.Cobra; case "mi24": return PilotLook.Hind; default: return PilotLook.Full; }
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
        // The Huey's (XM60), a = how bright: a ring of 50 mil with four short ticks inward, four T with the foot to the middle, a ring of 10 with four ticks, a dot.
        public static ScopePicture Reflex(float soft, float mil, float a)
        {
            var p = new ScopePicture { Soft = soft }; if (a <= 0f) return p; float w = Math.Max(0.9f * mil, soft * 0.7f), thin = Math.Max(0.6f * mil, soft * 0.6f), turn = 2f * (float)Math.PI; var c = Pale;
            foreach (bool dark in new[] { true, false })
            {
                float e = dark ? Edge(p) : 0f, k = (dark ? 0.35f : 1f) * a; var d = dark ? VehicleSightModel.Dark : c; p.Arc(VehicleSightModel.SightRing * mil, 0f, turn, w + e, d, k); p.Arc(5f * mil, 0f, turn, thin + e, d, k);
                for (int q = 0; q < 4; q++)
                {
                    float x = q == 0 ? mil : q == 1 ? -mil : 0f, y = q == 2 ? mil : q == 3 ? -mil : 0f; p.Line(x * 20f, y * 20f, x * 25f, y * 25f, thin + e, d, k); p.Line(x * 10f, y * 10f, x * 15f, y * 15f, thin + e, d, k);
                    p.Line(x * 10f - y * 3f, y * 10f - x * 3f, x * 10f + y * 3f, y * 10f + x * 3f, thin + e, d, k); p.Line(x * 2.6f, y * 2.6f, x * 5f, y * 5f, thin + e, d, k);
                }
                p.Dot(0f, 0f, Math.Max(0.5f * mil, soft * 0.6f) + e * 0.5f, d, k);
            }
            return p;
        }
        // The Mi-24's. Fixed grid: rings of 30 and 80 mil, cross lines from the small ring on with a tick every 10 (every 20 from the first a long one), 50 up, 80 to the sides, 95 down.
        // On it the cross with a gap, a triangle on top, and around it the distance: an arc from 12 o'clock as long as the target is far, thick where the weapon reaches well. Nothing to measure = the whole arc.
        // Here the weapons point where the grid does, so both share one middle. Loading: the cross is faint.
        public const float ArcRange = 2100f, ArcTurn = 105f, ArcStep = 300f, ArcR = 49f, GunNear = 300f, GunFar = 1000f, RocketNear = 600f, RocketFar = 1500f;
        static float Turn(float metres) { return (float)Math.PI / 2f - metres / ArcRange * ArcTurn * (float)Math.PI / 180f; }
        public static void Asp(ScopePicture p, float mil, float x, float y, float range, bool rocket, float ready, float[] c)
        {
            int n = p.Points.Count; float w = Math.Max(0.9f * mil, p.Soft * 0.7f), turn = 2f * (float)Math.PI, a = ready >= 0.999f ? 1f : 0.45f;
            Ring(p, 40f * mil, 0f, turn, w, c); Ring(p, 15f * mil, 0f, turn, w, c);
            for (int q = 0; q < 4; q++)
            {
                float dx = q == 0 ? mil : q == 1 ? -mil : 0f, dy = q == 2 ? mil : q == 3 ? -mil : 0f, end = q == 2 ? 50f : q == 3 ? 95f : 79f; Lit(p, dx * 10f, dy * 10f, dx * end, dy * end, w, c);
                for (int t = 2; t * 10f < end; t++) { if (t == 4) continue; float h = t % 4 == 2 || t == 8 ? 6f : 2.6f; Lit(p, dx * t * 10f - dy * h, dy * t * 10f - dx * h, dx * t * 10f + dy * h, dy * t * 10f + dx * h, w, c); }
                Lit(p, dx * 2.2f, dy * 2.2f, dx * 41f, dy * 41f, w * 1.15f, c, a);
            }
            Lit(p, -1.6f * mil, 41.5f * mil, 1.6f * mil, 41.5f * mil, w * 1.6f, c, a); Lit(p, -0.6f * mil, 43.3f * mil, 0.6f * mil, 43.3f * mil, w * 1.8f, c, a); Spot(p, Math.Max(0.7f * mil, p.Soft * 0.7f), c);
            float far = range > 0f ? Math.Max(60f, Math.Min(ArcRange, range)) : ArcRange, from = rocket ? RocketNear : GunNear, to = Math.Min(far, rocket ? RocketFar : GunFar); Ring(p, ArcR * mil, Turn(0f), Turn(far), w, c); if (to > from) Ring(p, ArcR * mil, Turn(from), Turn(to), w * 3f, c);
            for (float m = 0f; m <= far + 1f; m += ArcStep) { float t = Turn(m), cx = (float)Math.Cos(t) * mil, cy = (float)Math.Sin(t) * mil; Lit(p, cx * (ArcR - 3f), cy * (ArcR - 3f), cx * ArcR, cy * ArcR, w, c); }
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
