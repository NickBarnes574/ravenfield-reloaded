// The grappling hook's rope (2 Jan 2027). Unity-free (tests/RopeTests.cs): how long, where a hook may hold, how fast somebody climbs and who waits. Rope.cs puts it into the game.
using System;

namespace RavenfieldController
{
    internal static class RopeModel
    {
        public const string File = "hook", Name = "Grappling hook", OwnPrefab = GunSpec.OwnPrefab + Name, Carrier = "Smoke Grenade";      // a place of its own in the lists (OwnPlaces.cs), in the hands of the game's smoke grenade
        public const int Rounds = 1, Spare = 1;                          // two hooks
        public const int Most = 6;                                       // ropes hanging at once; the oldest free one goes

        // ---------------------------------------------------------------- where it holds
        public const float Length = 25f, Lowest = 2.5f, Throw = 32f;     // metres of rope; lower than that you climb by yourself; how far the eye looks for an edge
        public const float Steepest = 0.7f;                              // the ground's normal at the foot and on top: you have to be able to stand there
        public const float Off = 0.42f;                                  // the climber hangs this far off the wall
        public const float Step = 1f;                                    // from the rope to where you stand, at the foot and on top
        public const float Thick = 1.2f;                                 // a wall thinner than this is climbed over: down the other side on the same rope
        public const float Drop = 1.2f;                                  // a rise this sudden counts as an edge
        public const float MeshNear = 2.5f;                              // soldiers find the rope only if their paths come this close to both ends
        public const string TooHigh = "Too high for the rope", TooLow = "Low enough to climb without it", NoEdge = "No edge here", NoRoom = "No room to stand on top", NoFoot = "No way to the rope from below", Blocked = "Something is in the way";
        // null = it holds
        public static string Not(bool edge, float high, float rope, bool room, bool foot, bool clear)
        {
            return !edge ? NoEdge : !foot ? NoFoot : rope > Length ? TooHigh : high < Lowest ? TooLow : !clear ? Blocked : !room ? NoRoom : null;
        }

        // ---------------------------------------------------------------- climbing. The game moves everybody at 3 m/s times what this gives back
        public const float Game = 3f, Up = 1.7f, Down = 2.6f;
        public static float Input(float stick) { stick = Math.Max(-1f, Math.Min(1f, stick)); return stick * (stick > 0f ? Up : Down) / Game; }
        public static float Seconds(float high, bool up) { return high / (up ? Up : Down); }

        // One after another: a soldier waits while somebody is this close in front of him. The one further along goes first, at the same height the one with the lower number.
        public const float Gap = 2.3f;
        public static bool Waits(float mine, int me, float other, int him, bool up)
        {
            float ahead = up ? other - mine : mine - other; return ahead < Gap && (ahead > 0.01f || Math.Abs(ahead) <= 0.01f && him < me);
        }

        // You step off by yourself when you push on at either end.
        public static bool StepsOff(float height, float length, float stick, float since) { return since > 0.4f && (stick > 0.1f && height >= length - 0.05f || stick < -0.1f && height <= 0.05f); }

        // ---------------------------------------------------------------- the throw
        // Seconds in the air, and how high above the straight line it flies at part t (0 to 1) of the way.
        public static float Flight(float far) { return Math.Max(0.5f, Math.Min(1.5f, far / 17f)); }
        public static float Arc(float far, float t) { return 4f * t * (1f - t) * Math.Max(1f, far * 0.14f); }

        // Steel on stone, made here: a few high tones that die away quickly, twice, the second time softer.
        public const int Rate = 22050;
        public static float[] Clank()
        {
            var d = new float[Rate / 2]; float[] tone = { 1130f, 1870f, 2710f, 3920f, 5230f }, loud = { 0.5f, 0.35f, 0.3f, 0.18f, 0.12f }; uint seed = 7;
            for (int hit = 0; hit < 2; hit++)
                for (int i = (int)(hit * 0.11f * Rate); i < d.Length; i++)
                {
                    float t = i / (float)Rate - hit * 0.11f, s = 0f; for (int k = 0; k < tone.Length; k++) s += loud[k] * (float)(Math.Sin(2 * Math.PI * tone[k] * (1f + hit * 0.06f) * t) * Math.Exp(-t * (13f + k * 7f)));
                    seed = seed * 1664525 + 1013904223; s += (seed / 4294967296f * 2f - 1f) * (float)Math.Exp(-t * 90f) * 0.7f; d[i] += s * (hit == 0 ? 0.6f : 0.3f);
                }
            for (int i = 0; i < d.Length; i++) d[i] = Math.Max(-1f, Math.Min(1f, d[i])); return d;
        }
    }
}
