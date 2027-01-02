// Scatter for mounted guns and twisting flight for rockets and missiles; the numbers are in ShotPathModel.cs.
//   - Hooked on Weapon.SpawnProjectile, so only shots from a real weapon on this computer: our own fire support, drones
//     and mortar keep their aim, and in co-op the shooter's computer alone decides the path (the others get positions).
//   - The sway moves the rocket itself (the game's own hit test runs along the bent path); its velocity stays untouched
//     (only a shoulder-launched missile falls less before its motor starts), so homing, wire guidance and range work as before.
//   - After an error it stops for good and everything flies straight again.
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class ShotPaths
    {
        sealed class Flyer { public SwayPath Path; public SwayKind Kind; public float Wait, T, Flown, X, Y; public Vector3 Side; public bool Carried; }

        static readonly Dictionary<Projectile, Flyer> flying = new Dictionary<Projectile, Flyer>();
        static readonly HashSet<string> named = new HashSet<string>();
        static readonly System.Random random = new System.Random();
        static readonly System.Reflection.FieldInfo pointTarget = AccessTools.Field(typeof(TargetSeekingMissile), "pointTargetProvider");
        static bool failed;

        static void Stop(Exception e) { failed = true; flying.Clear(); Plugin.Log.LogError("[Shots] stopped: " + e); }

        static void Scatter(Weapon w, ref Vector3 direction)
        {
            if (w == null || !w.IsMountedWeapon()) return;      // null: its vehicle went in the same moment
            var pf = w.configuration.projectilePrefab; var p = pf != null ? pf.GetComponent<Projectile>() : null;
            if (p == null) return;
            string type = p.GetType().Name; var c = p.configuration; float own = w.GetCurrentSpreadMagnitude();
            float extra = ShotPathModel.Extra(ShotPathModel.LeastSpread(type, w.configuration.auto, w.configuration.cooldown, c.speed, c.inheritVelocity && c.gravityMultiplier > 0f), own);
            if (named.Add("gun " + w.name)) Plugin.Log.LogInfo("[Shots] " + w.name + " (" + type + ", " + c.speed + " m/s, every " + w.configuration.cooldown + " s): own scatter " + own + ", added " + extra);
            if (extra > 0f) direction = direction.normalized + UnityEngine.Random.insideUnitSphere * extra;
        }

        static void Launch(Weapon w, Projectile p)
        {
            var x = p as ExplodingProjectile;
            if (x == null || w == null || w is Mortar || !p.gameObject.activeInHierarchy) return;
            string type = p is TargetSeekingMissile ? "TargetSeekingMissile" : p is WireGuidedMissile ? "WireGuidedMissile" : p is Rocket ? "Rocket" : p.GetType().Name;
            var kind = ShotPathModel.KindOf(type, w.name, x.explosionConfiguration != null ? x.explosionConfiguration.damageRange : 0f, p.configuration.speed);
            if (named.Add("rocket " + w.name)) Plugin.Log.LogInfo("[Shots] " + w.name + " (" + type + ", " + p.configuration.speed + " m/s): sway " + kind);
            if (kind == SwayKind.None) return;
            if (flying.Count > 200) Sweep();
            var seek = p as TargetSeekingMissile;
            flying[p] = new Flyer { Kind = kind, Path = new SwayPath(kind, p.configuration.speed, random, InTheAir(w)), Wait = seek != null ? seek.thrusterStartTime : 0f, Side = p.transform.right, Carried = seek != null && !w.IsMountedWeapon() };
        }

        static bool InTheAir(Weapon w)
        {
            var m = w as MountedWeapon; var v = m != null && m.seat != null ? m.seat.vehicle : null;
            return v is Helicopter || v is Airplane;
        }

        // Rounds of a match that has ended are destroyed without a word; explosions and pool returns leave by themselves.
        static void Sweep()
        {
            var gone = new List<Projectile>();
            foreach (var p in flying.Keys) if (p == null || !p.isActiveAndEnabled) gone.Add(p);
            foreach (var p in gone) flying.Remove(p);
        }

        static void Bend(Projectile p, ref Vector3 delta)
        {
            Flyer f; if (!flying.TryGetValue(p, out f)) return;
            float dt = Time.deltaTime, step = delta.magnitude;
            if (p.travelDistance <= 0f || dt <= 0f || step < 1e-5f) return;      // the first move is the game's own sweep out of the barrel
            if (f.Wait > 0f)
            {
                f.Wait -= dt;
                if (f.Carried) { var lift = Vector3.up * ShotPathModel.CoastLift(-Physics.gravity.y * p.configuration.gravityMultiplier, dt); p.velocity += lift; delta += lift * dt; }
                return;
            }
            f.T += dt; f.Flown += step;
            // Two directions across the flight, carried along so they never flip, not even for a missile climbing straight up.
            var ahead = delta / step; var side = f.Side - ahead * Vector3.Dot(f.Side, ahead);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(ahead, Mathf.Abs(ahead.y) < .9f ? Vector3.up : Vector3.right);
            f.Side = side.normalized; var up = Vector3.Cross(ahead, f.Side);
            float x, y; f.Path.At(f.T, f.Flown, out x, out y);
            delta += (f.Side * (x - f.X) + up * (y - f.Y)) * Steady(p, f);
            f.X = x; f.Y = y;
        }

        static float Steady(Projectile p, Flyer f)
        {
            if (f.Kind != SwayKind.Homing) return 1f;
            var m = (TargetSeekingMissile)p; Vector3 at;
            if (m.isTrackingTarget && m.currentTarget != null) at = m.currentTarget.targetLockPoint != null ? m.currentTarget.targetLockPoint.position : m.currentTarget.transform.position;
            else { var t = pointTarget.GetValue(m) as TargetTracker; if (t == null) return 1f; at = t.pointTargetLos; }
            return ShotPathModel.Calm(Vector3.Distance(p.transform.position, at));
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(Weapon), "SpawnProjectile")]
            [HarmonyPrefix]
            static void Aim(Weapon __instance, ref Vector3 direction) { if (failed) return; try { Scatter(__instance, ref direction); } catch (Exception e) { Stop(e); } }

            [HarmonyPatch(typeof(Weapon), "SpawnProjectile")]
            [HarmonyPostfix]
            static void Away(Weapon __instance, Projectile __result) { if (failed || __result == null) return; try { Launch(__instance, __result); } catch (Exception e) { Stop(e); } }

            // Rounds are reused: whoever sends one off next starts without the old path. Runs before Away.
            [HarmonyPatch(typeof(Projectile), nameof(Projectile.StartTravelling))]
            [HarmonyPostfix]
            static void Fresh(Projectile __instance) { if (flying.Count > 0) flying.Remove(__instance); }

            [HarmonyPatch(typeof(ExplodingProjectile), "Travel")]
            [HarmonyPrefix]
            static void Move(ExplodingProjectile __instance, ref Vector3 delta) { if (failed || flying.Count == 0) return; try { Bend(__instance, ref delta); } catch (Exception e) { Stop(e); } }

            [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
            [HarmonyPostfix]
            static void Done(ExplodingProjectile __instance) { if (flying.Count > 0) flying.Remove(__instance); MountTubes.Ended(__instance); }

            // The missile's own number is put back after every frame.
            [HarmonyPatch(typeof(WireGuidedMissile), "UpdatePosition")]
            [HarmonyPrefix]
            static void Steer(WireGuidedMissile __instance, out float __state) { __state = __instance.correctionGain; __instance.correctionGain = ShotPathModel.Gain(__state, __instance.configuration.speed, Time.deltaTime); }

            [HarmonyPatch(typeof(WireGuidedMissile), "UpdatePosition")]
            [HarmonyPostfix]
            static void Steered(WireGuidedMissile __instance, float __state) { __instance.correctionGain = __state; }
        }
    }
}
