// SO-08 enemy convoy (Nick 25 Dec): runtime, single player, Mission = Enhanced only. Rules and texts are in
// So08ConvoyModel.cs (tested). Logs go to the same BepInEx/so01/enhanced-*.txt file.
//
// Native pieces only:
//   - route: two flags on the same car navmesh; the road is the game's own path (PathfindingManager.RequestPath, Car).
//   - vehicles: the defending army's own jeep / armed jeep / APC slots, crewed like the native helicopter patrol
//     (CreateAIActor, SpawnAt, EnterSeat). One native Squad per vehicle: escort in front, cargo, second escort behind.
//   - driving: a native Move order to the end of the road, held back by the Squad's own ready time while parked; quiet
//     crews drive at the native 4 m/s patrol speed.
//   - under attack: the cargo drives on faster; escorts get the native patrol reaction (Attack order on the player's squad).
//   - objective line + marker: ObjectiveUi.CreateObjective, NEVER in SpecOpsMode.activeObjectives.
// The crews count against the defender cap. With no room it waits quietly, then tries fewer escorts; nothing is announced
// before the vehicles exist. A failure while creating removes everything it made; a later one stops only the convoy.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So08Convoy
    {
        // Set by the enemy style (SO-07): multiplies the chance of a convoy. null = 1.
        internal static Func<float> Chance;

        class Car
        {
            public bool Cargo;
            public Vehicle Vehicle;
            public Squad Squad;
            public List<Actor> Crew = new List<Actor>();
            public string Name = "";
            public bool Hunting;
            public bool CrewAlive { get { return Crew.Any(a => a != null && !a.dead); } }
        }

        static SpecOpsMode so;
        static So01Settings set;
        static System.Random rng;
        static bool on, broken, alerted;
        static int run;                                  // a new match stops the old route search
        static readonly List<Car> cars = new List<Car>();
        static So08Route route;
        static List<Vector3> path;
        static List<float[]> road;
        static ObjectiveEntry entry;
        static So08State state;
        static string last = "", cargoName = "";
        static float playStart, nextTry, leaveAt, nextStuckCheck;
        static Vector3 stuckFrom;
        static readonly System.Reflection.FieldInfo readyTime = AccessTools.Field(typeof(Squad), "readyTime");

        static void Write(string s) { So01Director.Write(s); }
        static string Now() { return "[" + So01Director.Now() + "] convoy: "; }
        static float[] F(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static Vector3 V(float[] f) { return new Vector3(f[0], f[1], f[2]); }

        public static void Reset()
        {
            run++;
            Chance = null;
            so = null; set = null; on = broken = alerted = false; cars.Clear(); route = null; path = null; road = null; entry = null;
            state = So08State.Parked; last = cargoName = ""; playStart = -1f; nextTry = leaveAt = nextStuckCheck = 0f;
        }

        public static void Begin(SpecOpsMode mode, So01Settings s, List<So01Flag> flags, int seed, bool tiny, bool coop)
        {
            var why = So08ConvoyModel.Problem(s, tiny, coop);
            if (why != null) { Write("Convoy (SO-08): none, " + why); return; }
            try
            {
                so = mode; set = s; rng = new System.Random(seed ^ 0x5038);
                float chance = So08ConvoyModel.Chance(s.Density, Chance != null ? Chance() : 1f);
                if (rng.NextDouble() >= chance) { Write("Convoy (SO-08): none this mission (chance " + (chance * 100f).ToString("0") + "%)"); return; }
                var spawns = ActorManager.instance.spawnPoints;
                var notes = new List<string>();
                var usable = flags.Where(f => f.Index >= 0 && f.Index < spawns.Length && spawns[f.Index] != null).ToList();
                var routes = So08ConvoyModel.Routes(usable,
                    (a, b) => So01Director.Ground(spawns[a].transform.position, spawns[b].transform.position),
                    (a, b) => SpawnPointNeighborManager.HasLandConnection(spawns[a], spawns[b]) && SpawnPointNeighborManager.IsConnectedByNavmesh(spawns[a], spawns[b], PathfindingBox.Type.Car),
                    rng, notes);
                foreach (var n in notes) Write("Convoy (SO-08): none, " + n);
                if (routes.Count > 0) Plugin.Instance.StartCoroutine(FindRoad(routes, run));
            }
            catch (Exception e) { Stop("setup", e); }
        }

        // Asks the native pathfinder for one road at a time and keeps the first one of a sensible length.
        static IEnumerator FindRoad(List<So08Route> routes, int mine)
        {
            var spawns = ActorManager.instance.spawnPoints;
            foreach (var r in routes)
            {
                Vector3 from, to;
                float ga = So01Director.SnapTo(spawns[r.From].transform.position, PathfindingBox.Type.Car, out from);
                float gb = So01Director.SnapTo(spawns[r.To].transform.position, PathfindingBox.Type.Car, out to);
                if (ga < 0f || gb < 0f || ga > So08ConvoyModel.SnapMax || gb > So08ConvoyModel.SnapMax) { Write("  convoy route " + r.FromName + " -> " + r.ToName + ": flag too far from a road"); continue; }
                bool done = false, error = false;
                List<Vector3> got = null;
                PathfindingManager.RequestPath(from, to, PathfindingBox.Type.Car, (p, err) => { done = true; error = err; got = p != null ? new List<Vector3>(p) : null; });
                float t = Time.realtimeSinceStartup;
                while (!done && Time.realtimeSinceStartup - t < 10f) { yield return null; if (mine != run) yield break; }
                if (mine != run) yield break;
                var f = done && !error && got != null ? got.Select(F).ToList() : null;
                var why = So08ConvoyModel.PathProblem(f);
                if (why != null) { Write("  convoy route " + r.FromName + " -> " + r.ToName + ": " + why); continue; }
                route = r; path = got; road = f; on = true;
                Write("Convoy (SO-08): route " + r.FromName + " -> " + r.ToName + (r.ToScenario ? " (main objective flag)" : "") + ", " + So08ConvoyModel.Length(f).ToString("0") + " m by road");
                yield break;
            }
            Write("Convoy (SO-08): none, no usable road between " + routes.Count + " flag pair(s)");
        }

        static void Stop(string what, Exception e)
        {
            broken = true;
            Write(Now() + "FAILED in " + what + ", stopped for this match: " + e);
            Plugin.Log.LogWarning("[SO08] " + what + " failed, convoy stopped: " + e.Message);
            // An objective nobody updates any more must not stay open. Not Remove(): the game keeps removed entries in its
            // list and its next SortEntries would fail on them.
            try { if (entry != null && !entry.isCompleted && !entry.isFailed) { entry.SetText("Optional: The convoy is gone"); entry.SetFailed(); entry.DropWorldTarget(); } } catch { }
            entry = null;
        }

        // Every frame from So01Director.Run.
        public static void Update(SpecOpsMode mode)
        {
            if (!on || broken || mode == null || mode != so) return;
            try
            {
                float t = Time.time;
                if (playStart < 0f) { if (!So01Director.Bool(so, "gameIsRunning")) return; playStart = t; nextTry = t + So08ConvoyModel.FirstTry; }
                if (cars.Count == 0) { if (t >= nextTry) Try(t); return; }
                if (state < So08State.Destroyed) Track(t);
                Alert();
            }
            catch (Exception e) { Stop("update", e); }
        }

        static void Try(float t)
        {
            nextTry = t + So08ConvoyModel.Retry;
            if (So01Director.Bool(so, "exfiltrationSpawned") || t - playStart > So08ConvoyModel.GiveUp) { on = false; Write(Now() + "none, " + (t - playStart > So08ConvoyModel.GiveUp ? "no room or no clear start in time" : "exfil already called")); return; }
            int alive = So01Director.DefendersAlive(so.defendingTeam), cap = So01ProbeModel.CapSingle;
            int want = So08ConvoyModel.Escorts[set.Density];
            int escorts = So08ConvoyModel.EscortsThatFit(want, alive, cap);
            // Wait for at least one escort during the first two minutes, then go with the cargo vehicle alone.
            if (escorts < 0 || (escorts == 0 && t - playStart < 120f)) { Write(Now() + "waiting, " + alive + " defenders alive of " + cap); return; }
            if (So04Encounters.Seen(path[0])) { Write(Now() + "waiting, the start is in the player's sight"); return; }
            Create(t, escorts);
        }

        static readonly VehicleSpawner.VehicleSpawnType[] slots = { VehicleSpawner.VehicleSpawnType.Jeep, VehicleSpawner.VehicleSpawnType.JeepMachineGun, VehicleSpawner.VehicleSpawnType.Apc };

        static void Create(float t, int escorts)
        {
            // Dry run: the army's land vehicles, facts only.
            var prefabs = new List<Vehicle>(); var facts = new List<So08Vehicle>();
            var team = GameManager.instance.gameInfo.team[so.defendingTeam];
            foreach (var slot in slots)
                foreach (var info in team.vehicleSlot[slot].All())
                {
                    var v = info.prefab != null ? info.prefab.GetComponent<Vehicle>() : null;
                    if (v == null || v.isTurret || v.IsAircraft() || v.IsWatercraft() || v.seats == null || v.seats.Any(x => x == null)) continue;
                    prefabs.Add(v);
                    facts.Add(new So08Vehicle { Name = info.name, Slot = slot.ToString(), Armored = v.armorDamagedBy == Vehicle.ArmorRating.AntiTank, Seats = v.seats.Count, Armed = v.seats.Any(x => x.HasAnyMountedWeapons()) });
                }
            int cargo = So08ConvoyModel.PickCargo(facts, rng);
            if (cargo < 0) { on = false; Write(Now() + "none, the defending army has no usable land vehicle"); return; }
            // Front to back: escort, cargo, second escort.
            var order = new List<int>();
            int front = escorts > 0 ? So08ConvoyModel.PickEscort(facts, false, rng) : -1;
            if (front >= 0) order.Add(front);
            int cargoAt = order.Count;
            order.Add(cargo);
            int rear = escorts > 1 ? So08ConvoyModel.PickEscort(facts, true, rng) : -1;
            if (rear >= 0) order.Add(rear);

            // Clear spots along the road, back to front.
            var pos = new Vector3[order.Count]; var rot = new Quaternion[order.Count];
            float along = 4f;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                bool ok = false;
                for (; along < 120f && !ok; along += ok ? So08ConvoyModel.VehicleGap : 4f) ok = Spot(prefabs[order[i]], along, out pos[i], out rot[i]);
                if (!ok) { Write(Now() + "waiting, the road at " + route.FromName + " is blocked"); return; }
            }

            float wait = So08ConvoyModel.ParkedMin + (float)rng.NextDouble() * (So08ConvoyModel.ParkedMax - So08ConvoyModel.ParkedMin);
            var made = new List<Car>();
            try
            {
                for (int i = 0; i < order.Count; i++)
                {
                    var c = new Car { Cargo = i == cargoAt, Name = So02SideModel.CleanName(facts[order[i]].Name) };
                    made.Add(c);
                    Build(c, prefabs[order[i]], pos[i], rot[i], wait);
                }
                cargoName = So08ConvoyModel.Cargoes[rng.Next(So08ConvoyModel.Cargoes.Length)];
                last = So08ConvoyModel.Text(So08State.Parked, route.FromName, route.ToName, wait, 0f, false);
                entry = ObjectiveUi.CreateObjective(last, made[cargoAt].Vehicle.transform);
            }
            catch
            {
                foreach (var c in made)
                {
                    foreach (var a in c.Crew) { try { if (a != null && !a.dead) a.KillSilently(); } catch { } }
                    try { if (c.Vehicle != null) UnityEngine.Object.Destroy(c.Vehicle.gameObject); } catch { }
                }
                throw;
            }
            cars.AddRange(made);
            leaveAt = t + wait;
            Write(Now() + "created at " + route.FromName + ": " + string.Join(", ", made.Select(c => (c.Cargo ? "CARGO " : "escort ") + c.Name + " (" + c.Crew.Count + " crew)").ToArray())
                + ", cargo " + cargoName + ", leaves in " + wait.ToString("0") + " s. Defenders alive " + So01Director.DefendersAlive(so.defendingTeam));
            So04Encounters.Say("p advisor", "Enemy convoy forming up at " + route.FromName + ", carrying " + cargoName + " to " + route.ToName + ". Stop it if you can. It's optional.");
        }

        static bool Spot(Vehicle prefab, float along, out Vector3 pos, out Quaternion rot)
        {
            float[] p, d;
            So08ConvoyModel.At(road, along, out p, out d);
            pos = V(p); rot = Quaternion.LookRotation(V(d));
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out hit, 15f, 4194305)) pos = hit.point;   // level + terrain (native exfil mask)
            if (WaterLevel.IsInWater(pos)) return false;
            pos += Vector3.up * 0.5f;
            return !Physics.CheckSphere(pos, prefab.CalculateAvoidanceRadius(), 5376);                          // native VehicleSpawner.SpawnIsBlocked mask
        }

        static void Build(Car c, Vehicle prefab, Vector3 pos, Quaternion rot, float wait)
        {
            int def = so.defendingTeam;
            bool night = GameManager.GameParameters().nightMode;
            c.Vehicle = UnityEngine.Object.Instantiate(prefab.gameObject, pos, rot).GetComponent<Vehicle>();
            // Driver first, then armed seats, then the rest.
            var seats = Enumerable.Range(0, c.Vehicle.seats.Count).OrderBy(i => i == 0 ? 0 : c.Vehicle.seats[i].HasAnyMountedWeapons() ? 1 : 2)
                .Take(c.Cargo ? So08ConvoyModel.CargoCrew : So08ConvoyModel.EscortCrew).ToList();
            foreach (int i in seats)
            {
                var a = ActorManager.instance.CreateAIActor(def);
                c.Crew.Add(a);
                a.SpawnAt(pos, rot);
                if (!a.EnterSeat(c.Vehicle.seats[i], kickOutOccupant: false)) throw new Exception("crew could not take seat " + i + " of " + c.Name);
                var ai = a.controller as AiActorController;
                ai.ActivateSlowTargetDetection(night ? SpecOpsMode.DETECTION_RATE_NIGHT : SpecOpsMode.DETECTION_RATE_DAY);
                ai.modifier.maxDetectionDistance = night ? SpecOpsMode.DETECTION_DISTANCE_NIGHT : SpecOpsMode.DETECTION_DISTANCE_DAY;
                ai.modifier.canSprint = false;
            }
            c.Squad = new Squad(c.Crew, null, MoveOrder(), c.Vehicle, wait);   // not Ready() until the convoy leaves
            c.Squad.allowRequestNewOrders = false;
            c.Squad.autoAssignNewOrders = false;
            c.Squad.allowAutoLeaveVehicle = false;
            c.Squad.autoDropTransportedPassengers = false;
            c.Squad.SetNotAlert(limitSpeed: true);
        }

        static Order MoveOrder()
        {
            var o = new Order(Order.OrderType.Move, null, null, enabled: true);
            o.SetOverrideTargetPosition(path[path.Count - 1]);
            return o;
        }

        static void Track(float t)
        {
            var c = cars.First(x => x.Cargo);
            bool gone = c.Vehicle == null || c.Vehicle.dead;
            bool ours = !gone && c.Vehicle.seats.Any(s => s != null && s.occupant != null && !s.occupant.dead && s.occupant.team == so.attackingTeam);
            bool crew = c.CrewAlive, departed = t >= leaveAt;
            float left = gone ? 0f : So08ConvoyModel.Remaining(road, F(c.Vehicle.transform.position));
            float toEnd = gone ? float.MaxValue : So01Director.Ground(c.Vehicle.transform.position, path[path.Count - 1]);
            var was = state;
            state = So08ConvoyModel.Next(state, gone, ours, crew, departed, toEnd);
            var text = So08ConvoyModel.Text(state, route.FromName, route.ToName, leaveAt - t, left, !crew);
            if (text != last) { last = text; entry.SetText(text); }
            if (state == was) { if (state == So08State.Moving) Stuck(c, t, crew, left); return; }
            if (state >= So08State.Destroyed) entry.DropWorldTarget();   // the vehicle it points at may be removed
            switch (state)
            {
                case So08State.Moving:
                    stuckFrom = c.Vehicle.transform.position; nextStuckCheck = t + 30f;
                    Write(Now() + "left " + route.FromName + (alerted ? " (under attack)" : ""));
                    So04Encounters.Say("p eyes", "The convoy is moving, heading for " + route.ToName + ".");
                    break;
                case So08State.Destroyed:
                case So08State.Captured:
                    entry.SetCompleted();
                    Write(Now() + "COMPLETED, cargo " + (state == So08State.Captured ? "captured" : "destroyed") + " with " + left.ToString("0") + " m to go" + (alerted ? "" : " (the convoy was never alerted)"));
                    So04Encounters.Say("p advisor", state == So08State.Captured ? "You have their cargo. Good work." : "Convoy destroyed. That cargo isn't going anywhere.");
                    So02Rewards.Bind(so);
                    So02Rewards.Grant("convoy", 1, 1);
                    break;
                case So08State.Arrived:
                    entry.SetFailed();
                    Write(Now() + "arrived at " + route.ToName + " (objective missed, mission unaffected)");
                    So04Encounters.Say("p advisor", "The convoy made it to " + route.ToName + ". Carry on with the mission.");
                    break;
            }
        }

        // The native AI reverses out by itself; a fresh order helps when it gave up on its path.
        static void Stuck(Car c, float t, bool crew, float left)
        {
            if (t < nextStuckCheck) return;
            nextStuckCheck = t + 30f;
            var p = c.Vehicle.transform.position;
            if (crew && c.Squad != null && c.Squad.members.Count > 0 && So01Director.Ground(p, stuckFrom) < 5f)
            {
                c.Squad.AssignOrder(MoveOrder());
                Write(Now() + "cargo vehicle has not moved for 30 s, new Move order (" + left.ToString("0") + " m to go)");
            }
            stuckFrom = p;
        }

        static bool Living(Car c) { return c.Squad != null && c.Squad.members != null && c.Squad.members.Count > 0; }

        static void Alert()
        {
            if (!alerted)
            {
                if (!cars.Any(c => Living(c) && c.Squad.isAlert) && cars.All(c => c.Vehicle != null && !c.Vehicle.dead)) return;
                alerted = true;
                if (state == So08State.Parked) leaveAt = Mathf.Min(leaveAt, Time.time);
                foreach (var c in cars)
                {
                    if (!Living(c)) continue;
                    if (readyTime != null) readyTime.SetValue(c.Squad, 0f);        // still parked: leave now
                    c.Squad.SetAlert();
                    foreach (var ai in c.Squad.aiMembers)
                    {
                        ai.modifier.maxDetectionDistance = SpecOpsMode.ALERT_DETECTION_DISTANCE;
                        ai.modifier.canSprint = true;
                        ai.modifier.vehicleTopSpeedMultiplier = So08ConvoyModel.AlertSpeed;
                    }
                }
                Write(Now() + "under attack: cargo drives on, escorts attack");
            }
            foreach (var c in cars)
            {
                // Native patrol reaction. A vehicle of the native Roam type would swap an Attack order for its own Roam: it keeps driving.
                if (c.Cargo || !Living(c) || (c.Vehicle != null && c.Vehicle.aiType == Vehicle.AiType.Roam)) continue;
                // The player's squad is a new object after a squad takeover: aim at the current one.
                if (c.Hunting && c.Squad.order != null && c.Squad.order.targetSquad == so.attackerSquad) continue;
                if (so.attackerSquad == null || so.attackerSquad.members.Count == 0) continue;
                c.Hunting = true;
                var o = new Order(Order.OrderType.Attack, null, null, enabled: true);
                o.targetSquad = so.attackerSquad;
                c.Squad.AssignOrder(o);
            }
        }

        // Same rule as native patrols: living, alert crews block a stealth victory (extraction instead).
        public static bool AlertCrew { get { return cars.Any(c => Living(c) && c.Squad.isAlert); } }

        public static string Summary()
        {
            if (cars.Count == 0) return "";
            return "; convoy " + state + ", crew alive " + cars.Sum(c => c.Crew.Count(a => a != null && !a.dead)) + "/" + cars.Sum(c => c.Crew.Count) + (broken ? ", STOPPED after a failure" : "");
        }
    }
}
