// How shots leave the straight line (Nick, 1 Jan 2027): mounted guns scatter a little instead of shooting like a sniper
// rifle, and rockets and missiles twist through the air like GTA 4's, subtly and never twice the same way.
// Pure: numbers only, no Unity (tests/ShotPathTests.cs). The game side is ShotPaths.cs.
using System;

namespace RavenfieldController
{
    internal enum SwayKind { None, Rocket, Wire, Homing }

    internal enum Stretch { Straight, Zigzag, Corkscrew, Curve, Wave }

    // One rocket's own path, all drawn at random when it is fired (Nick, 1 Jan: not always the corkscrew). The flight is a
    // chain of stretches, each straight, zigzagging (at any slant), corkscrewing, a slow curve or a rise and dip, flowing into each other; about one in
    // five flies nearly straight all the way. Offsets are meters sideways (X) and up (Y) from the path without this.
    internal sealed class SwayPath
    {
        struct Part { public Stretch Kind; public float From, Size, Across, Rise; }

        readonly float cap, turn, phase, zig, zigAt, wave, waveAt, slow1, slow2, p1, p2, hurry, p4;
        readonly Part[] parts;
        readonly float blend;
        readonly float climb;
        readonly bool high;                    // fired from an aircraft: room to dip
        public readonly bool Calm;

        public SwayPath(SwayKind kind, float speed, Random r, bool high = false)
        {
            this.high = high; climb = kind == SwayKind.Homing && !high ? .5f : 1f;      // steering takes back a climb, and the way down would then end in the ground
            Func<float, float, float> R = (a, b) => a + (b - a) * (float)r.NextDouble();
            speed = Math.Max(0f, speed); float perMeter = 1f / Math.Max(20f, speed);              // seconds per meter
            float rate = Clamp(6.283f * speed / R(45f, 85f), 7f, 17f);                         // a full turn every 45 to 85 m
            turn = r.Next(2) == 0 ? rate : -rate; zig = Clamp(6.283f * speed / R(70f, 125f), 4f, 15f);
            cap = Math.Min(ShotPathModel.Cap(kind) * R(.7f, 1.15f), ShotPathModel.MaxSlip * speed / rate);      // a slow rocket must not fly sideways
            phase = R(0f, 6.283f); zigAt = R(0f, 6.283f);
            wave = Clamp(6.283f * speed / R(90f, 170f), 3f, 12f); waveAt = R(0f, 6.283f);
            slow1 = 6.283f * speed / R(150f, 320f); slow2 = 6.283f * speed / R(150f, 320f); p1 = R(0f, 6.283f); p2 = R(0f, 6.283f); hurry = R(.3f, .9f); p4 = R(0f, 6.283f);
            blend = 45f * perMeter; Calm = r.Next(5) == 0;
            parts = new Part[12]; float at = 0f; int last = -1;
            for (int i = 0; i < parts.Length; i++)
            {
                int k; do k = r.Next(5); while (k == last); last = k; float slant = R(0f, 3.1416f);          // level, slanted or up and down
                parts[i] = new Part { Kind = Calm ? Stretch.Curve : (Stretch)k, From = at, Size = Calm ? R(.1f, .3f) : R(.55f, 1f), Across = (float)Math.Cos(slant), Rise = (float)Math.Sin(slant) };
                at += R(45f, 130f) * perMeter;
            }
        }

        public Stretch Kind(float t) { int i = parts.Length - 1; while (i > 0 && t < parts[i].From) i--; return parts[i].Kind; }

        // t = seconds since the motor pushes, flown = meters since then.
        public void At(float t, float flown, out float x, out float y)
        {
            float a = cap * ShotPathModel.Grow(flown, cap), h = 0f, v = 0f, uneven = hurry * S(1.7f * t + p4);      // speeds up and slows down
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i]; if (t < p.From) break;
                float w = i == 0 ? 1f : Ease((t - p.From) / blend);
                if (i + 1 < parts.Length) w -= Ease((t - parts[i + 1].From) / blend);
                if (w <= 0f) continue;
                w *= p.Size;
                if (p.Kind == Stretch.Corkscrew) { float c = phase + turn * t + uneven; h += .6f * w * S(c + 1.5708f); v += .6f * w * S(c); }
                else if (p.Kind == Stretch.Zigzag) { float z = 1.3f * w * (float)Math.Asin(.94f * S(zigAt + zig * t + uneven)) / 1.2226f; h += z * p.Across; v += z * p.Rise; }      // straight legs, rounded corners
                else if (p.Kind == Stretch.Curve) { h += 1.9f * w * S(slow1 * t + p1); v += 1.3f * w * S(slow2 * t + p2); }
                else if (p.Kind == Stretch.Wave) { v += 1.6f * w * S(waveAt + wave * t + uneven); h += .5f * w * S(slow1 * t + p1); }
            }
            x = a * h; y = a * v * climb; if (!high && y < 0f) y = ShotPathModel.LowDip * (float)Math.Tanh(y / ShotPathModel.LowDip);      // a flat shot from the ground must not dive into it
        }
        static float S(float v) { return (float)Math.Sin(v); }
        static float Ease(float k) { k = Clamp(k, 0f, 1f); return k * k * (3f - 2f * k); }
        static float Clamp(float v, float a, float b) { return Math.Max(a, Math.Min(b, v)); }
    }

    internal static class ShotPathModel
    {
        public const float Free = 8f;          // meters straight out of the tube, clear of the shooter and the vehicle
        // A shoulder-launched homing missile is thrown out at 10 m/s and coasts half a second before its motor starts. The game
        // lets it fall 1.2 m meanwhile, so a level shot over flat ground burst just ahead of the shooter. It keeps this share of the fall.
        public const float CoastFall = .2f;
        public static float CoastLift(float gravity, float dt) { return gravity * (1f - CoastFall) * dt; }      // upward speed to give back each frame
        // A wire-guided missile goes back to the gun's line by this much of its distance from it, each frame, as the game has it: gain * speed * time.
        // Over 1 it overshoots, over 2 it swings wider and wider. At 250 m/s that is a frame of 40 and of 80 ms, so one long frame threw it meters off. At most all the way back.
        public static float Gain(float own, float speed, float dt) { float step = speed * dt; return step <= 0f ? own : Math.Min(own, 1f / step); }
        public const float LowDip = .6f;       // the most a shot from the ground goes below its line, in meters
        public const float Slope = .05f;       // how fast the twist opens: about 5 cm per meter flown
        public const float MaxSlip = .15f;     // sideways speed as a share of the flying speed
        const float CalmFrom = 70f, CalmAt = 12f;      // a homing missile steadies over the last stretch, so a lock still means a hit

        // The farthest a rocket gets from its line, in meters. A wire-guided one is steered by hand, so it stays close.
        public static float Cap(SwayKind k) { return k == SwayKind.Homing ? 2.9f : k == SwayKind.Rocket ? 2f : k == SwayKind.Wire ? .7f : 0f; }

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

        // Only what has a motor leaves smoke. The game's anti-air and aircraft guns bring a smoke trail for every shell (Nick, 2 Jan 2027: "as if
        // they were rockets"). What is carried or has no gun (our strikes, Workshop launchers made from plain shells) keeps its own.
        public static bool Smokes(string type, string weapon, float range, float speed, bool mounted, bool fuse)
        {
            if (fuse) return false;
            if (!mounted || type == "TargetSeekingMissile" || type == "WireGuidedMissile" || type == "Rocket" && speed < 30f) return true;
            return KindOf(type, weapon, range, speed) != SwayKind.None;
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
