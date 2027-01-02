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
}
