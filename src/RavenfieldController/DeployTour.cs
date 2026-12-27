// UX-04 B0 (0.82.0, developer-only): the in-match capture tour. Shift + review key (Shift+F6) while the deploy
// screen is open walks the deploy workspace (Deploy and Battle Plan tabs, the equipment browser for the primary
// and a gear slot, the loadout presets screen and the preset editor) at each Debug.ReviewResolutions size, saves
// one review shot per state, then restores the resolution, the tab and the screen stack it started from.
// Nick 13 Dec: it must never deploy, change the loadout or saved presets, or leave the player in a bad state:
// pickers are closed through the game's own cancel, the preset editor is closed without saving, and while the
// tour runs Active blocks the deploy click, equipping, applying and saving presets (DeployPatches,
// WeaponPicker.Confirm, PresetStore.Apply/Save). If the deploy screen closes mid-tour it stops and restores.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class DeployTour
    {
        static readonly MethodInfo openSelector = AccessTools.Method(typeof(LoadoutUi), "OpenWeaponSelector");
        static int startW, startH, startDepth;
        static FullScreenMode startMode;
        static bool startTactics, running;
        static SpawnPoint startSpawn;

        // True from start to restore: guards in the deploy, equip and preset paths refuse while it is set.
        public static bool Active => running;

        static void Step(List<KeyValuePair<string, Action>> p, string name, Action a) { p.Add(new KeyValuePair<string, Action>(name, a)); }

        static bool TacticsShown()
        {
            var lo = LoadoutUi.instance;
            return lo != null && BattlePlanUi.instance != null && BattlePlanUi.instance.tacticsPanel != null && BattlePlanUi.instance.tacticsPanel.gameObject.activeSelf;
        }

        public static bool TryStart()
        {
            if (ReviewShots.Running) return true;
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) { Toast.Show("Capture tour: open the deploy screen first"); return false; }
            if (IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) { Toast.Show("Capture tour: close the pause menu first"); return false; }
            if (WeaponPicker.Active) WeaponPicker.Cancel();
            startW = Screen.width; startH = Screen.height; startMode = Screen.fullScreenMode;
            startTactics = TacticsShown();
            // UX-04d: Shift+F6 with the preset manager open shoots only the preset states (targeted review shots).
            bool presetsOnly = PresetsScreen.Instance.IsOpen;
            if (presetsOnly) PresetsScreen.Instance.Close();
            startDepth = Kit.Depth;
            startSpawn = MinimapUi.instance != null ? MinimapUi.instance.selectedSpawnPoint : null;
            running = true;
            string mode = Screens.SpecOpsDeploy ? "specops-" : "";

            var p = new List<KeyValuePair<string, Action>>();
            foreach (var size in CaptureTour.Sizes())
            {
                int w = size.Key, h = size.Value;
                Step(p, ReviewShots.NoShot + "resolution " + w + "x" + h, () => { Base(); Screen.SetResolution(w, h, startMode); ReviewShots.Hold(2.5f); });
                Step(p, mode + "deploy", Base);
                if (presetsOnly)
                {
                    PresetSteps(p);
                    Step(p, ReviewShots.NoShot + "close", Base);
                    continue;
                }
                // Nick 13 Dec: every tour shows the deploy page with each prompt family (glyphs only; nothing else changes).
                Step(p, mode + "deploy-glyphs-xbox", () => { Base(); Glyphs.ForceDevice = PromptDevice.Xbox; ReviewShots.Hold(0.5f); });
                Step(p, mode + "deploy-glyphs-ps4", () => { Base(); Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.5f); });
                Step(p, mode + "deploy-glyphs-pc", () => { Base(); Glyphs.ForceDevice = PromptDevice.Keyboard; ReviewShots.Hold(0.5f); });
                Step(p, ReviewShots.NoShot + "glyphs auto", () => { Base(); Glyphs.ForceDevice = null; });
                Step(p, mode + "deploy-map-zoom", () => { Base(); Screens.TourZoom(2f); ReviewShots.Hold(1.2f); });
                Step(p, ReviewShots.NoShot + "zoom out", () => { Base(); ReviewShots.Hold(0.8f); });
                // Deployment refinement states (proposal 12): scroll top / middle / bottom (real rows, plus display-only
                // copies when the map has fewer than four friendly points), empty, vehicle overflow, both team colours.
                Step(p, mode + "deploy-scroll-top", () => { Base(); Screens.SetTourFixture("list"); ReviewShots.Hold(0.4f); Screens.TourFocusRow(-1); ReviewShots.Hold(0.6f); });
                Step(p, mode + "deploy-scroll-middle", () => { Screens.TourFocusRow(0); ReviewShots.Hold(0.6f); });
                Step(p, mode + "deploy-scroll-bottom", () => { Screens.TourFocusRow(1); ReviewShots.Hold(0.6f); });
                Step(p, mode + "deploy-empty", () => { Base(); Screens.SetTourFixture("empty"); ReviewShots.Hold(0.8f); });
                Step(p, mode + "deploy-vehicles-overflow", () => { Base(); Screens.SetTourFixture("vehicles"); ReviewShots.Hold(0.6f); });
                Step(p, mode + "deploy-team-eagle", () => { Base(); Screens.SetTourFixture("eagle"); ReviewShots.Hold(0.6f); });
                Step(p, mode + "deploy-team-raven", () => { Base(); Screens.SetTourFixture("raven"); ReviewShots.Hold(0.6f); });
                Step(p, mode + "deploy-loadout-region", () => { Base(); Screens.DeployFocusRegion(DeployRegion.Loadout); });
                if (Screens.BattlePlanAllowed) Step(p, mode + "battle-plan", () => { Base(); LoadoutUi.instance.ShowTacticsTab(); });
                Step(p, ReviewShots.NoShot + "deploy tab", Base);
                // UX-04c list browser: one slot per kind, then each list state on a fresh picker (fixtures only
                // set in-memory flags on that picker's items; nothing is equipped, favorited or saved).
                Step(p, "equipment-primary", () => { Base(); Open(0); ReviewShots.Hold(0.6f); });
                Step(p, "equipment-glyphs-xbox", () => { Glyphs.ForceDevice = PromptDevice.Xbox; ReviewShots.Hold(0.4f); });
                Step(p, "equipment-glyphs-ps4", () => { Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.4f); });
                Step(p, "equipment-glyphs-pc", () => { Glyphs.ForceDevice = PromptDevice.Keyboard; ReviewShots.Hold(0.4f); });
                Step(p, ReviewShots.NoShot + "equipment glyphs auto", () => { Glyphs.ForceDevice = null; Base(); });
                Step(p, "equipment-secondary", () => { Base(); Open(1); ReviewShots.Hold(0.6f); });
                Step(p, "equipment-gear", () => { Base(); Open(2); ReviewShots.Hold(0.6f); });
                Step(p, "equipment-gear-large", () => EqState("large-gear"));
                Step(p, "equipment-extra-grenade", () => { Base(); ExtraSlots.OpenPicker(ExtraSlots.Kind.Grenade); ReviewShots.Hold(0.6f); });
                foreach (var st in new[] { "tag", "search", "source", "favorites", "favorites-empty", "recent", "empty", "restricted", "filter-hides-equipped", "rail-focus", "tags-scrolled", "source-list", "large" })
                {
                    string state = st;
                    Step(p, ReviewShots.NoShot + "open primary", () => { Base(); Open(0); ReviewShots.Hold(0.5f); });
                    Step(p, "equipment-" + state, () => EqState(state));
                }
                Step(p, ReviewShots.NoShot + "cancel picker", Base);
                PresetSteps(p);
                Step(p, ReviewShots.NoShot + "close", Base);
            }
            Step(p, ReviewShots.NoShot + "restore", Restore);
            ReviewShots.Run(p, Restore);
            Toast.Show("Deploy capture tour started: " + CaptureTour.Sizes().Count + " resolutions. Hands off until it says done");
            return true;
        }

        // UX-04d preset manager states. Fixtures are display-only (PresetsScreen.TourState); the save form and the
        // apply confirm are shown, never confirmed: saving and applying are refused while the tour runs.
        static void PresetSteps(List<KeyValuePair<string, Action>> p)
        {
            Step(p, "presets", () => { Base(); PresetsScreen.Show(); ReviewShots.Hold(0.4f); });
            Step(p, "presets-glyphs-xbox", () => { Glyphs.ForceDevice = PromptDevice.Xbox; ReviewShots.Hold(0.4f); });
            Step(p, "presets-glyphs-ps4", () => { Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.4f); });
            Step(p, "presets-glyphs-pc", () => { Glyphs.ForceDevice = PromptDevice.Keyboard; ReviewShots.Hold(0.4f); });
            Step(p, ReviewShots.NoShot + "presets glyphs auto", () => { Glyphs.ForceDevice = null; });
            Step(p, "presets-current-loadout", () => PsState("save-row"));
            Step(p, ReviewShots.NoShot + "presets first row", () => { Base(); PresetsScreen.Show(); });
            Step(p, "presets-more", () => PsState("more"));
            Step(p, "presets-incompatible", () => { Base(); PresetsScreen.Show(); PsState("incompatible"); });
            Step(p, "presets-apply-confirm", () => { Base(); PresetsScreen.Show(); PsState("apply-confirm"); });
            Step(p, "presets-empty", () => { Base(); PresetsScreen.Show(); PsState("empty"); });
            Step(p, "presets-filtered-empty", () => { Base(); PresetsScreen.Show(); PsState("filtered-empty"); });
            Step(p, "preset-save-form", () => { Base(); PresetsScreen.Show(); PsState("save-form"); });
            Step(p, "preset-save-form-glyphs-ps4", () => { Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.4f); });
            Step(p, ReviewShots.NoShot + "save form glyphs auto", () => { Glyphs.ForceDevice = null; });
            Step(p, "preset-save-duplicate", () => { Base(); PresetsScreen.Show(); PsState("save-duplicate"); });
            Step(p, "preset-save-replace-confirm", () => { if (PresetSaveForm.Instance.IsOpen) PresetSaveForm.Instance.TourSave(); ReviewShots.Hold(0.4f); });
            Step(p, "preset-editor", () =>
            {
                Base();
                PresetStore.EnsureLoaded();
                if (PresetStore.All.Count > 0) PresetEditor.Edit(PresetStore.All[0], null);   // closed by Base without saving
            });
            Step(p, "preset-slot-browser", () => { if (PresetEditor.Instance.IsOpen) PresetEditor.Instance.TourPick(0); ReviewShots.Hold(0.5f); });   // over the editor: closed by Base, never saved
            Step(p, "preset-icon-picker", () =>
            {
                Base();
                PresetStore.EnsureLoaded();
                var pr = PresetStore.All.Count > 0 ? PresetStore.All[0] : null;
                PresetIconPicker.Show(pr != null ? pr.Name : "Assault", "2 / 5", pr != null ? pr.Icon : "loadout.recon", null);   // no callback: nothing saved
                Screens.TourFocusIcon("loadout.medic");
            });
        }

        static void PsState(string state)
        {
            if (PresetsScreen.Instance.IsOpen) PresetsScreen.Instance.TourState(state);
            else Plugin.Log.LogWarning("[DeployTour] presets screen not open for " + state);
            ReviewShots.Hold(0.5f);
        }

        static void EqState(string state)
        {
            if (EquipmentBrowser.Instance.IsOpen) EquipmentBrowser.Instance.View.TourState(state);
            else Plugin.Log.LogWarning("[DeployTour] equipment browser not open for " + state);
            ReviewShots.Hold(0.5f);
        }

        static void Open(int slot)
        {
            if (openSelector != null && LoadoutUi.instance != null) openSelector.Invoke(LoadoutUi.instance, new object[] { slot });
        }

        // Back to the plain Deploy tab: pickers cancelled, Reloaded screens opened by the tour closed (never saved).
        static void Base()
        {
            if (!LoadoutUi.IsOpen()) { Plugin.Log.LogWarning("[DeployTour] deploy screen closed, stopping"); ReviewShots.Stop(); return; }
            if (WeaponPicker.Active) WeaponPicker.Cancel();
            else if (LoadoutUi.instance != null) LoadoutUi.instance.CancelWeaponSelection();
            int guard = 0;
            while (Kit.Depth > startDepth && Kit.Top != null && guard++ < 10) Kit.Top.Close();
            if (TacticsShown()) LoadoutUi.instance.ShowDeploymentTab();
            Screens.TourZoom(1f);
            if (Screens.TourFixture != null) Screens.SetTourFixture(null);
            var first = Screens.DeploySpawnFocus();   // back on the spawn list, as ordinary deployment opens
            if (first != null) MenuNav.RequestFocus(first);
        }

        static void Restore()
        {
            Glyphs.ForceDevice = null;
            try
            {
                if (LoadoutUi.IsOpen())
                {
                    Base();
                    if (startTactics) LoadoutUi.instance.ShowTacticsTab();
                }
                Screens.ZoomReset();
                Screens.SetTourFixture(null);
                if (startSpawn != null && MinimapUi.instance != null && startSpawn.owner == GameManager.PlayerTeam()) MinimapUi.SelectSpawnPoint(startSpawn);
                if (Screen.width != startW || Screen.height != startH || Screen.fullScreenMode != startMode) Screen.SetResolution(startW, startH, startMode);
                ReviewShots.Hold(1.5f);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Deploy capture tour restore: " + e.Message); }
            running = false;
        }

        // Refusal used by the guarded paths while the tour runs.
        public static bool Refuse(string what)
        {
            if (!running) return false;
            Plugin.Log.LogInfo("[DeployTour] refused during the tour: " + what);
            return true;
        }
    }
}
