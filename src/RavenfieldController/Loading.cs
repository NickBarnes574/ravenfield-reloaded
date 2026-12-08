// Reloaded loading screen (v0.59, L01, wireframes Load1Map / Load2Custom).
// One curtain from "Start match" to the deploy screen: it goes up when the game starts a level (or restarts),
// covers the game's loading scene, the black frames, the stock scoreboard flash and the pre-deploy world, and
// fades once the deploy screen (or the player, or the pause menu) is there. The game's own loading keeps running
// underneath; progress and status are the game's (LoadingScreen.SetProgress / SetStatus), never made up.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Loading
    {
        static ConfigEntry<bool> enabled;
        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Interface", "ReloadedLoading", true, "Reloaded loading screen: the map's picture, match details and the game's own progress. It stays up until the deploy screen is ready, so the game's in-between screens never flash.");
        }
        public static bool Enabled => enabled == null || enabled.Value;

        static GameObject root;
        static CanvasGroup group;
        static Image picture, pictureBox;
        static Text nameText, modeText, listText, statusText, pctText, tipText;
        static RectTransform teamsRow, barFill, tipRow;
        static GameObject tipCard;
        static string tipSpec;
        static PromptView tipPrompt;

        static float shownAt, leftAt = -1f, fadeAt = -1f, aliveSince = -1f, loadoutSince = -1f;
        static bool restarting, sawLoading;
        static float progress;
        static string gameStatus = "";
        static readonly CurtainFacts facts = new CurtainFacts();
        static readonly System.Random rng = new System.Random();

        // True while the curtain is fully up: IMGUI overlays (wheels, markers, toasts) stay off.
        public static bool Covering => root != null && root.activeSelf && fadeAt < 0f;

        // ---------- game hooks ----------
        internal static void Begin(bool restart)
        {
            if (!Enabled) return;
            try
            {
                if (root == null) Build();
                bool up = root.activeSelf && fadeAt < 0f;
                if (!up)
                {
                    shownAt = Time.unscaledTime; progress = 0f; gameStatus = ""; sawLoading = false; leftAt = -1f;
                    aliveSince = loadoutSince = -1f;
                    PickTip();
                    Plugin.Log.LogInfo("[Loading] curtain up" + (restart ? " (restart)" : ""));
                }
                restarting = restart || (up && restarting);
                fadeAt = -1f; group.alpha = 1f;
                root.SetActive(true);
                Refresh();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Loading: " + e); }
        }

        internal static void OnLoadingScreen()
        {
            if (!Enabled) return;
            Begin(false);
            sawLoading = true; restarting = false;
            Refresh();
        }

        internal static void Progress(float p) { progress = p; UpdateProgress(); }
        internal static void Status(string s) { gameStatus = s ?? ""; UpdateProgress(); }

        // ---------- per frame ----------
        public static void Tick()
        {
            if (root == null || !root.activeSelf) return;
            float now = Time.unscaledTime;
            if (fadeAt >= 0f)
            {
                float a = 1f - (now - fadeAt) / LoadingModel.FadeSeconds;
                group.alpha = Mathf.Clamp01(a);
                if (a <= 0f) Hide();
                return;
            }
            if (!Enabled) { Hide(); return; }
            var scene = SceneManager.GetActiveScene();
            facts.LoadingScene = scene.buildIndex == 2;
            if (facts.LoadingScene) sawLoading = true;
            facts.MainMenu = !facts.LoadingScene && GameManager.IsInMainMenu();
            facts.Restarting = restarting;
            facts.SinceShown = now - shownAt;
            bool inLevel = sawLoading && !facts.LoadingScene && !facts.MainMenu;
            if (inLevel && leftAt < 0f) { leftAt = now; UpdateProgress(); }
            facts.SinceLeftLoading = inLevel ? now - leftAt : -1f;
            facts.DeployShown = facts.MenuOpen = false; facts.AliveFor = 0f;
            if (inLevel)
            {
                bool loadout = LoadoutUi.instance != null && LoadoutUi.IsOpen();
                if (loadout) { if (loadoutSince < 0f) loadoutSince = now; } else loadoutSince = -1f;
                // Our deploy layout is built a frame or two after the game opens its loadout screen; with the
                // layout off, the game's own screen counts once it has been up briefly.
                // v0.59.0 bug: Screens.DeployActive is true as soon as our layout exists (its panels stay active while
                // the game's canvas is off), so the curtain lifted onto the world. Now: the game's loadout canvas must be
                // on after a real LoadoutUi.Show (HasBeenOpen; the init-stage Show in LoadoutUi.Start resets it).
                facts.DeployShown = loadout && LoadoutUi.HasBeenOpen() && (Screens.DeployActive || now - loadoutSince >= 0.5f);
                var a = LocalPlayer.actor;
                bool alive = a != null && !a.dead && IngameUI.instance != null && IngameUI.IsVisible() && !loadout;
                if (alive) { if (aliveSince < 0f) aliveSince = now; } else aliveSince = -1f;
                facts.AliveFor = aliveSince < 0f ? 0f : now - aliveSince;
                facts.MenuOpen = IngameMenuUi.instance != null && IngameMenuUi.IsOpen();
            }
            UpdateTip();
            var step = LoadingModel.Next(facts);
            if (step == CurtainStep.Fade)
            {
                fadeAt = now;
                Plugin.Log.LogInfo("[Loading] curtain fades: " + (facts.DeployShown ? "deploy" : facts.MenuOpen ? "pause" : facts.AliveFor > 0f ? "alive" : "timeout")
                    + " after " + facts.SinceShown.ToString("0.0") + " s");
            }
            else if (step == CurtainStep.Drop) { Plugin.Log.LogInfo("[Loading] curtain dropped (menu)"); Hide(); }
        }

        static void Hide()
        {
            if (root != null) root.SetActive(false);
            fadeAt = leftAt = -1f; sawLoading = restarting = false;
        }

        // ---------- content ----------
        static void Refresh()
        {
            var gm = GameManager.instance;
            var e = gm != null ? gm.lastMapEntry : null;
            nameText.text = e != null ? Lookup.MapName(e) : "";
            string mode = "";
            bool night = false;
            try
            {
                var p = GameManager.GameParameters();
                if (p != null) { night = p.nightMode; if (p.gameMode != null) mode = p.gameMode.name; }
            }
            catch { }
            modeText.text = LoadingModel.ModeLine(mode, night);
            Teams();
            string ln; int idx, cnt; string nm, nmo;
            listText.text = MapLists.RunInfo(out ln, out idx, out cnt, out nm, out nmo) ? LoadingModel.ListLine(ln, idx, cnt) : "";
            listText.gameObject.SetActive(listText.text.Length > 0);
            SetBackground(e);
            UpdateProgress();
        }

        static void Teams()
        {
            Kit.Clear(teamsRow);
            for (int t = 0; t < 2; t++)
            {
                if (t == 1)
                {
                    var vs = Kit.Txt(Kit.Child("vs", teamsRow), "vs", TS.SmallStatus - 2, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter);
                    vs.gameObject.AddComponent<LayoutElement>().preferredWidth = vs.preferredWidth + 2;
                }
                string name = "", file = "";
                try { name = GameManager.instance.GetTeamName(t); } catch { }
                if (string.IsNullOrEmpty(name)) name = t == 0 ? "Eagle" : "Raven";
                try { if (TeamConfigPanel.loadedConfigs != null && t < TeamConfigPanel.loadedConfigs.Length) file = TeamConfigPanel.loadedConfigs[t]; } catch { }
                var chip = Kit.Child("Team " + t, teamsRow);
                Kit.Img(chip, Theme.HudBacking, true);
                var hl = chip.AddComponent<HorizontalLayoutGroup>();
                hl.padding = new RectOffset(10, 12, 5, 5); hl.spacing = Tokens.Space.XS + 2; hl.childAlignment = TextAnchor.MiddleLeft;
                hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
                var dot = Kit.Child("Dot", chip.transform);
                Kit.Img(dot, Screens.TeamColorOf(t), true);
                var dle = dot.AddComponent<LayoutElement>(); dle.preferredWidth = dle.preferredHeight = 10;   // team dot, same as the deploy pill
                var tx = Kit.Txt(Kit.Child("Name", chip.transform), LoadingModel.TeamLabel(name, file), TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
                tx.gameObject.AddComponent<LayoutElement>().preferredWidth = tx.preferredWidth + 2;
            }
        }

        static string bgPath;
        static Sprite bgSprite;

        // The map mod's own loading background if it has one, else the map's picker image, else plain Background.
        static void SetBackground(MapEntryData e)
        {
            Sprite s = null;
            try
            {
                if (e != null && e.hasLoadedMetaData && !string.IsNullOrEmpty(e.metaData.loadingScreenBackgroundImage) && e.sourceMod != null)
                {
                    string path = e.sourceMod.path + "/" + e.metaData.loadingScreenBackgroundImage;
                    if (path != bgPath)
                    {
                        if (bgSprite != null) { UnityEngine.Object.Destroy(bgSprite.texture); UnityEngine.Object.Destroy(bgSprite); }
                        bgSprite = null; bgPath = path;
                        if (File.Exists(path)) { var tex = Glyphs.FromBytes(File.ReadAllBytes(path)); if (tex != null) bgSprite = Kit.Sprite(tex); }
                    }
                    s = bgSprite;
                }
                if (s == null && e != null) s = e.image != null ? e.image : e.GetOrLoadImage();
            }
            catch (Exception x) { Plugin.Log.LogWarning("[Loading] background: " + x.Message); }
            Kit.SetPicture(picture, s);
        }

        static void UpdateProgress()
        {
            if (root == null) return;
            bool done = leftAt >= 0f;
            float p = done ? 1f : progress;
            statusText.text = LoadingModel.Status(gameStatus, done);
            pctText.text = LoadingModel.Percent(p) + "%";
            barFill.anchorMax = new Vector2(Mathf.Clamp01(p), 1f);
        }

        static void PickTip()
        {
            bool spec = false;
            try { var p = GameManager.GameParameters(); spec = p != null && p.gameMode != null && p.gameMode.name.IndexOf("Spec", StringComparison.OrdinalIgnoreCase) >= 0; } catch { }
            var tips = LoadingModel.Tips(spec);
            int i = LoadingModel.PickTip(tips.Count, rng.Next());
            if (i < 0) { tipSpec = null; return; }
            if (tipPrompt != null) { tipPrompt.gameObject.SetActive(false); UnityEngine.Object.Destroy(tipPrompt.gameObject); }
            tipSpec = tips[i].Key;
            tipPrompt = PromptView.Make(tipRow, tipSpec, null);
            tipPrompt.transform.SetAsFirstSibling();
            tipText.text = tips[i].Value;
        }

        // Controller tips only: hidden on keyboard (their specs have no key side).
        static void UpdateTip()
        {
            bool show = tipSpec != null && Glyphs.Device != PromptDevice.Keyboard;
            if (tipCard.activeSelf != show) tipCard.SetActive(show);
        }

        // ---------- build ----------
        static void Build()
        {
            root = Kit.MakeCanvas("RF Loading", 31000);   // above everything the game draws (splash is 32000)
            Kit.TrackMenuScale(root.GetComponent<CanvasScaler>());
            group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = true; group.interactable = false;

            var bg = Kit.Place(Kit.Child("Background", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Img(bg, Theme.Background, false).raycastTarget = true;   // swallows clicks meant for the screens underneath
            picture = Kit.Picture(root.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
            pictureBox = picture.transform.parent.GetComponent<Image>();
            if (pictureBox != null) pictureBox.color = Theme.Background;

            // Scrim from the left so text stays readable on any picture (wireframe: 94% -> 80% at 45% -> 25%).
            var scrim = Kit.Place(Kit.Child("Scrim", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var si = scrim.AddComponent<RawImage>(); si.texture = ScrimTexture(); si.raycastTarget = false;

            // Left block, bottom-left: caption, map name, mode line, teams, map list line.
            var left = Kit.Child("Details", root.transform);
            var lrt = (RectTransform)left.transform;
            lrt.anchorMin = lrt.anchorMax = Vector2.zero; lrt.pivot = Vector2.zero;
            lrt.anchoredPosition = new Vector2(Tokens.Metrics.PageInset, 150);
            var vl = left.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 10; vl.childAlignment = TextAnchor.LowerLeft;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = vl.childForceExpandHeight = false;
            var fit = left.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Kit.Txt(Kit.Child("Caption", left.transform), "LOADING", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft);
            nameText = Kit.Txt(Kit.Child("Map", left.transform), "", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft);
            modeText = Kit.Txt(Kit.Child("Mode", left.transform), "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft);
            var teams = Kit.Child("Teams", left.transform);
            teamsRow = (RectTransform)teams.transform;
            var th = teams.AddComponent<HorizontalLayoutGroup>();
            th.spacing = 10; th.childAlignment = TextAnchor.MiddleLeft;
            th.childControlWidth = th.childControlHeight = true; th.childForceExpandWidth = th.childForceExpandHeight = false;
            listText = Kit.Txt(Kit.Child("List", left.transform), "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft);

            // Progress, full width at the bottom: the game's status on the left, percent on the right, 6 px bar.
            var prog = Kit.Place(Kit.Child("Progress", root.transform), Vector2.zero, new Vector2(1, 0),
                new Vector2(Tokens.Metrics.PageInset, Tokens.Metrics.PageInset), new Vector2(-Tokens.Metrics.PageInset, Tokens.Metrics.PageInset + 34));
            statusText = Kit.Label(prog.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), Vector2.one, new Vector2(0, -22), Vector2.zero);
            pctText = Kit.Label(prog.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperRight, new Vector2(0, 1), Vector2.one, new Vector2(0, -22), Vector2.zero);
            var track = Kit.Place(Kit.Child("Track", prog.transform), Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 6));
            Kit.Img(track, Theme.Thumbnail, false);
            var fill = Kit.Place(Kit.Child("Fill", track.transform), Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            Kit.Img(fill, Theme.TextPrimary, false);
            barFill = (RectTransform)fill.transform;

            // Tip card, bottom-right above the bar.
            tipCard = Kit.Child("Tip", root.transform);
            var trt = (RectTransform)tipCard.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(1, 0); trt.pivot = new Vector2(1, 0);
            trt.anchoredPosition = new Vector2(-Tokens.Metrics.PageInset, 110); trt.sizeDelta = new Vector2(380, 80);
            Kit.Img(tipCard, Theme.Surface, true);
            var tv = tipCard.AddComponent<VerticalLayoutGroup>();
            tv.padding = new RectOffset(14, 14, 12, 12); tv.spacing = 6;
            tv.childControlWidth = tv.childControlHeight = true; tv.childForceExpandWidth = true; tv.childForceExpandHeight = false;
            var tfit = tipCard.AddComponent<ContentSizeFitter>(); tfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Kit.Txt(Kit.Child("Caption", tipCard.transform), "TIP", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            var row = Kit.Child("Row", tipCard.transform);
            tipRow = (RectTransform)row.transform;
            var rh = row.AddComponent<HorizontalLayoutGroup>();
            rh.spacing = 10; rh.childAlignment = TextAnchor.UpperLeft;
            rh.childControlWidth = rh.childControlHeight = true; rh.childForceExpandWidth = rh.childForceExpandHeight = false;
            tipText = Kit.Txt(Kit.Child("Text", row.transform), "", TS.SmallStatus, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft);
            tipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            tipText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            root.SetActive(false);
        }

        static Texture2D scrimTex;
        static Texture2D ScrimTexture()
        {
            if (scrimTex != null) return scrimTex;
            const int W = 256;
            scrimTex = new Texture2D(W, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color c = Theme.Background;
            for (int x = 0; x < W; x++)
            {
                float t = x / (float)(W - 1);
                c.a = t < 0.45f ? Mathf.Lerp(0.94f, 0.80f, t / 0.45f) : Mathf.Lerp(0.80f, 0.25f, (t - 0.45f) / 0.55f);
                scrimTex.SetPixel(x, 0, c);
            }
            scrimTex.Apply();
            return scrimTex;
        }
    }

    internal static class LoadingPatches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "StartLevel")]
        static void StartLevel() => Loading.Begin(false);

        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), "RestartLevel")]
        static void RestartLevel()
        {
            bool noGameplay;
            if (GameManager.IsIngame(out noGameplay)) Loading.Begin(true);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(LoadingScreen), "Start")]
        static void Screen() => Loading.OnLoadingScreen();

        [HarmonyPostfix, HarmonyPatch(typeof(LoadingScreen), "SetProgress")]
        static void Progress(float progress) => Loading.Progress(progress);

        [HarmonyPostfix, HarmonyPatch(typeof(LoadingScreen), "SetStatus")]
        static void Status(string text) => Loading.Status(text);
    }
}
