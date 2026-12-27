// The squad's mortar (Nick, 27 Dec 05:46 and 05:55 UTC), the pure part: numbers, flight, aiming limits, the camera ride.
// Runtime in SquadMortar.cs, tests in tests/MortarTests.cs. Distances are meters.
//   - A mortarman joins the full squad of six: seven squadmates. He carries the tube; you set it up where you stand.
//   - You aim through a round sight that looks straight down, like an old bombsight. One shell per press.
//   - The camera watches the round go down the tube, follows it to the ground and comes back. Any press skips that.
using System;

namespace RavenfieldController
{
    internal enum MortarPhase { Enter, Sight, Drop, Fly, Impact, Back }

    internal static class MortarModel
    {
        public const string KOn = "x:so01.mortar";   // Spec Ops match rule, default On ("0" = off)

        // ---------- the squad ----------
        public const int FullSquad = 6;              // squadmates without him
        // The slider in the match settings stays as it is: a full squad gets the mortarman on top, a smaller one shares his job.
        public static int SquadSize(int mates) { return mates == FullSquad ? FullSquad + 1 : mates; }

        // ---------- the weapon ----------
        public const int Shells = 12;                // for the whole mission
        public const float RangeMin = 40f, RangeMax = 300f;      // the maximum is the game's own mortar
        public const float Reload = 3f, SetUpSeconds = 3f;
        public const float CarrierRange = 40f;       // the mortarman has to be about this close to hand it over
        public const float Apex = 200f, ApexOver = 40f;          // how high the round goes, the game's own height
        public const float Headroom = 60f, SlopeUp = 0.85f;      // open sky above it, ground flatter than about 30 degrees
        public const float WarnSeconds = 3f;         // friendly soldiers near the aim: fire again within this time

        // Meters the round may land off: more the farther it goes.
        public static float Spread(float range) { return 1f + range / 100f; }
        // Friendly soldiers this close to the aim are in danger.
        public static float Danger(float blast, float range) { return blast * 1.4f + Spread(range); }

        // Up and across speed for a target this far away and this much higher, g > 0. time = seconds until it lands.
        public static void Solve(float flat, float dy, float g, out float up, out float across, out float time)
        {
            float top = Math.Max(Apex, dy + ApexOver);
            up = (float)Math.Sqrt(2f * g * top);
            time = up / g + (float)Math.Sqrt(2f * (top - dy) / g);
            across = flat / time;
        }
        public static float HeightAt(float up, float g, float t) { return up * t - 0.5f * g * t * t; }

        // Keeps the aim between the shortest and the longest shot. Straight on top of the mortar goes ahead of it.
        public static V2 Keep(V2 v, V2 ahead)
        {
            float d = v.Length;
            if (d < 0.01f) { v = ahead; d = v.Length; }
            if (d < 0.01f) return new V2(0f, RangeMin);
            return d < RangeMin ? v * (RangeMin / d) : d > RangeMax ? v * (RangeMax / d) : v;
        }

        // 0 = north (+z), clockwise.
        public static int Bearing(V2 v) { int b = (int)Math.Round(Math.Atan2(v.X, v.Y) * 180.0 / Math.PI); return (b % 360 + 360) % 360; }

        // Why it can't be set up, picked up or fired. null = go ahead.
        public static string SetUp(string kit, float carrier, string name, int left)
        {
            if (left <= 0) return "No shells left";
            return kit ?? (carrier <= CarrierRange ? null : name + " has the mortar and is " + ((int)Math.Round(carrier)) + " m away");
        }

        // ---------- the sight ----------
        public const float HalfWide = 70f, HalfClose = 28f, PanShare = 0.75f;   // meters from the middle to the edge of the screen; hold to look closer
        public const float Porthole = 0.44f;         // radius as a part of the screen height
        public const float IrisSeconds = 0.3f;
        // How far the opening is: 0 = closed, 1 = open.
        public static float Iris(float t) { return Smooth(t / IrisSeconds); }
        // Meters between the marks on the crosshair.
        public static int Tick(float half) { return half > 45f ? 20 : 10; }

        // ---------- the ride ----------
        public const float EnterFirst = 0.7f, EnterReload = 1.7f, Dolly = 0.6f;  // into the sight: at once, or after he has the next round
        public const float LiftUntil = 0.45f, DropUntil = 0.75f, FireAt = 0.95f; // the round goes over the muzzle, down the tube, and off
        public const float ChaseIn = 1f;             // the camera leaves the mortar and catches up
        public const float SettleSeconds = 2f;       // before the hit it settles on a place from which you see the target
        public const float ImpactSeconds = 2.8f;     // "a few seconds after impact"
        public const float ViewBack = 26f, ViewUp = 15f;
        public const float SeenAround = 25f;         // enemies this close to the hit are in the picture

        public static float BackSeconds(float range) { return 1.3f + range / 300f; }
        public static float BackLift(float range) { return Math.Min(60f, 10f + range * 0.2f); }
        public static float Settle(float left) { return Smooth(1f - left / SettleSeconds); }
        // Behind and below the round on its way up, above it on the way down. rise = its vertical speed as a part of the first.
        public const float ChaseBack = 8f;
        public static float ChaseUp(float rise) { return 2.5f - 4.5f * Clamp(rise, -1f, 1f); }

        // May this press skip to the sight? Not before the round is on its way.
        public static bool CanSkip(MortarPhase p) { return p == MortarPhase.Fly || p == MortarPhase.Impact || p == MortarPhase.Back; }

        // Where the round is over the tube: 1 = held above the muzzle, 0 = in, below 0 = on the way from the crate (-1 = there).
        public static float Round(float t)
        {
            if (t < LiftUntil) return Smooth(t / LiftUntil) * 2f - 1f;
            return 1f - Smooth((t - LiftUntil) / (DropUntil - LiftUntil));
        }

        public static float Smooth(float k) { k = Clamp(k, 0f, 1f); return k * k * (3f - 2f * k); }
        static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }
    }
}
