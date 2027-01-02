// The helicopter at the end of Spec Ops takes everybody (2 Jan 2027). The game's has eight seats and brings four men of its own, so half a squad of eight stayed behind and it left as soon as its seats were full.
//   - On our own maps your side's Black Hawk comes, with eight places in the cabin and one more in front. Anywhere, or if ours can't be made, the game's own comes as before.
//   - Its crew stays at home where you need the seats, all but the pilot.
//   - It waits until every living squadmate sits in it, and the rescued pilot if he is with you. Whoever hasn't made it after a while is put in his seat, so the mission always ends.
// Single player; in co-op the game's own rules stay. Rules: SquadVehiclesModel. Who gets in: SquadVehicles. Logs "[Pickup]".
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;
using M = RavenfieldController.SquadVehiclesModel;

namespace RavenfieldController
{
    internal static class Pickup
    {
        static readonly FieldInfo fHeli = AccessTools.Field(typeof(ExfilHelicopter), "helicopter"), fSquad = AccessTools.Field(typeof(ExfilHelicopter), "squad"), fMode = AccessTools.Field(typeof(ExfilHelicopter), "specOps");
        static Helicopter heli; static float since; static bool failed;

        static bool On { get { return !failed && !(CoopBridge.Present && CoopBridge.Active) && LocalPlayer.actor != null; } }
        static void Log(string s) { Plugin.Log.LogInfo("[Pickup] " + s); }
        static void Off(Exception e) { failed = true; Plugin.Log.LogWarning("[Pickup] off, the game's own rules apply: " + e); }

        // The extraction's helicopter, and not another one.
        internal static bool Is(Vehicle v) { return v != null && !failed && ReferenceEquals(v, heli); }

        // Our Black Hawk for your side; null = not here, or it can't be made.
        internal static GameObject Ours(int team) { return team == GameManager.PlayerTeam() ? OwnVehicles.Named("blackhawk") : null; }

        static bool In(Actor a) { return a != null && a.IsSeated() && a.seat.vehicle == heli; }

        // Puts him in a seat at once: one without a gun if there is any.
        internal static bool Take(Actor a)
        {
            if (a == null || a.dead || heli == null) return false; if (In(a)) return true;
            var seat = heli.seats.Where(s => s != null && !s.IsOccupied() && !s.IsDriverSeat()).OrderBy(s => s.HasAnyMountedWeapons() ? 1 : 0).FirstOrDefault(); if (seat == null) return false;
            var ai = a.controller as AiActorController; if (ai != null) { SquadRoles.StopErrands(a, "pickup"); if (a.IsSeated() || ai.IsEnteringVehicle()) ai.LeaveVehicle(true); ai.CancelPath(); }
            if (a.IsSeated()) a.LeaveSeat(forcedByFallingOver: false); bool got = a.EnterSeat(seat, kickOutOccupant: false); Log(a.name + (got ? " put in his seat" : " can't take a seat")); return got;
        }

        static bool Leaves()
        {
            if (!In(LocalPlayer.actor)) { since = 0f; return false; } if (since <= 0f) { since = Time.time; Log("you are in, " + heli.EmptySeats() + " seats free"); }
            var missing = SquadTactics.Mates().Where(a => !In(a)).ToList(); bool guest = PilotRescue.Coming; if (missing.Count == 0 && !guest) { Log("everybody is in after " + (Time.time - since).ToString("0") + " s: " + heli.seats.Count(s => s.IsOccupied()) + " of " + heli.seats.Count + " seats"); return true; }
            if (Time.time - since < M.PickupWait) return false;
            if (Revive.Helper.Length > 0) return false;      // he carries somebody: both come along, SquadTakeover.cs
            foreach (var a in missing) Take(a); if (guest) Take(PilotRescue.Guest);
            int left = missing.Count(a => !In(a)); Log("waited " + M.PickupWait + " s" + (left > 0 ? ", no seat for " + left : "")); return true;
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(ExfilHelicopter), "SpawnHelicopter")]
            [HarmonyPrefix]
            static bool Spawn(ExfilHelicopter __instance, Vector3 spawnPosition, Vector3 approachDirection, ref bool __result)
            {
                heli = null; since = 0f; failed = false; GameObject go = null;
                try
                {
                    var so = (SpecOpsMode)fMode.GetValue(__instance); var prefab = On ? Ours(so.attackingTeam) : null; if (prefab == null) return true;
                    go = UnityEngine.Object.Instantiate(prefab, spawnPosition, Quaternion.LookRotation(-approachDirection)); var h = go.GetComponent<Helicopter>();
                    h.isInvulnerable = true; h.canBeTakenOverByPlayerSquad = false; h.countermeasuresCooldown = 5f; h.allowPlayerSeatSwap = false; h.allowPlayerSeatChange = false; foreach (var s in h.seats) s.allowUnderwater = true;      // as the game does
                    fHeli.SetValue(__instance, h); __result = true; return false;      // true: the crew is a pilot and a man at each gun
                }
                catch (Exception e) { Plugin.Log.LogWarning("[Pickup] the game's helicopter comes: " + e); if (go != null) UnityEngine.Object.Destroy(go); return true; }
            }

            [HarmonyPatch(typeof(ExfilHelicopter), "StartExfiltration")]
            [HarmonyPostfix]
            static void Crew(ExfilHelicopter __instance)
            {
                if (!On) return;
                try
                {
                    heli = (Helicopter)fHeli.GetValue(__instance); if (heli == null) return; var so = (SpecOpsMode)fMode.GetValue(__instance); var squad = (Squad)fSquad.GetValue(__instance); int people = so.attackerActors.Length + (PilotRescue.Open ? 1 : 0);      // also those who are down: they may get up again
                    var crew = heli.seats.Where(s => s.IsOccupied() && !s.IsDriverSeat()).Select(s => s.occupant).ToList(); int keep = M.CrewKept(heli.seats.Count, crew.Count, people);
                    foreach (var a in crew.Skip(keep)) { a.LeaveSeat(forcedByFallingOver: false); squad.DropMember(a.controller); a.KillSilently(); }      // far out and high up, nobody sees it
                    Log(heli.name + " with " + heli.seats.Count + " seats for " + people + ", crew " + (keep + 1) + (keep < crew.Count ? " instead of " + (crew.Count + 1) : ""));
                }
                catch (Exception e) { Off(e); }
            }

            // First, so that SquadTakeover can still hold it back.
            [HarmonyPatch(typeof(ExfilHelicopter), "AllAttackersPickedUp")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.First)]
            static void Ready(ref bool __result)
            {
                if (!On || heli == null) return; try { __result = Leaves(); } catch (Exception e) { Off(e); }
            }
        }
    }
}
