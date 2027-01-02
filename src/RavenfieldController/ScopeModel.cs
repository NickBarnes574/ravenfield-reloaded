// What you see through a scope, and its zoom (Nick, 30 Dec 2026: "the sniper scope when you zoom in looks kind of trash and
// skips for a second, and there's no way to zoom in or out"). Unity-free (tests/ScopeTests.cs); Scopes.cs puts it on the screen.
//   - One unit = the radius of the lens, y up, the middle at 0,0. Every edge has a soft border, so nothing is jagged.
//   - The marks are real mils (1 mil = 10 cm at 100 m, 1 m at 1000 m) at the zoom you are at. Which ones show depends on the room.
//   - Not colors of the interface: this is a thing in the world, like the gun.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal struct ScopePoint { public float X, Y, R, G, B, A; }

    // Triangles with a color per corner, drawn in order.
    internal sealed class ScopePicture
    {
        public readonly List<ScopePoint> Points = new List<ScopePoint>();
        public readonly List<int> Triangles = new List<int>();
        public float Soft = 0.003f;              // width of a soft border: about a pixel

        int Put(float x, float y, float[] c, float a) { Points.Add(new ScopePoint { X = x, Y = y, R = c[0], G = c[1], B = c[2], A = a }); return Points.Count - 1; }
        void Quad(int a, int b, int c, int d) { Triangles.Add(a); Triangles.Add(b); Triangles.Add(c); Triangles.Add(a); Triangles.Add(c); Triangles.Add(d); }

        // Light around a dot: strongest in the middle, gone at r.
        public void Glow(float x, float y, float r, float[] c, float a)
        {
            const int N = 20; int m = Put(x, y, c, a), first = Points.Count;
            for (int i = 0; i < N; i++) { double t = i * Math.PI * 2 / N; Put(x + r * (float)Math.Cos(t), y + r * (float)Math.Sin(t), c, 0f); }
            for (int i = 0; i < N; i++) { Triangles.Add(m); Triangles.Add(first + i); Triangles.Add(first + (i + 1) % N); }
        }

        // A pane of glass between two sizes of its outline: 1 = its edge. square: a window with round corners instead of a lens.
        public void Pane(bool square, float r0, float r1, float[] c, float a0, float a1)
        {
            const int N = 48; int first = Points.Count;
            for (int i = 0; i < N; i++)
            {
                double t = i * Math.PI * 2 / N; float x = (float)Math.Cos(t), y = (float)Math.Sin(t), e = square ? (float)Math.Pow(Math.Pow(Math.Abs(x), 8) + Math.Pow(Math.Abs(y), 8), -0.125) : 1f;
                Put(x * e * r0, y * e * r0, c, a0); Put(x * e * r1, y * e * r1, c, a1);
            }
            for (int i = 0; i < N; i++) { int p = first + i * 2, q = first + (i + 1) % N * 2; Quad(p, p + 1, q + 1, q); }
        }

        // half = half the width.
        public void Line(float x0, float y0, float x1, float y1, float half, float[] c, float a = 1f)
        {
            float dx = x1 - x0, dy = y1 - y0, l = (float)Math.Sqrt(dx * dx + dy * dy); if (l < 1e-6f) return;
            float nx = -dy / l, ny = dx / l; int last0 = 0, last1 = 0;
            var side = new[] { -half - Soft, -half, half, half + Soft };
            for (int i = 0; i < 4; i++)
            {
                float k = i == 0 || i == 3 ? 0f : a;
                int p = Put(x0 + nx * side[i], y0 + ny * side[i], c, k), q = Put(x1 + nx * side[i], y1 + ny * side[i], c, k);
                if (i > 0) Quad(last0, p, q, last1);
                last0 = p; last1 = q;
            }
        }

        public void Dot(float x, float y, float r, float[] c, float a = 1f, int N = 14)
        {
            int m = Put(x, y, c, a), first = Points.Count;
            for (int i = 0; i < N; i++) { double t = i * Math.PI * 2 / N; float s = (float)Math.Cos(t), u = (float)Math.Sin(t); Put(x + s * r, y + u * r, c, a); Put(x + s * (r + Soft), y + u * (r + Soft), c, 0f); }
            for (int i = 0; i < N; i++) { int p = first + i * 2, q = first + (i + 1) % N * 2; Triangles.Add(m); Triangles.Add(p); Triangles.Add(q); Quad(p, p + 1, q + 1, q); }
        }

        public void Arc(float r, float from, float to, float half, float[] c, float a = 1f)
        {
            int n = Math.Max(2, (int)(Math.Abs(to - from) / 0.12f)); float x = r * (float)Math.Cos(from), y = r * (float)Math.Sin(from);
            for (int i = 1; i <= n; i++) { double t = from + (to - from) * i / n; float u = r * (float)Math.Cos(t), v = r * (float)Math.Sin(t); Line(x, y, u, v, half, c, a); x = u; y = v; }
        }

        // A band around the outline of the lens (or lenses): color and alpha at each edge, lit from above by "light" (0 = evenly).
        public void Band(float apart, float r0, float r1, float g0, float g1, float a0, float a1, float light = 0f)
        {
            const int N = 128; int first = Points.Count;
            for (int i = 0; i < N; i++)
            {
                double t = i * Math.PI * 2 / N; float c = (float)Math.Cos(t), s = (float)Math.Sin(t), e = ScopeModel.Edge(apart, c, s) - 1f, up = 1f + light * s;
                Put(c * (r0 + e), s * (r0 + e), Cool(g0 * up), a0); Put(c * (r1 + e), s * (r1 + e), Cool(g1 * up), a1);
            }
            for (int i = 0; i < N; i++) { int p = first + i * 2, q = first + (i + 1) % N * 2; Quad(p, p + 1, q + 1, q); }
        }
        // The same around a window with round corners: w and h are half its sizes, r its corners; d0 to d1 past its edge.
        public void Window(float w, float h, float r, float d0, float d1, float g0, float g1, float a0, float a1)
        {
            const int N = 10; int first = Points.Count, all = 4 * (N + 1);
            for (int i = 0; i < all; i++)
            {
                int q = i / (N + 1); double t = (q + (i % (N + 1)) / (double)N) * Math.PI / 2; float c = (float)Math.Cos(t), s = (float)Math.Sin(t), x = (q == 0 || q == 3 ? 1f : -1f) * (w - r), y = (q < 2 ? 1f : -1f) * (h - r);
                Put(x + c * (r + d0), y + s * (r + d0), Cool(g0), a0); Put(x + c * (r + d1), y + s * (r + d1), Cool(g1), a1);
            }
            for (int i = 0; i < all; i++) { int p = first + i * 2, q = first + (i + 1) % all * 2; Quad(p, p + 1, q + 1, q); }
        }
        static float[] Cool(float g) { return new[] { g * 0.94f, g * 0.98f, g * 1.08f }; }

        // The few letters a sight's screen shows, as strokes: x, y of each corner, 1 = the letter's width and height. x0 = the left end, y0 = the middle.
        static readonly Dictionary<char, float[][]> Letters = new Dictionary<char, float[][]>
        {
            { 'W', new[] { new[] { 0f, 1f, 0.22f, 0f, 0.5f, 0.65f, 0.78f, 0f, 1f, 1f } } }, { 'H', new[] { new[] { 0f, 0f, 0f, 1f }, new[] { 1f, 0f, 1f, 1f }, new[] { 0f, 0.5f, 1f, 0.5f } } },
            { 'T', new[] { new[] { 0f, 1f, 1f, 1f }, new[] { 0.5f, 1f, 0.5f, 0f } } }, { 'O', new[] { new[] { 0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f, 0f, 0f } } }, { 'F', new[] { new[] { 0f, 0f, 0f, 1f, 1f, 1f }, new[] { 0f, 0.5f, 0.8f, 0.5f } } },
            { 'V', new[] { new[] { 0f, 1f, 0.5f, 0f, 1f, 1f } } }, { 'N', new[] { new[] { 0f, 0f, 0f, 1f, 1f, 0f, 1f, 1f } } }
        };
        const float Wide = 0.62f, Apart = 0.95f;      // a letter's width and the step to the next, in heights
        public static float Long(string t, float h) { return h * (Apart * (t.Length - 1) + Wide); }
        public void Word(string t, float x0, float y0, float h, float half, float[] c, float a = 1f)
        {
            for (int i = 0; i < t.Length; i++)
            {
                float[][] all; if (!Letters.TryGetValue(t[i], out all)) continue; float x = x0 + i * Apart * h, y = y0 - h / 2f;
                foreach (var k in all) for (int j = 2; j < k.Length; j += 2) Line(x + k[j - 2] * Wide * h, y + k[j - 1] * h, x + k[j] * Wide * h, y + k[j + 1] * h, half, c, a);
            }
        }

        // Small numbers beside the marks, drawn as strokes. x = the middle.
        static readonly string[] Strokes = { "abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg" };
        public void Number(int n, float x, float y, float h, float half, float[] c, float a = 1f)
        {
            string t = n.ToString(); float w = h * 0.5f, step = w * 1.5f, x0 = x - (t.Length - 1) * step / 2f - w / 2f, m = h / 2f;
            foreach (char d in t)
            {
                foreach (char s in Strokes[d - '0'])
                    switch (s)
                    {
                        case 'a': Line(x0, y + m, x0 + w, y + m, half, c, a); break;
                        case 'b': Line(x0 + w, y + m, x0 + w, y, half, c, a); break;
                        case 'c': Line(x0 + w, y, x0 + w, y - m, half, c, a); break;
                        case 'd': Line(x0, y - m, x0 + w, y - m, half, c, a); break;
                        case 'e': Line(x0, y, x0, y - m, half, c, a); break;
                        case 'f': Line(x0, y + m, x0, y, half, c, a); break;
                        default: Line(x0, y, x0 + w, y, half, c, a); break;
                    }
                x0 += step;
            }
        }
    }

    // How far a scope is turned up. It moves smoothly, as evenly over 2 to 4 times as over 10 to 20.
    internal sealed class ScopeZoom
    {
        public readonly float[] Steps;
        public float At { get; private set; }
        public float To { get; private set; }
        readonly bool clicks;                    // only its steps: a lever or a hinge, not a ring
        public ScopeZoom(float[] steps, bool clicks = false) { Steps = steps; this.clicks = clicks; At = To = steps[0]; }
        public bool Variable { get { return Steps.Length > 1; } }
        public float Least { get { return Steps[0]; } }
        public float Most { get { return Steps[Steps.Length - 1]; } }

        // The next mark on the ring. False = already at the end.
        public bool Step(int way)
        {
            float to = To;
            if (way > 0) { foreach (var s in Steps) if (s > To * 1.02f) { to = s; break; } }
            else for (int i = Steps.Length - 1; i >= 0; i--) if (Steps[i] < To * 0.98f) { to = Steps[i]; break; }
            bool moved = to != To; To = to; return moved;
        }
        // Held down: turns the ring without stopping, from end to end in about two seconds.
        public void Turn(int way, float dt) { if (Variable && !clicks) To = Math.Max(Least, Math.Min(Most, To * (float)Math.Pow(Most / Least, way * dt / 2f))); }
        // True while it moves.
        public bool Tick(float dt)
        {
            if (At == To) return false;
            float left = (float)Math.Log(To / At) * (float)Math.Exp(-dt * 16f);
            At = Math.Abs(left) < 0.004f ? To : To * (float)Math.Exp(-left); return true;
        }
    }

    internal static class ScopeModel
    {
        public const float LensHeight = 0.92f;                        // the lens takes this part of the screen's height
        public const float Opens = 0.16f;                             // seconds until the eye is behind the scope
        public const float HoldAfter = 0.28f;                         // a press this long turns the ring on and on
        public const float Raised = 0.8f;                             // the view while the gun comes up, part of the normal angle
        static readonly float[] Black = { 0.012f, 0.012f, 0.014f }; internal static readonly float[] Lit = { 0.90f, 0.14f, 0.07f };

        // The rim of one lens, or of the two circles of binoculars, "apart" from the middle: how far it is in this direction.
        public static float Edge(float apart, float c, float s)
        {
            if (apart <= 0f) return 1f;
            float x = Math.Abs(c) * apart, d = 1f - apart * apart * s * s; return d <= 0f ? 0f : x + (float)Math.Sqrt(d);
        }

        // One mil in lens radii, for the camera's upright angle in degrees.
        public static float Mil(float fov) { return 0.001f / ((float)Math.Tan(fov * Math.PI / 360) * LensHeight); }

        // The eyepiece around the picture, out to the corners of a 32:9 screen.
        public static ScopePicture Housing(float apart = 0f)
        {
            var p = new ScopePicture();
            p.Band(apart, 0.992f, 1f, 0.01f, 0.01f, 0f, 1f); p.Band(apart, 1f, 1.012f, 0.01f, 0.02f, 1f, 1f);
            p.Band(apart, 1.012f, 1.020f, 0.02f, 0.17f, 1f, 1f, 0.75f); p.Band(apart, 1.020f, 1.034f, 0.17f, 0.12f, 1f, 1f, 0.75f); p.Band(apart, 1.034f, 1.042f, 0.12f, 0.025f, 1f, 1f, 0.6f);
            p.Band(apart, 1.042f, 1.056f, 0.025f, 0.025f, 1f, 1f); p.Band(apart, 1.056f, 1.075f, 0.030f, 0.085f, 1f, 1f, 0.6f); p.Band(apart, 1.075f, 1.20f, 0.085f, 0.060f, 1f, 1f, 0.6f);
            p.Band(apart, 1.20f, 1.55f, 0.060f, 0.018f, 1f, 1f, 0.5f); p.Band(apart, 1.55f, 5f, 0.018f, 0.010f, 1f, 1f);
            return p;
        }

        // The dark edge of the picture. It moves a little when the gun does and opens up when the eye comes behind the scope.
        public static ScopePicture Shadow(float apart = 0f)
        {
            var p = new ScopePicture();
            p.Band(apart, 0.70f, 0.84f, 0f, 0f, 0f, 0.10f); p.Band(apart, 0.84f, 0.93f, 0f, 0f, 0.10f, 0.42f); p.Band(apart, 0.93f, 1f, 0f, 0f, 0.42f, 0.96f); p.Band(apart, 1f, 9f, 0f, 0f, 0.97f, 1f);
            return p;
        }

        // The same two for a screen with round corners instead of a lens (the Javelin's, the AN/PAS-13's): half its width and height, its corners.
        public static ScopePicture WindowShadow(float w, float h, float r)
        {
            var p = new ScopePicture(); p.Window(w, h, r, -0.10f, -0.03f, 0f, 0f, 0f, 0.35f); p.Window(w, h, r, -0.03f, 0.015f, 0f, 0f, 0.35f, 1f); p.Window(w, h, r, 0.015f, 9f, 0f, 0f, 1f, 1f);
            return p;
        }
        public static ScopePicture WindowHousing(float w, float h, float r)
        {
            var p = new ScopePicture(); p.Window(w, h, r, 0.10f, 0.118f, 0.022f, 0.055f, 0f, 1f); p.Window(w, h, r, 0.118f, 0.136f, 0.055f, 0.10f, 1f, 1f); p.Window(w, h, r, 0.136f, 0.15f, 0.10f, 0.022f, 1f, 1f); p.Window(w, h, r, 0.15f, 8f, 0.022f, 0.016f, 1f, 1f);
            return p;
        }

        static readonly float[] Room = { 0.1f, 0.2f, 0.5f, 1f, 2f, 5f, 10f, 20f, 50f };
        // The finest marks with at least this much room between them, in mils.
        public static float Every(float mil, float room) { foreach (var r in Room) if (r * mil >= room) return r; return Room[Room.Length - 1]; }

        // The marks in the glass. id = the sight of GunKitModel; soft = a pixel, in lens radii.
        public static ScopePicture Marks(string id, float fov, float soft = 0.003f)
        {
            var p = new ScopePicture { Soft = soft }; float m = Mil(fov), w = Math.Max(0.0016f, soft * 0.35f), thick = 0.010f;
            if (id == "combat") { Chevron(p, w); return p; }
            if (id == "holomag") { Ring(p, m, 0f, 0f, soft); return p; }
            if (id == "specter") { Specter(p, w); return p; }
            if (id == "pso") { Pso(p, m, w, ToTheEye); return p; }
            if (id == "posp") { Pso(p, m, w, 1.5f); return p; }      // its picture is as wide as the real one's already, and at nine times larger marks would hide a soldier
            if (id == "pgo") { Pgo(p, m, w); return p; }
            if (id == "xbowscope") { Bow(p, m, w); return p; }
            if (id == "kashtan") { Kashtan(p, m, w); return p; }
            if (id == "mgo") { Mgo(p, m, w); return p; }
            if (id == "pas13") { Thermal(p, m, fov, soft); return p; }
            bool tree = id == "mk5" || id == "atacr", dots = id == "m3a", ring = id == "scope";
            float end = tree ? 0.62f : dots ? 0.52f : 0.55f, gap = ring ? 0.05f : tree ? 0.022f : 0f;
            // Heavy posts from the rim, thin lines to the middle. The long range scopes leave the top open.
            foreach (float s in new[] { -1f, 1f }) p.Line(s * end, 0f, s * 1.01f, 0f, thick, Black);
            p.Line(0f, -(tree ? 0.80f : end), 0f, -1.01f, thick, Black); if (!tree) p.Line(0f, end, 0f, 1.01f, thick, Black);
            foreach (float s in new[] { -1f, 1f }) p.Line(s * gap, 0f, s * end, 0f, w, Black);
            p.Line(0f, -gap, 0f, -(tree ? 0.80f : end), w, Black); p.Line(0f, gap, 0f, tree ? 0.30f : end, w, Black);

            float fine = Every(m, dots ? 0.055f : 0.026f), far = Every(m, 0.115f), low = tree ? 0.79f : end - 0.02f;
            for (int i = 1; i * fine * m < 0.8f && id != "mp5scope"; i++)      // the MP5's: only the cross
            {
                float mils = i * fine, at = mils * m; bool big = Math.Abs(mils / far - (float)Math.Round(mils / far)) < 0.01f; float h = big ? 0.022f : 0.011f;
                if (at <= gap) continue;
                bool wide = at < end - 0.01f, up = at < (tree ? 0.30f : end - 0.01f), down = at < low;
                if (dots)
                {
                    float r = big ? 0.0085f : 0.0060f;
                    if (wide) { p.Dot(at, 0f, r, Black); p.Dot(-at, 0f, r, Black); } if (up) p.Dot(0f, at, r, Black); if (down) p.Dot(0f, -at, r, Black);
                    continue;
                }
                if (wide) { p.Line(at, -h, at, h, w, Black); p.Line(-at, -h, -at, h, w, Black); }
                if (up) p.Line(-h, at, h, at, w, Black);
                if (down) p.Line(-h, -at, h, -at, w, Black);
                if (!big) continue;
                if (down && !ring) p.Number((int)Math.Round(mils), tree && id == "atacr" ? -0.055f : 0.05f, -at, 0.030f, w * 0.9f, Black, 0.92f);
                if (tree && wide) p.Number((int)Math.Round(mils), at, 0.045f, 0.026f, w * 0.9f, Black, 0.85f);
                // Wind marks beside every numbered line: a small dot for each step to the side, more of them further down.
                if (tree && down) for (int k = 1; k <= 1 + (int)Math.Round(at / (far * m)) && k * far * m < 0.5f; k++) foreach (float s in new[] { -1f, 1f }) if (k > 1 || id == "atacr" || s < 0f) p.Dot(s * k * far * m, -at, 0.0042f, Black, 0.9f);
            }
            // The lit middle.
            if (ring) { p.Dot(0f, 0f, 0.0075f, Lit); foreach (float s in new[] { 0.35f, 2.45f, 4.54f }) p.Arc(0.085f, s, s + 1.4f, 0.0045f, Lit); }
            else if (id == "atacr") { p.Dot(0f, 0f, 0.0045f, Lit); foreach (float s in new[] { -1f, 1f }) { p.Line(s * gap, 0f, s * 0.11f, 0f, w * 1.3f, Lit); p.Line(0f, s * gap, 0f, s * 0.11f, w * 1.3f, Lit); } }
            else if (id == "mk5") p.Dot(0f, 0f, 0.0050f, Lit);
            return p;
        }

        // ---- sights without a tube before the eye: the dot or ring floats ahead of the gun, seen through a pane of glass

        // A pixel at one metre, for the camera's upright angle.
        public static float Pixel(float fov, int height) { return 2f * (float)Math.Tan(fov * Math.PI / 360) / Math.Max(1, height); }

        // Is this place on the pane? 1 on it, 0 past the edge. x and y: 1 = half the pane's width and height, from its middle.
        public static float OnGlass(bool square, float x, float y)
        {
            double d = square ? Math.Pow(Math.Pow(Math.Abs(x), 8) + Math.Pow(Math.Abs(y), 8), 0.125) : Math.Sqrt(x * x + y * y);
            return (float)Math.Max(0, Math.Min(1, (1 - d) / 0.05));
        }

        // The lit mark of a sight, in metres at one metre away. The dots are a little and the ring twice their real size, or a
        // screen can't show them (the real ring is 68 minutes of angle wide: 27 pixels at 720 lines).
        public static ScopePicture Floating(string id, float pixel)
        {
            var p = new ScopePicture { Soft = pixel };
            if (id == "holo" || id == "holomag") { Ring(p, 0.00212f, 0.0006f, 0.0010f, pixel); return p; }
            if (id == "kobra")
            {
                // A small dot with a roof under it, one of the real one's four marks.
                float d = Math.Max(0.0009f, pixel * 1.4f), line = Math.Max(0.00035f, pixel * 0.6f);
                p.Glow(0f, 0f, d * 4.5f, Lit, 0.28f); p.Dot(0f, 0f, d, Lit); foreach (float s in new[] { -1f, 1f }) p.Line(0f, -d * 3.2f, s * d * 3.4f, -d * 6.6f, line, Lit); return p;
            }
            if (id == "m2a1")
            {
                // The M32's: the dot for the distance its sights are set for, lines with numbers for 50 m nearer and further, small dots between them.
                var gun = GunSpec.M32; float zero = gun.Rocket.Zero, d = Math.Max(0.0013f, pixel * 1.7f), line = Math.Max(0.00040f, pixel * 0.6f); p.Glow(0f, 0f, d * 4f, Lit, 0.28f); p.Dot(0f, 0f, d, Lit);
                foreach (int m in new[] { 50, 75, 125, 150 })
                {
                    float y = -PgoDrop(gun.Shots.Speed, zero, m) / 1000f; if (m % 50 != 0) { p.Dot(0f, y, d * 0.6f, Lit); continue; }
                    p.Line(-0.0065f, y, 0.0065f, y, line, Lit); p.Number(m, 0.0155f, y, 0.0062f, line * 0.9f, Lit, 0.95f);
                }
                return p;
            }
            float r = Math.Max(id == "micro" ? 0.0010f : 0.0014f, pixel * (id == "micro" ? 1.5f : 2f));
            p.Glow(0f, 0f, r * 4.5f, Lit, 0.30f); p.Dot(0f, 0f, r, Lit); return p;
        }

        // The holographic sight: a ring with four marks and a small dot. mil: one mil, in the picture's units.
        static void Ring(ScopePicture p, float mil, float least, float dot, float pixel)
        {
            float r = 9.9f * mil, w = Math.Max(Math.Max(least, 0.30f * mil), pixel * 0.55f);
            p.Glow(0f, 0f, r * 0.45f, Lit, 0.12f); p.Dot(0f, 0f, Math.Max(Math.Max(dot, 0.32f * mil), pixel), Lit);
            p.Arc(r, 0f, 2f * (float)Math.PI, w, Lit);
            for (int i = 0; i < 4; i++) { float c = i == 0 ? 1f : i == 2 ? -1f : 0f, s = i == 1 ? 1f : i == 3 ? -1f : 0f; p.Line(c * (r + w), s * (r + w), c * r * 1.24f, s * r * 1.24f, w, Lit); }
        }

        // The glass itself, 1 = its edge: hardly a tint in the middle, darker to the rim, and the coating catches some sky.
        public static ScopePicture Glass(bool square)
        {
            var p = new ScopePicture(); float[] tint = square ? new[] { 0.10f, 0.13f, 0.12f } : new[] { 0.08f, 0.13f, 0.16f }, sky = { 0.62f, 0.78f, 0.90f };
            p.Pane(square, 0f, 0.74f, tint, 0.05f, 0.06f); p.Pane(square, 0.74f, 0.90f, tint, 0.06f, 0.20f); p.Pane(square, 0.90f, 1f, Black, 0.24f, 0.62f);
            if (square) { p.Soft = 0.10f; p.Line(-0.80f, 0.30f, -0.30f, 0.80f, 0.03f, sky, 0.09f); p.Line(-0.80f, 0.02f, -0.02f, 0.80f, 0.01f, sky, 0.06f); }
            else { p.Soft = 0.07f; p.Arc(0.80f, 1.9f, 2.9f, 0.02f, sky, 0.16f); p.Arc(0.82f, 5.2f, 5.8f, 0.01f, sky, 0.09f); }
            return p;
        }

        // The SpecterDR: a thin cross open in the middle around a lit dot, heavy posts at the sides and below, short lines for drop.
        static void Specter(ScopePicture p, float w)
        {
            foreach (float s in new[] { -1f, 1f }) { p.Line(s * 0.035f, 0f, s * 0.42f, 0f, w, Black); p.Line(s * 0.42f, 0f, s * 1.01f, 0f, 0.011f, Black); }
            p.Line(0f, 0.035f, 0f, 0.20f, w, Black); p.Line(0f, -0.035f, 0f, -0.56f, w, Black); p.Line(0f, -0.56f, 0f, -1.01f, 0.011f, Black);
            for (int i = 0; i < 4; i++) { float half = 0.060f - 0.010f * i, y = -0.11f - 0.10f * i; p.Line(-half, y, half, y, w, Black); }
            p.Glow(0f, 0f, 0.030f, Lit, 0.22f); p.Dot(0f, 0f, 0.0080f, Lit);
        }

        // An arrow pointing up at y.
        static void Arrow(ScopePicture p, float y, float half, float drop, float w, float[] c) { foreach (float s in new[] { -1f, 1f }) p.Line(0f, y, s * half, y - drop, w, c); }

        // The PSO-1: the lit arrow, ten wind marks to each side, three arrows for the longest shots. At the lower left the curve that tells
        // the distance, in true mils: a soldier of 1.7 m fits between it and the line at so many hundred meters (one to six, the real one two to ten).
        // The game's four times shows more than twice the view of the real scope (14 degrees, not 6), which would leave the arrow nine pixels wide;
        // so the aiming marks keep the size they have to the eye in the real one, 2.2 times their mils.
        const float ToTheEye = 2.2f;
        static void Pso(ScopePicture p, float mil, float w, float larger)
        {
            float m = mil * larger;
            foreach (float s in new[] { -1f, 1f })
            {
                p.Line(s * 1.6f * m, 0f, s * 10f * m, 0f, w, Black);
                for (int i = 2; i <= 10; i++) { float h = (i % 5 == 0 ? 1.5f : 0.7f) * m; p.Line(s * i * m, 0f, s * i * m, -h, w, Black); }
                p.Number(10, s * 10f * m, -0.055f, 0.030f, w * 0.9f, Black, 0.9f);
            }
            for (int i = 0; i < 3; i++) Arrow(p, -(4f + 3.2f * i) * m, 0.8f * m, 1.3f * m, w * 1.3f, Black);
            p.Line(0f, -13f * m, 0f, -24f * m, w, Black);
            Arrow(p, 0f, 1.1f * m, 1.8f * m, w * 1.8f, Lit);
            float x0 = -0.60f, step = 0.072f, y0 = -0.46f, x = 0f, y = 0f;
            p.Line(x0 - 0.02f, y0, x0 + 5 * step + 0.02f, y0, w, Black);
            for (int i = 0; i <= 40; i++)
            {
                float d = 1f + i * 0.125f, u = x0 + (d - 1f) * step, v = y0 + Person / d * 10f * mil;      // d: hundreds of meters
                if (i > 0) p.Line(x, y, u, v, w, Black); x = u; y = v;
                if (i % 8 == 0) p.Number((int)d, u, v + 0.036f, 0.030f, w * 0.9f, Black, 0.9f);
            }
        }
        public const float Person = 1.7f;

        // The crossbow's: a lit dot for the distance it is set for, and a line with its number where a broadhead comes down further off. Heavy posts from the rim.
        static void Bow(ScopePicture p, float mil, float w)
        {
            var gun = GunSpec.XBOW; foreach (float s in new[] { -1f, 1f }) { p.Line(s * 0.55f, 0f, s * 1.01f, 0f, 0.010f, Black); p.Line(s * 0.05f, 0f, s * 0.55f, 0f, w, Black); }
            p.Line(0f, 0.55f, 0f, 1.01f, 0.010f, Black); p.Line(0f, 0.05f, 0f, 0.55f, w, Black); p.Line(0f, -0.55f, 0f, -1.01f, 0.010f, Black); p.Line(0f, -0.03f, 0f, -0.55f, w, Black); p.Dot(0f, 0f, Math.Max(0.0065f, w * 2f), Lit);
            for (int i = 0; i < 3; i++) { int far = 50 + 20 * i; float y = -PgoDrop(gun.Shots.Speed, gun.Bow, far) * mil, half = 0.050f - 0.010f * i; p.Line(-half, y, half, y, w * 1.3f, Black); p.Number(far, (i == 1 ? -1f : 1f) * (half + 0.045f), y - 0.013f, 0.030f, w * 0.9f, Black, 0.95f); }
        }

        // The PGO-7 of the RPG: a line for each hundred meters, where the standard rocket comes down at that distance, and marks at the sides to lead
        // a moving vehicle, ten mils each. The curve at the lower left: a tank stands between it and the line at its distance.
        static void Pgo(ScopePicture p, float mil, float w)
        {
            var shots = GunSpec.RPG7.Shots; float zero = GunSpec.RPG7.Rocket.Zero; p.Line(0f, 0.16f, 0f, 0.62f, w, Black);
            for (int i = 2; i <= 5; i++)
            {
                float y = -PgoDrop(shots.Speed, zero, i * 100f) * mil, half = (i == 2 ? 50f : 22f - 4f * i) * mil; bool top = i == 2;
                p.Line(-half, y, half, y, w * (top ? 1.3f : 1f), Black); p.Number(i, half + 0.030f, y - 0.013f, 0.030f, w * 0.9f, Black, 0.9f);
            }
            p.Line(0f, 0f, 0f, -PgoDrop(shots.Speed, zero, 500f) * mil, w, Black); p.Dot(0f, 0f, Math.Max(0.0045f, w * 1.6f), Lit);
            foreach (float s in new[] { -1f, 1f }) for (int i = 1; i <= 5; i++) { float x = s * i * 10f * mil; p.Line(x, 0f, x, (i % 5 == 0 ? 0.045f : 0.025f), w, Black); }
            float x0 = -0.60f, step = 0.058f, y0 = -0.46f, lx = 0f, ly = 0f; p.Line(x0 - 0.02f, y0, x0 + 6 * step + 0.02f, y0, w, Black);
            for (int i = 0; i <= 36; i++)
            {
                float d = 2f + i / 6f, u = x0 + (d - 2f) * step, v = y0 + Tank / d * 10f * mil;      // d: hundreds of meters
                if (i > 0) p.Line(lx, ly, u, v, w, Black); lx = u; ly = v;
                if (i % 12 == 0) p.Number((int)Math.Round(d), u, v + 0.036f, 0.030f, w * 0.9f, Black, 0.9f);
            }
        }
        public const float Tank = 2.7f;
        // How far below the line of sight to hold on, in mils, for a rocket whose sights are set for zero metres.
        public static float PgoDrop(float speed, float zero, float metres) { return (GunRocket.Rise(speed, 9.81f, metres) - GunRocket.Rise(speed, 9.81f, zero)) * 17.4533f; }

        // The 1P78: arrows one below the other, each for a hundred meters more, a lit dot in the top one, and short lines at the sides.
        static void Kashtan(ScopePicture p, float mil, float w)
        {
            float m = mil * ToTheEye;
            p.Dot(0f, 0f, Math.Max(0.0060f, 0.25f * m), Lit); p.Glow(0f, 0f, 0.030f, Lit, 0.20f);
            Arrow(p, 2.2f * m, 3.4f * m, 4.2f * m, w * 1.6f, Black);
            for (int i = 0; i < 3; i++) Arrow(p, -(3.6f + 4.6f * i) * m, (2.5f - 0.4f * i) * m, (2.5f - 0.3f * i) * m, w * 1.3f, Black);
            p.Line(0f, -17f * m, 0f, -1.01f, w, Black); foreach (float s in new[] { -1f, 1f }) { p.Line(s * 8f * m, 0f, s * 20f * m, 0f, w, Black); p.Line(s * 20f * m, 0f, s * 1.01f, 0f, 0.009f, Black); }
        }

        // The machine gun's scope: a lit dot in a broken ring, and a line to lead somebody who runs: a mark every five mils (half a meter at 100 m).
        static void Mgo(ScopePicture p, float mil, float w)
        {
            p.Glow(0f, 0f, 0.030f, Lit, 0.20f); p.Dot(0f, 0f, 0.0075f, Lit);
            foreach (float s in new[] { 0.20f, 1.77f, 3.34f, 4.91f }) p.Arc(0.11f, s, s + 1.17f, 0.0040f, Black);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Line(s * 0.14f, 0f, s * 0.56f, 0f, w, Black); p.Line(s * 0.56f, 0f, s * 1.01f, 0f, 0.010f, Black);
                for (int i = 1; i * 5f * mil < 0.55f; i++) { float x = s * i * 5f * mil, h = i % 2 == 0 ? 0.028f : 0.015f; if (Math.Abs(x) > 0.145f) p.Line(x, -h, x, h, w, Black); }
            }
            p.Line(0f, -0.14f, 0f, -0.60f, w, Black); p.Line(0f, -0.60f, 0f, -1.01f, 0.010f, Black);
            for (int i = 0; i < 4; i++) { float half = 0.062f - 0.010f * i, y = -0.20f - 0.09f * i; p.Line(-half, y, half, y, w, Black); }
        }

        // The AN/PAS-13's little screen: 4 to 3, white is hot. A cross open in the middle with a mark every five or ten mils, and what it is set to.
        // Everything has a dark edge, or it is lost on something warm.
        public const float ThermalWide = 1.10f, ThermalHigh = 0.825f, ThermalCorner = 0.11f;
        static readonly float[] Screen = { 0.93f, 0.94f, 0.95f };
        // More than this many degrees from top to bottom: the wide setting.
        const float ThermalNarrow = 10f;
        static void Thermal(ScopePicture p, float mil, float fov, float soft)
        {
            bool wide = fov > ThermalNarrow; float half = Math.Max(0.0022f, soft * 0.45f), every = wide ? 10f : 5f, gap = 0.045f, x1 = 0.50f, y1 = 0.40f;
            foreach (var edge in new[] { true, false })
            {
                var c = edge ? Black : Screen; float w = edge ? half + 0.0035f : half, a = edge ? 0.5f : 0.95f;
                foreach (float s in new[] { -1f, 1f })
                {
                    p.Line(s * gap, 0f, s * x1, 0f, w, c, a); p.Line(0f, s * gap, 0f, s * y1, w, c, a);
                    for (int i = 1; i * every * mil < x1; i++) { float at = i * every * mil, h = i % 2 == 0 ? 0.030f : 0.016f; if (at < gap + 0.01f) continue; p.Line(s * at, -h, s * at, h, w, c, a); if (at < y1) p.Line(-h, s * at, h, s * at, w, c, a); }
                }
                p.Dot(0f, 0f, edge ? 0.0085f : 0.0050f, c, a);
                p.Word("WHT HOT", -ThermalWide + 0.08f, ThermalHigh - 0.10f, 0.050f, w, c, a); p.Word(wide ? "WFOV" : "NFOV", ThermalWide - 0.08f - ScopePicture.Long("WFOV", 0.050f), ThermalHigh - 0.10f, 0.050f, w, c, a);
            }
        }

        // The ACOG: a red arrow, and shorter lines below it for shots further away.
        static void Chevron(ScopePicture p, float w)
        {
            p.Line(-1.01f, 0f, -0.23f, 0f, w, Black); p.Line(0.23f, 0f, 1.01f, 0f, w, Black); p.Line(0f, -0.2f, 0f, -1.01f, w, Black);
            for (int i = 0; i < 4; i++) { float half = 0.105f - 0.02f * i, y = -0.2f - 0.145f * i; p.Line(-half, y, half, y, w, Black); }
            foreach (float s in new[] { -1f, 1f }) p.Line(0f, -0.004f, s * 0.040f, -0.085f, 0.0065f, Lit);
        }
    }
}
