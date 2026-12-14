// SO-01a Enhanced Spec Ops native capability probe. DEVELOPER-ONLY: compiled only with SO01_PROBE=1 ./build.sh.
// Runs by itself at the start of every Spec Ops match and writes BepInEx/so01/probe-<scene>-<time>.txt:
//   setup    (4 s after StartGame): mission flags, flags + turrets + navmesh/land facts, native patrol loops and patrols,
//            defending army slots and AI weapons, mutators, actor counts, and the SO-01b eligibility verdicts
//            (So01ProbeModel) with skip reasons and a Light-density preview.
//   inserted (when the attackers take control): counts, turret activity, patrol state.
//   perf     (every 30 s until the match ends): fps, worst frame, living actors/squads/vehicles.
// READ ONLY. It never spawns, never calls UnityEngine.Random, never writes game objects or native lists. All reads are
// wrapped so a failure only ends the probe ("[SO01] probe failed"), never the match.
#if SO01_PROBE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So01Probe
    {
        static readonly List<So01Loop> loops = new List<So01Loop>();
        static int generation;
        static string file;
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        static string Dir() { return Path.Combine(BepInEx.Paths.BepInExRootPath, "so01"); }
        static void Append(StringBuilder sb)
        {
            try { Directory.CreateDirectory(Dir()); File.AppendAllText(file, sb.ToString()); }
            catch (Exception e) { Plugin.Log.LogWarning("[SO01] write failed: " + e.Message); }
        }
        static string M(float v) { return v.ToString("0", Inv); }
        static float Ground(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }
        static object Field(object o, string name)
        {
            try { var f = AccessTools.Field(o.GetType(), name); return f != null ? f.GetValue(o) : null; } catch { return null; }
        }
        static string F(object o, string name) { var v = Field(o, name); return v == null ? "?" : v.ToString(); }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(SpecOpsMode), "StartGame")]
            [HarmonyPrefix]
            static void Before() { loops.Clear(); }   // loops register asynchronously after StartGame; clear for the new match

            [HarmonyPatch(typeof(SpecOpsMode), "StartGame")]
            [HarmonyPostfix]
            static void After(SpecOpsMode __instance)
            {
                try
                {
                    generation++;
                    string scene = "unknown";
                    try { var e = GameManager.instance.lastMapEntry; if (e != null) scene = e.sceneName; } catch { }
                    foreach (var c in Path.GetInvalidFileNameChars()) scene = scene.Replace(c, '_');
                    file = Path.Combine(Dir(), "probe-" + scene + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", Inv) + ".txt");
                    Plugin.Instance.StartCoroutine(Run(__instance, generation));
                }
                catch (Exception e) { Plugin.Log.LogWarning("[SO01] probe failed to start: " + e.Message); }
            }

            [HarmonyPatch(typeof(SpecOpsMode), nameof(SpecOpsMode.RegisterPatrol))]
            [HarmonyPostfix]
            static void Loop(PathfindingBox.Type type, List<Vector3> path)
            {
                try
                {
                    float len = 0f;
                    for (int i = 0; i < path.Count; i++) len += Vector3.Distance(path[i], path[(i + 1) % path.Count]);
                    loops.Add(new So01Loop { Type = type.ToString(), Points = path.Count, Length = len });
                }
                catch { }
            }
        }

        static IEnumerator Run(SpecOpsMode so, int gen)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 4f) { if (so == null || gen != generation) yield break; yield return null; }
            Snapshot(so, "setup", true);
            var running = AccessTools.Field(typeof(SpecOpsMode), "gameIsRunning");
            while (so != null && gen == generation && !(running != null && (bool)running.GetValue(so)) && Time.realtimeSinceStartup - t0 < 900f) yield return null;
            if (so == null || gen != generation) { Tail("ended before insertion"); yield break; }
            Snapshot(so, "inserted", false);
            int frames = 0; float worst = 0f, w0 = Time.realtimeSinceStartup;
            while (so != null && gen == generation)
            {
                frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                if (Time.realtimeSinceStartup - w0 >= 30f)
                {
                    float span = Time.realtimeSinceStartup - w0;
                    var sb = new StringBuilder();
                    try { sb.Append("[perf +" + M(Time.realtimeSinceStartup - t0) + " s] fps " + (frames / span).ToString("0.0", Inv) + ", worst frame " + M(worst * 1000f) + " ms, " + Counts(so) + "\n"); }
                    catch (Exception e) { sb.Append("[perf] read failed: " + e.Message + "\n"); }
                    Append(sb);
                    frames = 0; worst = 0f; w0 = Time.realtimeSinceStartup;
                }
                yield return null;
            }
            Tail("match ended or level unloaded");
        }

        static void Tail(string why) { var sb = new StringBuilder(); sb.Append("== end: " + why + " at " + DateTime.Now.ToString("HH:mm:ss", Inv) + "\n"); Append(sb); }

        static string Counts(SpecOpsMode so)
        {
            int def = so.defendingTeam, att = 1 - def;
            int defAlive = 0, defDead = 0, attAlive = 0, other = 0;
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null) continue;
                if (a.team == def) { if (a.dead) defDead++; else defAlive++; }
                else if (a.team == att) { if (!a.dead) attAlive++; }
                else other++;
            }
            int vehicles = 0;
            try { vehicles = ActorManager.instance.vehicles.Count(v => v != null && !v.dead); } catch { }
            int sqDef = 0, sqAtt = 0;
            try { sqDef = ActorManager.GetSquadsOnTeam(def).Count; sqAtt = ActorManager.GetSquadsOnTeam(att).Count; } catch { }
            return "defenders alive " + defAlive + " dead " + defDead + " (created " + (defAlive + defDead) + "), attackers alive " + attAlive
                + ", other " + other + ", squads def " + sqDef + " att " + sqAtt + ", vehicles alive " + vehicles + ", actors total " + ActorManager.instance.actors.Count;
        }

        static void Snapshot(SpecOpsMode so, string stage, bool full)
        {
            var sb = new StringBuilder();
            try
            {
                if (full) Setup(so, sb); else Inserted(so, sb);
            }
            catch (Exception e) { sb.Append("[SO01] " + stage + " failed: " + e + "\n"); Plugin.Log.LogWarning("[SO01] probe " + stage + " failed: " + e.Message); }
            Append(sb);
            if (full) Plugin.Log.LogInfo("[SO01] probe " + stage + " -> " + file);
        }

        static string Role()
        {
            try { return CoopBridge.Present ? (CoopBridge.Active ? "co-op " + CoopBridge.Role : "single player (RavenM loaded, no session)") : "single player"; }
            catch { return "?"; }
        }

        static void Setup(SpecOpsMode so, StringBuilder sb)
        {
            int def = so.defendingTeam;
            var gp = GameManager.GameParameters();
            sb.Append("SO-01a native capability probe (read only, spawns nothing)  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + "\n");
            sb.Append("Reloaded " + Plugin.Version + ", game build " + F(GameManager.instance, "buildNumber") + ", " + Role() + "\n");
            try
            {
                var e = GameManager.instance.lastMapEntry;
                sb.Append("Map: " + e.GetName() + "  scene=" + e.sceneName + "  official=" + e.IsOfficial() + "  custom=" + e.isCustomMap + "  mod=" + e.GetModTitle() + "\n");
            }
            catch { sb.Append("Map: ?\n"); }
            sb.Append("Mission: difficulty " + Options.GetDropdown(OptionDropdown.Id.Difficulty) + ", length " + gp.GetGameLength() + ", night " + gp.nightMode
                + ", teammates " + gp.configuration.GetRange("teammates") + ", attackers team " + so.attackingTeam + ", defenders team " + def + "\n");
            sb.Append("Native flags: tinyMap " + F(so, "tinyMap") + ", nInfantryPatrols " + F(so, "nInfantryPatrols") + ", car " + F(so, "allowCarPatrol")
                + ", boat " + F(so, "allowBoatPatrol") + ", heli patrol " + F(so, "allowHelicopterPatrol") + ", heli exfil " + F(so, "allowHelicopterExfil")
                + ", APC " + so.patrolUseApc + ", attack boat " + so.patrolUseAttackBoat + ", Talon " + so.isTalonTeam + "\n");
            try { sb.Append("Mutators: " + string.Join(", ", GameManager.instance.gameInfo.activeMutators.Select(m => m == null ? "?" : m.name).ToArray()) + "\n"); } catch { sb.Append("Mutators: ?\n"); }
            sb.Append("Insertion: " + so.attackerSpawnPosition.ToString("0") + "\n");
            sb.Append("Counts: " + Counts(so) + "\n");
            int lzTotal = 0;
            try { lzTotal = PathfindingManager.instance.helicopterLandingZones != null ? PathfindingManager.instance.helicopterLandingZones.Length : 0; } catch { }
            sb.Append("Helicopter LZs (navmesh-generated): " + lzTotal + "\n");

            // Navmesh connection graphs (native, read-only lookups of precomputed areas).
            var scenSpawns = so.activeScenarios != null ? so.activeScenarios.Select(s => s.spawn).Where(s => s != null).ToList() : new List<SpawnPoint>();
            foreach (PathfindingBox.Type t in new[] { PathfindingBox.Type.Infantry, PathfindingBox.Type.Car, PathfindingBox.Type.Boat })
            {
                try
                {
                    var graphs = SpawnPointNeighborManager.GetSortedConnectionGraphsByNavmesh(t);
                    sb.Append("Navmesh " + t + ": " + graphs.Count + " connected group(s), sizes " + string.Join("/", graphs.Select(g => g.spawns.Count.ToString()).ToArray())
                        + ", group holding an objective has " + graphs.Where(g => scenSpawns.Any(g.Contains)).Select(g => g.spawns.Count).DefaultIfEmpty(0).First() + " flag(s)\n");
                }
                catch (Exception e) { sb.Append("Navmesh " + t + ": read failed " + e.Message + "\n"); }
            }

            // Scenarios and native patrols.
            sb.Append("\n-- Native objectives --\n");
            if (so.activeScenarios != null) foreach (var s in so.activeScenarios)
                sb.Append("  " + s.GetType().Name + " @ " + (s.spawn != null ? s.spawn.shortName : "?") + ", garrison " + (s.actors != null ? s.actors.Count : 0)
                    + ", objective '" + (s.objective != null && s.objective.text != null ? s.objective.text.text : "-") + "'\n");
            else sb.Append("  activeScenarios null (co-op guest before state packet?)\n");
            sb.Append("  activeObjectives " + (so.activeObjectives != null ? so.activeObjectives.Count.ToString() : "null") + "\n");
            sb.Append("-- Native patrol loops registered --\n");
            if (loops.Count == 0) sb.Append("  none\n");
            foreach (var l in loops) sb.Append("  " + l.Type + ": " + l.Points + " points, " + M(l.Length) + " m loop\n");
            sb.Append("-- Native patrols --\n");
            if (so.activePatrols != null) foreach (var p in so.activePatrols) sb.Append("  " + PatrolLine(p) + "\n");
            else sb.Append("  activePatrols null (co-op guest: patrols are not synced as objects)\n");

            // Flags.
            sb.Append("\n-- Flags (spawn points) --\n");
            var flags = new List<So01Flag>();
            var spawns = ActorManager.instance.spawnPoints;
            for (int i = 0; i < spawns.Length; i++)
            {
                var sp = spawns[i];
                try {
                var f = new So01Flag { Index = i, Name = sp.shortName, Active = sp.isActiveAndEnabled };
                SpecOpsScenario scen = null;
                if (so.scenarioAtSpawn != null) so.scenarioAtSpawn.TryGetValue(sp, out scen);
                f.IsScenario = scen != null; f.ScenarioType = scen != null ? scen.GetType().Name.Replace("Scenario", "") : "";
                f.ContainerPoints = sp.spawnpointContainer != null ? sp.GetNSpawnPoints(sp.spawnpointContainer) : 0;
                f.NavmeshGap = NavGap(sp);
                f.LandToScenario = scenSpawns.Any(s => s == sp || SpawnPointNeighborManager.HasLandConnection(sp, s));
                bool water = scenSpawns.Any(s => s != sp && SpawnPointNeighborManager.HasWaterConnection(sp, s));
                f.DistInsertion = Ground(sp.transform.position, so.attackerSpawnPosition);
                f.DistScenario = scenSpawns.Count == 0 ? 99999f : scenSpawns.Min(s => Ground(sp.transform.position, s.transform.position));
                var turretText = new List<string>();
                foreach (var ts in sp.turretSpawners)
                {
                    if (ts == null) continue;
                    f.Turrets++;
                    bool on = ts.spawnedTurret != null && ts.spawnedTurret.Length > def && ts.spawnedTurret[def] != null && ts.spawnedTurret[def].gameObject.activeSelf && !ts.spawnedTurret[def].dead;
                    if (on) f.TurretsActive++;
                    turretText.Add(ts.typeToSpawn + (ts.spawnBehaviour == TurretSpawner.SpawnBehaviour.Scripted ? "/scripted" : "") + (on ? " ON" : " off"));
                }
                try { f.Lzs = sp.GetAllHelicopterLandingZones().Count(); } catch { }
                flags.Add(f);
                sb.Append("  [" + i + "] " + sp.shortName + (f.IsScenario ? "  OBJECTIVE " + f.ScenarioType : "") + (sp.isGhostSpawn ? "  ghost" : "") + (f.Active ? "" : "  INACTIVE")
                    + "  owner " + sp.owner + ", positions " + f.ContainerPoints + ", navmesh gap " + (f.NavmeshGap < 0 ? "n/a" : f.NavmeshGap.ToString("0.0", Inv) + " m")
                    + ", land->obj " + f.LandToScenario + ", water->obj " + water + ", to insertion " + M(f.DistInsertion) + " m, to objective " + M(f.DistScenario) + " m"
                    + ", LZs " + f.Lzs + ", areas inf/car/boat " + sp.closestInfantryNavmeshArea + "/" + sp.closestCarNavmeshArea + "/" + sp.closestBoatNavmeshArea
                    + ", turrets " + (turretText.Count == 0 ? "none" : string.Join(", ", turretText.ToArray()))
                    + ", vehicle spawners " + sp.vehicleSpawners.Count(v => v != null) + " (enabled " + string.Join(",", sp.vehicleSpawners.Where(v => v != null && v.enabled).Select(v => v.typeToSpawn.ToString()).ToArray()) + ")\n");
                } catch (Exception e) { sb.Append("  [" + i + "] read failed: " + e.Message + "\n"); }
            }

            // Army (defending team), read from the team's slots without rolling.
            sb.Append("\n-- Defending army --\n");
            var team = GameManager.instance.gameInfo.team[def];
            foreach (var kv in team.vehicleSlot.OrderBy(k => (int)k.Key))
            {
                var names = kv.Value.All().Where(v => v != null).Select(v => v.name).ToList();
                sb.Append("  vehicle " + kv.Key + ": " + names.Count + (names.Count > 0 ? " (" + string.Join(", ", names.Take(4).ToArray()) + (names.Count > 4 ? ", ..." : "") + ")" : "  EMPTY") + "\n");
            }
            foreach (var kv in team.turretSlot.OrderBy(k => (int)k.Key))
            {
                var names = kv.Value.All().Where(v => v != null).Select(v => v.name).ToList();
                sb.Append("  turret " + kv.Key + ": " + names.Count + (names.Count > 0 ? " (" + string.Join(", ", names.Take(3).ToArray()) + ")" : "  EMPTY") + "\n");
            }
            var mission = new So01Mission { Coop = CoopBridge.Present && CoopBridge.Active };
            try
            {
                var ai = team.availableWeapons.All().Where(w => w != null && w.usableByAi).ToList();
                var far = ai.Where(w => w.distance == WeaponManager.WeaponEntry.Distance.Far).ToList();
                mission.ArmyFar = far.Count;
                mission.ArmyFarSniper = far.Count(w => w.mainRole == Weapon.WeaponRole.Sniper);
                sb.Append("  AI weapons " + ai.Count + ", Far " + far.Count + " (" + string.Join(", ", far.Take(5).Select(w => w.name + "/" + w.mainRole).ToArray()) + ")"
                    + ", Mortar-role " + ai.Count(w => w.mainRole == Weapon.WeaponRole.Mortar) + "\n");
            }
            catch (Exception e) { sb.Append("  weapons read failed: " + e.Message + "\n"); }

            // Eligibility (So01ProbeModel) and Light preview.
            object tiny = Field(so, "tinyMap");
            mission.TinyMap = tiny is bool && (bool)tiny;
            mission.NativeDefendersAlive = ActorManager.instance.actors.Count(a => a != null && a.team == def && !a.dead);
            sb.Append("\n-- SO-01b eligibility (provisional rules) --\n");
            foreach (var f in flags) sb.Append("  " + So01ProbeModel.Garrison(f) + "\n");
            foreach (var f in flags.Where(x => !x.IsScenario)) sb.Append("  " + So01ProbeModel.QrfSource(f) + "\n");
            foreach (var v in So01ProbeModel.Patrols(loops)) sb.Append("  " + v + "\n");
            sb.Append("  marksman role: " + So01ProbeModel.MarksmanRole(mission) + "\n");
            sb.Append("  observer: " + (flags.Any(x => So01ProbeModel.Garrison(x).Eligible) ? "available inside garrisons (native flare)" : "skip, no garrison") + "\n");
            var pv = So01ProbeModel.PreviewLight(mission, flags, loops);
            sb.Append("  Light preview: budget " + pv.Budget + " (defenders alive " + mission.NativeDefendersAlive + ", cap " + So01ProbeModel.Cap(mission) + "), "
                + pv.Garrisons + " garrison(s), " + pv.Patrols + " extra patrol(s), " + pv.ExtraBots + " extra bots" + (pv.Note != "" ? "  [" + pv.Note + "]" : "") + "\n\n");
        }

        static string PatrolLine(SpecOpsPatrol p)
        {
            int n = p.squad != null ? p.squad.members.Count : -1;
            string veh = "on foot";
            try { if (p.squad != null && p.squad.squadVehicle != null) veh = p.squad.squadVehicle.name; } catch { }
            return p.type + ", members " + n + ", " + veh + ", alert " + (p.squad != null && p.squad.isAlert) + ", objective " + (p.objective != null && p.objective.text != null ? "'" + p.objective.text.text + "'" : "none");
        }

        static void Inserted(SpecOpsMode so, StringBuilder sb)
        {
            int def = so.defendingTeam;
            sb.Append("== inserted at " + DateTime.Now.ToString("HH:mm:ss", Inv) + ": " + Counts(so) + "\n");
            int on = 0, total = 0;
            foreach (var sp in ActorManager.instance.spawnPoints)
                foreach (var ts in sp.turretSpawners)
                {
                    if (ts == null) continue; total++;
                    var t = ts.spawnedTurret != null && ts.spawnedTurret.Length > def ? ts.spawnedTurret[def] : null;
                    if (t != null && t.gameObject.activeSelf && !t.dead) on++;
                }
            int manned = ActorManager.instance.actors.Count(a => a != null && !a.dead && a.team == def && a.IsSeated() && a.seat.vehicle != null && a.seat.vehicle.isTurret);
            sb.Append("  turrets active for defenders " + on + "/" + total + ", defenders manning turrets " + manned + "\n");
            if (so.activePatrols != null) foreach (var p in so.activePatrols) sb.Append("  patrol " + PatrolLine(p) + "\n");
            else sb.Append("  activePatrols null\n");
            sb.Append("  objectives " + (so.activeObjectives != null ? so.activeObjectives.Count.ToString() : "null") + ", objective UI entries " + ObjectiveUiCount() + "\n");
        }

        static string ObjectiveUiCount()
        {
            try { var l = Field(ObjectiveUi.instance, "entries") as System.Collections.ICollection; return l != null ? l.Count.ToString() : "?"; } catch { return "?"; }
        }

        // Worst distance from up to 6 authored spawn positions (or the flag itself) to the infantry navmesh. Uses the native
        // FindClosestNode through reflection (GraphNode/Int3 live in AstarPathfindingProject, which the build doesn't reference).
        static MethodInfo findNode;
        static float NavGap(SpawnPoint sp)
        {
            try
            {
                if (findNode == null) findNode = typeof(PathfindingManager).GetMethod("FindClosestNode", new[] { typeof(Vector3), typeof(PathfindingBox.Type), typeof(int) });
                var pts = new List<Vector3>();
                if (sp.spawnpointContainer != null) for (int i = 0; i < sp.spawnpointContainer.childCount && pts.Count < 6; i++) pts.Add(sp.spawnpointContainer.GetChild(i).position);
                if (pts.Count == 0) pts.Add(sp.transform.position);
                float worst = 0f;
                foreach (var p in pts)
                {
                    object node = findNode.Invoke(PathfindingManager.instance, new object[] { p, PathfindingBox.Type.Infantry, -1 });
                    if (node == null) return -1f;
                    object pos = AccessTools.Field(node.GetType(), "position").GetValue(node);
                    var tp = pos.GetType();
                    var v = new Vector3((int)AccessTools.Field(tp, "x").GetValue(pos), (int)AccessTools.Field(tp, "y").GetValue(pos), (int)AccessTools.Field(tp, "z").GetValue(pos)) * 0.001f;
                    worst = Mathf.Max(worst, Vector3.Distance(p, v));
                }
                return worst;
            }
            catch { return -1f; }
        }
    }
}
#endif
