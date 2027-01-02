// IM-05b drive-in (Nick 26 Dec 00:56). Single player, Mission = Enhanced, Insertion method = Vehicle.
//
//   Before the briefing: a point on a road near the game's own start becomes the start, and a road leading to it is searched
//   with the game's own car pathfinder. No road = the game's own start, on foot.
//   In the mission: your army's own land vehicles (as many as the squad needs) appear on that road, hired drivers bring the
//   squad in, everyone gets out, the mission goes live and the vehicles drive back and are removed.
// Any failure, a timeout or Skip: fade, everybody stands at the start point, mission live.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using M = RavenfieldController.ImInsertionModel;
using Road = RavenfieldController.So08ConvoyModel;

namespace RavenfieldController
{
    internal static partial class ImInsertion
    {
        class Car { public Vehicle Vehicle; public Actor Driver; public Squad Squad; }

        static readonly List<Car> cars = new List<Car>();
        static List<float[]> road;                  // from where the vehicles appear to the start point
        static Vehicle carPrefab; static int carCount;

        static float[] F(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static Vector3 V(float[] f) { return new Vector3(f[0], f[1], f[2]); }

        // SO-04's road mines leave these alone: the drivers know the way.
        public static bool Owns(Vehicle v) { foreach (var c in cars) if (c.Vehicle == v) return true; return false; }

        // ================================================================ planning
        static bool ChooseCars(SpecOpsMode so, int people)
        {
            var found = new List<Vehicle>();
            var team = GameManager.instance.gameInfo.team[so.attackingTeam];
            foreach (var slot in new[] { VehicleSpawner.VehicleSpawnType.Jeep, VehicleSpawner.VehicleSpawnType.JeepMachineGun, VehicleSpawner.VehicleSpawnType.Apc })
                foreach (var info in team.vehicleSlot[slot].All())
                {
                    var v = info != null && info.prefab != null ? OwnVehicles.Ours(info.prefab, so.attackingTeam).GetComponent<Vehicle>() : null;      // our own car instead of the game's
                    if (v == null || v.isTurret || v.IsAircraft() || v.IsWatercraft() || v.seats == null || v.seats.Count < 2 || v.seats.Any(s => s == null) || found.Contains(v)) continue;
                    found.Add(v);
                }
            foreach (var id in new[] { "mrzr", "lmtv" }) { var own = OwnVehicles.Named(id); var v = own != null ? own.GetComponent<Vehicle>() : null; if (v != null && !found.Contains(v)) found.Add(v); }      // ours: one buggy or one truck for a squad that would fill two cars
            int count, i = M.Cars(found.Select(v => v.seats.Count - 1).ToList(), people, out count);
            carPrefab = i >= 0 ? found[i] : null; carCount = count;
            return i >= 0;
        }

        // Where you get out: on a road, near the game's own start, by the same distance rules as a landing zone.
        static bool PlanRoad(SpecOpsMode so, Vector3 native, out Vector3 stop)
        {
            stop = native; road = null;
            var size = So01Director.Field(so, "nAttackers");
            int people = size is int ? (int)size : 4;
            if (!ChooseCars(so, people)) { notes.Add("drive-in: the army has no land vehicles for " + people + " people"); return false; }
            var flags = ActorManager.instance.spawnPoints.Where(s => s != null && s.gameObject.activeInHierarchy).Select(s => s.transform.position).ToList();
            var goals = so.activeScenarios.Select(s => s.spawn.transform.position).ToList();
            uint foot = Area(Node(native));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var stops = new List<Vector3>(); int asked = 0; string last = "no road near the game's own start, or only beside a flag or an objective";
            foreach (var c in M.SearchPoints())
            {
                if (stops.Count >= M.DriveStops || asked >= M.DrivePaths || clock.ElapsedMilliseconds > M.DriveSearchMs) break;
                var from = native + new Vector3(c[0], 0f, c[1]); Vector3 p; uint net; RaycastHit hit;
                if (!So08Road.Snap(from, out p, out net) || Flat(from, p) > M.RoadSnap || stops.Any(s => Flat(s, p) < M.StopsApart)) continue;
                if (Down(p, 4f, 12f, out hit)) p = hit.point;
                var z = new ImZone { Objective = goals.Count > 0 ? goals.Min(g => Flat(g, p)) : 250f, Flag = flags.Count > 0 ? flags.Min(f => Flat(f, p)) : 250f };
                if (M.DistanceProblem(z, goalClear, flagClear) != null || WaterLevel.IsInWater(p)) continue;
                float gap = So01Director.GapAt(p);
                if (gap < 0f || gap > M.OffWalkable || (foot != 0 && Area(Node(p)) != foot)) continue;
                stops.Add(p);

                // Where the vehicles appear: farther out on the same roads, away from every flag, the quietest direction first.
                var starts = new List<Vector3>();
                float turn = UnityEngine.Random.value * 2f * Mathf.PI;
                for (int i = 0; i < M.DriveHeadings * M.DriveRadii.Length; i++)
                {
                    float a = turn + 2f * Mathf.PI * i / M.DriveHeadings, r = M.DriveRadii[i / M.DriveHeadings];
                    var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r; Vector3 s; uint other;
                    if (!So08Road.Snap(q, out s, out other) || other != net || Flat(q, s) > M.RoadSnap || WaterLevel.IsInWater(s)) continue;
                    if (flags.Any(f => Flat(f, s) < flagClear) || goals.Any(g => Flat(g, s) < goalClear) || starts.Any(x => Flat(x, s) < M.StopsApart)) continue;
                    starts.Add(s);
                }
                if (starts.Count == 0 && asked == 0) last = "no clear road farther out where the vehicles can appear";
                foreach (var s in starts.OrderByDescending(x => goals.Count > 0 ? goals.Min(g => Flat(g, x)) : 0f))
                {
                    if (asked >= M.DrivePaths || clock.ElapsedMilliseconds > M.DriveSearchMs) break;
                    asked++;
                    var found = So08Road.Now(s, p, net);
                    var way = found != null ? found.Select(F).ToList() : null;
                    last = M.RoadProblem(way, flags.Select(F).ToList(), goals.Select(F).ToList(), Mathf.Min(M.PassFlag, flagClear), Mathf.Min(M.PassObjective, goalClear));
                    if (last != null) continue;
                    road = way; stop = p;
                    notes.Add("drive-in: " + N(Road.Length(way)) + " m by road to " + p.ToString("0") + ", " + N(z.Objective) + " m from the nearest objective, " + N(z.Flag) + " m from the nearest flag, " + N(Flat(native, p))
                        + " m from the game's own start; " + carCount + " x " + carPrefab.name + " for " + people + "; " + asked + " road(s) looked at in " + clock.ElapsedMilliseconds + " ms");
                    return true;
                }
            }
            notes.Add("drive-in: no way in by road (" + stops.Count + " place(s) and " + asked + " road(s) looked at in " + clock.ElapsedMilliseconds + " ms, last: " + last + ")");
            return false;
        }

        // ================================================================ driving
        static Order To(int place)
        {
            float[] p, d;
            Road.At(road, Mathf.Max(0f, Road.Length(road) - place * M.CarGap), out p, out d);
            var o = new Order(Order.OrderType.Move, null, null, enabled: true);
            o.SetOverrideTargetPosition(V(p));
            return o;
        }

        static void BoardCars(SpecOpsMode so)
        {
            // Clear spots on the road, the last vehicle first.
            var pos = new Vector3[carCount]; var rot = new Quaternion[carCount];
            float along = 4f, end = Mathf.Min(120f, Road.Length(road) * 0.4f);
            for (int i = carCount - 1; i >= 0; i--)
            {
                bool ok = false;
                for (; along < end && !ok; along += ok ? M.CarGap : 4f)
                {
                    float[] p, d; RaycastHit hit;
                    Road.At(road, along, out p, out d);
                    pos[i] = V(p); rot[i] = Quaternion.LookRotation(V(d));
                    if (Physics.Raycast(pos[i] + Vector3.up * 5f, Vector3.down, out hit, 15f, GroundMask)) pos[i] = hit.point;
                    if (WaterLevel.IsInWater(pos[i])) continue;
                    pos[i] += Vector3.up * 0.5f;
                    ok = !Physics.CheckSphere(pos[i], carPrefab.CalculateAvoidanceRadius(), 5376);        // the game's own "spawn is blocked" mask
                }
                if (!ok) throw new Exception("the road is blocked where the vehicles appear");
            }
            for (int i = 0; i < carCount; i++)
            {
                var c = new Car(); cars.Add(c);
                c.Vehicle = UnityEngine.Object.Instantiate(carPrefab.gameObject, pos[i], rot[i]).GetComponent<Vehicle>();
                c.Vehicle.isInvulnerable = true; c.Vehicle.canBeTakenOverByPlayerSquad = false;
                c.Vehicle.allowPlayerSeatSwap = false; c.Vehicle.allowPlayerSeatChange = false;
                c.Driver = ActorManager.instance.CreateAIActor(so.attackingTeam);
                c.Driver.SpawnAt(pos[i], rot[i]);
                if (!c.Driver.EnterSeat(c.Vehicle.seats[0], kickOutOccupant: false)) throw new Exception("a driver can't take his seat");
                c.Driver.isInvulnerable = true; c.Driver.isIgnored = true;
                ((AiActorController)c.Driver.controller).modifier.canJoinPlayerSquad = false;
                c.Squad = new Squad(new List<Actor> { c.Driver }, null, To(i), c.Vehicle, 0f) { allowRequestNewOrders = false, allowAutoLeaveVehicle = false };
                c.Squad.autoAssignNewOrders = false; c.Squad.autoDropTransportedPassengers = false;
            }
            // You in the first vehicle; the squad sits down before you (see Board).
            var places = M.Fill(carPrefab.seats.Count - 1, riders.Count);
            var facts = SeatsOf(carPrefab);
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var a = riders[i]; int car = places[i][0];
                int seat = M.Seats(facts, carPrefab.seats.Count - 1)[places[i][1]];
                if (!a.EnterSeat(cars[car].Vehicle.seats[seat], kickOutOccupant: false)) throw new Exception(a.name + " can't take seat " + seat + " of vehicle " + (car + 1));
                if (a.aiControlled) ((AiActorController)a.controller).OverrideDefaultMovement();
            }
            LocalPlayer.controller.allowExitVehicle = false;
            startedAt = bestAt = Time.time; bestDist = float.MaxValue; nextSample = 0f; samples.Clear();
            Log("drive-in: " + carCount + " x " + carPrefab.name + " with " + riders.Count + " aboard, " + N(Road.Length(road)) + " m to go");
        }

        static float Speed(Vehicle v) { return v.rigidbody != null ? v.rigidbody.velocity.magnitude : 0f; }

        // null = still driving, "" = there, else why it is given up.
        static string DriveOn()
        {
            float t = Time.time - startedAt;
            foreach (var c in cars) if (c.Vehicle == null || c.Vehicle.dead || c.Driver == null || c.Driver.dead || !c.Driver.IsSeated() || c.Driver.seat.vehicle != c.Vehicle) return "vehicle or driver lost";
            var lead = cars[0].Vehicle; var at = lead.transform.position;
            float left = Road.Remaining(road, F(at)), flat = Flat(at, zone), speed = Speed(lead);
            if (left < bestDist - 5f) { bestDist = left; bestAt = Time.time; }
            if (t >= nextSample) { nextSample = t + 3f; samples.Add("+" + N(t) + " s: " + N(left) + " m to go, " + N(speed) + " m/s"); }
            if (M.Arrived(flat, speed)) return "";
            return M.DriveGiveUp(t, Time.time - bestAt, Road.Length(road));
        }

        static void LetOut(Actor a)
        {
            if (a == null || a.dead || !a.IsSeated()) return;
            if (a.aiControlled) { var c = (AiActorController)a.controller; c.ReleaseDefaultMovementOverride(); c.LeaveVehicle(); }
            else LocalPlayer.controller.allowExitVehicle = true;
            if (a.IsSeated()) a.LeaveSeat(forcedByFallingOver: false);
        }

        static IEnumerator DriveIn(SpecOpsMode so)
        {
            riding = true;
            foreach (var n in notes) Log(n);
            EffectUi.FadeOut(EffectUi.FadeType.FullScreen, 0f, Color.black);
            spawnAttackers.Invoke(so, null);
            riders.Clear(); riders.AddRange(so.attackerActors.Where(a => a != null).OrderBy(a => a.aiControlled));
            Safe(() => Protect(true));
            EffectUi.FadeOut(EffectUi.FadeType.FullScreen, 0f, Color.black);
            yield return null; yield return new WaitForFixedUpdate();

            var end = Try(() => { BoardCars(so); return null; });
            bool boarded = end == null, skipped = false;
            if (boarded)
            {
                inAir = true;
                EffectUi.FadeIn(EffectUi.FadeType.FullScreen, 1.5f, Color.black);
                while ((end = Try(DriveOn)) == null)
                {
                    if (Time.time - startedAt > M.SkipAfter && !MenuNav.MenuMode && SteelInput.GetButtonDown(SteelInput.KeyBinds.Jump)) { skipped = true; end = "skipped"; break; }
                    yield return null;
                }
                inAir = false;
            }
            if (end == "")
            {
                Log("arrived after " + N(Time.time - startedAt) + " s, " + N(Flat(cars[0].Vehicle.transform.position, zone)) + " m from the point");
                Safe(() => LocalPlayer.controller.allowExitVehicle = true);
                // Nobody jumps out of a rolling vehicle: each one empties when it stands, or after a few seconds.
                float t0 = Time.time;
                while (riders.Any(a => a != null && !a.dead && a.IsSeated()) && Time.time - t0 < M.UnloadLimit)
                {
                    bool late = Time.time - t0 > M.UnloadLimit - 2f; Actor next = null;
                    foreach (var a in riders)
                        if (a != null && !a.dead && a.IsSeated() && (late || Speed(a.seat.vehicle) < M.StandSpeed) && (a.aiControlled || Time.time - t0 > M.PlayerOutAfter)) { next = a; if (a.aiControlled) break; }
                    if (next != null) Safe(() => LetOut(next));
                    yield return new WaitForSeconds(M.SquadOutStep);
                }
                foreach (var a in riders) Safe(() => LetOut(a));
                yield return new WaitForSeconds(M.ProtectAfter);
                Safe(() => Settle(LocalPlayer.actor));
            }
            else
            {
                Log((skipped ? "drive skipped " : "drive given up (" + end + ") ") + (boarded ? N(Time.time - startedAt) + " s after the start" : "before the start"));
                if (!skipped) foreach (var s in samples) So01Director.Write("      " + s);
                if (boarded) { EffectUi.FadeOut(EffectUi.FadeType.FullScreen, 0.4f, Color.black); yield return new WaitForSeconds(0.45f); }
                foreach (var a in riders) Safe(() => LetOut(a));
                RemoveCars();
                yield return null; yield return new WaitForFixedUpdate();
                Safe(PlaceStrays);
                yield return new WaitForSeconds(M.ProtectAfter);
                Safe(PlaceStrays);
            }
            Safe(() => { foreach (var a in riders) if (a != null && a.aiControlled) ((AiActorController)a.controller).ReleaseDefaultMovementOverride(); LocalPlayer.controller.allowExitVehicle = true; });
            Safe(() => Protect(false));
            if (end != "") EffectUi.FadeIn(EffectUi.FadeType.FullScreen, 0.8f, Color.black);
            Log("mission live: " + riders.Count(a => a != null && !a.dead) + " of " + riders.Count + " on the ground, squad of " + (so.attackerSquad != null ? so.attackerSquad.members.Count : 0) + ", alert enemy squads " + AlertSquads(so));
            Live(so);
            if (cars.Count > 0) so.StartCoroutine(DriveOff());
        }

        // Back where they came from, and gone when you can't see it.
        static IEnumerator DriveOff()
        {
            Safe(() =>
            {
                foreach (var c in cars)
                {
                    var o = new Order(Order.OrderType.Move, null, null, enabled: true); o.SetOverrideTargetPosition(V(road[0]));
                    c.Squad.AssignOrder(o);
                }
            });
            float t0 = Time.time;
            while (cars.Count > 0)
            {
                Safe(() =>
                {
                    var me = LocalPlayer.actor;
                    foreach (var c in cars.ToList())
                    {
                        bool gone = c.Vehicle == null || c.Vehicle.dead || me == null;
                        float d = gone ? 0f : Flat(c.Vehicle.transform.position, me.Position());
                        if (!gone && !M.CarGone(d, Time.time - t0, InView(c.Vehicle.transform.position + Vector3.up))) continue;
                        Log("a vehicle left, " + N(Time.time - t0) + " s after the arrival, " + N(d) + " m from you");
                        RemoveCar(c);
                    }
                });
                yield return new WaitForSeconds(0.5f);
            }
        }

        static void RemoveCars() { foreach (var c in cars.ToList()) RemoveCar(c); }

        static void RemoveCar(Car c)
        {
            cars.Remove(c);
            Safe(() =>
            {
                if (c.Vehicle != null) foreach (var s in c.Vehicle.seats) if (s != null && s.IsOccupied() && s.occupant != c.Driver) s.occupant.LeaveSeat(forcedByFallingOver: false);
                if (c.Driver != null && !c.Driver.dead) c.Driver.KillSilently();
                if (c.Vehicle == null) return;
                if (ActorManager.instance.vehicles.Contains(c.Vehicle)) ActorManager.DropVehicle(c.Vehicle);
                UnityEngine.Object.Destroy(c.Vehicle.gameObject);
            });
        }
    }
}
