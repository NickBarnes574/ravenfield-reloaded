// First-time control hints, the running part (Nick, 27 Dec). Words, order and timing: HintModel (tested).
//   - A card at the bottom center, under the control prompt and the messages: the button for the device in use, what it does,
//     one line of help. It goes away for the hold prompt, which uses the same place.
//   - Whoever runs a control calls Used(...), so a player who found it alone never gets its hint.
//   - Which ones were shown: BepInEx/config/RavenfieldReloaded.hints.txt, not a setting (Settings > HUD > Show them again).
// Logs "[Hints]".
using System;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;
using M = RavenfieldController.HintModel;

namespace RavenfieldController
{
    internal static class ControlHints
    {
        static ConfigEntry<bool> on;
        static HintPlan plan;
        static bool broken, fight;
        static float hitAt = -999f, nextLook;
        static Hint? shown; static bool usable; static float nextUsable;

        static string FilePath { get { return Path.Combine(BepInEx.Paths.ConfigPath, "RavenfieldReloaded.hints.txt"); } }

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Hud", "FirstTimeHints", true, "The first time you can use something new (squad wheel, PDA, beacon, drones, reviving...), show its button once, in a quiet moment.");
        }

        static HintPlan Plan
        {
            get
            {
                if (plan != null) return plan;
                string[] done = null;
                try { if (File.Exists(FilePath)) done = File.ReadAllLines(FilePath); }
                catch (Exception e) { Plugin.Log.LogWarning("[Hints] " + e.Message); }
                return plan = new HintPlan(done);
            }
        }

        static void Save()
        {
            if (!Plan.Changed) return;
            Plan.Changed = false;
            try { File.WriteAllLines(FilePath, Plan.Lines.ToArray()); }
            catch (Exception e) { Plugin.Log.LogWarning("[Hints] " + e.Message); }
        }

        // The player used this control, however they found it.
        public static void Used(Hint h) { if (Plan.Seen(h)) return; Plan.Used(h); Plugin.Log.LogInfo("[Hints] " + h + " used"); Save(); }

        // Settings.
        public static string Progress { get { return Plan.Count + " of " + M.All.Length + " shown"; } }
        public static void ShowAgain() { Plan.Forget(); Save(); }

        // ================================================================ every frame (Plugin.Update)
        public static void Tick()
        {
            if (broken || on == null) return;
            try
            {
                bool hide = !on.Value || Away();
                if (!hide && SteelInput.GetButton(KB.Fire)) { hitAt = Time.time; fight = true; }
                if (!hide && Time.time >= nextLook) { nextLook = Time.time + 0.5f; fight = Fight(); }
                Plan.Step(Time.unscaledTime, !hide && !fight && !Occupied(), hide || fight, Can);
                if (shown != Plan.Up)
                {
                    if (Plan.Up != null) Plugin.Log.LogInfo("[Hints] " + Plan.Up + " shown");
                    else Plugin.Log.LogInfo("[Hints] " + shown + (Plan.Seen(shown.Value) ? " done" : " cut short, comes back later"));
                    shown = Plan.Up; usable = true; nextUsable = Time.unscaledTime + 0.5f;
                }
                Save();
            }
            catch (Exception e) { broken = true; plan = null; Plugin.Log.LogWarning("[Hints] off until the game restarts: " + e); }
        }

        // Nothing to hint at, or its place is taken.
        static bool Away()
        {
            var gm = GameManager.instance;
            if (gm == null || !gm.ingame || GameManager.gameOver || GameManager.IsPaused() || GameManager.IsSpectating()) return true;
            var c = LocalPlayer.controller;
            return !Wheels.CanOpen() || c == null || !c.inputEnabled || c.inPhotoMode || Plugin.WheelOpen || Plugin.Instance.GameMapOpen || MenuNav.MenuMode || Kit.AnyOpen || Loading.Covering || Blackout.Covering
                || SquadTakeover.Running || So05Drones.FeedShowing || Plugin.ViewHoldProgress > 0f || Revive.Holding;
        }

        // Something else to read, or your hands are full.
        static bool Occupied()
        {
            var a = LocalPlayer.actor;
            return Toast.Showing || Hud.PromptShowing || RadioComms.Showing || a.IsAiming() || ExtraSlots.BinocularsUp || !a.IsSeated() && SquadSwitch.Awkward(a);
        }

        // You were hit or fired, somebody shoots at your squad, or an enemy has seen one of you.
        static bool Fight()
        {
            if (Time.time - hitAt < 5f) return true;
            var me = LocalPlayer.actor; var sq = LocalPlayer.squad;
            if (sq != null) foreach (var m in sq.aiMembers) if (m != null && m.actor != null && !m.actor.dead && m.IsTakingFire()) return true;
            foreach (var x in ActorManager.instance.actors)
            {
                if (x == null || x.dead || !x.aiControlled || x.team == me.team) continue;
                var ai = x.controller as AiActorController;
                if (ai == null || ai.target == null || !ai.HasSpottedTarget()) continue;
                if (ai.target == me || sq != null && sq.members.Contains(ai.target.controller)) return true;
            }
            return false;
        }

        // ================================================================ can it be used right now
        static string Spec(Hint h)
        {
            return M.Spec(h, Plugin.Instance.LegacyHoldMap, Hud.KeyFor(KB.Use), SquadTactics.Key.ToString(), Pda.Key.ToString(), ExtraSlots.BinocularsKey.ToString(), SquadSwitch.Key.ToString(), Silencers.Key.ToString(), Hud.KeyFor(KB.FireMode), GunKit.TorchKey.ToString(), Hud.KeyFor(KB.Aim));
        }

        static bool Can(Hint h)
        {
            if (h == shown && Time.unscaledTime < nextUsable) return usable;       // the one that is up: twice a second is enough
            nextUsable = Time.unscaledTime + 0.5f;
            return usable = PromptModel.Parts(Spec(h), Glyphs.Device) != null && Works(h);
        }

        static bool Works(Hint h)
        {
            var me = LocalPlayer.actor; bool foot = !me.IsSeated();
            bool mates = SquadTactics.Mates().Count > 0, single = !(CoopBridge.Present && CoopBridge.Active);
            switch (h)
            {
                case Hint.Revive: return foot && Revive.SomeoneWaits;
                case Hint.BeaconBack: return Pda.Offered && Beacon.State == BeaconState.Online && Beacon.Distance > Beacon.Range * M.FarFromBeacon;
                case Hint.SquadWheel: return mates;
                case Hint.Vehicles: return single && mates && !foot && me.seat.vehicle != null && !me.seat.vehicle.isTurret;
                case Hint.Beacon: return Pda.Offered && !Beacon.Placed && Beacon.Why() == null;
                case Hint.Pda: return Pda.Offered && Pda.Why() == null;
                case Hint.Support:
                    return foot && ExtraSlots.BinocularsOn && (So02Rewards.AnyAimed
                        || FireSupport.Any && SquadRoles.Block(SquadJob.Radio) == null && (!Pda.Offered || Beacon.State == BeaconState.Online));
                case Hint.Drones: return foot && So05Drones.Any && SquadRoles.Block(SquadJob.Drone) == null;
                case Hint.Mortar: return foot && SquadMortar.Offered && !SquadMortar.Placed && SquadMortar.Why() == null;
                case Hint.Launcher: return foot && me.activeWeapon != null && me.activeWeapon.alternativeWeapons != null && me.activeWeapon.alternativeWeapons.Count > 0;
                case Hint.GunWheel: return foot && (GunKit.HasTorch || GunKit.HasLaser);
                case Hint.ScopeZoom: case Hint.TopDirect: case Hint.SetOff: return false;            // not in a quiet moment but while you look through one (DrawGui)
                case Hint.Switch: return foot && SquadSwitch.Available;
                default:
                    return foot && GameModeBase.activeGameMode is SpecOpsMode && Silencers.On && !Silencers.SquadOn && me.activeWeapon != null && Silencers.Fit(me.activeWeapon) == SilencerFit.Yes;
            }
        }

        // ================================================================ the card (Plugin.OnGUI)
        internal static void DrawGui()
        {
            if (!broken && on != null && on.Value && (Scopes.CanZoom || VehicleSights.CanZoom) && !Plan.Seen(Hint.ScopeZoom)) { ImguiKit.HintCard(Spec(Hint.ScopeZoom), M.Text(Hint.ScopeZoom).Title, M.Text(Hint.ScopeZoom).Line(Glyphs.Device == PromptDevice.Keyboard), 1f); return; }
            if (!broken && on != null && on.Value && Javelin.Looking && !Plan.Seen(Hint.TopDirect)) { ImguiKit.HintCard(Spec(Hint.TopDirect), M.Text(Hint.TopDirect).Title, M.Text(Hint.TopDirect).Line(Glyphs.Device == PromptDevice.Keyboard), 1f); return; }
            if (!broken && on != null && on.Value && Gadgets.CanSetOff && !Plan.Seen(Hint.SetOff)) { ImguiKit.HintCard(Spec(Hint.SetOff), M.Text(Hint.SetOff).Title, M.Text(Hint.SetOff).Line(Glyphs.Device == PromptDevice.Keyboard), 1f); return; }
            if (broken || plan == null || plan.Up == null) return;
            var h = plan.Up.Value; var t = M.Text(h);
            string line = t.Line(Glyphs.Device == PromptDevice.Keyboard);
            if (line.Contains("{0}")) line = line.Replace("{0}", Beacon.Range.ToString("0"));
            ImguiKit.HintCard(Spec(h), t.Title, line, plan.Alpha(Time.unscaledTime));
        }

        internal static class Patches
        {
            [HarmonyPatch(typeof(FpsActorController), "ReceivedDamage")]
            [HarmonyPostfix]
            static void Hit(float damage) { if (damage > 0f) { hitAt = Time.time; fight = true; } }
        }
    }
}
