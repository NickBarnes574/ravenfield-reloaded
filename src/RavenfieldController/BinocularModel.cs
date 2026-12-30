// Our own binoculars (Nick, 30 Dec 2026: "create our own good looking binoculars that match the reloaded style instead of relying
// on the vanilla squad leader kit"). Unity-free (tests/BinocularTests.cs): the marks in the glass, the range display, and where the
// binoculars are held. Binoculars.cs puts it into the game; Scopes.cs draws the view and turns the zoom.
using System;

namespace RavenfieldController
{
    // Before the eye: metres to the right, up and forward, degrees nose down, turned and tilted (Unity's order).
    internal struct HoldPose
    {
        public float X, Y, Z, Down, Turn, Tilt;
        public HoldPose(float x, float y, float z, float down, float turn, float tilt) { X = x; Y = y; Z = z; Down = down; Turn = turn; Tilt = tilt; }
        public static HoldPose Between(HoldPose a, HoldPose b, float t)
        {
            Func<float, float, float> l = (p, q) => p + (q - p) * t;
            return new HoldPose(l(a.X, b.X), l(a.Y, b.Y), l(a.Z, b.Z), l(a.Down, b.Down), l(a.Turn, b.Turn), l(a.Tilt, b.Tilt));
        }
    }

    internal static class BinocularModel
    {
        public static readonly float[] Zoom = { 4f, 6f, 8f, 12f };     // our choice: wider than every long range scope, still enough to tag at 800 m
        public const float Apart = 0.6f;                               // the two circles, from the middle, in lens radii
        public const float Farthest = 4000f;                           // the rangefinder gives up
        public const float Before = 0.07f, Above = 0.03f;              // from the middle between a soldier's wrists to what they hold, metres
        public const float Every = 0.12f;                              // seconds between two readings

        static readonly HoldPose Away = new HoldPose(0.06f, -0.46f, 0.20f, 42f, -12f, 14f), Chest = new HoldPose(0.015f, -0.118f, 0.305f, -27f, -5f, 4f),
            Running = new HoldPose(0.05f, -0.175f, 0.29f, -10f, -14f, 9f), Eyes = new HoldPose(0f, -0.012f, 0.150f, 0f, 0f, 0f);

        static float Smooth(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }
        // out = taken out (0 to 1), aim = on the way to the eyes, run = sprinting.
        public static HoldPose Hold(float taken, float aim, float run)
        {
            var low = HoldPose.Between(Chest, Running, Smooth(run) * (1f - Smooth(aim)));
            return HoldPose.Between(Away, HoldPose.Between(low, Eyes, Smooth(aim)), Smooth(taken));
        }

        static readonly float[] Black = { 0.012f, 0.012f, 0.014f }, Lit = { 1f, 0.56f, 0.14f }, Pale = { 0.86f, 0.88f, 0.84f };       // etched lines; the amber display of the rangefinder. Part of the thing, not interface colors

        // The glass: a mil scale to both sides and down, and the four corners of the rangefinder's box in the middle.
        public static ScopePicture Marks(float fov, float soft)
        {
            var p = new ScopePicture { Soft = soft }; float m = ScopeModel.Mil(fov), w = Math.Max(0.0016f, soft * 0.35f);
            const float gap = 0.085f, side = 0.72f, low = 0.36f, box = 0.055f, corner = 0.020f;
            const float glow = 0.0032f, faint = 0.45f;                    // a faint pale edge, so the black lines can be read before dark things
            foreach (float s in new[] { -1f, 1f })
            {
                p.Line(s * gap, 0f, s * side, 0f, w + glow, Pale, faint); p.Line(s * gap, 0f, s * side, 0f, w, Black);
                foreach (float u in new[] { -1f, 1f }) { p.Line(s * box, u * box, s * (box - corner), u * box, 0.0030f, Lit); p.Line(s * box, u * box, s * box, u * (box - corner), 0.0030f, Lit); }
            }
            p.Line(0f, -gap, 0f, -low, w + glow, Pale, faint); p.Line(0f, -gap, 0f, -low, w, Black); p.Dot(0f, 0f, 0.0045f, Lit);
            float fine = ScopeModel.Every(m, 0.03f), far = ScopeModel.Every(m, 0.13f);
            for (int i = 1; i * fine * m < side; i++)
            {
                float mils = i * fine, at = mils * m; if (at <= gap) continue;
                bool big = Math.Abs(mils / far - (float)Math.Round(mils / far)) < 0.01f; float h = big ? 0.024f : 0.011f;
                foreach (float s in new[] { -1f, 1f }) { p.Line(s * at, 0f, s * at, h, w, Black); if (big && mils >= 1f) p.Number((int)Math.Round(mils), s * at, 0.050f, 0.028f, w * 0.9f + glow, Pale, faint); if (big && mils >= 1f) p.Number((int)Math.Round(mils), s * at, 0.050f, 0.028f, w * 0.9f, Black, 0.85f); }
                if (at < low) p.Line(-h, -at, h, -at, w, Black);
            }
            return p;
        }

        // The display under the middle: how far it is, and the zoom beside it. range below 0 = nothing came back.
        public static ScopePicture Display(float range, float zoom, float soft)
        {
            var p = new ScopePicture { Soft = soft };
            const float y = -0.50f; Distance(p, range, y); Times(p, zoom, 0.52f, y);
            return p;
        }

        // A dark edge first, so the amber can be read before snow and sky.
        static void Twice(Action<float, float[], float> draw, float half) { draw(half + 0.0065f, Black, 0.5f); draw(half, Lit, 1f); }

        static void Distance(ScopePicture p, float range, float y)
        {
            Twice((half, c, a) =>
            {
                if (range < 0f) { for (int i = 0; i < 4; i++) p.Line(-0.105f + i * 0.0585f, y, -0.076f + i * 0.0585f, y, half, c, a); }
                else p.Number((int)Math.Round(Math.Min(9999f, range)), 0f, y, 0.078f, half, c, a);
                int d = range < 0f ? 4 : ((int)Math.Round(Math.Min(9999f, range))).ToString().Length; float x = (d - 1) * 0.02925f + 0.052f, b = y - 0.039f, t = b + 0.034f;                       // a small m
                p.Line(x, b, x, t, half * 0.8f, c, a); p.Line(x, t, x + 0.046f, t, half * 0.8f, c, a); p.Line(x + 0.023f, b, x + 0.023f, t, half * 0.8f, c, a); p.Line(x + 0.046f, b, x + 0.046f, t, half * 0.8f, c, a);
            }, 0.0052f);
        }

        static void Times(ScopePicture p, float zoom, float x, float y)
        {
            int n = (int)Math.Round(zoom); float right = x + (n > 9 ? 0.052f : 0.034f);
            Twice((half, c, a) => { p.Number(n, x, y, 0.052f, half, c, a); p.Line(right, y - 0.026f, right + 0.026f, y, half * 0.8f, c, a); p.Line(right, y, right + 0.026f, y - 0.026f, half * 0.8f, c, a); }, 0.0038f);
        }
    }
}
