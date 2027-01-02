// Scatter of mounted guns and the twisting flight of rockets (ShotPathModel.cs). Run: ./tests/run.sh
using System;
using RavenfieldController;
using M = RavenfieldController.ShotPathModel;

static class ShotPathTests
{
    static int run, failed;
    static void Ok(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL shot path " + what); } }
    static void Eq<T>(T want, T got, string what) { Ok(Equals(want, got), what + ": want " + want + ", got " + got); }

    public static int Run()
    {
        // Who twists
        Eq(SwayKind.Rocket, M.KindOf("Rocket", "Rocket Pods", 6f, 200f), "helicopter rockets");
        Eq(SwayKind.Rocket, M.KindOf("Rocket", "KABAR", 6f, 200f), "shoulder launcher");
        Eq(SwayKind.Rocket, M.KindOf("Rocket", "Rkt_Cannon", 6f, 300f), "rocket cannon");
        Eq(SwayKind.Homing, M.KindOf("TargetSeekingMissile", "Missile", 6f, 150f), "homing missile");
        Eq(SwayKind.Wire, M.KindOf("WireGuidedMissile", "TOW", 6f, 150f), "wire-guided missile");
        Eq(SwayKind.None, M.KindOf("ExplodingProjectile", "Tower", 6f, 300f), "tank gun");
        Eq(SwayKind.None, M.KindOf("Rocket", "120mm Cannon", 6f, 300f), "tank shell made as a rocket");
        Eq(SwayKind.None, M.KindOf("Rocket", "M1A2", 6f, 900f), "anything that fast is a shell");
        Eq(SwayKind.None, M.KindOf("ExplodingProjectile", "Bomb", 9f, 20f), "bomb");
        Eq(SwayKind.None, M.KindOf("RemoteDetonatedProjectile", "C4", 9f, 20f), "charge");

        // Who leaves smoke: only what has a motor
        Ok(!M.Smokes("", "Mounted Weapon", 6f, 970f, true, true), "anti-air shells don't smoke"); Ok(!M.Smokes("", "Mounted Guns", 3f, 800f, true, false), "aircraft guns don't smoke"); Ok(!M.Smokes("", "Tower", 6f, 400f, true, false), "tank shells don't smoke");
        Ok(!M.Smokes("Rocket", "120mm Cannon", 6f, 300f, true, false), "nor a shell made as a rocket");
        Ok(M.Smokes("Rocket", "Rocket Weapon", 8f, 300f, true, false) && M.Smokes("TargetSeekingMissile", "Missile Weapon", 5f, 10f, true, false) && M.Smokes("WireGuidedMissile", "Reloaded missile Konkurs", 5f, 250f, true, false), "rockets and missiles of vehicles smoke");
        Ok(M.Smokes("Rocket", "SMAW", 8f, 290f, false, false) && M.Smokes("", "RPG7", 8f, 100f, false, false) && M.Smokes("", "", 9f, 300f, false, false), "launchers you carry and our strikes keep their smoke");

        // Who scatters, and how much
        Eq(.005f, M.LeastSpread("Projectile", true, .1f, 500f, false), "machine gun");
        Eq(.007f, M.LeastSpread("Projectile", true, .04f, 500f, false), "minigun");
        Eq(.004f, M.LeastSpread("ExplodingProjectile", true, .2f, 300f, false), "autocannon");
        Eq(.002f, M.LeastSpread("ExplodingProjectile", false, 4f, 300f, false), "main gun");
        Eq(0f, M.LeastSpread("ExplodingProjectile", false, 1f, 20f, true), "bombs drop where the sight says");
        Eq(0f, M.LeastSpread("Rocket", true, .1f, 200f, false), "rockets twist instead");
        Eq(0f, M.Extra(.007f, .02f), "a gun that scatters enough stays as it is");
        Ok(Math.Abs(M.Extra(.007f, .003f) - .004f) < 1e-6f, "only what is missing is added");

        // A wire-guided missile off the gun's line comes back to it, however long a frame takes
        Eq(.1f, M.Gain(.1f, 250f, .0125f), "a normal frame steers as the game does"); Eq(.1f, M.Gain(.1f, 250f, 0f), "no time, no change");
        foreach (float dt in new[] { .0125f, .05f, .1f, .3f }) { float off = 1f; for (int i = 0; i < 20; i++) { float next = off - off * M.Gain(.1f, 250f, dt) * 250f * dt; Ok(next > -1e-4f && next <= off + 1e-4f, "never past the line at " + dt); off = next; } Ok(off < .01f, "back on the line at " + dt); }

        // The path
        var r = new Random(5); float widest = 0f, lowest = 0f, slip = 0f, sum = 0f, apart = 0f; int n = 0; float lx = 0f, ly = 0f;
        for (int i = 0; i < 300; i++)
        {
            var p = new SwayPath(SwayKind.Rocket, 200f, r); float x, y, px = 0f, py = 0f;
            p.At(.03f, 6f, out x, out y); Ok(x == 0f && y == 0f, "straight out of the tube");
            for (float t = .01f; t < 3f; t += .01f)
            {
                p.At(t, t * 200f, out x, out y);
                widest = Math.Max(widest, (float)Math.Sqrt(x * x + y * y));
                lowest = Math.Min(lowest, y);
                slip = Math.Max(slip, (float)Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py)) / 2f); px = x; py = y;
            }
            p.At(.5f, 100f, out x, out y); sum += (float)Math.Sqrt(x * x + y * y); n++;
            if (i > 0) apart += (float)Math.Sqrt((x - lx) * (x - lx) + (y - ly) * (y - ly)); lx = x; ly = y;
        }
        Ok(widest < 4.2f, "never far off the line: " + widest);
        Ok(lowest > -.65f, "a flat shot from the shoulder stays off the ground: " + lowest);
        Ok(slip < .3f, "never flies sideways: " + slip);
        Ok(sum / n > .4f && sum / n < 1.2f, "a little off at 100 m: " + sum / n);
        Ok(apart / (n - 1) > .5f, "no two rockets alike: " + apart / (n - 1));
        float deep = 0f, spread = 0f;
        for (int i = 0; i < 300; i++)
        {
            var p = new SwayPath(SwayKind.Rocket, 300f, r, true); float x, y, w = 0f;
            for (float t = .01f; t < 1f; t += .01f) { p.At(t, t * 300f, out x, out y); deep = Math.Min(deep, y); w = Math.Max(w, (float)Math.Sqrt(x * x + y * y)); }
            spread += w / 300f;
        }
        Ok(deep < -1.5f, "from the air it may dip: " + deep); Ok(spread > 1.6f && spread < 2.6f, "clearly visible over 300 m: " + spread);
        float sx, sy; new SwayPath(SwayKind.Rocket, 0f, r).At(1f, 50f, out sx, out sy); Ok(sx == 0f && sy == 0f, "no speed, no sway");

        // Variety: every kind of stretch turns up about as often, flights change their mind on the way, some stay almost straight
        var seen = new int[5]; int calm = 0, mixed = 0; float calmOff = 0f;
        for (int i = 0; i < 1000; i++)
        {
            var p = new SwayPath(SwayKind.Rocket, 200f, r); float x, y;
            if (p.Calm) { calm++; for (float t = 0f; t < 1.5f; t += .05f) { p.At(t, t * 200f, out x, out y); calmOff = Math.Max(calmOff, (float)Math.Sqrt(x * x + y * y)); } continue; }
            seen[(int)p.Kind(.1f)]++; if (p.Kind(.1f) != p.Kind(1f)) mixed++;
        }
        Ok(calm > 140 && calm < 260, "about one in five nearly straight: " + calm); Ok(calmOff < 1.3f, "nearly straight: " + calmOff);
        foreach (var k in seen) Ok(k > 110 && k < 220, "each kind as often: " + k);
        foreach (bool high in new[] { false, true })
        {
            int upDown = 0;      // flights that go up and down more than sideways; from the ground the dips are short, so fewer
            for (int i = 0; i < 500; i++)
            {
                var p = new SwayPath(SwayKind.Rocket, 200f, r, high); float x, y, x0 = 9f, x1 = -9f, y0 = 9f, y1 = -9f;
                for (float t = .1f; t < 1.5f; t += .02f) { p.At(t, t * 200f, out x, out y); x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                if (y1 - y0 > x1 - x0) upDown++;
            }
            Ok(upDown > (high ? 150 : 50) && upDown < 350, "some go up and down, some sideways, high " + high + ": " + upDown);
        }
        Ok(mixed > 500, "most change on the way: " + mixed);

        // Coasting before the motor starts: the game's fall with our lift on top
        foreach (float dt in new[] { 1f / 30f, 1f / 120f })
        {
            float vy = 0f, fell = 0f;
            for (float t = 0f; t < .5f - dt / 2f; t += dt) { vy -= 9.81f * dt; vy += M.CoastLift(9.81f, dt); fell -= vy * dt; }
            Ok(fell > .15f && fell < .35f, "a shoulder-launched missile dips a little, not 1.2 m: " + fell);
        }

        // Steady at the end, and a homing missile still hits: the game's own steering with the sway on top, 30 and 120 frames a second.
        Eq(0f, M.Calm(5f), "steady at the target"); Eq(1f, M.Calm(200f), "free far away");
        int hits = 0, shots = 0;
        foreach (float dt in new[] { 1f / 30f, 1f / 120f }) for (int i = 0; i < 200; i++) { shots++; if (Homing(new SwayPath(SwayKind.Homing, 150f, r), dt) < 1.5f) hits++; }
        Ok(hits == shots, "locked missiles hit: " + hits + " of " + shots);

        Console.WriteLine("shot path: " + (run - failed) + "/" + run + " passed");
        return failed;
    }

    // TargetSeekingMissile on its direct path towards a vehicle 300 m ahead: closest distance to it.
    static float Homing(SwayPath p, float dt)
    {
        float[] at = { 0, 0, 0 }, v = { 0, 0, 150f }, goal = { 20f, 5f, 300f }; float best = 999f, flown = 0f, ox = 0f, oy = 0f;
        for (float t = dt; t < 5f; t += dt)
        {
            float dx = goal[0] - at[0], dy = goal[1] - at[1], dz = goal[2] - at[2], d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz), s = Len(v);
            float[] w = { dx / d - .3f * v[0] / s, dy / d - .3f * v[1] / s, dz / d - .3f * v[2] / s }; float l = Len(w);
            float[] c = { w[0] / l * 150f - v[0], w[1] / l * 150f - v[1], w[2] / l * 150f - v[2] }; float cl = Len(c), k = cl > 140f * dt ? 140f * dt / cl : 1f;
            for (int i = 0; i < 3; i++) v[i] += c[i] * k;
            flown += Len(v) * dt; float x, y; p.At(t, flown, out x, out y); float calm = M.Calm(d);
            float[] m = { v[0] * dt + (x - ox) * calm, v[1] * dt + (y - oy) * calm, v[2] * dt }; ox = x; oy = y;
            // closest point of this step to the target
            float mm = m[0] * m[0] + m[1] * m[1] + m[2] * m[2], q = Math.Max(0f, Math.Min(1f, (dx * m[0] + dy * m[1] + dz * m[2]) / mm));
            best = Math.Min(best, Len(new[] { dx - m[0] * q, dy - m[1] * q, dz - m[2] * q }));
            for (int i = 0; i < 3; i++) at[i] += m[i];
            if (at[2] > goal[2] + 5f) break;
        }
        return best;
    }
    static float Len(float[] a) { return (float)Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]); }
}
