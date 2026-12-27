// Reloaded death card (v0.59, L02, wireframes Death1Killer / Death2NoKiller).
// Replaces the game's kill camera canvas ("KILLED BY ...", "OOPSIE...", paint splat) and the respawn countdown
// text with one card while you are dead and the deploy screen is closed. Facts are the game's own, taken at
// the moment of death (KillCamera.Show / ShowSuicide); the countdown is the game's TimeToPlayerRespawn at your
// selected spawn. Nothing about respawn timing or input changes: RT is still the game's Fire (ready to respawn).
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Death
    {
        static ConfigEntry<bool> enabled, killCam;
        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Hud", "DeathCard", true, "Reloaded death screen: who killed you, with what and from how far, and where you will redeploy. Off keeps the game's kill camera and countdown.");
            killCam = c.Bind("Hud", "KillCamPicture", true, "Death screen: show the game's kill camera picture of your killer.");
        }
        public static bool Enabled => enabled == null || enabled.Value;
        static bool KillCam => killCam == null || killCam.Value;

        internal static readonly DeathFacts facts = new DeathFacts();
        static Color killerColor;
        static bool dying;           // set by the death, cleared when you are alive again

        static GameObject root, scrim, card, camBox, countBox;
        static Image bar;
        static RawImage cam;
        static Text caption, title, detail, countCap, countValue;
        static RectTransform promptRow;
        static string promptKey = "";

        // ---------- game hooks ----------
        internal static void OnDie() { facts.HasKiller = false; facts.Killer = facts.Weapon = facts.Vehicle = ""; facts.Distance = -1f; }
        internal static void AfterDie() { dying = true; }

        internal static void OnKiller(Actor killer)
        {
            try
            {
                facts.HasKiller = killer != null;
                if (killer == null) return;
                facts.Killer = killer.name;
                killerColor = Screens.TeamColorOf(killer.team);
                facts.Vehicle = killer.IsSeated() && killer.seat != null ? Tactical.VehicleName(killer.seat.vehicle) : "";
                var w = killer.activeWeapon;
                facts.Weapon = w == null ? "" : !string.IsNullOrEmpty(w.displayName) ? w.displayName : w.gameObject.name.Replace("(Clone)", "").Trim();
                var me = LocalPlayer.actor;
                facts.Distance = me != null ? Vector3.Distance(me.transform.position, killer.transform.position) : -1f;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Death] killer facts: " + e.Message); }
        }

        // UX-05a gameplay tour: the card with fixture killer facts over the live game (never while really dead).
        static bool preview;
        internal static void TourPreview(bool show)
        {
            if (show == preview) return;
            preview = show;
            if (show)
            {
                facts.HasKiller = true; facts.Killer = "Raven Rifleman (fixture)"; facts.Weapon = "AK-47"; facts.Vehicle = ""; facts.Distance = 84f;
                killerColor = Theme.TeamRaven;
            }
            else if (root != null) root.SetActive(false);
        }

        // True while the card replaces the game's death UI (the patches keep the game's canvases off then).
        public static bool Replacing => Enabled && dying;

        // ---------- per frame ----------
        public static void Tick()
        {
            var a = LocalPlayer.actor;
            if (a == null || !a.dead) dying = false;
            bool show = Enabled && (dying || preview) && a != null && !GameManager.gameOver && !GameManager.IsSpectating()
                && !LoadoutUi.IsOpen() && !(IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) && !Kit.AnyOpen && !Loading.Covering
                && GameModeBase.activeGameMode != null;
            if (!show) { if (root != null && root.activeSelf) root.SetActive(false); return; }
            try
            {
                if (root == null) Build();
                if (!root.activeSelf) { root.SetActive(true); Fill(); Place(); }
                UpdateCountdown();
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Death] " + e); if (root != null) root.SetActive(false); dying = false; }
        }

        static void Fill()
        {
            bar.color = facts.HasKiller ? killerColor : Theme.TeamNeutral;
            caption.text = DeathModel.Caption(facts).ToUpperInvariant();
            title.text = DeathModel.Title(facts);
            title.gameObject.SetActive(title.text.Length > 0);
            detail.text = DeathModel.Detail(facts);
            detail.gameObject.SetActive(detail.text.Length > 0);
            Texture tex = null;
            Rect uv = new Rect(0, 0, 1, 1);
            if (facts.HasKiller && KillCam && KillCamera.instance != null && KillCamera.instance.killcamImage != null)
            { tex = KillCamera.instance.killcamImage.texture; uv = KillCamera.instance.killcamImage.uvRect; }
            cam.texture = tex; cam.uvRect = uv;
            camBox.SetActive(tex != null);
        }

        // Top-left as in the wireframe; in Spec Ops the objectives panel owns the top-left corner, so the card
        // moves down to the vertical middle (deviation, documented).
        static void Place()
        {
            var crt = (RectTransform)card.transform;
            bool spec = Objectives.Active;
            crt.anchorMin = crt.anchorMax = new Vector2(0, spec ? 0.5f : 1f);
            crt.pivot = new Vector2(0, spec ? 0.5f : 1f);
            crt.anchoredPosition = new Vector2(Tokens.Metrics.PageInset, spec ? 0f : -200f);
        }

        static void UpdateCountdown()
        {
            var gm = GameModeBase.activeGameMode;
            bool respawn = gm.allowDefaultRespawn;
            // Spec Ops squad takeover: the same panel says who takes command; the card steps aside once the view moves to him.
            facts.TakeoverBy = SquadTakeover.NextName;
            bool takeover = facts.TakeoverBy.Length > 0, clear = takeover && SquadTakeover.Viewing;
            if (card.activeSelf == clear) { card.SetActive(!clear); scrim.SetActive(!clear); }
            facts.ReviveBy = takeover ? "" : Revive.Helper;
            bool help = facts.ReviveBy.Length > 0;
            facts.CanTakeOver = help && SquadTakeover.CanTakeOver(gm as SpecOpsMode);
            bool count = respawn || takeover || help;
            if (countBox.activeSelf != count) countBox.SetActive(count);
            var ctrl = LocalPlayer.controller as FpsActorController;
            SpawnPoint sp = null;
            try { sp = MinimapUi.SelectedSpawnPoint(); } catch { }
            facts.SpawnOnMap = sp != null && sp.owner == GameManager.PlayerTeam();
            facts.Spawn = facts.SpawnOnMap ? (Screens.LetterOf(sp) ?? sp.shortName) : "";
            bool wasAccepted = facts.Accepted;
            facts.Accepted = !preview && ctrl != null && ctrl.hasAcceptedLoadoutAfterDeath;   // the tour fixture shows the not-yet-accepted prompts (RT Redeploy)
            if (facts.Accepted && !wasAccepted && UnityEngine.Time.unscaledTime - DeployPatches.DeployedAt > 1f) UxJourney.Note("DEPLOY", "death card redeploy at " + facts.Spawn);   // UX-04 journey counts
            facts.ShowTime = gm.ShowRemainingTimeToPlayerSpawn();
            facts.Seconds = facts.ShowTime ? gm.TimeToPlayerRespawn() : 0;
            string c, v;
            DeathModel.Countdown(facts, out c, out v);
            countCap.text = c.ToUpperInvariant(); countValue.text = v;

            var prompts = respawn ? DeathModel.Prompts(facts, Hud.KeyFor(SteelInput.KeyBinds.Fire), Hud.KeyFor(SteelInput.KeyBinds.OpenLoadout)) : new List<KeyValuePair<string, string>>();
            if (facts.CanTakeOver) prompts.Add(new KeyValuePair<string, string>(GamePrompt.Spec(GamePromptKind.Single, "Use", null, Hud.KeyFor(SteelInput.KeyBinds.Use)), "Take over a squadmate instead"));
            string key = "";
            foreach (var p in prompts) key += p.Key + "=" + p.Value + ";";
            if (key == promptKey) return;
            promptKey = key;
            Kit.Clear(promptRow);
            foreach (var p in prompts) Kit.Prompt(promptRow, p.Key, p.Value, true);
        }

        // ---------- build ----------
        static void Build()
        {
            root = Kit.MakeCanvas("RF Death", 4);   // under the Reloaded HUD (5): the objectives bar stays above the scrim
            Kit.TrackMenuScale(root.GetComponent<CanvasScaler>());
            root.GetComponent<GraphicRaycaster>().enabled = false;
            scrim = Kit.Place(Kit.Child("Scrim", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Img(scrim, Theme.PauseScrim, false);

            // Card, top-left: team-colored bar, kill cam picture, caption / killer / detail.
            card = Kit.Child("Card", root.transform);
            var crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0, 1); crt.pivot = new Vector2(0, 1);
            crt.anchoredPosition = new Vector2(Tokens.Metrics.PageInset, -200);
            Kit.Img(card, Theme.Surface, true); KitHousing.Round(card);
            var hl = card.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(20, 16, 16, 16); hl.spacing = 18; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var fit = card.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var barGo = Kit.Child("Bar", card.transform);
            var ble = barGo.AddComponent<LayoutElement>(); ble.ignoreLayout = true;
            var brt = (RectTransform)barGo.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 0.5f);
            brt.offsetMin = Vector2.zero; brt.offsetMax = new Vector2(4, 0);   // 4 px edge bar, as in the wireframe
            bar = Kit.Img(barGo, Theme.TeamNeutral, false);

            camBox = Kit.Child("Kill cam", card.transform);
            Kit.Img(camBox, Theme.Thumbnail, false);
            camBox.AddComponent<RectMask2D>();
            var cle = camBox.AddComponent<LayoutElement>(); cle.preferredWidth = cle.preferredHeight = 200;
            var camGo = Kit.Place(Kit.Child("Picture", camBox.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            cam = camGo.AddComponent<RawImage>(); cam.raycastTarget = false;

            var col = Kit.Child("Text", card.transform);
            var vl = col.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 6; vl.childAlignment = TextAnchor.MiddleLeft;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = vl.childForceExpandHeight = false;
            col.AddComponent<LayoutElement>().minWidth = 300;
            caption = Kit.Txt(Kit.Child("Caption", col.transform), "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            title = Kit.Txt(Kit.Child("Killer", col.transform), "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
            detail = Kit.Txt(Kit.Child("Detail", col.transform), "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);

            // Countdown, bottom center.
            countBox = Kit.Child("Countdown", root.transform);
            var nrt = (RectTransform)countBox.transform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0); nrt.pivot = new Vector2(0.5f, 0);
            nrt.anchoredPosition = new Vector2(0, 110);
            Kit.Img(countBox, Theme.Surface, true); KitHousing.Round(countBox);
            var cv = countBox.AddComponent<VerticalLayoutGroup>();
            cv.padding = new RectOffset(24, 24, 12, 14); cv.spacing = 6; cv.childAlignment = TextAnchor.MiddleCenter;
            cv.childControlWidth = cv.childControlHeight = true; cv.childForceExpandWidth = cv.childForceExpandHeight = false;
            var cfit = countBox.AddComponent<ContentSizeFitter>(); cfit.horizontalFit = cfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            countCap = Kit.Txt(Kit.Child("Caption", countBox.transform), "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleCenter);
            countValue = Kit.Txt(Kit.Child("Value", countBox.transform), "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter);
            // Fixed minimum width so the panel doesn't resize as the seconds tick (Nick hates resizing HUD).
            countBox.AddComponent<LayoutElement>().minWidth = 320;
            countValue.gameObject.AddComponent<LayoutElement>().minWidth = 272;

            // Prompts, bottom center under the countdown.
            var pr = Kit.Child("Prompts", root.transform);
            promptRow = (RectTransform)pr.transform;
            promptRow.anchorMin = promptRow.anchorMax = new Vector2(0.5f, 0); promptRow.pivot = new Vector2(0.5f, 0);
            promptRow.anchoredPosition = new Vector2(0, Tokens.Metrics.PageInset);
            var ph = pr.AddComponent<HorizontalLayoutGroup>();
            ph.spacing = 28; ph.childAlignment = TextAnchor.MiddleCenter;
            ph.childControlWidth = ph.childControlHeight = true; ph.childForceExpandWidth = ph.childForceExpandHeight = false;
            var pfit = pr.AddComponent<ContentSizeFitter>(); pfit.horizontalFit = pfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            root.SetActive(false);
        }
    }

    internal static class DeathPatches
    {
        static readonly FieldInfo killCanvas = AccessTools.Field(typeof(KillCamera), "canvas");
        static readonly FieldInfo countCanvas = AccessTools.Field(typeof(SpawnCountdownUi), "canvas");

        [HarmonyPrefix, HarmonyPatch(typeof(FpsActorController), "Die")]
        static void BeforeDie() => Death.OnDie();

        [HarmonyPostfix, HarmonyPatch(typeof(FpsActorController), "Die")]
        static void AfterDie() => Death.AfterDie();

        [HarmonyPostfix, HarmonyPatch(typeof(KillCamera), "Show")]
        static void Show(Actor killer)
        {
            Death.OnKiller(killer);
            if (Death.Enabled) Off(killCanvas, KillCamera.instance);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(KillCamera), "ShowSuicide")]
        static void Suicide() { if (Death.Enabled) Off(killCanvas, KillCamera.instance); }

        // The game re-enables its countdown canvas every LateUpdate; keep it off while the card replaces it.
        [HarmonyPostfix, HarmonyPatch(typeof(SpawnCountdownUi), "LateUpdate")]
        static void Countdown(SpawnCountdownUi __instance) { if (Death.Replacing) Off(countCanvas, __instance); }

        static void Off(FieldInfo f, object o)
        {
            if (f == null || o == null) return;
            if (f.GetValue(o) is Canvas c && c.enabled) c.enabled = false;
        }
    }
}
