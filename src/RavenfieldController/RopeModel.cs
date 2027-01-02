// The grappling hook's rope (2 Jan 2027). Unity-free (tests/RopeTests.cs): how long, where a hook may hold, how fast somebody climbs and who waits. Rope.cs puts it into the game.
using System;

namespace RavenfieldController
{
    internal static class RopeModel
    {
        public const string File = "hook";

        // ---------------------------------------------------------------- where it holds
        public const float Length = 25f, Lowest = 2.5f, Throw = 32f;     // metres of rope; lower than that you climb by yourself; how far the eye looks for an edge
        public const float Steepest = 0.7f;                              // the ground's normal at the foot and on top: you have to be able to stand there
        public const float Off = 0.42f;                                  // the climber hangs this far off the wall
        public const float Step = 1f;                                    // from the rope to where you stand, at the foot and on top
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
    }
}
