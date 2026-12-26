// IM-01 Battlefield Immersion probes. DEVELOPER-ONLY: compiled only with IM01_PROBE=1 ./build.sh.
// Two parts, both single file: BepInEx/so01/im01-<scene>-<time>.txt.
//   Cost (P7), always on in a Spec Ops match, READ ONLY: time per frame in our systems and in the game's soldier code,
//     memory, and in co-op RavenM's traffic, every 30 s with the living defenders of that moment.
//   Tests (P1 guns, P2 withdrawal, P3 helicopter landings), only after pressing F5 twice in a live single-player mission.
//     Since 0.85.20.50 F5 runs only P6, the shore test for boats: P1 to P3 have their answers (IM-01_RESULTS.md).
//     They create and remove soldiers and helicopters, so that mission is a test mission: the player's squad can't be seen
//     or hurt while they run, and everything they made is removed at the end or when the mission ends.
// Verdicts are in ImProbeModel (unit tested). The key is fixed, not a setting: this file is never in a release build.
#if IM01_PROBE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class ImProbe
    {
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        const KeyCode TestKey = KeyCode.F5;   // free: F4/F6/F8/F9 are ours, F7-F11 the game's and Unity Explorer's
        static SpecOpsMode match;
        static string file;

        static string N(float v) { return v.ToString("0.0", Inv); }
        static string N3(float v) { return v.ToString("0.000", Inv); }
        static void Write(string line)
        {
            if (file == null) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.AppendAllText(file, line + "\n"); }
            catch (Exception e) { Plugin.Log.LogWarning("[IM01] write failed: " + e.Message); }
        }
        static void Log(string line) { Write("[" + So01Director.Now() + "] " + line); }

        // ================================================================ cost (P7)
        static readonly Dictionary<MethodBase, ImCost> costOf = new Dictionary<MethodBase, ImCost>();
        static readonly List<ImCost> costs = new List<ImCost>();
        static readonly ImCost ai = new ImCost("game: soldier thinking (AiActorController.Update)");
        static readonly ImCost body = new ImCost("game: soldier body (Actor.Update)");
        static readonly double TickMs = 1000.0 / Stopwatch.Frequency;
        static readonly List<float> frames = new List<float>(4096);
        static float windowAt;

        public static void Init(Harmony h)
        {
            costs.Add(ai); costs.Add(body);
            Time2(h, AccessTools.Method(typeof(AiActorController), "Update"), "AiBefore", "AiAfter");
            Time2(h, AccessTools.Method(typeof(Actor), "Update"), "BodyBefore", "BodyAfter");
            Watch(h, typeof(ActorManager), "UpdateActorInteractions", "game: sight checks");
            Watch(h, typeof(So01Director), "UpdateGarrisons", "SO-01 garrisons");
            Watch(h, typeof(So02Side), "Update", "SO-02 side objectives");
            Watch(h, typeof(So04Encounters), "Update", "SO-04 encounters");
            Watch(h, typeof(ImAwareness), "Update", "IM-03 awareness with the one soldier scan");
            Watch(h, typeof(So05Drones), "Tick", "SO-05 drones");
            Watch(h, typeof(So05Drones), "UpdateEnemies", "  part: SO-05 enemy drones");
            Watch(h, typeof(So05Drones), "SimFire", "  part: SO-05 fire at drones");
            Watch(h, typeof(So06Support), "Update", "SO-06 flares");
            Watch(h, typeof(So06Support), "Scan", "  part: SO-06 flare callers");
            Watch(h, typeof(So07Threat), "Update", "SO-07 alert level");
            Watch(h, typeof(So08Convoy), "Update", "SO-08 convoy");
            Plugin.Log.LogInfo("[IM01] probe build: timing " + costs.Count + " systems; F5 twice in a Spec Ops mission runs the tests");
        }

        static void Time2(Harmony h, MethodBase m, string before, string after)
        {
            try { h.Patch(m, new HarmonyMethod(typeof(ImProbe), before) { priority = Priority.First }, new HarmonyMethod(typeof(ImProbe), after) { priority = Priority.Last }); }
            catch (Exception e) { Plugin.Log.LogWarning("[IM01] can't time " + (m == null ? "a missing method" : m.DeclaringType.Name + "." + m.Name) + ": " + e.Message); }
        }
        static void Watch(Harmony h, Type t, string method, string name)
        {
            var m = AccessTools.Method(t, method);
            if (m == null) { Plugin.Log.LogWarning("[IM01] no " + t.Name + "." + method); return; }
            var c = new ImCost(name); costs.Add(c); costOf[m] = c;
            Time2(h, m, "Before", "After");
        }
        static void Before(ref long __state) { __state = Stopwatch.GetTimestamp(); }
        static void After(long __state, MethodBase __originalMethod) { ImCost c; if (costOf.TryGetValue(__originalMethod, out c)) c.Add((Stopwatch.GetTimestamp() - __state) * TickMs); }
        static void AiBefore(ref long __state) { __state = Stopwatch.GetTimestamp(); }
        static void AiAfter(long __state) { ai.Add((Stopwatch.GetTimestamp() - __state) * TickMs); }
        static void BodyBefore(ref long __state) { __state = Stopwatch.GetTimestamp(); }
        static void BodyAfter(long __state) { body.Add((Stopwatch.GetTimestamp() - __state) * TickMs); }

        static void Window()
        {
            float span = Time.realtimeSinceStartup - windowAt;
            var p = So01DirectorModel.Perf(frames);
            int def = match.defendingTeam, alive = So01Director.DefendersAlive(def);
            int vehicles = 0; try { vehicles = ActorManager.instance.vehicles.Count(v => v != null && !v.dead); } catch { }
            long mb = 1024 * 1024; string ram = "?";
            try { using (var me = Process.GetCurrentProcess()) ram = (me.WorkingSet64 / mb).ToString(Inv); } catch { }
            Log("cost over " + N(span) + " s" + (running != null ? " [TESTS RUNNING]" : "") + ": defenders alive " + alive + ", vehicles " + vehicles + ", fps avg " + N(p.AvgFps) + ", 1% low " + N(p.OnePctLowFps)
                + ", worst " + ImProbeModel.Ms(p.WorstMs) + "; memory " + ram + " MB, managed " + (GC.GetTotalMemory(false) / mb).ToString(Inv) + " MB, collections " + GC.CollectionCount(0).ToString(Inv) + Traffic());
            foreach (var c in costs) if (c.CallsPerFrame > 0f) Write("    " + c.Name + ": " + N3(c.AvgMs) + " ms per frame, worst " + N(c.MaxMs) + " ms, " + N(c.CallsPerFrame) + " calls");
            ResetWindow();
        }
        static void ResetWindow() { frames.Clear(); foreach (var c in costs) c.Clear(); windowAt = Time.realtimeSinceStartup; }

        // RavenM's own counters for the last second (bytes out, packets), by reflection: only there in a co-op session.
        static string Traffic()
        {
            try
            {
                if (!CoopBridge.Present || !CoopBridge.Active) return "";
                var t = AccessTools.TypeByName("RavenM.IngameNetManager");
                var o = AccessTools.Field(t, "instance").GetValue(null);
                return "; co-op " + CoopBridge.Role + ", packets in " + AccessTools.Field(t, "_pps").GetValue(o) + "/s, out " + AccessTools.Field(t, "_ppsOut").GetValue(o) + "/s, bytes out so far this second " + AccessTools.Field(t, "_totalBytesOut").GetValue(o);
            }
            catch { return "; co-op traffic not readable"; }
        }

        // ================================================================ every frame (Plugin.Update)
        static float armedUntil = -1f;

        public static void Tick()
        {
            SpecOpsMode now = null;
            try { if (GameManager.instance != null && GameManager.instance.ingame && !GameManager.IsInMainMenu()) now = GameModeBase.activeGameMode as SpecOpsMode; } catch { now = null; }
            if (!ReferenceEquals(now, match))
            {
                if (running != null) Stop("the mission was left");
                match = now; file = null; armedUntil = -1f;
                if (now != null) Begin();
            }
            foreach (var c in costs) c.EndFrame();
            if (match == null || file == null) return;
            bool live = So01Director.Bool(match, "gameIsRunning") && !GameManager.gameOver;
            if (!live || Time.timeScale <= 0f) { if (running != null && !live) Stop("the mission ended"); if (!live) { ResetWindow(); return; } }
            if (Time.timeScale > 0f) frames.Add(Time.unscaledDeltaTime * 1000f);
            if (Time.realtimeSinceStartup - windowAt >= 30f) { if (frames.Count > 0) Window(); else ResetWindow(); }
            Key();
            if (running != null && Time.timeScale > 0f) Step();
        }

        static void Begin()
        {
            string scene = "unknown";
            try { var e = GameManager.instance.lastMapEntry; if (e != null) scene = e.sceneName; } catch { }
            foreach (var c in Path.GetInvalidFileNameChars()) scene = scene.Replace(c, '_');
            file = Path.Combine(Path.Combine(BepInEx.Paths.BepInExRootPath, "so01"), "im01-" + scene + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", Inv) + ".txt");
            Write("IM-01 probes  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + "  Reloaded " + Plugin.Version + "  scene " + scene + "  (settings: see the enhanced-*.txt of the same minute)");
            ResetWindow();
        }

        static void Key()
        {
            if (UiInput.Typing || !Input.GetKeyDown(TestKey)) return;
            if (running != null) { Stop("stopped with F5"); return; }
            if (CoopBridge.Present && CoopBridge.Active) { Toast.Show("Immersion tests: single player only", 3f); return; }
            if (GameManager.IsSpectating() || LocalPlayer.actor == null || LocalPlayer.actor.dead) { Toast.Show("Immersion tests: you need to be alive", 3f); return; }
            if (Time.unscaledTime > armedUntil) { armedUntil = Time.unscaledTime + 6f; Toast.Show("Immersion tests turn this into a test mission. Press F5 again to start", 6f); return; }
            armedUntil = -1f;
            Log("TESTS STARTED. " + So01Director.DefendersAlive(match.defendingTeam) + " defenders alive");
            startedAt = Time.time; shoreRuns.Clear(); shores = 0; guns.Clear(); rounds.Clear(); flights.Clear();
            SaveGuard();
            running = new Stack<IEnumerator>(); running.Push(AllTests());
            Toast.Show("Boat test running, about 8 minutes at most. Just leave the game open. F5 stops it", 6f);
        }

        // ================================================================ test runner
        static Stack<IEnumerator> running;     // our own stepping instead of a Unity coroutine: one place catches errors and cleans up
        static float startedAt, toastAt;
        static string stage = "";
        static readonly List<Actor> made = new List<Actor>();
        static readonly List<Vehicle> madeHelis = new List<Vehicle>();
        static readonly List<ImGunRun> guns = new List<ImGunRun>();
        static readonly List<ImWithdrawRun> rounds = new List<ImWithdrawRun>();
        static readonly List<ImFlight> flights = new List<ImFlight>();
        static readonly Dictionary<Actor, KeyValuePair<bool, bool>> guard = new Dictionary<Actor, KeyValuePair<bool, bool>>();

        static void Step()
        {
            Guard();
            if (Time.unscaledTime >= toastAt) { toastAt = Time.unscaledTime + 5f; Toast.Show("Test running: " + stage + ". F5 stops", 5.2f); }
            try
            {
                while (running != null && running.Count > 0)
                {
                    var top = running.Peek();
                    if (!top.MoveNext()) { running.Pop(); continue; }
                    var inner = top.Current as IEnumerator;
                    if (inner == null) return;      // wait a frame
                    running.Push(inner);
                }
                Stop("finished");
            }
            catch (Exception e) { Write(e.ToString()); Plugin.Log.LogWarning("[IM01] tests failed: " + e); Stop("FAILED: " + e.GetType().Name); }
        }

        static void Stop(string why)
        {
            running = null;
            int left = 0;
            foreach (var a in made.ToList()) { try { if (a != null && !a.dead) { a.KillSilently(); left++; } } catch { } }
            foreach (var v in madeHelis.ToList()) RemoveHeli(v);
            made.Clear(); madeHelis.Clear();
            foreach (var g in guard) { try { if (g.Key != null) { g.Key.isIgnored = g.Value.Key; g.Key.isInvulnerable = g.Value.Value; } } catch { } }
            guard.Clear();
            Log("TESTS " + why + " after " + N((Time.time - startedAt) / 60f) + " min; removed " + left + " leftover soldier(s)");
            if (OldTests)
            {
                Write("  " + ImProbeModel.GunSummary(guns));
                Write("  " + ImProbeModel.WithdrawSummary(rounds));
                foreach (var l in ImProbeModel.FlightSummary(flights)) Write("  " + l);
            }
            Write("  " + ImProbeModel.ShoreSummary(shoreRuns, shores));
            Plugin.Log.LogInfo("[IM01] tests " + why + " -> " + file);
            Toast.Show(why == "finished" ? "Tests finished. You can leave this mission" : "Tests ended: " + why, 8f);
        }

        // The player's side can't be seen or hurt while the tests run. Their state before is put back at the end.
        static void SaveGuard()
        {
            guard.Clear();
            foreach (var a in (match.attackerActors ?? new Actor[0]).Concat(new[] { LocalPlayer.actor })) if (a != null && !guard.ContainsKey(a)) guard[a] = new KeyValuePair<bool, bool>(a.isIgnored, a.isInvulnerable);
        }
        static void Guard() { foreach (var a in guard.Keys) if (a != null) { a.isIgnored = true; a.isInvulnerable = true; } }

        static IEnumerator Wait(float s) { float t = Time.time + s; while (Time.time < t) yield return null; }

        static IEnumerator AllTests()
        {
            if (OldTests)
            {
                yield return Guns();
                yield return Wait(3f);
                yield return Withdrawals();
                yield return Wait(3f);
                yield return Landings();
            }
            yield return Shores();
        }
        static readonly bool OldTests = false;       // P1 to P3 are answered

        // ---------------------------------------------------------------- P6 shores
        static readonly List<ImShoreRun> shoreRuns = new List<ImShoreRun>();
        static int shores;

        static IEnumerator Shores()
        {
            stage = "looking for shores";
            var infantry = PathfindingBox.Type.Infantry; var boat = PathfindingBox.Type.Boat;
            var flags = ActorManager.instance.spawnPoints.Where(s => s != null && s.gameObject.activeInHierarchy).Select(s => s.transform.position).ToList();
            if (flags.Count == 0 || PathfindingManager.boatGraphMask == 0) { Log("P6 shores: no boat navigation on this map"); yield break; }
            float x0 = flags.Min(f => f.x) - 250f, x1 = flags.Max(f => f.x) + 250f, z0 = flags.Min(f => f.z) - 250f, z1 = flags.Max(f => f.z) + 250f;
            float step = Mathf.Max(30f, Mathf.Sqrt((x1 - x0) * (z1 - z0) / 3000f)), sea = WaterLevel.GetHeight();
            uint home = 0; Vector3 q; So08Road.Snap(match.attackerSpawnPosition, infantry, -13, out q, out home);
            var found = new List<KeyValuePair<Vector3, Vector3>>(); var nets = new List<uint>(); int looked = 0;     // where the boat stops, where they walk
            for (float x = x0; x <= x1; x += step)
                for (float z = z0; z <= z1; z += step)
                {
                    if (++looked % 40 == 0) yield return null;
                    Vector3 water, land; uint net, area;
                    if (!So08Road.Snap(new Vector3(x, sea, z), boat, -1, out water, out net) || Flat(water, new Vector3(x, sea, z)) > step) continue;
                    if (!So08Road.Snap(water, infantry, -13, out land, out area) || area != home || WaterLevel.IsInWater(land + Vector3.up * 0.3f)) continue;
                    // The nearest water to that piece of land.
                    if (!So08Road.Snap(land, boat, -1, out water, out net)) continue;
                    if (Flat(water, land) > ImProbeModel.ShoreGap || Mathf.Abs(land.y - water.y) > ImProbeModel.ShoreStep) continue;
                    if (found.Any(f => Flat(f.Key, water) < 120f)) continue;
                    found.Add(new KeyValuePair<Vector3, Vector3>(water, land)); nets.Add(net);
                }
            shores = found.Count;
            Log("P6 shores: " + looked + " points looked at, " + found.Count + " shore(s) reachable by boat and connected to the start on foot");
            GameObject prefab = null;
            foreach (var slot in new[] { VehicleSpawner.VehicleSpawnType.Rhib, VehicleSpawner.VehicleSpawnType.AttackBoat })
                foreach (var info in GameManager.instance.gameInfo.team[match.attackingTeam].vehicleSlot[slot].All())
                {
                    var v = info != null && info.prefab != null ? info.prefab.GetComponent<Vehicle>() : null;
                    if (prefab == null && v != null && v.seats != null && v.seats.Count >= 2 && v.seats.All(s => s != null)) prefab = info.prefab;
                }
            if (prefab == null) { Log("P6 shores: the army has no boat"); yield break; }
            var order = Enumerable.Range(0, found.Count).OrderBy(i => UnityEngine.Random.value).ToList();
            for (int run = 0; run < ImProbeModel.ShoreRuns && order.Count > 0; run++)
            {
                stage = "boat run " + (run + 1) + " of " + ImProbeModel.ShoreRuns;
                int i = order[run % order.Count];
                yield return OneShore(prefab, found[i].Key, found[i].Value, nets[i]);
                yield return Wait(2f);
            }
            Log(ImProbeModel.ShoreSummary(shoreRuns, shores));
        }

        static IEnumerator OneShore(GameObject prefab, Vector3 water, Vector3 land, uint net)
        {
            var r = new ImShoreRun { Where = water.ToString("0"), Boat = prefab.name };
            // Open water 120 to 250 m out, on the same water.
            var start = water; bool ok = false;
            for (int k = 0; k < 40 && !ok; k++)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2f, d = UnityEngine.Random.Range(120f, 250f); Vector3 s; uint other;
                if (!So08Road.Snap(water + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d, PathfindingBox.Type.Boat, -1, out s, out other) || other != net || Flat(s, water) < 90f) continue;
                if (Physics.CheckSphere(s + Vector3.up * 2f, 4f, 5376)) continue;
                start = s; ok = true;
            }
            if (!ok) { Log("  shore " + r.Where + ": no open water to start from"); yield break; }
            start.y = WaterLevel.GetHeight() + 1f;
            var v = UnityEngine.Object.Instantiate(prefab, start, Quaternion.LookRotation((water - start).ToGround())).GetComponent<Vehicle>();
            madeHelis.Add(v);
            v.isInvulnerable = true; v.canBeTakenOverByPlayerSquad = false;
            var crew = new List<Actor>();
            for (int i = 0; i < Mathf.Min(ImProbeModel.ShorePeople, v.seats.Count); i++)
            {
                var a = ActorManager.instance.CreateAIActor(match.attackingTeam);
                made.Add(a); crew.Add(a);
                a.SpawnAt(start + Vector3.up * 2f, Quaternion.identity);
                a.isInvulnerable = true; a.isIgnored = true;
                ((AiActorController)a.controller).modifier.canJoinPlayerSquad = false;
                if (!a.EnterSeat(v.seats[i], kickOutOccupant: false)) r.Lost = true;
            }
            r.People = crew.Count;
            var o = new Order(Order.OrderType.Move, null, null, enabled: true); o.SetOverrideTargetPosition(water);
            var squad = new Squad(crew, null, o, v, 0f) { allowRequestNewOrders = false, allowAutoLeaveVehicle = false };
            float t0 = Time.time, slowSince = -1f;
            while (!r.Lost && Time.time - t0 < ImProbeModel.ShoreTimeout)
            {
                if (v == null || v.dead || !In(crew[0], v)) { r.Lost = v == null || v.dead; break; }       // the game itself lets them out when the boat runs aground
                float speed = v.rigidbody != null ? v.rigidbody.velocity.magnitude : 0f;
                r.Stopped = Flat(v.transform.position, water);
                if (r.Stopped < ImProbeModel.ShoreReach && speed < 2f) { if (slowSince < 0f) slowSince = Time.time; if (Time.time - slowSince > 1f) break; }
                else slowSince = -1f;
                yield return null;
            }
            if (!r.Lost && v != null) r.Stopped = Flat(v.transform.position, water);
            r.Reached = !r.Lost && r.Stopped < ImProbeModel.ShoreReach; r.Seconds = Time.time - t0;
            if (!r.Lost)
            {
                squad.allowAutoLeaveVehicle = true;
                squad.ExitVehicle();
                var walk = new Order(Order.OrderType.Move, null, null, enabled: true); walk.SetOverrideTargetPosition(land);
                squad.AssignOrder(walk);
                float t1 = Time.time;
                while (Time.time - t1 < ImProbeModel.WalkTimeout)
                {
                    r.Ashore = crew.Count(a => a != null && !a.dead && !a.IsSeated() && !WaterLevel.IsInWater(a.Position() + Vector3.up * 0.3f) && Flat(a.Position(), land) < ImProbeModel.AshoreWithin);
                    if (r.Ashore == r.People) break;
                    yield return null;
                }
            }
            shoreRuns.Add(r);
            Log("  shore run " + shoreRuns.Count + " " + r.Boat + " to " + r.Where + ": " + (ImProbeModel.ShoreOk(r) ? "OK" : "FAILED") + ", " + (r.Lost ? "boat or seats lost" : "stopped " + N(r.Stopped) + " m from the shore point after " + N(r.Seconds) + " s, " + r.Ashore + " of " + r.People + " ashore")
                + " (from " + N(Flat(start, water)) + " m out, land " + N(Flat(water, land)) + " m from the water point and " + N(land.y - water.y) + " m higher)");
            foreach (var a in crew) Remove(a);
            RemoveHeli(v);
        }

        static float Flat(Vector3 a, Vector3 b) { return So01Director.Ground(a, b); }
        static void Remove(Actor a) { if (a == null) return; if (!a.dead) a.KillSilently(); made.Remove(a); }

        // The same soldier set-up as our garrisons (So01Director.CreateGarrison): native loadout, slow detection, unalert.
        static Actor Soldier(Actor a, Vector3 at)
        {
            made.Add(a);
            a.SpawnAt(at, Quaternion.identity);
            var c = (AiActorController)a.controller;
            bool night = GameManager.GameParameters().nightMode;
            c.modifier.maxDetectionDistance = night ? SpecOpsMode.DETECTION_DISTANCE_NIGHT : SpecOpsMode.DETECTION_DISTANCE_DAY;
            c.ActivateSlowTargetDetection(night ? SpecOpsMode.DETECTION_RATE_NIGHT : SpecOpsMode.DETECTION_RATE_DAY);
            return a;
        }
        static Squad Post(List<Actor> who, SpawnPoint sp)
        {
            var s = new Squad(who, sp, new Order(Order.OrderType.PatrolBase, sp, sp, enabled: true), null, 0f) { allowRequestNewOrders = false };
            s.SetNotAlert(limitSpeed: true);
            return s;
        }
        static Vector3 Position(SpawnPoint sp)
        {
            Vector3 p = sp.RandomPatrolPosition();
            for (int i = 0; i < 6; i++) { float g = So01Director.GapAt(p); if (g >= 0f && g <= So01ProbeModel.NavmeshTolerance) break; p = sp.RandomPatrolPosition(); }
            return p;
        }

        // ---------------------------------------------------------------- P1 guns
        static IEnumerator Guns()
        {
            stage = "guns";
            var perFlag = new List<List<Vehicle>>(); var flags = new List<SpawnPoint>(); int total = 0;
            foreach (var sp in ActorManager.instance.spawnPoints)
            {
                if (sp == null || !sp.gameObject.activeInHierarchy) continue;
                var l = new List<Vehicle>();
                foreach (var ts in sp.turretSpawners)
                {
                    Vehicle t = null; try { if (ts != null) t = ts.GetActiveTurret(); } catch { }
                    if (t != null && !t.dead && t.seats.Count > 0 && t.seats.All(x => x != null && !x.IsOccupied()) && !t.AllSeatsReserved() && !l.Contains(t)) l.Add(t);
                }
                total += l.Count; flags.Add(sp); perFlag.Add(l);
            }
            var picks = ImProbeModel.PickGuns(perFlag.Select(l => l.Count).ToList(), ImProbeModel.MaxGuns);
            Log("P1 guns: " + total + " free gun(s) at " + perFlag.Count(l => l.Count > 0) + " flag(s), testing " + picks.Count);
            var active = new List<IEnumerator>(); int next = 0;
            while (next < picks.Count || active.Count > 0)
            {
                if (next < picks.Count && active.Count < ImProbeModel.GunsAtOnce)
                {
                    var k = picks[next++];
                    active.Add(OneGun(flags[k.Key], perFlag[k.Key][k.Value]));
                }
                for (int i = active.Count - 1; i >= 0; i--) if (!active[i].MoveNext()) active.RemoveAt(i);
                stage = "guns " + guns.Count + " of " + picks.Count;
                yield return null;
            }
            Log(ImProbeModel.GunSummary(guns));
        }

        static bool In(Actor a, Vehicle v) { return a != null && !a.dead && a.IsSeated() && a.seat.vehicle == v; }

        // Advanced one step per frame by Guns(): it must only yield null.
        static IEnumerator OneGun(SpawnPoint sp, Vehicle gun)
        {
            var r = new ImGunRun { Flag = sp.shortName, Gun = gun.name };
            var a = Soldier(ActorManager.instance.CreateAIActor(match.defendingTeam), Position(sp));
            var c = (AiActorController)a.controller;
            var squad = Post(new List<Actor> { a }, sp);
            float t0 = Time.time, start = Flat(a.Position(), gun.transform.position), end = t0 + 2f;
            while (Time.time < end) yield return null;      // let him settle at his post first
            c.GotoAndEnterVehicle(gun);
            t0 = Time.time;
            while (Time.time - t0 < ImProbeModel.WalkSeconds && a != null && !a.dead && gun != null && !gun.dead && !In(a, gun))
            {
                float d = Vector3.Distance(a.Position(), gun.transform.position);
                if (r.Closest < 0f || d < r.Closest) r.Closest = d;
                yield return null;
            }
            r.WalkSeconds = Time.time - t0;
            r.Walked = r.Placed = In(a, gun);
            if (!r.Walked && a != null && !a.dead && gun != null && !gun.dead)
            {
                c.LeaveVehicle();                            // gives the reserved seat back
                yield return null;
                r.Placed = a.EnterSeat(gun.seats[0], kickOutOccupant: false) && In(a, gun);
            }
            if (r.Placed)
            {
                r.Stayed = true; end = Time.time + ImProbeModel.WatchSeconds;
                while (Time.time < end && a != null && !a.dead && gun != null && !gun.dead)
                {
                    if (!In(a, gun)) { r.Stayed = false; break; }
                    if (squad.isAlert) { r.Alerted = true; break; }
                    yield return null;
                }
                if (In(a, gun))
                {
                    c.LeaveVehicle();
                    if (a.IsSeated()) a.LeaveSeat(forcedByFallingOver: false);   // placed soldiers have no "target vehicle"
                    end = Time.time + ImProbeModel.ExitSeconds;
                    while (Time.time < end && a != null && !a.dead) yield return null;
                }
                r.GotOut = a != null && !a.dead && !a.IsSeated();
            }
            r.Interrupted = a == null || a.dead || gun == null || gun.dead;
            float gap = r.GotOut ? So01Director.GapAt(a.Position()) : -1f;
            guns.Add(r);
            Log("  gun " + r.Gun + " @ " + r.Flag + ": " + ImProbeModel.GunVerdict(r) + ", started " + N(start) + " m away, " + (r.Walked ? "seated after " + N(r.WalkSeconds) + " s" : "closest " + N(r.Closest) + " m in " + N(r.WalkSeconds) + " s")
                + (r.GotOut ? ", got out " + N(gap) + " m from walkable ground" : ""));
            Remove(a);
        }

        // ---------------------------------------------------------------- P2 withdrawal
        static void Facts(out int kills, out int done, out int alert, out int living)
        {
            kills = 0; try { kills = GameManager.gameResultsTracker.playerKills; } catch { }
            done = match.activeObjectives.Count(o => o != null && o.objective != null && (o.objective.isCompleted || o.objective.isFailed));
            // The squads the native stealth victory rule looks at (SpecOpsMode.StealthVictoryAllowed).
            alert = match.activeScenarios.Count(s => s.squad != null && s.squad.members.Count > 0 && s.squad.isAlert) + match.activePatrols.Count(p => p.squad != null && p.squad.members.Count > 0 && p.squad.isAlert);
            living = So01Director.DefendersAlive(match.defendingTeam);
        }

        static bool Seen(Vector3 p)
        {
            var cam = Camera.main; if (cam == null) return true;
            return !Physics.Linecast(cam.transform.position, p + Vector3.up * 1.6f, 2232321);
        }

        static IEnumerator Withdrawals()
        {
            var sw = new Stopwatch();
            for (int n = 0; n < ImProbeModel.WithdrawRounds; n++)
            {
                stage = "withdrawal " + (n + 1) + " of " + ImProbeModel.WithdrawRounds;
                var r = new ImWithdrawRun { Reused = n % 2 == 1 };
                SpawnPoint sp = null; var spots = new List<Vector3>();
                foreach (var x in ActorManager.instance.spawnPoints.Where(s => s != null && s.gameObject.activeInHierarchy && Flat(s.transform.position, LocalPlayer.actor.Position()) > 100f).OrderBy(s => UnityEngine.Random.value))
                {
                    spots.Clear();
                    for (int i = 0; i < 12 && spots.Count < ImProbeModel.WithdrawSquad; i++) { var p = Position(x); if (!Seen(p)) spots.Add(p); }
                    if (spots.Count == ImProbeModel.WithdrawSquad) { sp = x; break; }
                }
                if (sp == null) { Log("  round " + (n + 1) + " skipped: no flag 100 m away with hidden positions. Stand somewhere lower and run again"); continue; }
                Facts(out r.KillsBefore, out r.ObjectivesBefore, out r.AlertBefore, out r.LivingBefore);
                var who = new List<Actor>(); int fresh = 0;
                foreach (var p in spots)
                {
                    int count = ActorManager.instance.actors.Count;
                    sw.Reset(); sw.Start();
                    var a = Soldier(r.Reused ? ActorManager.instance.GetSpawnableAIActor(match.defendingTeam) : ActorManager.instance.CreateAIActor(match.defendingTeam), p);
                    r.WorstCreateMs = Mathf.Max(r.WorstCreateMs, (float)sw.Elapsed.TotalMilliseconds);
                    if (ActorManager.instance.actors.Count > count) fresh++;
                    who.Add(a);
                    yield return null;
                }
                sw.Reset(); sw.Start();
                Post(who, sp);
                float squadMs = (float)sw.Elapsed.TotalMilliseconds;
                yield return Wait(8f);
                int lostEarly = who.Count(a => a == null || a.dead);
                foreach (var a in who)
                {
                    sw.Reset(); sw.Start(); Remove(a);
                    r.WorstRemoveMs = Mathf.Max(r.WorstRemoveMs, (float)sw.Elapsed.TotalMilliseconds);
                    yield return null;
                }
                yield return Wait(2f);
                Facts(out r.KillsAfter, out r.ObjectivesAfter, out r.AlertAfter, out r.LivingAfter);
                rounds.Add(r);
                Log("  round " + (n + 1) + " @ " + sp.shortName + " (" + (r.Reused ? "reused" : "new") + ", " + fresh + " new object(s)): worst create " + ImProbeModel.Ms(r.WorstCreateMs) + ", squad " + ImProbeModel.Ms(squadMs) + ", worst remove " + ImProbeModel.Ms(r.WorstRemoveMs)
                    + ", living " + r.LivingBefore + " to " + r.LivingAfter + (lostEarly > 0 ? ", " + lostEarly + " died before removal" : "") + ": " + (ImProbeModel.WithdrawProblem(r) ?? "clean"));
            }
            Log(ImProbeModel.WithdrawSummary(rounds));
        }

        // ---------------------------------------------------------------- P3 landings
        static IEnumerator Landings()
        {
            stage = "landings";
            var prefabs = new List<GameObject> { match.exfilHelicopterPrefab };
            var customs = new List<VehicleInfo>();
            foreach (var slot in new[] { VehicleSpawner.VehicleSpawnType.TransportHelicopter, VehicleSpawner.VehicleSpawnType.AttackHelicopter })
            {
                try
                {
                    foreach (var v in GameManager.instance.gameInfo.team[match.attackingTeam].vehicleSlot[slot].All())
                    {
                        var h = v != null && v.prefab != null ? v.prefab.GetComponent<Helicopter>() : null;
                        if (h != null && h.seats != null && h.seats.Count > 0 && h.seats[0] != null && !prefabs.Contains(v.prefab) && !customs.Any(x => x.prefab == v.prefab)) customs.Add(v);
                    }
                }
                catch (Exception e) { Log("P3: can't read the " + slot + " slot: " + e.Message); }
            }
            // Workshop helicopters first: they are the open question.
            prefabs.AddRange(customs.OrderBy(v => v.sourceMod == null || v.sourceMod.isOfficialContent ? 1 : 0).Take(ImProbeModel.MaxCustomHelis).Select(v => v.prefab));

            var spots = new List<KeyValuePair<Vector3, string>>();
            foreach (var sp in ActorManager.instance.spawnPoints)
            {
                if (sp == null || !sp.gameObject.activeInHierarchy || !sp.HasAnyHelicopterLandingZone()) continue;
                foreach (var lz in sp.GetAllHelicopterLandingZones())
                    if (Flat(lz.position, LocalPlayer.actor.Position()) > 60f && spots.All(x => Flat(x.Key, lz.position) > 80f)) spots.Add(new KeyValuePair<Vector3, string>(lz.position, sp.shortName));
            }
            Log("P3 landings: " + string.Join(", ", prefabs.Select(p => p.name).ToArray()) + "; " + spots.Count + " landing zone(s) at " + spots.Select(s => s.Value).Distinct().Count() + " flag(s)");
            if (spots.Count == 0) yield break;

            var order = ImProbeModel.FlightOrder(prefabs.Count, ImProbeModel.FlightsPerHeli);
            var active = new List<KeyValuePair<Vector3, IEnumerator>>(); int next = 0; float launchAt = 0f;
            var used = new int[spots.Count]; float lastLaunch = Time.time + ImProbeModel.LandingMinutes * 60f;
            while (next < order.Count || active.Count > 0)
            {
                if (Time.time > lastLaunch && next < order.Count) { Log("  time is up: " + (order.Count - next) + " flight(s) not flown"); next = order.Count; }
                if (next < order.Count && active.Count < ImProbeModel.FlightsAtOnce && Time.time >= launchAt)
                {
                    // The least used landing zone well away from the others in use.
                    int s = Enumerable.Range(0, spots.Count).Where(i => active.All(x => Flat(x.Key, spots[i].Key) > 250f)).OrderBy(i => used[i]).DefaultIfEmpty(-1).First();
                    if (s >= 0)
                    {
                        used[s]++; launchAt = Time.time + 4f;
                        int h = order[next++];
                        active.Add(new KeyValuePair<Vector3, IEnumerator>(spots[s].Key, Flight(prefabs[h], h > 0, spots[s].Key, spots[s].Value)));
                    }
                }
                for (int i = active.Count - 1; i >= 0; i--) if (!active[i].Value.MoveNext()) active.RemoveAt(i);
                stage = "landings " + flights.Count + " of " + order.Count;
                yield return null;
            }
            foreach (var l in ImProbeModel.FlightSummary(flights)) Log(l);
        }

        static void RemoveHeli(Vehicle v)
        {
            madeHelis.Remove(v);
            if (v == null) return;
            try { if (ActorManager.instance.vehicles.Contains(v)) ActorManager.DropVehicle(v); } catch (Exception e) { Plugin.Log.LogWarning("[IM01] helicopter removal: " + e.Message); }
            UnityEngine.Object.Destroy(v.gameObject);
        }

        // The native extraction recipe (ExfilHelicopter), flown by one pilot from 900 m. Only yields null (see Landings).
        static IEnumerator Flight(GameObject prefab, bool custom, Vector3 lz, string where)
        {
            var f = new ImFlight { Heli = prefab.name, Custom = custom, Where = where };
            float ang = UnityEngine.Random.value * Mathf.PI * 2f; RaycastHit hit;
            var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            var start = lz + dir * So03DropModel.HeliSpawnDistance;
            start.y = Physics.Raycast(new Ray(start + Vector3.up * 1000f, Vector3.down), out hit, 2000f, 4194305) ? hit.point.y + 200f : lz.y + 200f;
            float limit = ExfilHelicopter.CalculateFlightAltitudeLimit(start, lz);
            start.y = limit;
            var v = UnityEngine.Object.Instantiate(prefab, start, Quaternion.LookRotation(-dir)).GetComponent<Vehicle>();
            madeHelis.Add(v);
            v.isInvulnerable = true; v.canBeTakenOverByPlayerSquad = false;
            var pilot = ActorManager.instance.CreateAIActor(match.attackingTeam);
            made.Add(pilot);
            pilot.SpawnAt(start + new Vector3(20f, 0f, 0f), Quaternion.identity);
            if (!pilot.EnterSeat(v.seats.FirstOrDefault(x => x != null && x.IsDriverSeat()) ?? v.seats[0], kickOutOccupant: false)) { Log("  flight " + f.Heli + ": the pilot can't take the seat"); f.Lost = true; }
            pilot.isInvulnerable = true; pilot.isIgnored = true;
            var c = (AiActorController)pilot.controller;
            c.modifier.canJoinPlayerSquad = false; c.targetFlightHeight = 80f;
            var o = new Order(Order.OrderType.Move, null, null, enabled: true); o.SetOverrideTargetPosition(lz);
            var squad = new Squad(new List<Actor> { pilot }, null, o, v, 0f) { allowRequestNewOrders = false, allowAutoLeaveVehicle = false };
            if (v.rigidbody != null) v.rigidbody.velocity = -dir * 20f;

            float t0 = Time.time, landAt = -1f, nextSample = 0f;
            while (!f.Lost)
            {
                if (v == null || v.dead || pilot == null || pilot.dead || !In(pilot, v)) { f.Lost = true; break; }
                float t = Time.time - t0;
                var pos = v.transform.position; var vel = v.rigidbody != null ? v.rigidbody.velocity : Vector3.zero;
                if (v.transform.up.y < 0f)
                {
                    // Native repair (ExfilHelicopter.Update), so one flip doesn't end the measurement.
                    if (!f.Flipped) Log("  flight " + f.Heli + " @ " + where + " flipped " + N(Flat(pos, lz)) + " m out, " + N(pos.y - lz.y) + " m up");
                    f.Flipped = true;
                    v.transform.rotation = SMath.LookRotationRespectUp(v.transform.forward, Vector3.up); v.transform.position = pos + new Vector3(0f, 10f, 0f);
                    if (v.rigidbody != null) { v.rigidbody.velocity = Vector3.zero; v.rigidbody.angularVelocity = Vector3.zero; }
                }
                if (!f.Water && WaterLevel.IsInWater(pos)) { f.Water = true; Log("  flight " + f.Heli + " @ " + where + " touched water " + N(Flat(pos, lz)) + " m out"); }
                if (!f.Approach && pos.y < limit) { pos.y = limit; v.transform.position = pos; vel.y = 0f; if (v.rigidbody != null) v.rigidbody.velocity = vel; }
                float flat = Flat(pos, lz), ahead = Flat(pos + vel * 3f, lz);
                f.Closest = Mathf.Min(f.Closest, flat);
                if (!f.Approach && ahead < So03DropModel.HeliApproach) { f.Approach = true; c.targetFlightHeight = 40f; }
                if (!f.Landing && ahead < So03DropModel.HeliLand) { f.Landing = true; landAt = t; squad.LandAtPosition(lz); }
                if (t >= nextSample)
                {
                    nextSample = t + 0.5f;
                    f.Samples.Add(new ImFlightSample { T = t, Flat = flat, Height = pos.y - lz.y, Speed = vel.magnitude, VSpeed = vel.y });
                }
                f.Seconds = t;
                if (f.Landing && squad.hasLandedScriptedLanding) { f.NativeLanded = true; break; }
                if (t > ImProbeModel.FlightTimeout || (f.Landing && t - landAt > ImProbeModel.LandingTimeout)) break;
                yield return null;
            }
            flights.Add(f);
            Log("  flight " + flights.Count + " " + f.Heli + " @ " + where + ": " + ImProbeModel.FlightVerdict(f) + ", " + N(f.Seconds) + " s" + (landAt >= 0f ? ", landing order after " + N(landAt) + " s" : "") + ", closest " + N(f.Closest == float.MaxValue ? -1f : f.Closest) + " m, altitude limit " + N(limit - lz.y) + " m over the spot");
            if (!ImProbeModel.FlightOk(f) || !f.NativeLanded)
                foreach (var s in f.Samples.Where((x, i) => i % 6 == 0 || i >= f.Samples.Count - 10)) Write("      +" + N(s.T) + " s: " + N(s.Flat) + " m from the spot, " + N(s.Height) + " m up, " + N(s.Speed) + " m/s, climbing " + N(s.VSpeed));
            Remove(pilot);
            RemoveHeli(v);
        }
    }
}
#endif
