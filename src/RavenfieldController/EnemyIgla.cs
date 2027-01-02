// An enemy with an Igla uses it against aircraft. By itself the game never lets him: a soldier only changes his weapon when the one in his hands can't hurt the
// target, a rifle counts as good enough against a helicopter, and where two weapons are equally good the first one, his rifle, wins. So here the Igla counts
// as the best against aircraft, and a soldier who has an aircraft in view within IglaUse.Reach takes it up. Locking on, the missile and flares are the game's.
// The game also drops a target the first time it doesn't see it, and puts the rifle back in his hands: one look past the aircraft or one tree, and raising the Igla
// and locking on start all over. So once alerted he knows where an aircraft in reach is (IglaUse.Keeps) without facing it, doesn't run while he aims, and keeps it
// as his target for the game's own eight seconds after he last saw it. What stands in the way still hides it.
// A shot sends seven missiles, as the HYDRA does, each of which misses more often than it hits (they swing around their way). On an aircraft only the first that
// hits counts, as if it had been the one missile of a real Igla: no damage and no broken part from the rest. Nobody in the aircraft
// is hurt by it as long as the aircraft holds: its fire and its crash still get them. All of them together fire once in IglaUse.Pause seconds. The log ("[Igla]") says who takes it up, who fires, and why one doesn't.
// Only Iglas dressed by Stinger.cs are in here, so: single player, off with Game.CustomGuns.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using U = RavenfieldController.IglaUse;

namespace RavenfieldController
{
    internal static class EnemyIgla
    {
        const float Look = 0.5f, Again = 10f; const int Most = 300;      // seconds between two looks, and between two log lines with the same reason; log lines in one run of the game
        const int Walls = 8388609;                                      // what the game's lock can't see through (TargetTracker)
        class Man { public float FiredAt = -1000f; public int HitAt = -1; public float Dealt; public Weapon W; public AiActorController Ai; public bool Up; public float NextLook, NextSay; public string Said; }

        static readonly List<Man> men = new List<Man>(); static float last = -1000f; static int lines; static bool broken;
        static readonly MethodInfo worth = AccessTools.Method(typeof(AiActorController), "GetWeaponEffectivenessAgainstTarget"), effective = AccessTools.Method(typeof(AiActorController), "SwitchToEffectiveWeapon");
        static readonly FieldInfo keep = AccessTools.Field(typeof(AiActorController), "keepTargetAction");

        public static void Add(Weapon w, Actor a)
        {
            var ai = a.controller as AiActorController; if (ai == null) return;
            w.configuration.effAir = w.configuration.effAirFastMover = Weapon.Effectiveness.Preferred;
            men.RemoveAll(Over); men.Add(new Man { W = w, Ai = ai, NextLook = Time.time + Look });
        }

        static Vehicle Aircraft(Actor t) { return t != null && !t.dead && t.IsSeated() && t.seat.vehicle != null && t.seat.vehicle.IsAircraft() ? t.seat.vehicle : null; }
        static float Meters(Actor a, Vehicle v) { return Vector3.Distance(a.Position(), v.transform.position); }
        static void Say(string s) { if (lines++ < Most) Plugin.Log.LogInfo("[Igla] " + s); }
        static string Name(Vehicle v) { var me = LocalPlayer.actor; return (me != null && me.IsSeated() && me.seat.vehicle == v ? "your " : "") + v.name; }

        // Every frame (Plugin.LateUpdate).
        public static void Tick()
        {
            if (broken || men.Count == 0) return;
            try
            {
                for (int i = men.Count - 1; i >= 0; i--)
                {
                    var m = men[i]; if (m.W == null || m.Ai == null) { if (Over(m)) men.RemoveAt(i); continue; }
                    var a = m.Ai.actor; if (a == null || a.dead) { m.Up = false; continue; }
                    if (Time.time < m.NextLook) continue; m.NextLook = Time.time + Look; Use(m, a);
                }
            }
            catch (Exception e) { broken = true; Plugin.Log.LogWarning("[Igla] stopped, the enemy uses it as the game lets him: " + e); }
        }

        static Man Of(AiActorController ai) { foreach (var m in men) if (m.Ai == ai && m.W != null) return m; return null; }
        // Another missile of this shot has hit an aircraft before: this one does nothing to it any more. Same picture = may be the blast of the same missile.
        public static bool Spent(Weapon w, Vehicle v)
        {
            if (v == null || !v.IsAircraft()) return false; var m = From(w); return m != null && U.Spent(m.HitAt, Time.frameCount);
        }
        // Whose Igla a hit came from; null = not from one. A dead man's weapon is gone while his missiles still fly, so this compares the objects, not with Unity's ==, for which it would be null.
        const float Flight = 60f; static bool Over(Man m) { return m.W == null && Time.time > m.FiredAt + Flight; }
        static Man From(Weapon w) { if (broken || men.Count == 0 || ReferenceEquals(w, null)) return null; foreach (var m in men) if (ReferenceEquals(m.W, w)) return m; return null; }
        // An Igla hurts nobody who sits in an aircraft that is still whole.
        public static bool Spares(Weapon w, Vehicle v) { return v != null && !v.dead && v.IsAircraft() && From(w) != null; }
        // An aircraft he goes after with his Igla.
        static bool Keeps(Man m, Actor t)
        {
            var v = Aircraft(t); var a = m.Ai.actor; return v != null && a != null && !a.dead && !a.IsSeated() && t.team != a.team && U.Keeps(m.W.HasAnyAmmo(), !m.Ai.slowTargetDetection, Meters(a, v));
        }

        static void Use(Man m, Actor a)
        {
            var ai = m.Ai; var t = ai.HasSpottedTarget() ? ai.target : null; if (t != null && t.dead) t = null; var v = Aircraft(t); bool up = a.activeWeapon == m.W;
            if (up && !m.Up) Say(a.name + " takes up his Igla" + (v != null ? " against " + Name(v) + ", " + Meters(a, v).ToString("0") + " m" : t != null ? " against " + (t.IsSeated() ? t.seat.vehicle.name : t.name) : "")); m.Up = up;
            // Whoever he aimed at got out: with the Igla in his hands he would only stand there.
            if (up && t != null && !t.IsSeated() && m.W.EffectivenessAgainst(t.GetTargetType()) == Weapon.Effectiveness.No) { effective.Invoke(ai, new object[] { t }); return; }
            var near = v ?? Nearest(a); if (near == null) { m.Said = null; return; }

            var k = m.W.targetTracker; bool mine = near == v;
            var f = new U.Facts
            {
                Any = m.W.HasAnyAmmo(), Noticed = !ai.slowTargetDetection, Target = mine, Meters = Meters(a, near), Up = up, Loaded = m.W.ammo > 0 && !m.W.reloading, Since = Time.time - last, Running = ai.IsSprinting(),
                Danger = mine && m.W.HasAnyAmmo() && (int)worth.Invoke(ai, new object[] { m.W, t }) < (int)AiActorController.EvaluatedWeaponEffectiveness.Standard,
                May = mine && (ai.squad == null || ai.squad.MayEngageTarget(t)), Sees = mine && ActorManager.ActorsCanSeeEachOther(a, t),
                Flares = near.CountermeasuresAreActive(), Flying = near.IsBeingTrackedByMissile(), Locked = k != null && k.vehicleTarget == near && k.TargetIsLocked()
            };
            if (f.Sees && Keeps(m, t)) { var until = (TimedAction)keep.GetValue(ai); until.Start(); keep.SetValue(ai, until); }      // the game starts it only with a new target, which may have been too far then
            int slot = Array.IndexOf(a.weapons, m.W); if (slot >= 0 && !a.IsSeated() && U.Takes(f)) a.SwitchWeapon(slot);

            string why = U.Why(f); if (why == m.Said && Time.time < m.NextSay) return; m.Said = why; m.NextSay = Time.time + Again;
            if (why == U.Other) why += t != null ? ", that is " + (t.IsSeated() ? t.seat.vehicle.name : t.name) + ", " + Vector3.Distance(a.Position(), t.Position()).ToString("0") + " m" : ", he has none, looks " + Vector3.Angle(ai.FacingDirection(), near.transform.position - a.CenterPosition()).ToString("0") + " degrees past it, sight " + ai.modifier.maxDetectionDistance.ToString("0") + " m";
            if (why == U.Calm || why == U.Blind || why == U.Locking || why == U.Other && t == null) why += Between(a, near);
            Say(a.name + ", " + f.Meters.ToString("0") + " m from " + Name(near) + ": " + why);
        }

        // An aircraft of the other side with somebody in it, as far as he would fire.
        static Vehicle Nearest(Actor a)
        {
            Vehicle best = null; float far = U.Reach;
            foreach (var v in ActorManager.instance.vehicles) { if (v == null || v.dead || !v.IsAircraft() || v.ownerTeam == a.team || !v.AnySeatsTaken()) continue; float d = Meters(a, v); if (d <= far) { far = d; best = v; } }
            return best;
        }
        static string Between(Actor a, Vehicle v)
        {
            RaycastHit h; var to = v.targetLockPoint != null ? v.targetLockPoint.position : v.transform.position;
            return Physics.Linecast(a.CenterPosition(), to, out h, Walls) ? " (" + h.collider.name + " in the way after " + h.distance.ToString("0") + " m)" : " (the line to it is free)";
        }

        public static class Patches
        {
            // A missile really left.
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "Shoot", new[] { typeof(Vector3), typeof(bool) })]
            static void Left(Weapon __instance, bool __result)
            {
                if (!__result || broken || men.Count == 0) return;
                foreach (var m in men) if (m.W == __instance)
                {
                    last = m.FiredAt = Time.time; m.HitAt = -1; m.Dealt = 0f; m.Said = null; var a = m.Ai.actor; var t = m.Ai.target; var v = Aircraft(t);
                    Say(a.name + " fires" + (v != null ? " at " + Name(v) + ", " + Meters(a, v).ToString("0") + " m" : t != null ? " at " + (t.IsSeated() ? t.seat.vehicle.name : t.name) : ", no target")); return;
                }
            }

            // Last, after our own vehicles have worked out how much it really is.
            [HarmonyPrefix, HarmonyPatch(typeof(Vehicle), nameof(Vehicle.Damage)), HarmonyPriority(Priority.Last)]
            static bool Once(Vehicle __instance, ref DamageInfo info)
            {
                if (!__instance.IsAircraft()) return true; var m = From(info.sourceWeapon); if (m == null) return true;
                if (U.Spent(m.HitAt, Time.frameCount)) return false; float left = U.Left(info.healthDamage, m.Dealt); if (left <= 0f) return false;
                if (!__instance.dead) Say("hit on " + Name(__instance) + ": " + left.ToString("0") + " of its " + __instance.health.ToString("0")); info.healthDamage = left; m.Dealt += left; m.HitAt = Time.frameCount; return true;
            }
            // Blast and direct hits on the people inside. Who dies with the aircraft has left his seat by then.
            [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.Damage)), HarmonyPriority(Priority.Last)]
            static bool Inside(Actor __instance, DamageInfo info, ref bool __result)
            {
                if (men.Count == 0 || !__instance.IsSeated() || !Spares(info.sourceWeapon, __instance.seat.vehicle)) return true; __result = false; return false;
            }

            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "KeepTarget")]
            static void Keep(AiActorController __instance, ref bool __result) { if (__result || broken || men.Count == 0) return; var m = Of(__instance); if (m != null && Keeps(m, __instance.target)) __result = true; }
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "CanSeeActorFOV")]
            static void Hears(AiActorController __instance, Actor target, ref bool __result) { if (__result || broken || men.Count == 0) return; var m = Of(__instance); if (m != null && Keeps(m, target)) __result = true; }
            // A patrol that was alerted by itself keeps its calm 120 m for a while; against an aircraft he sees as far as any alerted soldier. The fog still counts.
            [HarmonyPrefix, HarmonyPatch(typeof(AiActorController), "CanSeeActorFog")]
            static void Farther(AiActorController __instance, Actor target, out float __state)
            {
                __state = -1f; if (broken || men.Count == 0) return; float had = __instance.modifier.maxDetectionDistance; if (had <= 0f || had >= U.Sight) return;
                var m = Of(__instance); if (m != null && Keeps(m, target)) { __state = had; __instance.modifier.maxDetectionDistance = U.Sight; }
            }
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "CanSeeActorFog")]
            static void AsBefore(AiActorController __instance, float __state) { if (__state > 0f) __instance.modifier.maxDetectionDistance = __state; }
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "UpdateSprintFlag")]
            static void Stands(AiActorController __instance, bool ___isFleeing, ref bool __result)
            {
                if (!__result || ___isFleeing || broken || men.Count == 0) return; var m = Of(__instance); if (m != null && __instance.actor.activeWeapon == m.W && __instance.HasSpottedTarget() && Keeps(m, __instance.target)) __result = false;
            }

            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "WantsToFire")]
            static void Waits(AiActorController __instance, ref bool __result)
            {
                if (!__result || broken || men.Count == 0) return; var a = __instance.actor; var w = a != null ? a.activeWeapon : null; if (w == null) return;
                foreach (var m in men) if (m.W == w) { var v = Aircraft(__instance.target); __result = U.Fires(v != null, v != null ? Meters(a, v) : 0f, Time.time - last); return; }
            }
        }
    }
}
