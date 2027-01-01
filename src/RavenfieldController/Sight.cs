// Limits how far AI soldiers of both teams see (rules and numbers: SightModel.cs). Single player, every game mode.
// Only takes sight away: inside the limit the game's own rules decide as before (view cone, fog, smoke, prone, detection distance).
// Not touched: an enemy you ordered your squad to attack, hearing (50 m), and who gets alerted by being shot at.
using System;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.SightModel;

namespace RavenfieldController
{
    internal static class Sight
    {
        const float LogEvery = 120f;
        static bool broken; static float nextLog, farthestHeld, farthestSeen; static int held;

        static M.Viewer Who(Actor a)
        {
            if (a.IsSeated()) { var v = a.seat.vehicle; return v != null && v.IsAircraft() ? M.Viewer.Aircraft : M.Viewer.Crew; }
            if (ReferenceEquals(SquadRoles.Holder(SquadJob.Marksman), a)) return M.Viewer.Marksman;      // our M21 counts as a plain rifle for the game
            var w = a.weapons != null && a.weapons.Length > 0 ? a.weapons[0] : null;
            return w != null && w.weaponEntry != null && w.weaponEntry.mainRole == Weapon.WeaponRole.Sniper ? M.Viewer.Marksman : M.Viewer.Soldier;
        }
        static M.Seen What(Actor a)
        {
            var t = a.GetTargetType();
            if (t == Actor.TargetType.Air || t == Actor.TargetType.AirFastMover) return M.Seen.Air;
            return a.IsSeated() && a.seat.vehicle != null && !a.seat.vehicle.isTurret ? M.Seen.Vehicle : M.Seen.Person;
        }

        // Once every two minutes, so a log shows what the limit did.
        static void Note()
        {
            if (Time.time < nextLog && nextLog - Time.time <= LogEvery) return;       // a new match may start the clock again
            if (held > 0 || farthestSeen > 0f) Plugin.Log.LogInfo("[Sight] farthest person seen " + farthestSeen.ToString("0") + " m, " + held + " looks held back, up to " + farthestHeld.ToString("0") + " m");
            nextLog = Time.time + LogEvery; held = 0; farthestHeld = farthestSeen = 0f;
        }

        internal static class Patches
        {
            // Last: SquadStealth may have changed the distance first.
            [HarmonyPatch(typeof(AiActorController), "CanSeeActorFog")]
            [HarmonyPrefix]
            [HarmonyPriority(Priority.Low)]
            static bool TooFar(AiActorController __instance, Actor target, float modifiedDistance, ref bool __result)
            {
                if (broken || CoopBridge.Present && CoopBridge.Active) return true;
                try
                {
                    Note();
                    bool calm = __instance.slowTargetDetection, spotted = !calm && __instance.target == target;
                    float limit = M.Limit(Who(__instance.actor), What(target), GameManager.GameParameters().nightMode, target.IsHighlighted(), calm, spotted);
                    if (modifiedDistance <= limit) return true;
                    held++; farthestHeld = Mathf.Max(farthestHeld, modifiedDistance);
                    __result = false; return false;
                }
                catch (Exception e) { broken = true; Plugin.Log.LogWarning("[Sight] stopped, the game's own sight is back: " + e); return true; }
            }
            [HarmonyPatch(typeof(AiActorController), "CanSeeActorFog")]
            [HarmonyPostfix]
            static void Saw(Actor target, float modifiedDistance, bool __result)
            {
                if (__result && modifiedDistance > farthestSeen && target != null && !target.IsSeated()) farthestSeen = modifiedDistance;
            }
        }
    }
}
