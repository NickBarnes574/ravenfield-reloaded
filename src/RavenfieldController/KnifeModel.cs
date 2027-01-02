// The Ka-Bar on your belt (weapon list of 2 Jan 2027, number 10). Unity-free (tests/KnifeTests.cs): whom it reaches, when one stab is enough and who
// notices, and how the arm moves. Knife.cs puts it into the game.
//   - No slot and no button of its own: the kick button stabs when an enemy is right in front of you, and kicks as before when nobody is.
//   - Whoever doesn't know about you, or has his back to you, dies at the first stab without a sound. Whoever faces you and is alert goes down and needs a second one.
// All numbers are our choices.
using System;

namespace RavenfieldController
{
    internal static class KnifeModel
    {
        public const string Name = "Ka-Bar", File = "kabar", Piece = "kabar", Art = "art.kabar.png", Prompt = "Knife";

        // ---------------------------------------------------------------- whom it reaches
        public const float Reach = 2.1f, Height = 1.7f, Wide = 40f;      // metres from your eyes to his middle, level; metres up or down; degrees beside the middle of the screen, level
        public const float Slack = 0.5f;                                 // he may move on this much while your arm is on its way
        public static bool Reaches(float level, float up, float beside) { return level <= Reach && Math.Abs(up) <= Height && (beside <= Wide || level < 0.5f); }
        // The one you look at, and the nearer one of two.
        public static float Rank(float level, float beside) { return level + beside / 30f; }

        // ---------------------------------------------------------------- what it does
        public const float Behind = 0.35f;                               // his way of looking against the way from you to him: 70 degrees to each side of his back
        public const float Hurt = 70f, Push = 150f, Dog = 100f;          // a fresh soldier has 100 health and 100 balance, a dog 70
        public static bool Quiet(bool knowsYou, float back) { return !knowsYou || back >= Behind; }
        public static bool Deadly(bool quiet, bool down) { return quiet || down; }
        public static float Damage(bool deadly, float health) { return deadly ? Math.Max(health, 0f) + 50f : Hurt; }

        // ---------------------------------------------------------------- the stab, as long as the game's kick
        public const float Lasts = 0.62f, Hits = 0.17f;                  // the game keeps your gun down for 0.7 s
        // When; where the grip is, seen from your eyes (right, up, ahead, metres); which way it is turned (pitch, yaw, roll, degrees). Looked at in fpstab.py.
        static readonly float[][] keys =
        {
            new[] { 0.00f, 0.26f, -0.34f, 0.24f, -30f, -45f, 30f },
            new[] { 0.09f, 0.17f, -0.15f, 0.36f, -18f, -38f, 20f },
            new[] { Hits, 0.07f, -0.09f, 0.48f, -4f, -20f, 8f },
            new[] { 0.28f, 0.08f, -0.10f, 0.465f, -5f, -23f, 10f },
            new[] { 0.42f, 0.16f, -0.18f, 0.37f, -17f, -37f, 19f },
            new[] { Lasts, 0.26f, -0.36f, 0.24f, -30f, -45f, 30f },
        };
        public static float[] Pose(float t)
        {
            var r = new float[6]; int i = 0; while (i < keys.Length - 2 && t >= keys[i + 1][0]) i++;
            float u = Math.Max(0f, Math.Min(1f, (t - keys[i][0]) / (keys[i + 1][0] - keys[i][0]))); if (i != 1) u = u * u * (3f - 2f * u); else u *= u;      // the thrust itself only gets faster
            for (int k = 0; k < 6; k++) r[k] = keys[i][k + 1] + (keys[i + 1][k + 1] - keys[i][k + 1]) * u;
            return r;
        }

        // ---------------------------------------------------------------- the game's right arm holding it: how its bones are turned (x, y, z, w), frozen out of the game's "Sword Stab".
        // The arm is moved as one piece. All first person arms of the game have the same bones.
        public static readonly string[] Bones = { "Arm.R", "Arm.R.001", "Wrist.R", "Hand.R", "Index.R", "Index.R.002", "Index.R.001", "Pinky.R", "Pinky.R.002", "Pinky.R.001", "Thumb.R", "Thumb.R.002", "Thumb.R.001" };
        public static readonly float[][] Turned =
        {
            new[] { 0.1641f, -0.4186f, 0.6753f, 0.5847f }, new[] { -0.0071f, 0.7387f, -0.1022f, 0.6662f }, new[] { 0.3806f, 0f, 0f, 0.9247f }, new[] { -0.0761f, -0.398f, -0.356f, 0.8421f },
            new[] { -0.0219f, 0.3373f, -0.073f, 0.9383f }, new[] { -0.0208f, 0.6407f, 0.0103f, 0.7675f }, new[] { -0.1147f, 0.6009f, 0.0942f, 0.7854f },
            new[] { 0.1132f, 0.3092f, -0.1498f, 0.9323f }, new[] { 0.0053f, 0.2898f, -0.0091f, 0.957f }, new[] { -0.0574f, 0.6254f, 0.028f, 0.7777f },
            new[] { 0.8541f, -0.022f, -0.4192f, -0.307f }, new[] { -0.0009f, 0.2205f, -0.0083f, 0.9753f }, new[] { -0.0282f, 0.3115f, -0.0163f, 0.9497f },
        };
        public static readonly float[] Shoulder = { 0.0363f, 0.074f, -0.1585f };                                                     // where Arm.R starts, in the arms' own space
        public static readonly float[] Grip = { -0.1071f, -0.1518f, 0.2625f }, GripTurned = { -0.0105f, -0.0007f, -0.069f, 0.9976f };  // where the knife is in that fist
    }
}
