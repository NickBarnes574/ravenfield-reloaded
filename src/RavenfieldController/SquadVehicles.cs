// The squad and vehicles (Nick, 27 Dec). You get in: they get in too, and those without a seat take another vehicle nearby and
// follow. You get out: everybody gets out. And the Vehicles sub-wheel: nearby vehicles, who gets in or out, no aiming.
//   - The game does the walking, the seat and the driving (GotoAndEnterVehicle; an AI driver follows you). This decides
//     who goes where, because the game counts seats loosely and lets a mate who finds a vehicle full leave your squad.
//   - Soldiers with a post of their own (SquadTactics) or a job in hand (SquadRoles, Revive, Minefields) are left alone.
//   - Whoever you put in a vehicle yourself stays in it when you get out of another one.
//   - Battle and Spec Ops, single player; in co-op the game's own rules stay. Rules and words in SquadVehiclesModel.cs.
// Logs "[Vehicles]".
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.SquadVehiclesModel;

namespace RavenfieldController
{
    internal static class SquadVehicles
    {
        class Ride { public Vehicle V; public bool Ordered; public float Best = float.MaxValue, BestAt, Again; }

        static readonly Dictionary<AiActorController, Ride> rides = new Dictionary<AiActorController, Ride>();
        static readonly HashSet<AiActorController> stayOut = new HashSet<AiActorController>();    // told to get out while you stay in
        static readonly HashSet<AiActorController> leaving = new HashSet<AiActorController>();    // get out as soon as it stops
        static readonly HashSet<Vehicle> claimed = new HashSet<Vehicle>();
        static Vehicle mine; static Squad squad; static float next, nextFill; static bool failed, entering;

        static bool On { get { return !failed && LocalPlayer.controller != null && LocalPlayer.actor != null && !(CoopBridge.Present && CoopBridge.Active); } }
        static void Log(string s) { Plugin.Log.LogInfo("[Vehicles] " + s); }

        // ================================================================ facts
        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
        static float Speed(Vehicle v) { return v.rigidbody != null ? v.rigidbody.velocity.magnitude : 0f; }
        static bool Usable(Vehicle v) { return v != null && !v.dead && !v.burning && v.gameObject.activeInHierarchy; }
        static AiActorController Ai(Actor a) { return a != null ? a.controller as AiActorController : null; }
        // Many guns that stand still aren't marked as turrets by their makers; the camera settings know them.
        static SpawnKind Kind(Vehicle v) { return VehicleSpawnModel.KindOf(v.isTurret || CameraSettings.CategoryOf(v) == VehCategory.Emplacement, v is Helicopter, v is Airplane, v.IsWatercraft(), v.IsAmphibious()); }
        static Vehicle SeatedIn(Actor a) { return a.IsSeated() ? a.seat.vehicle : null; }

        // He has something else to do: a post, a job, or he can't walk.
        static bool Taken(AiActorController ai)
        {
            var a = ai.actor;
            return SquadTactics.PostOf(a) != null || SquadRoles.Busy(ai) || a.fallenOver || a.parachuteDeployed || ai.IsFollowingScriptedPath();
        }

        static bool Mate(AiActorController ai) { return ai != null && ai.actor != null && !ai.actor.dead && ai.squad != null && ai.squad == LocalPlayer.squad; }

        // In it or on his way to it.
        static bool With(AiActorController ai, Vehicle v) { return SeatedIn(ai.actor) == v || ai.IsEnteringVehicle() && ai.targetVehicle == v; }
        public static int Riders(Vehicle v) { return v == null ? 0 : SquadTactics.Mates().Count(a => With(Ai(a), v)); }

        // The vehicle most of them are in, for the tactical map's panel.
        public static Vehicle Theirs { get { return SquadTactics.Mates().Select(SeatedIn).Where(v => v != null).GroupBy(v => v).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(); } }

        static int Free(Vehicle v)
        {
            return Mathf.Max(0, v.EmptySeats() - SquadTactics.Mates().Count(a => !a.IsSeated() && With(Ai(a), v)));
        }

        // Could your people use it at all: no enemies or strangers in it, on its wheels, and not the one a side objective is about.
        static bool Offer(Vehicle v)
        {
            if (!Usable(v) || v.isLocked || Kind(v) == SpawnKind.Turret) return false;
            if (v.claimingSquad != null && v.claimingSquad != LocalPlayer.squad) return false;
            foreach (var s in v.seats)
            {
                var o = s != null && s.IsOccupied() ? s.occupant : null;
                if (o != null && o != LocalPlayer.actor && !Mate(Ai(o))) return false;
            }
            return v.transform.up.y > 0.4f;
        }

        static bool Afloat(Vehicle v) { return v.IsWatercraft() || v.IsAmphibious() || !WaterLevel.IsInWater(v.transform.position + Vector3.up * 0.5f); }

        // Other vehicles that can go where yours goes.
        static List<Vehicle> Others(Vehicle v)
        {
            var kind = Kind(v);
            return ActorManager.instance.vehicles.Where(o => o != v && Offer(o) && !So02Side.Wanted(o) && !o.stuck && Afloat(o) && Speed(o) < M.TooFast
                && Flat(o.transform.position, v.transform.position) < M.Reach * 1.5f && M.Suits(kind, Kind(o), o.IsAmphibious())).ToList();
        }

        // ================================================================ getting in
        static void Send(AiActorController ai, Vehicle v, bool ordered)
        {
            var a = ai.actor;
            leaving.Remove(ai); stayOut.Remove(ai);
            if (ordered)
            {
                if (SquadTactics.PostOf(a) != null) SquadTactics.Recall(a);
                SquadRoles.StopErrands(a, "vehicle order");
                SquadSwitch.DropHold(ai);
                ai.ReleaseDefaultMovementOverride();
            }
            rides[ai] = new Ride { V = v, Ordered = ordered, BestAt = Time.time, Again = Time.time + 2f };
            Claim(v);
            if (With(ai, v)) return;
            ai.LeaveCover();
            ai.GotoAndEnterVehicle(v, true);
        }

        // The game throws a seated mate out of a vehicle his squad has no claim on.
        static void Claim(Vehicle v)
        {
            if (v.claimingSquad == null) v.SquadClaim(LocalPlayer.squad);
            if (v.claimingSquad == LocalPlayer.squad) claimed.Add(v);
        }

        // Fills v with these soldiers, and other vehicles with the rest. Returns how many go to v, to others, and nowhere.
        static int[] Fill(Vehicle v, List<AiActorController> who, bool ordered, out string second)
        {
            var all = new List<Vehicle> { v }; all.AddRange(Others(v));
            var free = all.Select(Free).ToList();
            if (Speed(v) > M.TooFast) free[0] = 0;
            var to = M.Assign(who.Select(ai => all.Select(o => Flat(ai.actor.Position(), o.transform.position)).ToArray()).ToList(), free);
            var n = new int[3]; second = "another vehicle";
            for (int i = 0; i < who.Count; i++)
            {
                if (to[i] < 0) { n[2]++; continue; }
                if (to[i] > 0 && n[1]++ == 0) second = "the " + Tactical.VehicleName(all[to[i]]);
                if (to[i] == 0) n[0]++;
                Send(who[i], all[to[i]], ordered);
            }
            if (n[0] + n[1] > 0) Log(n[0] + " to " + Tactical.VehicleName(v) + ", " + n[1] + " to " + second + ", " + n[2] + " without a seat" + (ordered ? " (ordered)" : ""));
            return n;
        }

        // Everybody in, your word: also those with a post or a job.
        public static bool BoardAll(Vehicle v)
        {
            if (!On || !Usable(v)) return false;
            ControlHints.Used(Hint.Vehicles);
            var who = SquadTactics.Mates().Select(Ai).Where(ai => ai != null && !With(ai, v) && !SquadRoles.StandsStill(ai) && !ai.actor.fallenOver && !ai.actor.parachuteDeployed).ToList();
            if (who.Count == 0) return Riders(v) > 0;
            if (v == SeatedIn(LocalPlayer.actor)) LocalPlayer.squad.Regroup();      // so that whoever takes another one follows you
            string second;
            var n = Fill(v, who, true, out second);
            if (v == mine) foreach (var ai in who) { Ride r; if (rides.TryGetValue(ai, out r)) r.Ordered = false; }      // coming along with you: out when you get out
            Toast.Show(M.EnterToast(n[0], n[1], second, n[2]), 3f);
            return n[0] > 0;
        }

        // You sat down in v.
        static void Entered(Vehicle v)
        {
            stayOut.Clear(); leaving.Clear();
            var who = Loose();
            var sq = LocalPlayer.squad;
            if (who.Count == 0) return;
            if (!M.ComesAlong(sq.isFollowingLeader, who.Select(ai => Flat(ai.actor.Position(), v.transform.position)).ToList())) { Log("the squad keeps its order"); return; }
            sq.Regroup();
            who = who.Where(ai => !With(ai, v)).ToList();
            string second;
            var n = Fill(v, who, false, out second);
            var say = M.EnterToast(n[0], n[1], second, n[2]);
            if (say != null) Toast.Show(say, 3f);
        }

        // Nothing holds them: no post, no job, no vehicle you put them in.
        static List<AiActorController> Loose()
        {
            return SquadTactics.Mates().Select(Ai).Where(ai =>
            {
                Ride r;
                return ai != null && !Taken(ai) && !stayOut.Contains(ai) && !leaving.Contains(ai) && !(rides.TryGetValue(ai, out r) && r.Ordered);
            }).ToList();
        }

        // ================================================================ getting out
        static void Out(AiActorController ai, bool now)
        {
            rides.Remove(ai);
            var v = SeatedIn(ai.actor);
            if (v != null && !now && Speed(v) > M.TooFast) { leaving.Add(ai); return; }
            leaving.Remove(ai);
            if (v != null || ai.IsEnteringVehicle()) ai.LeaveVehicle(true);
        }

        // Everybody out, your word.
        public static bool LeaveAll()
        {
            ControlHints.Used(Hint.Vehicles);
            int n = 0;
            foreach (var ai in SquadTactics.Mates().Select(Ai)) if (ai != null && Sits(ai)) { Out(ai, false); stayOut.Add(ai); n++; }
            Dropped();
            if (n > 0) Log(n + " told to get out");
            return n > 0;
        }
        static bool LeaveOne(Vehicle v)
        {
            int n = 0;
            foreach (var ai in SquadTactics.Mates().Select(Ai)) if (ai != null && With(ai, v)) { Out(ai, false); stayOut.Add(ai); n++; }
            Dropped();
            if (n > 0) Log(n + " told to get out of " + Tactical.VehicleName(v));
            return n > 0;
        }
        static bool Sits(AiActorController ai) { return ai.actor.IsSeated() || ai.IsEnteringVehicle(); }

        // You got out of v.
        static void Exited(Vehicle v)
        {
            mine = null;
            int n = 0;
            foreach (var ai in SquadTactics.Mates().Select(Ai))
            {
                if (ai == null || !Sits(ai) || SquadTactics.PostOf(ai.actor) != null || SquadRoles.Busy(ai)) continue;
                Ride r; bool own = With(ai, v);
                if (!M.GetsOut(own, rides.TryGetValue(ai, out r) && r.Ordered)) continue;
                Out(ai, own); n++;
            }
            stayOut.Clear();
            Dropped();
            if (SquadOrders.Kind == OrderKind.Board) SquadOrders.Set(OrderKind.None, Vector3.zero, "");
            if (n > 0) Log("you got out, " + n + " with you");
        }

        // Vehicles nobody of yours uses any more are free for others again.
        static void Dropped()
        {
            foreach (var v in claimed.ToList())
            {
                if (v != null && !v.dead && (v == mine || Riders(v) > 0)) continue;
                claimed.Remove(v);
                if (v != null && v.claimingSquad != null && v.claimingSquad == LocalPlayer.squad) v.DropSquadClaim();
            }
        }

        // ================================================================ twice a second (Plugin.Update)
        public static void Tick()
        {
            if (Time.time < next) return;
            next = Time.time + 0.5f;
            if (!On || GameManager.instance == null || !GameManager.instance.ingame) { Reset(); return; }
            try { Step(); } catch (Exception e) { failed = true; Reset(); Plugin.Log.LogWarning("[Vehicles] off, the game's own rules apply: " + e); }
        }

        static void Reset() { if (squad == null && rides.Count == 0) return; rides.Clear(); stayOut.Clear(); leaving.Clear(); claimed.Clear(); mine = null; squad = null; }

        static void Step()
        {
            var me = LocalPlayer.actor; var sq = LocalPlayer.squad;
            if (sq != squad) { Reset(); squad = sq; }
            if (sq == null || me.dead || ImInsertion.Riding) return;

            foreach (var ai in leaving.ToList())
            {
                if (!Mate(ai) || !Sits(ai)) { leaving.Remove(ai); continue; }
                Out(ai, false);
            }
            foreach (var x in rides.ToList()) Check(x.Key, x.Value);

            var v = me.IsSeated() ? me.seat.vehicle : null;
            if (v != null && (v.dead || Kind(v) == SpawnKind.Turret)) v = null;
            if (v != mine)
            {
                mine = v; nextFill = Time.time + 3f;
                if (v != null) Entered(v);
            }
            else if (v != null && sq.isFollowingLeader && Time.time >= nextFill)
            {
                // Someone finished his job, got left behind, or found it full.
                nextFill = Time.time + 3f;
                string second;
                var who = Loose().Where(ai => !Sits(ai) && Flat(ai.actor.Position(), v.transform.position) < M.Reach).ToList();
                if (who.Count > 0) Fill(v, who, false, out second);
            }
            Dropped();
        }

        static void Check(AiActorController ai, Ride r)
        {
            if (!Mate(ai) || SquadTactics.PostOf(ai.actor) != null) { rides.Remove(ai); return; }
            if (!Usable(r.V)) { Out(ai, true); return; }
            var a = ai.actor;
            var seat = SeatedIn(a);
            if (seat == r.V)
            {
                // Somebody has to drive the vehicle that follows you.
                if (r.V != mine && !a.seat.IsDriverSeat() && !r.V.seats[0].IsOccupied() && !SquadTactics.Mates().Any(o => !o.IsSeated() && With(Ai(o), r.V))) ai.FillDriverSeat();
                r.BestAt = Time.time;
                return;
            }
            if (seat != null) { rides.Remove(ai); return; }
            if (SquadRoles.Busy(ai) || a.fallenOver) { r.BestAt = Time.time; r.Best = float.MaxValue; return; }
            float d = Flat(a.Position(), r.V.transform.position);
            if (d < r.Best - 0.5f) { r.Best = d; r.BestAt = Time.time; }
            string why = r.V.IsFull() ? "full" : Speed(r.V) > M.TooFast && d > M.LeftBehind ? "it drove off" : Time.time - r.BestAt > M.GiveUp ? "can't get to it" : null;
            if (why != null) { Log(a.name + " gives up on " + Tactical.VehicleName(r.V) + ": " + why); Out(ai, true); if (why[0] == 'c') stayOut.Add(ai); return; }
            if (!With(ai, r.V) && Time.time >= r.Again) { r.Again = Time.time + 2f; Claim(r.V); ai.GotoAndEnterVehicle(r.V, true); }
        }

        // ================================================================ the wheel (Wheels, Pda)
        static string Name(Vehicle v) { return Tactical.VehicleName(v); }

        // Yours first, then those with your people in them, then the nearest.
        static List<Vehicle> Nearby()
        {
            var at = LocalPlayer.actor.Position(); var own = SeatedIn(LocalPlayer.actor);
            return ActorManager.instance.vehicles.Where(v => v != null && (v == own || Riders(v) > 0 || Flat(v.transform.position, at) < M.ListRange) && Offer(v))
                .OrderByDescending(v => v == own).ThenByDescending(v => Riders(v) > 0).ThenBy(v => Flat(v.transform.position, at)).Take(M.ListMax).ToList();
        }

        public static WheelItem Item()
        {
            int inside = On ? SquadTactics.Mates().Count(a => Sits(Ai(a))) : 0;
            string why = !On ? "Not in co-op" : SquadTactics.Mates().Count == 0 ? "No squad" : Nearby().Count == 0 ? "No vehicle within " + M.ListRange.ToString("0") + " m" : null;
            return new WheelItem("Vehicles", null, "Who gets in or out of the vehicles around you")
            { Icon = TacticalArt.Art(TacticalArt.Board), Badge = inside > 0 ? inside.ToString() : "", Sub = why ?? "", Enabled = why == null, Open = List };
        }

        static List<WheelItem> List()
        {
            var items = new List<WheelItem>();
            var near = Nearby(); var mates = SquadTactics.Mates();
            var own = SeatedIn(LocalPlayer.actor);
            // Straight ahead on the ring: no need to pick one.
            var first = near.FirstOrDefault(v => v == own) ?? near.OrderByDescending(v => Free(v) > 0).ThenBy(v => Flat(v.transform.position, LocalPlayer.actor.Position())).FirstOrDefault();
            bool all = mates.All(a => Sits(Ai(a)));
            items.Add(new WheelItem("All in", () => BoardAll(first), first == null ? "" : "Everybody into " + (first == own ? "your " : "the ") + Name(first) + ". Who doesn't fit takes the next one")
            { Name = "Everybody in", Sub = all ? "They are all in one" : "No vehicle nearby", Enabled = first != null && !all, Icon = TacticalArt.Art(TacticalArt.Board) });
            items.Add(new WheelItem("All out", () => { LeaveAll(); Toast.Show("Squad: getting out"); }, "Everybody leaves the vehicle they are in")
            { Name = "Everybody out", Sub = "Nobody is in a vehicle", Enabled = mates.Any(a => Sits(Ai(a))), Icon = TacticalArt.Art(TacticalArt.Exit) });
            foreach (var x in near)
            {
                var v = x; int n = Riders(v);
                items.Add(new WheelItem(v == own ? "Yours" : M.Word(Markers.ArtOf(v)), null, (v == own ? "You are in it" : Flat(v.transform.position, LocalPlayer.actor.Position()).ToString("0") + " m away") + ", " + M.Seats(v.seats.Count - v.EmptySeats(), v.seats.Count))
                { Name = Name(v), Icon = TacticalArt.Art(Markers.ArtOf(v)), Badge = n > 0 ? n.ToString() : "", Open = () => Crew(v) });
            }
            return items;
        }

        // One vehicle: all, none, or soldier by soldier. The wheel stays open, so several can be sent one after the other.
        static List<WheelItem> Crew(Vehicle v)
        {
            var items = new List<WheelItem>();
            if (!Usable(v)) return new List<WheelItem> { new WheelItem("Gone", null) { Sub = "That vehicle is gone", Enabled = false, Icon = IconId.X } };
            var mates = SquadTactics.Mates(); int inside = Riders(v), free = Free(v);
            items.Add(new WheelItem("All in", () => BoardAll(v), "Everybody into the " + Name(v) + ". Who doesn't fit takes the next one")
            { Name = "Everybody in", Sub = free == 0 ? "It is full" : "They are all in it", Enabled = free > 0 && inside < mates.Count, Icon = TacticalArt.Art(TacticalArt.Board) });
            items.Add(new WheelItem("All out", () => { LeaveOne(v); Toast.Show("Squad: getting out"); }, "Everybody leaves the " + Name(v))
            { Name = "Everybody out", Sub = "None of yours is in it", Enabled = inside > 0, Icon = TacticalArt.Art(TacticalArt.Exit) });
            foreach (var m in mates)
            {
                var a = m; var ai = Ai(a); bool here = With(ai, v);
                string job = SquadRoles.JobName(a), why = here ? null : free == 0 ? "It is full" : SquadTactics.Why(a);
                items.Add(new WheelItem(a.name, () =>
                {
                    if (!Mate(ai) || !Usable(v)) return;
                    if (here) { Out(ai, false); stayOut.Add(ai); Dropped(); } else Send(ai, v, true);
                    Log(a.name + (here ? " told to get out of " : " told to get into ") + Name(v));
                }, here ? (a.IsSeated() ? "In it. Choose to get out" : "On the way. Choose to call back") : "Gets in, " + Flat(a.Position(), v.transform.position).ToString("0") + " m away")
                { Name = a.name + (job != null ? "  ·  " + job : ""), Current = here, Sub = why ?? "", Enabled = why == null, Icon = SquadRoles.IconOf(a) ?? IconId.User, Again = () => Crew(v) });
            }
            return WheelItem.Fold(items);
        }

        // Aiming at one: does the order mean in or out?
        public static bool AimMeansOut(Vehicle v)
        {
            return On && M.AimMeansOut(Riders(v), v.EmptySeats(), SquadTactics.Mates().Count(a => !Sits(Ai(a)) && Flat(a.Position(), v.transform.position) < M.Reach));
        }
        // Everybody in, as an order (the map and the panels show it). A vehicle another friendly squad holds: they join yours.
        public static void Order(Vehicle v)
        {
            var c = LocalPlayer.controller;
            if (On && (v.claimingSquad == null || v.claimingSquad == LocalPlayer.squad)) c.SquadOrderEnterVehicle(v); else c.SquadOrderCommandeerVehicle(v);
        }
        public static void GetOut(Vehicle v) { LeaveOne(v); Toast.Show("Squad: getting out"); }

        // The vehicle you mean when you look roughly at it. blocked = metres to the ground or wall under the crosshair.
        public static Vehicle Near(Ray ray, float blocked)
        {
            if (!On) return null;
            var own = SeatedIn(LocalPlayer.actor);
            Vehicle best = null; float off = float.MaxValue;
            foreach (var v in ActorManager.instance.vehicles)
            {
                if (v == null || v == own) continue;
                var c = Markers.VehicleCenter(v); float t = Vector3.Dot(c - ray.origin, ray.direction), r = Mathf.Clamp(v.avoidanceRadius * 0.6f, 1.5f, 3f);
                if (t < 1f || t > M.ListRange || t > blocked + r * 3f) continue;
                float miss = Vector3.Distance(ray.origin + ray.direction * t, c);
                if (miss < off && miss < r + t * 0.02f && Offer(v)) { off = miss; best = v; }
            }
            return best;
        }

        // ================================================================ hooks
        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(FpsActorController), "StartSeated")]
            [HarmonyPrefix]
            static void Sitting() { entering = true; }
            [HarmonyPatch(typeof(FpsActorController), "StartSeated")]
            [HarmonyFinalizer]
            static void Seated() { entering = false; next = 0f; }

            [HarmonyPatch(typeof(FpsActorController), "LeaveCurrentSeat")]
            [HarmonyPrefix]
            static void Leaving(FpsActorController __instance, out Vehicle __state) { __state = __instance.actor != null && __instance.actor.IsSeated() ? __instance.actor.seat.vehicle : null; }
            [HarmonyPatch(typeof(FpsActorController), "LeaveCurrentSeat")]
            [HarmonyPostfix]
            static void Left(FpsActorController __instance, Vehicle __state)
            {
                if (__state == null || __instance.actor.IsSeated() || !On || LocalPlayer.squad == null || ImInsertion.Riding) return;
                try { Exited(__state); } catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Vehicles] off: " + e); }
            }

            // The game's own sharing out. When you sit down Entered decides; as an order everybody is meant.
            [HarmonyPatch(typeof(Squad), nameof(Squad.PlayerOrderEnterVehicle))]
            [HarmonyPrefix]
            static bool Order(Squad __instance, Vehicle vehicle, ref bool __result)
            {
                if (!On || __instance != LocalPlayer.squad) return true;
                __result = false;
                if (entering) return false;
                __instance.Leader().LookAt(vehicle.transform.position);
                __instance.Leader().actor.EmoteMove();
                __result = BoardAll(vehicle);
                return false;
            }

            [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.SquadOrderExitVehicle))]
            [HarmonyPrefix]
            static bool ExitOrder(Vehicle vehicle)
            {
                if (!On || vehicle == null) return true;
                LeaveOne(vehicle);
                if (SquadOrders.Kind == OrderKind.Board) SquadOrders.Set(OrderKind.None, Vector3.zero, "");
                return false;
            }

            // It was full when he got there. The game makes him a squad of his own; he stays in yours and looks for another.
            [HarmonyPatch(typeof(AiActorController), nameof(AiActorController.CreateRougeSquad))]
            [HarmonyPrefix]
            static bool Full(AiActorController __instance)
            {
                if (!On || !Mate(__instance)) return true;
                rides.Remove(__instance);
                if (!__instance.actor.IsSeated()) __instance.LeaveVehicle(true);
                return false;
            }
        }
    }
}
