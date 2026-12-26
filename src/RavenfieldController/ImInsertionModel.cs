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
        // Automatic joins these with IM-05b: while the helicopter is the only method it would be the same choice.
        public static readonly string[] Methods = { "On foot", "Helicopter" };

        // ---------- landing zone ----------
        public const float ObjectiveClear = 150f;   // as So01ProbeModel.InsertionClear: no garrison may stand this close to the start
        public const float FlagClear = 100f;        // other flags may have a garrison later
        public const float SearchRadius = 160f, SearchStep = 14f;   // our own search around the game's start when no known zone fits

        // The cheap checks first; the caller fills in the expensive ones only for zones that pass these.
        public static string DistanceProblem(ImZone z)
        {
            if (z.Objective < ObjectiveClear) return "too close to an objective";
            if (z.Flag < FlagClear) return "too close to a flag";
            return null;
        }
        public static string ZoneProblem(ImZone z)
        {
            var d = DistanceProblem(z);
            if (d != null) return d;
            if (z.Water) return "in water";
            if (!z.Walkable) return "no way on foot from there";
            if (!z.Flat) return "not flat";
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
