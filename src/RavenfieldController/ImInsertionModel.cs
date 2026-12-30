// IM-05a helicopter insertion: the rules, Unity-free so tests/run.sh can check them. ImInsertion.cs reads the game and flies.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal class ImZone
    {
        public float Objective, Flag, Native;      // metres to the nearest objective flag, to the nearest flag, to the game's own start
        public bool Water, Flat = true, Clear = true, Walkable = true;
    }

    internal class ImSeat { public bool Driver, Gun, Enclosed; }

    internal static class ImInsertionModel
    {
        public const string Key = "x:im05.insertion";
        public const int OnFoot = 0, Helicopter = 1, Parachute = 2, Automatic = 3, Vehicle = 4;    // the saved values: only add at the end
        public static readonly string[] Methods = { "On foot", "Helicopter", "Parachute", "Automatic", "Vehicle" };
        public static readonly int[] Order = { OnFoot, Helicopter, Parachute, Vehicle, Automatic };     // as listed on the Match screen
        public static readonly string[] About =
        {
            "You start on the ground, as in the game's own mission",
            "Your squad flies in and lands near the objectives. You can skip the flight. Without a safe landing zone you start on foot",
            "Your squad jumps from a plane and you steer your own parachute. Without a safe landing zone you start on foot",
            "Helicopter, parachute or vehicle, whatever the map allows. Without any of them you start on foot",
            "Your squad is driven in and gets out near the objectives. You can skip the drive. Without a road you start on foot",
        };
        // One line each for the deploy menu, and why a way in is closed.
        public static readonly string[] Short = { "Start away from the enemy", "Your squad flies in and lands", "Jump and steer your canopy", "", "Your squad drives in by road" };
        public static readonly int[] Offered = { OnFoot, Vehicle, Helicopter, Parachute };
        public const float EnemyClear = 60f, MineClear = 35f;      // metres around the start point, checked again before you deploy
        public static string EnemyNear(int method) { return method == Vehicle ? "Enemies where you get out" : "Enemies at the landing zone"; }
        public static string MinesNear(int method) { return method == Vehicle ? "Mines where you get out" : "Mines at the landing zone"; }
        public static string NoWay(int method) { return method == Vehicle ? "No road in from here" : method == Parachute ? "No open place to jump to" : "No safe landing zone here"; }
        public static int Read(string v) { int i; return int.TryParse(v, out i) && i >= 0 && i < Methods.Length ? i : OnFoot; }
        // What this mission uses. roll: 0 to 1.
        public static int Resolve(int setting, bool zone, bool plane, bool road, double roll, int last = OnFoot)
        {
            if (setting != Automatic) return setting;
            var l = new List<int>();
            if (zone) l.Add(Helicopter);
            if (zone && plane) l.Add(Parachute);
            if (road) l.Add(Vehicle);
            if (l.Count > 1) l.Remove(last);             // never the same way twice in a row
            return l.Count == 0 ? OnFoot : l[Math.Min(l.Count - 1, (int)(roll * l.Count))];
        }

        // ---------- drive-in (IM-05b) ----------
        public const int DriveStops = 6, DrivePaths = 24, DriveHeadings = 8, MaxCars = 3;
        public const long DriveSearchMs = 1500;
        public static readonly float[] DriveRadii = { 350f, 250f, 450f, 180f, 130f };      // the short ones for small maps (Island, Coastline)
        public const float RoadSnap = 40f, StopsApart = 45f, CarGap = 14f;
        public const float RoadMin = 120f, RoadMax = 900f, PassFlag = 60f, PassObjective = 120f;
        public const float UnloadLimit = 9f, StandSpeed = 2f;

        // Which vehicle, and how many of it. passengers: seats without the driver's. The fewest vehicles, then the smallest fit. -1 = none.
        public static int Cars(IList<int> passengers, int people, out int count)
        {
            for (count = 1; count <= MaxCars; count++)
            {
                int n = count;
                var fit = Enumerable.Range(0, passengers.Count).Where(i => passengers[i] * n >= people).OrderBy(i => passengers[i]).ToList();
                if (fit.Count > 0) return fit[0];
            }
            count = 0;
            return -1;
        }
        // Vehicle and passenger number for each person, you first.
        public static List<int[]> Fill(int perCar, int people) { return Enumerable.Range(0, people).Select(i => new[] { i / perCar, i % perCar }).ToList(); }

        // null = a road worth driving: long enough to be a ride, not past anyone's front door.
        public static string RoadProblem(IList<float[]> way, IList<float[]> flags, IList<float[]> objectives, float passFlag = PassFlag, float passObjective = PassObjective)
        {
            if (way == null || way.Count < 2) return "no road";
            float l = So08ConvoyModel.Length(way);
            if (l < RoadMin) return "too short";
            if (l > RoadMax) return "a long detour";
            for (float a = 0f; a <= l; a += 10f)
            {
                float[] p, d; So08ConvoyModel.At(way, a, out p, out d);
                if (flags.Any(f => Flat(f, p) < passFlag) || objectives.Any(o => Flat(o, p) < passObjective)) return "it passes a flag";
            }
            return null;
        }
        static float Flat(float[] a, float[] b) { float x = a[0] - b[0], z = a[2] - b[2]; return (float)Math.Sqrt(x * x + z * z); }

        public static bool Arrived(float flat, float speed) { return flat < 10f || (flat < 30f && speed < 1f); }
        public static string DriveGiveUp(float t, float sinceProgress, float length)
        {
            if (sinceProgress > 15f) return "stuck on the road";
            if (t > 30f + length / 3f) return "too slow";
            return null;
        }
        public static bool CarGone(float distance, float t, bool seen) { return distance > 300f || (!seen && (distance > 120f || t > 45f)) || t > 150f; }

        // ---------- parachute (IM-05b) ----------
        // The plane is the one of the game's Skirmish mode. It has no seats: it is shown for its approach, then the jump begins in the air.
        public const float PlaneHeight = 100f, PlaneSeconds = 10f, PlaneFade = 0.6f, PlaneSpeed = 100f, PlaneFlight = 30f;     // native: over the middle 10 s after it appears
        public const float PlaneTrack = 400f, OverHill = 40f, HigherMax = 100f;
        public const float BlackBefore = 1.4f;                             // fade, then the squad is created and boards, before the plane is over the zone
        public const float OpenAfter = 1.2f;                               // your canopy opens by itself, sooner with A / Space
// One after another out of the plane: a step apart in the air, a bit closer on the ground, in a line ahead of you.
        public const float StickStep = 12f, LaneStep = 7f, DoorDrop = 2f;
        public const float PushYou = 10f, PushSquad = 130f;                // native: how hard Skirmish throws you and the others out
        public static float ExitAt(int place) { return place * StickStep / PlaneSpeed; }
        // A place without good ground below weighs more than any hill.
        public static float TrackCost(int badPlaces, float highest) { return badPlaces * 1000f + highest; }
        // Your canopy: opens once; again only when it was cut far above the ground.
        public static bool Open(bool openedBefore, float up) { return up > (openedBefore ? 8f : 2f); }
        public const float FallSpeed = 13f;                                // native parachute
        public const float OffWalkable = 4f, SquadSpread = 70f;

        // How much higher than native the plane flies, so that it does not go through a hill beside the zone.
        public static float Higher(float highest, float zoneY) { return Math.Max(0f, Math.Min(HigherMax, highest + OverHill - zoneY - PlaneHeight)); }
        // Down at the latest: the way down plus a hillside below the zone.
        public static float DescentLimit(float height) { return height / FallSpeed + 15f; }
        // Why someone is moved to the zone after the jump, null = fine where he is. gap: metres to walkable ground, negative = none.
        public static string BadLanding(bool airborne, bool water, float gap, bool reachable, float fromYou)
        {
            if (airborne) return "still in the air";
            if (water) return "in water";
            if (gap < 0f || gap > OffWalkable) return "off the walkable ground";
            if (!reachable) return "no way on foot from there";
            if (fromYou > SquadSpread) return "too far from you";
            return null;
        }

        // ---------- landing zone ----------
        public const float ObjectiveClear = 150f;   // as So01ProbeModel.InsertionClear: no garrison may stand this close to the start
        public const float FlagClear = 100f;        // other flags may have a garrison later
        public const float SearchRadius = 160f, SearchStep = 14f;   // our own search around the game's start when no known zone fits

        // On small maps nothing keeps those distances, while the game itself starts you closer (65 m from a flag on Coastline). Then a
        // way in may be as close as the game's own start, down to these.
        public const float ObjectiveFloor = 90f, FlagFloor = 50f;
        public static float Relaxed(float native, float rule, float floor) { return Math.Min(rule, Math.Max(floor, native)); }

        // The cheap checks first; the caller fills in the expensive ones only for zones that pass these.
        public static string DistanceProblem(ImZone z, float goal = ObjectiveClear, float flag = FlagClear)
        {
            if (z.Objective < goal) return "too close to an objective";
            if (z.Flag < flag) return "too close to a flag";
            return null;
        }
        public static string ZoneProblem(ImZone z, float goal = ObjectiveClear, float flag = FlagClear, bool drop = false)      // drop: for parachutes a slope will do
        {
            var d = DistanceProblem(z, goal, flag);
            if (d != null) return d;
            if (z.Water) return "in water";
            if (!z.Walkable) return "no way on foot from there";
            if (!z.Flat && !drop) return "not flat";
            if (!z.Clear) return "blocked from above";
            return null;
        }

        // The game's own rule for the distance to the nearest objective (SpecOpsMode.GetOptimizedDistanceScore 200, 300),
        // then the zone nearest to where the game would have started you.
        public static float ZoneScore(ImZone z)
        {
            return Clamp01((z.Objective - 100f) / 100f) - Clamp01((z.Objective - 300f) / 2700f) + 0.2f * Clamp01(z.Flag / 200f) - z.Native / 2000f;
        }
        // 0.85.20.48: the best zone alone meant the same landing on every mission. Now one of up to four about as good ones.
        public const int Choices = 4;
        public const float ScoreSlack = 0.12f, Apart = 60f;
        public static bool AlsoGood(float best, float score, float nearestChosen) { return score >= best - ScoreSlack && nearestChosen >= Apart; }
        static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }

        // Points around the game's start, nearest first.
        public static List<float[]> SearchPoints()
        {
            var l = new List<float[]> { new[] { 0f, 0f } };
            for (float r = SearchStep; r <= SearchRadius; r += SearchStep)
            {
                int n = Math.Max(6, (int)(2 * Math.PI * r / SearchStep));
                for (int i = 0; i < n; i++) { double a = 2 * Math.PI * i / n; l.Add(new[] { (float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r) }); }
            }
            return l;
        }

        // ---------- route ----------
        // IM-01: 4 of 20 flights stopped at a hillside, because the game's altitude rule only looks along slanted lines.
        // Here the ground is measured straight down along the whole route.
        public const float StartDistance = 650f, SampleStep = 10f, SideStep = 20f, OverGround = 40f, MinLimit = 60f, Margin = 20f;
        public const float ApproachZone = 375f;      // from here the pilot follows the ground (300 m plus 3 s of flight)
        public const int Headings = 24;

        // heights: the highest ground at each step from the landing zone outward, in world metres.
        public static float RouteLimit(IList<float> heights, float zoneY) { return Math.Max(zoneY + MinLimit, heights.Max() + OverGround); }
        // Lower is better: little climbing, and above all no hill close to the landing zone.
        public static float RouteCost(IList<float> heights, float zoneY)
        {
            int near = Math.Min(heights.Count, (int)(ApproachZone / SampleStep));
            return RouteLimit(heights, zoneY) - zoneY + 2f * Math.Max(0f, heights.Take(near).Max() - zoneY - 10f);
        }
        // Height the pilot is told to keep above the ground below him, so that he stays over the route's limit.
        public static float HoldHeight(float limit, float ground) { return Math.Max(80f, limit + Margin - ground); }

        // ---------- seats ----------
        // Seat numbers for the squad, you first: open passenger seats, closed ones, then guns nobody mans. null = too small.
        public static List<int> Seats(IList<ImSeat> seats, int people)
        {
            var l = Enumerable.Range(0, seats.Count).Where(i => !seats[i].Driver).OrderBy(i => seats[i].Gun ? 2 : seats[i].Enclosed ? 1 : 0).Take(people).ToList();
            return l.Count == people ? l : null;
        }

        // ---------- flight ----------
        public const float Approach = 300f, Land = 40f, LookAhead = 3f;    // as the extraction helicopter
        public const float LandingSeconds = 45f, TotalSeconds = 110f;      // IM-01: about 26 s from the landing order to the ground, 50 s in all from 900 m
        public const float StuckSeconds = 12f, StuckMetres = 15f;
        public const float SkipAfter = 1.5f;                               // the press that deployed you doesn't also skip

        // Why the flight is given up (then everyone is put down at the landing zone), null = go on.
        public static string GiveUp(float t, float landAt, float sinceProgress)
        {
            if (landAt >= 0f && t - landAt > LandingSeconds) return "no touchdown " + (int)LandingSeconds + " s after the landing order";
            if (landAt < 0f && sinceProgress > StuckSeconds) return "stuck on the way in";
            if (t > TotalSeconds) return "no landing in " + (int)TotalSeconds + " s";
            return null;
        }

        // ---------- getting out ----------
        public const float SquadOutStep = 0.35f, PlayerOutAfter = 3f, ProtectAfter = 1f;
        public const float OffSpot = 30f, OffHeight = 4f;                  // farther from the zone than this: put down properly
        public static bool Misplaced(float flat, float height) { return flat > OffSpot || Math.Abs(height) > OffHeight; }

        // Removed when far away. One that got stuck goes after 90 s, but not in front of you, and after 180 s in any case.
        public const float LeaveAfter = 3f, GoneAt = 700f, GoneSeconds = 90f, GoneAnyway = 180f;
        public static bool Gone(float distance, float t, bool seen = false) { return distance > GoneAt || t > (seen ? GoneAnyway : GoneSeconds); }
    }
}
