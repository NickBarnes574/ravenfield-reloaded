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
        static bool broken; static float nextLog, farthestHeld; static int held;
        static readonly float[] far = new float[4]; static readonly string[] how = new string[4];     // per M.Viewer: the farthest person seen

        static M.Viewer Who(Actor a)
        {
            if (a.IsSeated()) { var v = a.seat.vehicle; return v != null && v.IsAircraft() ? M.Viewer.Aircraft : M.Viewer.Crew; }
            if (ReferenceEquals(SquadRoles.Holder(SquadJob.Marksman), a)) return M.Viewer.Marksman;      // our M21 counts as a plain rifle for the game
            var w = a.weapons != null && a.weapons.Length > 0 ? a.weapons[0] : null;
            return w != null && w.weaponEntry != null && (w.weaponEntry.mainRole == Weapon.WeaponRole.Sniper || EnemyGuns.Marksman(a, w)) ? M.Viewer.Marksman : M.Viewer.Soldier;
        }
        static M.Seen What(Actor a)
        {
            var t = a.GetTargetType();
            // The type is refreshed once a frame, IsSeated at once: somebody who just left a helicopter is a person, not an aircraft.
            if ((t == Actor.TargetType.Air || t == Actor.TargetType.AirFastMover) && (a.IsSeated() || a is ForcedAiTarget)) return M.Seen.Air;
            return a.IsSeated() && a.seat.vehicle != null && !a.seat.vehicle.isTurret ? M.Seen.Vehicle : M.Seen.Person;
        }

        // Once every two minutes, so a log shows what the limit did.
        static void Note()
        {
            if (Time.time < nextLog && nextLog - Time.time <= LogEvery + 1f) return;       // a new match may start the clock again
            string seen = ""; for (int i = 0; i < far.Length; i++) if (far[i] > 0f) seen += (seen == "" ? "" : ", ") + (M.Viewer)i + " " + far[i].ToString("0") + " m (" + how[i] + ")";
            if (held > 0 || seen != "") Plugin.Log.LogInfo("[Sight] farthest person seen: " + (seen == "" ? "nobody" : seen) + "; " + held + " looks held back, up to " + farthestHeld.ToString("0") + " m");
            nextLog = Time.time + LogEvery; held = 0; farthestHeld = 0f; Array.Clear(far, 0, far.Length);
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
            static void Saw(AiActorController __instance, Actor target, float modifiedDistance, bool __result)
            {
                if (!__result || broken || target == null || target.IsSeated()) return;
                int i = (int)Who(__instance.actor); if (modifiedDistance <= far[i]) return;
                bool calm = __instance.slowTargetDetection;
                far[i] = modifiedDistance;
                how[i] = "team " + __instance.actor.team + (calm ? ", calm" : __instance.target == target ? ", already spotted" : ", alert") + (target.IsHighlighted() ? ", had fired" : "") + (target == LocalPlayer.actor ? ", you" : "");
            }
        }
    }
}
