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
        // Nick, 27 Dec 06:19 UTC: "a lot more damage", two direct hits left a jeep smoking and people 10 feet away weren't hurt.
        // The game's own round reaches 7 m and loses most of its force on the way.
        public const float Damage = 300f, Blast = 14f, Full = 4f;    // in the middle (a soldier has 100), where it ends, full force up to here
        public const float Raise = 1f;               // it goes off this high, so a bump in the ground doesn't shield whoever is next to it
        public static float Force(float d) { return d <= Full ? 1f : d >= Blast ? 0f : (Blast - d) / (Blast - Full); }
        public static readonly float Lethal = Blast - (Blast - Full) * 100f / Damage;
        // Vehicles, by the gap between the blast and the hull. Light ones are destroyed by a hit or a close miss, armor takes two hits.
        public const float HullFull = 2f, LightShare = 1.3f, ArmoredShare = 0.55f;
        public static float VehicleDamage(float gap, float maxHealth, bool armored)
        {
            float k = gap <= HullFull ? 1f : gap >= Blast ? 0f : (Blast - gap) / (Blast - HullFull);
            return maxHealth * k * (armored ? ArmoredShare : LightShare);
        }
        // Friendly soldiers this close to the aim are in danger.
        public static float Danger(float range) { return Blast + 1f + Spread(range); }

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
        public const float HalfWide = 50f, HalfClose = 18f, PanShare = 1f;   // meters from the middle to the edge of the screen; hold to look closer
        public const float Porthole = 0.44f;         // radius as a part of the screen height
        public const float IrisSeconds = 0.3f;
        // How far the opening is: 0 = closed, 1 = open.
        public static float Iris(float t) { return Smooth(t / IrisSeconds); }
        // Meters between the marks on the crosshair.
        public static int Tick(float half) { return half > 45f ? 20 : half > 25f ? 10 : 5; }

        // ---------- the ride ----------
        public const float EnterFirst = 0.7f, EnterReload = 1.7f, Dolly = 0.6f;  // into the sight: at once, or after he has the next round
        public const float LiftUntil = 0.45f, DropUntil = 0.75f, FireAt = 0.95f; // the round goes over the muzzle, down the tube, and off
        public const float ChaseIn = 1f;             // the camera leaves the mortar and catches up
        public const float SettleSeconds = 2f;       // before the hit it settles on a place from which you see the target
        public const float ImpactSeconds = 2.8f;     // "a few seconds after impact"
        public const float ViewBack = 26f, ViewUp = 15f;

        public static float BackSeconds(float range) { return 1.3f + range / 300f; }
        public static float BackLift(float range) { return Math.Min(60f, 10f + range * 0.2f); }
        public static float Settle(float left) { return Smooth(1f - left / SettleSeconds); }
        // Behind and below the round on its way up, above it on the way down. rise = its vertical speed as a part of the first.
        public const float ChaseBack = 8f;
        public static float ChaseUp(float rise) { return 2.5f - 4.5f * Clamp(rise, -1f, 1f); }

        // Turning the camera around the round (Nick, 27 Dec 06:19 UTC): right stick or mouse, from the launch until the way back.
        public const float TurnPerSecond = 130f, TurnPerMouse = 3f, TurnDeadzone = 0.12f;
        public const float StayAfterTurn = 1f, ImpactMost = 8f;  // at the impact it stays while you look around, but not forever
        public const float HighMost = 85f, LowFlight = -60f, LowImpact = 6f;
        // from = the camera's own place seen from the round; yaw to the right, pitch up over it, in degrees. settle: 1 = at the impact,
        // where it may not go under the ground.
        public static V3 Orbit(V3 from, float yaw, float pitch, float settle)
        {
            float far = from.Length, flat = (float)Math.Sqrt(from.X * from.X + from.Z * from.Z);
            if (far < 0.01f) return from;
            double round = Math.Atan2(from.X, from.Z) + yaw * Math.PI / 180.0;
            float up = (float)(Math.Atan2(from.Y, flat) * 180.0 / Math.PI);
            double e = Clamp(up + pitch, Math.Min(up, Low(settle)), Math.Max(up, HighMost)) * Math.PI / 180.0;
            float across = (float)Math.Cos(e) * far;
            return new V3((float)Math.Sin(round) * across, (float)Math.Sin(e) * far, (float)Math.Cos(round) * across);
        }
        static float Low(float settle) { return LowFlight + (LowImpact - LowFlight) * Clamp(settle, 0f, 1f); }
        public static bool ImpactOver(float t, float sinceTurn) { return t >= ImpactMost || t >= ImpactSeconds && sinceTurn >= StayAfterTurn; }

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
