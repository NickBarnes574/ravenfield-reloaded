// Vehicle HUD rules (VehicleModel.cs).
using System;
using RavenfieldController;

static class VehicleTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var f = new VehicleFacts { Kind = VehicleKind.Tank, Driver = true, Health = 740f, MaxHealth = 1000f };
        Eq("Driver", VehicleModel.Caption(f), "tank driver");
        Eq("74%", VehicleModel.HealthText(f), "health percent");
        Eq(false, VehicleModel.HealthLow(f), "74 not low");
        f.Health = 2f; Eq("1%", VehicleModel.HealthText(f), "almost dead shows 1%");
        Eq(true, VehicleModel.HealthLow(f), "low");
        f.Health = 0f; Eq("0%", VehicleModel.HealthText(f), "dead");
        f.Health = 1500f; Eq("100%", VehicleModel.HealthText(f), "clamped");
        Eq("100%", VehicleModel.HealthText(new VehicleFacts { MaxHealth = 0f }), "no max");

        Eq("Pilot", VehicleModel.Caption(new VehicleFacts { Kind = VehicleKind.Helicopter, Driver = true }), "pilot");
        Eq("Gunner", VehicleModel.Caption(new VehicleFacts { Kind = VehicleKind.Plane, Armed = true }), "gunner");
        Eq("Passenger", VehicleModel.Caption(new VehicleFacts { Kind = VehicleKind.Boat }), "passenger");
        Eq("Gunner", VehicleModel.Caption(new VehicleFacts { Kind = VehicleKind.Turret, Driver = true, Armed = true }), "turret");
        Eq("Driver", VehicleModel.Caption(new VehicleFacts { Driver = true }), "modded fallback");

        Eq("34 km/h", VehicleModel.SpeedText(9.4f), "m/s to km/h");
        Eq("12 km/h", VehicleModel.SpeedText(-3.3f), "reverse is positive");
        Eq("86 m", VehicleModel.AltitudeText(85.6f), "altitude");
        Eq("0 m", VehicleModel.AltitudeText(-2f), "never negative");
        Eq("+3 m/s", VehicleModel.ClimbText(2.6f), "climb");
        Eq("-2 m/s", VehicleModel.ClimbText(-2.4f), "sink");
        Eq("0 m/s", VehicleModel.ClimbText(0.2f), "level");
        Eq("245°", VehicleModel.HeadingText(245.2f), "heading");
        Eq("005°", VehicleModel.HeadingText(-355f), "heading wraps");
        Eq("000°", VehicleModel.HeadingText(359.7f), "360 is north");


        var l = new string[3]; var v = new string[3];
        Eq(3, VehicleModel.Readouts(new VehicleFacts { Kind = VehicleKind.Helicopter, Speed = 39.4f, Altitude = 86f, Climb = 3f }, l, v), "heli readouts");
        Eq("Speed 142 km/h|Altitude 86 m|Climb +3 m/s", l[0] + " " + v[0] + "|" + l[1] + " " + v[1] + "|" + l[2] + " " + v[2], "heli values");
        Eq(3, VehicleModel.Readouts(new VehicleFacts { Kind = VehicleKind.Plane, Heading = 90f }, l, v), "plane readouts");
        Eq("Heading 090°", l[2] + " " + v[2], "plane heading");
        Eq(1, VehicleModel.Readouts(new VehicleFacts { Kind = VehicleKind.Boat, Speed = 13.3f }, l, v), "ground: speed only");
        Eq("Speed 48 km/h", l[0] + " " + v[0], "boat speed");
        Eq(0, VehicleModel.Readouts(new VehicleFacts { Kind = VehicleKind.Turret }, l, v), "turret: none");
        Eq(0, VehicleModel.Readouts(new VehicleFacts { Kind = VehicleKind.Helicopter }, l, v, false), "minimal: none");
        Eq(0, VehicleModel.Readouts(new VehicleFacts { Kind = VehicleKind.Tank }, l, v, false), "minimal ground: none");

        Eq(true, VehicleModel.EventShown(10f, 11.5f, false), "event shows 2 s");
        Eq(false, VehicleModel.EventShown(10f, 12.5f, false), "event hides after");
        Eq(false, VehicleModel.EventShown(-10000f, 5f, false), "never changed");
        Eq(true, VehicleModel.EventShown(-10000f, 5f, true), "sticky");
        Eq(true, VehicleModel.GearSticky(new VehicleFacts { Kind = VehicleKind.Plane, GearDown = true, Altitude = 10f }), "gear down low sticks");
        Eq(false, VehicleModel.GearSticky(new VehicleFacts { Kind = VehicleKind.Plane, GearDown = true, Altitude = 300f }), "gear down high");
        Eq(false, VehicleModel.GearSticky(new VehicleFacts { Kind = VehicleKind.Plane, Altitude = 10f }), "gear up low");
        Eq("Up", VehicleModel.GearText(new VehicleFacts()), "gear up text");
        Eq("Off", VehicleModel.HoverText(new VehicleFacts()), "hover off text");
        Eq("Missile lock", VehicleModel.Warning(new VehicleFacts { Tracked = true, Locking = true }), "tracked wins");
        Eq("Locking on", VehicleModel.Warning(new VehicleFacts { Locking = true }), "locking");
        Eq(null, VehicleModel.Warning(new VehicleFacts()), "no warning");

        var cm = new VehicleFacts { Kind = VehicleKind.Helicopter, CmReady = true, CmCooldown = 20f };
        Eq("Flares", VehicleModel.CmName(cm), "aircraft flares");
        Eq(null, VehicleModel.WarningHint(new VehicleFacts()), "warning without countermeasures: nothing to press");
        Eq("Ready", VehicleModel.CmState(cm), "ready");
        cm.CmReady = false; cm.CmRatio = 0.4f;
        Eq("12 s", VehicleModel.CmState(cm), "cooldown seconds");
        cm.Countermeasures = true;
        Eq("Flares in 12 s", VehicleModel.WarningHint(cm), "warning while they recharge");
        cm.CmRatio = 0.999f; Eq("1 s", VehicleModel.CmState(cm), "never 0 s while cooling");
        Eq("Smoke", VehicleModel.CmName(new VehicleFacts { Kind = VehicleKind.Tank }), "ground smoke");

        Eq(4, VehicleModel.SeatsShown(new VehicleFacts { SeatCount = 4 }), "seats");
        Eq(8, VehicleModel.SeatsShown(new VehicleFacts { SeatCount = 12 }), "seats capped");
        Eq("+4", VehicleModel.MoreSeats(new VehicleFacts { SeatCount = 12 }), "more seats");
        Eq("", VehicleModel.MoreSeats(new VehicleFacts { SeatCount = 8 }), "no more");

        Console.WriteLine("VehicleTests: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
