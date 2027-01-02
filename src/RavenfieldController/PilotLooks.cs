// What each helicopter's pilot sees, as the real one has it (Nick, 2 Jan 2027: "a HUD that's unique to each helicopter ... don't make it complex"):
//   Huey          no display: one white mark, and the sight that comes down with the reticle it has in Digital Combat Simulator (Nick's reference)
//   Little Bird   none either: the mark, the flight path and the level, in the pale orange of the Huey's sight (Nick). Black Hawk and Mi-17: the same in white without a mark, they have nothing to fire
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
        public static readonly float[] Green = { 0.52f, 1f, 0.60f };
        public static readonly float[] Amber = { 0.97f, 0.82f, 0.34f };      // the Mi-24's, and the Huey's pale one: read from pictures of Digital Combat Simulator (Nick: "too red" before)
        public static readonly float[] Pale = { 1f, 0.91f, 0.76f };
        public static PilotLook Of(string id)
        {
            switch (id) { case "huey": return PilotLook.Bare; case "littlebird": case "blackhawk": case "mi17": return PilotLook.Open; case "cobra": case "apache": return PilotLook.Cobra; case "mi24": return PilotLook.Hind; default: return PilotLook.Full; }
        }
        // The color of the symbols without a glass. The Little Bird's: the Huey sight's (Nick, 2 Jan 2027: "orange like the Huey"); null = white, the mark in the player's own reticle color.
        public static float[] Ink(string id) { return id == "littlebird" ? Pale : null; }
        public static bool OnGlass(PilotLook k) { return k == PilotLook.Cobra || k == PilotLook.Hind; }
        public static readonly float[] Glass = { 0.05f, 0.11f, 0.10f }; public const float GlassA = 0.24f;      // the pane's tint: thin light stands out before snow and sky
        static float Top { get { return (float)Math.PI / 2f; } } static float Round { get { return 2f * (float)Math.PI; } }

        // Where the weapon hits. Rockets: a ring of 50 mil with four ticks outward; guns: a smaller one with the ticks inward. least = how small the ring may get on the screen (units).
        // While it loads the ring is faint and fills from the top.
        public static void Aim(ScopePicture p, float mil, float x, float y, bool rocket, float ready, float[] c, float least = 0f)
        {
            var l = new HudLight(p.Soft); float r = Math.Max((rocket ? 25f : 17f) * mil, rocket ? least : least * 0.72f), w = Math.Max(0.0028f, r * 0.045f), t = r * 0.36f; bool full = ready >= 0.999f;
            l.Ring(x, y, r, w, c, full ? 1f : 0.3f); if (!full) l.Arc(x, y, r, Top, Top - Round * Math.Max(0.02f, Math.Min(1f, ready)), w * 1.3f, c);
            foreach (int s in new[] { -1, 1 }) { float a = rocket ? r : r - t, b = rocket ? r + t : r; l.Line(x + s * a, y, x + s * b, y, w, c, full ? 1f : 0.45f); l.Line(x, y + s * a, x, y + s * b, w, c, full ? 1f : 0.45f); }
            l.Dot(x, y, Math.Max(0.0042f, r * 0.07f), c); l.Into(p);
        }
        // The Huey's (XM60), a = how bright: a ring of 50 mil with four short ticks inward, four T with the foot to the middle, a ring of 10 with four ticks, a dot.
        public static ScopePicture Reflex(float soft, float mil, float a)
        {
            var p = new ScopePicture { Soft = soft }; if (a <= 0f) return p; var l = new HudLight(soft); float w = 0.5f * mil, thin = 0.36f * mil; var c = Pale; l.Ring(0f, 0f, VehicleSightModel.SightRing * mil, w, c, a); l.Ring(0f, 0f, 5f * mil, thin, c, a);
            for (int q = 0; q < 4; q++)
            {
                float x = q == 0 ? mil : q == 1 ? -mil : 0f, y = q == 2 ? mil : q == 3 ? -mil : 0f; l.Line(x * 20f, y * 20f, x * 25f, y * 25f, thin, c, a); l.Line(x * 10f, y * 10f, x * 15f, y * 15f, thin, c, a);
                l.Line(x * 10f - y * 3f, y * 10f - x * 3f, x * 10f + y * 3f, y * 10f + x * 3f, thin, c, a); l.Line(x * 2.6f, y * 2.6f, x * 5f, y * 5f, thin, c, a);
            }
            l.Dot(0f, 0f, 0.35f * mil, c, a); l.Into(p); return p;
        }
        // The Mi-24's. Fixed grid: rings of 30 and 80 mil, cross lines from the small ring on with a tick every 10 (every 20 from the first a long one), 50 up, 80 to the sides, 95 down.
        // On it the cross with a gap, a triangle on top, and around it the distance: an arc from 12 o'clock as long as the target is far, thick where the weapon reaches well.
        // Nothing to measure = the whole arc. Its scale is for this game's maps, half the real one's.
        // Here the weapons point where the grid does, so both share one middle. Loading: the cross is faint.
        public const float AspSize = 1.5f;      // times the real one's: our glass stands closer to the eye, and the grid fills it as it does there
        public const float ArcRange = 1050f, ArcTurn = 105f, ArcStep = 150f, ArcR = 49f, GunNear = 100f, GunFar = 600f, RocketNear = 200f, RocketFar = 800f;
        static float Turn(float metres) { return Top - metres / ArcRange * ArcTurn * (float)Math.PI / 180f; }
        // It has many lines and moves every frame: the picture is built only when something on it changes, and then only carried to its place.
        static ScopePicture asp; static float aspMil, aspSoft; static int aspFar; static bool aspRocket, aspReady; static float[] aspC;
        public static void Asp(ScopePicture p, float mil, float x, float y, float range, bool rocket, float ready, float[] c)
        {
            int far = (int)Math.Round(range / 5f); bool full = ready >= 0.999f;
            if (asp == null || Math.Abs(aspMil - mil) > mil * 0.0005f || aspSoft != p.Soft || aspFar != far || aspRocket != rocket || aspReady != full || aspC != c) { asp = new ScopePicture { Soft = p.Soft }; AspLines(asp, mil, 0f, 0f, far * 5f, rocket, ready, c); aspMil = mil; aspSoft = p.Soft; aspFar = far; aspRocket = rocket; aspReady = full; aspC = c; }
            int n = p.Points.Count; p.Points.Capacity = Math.Max(p.Points.Capacity, n + asp.Points.Count); foreach (var v in asp.Points) { var q = v; q.X += x; q.Y += y; p.Points.Add(q); } if (n == 0) p.Triangles.AddRange(asp.Triangles); else foreach (int i in asp.Triangles) p.Triangles.Add(i + n);
        }
        static void AspLines(ScopePicture p, float mil, float x, float y, float range, bool rocket, float ready, float[] c)
        {
            mil *= AspSize; var l = new HudLight(p.Soft) { Glow = 0.014f }; float w = 0.42f * mil, a = ready >= 0.999f ? 1f : 0.45f; bool fine = 10f * mil > p.Soft * 7.5f;      // the short ticks only where they don't run together
            l.Ring(x, y, 40f * mil, w, c); l.Ring(x, y, 15f * mil, w, c);
            for (int q = 0; q < 4; q++)
            {
                float dx = q == 0 ? mil : q == 1 ? -mil : 0f, dy = q == 2 ? mil : q == 3 ? -mil : 0f, end = q == 2 ? 50f : q == 3 ? 95f : 79f; l.Line(x + dx * 15f, y + dy * 15f, x + dx * end, y + dy * end, w, c); l.Line(x + dx * 4f, y + dy * 4f, x + dx * 15f, y + dy * 15f, w, c, a);
                for (int t = 2; t * 10f < end; t++) { bool big = t % 4 == 2 || t == 8; if (t == 4 || !fine && (!big || t == 2)) continue; float h = big ? 6f : 2.8f; l.Line(x + dx * t * 10f - dy * h, y + dy * t * 10f - dx * h, x + dx * t * 10f + dy * h, y + dy * t * 10f + dx * h, w, c); }
            }
            l.Dot(x, y, 0.6f * mil, c);
            float far = range > 0f ? Math.Max(60f, Math.Min(ArcRange, range)) : ArcRange, from = rocket ? RocketNear : GunNear, to = Math.Min(far, rocket ? RocketFar : GunFar), r = ArcR * mil; l.Arc(x, y, r, Turn(0f), Turn(far), w, c); if (to > from) l.Arc(x, y, r, Turn(from), Turn(to), Math.Max(w * 3.2f, p.Soft * 1.7f), c);
            if (fine) for (float m = ArcStep; m <= far + 1f; m += ArcStep) { float t = Turn(m), u = (float)Math.Cos(t), v = (float)Math.Sin(t); l.Line(x + u * (r - 4f * mil), y + v * (r - 4f * mil), x + u * r, y + v * r, w, c); }
            l.Into(p);
        }
        // Where you really fly: a circle with wings and a fin. r = the circle's radius.
        public static void Path(ScopePicture p, float r, float x, float y, float[] c)
        {
            var l = new HudLight(p.Soft); float w = Math.Max(0.0028f, r * 0.10f); l.Ring(x, y, r, w, c); foreach (int s in new[] { -1, 1 }) l.Line(x + s * r, y, x + s * 2.3f * r, y, w, c); l.Line(x, y + r, x, y + 1.9f * r, w, c); l.Into(p);
        }
        // The level: the true horizon left and right of the nose, its short ends to the ground. at: as for VehicleSightModel.Pilot.
        public static void Level(ScopePicture p, Func<float, float, float[]> at, float[] c)
        {
            var l = new HudLight(p.Soft); float w = 0.0030f;
            foreach (int k in new[] { -1, 1 })
            {
                var a = at(k * 4f, 0f); var b = at(k * 9f, 0f); var e = at(k * 4f, -1f); if (a == null || b == null || e == null || Math.Abs(a[0]) > 1.1f || Math.Abs(a[1]) > 0.62f) continue; l.Path(new[] { e[0], a[0], b[0] }, new[] { e[1], a[1], b[1] }, false, w, c);
            }
            l.Into(p);
        }

        public static string Heading(float d) { int n = (int)Math.Round(d); return ((n % 360 + 360) % 360).ToString("000"); }

        // ---- the glass
        // Only what lies inside the outline stays: convex, its corners in order, either way round.
        public static ScopePicture Clip(ScopePicture p, float[][] edge)
        {
            var o = new ScopePicture { Soft = p.Soft }; if (edge == null || edge.Length < 3) return o; float area = 0f; for (int i = 0; i < edge.Length; i++) { var a = edge[i]; var b = edge[(i + 1) % edge.Length]; area += a[0] * b[1] - b[0] * a[1]; } if (Math.Abs(area) < 1e-7f) return o; float way = Math.Sign(area);
            // Nearly everything lies inside: those points and triangles go over as they are, only the ones on the edge are cut (every frame, so it has to be quick).
            int n = p.Points.Count, m = edge.Length; var inside = new bool[n]; bool all = true; var ex = new float[m]; var ey = new float[m]; var ek = new float[m];
            for (int e = 0; e < m; e++) { var a = edge[e]; var b = edge[(e + 1) % m]; ex[e] = -(b[1] - a[1]) * way; ey[e] = (b[0] - a[0]) * way; ek[e] = -a[0] * ex[e] - a[1] * ey[e]; }
            for (int i = 0; i < n; i++) { var q = p.Points[i]; bool ok = true; for (int e = 0; e < m; e++) if (q.X * ex[e] + q.Y * ey[e] + ek[e] < 0f) { ok = false; break; } inside[i] = ok; all &= ok; }
            if (all) return p; o.Points.Capacity = n + 256; o.Triangles.Capacity = p.Triangles.Count + 256; for (int i = 0; i < n; i++) { var q = p.Points[i]; if (!inside[i]) { q.X = edge[0][0]; q.Y = edge[0][1]; } o.Points.Add(q); }
            var now = new List<ScopePoint>(); var next = new List<ScopePoint>();
            for (int t = 0; t + 2 < p.Triangles.Count; t += 3)
            {
                int t0 = p.Triangles[t], t1 = p.Triangles[t + 1], t2 = p.Triangles[t + 2]; if (inside[t0] && inside[t1] && inside[t2]) { o.Triangles.Add(t0); o.Triangles.Add(t1); o.Triangles.Add(t2); continue; }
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
