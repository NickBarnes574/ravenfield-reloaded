using System;
using System.Collections.Generic;
using RavenfieldController;

static class SeatCapsTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL SeatCaps " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static readonly MountedInfo Horn = new MountedInfo(true, false, false);
    static readonly MountedInfo Gun = new MountedInfo(false, false, true);
    static readonly MountedInfo PlainGun = new MountedInfo(false, true, true);
    static readonly MountedInfo PlainNoProjectile = new MountedInfo(false, true, false);
    static readonly MountedInfo Special = new MountedInfo(false, false, false);   // subclass with its own Shoot (e.g. a beam)

    public static int Run()
    {
        Eq(false, SeatCapsModel.Offensive(Horn), "horn");
        Eq(true, SeatCapsModel.Offensive(Gun), "gun");
        Eq(true, SeatCapsModel.Offensive(PlainGun), "plain gun");
        Eq(false, SeatCapsModel.Offensive(PlainNoProjectile), "workshop horn fallback");
        Eq(true, SeatCapsModel.Offensive(Special), "subclass without projectile still a weapon");

        // Unarmed car driver: horn only.
        var car = SeatCapsModel.Build(new SeatCapsFacts { Seated = true, Driver = true, Mounted = new[] { Horn }, ActiveMounted = 0 });
        Eq(false, car.HasWeapon, "car no weapon");
        Eq(false, car.MountedReticle, "car no reticle");
        Eq(false, car.CanSelectWeapon, "car no strip");
        Eq(true, car.HornOnly, "car horn only");
        Eq(false, car.Aircraft, "car not aircraft");

        // Passenger: nothing.
        var pas = SeatCapsModel.Build(new SeatCapsFacts { Seated = true });
        Eq(false, pas.HasWeapon, "passenger");
        Eq(false, pas.HornOnly, "passenger no horn");

        // Passenger with own gun (FreelookArmed).
        var arm = SeatCapsModel.Build(new SeatCapsFacts { Seated = true, PersonalWeaponSeat = true, HasPersonalWeapon = true });
        Eq(true, arm.HasWeapon, "own gun");
        Eq(false, arm.MountedReticle, "own gun uses on-foot crosshair");
        Eq(false, SeatCapsModel.Build(new SeatCapsFacts { Seated = true, PersonalWeaponSeat = true }).HasWeapon, "armed seat, no gun held");

        // Gunner with two guns.
        var tank = SeatCapsModel.Build(new SeatCapsFacts { Seated = true, Mounted = new[] { Gun, Gun }, ActiveMounted = 1 });
        Eq(true, tank.HasWeapon, "gunner");
        Eq(true, tank.MountedReticle, "gunner reticle");
        Eq(true, tank.CanSelectWeapon, "gunner strip");
        Eq(2, tank.OffensiveCount, "gunner count");

        // Armed jeep driver: horn + a gun; active horn = no reticle, but a gun to switch to.
        var jeep = SeatCapsModel.Build(new SeatCapsFacts { Seated = true, Driver = true, Mounted = new[] { Horn, Gun }, ActiveMounted = 0 });
        Eq(false, jeep.ActiveOffensive, "jeep horn active");
        Eq(false, jeep.HasWeapon, "jeep horn active: no panel");
        Eq(false, jeep.CanSelectWeapon, "jeep one real gun: no strip");
        Eq(false, jeep.HornOnly, "jeep not horn only");
        jeep = SeatCapsModel.Build(new SeatCapsFacts { Seated = true, Driver = true, Mounted = new[] { Horn, Gun }, ActiveMounted = 1 });
        Eq(true, jeep.MountedReticle, "jeep gun active");
        Eq(1, SeatCapsModel.OffensiveSlots(new[] { Horn, Gun }).Length, "slots skip horn");
        Eq(1, SeatCapsModel.OffensiveSlots(new[] { Horn, Gun })[0], "slot index");
        Eq(0, SeatCapsModel.OffensiveSlots(null).Length, "slots null");

        // Own gun is not used when the seat has a real mounted gun.
        Eq(false, SeatCapsModel.Build(new SeatCapsFacts { Seated = true, PersonalWeaponSeat = true, HasPersonalWeapon = true, Mounted = new[] { Gun }, ActiveMounted = 0 }).PersonalWeapon, "mounted wins");

        // Helicopters.
        var heliU = SeatCapsModel.Build(new SeatCapsFacts { Seated = true, Driver = true, Helicopter = true });
        Eq(false, heliU.HasWeapon, "unarmed heli pilot");
        Eq(true, heliU.Aircraft, "heli aircraft");
        var heliA = SeatCapsModel.Build(new SeatCapsFacts { Seated = true, Driver = true, Helicopter = true, VehicleHasCountermeasures = true, Mounted = new[] { Gun }, ActiveMounted = 0 });
        Eq(true, heliA.MountedReticle, "armed heli pilot");
        Eq(true, heliA.Countermeasures, "pilot flares");
        Eq(false, SeatCapsModel.Build(new SeatCapsFacts { Seated = true, Helicopter = true, VehicleHasCountermeasures = true }).Countermeasures, "flares driver only");

        // Bad active index.
        Eq(false, SeatCapsModel.Build(new SeatCapsFacts { Seated = true, Mounted = new[] { Gun }, ActiveMounted = 3 }).ActiveOffensive, "bad index");
        Eq(false, SeatCapsModel.Build(new SeatCapsFacts()).Seated, "on foot");
        Eq(false, SeatCapsModel.Build(null).Seated, "null");

        // Ammo.
        Eq(false, SeatCapsModel.ShowAmmo(-1, true), "infinite both");
        Eq(true, SeatCapsModel.ShowAmmo(-1, false), "infinite mag, reserve");
        Eq(true, SeatCapsModel.ShowAmmo(30, true), "mag, infinite reserve");

        Console.WriteLine("SeatCaps: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
