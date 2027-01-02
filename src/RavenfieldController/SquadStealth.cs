// Bigger squads get noticed sooner (rules, numbers and texts: SquadStealthModel.cs). Single-player Spec Ops, Native and Enhanced.
// Only the slow detection of enemies who don't know about you changes: the distance they test and how fast their meter fills. The
// game's own rules stay (25 m close, prone, night, fog, view cone, loud shots). Alerted enemies, vehicles, dogs and drones: unchanged.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.SquadStealthModel;

namespace RavenfieldController
{
    internal static class SquadStealth
    {
        static readonly Dictionary<Actor, float> factors = new Dictionary<Actor, float>();
        static SpecOpsMode match; static bool on, broken; static float next; static int logged;
        static float now = 1f;                             // for the pair the game is looking at right now

        static void Reset() { factors.Clear(); now = 1f; next = 0f; logged = 0; broken = false; }
        static bool Allowed { get { return So01Director.SquadSizeOn && !(CoopBridge.Present && CoopBridge.Active) && !GameManager.IsSpectating(); } }

        // Every frame from Plugin.Update.
        public static void Tick(SpecOpsMode mode)
        {
            if (!ReferenceEquals(mode, match)) { Reset(); match = mode; on = mode != null && Allowed; }
            if (match == null || !on || broken || Time.time < next) return;
            next = Time.time + M.Tick;
            try
            {
                factors.Clear(); if (match.attackerActors == null) return;
                // In a vehicle the vehicle is what they see, and the game has its own value for that.
                var men = match.attackerActors.Where(a => a != null && !a.dead && !a.IsSeated()).ToList();
                var groups = M.Groups(men.Select(a => { var p = a.Position(); return new[] { p.x, p.z }; }).ToList());
                for (int i = 0; i < men.Count; i++) factors[men[i]] = M.Factor(groups[i]);
                int most = groups.Length > 0 ? groups.Max() : 0;
                if (most == logged || most == 0) return;
                logged = most; string s = "largest group on foot " + most + ", noticed at x" + M.Factor(most).ToString("0.0");
                Plugin.Log.LogInfo("[Stealth] " + s); So01Director.Write("[" + So01Director.Now() + "] squad size: " + s);
            }
            catch (Exception e) { broken = true; factors.Clear(); now = 1f; Plugin.Log.LogWarning("[Stealth] stopped for this match (the game's own values): " + e); }
        }

        // Squad screen, "" = the rule is off.
        internal static string Brief(int mates)
        {
            return Allowed ? M.Brief(mates + 1, GameManager.GameParameters().nightMode ? SpecOpsMode.DETECTION_DISTANCE_NIGHT : SpecOpsMode.DETECTION_DISTANCE_DAY) : "";
        }
        internal static bool Active { get { return Allowed; } }

        internal static class Patches
        {
            // The game goes through every pair here; the two below run inside it.
            [HarmonyPatch(typeof(ActorManager), "UpdateSight")]
            [HarmonyPrefix]
            static void Pair(Actor source, Actor target)
            {
                now = 1f; if (VehicleKits.AnyQuiet && source != null && target != null && source.aiControlled && source.team != target.team && target.IsSeated()) { float q = VehicleKits.Seen(target.seat.vehicle); var who = source.controller as AiActorController; if (q < 1f && who != null && who.slowTargetDetection) now = q; return; }      // on a motorcycle with a quiet exhaust
                if (factors.Count == 0 || source == null || target == null || !source.aiControlled) return;
                float f; if (!factors.TryGetValue(target, out f) || source.team == target.team) return;
                var ai = source.controller as AiActorController; if (ai != null && ai.slowTargetDetection) now = f;
            }
            [HarmonyPatch(typeof(ActorManager), "UpdateSight")]
            [HarmonyPostfix]
            static void Done() { now = 1f; }

            // As if the group were that much closer.
            [HarmonyPatch(typeof(AiActorController), "CanSeeActorFog")]
            [HarmonyPrefix]
            static void Distance(ref float modifiedDistance) { if (now != 1f) modifiedDistance /= now; }

            [HarmonyPatch(typeof(AiActorController), "OnSeesEnemy")]
            [HarmonyPrefix]
            static void Speed(ref float detectionSpeedMultiplier) { if (now != 1f) detectionSpeedMultiplier *= now; }
        }
    }
}
