// SO-08 enemy convoy, an optional Enhanced Spec Ops side objective (Nick 25 Dec): the pure part (no Unity; unit tested
// in tests/So08ConvoyTests.cs). The runtime (So08Convoy.cs) reads native facts, asks this model which route, vehicles
// and escort to use, and what the objective line says.
//
// Rules:
//   - Optional: never in SpecOpsMode.activeObjectives. Missing the convoy fails only its own line, never the mission.
//   - Own Advanced toggle, default On in Enhanced; Standard and Heavy, single player, not on tiny maps. At most one per
//     mission, by chance, so it isn't in every mission.
//   - The convoy is parked at its start flag when it is announced and leaves after a delay, so there is time to get there.
//   - Done when the cargo vehicle is destroyed or someone on the player's team takes it. The escort doesn't count.
// Every number is PROVISIONAL.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal class So08Route
    {
        public int From, To;
        public string FromName = "", ToName = "";
        public bool ToScenario;            // destination is a main objective flag (only when nothing else fits)
    }

    internal class So08Vehicle
    {
        public string Name = "", Slot = "";
        public bool Armored;               // only anti-tank weapons damage it
        public int Seats;
        public bool Armed;
    }

    internal enum So08State { Parked, Moving, Destroyed, Captured, Arrived }

    internal static class So08ConvoyModel
    {
        public static readonly float[] BaseChance = { 0f, 0.7f, 0.85f };      // Light none
        public static readonly int[] Escorts = { 0, 1, 2 };                   // escort vehicles per density
        public const int CargoCrew = 2, EscortCrew = 3;
        public const float StartInsertion = 300f, EndInsertion = 150f;        // flag distances from insertion
        public const float RouteMin = 500f, RouteMax = 3000f;                 // driven length (m)
        public const int MaxPairs = 10;                                       // routes asked from the pathfinder
        public const float SnapMax = 40f;                                     // flag to the nearest point of the car navmesh
        public const float FirstTry = 25f, Retry = 20f, GiveUp = 600f;        // seconds after the player takes control
        public const float ParkedMin = 100f, ParkedMax = 160f;                // announced and parked this long
        public const float VehicleGap = 16f;                                  // between vehicles along the route
        public const float ArriveRadius = 35f;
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

        public static string StartProblem(So01Flag f)
        {
            if (!f.Active) return "inactive flag";
            if (f.IsScenario) return "main objective flag";
            if (f.DistInsertion < StartInsertion) return "within " + N(StartInsertion) + " m of insertion";
            return null;
        }

        public static string EndProblem(So01Flag f)
        {
            if (!f.Active) return "inactive flag";
            if (f.DistInsertion < EndInsertion) return "within " + N(EndInsertion) + " m of insertion";
            return null;
        }

        static List<T> Shuffle<T>(IEnumerable<T> items, Random rng)
        {
            var l = items.ToList();
            for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = l[i]; l[i] = l[j]; l[j] = t; }
            return l;
        }

        // Seeded order of flag pairs to try; destinations without a main objective come first. dist = ground distance
        // between two flags, road = both on the same car navmesh with a native land connection.
        public static List<So08Route> Routes(IList<So01Flag> flags, Func<int, int, float> dist, Func<int, int, bool> road, Random rng, List<string> notes)
        {
            var all = new List<So08Route>();
            int tooClose = 0, tooFar = 0, noRoad = 0;
            foreach (var a in flags.Where(f => StartProblem(f) == null))
                foreach (var b in flags.Where(f => f.Index != a.Index && EndProblem(f) == null))
                {
                    float d = dist(a.Index, b.Index);
                    if (d > RouteMax) { tooFar++; continue; }
                    // A road can be much longer than the straight line, so only clearly short pairs are dropped here.
                    if (d < RouteMin * 0.6f) { tooClose++; continue; }
                    if (!road(a.Index, b.Index)) { noRoad++; continue; }
                    all.Add(new So08Route { From = a.Index, To = b.Index, FromName = a.Name, ToName = b.Name, ToScenario = b.IsScenario });
                }
            if (all.Count == 0 && notes != null)
                notes.Add("no route: " + flags.Count(f => StartProblem(f) == null) + " start flag(s), pairs too close " + tooClose + ", too far " + tooFar + ", no road " + noRoad);
            var r = Shuffle(all.Where(x => !x.ToScenario), rng);
            r.AddRange(Shuffle(all.Where(x => x.ToScenario), rng));
            return r.Take(MaxPairs).ToList();
        }

        static float Dist(float[] a, float[] b) { float dx = a[0] - b[0], dz = a[2] - b[2]; return (float)Math.Sqrt(dx * dx + dz * dz); }

        public static float Length(IList<float[]> path)
        {
            float l = 0f;
            for (int i = 1; i < path.Count; i++) l += Dist(path[i - 1], path[i]);
            return l;
        }

        public static string PathProblem(IList<float[]> path)
        {
            if (path == null || path.Count < 2) return "no path";
            float l = Length(path);
            if (l < RouteMin) return "route only " + N(l) + " m";
            if (l > RouteMax) return "route " + N(l) + " m";
            return null;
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

        public static string Text(So08State st, string from, string to, float leavesIn, float metersLeft, bool crewDown)
        {
            switch (st)
            {
                case So08State.Destroyed: return "Optional: Enemy convoy destroyed";
                case So08State.Captured: return "Optional: Convoy cargo captured";
                case So08State.Arrived: return "Optional: The convoy reached " + to;
            }
            if (crewDown) return "Optional: Destroy or take the convoy's cargo vehicle";
            if (st == So08State.Parked) return "Optional: Destroy the convoy, leaves " + from + " in " + Clock(leavesIn);
            int m = (int)Math.Ceiling(Math.Max(0f, metersLeft) / 50f) * 50;
            return "Optional: Destroy the convoy, " + m.ToString(CultureInfo.InvariantCulture) + " m from " + to;
        }

        // What the convoy's cargo vehicle is doing now.
        public static So08State Next(So08State now, bool gone, bool ours, bool crewAlive, bool departed, float toEnd)
        {
            if (now >= So08State.Destroyed) return now;
            if (gone) return So08State.Destroyed;
            if (ours) return So08State.Captured;
            if (departed && crewAlive && toEnd <= ArriveRadius) return So08State.Arrived;
            return departed ? So08State.Moving : So08State.Parked;
        }
    }
}
