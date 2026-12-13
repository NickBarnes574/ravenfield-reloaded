// Arcade HUD revision (Nick 12 Dec 2026): occasional HQ radio outside Spec Ops, shown on the existing radio device
// (RadioComms restyles the game's IngameDialog: same card, portraits, cast, typewriter, blips and grain). Adapter for
// HqRadioModel: reads real game events, offers them to the scheduler, and prints the chosen line with the game's
// own dialog. Spec Ops is left entirely to the game's script (and co-op radio routing).
//
// Events:
//  - an objective changes hands (CapturePoint.SetOwner): runs on every co-op machine alike (the guest's RavenM
//    applies the host's owners with the same call), so no packet is needed and both read the same line;
//  - a friendly soldier acquires an enemy tank or aircraft (AiActorController.SetTarget, after the game's own
//    sight checks; the squad's ordered target and stealth "detecting" are skipped). Bots run on the host, so in
//    co-op only the host hears intel. TEMPORARY CO-OP LIMITATION (Nick 12 Dec): no RavenM packet for it
//    until networking scope is approved;
//  - a team's Battle reinforcements fall under a quarter.
// Lines name an objective, never "your position". Developer trace: [Debug] HqRadioTrace.
using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class HqRadio
    {
        static ConfigEntry<HqLevel> level;
        static ConfigEntry<bool> trace;
        static readonly HqScheduler sched = new HqScheduler();
        static GameModeBase seenMode;
        static IngameDialog seenDialog;
        static readonly int[] mostTickets = { -1, -1 };
        static readonly bool[] lowSaid = new bool[2];
        static float lastDialogSeen = float.NegativeInfinity;
        static readonly FieldInfo visibleField = AccessTools.Field(typeof(IngameDialog), "isVisible");
        static readonly FieldInfo battleTickets = AccessTools.Field(typeof(BattleMode), "tickets");

        internal static bool Speaking;   // RadioComms.OnPrint: the line being printed is ours (portrait + role)
        public static HqLevel Level => level != null ? level.Value : HqLevel.Normal;

        public static void Bind(ConfigFile c)
        {
            level = c.Bind("Hud", "HqRadio", HqLevel.Normal, "HQ radio outside Spec Ops, on the radio device: an occasional message when an objective changes hands, when friendly troops spot enemy armor or aircraft (single player and co-op host), and when reinforcements run low. Low: objectives and reinforcements only. Off: none. Spec Ops keeps the game's own radio.");
            trace = c.Bind("Debug", "HqRadioTrace", false, "Developer only: log every HQ radio event and why it was said or dropped.");
        }

        static bool Applies()
        {
            var gm = GameManager.instance;
            if (gm == null || !gm.ingame) return false;
            var mode = GameModeBase.activeGameMode;
            return mode != null && !(mode is SpecOpsMode) && IngameDialog.instance != null;
        }

        static void Trace(string s) { if (trace != null && trace.Value) Plugin.Log.LogInfo("[HQ] " + s); }

        // Every frame (Plugin.Update).
        public static void Tick()
        {
            var mode = GameModeBase.activeGameMode;
            var dlg = IngameDialog.instance;
            if (!ReferenceEquals(mode, seenMode) || !ReferenceEquals(dlg, seenDialog))
            {
                seenMode = mode; seenDialog = dlg;
                sched.Reset(Time.time);
                mostTickets[0] = mostTickets[1] = -1; lowSaid[0] = lowSaid[1] = false;
                lastDialogSeen = float.NegativeInfinity;
                Trace("match state cleared");
            }
            if (!Applies() || Level == HqLevel.Off) return;

            ReadTickets(mode);
            bool busy = DialogShowing(dlg);
            if (busy) lastDialogSeen = Time.time;
            var a = LocalPlayer.actor;
            bool canSpeak = !busy && Time.time - lastDialogSeen > 3f && !GameManager.gameOver && a != null && !a.dead;
            var e = sched.Next(Level, Time.time, canSpeak);
            if (e != null) Speak(e, false);
        }

        static bool DialogShowing(IngameDialog d)
        {
            if (d == null) return false;
            try
            {
                if (IngameDialog.IsActorTalking()) return true;
                return d.dialogContainer != null && d.dialogContainer.activeSelf && (visibleField == null || (bool)visibleField.GetValue(d));
            }
            catch { return false; }
        }

        static void ReadTickets(GameModeBase mode)
        {
            var bm = mode as BattleMode;
            if (bm == null || battleTickets == null) return;
            int[] t;
            try { t = battleTickets.GetValue(bm) as int[]; } catch { return; }
            if (t == null || t.Length != 2) return;
            int me = LocalPlayer.actor != null ? LocalPlayer.actor.team : 0;
            for (int i = 0; i < 2; i++)
            {
                if (t[i] > mostTickets[i]) mostTickets[i] = t[i];
                if (!lowSaid[i] && HqRadioModel.TicketsLow(t[i], mostTickets[i]))
                {
                    lowSaid[i] = true;
                    Offer(new HqEvent { Kind = i == me ? HqKind.ReinforcementsLow : HqKind.EnemyReinforcementsLow, Time = Time.time });
                }
            }
        }

        static void Offer(HqEvent e)
        {
            bool ok = sched.Offer(e, Level, Time.time);
            Trace(e.Kind + " " + (e.Objective ?? "") + (e.ContactKey != null ? " (" + e.What + " " + e.Meters + " m " + e.Direction + ")" : "") + " -> " + (ok ? "queued" : "dropped: " + sched.LastReason));
        }

        static string ObjectiveName(SpawnPoint sp)
        {
            if (sp == null) return null;
            string n = SpawnModel.TitleCase(sp.shortName ?? "");
            if (n.Length > 0) return n;
            var cp = sp as CapturePoint;
            string l = cp != null ? Screens.LetterOf(cp) : null;
            return string.IsNullOrEmpty(l) ? null : "objective " + l;
        }

        // ---------- events ----------
        internal static void OnOwner(CapturePoint cp, int was, int now)
        {
            if (!Applies() || cp == null || was == now) return;
            var a = LocalPlayer.actor;
            if (a == null) return;
            int p = a.team;
            HqKind k;
            if (now == p) k = HqKind.Secured;
            else if (was == p) k = now < 0 ? HqKind.Neutralized : HqKind.Lost;
            else return;   // enemy news about a point we never held: not ours to report
            string name = ObjectiveName(cp);
            if (name == null) return;
            Offer(new HqEvent { Kind = k, Objective = name, Time = Time.time });
        }

        internal static void OnTarget(AiActorController ai, Actor target)
        {
            if (Level != HqLevel.Normal || ai == null || target == null || !Applies()) return;
            var me = ai.actor; var player = LocalPlayer.actor;
            if (me == null || player == null || me.team != player.team || target.team == me.team || target.dead) return;
            var tt = target.GetTargetType();
            if (tt != Actor.TargetType.Armored && tt != Actor.TargetType.Air && tt != Actor.TargetType.AirFastMover) return;
            // Legitimate sighting only: the game really set it (not a refused swap), it is spotted (not stealth
            // "detecting"), and it is not the target the player's squad was ordered onto.
            if (!ReferenceEquals(ai.GetTarget(), target) || !ai.HasSpottedTarget()) return;
            if (ai.squad != null && ReferenceEquals(ai.squad.attackTarget, target)) return;

            Vector3 pos = target.Position();
            SpawnPoint best = null; float bestD = float.MaxValue;
            var am = ActorManager.instance;
            if (am == null || am.spawnPoints == null) return;
            foreach (var sp in am.spawnPoints)
            {
                if (sp == null || !sp.gameObject.activeInHierarchy) continue;
                Vector3 d3 = pos - sp.transform.position; d3.y = 0f;
                float d = d3.magnitude;
                if (d < bestD) { bestD = d; best = sp; }
            }
            string name = ObjectiveName(best);
            if (name == null || bestD > 900f) return;   // no clear reference point: say nothing rather than something vague
            Vector3 off = pos - best.transform.position;
            var v = target.IsSeated() ? target.seat.vehicle : null;
            Offer(new HqEvent
            {
                Kind = tt == Actor.TargetType.Armored ? HqKind.EnemyArmor : HqKind.EnemyAir,
                What = tt == Actor.TargetType.Armored ? "armor" : tt == Actor.TargetType.AirFastMover ? "aircraft" : "helicopter",
                Objective = name, Meters = HqRadioModel.RoundMeters(bestD), Direction = HqRadioModel.Direction(off.x, off.z),
                ContactKey = v != null ? "v" + v.GetInstanceID() : "a" + target.GetInstanceID(),
                Time = Time.time,
            });
        }

        // ---------- output ----------
        static void Speak(HqEvent e, bool test)
        {
            var a = LocalPlayer.actor;
            int team = a != null ? a.team : 0;
            bool recon = HqRadioModel.Speaker(e.Kind) == HqSpeaker.Recon;
            string pose = recon ? "p eyes" : team == 1 ? "p unknown" : "p advisor";
            string text = HqRadioModel.Line(e, n => UnityEngine.Random.Range(0, n));
            if (text == null) return;
            bool script = RadioComms.ScriptOn;
            string name = script ? RadioScript.NameOf(RadioScript.RoleOf(pose, ""), "", Callsign.Value) : (recon ? "EYES" : "");
            Speaking = true;
            try { IngameDialog.PrintActorText(pose, text, name ?? ""); }
            finally { Speaking = false; }
            IngameDialog.HideAfter(HqRadioModel.HoldSeconds(text));
            Plugin.Log.LogInfo("[HQ] " + (test ? "test " : "") + e.Kind + ": \"" + text + "\"");
        }

        // Developer capture (HudShots): one real transmission through the normal output path, using a real objective.
        internal static void TestTransmission()
        {
            if (IngameDialog.instance == null) return;
            string name = null;
            var am = ActorManager.instance;
            if (am != null && am.spawnPoints != null)
                foreach (var sp in am.spawnPoints) { name = ObjectiveName(sp as CapturePoint); if (name != null) break; }
            Speak(new HqEvent { Kind = HqKind.Secured, Objective = name ?? "the objective", Time = Time.time }, true);
        }
    }

    [HarmonyPatch(typeof(CapturePoint), nameof(CapturePoint.SetOwner))]
    internal static class HqOwnerPatch
    {
        static void Prefix(CapturePoint __instance, out int __state) { __state = __instance != null ? __instance.owner : -2; }
        static void Postfix(CapturePoint __instance, int team, bool initialOwner, int __state)
        {
            if (initialOwner) return;
            try { HqRadio.OnOwner(__instance, __state, team); } catch (Exception e) { Plugin.Log.LogDebug("[HQ] owner: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(AiActorController), "SetTarget")]
    internal static class HqTargetPatch
    {
        static void Postfix(AiActorController __instance, Actor target)
        {
            try { HqRadio.OnTarget(__instance, target); } catch (Exception e) { Plugin.Log.LogDebug("[HQ] target: " + e.Message); }
        }
    }
}
