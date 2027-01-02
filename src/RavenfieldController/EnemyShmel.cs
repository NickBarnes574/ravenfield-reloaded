// An enemy with a Shmel fires it into the building you or your squad hide in. By itself the game uses a launcher against vehicles only and drops a target it no longer
// sees, so he would never fire at a house. Here one who is alerted and has just seen one of yours on foot under a roof (ShmelUse) takes it up, stands still,
// aims at where you are through the wall, and fires once the wall itself is what he hits.
// Your way out: the radio warns you the moment he takes it up, he is marked for as long as he aims, and it takes him ShmelUse.Aim seconds at least. Leave the building,
// get out of his sight for long enough or kill him, and no shot comes. One of them at a time, with a pause after each shot. Without the warning he never fires at people on foot;
// against vehicles he uses it as the game lets him. Log: "[Shmel]". Only those dressed by EnemyGuns are in here, so: our own maps, single player, off with Game.CustomGuns.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using U = RavenfieldController.ShmelUse;

namespace RavenfieldController
{
    internal static class EnemyShmel
    {
        const float Look = 0.25f, After = 1.5f; const int Most = 200, Walls = 1;      // seconds between two looks, and until he puts the empty tube away; log lines; the layer of ground and buildings
        class Man { public Weapon W; public AiActorController Ai; public float NextLook, AwayAt = -1f; public string Said; }

        static readonly List<Man> men = new List<Man>(); static Man busy; static Actor at; static float began, free = -1000f; static int lines; static bool broken, fired;
        static readonly MethodInfo effective = AccessTools.Method(typeof(AiActorController), "SwitchToEffectiveWeapon"), halt = AccessTools.Method(typeof(AiActorController), "Halt");
        static readonly FieldInfo keep = AccessTools.Field(typeof(AiActorController), "keepTargetAction"), seen = AccessTools.Field(typeof(AiActorController), "lastSeenTargetTimestamp"), flees = AccessTools.Field(typeof(AiActorController), "isFleeing");

        public static void Add(Weapon w, Actor a)
        {
            var ai = a.controller as AiActorController; if (ai == null) return; var c = w.configuration;
            // Good against people too, or the game drops them as a target. His rifle stays the better choice: where two are equal the first one wins.
            c.effInfantry = c.effInfantryGroup = Weapon.Effectiveness.Yes; c.diffInfantry = c.diffInfantryGroup = Weapon.Difficulty.Easy; c.effectiveRange = U.Reach;
            men.RemoveAll(m => m.W == null || m.Ai == null); men.Add(new Man { W = w, Ai = ai, NextLook = Time.time + Look });
        }

        static void Say(string s) { if (lines++ < Most) Plugin.Log.LogInfo("[Shmel] " + s); }
        static Man Of(AiActorController ai) { foreach (var m in men) if (ReferenceEquals(m.Ai, ai) && m.W != null) return m; return null; }
        static bool Yours(Actor t) { var c = LocalPlayer.controller; var ai = t.controller as AiActorController; return t == LocalPlayer.actor || c != null && ai != null && ai.squad != null && ai.squad == c.playerSquad; }
        static bool Inside(Actor t) { return Physics.Raycast(t.CenterPosition(), Vector3.up, U.Roof, Walls); }

        static U.Facts See(Man m, Actor a, Actor t)
        {
            var f = new U.Facts { Any = m.W.HasAnyAmmo(), Noticed = !m.Ai.slowTargetDetection, OnFoot = t != null && !t.dead && !t.IsSeated() && !a.IsSeated() && !a.fallenOver && !(bool)flees.GetValue(m.Ai) };
            if (!f.Any || !f.Noticed || !f.OnFoot) return f;
            f.Meters = Vector3.Distance(a.Position(), t.Position()); f.SinceSeen = Time.time - (float)seen.GetValue(m.Ai); f.May = m.Ai.squad == null || m.Ai.squad.MayEngageTarget(t);
            if (f.Meters < U.Near || f.Meters > U.Reach || !f.May) return f;
            f.Inside = Inside(t); if (!f.Inside) return f;
            foreach (var x in ActorManager.AliveActorsInRange(t.Position(), U.Friends)) if (x.team == a.team) { f.FriendsClose = true; break; }
            return f;
        }

        // Every frame (Plugin.LateUpdate).
        public static void Tick()
        {
            if (broken || men.Count == 0) return;
            try
            {
                if (busy != null && (busy.W == null || busy.Ai == null || busy.Ai.actor == null || busy.Ai.actor.dead)) { Say("he is dead, no shot"); busy = null; free = Time.time + U.Again; }
                for (int i = men.Count - 1; i >= 0; i--)
                {
                    var m = men[i]; if (m.W == null || m.Ai == null) { men.RemoveAt(i); continue; }
                    if (Time.time < m.NextLook) continue; m.NextLook = Time.time + Look; var a = m.Ai.actor; if (a == null || a.dead) continue;
                    if (m == busy) Work(m, a); else Idle(m, a);
                }
            }
            catch (Exception e) { broken = true; busy = null; Plugin.Log.LogWarning("[Shmel] stopped, the enemy uses it as the game lets him: " + e); }
        }

        static void Idle(Man m, Actor a)
        {
            if (m.AwayAt > 0f && Time.time >= m.AwayAt) { m.AwayAt = -1f; PutAway(m, a); }
            if (Time.time < free || busy != null) return; var t = m.Ai.HasSpottedTarget() ? m.Ai.target : null; if (t == null || !Yours(t)) return;
            if (!U.Begins(See(m, a, t), Time.time - free, busy != null)) return;
            busy = m; at = t; began = Time.time; fired = false; m.AwayAt = -1f; m.Said = null; Hold(m, a);
            So04Encounters.Say("p eyes", U.Warning(t == LocalPlayer.actor)); a.Highlight(U.Most);
            Say(a.name + " takes it up against " + t.name + " in a building, " + Vector3.Distance(a.Position(), t.Position()).ToString("0") + " m");
        }

        static void Work(Man m, Actor a)
        {
            if (fired) { End(m, a, true); return; }
            var t = m.Ai.target; if (t != at) { Say(a.name + " has another target"); End(m, a, false); return; }
            var f = See(m, a, t); if (U.GoesOn(f, Time.time - began)) { Hold(m, a); return; }
            Say(a.name + " puts it away after " + (Time.time - began).ToString("0") + " s: " + (!f.OnFoot ? "nobody on foot there" : !f.Inside ? f.Meters > U.Reach || f.Meters < U.Near ? "distance " + f.Meters.ToString("0") + " m" : "out of the building" : f.FriendsClose ? "his own people are close" : f.SinceSeen > U.Forget ? "not seen for long" : "no clear shot" + (m.Said != null ? " (" + m.Said + ")" : "")));
            End(m, a, false);
        }

        static void Hold(Man m, Actor a)
        {
            int slot = Array.IndexOf(a.weapons, m.W); if (slot >= 0 && a.activeWeapon != m.W) a.SwitchWeapon(slot);
            var until = (TimedAction)keep.GetValue(m.Ai); until.Start(); keep.SetValue(m.Ai, until); halt.Invoke(m.Ai, new object[] { 1f });
        }
        static void End(Man m, Actor a, bool shot)
        {
            busy = null; at = null; free = Time.time + (shot ? U.Pause : U.Again); a.Highlight(shot ? 6f : 1f); if (shot) m.AwayAt = Time.time + After; else PutAway(m, a);
        }
        static void PutAway(Man m, Actor a) { var t = m.Ai.target; if (a.activeWeapon == m.W && t != null && !t.dead && !t.IsSeated()) effective.Invoke(m.Ai, new object[] { t }); }

        // Is he on it, and does the wall in front of you take the rocket?
        static bool Ready(Man m, Actor a, Actor t)
        {
            var c = t.CenterPosition(); var from = a.WeaponMuzzlePosition(); var want = c - from + m.W.GetLead(a.Position(), t.Position(), t.Velocity()); var to = c - from; float far = to.magnitude;
            float miss = Vector3.Cross(want, m.Ai.FacingDirection().normalized).magnitude; if (Vector3.Dot(want, m.Ai.FacingDirection()) <= 0f) miss = far;
            RaycastHit h; bool any = Physics.Raycast(from, to, out h, far, Walls);
            bool ok = U.Fires(Time.time - began, a.activeWeapon == m.W, m.W.ammo > 0 && !m.W.reloading, far, miss, any ? h.distance : -1f, any ? Vector3.Distance(h.point, c) : 0f);
            m.Said = ok ? null : "points " + miss.ToString("0.0") + " m beside" + (any ? ", " + h.collider.name + " after " + h.distance.ToString("0") + " of " + far.ToString("0") + " m" : ""); return ok;
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "WantsToFire")]
            static void When(AiActorController __instance, ref bool __result)
            {
                if (broken || men.Count == 0) return; var m = Of(__instance); var a = __instance.actor; if (m == null || a == null || a.activeWeapon != m.W) return; var t = __instance.target;
                if (m == busy) { __result = !fired && t != null && t == at && !t.dead && Ready(m, a, t); return; }
                if (__result && t != null && !t.IsSeated()) __result = false;      // people on foot only after a warning
            }
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "Shoot", new[] { typeof(Vector3), typeof(bool) })]
            static void Left(Weapon __instance, bool __result)
            {
                if (!__result || broken || men.Count == 0) return;
                foreach (var m in men) if (ReferenceEquals(m.W, __instance)) { if (m == busy) fired = true; Say(m.Ai.actor.name + " fires" + (m == busy ? " into the building after " + (Time.time - began).ToString("0.0") + " s" : "")); return; }
            }
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "KeepTarget")]
            static void Keep(AiActorController __instance, ref bool __result) { if (!__result && busy != null && !broken && ReferenceEquals(busy.Ai, __instance) && __instance.target == at) __result = true; }
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "UpdateSprintFlag")]
            static void Stands(AiActorController __instance, bool ___isFleeing, ref bool __result) { if (__result && !___isFleeing && busy != null && !broken && ReferenceEquals(busy.Ai, __instance)) __result = false; }
        }
    }
}
