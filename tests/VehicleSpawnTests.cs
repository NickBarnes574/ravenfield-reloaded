// UX-V01c: single-player vehicle spawner rules (VehicleSpawnModel.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class VehicleSpawnTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static SpawnContext Ok() => new SpawnContext { InMatch = true, Battle = true, Alive = true, OnFoot = true, ModeName = "Battle" };

    public static int Run()
    {
        // eligibility: first reason that applies, in order
        Eq(null, VehicleSpawnModel.Unavailable(Ok()), "solo Battle, alive, on foot");
        var c = Ok(); c.InMatch = false; Eq("Start a match to spawn vehicles", VehicleSpawnModel.Unavailable(c), "menu");
        c = Ok(); c.Coop = true; c.Battle = false; Eq("Not available in co-op yet", VehicleSpawnModel.Unavailable(c), "co-op wins over mode");
        c = Ok(); c.Battle = false; c.ModeName = "Point Match"; Eq("Only in Battle and Spec Ops for now (this is Point Match)", VehicleSpawnModel.Unavailable(c), "other mode");
        c = Ok(); c.Battle = false; c.SpecOps = true; Eq(null, VehicleSpawnModel.Unavailable(c), "solo Spec Ops");
        c.Coop = true; Eq("Not available in co-op yet", VehicleSpawnModel.Unavailable(c), "co-op Spec Ops");
        c = Ok(); c.Alive = false; c.OnFoot = false; Eq("Deploy first: you spawn vehicles while alive", VehicleSpawnModel.Unavailable(c), "dead");
        c = Ok(); c.OnFoot = false; Eq("Leave your vehicle first", VehicleSpawnModel.Unavailable(c), "seated");
        Eq("Start a match to spawn vehicles", VehicleSpawnModel.Unavailable(null), "no context");

        // limits
        Eq(null, VehicleSpawnModel.LimitReason(2, 9), "under both limits");
        Eq("Limit reached: 3 spawned vehicles nobody has used yet", VehicleSpawnModel.LimitReason(3, 3), "3 unused");
        Eq("Limit reached: 10 spawned vehicles are still in the match", VehicleSpawnModel.LimitReason(0, 10), "10 total, all used");
        Eq("Limit reached: 10 spawned vehicles are still in the match", VehicleSpawnModel.LimitReason(3, 10), "total reported first");
        Eq("Spawned 4 of 10 in the match  ·  1 of 3 unused", VehicleSpawnModel.LimitsLine(1, 4), "limits line");
        int u, t;
        VehicleSpawnModel.Count(new[] { P(true, false), P(true, true), P(false, false), P(true, false), P(false, true) }, out u, out t);
        Eq(3, t, "dead vehicles do not count"); Eq(2, u, "entered vehicles are used");
        VehicleSpawnModel.Count(new KeyValuePair<bool, bool>[0], out u, out t);
        Eq(0, t + u, "empty ledger");

        // kinds
        Eq(SpawnKind.Turret, VehicleSpawnModel.KindOf(true, false, false, false, false), "turret");
        Eq(SpawnKind.Plane, VehicleSpawnModel.KindOf(false, false, true, false, false), "plane");
        Eq(SpawnKind.Helicopter, VehicleSpawnModel.KindOf(false, true, false, false, false), "helicopter");
        Eq(SpawnKind.Boat, VehicleSpawnModel.KindOf(false, false, false, true, false), "boat");
        Eq(SpawnKind.Ground, VehicleSpawnModel.KindOf(false, false, false, true, true), "amphibious starts on land");
        Eq(SpawnKind.Ground, VehicleSpawnModel.KindOf(false, false, false, false, false), "car");
        Eq("Turrets not supported", VehicleSpawnModel.KindUnsupported(SpawnKind.Turret), "turrets unsupported");
        Eq(null, VehicleSpawnModel.KindUnsupported(SpawnKind.Boat), "boats supported");
        Eq(true, VehicleSpawnModel.UsesSites(SpawnKind.Plane) && VehicleSpawnModel.UsesSites(SpawnKind.Boat), "planes and boats use map spawners");
        Eq(false, VehicleSpawnModel.UsesSites(SpawnKind.Helicopter) || VehicleSpawnModel.UsesSites(SpawnKind.Ground), "ground and helicopters spawn nearby");

        // candidates
        var cs = VehicleSpawnModel.Candidates(2f);
        Eq(8f, cs[0].Distance, "small vehicle: first ring at the minimum");
        Eq(0f, cs[0].AngleDeg, "straight ahead first");
        Eq(180f, cs[13].AngleDeg, "behind last on a ring");
        Eq(true, cs.All(x => x.Distance <= 8f + VehicleSpawnModel.Ring + 0.01f), "rings bounded");
        Eq(7, cs.Select(x => x.Distance).Distinct().Count(), "7 rings");
        Eq(24f, VehicleSpawnModel.Candidates(20f)[0].Distance, "huge vehicle starts outside its own footprint");
        Eq(true, cs.Select(x => x.Distance).SequenceEqual(cs.Select(x => x.Distance).OrderBy(d => d)), "near rings first");

        // judging a spot
        Eq(null, VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe()), "clear flat ground");
        Eq("ground", VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe { Ground = false, SlopeDeg = 40 }), "no ground first");
        Eq("slope", VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe { SlopeDeg = 19 }), "too steep for a car");
        Eq(null, VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe { SlopeDeg = 17 }), "car slope ok");
        Eq("slope", VehicleSpawnModel.Judge(SpawnKind.Helicopter, false, new SpotProbe { SlopeDeg = 13 }), "helicopters need flatter ground");
        Eq("water", VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe { WaterDepth = 0.5f }), "car in water");
        Eq(null, VehicleSpawnModel.Judge(SpawnKind.Ground, true, new SpotProbe { WaterDepth = 0.5f }), "amphibious may start in shallow water");
        Eq("water", VehicleSpawnModel.Judge(SpawnKind.Helicopter, true, new SpotProbe { WaterDepth = 0.2f }), "helicopter never in water");
        Eq("geometry", VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe { GeometryClear = false, ActorsClear = false }), "geometry before actors");
        Eq("actors", VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe { ActorsClear = false }), "actors");
        Eq("sky", VehicleSpawnModel.Judge(SpawnKind.Helicopter, false, new SpotProbe { SkyClear = false }), "helicopter under a roof");
        Eq(null, VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe { SkyClear = false }), "cars may park under a roof");
        Eq("sight", VehicleSpawnModel.Judge(SpawnKind.Ground, false, new SpotProbe { InSight = false }), "out of sight");
        Eq("No clear spot near you: the ground is too steep", VehicleSpawnModel.NoSpotReason(SpawnKind.Ground, new[] { "slope", "actors", "slope", null }), "most common reason");
        Eq("No clear landing spot near you: there is no open sky for the rotors", VehicleSpawnModel.NoSpotReason(SpawnKind.Helicopter, new[] { "sky" }), "helicopter wording");
        Eq("No clear spot near you: no solid ground", VehicleSpawnModel.NoSpotReason(SpawnKind.Ground, new[] { "actors", "ground" }), "tie: earlier check wins");
        Eq("No clear spot near you", VehicleSpawnModel.NoSpotReason(SpawnKind.Ground, new string[0]), "no candidates");

        // map spawner sites
        string why;
        Eq(-1, VehicleSpawnModel.PickSite(SpawnKind.Plane, new List<SiteProbe>(), false, out why), "no airfield");
        Eq("This map has no airfield", why, "no airfield reason");
        var sites = new List<SiteProbe>
        {
            new SiteProbe { Friendly = false, Distance = 50 },
            new SiteProbe { Friendly = true, Blocked = true, Distance = 60 },
            new SiteProbe { Friendly = true, Distance = 300 },
            new SiteProbe { Friendly = true, Distance = 200 },
        };
        Eq(3, VehicleSpawnModel.PickSite(SpawnKind.Plane, sites, false, out why), "nearest friendly unblocked");
        Eq(-1, VehicleSpawnModel.PickSite(SpawnKind.Boat, new List<SiteProbe> { new SiteProbe { Friendly = false } }, false, out why), "enemy only");
        Eq("Your team holds no boat spawn right now", why, "enemy only reason");
        Eq(-1, VehicleSpawnModel.PickSite(SpawnKind.Plane, new List<SiteProbe> { new SiteProbe { Friendly = true, Blocked = true } }, false, out why), "all blocked");
        Eq("Every airfield of your team is occupied right now", why, "blocked reason");

        // Spec Ops: the defenders hold every point, so the owner doesn't count
        var held = new List<SiteProbe> { new SiteProbe { Blocked = true, Distance = 10 }, new SiteProbe { Distance = 90 }, new SiteProbe { Distance = 70 } };
        Eq(2, VehicleSpawnModel.PickSite(SpawnKind.Plane, held, true, out why), "Spec Ops: nearest free site of the defenders");
        Eq(-1, VehicleSpawnModel.PickSite(SpawnKind.Boat, new List<SiteProbe> { new SiteProbe { Blocked = true } }, true, out why), "Spec Ops: all blocked");
        Eq("Every boat spawn on this map is occupied right now", why, "Spec Ops blocked reason");
        Eq("Enemy airfield at Airbase, 70 m", VehicleSpawnModel.SiteWhere(SpawnKind.Plane, "Airbase", 70f, false), "Spec Ops airfield where");

        // words
        Eq("In front of you", VehicleSpawnModel.Direction(-25), "front");
        Eq("To your right", VehicleSpawnModel.Direction(90), "right");
        Eq("To your left", VehicleSpawnModel.Direction(-120), "left");
        Eq("Behind you", VehicleSpawnModel.Direction(-180), "behind");
        Eq("In front of you, 18 m", VehicleSpawnModel.NearbyWhere(0, 17.6f), "nearby where");
        Eq("Your team's airfield at Airbase, 240 m", VehicleSpawnModel.SiteWhere(SpawnKind.Plane, "Airbase", 240.2f, true), "airfield where");
        Eq("Your team's boat spawn, 85 m", VehicleSpawnModel.SiteWhere(SpawnKind.Boat, "", 85f, true), "boat where, unnamed");

        Console.WriteLine("VehicleSpawn: " + run + " checks, " + failed + " failed");
        return failed;
    }

    static KeyValuePair<bool, bool> P(bool alive, bool entered) => new KeyValuePair<bool, bool>(alive, entered);
}
