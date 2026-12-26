// Lucide Tactical 2.0 mapping and vehicle reticle rules (TacticalArtModel.cs). Run: ./tests/run.sh
using System;
using System.Linq;
using RavenfieldController;

static class TacticalArtTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL tactical-art " + what + ": want " + want + ", got " + got); }
    }

    static WeaponArtFacts W(string proj, bool tracker = false, bool air = false, float speed = 300f, float gravity = 1f, bool inherit = false, bool bombCam = false)
    {
        string[] chain = proj == null ? new string[0]
            : proj == "TargetSeekingMissile" ? new[] { proj, "Rocket", "ExplodingProjectile", "Projectile" }
            : proj == "WireGuidedMissile" ? new[] { proj, "Rocket", "ExplodingProjectile", "Projectile" }
            : proj == "Rocket" ? new[] { "Rocket", "ExplodingProjectile", "Projectile" }
            : proj == "ExplodingProjectile" ? new[] { "ExplodingProjectile", "Projectile" } : new[] { proj };
        return new WeaponArtFacts { ProjectileTypes = chain, HasTracker = tracker, Aircraft = air, Speed = speed, Gravity = gravity, InheritVelocity = inherit, BombCamera = bombCam };
    }

    public static int Run()
    {
        // Stable preset / vehicle category ids resolve to library art; everything else passes through.
        Eq("tactical.role-assault", TacticalArt.Resolve("loadout.assault"), "assault preset");
        Eq("tactical.role-scout", TacticalArt.Resolve("loadout.scout"), "scout = binoculars");
        Eq("tactical.map-reconnaissance", TacticalArt.Resolve("loadout.recon"), "recon = NATO recon symbol");
        Eq("tactical.role-anti-armor", TacticalArt.Resolve("loadout.anti_tank"), "anti tank");
        Eq("tactical.vehicle-main-battle-tank", TacticalArt.Resolve("loadout.crewman"), "crewman: no crew role in 2.0, tank");
        Eq("star", TacticalArt.Resolve("loadout.custom"), "custom: Lucide star (library gap)");
        Eq("tactical.vehicle-jeep", TacticalArt.Resolve("vehicle.transport"), "light vehicle");
        Eq("tactical.vehicle-fighter", TacticalArt.Resolve("vehicle.attack_plane"), "plane");
        Eq("tactical.map-unknown-contact", TacticalArt.Resolve("vehicle.other"), "other vehicle");
        Eq("search", TacticalArt.Resolve("search"), "interface ids unchanged");
        Eq("loadout.laser_shark", TacticalArt.Resolve("loadout.laser_shark"), "unknown id unchanged (Icons then misses it)");
        Eq(null, TacticalArt.Resolve(null), "null");
        Eq(true, TacticalIcons.LoadoutIds.Concat(TacticalIcons.VehicleIds).All(id => TacticalArt.Resolve(id) != id), "every registry id has art");
        Eq(TacticalIcons.LoadoutIds.Length, TacticalIcons.LoadoutIds.Select(TacticalArt.Resolve).Distinct().Count(), "preset icons stay distinct");
        Eq(TacticalIcons.VehicleIds.Length, TacticalIcons.VehicleIds.Select(TacticalArt.Resolve).Distinct().Count(), "vehicle categories stay distinct");

        Eq("tactical.backing.map-waypoint", TacticalArt.Backing("tactical.map-waypoint"), "backing id");
        Eq(null, TacticalArt.Backing("search"), "no backing for interface icons");
        Eq(null, TacticalArt.Backing("tactical.backing.map-waypoint"), "no backing of a backing");
        Eq("tactical.vehicle-apc-large", TacticalArt.Large("vehicle.apc_ifv"), "browser silhouette");
        Eq(null, TacticalArt.Large("vehicle.other"), "no silhouette for other");
        Eq(null, TacticalArt.Large("loadout.medic"), "no silhouette for presets");

        Eq("marker-enemy", TacticalArt.MarkerArt(MarkerKind.EnemySoldier), "enemy soldier marker");
        Eq("map-enemy-unit", TacticalArt.MarkerArt(MarkerKind.EnemyVehicle), "enemy vehicle marker");
        Eq("vehicle-apc", TacticalArt.VehicleArt(VehCategory.Armored, true, "Apc", "Tank"), "made for beats the slot");
        Eq("vehicle-main-battle-tank", TacticalArt.VehicleArt(VehCategory.Armored, true, null, "Tank"), "slot when not known");
        Eq("vehicle-attack-helicopter", TacticalArt.VehicleArt(VehCategory.Helicopter, true, "Jeep", "Quad"), "names that contradict the class are skipped");
        Eq("vehicle-transport-helicopter", TacticalArt.VehicleArt(VehCategory.Helicopter, false, null, null), "unarmed helicopter");
        Eq("vehicle-bomber", TacticalArt.VehicleArt(VehCategory.Plane, true, "BomberPlane", null), "bomber");
        Eq("vehicle-emplacement", TacticalArt.VehicleArt(VehCategory.Emplacement, true, null, null), "turret");
        Eq("vehicle-armed-jeep", TacticalArt.VehicleArt(VehCategory.Light, true, null, null), "car with a gun");
        Eq("vehicle-landing-craft", TacticalArt.VehicleArt(VehCategory.Boat, false, "Rhib", null), "small boat");
        var names = new[] { "Jeep", "JeepMachineGun", "Quad", "Tank", "Apc", "AttackHelicopter", "TransportHelicopter", "AttackPlane", "BomberPlane", "AttackBoat", "Rhib" };
        foreach (var c in (VehCategory[])Enum.GetValues(typeof(VehCategory)))
            foreach (var n in names.Concat(new string[] { null }))
                Eq(true, System.IO.File.Exists("assets/icons/tactical/" + TacticalArt.VehicleArt(c, false, n, null) + ".png"), "art file for " + c + " " + n);
        foreach (var n in new[] { TacticalArt.EnemySoldier, TacticalArt.Drone, TacticalArt.Mine })
            Eq(true, System.IO.File.Exists("assets/icons/tactical/" + n + ".png") && System.IO.File.Exists("assets/icons/tactical/backing/" + n + ".png"), "art file " + n);
        Eq("map-friendly-unit", TacticalArt.MarkerArt(MarkerKind.FriendlyVehicle), "friendly vehicle marker");
        Eq("map-waypoint", TacticalArt.MarkerArt(MarkerKind.Spot), "spot marker");
        Eq("command-capture", TacticalArt.OrderArt(TacOrder.Capture), "capture order");
        Eq("command-board-vehicle", TacticalArt.OrderArt(TacOrder.Board), "board order");
        Eq("command-move", TacticalArt.OrderArt(TacOrder.MoveHere), "move order");

        // Weapon kinds.
        Eq(VehicleWeaponKind.Gun, TacticalArt.Classify(W("Projectile")), "bullets");
        Eq(VehicleWeaponKind.Gun, TacticalArt.Classify(W("ExplodingProjectile")), "tank shell");
        Eq(VehicleWeaponKind.Gun, TacticalArt.Classify(W(null)), "no projectile (raycast)");
        Eq(VehicleWeaponKind.Gun, TacticalArt.Classify(null), "no facts");
        Eq(VehicleWeaponKind.Rocket, TacticalArt.Classify(W("Rocket", air: true)), "rocket pods");
        Eq(VehicleWeaponKind.Missile, TacticalArt.Classify(W("TargetSeekingMissile")), "seeking missile");
        Eq(VehicleWeaponKind.Missile, TacticalArt.Classify(W("WireGuidedMissile")), "wire guided");
        Eq(VehicleWeaponKind.Missile, TacticalArt.Classify(W("Rocket", tracker: true)), "lock-on launcher");
        Eq(VehicleWeaponKind.Bomb, TacticalArt.Classify(W("ExplodingProjectile", air: true, speed: 5f, inherit: true)), "dropped bomb");
        Eq(VehicleWeaponKind.Bomb, TacticalArt.Classify(W("ExplodingProjectile", bombCam: true)), "bomb sight");
        Eq(VehicleWeaponKind.Gun, TacticalArt.Classify(W("ExplodingProjectile", air: false, speed: 5f, inherit: true)), "slow ground mortar-ish round stays gun");
        Eq(VehicleWeaponKind.Gun, TacticalArt.Classify(W("ExplodingProjectile", air: true, speed: 5f, gravity: 0f, inherit: true)), "no gravity is no bomb");

        Eq("reticle-gun", TacticalArt.ReticleArt(VehicleWeaponKind.Gun, false), "gun");
        Eq("reticle-rocket-zoom", TacticalArt.ReticleArt(VehicleWeaponKind.Rocket, true), "rocket zoomed");
        Eq("reticle-missile", TacticalArt.ReticleArt(VehicleWeaponKind.Missile, false), "missile");
        Eq("reticle-bomb-zoom", TacticalArt.ReticleArt(VehicleWeaponKind.Bomb, true), "bomb zoomed");

        // Third-person unzoomed toggle (Nick 15 Dec).
        Eq(true, TacticalArt.ShowWeaponReticle(false, true), "unzoomed, setting on");
        Eq(false, TacticalArt.ShowWeaponReticle(false, false), "unzoomed, setting off: hidden");
        Eq(true, TacticalArt.ShowWeaponReticle(true, false), "zoomed always shows");
        Eq(false, TacticalArt.Zoomed(0.49f), "blend under half = unzoomed");
        Eq(true, TacticalArt.Zoomed(0.5f), "half = zoomed");

        // 1:1 at 1080p, whole even pixels.
        Eq(128f, TacticalArt.ReticlePixels(1080f, 1f), "1080p size 1");
        Eq(170f, TacticalArt.ReticlePixels(1440f, 1f), "1440p (170.7 -> 170)");
        Eq(94f, TacticalArt.ReticlePixels(800f, 1f), "800 high (94.8 -> 94)");
        Eq(32f, TacticalArt.ReticlePixels(400f, 0.2f), "floor 32");

        // Bomb fall (game motion: v += g dt, p += v dt; closed form here) and the game's flat-ground landing time.
        float x, y, z;
        BombFall.At(0f, 300f, 0f, 80f, 0f, 0f, -9.81f, 2f, out x, out y, out z);
        Eq(160f, x, "carries forward with the aircraft");
        Eq(true, Math.Abs(y - (300f - 19.62f)) < 1e-3f, "falls 0.5 g t^2");
        float tl = BombFall.FlatLandTime(0f, -9.81f, 300f);
        Eq(true, Math.Abs(tl - 7.8204f) < 1e-3f, "300 m level drop lands after 7.82 s (" + tl + ")");
        BombFall.At(0f, 300f, 0f, 80f, 0f, 0f, -9.81f, tl, out x, out y, out z);
        Eq(true, Math.Abs(y) < 1e-2f && Math.Abs(x - 625.6f) < 0.1f, "lands 626 m ahead at 80 m/s (" + x + ", " + y + ")");
        Eq(true, BombFall.FlatLandTime(-20f, -9.81f, 300f) < tl, "diving drop lands sooner");
        Eq(true, BombFall.FlatLandTime(20f, -9.81f, 300f) > tl, "climbing drop lands later");
        Eq(-1f, BombFall.FlatLandTime(0f, 0f, 300f), "no gravity never lands");
        Eq(0.5f, BombFall.WaterCross(10f, -10f, 0f), "crosses water halfway");
        Eq(-1f, BombFall.WaterCross(10f, 5f, 0f), "stays above water");
        Eq(-1f, BombFall.WaterCross(-1f, -5f, 0f), "already under water");
        Eq(0f, BombFall.CameraBlend(0f), "no zoom, no turn");
        Eq(1f, BombFall.CameraBlend(1f), "full zoom looks at the point");
        Eq(0.5f, BombFall.CameraBlend(0.5f), "half way eased");
        Eq(true, BombFall.MaxTime / BombFall.Step <= 300f, "at most 300 raycasts a frame");

        Console.WriteLine("TacticalArt: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
