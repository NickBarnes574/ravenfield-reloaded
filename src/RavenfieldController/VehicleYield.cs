// Friendly soldiers on foot stay out of the way of friendly vehicles (Nick, 27 Dec: those who don't fit stand in front of or
// behind the vehicle and get run over). Ten times a second every vehicle with a driver of your side gets a path from
// its speed; whoever stands in it steps aside, whoever is about to walk into it waits. Rules in SquadVehiclesModel.cs.
//   - The step replaces the soldier's walking speed for that moment (AiActorController.Velocity), his path and orders stay.
//   - The game moves AI soldiers without collision, so walls and drops beside him are checked here.
//   - Battle and Spec Ops, single player (in co-op RavenM moves them).
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.SquadVehiclesModel;

namespace RavenfieldController
{
    internal static class VehicleYield
    {
        class Move { public M.Step Step; public Vector3 Out; public float Until; }      // Out = away from the path
        const int Level = 4194305;
        const float Pace = 6f;
        static readonly Dictionary<AiActorController, Move> moves = new Dictionary<AiActorController, Move>();
        static readonly List<AiActorController> gone = new List<AiActorController>();
        static float next; static bool failed;

        public static void Tick()
        {
            if (failed || Time.time < next) return;
            next = Time.time + 0.1f;
            var am = ActorManager.instance; var me = LocalPlayer.actor;
            if (am == null || me == null || GameManager.instance == null || !GameManager.instance.ingame || CoopBridge.Present && CoopBridge.Active) { moves.Clear(); return; }
            try
            {
                foreach (var v in am.vehicles)
                {
                    if (v == null || v.dead || v.isTurret || v.rigidbody == null || !v.gameObject.activeInHierarchy || v.IsAircraft() || !v.HasDriver()) continue;
                    var driver = v.Driver();
                    if (driver == null || driver.team != me.team) continue;
                    Clear(v, driver == me, me.team);
                }
                gone.Clear();
                foreach (var m in moves) if (m.Value.Until < Time.time || m.Key == null || m.Key.actor == null || m.Key.actor.dead) gone.Add(m.Key);
                foreach (var g in gone) moves.Remove(g);
            }
            catch (System.Exception e) { failed = true; moves.Clear(); Plugin.Log.LogWarning("[Vehicles] stepping aside is off: " + e); }
        }

        public static float HalfWidth(Vehicle v) { return Mathf.Max(1f, Mathf.Max(v.ramSize.x, Mathf.Min(v.avoidanceSize.x, v.avoidanceSize.y))); }
        static float HalfLength(Vehicle v) { return Mathf.Max(1.5f, Mathf.Max(v.ramSize.z, Mathf.Max(v.avoidanceSize.x, v.avoidanceSize.y))); }

        static void Clear(Vehicle v, bool mine, int team)
        {
            var vel = v.rigidbody.velocity; vel.y = 0f;
            float speed = vel.magnitude; bool rolling = speed >= M.Rolling;
            if (!rolling && !mine) return;
            var along = rolling ? vel / speed : Flat(v.transform.forward);
            var right = Vector3.Cross(Vector3.up, along);
            float w = HalfWidth(v), l = HalfLength(v), range = l + 6f + speed * M.LookAhead + M.Keep;
            var at = v.transform.position;
            foreach (var a in ActorManager.AliveActorsOnTeam(team))
            {
                if (!a.aiControlled || a.IsSeated() || a.fallenOver || a.parachuteDeployed || a.IsOnLadder()) continue;
                var d = a.Position() - at;
                if (Mathf.Abs(d.y) > 4f || d.x * d.x + d.z * d.z > range * range + w * w) continue;
                var ai = a.controller as AiActorController;
                if (ai == null || ai.IsFollowingScriptedPath()) continue;
                if (speed < M.TooFast && ai.IsEnteringVehicle() && ai.targetVehicle == v) continue;       // he is getting in
                if (!rolling && SquadTactics.PostOf(a) != null) continue;      // you placed him there
                Move old; moves.TryGetValue(ai, out old);
                float side = Vector3.Dot(d, right);
                var step = M.Yield(side, Vector3.Dot(d, along), w, l, speed, !ai.HasPath(), old != null ? old.Step : M.Step.None);
                if (step == M.Step.None) continue;
                var outward = step == M.Step.Hold ? right * Mathf.Sign(side) : step == M.Step.Right ? right : -right;
                if (step != M.Step.Hold && !Open(a.Position(), outward))
                {
                    outward = -outward;                       // a wall or a drop: the other side, else he stays put
                    if (!Open(a.Position(), outward)) continue;
                    step = step == M.Step.Right ? M.Step.Left : M.Step.Right;
                }
                moves[ai] = new Move { Step = step, Out = outward, Until = Time.time + 0.25f };
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.001f ? v.normalized : Vector3.forward; }

        // Free ground one step that way.
        static bool Open(Vector3 p, Vector3 dir)
        {
            if (Physics.Raycast(p + Vector3.up, dir, 1.6f, Level, QueryTriggerInteraction.Ignore)) return false;
            return Physics.Raycast(p + dir * 1.2f + Vector3.up * 1.2f, Vector3.down, 3f, Level, QueryTriggerInteraction.Ignore);
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(AiActorController), "Velocity")]
            [HarmonyPostfix]
            static void Aside(AiActorController __instance, ref Vector3 __result)
            {
                if (moves.Count == 0) return;
                Move m;
                if (!moves.TryGetValue(__instance, out m) || m.Until < Time.time) return;
                if (m.Step != M.Step.Hold) { __result = m.Out * (__instance.Prone() ? Pace * 0.5f : Pace); return; }
                float into = Vector3.Dot(__result, m.Out);
                if (into < 0f) __result -= m.Out * into;
            }

            [HarmonyPatch(typeof(AiActorController), "IsMoving")]
            [HarmonyPostfix]
            static void Moves(AiActorController __instance, ref bool __result)
            {
                Move m;
                if (!__result && moves.Count > 0 && moves.TryGetValue(__instance, out m) && m.Step != M.Step.Hold && m.Until >= Time.time) __result = true;
            }

            // The squad's places around you while you drive: beside the vehicle. The game puts them right behind it.
            [HarmonyPatch(typeof(Squad), "GetFollowerPosition")]
            [HarmonyPostfix]
            static void Follow(Squad __instance, ActorController member, ref Vector3 __result)
            {
                var me = LocalPlayer.actor;
                if (failed || me == null || __instance != LocalPlayer.squad || !me.IsSeated() || CoopBridge.Present && CoopBridge.Active) return;
                var v = me.seat.vehicle;
                if (v == null || v.isTurret || v.IsAircraft()) return;
                var ai = member as AiActorController;
                var right = Vector3.Cross(Vector3.up, Flat(v.transform.forward));
                float side = Vector3.Dot(__result - v.transform.position, right);
                __result += right * (M.Beside(side, HalfWidth(v), ai != null ? ai.squadMemberIndex : 0) - side);
            }
        }
    }
}
