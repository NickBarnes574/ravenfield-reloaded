// SO-11 Enhanced Spec Ops balance: the pure part (no Unity; unit tested in tests/So11ThreatTests.cs).
// Nick 27 Dec 2026: three difficulty presets on top, the single switches under Advanced, and one or two main threats per
// mission, so they don't all come at once and missions feel different from each other.
//   - The difficulty is the old "Encounter density" (same key, same 0/1/2), so saved matches keep their value. It also sets
//     how many main threats a mission gets and how fast the alert rises.
//   - The switches say what MAY come. They are never changed by the difficulty, so nobody's own choices get lost.
//   - A main threat is a group of switches. The groups that weren't picked are switched off in a copy for this match only.
// Always there, whatever is picked: objective soldiers, garrisons, patrols, red flares, the search, the alert, the officer,
// smarter soldiers, and the optional objectives (convoy, side objectives).
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum MainThreat { Ambushes, HunterTeams, Dogs, Drones, Paratroopers, Vehicles, Helicopters, Mortars }

    // What this map and the enemy army allow.
    internal class So11Facts
    {
        public bool Tiny, Garrisons = true, CarRoads = true, HasHelis = true, HasCars = true;
    }

    internal static class So11ThreatModel
    {
        public const string KLimit = "x:so11.limit";                 // absent = set by the difficulty, "0" = no limit
        public const int ByDifficulty = -1, NoLimit = 0;
        public static readonly int[] Limits = { 1, 2, 2 };           // Relaxed, Standard, Brutal
        public static readonly int[] LimitOrder = { ByDifficulty, 1, 2, NoLimit };
        public static readonly float[] AlertRate = { 0.7f, 1f, 1.25f };
        public const float MainWeight = 2f;                          // a picked kind of flare comes more often than plain red
        public const float DogChance = 0.25f;                        // and the dogs, when they are a main threat

        static int D(int density) { return Math.Max(0, Math.Min(2, density)); }
        public static float Rate(int density) { return AlertRate[D(density)]; }
        public static int Limit(int density, int set) { return set == ByDifficulty ? Limits[D(density)] : Math.Max(0, set); }
        public static int ReadLimit(string v) { return v == "0" ? NoLimit : v == "1" ? 1 : v == "2" ? 2 : ByDifficulty; }

        public static string LimitLabel(int density, int set)
        {
            return set == ByDifficulty ? "Set by difficulty (" + Limits[D(density)] + ")" : set == NoLimit ? "No limit" : set.ToString();
        }

        public static string About(int density, int set)
        {
            int n = Limit(density, set);
            string threats = n == NoLimit ? "Every threat can come in one mission" : n == 1 ? "1 main threat per mission" : n + " main threats per mission";
            return threats + (D(density) == 0 ? ". Fewer enemies, slower to react" : D(density) == 1 ? ", different from the last one" : ". More enemies, faster to react");
        }

        public static string Name(MainThreat t)
        {
            switch (t)
            {
                case MainThreat.Ambushes: return "mines and ambushes";
                case MainThreat.HunterTeams: return "hunter teams and counterattacks";
                case MainThreat.Dogs: return "attack dogs";
                case MainThreat.Drones: return "drones";
                case MainThreat.Paratroopers: return "paratroopers";
                case MainThreat.Vehicles: return "vehicle support";
                case MainThreat.Helicopters: return "attack helicopters";
                default: return "mortars";
            }
        }
        public static string Names(IEnumerable<MainThreat> l) { var a = l.Select(Name).ToArray(); return a.Length == 0 ? "none" : string.Join(", ", a); }

        // Could this threat really come: switched on, part of this difficulty, and possible here.
        public static bool Available(MainThreat t, So01Settings s, EnemyStyle style, So11Facts f)
        {
            int d = D(s.Density);
            var st = So07ThreatModel.Of(style);
            switch (t)
            {
                case MainThreat.Ambushes:
                    return s.Mines && So07ThreatModel.Count(So04EncounterModel.Of(So04EncounterModel.MineLines, d), st.MineLines, d) > 0
                        || s.Ambushes && f.CarRoads && !f.Tiny && So07ThreatModel.Count(So04EncounterModel.Of(So04EncounterModel.AmbushMax, d), st.Ambushes, d) > 0;
                case MainThreat.HunterTeams: return s.Counters || s.Hunters && So04EncounterModel.Of(So04EncounterModel.HunterMax, d) > 0;
                case MainThreat.Dogs: return s.Dogs;
                case MainThreat.Drones:
                    return s.DroneObs && Drones(DroneType.Recon, st.Obs, d) > 0 || s.DroneBomb && Drones(DroneType.Bomb, st.Bomb, d) > 0 || s.DroneFpv && Drones(DroneType.Fpv, st.Fpv, d) > 0;
                case MainThreat.Paratroopers: return s.FlareParas;
                case MainThreat.Vehicles: return s.FlareVehicles && f.HasCars && So06SupportModel.KindMax(So06SupportModel.Vehicle, d) > 0;
                case MainThreat.Helicopters: return f.HasHelis && d > 0 && (s.FlareAir || s.AttackHeli && !f.Tiny);
                default: return s.Spotters && s.Observers && s.Garrisons && f.Garrisons && So04EncounterModel.Of(So04EncounterModel.SpotterMax, d) > 0;
            }
        }
        static int Drones(DroneType t, int change, int d) { return So07ThreatModel.Count(So05DroneModel.Count(So05DroneModel.Table(t), d), change, d); }

        // What each enemy style is about: one of these comes first.
        public static MainThreat[] Leads(EnemyStyle s)
        {
            switch (s)
            {
                case EnemyStyle.Airborne: return new[] { MainThreat.Paratroopers, MainThreat.Helicopters };
                case EnemyStyle.Armored: return new[] { MainThreat.Vehicles };
                case EnemyStyle.Drones: return new[] { MainThreat.Drones };
                case EnemyStyle.Ambush: return new[] { MainThreat.Ambushes };
                default: return new[] { MainThreat.HunterTeams, MainThreat.Dogs, MainThreat.Mortars };
            }
        }

        // The style's own threat first, the rest at random. What came last mission only comes again when nothing else is
        // left, or when it is what the style is about.
        public static List<MainThreat> Pick(So01Settings s, EnemyStyle style, So11Facts f, int seed, ICollection<MainThreat> last)
        {
            var can = Enum.GetValues(typeof(MainThreat)).Cast<MainThreat>().Where(t => Available(t, s, style, f)).ToList();
            int n = Limit(s.Density, s.ThreatLimit);
            if (n == NoLimit || can.Count <= n) return can;
            var rng = new Random(seed ^ 0x1111);
            for (int i = can.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = can[i]; can[i] = can[j]; can[j] = t; }
            can = can.OrderBy(t => last != null && last.Contains(t) ? 1 : 0).ToList();       // stable: keeps the random order
            var leads = Leads(style);
            var r = can.Where(t => leads.Contains(t)).Take(1).ToList();
            r.AddRange(can.Where(t => !r.Contains(t)).Take(n - r.Count).ToList());
            return r;
        }

        // A copy of the settings with only the picked threats left on.
        public static So01Settings Apply(So01Settings s, ICollection<MainThreat> picked)
        {
            var c = s.Copy();
            if (!picked.Contains(MainThreat.Ambushes)) { c.EnemyMines = false; c.Ambushes = false; c.ExfilAmbush = false; }   // your own anti-tank soldier keeps his mines
            if (!picked.Contains(MainThreat.HunterTeams)) { c.Hunters = false; c.Counters = false; }
            if (!picked.Contains(MainThreat.Dogs)) c.Dogs = false;
            if (!picked.Contains(MainThreat.Drones)) { c.DroneObs = false; c.DroneBomb = false; c.DroneFpv = false; }
            if (!picked.Contains(MainThreat.Paratroopers)) c.FlareParas = false;
            if (!picked.Contains(MainThreat.Vehicles)) c.FlareVehicles = false;
            if (!picked.Contains(MainThreat.Helicopters)) { c.FlareAir = false; c.AttackHeli = false; }
            if (!picked.Contains(MainThreat.Mortars)) c.Spotters = false;
            return c;
        }

        public static MainThreat? OfFlare(string kind)
        {
            return kind == So06SupportModel.Paras ? MainThreat.Paratroopers : kind == So06SupportModel.Vehicle ? MainThreat.Vehicles
                : kind == So06SupportModel.Air ? MainThreat.Helicopters : (MainThreat?)null;
        }
    }
}
