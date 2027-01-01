// UX-V01c single-player vehicle spawner: the rules, as pure code (Unity-free, tests/run.sh checks them).
// SandboxSpawner.cs reads the game (player, physics probes, map spawners) into these types and acts on the verdicts.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum SpawnKind { Ground, Helicopter, Plane, Boat, Turret }

    // Who may spawn right now (Nick's V01c brief: single-player Battle, alive, on foot; truthful reasons elsewhere.
    // Nick 1 Jan 2027: Spec Ops too, for now, so that he can test things more easily).
    internal class SpawnContext
    {
        public bool InMatch, Coop, Battle, SpecOps, Alive, OnFoot;
        public string ModeName = "";
    }

    // One candidate spot near the player, as measured by the physics probe.
    internal class SpotProbe
    {
        public bool Ground = true;          // every footprint ray found ground
        public float SlopeDeg;              // steepest slope across the footprint
        public float WaterDepth;            // water over the ground at the centre (0 = dry)
        public bool GeometryClear = true;   // nothing solid inside the footprint box above the ground
        public bool ActorsClear = true;     // no soldier or vehicle inside the native avoidance radius
        public bool SkyClear = true;        // open sky above (helicopters)
        public bool InSight = true;         // the player can see the spot (not behind a wall or inside a building)
    }

    // One existing map spawner position (aircraft and boats spawn only there).
    internal class SiteProbe
    {
        public bool Friendly;               // its spawn point belongs to the player's team
        public bool Blocked;                // soldiers or vehicles on it (the native SpawnIsBlocked test)
        public float Distance;
        public string Name = "";
    }

    internal struct SpotCandidate
    {
        public float AngleDeg, Distance;    // around the player's facing: 0 = straight ahead, + = right
        public SpotCandidate(float a, float d) { AngleDeg = a; Distance = d; }
    }

    internal static class VehicleSpawnModel
    {
        public const int MaxUnused = 3, MaxTotal = 10;   // D8 + Nick 14 Dec: living spawner vehicles nobody entered / in total
        public const float GroundSlope = 18f, HeliSlope = 12f;       // degrees
        public const float GroundWater = 0.4f, HeliWater = 0.1f;     // metres of water a spot may have
        public const float MinDistance = 8f, Ring = 24f, Step = 4f;   // first ring, rings span, ring spacing (metres)

        // ---------- eligibility ----------
        // null = allowed. Reasons are what the pause entry and the browser say (first that applies).
        public static string Unavailable(SpawnContext c)
        {
            if (c == null || !c.InMatch) return "Start a match to spawn vehicles";
            if (c.Coop) return "Not available in co-op yet";
            if (!c.Battle && !c.SpecOps) return "Only in Battle and Spec Ops for now" + (string.IsNullOrEmpty(c.ModeName) ? "" : " (this is " + c.ModeName + ")");
            if (!c.Alive) return "Deploy first: you spawn vehicles while alive";
            if (!c.OnFoot) return "Leave your vehicle first";
            return null;
        }

        public static string LimitReason(int unused, int total)
        {
            if (total >= MaxTotal) return "Limit reached: " + MaxTotal + " spawned vehicles are still in the match";
            if (unused >= MaxUnused) return "Limit reached: " + MaxUnused + " spawned vehicles nobody has used yet";
            return null;
        }

        public static string LimitsLine(int unused, int total) =>
            "Spawned " + total + " of " + MaxTotal + " in the match  ·  " + unused + " of " + MaxUnused + " unused";

        // ---------- kinds ----------
        public static SpawnKind KindOf(bool turret, bool helicopter, bool plane, bool watercraft, bool amphibious)
        {
            if (turret) return SpawnKind.Turret;
            if (plane) return SpawnKind.Plane;
            if (helicopter) return SpawnKind.Helicopter;
            if (watercraft && !amphibious) return SpawnKind.Boat;
            return SpawnKind.Ground;   // cars, tanks, amphibious vehicles (they start on land)
        }

        public static string KindUnsupported(SpawnKind k) => k == SpawnKind.Turret ? "Turrets not supported" : null;

        public static bool UsesSites(SpawnKind k) => k == SpawnKind.Plane || k == SpawnKind.Boat;

        // ---------- nearby spots (ground vehicles and helicopters) ----------
        // Rings from just outside the vehicle's own footprint outwards; on each ring straight ahead first, then
        // alternating right/left further round, behind last.
        static readonly float[] Angles = { 0f, 20f, -20f, 40f, -40f, 60f, -60f, 90f, -90f, 120f, -120f, 150f, -150f, 180f };
        public static List<SpotCandidate> Candidates(float footprintRadius)
        {
            var l = new List<SpotCandidate>();
            float first = Math.Max(MinDistance, footprintRadius + 4f);
            for (float d = first; d <= first + Ring + 0.01f; d += Step)
                foreach (var a in Angles) l.Add(new SpotCandidate(a, d));
            return l;
        }

        // null = usable. Otherwise a reason key (see Words).
        public static string Judge(SpawnKind k, bool amphibious, SpotProbe p)
        {
            bool heli = k == SpawnKind.Helicopter;
            if (!p.Ground) return "ground";
            if (p.SlopeDeg > (heli ? HeliSlope : GroundSlope)) return "slope";
            if (p.WaterDepth > (heli ? HeliWater : GroundWater) && !(amphibious && !heli)) return "water";
            if (!p.GeometryClear) return "geometry";
            if (!p.ActorsClear) return "actors";
            if (heli && !p.SkyClear) return "sky";
            if (!p.InSight) return "sight";
            return null;
        }

        static readonly Dictionary<string, string> Words = new Dictionary<string, string>
        {
            { "ground", "no solid ground" }, { "slope", "the ground is too steep" }, { "water", "there is water" },
            { "geometry", "buildings or objects are in the way" }, { "actors", "soldiers or vehicles are in the way" },
            { "sky", "there is no open sky for the rotors" }, { "sight", "the open spots are out of sight" },
        };
        public static string Word(string key) => key != null && Words.TryGetValue(key, out var w) ? w : key ?? "";

        // Every spot failed: say the most common reason (ties: the order of Judge).
        public static string NoSpotReason(SpawnKind k, IEnumerable<string> reasons)
        {
            var order = new[] { "ground", "slope", "water", "geometry", "actors", "sky", "sight" };
            var counts = reasons.Where(r => r != null).GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count());
            string what = k == SpawnKind.Helicopter ? "No clear landing spot near you" : "No clear spot near you";
            if (counts.Count == 0) return what;
            string top = order.Where(counts.ContainsKey).OrderByDescending(r => counts[r]).First();
            return what + ": " + Word(top);
        }

        // ---------- map spawner sites (aircraft, boats) ----------
        // Index of the nearest friendly, unblocked site; -1 and a reason when there is none. anyTeam: Spec Ops gives every
        // point on the map to the defenders, so there the nearest free site counts whoever holds it.
        public static int PickSite(SpawnKind k, IList<SiteProbe> sites, bool anyTeam, out string reason)
        {
            string place = k == SpawnKind.Plane ? "airfield" : "boat spawn";
            reason = null;
            if (sites == null || sites.Count == 0) { reason = "This map has no " + place; return -1; }
            int best = -1;
            for (int i = 0; i < sites.Count; i++)
            {
                var s = sites[i];
                if ((!s.Friendly && !anyTeam) || s.Blocked) continue;
                if (best < 0 || s.Distance < sites[best].Distance) best = i;
            }
            if (best >= 0) return best;
            if (anyTeam) reason = "Every " + place + " on this map is occupied right now";
            else if (!sites.Any(s => s.Friendly)) reason = "Your team holds no " + place + " right now";
            else reason = "Every " + place + " of your team is occupied right now";
            return -1;
        }

        // ---------- words for the confirmation ----------
        public static string Direction(float angleDeg)
        {
            float a = Math.Abs(angleDeg);
            if (a <= 30f) return "In front of you";
            if (a >= 150f) return "Behind you";
            return angleDeg > 0 ? "To your right" : "To your left";
        }

        public static string Metres(float m) => ((int)Math.Round(m)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " m";

        public static string NearbyWhere(float angleDeg, float distance) => Direction(angleDeg) + ", " + Metres(distance);

        public static string SiteWhere(SpawnKind k, string siteName, float distance, bool friendly)
        {
            string what = (friendly ? "Your team's " : "Enemy ") + (k == SpawnKind.Plane ? "airfield" : "boat spawn");
            return what + (string.IsNullOrEmpty(siteName) ? "" : " at " + siteName) + ", " + Metres(distance);
        }

        public const string Ownership = "Neutral until someone gets in";
        public const string Crew = "Empty: no crew";

        // ---------- lifecycle ----------
        // alive = not destroyed and still in the match; entered = someone (player or bot) has sat in it.
        public static void Count(IEnumerable<KeyValuePair<bool, bool>> aliveEntered, out int unused, out int total)
        {
            unused = 0; total = 0;
            foreach (var x in aliveEntered)
            {
                if (!x.Key) continue;
                total++;
                if (!x.Value) unused++;
            }
        }
    }
}
