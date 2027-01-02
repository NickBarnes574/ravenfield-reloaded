// Rescue a downed pilot (Nick 27 Dec), an optional objective. Rules and texts in SideOpsModel.cs.
//   - An aircraft of your army lies burning somewhere out of sight, its pilot next to it. He is down the way everybody goes
//     down here, so Revive gets him up: hold Use, his own shot, 30% health. Without the revive rule you only have to reach him.
//   - From then on he has a squad of his own and follows you with ordinary Move orders. He never joins yours: the
//     extraction waits for everyone who is in it. He sits down in your vehicle when a seat is free.
//   - The pickup is a landing zone tested the way the insertion tests its own. The army's transport helicopter flies there by the
//     extraction's recipe (Move order, scripted landing), takes him and leaves. If it can't land he is safe at the pickup.
//   - Get into the extraction helicopter with him close by, and he comes home with you.
using System;
using System.Collections.Generic;
using System.Linq;
using Ravenfield.SpecOps;
using UnityEngine;
using M = RavenfieldController.SideOpsModel;

namespace RavenfieldController
{
    internal static class PilotRescue
    {
        static readonly string[] Names = { "Viper", "Comet", "Drifter", "Rook", "Halo" };

        static bool on, broken, contact, gotUp;
        static System.Random rng;
        static PilotState state;
        static string name = "", last = "", waitWhy = "";
        static float due, nextTry, killAt, moveAt, boardAt, nextSeat;
        static Actor pilot; static Squad squad; static GameObject wreck; static ObjectiveEntry entry;
        static Vector3 crash, pickup; static bool canFly, exfilTold;

        static void Log(string s) { So01Director.Write("[" + So01Director.Now() + "] pilot rescue: " + s); }

        public static void Reset()
        {
            if (wreck != null) UnityEngine.Object.Destroy(wreck);
            on = broken = contact = gotUp = canFly = exfilTold = false; rng = null; state = PilotState.Waiting; name = last = waitWhy = "";
            due = nextTry = killAt = moveAt = boardAt = nextSeat = 0f; pilot = null; squad = null; wreck = null; entry = null;
            Flight.Reset();
        }

        public static void Begin(int seed)
        {
            rng = new System.Random(seed ^ 0x5112);
            name = Names[rng.Next(Names.Length)];
            due = M.FirstMin + (float)rng.NextDouble() * (M.FirstMax - M.FirstMin);
            on = true;
        }

        static void Stop(Exception e)
        {
            broken = true;
            Log("FAILED, stopped for this match: " + e);
            Plugin.Log.LogWarning("[SideOps] pilot rescue stopped: " + e.Message);
            try { if (entry != null && state < PilotState.Rescued) SideOps.Finish(entry, "Optional: The rescue is off", false); } catch { }
            try { Flight.Leave(); } catch { }
        }

        // ---------- what other parts ask ----------
        internal static bool Owns(Squad s) { return s != null && s == squad; }                  // AiTactics leaves him alone
        static bool Live { get { return on && !broken && (state == PilotState.Escort || state == PilotState.Boarding) && pilot != null && !pilot.dead; } }

        // The extraction (Pickup.cs): he may still need a seat; he is with you and not in it yet; and who he is.
        internal static bool Open { get { return on && !broken && state < PilotState.Rescued; } }
        internal static bool Coming { get { return Live && state == PilotState.Escort && SideOps.Exfil; } }
        internal static Actor Guest { get { return pilot; } }

        // Your squad leaves him a seat in the vehicle you are in.
        internal static int Seats(Vehicle v)
        {
            if (!Live || state != PilotState.Escort || pilot.IsSeated() || LocalPlayer.actor == null || !LocalPlayer.actor.IsSeated() || LocalPlayer.actor.seat.vehicle != v) return 0;
            return Vector3.Distance(pilot.Position(), v.transform.position) < 60f ? 1 : 0;
        }

        // Revive got him up. True = he is ours, he joins no other squad.
        internal static bool Revived(AiActorController ai)
        {
            if (!on || broken || ai == null || ai.actor != pilot) return false;
            Up();
            return true;
        }

        static void Up()
        {
            var ai = (AiActorController)pilot.controller;
            var old = ai.squad;
            if (old != null && old.members.Contains(ai)) old.DropMember(ai);
            Own();
            pilot.isIgnored = false;
            gotUp = true; moveAt = -999f;
        }

        // A squad of one, without orders of its own.
        static void Own()
        {
            ((AiActorController)pilot.controller).modifier.canJoinPlayerSquad = false;
            float d;
            squad = new Squad(new List<Actor> { pilot }, So02Rewards.Nearest(pilot.Position(), out d), null, null, 0f)
                { allowRequestNewOrders = false, autoAssignNewOrders = false, allowAutoLeaveVehicle = false };
        }

        // ---------- every frame ----------
        public static void Update()
        {
            if (!on || broken) return;
            try
            {
                if (state == PilotState.Waiting) { if (Time.time - SideOps.PlayStart >= due && Time.time >= nextTry) Try(); return; }
                Flight.Update();
                if (state >= PilotState.Rescued) return;
                if (state == PilotState.Down) Lying();
                bool exfil = SideOps.Exfil;
                if (state != PilotState.Down && !pilot.dead) Along(exfil);
                float to = pilot != null ? So01Director.Ground(pilot.Position(), pickup) : 9999f;
                if (to <= M.ArriveReach && Riding()) to = M.ArriveReach + 1f;      // not while driving past
                bool home = Flight.Has(pilot) || exfil && Home();
                Set(M.Next(state, pilot == null || pilot.dead, gotUp, home, canFly, to, Flight.Landed, Flight.Failed), exfil, to);
            }
            catch (Exception e) { Stop(e); }
        }

        static void Set(PilotState now, bool exfil, float to)
        {
            var was = state; state = now;
            var text = M.PilotText(state, name, to, Flight.Up, exfil);
            if (now == was) { if (text != last && entry != null) entry.SetText(text); last = text; return; }
            last = text;
            Log(was + " -> " + now);
            switch (now)
            {
                case PilotState.Escort:
                    entry.SetText(text); entry.SetWorldTarget(pickup + Vector3.up);
                    So04Encounters.Say("p advisor", exfil ? "Good work. Take " + name + " to the extraction with you."
                        : "Good work. " + (canFly ? "Bring " + name + " to the pickup point, we'll send a helicopter." : "We can't land near there. Bring " + name + " back to where you came in."));
                    break;
                case PilotState.Boarding:
                    entry.SetText(text); boardAt = Time.time;
                    break;
                case PilotState.Rescued:
                    SideOps.Finish(entry, text, true);
                    if (Flight.Has(pilot)) Flight.Leave();
                    else if (!exfil && pilot.IsSeated()) ((AiActorController)pilot.controller).LeaveVehicle();
                    if (exfil && !Flight.Has(pilot)) Aboard();
                    if (exfil) break;                                     // no use for a reward any more
                    So04Encounters.Say("p advisor", name + " is safe. The whole wing owes you one.");
                    So02Rewards.Grant("pilot", 1, 1);
                    break;
                case PilotState.Lost:
                    SideOps.Finish(entry, text, false);
                    Flight.Leave();
                    So04Encounters.Say("p eyes", "We lost " + name + ". Nothing more you could do. Carry on.");
                    break;
            }
        }

        // ---------- the crash ----------
        static void Try()
        {
            nextTry = Time.time + M.Retry;
            float t = Time.time - SideOps.PlayStart;
            if (SideOps.Exfil || t > M.GiveUp) { on = false; Log("none, " + (SideOps.Exfil ? "exfil already called" : "no place for the wreck in time (last: " + waitWhy + ")")); return; }
            var flags = ActorManager.instance.spawnPoints.Where(s => s != null && s.isActiveAndEnabled).ToList();
            if (flags.Count == 0) { on = false; return; }
            for (int i = 0; i < 5; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2; float d = 70f + (float)rng.NextDouble() * 160f;
                var p = flags[rng.Next(flags.Count)].transform.position + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * d;
                waitWhy = SideOps.Check(ref p, true, M.WreckRing, 3.5f);
                if (waitWhy == null && Pickup(p)) { Crash(p); return; }
            }
        }

        // Where the helicopter can land, 180 to 420 m away. None: the place you came in from.
        static bool Pickup(Vector3 from)
        {
            uint area = ImInsertion.AreaAt(from);
            var flags = ActorManager.instance.spawnPoints.Where(s => s != null && s.gameObject.activeInHierarchy).Select(s => s.transform.position).ToList();
            var goals = SideOps.So.activeScenarios.Where(s => s != null && s.spawn != null).Select(s => s.spawn.transform.position).ToList();
            var list = (PathfindingManager.instance.helicopterLandingZones ?? new HelicopterLandingZone[0]).Select(z => z.position).ToList();
            for (int i = 0; i < 30; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2; float d = M.PickupMin + (float)rng.NextDouble() * (M.PickupMax - M.PickupMin);
                Vector3 q;
                if (So01Director.SnapWalkable(from + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * d, out q) >= 0f) list.Add(q);
            }
            foreach (var z in list)
            {
                float d = So01Director.Ground(z, from);
                if (d < M.PickupMin || d > M.PickupMax || flags.Any(f => So01Director.Ground(f, z) < M.PickupFlag) || goals.Any(g => So01Director.Ground(g, z) < M.ObjectiveClear)) continue;
                var zone = new ImZone(); var p = z;
                ImInsertion.Measure(zone, ref p, area);
                if (zone.Water || !zone.Walkable || !zone.Flat || !zone.Clear) continue;
                pickup = p; canFly = true;
                return true;
            }
            pickup = SideOps.So.attackerSpawnPosition; canFly = false;
            return true;
        }

        static void Crash(Vector3 p)
        {
            crash = p;
            var prefab = SideOps.AnyAircraft(SideOps.So.attackingTeam, rng);
            wreck = SideOps.Wreck(prefab, p, Quaternion.Euler(8f, (float)rng.NextDouble() * 360f, 14f));
            SideOps.Burn(prefab, wreck.transform, p + Vector3.up * 1.2f);
            // Next to it, on the walkable side.
            float reach = SideOps.Reach(wreck, p) + 2.5f; var at = p; float best = float.MaxValue;
            Physics.SyncTransforms();
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * 2f * Mathf.PI; Vector3 q;
                float gap = So01Director.SnapWalkable(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * reach, out q);
                if (gap < 0f || gap > 3f || gap >= best || Physics.CheckSphere(q + Vector3.up * 1.2f, 0.6f, SideOps.Level, QueryTriggerInteraction.Ignore)) continue;
                best = gap; at = q;
            }
            if (best == float.MaxValue) { UnityEngine.Object.Destroy(wreck); wreck = null; waitWhy = "no room beside the wreck"; return; }
            pilot = ActorManager.instance.CreateAIActor(SideOps.So.attackingTeam);
            pilot.name = name;
            pilot.SpawnAt(at, Quaternion.LookRotation((p - at).ToGround()));
            pilot.isIgnored = true;
            Own();
            ((AiActorController)pilot.controller).OverrideDefaultMovement();
            contact = !Revive.On;
            killAt = Time.time + 0.5f;                                    // he stands for a moment, out of sight, then he is down
            state = PilotState.Down;
            entry = ObjectiveUi.CreateObjective(last = M.PilotText(state, name, 0f, false, false), at + Vector3.up);
            Log(name + " down at " + at.ToString("F0") + " beside a " + prefab.name + ", " + So01Director.Ground(at, LocalPlayer.actor.Position()).ToString("0") + " m from you; pickup " + pickup.ToString("F0")
                + (canFly ? " by helicopter" : " at the insertion, no landing zone") + (contact ? "; reviving is off, reaching him is enough" : ""));
            So04Encounters.Say("p advisor", "One of our aircraft just went down. The pilot, " + name + ", is hurt but alive. If you can spare the time, get to the crash before they do.");
            SideOps.Guard("enemies at the crash", p, M.Of(M.Searchers, SideOps.Density), M.SearchMin, M.SearchMax, rng);
        }

        static void Lying()
        {
            if (killAt > 0f && Time.time >= killAt)
            {
                killAt = 0f;
                if (!contact && !pilot.dead) pilot.Kill(DamageInfo.Default);
                return;
            }
            if (killAt > 0f || gotUp) return;
            if (!contact && Revive.Possible(pilot)) return;
            // The revive rule is off, or it lost him: then being there is enough.
            var me = LocalPlayer.actor;
            if (me == null || me.dead || me.IsSeated()) return;
            var at = pilot.dead ? pilot.CenterPosition() : pilot.Position();
            if (Vector3.Distance(me.Position(), at) > M.ContactReach) return;
            if (pilot.dead) pilot.SpawnAt(me.Position() + me.transform.forward, Quaternion.identity);
            ((AiActorController)pilot.controller).ReleaseDefaultMovementOverride();
            Up();
        }

        // ---------- on the way ----------
        static bool Home()
        {
            var me = LocalPlayer.actor;
            return !pilot.dead && me != null && !me.dead && me.IsSeated() && !LocalPlayer.controller.allowExitVehicle && me.seat.vehicle is Helicopter && me.seat.vehicle.isInvulnerable
                && Vector3.Distance(pilot.Position(), me.Position()) <= M.ExfilReach;
        }

        // In the extraction helicopter, when your squad leaves a seat free.
        static void Aboard()
        {
            var v = LocalPlayer.actor.IsSeated() ? LocalPlayer.actor.seat.vehicle : null;
            if (v == null || LocalPlayer.squad == null || pilot.IsSeated()) return;
            int coming = LocalPlayer.squad.members.Count(m => m != null && m.actor != null && !m.actor.dead && !(m.actor.IsSeated() && m.actor.seat.vehicle == v));
            var free = v.seats.Where(x => x != null && !x.IsOccupied() && !x.IsDriverSeat()).ToList();
            if (free.Count <= coming) return;                             // your squad first
            squad.AssignOrder(null);
            pilot.EnterSeat(free[free.Count - 1], kickOutOccupant: false);
            pilot.isInvulnerable = true;
        }

        static void Along(bool exfil)
        {
            var me = LocalPlayer.actor;
            if (me == null) return;
            var ai = (AiActorController)pilot.controller; float t = Time.time;
            if (exfil && !exfilTold)
            {
                exfilTold = true; Flight.Leave();
                entry.DropWorldTarget();                                  // the extraction has its own marker
            }
            if (pilot.IsSeated())
            {
                var v = pilot.seat.vehicle;
                bool with = state == PilotState.Escort && !me.dead && me.IsSeated() && me.seat.vehicle == v;
                if (!with && !Flight.Is(v) && v.rigidbody != null && v.rigidbody.velocity.magnitude < M.RideSpeed) { ai.LeaveVehicle(); moveAt = -999f; }
                Call(exfil);
                return;
            }
            if (pilot.fallenOver || pilot.parachuteDeployed) return;
            Call(exfil);
            if (state == PilotState.Boarding) { Board(ai, t); return; }
            if (me.dead) return;
            // Your vehicle, not the extraction's: there every seat belongs to your squad first.
            if (me.IsSeated() && t >= nextSeat)
            {
                nextSeat = t + 0.5f;
                var v = me.seat.vehicle;
                if (!v.isInvulnerable && !v.dead && (v.rigidbody == null || v.rigidbody.velocity.magnitude < M.RideSpeed) && Vector3.Distance(pilot.Position(), v.transform.position) < M.RideReach)
                {
                    var seat = v.seats.Where(s => s != null && !s.IsOccupied() && !s.IsDriverSeat()).OrderBy(s => s.HasAnyMountedWeapons() ? 1 : 0).FirstOrDefault();
                    if (seat != null) { squad.AssignOrder(null); ai.CancelPath(); if (pilot.EnterSeat(seat, kickOutOccupant: false)) return; }
                }
            }
            if (M.Follows(So01Director.Ground(pilot.Position(), me.Position()), t - moveAt)) Go(me.Position());
        }

        static bool Riding() { var v = !pilot.dead && pilot.IsSeated() ? pilot.seat.vehicle : null; return v != null && v.rigidbody != null && v.rigidbody.velocity.magnitude >= M.RideSpeed; }

        static void Go(Vector3 p)
        {
            var o = new Order(Order.OrderType.Move, null, null, enabled: true);
            o.SetOverrideTargetPosition(p);
            squad.AssignOrder(o);
            moveAt = Time.time;
        }

        static void Call(bool exfil)
        {
            if (canFly && !exfil && !Flight.Called && So01Director.Ground(pilot.Position(), pickup) <= M.CallReach)
            {
                Flight.Start(pickup);
                So04Encounters.Say("p advisor", Flight.Failed ? "We can't get a helicopter up. Take " + name + " to the pickup point, we'll handle it from there." : "Helicopter inbound for " + name + ". Keep the landing zone quiet.");
            }
        }

        static void Board(AiActorController ai, float t)
        {
            var v = Flight.Vehicle;
            if (v == null) { state = PilotState.Escort; return; }
            float d = So01Director.Ground(pilot.Position(), v.transform.position);
            if (d <= M.BoardReach || t - boardAt > M.BoardSeconds && d <= M.BoardFar)
            {
                squad.AssignOrder(null); ai.CancelPath();
                if (Flight.Take(pilot)) return;
            }
            if (t - moveAt >= 3f) Go(v.transform.position);
        }

        public static string Summary() { return on || state != PilotState.Waiting ? "; pilot rescue " + (broken ? "BROKEN" : state.ToString().ToLowerInvariant()) : ""; }

        // ================================================================ the pickup helicopter
        // The extraction's recipe with one pilot: a Move order to the zone, its scripted landing, and off again.
        static class Flight
        {
            static Vehicle heli; static Actor crew; static Squad sq; static Vector3 zone, dir;
            static float limit, start, landAt, best, bestAt, leftAt;
            static bool low, leaving;
            internal static bool Called, Failed;
            internal static bool Landed { get { return !Failed && !leaving && heli != null && sq != null && sq.hasLandedScriptedLanding; } }
            internal static bool Up { get { return Called && !Failed && !leaving && heli != null; } }
            internal static Vehicle Vehicle { get { return Landed ? heli : null; } }
            internal static bool Is(Vehicle v) { return v != null && v == heli; }
            internal static bool Has(Actor a) { return a != null && !a.dead && a.IsSeated() && Is(a.seat.vehicle); }

            internal static void Reset() { heli = null; crew = null; sq = null; Called = Failed = low = leaving = false; limit = start = landAt = best = bestAt = leftAt = 0f; }

            internal static void Start(Vector3 to)
            {
                Called = true; zone = to;
                try
                {
                    var prefab = ImInsertion.Choose(SideOps.So, 1);
                    // The lowest of twelve ways in.
                    limit = float.MaxValue; Vector3 from = to;
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i / 12f * 2f * Mathf.PI; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var p = to + d * ImInsertionModel.StartDistance; p.y = Floor(p) + 200f;
                        float h = ExfilHelicopter.CalculateFlightAltitudeLimit(p, to);
                        if (h < limit) { limit = h; dir = d; from = p; }
                    }
                    from.y = Mathf.Max(limit, Floor(from) + 40f) + ImInsertionModel.Margin;
                    heli = UnityEngine.Object.Instantiate(prefab, from, Quaternion.LookRotation(-dir)).GetComponent<Vehicle>();
                    heli.isInvulnerable = true; heli.canBeTakenOverByPlayerSquad = false; heli.allowPlayerSeatSwap = false; heli.allowPlayerSeatChange = false;
                    // His ride, not yours: you get in by looking at a seat's collider. (Not isLocked: the game offers to blow up locked vehicles.)
                    foreach (var s in heli.seats) { s.allowUnderwater = true; var c = s.GetComponent<Collider>(); if (c != null) c.enabled = false; }
                    crew = ActorManager.instance.CreateAIActor(SideOps.So.attackingTeam);
                    crew.SpawnAt(from + new Vector3(20f, 0f, 0f), Quaternion.identity);
                    if (!crew.EnterSeat(heli.seats[0], kickOutOccupant: false)) throw new Exception("the crew can't take its seat");
                    crew.isInvulnerable = true; crew.isIgnored = true;
                    var ai = (AiActorController)crew.controller;
                    ai.modifier.canJoinPlayerSquad = false; ai.targetFlightHeight = 80f;
                    sq = new Squad(new List<Actor> { crew }, null, Move(to), heli, 0f) { allowRequestNewOrders = false, allowAutoLeaveVehicle = false };
                    if (heli.rigidbody != null) heli.rigidbody.velocity = -dir * 20f;
                    start = bestAt = Time.time; best = float.MaxValue; landAt = -1f;
                    Log("pickup helicopter " + prefab.name + " on its way, " + ImInsertionModel.StartDistance.ToString("0") + " m out");
                }
                catch (Exception e) { Failed = true; Log("no pickup helicopter: " + e); Remove(); }
            }

            static float Floor(Vector3 p)
            {
                RaycastHit h; p.y = zone.y + 1000f; float w = WaterLevel.GetHeight();
                return Physics.Raycast(p, Vector3.down, out h, 2000f, SideOps.Level) ? Mathf.Max(h.point.y, w) : Mathf.Max(zone.y, w);
            }

            static Order Move(Vector3 p) { var o = new Order(Order.OrderType.Move, null, null, enabled: true); o.SetOverrideTargetPosition(p); return o; }

            internal static bool Take(Actor a)
            {
                var seat = heli.seats.Where(s => s != null && !s.IsOccupied() && !s.IsDriverSeat()).OrderBy(s => s.HasAnyMountedWeapons() ? 1 : 0).FirstOrDefault();
                if (seat == null) { Failed = true; Log("no free seat in the pickup helicopter"); Leave(); return false; }
                if (!a.EnterSeat(seat, kickOutOccupant: false)) return false;
                a.isInvulnerable = true; a.isIgnored = true;
                return true;
            }

            internal static void Leave()
            {
                if (heli == null || leaving) return;
                leaving = true; leftAt = Time.time;
                if (heli.dead || crew == null || crew.dead) return;
                sq.CancelLanding();
                ((AiActorController)crew.controller).targetFlightHeight = 80f;
                sq.AssignOrder(Move(zone + dir * 5000f));
                Log("pickup helicopter leaves");
            }

            static void Remove()
            {
                if (heli != null)
                    foreach (var s in heli.seats) { var a = s != null ? s.occupant : null; if (a != null && a.aiControlled && !a.dead) try { a.KillSilently(); } catch { } }
                try { if (crew != null && !crew.dead) crew.KillSilently(); } catch { }
                if (heli != null) UnityEngine.Object.Destroy(heli.gameObject);
                heli = null; crew = null; sq = null;
            }

            internal static void Update()
            {
                if (heli == null) return;
                float t = Time.time; var pos = heli.transform.position;
                if (leaving)
                {
                    float away = LocalPlayer.actor != null ? So01Director.Ground(pos, LocalPlayer.actor.Position()) : 9999f;
                    if (away > ImInsertionModel.GoneAt || t - leftAt > ImInsertionModel.GoneSeconds && !So04Encounters.Seen(pos) || t - leftAt > ImInsertionModel.GoneAnyway) { Remove(); Log("pickup helicopter gone"); }
                    return;
                }
                if (heli.dead || crew == null || crew.dead || !crew.IsSeated()) { Failed = true; Log("pickup helicopter or its crew lost"); Leave(); return; }
                var rb = heli.rigidbody; var vel = rb != null ? rb.velocity : Vector3.zero;
                if (heli.transform.up.y < 0f)
                {
                    heli.transform.rotation = SMath.LookRotationRespectUp(heli.transform.forward, Vector3.up);
                    heli.transform.position = pos + new Vector3(0f, 10f, 0f);
                    if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                }
                if (sq.hasLandedScriptedLanding) return;                  // it waits for him
                if (!low && pos.y < limit) { pos.y = limit; heli.transform.position = pos; vel.y = 0f; if (rb != null) rb.velocity = vel; }
                float flat = So01Director.Ground(pos, zone), ahead = So01Director.Ground(pos + vel * ImInsertionModel.LookAhead, zone);
                if (flat < best - ImInsertionModel.StuckMetres) { best = flat; bestAt = t; }
                if (!low && ahead < ImInsertionModel.Approach) { low = true; ((AiActorController)crew.controller).targetFlightHeight = 40f; }
                if (landAt < 0f && ahead < ImInsertionModel.Land) { landAt = t - start; sq.LandAtPosition(zone); }
                var why = ImInsertionModel.GiveUp(t - start, landAt, t - bestAt);
                if (why == null) return;
                Failed = true; Log("pickup helicopter turns back: " + why);
                So04Encounters.Say("p advisor", "The helicopter can't get down there. Take " + name + " to the pickup point and leave him under cover, we'll fetch him later.");
                Leave();
            }
        }
    }
}
