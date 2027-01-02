// SO-01b Enhanced Spec Ops director: runtime (single player only). Native Spec Ops is the default and stays untouched
// unless the match was started from Reloaded's match settings with Mission = Enhanced (So01Settings, armed in
// MatchSettings.Build and matched to the exact GameModeParameters object, so the game's own Instant Action screen and
// any other launcher stay native).
//
// What it adds (SO-01b1 + b2, Nick 14 Dec 22:20), all through native calls:
//   - outpost garrisons at unused flags (since IM-02 filled when you come near, see ImGarrisons.cs): the native scenario recipe (CreateAIActor, SpawnAt at the flag's own spawn
//     and contested spawn positions, indoors where the map has them; no building or prop is ever added; slow detection, Squad with a PatrolBase order); on alert the native scenario reaction (detection 500 m,
//     slow detection off, Defend order at the flag). No objective, not in activeScenarios/activeObjectives.
//   - extra infantry patrols on the loops the native generator registered: new SpecOpsPatrol(...).Spawn() and
//     activePatrols.Add (documented exception to add-only, decision D1: they follow native patrol alert rules).
//   - roles inside garrisons: marksman (native loadout pick with Distance.Far, Veteran, longer detection) and
//     observer (fires the native SpecOpsMode.FireFlare after the native 10 s alert delay; native cooldown/heli rules).
// Never touched: activeObjectives, activeScenarios, insertion, exfil, attackers, navmesh, map objects.
// One small Harmony postfix: StealthVictoryAllowed also returns false while a living enhanced garrison is alert (the
// native rule for scenario squads, applied to garrisons).
//
// Safeguards: validate then create; every created actor joins a Squad or is removed (KillSilently) on failure; a runtime
// failure disables further generation for the match; cumulative + living budgets (So01Ledger) and the total defender
// cap are rechecked right before every creation; the plan, every creation and every skip are logged to
// BepInEx/so01/enhanced-<scene>-<time>.txt and "[SO01]" log lines.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So01Director
    {
        // ---------- arming (match settings -> this match) ----------
        static GameModeParameters armedFor;
        static So01Settings armed;

        public static void Arm(GameModeParameters p, MatchSettings s, bool ownMission = false)
        {
            try
            {
                bool specOps = p != null && p.gameMode != null && p.gameMode.name.Equals("spec ops", StringComparison.OrdinalIgnoreCase)
                    && p.gameMode.sourceMod != null && p.gameMode.sourceMod.isOfficialContent;
                bool fields = s != null && s.FieldsMode != null && p != null && p.gameMode != null && string.Equals(s.FieldsMode, p.gameMode.name, StringComparison.OrdinalIgnoreCase);
                armedFor = specOps ? p : null;
                armed = specOps ? So01Settings.From(fields ? s.Fields : null) : null;
                if (armed != null && ownMission) armed.Enhanced = false;   // the map brings its own guards, alarms and side tasks
            }
            catch (Exception e) { armedFor = null; armed = null; Plugin.Log.LogWarning("[SO01] arm failed (native): " + e.Message); }
        }

        static So01Settings ForThisMatch()
        {
            try { return armedFor != null && ReferenceEquals(GameManager.GameParameters(), armedFor) ? armed : null; } catch { return null; }
        }

        // IM-05a: how this match starts, 0 = on foot (single player, Enhanced).
        internal static bool InfilOn { get { var s = ForThisMatch(); return s != null && s.Enhanced && !Coop(); } }
        internal static int Insertion { get { var s = ForThisMatch(); return s != null && s.Enhanced && !Coop() ? s.Insertion : ImInsertionModel.OnFoot; } }

        // SquadTakeover's switch. A Spec Ops match not started from Reloaded's settings uses the default (On).
        internal static bool TakeoverOn { get { var s = ForThisMatch(); return s == null || s.Takeover; } }

        // SquadRoles: the switch, and whether this match can earn call-ins at all (side objectives, convoy).
        internal static bool RolesOn { get { var s = ForThisMatch(); return s == null || s.Roles; } }
        internal static bool MortarOn { get { var s = ForThisMatch(); return s == null || s.Mortar && s.Roles; } }   // SquadMortar
        internal static bool RoleSwitchOn { get { var s = ForThisMatch(); return s == null || s.RoleSwitch; } }   // SquadRoles
        internal static bool SquadSizeOn { get { var s = ForThisMatch(); return s == null || s.SquadSize; } }   // SquadStealth
        internal static bool PdaOn { get { var s = ForThisMatch(); return s == null || s.Pda; } }
        internal static bool SwitchOn { get { var s = ForThisMatch(); return s == null || s.Switch; } }   // SquadSwitch
        internal static bool ReviveOn { get { var s = ForThisMatch(); return s == null || s.Revive; } }   // Revive
        internal static int EnhancedDensity { get { var s = ForThisMatch(); return s != null && s.Enhanced ? s.Density : 0; } }     // 0 = Relaxed, or a Native mission
        internal static bool RadarPossible { get { var s = ForThisMatch(); return s != null && !Coop() && SideOpsModel.Problem(s, s.Radar, false, false) == null; } }
        internal static bool SupportPossible { get { var s = ForThisMatch(); return s != null && s.Enhanced && (s.SideObjectives || s.Convoy || s.Pilot || s.Radar) && !Coop(); } }

        // ---------- state of the current match ----------
        internal class Garrison
        {
            public SpawnPoint Spawn;
            public Squad Squad;
            public List<Actor> Actors = new List<Actor>();
            public Actor Observer, Marksman;
            public string Name = "", MarksmanRole = "";
            public bool Alerted, TurretsLogged;
            public float AlertAt;
            public int Flares, GunOrders;
            public float NextGunCheck, GunOrderAt;
            public Actor Gunner;
            // IM-02 posts (Post null = the fixed extra guards at an objective, created at the mission start)
            public ImPost Post;
            public bool Keep, Cleared, Reached;                 // never taken away / wiped out / you were there
            public string HeldWhy;                              // why it isn't filled yet
            public float NextTry, NextCalmGun, FarSince = -1f;
            public int Fills;
            // IM-03
            public bool StoodDown;                              // was alerted once: stealth victory stays lost (native scenario rule)
            public float NextLook, FightAt, LookTurn; public int LookStep = -1;
            public List<Actor> Gunners = new List<Actor>();
            public Dictionary<Actor, int> GunTries = new Dictionary<Actor, int>();
            public bool Alive { get { return Squad != null && Squad.members != null && Squad.members.Count > 0; } }
        }

        static readonly List<So01Loop> loops = new List<So01Loop>();
        static readonly List<List<Vector3>> loopPaths = new List<List<Vector3>>();
        static float lastLoopAt;
        static int generation;
        internal static readonly List<Garrison> garrisons = new List<Garrison>();
        static readonly List<SpecOpsPatrol> patrols = new List<SpecOpsPatrol>();
        static readonly List<Actor> ours = new List<Actor>();
        static Squad heliSquad; static SpecOpsPatrol heliPatrol; static Vehicle heliVehicle; static bool heliLeft; static float heliSearchUntil;
        static List<SpawnPoint> heliRoam;
        static So01Ledger ledger;
        static string file;
        static bool enhancedThisMatch;
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
#if SO01_PROBE
        public static readonly bool PerfLog = true;      // dev builds: perf windows for every Spec Ops match (Native and Enhanced)
#else
        public static readonly bool PerfLog = false;
#endif

        static string Dir() { return Path.Combine(BepInEx.Paths.BepInExRootPath, "so01"); }
        internal static void Write(string line)
        {
            if (file == null) return;
            try { Directory.CreateDirectory(Dir()); File.AppendAllText(file, line + "\n"); }
            catch (Exception e) { Plugin.Log.LogWarning("[SO01] write failed: " + e.Message); }
        }
        internal static string Now() { return DateTime.Now.ToString("HH:mm:ss", Inv); }
        internal static float Ground(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }
        internal static object Field(object o, string name) { try { var f = AccessTools.Field(o.GetType(), name); return f != null ? f.GetValue(o) : null; } catch { return null; } }
        internal static bool Bool(object o, string name) { var v = Field(o, name); return v is bool && (bool)v; }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(SpecOpsMode), "StartGame")]
            [HarmonyPrefix]
            static void Before() { loops.Clear(); loopPaths.Clear(); lastLoopAt = Time.realtimeSinceStartup; }

            [HarmonyPatch(typeof(SpecOpsMode), "StartGame")]
            [HarmonyPostfix]
            static void After(SpecOpsMode __instance)
            {
                generation++;
                garrisons.Clear(); patrols.Clear(); ours.Clear(); ledger = null; heliSquad = null; heliPatrol = null; heliVehicle = null; heliLeft = false; heliSearchUntil = 0f; heliSeats = 0; heliRoam = null; file = null; enhancedThisMatch = false; So02Side.Reset(); So02Rewards.Reset(); So04Encounters.Reset(); So06Support.Reset(); So07Threat.Reset(); So11Threats.Reset(); So08Convoy.Reset(); SideOps.Reset(); So09Dogs.Reset(); ImGarrisons.Reset(); ImAwareness.Reset(); AiTactics.Reset();
                try
                {
                    var s = ForThisMatch();
                    bool enhanced = s != null && s.Enhanced;
                    if (!enhanced && !PerfLog) return;            // release build, native match: nothing runs at all
                    string scene = "unknown";
                    try { var e = GameManager.instance.lastMapEntry; if (e != null) scene = e.sceneName; } catch { }
                    foreach (var c in Path.GetInvalidFileNameChars()) scene = scene.Replace(c, '_');
                    file = Path.Combine(Dir(), (enhanced ? "enhanced-" : "native-") + scene + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", Inv) + ".txt");
                    if (enhanced) try { So07Threat.Early(__instance, s, Coop()); } catch (Exception e) { Plugin.Log.LogWarning("[SO07] start failed (neutral): " + e); }
                    Plugin.Instance.StartCoroutine(Run(__instance, generation, s));
                }
                catch (Exception e) { Plugin.Log.LogWarning("[SO01] director failed to start (native): " + e.Message); }
            }

            [HarmonyPatch(typeof(SpecOpsMode), nameof(SpecOpsMode.RegisterPatrol))]
            [HarmonyPostfix]
            static void Loop(SpecOpsMode __instance, PathfindingBox.Type type, List<Vector3> path)
            {
                try
                {
                    if (path == null) return;
                    float len = 0f, far = 0f;
                    for (int i = 0; i < path.Count; i++)
                    {
                        len += Vector3.Distance(path[i], path[(i + 1) % path.Count]);
                        far = Mathf.Max(far, Ground(path[i], __instance.attackerSpawnPosition));
                    }
                    loops.Add(new So01Loop { Type = type.ToString(), Points = path.Count, Length = len, StartDistInsertion = far });
                    loopPaths.Add(new List<Vector3>(path));
                    lastLoopAt = Time.realtimeSinceStartup;
                }
                catch { }
            }

            // Exfil crash fix (RavenM transpiler label off by one on EA41): see ExfilIlRepair. Runs after RavenM's transpiler.
            [HarmonyPatch(typeof(ExfilHelicopter), "Update")]
            [HarmonyTranspiler, HarmonyPriority(Priority.Last)]
            static IEnumerable<CodeInstruction> ExfilFix(IEnumerable<CodeInstruction> instructions)
            {
                var codes = new List<CodeInstruction>(instructions);
                try
                {
                    int n = ExfilIlRepair.Repair(codes, "AllAttackersPickedUp");
                    Plugin.Log.LogInfo("[SO01] exfil fix: " + (n > 0 ? "moved " + n + " RavenM branch label(s) onto ldarg.0" : "nothing to repair"));
                }
                catch (Exception e) { Plugin.Log.LogWarning("[SO01] exfil fix skipped: " + e.Message); }
                return codes;
            }

            // Native: an alert scenario squad blocks stealth victory (exfil instead). Enhanced garrisons follow that rule.
            [HarmonyPatch(typeof(SpecOpsMode), "StealthVictoryAllowed")]
            [HarmonyPostfix]
            static void Stealth(SpecOpsMode __instance, ref bool __result)
            {
                try
                {
                    if (!__result) return;
                    if (Field(__instance, "exfil") == null || Bool(__instance, "tinyMap")) return;   // native returns true early there too
                    if (So02Rewards.CombatUsed) { __result = false; Write("[" + Now() + "] stealth victory blocked: a combat reward was called in (SO-02, D5) -> exfil"); return; }
                    string so04 = So04Encounters.AlertGroup();
                    if (so04 != null) { __result = false; Write("[" + Now() + "] stealth victory blocked: " + so04 + " is alert (native scenario rule) -> exfil"); return; }
                    string so06 = So06Support.AlertGroup();
                    if (so06 != null) { __result = false; Write("[" + Now() + "] stealth victory blocked: " + so06 + " is alert (native scenario rule) -> exfil"); return; }
                    if (So09Dogs.Alert) { __result = false; Write("[" + Now() + "] stealth victory blocked: a dog team is out (native scenario rule) -> exfil"); return; }
                    if (SideOps.Alert) { __result = false; Write("[" + Now() + "] stealth victory blocked: the guards of a side operation are alert (native scenario rule) -> exfil"); return; }
                    if (So08Convoy.AlertCrew) { __result = false; Write("[" + Now() + "] stealth victory blocked: the convoy is alert (native patrol rule) -> exfil"); return; }
                    if (So05Drones.StealthBlock != null) { __result = false; Write("[" + Now() + "] stealth victory blocked: " + So05Drones.StealthBlock + " (SO-05, D6) -> exfil"); return; }
                    if (!enhancedThisMatch || garrisons.Count == 0) return;
                    var g = garrisons.FirstOrDefault(x => x.Alive && (x.Squad.isAlert || x.StoodDown));
                    if (g != null) { __result = false; Write("[" + Now() + "] stealth victory blocked: garrison " + g.Name + (g.StoodDown ? " was alerted" : " is alert") + " (native scenario rule) -> exfil"); }
                }
                catch (Exception e) { Plugin.Log.LogWarning("[SO01] stealth check failed (native result kept): " + e.Message); }
            }
        }

        // ---------- native facts ----------
        static MethodInfo findNode;
        public static string GapMethod = "not run";
        static readonly Dictionary<Type, MethodInfo> closest = new Dictionary<Type, MethodInfo>();

        // Distance from p to the closest point ON the nearest infantry navmesh triangle (A* ClosestPointOnNode, through
        // reflection: AstarPathfindingProject isn't referenced by the build). -1 = unknown. Read only.
        public static float GapAt(Vector3 p)
        {
            try
            {
                if (findNode == null) findNode = typeof(PathfindingManager).GetMethod("FindClosestNode", new[] { typeof(Vector3), typeof(PathfindingBox.Type), typeof(int) });
                if (findNode == null || PathfindingManager.instance == null) return -1f;
                object node = findNode.Invoke(PathfindingManager.instance, new object[] { p, PathfindingBox.Type.Infantry, -1 });
                if (node == null) return -1f;
                MethodInfo m;
                var t = node.GetType();
                if (!closest.TryGetValue(t, out m)) { m = AccessTools.Method(t, "ClosestPointOnNode", new[] { typeof(Vector3) }); closest[t] = m; }
                float[] q;
                if (m != null)
                {
                    var v = (Vector3)m.Invoke(node, new object[] { p });
                    q = new[] { v.x, v.y, v.z };
                    GapMethod = "A* ClosestPointOnNode";
                }
                else
                {
                    // Fallback: the node's 3 vertices (Int3, millimetres) and the tested reference clamp.
                    var gv = AccessTools.Method(t, "GetVertex", new[] { typeof(int) });
                    if (gv == null) { GapMethod = "unavailable (" + t.Name + ")"; return -1f; }
                    var c = new float[3][];
                    for (int i = 0; i < 3; i++)
                    {
                        object i3 = gv.Invoke(node, new object[] { i });
                        var it = i3.GetType();
                        c[i] = new[] { (int)AccessTools.Field(it, "x").GetValue(i3) * 0.001f, (int)AccessTools.Field(it, "y").GetValue(i3) * 0.001f, (int)AccessTools.Field(it, "z").GetValue(i3) * 0.001f };
                    }
                    q = So01DirectorModel.ClosestOnTriangle(new[] { p.x, p.y, p.z }, c[0], c[1], c[2]);
                    GapMethod = "triangle vertices + reference clamp";
                }
                return So01DirectorModel.WorstGap(new[] { new[] { p.x, p.y, p.z } }, new[] { q });
            }
            catch { return -1f; }
        }

        // SO-02b: the closest point on the nearest infantry navmesh triangle to p (A* ClosestPointOnNode). Returns the
        // distance from p to it, or -1 when unknown (no node, or the build's A* has no ClosestPointOnNode). Read only.
        public static float SnapWalkable(Vector3 p, out Vector3 q)
        {
            q = p;
            try
            {
                if (findNode == null) findNode = typeof(PathfindingManager).GetMethod("FindClosestNode", new[] { typeof(Vector3), typeof(PathfindingBox.Type), typeof(int) });
                if (findNode == null || PathfindingManager.instance == null) return -1f;
                object node = findNode.Invoke(PathfindingManager.instance, new object[] { p, PathfindingBox.Type.Infantry, -1 });
                if (node == null) return -1f;
                MethodInfo m;
                var t = node.GetType();
                if (!closest.TryGetValue(t, out m)) { m = AccessTools.Method(t, "ClosestPointOnNode", new[] { typeof(Vector3) }); closest[t] = m; }
                if (m == null) return -1f;
                q = (Vector3)m.Invoke(node, new object[] { p });
                return Vector3.Distance(p, q);
            }
            catch { return -1f; }
        }

        // Worst clamped gap over up to 6 authored spawn positions (or the flag itself).
        public static float NavGap(SpawnPoint sp)
        {
            var pts = new List<Vector3>();
            if (sp.spawnpointContainer != null) for (int i = 0; i < sp.spawnpointContainer.childCount && pts.Count < 6; i++) pts.Add(sp.spawnpointContainer.GetChild(i).position);
            if (pts.Count == 0) pts.Add(sp.transform.position);
            float worst = 0f;
            foreach (var p in pts) { float g = GapAt(p); if (g < 0f) return -1f; worst = Mathf.Max(worst, g); }
            return worst;
        }

        static bool ActiveForTeam(TurretSpawner ts, int team)
        {
            return ts != null && ts.spawnedTurret != null && ts.spawnedTurret.Length > team && ts.spawnedTurret[team] != null && ts.spawnedTurret[team].gameObject.activeSelf && !ts.spawnedTurret[team].dead;
        }

        public static So01Flag ReadFlag(SpecOpsMode so, SpawnPoint sp, int index, List<SpawnPoint> scenSpawns)
        {
            var f = new So01Flag { Index = index, Name = sp.shortName, Active = sp.isActiveAndEnabled };
            SpecOpsScenario scen = null;
            if (so.scenarioAtSpawn != null) so.scenarioAtSpawn.TryGetValue(sp, out scen);
            f.IsScenario = scen != null; f.ScenarioType = scen != null ? scen.GetType().Name.Replace("Scenario", "") : "";
            f.ContainerPoints = sp.spawnpointContainer != null ? sp.GetNSpawnPoints(sp.spawnpointContainer) : 0;
            f.NavmeshGap = NavGap(sp);
            f.LandToScenario = scenSpawns.Any(s => s == sp || SpawnPointNeighborManager.HasLandConnection(sp, s));
            f.DistInsertion = ImInsertion.Nearest(so, sp.transform.position);
            f.DistScenario = scenSpawns.Count == 0 ? 99999f : scenSpawns.Min(s => Ground(sp.transform.position, s.transform.position));
            foreach (var ts in sp.turretSpawners) { if (ts == null) continue; f.Turrets++; if (ActiveForTeam(ts, so.defendingTeam)) f.TurretsActive++; }
            try { f.Lzs = sp.GetAllHelicopterLandingZones().Count(); } catch { }
            return f;
        }

        // Everyone who wants to add defenders asks this: the living plus the seats of a helicopter that is waiting for room.
        static int heliSeats;
        internal static int DefendersCounted(int def) { return DefendersAlive(def) + heliSeats; }
        internal static int DefendersAlive(int def) { return ActorManager.instance.actors.Count(a => a != null && a.team == def && !a.dead); }
        static int OursAlive() { return ours.Count(a => a != null && !a.dead); }
        static bool Coop() { try { return CoopBridge.Present && CoopBridge.Active; } catch { return false; } }

        // ---------- the match ----------
        static IEnumerator Run(SpecOpsMode so, int gen, So01Settings s)
        {
            bool enhanced = s != null && s.Enhanced;
            Write("SO-01b Enhanced Spec Ops  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + "  Reloaded " + Plugin.Version);
            Write("Settings: " + (s != null ? s.ToString() : "Native (match not started from Reloaded's match settings)"));
            try
            {
                var gp = GameManager.GameParameters();
                var e = GameManager.instance.lastMapEntry;
                Write("Map: " + (e != null ? e.GetName() + "  scene=" + e.sceneName + "  official=" + e.IsOfficial() : "?")
                    + "  | difficulty " + Options.GetDropdown(OptionDropdown.Id.Difficulty) + ", length " + gp.GetGameLength() + ", night " + gp.nightMode
                    + "  | mutators: " + string.Join(", ", GameManager.instance.gameInfo.activeMutators.Select(m => m == null ? "?" : m.name).ToArray()));
                Write("Defending army: " + GameManager.instance.gameInfo.team[so.defendingTeam].teamName + (ActorManager.instance.hasDefaultSkin[so.defendingTeam] ? "" : " (custom skin)"));
            }
            catch { }

            // Wait for the native patrol generator: loops arrive over a few frames (A* callbacks). Plan once no loop has
            // arrived for 1.5 s, at most 8 s after StartGame.
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 8f && Time.realtimeSinceStartup - Mathf.Max(lastLoopAt, t0) < 1.5f)
            {
                if (so == null || gen != generation) yield break;
                yield return null;
            }
            if (so == null || gen != generation) yield break;

            if (enhanced)
            {
                if (Coop()) { Write("Native: Enhanced is not available in co-op yet (SO-01d). Nothing created."); Plugin.Log.LogInfo("[SO01] co-op: native Spec Ops"); }
                else { Generate(so, s); So07Threat.Begin(flags); }
            }
            else Write("Native Spec Ops (no encounters). Perf only.");

            // Live loop: garrison reactions, staggered patrols, perf windows.
            var frames = new List<float>(4096);
            float w0 = Time.realtimeSinceStartup, tStart = w0;
            var all = new List<float>(65536);
            while (so != null && gen == generation && !GameManager.gameOver)
            {
                ImAwareness.Update();             // IM-03: first, everyone below reads it
                AiTactics.Update();               // SO-10: cover, retreat, alarms, search lines
                So02Side.Update(so);
                So02Rewards.Update(so);
                So04Encounters.Update(so);
                So06Support.Update(so);
                So08Convoy.Update(so);
                SideOps.Update(so);               // pilot rescue, radar sabotage
                So07Threat.Update(so);
                So09Dogs.Update(so);
                try { if (enhancedThisMatch) { UpdateGarrisons(so); UpdateHeli(so); } }
                catch (Exception e) { foreach (var a in ImGarrisons.Unfinished()) try { if (a != null && !a.dead) a.KillSilently(); } catch { } ledger.Disable("update: " + e.GetType().Name); Write("[" + Now() + "] garrison update failed, generation disabled: " + e); Plugin.Log.LogWarning("[SO01] garrison update failed: " + e.Message); enhancedThisMatch = false; }
                if (PerfLog && Time.timeScale > 0f)
                {
                    float ms = Time.unscaledDeltaTime * 1000f;
                    frames.Add(ms); if (all.Count < 200000) all.Add(ms);
                }
                if (PerfLog && Time.realtimeSinceStartup - w0 >= 30f)
                {
                    try { Write("[perf +" + (Time.realtimeSinceStartup - tStart).ToString("0", Inv) + " s] " + PerfLine(So01DirectorModel.Perf(frames)) + ", " + Counts(so)); } catch { }
                    frames.Clear(); w0 = Time.realtimeSinceStartup;
                }
                yield return null;
            }
            if (PerfLog && all.Count > 0) Write("[perf session] " + PerfLine(So01DirectorModel.Perf(all)) + " over " + (Time.realtimeSinceStartup - tStart).ToString("0", Inv) + " s");
            Write("== end " + Now() + (GameManager.gameOver ? " (game over)" : " (level unloaded)") + Summary());
        }

        static string PerfLine(So01PerfWindow w)
        {
            return "fps avg " + w.AvgFps.ToString("0.0", Inv) + ", 1% low " + w.OnePctLowFps.ToString("0.0", Inv) + ", p99 frame " + w.P99Ms.ToString("0.0", Inv)
                + " ms, worst " + w.WorstMs.ToString("0", Inv) + " ms, frames " + w.Frames;
        }

        static string Counts(SpecOpsMode so)
        {
            int def = so.defendingTeam, att = so.attackingTeam;
            int defAlive = 0, defDead = 0, attAlive = 0, alertSquads = 0, inVehicles = 0;
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null) continue;
                if (a.team == def) { if (a.dead) defDead++; else { defAlive++; if (a.IsSeated()) inVehicles++; } }
                else if (a.team == att && !a.dead) attAlive++;
            }
            try { alertSquads = ActorManager.GetSquadsOnTeam(def).Count(q => q != null && q.members.Count > 0 && q.isAlert); } catch { }
            int vehicles = 0;
            try { vehicles = ActorManager.instance.vehicles.Count(v => v != null && !v.dead); } catch { }
            return "defenders alive " + defAlive + " (created " + (defAlive + defDead) + ", seated " + inVehicles + ", alert squads " + alertSquads + ")"
                + ", enhanced alive " + OursAlive() + "/" + ours.Count + ", attackers alive " + attAlive + ", vehicles alive " + vehicles
                + (alertSquads > 0 ? "  [COMBAT]" : "  [quiet]");
        }

        static string Summary()
        {
            if (ledger == null) return So02Side.Summary() + So04Encounters.Summary() + So08Convoy.Summary() + SideOps.Summary() + So05Drones.Summary() + So06Support.Summary() + So07Threat.Summary() + So09Dogs.Summary() + AiTactics.Summary();
            return "; enhanced created " + ledger.Created + ", alive " + OursAlive() + ", garrisons " + garrisons.Count + " (alerted " + garrisons.Count(g => g.Alerted)
                + ", flares " + garrisons.Sum(g => g.Flares) + "), extra patrols " + patrols.Count + (ledger.Disabled ? ", DISABLED: " + ledger.DisabledWhy : "") + ImGarrisons.Summary() + ImAwareness.Summary() + So02Side.Summary() + So04Encounters.Summary() + So08Convoy.Summary() + SideOps.Summary() + So05Drones.Summary() + So06Support.Summary() + So07Threat.Summary() + So09Dogs.Summary() + AiTactics.Summary();
        }

        static readonly List<So01Flag> flags = new List<So01Flag>();   // read once per match, shared with SO-07

        static void Generate(SpecOpsMode so, So01Settings s)
        {
            var sw = Stopwatch.StartNew();
            int def = so.defendingTeam;
            So01Plan plan;
            flags.Clear();
            var spawns = ActorManager.instance.spawnPoints;
            try
            {
                var scenSpawns = so.activeScenarios != null ? so.activeScenarios.Select(x => x.spawn).Where(x => x != null).ToList() : new List<SpawnPoint>();
                for (int i = 0; i < spawns.Length; i++)
                {
                    try { flags.Add(ReadFlag(so, spawns[i], i, scenSpawns)); }
                    catch (Exception e) { Write("  flag [" + i + "] read failed, skipped: " + e.Message); }
                }
                var team = GameManager.instance.gameInfo.team[def];
                var ai = team.availableWeapons.All().Where(w => w != null && w.usableByAi).ToList();
                var mission = new So01Mission
                {
                    TinyMap = Bool(so, "tinyMap"),
                    Coop = Coop(),
                    NativeDefendersAlive = DefendersAlive(def),
                    ArmyFar = ai.Count(w => w.distance == WeaponManager.WeaponEntry.Distance.Far),
                    ArmyFarSniper = ai.Count(w => w.distance == WeaponManager.WeaponEntry.Distance.Far && w.mainRole == Weapon.WeaponRole.Sniper),
                    ArmyAttackHelis = AttackHeliCount(team),
                };
                int seed = So07Threat.Seed != 0 ? So07Threat.Seed : s.Seed != 0 ? s.Seed : (int)((uint)Environment.TickCount % 999999u) + 1;
                s = So11Threats.Choose(s, new So11Facts
                {
                    Tiny = mission.TinyMap, Garrisons = flags.Any(f => So01ProbeModel.Garrison(f).Eligible), CarRoads = loops.Any(l => l.Type == "Car"),
                    HasHelis = mission.ArmyAttackHelis > 0, HasCars = loops.Any(l => l.Type == "Car" && l.Points > 1) && CarCount(team) > 0,
                }, So07Threat.StyleNow, seed);   // SO-11: from here on only this mission's main threats are switched on
                plan = So01DirectorModel.Plan(s, mission, flags, loops, seed, So07Threat.PatrolChange);
                Write("Facts: " + flags.Count + " flags (" + flags.Count(f => f.IsScenario) + " objective), " + loops.Count + " native loops ("
                    + string.Join(", ", loops.Select(l => l.Type + " " + l.Points + " pts").ToArray()) + "), tiny " + mission.TinyMap + ", defenders alive " + mission.NativeDefendersAlive
                    + ", army AI weapons Far " + mission.ArmyFar + " (sniper " + mission.ArmyFarSniper + ")");
                foreach (var f in flags) Write("  " + So01ProbeModel.Garrison(f) + (f.IsScenario ? "" : "  [gap " + (f.NavmeshGap < 0 ? "n/a" : f.NavmeshGap.ToString("0.0", Inv) + " m") + ", turrets active " + f.TurretsActive + "/" + f.Turrets + "]"));
            }
            catch (Exception e)
            {
                Write("Plan failed, native Spec Ops: " + e);
                Plugin.Log.LogWarning("[SO01] plan failed (native): " + e.Message);
                return;
            }
            float planMs = (float)sw.Elapsed.TotalMilliseconds;
            Write("Navmesh gap method: " + GapMethod);
            Write("Encounter seed " + plan.Seed + " (our choices only; the native mission itself is not seeded). Budget " + plan.Budget + ", room under the defender cap " + plan.Room + ". Plan " + planMs.ToString("0.0", Inv) + " ms.");
            foreach (var n in plan.Notes) Write("  skip: " + n);
            So02Side.Begin(so, s, flags, plan, plan.Seed, Bool(so, "tinyMap"), Coop(), Write);
            AiTactics.Begin(so, s, plan.Seed);  // SO-10
            ImAwareness.Begin(so, plan.Seed);   // IM-03: who knows where you are
            So04Encounters.Begin(so, s, flags, loops, loopPaths, plan.Seed);   // SO-04: mines and road ambushes now, responses later
            So08Convoy.Begin(so, s, flags, loops, loopPaths, plan.Seed, Bool(so, "tinyMap"), Coop());   // SO-08: loop now, vehicles once there is room
            SideOps.Begin(so, s, flags, plan, Bool(so, "tinyMap"), Coop());   // pilot rescue and radar sabotage
            So05Drones.EnemyBegin(so, s);   // SO-05: enemy drones (observation at play start, attack drones once alerted)
            So09Dogs.Begin(so, s, plan.Seed);   // SO-09: dog teams, once they have lost you
            So06Support.Begin(so, s, loops, loopPaths, plan.Seed);   // SO-06: what an enemy flare calls (color = kind of support)
            if (plan.Native)
            {
                Write("Native: " + plan.NativeReason + ". Nothing created.");
                Plugin.Log.LogInfo("[SO01] Enhanced -> native: " + plan.NativeReason);
                return;
            }
            foreach (var e in plan.Encounters) Write("  plan: " + e);
            foreach (var q in plan.Posts) Write("  post: " + q);

            ledger = new So01Ledger { Budget = plan.Budget + (s.Density > 0 ? So07ThreatModel.StrongholdBots : 0) };   // + SO-07's extra objective guards
            enhancedThisMatch = true;
            int cap = So01ProbeModel.CapSingle;
            int patrolOrder = 0;
            ImGarrisons.Begin(so, s.Density, cap);
            foreach (var q in plan.Posts) garrisons.Add(new Garrison { Spawn = spawns[q.Flag], Name = q.Name, Post = q });
            foreach (var e in plan.Encounters)
            {
                if (ledger.Disabled) { Write("  skip " + e + ": " + ledger.DisabledWhy); continue; }
                if (e.Kind == "heli") Plugin.Instance.StartCoroutine(HeliLater(so, generation, e, cap, flags, plan.Seed));
                else Plugin.Instance.StartCoroutine(CreatePatrolLater(so, generation, e, cap, 2f + 30f * patrolOrder++));
            }
            Write(plan.Posts.Count + " garrison post(s) planned: soldiers appear within " + ImGarrisonModel.SpawnRange + " m of you, at most " + ImGarrisonModel.Living[s.Density] + " alive at once. " + Counts(so));
            Plugin.Log.LogInfo("[SO01] Enhanced: seed " + plan.Seed + ", " + plan.Encounters.Count + " encounter(s), " + plan.Posts.Count + " post(s), plan " + planMs.ToString("0.0", Inv) + " ms");
        }

        static void Fail(string what, Exception e, List<Actor> created)
        {
            int removed = 0;
            foreach (var a in created)
            {
                try { if (a != null && !a.dead) { a.KillSilently(); removed++; } } catch { }
            }
            ledger.Created += created.Count;     // they were created: cumulative counts them (no silent refill)
            ledger.Disable(what + ": " + e.GetType().Name);
            Write("[" + Now() + "] FAILED " + what + ": " + e.Message + ". Removed " + removed + " partly created actor(s); generation disabled for this match."
                + (ours.Count > 0 ? " Earlier encounter actors remain (" + OursAlive() + " alive): this match is NOT fully native." : " Nothing else was created: native Spec Ops."));
            Plugin.Log.LogWarning("[SO01] " + what + " failed, generation disabled: " + e);
        }

        // Marksman weapon: the army's own long-range AI primaries (sniper role first). The native pick with Distance.Far also
        // draws every "Any" distance weapon, so in 0.85.20.10 no marksman ever got one.
        internal static List<WeaponManager.WeaponEntry> FarPrimaries(int def)
        {
            var prim = GameManager.instance.gameInfo.team[def].availableWeapons.All()
                .Where(w => w != null && w.usableByAi && w.slot == WeaponManager.WeaponSlot.Primary && w.distance == WeaponManager.WeaponEntry.Distance.Far).ToList();
            var snipers = prim.Where(w => w.mainRole == Weapon.WeaponRole.Sniper).ToList();
            return snipers.Count > 0 ? snipers : prim;
        }

        // One garrison soldier: native spawn and loadout, slow detection, and what his role needs.
        internal static void Guard(Actor a, string role, Vector3 at, List<WeaponManager.WeaponEntry> farPool, Garrison g)
        {
            var ai = a.controller as AiActorController;
            if (role == "marksman")
            {
                ai.loadoutStrategy.distance = WeaponManager.WeaponEntry.Distance.Far;
                var lo = ai.GetLoadout();                                    // native pick for secondary/gear
                if (farPool.Count > 0) lo.primary = farPool[UnityEngine.Random.Range(0, farPool.Count)];
                a.SpawnAt(at, Quaternion.identity, lo);
            }
            else a.SpawnAt(at, Quaternion.identity);
            Unaware(ai, role == "marksman");
            if (role == "marksman")
            {
                ai.skill = AiActorController.SkillLevel.Veteran;
                var w = a.weapons != null && a.weapons.Length > 0 && a.weapons[0] != null ? a.weapons[0].weaponEntry : null;
                g.Marksman = a;
                g.MarksmanRole = So01DirectorModel.MarksmanLabel(w != null && w.distance == WeaponManager.WeaponEntry.Distance.Far, w != null && w.mainRole == Weapon.WeaponRole.Sniper)
                    + " (" + (w != null ? w.name : "no primary") + ")";
            }
            if (role == "observer") g.Observer = a;
        }

        // Eyesight of a guard who doesn't know about you (native scenario values).
        static void Unaware(AiActorController ai, bool marksman)
        {
            bool night = GameManager.GameParameters().nightMode;
            float detect = night ? SpecOpsMode.DETECTION_DISTANCE_NIGHT : SpecOpsMode.DETECTION_DISTANCE_DAY;
            ai.modifier.maxDetectionDistance = marksman ? detect * So01DirectorModel.MarksmanDetection : detect;
            ai.ActivateSlowTargetDetection(night ? SpecOpsMode.DETECTION_RATE_NIGHT : SpecOpsMode.DETECTION_RATE_DAY);
        }

        // IM-03: an alerted garrison that found nobody goes back to walking its flag.
        internal static void Calm(Garrison g)
        {
            g.Alerted = false; g.StoodDown = true; g.TurretsLogged = false; g.LookStep = -1; g.GunOrders = 0; g.Gunner = null;
            foreach (var ai in g.Squad.aiMembers) Unaware(ai, ai.actor == g.Marksman);
            g.Squad.SetNotAlert(limitSpeed: true);
            g.Squad.AssignOrder(new Order(Order.OrderType.PatrolBase, g.Spawn, g.Spawn, enabled: true));
            So07Threat.Forget(g);
        }

        // An unaware squad walking its flag (native PatrolBase).
        internal static Squad Post(List<Actor> who, SpawnPoint sp)
        {
            var q = new Squad(who, sp, new Order(Order.OrderType.PatrolBase, sp, sp, enabled: true), null, 0f);
            q.allowRequestNewOrders = false;
            q.SetNotAlert(limitSpeed: true);
            return q;
        }

        internal static bool Stopped { get { return ledger == null || ledger.Disabled; } }
        internal static void Own(Actor a) { if (!ours.Contains(a)) ours.Add(a); }
        // Patrols, helicopter and the extra objective guards. Post soldiers have their own limit (ImGarrisonModel.Living).
        static int SetupAlive() { return ours.Count(a => a != null && !a.dead && !ImGarrisons.IsPosted(a)); }

        // SO-07: extra guards at an objective flag. Same budget, cap, rules and reactions as every garrison.
        internal static void AddGarrison(SpecOpsMode so, SpawnPoint sp, So01Encounter e)
        {
            if (ledger == null || ledger.Disabled) { Write("  skip " + e + ": " + (ledger == null ? "no encounter budget this match" : ledger.DisabledWhy)); return; }
            CreateGarrison(so, sp, e, So01ProbeModel.CapSingle);
        }

        static void CreateGarrison(SpecOpsMode so, SpawnPoint sp, So01Encounter e, int cap)
        {
            int def = so.defendingTeam;
            // The map's own positions at the flag, the ones Battle uses: spawn points and contested spawn points, which are
            // often inside buildings (native RandomPatrolPosition, also where the native PatrolBase order sends them).
            // On the infantry navmesh when a few tries find one; otherwise the native position as it is, like Battle.
            var positions = new List<Vector3>(); int offMesh = 0;
            for (int i = 0; i < e.Bots; i++)
            {
                Vector3 p = Vector3.zero, any = Vector3.zero; bool ok = false, some = false;
                for (int tries = 0; tries < 6 && !ok; tries++)
                {
                    p = sp.RandomPatrolPosition();
                    if (ImInsertion.Nearest(so, p) < So01ProbeModel.InsertionClear) continue;
                    any = p; some = true;
                    float g = GapAt(p);
                    ok = g >= 0f && g <= So01ProbeModel.NavmeshTolerance;
                }
                if (!some) { Write("  skip " + e + ": every spawn position is within " + So01ProbeModel.InsertionClear + " m of insertion"); return; }
                if (!ok) offMesh++;
                positions.Add(ok ? p : any);
            }
            ledger.Living = SetupAlive();
            var why = ledger.Admit(e.Bots, DefendersCounted(def), cap);
            if (why != null) { Write("  skip " + e + ": " + why); return; }

            var g0 = new Garrison { Spawn = sp, Name = sp.shortName, Keep = true };
            var created = new List<Actor>();
            try
            {
                var farPool = FarPrimaries(def);
                for (int i = 0; i < e.Bots; i++)
                {
                    var a = ActorManager.instance.CreateAIActor(def);
                    created.Add(a);
                    Guard(a, e.Roles[i], positions[i], farPool, g0);
                }
                g0.Squad = Post(created, sp);
            }
            catch (Exception ex) { Fail("garrison " + sp.shortName, ex, created); return; }
            g0.Actors = created;
            ours.AddRange(created);
            ledger.Record(created.Count);
            garrisons.Add(g0);
            Write("  created garrison @ " + sp.shortName + ": " + created.Count + " bots" + (g0.Observer != null ? ", observer" : "") + (g0.Marksman != null ? ", " + g0.MarksmanRole : "")
                + ", under a roof " + positions.Count(p => Physics.Raycast(p + Vector3.up, Vector3.up, 12f, 2232321)) + ", off the navmesh " + offMesh
                + ", turrets active " + sp.turretSpawners.Count(t => ActiveForTeam(t, def)) + ". Ledger created " + ledger.Created + "/" + ledger.Budget);
        }

        static IEnumerator CreatePatrolLater(SpecOpsMode so, int gen, So01Encounter e, int cap, float delay)
        {
            // Staggered after the native patrols so patrols on one loop don't bunch (native starts all of them at the
            // waypoint farthest from insertion). Never appears within 100 m of an attacker.
            float t = Time.time + delay;
            int waits = 0; float roomBy = -1f;
            while (true)
            {
                if (so == null || gen != generation) yield break;
                if (Time.time >= t)
                {
                    // 0.85.20.48: skipped for good when the enemy limit was full at that moment, as the helicopter was before .46.
                    if (GameManager.gameOver || ledger == null || ledger.Disabled || Bool(so, "exfiltrationSpawned")) break;
                    if (DefendersCounted(so.defendingTeam) + e.Bots > cap && (roomBy < 0f || Time.time < roomBy))
                    {
                        if (roomBy < 0f) { roomBy = Time.time + So01DirectorModel.PatrolWait; Write("  [" + Now() + "] " + e + " waits for room (" + DefendersCounted(so.defendingTeam) + " of " + cap + " defenders alive)"); }
                        t = Time.time + 2f; yield return null; continue;
                    }
                    var path = loopPaths[e.Target];
                    bool seen = false;
                    try { var start = Farthest(path, so.attackerSpawnPosition); seen = so.attackerActors != null && so.attackerActors.Any(a => a != null && !a.dead && Ground(a.Position(), start) < 100f); } catch { }
                    if (!seen) break;
                    if (++waits >= 4) { Write("  skip " + e + ": attackers stayed near the patrol start"); yield break; }
                    t = Time.time + 15f;
                }
                yield return null;
            }
            if (ledger == null || ledger.Disabled) { if (ledger != null) Write("  skip " + e + ": " + ledger.DisabledWhy); yield break; }
            if (GameManager.gameOver) yield break;
            if (Bool(so, "exfiltrationSpawned")) { Write("  skip " + e + ": exfil already called"); yield break; }
            CreatePatrol(so, e, cap);
        }

        static Vector3 Farthest(List<Vector3> path, Vector3 from)
        {
            Vector3 best = path[0]; float d = -1f;
            foreach (var p in path) { float x = Vector3.Distance(p, from); if (x > d) { d = x; best = p; } }
            return best;
        }

        static void CreatePatrol(SpecOpsMode so, So01Encounter e, int cap)
        {
            int def = so.defendingTeam;
            ledger.Living = SetupAlive();
            var why = ledger.Admit(e.Bots, DefendersCounted(def), cap);
            if (why != null) { Write("  [" + Now() + "] skip " + e + ": " + why); return; }
            int before = ActorManager.instance.actors.Count;
            SpecOpsPatrol p = null;
            try
            {
                p = new SpecOpsPatrol(PathfindingBox.Type.Infantry, loopPaths[e.Target], so);   // native: random direction, native start
                p.Spawn();
                if (p.squad == null || p.squad.members.Count == 0) throw new Exception("native patrol spawned no squad");
                so.activePatrols.Add(p);                                                          // D1: native patrol rules
            }
            catch (Exception ex)
            {
                var created = new List<Actor>();
                for (int i = before; i < ActorManager.instance.actors.Count; i++) { var a = ActorManager.instance.actors[i]; if (a != null && a.team == def) created.Add(a); }
                Fail("patrol " + e.TargetName, ex, created);
                return;
            }
            var members = p.squad.members.Select(m => m.actor).Where(a => a != null).ToList();
            ours.AddRange(members);
            ledger.Record(members.Count);
            patrols.Add(p);
            Write("  [" + Now() + "] created extra patrol on " + e.TargetName + ": " + members.Count + " bots. Ledger created " + ledger.Created + "/" + ledger.Budget + ". " + Counts(so));
        }

        // ---------- attack helicopter patrol (Nick 16 Dec: opt-in, Standard/Heavy) ----------
        static int AttackHeliCount(TeamInfo team)
        {
            try { return team.vehicleSlot[VehicleSpawner.VehicleSpawnType.AttackHelicopter].All().Count(v => v != null && v.prefab != null); } catch { return 0; }
        }

        static int CarCount(TeamInfo team)
        {
            int n = 0;
            foreach (var t in new[] { VehicleSpawner.VehicleSpawnType.Jeep, VehicleSpawner.VehicleSpawnType.JeepMachineGun, VehicleSpawner.VehicleSpawnType.Apc })
                try { n += team.vehicleSlot[t].All().Count(v => v != null && v.prefab != null); } catch { }
            return n;
        }

        static IEnumerator HeliLater(SpecOpsMode so, int gen, So01Encounter e, int cap, List<So01Flag> flags, int seed)
        {
            var rng = new System.Random(seed ^ 0x5e11);
            float delay = So01DirectorModel.HeliDelayMin + (float)rng.NextDouble() * (So01DirectorModel.HeliDelayMax - So01DirectorModel.HeliDelayMin);
            // Wait for the player to take control (native gameIsRunning), then the delay.
            while (so != null && gen == generation && !Bool(so, "gameIsRunning")) yield return null;
            if (so == null || gen != generation) yield break;
            Write("[" + Now() + "] attack helicopter patrol due in " + delay.ToString("0", Inv) + " s");
            float t = Time.time + delay;
            while (Time.time < t) { if (so == null || gen != generation || GameManager.gameOver) yield break; yield return null; }
            if (ledger == null || ledger.Disabled) { if (ledger != null) Write("  skip " + e + ": " + ledger.DisabledWhy); yield break; }
            if (Bool(so, "exfiltrationSpawned")) { Write("  skip " + e + ": exfil already called"); yield break; }
            // 0.85.20.46: it used to be cancelled when the enemy limit was full at that moment. Now it waits for room, and nobody
            // else takes the places that come free.
            if (DefendersAlive(so.defendingTeam) + So01DirectorModel.HeliCrewMax > cap)
            {
                heliSeats = So01DirectorModel.HeliCrewMax;
                Write("[" + Now() + "] attack helicopter patrol waits for room (" + DefendersAlive(so.defendingTeam) + " of " + cap + " defenders alive)");
                while (so != null && gen == generation && !GameManager.gameOver && !Bool(so, "exfiltrationSpawned") && DefendersAlive(so.defendingTeam) + So01DirectorModel.HeliCrewMax > cap) yield return new WaitForSeconds(1f);
                if (so == null || gen != generation || GameManager.gameOver) yield break;
                heliSeats = 0;
                if (ledger == null || ledger.Disabled) yield break;
                if (Bool(so, "exfiltrationSpawned")) { Write("  skip " + e + ": exfil called while it waited"); yield break; }
            }
            if (RadarSabotage.Down) { Write("  skip " + e + ": their radar is destroyed"); yield break; }
            CreateHeli(so, e, cap, flags, rng);
        }

        static void CreateHeli(SpecOpsMode so, So01Encounter e, int cap, List<So01Flag> flags, System.Random rng)
        {
            int def = so.defendingTeam;
            var spawns = ActorManager.instance.spawnPoints;
            // Validate (dry run): slot roll, Helicopter component, seats, roam flags, budget.
            VehicleInfo info = null;
            try
            {
                RarityTier tier = Options.GetDropdown(OptionDropdown.Id.Difficulty) > 1 ? RarityTier.Uncommon : RarityTier.Common;
                info = GameManager.instance.gameInfo.team[def].vehicleSlot[VehicleSpawner.VehicleSpawnType.AttackHelicopter].RollVehicle(tier, RarityTier.Common, RarityTier.Rare, rollHigherTiers: true);
            }
            catch (Exception ex) { Write("  skip " + e + ": slot roll failed (" + ex.Message + ")"); return; }
            if (info != null && info.prefab != null) info = new VehicleInfo(OwnVehicles.Ours(info.prefab, def), info.sourceMod);      // our own helicopter instead of the game's
            var heliPrefab = info != null && info.prefab != null ? info.prefab.GetComponent<Helicopter>() : null;
            if (heliPrefab == null) { Write("  skip " + e + ": " + (info == null ? "no attack helicopter rolled" : "rolled vehicle " + (info.prefab != null ? info.prefab.name : "?") + " is not a helicopter")); return; }
            if (heliPrefab.seats == null || heliPrefab.seats.Count == 0 || heliPrefab.seats.Any(x => x == null)) { Write("  skip " + e + ": " + info.prefab.name + " has a missing seat"); return; }
            var crewSeats = So01DirectorModel.HeliCrew(heliPrefab.seats.Select(x => x.HasAnyMountedWeapons()).ToList());
            var roam = So01DirectorModel.RoamFlags(flags).Where(i => i >= 0 && i < spawns.Length && spawns[i] != null).Select(i => spawns[i]).ToList();
            if (roam.Count == 0) { Write("  skip " + e + ": no roam flag"); return; }
            ledger.Living = SetupAlive();
            var why = ledger.Admit(crewSeats.Count, DefendersAlive(def), cap);
            if (why != null) { Write("  [" + Now() + "] skip " + e + ": " + why); return; }

            // Spawn far out at the native safe altitude, like the native flare helicopter.
            var first = roam[rng.Next(roam.Count)];
            float ang = (float)(rng.NextDouble() * Math.PI * 2);
            var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            var pos = first.transform.position + dir * 1500f;
            pos.y = ExfilHelicopter.CalculateFlightAltitudeLimit(pos, first.transform.position) + 80f;
            var rot = Quaternion.LookRotation(-dir);
            Vehicle v = null;
            var crew = new List<Actor>();
            try
            {
                v = UnityEngine.Object.Instantiate(info.prefab, pos, rot).GetComponent<Vehicle>();
                bool night = GameManager.GameParameters().nightMode;
                foreach (int si in crewSeats)
                {
                    var a = ActorManager.instance.CreateAIActor(def);
                    crew.Add(a);
                    a.SpawnAt(pos, rot);
                    if (!a.EnterSeat(v.seats[si], kickOutOccupant: false)) throw new Exception("crew could not take seat " + si);
                    var ai = a.controller as AiActorController;
                    ai.ActivateSlowTargetDetection(SpecOpsMode.DETECTION_RATE_HELICOPTER_PATROL);
                    ai.targetFlightHeight = 80f;
                    ai.modifier.canSprint = false;
                    ai.modifier.maxDetectionDistance = night ? SpecOpsMode.DETECTION_DISTANCE_NIGHT * 2f : SpecOpsMode.DETECTION_DISTANCE_HELICOPTER_PATROL;
                }
                heliSquad = new Squad(crew, first, new Order(Order.OrderType.Roam, first, first, enabled: true), v, 0f);
                heliSquad.allowRequestNewOrders = false;
                heliSquad.SetNotAlert(limitSpeed: false);     // squads start alert; an idle patrol must not block stealth victory
                heliPatrol = new SpecOpsPatrol(heliSquad, so);  // native patrol rules (D1): flares, search and destroy, stealth rule
                so.activePatrols.Add(heliPatrol);
            }
            catch (Exception ex)
            {
                if (heliPatrol != null) so.activePatrols.Remove(heliPatrol);
                heliPatrol = null; heliSquad = null;
                try { if (v != null) UnityEngine.Object.Destroy(v.gameObject); } catch { }
                Fail("attack helicopter", ex, crew);
                return;
            }
            heliVehicle = v;
            heliRoam = roam;
            ours.AddRange(crew);
            ledger.Record(crew.Count);
            patrols.Add(heliPatrol);
            TrimRoam();
            Write("  [" + Now() + "] created attack helicopter patrol: " + info.prefab.name + ", crew " + crew.Count + " (seats " + string.Join(",", crewSeats.Select(i => i.ToString()).ToArray())
                + "), roaming " + roam.Count + " flag(s) 400 m+ from insertion, spawned 1500 m from " + first.shortName + ". Ledger created " + ledger.Created + "/" + ledger.Budget);
        }

        // Native Roam rebuilds roamingList whenever the Roam order is (re)assigned: keep it to our flags.
        static void TrimRoam()
        {
            if (heliSquad == null || heliSquad.roamingList == null || heliRoam == null) return;
            if (heliSquad.roamingList.Any(sp => !heliRoam.Contains(sp)))
            {
                heliSquad.roamingList.RemoveAll(sp => !heliRoam.Contains(sp));
                if (heliSquad.roamingList.Count == 0) heliSquad.roamingList.AddRange(heliRoam);
            }
        }

        internal static bool HeliUp { get { return heliVehicle != null && !heliVehicle.dead && !heliLeft; } }

        static void UpdateHeli(SpecOpsMode so)
        {
            if (heliSquad == null || heliLeft) return;
            if (heliVehicle == null || heliVehicle.dead || heliSquad.members.Count == 0) return;
            if (Time.frameCount % 30 == 0) TrimRoam();
            // IM-04: out of sight for 20 s it looks at the last place it knows, then goes back to its rounds.
            if (Time.frameCount % 30 == 0 && !Bool(so, "exfiltrationSpawned"))
            {
                Vector3 last;
                if (So07Threat.LostSight(heliPatrol, out last))
                {
                    heliSearchUntil = Time.time + So01DirectorModel.HeliSearch;
                    var look = new Order(Order.OrderType.Move, null, null, enabled: true);
                    look.SetOverrideTargetPosition(last);
                    heliSquad.AssignOrder(look);
                    Write("[" + Now() + "] attack helicopter lost the team: checking the last known position");
                }
                else if (heliSearchUntil > 0f && So07Threat.ChasingNow(heliPatrol)) heliSearchUntil = 0f;
                else if (heliSearchUntil > 0f && Time.time > heliSearchUntil)
                {
                    heliSearchUntil = 0f;
                    foreach (var ai in heliSquad.aiMembers) ai.ActivateSlowTargetDetection(SpecOpsMode.DETECTION_RATE_HELICOPTER_PATROL);
                    heliSquad.SetNotAlert(limitSpeed: false);
                    heliSquad.AssignOrder(heliPatrol.patrolOrder);
                    TrimRoam();
                    Write("[" + Now() + "] attack helicopter gave up and went back to its rounds");
                }
            }
            if (Bool(so, "exfiltrationSpawned") || RadarSabotage.Down)
            {
                // Exfil called, or their radar destroyed: leave. Off the native patrol list (no flares, no search and destroy), blind, fly 3 km out.
                heliLeft = true;
                so.activePatrols.Remove(heliPatrol);
                foreach (var ai in heliSquad.aiMembers) ai.modifier.maxDetectionDistance = -100000f;
                var away = new Order(Order.OrderType.Move, null, null, enabled: true);
                Vector3 from = so.attackerSpawnPosition;
                try { from = LocalPlayer.actor.Position(); } catch { }
                var d = (heliVehicle.transform.position - from).ToGround();
                if (d.sqrMagnitude < 1f) d = Vector3.forward;
                away.SetOverrideTargetPosition(heliVehicle.transform.position + d.normalized * 3000f);
                heliSquad.SetNotAlert(limitSpeed: false);
                heliSquad.AssignOrder(away);
                Write("[" + Now() + "] " + (RadarSabotage.Down ? "radar destroyed" : "exfil called") + ": attack helicopter leaves the area");
            }
        }

        // Native scenario reactions for garrisons, plus the observer's flare.
        static void UpdateGarrisons(SpecOpsMode so)
        {
            ImGarrisons.Update();
            bool exfilCalled = Bool(so, "exfiltrationSpawned");
            foreach (var g in garrisons)
            {
                if (!g.Alive) continue;
                if (!g.Alerted && g.Squad.isAlert)
                {
                    g.Alerted = true; g.AlertAt = Time.time;
                    foreach (var ai in g.Squad.aiMembers)
                    {
                        ai.modifier.maxDetectionDistance = SpecOpsMode.ALERT_DETECTION_DISTANCE;
                        ai.DeactivateSlowTargetDetection();
                    }
                    if (g.Squad.order != null && g.Squad.order.type == Order.OrderType.PatrolBase)
                        g.Squad.AssignOrder(new Order(Order.OrderType.Defend, g.Spawn, g.Spawn, enabled: true));
                    Write("[" + Now() + "] garrison " + g.Name + " alerted (" + g.Squad.members.Count + " alive): Defend order at the flag");
                }
                ImAwareness.Garrison(g);          // IM-03: may stand down again
                if (!g.Alerted) continue;
                // Mounted guns (Nick 16 Dec): native Defend only mans AA or "always man" turrets in Spec Ops (every flag is
                // the defenders', so no turret "faces an enemy spawn"). One guard at a time takes a free turret at his own
                // flag through the native GotoAndEnterVehicle; the native AI aims and fires. Native Defend keeps him there
                // (IsValidDefenseTurret covers every turret of the flag).
                if (Time.time >= g.NextGunCheck)
                {
                    g.NextGunCheck = Time.time + 5f;
                    bool manned = g.Squad.members.Any(m => m.actor != null && !m.actor.dead && m.actor.IsSeated() && m.actor.seat.vehicle != null && m.actor.seat.vehicle.isTurret);
                    bool walking = g.Gunner != null && !g.Gunner.dead && !g.Gunner.IsSeated() && Time.time - g.GunOrderAt < 30f;   // give him 30 s to get there
                    if (!manned && !walking && g.GunOrders < 4)
                    {
                        Vehicle free = null;
                        foreach (var ts in g.Spawn.turretSpawners)
                        {
                            if (ts == null) continue;
                            var t = ts.GetActiveTurret();
                            if (t != null && !t.dead && !t.IsFull() && !t.AllSeatsReserved()) { free = t; break; }
                        }
                        var pick = free == null ? null : g.Squad.aiMembers
                            .Where(ai => ai != null && ai.actor != null && !ai.actor.dead && !ai.actor.IsSeated() && ai.actor != g.Observer)
                            .OrderBy(ai => ai.actor == g.Marksman ? 1 : 0)
                            .ThenBy(ai => Vector3.Distance(ai.actor.Position(), free.transform.position)).FirstOrDefault();
                        if (pick != null)
                        {
                            pick.GotoAndEnterVehicle(free);
                            g.Gunner = pick.actor; g.GunOrders++; g.GunOrderAt = Time.time;
                            Write("[" + Now() + "] garrison " + g.Name + ": " + pick.actor.name + " sent to turret " + free.name + " (native GotoAndEnterVehicle, order " + g.GunOrders + ")");
                        }
                    }
                }
                if (!g.TurretsLogged && Time.time - g.AlertAt >= 20f)
                {
                    g.TurretsLogged = true;
                    int manned = g.Squad.members.Count(m => m.actor != null && m.actor.IsSeated() && m.actor.seat.vehicle != null && m.actor.seat.vehicle.isTurret);
                    int active = g.Spawn.turretSpawners.Count(t => ActiveForTeam(t, so.defendingTeam));
                    Write("[" + Now() + "] turret check " + g.Name + " 20 s after alert: " + manned + " member(s) in turrets, " + active + " active turret(s) at the flag"
                        + ", gun orders " + g.GunOrders);
                }
                // Observer: the native scenario flare rule (alert for 10 s, someone has a target, native cooldown, open sky).
                var o = g.Observer;
                if (o != null && !o.dead && !exfilCalled && Time.time - g.AlertAt >= 10f && !So06Support.Busy && !so.FlareIsOnCooldown() && g.Squad.AnyMemberHasSpottedTarget()
                    && !Physics.Raycast(o.CenterPosition(), Vector3.up, 2232321f))
                {
                    so.FireFlare(o, g.Spawn);
                    g.Flares++;
                    Write("[" + Now() + "] observer at " + g.Name + " fires a flare (FireFlare; SO-06 decides what it calls when support flares are on)");
                }
            }
        }
    }
}
