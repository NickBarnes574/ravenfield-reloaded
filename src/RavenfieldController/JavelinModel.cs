// Our own Javelin (Nick, 1 Jan 2027: "I'm thinking a javelin"; on the pictures of the launcher and its sight: "That's so cool I really
// like it"). Unity-free (tests/JavelinTests.cs): its numbers, how it is held, when it flies over the top, and everything drawn in its
// sight. Javelin.cs puts it into the game, HeatView.cs makes the heat picture, Scopes.cs the view and the zoom.
//   - One unit in the sight = the radius of a round scope's lens, as in ScopeModel.
//   - Green of the sight's own screen, part of the thing and not colors of the interface.
using System;

namespace RavenfieldController
{
    internal enum SightWord { Wide, Narrow, Seek, Day, Missile, Ready, Top, Direct, State, Range }

    // A word in the sight: where, how high, which side of it lies on X (-1 left, 0 middle, 1 right).
    internal struct SightText { public float X, Y, Size; public int Side; public SightText(float x, float y, float size, int side) { X = x; Y = y; Size = size; Side = side; } }

    internal static class JavelinModel
    {
        public const string Name = "JAVELIN";

        // ---- numbers. The game's SCALPEL: 650 damage, 1100 from above, 1 + 2 missiles, 2 s. Its tank has 4000 health, the attack helicopter 2100, the APC 1900, a jeep 1000.
        public const float DamageDirect = 2000f, DamageTop = 4200f;       // one from above ends a tank, straight on it takes two
        public const int Spare = 2;
        public const float Reload = 4f, Raise = 1.4f, Kick = 0.9f, KickRandom = 0.1f, Snap = 0.2f;       // heavy and slow to load; the soft launch hardly kicks
        public const float ReloadAnimation = 2.38f;                       // what is left of the game's animations half a second after the shot: away with it, and the next one up
        public const float LeastTop = 150f;                               // closer than this it can't climb and come down in time, so it goes straight (the real one: 150 m too)
        public const float LaunchTop = 12f, LaunchDirect = 3f;            // degrees up out of the tube

        public static bool GoesOver(bool top, float range) { return top && range >= LeastTop; }

        // ---- the sight's settings, in the order of the D-pad: one below WIDE is DAY
        public const float Day = 3.85f, Wide = 4f, Narrow = 12f;
        public static readonly float[] Zoom = { Day, Wide, Narrow };
        public static bool Heat(float zoomTo) { return zoomTo > (Day + Wide) / 2f; }
        // Which word is lit at the top. tracking: the missile's own eye is on something.
        public static SightWord View(float zoomTo, bool tracking) { return !Heat(zoomTo) ? SightWord.Day : tracking ? SightWord.Seek : zoomTo > 6f ? SightWord.Narrow : SightWord.Wide; }

        // How far from the middle a vehicle may be to be picked up or kept, in degrees: what you point at, not whatever is nearest.
        public static float Cone(float fov, bool has) { return Math.Min(10f, fov * (has ? 0.42f : 0.28f)); }

        // ---- how it is held, metres in the weapon's space: x right, y up, z ahead. Measured on the game's hands and its own two poses of the
        // launcher (docs/weapons/source/clips.py): the game moves its launcher, ours hangs on it with this much between them.
        // Carried it is further out, lower and turned a little, so the sight unit takes a corner and not half the view, and the left hand shows (.472 had it right before the eye).
        public static readonly float[] Low = { 0.2458f, -0.036f, 1.0353f }, LowTurn = { -4f, -14f, -18f }, Eye = { -0.038f, 0.0014f, 0.6433f };      // carried; the eyepiece at the eye
        public static readonly float[] Shoulder = { 0.018f, 0.10f, 0.75f };                                         // on a soldier seen from outside
        public static readonly float[] RightHand = { -0.0888f, -0.2853f, -0.4295f }, LeftHand = { -0.3032f, -0.2853f, -0.4295f }, HandTurn = { 0.7062f, -0.1624f, -0.6882f, -0.0351f };      // on the launcher; the left is the right one in a mirror
        public static float Smooth(float aim) { aim = Math.Max(0f, Math.Min(1f, aim)); return aim * aim * (3f - 2f * aim); }
        public const float ArmPart = 0.95f;                                // the arms bend a little: at most this much of their length. What is missing, the shoulder comes forward, out of sight
        public static float[] Hang(float aim) { aim = Smooth(aim); var v = new float[3]; for (int i = 0; i < 3; i++) v[i] = Low[i] + (Eye[i] - Low[i]) * aim; return v; }

        // ---- heat: what the picture of the world is multiplied with, and how bright warm things are on top of what is left of it
        // Even a parked vehicle is brighter than the brightest sand or white wall by day: this sight is there to find them (.472 had it dark on bright sand).
        public const float World = 0.28f, WorldNight = 1.7f, Sky = 0.35f;
        public const float Body = 0.80f, Engine = 0.50f, Parked = 0.30f, Burning = 0.80f, Shape = 0.55f;
        public static float Warmth(bool empty, bool burning) { return burning ? Burning : empty ? Parked : Engine; }

        // ---- the window
        public const float HalfWide = 1.425f, HalfHigh = 0.81f, Corner = 0.22f;
        static readonly float[] Lit = { 0.59f, 1f, 0.59f }, Dim = { 0.24f, 0.50f, 0.28f }, Dark = { 0.01f, 0.05f, 0.01f };
        public static float[] Edge { get { return Dark; } }
        public static float[] Color(bool lit) { return lit ? Lit : Dim; }

        public static ScopePicture Shadow()
        {
            var p = new ScopePicture(); const float w = HalfWide, h = HalfHigh, r = Corner;
            p.Window(w, h, r, -0.10f, -0.03f, 0f, 0f, 0f, 0.35f); p.Window(w, h, r, -0.03f, 0.015f, 0f, 0f, 0.35f, 1f); p.Window(w, h, r, 0.015f, 9f, 0f, 0f, 1f, 1f);
            return p;
        }
        public static ScopePicture Housing()
        {
            var p = new ScopePicture(); const float w = HalfWide, h = HalfHigh, r = Corner;
            p.Window(w, h, r, 0.10f, 0.118f, 0.022f, 0.055f, 0f, 1f); p.Window(w, h, r, 0.118f, 0.136f, 0.055f, 0.10f, 1f, 1f); p.Window(w, h, r, 0.136f, 0.15f, 0.10f, 0.022f, 1f, 1f); p.Window(w, h, r, 0.15f, 8f, 0.022f, 0.016f, 1f, 1f);
            return p;
        }

        // The cross, open in the middle.
        public static ScopePicture Marks(float soft)
        {
            var p = new ScopePicture { Soft = soft }; float half = Math.Max(0.0022f, soft * 0.45f);
            foreach (var pass in new[] { true, false }) foreach (float s in new[] { -1f, 1f })
            {
                var c = pass ? Dark : Lit; float w = pass ? half + 0.0035f : half, a = pass ? 0.45f : 0.95f;      // a dark edge first, or it is lost on a bright hill by day
                p.Line(s * 0.34f, 0f, s * 0.89f, 0f, w, c, a); p.Line(0f, s * 0.29f, 0f, s * 0.58f, w, c, a);
            }
            return p;
        }

        static readonly SightText[] Words =
        {
            new SightText(-0.459f, 0.69f, 0.085f, 0), new SightText(-0.169f, 0.69f, 0.085f, 0), new SightText(0.155f, 0.69f, 0.085f, 0), new SightText(0.415f, 0.69f, 0.085f, 0),
            new SightText(-1.208f, -0.565f, 0.085f, -1), new SightText(-1.208f, -0.66f, 0.085f, -1), new SightText(1.18f, -0.545f, 0.095f, 1), new SightText(1.18f, -0.665f, 0.095f, 1),
            new SightText(0f, -0.655f, 0.11f, 0), new SightText(0f, -0.752f, 0.078f, 0)
        };
        public static SightText Place(SightWord w) { return Words[(int)w]; }

        public static string State(bool target, bool locked, bool pulled) { return locked ? "LOCKED" : target ? "LOCKING" : pulled ? "NO LOCK" : ""; }
        // range below 0 = nothing came back.
        public static string Distance(float range, bool top, bool target)
        {
            string s = range < 0f ? "--- m" : Math.Round(range).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m";
            return target && top && !GoesOver(top, range) ? s + ", TOO CLOSE FOR TOP" : s;
        }

        // The frame around the way it will fly. wide: how wide that word is drawn.
        public static void Way(ScopePicture p, bool over, float wide)
        {
            var t = Place(over ? SightWord.Top : SightWord.Direct); float x1 = t.X + 0.03f, x0 = t.X - wide - 0.03f, h = 0.053f, w = 0.0028f;
            p.Line(x0, t.Y - h, x1, t.Y - h, w, Lit); p.Line(x0, t.Y + h, x1, t.Y + h, w, Lit); p.Line(x0, t.Y - h, x0, t.Y + h, w, Lit); p.Line(x1, t.Y - h, x1, t.Y + h, w, Lit);
        }

        // Dark behind the words, or they are lost on a bright sky by day. state and range: how wide those two are drawn, 0 = not there.
        public static void Plates(ScopePicture p, float state, float range)
        {
            const float a = 0.72f; p.Line(-0.60f, 0.69f, 0.53f, 0.69f, 0.062f, Dark, a); p.Line(-1.24f, -0.612f, -0.90f, -0.612f, 0.11f, Dark, a); p.Line(0.90f, -0.605f, 1.23f, -0.605f, 0.13f, Dark, a);
            if (state > 0f) p.Line(-state / 2f - 0.03f, Place(SightWord.State).Y, state / 2f + 0.03f, Place(SightWord.State).Y, 0.05f, Dark, a); if (range > 0f) p.Line(-range / 2f - 0.03f, Place(SightWord.Range).Y, range / 2f + 0.03f, Place(SightWord.Range).Y, 0.04f, Dark, a);
        }

        public const float BoxTop = 0.60f, BoxBottom = -0.46f;              // the box stays between the words
        // The lock box around the target (its middle and half sizes as you see them): comes in from outside while it locks, then sits tight.
        public static float[] Around(float x, float y, float hx, float hy, float progress)
        {
            progress = Math.Max(0f, Math.Min(1f, progress)); float ease = (1f - progress) * (1f - progress), more = 1.12f + 0.75f * ease, room = 0.02f + 0.13f * ease;
            hx = Math.Max(0.05f, hx) * more + room; hy = Math.Max(0.04f, hy) * more + room;
            const float mx = HalfWide - 0.05f;      // never out of the window
            float x0 = Math.Max(-mx, x - hx), x1 = Math.Min(mx, x + hx), y0 = Math.Max(BoxBottom, y - hy), y1 = Math.Min(BoxTop, y + hy);
            if (x1 - x0 < 0.1f) { if (x < 0f) x1 = x0 + 0.1f; else x0 = x1 - 0.1f; } if (y1 - y0 < 0.08f) { if (y < 0f) y1 = y0 + 0.08f; else y0 = y1 - 0.08f; }
            return new[] { x0, y0, x1, y1 };
        }
        public static void Box(ScopePicture p, float[] b, bool locked)
        {
            float lx = (b[2] - b[0]) * 0.28f, ly = (b[3] - b[1]) * 0.28f, half = locked ? 0.0065f : 0.0042f;
            foreach (var pass in new[] { true, false }) foreach (int sx in new[] { 0, 1 }) foreach (int sy in new[] { 0, 1 })
            {
                float x = b[sx * 2], y = b[1 + sy * 2], dx = sx == 0 ? lx : -lx, dy = sy == 0 ? ly : -ly, w = pass ? half + 0.004f : half; var c = pass ? Dark : Lit; float a = pass ? 0.45f : 1f;
                p.Line(x - Math.Sign(dx) * w, y, x + dx, y, w, c, a); p.Line(x, y, x, y + dy, w, c, a);
            }
        }
    }
}
