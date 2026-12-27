// Spec Ops squad switch (Nick 26 Dec): the pure rules. When you may trade places with a living squadmate, what the
// soldier wheel says about each one, and the camera's path. See SquadSwitch.cs.
using System;

namespace RavenfieldController
{
    // Everything that decides whether a switch may start (Unity-free, filled by SquadSwitch).
    internal class SwitchFacts
    {
        public bool Busy;                      // a switch, a takeover or a ride in is under way
        public bool YouSeated, YouAwkward;     // awkward = falling, in the air, swimming, on a ladder, climbing, under a parachute
        public float SinceHit = 999f, SinceSwitch = 999f;
        public bool Down, Seated, Boarding, Awkward;   // the soldier you want
    }

    internal static class SquadSwitchModel
    {
        public const string KOn = "x:so01.switch";   // Spec Ops match rule, default On ("0" = off)
        public const float HitSeconds = 3f;          // no switching away right after you were hit
        public const float CooldownSeconds = 5f;     // between switches
        public const float HoldSeconds = 8f;         // your old soldier stays put this long, unless you give an order
        public const float CoverRange = 10f;         // how far he goes for cover
        public const float MinGlide = 0.45f, MaxGlide = 1.1f;

        // Why it can't be done now, null = go ahead. His own state first: it is what you are pointing at.
        public static string Block(SwitchFacts f)
        {
            if (f.Down) return "down";
            if (f.Seated) return "in a vehicle";
            if (f.Boarding) return "getting into a vehicle";
            if (f.Awkward) return "can't switch right now";
            if (f.Busy) return "wait a moment";
            if (f.YouSeated) return "get out of the vehicle first";
            if (f.YouAwkward) return "get your feet on the ground first";
            if (f.SinceHit < HitSeconds) return "you're under fire";
            if (f.SinceSwitch < CooldownSeconds) return "ready in " + (int)Math.Ceiling(CooldownSeconds - f.SinceSwitch) + " s";
            return null;
        }

        // Your old soldier goes back to the squad: time is up, you gave a new order, or you got into something.
        public static bool HoldOver(float held, bool newOrder, bool youSeated) { return held >= HoldSeconds || newOrder || youSeated; }

        public static string Health(float health, float max)
        {
            if (max <= 0f) return "0%";
            return (int)Math.Round(100.0 * Math.Max(0f, Math.Min(1f, health / max))) + "%";
        }

        // Health moves with the soldier, also when the two have a different maximum. Never zero: both are alive.
        public static float Carry(float health, float max, float newMax) { return max <= 0f ? newMax : Math.Max(1f, Math.Min(1f, health / max) * newMax); }

        // ---------- camera ----------
        public static float GlideSeconds(float distance) { return Math.Max(MinGlide, Math.Min(MaxGlide, 0.35f + distance / 80f)); }
        // Rises over what lies between the two, and not at all when they stand next to each other.
        public static float Arc(float distance) { return distance < 4f ? 0f : Math.Min(18f, distance * 0.2f); }
        public static float Ease(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }
        public static float Lift(float t, float arc) { return arc * (float)Math.Sin(Math.PI * Math.Max(0f, Math.Min(1f, t))); }
    }
}
