// SO-10 soldier tactics: the pure part (no Unity; unit tested in tests/AiTacticsTests.cs).
// Nick 27 Dec 2026: enemies should notice a comrade going down, gunners should notice people behind them, soldiers should
// know when to take cover and when to attack, searches should spread out or sweep in a line, patrols should walk staggered.
// Smarter, never stronger: nothing here changes aim, sight range, health or numbers, and every decision uses only what the
// soldier himself (or his squad) sees, hears or is shot at from. All numbers are PROVISIONAL.
using System;

namespace RavenfieldController
{
    internal enum AiMode { Push, Hold, Back }

    internal static class AiTacticsModel
    {
        public const string KOn = "x:so10.tactics";

        // ---------- a comrade goes down ----------
        public const float WitnessDay = 80f, WitnessNight = 45f, WitnessNear = 6f;   // near = he hears the body fall
        public const float WitnessFov = 0.5f;                                        // 60 degrees to each side
        public const float ReactMin = 0.7f, ReactMax = 1.8f;                         // kill the witness in this time and nobody knows
        public const float LookToward = 20f;                                         // they search this far toward where the shot seemed to come from
        public const float LookError = 35f;                                          // degrees they can be wrong about that
        // quiet: he sank down without a sound (the knife), so only eyes count.
        public static bool Witness(float distance, float facing, bool clear, bool night, bool quiet = false)
        {
            if (!clear) return false;
            return (!quiet && distance <= WitnessNear) || (distance <= (night ? WitnessNight : WitnessDay) && facing >= WitnessFov);
        }

        // ---------- gunners hear people close to them ----------
        public const float EarTick = 0.25f, EarLook = 0.5f, EarAlert = 1f, EarFade = 0.06f, EarMax = 0.3f;
        // How far a movement can be heard. Standing still, or crawling at a distance, is silent.
        public static float Loudness(float speed, bool crouched, bool prone, bool jumping)
        {
            if (jumping) return 13f;
            if (speed < 0.5f) return 0f;
            if (prone) return 1.5f;
            if (crouched) return 3f;
            return speed < 3.4f ? 7f : speed < 5.6f ? 13f : 18f;
        }
        // Added per tick for one person. Walls halve the range.
        public static float Heard(float distance, float loudness, bool clear)
        {
            float r = clear ? loudness : loudness * 0.5f;
            return r <= 0f || distance >= r ? 0f : 0.06f + 0.14f * (1f - distance / r);
        }
        public static float Ear(float level, float heard)
        {
            return heard > 0f ? Math.Min(EarAlert, level + Math.Min(EarMax, heard)) : Math.Max(0f, level - EarFade);
        }

        // ---------- attack, hold or fall back (a squad on foot that isn't yours) ----------
        public const float PushMin = 10f, HoldMin = 8f, HoldMax = 25f, HoldWeak = 45f, BackTime = 14f, BackAgain = 60f;
        public const float RearSeconds = 6f;          // half the squad covers the others when they get going again
        public const float LossShock = 6f;

        // known = enemies the squad sees itself, never the real number.
        public static float Ratio(int alive, int friends, float health, int known, float nerve)
        {
            if (known <= 0) return 2f;
            return (alive + 0.5f * Math.Min(friends, 4)) * nerve * (0.5f + 0.5f * Math.Max(0f, Math.Min(1f, health))) / known;
        }

        public static AiMode Decide(AiMode now, float inMode, int alive, int start, bool underFire, float sinceLoss, float ratio, float sinceBack)
        {
            bool weak = alive * 2 <= start;
            if (now == AiMode.Back) return inMode < BackTime ? AiMode.Back : AiMode.Hold;
            if (underFire && weak && start > 1 && ratio < 0.9f && sinceBack > BackAgain) return AiMode.Back;
            if (now == AiMode.Push)
            {
                if (inMode < PushMin) return AiMode.Push;
                return (sinceLoss < LossShock && ratio < 2f) || (underFire && ratio < 1.5f) ? AiMode.Hold : AiMode.Push;
            }
            if (inMode < HoldMin) return AiMode.Hold;
            if (weak && ratio < 0.9f) return inMode < HoldWeak ? AiMode.Hold : AiMode.Push;
            if (inMode >= HoldMax) return AiMode.Push;             // never a stalemate: somebody has to move
            return !underFire && sinceLoss > LossShock && ratio >= 0.8f ? AiMode.Push : AiMode.Hold;
        }

        // ---------- one soldier under fire ----------
        public const float Hurt = 0.45f, MoveAgain = 7f, HurtAgain = 20f, CoverSeconds = 6f, HurtSeconds = 12f, CoverChance = 0.75f;
        // null = go on, "cover" = nearest cover, "back" = get out of the fire.
        public static string Soldier(float health, bool underFire, bool inCover, float sinceMove, double roll)
        {
            if (!underFire || inCover) return null;
            if (health < Hurt && sinceMove >= HurtAgain) return "back";
            return sinceMove >= MoveAgain && roll < CoverChance ? "cover" : null;
        }

        // Places to try, as {angle in degrees from "straight away from the threat", distance}: nearest first for cover,
        // farther away and never forward when he falls back.
        public static float[][] Spots(bool back)
        {
            return back
                ? new[] { new[] { 0f, 18f }, new[] { 40f, 18f }, new[] { -40f, 18f }, new[] { 0f, 28f }, new[] { 70f, 20f }, new[] { -70f, 20f }, new[] { 25f, 34f }, new[] { -25f, 34f } }
                : new[] { new[] { 60f, 5f }, new[] { -60f, 5f }, new[] { 0f, 7f }, new[] { 95f, 8f }, new[] { -95f, 8f }, new[] { 40f, 12f }, new[] { -40f, 12f }, new[] { 0f, 15f } };
        }

        // ---------- search ----------
        public const float LineGap = 12f;
        // Where the middle of the line goes at step 1 to 5, in {ahead, right}, for a line this wide. Step 0 = the last known place.
        // Every leg crosses new ground, because the men stand square to the way they walk.
        public static float[] LineCenter(int step, float width)
        {
            float w = Math.Max(24f, Math.Min(45f, width));   // a leg takes about 18 s, so it can't be much over 55 m
            switch (step <= 0 ? 0 : (step - 1) % 5 + 1)
            {
                case 0: return new[] { 0f, 0f };
                case 1: return new[] { 40f, 0f };
                case 2: return new[] { 10f, w };
                case 3: return new[] { -35f, w * 0.45f };
                case 4: return new[] { -15f, -w * 0.65f };
                default: return new[] { 25f, -w * 0.85f };
            }
        }
        public static float LineOffset(int i, int n) { return (i - (n - 1) / 2f) * LineGap; }

        // Each man has his own sector and goes farther out every step. {angle in degrees from the heading, distance}
        public static float[] Spread(int i, int n, int step)
        {
            if (step <= 0) return new[] { 0f, 0f };
            step = (step - 1) % 5 + 1;
            return new[] { i * 360f / Math.Max(1, n) + (step - 1) * 25f, 10f + 11f * step };
        }

        // A line needs people and open ground; between houses everyone takes his own corner.
        public static bool UseLine(int men, bool builtUp, double roll) { return men >= 3 && (builtUp ? roll < 0.15 : roll < 0.75); }

        // ---------- patrol formations, in meters {right, ahead} for man 1, 2, 3... behind the leader ----------
        // 7 m or more between any two men, so one grenade or mortar round doesn't get them all.
        public static float[][] Staggered(int n)
        {
            var r = new float[Math.Max(1, n)][];
            for (int i = 0; i < r.Length; i++) r[i] = new[] { i % 2 == 0 ? 5f : 0f, -7f * (i + 1) };
            return r;
        }
        public static float[][] Wedge(int n)
        {
            var r = new float[Math.Max(1, n)][];
            for (int i = 0; i < r.Length; i++) { int row = i / 2 + 1; r[i] = new[] { (i % 2 == 0 ? 7f : -7f) * row, -6f * row }; }
            return r;
        }
        // Streets and yards: close to single file, still apart.
        public static float[][] Narrow(int n)
        {
            var r = new float[Math.Max(1, n)][];
            for (int i = 0; i < r.Length; i++) r[i] = new[] { i % 2 == 0 ? 2.5f : 0f, -7f * (i + 1) };
            return r;
        }
    }
}
