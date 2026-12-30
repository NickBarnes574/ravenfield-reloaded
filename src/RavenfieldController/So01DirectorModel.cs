// SO-01b Enhanced Spec Ops director: the pure part (no Unity; unit tested in tests/So01DirectorTests.cs).
// Settings (stored as Reloaded fields in the Spec Ops match settings), the encounter plan, the budget ledger, the
// clamped navmesh gap and the perf summary. The runtime (So01Director.cs) gathers native facts, asks Plan() what to
// create, and checks every creation against So01Ledger.Admit right before it creates anything.
// Every number here is PROVISIONAL (Nick, 14 Dec 22:20: "Treat all proposed population limits as provisional").
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RavenfieldController
{
    internal class So01Settings
    {
        // Keys live in MatchSettings.Fields under the Spec Ops mode. The "x:" prefix is Reloaded's own: the game's
        // ConfigurationData never sees these (MatchSettings.ApplyField ignores unknown prefixes).
        public const string KMission = "x:so01.mission", KDensity = "x:so01.density", KGarrisons = "x:so01.garrisons",
            KPatrols = "x:so01.patrols", KMarksmen = "x:so01.marksmen", KObservers = "x:so01.observers", KSeed = "x:so01.seed", KHeli = "x:so01.heli", KSide = "x:so01.side",
            // SO-04 (Nick 17 Dec, D8): each encounter has its own Advanced toggle, default On in Enhanced ("0" = off).
            KMines = "x:so04.mines", KAmbush = "x:so04.ambush", KHunter = "x:so04.hunter", KCounter = "x:so04.counter", KSpotter = "x:so04.spotter", KExfil = "x:so04.exfil",
            // SO-05 enemy drones (Nick 17 Dec, D8): own toggles, default On in Enhanced ("0" = off).
            KDroneObs = "x:so05.eobs", KDroneBomb = "x:so05.ebomb", KDroneFpv = "x:so05.efpv",
            // SO-06 support flares (Nick 25 Dec): one toggle per special flare, default On in Enhanced ("0" = off).
            KFlareParas = "x:so06.paras", KFlareVehicles = "x:so06.vehicles", KFlareAir = "x:so06.air",
            // SO-07 threat (Nick 25 Dec): enemy style (0 = random each mission) and one toggle per idea, default On in Enhanced.
            KStyle = "x:so07.style", KAlert = "x:so07.alert", KSearch = "x:so07.search", KExfilMoves = "x:so07.exfil", KIntel = "x:so07.intel", KOfficer = "x:so07.officer",
            // SO-08 enemy convoy (Nick 25 Dec): own toggle, default On in Enhanced ("0" = off), Standard/Heavy.
            KConvoy = "x:so08.convoy",
            // Downed pilot and radar sabotage (Nick 27 Dec): own toggles, default On in Enhanced ("0" = off), Standard/Brutal.
            KPilot = "x:side.pilot", KRadar = "x:side.radar",
            // SO-10 soldier tactics (Nick 27 Dec): one toggle, default On in Enhanced ("0" = off).
            KTactics = AiTacticsModel.KOn,
            // SO-09 dog teams (Nick 27 Dec): own toggle, default On in Enhanced ("0" = off).
            KDogs = "x:so09.dogs";
        public static readonly string[] So04Keys = { KMines, KAmbush, KHunter, KCounter, KSpotter, KExfil };
        public static readonly string[] So05Keys = { KDroneObs, KDroneBomb, KDroneFpv };
        public static readonly string[] So06Keys = { KFlareParas, KFlareVehicles, KFlareAir };
        public static readonly string[] So07Keys = { KStyle, KAlert, KSearch, KExfilMoves, KIntel, KOfficer };
        public static readonly string[] Densities = { "Relaxed", "Standard", "Brutal" };   // SO-11: the difficulty (was Light / Standard / Heavy)

        public bool Takeover = true;          // take over a squadmate when killed (Nick 25 Dec): Native and Enhanced, default On
        public bool Pda = true;               // PDA command view (Nick 26 Dec): Native and Enhanced, default On
        public bool Switch = true;            // switch to a living squadmate (Nick 26 Dec): Native and Enhanced, default On
        public bool Revive = true;            // revive wounded soldiers, both sides (Nick 27 Dec): Native and Enhanced, default On
        public bool Roles = true;             // squad specialists (Nick 26 Dec): Native and Enhanced, default On
        public bool Mortar = true;            // mortarman and mortar (Nick 27 Dec): Native and Enhanced, default On, part of the specialists
        public bool RoleSwitch = true;        // anyone can take over a fallen specialist's job (Nick 30 Dec): Native and Enhanced, default On
        public bool SquadSize = true;         // bigger squads get noticed sooner (Nick 30 Dec): Native and Enhanced, default On
        public bool Enhanced;                 // default Native (Nick D2)
        public int Density;                   // 0 Light (default), 1 Standard, 2 Heavy
        public bool Garrisons = true, Patrols = true, Marksmen = true, Observers = true;
        public int ThreatLimit = So11ThreatModel.ByDifficulty;   // SO-11: main threats per mission
        public bool EnemyMines = true;        // SO-11, not a setting: false when mines are not one of this mission's main threats
        public int Seed;                      // 0 = new encounter seed every match
        public bool AttackHeli;               // attack helicopter patrol (Nick 16 Dec: Advanced toggle, default Off, Standard/Heavy)
        public bool SideObjectives;           // SO-02a optional side objectives (Nick 16 Dec 04:53: default Off, Standard 1 / Heavy 2)
        public bool Mines = true, Ambushes = true, Hunters = true, Counters = true, Spotters = true, ExfilAmbush = true;   // SO-04
        public bool DroneObs = true, DroneBomb = true, DroneFpv = true;   // SO-05 enemy drones
        public bool FlareParas = true, FlareVehicles = true, FlareAir = true;   // SO-06 support flares
        public EnemyStyle Style;              // SO-07: Random = a different one each mission
        public bool Alert = true, Search = true, ExfilMoves = true, Intel = true, Officer = true;   // SO-07
        public bool Convoy = true;            // SO-08 enemy convoy
        public bool Pilot = true, Radar = true;   // SideOps: rescue a downed pilot, sabotage a radar
        public bool Tactics = true;           // SO-10 soldier tactics
        public bool Dogs = true;              // SO-09 dog handlers and attack dogs
        public bool DogWatch = true;          // same switch, but SO-11 leaves it alone: handlers on patrol are no main threat
        public int Insertion;                 // IM-05a: 0 on foot (default until the landings are proven, D5), 1 helicopter

        // IM-04: one row for enemy eyes in the air. It writes the two older switches, so saved settings keep working. The last
        // choice only shows for an old setup with the helicopter on and the observation drones off.
        public static readonly string[] AirRecon = { "Off", "Drones", "Drones and helicopter", "Helicopter only" };
        public int AirReconIndex { get { return DroneObs ? (AttackHeli ? 2 : 1) : (AttackHeli ? 3 : 0); } }
        public static int NextAirRecon(int now, int step) { return now == 3 ? (step > 0 ? 0 : 2) : ((now + step) % 3 + 3) % 3; }

        public static So01Settings From(IDictionary<string, string> f)
        {
            var s = new So01Settings();
            if (f == null) return s;
            string v; int i;
            if (f.TryGetValue(SquadTakeoverModel.KOn, out v)) s.Takeover = v != "0";
            if (f.TryGetValue(SquadSwitchModel.KOn, out v)) s.Switch = v != "0";
            if (f.TryGetValue(ReviveModel.KOn, out v)) s.Revive = v != "0";
            if (f.TryGetValue(PdaModel.KOn, out v)) s.Pda = v != "0";
            if (f.TryGetValue(SquadRolesModel.KOn, out v)) s.Roles = v != "0";
            if (f.TryGetValue(MortarModel.KOn, out v)) s.Mortar = v != "0";
            if (f.TryGetValue(SquadRolesModel.KSwitch, out v)) s.RoleSwitch = v != "0";
            if (f.TryGetValue(SquadStealthModel.KOn, out v)) s.SquadSize = v != "0";
            if (f.TryGetValue(KMission, out v)) s.Enhanced = v == "1";
            if (f.TryGetValue(KDensity, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) s.Density = Math.Max(0, Math.Min(2, i));
            if (f.TryGetValue(KGarrisons, out v)) s.Garrisons = v != "0";
            if (f.TryGetValue(KPatrols, out v)) s.Patrols = v != "0";
            if (f.TryGetValue(KMarksmen, out v)) s.Marksmen = v != "0";
            if (f.TryGetValue(KObservers, out v)) s.Observers = v != "0";
            if (f.TryGetValue(KHeli, out v)) s.AttackHeli = v == "1";
            if (f.TryGetValue(KSide, out v)) s.SideObjectives = v == "1";
            if (f.TryGetValue(KMines, out v)) s.Mines = v != "0";
            if (f.TryGetValue(KAmbush, out v)) s.Ambushes = v != "0";
            if (f.TryGetValue(KHunter, out v)) s.Hunters = v != "0";
            if (f.TryGetValue(KCounter, out v)) s.Counters = v != "0";
            if (f.TryGetValue(KSpotter, out v)) s.Spotters = v != "0";
            if (f.TryGetValue(KExfil, out v)) s.ExfilAmbush = v != "0";
            if (f.TryGetValue(KDroneObs, out v)) s.DroneObs = v != "0";
            if (f.TryGetValue(KDroneBomb, out v)) s.DroneBomb = v != "0";
            if (f.TryGetValue(KDroneFpv, out v)) s.DroneFpv = v != "0";
            if (f.TryGetValue(KFlareParas, out v)) s.FlareParas = v != "0";
            if (f.TryGetValue(KFlareVehicles, out v)) s.FlareVehicles = v != "0";
            if (f.TryGetValue(KFlareAir, out v)) s.FlareAir = v != "0";
            if (f.TryGetValue(KStyle, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) s.Style = (EnemyStyle)Math.Max(0, Math.Min((int)EnemyStyle.Ambush, i));
            if (f.TryGetValue(KAlert, out v)) s.Alert = v != "0";
            if (f.TryGetValue(KSearch, out v)) s.Search = v != "0";
            if (f.TryGetValue(KExfilMoves, out v)) s.ExfilMoves = v != "0";
            if (f.TryGetValue(KIntel, out v)) s.Intel = v != "0";
            if (f.TryGetValue(KOfficer, out v)) s.Officer = v != "0";
            if (f.TryGetValue(KConvoy, out v)) s.Convoy = v != "0";
            if (f.TryGetValue(KPilot, out v)) s.Pilot = v != "0";
            if (f.TryGetValue(KRadar, out v)) s.Radar = v != "0";
            if (f.TryGetValue(So11ThreatModel.KLimit, out v)) s.ThreatLimit = So11ThreatModel.ReadLimit(v);
            if (f.TryGetValue(KTactics, out v)) s.Tactics = v != "0";
            if (f.TryGetValue(KDogs, out v)) s.Dogs = s.DogWatch = v != "0";
            if (f.TryGetValue(ImInsertionModel.Key, out v)) s.Insertion = ImInsertionModel.Read(v);
            if (f.TryGetValue(KSeed, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) s.Seed = Math.Max(0, i);
            return s;
        }

        public So01Settings Copy() { return (So01Settings)MemberwiseClone(); }

        static string On(bool b) { return b ? "on" : "off"; }

        public override string ToString()
        {
            if (!Enhanced) return "Native" + (Takeover ? "" : ", squad takeover off") + (Roles ? "" : ", squad specialists off") + (RoleSwitch ? "" : ", role switching off") + (Mortar ? "" : ", mortar off") + (Switch ? "" : ", squad switch off");
            return "Enhanced " + Densities[Density] + " (main threats " + So11ThreatModel.LimitLabel(Density, ThreatLimit) + ", insertion " + ImInsertionModel.Methods[Insertion] + ", garrisons " + (Garrisons ? "on" : "off") + ", patrols " + (Patrols ? "on" : "off")
                + ", marksmen " + (Marksmen ? "on" : "off") + ", observers " + (Observers ? "on" : "off") + ", attack heli " + (AttackHeli ? "on" : "off") + ", side objectives " + (SideObjectives ? "on" : "off")
                + ", mines " + On(Mines) + ", road ambush " + On(Ambushes) + ", hunter-killer " + On(Hunters) + ", counterattack " + On(Counters) + ", mortar spotters " + On(Spotters) + ", exfil ambush " + On(ExfilAmbush)
                + ", enemy drones obs " + On(DroneObs) + " bomb " + On(DroneBomb) + " FPV " + On(DroneFpv) + ", flares paras " + On(FlareParas) + " vehicles " + On(FlareVehicles) + " air " + On(FlareAir) + ", convoy " + On(Convoy) + ", downed pilot " + On(Pilot) + ", radar " + On(Radar) + ", dogs " + On(Dogs) + ", soldier tactics " + On(Tactics)
                + ", style " + Style + ", rising alert " + On(Alert) + ", search " + On(Search) + ", moving exfil " + On(ExfilMoves) + ", unreliable intel " + On(Intel) + ", officer " + On(Officer) + ", seed " + (Seed == 0 ? "random" : Seed.ToString(CultureInfo.InvariantCulture)) + ")" + (Takeover ? "" : ", squad takeover off") + (Roles ? "" : ", squad specialists off") + (RoleSwitch ? "" : ", role switching off") + (Mortar ? "" : ", mortar off") + (Switch ? "" : ", squad switch off");
        }
    }

    internal class So01Encounter
    {
        public string Kind = "";               // garrison / patrol
        public int Target = -1;                // flag index (garrison) or loop index (patrol)
        public string TargetName = "";
        public int Bots;
        public List<string> Roles = new List<string>();   // per member: rifleman / marksman / observer (garrisons)
        public override string ToString()
        {
            return Kind + " @ " + TargetName + ", " + Bots + " bots" + (Roles.Any(r => r != "rifleman") ? " (" + string.Join(", ", Roles.ToArray()) + ")" : "");
        }
    }

    internal class So01Plan
    {
        public int Seed;
        public int Budget;                     // density budget: max cumulative AND living encounter actors
        public int Room;                       // what the live defender cap leaves at plan time
        public List<So01Encounter> Encounters = new List<So01Encounter>();
        public List<ImPost> Posts = new List<ImPost>();   // IM-02: garrisons, filled when you come near
        public List<string> Notes = new List<string>();   // why types or targets were skipped
        public int Bots { get { return Encounters.Sum(e => e.Bots); } }
        public bool Native { get { return Encounters.Count == 0 && Posts.Count == 0; } }
        public string NativeReason = "";       // set when the plan is empty
    }

    // Cumulative + living accounting. Living is refreshed by the runtime from the real actors before each Admit.
    internal class So01Ledger
    {
        public int Budget, Created, Living;
        public bool Disabled;                  // a runtime failure stops all further generation (Nick 21:20 safeguard)
        public string DisabledWhy = "";

        public string Admit(int bots, int defendersAlive, int cap)
        {
            if (Disabled) return "generation disabled after a failure (" + DisabledWhy + ")";
            if (bots <= 0) return "empty encounter";
            if (Created + bots > Budget) return "cumulative budget (" + Created + " created + " + bots + " > " + Budget + ")";
            if (Living + bots > Budget) return "living budget (" + Living + " alive + " + bots + " > " + Budget + ")";
            if (defendersAlive + bots > cap) return "defender cap (" + defendersAlive + " alive + " + bots + " > " + cap + ")";
            return null;
        }
        public void Record(int bots) { Created += bots; Living += bots; }
        public void Disable(string why) { if (!Disabled) { Disabled = true; DisabledWhy = why; } }
    }

    internal class So01PerfWindow
    {
        public int Frames;
        public float AvgFps, WorstMs, P99Ms, OnePctLowFps;
    }

    internal static class So01DirectorModel
    {
        // Extra infantry patrols beside garrisons, and without them (off, or no usable flag). Garrison soldiers have
        // their own limit (ImGarrisonModel.Living, IM-02).
        public static readonly int[] PatrolsWithPosts = { 1, 1, 2 }, PatrolsAlone = { 2, 2, 3 };
        public const int PatrolBots = So01ProbeModel.PatrolBots;             // 4 (native SpecOpsPatrol on foot, fixed)
        public const float MarksmanDetection = 1.5f;
        public const float PatrolWait = 300f;                                // an extra patrol waits this long for room under the enemy limit
        public const int HeliCrewMax = 3;                                    // pilot + up to 2 gunners (budget reserve)
        public const float HeliRoamClear = 400f;                             // roam only over flags this far from insertion
        public const float HeliSearch = 45f;            // IM-04: seconds at the last known position
        public const float HeliDelayMin = 180f, HeliDelayMax = 300f;         // seconds after the player takes control                         // x native maxDetectionDistance (day 150 m, night 90 m)

        // The most extra enemies alive at once that the density setting promises (patrols + posts).
        public static int Budget(int density) { int d = Math.Max(0, Math.Min(2, density)); return PatrolsWithPosts[d] * PatrolBots + ImGarrisonModel.Living[d]; }

        // Fisher-Yates with the encounter seed (System.Random: the native mission keeps using UnityEngine.Random).
        static List<T> Shuffle<T>(IEnumerable<T> items, Random rng)
        {
            var l = items.ToList();
            for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = l[i]; l[i] = l[j]; l[j] = t; }
            return l;
        }

        // Loops a patrol may use: infantry, >= 2 points, and the native start (the waypoint farthest from insertion)
        // outside the insertion clearance.
        public static string LoopProblem(So01Loop l)
        {
            if (l.Type != "Infantry") return "not an infantry loop";
            if (l.Points < 2) return "loop has " + l.Points + " point(s)";
            if (l.StartDistInsertion < So01ProbeModel.InsertionClear) return "loop start within " + So01ProbeModel.InsertionClear + " m of insertion";
            return null;
        }

        public static So01Plan Plan(So01Settings s, So01Mission m, IList<So01Flag> flags, IList<So01Loop> loops, int seed, int patrolChange = 0)
        {
            var p = new So01Plan { Seed = seed };
            if (!s.Enhanced) { p.NativeReason = "Mission is Native"; return p; }
            if (m.Coop) { p.NativeReason = "Enhanced is not available in co-op yet (SO-01d)"; return p; }
            var rng = new Random(seed);

            // Garrison flags: any eligible flag in seeded order (Nick 25 Dec: less predictable, so no turret flags first any
            // more). Flags far from every objective only when the closer ones are used up.
            var eligible = flags.Where(f => So01ProbeModel.Garrison(f).Eligible).ToList();
            var gFlags = new List<So01Flag>();
            gFlags.AddRange(Shuffle(eligible.Where(f => !So01ProbeModel.Far(f)).OrderBy(f => f.Index), rng));
            gFlags.AddRange(Shuffle(eligible.Where(So01ProbeModel.Far).OrderBy(f => f.Index), rng));
            if (!s.Garrisons) p.Notes.Add("garrisons: off in Advanced");
            else if (gFlags.Count == 0) p.Notes.Add("garrisons: no eligible flag" + (flags.Count > 0 ? " (" + string.Join("; ", flags.Select(f => So01ProbeModel.Garrison(f)).Where(v => !v.Eligible).Select(v => v.Target + ": " + v.Reason).Take(6).ToArray()) + ")" : ""));

            if (s.Garrisons) p.Posts = ImGarrisonModel.Posts(gFlags, s.Density, m.TinyMap, s.Observers, s.Marksmen);

            // Patrol loops: usable infantry loops, seeded order, each used once before any is reused.
            var usable = new List<int>();
            for (int i = 0; i < loops.Count; i++)
            {
                var why = LoopProblem(loops[i]);
                if (why == null) usable.Add(i);
                else if (loops[i].Type == "Infantry") p.Notes.Add("patrol loop " + i + ": " + why);
            }
            usable = Shuffle(usable, rng);
            if (!s.Patrols) p.Notes.Add("patrols: off in Advanced");
            else if (usable.Count == 0) p.Notes.Add("patrols: no usable infantry loop from the native generator");

            int maxP = Math.Max(0, (p.Posts.Count > 0 ? PatrolsWithPosts : PatrolsAlone)[s.Density] + patrolChange);
            p.Budget = maxP * PatrolBots + (s.AttackHeli && s.Density > 0 ? HeliCrewMax : 0);
            p.Room = Math.Max(0, Math.Min(p.Budget, So01ProbeModel.Cap(m) - m.NativeDefendersAlive));
            int left = p.Room;

            // Attack helicopter patrol: reserved first (it is the one the player opted into), once per match.
            if (s.AttackHeli)
            {
                string why = HeliProblem(s, m, flags);
                if (why != null) p.Notes.Add("attack helicopter: " + why);
                else if (left < HeliCrewMax) p.Notes.Add("attack helicopter: budget (" + left + " left, crew needs up to " + HeliCrewMax + ")");
                else
                {
                    var e = new So01Encounter { Kind = "heli", TargetName = "attack helicopter patrol", Bots = HeliCrewMax };
                    for (int i = 0; i < HeliCrewMax; i++) e.Roles.Add(i == 0 ? "pilot" : "gunner");
                    p.Encounters.Add(e);
                    left -= HeliCrewMax;
                }
            }
            if (s.Patrols && usable.Count > 0)
                for (int pt = 0; pt < maxP && left >= PatrolBots; pt++)
                {
                    int li = usable[pt % usable.Count];
                    var e = new So01Encounter { Kind = "patrol", Target = li, TargetName = "infantry loop " + li, Bots = PatrolBots };
                    for (int i = 0; i < PatrolBots; i++) e.Roles.Add("rifleman");
                    p.Encounters.Add(e);
                    left -= PatrolBots;
                }
            if (p.Native)
            {
                if (s.Patrols && usable.Count > 0 && p.Room < PatrolBots) p.NativeReason = "no budget: " + m.NativeDefendersAlive + " defenders alive vs cap " + So01ProbeModel.Cap(m);
                else if (!s.Garrisons && !s.Patrols) p.NativeReason = "every encounter type is off in Advanced";
                else p.NativeReason = "no supported encounter on this map";
            }
            return p;
        }

        public static string HeliProblem(So01Settings s, So01Mission m, IList<So01Flag> flags)
        {
            if (s.Density < 1) return "not on Relaxed";
            if (m.TinyMap) return "tiny map";
            if (m.ArmyAttackHelis <= 0) return "the defending army has no attack helicopter";
            if (RoamFlags(flags).Count == 0) return "no flag " + HeliRoamClear + " m or more from insertion";
            return null;
        }

        // Flags the helicopter may roam over (native Roam picks from the squad's roamingList; we trim it to these).
        public static List<int> RoamFlags(IList<So01Flag> flags)
        {
            return flags.Where(f => f.Active && f.DistInsertion >= HeliRoamClear).Select(f => f.Index).ToList();
        }

        // Seats to crew: the pilot seat and seats with mounted weapons, at most HeliCrewMax. Passenger seats stay empty.
        public static List<int> HeliCrew(IList<bool> seatHasWeapons)
        {
            var r = new List<int>();
            if (seatHasWeapons == null || seatHasWeapons.Count == 0) return r;
            r.Add(0);
            for (int i = 1; i < seatHasWeapons.Count && r.Count < HeliCrewMax; i++) if (seatHasWeapons[i]) r.Add(i);
            return r;
        }

        // Clamped navmesh gap: distance from a spawn position to the closest point ON the nearest navmesh triangle
        // (SO-01a used the triangle's centre, which over-reported gaps on large triangles). Worst over all positions;
        // -1 when any position has no navmesh node or no clamped point.
        public static float WorstGap(IList<float[]> positions, IList<float[]> clamped)
        {
            if (positions == null || clamped == null || positions.Count == 0 || positions.Count != clamped.Count) return -1f;
            float worst = 0f;
            for (int i = 0; i < positions.Count; i++)
            {
                var a = positions[i]; var b = clamped[i];
                if (a == null || b == null) return -1f;
                float dx = a[0] - b[0], dy = a[1] - b[1], dz = a[2] - b[2];
                worst = Math.Max(worst, (float)Math.Sqrt(dx * dx + dy * dy + dz * dz));
            }
            return worst;
        }

        // Closest point on a triangle (Ericson, Real-Time Collision Detection 5.1.5). The runtime uses the native
        // A* ClosestPointOnNode; this reference implementation lets the tests pin what "clamped" means.
        public static float[] ClosestOnTriangle(float[] p, float[] a, float[] b, float[] c)
        {
            float[] ab = Sub(b, a), ac = Sub(c, a), ap = Sub(p, a);
            float d1 = Dot(ab, ap), d2 = Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return a;
            float[] bp = Sub(p, b); float d3 = Dot(ab, bp), d4 = Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return Add(a, Mul(ab, d1 / (d1 - d3)));
            float[] cp = Sub(p, c); float d5 = Dot(ab, cp), d6 = Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return Add(a, Mul(ac, d2 / (d2 - d6)));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return Add(b, Mul(Sub(c, b), (d4 - d3) / ((d4 - d3) + (d5 - d6))));
            float den = 1f / (va + vb + vc), v = vb * den, w = vc * den;
            return Add(a, Add(Mul(ab, v), Mul(ac, w)));
        }
        static float[] Sub(float[] a, float[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        static float[] Add(float[] a, float[] b) { return new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] }; }
        static float[] Mul(float[] a, float s) { return new[] { a[0] * s, a[1] * s, a[2] * s }; }
        static float Dot(float[] a, float[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }

        // The role a marksman really got, from the weapon the native loadout pick gave it (truthful label).
        public static string MarksmanLabel(bool weaponIsFar, bool weaponIsSniper)
        {
            if (weaponIsFar && weaponIsSniper) return "marksman";
            if (weaponIsFar) return "long-range rifleman";
            return "rifleman (the defending army has no long-range AI primary)";
        }

        // Frame-time window -> average fps, worst frame, 99th percentile frame time and "1% low" fps
        // (average fps over the slowest 1% of frames, at least one frame).
        public static So01PerfWindow Perf(IList<float> frameMs)
        {
            var w = new So01PerfWindow();
            if (frameMs == null || frameMs.Count == 0) return w;
            w.Frames = frameMs.Count;
            double total = 0; foreach (var f in frameMs) total += f;
            w.AvgFps = total > 0 ? (float)(frameMs.Count * 1000.0 / total) : 0f;
            var sorted = frameMs.OrderByDescending(f => f).ToList();
            w.WorstMs = sorted[0];
            int n = Math.Max(1, (int)Math.Ceiling(sorted.Count * 0.01));
            w.P99Ms = sorted[n - 1];
            double slow = 0; for (int i = 0; i < n; i++) slow += sorted[i];
            w.OnePctLowFps = slow > 0 ? (float)(n * 1000.0 / slow) : 0f;
            return w;
        }
    }

    // Exfil crash fix (15 Dec). RavenM's HostExfilWhenDeadPatch transpiles ExfilHelicopter.Update and, on EA41, points
    // the "player not inside" branch at "call AllAttackersPickedUp" itself instead of the "ldarg.0" before it. Every frame
    // the player is outside the exfil helicopter the call then runs without its instance: endless NullReferenceExceptions
    // from AllAttackersPickedUp and a crash at exfil (single player too, since RavenM is always loaded). This moves any
    // label sitting on that call to the ldarg.0 just before it, which is what RavenM meant. No label on the call (vanilla
    // game, or a fixed RavenM) = nothing changes.
    internal static class ExfilIlRepair
    {
        public static int Repair(List<CodeInstruction> codes, string calleeName)
        {
            int moved = 0;
            for (int k = 1; k < codes.Count; k++)
            {
                var c = codes[k];
                var m = c.operand as MethodInfo;
                if ((c.opcode != OpCodes.Call && c.opcode != OpCodes.Callvirt) || m == null || m.Name != calleeName || m.IsStatic) continue;
                if (c.labels == null || c.labels.Count == 0) continue;
                if (codes[k - 1].opcode != OpCodes.Ldarg_0) continue;      // unexpected shape: leave it alone
                codes[k - 1].labels.AddRange(c.labels);
                moved += c.labels.Count;
                c.labels.Clear();
            }
            return moved;
        }
    }
}
