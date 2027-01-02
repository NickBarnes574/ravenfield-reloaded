// The rules for an enemy with a Shmel (EnemyShmel.cs). Pure numbers, tested in tests/GunKitTests.cs.
namespace RavenfieldController
{
    internal static class ShmelUse
    {
        // Meters. Nearer than Near his own blast is too close, further than Reach the slow rocket misses. Friends: none of his own people this near the target.
        public const float Near = 30f, Reach = 220f, Friends = 13f, Roof = 12f;
        public const float Seen = 10f, Forget = 16f;      // seconds since he last saw you: to begin, and to give up
        public const float Aim = 5f, Most = 22f;          // seconds from the warning to the earliest shot, and until he gives up
        public const float Pause = 35f, Again = 12f;      // seconds after a shot, and after one he didn't get off, for all of them together
        public const float Clear = 12f, Wall = 11f;       // the rocket's way: free for this far, and what it hits no further than this from the target

        public struct Facts { public bool Any, Noticed, OnFoot, Inside, FriendsClose, May; public float Meters, SinceSeen; }
        static bool Right(Facts f) { return f.Any && f.Noticed && f.OnFoot && f.Inside && !f.FriendsClose && f.May && f.Meters >= Near && f.Meters <= Reach; }
        // He takes it up, and you are warned.
        public static bool Begins(Facts f, float sinceLast, bool busy) { return !busy && sinceLast >= 0f && Right(f) && f.SinceSeen <= Seen; }
        // Out of the building in time, and he puts it away.
        public static bool GoesOn(Facts f, float since) { return Right(f) && f.SinceSeen <= Forget && since <= Most; }
        // miss = how far beside the target he points, there. hit = how far off his line first meets something, and how far that is from the target; less than zero = nothing in the way.
        public static bool Fires(float since, bool up, bool loaded, float meters, float miss, float hit, float hitFromTarget)
        {
            return since >= Aim && up && loaded && miss <= 1.5f + 0.01f * meters && (hit < 0f || hit >= Clear && hitFromTarget <= Wall);
        }
        public static string Warning(bool you) { return you ? "Rocket aimed at your building! Get out of there!" : "Rocket aimed at your squad's building! Get them out!"; }
    }
}
