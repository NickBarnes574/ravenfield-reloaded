// Rules for the squad and vehicles (Nick, 27 Dec): who rides where, when they get out, and who has to step aside for
// a moving vehicle. No Unity types, tested in tests/SquadVehiclesTests.cs. The game side is SquadVehicles.cs and VehicleYield.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    // Where a soldier is, seen from the vehicle chosen in the window.
    internal enum MateAt { Foot, In, Coming, Other, ToOther }

    internal static class SquadVehiclesModel
    {
        public const float Reach = 60f;            // m: how far off a soldier still comes to a vehicle by himself
        public const float ListRange = 150f;       // m: vehicles in the window
        public const int ListMax = 7;
        public const float TooFast = 3f;           // m/s: nobody gets in, and only your own passengers get out
        public const float LeftBehind = 25f;       // m: the vehicle drives off and he is this far away: give up on it
        public const float GiveUp = 20f;           // s without getting closer

        // The pickup at the end of Spec Ops: how long it waits for those who can't get to it, and how many of its crew come besides the pilot, so that there is a seat for everybody.
        public const float PickupWait = 45f;
        public static int CrewKept(int seats, int crew, int people) { return Math.Max(0, Math.Min(crew, seats - 1 - people)); }

        // May a second vehicle follow yours? Cars go with cars (amphibious ones too), boats with whatever floats. An AI pilot
        // following you never lands, so a helicopter is followed on the ground, and a plane not at all.
        public static bool Suits(SpawnKind yours, SpawnKind other, bool otherAmphibious)
        {
            switch (yours)
            {
                case SpawnKind.Ground: case SpawnKind.Helicopter: return other == SpawnKind.Ground;
                case SpawnKind.Boat: return other == SpawnKind.Boat || other == SpawnKind.Ground && otherAmphibious;
                default: return false;
            }
        }

        // Do they come along when you get in by yourself? While they follow you, yes. Under a squad order (go there, defend) only
        // when all of them are close by: a squad you sent away stays there.
        public static bool ComesAlong(bool following, IList<float> metres)
        {
            return following || metres.Count > 0 && metres.All(m => m <= Reach);
        }

        // metres[mate][vehicle], free seats per vehicle; vehicle 0 is the one that fills up first. Result: the vehicle of each
        // mate, -1 = none. The nearest get in first; the rest share as few other vehicles as possible, nobody walks further than Reach.
        public static int[] Assign(IList<float[]> metres, IList<int> free)
        {
            var r = Enumerable.Repeat(-1, metres.Count).ToArray();
            var left = Enumerable.Range(0, metres.Count).ToList();
            var open = Enumerable.Range(0, free.Count).Where(v => free[v] > 0).ToList();
            bool first = true;
            while (left.Count > 0 && open.Count > 0)
            {
                Func<int, List<int>> takers = v => left.Where(m => metres[m][v] <= Reach || v == 0).OrderBy(m => metres[m][v]).Take(free[v]).ToList();
                int pick = first && open[0] == 0 ? 0 : open.OrderByDescending(v => takers(v).Count).ThenBy(v => takers(v).Sum(m => metres[m][v])).First();
                first = false;
                foreach (var m in takers(pick)) { r[m] = pick; left.Remove(m); }
                open.Remove(pick);
            }
            return r;
        }

        // You got out. Everybody does, except someone you put in another vehicle yourself.
        public static bool GetsOut(bool inYours, bool ordered) { return inYours || !ordered; }

        // Aiming at a vehicle with your people in it: get out, unless somebody is left standing next to a free seat.
        public static bool AimMeansOut(int inside, int freeSeats, int waiting) { return inside > 0 && (freeSeats == 0 || waiting == 0); }

        public static string EnterToast(int yours, int other, string otherName, int none)
        {
            if (yours + other + none == 0) return null;
            var l = new List<string>();
            if (yours > 0) l.Add(yours + " getting in");
            if (other > 0) l.Add(other + " taking " + otherName);
            if (none > 0) l.Add("no room for " + none);
            return "Squad: " + string.Join(", ", l.ToArray());
        }
        public static string Seats(int taken, int all) { return taken == 0 ? "empty, " + all + (all == 1 ? " seat" : " seats") : taken + " of " + all + " seats taken"; }

        // ---------- the window ----------
        public const string Full = "it is full";

        // The rows stay where they are while you look at them: whoever is gone drops out, new ones join at the end.
        public static List<T> Steady<T>(List<T> shown, List<T> now) { return shown.Where(now.Contains).Concat(now.Where(x => !shown.Contains(x))).ToList(); }

        // degrees from where you look, right is positive.
        public static string Bearing(float degrees)
        {
            float a = Math.Abs(degrees);
            return a <= 45f ? "ahead" : a >= 135f ? "behind you" : degrees > 0f ? "to the right" : "to the left";
        }
        public static bool Here(MateAt at) { return at == MateAt.In || at == MateAt.Coming; }
        public static string Verb(MateAt at) { return at == MateAt.In ? "Get out" : at == MateAt.Coming ? "Call back" : "Get in"; }
        public static string StateText(MateAt at, string vehicle, bool post)
        {
            switch (at)
            {
                case MateAt.In: return "in it";
                case MateAt.Coming: return "on the way";
                case MateAt.Other: return "in the " + vehicle;
                case MateAt.ToOther: return "on the way to another one";
                default: return post ? "at a post" : "on foot";
            }
        }
        public static string Names(List<string> l) { return l.Count == 0 ? "nobody" : string.Join(", ", l.ToArray()); }

        // ---------- out of the way ----------
        public const float Margin = 1.1f;          // m beside the vehicle that count as its path
        public const float LookAhead = 1.8f;       // s of driving
        public const float Keep = 3f;              // m next to the path where nobody walks into it
        public const float Rolling = 0.8f;         // m/s: slower counts as standing
        public const float ParkedClear = 7f;       // m kept free in front of and behind a vehicle you sit in at the wheel

        public enum Step { None, Hold, Left, Right }

        // side = metres to the right of the path, ahead = metres along it from the vehicle's centre. before = what he did last time:
        // he keeps his side. idle = he stands around (only those clear a parked vehicle).
        public static Step Yield(float side, float ahead, float halfWidth, float halfLength, float speed, bool idle, Step before)
        {
            bool rolling = speed >= Rolling;
            float reach = halfLength + (rolling ? 4f + speed * LookAhead : ParkedClear);
            if (rolling ? ahead < -halfLength * 0.5f || ahead > reach : Math.Abs(ahead) > reach) return Step.None;
            float half = halfWidth + Margin, off = Math.Abs(side);
            if (off < half + (before == Step.Left || before == Step.Right ? 0.6f : 0f))
            {
                if (!rolling && !idle) return Step.None;
                if ((before == Step.Left || before == Step.Right) && off < half * 0.5f) return before;
                return side < 0f ? Step.Left : Step.Right;
            }
            return rolling && off < half + Keep ? Step.Hold : Step.None;
        }

        // Where a soldier on foot walks along with your vehicle: beside it, never in front or behind.
        public static float Beside(float side, float halfWidth, int index)
        {
            float min = halfWidth + Margin + Keep;
            if (Math.Abs(side) >= min) return side;
            return (Math.Abs(side) < 0.5f ? index % 2 == 0 : side > 0f) ? min : -min;
        }
    }
}
