// The sky and light of our own maps at four times of day: colors, sun and moon, and the low-poly clouds and stars.
// Only sums, no Unity: tests/run.sh checks it, and tools/sky_preview draws the map with exactly these numbers.
// Axes are the game's: x east, y up, z north. Looks and reasons: docs/SKY_LOOKS.md.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    public enum Daytime { Morning, Day, Evening, Night }

    public struct Rgb
    {
        public float R, G, B;
        public Rgb(float r, float g, float b) { R = r; G = g; B = b; }
        public static Rgb Hex(int h) { return new Rgb((h >> 16 & 255) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f); }
        public static Rgb operator *(Rgb a, float k) { return new Rgb(a.R * k, a.G * k, a.B * k); }
        public static Rgb operator +(Rgb a, Rgb b) { return new Rgb(a.R + b.R, a.G + b.G, a.B + b.B); }
        public static Rgb Mix(Rgb a, Rgb b, float t) { t = t < 0f ? 0f : t > 1f ? 1f : t; return new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t); }
        public float Bright { get { return 0.2126f * R + 0.7152f * G + 0.0722f * B; } }
    }

    public struct Dir
    {
        public float X, Y, Z;
        public Dir(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Dir operator +(Dir a, Dir b) { return new Dir(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Dir operator -(Dir a, Dir b) { return new Dir(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Dir operator *(Dir a, float k) { return new Dir(a.X * k, a.Y * k, a.Z * k); }
        public float Dot(Dir b) { return X * b.X + Y * b.Y + Z * b.Z; }
        public Dir Cross(Dir b) { return new Dir(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); } }
        public Dir Unit { get { float l = Length; return l < 1e-9f ? new Dir(0f, 1f, 0f) : this * (1f / l); } }
        // Compass degrees (0 north, 90 east) and degrees above the horizon.
        public static Dir Toward(float compass, float above)
        {
            double a = compass * Math.PI / 180.0, h = above * Math.PI / 180.0;
            return new Dir((float)(Math.Sin(a) * Math.Cos(h)), (float)Math.Sin(h), (float)(Math.Cos(a) * Math.Cos(h)));
        }
    }

    public sealed class SkyLook
    {
        public Daytime Time; public string Name;
        public float Compass, Above;                 // where the sun or the moon stands
        public Rgb Light; public float Power, Shadow;     // the one light that throws shadows
        public Rgb Sky, Side, Ground;                // light from everywhere else: from above, the sides, below
        public Rgb HazeToward, HazeAway; public float Haze;     // the far distance, looking to the sun and away from it
        public Rgb Zenith, High; public Rgb Glow; public float GlowWide;
        public Rgb CloudLit, CloudShade, CloudRim; public int Clouds, Streaks; public float Streak;
        public int Stars; public bool Moon;
        public float Reach;                          // metres that shadows should reach at least
        public float Warm, Tint, Saturation, Brightness, Contrast, Bloom, BloomFrom;     // the game's own color grading, in its units
        public Dir To { get { return Dir.Toward(Compass, Above); } }

        public static SkyLook Of(Daytime t)
        {
            switch (t)
            {
                // Low sun in the east, cool long shadows, a little mist.
                case Daytime.Morning: return new SkyLook { Time = t, Name = "Morning", Compass = 112f, Above = 20f,
                    Light = Rgb.Hex(0xFFD09A), Power = 1.5f, Shadow = 0.9f, Sky = Rgb.Hex(0x8399BA), Side = Rgb.Hex(0x606C86), Ground = Rgb.Hex(0x3A3A44),
                    HazeToward = Rgb.Hex(0xFFDDB0), HazeAway = Rgb.Hex(0xB9CEDC), Haze = 0.00092f, Zenith = Rgb.Hex(0x3F78B4), High = Rgb.Hex(0x8DBBD8), Glow = Rgb.Hex(0xFFB868), GlowWide = 0.34f,
                    CloudLit = Rgb.Hex(0xFFEBCF), CloudShade = Rgb.Hex(0x93A3BE), CloudRim = Rgb.Hex(0xFFD9A0), Clouds = 15, Streaks = 9, Streak = 0.5f, Reach = 200f,
                    Warm = 4f, Saturation = 6f, Brightness = -2f, Contrast = 10f, Bloom = 1.1f, BloomFrom = 0.92f };
                // High sun, clear deep blue, white clouds.
                case Daytime.Day: return new SkyLook { Time = t, Name = "Day", Compass = 222f, Above = 48f,
                    Light = Rgb.Hex(0xFFF2D8), Power = 1.1f, Shadow = 0.95f, Sky = Rgb.Hex(0x9DB0C6), Side = Rgb.Hex(0x67727F), Ground = Rgb.Hex(0x35342F),
                    HazeToward = Rgb.Hex(0xC9E2F0), HazeAway = Rgb.Hex(0xB2D5EA), Haze = 0.0007f, Zenith = Rgb.Hex(0x2568B8), High = Rgb.Hex(0x62A3DC), Glow = Rgb.Hex(0xFFF3D6), GlowWide = 0.25f,
                    CloudLit = Rgb.Hex(0xFFFFFF), CloudShade = Rgb.Hex(0x9DB6CF), CloudRim = Rgb.Hex(0xFFFFFF), Clouds = 19, Streaks = 6, Streak = 0.35f, Reach = 120f,
                    Warm = 2f, Saturation = 8f, Brightness = -3f, Contrast = 11f, Bloom = 1f, BloomFrom = 0.95f };
                // Golden hour: the sun just above the western mountains, violet on the other side.
                case Daytime.Evening: return new SkyLook { Time = t, Name = "Evening", Compass = 248f, Above = 16f,
                    Light = Rgb.Hex(0xFFA85E), Power = 1.5f, Shadow = 0.88f, Sky = Rgb.Hex(0x7F80AA), Side = Rgb.Hex(0x655F80), Ground = Rgb.Hex(0x40343C),
                    HazeToward = Rgb.Hex(0xFFB070), HazeAway = Rgb.Hex(0xB79DB6), Haze = 0.00082f, Zenith = Rgb.Hex(0x34508C), High = Rgb.Hex(0x8C86B4), Glow = Rgb.Hex(0xFF8A30), GlowWide = 0.62f,
                    CloudLit = Rgb.Hex(0xFFC18A), CloudShade = Rgb.Hex(0x7A6B92), CloudRim = Rgb.Hex(0xFFD08A), Clouds = 14, Streaks = 16, Streak = 0.75f, Reach = 220f,
                    Warm = 6f, Tint = 2f, Saturation = 8f, Brightness = -2f, Contrast = 11f, Bloom = 1.3f, BloomFrom = 0.9f };
                // Full moon: bright enough to see shapes and shadows, blue, warm only where a lamp burns.
                default: return new SkyLook { Time = Daytime.Night, Name = "Night", Compass = 150f, Above = 36f,
                    Light = Rgb.Hex(0xA9C4FF), Power = 0.58f, Shadow = 0.85f, Sky = Rgb.Hex(0x2E4066), Side = Rgb.Hex(0x22304E), Ground = Rgb.Hex(0x0E1320),
                    HazeToward = Rgb.Hex(0x3A5076), HazeAway = Rgb.Hex(0x24365A), Haze = 0.0007f, Zenith = Rgb.Hex(0x070D20), High = Rgb.Hex(0x14233F), Glow = Rgb.Hex(0x8FB0E8), GlowWide = 0.3f,
                    CloudLit = Rgb.Hex(0x8FA6CC), CloudShade = Rgb.Hex(0x1C2A48), CloudRim = Rgb.Hex(0xC4D6FF), Clouds = 11, Streaks = 7, Streak = 0.35f, Stars = 1500, Moon = true, Reach = 140f,
                    Warm = -6f, Saturation = -6f, Brightness = 0f, Contrast = 8f, Bloom = 1.2f, BloomFrom = 0.8f };
            }
        }

        // ---------- the sky without clouds ----------
        // What the haze far away looks like in this direction; the lowest strip of the sky has the same color, so mountains melt into it.
        public Rgb HazeAt(float x, float z)
        {
            var s = To; float l = (float)Math.Sqrt(x * x + z * z), k = (float)Math.Sqrt(s.X * s.X + s.Z * s.Z); if (l < 1e-5f) return Rgb.Mix(HazeAway, HazeToward, 0.35f);
            float t = 0.5f + 0.5f * (x * s.X + z * s.Z) / (l * k); return Rgb.Mix(HazeAway, HazeToward, t * t * (1.6f - 0.6f * t));
        }
        public Rgb SkyAt(Dir d)
        {
            d = d.Unit; float e = Math.Max(d.Y, 0f); var c = Rgb.Mix(HazeAt(d.X, d.Z), High, 1f - (float)Math.Exp(-e * 5.5f)); c = Rgb.Mix(c, Zenith, Smooth(0.12f, 0.95f, e));
            float a = Math.Max(0f, d.Dot(To)); c = Rgb.Mix(c, Glow, GlowWide * (0.55f * (float)Math.Pow(a, 9) + 0.15f * (float)Math.Pow(a, 40)));
            return c;
        }
        // The direction of a spot on one side of a cube map (+x -x +y -y +z -z, rows from the top), u and v from -1 to 1.
        public static Dir Texel(int face, float u, float v)
        {
            switch (face) { case 0: return new Dir(1f, -v, -u); case 1: return new Dir(-1f, -v, u); case 2: return new Dir(u, 1f, v); case 3: return new Dir(u, -1f, -v); case 4: return new Dir(u, -v, 1f); default: return new Dir(-u, -v, -1f); }
        }
        internal static float Smooth(float a, float b, float x) { x = (x - a) / (b - a); x = x < 0f ? 0f : x > 1f ? 1f : x; return x * x * (3f - 2f * x); }
    }

    // Shapes in the sky: three corners per triangle, a color per corner. Metres, seen from the middle; only the direction matters.
    public sealed class SkyShape
    {
        public readonly List<Dir> At = new List<Dir>(); public readonly List<Rgb> Color = new List<Rgb>(); public readonly List<float> Alpha = new List<float>();
        public void Add(Dir a, Dir b, Dir c, Rgb x, float u = 1f, float v = 1f, float w = 1f) { At.Add(a); At.Add(b); At.Add(c); Color.Add(x); Color.Add(x); Color.Add(x); Alpha.Add(u); Alpha.Add(v); Alpha.Add(w); }
        public int Triangles { get { return At.Count / 3; } }
    }

    public static class SkyShapes
    {
        public const float SunSize = 2f, MoonSize = 2.5f;      // degrees from the middle to the edge; larger than life, like in most games

        // ---------- clouds ----------
        // Heaps of faceted lumps with a flat underside. "turn": degrees they have drifted so far, so their light stays right. Farthest first.
        public static SkyShape Clouds(SkyLook k, int seed, float turn = 0f)
        {
            var all = new List<KeyValuePair<float, SkyShape>>(); var rng = new Random(seed); var sun = k.To; var ball = Ball(); int n = k.Clouds;
            for (int i = 0; i < n; i++)
            {
                bool high = i % 5 == 4;      // most stand over the mountains, a few above you
                float compass = (i + 0.15f + 0.7f * R(rng)) * 360f / n * (high ? 1.7f : 1f) + turn, far = high ? 2200f + 1500f * R(rng) : 4200f + 3600f * R(rng), up = high ? 1500f + 500f * R(rng) : 950f + 650f * R(rng), wide = (high ? 300f : 620f) + (high ? 250f : 800f) * R(rng);
                double a = compass * Math.PI / 180.0; var mid = new Dir((float)Math.Sin(a) * far, up, (float)Math.Cos(a) * far); var side = new Dir((float)Math.Cos(a), 0f, -(float)Math.Sin(a)); var deep = new Dir((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                var o = new SkyShape(); int lumps = 5 + rng.Next(5); float tall = wide * (0.34f + 0.2f * R(rng)), lean = (R(rng) - 0.5f) * 0.7f;
                for (int j = 0; j < lumps; j++)
                {
                    float t = lumps == 1 ? 0f : j / (lumps - 1f) * 2f - 1f, hump = 1f - Math.Abs(t - lean) * 0.75f; if (hump < 0.22f) hump = 0.22f;
                    float r = wide * (0.16f + 0.24f * hump) * (0.8f + 0.4f * R(rng)), x = t * wide * 0.82f + (R(rng) - 0.5f) * wide * 0.12f, z = (R(rng) - 0.5f) * wide * 0.45f, y = r * 0.35f + (hump > 0.6f ? tall * 0.35f * R(rng) : 0f);
                    Lump(o, k, sun, ball, rng.Next(), mid + side * x + deep * z + new Dir(0f, y, 0f), r, Math.Min(r * 0.9f, tall), up, mid.Y + tall * 1.3f, side);
                }
                all.Add(new KeyValuePair<float, SkyShape>(mid.Length, o));
            }
            all.Sort((p, q) => q.Key.CompareTo(p.Key)); var sky = new SkyShape(); 
            float limit = float.MaxValue;      // each cloud is pulled in until it is all in front of the one before; from the middle that looks the same
            foreach (var c in all)
            {
                int first = sky.At.Count; BackToFront(c.Value, sky); float far = 0f, near = float.MaxValue; for (int i = first; i < sky.At.Count; i++) { float l = sky.At[i].Length; far = Math.Max(far, l); near = Math.Min(near, l * 0.98f); }
                float k2 = far < limit ? 1f : limit / far * 0.99f; for (int i = first; i < sky.At.Count; i++) sky.At[i] = sky.At[i] * k2; limit = near * k2;
            }
            return sky;
        }

        // ---------- drawing order ----------
        // The sky is drawn without depth, so what comes later lies on top. Lumps of a cloud run into each other; triangles are cut along
        // each other until there is an order that is right for an eye in the middle. Turning the sky round that eye doesn't change it.
        struct Tri { public Dir A, B, C; public Rgb Color; }
        static void BackToFront(SkyShape from, SkyShape into)
        {
            var l = new List<Tri>(); for (int i = 0; i < from.At.Count; i += 3) l.Add(new Tri { A = from.At[i], B = from.At[i + 1], C = from.At[i + 2], Color = from.Color[i] }); Order(l, into);
        }
        static void Order(List<Tri> l, SkyShape o)
        {
            if (l.Count == 0) return; if (l.Count == 1) { o.Add(l[0].A, l[0].B, l[0].C, l[0].Color); return; }
            int best = 0, least = int.MaxValue;      // the plane that cuts the fewest others, out of a few
            for (int k = 0; k < 9 && k < l.Count; k++)
            {
                int i = (int)((long)k * l.Count / Math.Min(9, l.Count)), cuts = 0, front = 0; Dir n; float d; if (!Plane(l[i], out n, out d)) continue;
                foreach (var t in l) { float a = Side(n, d, t.A), b = Side(n, d, t.B), c = Side(n, d, t.C); bool up = a > 0f || b > 0f || c > 0f, down = a < 0f || b < 0f || c < 0f; if (up && down) cuts++; else if (up) front++; }
                int cost = cuts * 4 + Math.Abs(front * 2 + cuts - l.Count); if (cost < least) { least = cost; best = i; }
            }
            Dir m; float e; if (!Plane(l[best], out m, out e)) { l.RemoveAt(best); Order(l, o); return; }
            List<Tri> plus = new List<Tri>(), minus = new List<Tri>(), on = new List<Tri>();
            for (int i = 0; i < l.Count; i++) if (i == best) on.Add(l[i]); else Cut(l[i], m, e, plus, minus, on);
            bool eyePlus = e < 0f; Order(eyePlus ? minus : plus, o); foreach (var t in on) o.Add(t.A, t.B, t.C, t.Color); Order(eyePlus ? plus : minus, o);
        }
        static bool Plane(Tri t, out Dir n, out float d) { var c = (t.B - t.A).Cross(t.C - t.A); n = c.Unit; d = n.Dot(t.A); return c.Length > 1f; }
        static float Side(Dir n, float d, Dir p) { float s = n.Dot(p) - d; return s > -0.5f && s < 0.5f ? 0f : s; }      // half a metre at a distance of kilometres
        static void Cut(Tri t, Dir n, float d, List<Tri> plus, List<Tri> minus, List<Tri> on)
        {
            float a = Side(n, d, t.A), b = Side(n, d, t.B), c = Side(n, d, t.C); bool up = a > 0f || b > 0f || c > 0f, down = a < 0f || b < 0f || c < 0f;
            if (!up && !down) { on.Add(t); return; } if (!down) { plus.Add(t); return; } if (!up) { minus.Add(t); return; }
            var p = new[] { t.A, t.B, t.C }; var s = new[] { a, b, c }; List<Dir> u = new List<Dir>(), v = new List<Dir>();
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3; if (s[i] >= 0f) u.Add(p[i]); if (s[i] <= 0f) v.Add(p[i]);
                if (s[i] * s[j] < 0f) { var x = p[i] + (p[j] - p[i]) * (s[i] / (s[i] - s[j])); u.Add(x); v.Add(x); }
            }
            for (int i = 2; i < u.Count; i++) plus.Add(new Tri { A = u[0], B = u[i - 1], C = u[i], Color = t.Color });
            for (int i = 2; i < v.Count; i++) minus.Add(new Tri { A = v[0], B = v[i - 1], C = v[i], Color = t.Color });
        }

        static void Lump(SkyShape o, SkyLook k, Dir sun, Dir[] ball, int seed, Dir at, float r, float high, float floor, float top, Dir side)
        {
            var v = new Dir[3];
            for (int f = 0; f < ball.Length; f += 3)
            {
                for (int c = 0; c < 3; c++)
                {
                    var b = ball[f + c]; float s = 0.84f + 0.32f * Hash(seed, b); v[c] = new Dir(at.X + b.X * r * s, at.Y + b.Y * high * s, at.Z + b.Z * r * s);
                    if (v[c].Y < floor) v[c].Y = floor + (v[c].Y - floor) * 0.12f;      // the flat underside
                }
                var m = (v[0] + v[1] + v[2]) * (1f / 3f); var n = (v[1] - v[0]).Cross(v[2] - v[0]).Unit; if (n.Dot(m - at) < 0f) n = n * -1f; var see = m.Unit;
                if (n.Dot(see) > 0.25f) continue;      // the far side is never seen
                o.Add(v[0], v[1], v[2], Lit(k, sun, n, see, (m.Y - floor) / (top - floor)));
            }
        }
        static Rgb Lit(SkyLook k, Dir sun, Dir n, Dir see, float height)
        {
            float light = SkyLook.Smooth(-0.45f, 0.85f, n.Dot(sun)) * 0.8f + 0.2f * SkyLook.Smooth(-0.2f, 1f, height); if (n.Y < -0.3f) light *= 0.45f;
            var c = Rgb.Mix(k.CloudShade, k.CloudLit, light); float near = Math.Max(0f, see.Dot(sun));
            c = Rgb.Mix(c, k.CloudRim, (float)Math.Pow(near, 14) * 0.55f);      // light shines through a cloud in front of the sun
            return Rgb.Mix(c, k.SkyAt(see), 0.16f + 0.75f * (float)Math.Exp(-Math.Max(see.Y, 0f) * 11f));     // haze in front of the far ones
        }

        // Thin streaks high up: soft at the edges, so they stay behind everything else.
        public static SkyShape Streaks(SkyLook k, int seed, float turn = 0f)
        {
            var o = new SkyShape(); var rng = new Random(seed); var sun = k.To;
            for (int i = 0; i < k.Streaks; i++)
            {
                double a = (i + R(rng)) * 2.0 * Math.PI / k.Streaks + turn * Math.PI / 180.0; float far = 4500f + 9000f * R(rng), len = 1400f + 2600f * R(rng), wide = 200f + 420f * R(rng), bend = (R(rng) - 0.5f) * 500f; double w = a + Math.PI / 2.0 + (R(rng) - 0.35f) * 0.5; var along = new Dir((float)Math.Sin(w), 0f, (float)Math.Cos(w)); var across = new Dir(along.Z, 0f, -along.X); var mid = new Dir((float)Math.Sin(a) * far, 3200f + 600f * R(rng), (float)Math.Cos(a) * far);
                const int Cuts = 7; Dir pa = mid, pm = mid, pb = mid; float was = 0f; Rgb cw = k.CloudLit;
                for (int j = 0; j <= Cuts; j++)
                {
                    float t = j / (float)Cuts * 2f - 1f, body = (1f - t * t) * (0.6f + 0.4f * R(rng)); var m = mid + along * (t * len) + across * (t * t * bend); Dir la = m - across * (wide * (0.2f + body)), lb = m + across * (wide * (0.2f + body)); var see = m.Unit;
                    var c = Rgb.Mix(Rgb.Mix(k.CloudShade, k.CloudLit, 0.72f), k.CloudRim, (float)Math.Pow(Math.Max(0f, see.Dot(sun)), 5) * 0.8f); float alpha = k.Streak * body * SkyLook.Smooth(0.05f, 0.3f, see.Y);
                    if (j > 0) { var x = Rgb.Mix(cw, c, 0.5f); o.Add(pa, la, pm, x, 0f, 0f, was); o.Add(la, m, pm, x, 0f, alpha, was); o.Add(pm, m, pb, x, was, alpha, 0f); o.Add(m, lb, pb, x, alpha, 0f, 0f); }
                    pa = la; pm = m; pb = lb; was = alpha; cw = c;
                }
            }
            return o;
        }

        // ---------- sun, moon and stars ----------
        // Cut like the rocks and clouds (Nick, 1 Jan: a smooth round sun and moon looked "from a different game"): a rough ball of few flat
        // faces, and a glow of flat angular pieces that get fainter outwards. Nothing smooth, and no white that burns out.
        public static SkyShape Disc(SkyLook k)
        {
            var o = new SkyShape(); var d = k.To; var right = new Dir(d.Z, 0f, -d.X).Unit; var up = d.Cross(right).Unit; const float Far = 9000f; float q = Far * (float)Math.Tan((k.Moon ? MoonSize : SunSize) * Math.PI / 180.0);
            var rng = new Random(4); const int N = 11, Rings = 3; float[] wide = { 1.02f, 1.75f, 2.7f, 4.1f }, glow = k.Moon ? new[] { 0.16f, 0.07f, 0.025f } : new[] { 0.42f, 0.18f, 0.06f }; var at = new Dir[Rings + 1, N];
            for (int r = 0; r <= Rings; r++) for (int i = 0; i < N; i++)
            {
                double a = (i + r * 0.5 + (R(rng) - 0.5) * 0.35) * 2.0 * Math.PI / N; float w = q * wide[r] * (r == 0 ? 0.85f : 0.9f + 0.2f * R(rng)); at[r, i] = d * (Far + 100f) + right * (w * (float)Math.Cos(a)) + up * (w * (float)Math.Sin(a));
            }
            for (int r = Rings - 1; r >= 0; r--) for (int i = 0; i < N; i++)
            {
                int n = (i + 1) % N; Piece(o, k, at[r, i], at[r, n], at[r + 1, i], glow[r] * (0.8f + 0.4f * R(rng))); Piece(o, k, at[r, n], at[r + 1, n], at[r + 1, i], glow[r] * (0.8f + 0.4f * R(rng)));
            }
            var ball = Ball(); var lamp = new Dir(-0.45f, 0.6f, -0.66f); Rgb light = k.Moon ? Rgb.Hex(0xDCE4F2) : Rgb.Mix(Rgb.Hex(0xFFF3CF), k.Light, 0.2f), dark = k.Moon ? Rgb.Hex(0x8FA3C6) : Rgb.Mix(Rgb.Hex(0xFFD58A), k.Light, 0.55f);
            for (int f = 0; f < ball.Length; f += 3)
            {
                var v = new Dir[3]; for (int c = 0; c < 3; c++) { var b = ball[f + c]; v[c] = b * (0.95f + 0.1f * Hash(21, b)); }
                var m = (v[0] + v[1] + v[2]) * (1f / 3f); var n = (v[1] - v[0]).Cross(v[2] - v[0]).Unit; if (n.Dot(m) < 0f) n = n * -1f; if (n.Z > -0.02f) continue;      // -z looks at us
                float lit = SkyLook.Smooth(-0.1f, 1f, n.Dot(lamp)) * 0.8f + 0.2f * Hash(5, m);
                for (int c = 0; c < 3; c++) v[c] = d * (Far + v[c].Z * q * 0.02f) + right * (v[c].X * q) + up * (v[c].Y * q);
                o.Add(v[0], v[1], v[2], Rgb.Mix(dark, light, k.Moon ? 0.35f + 0.65f * lit : lit));
            }
            if (k.Moon) foreach (var s in Craters)      // angular hollows: dark, with a lighter edge on the side away from the light
                for (int pass = 0; pass < 2; pass++)
                {
                    float size = s[2] * (pass == 0 ? 1f : 0.84f), x = s[0] + (pass == 0 ? 0f : -0.1f * s[2]), y = s[1] + (pass == 0 ? 0f : 0.13f * s[2]), flat = (float)Math.Sqrt(1f - s[0] * s[0] - s[1] * s[1]); var mid = d * (Far - 60f - pass * 20f) + right * (x * q) + up * (y * q); Dir was = mid;
                    for (int i = 0; i <= 6; i++)
                    {
                        double a = s[3] + i * Math.PI / 3.0; float u = (float)Math.Cos(a), v = (float)Math.Sin(a), rim = size * (0.9f + 0.2f * Hash(i % 6, new Dir(s[0], s[1], 0f))), h = (float)Math.Sqrt(s[0] * s[0] + s[1] * s[1]) + 1e-4f, ox = s[0] / h, oy = s[1] / h, pull = (u * ox + v * oy) * (1f - flat);
                        var p = mid + right * ((u - ox * pull) * rim * q) + up * ((v - oy * pull) * rim * q); if (i > 0) o.Add(mid, was, p, pass == 0 ? light * 0.97f : Rgb.Mix(dark, light, 0.12f + 0.16f * Hash(i, mid))); was = p;
                    }
                }
            return o;
        }
        static void Piece(SkyShape o, SkyLook k, Dir a, Dir b, Dir c, float glow) { o.Add(a, b, c, Rgb.Mix(k.SkyAt((a + b + c) * (1f / 3f)), k.Moon ? Rgb.Hex(0x7F9CD0) : k.Glow, glow)); }
        static readonly float[][] Craters = { new[] { -0.3f, 0.28f, 0.27f, 0.2f }, new[] { 0.38f, 0.02f, 0.2f, 0.7f }, new[] { -0.12f, -0.42f, 0.22f, 0.4f }, new[] { 0.22f, 0.56f, 0.13f, 0f }, new[] { -0.62f, -0.16f, 0.12f, 0.9f }, new[] { 0.44f, -0.48f, 0.11f, 0.3f } };      // where, how large, turned

        // Small squares standing on a corner; many faint ones in a band across the sky.
        public static SkyShape Stars(SkyLook k, int seed)
        {
            var o = new SkyShape(); var rng = new Random(seed); var pole = Dir.Toward(310f, 32f); const float Far = 9500f; var moon = k.To;
            for (int i = 0; i < k.Stars; i++)
            {
                double z = 2.0 * rng.NextDouble() - 1.0, a = rng.NextDouble() * 2.0 * Math.PI, s = Math.Sqrt(1.0 - z * z); var d = new Dir((float)(Math.Cos(a) * s), (float)z, (float)(Math.Sin(a) * s)); bool band = i % 5 < 2;
                if (band) d = (d - pole * (d.Dot(pole) * (1f - 0.13f * R(rng)))).Unit;
                if (d.Y < 0.03f) { d.Y = -d.Y; if (d.Y < 0.03f) continue; }
                float m = (float)Math.Pow(rng.NextDouble(), 5), size = Far * (0.0006f + 0.0013f * m) * (band ? 0.8f : 1f), shine = (band ? 0.28f : 0.4f) + 0.9f * m; shine *= SkyLook.Smooth(0.03f, 0.25f, d.Y) * (1f - 0.9f * SkyLook.Smooth(0.9f, 0.995f, d.Dot(moon)));
                float hue = R(rng); var c = hue < 0.2f ? Rgb.Hex(0xFFD9B0) : hue > 0.7f ? Rgb.Hex(0xB8CCFF) : Rgb.Hex(0xF2F5FF); c = Rgb.Mix(k.SkyAt(d), c, shine); if (m > 0.75f) c = c * 1.25f;
                var right = new Dir(d.Z, 0f, -d.X).Unit; var up = d.Cross(right).Unit; var mid = d * Far; o.Add(mid + up * size, mid + right * size, mid - up * size, c); o.Add(mid + up * size, mid - up * size, mid - right * size, c);
            }
            return o;
        }

        // ---------- helpers ----------
        static float R(Random r) { return (float)r.NextDouble(); }
        static float Hash(int seed, Dir p)      // the same corner always gets the same number, so lumps stay closed
        {
            unchecked { uint h = (uint)seed * 2654435761u; h = (h ^ (uint)(int)Math.Round(p.X * 977f)) * 16777619u; h = (h ^ (uint)(int)Math.Round(p.Y * 977f)) * 16777619u; h = (h ^ (uint)(int)Math.Round(p.Z * 977f)) * 16777619u; h ^= h >> 13; h *= 1540483477u; h ^= h >> 15; return (h & 0xFFFFFF) / 16777215f; }
        }
        static Dir[] Split(Dir[] t)
        {
            var o = new List<Dir>();
            for (int i = 0; i < t.Length; i += 3) { Dir a = t[i], b = t[i + 1], c = t[i + 2], x = (a + b).Unit, y = (b + c).Unit, z = (c + a).Unit; o.AddRange(new[] { a, x, z, x, b, y, z, y, c, x, y, z }); }
            return o.ToArray();
        }
        static Dir[] Ball()      // a ball of 80 triangles
        {
            float g = 1.618034f; var p = new[] { new Dir(-1, g, 0), new Dir(1, g, 0), new Dir(-1, -g, 0), new Dir(1, -g, 0), new Dir(0, -1, g), new Dir(0, 1, g), new Dir(0, -1, -g), new Dir(0, 1, -g), new Dir(g, 0, -1), new Dir(g, 0, 1), new Dir(-g, 0, -1), new Dir(-g, 0, 1) };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var t = new Dir[f.Length]; for (int i = 0; i < f.Length; i++) t[i] = p[f[i]].Unit; return Split(t);
        }
    }
}
