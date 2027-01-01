// Our own C4 charge and Claymore mine (weapon list of 1 Jan 2027). Unity-free (tests/GadgetTests.cs): what each one does, where a mine can stand,
// what sets it off, and how the models lie on the game's pieces. Gadgets.cs puts them into the game.
using System;

namespace RavenfieldController
{
    internal enum GadgetKind { C4, Claymore }

    internal static class GadgetModel
    {
        public const string C4 = "C4", Claymore = "Claymore", OwnPrefab = GunSpec.OwnPrefab + Claymore;      // the mine has a place of its own in the lists (OwnPlaces.cs)
        public static string Name(GadgetKind k) { return k == GadgetKind.C4 ? C4 : Claymore; }

        // C4 keeps the game's numbers: they already fit its job (a tank, a jammer, a radar). For the lists: 1 in the hand and 3 more.
        public const float C4Damage = 1200f; public const int C4Spare = 3;
        public const int Rounds = 1, Spare = 2;      // the mine
        public const int Most = 8;                   // of each lying around; one more takes the oldest away

        // ---------------------------------------------------------------- the mine's blast
        // The real one: a fan of 60 degrees, best at 50 m, danger behind it to 16 m. Maps here are smaller, and nobody gets to lie down 16 m behind it.
        public const float Damage = 200f, Kill = 16f, End = 32f, Half = 30f, Fade = 8f;      // in front: deadly to Kill, over at End; degrees to each side, then it thins out
        public const float BackKill = 2.5f, BackEnd = 6f;                                       // the blast itself, all around
        public const float Push = 150f, PushEnd = 8f, Soft = 250f;                              // Soft: against a car without armor, close by
        public const float Friends = 0.2f;                                                      // soldiers of your side, as the game does it for its own soldiers' blasts. Not you
        static float Falls(float d, float kill, float end) { float share = GrenadeSpec.Soldier / Damage; return d < 0f || d >= end ? 0f : d < kill ? 1f + (share - 1f) * d / kill : share * (end - d) / (end - kill); }
        public static float Around(float d) { return Damage * Falls(Math.Max(0f, d), BackKill, BackEnd); }
        // d: metres, angle: degrees off its front seen from above, up: metres above it
        public static float Share(float d, float angle, float up)
        {
            angle = Math.Abs(angle); if (d <= 0f || angle >= Half + Fade || Math.Abs(up) > 2f + 0.15f * d) return 0f;
            return Falls(d, Kill, End) * (angle <= Half ? 1f : (Half + Fade - angle) / Fade);
        }
        // Why the fan spares somebody, for the log; null = it hits.
        public static string Spared(float d, float angle, float up) { return Share(d, angle, up) > 0f ? null : d <= 0f || d >= End ? "too far" : Math.Abs(angle) >= Half + Fade ? "beside the fan" : "too high or too low"; }
        public static float Ahead(float d, float angle, float up) { return Damage * Share(d, angle, up); }

        // ---------------------------------------------------------------- what sets it off: you, or an enemy on foot who walks in front of it
        public const float TripTo = 7f, TripHalf = 25f, TripUp = 1.5f, Arms = 3f;
        public static string Ignored(float d, float angle, float up) { return d > TripTo ? "too far" : Math.Abs(angle) > TripHalf ? "beside it" : Math.Abs(up) > TripUp ? "too high or too low" : null; }
        public static bool Trips(float age, float d, float angle, float up) { return age >= Arms && d <= TripTo && Math.Abs(angle) <= TripHalf && Math.Abs(up) <= TripUp; }

        // ---------------------------------------------------------------- where it stands
        public static readonly float[] Reach = { 1.1f, 0.8f, 0.5f };      // metres in front of your feet, the first that works
        public const float Steepest = 0.7f, Above = 1.2f, Below = 1f, Stands = 0.105f;     // the ground's normal; how far up and down it looks from your feet; the mine's middle over the ground
        public static bool Holds(bool ground, float normalUp, bool water, bool wall) { return ground && !water && !wall && normalUp >= Steepest; }
        public static string NoStand(bool ground, float normalUp, bool water, bool wall) { return Holds(ground, normalUp, water, wall) ? null : !ground ? "no ground" : water ? "water" : wall ? "something in between" : "too steep"; }
        public const string NoRoom = "No flat ground here";

        // ---------------------------------------------------------------- how the models lie on the game's pieces (docs/weapons/source/fpgad.py). { turn of x, y, z (each 1 or -1), moved by }
        // In the hand its pack stands on its head with the front to you. C4: the receiver to you. The mine: its back to you, the way you put it down.
        public static float[] InHand(GadgetKind k) { return k == GadgetKind.C4 ? new[] { -1f, -1f, 1f, -0.013f, 0f, 0f } : new[] { 1f, -1f, -1f, 0.012f, -0.018f, 0f }; }
        // Out there. C4 sticks with its +z to the wall, webbing flush; the mine looks along +z.
        public static float[] Placed(GadgetKind k) { return k == GadgetKind.C4 ? new[] { -1f, 1f, -1f, 0f, 0f, -0.0152f } : new[] { 1f, 1f, 1f, 0f, 0f, 0f }; }

        public static bool Lit(float time) { return time % 1.2f < 0.12f; }      // the receiver's lamp
    }
}
