// IM-05a helicopter insertion (Nick 25 Dec 23:52) and IM-05b parachute (26 Dec 00:56). Single player, Mission = Enhanced.
//
//   1. SpecOpsMode.InitializeAttackerSpawn: the game's start position is replaced by a landing zone before the briefing,
//      garrisons, mines and patrols read it, so every distance rule agrees. No zone = the game's own start, on foot.
//   2. SpecOpsMode.PlayerSpawnSequence is replaced by Ride: the game creates the squad (SpawnAttackers), then everyone is
//      seated in a helicopter built with the extraction helicopter's recipe. Until gameIsRunning is set the mission isn't
//      live: scenarios, patrols, awareness, drones and all our encounters wait for that same flag.
//   3. On the ground everybody gets out, the protection ends, and the game's own three "mission live" steps run.
// Parachute (Jump): the same zone; the Skirmish plane is shown with its own camera, then everyone leaves it one after the
// other along its course, you first, thrown out the way Skirmish does it (KnockOver, canopy after a second or two).
// Any failure, a timeout or Skip: fade, helicopter set down at the zone, everybody out, mission live. If even that fails the
// squad is placed at the zone, which is exactly the game's own start. Extraction code is not touched.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.ImInsertionModel;

namespace RavenfieldController
{
    internal static partial class ImInsertion
    {
        const int SolidMask = 2232321, ClearMask = 3280897, GroundMask = 4194305;   // the game's own masks: standing, landing zone sky, flight

        static SpecOpsMode match;
        static bool wanted, planned;
        static Vector3 zone;
        static readonly List<string> notes = new List<string>();

        // This flight
        static Vehicle heli; static Actor pilot; static Squad crew; static Vector3 inbound;   // inbound: from the zone toward the start
        static float limit, startedAt, landAt, landedAt, bestDist, bestAt, nextSample;
        static bool approach;
        static readonly List<string> samples = new List<string>();
        static readonly List<Actor> riders = new List<Actor>();

        // From boarding until the mission is live: no wheels, no support calls.
        public static bool Riding { get { return riding && match != null; } }    // leaving the match mid-flight ends it too
        static bool riding, inAir, film;
        static int method, lastMethod;

        static void Log(string s) { So01Director.Write("[" + So01Director.Now() + "] insertion: " + s); Plugin.Log.LogInfo("[IM05] " + s); }
        static string N(float v) { return v.ToString("0", System.Globalization.CultureInfo.InvariantCulture); }
        static float Flat(Vector3 a, Vector3 b) { return So01Director.Ground(a, b); }

        // ================================================================ landing zone
        static object Node(Vector3 p)
        {
            var find = typeof(PathfindingManager).GetMethod("FindClosestNode", new[] { typeof(Vector3), typeof(PathfindingBox.Type), typeof(int) });
            return find != null ? find.Invoke(PathfindingManager.instance, new object[] { p, PathfindingBox.Type.Infantry, -13 }) : null;   // -13: the tags the game allows for its own start
        }
        static uint Area(object node)
        {
            var ar = node != null ? AccessTools.Property(node.GetType(), "Area") : null;
            return ar != null ? Convert.ToUInt32(ar.GetValue(node, null)) : 0;
        }

        internal static uint AreaAt(Vector3 p) { return Area(Node(p)); }   // SideOps: the connected part of the map a point is in

        static bool Down(Vector3 p, float up, float length, out RaycastHit hit) { return Physics.Raycast(new Ray(p + Vector3.up * up, Vector3.down), out hit, length, SolidMask); }

        // The game's own landing zone test (PathfindingManager.TryScoreLandingZone) plus a flatness check for our own points.
        internal static void Measure(ImZone z, ref Vector3 p, uint area)
        {
            RaycastHit hit;
            if (!Down(p, 6f, 20f, out hit)) { z.Flat = false; return; }
            p = hit.point;
            z.Water = WaterLevel.IsInWater(p);
            if (z.Water) return;
            float gap = So01Director.GapAt(p);
            z.Walkable = gap >= 0f && gap <= 2f && (area == 0 || Area(Node(p)) == area);
            if (!z.Walkable) return;
            for (int i = 0; i < 8 && z.Flat; i++)
            {
                float a = i / 8f * 2f * Mathf.PI;
                if (!Down(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 6f, 3f, 4.5f, out hit) || Mathf.Abs(hit.point.y - p.y) > 1.2f) z.Flat = false;
            }
            if (!z.Flat) return;
            z.Clear = !Physics.CheckBox(p + new Vector3(0f, 4f, 0f), new Vector3(10f, 1f, 10f), Quaternion.identity, ClearMask)
                && !Physics.CheckCapsule(p + new Vector3(0f, 10.2f, 0f), p + new Vector3(0f, 1010f, 0f), 10f, ClearMask);
        }

        static bool Pick(SpecOpsMode so, Vector3 native, out Vector3 best)
        {
            best = native;
            var flags = ActorManager.instance.spawnPoints.Where(s => s != null && s.gameObject.activeInHierarchy).Select(s => s.transform.position).ToList();
            var goals = so.activeScenarios.Select(s => s.spawn.transform.position).ToList();
            uint area = Area(Node(native));
            var known = (PathfindingManager.instance.helicopterLandingZones ?? new HelicopterLandingZone[0]).Select(z => z.position).ToList();
            var around = M.SearchPoints().Select(q => native + new Vector3(q[0], 0f, q[1])).ToList();
            for (int pass = 0; pass < 2; pass++)
            {
                var why = new Dictionary<string, int>(); int tested = 0;
                var good = new List<KeyValuePair<Vector3, ImZone>>();
                var list = (pass == 0 ? known : around).Select(p => new KeyValuePair<Vector3, ImZone>(p, new ImZone
                {
                    Objective = goals.Count > 0 ? goals.Min(g => Flat(g, p)) : 250f,
                    Flag = flags.Count > 0 ? flags.Min(f => Flat(f, p)) : 250f,
                    Native = Flat(native, p),
                })).OrderByDescending(x => M.ZoneScore(x.Value));
                foreach (var c in list)
                {
                    var p = c.Key;
                    if (good.Count >= M.Choices || (good.Count > 0 && M.ZoneScore(c.Value) < M.ZoneScore(good[0].Value) - M.ScoreSlack)) break;
                    if (good.Count > 0 && !M.AlsoGood(M.ZoneScore(good[0].Value), M.ZoneScore(c.Value), good.Min(g => Flat(g.Key, p)))) continue;
                    tested++;
                    if (M.DistanceProblem(c.Value) == null) Measure(c.Value, ref p, area);
                    var problem = M.ZoneProblem(c.Value);
                    if (problem == null) { good.Add(new KeyValuePair<Vector3, ImZone>(p, c.Value)); continue; }
                    int n; why.TryGetValue(problem, out n); why[problem] = n + 1;
                }
                if (good.Count > 0)
                {
                    var g = good[UnityEngine.Random.Range(0, good.Count)];
                    best = g.Key;
                    notes.Add("landing zone " + best.ToString("0") + " (" + (pass == 0 ? "a zone the game knows" : "found near the game's own start") + ", one of " + good.Count + " good ones), " + N(g.Value.Objective) + " m from the nearest objective, "
                        + N(g.Value.Flag) + " m from the nearest flag, " + N(g.Value.Native) + " m from the game's own start; " + tested + " of " + (pass == 0 ? known : around).Count + " looked at");
                    return true;
                }
                notes.Add((pass == 0 ? "zones the game knows: " : "own search: ") + tested + " looked at, none fits (" + string.Join(", ", why.Select(w => w.Value + " " + w.Key).ToArray()) + ")");
            }
            return false;
        }

        // ================================================================ helicopter
        internal static List<ImSeat> SeatsOf(Vehicle v) { return v.seats.Select((s, i) => new ImSeat { Driver = i == 0, Gun = s != null && s.weapons != null && s.weapons.Length > 0, Enclosed = s != null && s.enclosed }).ToList(); }

        // The army's own transport helicopter when it is one and the squad fits, as the extraction does; else the built-in one.
        internal static GameObject Choose(SpecOpsMode so, int people)
        {
            try
            {
                var info = GameManager.instance.gameInfo.team[so.attackingTeam].vehicleSlot[VehicleSpawner.VehicleSpawnType.TransportHelicopter].RollVehicle(RarityTier.Rare, RarityTier.Common, RarityTier.Rare, rollHigherTiers: true);
                var h = info != null && info.prefab != null ? info.prefab.GetComponent<Helicopter>() : null;
                if (h != null && h.seats != null && h.seats.Count > 0 && h.seats.All(s => s != null) && M.Seats(SeatsOf(h), people) != null) return info.prefab;
                if (h != null) Log(info.prefab.name + " has too few seats for " + people + ", using the built-in helicopter");
            }
            catch (Exception e) { Log("the army's helicopter can't be read (" + e.Message + "), using the built-in one"); }
            return so.exfilHelicopterPrefab;
        }

        static float GroundAt(Vector3 p)
        {
            RaycastHit hit; float water = WaterLevel.GetHeight();
            p.y = zone.y + 1000f;
            return Physics.Raycast(new Ray(p, Vector3.down), out hit, 2000f, GroundMask) ? Mathf.Max(hit.point.y, water) : water;
        }

        static void Route()
        {
            float best = float.MaxValue, turn = UnityEngine.Random.value * 2f * Mathf.PI;
            for (int i = 0; i < M.Headings; i++)
            {
                float a = turn + 2f * Mathf.PI * i / M.Headings;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(dir.z, 0f, -dir.x) * M.SideStep;
                var h = new List<float>();
                for (float d = 0f; d <= M.StartDistance; d += M.SampleStep)
                {
                    var p = zone + dir * d;
                    h.Add(Mathf.Max(GroundAt(p), Mathf.Max(GroundAt(p + side), GroundAt(p - side))));
                }
                float cost = M.RouteCost(h, zone.y);
                if (cost < best) { best = cost; inbound = dir; limit = M.RouteLimit(h, zone.y); }
            }
        }

        // Creates the helicopter with its pilot and seats the squad. Throws when anything doesn't work.
        static void Board(SpecOpsMode so)
        {
            var prefab = Choose(so, riders.Count);
            Route();
            var start = zone + inbound * M.StartDistance; start.y = limit + M.Margin;
            heli = UnityEngine.Object.Instantiate(prefab, start, Quaternion.LookRotation(-inbound)).GetComponent<Vehicle>();
            heli.isInvulnerable = true; heli.canBeTakenOverByPlayerSquad = false;
            heli.allowPlayerSeatSwap = false; heli.allowPlayerSeatChange = false;
            foreach (var s in heli.seats) s.allowUnderwater = true;
            // Eight people and seven seats: the last one (the mortarman) secures the landing zone and waits there.
            var crewed = riders.ToList(); var seats = M.Seats(SeatsOf(heli), crewed.Count);
            if (seats == null && crewed.Count > 2)
            {
                var ahead = crewed[crewed.Count - 1]; crewed.RemoveAt(crewed.Count - 1);
                seats = M.Seats(SeatsOf(heli), crewed.Count);
                if (seats != null) WaitAtZone(ahead);
            }
            if (seats == null) throw new Exception(prefab.name + " has " + heli.seats.Count + " seats, not enough for " + riders.Count);

            pilot = ActorManager.instance.CreateAIActor(so.attackingTeam);
            pilot.SpawnAt(start + new Vector3(20f, 0f, 0f), Quaternion.identity);
            if (!pilot.EnterSeat(heli.seats[0], kickOutOccupant: false)) throw new Exception("the pilot can't take his seat");
            pilot.isInvulnerable = true; pilot.isIgnored = true;
            if (so.isTalonTeam) pilot.SetModelSkin(ActorManager.instance.defaultActorSkin);      // as the extraction crew
            var c = (AiActorController)pilot.controller;
            c.modifier.canJoinPlayerSquad = false; c.targetFlightHeight = M.HoldHeight(limit, GroundAt(start));
            var o = new Order(Order.OrderType.Move, null, null, enabled: true); o.SetOverrideTargetPosition(zone);
            crew = new Squad(new List<Actor> { pilot }, null, o, heli, 0f) { allowRequestNewOrders = false, allowAutoLeaveVehicle = false };

            // The squad first: when you sit down the game orders everyone who isn't aboard to walk to the helicopter.
            for (int i = crewed.Count - 1; i >= 0; i--)
            {
                var a = crewed[i];
                if (!a.EnterSeat(heli.seats[seats[i]], kickOutOccupant: false)) throw new Exception(a.name + " can't take seat " + seats[i]);
                if (a.aiControlled) ((AiActorController)a.controller).OverrideDefaultMovement();   // squad orders can't make him jump out
            }
            LocalPlayer.controller.allowExitVehicle = false;
            if (heli.rigidbody != null) heli.rigidbody.velocity = -inbound * 20f;
            startedAt = bestAt = Time.time; landAt = landedAt = -1f; bestDist = float.MaxValue; approach = false; nextSample = 0f; samples.Clear();
            Log(prefab.name + " with " + crewed.Count + " aboard, seats " + string.Join(", ", seats.Select(x => x.ToString()).ToArray()) + " of " + heli.seats.Count + "; " + N(M.StartDistance) + " m out, flying " + N(limit - zone.y) + " m or more above the landing zone");
        }

        // Outside the 10 m the helicopter needs, on ground he can walk on. He stands still until everybody is out.
        static void WaitAtZone(Actor a)
        {
            for (int i = 0; i < 8; i++)
            {
                float t = Mathf.PI * i / 4f; Vector3 q; RaycastHit hit;
                var p = zone + new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * 14f;
                float off = So01Director.SnapWalkable(p, out q);
                if (off < 0f || off > 4f || Flat(q, zone) < 11f || !Down(q, 3f, 8f, out hit) || Mathf.Abs(hit.point.y - zone.y) > 3f) continue;
                Put(a, hit.point, Quaternion.LookRotation((hit.point - zone).ToGround()));
                break;
            }
            ((AiActorController)a.controller).OverrideDefaultMovement();
            Log(a.name + " has no seat and waits at the landing zone");
        }

        // One frame of flight, as ExfilHelicopter.Update. null = still flying, "" = landed, else why it is given up.
        static string Fly()
        {
            if (heli == null || heli.dead || pilot == null || pilot.dead || !pilot.IsSeated() || pilot.seat.vehicle != heli) return "helicopter or pilot lost";
            float t = Time.time - startedAt;
            var rb = heli.rigidbody; var pos = heli.transform.position; var vel = rb != null ? rb.velocity : Vector3.zero;
            if (heli.transform.up.y < 0f)
            {
                heli.transform.rotation = SMath.LookRotationRespectUp(heli.transform.forward, Vector3.up);
                heli.transform.position = pos = pos + new Vector3(0f, 10f, 0f);
                if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                Log("the helicopter flipped and was set upright");
            }
            var ai = (AiActorController)pilot.controller;
            if (!approach)
            {
                ai.targetFlightHeight = M.HoldHeight(limit, GroundAt(pos));
                if (pos.y < limit) { pos.y = limit; heli.transform.position = pos; vel.y = 0f; if (rb != null) rb.velocity = vel; }
            }
            float flat = Flat(pos, zone), ahead = Flat(pos + vel * M.LookAhead, zone);
            if (flat < bestDist - M.StuckMetres) { bestDist = flat; bestAt = Time.time; }
            if (!approach && ahead < M.Approach) { approach = true; ai.targetFlightHeight = 40f; }
            if (landAt < 0f && ahead < M.Land) { landAt = t; crew.LandAtPosition(zone); }
            if (t >= nextSample) { nextSample = t + 2f; samples.Add("+" + N(t) + " s: " + N(flat) + " m away, " + N(pos.y - zone.y) + " m up, " + N(vel.magnitude) + " m/s"); }
            if (landAt >= 0f && crew.hasLandedScriptedLanding) return "";
            return M.GiveUp(t, landAt, Time.time - bestAt);
        }

        // Skip or a failed flight, on a black screen: the helicopter stands at the zone, so that everyone gets out the normal way.
        static void SetDown()
        {
            if (heli == null || heli.dead) return;
            var rot = Quaternion.LookRotation(heli.transform.forward.ToGround().sqrMagnitude > 0.01f ? heli.transform.forward.ToGround() : -inbound);
            heli.transform.rotation = rot;
            Physics.SyncTransforms();
            float low = heli.transform.position.y;
            foreach (var c in heli.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger && c.attachedRigidbody == heli.rigidbody && c.GetComponentInParent<Actor>() == null) low = Mathf.Min(low, c.bounds.min.y);
            var at = zone; at.y += heli.transform.position.y - low + 0.2f;
            heli.transform.position = at;
            if (heli.rigidbody != null) { heli.rigidbody.position = at; heli.rigidbody.rotation = rot; heli.rigidbody.velocity = Vector3.zero; heli.rigidbody.angularVelocity = Vector3.zero; }
            approach = true;
            if (crew != null) crew.LandAtPosition(zone);
            Physics.SyncTransforms();
        }

        // ================================================================ getting out
        static bool Aboard(Actor a) { return a != null && !a.dead && a.IsSeated() && a.seat.vehicle == heli; }

        static void GetOut(Actor a)
        {
            if (!a.aiControlled) { LocalPlayer.controller.allowExitVehicle = true; if (Aboard(a)) a.LeaveSeat(forcedByFallingOver: false); return; }
            var c = (AiActorController)a.controller;
            c.ReleaseDefaultMovementOverride();
            c.LeaveVehicle();
            if (Aboard(a)) a.LeaveSeat(forcedByFallingOver: false);
        }

        static void Protect(bool on)
        {
            foreach (var a in riders) if (a != null) { a.isIgnored = on; a.isInvulnerable = on; }
        }

        // The player's character controller keeps its own position: moved while it is on, he is back where he was at the next
        // physics step (0.85.20.61: never in the air on the jump, left on the road after a skipped drive).
        static readonly FieldInfo bodyField = AccessTools.Field(typeof(FpsActorController), "characterController");
        internal static void Put(Actor a, Vector3 p, Quaternion rot)
        {
            if (a.aiControlled) { a.SetPositionAndRotation(p, rot); return; }
            var body = (CharacterController)bodyField.GetValue(LocalPlayer.controller); bool on = body.enabled;
            body.enabled = false;
            a.SetPositionAndRotation(p, rot);
            Physics.SyncTransforms();
            body.enabled = on;
        }

        // Anyone who didn't end up on the ground at the zone is put there, as the game's own start does.
        static void PlaceStrays()
        {
            for (int i = 0; i < riders.Count; i++)
            {
                var a = riders[i];
                if (a == null || a.dead) continue;
                float flat = Flat(a.Position(), zone), up = a.Position().y - zone.y;
                if (!a.IsSeated() && !M.Misplaced(flat, up)) continue;
                if (a.IsSeated()) GetOut(a);
                float ang = 2f * Mathf.PI * i / riders.Count; RaycastHit hit;
                var p = zone + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 7f;       // beside the helicopter, inside the checked 10 m
                p = Down(p, 3f, 8f, out hit) ? hit.point : zone;
                Put(a, p, match.attackerSpawnRotation);
                Log(a.name + " was " + N(flat) + " m off and " + N(up) + " m up: put down at the landing zone");
            }
        }

        // ================================================================ the sequence
        static readonly FieldInfo runningField = AccessTools.Field(typeof(SpecOpsMode), "gameIsRunning"), introField = AccessTools.Field(typeof(SpecOpsMode), "introAction");
        static readonly MethodInfo spawnAttackers = AccessTools.Method(typeof(SpecOpsMode), "SpawnAttackers");

        // The end of the game's PlayerSpawnSequence.
        static void Live(SpecOpsMode so)
        {
            riding = inAir = film = false; lanes.Clear();
            runningField.SetValue(so, true);
            so.dialog.OnPlayerAssumesControl();
            var intro = (TimedAction)introField.GetValue(so); intro.Start(); introField.SetValue(so, intro);
        }

        static string Try(Func<string> f) { try { return f(); } catch (Exception e) { Plugin.Log.LogWarning("[IM05] " + e); return "error: " + e.Message; } }
        static void Safe(Action f) { try { f(); } catch (Exception e) { Log("error: " + e.Message); Plugin.Log.LogWarning("[IM05] " + e); } }

        static int AlertSquads(SpecOpsMode so) { try { return ActorManager.GetSquadsOnTeam(so.defendingTeam).Count(q => q != null && q.members.Count > 0 && q.isAlert); } catch { return -1; } }

        static IEnumerator Ride(SpecOpsMode so)
        {
            riding = true;
            foreach (var n in notes) Log(n);
            // Black before the squad appears at the zone, so you never see the ground first.
            EffectUi.FadeOut(EffectUi.FadeType.FullScreen, 0f, Color.black);
            spawnAttackers.Invoke(so, null);
            riders.Clear(); riders.AddRange(so.attackerActors.Where(a => a != null).OrderBy(a => a.aiControlled));
            Safe(() => Protect(true));
            EffectUi.FadeOut(EffectUi.FadeType.FullScreen, 0f, Color.black);     // the player's own spawn fades the screen in
            yield return null; yield return new WaitForFixedUpdate();            // his character controller settles before he sits down

            var end = Try(() => { Board(so); return null; });
            bool boarded = end == null, skipped = false;
            if (boarded)
            {
                inAir = true;
                EffectUi.FadeIn(EffectUi.FadeType.FullScreen, 1.5f, Color.black);
                while ((end = Try(Fly)) == null)
                {
                    if (Time.time - startedAt > M.SkipAfter && !MenuNav.MenuMode && SteelInput.GetButtonDown(SteelInput.KeyBinds.Jump)) { skipped = true; end = "skipped"; break; }
                    yield return null;
                }
                inAir = false;
            }
            float t0 = Time.time;
            if (end == "")
            {
                Log("landed after " + N(Time.time - startedAt) + " s, landing order at " + N(landAt) + " s, " + N(Flat(heli.transform.position, zone)) + " m from the middle");
                Safe(() => LocalPlayer.controller.allowExitVehicle = true);      // get out yourself, or wait
                foreach (var a in riders.Where(x => x.aiControlled).ToList())
                {
                    Safe(() => { if (Aboard(a)) GetOut(a); });
                    yield return new WaitForSeconds(M.SquadOutStep);
                }
                while (Aboard(LocalPlayer.actor) && Time.time - t0 < M.PlayerOutAfter) yield return null;
                Safe(() => { if (Aboard(LocalPlayer.actor)) GetOut(LocalPlayer.actor); });
            }
            else
            {
                Log((skipped ? "skipped " : "given up (" + end + ") ") + (boarded ? N(Time.time - startedAt) + " s into the flight" : "before take-off"));
                if (!skipped) foreach (var s in samples) So01Director.Write("      " + s);
                if (boarded) { EffectUi.FadeOut(EffectUi.FadeType.FullScreen, 0.4f, Color.black); yield return new WaitForSeconds(0.45f); }
                Safe(SetDown);
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                foreach (var a in riders) Safe(() => { if (a != null && a.IsSeated()) GetOut(a); });
                yield return null; yield return new WaitForFixedUpdate();
            }
            Safe(PlaceStrays);
            yield return new WaitForSeconds(M.ProtectAfter);      // landing on your feet is still covered
            Safe(PlaceStrays);
            Safe(() => { foreach (var a in riders) if (a != null && a.aiControlled) ((AiActorController)a.controller).ReleaseDefaultMovementOverride(); LocalPlayer.controller.allowExitVehicle = true; });
            Safe(() => Protect(false));
            if (end != "") EffectUi.FadeIn(EffectUi.FadeType.FullScreen, 0.8f, Color.black);
            Log("mission live: " + riders.Count(a => a != null && !a.dead) + " of " + riders.Count + " on the ground, squad of " + (so.attackerSquad != null ? so.attackerSquad.members.Count : 0) + ", alert enemy squads " + AlertSquads(so));
            Live(so);
            if (!boarded || heli == null) Remove(); else so.StartCoroutine(Leave());
        }

        static bool InView(Vector3 at)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var to = at - cam.transform.position;
            return Vector3.Angle(cam.transform.forward, to) < cam.fieldOfView && !Physics.Linecast(cam.transform.position, at, GroundMask);
        }

        static IEnumerator Leave()
        {
            yield return new WaitForSeconds(M.LeaveAfter);
            Safe(() =>
            {
                crew.CancelLanding();
                var o = new Order(Order.OrderType.Move, null, null, enabled: true);
                o.SetOverrideTargetPosition(zone + inbound * 5000f);             // back over the ground it came in over
                crew.AssignOrder(o);
                samples.Clear(); nextSample = 0f;
            });
            float t0 = Time.time;
            while (heli != null && !heli.dead && LocalPlayer.actor != null && !M.Gone(Flat(heli.transform.position, LocalPlayer.actor.Position()), Time.time - t0, Time.time - t0 > M.GoneSeconds && InView(heli.transform.position)))
            {
                // Above the hills on its way, as on the way in: a fixed 80 m over the ground below can stop at a slope.
                Safe(() =>
                {
                    var at = heli.transform.position; float t = Time.time - t0;
                    if (pilot != null && !pilot.dead) ((AiActorController)pilot.controller).targetFlightHeight = M.HoldHeight(limit, GroundAt(at));
                    if (t < nextSample) return;
                    nextSample = t + 5f; samples.Add("+" + N(t) + " s: " + N(Flat(at, zone)) + " m away, " + N(at.y - zone.y) + " m up");
                });
                // Someone climbed back in: he stays here.
                if (Time.time - t0 < 10f) Safe(() => { foreach (var s in heli.seats) if (s.IsOccupied() && s.occupant != pilot) s.occupant.LeaveSeat(forcedByFallingOver: false); });
                yield return null;
            }
            if (heli != null)
            {
                Log("the helicopter left, " + N(Time.time - t0) + " s after take-off, " + N(Flat(heli.transform.position, zone)) + " m away" + (heli.dead ? ", destroyed" : ""));
                if (Time.time - t0 > M.GoneSeconds) foreach (var s in samples) So01Director.Write("      " + s);
            }
            Remove();
        }

        static void Remove()
        {
            Safe(() =>
            {
                if (heli != null) foreach (var s in heli.seats) if (s != null && s.IsOccupied() && s.occupant != pilot) s.occupant.LeaveSeat(forcedByFallingOver: false);
                if (pilot != null && !pilot.dead) pilot.KillSilently();
                if (heli == null) return;
                if (ActorManager.instance.vehicles.Contains(heli)) ActorManager.DropVehicle(heli);
                UnityEngine.Object.Destroy(heli.gameObject);
            });
            heli = null; pilot = null; crew = null;
        }

        // ================================================================ parachute (IM-05b)
        static Vector3 track; static float higher;
        static readonly Dictionary<Actor, int> lanes = new Dictionary<Actor, int>();       // squadmates in the air: place in the line ahead of you

        // The direction with ground to land on for the whole line, then the one with the least high ground.
        static void Track(int people)
        {
            float best = float.MaxValue, high = 0f, turn = UnityEngine.Random.value * 2f * Mathf.PI; int bad = 0;
            uint area = Area(Node(zone));
            for (int i = 0; i < M.Headings; i++)
            {
                float a = turn + 2f * Mathf.PI * i / M.Headings, top = float.MinValue; int no = 0;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (float d = -M.PlaneTrack; d <= M.PlaneTrack; d += M.SampleStep * 2f) top = Mathf.Max(top, GroundAt(zone + dir * d));
                for (int k = 1; k < people; k++)
                {
                    RaycastHit hit;
                    if (!Down(zone + dir * M.LaneStep * k, 60f, 120f, out hit)
                        || M.BadLanding(false, WaterLevel.IsInWater(hit.point + Vector3.up * 0.3f), So01Director.GapAt(hit.point), area == 0 || Area(Node(hit.point)) == area, 0f) != null) no++;
                }
                float cost = M.TrackCost(no, top - zone.y);
                if (cost < best) { best = cost; high = top; bad = no; track = dir; }
            }
            higher = M.Higher(high, zone.y);
            if (bad > 0) Log(bad + " of " + (people - 1) + " places in the line have no good ground below");
        }

        // Out of the plane as in the game's Skirmish mode.
        static void Exit(Actor a, int k)
        {
            Put(a, zone + track * M.StickStep * k + Vector3.up * (M.PlaneHeight + higher - M.DoorDrop), Quaternion.LookRotation(track));
            a.ResetCachedVelocity();
            a.KnockOver(track * (a.aiControlled ? M.PushSquad : M.PushYou));
        }

        // Straight down for him: what is below his feet, in metres.
        static float Under(Actor a) { RaycastHit hit; return Down(a.Position(), 1f, 400f, out hit) ? Mathf.Max(0f, hit.distance - 1f) : 400f; }

        static bool Airborne(Actor a) { return a.parachuteDeployed || a.fallenOver; }

        // Still in the plane, at the place where it is now.
        static void Carry(List<Actor> stick, int from, float over)
        {
            var at = zone + track * M.PlaneSpeed * Mathf.Clamp(Time.time - over, -M.BlackBefore, 5f) + Vector3.up * (M.PlaneHeight + higher);
            for (int i = from; i < stick.Count; i++) { var a = stick[i]; Safe(() => { if (a != null && !a.dead) a.SetPositionAndRotation(at, Quaternion.LookRotation(track)); }); }
        }

        // Jumping early: the plane is brought forward to the last moment before the zone.
        static void Forward(AirdropAnimation show)
        {
            var f = AccessTools.Field(typeof(AirdropAnimation), "flightAction"); var action = f.GetValue(show);
            AccessTools.Field(typeof(TimedAction), "end").SetValue(action, Time.time + M.PlaneFlight - (M.PlaneSeconds - M.BlackBefore));
            f.SetValue(show, action);
        }

        static IEnumerator Jump(SpecOpsMode so)
        {
            riding = true;
            foreach (var n in notes) Log(n);
            track = Vector3.forward; higher = 0f;
            GameObject plane = null; AirdropAnimation show = null;
            Safe(() =>
            {
                Track(so.attackerActors.Length);
                var prefab = So06Support.Plane();
                if (prefab == null) return;
                plane = UnityEngine.Object.Instantiate(prefab, zone + Vector3.up * higher, Quaternion.LookRotation(track));   // flies and removes itself
                show = plane.GetComponent<AirdropAnimation>();
                show.ActivateCamera();
            });
            startedAt = Time.time;
            float over = Time.time;                                             // when the plane is over the zone
            if (show != null)
            {
                film = true;
                EffectUi.FadeIn(EffectUi.FadeType.FullScreen, 1f, Color.black);
                while (show != null && Time.time - startedAt < M.PlaneSeconds - M.BlackBefore)
                {
                    if (Time.time - startedAt > M.SkipAfter && !MenuNav.MenuMode && SteelInput.GetButtonDown(SteelInput.KeyBinds.Jump)) { Log("jumped early, " + N(Time.time - startedAt) + " s into the approach"); Safe(() => Forward(show)); break; }
                    yield return null;
                }
                over = Time.time + M.BlackBefore;
                film = false;
                EffectUi.FadeOut(EffectUi.FadeType.FullScreen, M.PlaneFade, Color.black);
                yield return new WaitForSeconds(M.PlaneFade);
            }
            else Log("no plane, the jump begins without it");

            // The game creates the squad at the zone; on a black screen it goes into the plane.
            spawnAttackers.Invoke(so, null);                                    // the player's own spawn also ends the plane camera
            riders.Clear(); riders.AddRange(so.attackerActors.Where(a => a != null).OrderBy(a => a.aiControlled));
            Safe(() => Protect(true));
            EffectUi.FadeOut(EffectUi.FadeType.FullScreen, 0f, Color.black);
            yield return null; yield return new WaitForFixedUpdate();
            var me = LocalPlayer.actor;
            var stick = riders.Where(a => a == me || !a.dead).ToList();         // you first: the others leave the plane in front of you
            int next = 0; bool opened = false;
            string error = null;
            while (Time.time < over) { Carry(stick, 1, over); yield return null; }
            float jumped = Time.time, down = -1f, limitTime = M.DescentLimit(M.PlaneHeight + higher);
            while (Time.time - jumped < limitTime)
            {
                while (error == null && next < stick.Count && Time.time - jumped >= M.ExitAt(next))
                {
                    int k = next++; var a = stick[k];
                    error = Try(() => { Exit(a, k); if (k > 0) lanes[a] = k; return null; });
                    if (k == 0 && error == null) EffectUi.FadeIn(EffectUi.FadeType.FullScreen, 0.35f, Color.black);
                    if (k == stick.Count - 1) Log("jump: " + stick.Count + " one after another over " + N(M.StickStep * k) + " m, " + N(M.PlaneHeight + higher) + " m above the landing zone; you are " + N(Under(me)) + " m up");
                }
                if (error != null) break;
                if (next < stick.Count) Carry(stick, next, jumped);
                if (down < 0f && me != null && !me.dead)
                {
                    // Opened by the game when you hold A / Space, or by itself.
                    opened |= me.parachuteDeployed;
                    if (!me.parachuteDeployed && Time.time - jumped > M.OpenAfter && M.Open(opened, Under(me))) Safe(me.DeployParachute);
                    if (Time.time - jumped > M.OpenAfter + 1f && !Airborne(me)) { down = Time.time; Log("you landed after " + N(down - jumped) + " s, " + N(Flat(me.Position(), zone)) + " m from the middle"); }
                }
                if (down >= 0f && next >= stick.Count && stick.All(a => a == null || a.dead || !Airborne(a)))
                {
                    Log("the line on the ground, metres from you: " + string.Join(", ", stick.Where(a => a != null && a != me && !a.dead).Select(a => N(Flat(a.Position(), me.Position()))).ToArray()));
                    break;
                }
                yield return null;
            }
            if (error != null) Log("the jump failed (" + error + ")");
            yield return new WaitForSeconds(M.ProtectAfter);
            Safe(() => Settle(me));
            Safe(() => Protect(false));
            if (error != null) EffectUi.FadeIn(EffectUi.FadeType.FullScreen, 0.8f, Color.black);
            Log("mission live: " + riders.Count(a => a != null && !a.dead) + " of " + riders.Count + " on the ground, squad of " + (so.attackerSquad != null ? so.attackerSquad.members.Count : 0) + ", alert enemy squads " + AlertSquads(so)
                + ", farthest squad member " + N(riders.Where(a => a != null && !a.dead).Select(a => Flat(a.Position(), me.Position())).DefaultIfEmpty(0f).Max()) + " m from you");
            Live(so);
        }

        // Everyone where the mission can go on: you first, then the squad around you.
        static void Settle(Actor me)
        {
            uint area = Area(Node(zone));
            var centre = zone;
            for (int i = 0; i < riders.Count; i++)
            {
                var a = riders[i];
                if (a == null || a.dead) continue;
                var p = a.Position();
                var why = M.BadLanding(Airborne(a), WaterLevel.IsInWater(p + Vector3.up * 0.3f), So01Director.GapAt(p), area == 0 || Area(Node(p)) == area, a == me ? 0f : Flat(p, centre));
                if (a == me && why == null) centre = p;                          // else the zone
                if (why != null)
                {
                    if (a.parachuteDeployed) a.CutParachutes();
                    float ang = 2f * Mathf.PI * i / riders.Count; RaycastHit hit;
                    var q = centre + (a == me ? Vector3.zero : new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 4f);
                    q = Down(q, 3f, 8f, out hit) ? hit.point : centre;
                    if (a.fallenOver) a.InstantGetUpAtPosition(q);
                    Put(a, q, match.attackerSpawnRotation);
                    Log(a.name + ": " + why + ", put down at " + (a == me ? "the landing zone" : "your side"));
                }
            }
        }

        static IEnumerator OnFoot(IEnumerator native)
        {
            foreach (var n in notes) Log(n);
            Log("on foot: no " + (method == M.Vehicle ? "road in" : "safe landing zone") + " on this map");
            while (native.MoveNext()) yield return native.Current;
            Toast.Show(method == M.Vehicle ? "No road in on this map. You start on foot" : "No safe landing zone here. You start on foot", 5f);
        }

        public static void DrawGui()
        {
            if (film && Riding && Time.time - startedAt >= M.SkipAfter)
                ImguiKit.HintBar(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("A|" + Hud.KeyFor(SteelInput.KeyBinds.Jump), "Jump now") });
            if (!inAir || !Riding || Time.time - startedAt < M.SkipAfter) return;
            ImguiKit.HintBar(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("A|" + Hud.KeyFor(SteelInput.KeyBinds.Jump), method == M.Vehicle ? "Skip drive" : "Skip flight") });
        }

        [HarmonyPatch]
        internal static class Patches
        {
            // The native AI steers its parachute toward its leader, so everyone came down on you. On our jump each one keeps
            // his place in the line ahead of you.
            [HarmonyPatch(typeof(AiActorController), "ParachuteInput")]
            [HarmonyPostfix]
            static void Lane(AiActorController __instance, ref Vector2 __result)
            {
                int k;
                if (lanes.Count == 0 || __instance.actor == null || LocalPlayer.actor == null || !lanes.TryGetValue(__instance.actor, out k)) return;
                var to = LocalPlayer.actor.Position() + track * M.LaneStep * k - __instance.actor.Position();
                __result = new Vector2(to.x, to.z);
                if (__result.magnitude < 1f) __result = Vector2.zero;
            }

            [HarmonyPatch(typeof(SpecOpsMode), "InitializeAttackerSpawn")]
            [HarmonyPrefix]
            static void Before(SpecOpsMode __instance, ref Vector3 spawnPosition)
            {
                match = __instance; wanted = planned = riding = inAir = film = false; notes.Clear(); cars.Clear(); lanes.Clear(); road = null; heli = null; pilot = null; crew = null;
                try
                {
                    int setting = So01Director.Insertion;
                    if (setting == M.OnFoot || GameManager.IsSpectating()) return;
                    method = setting;
                    wanted = true;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    Vector3 p;
                    if (So01Director.Bool(__instance, "tinyMap")) notes.Add("the flags of this map are too close together");
                    else
                    {
                        // Every place is looked for only when the setting may use it.
                        Vector3 stop = spawnPosition; p = spawnPosition;
                        bool air = setting != M.Vehicle && Pick(__instance, spawnPosition, out p);
                        bool byRoad = (setting == M.Vehicle || setting == M.Automatic) && PlanRoad(__instance, spawnPosition, out stop);
                        method = M.Resolve(setting, air, So06Support.Plane() != null, byRoad, UnityEngine.Random.value, lastMethod);
                        lastMethod = method;
                        notes.Add("method " + M.Methods[method] + (setting == M.Automatic ? " (automatic)" : ""));
                        planned = method == M.Vehicle ? byRoad : method != M.OnFoot && air;
                        if (planned) spawnPosition = zone = method == M.Vehicle ? stop : p;
                    }
                    notes.Add("search took " + sw.ElapsedMilliseconds + " ms");
                }
                catch (Exception e) { planned = false; notes.Add("landing zone search failed: " + e.Message); Plugin.Log.LogWarning("[IM05] " + e); }
            }

            // The flight takes the place of the native intro film.
            [HarmonyPatch(typeof(SpecOpsMode), "InitializeAttackerSpawn")]
            [HarmonyPostfix]
            static void After(SpecOpsMode __instance) { if (planned) AccessTools.Field(typeof(SpecOpsMode), "canPlayIntroCutscene").SetValue(__instance, false); }

            [HarmonyPatch(typeof(SpecOpsMode), "PlayerSpawnSequence")]
            [HarmonyPostfix]
            static void Sequence(SpecOpsMode __instance, ref IEnumerator __result)
            {
                if (!wanted || __instance != match) return;
                __result = planned ? (method == M.Parachute ? Jump(__instance) : method == M.Vehicle ? DriveIn(__instance) : Ride(__instance)) : OnFoot(__result);
            }
        }
    }
}
