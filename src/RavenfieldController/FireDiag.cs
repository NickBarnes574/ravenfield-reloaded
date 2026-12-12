// Fire checks (0.77.4.6, after the KABAR launcher report: hold RT for seconds, animation but no rocket).
// Always on and silent unless something looks wrong, like LoadoutDiag:
// - "[Fire] NO SHOT ..." once per trigger pull when the trigger has been held for 0.8 s on foot with no
//   shot, listing what the game says blocks it (FireModel.Blockers).
// - "[Fire] SHOT ..." for the local player's explosive projectiles (rockets, grenades from launchers), and
//   "[Fire] BOOM ..." when one explodes within 3 m of the muzzle or 0.1 s of leaving it, so a rocket that
//   "doesn't shoot" because it blows up in the barrel or on the player's own collider shows in the log.
// Read-only: it never changes input or weapon state.
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class FireDiag
    {
        const float ReportAfter = 0.8f;
        static float heldFor;
        static bool reported, shotThisPull;
        static readonly Dictionary<int, float> spawned = new Dictionary<int, float>();   // projectile id -> spawn time

        static readonly FieldInfo firedField = AccessTools.Field(typeof(Weapon), "hasFiredSingleRoundThisTrigger");
        static readonly FieldInfo chargeField = AccessTools.Field(typeof(Weapon), "chargeAction");
        static readonly FieldInfo sprintCdField = AccessTools.Field(typeof(FpsActorController), "sprintCannotFireAction");
        static readonly MethodInfo kickingMethod = AccessTools.Method(typeof(FpsActorController), "IsKicking");

        public static void Tick()
        {
            var a = LocalPlayer.actor;
            bool held = a != null && !a.dead && !a.IsSeated() && a.activeWeapon != null && SteelInput.GetButton(SteelInput.KeyBinds.Fire);   // pad, mouse or key
            if (!held) { heldFor = 0f; reported = false; shotThisPull = false; return; }
            heldFor += Time.deltaTime;
            if (reported || shotThisPull || heldFor < ReportAfter) return;
            reported = true;
            var w = a.activeWeapon.GetActiveSubWeapon() ?? a.activeWeapon;
            if (w is ThrowableWeapon || w is MeleeWeapon) return;   // their own hold-to-throw / swing rules
            Plugin.Log.LogWarning("[Fire] NO SHOT " + FireModel.Describe(Read(a, w), heldFor));
        }

        static FireFacts Read(Actor a, Weapon w)
        {
            var f = new FireFacts { Weapon = w.name };
            var c = a.controller as FpsActorController;
            if (c != null)
            {
                f.InputDisabled = !c.inputEnabled;
                f.CursorFree = c.IsCursorFree();
                f.Sprinting = !c.allowFireWhileSprinting && c.IsSprinting();
                try { f.SprintCooldown = !c.allowFireWhileSprinting && sprintCdField != null && !((TimedAction)sprintCdField.GetValue(c)).TrueDone(); } catch { }
                try { f.Kicking = kickingMethod != null && (bool)kickingMethod.Invoke(c, null); } catch { }
            }
            f.Unholstered = w.unholstered;
            f.Reloading = w.reloading;
            f.Locked = w.isLocked;
            f.Overheating = w.isOverheating && w.configuration.applyHeat;
            f.CoolingDown = w.CoolingDown();
            f.Ammo = w.ammo;
            f.Auto = w.configuration.auto;
            try { f.FiredThisTrigger = firedField != null && (bool)firedField.GetValue(w); } catch { }
            f.UsesCharge = w.configuration.useChargeTime;
            f.HoldingFire = w.holdingFire;
            try { if (chargeField != null) f.ChargeLeft = ((TimedAction)chargeField.GetValue(w)).Remaining(); } catch { }
            f.HasTracker = w.targetTracker != null;
            f.TrackerCanFire = w.targetTracker == null || w.targetTracker.CanFire();
            return f;
        }

        public static void OnSpawned(Weapon w, Projectile p)
        {
            if (p == null || w == null || w.user == null || w.user != LocalPlayer.actor) return;
            shotThisPull = true;
            if (!(p is ExplodingProjectile)) return;
            spawned[p.GetInstanceID()] = Time.time;
            Plugin.Log.LogInfo("[Fire] SHOT '" + w.name + "' -> " + p.GetType().Name + " '" + p.name + "' speed " + p.configuration.speed.ToString("0") + " at " + Fmt(p.transform.position));
        }

        public static void OnExploded(ExplodingProjectile p, Vector3 at)
        {
            if (p == null || !spawned.TryGetValue(p.GetInstanceID(), out float t0)) return;
            spawned.Remove(p.GetInstanceID());
            float age = Time.time - t0;
            if (p.travelDistance > 3f && age > 0.1f) return;
            Plugin.Log.LogWarning("[Fire] BOOM '" + p.name + "' exploded " + p.travelDistance.ToString("0.0") + " m / " + age.ToString("0.00") + " s after leaving the muzzle, at " + Fmt(at));
        }

        static string Fmt(Vector3 v) => "(" + v.x.ToString("0.0") + ", " + v.y.ToString("0.0") + ", " + v.z.ToString("0.0") + ")";
    }

    [HarmonyPatch]
    internal static class FireDiagPatches
    {
        [HarmonyPatch(typeof(Weapon), "SpawnProjectile")]
        [HarmonyPostfix]
        static void Spawned(Weapon __instance, Projectile __result)
        {
            try { FireDiag.OnSpawned(__instance, __result); } catch { }
        }

        [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
        [HarmonyPostfix]
        static void Exploded(ExplodingProjectile __instance, Vector3 position)
        {
            try { FireDiag.OnExploded(__instance, position); } catch { }
        }
    }
}
