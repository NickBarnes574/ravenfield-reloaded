// Where our Stinger lies in the hands that hold the game's HYDRA. Pure, checked by tests/JavelinTests.cs; measured against the game's
// arms outside the game (docs/weapons/source/fphy.py). Metres, on the launcher: right, up, front; zero is the front end of its tube.
namespace RavenfieldController
{
    internal static class StingerModel
    {
        public const string Name = "Stinger", File = "stinger", Piece = "stinger";
        // Our zero on the game's launcher. Outside: on a soldier, where it lies as the AT4's launcher does (the game's DAGGER, worked out from both their offsets).
        public static readonly float[] Seat = { -0.062f, 0.033f, 0.660f }, Outside = { -0.017f, 0.198f, 0.558f };
        // The right hand on the pistol grip, the left one under the gripstock: the wrists, and how they are turned.
        public static readonly float[] RightHand = { 0.0290f, -0.1512f, -0.5304f }, LeftHand = { -0.0426f, -0.1657f, -0.3246f };
        public static readonly float[] RightTurn = { 0.70711f, 0f, -0.70711f, 0f }, LeftTurn = { 0.12279f, -0.76604f, 0.09987f, -0.62300f };
    }

    // Our Igla, the enemy's: the same skin on his soldiers. Only ever seen from outside, so no seat for hands. It lies where the Stinger does, its grip where that one's is.
    internal static class IglaModel
    {
        public const string Name = "Igla", File = "igla", Piece = "igla";
        public static readonly float[] Outside = { -0.017f, 0.198f, 0.533f };
    }

    // When an enemy takes up his Igla against an aircraft and how often he fires it (EnemyIgla). Locking on and the missile are the game's.
    internal static class IglaUse
    {
        public const float Reach = 500f, Pause = 15f, Most = 1200f, Sight = 520f;      // meters; seconds between two shots, of all the enemy's Iglas together; the most one shot takes from an aircraft (a direct hit of the game's missile); how far he sees an aircraft once alerted, a little more than the reach because that is measured from elsewhere
        public const string Gone = "no missile left", Calm = "he hasn't noticed anyone yet", Other = "it isn't his target", Far = "too far", Close = "his own people are too close to it", Hold = "may not fire yet", Blind = "no clear view",
            Down = "takes it up", Loading = "loading", Flares = "it drops flares", Locking = "locking on", Flying = "a missile is already on its way", Waiting = "pause after the last shot", Running = "running", Free = "may fire";

        public struct Facts { public bool Any, Noticed, Target, Danger, May, Sees, Up, Loaded, Flares, Locked, Flying, Running; public float Meters, Since; }

        // Another weapon in hand and his aircraft in view: the game would leave him the rifle, as it does for any target the weapon in hand can hurt at all.
        public static bool Takes(Facts f) { return f.Any && f.Noticed && f.Target && !f.Danger && f.May && f.Sees && !f.Up && f.Meters <= Reach; }
        // On top of the game's own conditions. air = an aircraft is what he fires at.
        public static bool Fires(bool air, float meters, float since) { return since >= Pause && (!air || meters <= Reach); }
        // One hit a shot: hitAt is the picture in which the first missile hit, below zero = none yet. What is left of a hit when this shot has done that much.
        public static bool Spent(int hitAt, int now) { return hitAt >= 0 && now != hitAt; }
        public static float Left(float damage, float dealt) { return System.Math.Max(0f, System.Math.Min(damage, Most - dealt)); }
        // An aircraft he knows about without facing it and doesn't forget at once. A calm soldier has to notice it as he would anybody.
        public static bool Keeps(bool any, bool noticed, float meters) { return any && noticed && meters <= Reach; }
        // The first thing that keeps him from firing, for the log.
        public static string Why(Facts f)
        {
            return !f.Any ? Gone : !f.Noticed ? Calm : !f.Target ? Other : f.Meters > Reach ? Far : f.Danger ? Close : !f.May ? Hold : !f.Sees ? Blind : !f.Up ? Down : !f.Loaded ? Loading : f.Flares ? Flares
                : !f.Locked ? Locking : f.Flying ? Flying : f.Since < Pause ? Waiting : f.Running ? Running : Free;
        }
    }
}
