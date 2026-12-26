// SO-08 enemy convoy, an optional Enhanced Spec Ops side objective (Nick 25 Dec): the pure part (no Unity; unit tested
// in tests/So08ConvoyTests.cs). The runtime (So08Convoy.cs) reads native facts, asks this model which route, vehicles
// and escort to use, and what the objective line says.
//
// Rules:
//   - Optional: never in SpecOpsMode.activeObjectives, and it can't be missed: the convoy keeps driving (Nick 25 Dec 18:56).
//   - Own Advanced toggle, default On in Enhanced; Standard and Heavy, single player, not on tiny maps. At most one per
//     mission, by chance, so it isn't in every mission.
//   - It drives a loop around the map again and again: past every flag a car can reach (not ships, islands, underground
//     or far from any road), in an order that doesn't cross itself, with a short halt at some of them. Maps with fewer
//     than two such flags use the game's own car patrol loop.
//   - It is parked at its first stop when it is announced and leaves after about two minutes.
//   - Done when the cargo vehicle is destroyed or someone on the player's team takes it. The escort doesn't count.
// Every number is PROVISIONAL.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal class So08Stop
    {
        public string Name = "";
        public float[] Pos;                // on the car navmesh
        public uint Area;                  // connected part of the car navmesh
        public bool Start;                 // the convoy may form up here
    }

    internal class So08Vehicle
    {
        public string Name = "", Slot = "";
        public bool Armored;               // only anti-tank weapons damage it
        public int Seats;
        public bool Armed;
    }

    internal enum So08State { Parked, Moving, Halted, Destroyed, Captured }

    internal static class So08ConvoyModel
    {
        public static readonly float[] BaseChance = { 0f, 0.7f, 0.85f };      // Light none
        public static readonly int[] Escorts = { 0, 1, 2 };                   // escort vehicles per density
        public const int CargoCrew = 2, EscortCrew = 3;
        public const float StartInsertion = 300f, StopInsertion = 150f;       // flag distances from insertion
        public const float SnapMax = 40f, SnapHeight = 10f;                   // flag to the nearest car navmesh: ground, height
        public const float StopSpacing = 120f;
        public const int MaxStops = 8;
        public const float LegMax = 5000f, LoopMin = 600f;                    // driven length (m)
        public const float HaltSeconds = 45f;
        public const float FirstTry = 25f, Retry = 20f, GiveUp = 600f;        // seconds after the player takes control
        public const float EscortWait = 60f;                                  // then it goes with the cargo vehicle alone
        public const float ParkedMin = 100f, ParkedMax = 160f;                // announced and parked this long
        public const float VehicleGap = 16f;                                  // between vehicles along the route
        public const float ArriveRadius = 35f;
        public const float CalmSeconds = 90f;                                 // nobody seen this long: back to the loop
        public const float AlertSpeed = 0.7f;                                 // share of top speed once under attack
        public static readonly string[] Cargoes = { "ammunition", "fuel", "missile parts", "radio equipment" };

        static int D(int density) { return Math.Max(0, Math.Min(2, density)); }
        static string N(float f) { return f.ToString("0", CultureInfo.InvariantCulture); }

        public static string Problem(So01Settings s, bool tiny, bool coop)
        {
            if (!s.Enhanced) return "Mission is Native";
            if (!s.Convoy) return "off in Advanced";
            if (coop) return "not available in co-op yet";
            if (s.Density < 1) return "Standard or Heavy density only";
            if (tiny) return "tiny map";
            return null;
        }

        // mult = the enemy style's multiplier (1 = neutral).
        public static float Chance(int density, float mult) { return Math.Max(0f, Math.Min(1f, BaseChance[D(density)] * mult)); }

        // Why the convoy can't drive past a flag (null = it can). ground/height = from the flag to the nearest point a car
        // can drive on; a ship or island is too far out, a bunker or cave has its road high above it.
        public static string StopProblem(So01Flag f, float ground, float height)
        {
            if (!f.Active) return "inactive flag";
            if (f.DistInsertion < StopInsertion) return "within " + N(StopInsertion) + " m of insertion";
            if (ground < 0f) return "no car navmesh";
            if (ground > SnapMax) return "no road within " + N(SnapMax) + " m";
            if (Math.Abs(height) > SnapHeight) return "road " + N(Math.Abs(height)) + " m above or below";
            return null;
        }

        public static bool CanStart(So01Flag f) { return !f.IsScenario && f.DistInsertion >= StartInsertion; }

        static List<T> Shuffle<T>(IEnumerable<T> items, Random rng)
        {
            var l = items.ToList();
            for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = l[i]; l[i] = l[j]; l[j] = t; }
            return l;
        }

        // The loop: the connected area with the most stops that also has a start, at most MaxStops of them, ordered so the
        // loop doesn't cross itself, first stop = the start. Empty = no loop.
        public static List<So08Stop> Loop(IList<So08Stop> stops, Random rng)
        {
            List<So08Stop> best = null;
            foreach (var g in stops.GroupBy(s => s.Area).OrderBy(g => g.Key))
            {
                var start = Shuffle(g.Where(s => s.Start), rng).FirstOrDefault();
                if (start == null) continue;
                var pick = new List<So08Stop> { start };
                foreach (var s in Shuffle(g, rng))
                    if (pick.Count < MaxStops && pick.All(x => Dist(x.Pos, s.Pos) >= StopSpacing)) pick.Add(s);
                if (pick.Count >= 2 && (best == null || pick.Count > best.Count)) best = pick;
            }
            if (best == null) return new List<So08Stop>();
            var first = best[0];
            var o = Order(best);
            if (rng.Next(2) == 0) o.Reverse();
            int at = o.IndexOf(first);
            return o.Skip(at).Concat(o.Take(at)).ToList();
        }

        // Around the middle, then 2-opt until no swap shortens the loop (a shortest loop never crosses itself).
        static List<So08Stop> Order(List<So08Stop> l)
        {
            float cx = l.Average(s => s.Pos[0]), cz = l.Average(s => s.Pos[2]);
            var o = l.OrderBy(s => Math.Atan2(s.Pos[2] - cz, s.Pos[0] - cx)).ToList();
            int n = o.Count;
            bool better = n > 3;
            for (int round = 0; better && round < 50; round++)
            {
                better = false;
                for (int i = 0; i < n - 1; i++)
                    for (int k = i + 1; k < n; k++)
                    {
                        var a = o[(i + n - 1) % n]; var d = o[(k + 1) % n];
                        if (a == o[k] || d == o[i]) continue;
                        if (Dist(a.Pos, o[k].Pos) + Dist(o[i].Pos, d.Pos) >= Dist(a.Pos, o[i].Pos) + Dist(o[k].Pos, d.Pos) - 0.01f) continue;
                        o.Reverse(i, k - i + 1);
                        better = true;
                    }
            }
            return o;
        }

        public static string LegProblem(IList<float[]> path)
        {
            if (path == null || path.Count < 2) return "no road";
            float l = Length(path);
            return l > LegMax ? "a " + N(l) + " m detour" : null;
        }

        // The convoy halts at every stop of a short loop and at every second one of a longer loop.
        public static bool HaltsAt(int stop, int stops) { return stops <= 3 || stop % 2 == 0; }

        static float Dist(float[] a, float[] b) { float dx = a[0] - b[0], dz = a[2] - b[2]; return (float)Math.Sqrt(dx * dx + dz * dz); }

        public static float Length(IList<float[]> path)
        {
            float l = 0f;
            for (int i = 1; i < path.Count; i++) l += Dist(path[i - 1], path[i]);
            return l;
        }

        // Point and ground direction at a driven distance from the start of the path.
        public static void At(IList<float[]> path, float along, out float[] pos, out float[] dir)
        {
            pos = path[0]; dir = new[] { 0f, 0f, 1f };
            for (int i = 1; i < path.Count; i++)
            {
                float l = Dist(path[i - 1], path[i]);
                if (l < 0.01f) continue;
                var a = path[i - 1]; var b = path[i];
                dir = new[] { (b[0] - a[0]) / l, 0f, (b[2] - a[2]) / l };
                float k = Math.Max(0f, Math.Min(1f, along / l));
                pos = new[] { a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, a[2] + (b[2] - a[2]) * k };
                if (along <= l) return;
                along -= l;
            }
        }

        // 0.85.20.51: a convoy jammed at one spot stayed there for the whole mission (Eclipse Fortress), whatever stop it was sent to.
        // It is put back on the road a little farther on, but only where nobody can notice.
        public const float FreeAhead = 25f, FreeClear = 150f;
        public static bool CanFree(float playerDistance, bool seen, float left, int vehicles) { return !seen && playerDistance > FreeClear && left > FreeAhead + vehicles * VehicleGap + ArriveRadius; }

        // Metres left to drive from the point of the path closest to p.
        public static float Remaining(IList<float[]> path, float[] p)
        {
            float best = float.MaxValue, at = 0f, run = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                var a = path[i - 1]; var b = path[i];
                float l = Dist(a, b);
                if (l < 0.01f) continue;
                float k = ((p[0] - a[0]) * (b[0] - a[0]) + (p[2] - a[2]) * (b[2] - a[2])) / (l * l);
                k = Math.Max(0f, Math.Min(1f, k));
                float d = Dist(p, new[] { a[0] + (b[0] - a[0]) * k, 0f, a[2] + (b[2] - a[2]) * k });
                if (d < best) { best = d; at = run + l * k; }
                run += l;
            }
            return Math.Max(0f, run - at);
        }

        static bool Truck(string n)
        {
            n = (n ?? "").ToLowerInvariant();
            return new[] { "truck", "cargo", "supply", "logistic", "transport", "lorry" }.Any(n.Contains);
        }

        // The cargo vehicle: something the player can stop with ordinary weapons first, then a truck by name, then the
        // plain jeep slot. -1 = the army has no usable land vehicle.
        public static int PickCargo(IList<So08Vehicle> v, Random rng)
        {
            var ok = Enumerable.Range(0, v.Count).Where(i => v[i].Seats >= 1).ToList();
            if (ok.Count == 0) return -1;
            Func<int, int> rank = i => (v[i].Armored ? 4 : 0) + (Truck(v[i].Name) ? 0 : 2) + (v[i].Slot == "Jeep" ? 0 : 1);
            int best = ok.Min(rank);
            var pool = ok.Where(i => rank(i) == best).ToList();
            return pool[rng.Next(pool.Count)];
        }

        // An escort: an armed vehicle from the armed jeep slot. Heavy's second one is an APC when the army has one.
        public static int PickEscort(IList<So08Vehicle> v, bool apc, Random rng)
        {
            foreach (var slot in apc ? new[] { "Apc", "JeepMachineGun" } : new[] { "JeepMachineGun", "Apc" })
            {
                var pool = Enumerable.Range(0, v.Count).Where(i => v[i].Slot == slot && v[i].Armed && v[i].Seats >= 2).ToList();
                if (pool.Count > 0) return pool[rng.Next(pool.Count)];
            }
            return -1;
        }

        // How many of the wanted escorts fit under the defender cap; -1 = not even the cargo vehicle.
        public static int EscortsThatFit(int wanted, int defendersAlive, int cap)
        {
            int room = cap - defendersAlive - CargoCrew;
            return room < 0 ? -1 : Math.Min(wanted, room / EscortCrew);
        }

        // ---------- objective line ----------
        public static string Clock(float seconds)
        {
            int s = (int)Math.Ceiling(Math.Max(0f, seconds) / 10f) * 10;      // steps of 10 s: a calm line
            return (s / 60).ToString(CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // stop = where it is parked or halted, or the next stop while it drives.
        public static string Text(So08State st, string stop, float leavesIn, float metersLeft, bool crewDown)
        {
            if (st == So08State.Destroyed) return "Optional: Enemy convoy destroyed";
            if (st == So08State.Captured) return "Optional: Convoy cargo captured";
            if (crewDown) return "Optional: Destroy or take the convoy's cargo vehicle";
            if (st == So08State.Parked) return "Optional: Destroy the convoy, leaves " + stop + " in " + Clock(leavesIn);
            if (st == So08State.Halted) return "Optional: Destroy the convoy, stopped at " + stop;
            int m = (int)Math.Ceiling(Math.Max(0f, metersLeft) / 50f) * 50;
            return "Optional: Destroy the convoy, " + m.ToString(CultureInfo.InvariantCulture) + " m from " + stop;
        }

        // What the cargo vehicle is doing now. halts = the stop it drives to is one it halts at; haltOver = the halt is up
        // (or the convoy is under attack). Leaving a stop, or passing one, comes back as passed = true.
        public static So08State Next(So08State now, bool gone, bool ours, bool crewAlive, bool departed, float toStop, bool halts, bool haltOver, out bool passed)
        {
            passed = false;
            if (now >= So08State.Destroyed) return now;
            if (gone) return So08State.Destroyed;
            if (ours) return So08State.Captured;
            if (!departed) return So08State.Parked;
            if (!crewAlive) return now == So08State.Halted ? now : So08State.Moving;
            if (now == So08State.Halted) { passed = haltOver; return haltOver ? So08State.Moving : So08State.Halted; }
            if (now == So08State.Moving && toStop <= ArriveRadius)
            {
                if (halts && !haltOver) return So08State.Halted;
                passed = true;
            }
            return So08State.Moving;
        }
    }
}
