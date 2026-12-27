// The squad's mortar (MortarModel.cs): squad size, flight, aiming limits, the camera ride.
using System;
using RavenfieldController;
using M = RavenfieldController.MortarModel;

static class MortarTests
{
    static int run, failed;
    static void Eq(object want, object got, string what) { run++; if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL Mortar " + what + ": want [" + want + "] got [" + got + "]"); } }
    static void Near(float want, float got, float off, string what) { run++; if (!(Math.Abs(want - got) <= off)) { failed++; Console.WriteLine("FAIL Mortar " + what + ": want " + want + " got " + got); } }

    public static int Run()
    {
        Eq(7, M.SquadSize(6), "the full squad gets a mortarman");
        Eq(3, M.SquadSize(3), "a smaller squad stays as chosen");
        Eq(0, M.SquadSize(0), "alone stays alone");
        Eq(9, M.SquadSize(9), "a larger one too");

        const float g = 29.43f;
        foreach (float dy in new[] { -80f, 0f, 60f, 300f })
            foreach (float flat in new[] { 40f, 170f, 300f })
            {
                float up, across, time; M.Solve(flat, dy, g, out up, out across, out time);
                Near(flat, across * time, 0.05f, "lands at " + flat + ", " + dy);
                Near(dy, M.HeightAt(up, g, time), 0.2f, "at the right height, " + flat + ", " + dy);
                Eq(true, up - g * time < 0f, "coming down");
                Eq(true, M.HeightAt(up, g, up / g) >= dy + M.ApexOver - 0.2f, "over the target first");
                // The same steps as the game's projectile, at 60 frames a second.
                float x = 0f, y = 0f, v = up, dt = 1f / 60f;
                for (float t = 0f; t < time; t += dt) { v -= g * dt; y += v * dt; x += across * dt; }
                Near(flat, x, 1.5f, "frame by frame"); Near(dy, y, 5f, "frame by frame, height");
            }

        var ahead = new V2(0f, 120f);
        Near(40f, M.Keep(new V2(10f, 0f), ahead).Length, 0.01f, "not closer than 40 m");
        Near(300f, M.Keep(new V2(400f, 400f), ahead).Length, 0.01f, "not farther than 300 m");
        Eq("100,50", M.Keep(new V2(100f, 50f), ahead).ToString(), "in between as aimed");
        Eq("0,120", M.Keep(new V2(0f, 0f), ahead).ToString(), "on top of the mortar: ahead of it");
        Eq(0, M.Bearing(new V2(0f, 5f)), "north"); Eq(90, M.Bearing(new V2(5f, 0f)), "east"); Eq(315, M.Bearing(new V2(-5f, 5f)), "north west");

        Eq("No shells left", M.SetUp(null, 0f, "", 0), "empty");
        Eq("Pick up the mortar first", M.SetUp("Pick up the mortar first", 0f, "", 5), "nobody has it");
        Eq("TALON-8 has the mortar and is 63 m away", M.SetUp(null, 62.6f, "TALON-8", 5), "the mortarman is far away");
        Eq(null, M.SetUp(null, 12f, "TALON-8", 5), "go ahead");
        Eq(true, M.Danger(300f) > M.Danger(40f) && M.Danger(40f) > M.Blast, "a long shot needs more room, and nobody in the blast is safe");

        // Nick, 27 Dec 06:19 UTC: people 10 feet away weren't hurt, two direct hits left a jeep smoking.
        Eq(1f, M.Force(3.05f), "full force 10 feet away"); Eq(0f, M.Force(M.Blast), "nothing at the edge"); Near(0.5f, M.Force(9f), 0.001f, "half way out");
        Near(100f, M.Damage * M.Force(M.Lethal), 0.1f, "a soldier with full health falls up to here"); Eq(true, M.Lethal > 10f && M.Lethal < M.Blast, "about 10 m");
        Eq(true, M.VehicleDamage(0f, 1000f, false) >= 1000f && M.VehicleDamage(4f, 1000f, false) >= 1000f, "one hit or a close miss destroys a jeep");
        float tank = M.VehicleDamage(0f, 3000f, true); Eq(true, tank < 3000f && 2f * tank >= 3000f, "armor takes two hits");
        Eq(0f, M.VehicleDamage(M.Blast, 1000f, false), "out of the blast");

        var behind = new V3(0f, 2f, -8f);
        var same = M.Orbit(behind, 0f, 0f, 0f); Near(0f, (same - behind).Length, 0.001f, "untouched: the camera's own place");
        var side = M.Orbit(behind, 90f, 0f, 0f); Near(-8f, side.X, 0.001f, "turned right: it stands on the left"); Near(2f, side.Y, 0.001f, "same height");
        foreach (float pitch in new[] { -90f, -30f, 30f, 90f }) Near(behind.Length, M.Orbit(behind, 40f, pitch, 0.5f).Length, 0.001f, "same distance, " + pitch);
        Eq(true, M.Orbit(behind, 0f, 90f, 0f).Z < 0f, "never over the top"); Eq(true, M.Orbit(behind, 0f, -90f, 0f).Y < -5f, "from below in the air");
        Eq(true, M.Orbit(new V3(0f, 15f, -26f), 0f, -90f, 1f).Y > 0f, "not under the ground at the impact");
        Eq(false, M.ImpactOver(2f, 99f), "stays a few seconds"); Eq(true, M.ImpactOver(M.ImpactSeconds, 99f), "then goes back");
        Eq(false, M.ImpactOver(4f, 0.2f), "stays while you look around"); Eq(true, M.ImpactOver(M.ImpactMost, 0f), "but not forever");

        Eq(0f, M.Iris(0f), "closed"); Eq(1f, M.Iris(M.IrisSeconds), "open");
        Near(-1f, M.Round(0f), 0.001f, "the round is at the crate"); Near(1f, M.Round(M.LiftUntil), 0.001f, "over the muzzle"); Near(0f, M.Round(M.DropUntil), 0.001f, "in the tube");
        Eq(true, M.DropUntil < M.FireAt, "in the tube before it fires");
        Eq(0f, M.Settle(M.SettleSeconds), "still chasing"); Eq(1f, M.Settle(0f), "in place at the hit");
        Eq(true, M.ChaseUp(1f) < 0f && M.ChaseUp(-1f) > 0f, "below it on the way up, above it on the way down");
        Eq(false, M.CanSkip(MortarPhase.Drop) || M.CanSkip(MortarPhase.Sight) || M.CanSkip(MortarPhase.Enter), "nothing to skip yet");
        Eq(true, M.CanSkip(MortarPhase.Fly) && M.CanSkip(MortarPhase.Impact) && M.CanSkip(MortarPhase.Back), "the ride can be skipped");

        Eq(true, So01Settings.From(null).Mortar, "default on");
        Eq(false, So01Settings.From(new System.Collections.Generic.Dictionary<string, string> { { M.KOn, "0" } }).Mortar, "off");

        Console.WriteLine("MortarTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
