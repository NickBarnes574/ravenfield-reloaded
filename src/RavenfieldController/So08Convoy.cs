// SO-08 enemy convoy (Nick 25 Dec): runtime, single player, Mission = Enhanced only. Rules and texts are in
// So08ConvoyModel.cs (tested). Logs go to the same BepInEx/so01/enhanced-*.txt file.
//
// Native pieces only:
//   - route: a loop past the flags a car can reach; every leg is the game's own car path (So08Road.cs).
//   - vehicles: the defending army's own jeep / armed jeep / APC slots, crewed like the native helicopter patrol
//     (CreateAIActor, SpawnAt, EnterSeat). One native Squad per vehicle: escort in front, cargo, second escort behind.
//   - driving: a native Move order per leg, one behind the other, held back by the Squad's own ready time while parked;
//     quiet crews drive at the native 4 m/s patrol speed. After the last stop it starts the loop again.
//   - under attack: the cargo drives on faster and skips its halts; escorts get the native patrol reaction (Attack order
//     on the player's squad). Nobody seen for CalmSeconds: escorts rejoin and everyone calms down.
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
        static int run;                                  // a new match stops the old loop search
        static readonly List<Car> cars = new List<Car>();
        static List<So08Stop> stops = new List<So08Stop>();
        static List<List<float[]>> legs = new List<List<float[]>>();   // legs[i] = road from stop i to the next one
        static int leg, laps, stuck;
        static float haltUntil, lastContact;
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
            waitKind = ""; planning = false; so = null; set = null; on = broken = alerted = false; cars.Clear(); entry = null;
            stops = new List<So08Stop>(); legs = new List<List<float[]>>(); leg = laps = stuck = 0; haltUntil = lastContact = 0f;
            state = So08State.Parked; last = cargoName = ""; playStart = -1f; nextTry = leaveAt = nextStuckCheck = 0f;
        }

        public static void Begin(SpecOpsMode mode, So01Settings s, List<So01Flag> flags, List<So01Loop> loops, List<List<Vector3>> loopPaths, int seed, bool tiny, bool coop)
        {
            var why = So08ConvoyModel.Problem(s, tiny, coop);
            if (why != null) { Write("Convoy (SO-08): none, " + why); return; }
            try
            {
                so = mode; set = s; rng = new System.Random(seed ^ 0x5038);
                float chance = So08ConvoyModel.Chance(s.Density, Chance != null ? Chance() : 1f);
                if (rng.NextDouble() >= chance) { Write("Convoy (SO-08): none this mission (chance " + (chance * 100f).ToString("0") + "%)"); return; }
                var spawns = ActorManager.instance.spawnPoints;
                var found = new List<So08Stop>();
                var skipped = new List<string>();
                foreach (var f in flags)
                {
                    if (f.Index < 0 || f.Index >= spawns.Length || spawns[f.Index] == null) continue;
                    var p = spawns[f.Index].transform.position;
                    Vector3 q; uint area;
                    bool any = So08Road.Snap(p, out q, out area);
                    var no = So08ConvoyModel.StopProblem(f, any ? So01Director.Ground(p, q) : -1f, any ? q.y - p.y : 0f);
                    if (no != null) { skipped.Add(f.Name + " (" + no + ")"); continue; }
                    found.Add(new So08Stop { Name = f.Name, Pos = F(q), Area = area, Start = So08ConvoyModel.CanStart(f) });
                }
                Write("Convoy (SO-08): " + found.Count + " flag(s) a car can reach" + (skipped.Count > 0 ? ", skipped " + string.Join(", ", skipped.ToArray()) : ""));
                var tries = new List<List<So08Stop>> { So08ConvoyModel.Loop(found, rng) };
                for (int i = 0; i < loops.Count && i < loopPaths.Count; i++) if (loops[i].Type == "Car") tries.Add(So08ConvoyModel.Loop(Native(loopPaths[i]), rng));
                planning = true;
                Plugin.Instance.StartCoroutine(FindLoop(tries.Where(x => x.Count >= 2).ToList(), run));
            }
            catch (Exception e) { Stop("setup", e); }
        }

        // The game's own car patrol loop as stops, each named after the nearest flag.
        static List<So08Stop> Native(List<Vector3> loop)
        {
            var r = new List<So08Stop>();
            var spawns = ActorManager.instance.spawnPoints.Where(sp => sp != null).ToList();
            foreach (var p in loop)
            {
                Vector3 q; uint area;
                if (spawns.Count == 0 || !So08Road.Snap(p, out q, out area) || So01Director.Ground(p, q) > So08ConvoyModel.SnapMax) continue;
                float ins = So01Director.Ground(q, so.attackerSpawnPosition);
                if (ins < So08ConvoyModel.StopInsertion) continue;
                r.Add(new So08Stop { Name = spawns.OrderBy(sp => So01Director.Ground(sp.transform.position, q)).First().shortName, Pos = F(q), Area = area, Start = ins >= So08ConvoyModel.StartInsertion });
            }
            return r;
        }

        // One native car path per leg. A stop without a usable road is left out and the loop closes around it.
        static IEnumerator FindLoop(List<List<So08Stop>> tries, int mine)
        {
            foreach (var plan in tries)
            {
                var l = plan.ToList();
                var known = new Dictionary<string, List<float[]>>();
                var got = new List<List<float[]>>();
                while (l.Count >= 2 && got.Count < l.Count)
                {
                    int i = got.Count;
                    var a = l[i]; var b = l[(i + 1) % l.Count];
                    string key = plan.IndexOf(a) + ">" + plan.IndexOf(b);
                    List<float[]> road;
                    if (!known.TryGetValue(key, out road))
                    {
                        var ask = So08Road.Ask(V(a.Pos), V(b.Pos), a.Area);
                        float t = Time.realtimeSinceStartup;
                        while (ask != null && !ask.Done && Time.realtimeSinceStartup - t < 10f) { yield return null; if (mine != run) { ask.Drop(); yield break; } }
                        var p = ask != null ? ask.Take() : null;
                        road = p != null ? p.Select(F).ToList() : null;
                        known[key] = road;
                    }
                    var why = So08ConvoyModel.LegProblem(road);
                    if (why == null) { got.Add(road); continue; }
                    // Closing the loop failed: leave out the last stop, never the start.
                    var drop = i + 1 < l.Count ? b : a;
                    Write("  convoy loop: " + a.Name + " -> " + b.Name + ": " + why + ", leaving out " + drop.Name);
                    if (drop == l[0]) break;
                    l.Remove(drop); got.Clear();
                }
                float length = got.Sum(x => So08ConvoyModel.Length(x));
                if (l.Count < 2 || got.Count < l.Count || length < So08ConvoyModel.LoopMin) continue;
                stops = l; legs = got; on = true; planning = false;
                Write("Convoy (SO-08): loop " + string.Join(" -> ", l.Select(x => x.Name).ToArray()) + " -> back, " + length.ToString("0") + " m by road" + (plan == tries[0] ? "" : " (alternative loop)"));
                yield break;
            }
            planning = false;
            Write("Convoy (SO-08): none, no loop a car can drive on this map");
        }

        static void Stop(string what, Exception e)
        {
            broken = true; planning = false;
            Write(Now() + "FAILED in " + what + ", stopped for this match: " + e);
            Plugin.Log.LogWarning("[SO08] " + what + " failed, convoy stopped: " + e.Message);
            // An objective nobody updates any more must not stay open. Not Remove(): the game keeps removed entries in its
            // list and its next SortEntries would fail on them.
            try { if (entry != null && !entry.isCompleted && !entry.isFailed) { entry.SetText("Optional: The convoy is gone"); entry.SetFailed(); entry.DropWorldTarget(); } } catch { }
            entry = null;
        }

        // Planned for this mission (or its road still being looked for), but not on the map yet.
        public static bool Coming { get { return (on || planning) && !broken && so != null && cars.Count == 0; } }

        // Each new reason once: it used to write the same line every 20 s.
        static void Wait(string kind, string text) { if (waitKind == kind) return; waitKind = kind; Write(Now() + "waiting, " + text); }
        static string waitKind = "";
        static bool planning;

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
                Alert(t);
            }
            catch (Exception e) { Stop("update", e); }
        }

        static void Try(float t)
        {
            nextTry = t + So08ConvoyModel.Retry;
            if (So01Director.Bool(so, "exfiltrationSpawned") || t - playStart > So08ConvoyModel.GiveUp) { on = false; Write(Now() + "none, " + (t - playStart > So08ConvoyModel.GiveUp ? "no room or no clear start in time" : "exfil already called")); return; }
            int alive = So01Director.DefendersCounted(so.defendingTeam), cap = So01ProbeModel.CapSingle;
            int want = So08ConvoyModel.Escorts[set.Density];
            int escorts = So08ConvoyModel.EscortsThatFit(want, alive, cap);
            // Wait for at least one escort during the first minute, then go with the cargo vehicle alone.
            if (escorts < 0 || (escorts == 0 && t - playStart < So08ConvoyModel.EscortWait)) { Wait("room", alive + " defenders alive of " + cap); return; }
            if (So04Encounters.Seen(V(legs[0][0]))) { Wait("seen", "the start is in the player's sight"); return; }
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
                    var v = info.prefab != null ? OwnVehicles.Ours(info.prefab, so.defendingTeam).GetComponent<Vehicle>() : null;      // our own car instead of the game's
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
            float along = 4f, end = Mathf.Min(120f, So08ConvoyModel.Length(legs[0]) - 4f);
            for (int i = order.Count - 1; i >= 0; i--)
            {
                bool ok = false;
                for (; along < end && !ok; along += ok ? So08ConvoyModel.VehicleGap : 4f) ok = Spot(legs[0], prefabs[order[i]], along, out pos[i], out rot[i]);
                if (!ok) { Wait("road", "the road at " + stops[0].Name + " is blocked"); return; }
            }

            float wait = So08ConvoyModel.ParkedMin + (float)rng.NextDouble() * (So08ConvoyModel.ParkedMax - So08ConvoyModel.ParkedMin);
            var made = new List<Car>();
            try
            {
                for (int i = 0; i < order.Count; i++)
                {
                    var c = new Car { Cargo = i == cargoAt, Name = So02SideModel.CleanName(facts[order[i]].Name) };
                    made.Add(c);
                    Build(c, prefabs[order[i]], pos[i], rot[i], wait, i);
                }
                cargoName = So08ConvoyModel.Cargoes[rng.Next(So08ConvoyModel.Cargoes.Length)];
                last = So08ConvoyModel.Text(So08State.Parked, stops[0].Name, wait, 0f, false);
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
            Write(Now() + "created at " + stops[0].Name + ": " + string.Join(", ", made.Select(c => (c.Cargo ? "CARGO " : "escort ") + c.Name + " (" + c.Crew.Count + " crew)").ToArray())
                + ", cargo " + cargoName + ", leaves in " + wait.ToString("0") + " s. Defenders alive " + So01Director.DefendersAlive(so.defendingTeam));
            So04Encounters.Say("p advisor", "Enemy convoy forming up at " + stops[0].Name + ", carrying " + cargoName + ". It moves out in about two minutes and circles the area. Take it out if you get the chance.");
        }

        static bool Spot(List<float[]> road, Vehicle prefab, float along, out Vector3 pos, out Quaternion rot)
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

        static void Build(Car c, Vehicle prefab, Vector3 pos, Quaternion rot, float wait, int place)
        {
            c.Vehicle = UnityEngine.Object.Instantiate(prefab.gameObject, pos, rot).GetComponent<Vehicle>();
            // Driver first, then armed seats, then the rest.
            var seats = Enumerable.Range(0, c.Vehicle.seats.Count).OrderBy(i => i == 0 ? 0 : c.Vehicle.seats[i].HasAnyMountedWeapons() ? 1 : 2)
                .Take(c.Cargo ? So08ConvoyModel.CargoCrew : So08ConvoyModel.EscortCrew).ToList();
            foreach (int i in seats)
            {
                var a = ActorManager.instance.CreateAIActor(so.defendingTeam);
                c.Crew.Add(a);
                a.SpawnAt(pos, rot);
                if (!a.EnterSeat(c.Vehicle.seats[i], kickOutOccupant: false)) throw new Exception("crew could not take seat " + i + " of " + c.Name);
            }
            c.Squad = new Squad(c.Crew, null, MoveOrder(place), c.Vehicle, wait);   // not Ready() until the convoy leaves
            c.Squad.allowRequestNewOrders = false;
            c.Squad.autoAssignNewOrders = false;
            c.Squad.allowAutoLeaveVehicle = false;
            c.Squad.autoDropTransportedPassengers = false;
            Quiet(c);
        }

        // Unaware crew: native patrol speed and the native slow detection.
        static void Quiet(Car c)
        {
            bool night = GameManager.GameParameters().nightMode;
            foreach (var ai in c.Squad.aiMembers)
            {
                ai.ActivateSlowTargetDetection(night ? SpecOpsMode.DETECTION_RATE_NIGHT : SpecOpsMode.DETECTION_RATE_DAY);
                ai.modifier.maxDetectionDistance = night ? SpecOpsMode.DETECTION_DISTANCE_NIGHT : SpecOpsMode.DETECTION_DISTANCE_DAY;
                ai.modifier.canSprint = false;
                ai.modifier.vehicleTopSpeedMultiplier = 1f;
            }
            c.Squad.SetNotAlert(limitSpeed: true);
        }

        // To the end of the current leg; each vehicle stops behind the one in front of it.
        static Order MoveOrder(int place)
        {
            float[] p, d;
            var road = legs[leg];
            So08ConvoyModel.At(road, Mathf.Max(0f, So08ConvoyModel.Length(road) - place * So08ConvoyModel.VehicleGap), out p, out d);
            var o = new Order(Order.OrderType.Move, null, null, enabled: true);
            o.SetOverrideTargetPosition(V(p));
            return o;
        }

        static void Drive()
        {
            int place = 0;
            foreach (var c in cars) if (Living(c) && !c.Hunting) c.Squad.AssignOrder(MoveOrder(place++));
        }

        static So08Stop Target { get { return stops[(leg + 1) % stops.Count]; } }

        static void NextLeg(float t)
        {
            leg = (leg + 1) % legs.Count;
            if (leg == 0) { laps++; Write(Now() + "finished lap " + laps); }
            stuck = 0; nextStuckCheck = t + 30f;
            Drive();
        }

        static void Track(float t)
        {
            var c = cars.First(x => x.Cargo);
            bool gone = c.Vehicle == null || c.Vehicle.dead;
            bool ours = !gone && c.Vehicle.seats.Any(s => s != null && s.occupant != null && !s.occupant.dead && s.occupant.team == so.attackingTeam);
            bool crew = c.CrewAlive, departed = t >= leaveAt;
            var was = state;
            bool passed;
            state = So08ConvoyModel.Next(state, gone, ours, crew, departed, gone ? float.MaxValue : So01Director.Ground(c.Vehicle.transform.position, V(Target.Pos)),
                So08ConvoyModel.HaltsAt((leg + 1) % stops.Count, stops.Count), alerted || (was == So08State.Halted && t >= haltUntil), out passed);
            if (passed) NextLeg(t);
            float left = gone ? 0f : So08ConvoyModel.Remaining(legs[leg], F(c.Vehicle.transform.position));
            var text = So08ConvoyModel.Text(state, state == So08State.Parked ? stops[0].Name : Target.Name, leaveAt - t, left, !crew);
            if (text != last) { last = text; entry.SetText(text); }
            if (state == was) { if (state == So08State.Moving) Stuck(c, t, crew, left); return; }
            if (state >= So08State.Destroyed) entry.DropWorldTarget();   // the vehicle it points at may be removed
            switch (state)
            {
                case So08State.Halted:
                    haltUntil = t + So08ConvoyModel.HaltSeconds;
                    Write(Now() + "halted at " + Target.Name + " for " + So08ConvoyModel.HaltSeconds + " s");
                    break;
                case So08State.Moving:
                    if (!gone) stuckFrom = c.Vehicle.transform.position;
                    nextStuckCheck = t + 30f;
                    Write(Now() + (was == So08State.Parked ? "left " + stops[0].Name : "drives on") + ", next " + Target.Name + (alerted ? " (under attack)" : ""));
                    if (was == So08State.Parked) So04Encounters.Say("p eyes", "The convoy is moving, heading for " + Target.Name + ".");
                    break;
                case So08State.Destroyed:
                case So08State.Captured:
                    entry.SetCompleted();
                    Write(Now() + "COMPLETED, cargo " + (state == So08State.Captured ? "captured" : "destroyed") + " on lap " + (laps + 1) + (alerted ? "" : " (the convoy was not alerted)"));
                    So04Encounters.Say("p advisor", state == So08State.Captured ? "You have their cargo. Good work." : "Convoy destroyed. That cargo isn't going anywhere.");
                    So02Rewards.Bind(so);
                    So02Rewards.Grant("convoy", 1, 1);
                    break;
            }
        }

        // The native AI reverses out by itself; a fresh order helps when it gave up on its path. Still there a check
        // later: that road is blocked, so it heads for the next stop instead.
        static void Stuck(Car c, float t, bool crew, float left)
        {
            if (t < nextStuckCheck) return;
            nextStuckCheck = t + 30f;
            var p = c.Vehicle.transform.position;
            if (!crew || !Living(c) || So01Director.Ground(p, stuckFrom) >= 5f) { stuckFrom = p; stuck = 0; return; }
            stuckFrom = p;
            string note = "cargo vehicle has not moved for 30 s (" + left.ToString("0") + " m from " + Target.Name + "): ";
            if (++stuck < 2) { Drive(); Write(Now() + note + "new Move orders"); }
            else if (Free(left)) { stuck = 0; Drive(); Write(Now() + note + "put back on the road " + So08ConvoyModel.FreeAhead + " m farther on, out of sight"); }
            else { NextLeg(t); Write(Now() + note + "skipping to " + Target.Name); }
        }

        static bool Free(float left)
        {
            var me = LocalPlayer.actor;
            var moving = cars.Where(c => Living(c) && !c.Hunting && c.Vehicle != null && !c.Vehicle.dead).ToList();
            if (me == null || moving.Count == 0) return false;
            float near = moving.Min(c => So01Director.Ground(c.Vehicle.transform.position, me.Position()));
            if (!So08ConvoyModel.CanFree(near, moving.Any(c => So04Encounters.Seen(c.Vehicle.transform.position)), left, moving.Count)) return false;
            // The first vehicle farthest ahead. All spots first, then all moves.
            var road = legs[leg];
            float along = So08ConvoyModel.Length(road) - left + So08ConvoyModel.FreeAhead, end = So08ConvoyModel.Length(road) - So08ConvoyModel.ArriveRadius;
            var pos = new Vector3[moving.Count]; var rot = new Quaternion[moving.Count];
            for (int i = moving.Count - 1; i >= 0; i--)
            {
                bool ok = false;
                for (; along < end && !ok; along += ok ? So08ConvoyModel.VehicleGap : 4f) ok = Spot(road, moving[i].Vehicle, along, out pos[i], out rot[i]) && So01Director.Ground(pos[i], me.Position()) > So08ConvoyModel.FreeClear && !So04Encounters.Seen(pos[i]);
                if (!ok) return false;
            }
            for (int i = 0; i < moving.Count; i++)
            {
                var v = moving[i].Vehicle;
                v.transform.SetPositionAndRotation(pos[i], rot[i]);
                if (v.rigidbody == null) continue;
                v.rigidbody.position = pos[i]; v.rigidbody.rotation = rot[i]; v.rigidbody.velocity = Vector3.zero; v.rigidbody.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
            stuckFrom = cars.First(c => c.Cargo).Vehicle.transform.position;
            return true;
        }

        static bool Living(Car c) { return c.Squad != null && c.Squad.members != null && c.Squad.members.Count > 0; }

        static void Alert(float t)
        {
            if (!alerted)
            {
                if (!cars.Any(c => Living(c) && c.Squad.isAlert)) return;
                alerted = true;
                lastContact = t;
                if (state == So08State.Parked) leaveAt = Mathf.Min(leaveAt, t);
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
            if (cars.Any(c => Living(c) && (c.Squad.AnyMemberHasSpottedTarget() || c.Squad.IsTakingFire()))) lastContact = t;
            if (t - lastContact >= So08ConvoyModel.CalmSeconds)
            {
                alerted = false;
                foreach (var c in cars) { c.Hunting = false; if (Living(c)) Quiet(c); }
                Drive();
                Write(Now() + "nobody seen for " + So08ConvoyModel.CalmSeconds + " s: escorts rejoin, back to the loop");
                return;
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
            return "; convoy " + state + " (laps " + laps + "), crew alive " + cars.Sum(c => c.Crew.Count(a => a != null && !a.dead)) + "/" + cars.Sum(c => c.Crew.Count) + (broken ? ", STOPPED after a failure" : "");
        }
    }
}
