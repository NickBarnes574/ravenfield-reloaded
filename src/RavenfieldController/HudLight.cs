// Lines of light for the pilots' displays (Nick, 2 Jan 2027: more contrast, a subtle glow on all of them, symbols drawn properly).
// Strokes are collected first, then laid down in three layers, so that no line's dark edge covers another line: a dark edge against snow and sky, the glow, the line itself.
// Curves are one band with clean joints, and the soft layers have round ends. Pure, tested by tests/PilotLooksTests.cs. Places in units (VehicleSightModel).
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal sealed class HudLight
    {
        sealed class Stroke { public float[] X, Y; public bool Closed; public float Half, A; public float[] C; }
        readonly List<Stroke> strokes = new List<Stroke>(); readonly float soft;
        public const float Edge = 0.0095f, EdgeA = 0.80f, GlowA = 0.32f; public float Glow = 0.020f;      // how far the dark edge and the glow reach, and how strong they are on the line
        public HudLight(float soft) { this.soft = soft; }
        // A line is never thinner than this: about two pixels at 720 lines.
        public float Wide(float half) { return Math.Max(half, soft * 0.8f); }

        public void Line(float x0, float y0, float x1, float y1, float half, float[] c, float a = 1f) { Path(new[] { x0, x1 }, new[] { y0, y1 }, false, half, c, a); }
        public void Path(float[] x, float[] y, bool closed, float half, float[] c, float a = 1f) { if (a > 0f) strokes.Add(new Stroke { X = x, Y = y, Closed = closed, Half = Wide(half), C = c, A = a }); }
        public void Ring(float cx, float cy, float r, float half, float[] c, float a = 1f) { Arc(cx, cy, r, 0f, 2f * (float)Math.PI, half, c, a); }
        public void Arc(float cx, float cy, float r, float from, float to, float half, float[] c, float a = 1f)
        {
            float turn = Math.Abs(to - from); if (turn < 0.01f) return; bool closed = turn > 2f * (float)Math.PI - 0.001f; int n = Math.Max(2, (int)Math.Ceiling(turn / (2f * Math.PI) * Math.Max(24f, Math.Min(64f, r / soft * 1.1f)))), count = closed ? n : n + 1; var x = new float[count]; var y = new float[count];
            for (int i = 0; i < count; i++) { double t = from + (to - from) * i / n; x[i] = cx + r * (float)Math.Cos(t); y[i] = cy + r * (float)Math.Sin(t); } Path(x, y, closed, half, c, a);
        }
        public void Dot(float x, float y, float r, float[] c, float a = 1f) { strokes.Add(new Stroke { X = new[] { x }, Y = new[] { y }, Half = Math.Max(r, soft), C = c, A = a }); }

        public void Into(ScopePicture p)
        {
            foreach (var s in strokes) Lay(p, s, new[] { 0f, s.Half, s.Half + Edge * 0.45f, s.Half + Edge }, new[] { EdgeA * s.A, EdgeA * s.A, EdgeA * 0.55f * s.A, 0f }, VehicleSightModel.Dark, true);
            foreach (var s in strokes) Lay(p, s, new[] { 0f, s.Half, s.Half + Glow * 0.35f, s.Half + Glow }, new[] { GlowA * s.A, GlowA * s.A, GlowA * 0.38f * s.A, 0f }, s.C, true);
            foreach (var s in strokes) Lay(p, s, new[] { 0f, s.Half, s.Half + soft }, new[] { s.A, s.A, 0f }, s.C, s.X.Length == 1);
        }

        static int Put(ScopePicture p, float x, float y, float[] c, float a) { p.Points.Add(new ScopePoint { X = x, Y = y, R = c[0], G = c[1], B = c[2], A = a }); return p.Points.Count - 1; }
        static void Quad(ScopePicture p, int a, int b, int c, int d) { p.Triangles.Add(a); p.Triangles.Add(b); p.Triangles.Add(c); p.Triangles.Add(a); p.Triangles.Add(c); p.Triangles.Add(d); }
        // One layer of a stroke: how strong it is at each distance from its middle line.
        static void Lay(ScopePicture p, Stroke s, float[] far, float[] a, float[] c, bool round)
        {
            int n = s.X.Length, k = far.Length, wide = 2 * k - 1, last = -1, first = -1; if (n == 1) { Fan(p, s.X[0], s.Y[0], 0f, 2f * (float)Math.PI, 16, far, a, c); return; }
            for (int i = 0; i < n; i++)
            {
                float ax, ay, bx, by; Way(s, i - 1, out ax, out ay); Way(s, i, out bx, out by); float nx = -(ay + by), ny = ax + bx, l = (float)Math.Sqrt(nx * nx + ny * ny); if (l < 1e-6f) { nx = -by; ny = bx; l = 1f; } nx /= l; ny /= l; float m = 1f / Math.Max(0.5f, -ay * nx + ax * ny);
                int at = p.Points.Count; for (int j = 0; j < wide; j++) { int q = Math.Abs(j - k + 1); float d = (j < k - 1 ? -far[q] : far[q]) * m; Put(p, s.X[i] + nx * d, s.Y[i] + ny * d, c, a[q]); }
                if (last >= 0) for (int j = 0; j + 1 < wide; j++) Quad(p, last + j, last + j + 1, at + j + 1, at + j); else first = at; last = at;
            }
            if (s.Closed) { for (int j = 0; j + 1 < wide; j++) Quad(p, last + j, last + j + 1, first + j + 1, first + j); return; }
            if (!round) return; float ex, ey; Way(s, 0, out ex, out ey); float half = (float)Math.PI / 2f, t = (float)Math.Atan2(ey, ex); Fan(p, s.X[0], s.Y[0], t + half, t + 3f * half, 4, far, a, c); Way(s, n - 2, out ex, out ey); t = (float)Math.Atan2(ey, ex); Fan(p, s.X[n - 1], s.Y[n - 1], t - half, t + half, 4, far, a, c);
        }
        // Which way the piece after point i runs. Before the first and after the last point an open line goes straight on.
        static void Way(Stroke s, int i, out float x, out float y)
        {
            int n = s.X.Length; if (!s.Closed) i = Math.Max(0, Math.Min(n - 2, i)); i = (i + n) % n; int j = (i + 1) % n; x = s.X[j] - s.X[i]; y = s.Y[j] - s.Y[i]; float l = (float)Math.Sqrt(x * x + y * y); if (l > 1e-9f) { x /= l; y /= l; }
        }
        static void Fan(ScopePicture p, float x, float y, float from, float to, int n, float[] far, float[] a, float[] c)
        {
            int m = Put(p, x, y, c, a[0]), k = far.Length - 1, first = p.Points.Count; for (int i = 0; i <= n; i++) { double t = from + (to - from) * i / n; float u = (float)Math.Cos(t), v = (float)Math.Sin(t); for (int j = 1; j <= k; j++) Put(p, x + u * far[j], y + v * far[j], c, a[j]); }
            for (int i = 0; i < n; i++) { int q = first + i * k, r = q + k; p.Triangles.Add(m); p.Triangles.Add(q); p.Triangles.Add(r); for (int j = 0; j + 1 < k; j++) Quad(p, q + j, q + j + 1, r + j + 1, r + j); }
        }
        // A tinted pane behind the symbols, as the real glass: convex, its corners in order.
        public static void Pane(ScopePicture p, float[][] edge, float[] c, float a)
        {
            if (edge == null || edge.Length < 3 || a <= 0f) return; int first = p.Points.Count; foreach (var q in edge) Put(p, q[0], q[1], c, a); for (int i = 1; i + 1 < edge.Length; i++) { p.Triangles.Add(first); p.Triangles.Add(first + i); p.Triangles.Add(first + i + 1); }
        }
    }
}
