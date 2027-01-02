// An enemy with an Igla uses it against aircraft. By itself the game never lets him: a soldier only changes his weapon when the one in his hands can't hurt the
// target, a rifle counts as good enough against a helicopter, and where two weapons are equally good the first one, his rifle, wins. So here the Igla counts
// as the best against aircraft, and a soldier who has an aircraft in view within IglaUse.Reach takes it up. Locking on, the missile and flares are the game's.
// All of them together fire once in IglaUse.Pause seconds. The log ("[Igla]") says who takes it up, who fires, and why one doesn't.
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
        class Man { public Weapon W; public AiActorController Ai; public int Ammo; public bool Up; public float NextLook, NextSay; public string Said; }

        static readonly List<Man> men = new List<Man>(); static float last = -1000f; static int lines; static bool broken;
        static readonly MethodInfo worth = AccessTools.Method(typeof(AiActorController), "GetWeaponEffectivenessAgainstTarget"), effective = AccessTools.Method(typeof(AiActorController), "SwitchToEffectiveWeapon");

        public static void Add(Weapon w, Actor a)
        {
            var ai = a.controller as AiActorController; if (ai == null) return;
            w.configuration.effAir = w.configuration.effAirFastMover = Weapon.Effectiveness.Preferred;
            men.RemoveAll(m => m.W == null); men.Add(new Man { W = w, Ai = ai, Ammo = w.ammo, NextLook = Time.time + Look });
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
                    var m = men[i]; if (m.W == null || m.Ai == null) { men.RemoveAt(i); continue; }
                    var a = m.Ai.actor; if (a == null || a.dead) { m.Up = false; continue; }
                    if (m.W.ammo < m.Ammo) { last = Time.time; var v = Aircraft(m.Ai.target); Say(a.name + " fires" + (v != null ? " at " + Name(v) + ", " + Meters(a, v).ToString("0") + " m" : "")); m.Said = null; }
                    m.Ammo = m.W.ammo;
                    if (Time.time < m.NextLook) continue; m.NextLook = Time.time + Look; Use(m, a);
                }
            }
            catch (Exception e) { broken = true; Plugin.Log.LogWarning("[Igla] stopped, the enemy uses it as the game lets him: " + e); }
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
            int slot = Array.IndexOf(a.weapons, m.W); if (slot >= 0 && !a.IsSeated() && U.Takes(f)) a.SwitchWeapon(slot);

            string why = U.Why(f); if (why == m.Said && Time.time < m.NextSay) return; m.Said = why; m.NextSay = Time.time + Again;
            if (why == U.Other) why += t != null ? ", that is " + (t.IsSeated() ? t.seat.vehicle.name : t.name) + ", " + Vector3.Distance(a.Position(), t.Position()).ToString("0") + " m" : ", he has none";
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
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "WantsToFire")]
            static void Waits(AiActorController __instance, ref bool __result)
            {
                if (!__result || broken || men.Count == 0) return; var a = __instance.actor; var w = a != null ? a.activeWeapon : null; if (w == null) return;
                foreach (var m in men) if (m.W == w) { var v = Aircraft(__instance.target); __result = U.Fires(v != null, v != null ? Meters(a, v) : 0f, Time.time - last); return; }
            }
        }
    }
}
