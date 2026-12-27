// SO-07 Enhanced Spec Ops threat: runtime (single player, Mission = Enhanced only). Rules are in So07ThreatModel.cs.
//   - enemy style: chosen when the mission starts (never told to the player). It changes the limits SO-01 (patrols), SO-04
//     (mines, ambushes) and SO-05 (drones) read, the native patrol vehicles (SpecOpsMode.patrolUseApc, a native flag) and
//     the support flare weights SO-06 reads.
//   - rising alert: time, finished objectives, contact, loud weapons (native Actor.IsHighlighted: every loud shot
//     highlights the shooter) and explosions the team caused. It changes SO-04 / SO-05 / SO-06 limits and says so by radio.
//   - search: the native "search and destroy" (an Attack order on the player's squad) always knows where the squad is, even
//     when nobody sees it. Once nobody has seen the team for 20 s, patrols on foot search around the last known position
//     (native Move orders) and go back to their patrol if they find nothing. A new sighting can also send an idle patrol.
//     SO-04 does the same for its own groups.
//   - moving extraction: once per mission the native exfil helicopter may change to another native landing zone while it is
//     still out and enemies are at the first one. The helicopter, crew and boarded player stay invulnerable (native).
//   - unreliable intel: HQ reports outposts at the start (radio + maps). Some are missing, one may be empty. One
//     objective may have an extra garrison nobody mentions.
//   - enemy officer: the Comm. Officer of an assassination objective, otherwise a guard. He wears the native radio pack.
// Never touched: objectives, insertion, navmesh, map data. A failure stops SO-07 for the match; everything else goes on
// with its own neutral values.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So07Threat
    {
        class Hunt { public bool Searching, Chasing; public float ChaseAt, OrderedAt; public Vector3 Around; public int Step; public float Next, Turn; }
        internal class IntelMark { public Vector3 Pos; public string Name = ""; public bool Real, Confirmed; public So01Director.Garrison G; }

        static SpecOpsMode so;
        static So01Settings set;
        static int density;
        static System.Random rng;
        static bool on, begun, broken;
        static EnemyStyle style = EnemyStyle.Regular, lastStyle = EnemyStyle.Random;
        public static int Seed { get; private set; }

        static readonly So07Alert alert = new So07Alert();
        static int level, objectivesSeen, saidUp;
        static bool saidDown;
        static float playStart = -1f, nextTick, lastBlast;
        static readonly HashSet<So01Director.Garrison> watchful = new HashSet<So01Director.Garrison>();
        static readonly Dictionary<SpecOpsPatrol, Hunt> hunts = new Dictionary<SpecOpsPatrol, Hunt>();
        internal static bool IsOfficer(Actor a) { return a != null && a == officer; }   // Revive
        static Actor officer; static string officerWhere = ""; static int officerState; static bool officerSaid;
        static readonly List<IntelMark> marks = new List<IntelMark>();
        static string intelLine;
        static bool diverted, divertDone, arriving; static float nextLz, lzLimit; static string lzWhy = "";

        static void Write(string s) { So01Director.Write(s); }
        static string Now() { return So01Director.Now(); }
        static bool Live { get { return on && !broken; } }

        public static void Reset()
        {
            UnhookSupport();
            so = null; set = null; on = begun = broken = false; style = EnemyStyle.Regular; Seed = 0;
            alert.Floor = alert.Heat = 0f; alert.LastEvent = -999f; level = objectivesSeen = saidUp = 0; saidDown = false;
            playStart = -1f; nextTick = lastBlast = 0f;
            watchful.Clear(); hunts.Clear(); marks.Clear(); intelLine = null;
            officer = null; officerWhere = ""; officerState = 0; officerSaid = false;
            diverted = divertDone = arriving = false; nextLz = 0f; lzWhy = "";
        }

        // ---------- what the other parts read (neutral when SO-07 is off or stopped) ----------
        static So07Style St { get { return Live ? So07ThreatModel.Of(style) : So07ThreatModel.Of(EnemyStyle.Regular); } }
        static int Level { get { return Live && set.Alert ? level : 1; } }      // 1 = the plain SO-04 / SO-05 / SO-06 values
        public static EnemyStyle StyleNow { get { return Live ? style : EnemyStyle.Regular; } }
        public static bool Searching { get { return Live && set.Search; } }
        public static int PatrolChange { get { return St.Patrols; } }
        public static int MineLines(int table) { return So07ThreatModel.Count(table, St.MineLines, density); }
        public static int Ambushes(int table) { return So07ThreatModel.Count(table, St.Ambushes, density); }
        public static int Hunters(int table) { return table + So07ThreatModel.ExtraHunters(Level, density); }
        // Room for the extra hunter team a full alert allows, so it never takes the exfil ambush's place.
        public static int ExtraResponse { get { return Live && set.Alert ? So07ThreatModel.ExtraHunters(3, density) : 0; } }
        public static float HunterContactScale { get { return So07ThreatModel.HunterContactScale(Level, officerState); } }
        public static float CounterChance(float table) { return So07ThreatModel.CounterChance(table, Level); }
        public static int Drones(DroneType t, int table) { return So07ThreatModel.Count(table, t == DroneType.Recon ? St.Obs : t == DroneType.Bomb ? St.Bomb : St.Fpv, density); }
        public static float DroneCooldown { get { return So07ThreatModel.DroneCooldown(Level, Live ? style : EnemyStyle.Regular); } }
        // The helicopter was sent to another landing zone and isn't near it yet (SO-04 waits with its exfil ambush).
        public static bool ExfilRerouted { get { return Live && diverted && !arriving; } }
        public static List<IntelMark> Marks { get { return marks; } }

        // ---------- start: seed and style, before the native patrols appear ----------
        public static void Early(SpecOpsMode mode, So01Settings s, bool coop)
        {
            if (mode == null || s == null || !s.Enhanced || coop) return;
            so = mode; set = s; density = s.Density;
            Seed = s.Seed != 0 ? s.Seed : (int)((uint)Environment.TickCount % 999999u) + 1;
            rng = new System.Random(Seed ^ 0x7070);
            style = So07ThreatModel.Pick(s.Style, Seed, s.Seed != 0, lastStyle, FlaresOn(s));
            lastStyle = style;
            on = true;
            HookSupport();
            if (St.Apc) { mode.patrolUseApc = true; mode.patrolUseAttackBoat = true; }
            Write("SO-07 threat: enemy style " + St.Label + (s.Style == EnemyStyle.Random ? " (random)" : " (chosen)") + ", seed " + Seed);
        }

        // Airborne needs something that comes from the air: paratroopers (every density) or helicopters (not on Light).
        static bool FlaresOn(So01Settings s) { return s.FlareParas || (s.FlareAir && s.Density > 0); }

        // SO-06 creates the support; the style and the alert level only decide what comes and how often.
        static void HookSupport()
        {
            So06Support.KindWeight = kind => Live ? So07ThreatModel.Weight(style, kind, Level) * So11Threats.FlareWeight(kind) : 1f;
            So06Support.CooldownScale = () => Live ? So07ThreatModel.Cooldown(Level, officerState) : 1f;
            So06Support.ExtraCalls = () => So07ThreatModel.ExtraCalls(Level, density);
            So06Support.CallSucceeded -= OnSupport;
            So06Support.CallSucceeded += OnSupport;
            So08Convoy.Chance = () => Live ? So07ThreatModel.ConvoyWeight(style) : 1f;   // SO-08 clears it in its own Reset
        }

        static void UnhookSupport()
        {
            So06Support.KindWeight = null; So06Support.CooldownScale = null; So06Support.ExtraCalls = null;
            So06Support.CallSucceeded -= OnSupport;
        }

        static void OnSupport(string kind) { if (Live && begun && set.Alert) alert.Add(So07ThreatModel.Report, Time.time); }

        // ---------- after the SO-01 / SO-04 / SO-05 setup ----------
        public static void Begin(List<So01Flag> flags)
        {
            if (!Live || begun) return;
            begun = true;
            try
            {
                if (set.Intel) Intel(flags);
                if (set.Officer) Officer();
            }
            catch (Exception e) { Stop("setup", e); }
        }

        static void Intel(List<So01Flag> flags)
        {
            var spawns = ActorManager.instance.spawnPoints;
            var real = new Dictionary<int, So01Director.Garrison>();
            foreach (var g in So01Director.garrisons) { int i = Array.IndexOf(spawns, g.Spawn); if (i >= 0) real[i] = g; }
            var empty = flags.Where(f => f.Active && !f.IsScenario && !real.ContainsKey(f.Index) && f.DistInsertion >= So01ProbeModel.InsertionClear && f.Index < spawns.Length && spawns[f.Index] != null).Select(f => f.Index).ToList();
            // IM-02 plans a post at every usable flag, so the flag the intel can be wrong about is one of them, left empty.
            So01Director.Garrison spareFlag = null;
            if (empty.Count == 0 && real.Count >= 3)
            {
                var i = real.Keys.OrderBy(x => x).ElementAt(rng.Next(real.Count));
                spareFlag = real[i]; real.Remove(i); empty.Add(i);
            }
            var p = So07ThreatModel.Intel(real.Keys.OrderBy(x => x).ToList(), empty, rng);
            if (spareFlag != null && p.False >= 0) So01Director.garrisons.Remove(spareFlag);   // no soldiers there this mission
            foreach (var i in p.Reported)
            {
                So01Director.Garrison g; real.TryGetValue(i, out g);
                marks.Add(new IntelMark { Pos = spawns[i].transform.position, Name = spawns[i].shortName, Real = g != null, G = g });
            }
            intelLine = So07ThreatModel.IntelLine(marks.Select(m => m.Name).ToList());
            Write("SO-07 intel: reported " + (marks.Count == 0 ? "nothing" : string.Join(", ", marks.Select(m => m.Name + (m.Real ? "" : " (EMPTY)")).ToArray()))
                + "; not reported " + (p.Missing.Count == 0 ? "none" : string.Join(", ", p.Missing.Select(i => spawns[i].shortName).ToArray())));

            // One objective guarded more heavily than anyone says.
            if (density < 1) return;
            if (rng.NextDouble() >= So07ThreatModel.StrongholdChance) { Write("SO-07 stronghold: none this mission"); return; }
            var sc = so.activeScenarios != null ? so.activeScenarios.Where(x => x != null && x.spawn != null).ToList() : new List<SpecOpsScenario>();
            if (sc.Count == 0) return;
            var at = sc[rng.Next(sc.Count)].spawn;
            var e = new So01Encounter { Kind = "garrison", Target = Array.IndexOf(spawns, at), TargetName = at.shortName + " (extra objective guards)", Bots = So07ThreatModel.StrongholdBots };
            for (int i = 0; i < e.Bots; i++) e.Roles.Add("rifleman");
            if (set.Marksmen) e.Roles[e.Bots - 1] = "marksman";
            Write("SO-07 stronghold: " + e);
            So01Director.AddGarrison(so, at, e);
        }

        static void Officer()
        {
            if (density < 1) return;
            foreach (var sc in so.activeScenarios ?? new List<SpecOpsScenario>())
                if (sc is AssassinateScenario)
                {
                    officer = So01Director.Field(sc, "targetActor") as Actor;   // already named and wearing the radio pack
                    officerWhere = "the assassination target at " + sc.spawn.shortName;
                }
            if (officer == null)
            {
                var cands = new List<KeyValuePair<string, Actor>>();
                foreach (var g in So01Director.garrisons)
                {
                    var a = g.Actors.FirstOrDefault(x => x != null && !x.dead && x != g.Observer && x != g.Marksman);
                    if (a != null) cands.Add(new KeyValuePair<string, Actor>("garrison " + g.Name, a));
                }
                // Objective soldiers too: most garrisons have no soldiers yet at the mission start (IM-02).
                foreach (var sc in so.activeScenarios ?? new List<SpecOpsScenario>())
                {
                    var a = sc.actors != null ? sc.actors.FirstOrDefault(x => x != null && !x.dead) : null;
                    if (a != null) cands.Add(new KeyValuePair<string, Actor>("objective " + sc.spawn.shortName, a));
                }
                if (cands.Count == 0) { Write("SO-07 officer: nobody to promote"); return; }
                var c = cands[rng.Next(cands.Count)];
                officer = c.Value; officerWhere = c.Key;
                officer.name = "Cpt. " + officer.name;
                if (so.commOfficerAccessory != null) officer.AddAccessory(so.commOfficerAccessory);
            }
            officerState = 1;
            Write("SO-07 officer: " + officer.name + ", " + officerWhere);
        }

        // ---------- live ----------
        public static void Update(SpecOpsMode mode)
        {
            if (!Live || !begun || mode != so) return;
            try
            {
                if (!So01Director.Bool(so, "gameIsRunning")) return;
                float t = Time.time;
                if (playStart < 0f) { playStart = t; nextTick = t; }
                if (diverted) Fly();
                if (t < nextTick) return;
                float dt = Mathf.Clamp(t - nextTick + 0.5f, 0f, 2f);
                nextTick = t + 0.5f;
                bool contact = t - ImAwareness.LastSeen < 1.6f;
                bool exfil = So01Director.Bool(so, "exfiltrationSpawned");
                Talk(t);
                OfficerTick();
                IntelTick();
                if (set.Alert && !exfil) AlertTick(dt, t, contact);
                if (set.Search) Search(t, exfil);
                if (exfil && set.ExfilMoves && !divertDone) Divert(t);
            }
            catch (Exception e) { Stop("update", e); }
        }

        static void Stop(string what, Exception e)
        {
            broken = true; marks.Clear();
            Write("[" + Now() + "] SO-07 FAILED in " + what + ", stopped for this match (everything else goes on): " + e);
            Plugin.Log.LogWarning("[SO07] " + what + " failed, stopped: " + e.Message);
        }

        static void Talk(float t)
        {
            if (intelLine != null && t - playStart > 16f) { So04Encounters.Say("p eyes intel", intelLine); intelLine = null; }
            if (officerState == 1 && !officerSaid && t - playStart > 34f)
            {
                officerSaid = true;
                So04Encounters.Say("p eyes intel", "One of their officers is running the response. Look for the radio pack. Without him they'll be slower.");
            }
        }

        // ---------- alert ----------
        internal static void OnExplosion(Actor source)
        {
            if (!Live || !begun || playStart < 0f || !set.Alert || source == null || source.team != so.attackingTeam) return;
            if (Time.time - lastBlast < So07ThreatModel.BlastGap) return;
            lastBlast = Time.time;
            alert.Add(So07ThreatModel.Blast, lastBlast);
        }

        static void AlertTick(float dt, float t, bool contact)
        {
            int done = so.activeObjectives != null ? so.activeObjectives.Count(o => o.objective != null && o.objective.isCompleted) : 0;
            if (done > objectivesSeen) { alert.Permanent(So07ThreatModel.ObjectiveDone * (done - objectivesSeen)); objectivesSeen = done; }
            bool noise = so.attackerActors != null && so.attackerActors.Any(a => a != null && !a.dead && a.IsHighlighted());
            alert.Tick(dt, t, contact, noise, officerState > 0, So11ThreatModel.Rate(density));
            int l = So07ThreatModel.NextLevel(level, alert.Score);
            if (l != level)
            {
                Write("[" + Now() + "] ALERT " + So07ThreatModel.LevelNames[level] + " -> " + So07ThreatModel.LevelNames[l] + " (score " + alert.Score.ToString("0") + ", " + alert.Floor.ToString("0") + " of it permanent)");
                bool up = l > level;
                level = l;
                if (up && l > saidUp) { saidUp = l; So04Encounters.Say("p eyes", So07ThreatModel.LevelLine(l)); }
                else if (!up && !saidDown) { saidDown = true; So04Encounters.Say("p eyes", So07ThreatModel.LevelLine(0)); }
            }
            if (level >= 2)
                foreach (var g in So01Director.garrisons)
                    if (g.Alive && !g.Alerted && watchful.Add(g))
                        foreach (var ai in g.Squad.aiMembers) ai.modifier.maxDetectionDistance *= So07ThreatModel.WatchfulDetection;
        }

        // IM-02: the garrison was taken away; new soldiers start with normal eyesight again.
        internal static void Forget(So01Director.Garrison g) { watchful.Remove(g); }

        static void OfficerTick()
        {
            if (officerState != 1 || (officer != null && !officer.dead)) return;
            officerState = -1;
            Write("[" + Now() + "] OFFICER DOWN (" + officerWhere + "): slower support, slower hunter teams");
            So04Encounters.Say("p eyes", "That was their officer. They'll have a hard time getting organized now.");
        }

        // ---------- intel ----------
        static void IntelTick()
        {
            var a = LocalPlayer.actor;
            bool alive = a != null && !a.dead;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                if (m.Real && m.G.Cleared) { marks.RemoveAt(i); continue; }
                if (m.Confirmed || !alive || So01Director.Ground(a.Position(), m.Pos) > So07ThreatModel.ConfirmRadius) continue;
                if (m.Real) { m.Confirmed = true; continue; }
                marks.RemoveAt(i);
                Write("[" + Now() + "] intel was wrong about " + m.Name + " (player there)");
                So04Encounters.Say("p eyes intel", "Looks like the intel on " + m.Name + " was old. Nobody's there.");
            }
        }

        // ---------- search of the last known position (native and extra patrols on foot) ----------
        static readonly FieldInfo sad = AccessTools.Field(typeof(SpecOpsPatrol), "searchAndDestroy");

        static Hunt HuntOf(SpecOpsPatrol p)
        {
            Hunt h;
            if (!hunts.TryGetValue(p, out h)) { h = new Hunt(); hunts[p] = h; }
            return h;
        }

        // The next point to search, on the infantry navmesh; the raw point when nothing walkable is close.
        public static Vector3 SearchPoint(Vector3 last, int step, float turn)
        {
            var f = So07ThreatModel.SearchPoint(new[] { last.x, last.y, last.z }, step, turn);
            Vector3 p = new Vector3(f[0], f[1], f[2]), q;
            float gap = So01Director.SnapWalkable(p, out q);
            return gap >= 0f && gap < 40f ? q : last;
        }

        static void Move(Squad s, Vector3 p)
        {
            var o = new Order(Order.OrderType.Move, null, null, enabled: true);
            o.SetOverrideTargetPosition(p);
            s.AssignOrder(o);
        }

        static void StartSearch(SpecOpsPatrol p, Hunt h, Vector3 around, float t)
        {
            h.Searching = true; h.Around = around; h.OrderedAt = t; h.Step = 0; h.Turn = (float)(rng.NextDouble() * 6.28); h.Next = t + So07ThreatModel.SearchStep;
            if (!AiTactics.SearchStep(p.squad, h.Around, 0)) Move(p.squad, SearchPoint(h.Around, 0, h.Turn));
        }

        static void Search(float t, bool exfil)
        {
            if (sad == null) return;
            foreach (var p in so.activePatrols)
            {
                if (p == null || p.squad == null || p.squad.members.Count == 0 || p.squad.squadVehicle != null) continue;
                var h = HuntOf(p);
                bool chasing = (bool)sad.GetValue(p);
                if (chasing && !h.Chasing) h.ChaseAt = t;
                h.Chasing = chasing;
                // IM-03: what this patrol saw itself or was told, not what anyone anywhere knows.
                Vector3 pos; float at;
                if (!ImAwareness.Knows(p.squad, out pos, out at)) pos = p.squad.Leader().actor.Position();
                float unseen = t - Mathf.Max(at, h.ChaseAt);
                if (!h.Searching)
                {
                    if (chasing && unseen > So07ThreatModel.LoseSight && !exfil)
                    {
                        sad.SetValue(p, false);          // the native patrol goes back to search and destroy by itself when it sees the team
                        h.Chasing = false;
                        StartSearch(p, h, pos, t);
                        Write("[" + Now() + "] a patrol lost the team: searching the last known position");
                    }
                    continue;
                }
                if (chasing || (p.investigateOrder != null && p.squad.order == p.investigateOrder)) { h.Searching = false; continue; }   // found the team again, or answers a flare (native)
                if (at > h.OrderedAt && t - h.OrderedAt >= ImAwarenessModel.Gap && So01Director.Ground(h.Around, pos) > ImAwarenessModel.Same) { StartSearch(p, h, pos, t); continue; }   // seen somewhere else
                if (t < h.Next) continue;
                h.Step++;
                if (h.Step >= So07ThreatModel.SearchSteps)
                {
                    h.Searching = false;
                    bool night = GameManager.GameParameters().nightMode;
                    foreach (var ai in p.squad.aiMembers)
                    {
                        ai.modifier.canSprint = false;
                        ai.ActivateSlowTargetDetection((night ? SpecOpsMode.DETECTION_RATE_NIGHT : SpecOpsMode.DETECTION_RATE_DAY) * SpecOpsMode.DETECTION_RATE_PATROL_MULTIPLIER);
                    }
                    p.squad.SetNotAlert(limitSpeed: true);
                    p.squad.AssignOrder(p.patrolOrder);
                    Write("[" + Now() + "] a patrol gave up the search and went back to its route");
                    continue;
                }
                h.Next = t + So07ThreatModel.SearchStep;
                if (!AiTactics.SearchStep(p.squad, h.Around, h.Step)) Move(p.squad, SearchPoint(h.Around, h.Step, h.Turn));
            }
        }

        // IM-04: the helicopter patrol lost the team. The native attack order would keep telling it where the team is.
        public static bool LostSight(SpecOpsPatrol p, out Vector3 last)
        {
            last = Vector3.zero;
            if (!Searching || sad == null || p == null || p.squad == null) return false;
            var h = HuntOf(p);
            bool chasing = (bool)sad.GetValue(p);
            if (chasing && !h.Chasing) h.ChaseAt = Time.time;
            h.Chasing = chasing;
            float at;
            if (!chasing || !ImAwareness.Knows(p.squad, out last, out at) || Time.time - Mathf.Max(at, h.ChaseAt) <= So07ThreatModel.LoseSight) return false;
            sad.SetValue(p, false); h.Chasing = false;
            return true;
        }
        public static bool ChasingNow(SpecOpsPatrol p) { return sad != null && (bool)sad.GetValue(p); }

        // IM-03: a report reached an unaware foot patrol: it goes there and searches. False = it is busy.
        public static bool Investigate(SpecOpsPatrol p, Vector3 at)
        {
            if (!Searching || sad == null || p == null || p.squad == null || p.squad.members.Count == 0) return false;
            var h = HuntOf(p);
            if (h.Searching || (bool)sad.GetValue(p) || (p.investigateOrder != null && p.squad.order == p.investigateOrder)) return false;
            p.squad.SetAlert();
            StartSearch(p, h, at, Time.time);
            return true;
        }

        // SO-09: the dog of a searching patrol has a trail. They follow it instead of their own search and go on searching where it ends.
        public static bool IsSearching(SpecOpsPatrol p) { Hunt h; return Searching && p != null && hunts.TryGetValue(p, out h) && h.Searching; }
        public static void FollowDog(SpecOpsPatrol p, Vector3 at)
        {
            if (!IsSearching(p)) return;
            var h = hunts[p];
            h.Around = at; h.Step = 0; h.OrderedAt = Time.time; h.Next = Time.time + So07ThreatModel.SearchStep;
            Move(p.squad, at);
        }

        // ---------- moving extraction ----------
        static readonly FieldInfo fHeli = AccessTools.Field(typeof(ExfilHelicopter), "helicopter"), fSquad = AccessTools.Field(typeof(ExfilHelicopter), "squad"),
            fPilot = AccessTools.Field(typeof(ExfilHelicopter), "pilotAi"), fLz = AccessTools.Field(typeof(ExfilHelicopter), "landingPosition"),
            fApproach = AccessTools.Field(typeof(ExfilHelicopter), "onApproach"), fEntries = AccessTools.Field(typeof(ObjectiveUi), "entries");

        static int EnemiesNear(Vector3 p, float r)
        {
            int n = 0;
            foreach (var a in ActorManager.instance.actors)
                if (a != null && !a.dead && a.team == so.defendingTeam && So01Director.Ground(a.Position(), p) <= r) n++;
            return n;
        }

        static void Divert(float t)
        {
            if (t < nextLz) return;
            nextLz = t + 1f;
            var ex = So01Director.Field(so, "exfil") as ExfilHelicopter;
            var heli = ex != null ? fHeli.GetValue(ex) as Helicopter : null;
            var squad = ex != null ? fSquad.GetValue(ex) as Squad : null;
            var pilot = ex != null ? fPilot.GetValue(ex) as AiActorController : null;
            var me = LocalPlayer.actor;
            if (heli == null || squad == null || pilot == null || me == null || me.dead) return;
            var lz = (Vector3)fLz.GetValue(ex);
            float dist = So01Director.Ground(heli.transform.position, lz);
            if (dist > 800f) return;                     // too early to call it
            int hot = EnemiesNear(lz, So07ThreatModel.LzHotRadius);
            float mine = So01Director.Ground(me.Position(), lz);
            var why = So07ThreatModel.DivertProblem(diverted, squad.scriptedLanding, heli.playerIsInside, dist, hot, mine);
            if (why != null)
            {
                if (squad.scriptedLanding || heli.playerIsInside || dist < So07ThreatModel.DivertMinHeli) { divertDone = true; Write("[" + Now() + "] extraction stays: " + (lzWhy != "" ? lzWhy : why)); }
                else lzWhy = why;
                return;
            }
            divertDone = true;                           // one roll per mission
            float chance = So07ThreatModel.DivertChance[Math.Max(0, Math.Min(2, density))];
            if (rng.NextDouble() >= chance) { Write("[" + Now() + "] extraction stays although the landing zone is hot (" + hot + " enemies): chance " + (chance * 100f).ToString("0") + "%"); return; }
            // Only a zone at the same flag or one with a native land route from it: never one the player can't walk to.
            var from = ActorManager.instance.spawnPoints.Where(sp => sp != null && sp.HasAnyHelicopterLandingZone())
                .OrderBy(sp => sp.GetAllHelicopterLandingZones().Min(z => (z.position - lz).sqrMagnitude)).FirstOrDefault();
            Vector3 best = Vector3.zero; float bs = -1f; string name = "";
            foreach (var sp in ActorManager.instance.spawnPoints)
            {
                if (sp == null || !sp.HasAnyHelicopterLandingZone() || (sp != from && !SpawnPointNeighborManager.HasLandConnection(from, sp))) continue;
                foreach (var z in sp.GetAllHelicopterLandingZones())
                {
                    float s = So07ThreatModel.LzScore(So01Director.Ground(z.position, lz), So01Director.Ground(z.position, me.Position()), EnemiesNear(z.position, So07ThreatModel.LzHotRadius));
                    if (s > bs) { bs = s; best = z.position; name = sp.shortName; }
                }
            }
            if (bs < 0f) { Write("[" + Now() + "] extraction stays: the landing zone is hot (" + hot + " enemies) but there is no better one near the player"); return; }

            var entry = ExfilEntry(lz);
            fLz.SetValue(ex, best);
            // onApproach stays on from here: off, the native code would snap the helicopter up to its first altitude limit.
            // Fly() below keeps it high until it is close, then native landing takes over (40 m from the new zone).
            fApproach.SetValue(ex, true);
            lzLimit = ExfilHelicopter.CalculateFlightAltitudeLimit(heli.transform.position, best);
            pilot.targetFlightHeight = 80f;
            Move(squad, best);
            if (entry != null) entry.SetWorldTarget(best + Vector3.up);
            diverted = true; arriving = false;
            Write("[" + Now() + "] EXTRACTION MOVED to " + name + ": " + hot + " enemies at the first landing zone, helicopter " + dist.ToString("0") + " m out, new zone " + So01Director.Ground(best, me.Position()).ToString("0")
                + " m from the player" + (entry == null ? " (objective marker NOT found)" : ""));
            So04Encounters.Say("p eyes", "Landing zone is too hot! The helicopter is moving to " + name + ". Get over there!");
        }

        // The native "Exfiltrate" objective: the entry whose target is the old landing zone.
        static ObjectiveEntry ExfilEntry(Vector3 lz)
        {
            var l = ObjectiveUi.instance != null && fEntries != null ? fEntries.GetValue(ObjectiveUi.instance) as List<ObjectiveEntry> : null;
            return l == null ? null : l.LastOrDefault(e => e != null && e.hasWorldTarget && e.targetTransform == null && !e.isCompleted && (e.targetPosition - (lz + Vector3.up)).sqrMagnitude < 1f);
        }

        // After the change: high over the terrain on the way, low for the approach (what the native code does the first time).
        static void Fly()
        {
            if (arriving) return;
            var ex = So01Director.Field(so, "exfil") as ExfilHelicopter;
            var heli = ex != null ? fHeli.GetValue(ex) as Helicopter : null;
            var pilot = ex != null ? fPilot.GetValue(ex) as AiActorController : null;
            if (heli == null || pilot == null) return;
            if (So01Director.Ground(heli.transform.position, (Vector3)fLz.GetValue(ex)) < 250f) { arriving = true; pilot.targetFlightHeight = 40f; return; }
            if (heli.transform.position.y < lzLimit)
            {
                var v = heli.rigidbody.velocity;
                if (v.y < 6f) { v.y = 6f; heli.rigidbody.velocity = v; }
            }
        }

        public static string Summary()
        {
            if (!on) return "";
            return "; SO-07: style " + So07ThreatModel.Of(style).Label + ", alert " + So07ThreatModel.LevelNames[level] + " (" + alert.Score.ToString("0") + ")"
                + ", officer " + (officerState > 0 ? "alive" : officerState < 0 ? "killed" : "none") + ", extraction " + (diverted ? "moved" : "not moved") + (broken ? ", STOPPED after a failure" : "");
        }
    }
}
