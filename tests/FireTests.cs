using System;
using System.Collections.Generic;
using RavenfieldController;

static class FireTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL Fire " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static FireFacts Ready() => new FireFacts { Weapon = "KABAR", Unholstered = true, Ammo = 1, UsesCharge = true, HoldingFire = true, ChargeLeft = -0.1f };

    public static int Run()
    {
        // Sprint latch: click latches, stick centre / aim / trigger release it.
        Eq(true, FireModel.NextSprintLatch(false, true, 1f, false, false), "click latches");
        Eq(true, FireModel.NextSprintLatch(true, false, 1f, false, false), "stays latched while running");
        Eq(false, FireModel.NextSprintLatch(true, false, 0.1f, false, false), "stick centre releases");
        Eq(false, FireModel.NextSprintLatch(true, false, 1f, true, false), "aim releases");
        Eq(false, FireModel.NextSprintLatch(true, false, 1f, false, true), "trigger releases (KABAR report)");
        Eq(false, FireModel.NextSprintLatch(false, true, 1f, false, true), "can't latch while firing");

        Eq(0, FireModel.Blockers(Ready()).Count, "charged launcher fires");
        var f = Ready(); f.Sprinting = true;
        Eq("sprinting", FireModel.Blockers(f)[0], "sprint blocks");
        f = Ready(); f.ChargeLeft = 0.15f;
        Eq("charging (0.15 s left)", FireModel.Blockers(f)[0], "charging");
        f = Ready(); f.HoldingFire = false;
        Eq("charge not started", FireModel.Blockers(f)[0], "charge not started");
        f = Ready(); f.FiredThisTrigger = true;
        Eq(true, FireModel.Blockers(f)[0].StartsWith("semi-auto"), "semi-auto needs a fresh pull");
        f = Ready(); f.Auto = true; f.FiredThisTrigger = true;
        Eq(0, FireModel.Blockers(f).Count, "full auto keeps firing");
        f = Ready(); f.Ammo = 0; f.Reloading = true;
        Eq("reloading, no loaded ammo", string.Join(", ", FireModel.Blockers(f).ToArray()), "reload order");
        f = Ready(); f.Ammo = -1;
        Eq(0, FireModel.Blockers(f).Count, "unlimited ammo");
        f = Ready(); f.HasTracker = true; f.TrackerCanFire = false;
        Eq("needs a lock-on", FireModel.Blockers(f)[0], "lock-on");
        Eq("'KABAR' held 1.2 s, ammo 1: nothing blocks it", FireModel.Describe(Ready(), 1.2f), "describe");

        Console.WriteLine("Fire: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
