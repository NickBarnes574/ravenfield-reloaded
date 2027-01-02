// SO-04 Enhanced Spec Ops enemy encounters and road mines: runtime (single player, Mission = Enhanced only).
// Plan docs/so-04/SO-04_ENCOUNTERS_PLAN.md; Nick approved D1-D10 as recommended on 17 Dec 00:24 UTC. The pure rules are
// in So04EncounterModel.cs. Everything is created through native calls and lives in native Squads:
//   - road mines: this file picks the roads and spots, Minefields.cs has the mines themselves.
//   - road ambush: 4 bots beside a mine line / road stretch, waiting (native Move order to their spot, slow detection);
//     a vehicle with the player's team within 60 m, the mine, or native spotting -> native search and destroy.
//   - hunter-killer: after long contact, 4 Veterans from an unseen unused flag move on the last known position (native
//     last-seen extrapolation), then search and destroy once they see the player; they go home if they lose him.
//   - counterattack: after a Clear objective or a wiped garrison, by chance, 4 bots from a land-connected unseen flag
//     move to that flag and defend it. Completed objectives stay completed (native completion is latched).
//   - exfil ambush: when the exfil helicopter starts its approach, 4 bots from an unseen flag near the LZ attack. The
//     native helicopter, crew and boarded player are invulnerable, so extraction itself is never at risk.
//   - mortar spotter (D1 reverses the 14 Dec exclusion): the observer of the first garrison(s) calls a simulated off-map
//     battery while he himself has the player spotted: native Attack Boat mortar rounds dropped from above, walking in.
// Never touched: objectives, scenarios, native patrols, insertion, exfil, navmesh, map data. Every skip is logged with
// its reason; a runtime failure stops SO-04 for the match (already created actors keep native AI and are logged).
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So04Encounters
    {
        class Group
        {
            public string Kind = "", Name = "";
            public Squad Squad;
            public List<Actor> Actors = new List<Actor>();
            public SpawnPoint Home, Target;
            public Vector3 Spot, Ordered;   // Ordered = the contact they were last sent to
            public int Line = -1;
            public bool Triggered, Hunting, Returned, Defending;
            public float NextRefresh, Turn, HuntAt;
            public int Step;           // SO-07: search point around the last known position
            public float LostAt = -1f;  // hunters on a motorcycle: since when they ride to the last known position without seeing anyone
            public bool Riding { get { return Alive && Squad.HasSquadVehicle(); } }
            public bool Alive { get { return Squad != null && Squad.members != null && Squad.members.Count > 0; } }
        }

        class Spotter
        {
            public So01Director.Garrison G;
            public int State;          // 0 idle, 1 ranging, 2 firing, 3 cooldown
            public float At;
            public int Round, Salvos, Rounds, Skipped;
        }

        class PendingCounter { public SpawnPoint Target; public float At; public string Why = ""; }

        static SpecOpsMode so;
        static So01Settings set;
        static int density;
        static System.Random rng;
        static bool active, broken;
        static So01Ledger setupLedger, responseLedger;
        static readonly List<Group> groups = new List<Group>();
        static readonly List<Spotter> spotters = new List<Spotter>();
        static readonly List<PendingCounter> pending = new List<PendingCounter>();
        static readonly HashSet<object> clearsSeen = new HashSet<object>();
        static readonly HashSet<object> wipesSeen = new HashSet<object>();
        static readonly So04Contact contact = new So04Contact();
        static readonly List<KeyValuePair<string, string>> radio = new List<KeyValuePair<string, string>>();
        static float radioQueuedAt, nextContactCheck, playStart = -1f, hunterLastAt = -1f;
        static int huntersUsed, countersUsed, exfilUsed;
        static bool exfilDone, spottersReady;
        static int spotterMax;
        static GameObject mortarRound;
        static string mortarWhy = "";
        // IM-03: one shared look over the defenders (ImAwareness) instead of a scan of our own.
        static Vector3 lastKnown { get { return ImAwareness.LastKnown; } }
        static bool haveLastKnown { get { return ImAwareness.HasLastKnown; } }
        static float lastPlayerSeen { get { return ImAwareness.LastSeen; } }

        static void Write(string s) { So01Director.Write(s); }
        static string Now() { return So01Director.Now(); }
        static float[] F(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static Vector3 V(float[] f) { return new Vector3(f[0], f[1], f[2]); }

        public static void Reset()
        {
            so = null; set = null; active = false; broken = false; setupLedger = null; responseLedger = null;
            Minefields.Reset();
            groups.Clear(); spotters.Clear(); pending.Clear(); clearsSeen.Clear(); wipesSeen.Clear(); contact.Reset();
            radio.Clear();
            playStart = -1f; hunterLastAt = -1f; huntersUsed = countersUsed = exfilUsed = 0;
            exfilDone = spottersReady = false; spotterMax = 0;
            mortarRound = null; mortarWhy = "";
        }

        // ---------- setup (after the SO-01 plan, before garrisons are created) ----------
        public static void Begin(SpecOpsMode mode, So01Settings s, List<So01Flag> flags, List<So01Loop> loops, List<List<Vector3>> loopPaths, int seed)
        {
            if (mode == null || s == null || !s.Enhanced) return;
            so = mode; set = s; density = s.Density; rng = new System.Random(seed ^ 0x504);
            active = true;
            setupLedger = new So01Ledger { Budget = So07Threat.Ambushes(So04EncounterModel.Of(So04EncounterModel.AmbushMax, density)) * So04EncounterModel.SquadBots };
            responseLedger = new So01Ledger { Budget = So04EncounterModel.Of(So04EncounterModel.ResponseBudget, density) + So07Threat.ExtraResponse * So04EncounterModel.SquadBots };
            Write("SO-04 encounters: setup budget +" + setupLedger.Budget + " (road ambushes), response budget " + responseLedger.Budget
                + "; mine lines up to " + (s.Mines && s.EnemyMines ? So07Threat.MineLines(So04EncounterModel.Of(So04EncounterModel.MineLines, density)) : 0)
                + ", ambushes up to " + (s.Ambushes ? So07Threat.Ambushes(So04EncounterModel.Of(So04EncounterModel.AmbushMax, density)) : 0)
                + ", hunter-killers " + (s.Hunters ? So04EncounterModel.Of(So04EncounterModel.HunterMax, density) : 0)
                + ", counterattacks " + (s.Counters ? So04EncounterModel.Of(So04EncounterModel.CounterMax, density) : 0)
                + ", exfil ambush " + (s.ExfilAmbush ? So04EncounterModel.Of(So04EncounterModel.ExfilMax, density) : 0)
                + ", spotters " + (s.Spotters && s.Observers ? So04EncounterModel.Of(So04EncounterModel.SpotterMax, density) : 0));
            if (s.Mines) Minefields.Begin(mode, density, seed, s.EnemyMines);
            try { Road(flags, loops, loopPaths); }
            catch (Exception e) { Stop("road setup", e); }
        }

        static void Road(List<So01Flag> flags, List<So01Loop> loops, List<List<Vector3>> loopPaths)
        {
            int lines = set.Mines && set.EnemyMines ? So07Threat.MineLines(So04EncounterModel.Of(So04EncounterModel.MineLines, density)) : 0;
            int ambushes = set.Ambushes ? So07Threat.Ambushes(So04EncounterModel.Of(So04EncounterModel.AmbushMax, density)) : 0;
            if (Bool("tinyMap")) { Write("  road: tiny map, no mines or road ambushes"); return; }
            int n = Math.Max(lines, ambushes);
            if (n == 0) { Write("  road: mines and road ambushes off (or none at this density)"); return; }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var car = Roads(loopPaths.Where((x, i) => i < loops.Count && loops[i].Type == "Car").ToList());
            Minefields.SetRoads(car);
            var flagPos = ActorManager.instance.spawnPoints.Where(sp => sp != null).Select(sp => F(sp.transform.position)).ToList();
            var avoid = new List<float[]>();
            try { avoid.AddRange(So02Side.StealStarts().Select(F)); } catch { }
            try { foreach (var sp in ActorManager.instance.spawnPoints) if (sp != null) foreach (var lz in sp.GetAllHelicopterLandingZones()) avoid.Add(F(lz.position)); } catch { }
            avoid.AddRange(ImInsertion.Places(so).Select(F));      // you may still choose another way in
            var notes = new List<string>();
            float avoidR = Math.Max(So04EncounterModel.StealClear, So04EncounterModel.LzClear);
            var spots = So04EncounterModel.RoadSpots(car, F(so.attackerSpawnPosition), flagPos, avoid, avoidR, n, rng, notes, false, Width);
            if (spots.Count == 0 && car.Count > 0) spots = So04EncounterModel.RoadSpots(car, F(so.attackerSpawnPosition), flagPos, avoid, So04EncounterModel.RoadAvoidTight, n, rng, notes, false, Width, So04EncounterModel.RoadInsertionTight);
            Write("  road: " + car.Count + " road(s) between the insertion and the objectives (" + car.Sum(r => So08ConvoyModel.Length(r.ToList())).ToString("0") + " m), " + spots.Count + " spot(s) for " + lines + " mine line(s) and " + ambushes + " ambush(es), " + clock.ElapsedMilliseconds + " ms");
            foreach (var x in notes) Write("  skip road: " + x);
            for (int i = 0; i < spots.Count; i++)
            {
                if (i < lines) Minefields.LayLine(spots[i], i);
                if (i < ambushes) CreateAmbush(spots[i], i, i < lines);
            }
        }

        static bool Ground(Vector3 p, out Vector3 hit)
        {
            RaycastHit h;
            bool ok = Ground(p, out h);
            hit = ok ? h.point : p;
            return ok;
        }
        static bool Ground(Vector3 p, out RaycastHit h)
        {
            return Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out h, 60f, 4194305);   // level + terrain (native exfil mask)
        }

        // The roads you are likely to take: the car path from the insertion to the closest objectives and on from one to the
        // next. The native car loop is only a handful of waypoints hundreds of meters apart; up to 0.85.20.66 the mines lay
        // on the straight lines between them, mostly in open ground nobody drives over.
        static List<IList<float[]>> Roads(List<List<Vector3>> loops)
        {
            var r = new List<IList<float[]>>();
            var stops = new List<Vector3> { so.attackerSpawnPosition };
            var left = so.activeScenarios != null ? so.activeScenarios.Where(x => x != null && x.spawn != null).Select(x => x.spawn.transform.position).ToList() : new List<Vector3>();
            while (left.Count > 0)
            {
                var last = stops[stops.Count - 1];
                var near = left.OrderBy(p => So01Director.Ground(p, last)).First();
                left.Remove(near); stops.Add(near);
            }
            for (int i = 0; i + 1 < stops.Count; i++) Leg(r, stops[i], stops[i + 1]);
            if (r.Count == 0)
                foreach (var l in loops) for (int i = 0; i < l.Count && r.Count < 8; i++) Leg(r, l[i], l[(i + 1) % l.Count]);
            return r;
        }

        static void Leg(List<IList<float[]>> r, Vector3 a, Vector3 b)
        {
            Vector3 p, q; uint x, y;
            if (!So08Road.Snap(a, out p, out x) || !So08Road.Snap(b, out q, out y) || x != y || So01Director.Ground(p, q) < 50f) return;
            var road = So08Road.Now(p, q, x);
            if (road != null && road.Count > 1) r.Add(road.Select(F).ToList());
        }

        // How wide a car's way is here (4 to 24 m): mines are worth most where there is no room to go around.
        static float Width(So04RoadSpot s)
        {
            float w = 0f;
            Vector3 mid; uint any;
            if (!So08Road.Snap(V(s.Pos), out mid, out any)) return 24f;
            for (int side = -1; side <= 1; side += 2)
                for (float o = 2f; o <= 12f; o += 2f)
                {
                    var p = new Vector3(s.Pos[0] - s.Dir[2] * side * o, mid.y, s.Pos[2] + s.Dir[0] * side * o);
                    Vector3 q; uint area;
                    if (!So08Road.Snap(p, out q, out area) || So01Director.Ground(p, q) > 1f) break;
                    w += 2f;
                }
            return w;
        }

        // ---------- squads ----------
        static List<WeaponManager.WeaponEntry> AtPool()
        {
            try
            {
                return GameManager.instance.gameInfo.team[so.defendingTeam].availableWeapons.All()
                    .Where(w => w != null && w.usableByAi && (w.mainRole == Weapon.WeaponRole.RocketLauncher || w.mainRole == Weapon.WeaponRole.MissileLauncher)).ToList();
            }
            catch { return new List<WeaponManager.WeaponEntry>(); }
        }

        static void GiveAt(AiActorController ai, Actor a, Vector3 at, List<WeaponManager.WeaponEntry> pool)
        {
            var lo = ai.GetLoadout();
            var w = pool[UnityEngine.Random.Range(0, pool.Count)];
            switch (w.slot)
            {
                case WeaponManager.WeaponSlot.Primary: lo.primary = w; break;
                case WeaponManager.WeaponSlot.Secondary: lo.secondary = w; break;
                default: lo.gear1 = w; break;
            }
            a.SpawnAt(at, Quaternion.identity, lo);
        }

        // Creates bots at the positions in one native Squad. Throws on failure after removing what it made.
        internal static List<Actor> Bots(List<Vector3> at, bool veteran, bool slowDetect, bool antiTank, out string atNote)
        {
            atNote = "";
            var created = new List<Actor>();
            try
            {
                var pool = antiTank ? AtPool() : null;
                bool night = GameManager.GameParameters().nightMode;
                for (int i = 0; i < at.Count; i++)
                {
                    var a = ActorManager.instance.CreateAIActor(so.defendingTeam);
                    created.Add(a);
                    var ai = a.controller as AiActorController;
                    if (i == 0 && pool != null && pool.Count > 0) { GiveAt(ai, a, at[i], pool); atNote = ", anti-tank " + (a.weapons.FirstOrDefault(x => x != null && x.weaponEntry != null && (x.weaponEntry.mainRole == Weapon.WeaponRole.RocketLauncher || x.weaponEntry.mainRole == Weapon.WeaponRole.MissileLauncher)) is Weapon wp ? wp.weaponEntry.name : "?"); }
                    else a.SpawnAt(at[i], Quaternion.identity);
                    if (veteran) ai.skill = AiActorController.SkillLevel.Veteran;
                    if (slowDetect)
                    {
                        ai.modifier.maxDetectionDistance = night ? SpecOpsMode.DETECTION_DISTANCE_NIGHT : SpecOpsMode.DETECTION_DISTANCE_DAY;
                        ai.ActivateSlowTargetDetection(night ? SpecOpsMode.DETECTION_RATE_NIGHT : SpecOpsMode.DETECTION_RATE_DAY);
                    }
                }
                if (antiTank && (pool == null || pool.Count == 0)) atNote = ", no anti-tank weapon in the defending army";
                return created;
            }
            catch
            {
                foreach (var a in created) { try { if (a != null && !a.dead) a.KillSilently(); } catch { } }
                throw;
            }
        }

        static int Living(Func<Group, bool> which)
        {
            return groups.Where(which).Sum(g => g.Actors.Count(a => a != null && !a.dead));
        }

        static void CreateAmbush(So04RoadSpot spot, int i, bool paired)
        {
            string name = "road ambush " + i;
            // Beside the road on the infantry navmesh (closest point, the garrison method); try both sides.
            Vector3 q = Vector3.zero; bool ok = false;
            for (int t = 0; t < 2 && !ok; t++)
            {
                var want = V(So04EncounterModel.AmbushSpot(spot, rng));
                float gap = So01Director.SnapWalkable(want, out q);
                float fromRoad = So01Director.Ground(q, V(spot.Pos));
                ok = gap >= 0f && gap <= 8f && fromRoad >= 8f && fromRoad <= 45f && So01Director.Ground(q, so.attackerSpawnPosition) >= So04EncounterModel.RoadInsertionClear;
            }
            if (!ok) { Write("  skip " + name + ": no infantry navmesh 8-45 m beside the road at " + spot); return; }
            var at = new List<Vector3>();
            for (int k = 0; k < So04EncounterModel.SquadBots; k++)
            {
                Vector3 p = q + new Vector3(UnityEngine.Random.Range(-2.5f, 2.5f), 0f, UnityEngine.Random.Range(-2.5f, 2.5f)), s2;
                float g = So01Director.SnapWalkable(p, out s2);
                at.Add(g >= 0f && g < 3f ? s2 : q);
            }
            setupLedger.Living = Living(x => x.Kind == "ambush");
            var why = setupLedger.Admit(at.Count, So01Director.DefendersCounted(so.defendingTeam), So01ProbeModel.CapSingle);
            if (why != null) { Write("  skip " + name + ": " + why); return; }
            var grp = new Group { Kind = "ambush", Name = name, Spot = q, Line = paired ? i : -1 };
            List<Actor> made; string atNote;
            try
            {
                made = Bots(at, false, true, true, out atNote);
                var order = new Order(Order.OrderType.Move, null, null, enabled: true);
                order.SetOverrideTargetPosition(q);
                grp.Squad = new Squad(made, null, order, null, 0f);
                grp.Squad.allowRequestNewOrders = false;
                grp.Squad.SetNotAlert(limitSpeed: true);
            }
            catch (Exception e) { setupLedger.Disable(name + ": " + e.GetType().Name); Write("  FAILED " + name + ": " + e.Message + " (removed what was made; no more ambushes this match)"); return; }
            grp.Actors = made;
            setupLedger.Record(made.Count);
            groups.Add(grp);
            Write("  created " + name + ": " + made.Count + " bots " + So01Director.Ground(q, V(spot.Pos)).ToString("0") + " m beside " + spot + (paired ? " (on mine line " + i + ")" : "") + atNote
                + ". Setup ledger " + setupLedger.Created + "/" + setupLedger.Budget);
        }

        // A flag a response may come from: no objective, no garrison there now or wiped out there, no other live group's home, in the band, unseen.
        internal static SpawnPoint PickFlag(Vector3 from, float min, float max, SpawnPoint landTo, out string why, bool onFoot = false)
        {
            why = null;
            var used = new HashSet<SpawnPoint>(So01Director.garrisons.Where(g => g.Squad != null).Select(g => g.Spawn));
            foreach (var g in groups) if (g.Home != null) used.Add(g.Home);
            var cands = new List<SpawnPoint>();
            int band = 0, seen = 0, land = 0;
            uint area = onFoot ? ImInsertion.AreaAt(from) : 0;      // SO-09: a flag on a ship or an island is no use to somebody who walks
            foreach (var sp in ActorManager.instance.spawnPoints)
            {
                if (sp == null || !sp.isActiveAndEnabled || used.Contains(sp)) continue;
                if (so.scenarioAtSpawn != null && so.scenarioAtSpawn.ContainsKey(sp)) continue;
                if (sp == landTo) continue;
                float d = So01Director.Ground(sp.transform.position, from);
                if (!So04EncounterModel.InBand(d, min, max)) { band++; continue; }
                if (landTo != null && !SpawnPointNeighborManager.HasLandConnection(sp, landTo)) { land++; continue; }
                if (area != 0 && ImInsertion.AreaAt(sp.transform.position) != area) { land++; continue; }
                if (Seen(sp.transform.position)) { seen++; continue; }
                cands.Add(sp);
            }
            if (cands.Count == 0) { why = "no unused flag " + min.ToString("0") + "-" + max.ToString("0") + " m away" + (landTo != null || onFoot ? " with a land route" : "") + " out of sight (" + band + " out of range, " + land + " no land route, " + seen + " in sight)"; return null; }
            return cands.OrderBy(sp => So01Director.Ground(sp.transform.position, from)).First();
        }

        // Native searchlight-style eye line: any living attacker within 300 m with a clear line to the point.
        internal static bool Seen(Vector3 p)
        {
            if (so.attackerActors == null) return false;
            var at = p + Vector3.up * 1.5f;
            foreach (var a in so.attackerActors)
            {
                if (a == null || a.dead) continue;
                var eye = a.CenterPosition() + Vector3.up * 0.5f;
                if (Vector3.Distance(eye, at) > 300f) continue;
                if (!Physics.Linecast(eye, at, 8392705)) return true;
            }
            return false;
        }

        internal static List<Vector3> FlagPositions(SpawnPoint sp, int n)
        {
            var r = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Vector3.zero; bool ok = false;
                for (int t = 0; t < 4 && !ok; t++)
                {
                    p = sp.RandomSpawnPointPosition(sp.spawnpointContainer);
                    float g = So01Director.GapAt(p);
                    ok = g >= 0f && g <= So01ProbeModel.NavmeshTolerance;
                }
                if (!ok) return null;
                r.Add(p);
            }
            return r;
        }

        static Group Response(string kind, string name, SpawnPoint home, bool veteran)
        {
            var at = FlagPositions(home, So04EncounterModel.SquadBots);
            if (at == null) { Write("[" + Now() + "] skip " + name + ": " + home.shortName + " has no spawn position on the infantry navmesh"); return null; }
            responseLedger.Living = Living(x => x.Kind != "ambush");
            var why = responseLedger.Admit(at.Count, So01Director.DefendersCounted(so.defendingTeam), So01ProbeModel.CapSingle);
            if (why != null) { Write("[" + Now() + "] skip " + name + ": " + why); return null; }
            var grp = new Group { Kind = kind, Name = name, Home = home };
            string note;
            try
            {
                grp.Actors = Bots(at, veteran, false, false, out note);
                grp.Squad = new Squad(grp.Actors, home, new Order(Order.OrderType.Defend, home, home, enabled: true), null, 0f);
                grp.Squad.allowRequestNewOrders = false;
            }
            catch (Exception e) { responseLedger.Disable(name + ": " + e.GetType().Name); Write("[" + Now() + "] FAILED " + name + ": " + e.Message + " (removed what was made; no more responses this match)"); return null; }
            responseLedger.Record(grp.Actors.Count);
            groups.Add(grp);
            return grp;
        }

        static void SearchAndDestroy(Group g)
        {
            g.HuntAt = Time.time; g.LostAt = -1f;
            // The native patrol reaction (SpecOpsPatrol.SearchAndDestroy): attack the player's squad, sprinting, alert.
            var order = new Order(Order.OrderType.Attack, null, null, enabled: true);
            order.targetSquad = so.attackerSquad;
            foreach (var ai in g.Squad.aiMembers)
            {
                ai.modifier.canSprint = true;
                ai.modifier.maxDetectionDistance = SpecOpsMode.ALERT_DETECTION_DISTANCE;
                ai.DeactivateSlowTargetDetection();
            }
            g.Squad.AssignOrder(order);
            g.Squad.SetAlert();
            g.Hunting = true;
        }

        // ---------- live ----------
        public static void Update(SpecOpsMode mode)
        {
            Minefields.Update(mode);          // on its own: a failure here doesn't stop the mines, or the other way around
            if (!active || broken || mode == null || mode != so) return;
            try
            {
                float t = Time.time;
                if (playStart < 0f) { if (Bool("gameIsRunning")) playStart = t; else return; }
                if (!spottersReady) SetupSpotters();
                Ambushes();
                if (t >= nextContactCheck) { nextContactCheck = t + 1f; Contact(t); }
                Hunters(t);
                Counters(t);
                Exfil();
                Spotters(t);
                Radio(t);
            }
            catch (Exception e) { Stop("update", e); }
        }

        static void Stop(string what, Exception e)
        {
            broken = true;
            Write("[" + Now() + "] SO-04 FAILED in " + what + ", stopped for this match: " + e
                + ". Created so far stay with native AI: " + groups.Count + " group(s).");
            Plugin.Log.LogWarning("[SO04] " + what + " failed, stopped: " + e.Message);
        }

        static bool Bool(string field) { return So01Director.Bool(so, field); }

        // Ground vehicles (not aircraft, boats or turrets) with someone of the player's team aboard.
        static bool Ours(Vehicle v)
        {
            if (v == null || v.dead || ImInsertion.Owns(v) || v.isTurret || v is Helicopter || v is Airplane || v is Plane || v is Boat) return false;
            foreach (var s in v.seats) if (s != null && s.occupant != null && !s.occupant.dead && s.occupant.team == so.attackingTeam) return true;
            return false;
        }

        // From Minefields: the ambush at that line hears it.
        internal static void MineWentOff(int line)
        {
            foreach (var g in groups) if (g.Kind == "ambush" && g.Line == line && !g.Triggered) Trigger(g, "mine on its line went off");
        }

        static void Trigger(Group g, string why)
        {
            g.Triggered = true;
            SearchAndDestroy(g);
            Write("[" + Now() + "] " + g.Name + " sprung (" + why + "): native search and destroy");
            Say("p eyes", "Ambush on the road! Enemy infantry by the roadside.");
        }

        static void Ambushes()
        {
            foreach (var g in groups)
            {
                if (g.Kind != "ambush" || g.Triggered || !g.Alive) continue;
                if (g.Squad.isAlert || g.Squad.AnyMemberHasSpottedTarget()) { Trigger(g, "spotted the player's team"); continue; }
                foreach (var v in ActorManager.instance.vehicles)
                    if (Ours(v) && Vector3.Distance(v.transform.position, g.Spot) <= So04EncounterModel.AmbushTrigger) { Trigger(g, "vehicle within " + So04EncounterModel.AmbushTrigger + " m"); break; }
            }
        }

        static void Contact(float t)
        {
            contact.Feed(t, ImAwareness.SpottedNow);
            int max = So07Threat.Hunters(So04EncounterModel.Of(So04EncounterModel.HunterMax, density));
            if (!set.Hunters || max <= huntersUsed) return;
            float c = contact.Seconds(t);
            var why = So04EncounterModel.HunterProblem(density, set.Hunters, huntersUsed, t, hunterLastAt, c, Bool("exfiltrationSpawned"), max, So07Threat.HunterContactScale);
            if (why != null || !haveLastKnown) return;
            Hunt(t, c.ToString("0") + " s of contact");
        }

        // SO-05 (Nick 17 Dec, D6): an enemy observation drone that spots the player reports him. Counts as contact and,
        // where the density allows a hunter-killer team, sends one to that position now (same rules, no contact wait).
        // A hunter team already out is moved onto the new position instead.
        public static void DroneReport(Vector3 at)
        {
            if (!active || broken || set == null) return;
            try
            {
                float t = Time.time;
                if (!haveLastKnown) return;              // awareness stopped
                contact.Feed(t, true);
                var out1 = groups.FirstOrDefault(g => g.Kind == "hunter" && g.Alive && !g.Returned);
                if (out1 != null) { foreach (var g in groups) if (g.Kind == "hunter" && g.Alive && !g.Returned && !g.Hunting) { MoveTo(g, at); g.Ordered = at; if (g.Riding) g.LostAt = t; } Write("[" + Now() + "] drone report: " + out1.Name + " moves on the reported position"); return; }
                var why = So04EncounterModel.HunterProblem(density, set.Hunters, huntersUsed, t, hunterLastAt, float.MaxValue, Bool("exfiltrationSpawned"), So07Threat.Hunters(So04EncounterModel.Of(So04EncounterModel.HunterMax, density)));
                if (why != null) { Write("[" + Now() + "] drone report: no hunter-killer team (" + why + ")"); return; }
                Hunt(t, "an enemy drone reported the player");
            }
            catch (Exception e) { Stop("drone report", e); }
        }

        static void Hunt(float t, string reason)
        {
            hunterLastAt = t;            // one attempt per gap, made or skipped
            contact.Reset();
            string name = "hunter-killer " + (huntersUsed + 1);
            Vector3 from = lastKnown;           // where you were last seen, not where you are
            string w;
            var home = PickFlag(from, So04EncounterModel.HunterFlagMin, So04EncounterModel.HunterFlagMax, null, out w);
            if (home == null) { Write("[" + Now() + "] skip " + name + " after " + reason + ": " + w); return; }
            var team = Riders(name, home); bool ride = team != null;
            if (!ride) { var walk = Response("hunter", name, home, true); if (walk == null) return; team = new List<Group> { walk }; }
            huntersUsed++;
            foreach (var g in team) { g.Squad.SetAlert(); MoveTo(g, lastKnown); g.Ordered = lastKnown; g.NextRefresh = t + So04EncounterModel.HunterRefresh; g.LostAt = ride ? t : -1f; }
            Write("[" + Now() + "] created " + name + " after " + reason + ": " + team.Sum(g => g.Actors.Count) + " Veterans" + (ride ? " on " + team.Count + " motorcycles" : "") + " from " + home.shortName + " ("
                + So01Director.Ground(home.transform.position, from).ToString("0") + " m), moving on the last known position. Response ledger " + responseLedger.Created + "/" + responseLedger.Budget);
            Say("p eyes", ride ? "Enemy motorcycles with machine guns. They're riding to your last known position." : "An enemy hunter team is tracking you. They're moving on your last known position.");
        }

        // The hunters on two motorcycles with sidecars; null = they walk (why is in the log). Everything made so far goes when one of them can't be made.
        static List<Group> Riders(string name, SpawnPoint home)
        {
            var go = OwnVehicles.Named("uralmoto"); var prefab = go != null ? go.GetComponent<Vehicle>() : null; if (prefab == null || prefab.seats.Count < So04EncounterModel.RiderCrew) return null;
            var spots = new List<Vector3>(); var turn = Quaternion.identity; string why;
            try
            {
                Vector3 a, b; uint from, to; bool near = So08Road.Snap(home.transform.position, out a, out from), far = So08Road.Snap(lastKnown, out b, out to);
                why = So04EncounterModel.RideProblem((float)rng.NextDouble(), density, near ? So01Director.Ground(a, home.transform.position) : -1f, far ? So01Director.Ground(b, lastKnown) : -1f, near && far && from == to);
                var road = why == null ? So08Road.Now(a, b, from) : null; if (why == null && (road == null || road.Count < 2)) why = "no road from there to you";
                if (why == null)
                {
                    var line = road.Select(F).ToList();
                    for (float along = 0f; along < 60f && spots.Count < So04EncounterModel.RiderBikes; along += 2f)
                    {
                        float[] p, d; So08ConvoyModel.At(line, along, out p, out d); Vector3 pos; if (!Ground(V(p), out pos) || WaterLevel.IsInWater(pos)) continue;
                        pos += Vector3.up * .5f; if (spots.Any(x => So01Director.Ground(x, pos) < So04EncounterModel.RideApart) || Physics.CheckSphere(pos, prefab.CalculateAvoidanceRadius(), 5376) || Seen(pos)) continue; if (spots.Count == 0) turn = Quaternion.LookRotation(V(d)); spots.Add(pos);      // as the game asks whether a place for a vehicle is free
                    }
                    if (spots.Count < So04EncounterModel.RiderBikes) why = "no room on the road at their flag";
                }
            }
            catch (Exception e) { why = "asking for the road failed: " + e.Message; }
            if (why != null) { Write("[" + Now() + "] " + name + ": " + why + ", so they walk"); return null; }
            responseLedger.Living = Living(x => x.Kind != "ambush"); why = responseLedger.Admit(So04EncounterModel.RiderBikes * So04EncounterModel.RiderCrew, So01Director.DefendersCounted(so.defendingTeam), So01ProbeModel.CapSingle); if (why != null) return null;      // on foot it is the same and gets logged there
            var made = new List<Group>(); var bikes = new List<Vehicle>();
            try
            {
                foreach (var pos in spots)
                {
                    var v = UnityEngine.Object.Instantiate(prefab.gameObject, pos, turn).GetComponent<Vehicle>(); bikes.Add(v); var g = new Group { Kind = "hunter", Name = name + (made.Count == 0 ? "a" : "b"), Home = home }; made.Add(g);
                    string note; g.Actors = Bots(Enumerable.Repeat(pos, So04EncounterModel.RiderCrew).ToList(), true, false, false, out note);
                    var seats = Enumerable.Range(0, v.seats.Count).OrderBy(i => i == 0 ? 0 : v.seats[i].HasAnyMountedWeapons() ? 1 : 2).ToList();      // the driver, then the machine gun
                    for (int i = 0; i < g.Actors.Count; i++) if (!g.Actors[i].EnterSeat(v.seats[seats[i]], kickOutOccupant: false)) throw new Exception("seat " + seats[i] + " was not free");
                    var order = new Order(Order.OrderType.Move, null, null, enabled: true); order.SetOverrideTargetPosition(lastKnown); g.Squad = new Squad(g.Actors, home, order, v, 0f); g.Squad.allowRequestNewOrders = false; g.Squad.autoAssignNewOrders = false; g.Squad.autoDropTransportedPassengers = false;      // stuck for good, they go on on foot: the game's own rule
                }
            }
            catch (Exception e)
            {
                foreach (var g in made) foreach (var a in g.Actors) try { if (a != null && !a.dead) a.KillSilently(); } catch { }
                foreach (var v in bikes) try { VehicleStore.Remove(v); } catch { }
                Write("[" + Now() + "] " + name + ": motorcycles failed, so they walk: " + e.Message); return null;
            }
            responseLedger.Record(made.Sum(g => g.Actors.Count)); groups.AddRange(made); return made;
        }

        // Nobody in sight: they ride on to the last known position and get off there. True = still riding, nothing else to do for them.
        static bool RideOn(Group g, float t)
        {
            if (!g.Riding) return false; if (g.LostAt < 0f) { g.LostAt = t; MoveTo(g, Around(g)); g.Ordered = Around(g); }
            var v = g.Squad.squadVehicle; if (!v.dead && !So04EncounterModel.GetsOff(So01Director.Ground(v.transform.position, Around(g)), t - g.LostAt)) { g.NextRefresh = t + 2f; return true; }
            g.Squad.ExitVehicle(); g.LostAt = -1f; Write("[" + Now() + "] " + g.Name + " got off and searches on foot"); return false;
        }

        static void MoveTo(Group g, Vector3 p)
        {
            var o = new Order(Order.OrderType.Move, null, null, enabled: true);
            o.SetOverrideTargetPosition(p);
            g.Squad.AssignOrder(o);
        }

        static void Hunters(float t)
        {
            foreach (var g in groups)
            {
                if (So07Threat.Searching && g.Kind == "ambush" && g.Triggered && g.Alive) { SprungAmbush(g, t); continue; }
                if (g.Kind != "hunter" || !g.Alive || g.Returned) continue;
                // SO-07: native search and destroy always knows where the team is. Once nobody sees it any more they
                // search around the last known position instead.
                if (So07Threat.Searching && g.Hunting && Unseen(g, t) > So07ThreatModel.LoseSight) LoseSight(g, t);
                if (!g.Hunting && g.Squad.AnyMemberHasSpottedTarget()) { SearchAndDestroy(g); Write("[" + Now() + "] " + g.Name + " found the player: native search and destroy"); continue; }
                if (t < g.NextRefresh) continue;
                g.NextRefresh = t + So04EncounterModel.HunterRefresh;
                if (t - lastPlayerSeen >= So04EncounterModel.HunterLose)
                {
                    g.Returned = true; g.Hunting = false;
                    g.Squad.AssignOrder(new Order(Order.OrderType.Defend, g.Home, g.Home, enabled: true));
                    g.Squad.SetNotAlert(limitSpeed: true);
                    Write("[" + Now() + "] " + g.Name + " lost the player for " + So04EncounterModel.HunterLose + " s: back to " + g.Home.shortName + " (defends it)");
                }
                else if (!g.Hunting && haveLastKnown)
                {
                    // IM-03: no second order for the same contact. They search once they have arrived.
                    if ((!So07Threat.Searching || t - lastPlayerSeen < 3f) && So01Director.Ground(lastKnown, g.Ordered) > ImAwarenessModel.Same) { MoveTo(g, lastKnown); g.Ordered = lastKnown; g.Step = 0; }
                    else if (So07Threat.Searching && (t - lastPlayerSeen >= 3f || g.Squad.OrderIsDone())) NextSearch(g, t);
                }
            }
        }

        // A sprung ambush may hunt before anyone has seen the team: its clock starts at the order then.
        static float Unseen(Group g, float t) { return t - Mathf.Max(lastPlayerSeen, g.HuntAt); }
        static Vector3 Around(Group g) { return haveLastKnown ? lastKnown : g.Squad.Leader().actor.Position(); }

        static void LoseSight(Group g, float t)
        {
            g.Ordered = Around(g);
            g.Hunting = false; g.Step = 0; g.Turn = (float)(rng.NextDouble() * 6.28); g.NextRefresh = t + So07ThreatModel.SearchStep; if (RideOn(g, t)) { Write("[" + Now() + "] " + g.Name + " lost the team: riding to the last known position"); return; }
            if (!AiTactics.SearchStep(g.Squad, g.Ordered, 0)) MoveTo(g, So07Threat.SearchPoint(g.Ordered, 0, g.Turn));
            Write("[" + Now() + "] " + g.Name + " lost the team: searching the last known position");
        }

        static void NextSearch(Group g, float t)
        {
            if (RideOn(g, t)) return;
            g.Step = g.Step % (So07ThreatModel.SearchSteps - 1) + 1; g.NextRefresh = t + So07ThreatModel.SearchStep;
            if (!AiTactics.SearchStep(g.Squad, Around(g), g.Step)) MoveTo(g, So07Threat.SearchPoint(Around(g), g.Step, g.Turn));
        }

        // A road ambush that has been sprung: chases, searches when it loses the team, then goes back to its spot.
        static void SprungAmbush(Group g, float t)
        {
            if (g.Hunting) { if (Unseen(g, t) > So07ThreatModel.LoseSight) LoseSight(g, t); return; }
            if (g.Squad.AnyMemberHasSpottedTarget()) { g.Returned = false; SearchAndDestroy(g); Write("[" + Now() + "] " + g.Name + " found the team again"); return; }
            if (g.Returned || t < g.NextRefresh) return;
            if (g.Step < So07ThreatModel.SearchSteps - 1) { NextSearch(g, t); return; }
            g.Returned = true;
            g.Squad.SetNotAlert(limitSpeed: true);
            MoveTo(g, g.Spot);
            Write("[" + Now() + "] " + g.Name + " gave up the search: back to the road");
        }

        static bool Endgame()
        {
            try { return so.activeObjectives != null && so.activeObjectives.Count > 0 && so.activeObjectives.All(o => o.objective == null || o.objective.isCompleted || o.objective.isFailed); }
            catch { return false; }
        }

        static void Counters(float t)
        {
            if (!set.Counters) return;
            // Events: a completed Clear objective, or one of our garrisons wiped out.
            if (so.activeScenarios != null)
                foreach (var sc in so.activeScenarios)
                    if (sc is ClearScenario && sc.objective != null && sc.objective.isCompleted && clearsSeen.Add(sc)) Roll(sc.spawn, "Clear objective " + sc.spawn.shortName + " completed", t);
            foreach (var g in So01Director.garrisons)
                if (g.Squad != null && !g.Alive && wipesSeen.Add(g)) Roll(g.Spawn, "garrison " + g.Name + " wiped out", t);
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                if (t < p.At) continue;
                pending.RemoveAt(i);
                string name = "counterattack " + (countersUsed + 1) + " on " + p.Target.shortName;
                var why = So04EncounterModel.CounterProblem(density, true, countersUsed, Endgame(), Bool("exfiltrationSpawned"));
                if (why != null) { Write("[" + Now() + "] skip " + name + ": " + why); continue; }
                string w;
                var home = PickFlag(p.Target.transform.position, So04EncounterModel.CounterFlagMin, So04EncounterModel.CounterFlagMax, p.Target, out w);
                if (home == null) { Write("[" + Now() + "] skip " + name + ": " + w); continue; }
                var g = Response("counter", name, home, false);
                if (g == null) continue;
                countersUsed++;
                g.Target = p.Target;
                g.Squad.SetNotAlert(limitSpeed: false);   // they arrive unaware if the player left quietly
                g.Squad.AssignOrder(new Order(Order.OrderType.Move, null, p.Target, enabled: true));
                Write("[" + Now() + "] created " + name + " (" + p.Why + "): " + g.Actors.Count + " bots from " + home.shortName + " ("
                    + So01Director.Ground(home.transform.position, p.Target.transform.position).ToString("0") + " m, land route), moving to the flag. Response ledger " + responseLedger.Created + "/" + responseLedger.Budget);
                Say("p eyes", "Enemy reinforcements moving on " + p.Target.shortName + ".");
            }
            foreach (var g in groups)
            {
                if (g.Kind != "counter" || !g.Alive || g.Defending) continue;
                if (g.Squad.AnyMemberHasSpottedTarget() && !g.Squad.isAlert) g.Squad.SetAlert();
                if (g.Squad.OrderIsDone() || So01Director.Ground(g.Squad.Leader().actor.Position(), g.Target.transform.position) < 25f)
                {
                    g.Defending = true;
                    g.Squad.AssignOrder(new Order(Order.OrderType.Defend, g.Target, g.Target, enabled: true));
                    Write("[" + Now() + "] " + g.Name + " reached the flag: native Defend order");
                }
            }
        }

        static void Roll(SpawnPoint target, string why, float t)
        {
            if (target == null) return;
            if (countersUsed + pending.Count >= So04EncounterModel.Of(So04EncounterModel.CounterMax, density)) { Write("[" + Now() + "] " + why + ": counterattack limit reached"); return; }
            float chance = So07Threat.CounterChance(So04EncounterModel.Of(So04EncounterModel.CounterChance, density));
            if (rng.NextDouble() >= chance) { Write("[" + Now() + "] " + why + ": no counterattack (chance " + (chance * 100f).ToString("0") + "%)"); return; }
            float delay = So04EncounterModel.CounterDelayMin + (float)rng.NextDouble() * (So04EncounterModel.CounterDelayMax - So04EncounterModel.CounterDelayMin);
            pending.Add(new PendingCounter { Target = target, At = t + delay, Why = why });
            Write("[" + Now() + "] " + why + ": counterattack due in " + delay.ToString("0") + " s");
        }

        static void Exfil()
        {
            if (exfilDone || !Bool("exfiltrationSpawned") || So07Threat.ExfilRerouted) return;
            var ex = So01Director.Field(so, "exfil");
            if (ex == null) return;
            var onApproach = So01Director.Field(ex, "onApproach");
            if (!(onApproach is bool) || !(bool)onApproach) return;
            exfilDone = true;
            var why = So04EncounterModel.ExfilProblem(density, set.ExfilAmbush, exfilUsed, false);
            if (why != null) { Write("[" + Now() + "] skip exfil ambush: " + why); return; }
            var lzo = So01Director.Field(ex, "landingPosition");
            if (!(lzo is Vector3)) { Write("[" + Now() + "] skip exfil ambush: landing zone unknown"); return; }
            var lz = (Vector3)lzo;
            string w;
            var home = PickFlag(lz, 0f, So04EncounterModel.ExfilFlagMax, null, out w);
            if (home == null) { Write("[" + Now() + "] skip exfil ambush: " + w); return; }   // D6: flags only
            var g = Response("exfil", "exfil ambush", home, false);
            if (g == null) return;
            exfilUsed++;
            SearchAndDestroy(g);
            Write("[" + Now() + "] created exfil ambush: " + g.Actors.Count + " bots from " + home.shortName + " (" + So01Director.Ground(home.transform.position, lz).ToString("0")
                + " m from the LZ), native search and destroy. Response ledger " + responseLedger.Created + "/" + responseLedger.Budget);
            Say("p eyes", "Contact near the LZ! Enemy squad closing in.");
        }

        // ---------- mortar spotter ----------
        static void SetupSpotters()
        {
            spottersReady = true;
            int n = set.Spotters && set.Observers ? So04EncounterModel.Of(So04EncounterModel.SpotterMax, density) : 0;
            if (n == 0) return;
            try
            {
                foreach (var v in ActorManager.instance.defaultVehiclePrefabs)
                {
                    if (v == null) continue;
                    foreach (var w in v.GetComponentsInChildren<Mortar>(true))
                        if (w != null && w.configuration != null && w.configuration.projectilePrefab != null && w.configuration.projectilePrefab.GetComponent<ExplodingProjectile>() != null)
                        { if (mortarRound == null || w.configuration.projectilePrefab.name.IndexOf("Mortar", StringComparison.OrdinalIgnoreCase) >= 0) mortarRound = w.configuration.projectilePrefab; }
                }
            }
            catch (Exception e) { mortarWhy = e.Message; }
            if (mortarRound == null) { Write("  skip mortar spotters: no vanilla mortar round found" + (mortarWhy != "" ? " (" + mortarWhy + ")" : "")); return; }
            spotterMax = n;
            Write("  mortar spotters: up to " + n + ", the observers of the garrisons near you, round '" + mortarRound.name + "'");
        }

        // IM-02: garrisons come and go with you, so their observers take and give back the spotter places as they do.
        static void FindSpotters()
        {
            spotters.RemoveAll(s => s.G.Squad == null);
            if (spotters.Count >= spotterMax) return;
            foreach (var g in So01Director.garrisons)
            {
                if (spotters.Count >= spotterMax) return;
                if (g.Squad == null || g.Observer == null || g.Observer.dead || spotters.Any(s => s.G == g)) continue;
                spotters.Add(new Spotter { G = g });
                Write("[" + Now() + "] mortar spotter at " + g.Name);
            }
        }

        static AiActorController SpotterSees(Spotter s)
        {
            var o = s.G.Observer;
            if (o == null || o.dead) return null;
            var ai = o.controller as AiActorController;
            if (ai == null || ai.target == null || ai.target.team != so.attackingTeam || !ai.HasSpottedTarget()) return null;
            return ai;
        }

        static void Spotters(float t)
        {
            FindSpotters();
            foreach (var s in spotters)
            {
                var o = s.G.Observer;
                if (o == null || o.dead) { if (s.State != 9) { s.State = 9; Write("[" + Now() + "] mortar spotter at " + s.G.Name + " is dead: no more mortar fire from him (" + s.Rounds + " round(s) in " + s.Salvos + " salvo(s))"); } continue; }
                switch (s.State)
                {
                    case 0:
                        if (!s.G.Alerted || SpotterSees(s) == null) break;
                        s.State = 1; s.At = t + So04EncounterModel.SpotterSetup; s.Round = 0;
                        Write("[" + Now() + "] mortar spotter at " + s.G.Name + " has the player spotted: fire in " + So04EncounterModel.SpotterSetup + " s");
                        Say("p eyes", "Incoming mortar fire! There's a spotter on you, take him out.");
                        break;
                    case 1:
                    case 2:
                        if (t < s.At) break;
                        var ai = SpotterSees(s);
                        float spread = So04EncounterModel.Spread(s.Round);
                        if (ai == null || spread < 0f)
                        {
                            Write("[" + Now() + "] mortar spotter at " + s.G.Name + ": salvo over after " + s.Round + " round(s) (" + (ai == null ? "lost sight" : "salvo complete") + "), cooldown " + So04EncounterModel.SpotterCooldown + " s");
                            if (s.Round > 0) s.Salvos++;
                            s.State = 3; s.At = t + So04EncounterModel.SpotterCooldown;
                            break;
                        }
                        Fire(s, ai, spread, t);
                        s.Round++; s.State = 2; s.At = t + So04EncounterModel.SpotterInterval;
                        break;
                    case 3:
                        if (t >= s.At) s.State = 0;
                        break;
                }
            }
        }

        static void Fire(Spotter s, AiActorController ai, float spread, float t)
        {
            var aim = ai.ExtrapolateLastSeenTargetPosition(0f);
            var defenders = ActorManager.instance.actors.Where(a => a != null && !a.dead && a.team == so.defendingTeam).Select(a => F(a.Position())).ToList();
            float[] lz = null;
            if (Bool("exfiltrationSpawned")) { var ex = So01Director.Field(so, "exfil"); var lzo = ex != null ? So01Director.Field(ex, "landingPosition") : null; if (lzo is Vector3) lz = F((Vector3)lzo); }
            for (int tries = 0; tries < 4; tries++)
            {
                var p = So04EncounterModel.Impact(F(aim), spread, rng);
                var why = So04EncounterModel.ImpactProblem(p, defenders, F(so.attackerSpawnPosition), t - playStart, lz);
                if (why != null) { if (tries == 3) { s.Skipped++; Write("[" + Now() + "] mortar round skipped: " + why); } continue; }
                Vector3 g;
                var pv = V(p);
                if (!Ground(pv, out g)) g = pv;
                var start = g + Vector3.up * So04EncounterModel.RoundDrop;
                var proj = ProjectilePoolManager.InstantiateProjectile(mortarRound, start, Quaternion.LookRotation(Vector3.down));
                if (proj == null) { Write("[" + Now() + "] mortar round failed to spawn"); return; }
                proj.killCredit = s.G.Observer;
                proj.sourceWeapon = null;
                // A pooled round is reused without Start(): start it ourselves. A fresh one starts in its native Start().
                if (proj.prefabInstanceId != 0) proj.StartTravelling();
                s.Rounds++;
                Write("[" + Now() + "] mortar round " + (s.Round + 1) + " from " + s.G.Name + "'s spotter: " + spread.ToString("0") + " m spread, lands " + So01Director.Ground(g, aim).ToString("0") + " m from the last seen position");
                return;
            }
        }

        // ---------- radio (the game's own dialog, our words; never over a native line) ----------
        // A line that is out of date before it was spoken (SO-06: the flare was stopped or already went up).
        internal static void Unsay(string text) { radio.RemoveAll(l => l.Value == text); }

        internal static void Say(string pose, string text)
        {
            if (radio.Count == 0) radioQueuedAt = Time.time;
            if (radio.Count < 4) radio.Add(new KeyValuePair<string, string>(pose, text));
        }

        static void Radio(float t)
        {
            if (radio.Count == 0) return;
            if (t - radioQueuedAt > 20f) { radio.RemoveAt(0); radioQueuedAt = t; return; }   // stale: drop it
            if (IngameDialog.instance == null || IngameDialog.IsActorTalking()) return;
            var l = radio[0]; radio.RemoveAt(0); radioQueuedAt = t;
            string name = RadioComms.ScriptOn ? RadioScript.NameOf(RadioScript.RoleOf(l.Key, ""), "", Callsign.Value) : (l.Key == "p eyes" ? "EYES" : "HQ");
            HqRadio.Speaking = true;
            try { IngameDialog.PrintActorText(l.Key, l.Value, name ?? ""); }
            finally { HqRadio.Speaking = false; }
            IngameDialog.HideAfter(HqRadioModel.HoldSeconds(l.Value));
            Write("[" + Now() + "] radio: \"" + l.Value + "\"");
        }

        // ---------- queries for the director, stealth rule and markers ----------
        public static string AlertGroup()
        {
            var g = groups.FirstOrDefault(x => x.Kind != "exfil" && x.Alive && x.Squad.isAlert);
            return g != null ? g.Name : null;
        }

        public static string Summary()
        {
            if (!active) return "";
            return "; SO-04: " + Minefields.Summary() + ", groups " + string.Join(", ", groups.Select(g => g.Name + " " + g.Actors.Count(a => a != null && !a.dead) + "/" + g.Actors.Count + " alive").ToArray())
                + ", mortar rounds " + spotters.Sum(s => s.Rounds) + (broken ? ", STOPPED after a failure" : "");
        }

        [HarmonyPatch]
        internal static class Patches
        {
            // Explosions near a mine clear it (Minefields).
            [HarmonyPatch(typeof(ActorManager), nameof(ActorManager.Explode), new[] { typeof(ExplosionInfo), typeof(bool) })]
            [HarmonyPostfix]
            static void Exploded(ExplosionInfo info)
            {
                try { Minefields.OnExplosion(info); So07Threat.OnExplosion(info.sourceActor); } catch { }
            }
        }
    }
}
