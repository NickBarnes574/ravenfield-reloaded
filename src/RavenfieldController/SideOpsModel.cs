// The two newer optional objectives of Enhanced Spec Ops (Nick 27 Dec 05:32): rescue a downed pilot, and sabotage the
// enemy's air defense radar. The pure part: rules, numbers and texts (no Unity; tests/SideOpsTests.cs). The runtime is
// PilotRescue.cs and RadarSabotage.cs, on top of SideOps.cs.
//
// Rules:
//   - Optional, like the convoy: never in SpecOpsMode.activeObjectives, so they never block victory or the extraction.
//   - One switch each, default On in Enhanced. Standard and Brutal, single player, not on tiny maps, by chance. Standard
//     has at most one of the two in a mission, Brutal may have both.
//   - No timer on either: the pilot holds out until you come, the radar stays where it is.
//   - Pilot: revive him, bring him to the pickup point; a helicopter collects him. If the extraction comes first he
//     leaves with you. He is lost only when he falls again after you got him up.
//   - Radar: a planted charge, rockets or fire support. With it gone the enemy gets no more paratroopers and attack
//     helicopters, and you get a strike.
// Every number is PROVISIONAL.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace RavenfieldController
{
    internal enum PilotState { Waiting, Down, Escort, Boarding, Rescued, Lost }

    // What is known about a place for the wreck or the radar.
    internal class SideSpot
    {
        public float Gap = -1f;            // to the infantry navmesh, -1 = unknown
        public bool SameArea = true;       // on foot from the insertion
        public bool Water, Seen;
        public float Roof;                 // something this far above it
        public float Slope;                // largest height difference around it
        public bool Clear = true;          // room for it
        public float Insertion, Objective, Flag, Player;       // meters to the nearest of each
    }

    internal static class SideOpsModel
    {
        public static readonly float[] PilotChance = { 0f, 0.5f, 0.6f }, RadarChance = { 0f, 0.5f, 0.6f };    // Relaxed none

        // ---------- where ----------
        public const float InsertionClear = 250f, ObjectiveClear = 150f, FlagClear = 60f, PlayerClear = 150f;
        public const float GapMax = 2f, RoofMax = 2f;
        public const float WreckSlope = 2.5f, RadarSlope = 1.2f;
        public const float WreckRing = 6f, RadarRing = 3f;            // the ground is measured this far around the middle

        // ---------- pilot ----------
        public const float FirstMin = 60f, FirstMax = 150f, Retry = 2f, GiveUp = 600f;    // seconds after you take control
        public static readonly int[] Searchers = { 0, 3, 5 };         // enemies on their way to the wreck
        public const float SearchMin = 60f, SearchMax = 110f;
        public const float ContactReach = 4f;                         // only without the revive rule
        public const float FollowGap = 12f, FollowEvery = 6f;
        public const float RideReach = 12f, RideSpeed = 3f;           // he gets in this close to your vehicle, when it is this slow
        public const float PickupMin = 180f, PickupMax = 420f, PickupFlag = 90f;
        public const float CallReach = 120f;                          // the helicopter starts when he is this close to the pickup
        public const float ArriveReach = 25f;                         // there, when no helicopter can come
        public const float BoardReach = 9f, BoardSeconds = 20f, BoardFar = 45f;
        public const float ExfilReach = 40f;

        // ---------- radar ----------
        public static readonly int[] Guards = { 0, 3, 5 };
        public const float RadarNear = 16f, RadarFar = 42f;           // from its flag
        public const float GuardRange = 300f, GuardClear = 120f;      // guards appear when you are this close, but not closer
        public const float RadarHealth = 700f, HeavyShare = 0.5f;     // rifles do nothing, grenades half, anti-tank double
        public const float TankShare = 2f;
        public const float PlantReach = 2.4f, PlantHeight = 2.5f, PlantAngle = 60f, PlantSeconds = 2.5f, FuseSeconds = 20f;
        public const float BlastDamage = 900f, BlastRange = 9f;

        static int D(int density) { return Math.Max(0, Math.Min(2, density)); }
        public static int Of(int[] t, int density) { return t[D(density)]; }
        static string N(float f) { return f.ToString("0", CultureInfo.InvariantCulture); }

        public static string Problem(So01Settings s, bool on, bool tiny, bool coop)
        {
            if (!s.Enhanced) return "Mission is Native";
            if (!on) return "off in Advanced";
            if (coop) return "not available in co-op yet";
            if (s.Density < 1) return "not on Relaxed";
            if (tiny) return "tiny map";
            return null;
        }

        // Which of the two this mission has. Standard: never both, a coin decides.
        public static void Roll(int density, bool pilotOn, bool radarOn, Random rng, out bool pilot, out bool radar)
        {
            double a = rng.NextDouble(), b = rng.NextDouble(), coin = rng.NextDouble();       // always three: one switch never changes the other's luck
            pilot = pilotOn && a < PilotChance[D(density)];
            radar = radarOn && b < RadarChance[D(density)];
            if (pilot && radar && D(density) < 2) { if (coin < 0.5) pilot = false; else radar = false; }
        }

        // Why nothing can stand there, null = good. wreck: also away from flags and from you.
        public static string SpotProblem(SideSpot s, bool wreck)
        {
            if (s.Insertion < InsertionClear) return "too close to the insertion";
            if (s.Objective < ObjectiveClear) return "too close to an objective";
            if (wreck && s.Flag < FlagClear) return "too close to a flag";
            if (s.Player < PlayerClear) return "too close to you";
            if (s.Gap < 0f || s.Gap > GapMax) return "no walkable ground";
            if (!s.SameArea) return "no way on foot";
            if (s.Water) return "water";
            if (s.Roof > RoofMax) return "under a roof";
            if (s.Slope > (wreck ? WreckSlope : RadarSlope)) return "not flat";
            if (!s.Clear) return "no room";
            if (s.Seen) return "in your sight";
            return null;
        }

        // The flag the radar stands at: not an objective, far enough from the insertion, guarded ones first. -1 = none.
        public static List<int> RadarFlags(IList<So01Flag> flags, ICollection<int> guarded, Random rng)
        {
            var good = new List<int>(); var rest = new List<int>();
            foreach (var f in flags)
            {
                if (!f.Active || f.IsScenario || f.DistInsertion < InsertionClear || f.DistScenario < ObjectiveClear || f.NavmeshGap < 0f || f.NavmeshGap > So01ProbeModel.NavmeshTolerance) continue;
                var l = guarded.Contains(f.Index) ? good : rest;
                l.Insert(rng.Next(l.Count + 1), f.Index);
            }
            good.AddRange(rest);
            return good;
        }

        // How many of the wanted soldiers fit under the defender limit.
        public static int Fit(int wanted, int counted, int cap) { return Math.Max(0, Math.Min(wanted, cap - counted)); }

        // ---------- the pilot's day ----------
        // down = he still lies there; near = meters from him to the pickup; aboard = in the pickup or the extraction helicopter.
        public static PilotState Next(PilotState now, bool down, bool gotUp, bool aboard, bool hasPickupFlight, float toPickup, bool flightLanded, bool flightFailed)
        {
            if (now == PilotState.Waiting || now >= PilotState.Rescued) return now;
            if (now == PilotState.Down) return gotUp ? PilotState.Escort : now;
            if (down) return PilotState.Lost;
            if (aboard) return PilotState.Rescued;
            // No helicopter can get him: the pickup itself is safe enough.
            if ((!hasPickupFlight || flightFailed) && toPickup <= ArriveReach) return PilotState.Rescued;
            if (now == PilotState.Escort && flightLanded && toPickup <= BoardFar) return PilotState.Boarding;
            return now;
        }

        public static bool Follows(float distance, float sinceMove) { return distance > FollowGap && sinceMove >= FollowEvery; }

        public static string PilotText(PilotState s, string name, float toPickup, bool flying, bool exfil)
        {
            switch (s)
            {
                case PilotState.Waiting: case PilotState.Down: return "Optional: Rescue " + name + ", downed pilot";
                case PilotState.Escort:
                    if (exfil) return "Optional: Take " + name + " home, he leaves with you";
                    int m = (int)Math.Ceiling(Math.Max(0f, toPickup) / 25f) * 25;          // steps of 25 m: a calm line
                    return "Optional: Bring " + name + " to the pickup, " + (flying ? "helicopter on the way" : m.ToString(CultureInfo.InvariantCulture) + " m to go");
                case PilotState.Boarding: return "Optional: Cover " + name + ", he is getting in";
                case PilotState.Rescued: return "Optional: " + name + " rescued";
                default: return "Optional: " + name + " didn't make it";
            }
        }

        // ---------- radar ----------
        public static bool AtHand(float flat, float height, float angle)
        {
            return flat <= PlantReach && Math.Abs(height) <= PlantHeight && (flat <= 0.8f || angle <= PlantAngle);
        }

        public static string RadarText(bool dead, float fuse, string flag)
        {
            if (dead) return "Optional: Radar at " + flag + " destroyed";
            if (fuse >= 0f) return "Optional: Get away from the radar, " + N((float)Math.Ceiling(fuse)) + " s";
            return "Optional: Destroy the radar at " + flag;
        }

        // What its loss means this mission. air = the enemy could still have sent paratroopers or attack helicopters.
        public static string RadarNews(bool air) { return air ? "Their radar is off the air. No more aircraft for them." : "Their radar is off the air. The sky is ours."; }
    }
}
