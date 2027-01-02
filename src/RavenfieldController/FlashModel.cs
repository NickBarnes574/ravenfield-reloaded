// Our own M84 stun grenade (weapon list of 2 Jan 2027). Unity-free (tests/FlashTests.cs): how much of the flash and the bang reaches somebody, how long
// he is blind and deaf, and what you see and hear of it. Flashbang.cs puts it into the game. All numbers are our choices.
using System;

namespace RavenfieldController
{
    internal static class FlashModel
    {
        public const string Name = "M84", OwnPrefab = GunSpec.OwnPrefab + Name, Carrier = "Smoke Grenade";      // a place of its own in the lists (OwnPlaces.cs), in the hands of the game's smoke grenade
        public const int Rounds = 1, Spare = 2;
        public const float Fuse = 2f;                 // seconds; the real one 1 to 2.3 (Wikipedia, "M84 stun grenade")
        public const float Lies = 20f;                // the empty steel body stays this long

        // ---------------------------------------------------------------- what reaches him, 0 to 1
        // The real one is made for 1.5 m around it. In a room here it has to do its job from the door: full to Near, nothing from Far on.
        public const float Near = 5f, Far = 18f, RoomFar = 24f, LoudNear = 4f, LoudFar = 14f, Reach = RoomFar;
        static float Falls(float d, float near, float far) { return d <= near ? 1f : d >= far ? 0f : (far - d) / (far - near); }
        // facing: 1 = looks straight at it, -1 = has his back to it. Walls throw the light back, so a turned back helps less in a room. clear: nothing between it and his eyes.
        public static float Light(float d, float facing, bool clear, bool room)
        {
            if (!clear) return 0f;
            float back = room ? 0.5f : 0.2f, turn = Math.Max(0f, Math.Min(1f, (facing + 0.3f) / 0.8f));
            return Falls(d, Near, room ? RoomFar : Far) * (back + (1f - back) * turn);
        }
        public static float Bang(float d, bool clear, bool room) { return Falls(d, LoudNear, room ? LoudFar * 1.3f : LoudFar) * (clear ? 1f : 0.35f); }

        // ---------------------------------------------------------------- soldiers
        public const float Least = 0.12f;             // less than this of either does nothing
        public const float BlindMost = 6f, DeafMost = 3.5f, Warned = 0.5f, Slow = 0.3f;
        // Seconds in which he sees nobody, doesn't shoot and only stumbles. friend: your side hears the warning, shuts the eyes and is over it in half the time.
        public static float Dazed(float light, float bang, bool friend)
        {
            float t = Math.Max(light < Least ? 0f : 1f + (BlindMost - 1f) * light, bang < Least ? 0f : DeafMost * bang); return friend ? t * Warned : t;
        }

        // ---------------------------------------------------------------- you
        public const float WhiteHold = 1.1f, WhiteFade = 3.2f, RingMost = 6f;
        // How white the picture is, 0 to 1, this long after a flash of that strength.
        public static float White(float light, float since)
        {
            if (light < Least || since < 0f) return 0f;
            float hold = WhiteHold * light, x = (since - hold) / (WhiteFade * light); if (x >= 1f) return 0f;
            float top = Math.Min(1f, 0.35f + light); return x <= 0f ? top : top * (1f - x) * (1f - x);
        }
        public static float WhiteLasts(float light) { return light < Least ? 0f : (WhiteHold + WhiteFade) * light; }
        // How deaf you are: the world is muffled and your ears ring.
        public static float Deaf(float bang, float since) { float x = since / (RingMost * Math.Max(0.01f, bang)); return bang < Least || since < 0f || x >= 1f ? 0f : bang * (1f - x * x); }
        public const float Open = 22000f, Shut = 450f;
        public static float Cutoff(float deaf) { return (float)(Open * Math.Pow(Shut / Open, Math.Min(1f, Math.Max(0f, deaf) * 1.3f))); }      // Hz that still get through

        // The ringing, made here (no recording): two close high tones that beat against each other. Whole waves in one second, so it can go round without a click.
        public const int Rate = 44100;
        public static float[] Ring()
        {
            var s = new float[Rate]; for (int i = 0; i < Rate; i++) { double t = 2 * Math.PI * i / Rate; s[i] = (float)(0.5 * Math.Sin(3800 * t) + 0.3 * Math.Sin(3803 * t) + 0.1 * Math.Sin(5600 * t)); } return s;
        }
    }
}
