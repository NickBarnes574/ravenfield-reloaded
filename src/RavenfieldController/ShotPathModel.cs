// How shots leave the straight line (Nick, 1 Jan 2027): mounted guns scatter a little instead of shooting like a sniper
// rifle, and rockets and missiles twist through the air like GTA 4's, subtly and never twice the same way.
// Pure: numbers only, no Unity (tests/ShotPathTests.cs). The game side is ShotPaths.cs.
using System;

namespace RavenfieldController
{
    internal enum SwayKind { None, Rocket, Wire, Homing }

    // One rocket's own path: a corkscrew and a slower wander, all drawn at random when it is fired. Offsets are meters
    // sideways (X) and up (Y) from the path it would fly without this.
    internal sealed class SwayPath
    {
        readonly float cap, turn, phase, swirl, slow1, slow2, p1, p2, breathe, p3, hurry, p4;

        public SwayPath(SwayKind kind, float speed, Random r)
        {
            Func<float, float, float> R = (a, b) => a + (b - a) * (float)r.NextDouble();
            float rate = Math.Max(7f, Math.Min(17f, 6.283f * speed / R(45f, 85f)));      // a full turn every 45 to 85 m
            turn = r.Next(2) == 0 ? rate : -rate;
            cap = Math.Min(ShotPathModel.Cap(kind) * R(.7f, 1.15f), ShotPathModel.MaxSlip * Math.Max(0f, speed) / rate);   // a slow rocket must not fly sideways
            phase = R(0f, 6.283f); swirl = R(.35f, .7f);
            slow1 = R(1.5f, 4f); slow2 = R(1.5f, 4f); p1 = R(0f, 6.283f); p2 = R(0f, 6.283f);
            breathe = R(1.2f, 2.6f); p3 = R(0f, 6.283f); hurry = R(.3f, .9f); p4 = R(0f, 6.283f);
        }

        // t = seconds since the motor pushes, flown = meters since then.
        public void At(float t, float flown, out float x, out float y)
        {
            float a = cap * ShotPathModel.Grow(flown, cap);
            float turned = phase + turn * t + hurry * S(1.7f * t + p4);                       // speeds up and slows down
            float s = swirl * (.75f + .25f * S(breathe * t + p3)), w = 1f - swirl;             // the circle widens and narrows
            x = a * (s * S(turned + 1.5708f) + w * S(slow1 * t + p1));
            float v = s * S(turned) + w * S(slow2 * t + p2);
            y = a * (.65f * v + .35f * (float)Math.Sqrt(v * v + .01f));                       // up in full, down only a third: a flat shot must not dive into the ground
        }
        static float S(float v) { return (float)Math.Sin(v); }
    }

    internal static class ShotPathModel
    {
        public const float Free = 8f;          // meters straight out of the tube, clear of the shooter and the vehicle
        // A shoulder-launched homing missile is thrown out at 10 m/s and coasts half a second before its motor starts. The game
        // lets it fall 1.2 m meanwhile, so a level shot over flat ground burst just ahead of the shooter. It keeps this share of the fall.
        public const float CoastFall = .2f;
        public static float CoastLift(float gravity, float dt) { return gravity * (1f - CoastFall) * dt; }      // upward speed to give back each frame
        public const float Slope = .03f;       // how fast the twist opens: about 3 cm per meter flown
        public const float MaxSlip = .15f;     // sideways speed as a share of the flying speed
        const float CalmFrom = 70f, CalmAt = 12f;      // a homing missile steadies over the last stretch, so a lock still means a hit

        // The farthest a rocket gets from its line, in meters. A wire-guided one is steered by hand, so it stays close.
        public static float Cap(SwayKind k) { return k == SwayKind.Homing ? 3f : k == SwayKind.Rocket ? 1.5f : k == SwayKind.Wire ? .7f : 0f; }

        public static float Grow(float flown, float cap)
        {
            if (flown <= Free || cap <= 0f) return 0f;
            return 1f - (float)Math.Exp(-Slope * (flown - Free) / cap);
        }

        public static float Calm(float toTarget)
        {
            float k = Math.Max(0f, Math.Min(1f, (toTarget - CalmAt) / (CalmFrom - CalmAt)));
            return k * k * (3f - 2f * k);
        }

        // Many Workshop tanks fire their shells as the game's Rocket type: a shell flies straight, so name and speed decide too.
        public static SwayKind KindOf(string type, string weapon, float range, float speed)
        {
            if (type == "TargetSeekingMissile") return SwayKind.Homing;
            var k = FxRecipes.WeaponKind(type, weapon, range);
            if (k != BlastKind.Rocket && k != BlastKind.Missile || speed < 30f) return SwayKind.None;
            if (type == "WireGuidedMissile") return SwayKind.Wire;
            string w = (weapon ?? "").ToLowerInvariant();
            bool named = Has(w, "rocket", "rkt", "missile", "rpg", "launcher");
            if (!named && (speed > 400f || Has(w, "cannon", "shell", "howitzer", "main gun", "maingun", "sabot", "apfs", "tower"))) return SwayKind.None;
            return SwayKind.Rocket;
        }

        // Least scatter of a mounted gun, in the game's own unit (random point in a ball of this radius added to the aim):
        // .005 puts the average round about 30 cm off at 100 m and 60 cm at 200 m.
        public static float LeastSpread(string type, bool auto, float cooldown, float speed, bool falls)
        {
            bool shell = type == "ExplodingProjectile" || type == "ProximityFuzeProjectile";
            if (type != "Projectile" && !shell || falls && speed < 100f) return 0f;     // bombs, rockets, grenades
            if (!auto || cooldown > .5f) return .002f;                                 // a tank's main gun stays precise
            return shell ? .004f : cooldown < .07f ? .007f : .005f;
        }

        // What is missing up to the least: a gun that scatters enough by itself stays as it is.
        public static float Extra(float least, float own) { return Math.Max(0f, least - Math.Max(0f, own)); }

        static bool Has(string w, params string[] names) { foreach (var n in names) if (w.Contains(n)) return true; return false; }
    }
}
