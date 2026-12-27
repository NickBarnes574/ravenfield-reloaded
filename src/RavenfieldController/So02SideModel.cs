// SO-02a optional side objectives (Nick 16 Dec 04:53, plan docs/so-01/SO-01_REWARDS_PLAN.md, D1-D6 "all recommended"):
// the pure part (no Unity; unit tested in tests/So02SideTests.cs). The runtime (So02Side.cs) reads native facts into
// So02Site rows, asks Plan() what to create, and creates objective entries with the game's own ObjectiveUi.
//
// Rules:
//   - Optional: never in SpecOpsMode.activeObjectives, so they can't block the mission ending, stealth victory or exfil.
//   - Count (D2): Light 0, Standard 1, Heavy 2 (tiny maps 1). Advanced toggle, default Off. Single player only.
//   - Kinds: Steal a vehicle (preferred, Nick's favorite) and Intel grab; with two, one of each when the map allows.
//   - Sites: active, not a main objective flag, outside the insertion clearance, on the infantry navmesh; guarded flags
//     (an enhanced garrison planned there) first, seeded order inside each group.
//   - Steal needs a land vehicle spawner for the defenders at the site and a rendezvous flag with a native land
//     connection, at least RendezvousMin m away, not a main objective flag.
//   - Rewards are fixed per kind (D6). SO-02a interim: Steal = keep the vehicle, Intel = recon (enemies revealed).
// Every number is PROVISIONAL.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal class So02Rendezvous
    {
        public int Flag;
        public string Name = "";
        public float Dist;                 // ground distance from the site (m)
        public bool Land;                  // native SpawnPointNeighborManager.HasLandConnection
        public bool IsScenario;
    }

    internal class So02Site
    {
        public So01Flag Flag;
        public int LandVehicles;           // land vehicle spawners with a defender prefab
        public bool Guarded;               // an enhanced garrison is planned at this flag
        public List<So02Rendezvous> Rendezvous = new List<So02Rendezvous>();
    }

    internal class So02Objective
    {
        public string Kind = "";           // steal / intel
        public int Flag = -1;
        public string FlagName = "";
        public int Rendezvous = -1;
        public string RendezvousName = "";
        public string Reward = "";         // keep / recon
        public override string ToString()
        {
            return Kind + " @ " + FlagName + (Rendezvous >= 0 ? " -> " + RendezvousName : "") + ", reward " + So02SideModel.RewardLabel(Reward);
        }
    }

    internal class So02Plan
    {
        public List<So02Objective> Objectives = new List<So02Objective>();
        public List<string> Notes = new List<string>();
    }

    internal static class So02SideModel
    {
        public static readonly int[] Count = { 0, 1, 2 };   // D2: Light none, Standard 1, Heavy 2
        public const float RendezvousMin = 300f;            // drive at least this far
        public const float RendezvousRadius = 30f;          // ground distance that counts as "at the rendezvous"
        public const float IntelRadius = 6f;                // ground distance from the intel point
        public const float IntelHeight = 4f;                // and at most this far above/below it
        public const float IntelSeconds = 10f;              // time to grab the intel (progress pauses when away)
        public const float ReconSeconds = 60f;              // recon reward: enemies revealed this long

        public static int CountFor(So01Settings s, bool tiny)
        {
            int n = Count[Math.Max(0, Math.Min(2, s.Density))];
            return tiny ? Math.Min(1, n) : n;
        }

        public static string RewardLabel(string r)
        {
            switch (r)
            {
                case "keep": return "keep the vehicle";
                case "recon": return "enemies revealed for " + ReconSeconds.ToString("0", CultureInfo.InvariantCulture) + " s";
                default: return r;
            }
        }

        public static string Problem(So01Settings s, bool coop)
        {
            if (!s.Enhanced) return "Mission is Native";
            if (!s.SideObjectives) return "off in Advanced";
            if (coop) return "not available in co-op yet";
            if (s.Density < 1) return "not on Relaxed";
            return null;
        }

        public static string SiteProblem(So01Flag f)
        {
            if (!f.Active) return "inactive flag";
            if (f.IsScenario) return "main objective flag";
            if (f.DistInsertion < So01ProbeModel.InsertionClear) return "within " + So01ProbeModel.InsertionClear.ToString("0", CultureInfo.InvariantCulture) + " m of insertion";
            if (f.NavmeshGap > So01ProbeModel.NavmeshTolerance) return "off the infantry navmesh (" + f.NavmeshGap.ToString("0.0", CultureInfo.InvariantCulture) + " m)";
            return null;
        }

        public static string RendezvousProblem(So02Rendezvous r)
        {
            if (r.IsScenario) return "main objective flag";
            if (!r.Land) return "no land route";
            if (r.Dist < RendezvousMin) return "closer than " + RendezvousMin.ToString("0", CultureInfo.InvariantCulture) + " m";
            return null;
        }

        public static string StealProblem(So02Site s)
        {
            if (s.LandVehicles <= 0) return "no land vehicle for the defenders";
            if (!s.Rendezvous.Any(r => RendezvousProblem(r) == null)) return "no rendezvous " + RendezvousMin.ToString("0", CultureInfo.InvariantCulture) + " m+ away by land";
            return null;
        }

        static List<T> Shuffle<T>(IEnumerable<T> items, Random rng)
        {
            var l = items.ToList();
            for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = l[i]; l[i] = l[j]; l[j] = t; }
            return l;
        }

        public static So02Plan Plan(So01Settings s, bool tiny, bool coop, IList<So02Site> sites, int seed)
        {
            var p = new So02Plan();
            string why = Problem(s, coop);
            if (why != null) { p.Notes.Add("side objectives: " + why); return p; }
            int want = CountFor(s, tiny);
            var rng = new Random(seed ^ 0x5032);       // own stream: the encounter plan's choices don't shift

            var ok = new List<So02Site>();
            foreach (var site in sites)
            {
                string w = SiteProblem(site.Flag);
                if (w == null) ok.Add(site);
                else if (!site.Flag.IsScenario) p.Notes.Add("side site " + site.Flag.Name + ": " + w);
            }
            var ordered = new List<So02Site>();
            ordered.AddRange(Shuffle(ok.Where(x => x.Guarded).OrderBy(x => x.Flag.Index), rng));
            ordered.AddRange(Shuffle(ok.Where(x => !x.Guarded).OrderBy(x => x.Flag.Index), rng));
            var steal = ordered.Where(x => StealProblem(x) == null).ToList();
            foreach (var x in ordered) { var w = StealProblem(x); if (w != null) p.Notes.Add("steal at " + x.Flag.Name + ": " + w); }

            var used = new HashSet<int>();
            var kinds = new[] { "steal", "intel" };
            for (int i = 0; i < want; i++)
            {
                string first = kinds[i % 2], second = kinds[(i + 1) % 2];
                var o = Make(first, steal, ordered, used, rng) ?? Make(second, steal, ordered, used, rng);
                if (o == null) { p.Notes.Add("side objectives: no site left for objective " + (i + 1) + " of " + want); break; }
                p.Objectives.Add(o);
            }
            if (want > 0 && p.Objectives.Count == 0 && ok.Count == 0) p.Notes.Add("side objectives: no eligible flag");
            return p;
        }

        static So02Objective Make(string kind, List<So02Site> steal, List<So02Site> all, HashSet<int> used, Random rng)
        {
            var pool = kind == "steal" ? steal : all;
            foreach (var site in pool)
            {
                if (used.Contains(site.Flag.Index)) continue;
                var o = new So02Objective { Kind = kind, Flag = site.Flag.Index, FlagName = site.Flag.Name, Reward = kind == "steal" ? "keep" : "recon" };
                if (kind == "steal")
                {
                    var rvs = Shuffle(site.Rendezvous.Where(r => RendezvousProblem(r) == null && !used.Contains(r.Flag)).OrderBy(r => r.Flag), rng);
                    if (rvs.Count == 0) continue;
                    o.Rendezvous = rvs[0].Flag; o.RendezvousName = rvs[0].Name;
                }
                used.Add(site.Flag.Index);
                return o;
            }
            return null;
        }

        // Steal progress: what the objective line says and whether it is done. distToRv < 0 = unknown.
        public static string StealState(bool dead, bool playerInside, float distToRv, string vehicle, string rv, out bool done)
        {
            done = false;
            if (dead) return "Optional: Steal the " + vehicle + " (destroyed)";
            if (playerInside && distToRv >= 0f && distToRv <= RendezvousRadius) { done = true; return "Optional: " + vehicle + " stolen, it's yours"; }
            if (playerInside) return "Optional: Drive the " + vehicle + " to " + rv;
            return "Optional: Steal the " + vehicle + ", take it to " + rv;
        }

        // Intel progress: seconds accumulate while the player is in range; returns the new progress.
        public static float IntelTick(float progress, bool inRange, float dt)
        {
            if (!inRange || dt <= 0f) return progress;
            return Math.Min(IntelSeconds, progress + dt);
        }

        public static bool InIntelRange(float groundDist, float dy, bool onFoot, bool alive)
        {
            return alive && onFoot && groundDist <= IntelRadius && Math.Abs(dy) <= IntelHeight;
        }

        public static string IntelText(string flag, float progress)
        {
            if (progress >= IntelSeconds) return "Optional: Intel grabbed at " + flag + ", enemies revealed";
            if (progress <= 0f) return "Optional: Grab the intel at " + flag;
            return "Optional: Grab the intel at " + flag + " (" + Math.Floor(progress).ToString("0", CultureInfo.InvariantCulture) + "/" + IntelSeconds.ToString("0", CultureInfo.InvariantCulture) + " s)";
        }

        // "TANK(Clone)" -> "TANK"
        public static string CleanName(string n)
        {
            if (string.IsNullOrEmpty(n)) return "vehicle";
            n = n.Replace("(Clone)", "").Trim();
            return n.Length == 0 ? "vehicle" : n;
        }
    }

    // SO-02b/c call-in rewards (fixed per objective, D6). Used once each from the squad wheel (hold LB) or the tactical
    // map wheel. Combat call-ins (paratroopers, close air support) alert nearby enemies and end stealth victory (D5).
    internal static class So02RewardModel
    {
        public const string Paras = "paras", Cas = "cas", Drop = "drop";
        public const int ParaBots = 4;
        public const float ParaHeight = 120f;          // drop altitude above the landing point (native AI chute: 13 m/s down)
        public const float ParaSnapMax = 8f;           // aimed point must be this close to walkable ground (clamped navmesh)
        public const float ParaRoofMargin = 4f;        // something more than this above the landing point = roof / overhang
        public const float AlertRadius = 150f;         // D5: enemy squads this close to a combat call-in are alerted
        public const float ClearRadius = 80f;          // paratroopers follow you once no enemy is alive this close to the drop
        public const float ClearTimeout = 120f;        // or this long after landing
        public const float FollowGap = 20f;            // re-issue the follow move when farther than this from the player
        public const float CasSeconds = 120f;          // close air support stays this long on station, then leaves
        public const float CasSpawnDistance = 800f;    // starts this far from the mark (was 1500 m: took too long to show up)
        public const float CasOnStation = 350f;        // within this of the mark = on station (the 120 s start, radio note)
        public const float CasMaxTransit = 75f;        // never reached the mark in this long: the 120 s start anyway
        public const float CasFlagRadius = 400f;       // attack the nearest flag this close to the mark, else fly to the mark

        // What completing an objective earns (call-ins only; "keep" and "recon" are applied on the spot).
        public static List<string> Earned(string kind, bool armyHasAttackHeli)
        {
            var r = new List<string>();
            if (kind == "steal") r.Add(Paras);
            else if (kind == "convoy") r.Add(armyHasAttackHeli ? Cas : Paras);   // SO-08
            else if (kind == "pilot" || kind == "radar") r.Add(armyHasAttackHeli ? Cas : Paras);   // SideOps
            else if (kind == "intel") r.Add(armyHasAttackHeli ? Cas : Paras);   // Nick 16 Dec: no earned vehicle drop any more
            return r;
        }

        // Heavy: finishing every side objective of the mission adds one more paratrooper squad (once). Was a vehicle
        // drop until Nick removed the earned vehicle drop (16 Dec: the Spec Ops VEHICLE DROPS setting replaces it).
        public static bool AllDoneBonus(int planned, int done) { return planned >= 2 && done >= planned; }

        public static string Label(string r)
        {
            switch (r) { case Paras: return "Paratroopers"; case Cas: return "Close air support"; case Drop: return "Vehicle drop"; default: return r; }
        }

        // On the ring of the icon wheels: one word and a picture.
        public static string Word(string r) { return r == Paras ? "Troops" : r == Cas ? "Gunship" : "Drop"; }
        public static string Art(string r) { return r == Paras ? "map-insertion" : r == Cas ? "vehicle-attack-helicopter" : "map-supply-point"; }

        public static string Detail(string r)
        {
            switch (r)
            {
                case Paras: return "A squad of " + ParaBots + " parachutes onto the point you mark, attacks there, then follows you. Alerts nearby enemies";
                case Cas: return "A friendly attack helicopter attacks the area you mark for " + CasSeconds.ToString("0", CultureInfo.InvariantCulture) + " s. Alerts nearby enemies";
                case Drop: return "No longer earned (Spec Ops VEHICLE DROPS setting instead)";
                default: return "";
            }
        }

        public static bool Aimed(string r) { return r == Paras || r == Cas; }
        public static bool Combat(string r) { return r == Paras || r == Cas; }

        // Why an aimed paratrooper drop can't land at the marked point (null = OK). snapGap < 0 = no walkable ground found.
        public static string ParaProblem(bool hasPoint, float snapGap, bool water, float roofAbove)
        {
            if (!hasPoint) return "Aim at the ground";
            if (snapGap < 0f || snapGap > ParaSnapMax) return "No walkable ground there";
            if (water) return "That's water";
            if (roofAbove > ParaRoofMargin) return "Under a roof or overhang";
            return null;
        }

        // When the dropped squad switches from attacking the drop point to following the player.
        public static bool FollowNow(bool landed, float sinceLanded, int enemiesNearDrop)
        {
            if (!landed) return false;
            return enemiesNearDrop == 0 || sinceLanded >= ClearTimeout;
        }

        public static bool NeedsFollowMove(float distToPlayer, float sinceLastMove)
        {
            return distToPlayer > FollowGap && sinceLastMove >= 8f;
        }

        // Ground vehicle drop: the attacker army's slots in this order (first one with a vehicle wins).
        public static readonly string[] DropSlots = { "Tank", "Apc", "JeepMachineGun", "Jeep" };
    }
}
