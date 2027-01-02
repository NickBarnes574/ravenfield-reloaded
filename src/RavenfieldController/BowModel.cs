// The crossbow (GunSpec.XBOW): how it is cocked and loaded, its strings and limbs, its two sounds, and what becomes of a bolt. Pure and tested (tests/BowTests.cs);
// the picture of it is GunKit.Bow, the bolts are Bolts.cs. Made with docs/weapons/source/xbow.py and bowload.py, which draw it: the same numbers, change both.
using System;

namespace RavenfieldController
{
    // Gun space, metres: the bolt lies on y = 0, z = 0 as on the M4.
    internal static class BowModel
    {
        public const float Flex = 15f, PivotX = 0.052f, PivotZ = 0.292f, AxleX = 0.196f, AxleZ = 0.184f;      // a limb's root, its axle when it is at rest, and how far it bends, degrees
        public const float Cocked = -0.072f, AtRest = 0.168f;                      // the string's middle
        public const float Snap = 0.014f, Hum = 0.45f;                             // seconds: until the string is home after a shot, and how long it trembles

        // Where a string or a cable runs from and to. side: -1 left, 1 right; bent: 0 to 1; middle: the string's.
        public static void String(int side, float bent, float middle, bool cable, out V3 from, out V3 to)
        {
            double a = Flex * bent * Math.PI / 180.0; float dx = AxleX - PivotX, dz = AxleZ - PivotZ;
            float x = side * (PivotX + (float)(dx * Math.Cos(a) + dz * Math.Sin(a))), z = PivotZ + (float)(-dx * Math.Sin(a) + dz * Math.Cos(a));
            if (cable) { from = new V3(x - side * 0.018f, -0.0085f, z - 0.010f); to = new V3(side * 0.020f, -0.0085f, z + 0.004f); }
            else { from = new V3(x - side * 0.002f, 0f, z - 0.031f); to = new V3(side * 0.0036f, 0f, middle); }
        }
        // After a shot: how far the limbs still are bent, and where the string's middle is.
        public static void Shot(float since, out float bent, out float middle)
        {
            float k = Math.Max(0f, Math.Min(1f, since / Snap)); bent = 1f - k * k; middle = Cocked + (AtRest - Cocked) * k * k;
            if (since > Snap && since < Hum) middle += 0.012f * (float)(Math.Exp(-(since - Snap) * 14.0) * Math.Sin((since - Snap) * 2.0 * Math.PI * 24.0));
        }

        // Spare bolts seen in the quiver.
        public const int Quiver = 3;

        // ---- a bolt that has hit something
        public enum End { Stays, InBody, Breaks }
        public const float InWall = 0.05f, InMan = 0.15f, Near = 1.7f; public const int Most = 40;      // how deep it goes, from how near you take it back, metres; how many lie around at most
        public static End Ends(bool body, bool vehicle) { return body ? End.InBody : vehicle ? End.Breaks : End.Stays; }
        public static bool TakesBack(float metres, bool dead, bool seated, int spare, int most) { return !dead && !seated && metres <= Near && spare < most; }
        // A bolt that flies past: how near a soldier it has to come before he notices. Bullets: 5 m, the game's own.
        public const float Whisper = 1.2f;
        public static bool Notices(float aside) { return aside <= Whisper; }

        // ---- the sounds, computed here as the menu's are (UiSoundModel): no recording, no license
        public const int Rate = 22050;
        static float[] Empty(float seconds) { return new float[(int)(seconds * Rate)]; }
        // A knock: a tone that falls a little and a breath of noise.
        static void Knock(float[] d, Random dice, float at, float hz, float tone, float noise, float decay)
        {
            float low = 0f; for (int i = Math.Max(0, (int)(at * Rate)); i < d.Length; i++)
            {
                float t = i / (float)Rate - at; if (t > decay * 7f) break; float env = Math.Min(1f, t / 0.0008f) * (float)Math.Exp(-t / decay); low += (((float)dice.NextDouble() * 2f - 1f) - low) * 0.45f;
                d[i] += env * (tone * (float)Math.Sin(2.0 * Math.PI * hz * t * (1.0 - 1.2 * Math.Min(0.12, t))) + noise * low);
            }
        }
        static float[] Done(float[] d) { int n = Rate / 100; for (int i = 0; i < n; i++) d[d.Length - 1 - i] *= i / (float)n; for (int i = 0; i < d.Length; i++) d[i] = Math.Max(-1f, Math.Min(1f, d[i])); return d; }
        // The shot: the limbs' thump, the string's short hum, the rail.
        public static float[] Twang() { var d = Empty(0.45f); var r = new Random(7); Knock(d, r, 0f, 118f, 0.55f, 0.55f, 0.030f); Knock(d, r, 0.004f, 340f, 0.22f, 0.12f, 0.018f); Knock(d, r, 0.012f, 196f, 0.14f, 0f, 0.060f); return Done(d); }
        // Cocking and loading, to go with BowLoad: the slide runs forward, clicks back tooth by tooth, the lock catches, the bolt clicks in.
        public static float[] Cocking()
        {
            var d = Empty(BowLoad.Seconds); var r = new Random(11); Knock(d, r, 0.36f, 900f, 0.10f, 0.20f, 0.010f);
            for (float t = 0.44f; t < 0.68f; t += 0.03f) Knock(d, r, t, 1500f, 0.02f, 0.10f, 0.012f);
            for (int i = 0; i < 9; i++) Knock(d, r, 0.86f + i * 0.042f, 1900f + 60f * i, 0.10f, 0.16f, 0.006f);
            Knock(d, r, 1.245f, 520f, 0.34f, 0.40f, 0.016f); Knock(d, r, 2.20f, 700f, 0.06f, 0.12f, 0.010f); Knock(d, r, 2.50f, 1250f, 0.16f, 0.22f, 0.010f); return Done(d);
        }
    }

    // The reload: the gun comes up and leans to the left, the right hand pushes the slide forward to the string and draws both back until the lock catches; then the left hand
    // lets go of the forend, brings a bolt, lays it on the rail and pushes it back under the spring. Seconds of Seconds; metres on the gun unless it says otherwise.
    internal static class BowLoad
    {
        public const float Seconds = 3.2f;
        public static readonly V3 Lift = new V3(-0.055f, -0.015f, 0.045f), Pivot = new V3(0.085f, -0.073f, 0f);      // as you see it: right, up, ahead; the point it turns around
        public const float Lean = 22f, Nose = 21f;                                 // degrees to the left, and up
        const float back = -0.078f, front = 0.162f, hook = 0.006f;                 // the slide's knob, drawn back and ahead; the string lies this far before it
        public static readonly V3 Knob = new V3(0.043f, -0.015f, 0f), InRight = new V3(-0.022f, 0.046f, 0.070f), RightOut = new V3(0.016f, 0.004f, 0f), RightShoulder = new V3(0.05f, -0.05f, -0.05f);      // InRight: from the hand's bone to the knob in it
        public static readonly V3 From = new V3(-0.170f, -0.330f, -0.150f);        // where the bolt comes from
        public static readonly V3 InLeft = new V3(-0.034f, -0.022f, 0.163f), LeftOut = new V3(-0.045f, -0.010f, 0f), LeftShoulder = new V3(-0.10f, -0.12f, -0.05f); public const float LeftTurn = -60f;      // InLeft: the hand's bone from the bolt's nock; LeftTurn: around the bolt, degrees
        static float S(float x, float a, float b) { float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a))); return t * t * (3f - 2f * t); }

        public static float Up(float t) { return S(t, 0f, 0.35f) * (1f - S(t, 2.85f, Seconds)); }
        public static float Slide(float t) { return back + (front - back) * (S(t, 0.38f, 0.70f) - S(t, 0.80f, 1.25f)); }
        public static float Drawn(float t) { return Slide(t) - back; }             // from where it lies: what its piece moves by
        public static float String(float t) { return t < 0.80f ? BowModel.AtRest : t < 1.25f ? Math.Min(BowModel.AtRest, Slide(t) + hook) : BowModel.Cocked; }
        public static float Bent(float t) { return S(t, 0.80f, 1.25f); }
        public static float Right(float t) { return S(t, 0.05f, 0.36f) - S(t, 1.28f, 1.55f); }
        public static float Left(float t) { return S(t, 1.42f, 1.72f) - S(t, 2.52f, 2.85f); }
        public static bool Seen(float t) { return t >= 1.72f; }
        public static bool Ready(float t) { return t >= 2.50f; }                   // cocked, and the bolt home
        // The bolt from its place on the rail.
        public static V3 Bolt(float t) { float k = 1f - S(t, 1.72f, 2.18f); return new V3(From.X * k, From.Y * k + 0.014f * (1f - S(t, 2.14f, 2.26f)), From.Z * k + 0.130f * (1f - S(t, 2.24f, 2.50f))); }
    }
}
