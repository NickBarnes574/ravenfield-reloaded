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
        static Image picture;
        static RawImage backdrop;
        static RectTransform panel, details;
        static GameObject noPicture;
        static bool mayCrop;
        static Text nameText, modeText, listText, tipText;
        static RectTransform teamsRow, tipRow;
        static GameObject tipCard;
        static KitFacts matchFacts;
        static readonly Text[] steps = new Text[LoadingModel.StepCount];
        static LoadingBand band;   // shared with the startup screen (v0.62.7, board Startup 6)
        static string tipSpec;
        static PromptView tipPrompt;

        static float shownAt, leftAt = -1f, fadeAt = -1f, aliveSince = -1f, loadoutSince = -1f;
        static bool restarting, sawLoading;
        static float progress;
        static string gameStatus = "";
        static readonly CoverFade fade = new CoverFade();
        static readonly CurtainFacts facts = new CurtainFacts();
        static readonly System.Random rng = new System.Random();

        // True while the curtain is fully up: IMGUI overlays (wheels, markers, toasts) stay off.
        public static bool Covering => root != null && root.activeSelf && fadeAt < 0f;

        // IMGUI draws over every canvas: off until the curtain is half gone.
        public static bool HidesOverlays => root != null && root.activeSelf && group.alpha > 0.5f;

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
                float t = fade.Step(Time.unscaledDeltaTime);
                group.alpha = 1f - MotionModel.Smooth(t);
                if (t >= 1f) Hide();
                return;
            }
            if (!Enabled) { Hide(); return; }
            var scene = SceneManager.GetActiveScene();
            facts.LoadingScene = scene.buildIndex == 2;
            if (facts.LoadingScene) sawLoading = true;
            facts.MainMenu = !facts.LoadingScene && GameManager.IsInMainMenu();
            facts.SawLoading = sawLoading;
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
            LayoutPanel();
            var step = LoadingModel.Next(facts);
            if (step == CurtainStep.Fade)
            {
                FadeOut();
                Plugin.Log.LogInfo("[Loading] curtain fades: " + (facts.DeployShown ? "deploy" : facts.MenuOpen ? "pause" : facts.AliveFor > 0f ? "alive" : "timeout")
                    + " after " + facts.SinceShown.ToString("0.0") + " s");
            }
            else if (step == CurtainStep.Drop) { Plugin.Log.LogInfo("[Loading] curtain dropped (menu)"); FadeOut(); }
        }

        static void FadeOut()
        {
            fadeAt = Time.unscaledTime;
            fade.Start(Kit.Animations ? Tokens.Motion.CoverOutMs : 0f, true);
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
            nameText.gameObject.SetActive(nameText.text.Length > 0);
            string mode = "";
            bool night = false;
            try
            {
                var p = GameManager.GameParameters();
                if (p != null) { night = p.nightMode; if (p.gameMode != null) mode = p.gameMode.name; }
            }
            catch { }
            modeText.text = LoadingModel.ModeLine(mode, night, SkyLight.Word(e, night));
            Teams();
            matchFacts.Set(MatchFacts(e, mode));
            string ln; int idx, cnt; string nm, nmo;
            listText.text = MapLists.RunInfo(out ln, out idx, out cnt, out nm, out nmo) ? LoadingModel.ListLine(ln, idx, cnt).ToUpperInvariant() : "";
            listText.gameObject.SetActive(listText.text.Length > 0);
            SetBackground(e);
            UpdateProgress();
        }

        static List<KeyValuePair<string, string>> MatchFacts(MapEntryData e, string mode)
        {
            int length = -1, b0 = -1, b1 = -1; float respawn = -1f; string source = "";
            try
            {
                var p = GameManager.GameParameters();
                var c = p != null ? p.configuration : null;
                if (c != null)
                {
                    if (c.HasDropdown("gameLength")) length = c.GetDropdown("gameLength");
                    if (c.HasInt("countTeam0") && c.HasInt("countTeam1")) { b0 = c.GetInt("countTeam0"); b1 = c.GetInt("countTeam1"); }
                    if (c.HasFloat("respawnTime")) respawn = c.GetFloat("respawnTime");
                }
            }
            catch { }
            try { if (e != null) source = e.IsOfficial() ? "Official" : e.sourceMod != null ? e.sourceMod.title : ""; } catch { }
            return LoadingModel.Facts(IsSpecOps(mode), length, b0, b1, respawn, source);
        }

        static bool IsSpecOps(string mode) => mode != null && mode.IndexOf("Spec", StringComparison.OrdinalIgnoreCase) >= 0;

        static void Teams()
        {
            Kit.Clear(teamsRow);
            for (int t = 0; t < 2; t++)
            {
                string name = "", file = "";
                try { name = GameManager.instance.GetTeamName(t); } catch { }
                if (string.IsNullOrEmpty(name)) name = t == 0 ? "Eagle" : "Raven";
                try { if (TeamConfigPanel.loadedConfigs != null && t < TeamConfigPanel.loadedConfigs.Length) file = TeamConfigPanel.loadedConfigs[t]; } catch { }
                var row = Kit.Child("Team " + t, teamsRow);
                row.AddComponent<LayoutElement>().preferredHeight = PortraitSize;
                var pw = Kit.Place(Kit.Child("Portrait", row.transform), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -PortraitSize / 2f), new Vector2(PortraitSize, PortraitSize / 2f));
                var pic = Kit.Picture(pw.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
                Kit.Round(pic.transform.parent.GetComponent<Image>(), Kit.Radius.Control);
                try { Kit.SetPicture(pic, Kit.Sprite(Glyphs.Resource(ArmiesScreen.Portraits[t]))); } catch { }
                const float x = PortraitSize + Tokens.Space.L;
                string army = LoadingModel.ArmyLine(name, file);
                var nt = Kit.Label(row.transform, name.Trim().ToUpperInvariant(), TS.Heading, FontStyle.Bold, Screens.TeamColorOf(t), army.Length > 0 ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft,
                    new Vector2(0, army.Length > 0 ? 0.42f : 0f), Vector2.one, new Vector2(x, 0), Vector2.zero);
                KitFitLabel.Attach(nt);
                if (army.Length > 0) KitFitLabel.Attach(Kit.Label(row.transform, army, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.42f), new Vector2(x, 0), Vector2.zero));
            }
        }

        static string bgPath;
        static Sprite bgSprite;

        // The map mod's own loading background if it has one, else the map's picker image, else plain Background.
        static void SetBackground(MapEntryData e)
        {
            Sprite s = null;
            bool own = false;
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
                own = s != null;
                if (s == null && e != null) s = e.image != null ? e.image : e.GetOrLoadImage();
            }
            catch (Exception x) { Plugin.Log.LogWarning("[Loading] background: " + x.Message); }
            picture.sprite = s; picture.enabled = s != null;
            noPicture.SetActive(s == null);
            mayCrop = own || (e != null && e.IsOfficial());
            SetBackdrop(s);
            laidOut = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            LayoutPanel();
        }

        // The panel around a picture that doesn't fill it: a dimmed, blurred copy of the same picture.
        static RenderTexture blur;
        static Texture blurOf;
        static void SetBackdrop(Sprite s)
        {
            Texture tex = s != null ? s.texture : null;
            if (tex != null && (s.rect.width < tex.width || s.rect.height < tex.height)) tex = null;   // part of a shared sheet: plain panel
            if (tex == null || tex != blurOf || blur == null || !blur.IsCreated())
            {
                if (blur != null) { blur.Release(); UnityEngine.Object.Destroy(blur); }
                blur = null; blurOf = tex;
                try { if (tex != null) blur = Kit.Blur(tex, "RF Loading Blur"); } catch (Exception x) { Plugin.Log.LogWarning("[Loading] backdrop: " + x.Message); }
            }
            backdrop.texture = blur; backdrop.enabled = blur != null;
            if (tex != null) KitBackdrop.Show(s);
        }

        // Sizes the panel to the screen and the picture to the panel; again only when the canvas size changes.
        static Vector2 laidOut;
        static void LayoutPanel()
        {
            var size = ((RectTransform)root.transform).rect.size;
            if (size == laidOut || size.x <= 1f || size.y <= 1f) return;
            laidOut = size;
            const float inset = Tokens.Metrics.PageInset;
            float h = Mathf.Max(0f, size.y - LoadingBand.Above - inset);
            float w = LoadingModel.PanelWidth(size.x - 2 * inset - TextW - Tokens.Metrics.ColumnGap, h);
            panel.sizeDelta = new Vector2(w, h);
            details.sizeDelta = new Vector2(size.x - 2 * inset - w - Tokens.Metrics.ColumnGap, h);   // the rest: wider than TextW on ultrawide screens
            var s = picture.sprite;
            if (s == null) return;
            float pw, ph;
            LoadingModel.ArtSize(s.rect.width, s.rect.height, w, h, mayCrop, out pw, out ph);
            picture.rectTransform.sizeDelta = new Vector2(pw, ph);
            // Cover the panel with the backdrop, keeping its proportions.
            if (w <= 0f || h <= 0f) return;
            float box = w / h, art = s.rect.width / s.rect.height;
            backdrop.uvRect = art < box ? new Rect(0f, (1f - art / box) / 2f, 1f, art / box) : new Rect((1f - box / art) / 2f, 0f, box / art, 1f);
        }

        static void UpdateProgress()
        {
            if (root == null) return;
            bool done = leftAt >= 0f;
            float p = done ? 1f : progress;
            band.Caption.text = LoadingModel.Stage(done, restarting);
            band.Status.text = LoadingModel.Status(gameStatus, done);
            band.Percent.text = LoadingModel.Percent(p) + "%";
            band.SetBar(p, Time.unscaledTime);
            int now = LoadingModel.Step(done);
            for (int i = 0; i < steps.Length; i++) { steps[i].text = LoadingModel.StepName(i, restarting); steps[i].color = i == now ? Theme.TextPrimary : i < now ? Theme.TextSecondary : Theme.TextDisabled; }
        }

        static void PickTip()
        {
            bool spec = false;
            try { var p = GameManager.GameParameters(); spec = p != null && p.gameMode != null && IsSpecOps(p.gameMode.name); } catch { }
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
        const float TextW = 460f;          // text column: a two-word name at TS.Display fits on one line
        const float PortraitSize = 72f;    // an army's portrait: two lines of text high
        const float BackdropAlpha = 0.3f; // over Background: clearly behind the picture
        static void Build()
        {
            root = Kit.MakeCanvas("RF Loading", 31000);   // above everything the game draws (splash is 32000)
            Kit.TrackMenuScale(root.GetComponent<CanvasScaler>());
            group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = true; group.interactable = false;

            var bg = Kit.Place(Kit.Child("Background", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Img(bg, Theme.Background, false).raycastTarget = true;   // swallows clicks meant for the screens underneath

            KitBackdrop.Page(root.transform);   // the menus' very dark, blurred copy of the map's picture

            // Right: the map's picture in a housing (Nick 27 Dec). The metal lies outside the mask that rounds the picture.
            var hg = Kit.Child("Map Panel", root.transform);
            panel = (RectTransform)hg.transform;
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;
            panel.anchoredPosition = new Vector2(-Tokens.Metrics.PageInset, -Tokens.Metrics.PageInset);
            KitHousing.Round(hg);
            var pg = Kit.Place(Kit.Child("Clip", hg.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Round(Kit.Img(pg, Theme.Background, true), Kit.Radius.Panel);
            pg.AddComponent<Mask>().showMaskGraphic = true;   // rounded clip
            var bd = Kit.Place(Kit.Child("Backdrop", pg.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            backdrop = bd.AddComponent<RawImage>(); backdrop.raycastTarget = false; backdrop.color = Theme.White(BackdropAlpha);
            var pic = Kit.Child("Picture", pg.transform);
            picture = pic.AddComponent<Image>(); picture.raycastTarget = false;
            var prt = picture.rectTransform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f); prt.anchoredPosition = Vector2.zero;
            noPicture = Kit.Child("No picture", pg.transform);
            Kit.Fill(noPicture, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Icons.Place(noPicture.transform, IconId.Image, new Vector2(0.5f, 0.5f), Vector2.zero, Tokens.Metrics.IconSize * 2f, Theme.TextDisabled);

            // Left: what is about to be played, as tall as the picture. Map list line, map name, mode; the two armies; the tip at the bottom.
            var left = Kit.Child("Details", root.transform);
            details = (RectTransform)left.transform;
            details.anchorMin = details.anchorMax = details.pivot = new Vector2(0, 1);
            details.anchoredPosition = new Vector2(Tokens.Metrics.PageInset, -Tokens.Metrics.PageInset);
            KitHousing.Round(left);
            var vl = left.AddComponent<VerticalLayoutGroup>();
            const int Pad = (int)Tokens.Space.XL;
            vl.padding = new RectOffset(Pad, Pad, Pad, Pad);
            vl.spacing = Tokens.Space.S; vl.childAlignment = TextAnchor.UpperLeft;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            listText = Kit.Txt(Kit.Child("List", left.transform), "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft);   // board Startup 6: map list caption
            nameText = Kit.Txt(Kit.Child("Map", left.transform), "", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft);
            nameText.horizontalOverflow = HorizontalWrapMode.Wrap;   // long Workshop names wrap inside the column
            modeText = Kit.Txt(Kit.Child("Mode", left.transform), "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
            Rule(left.transform);
            var teams = Kit.Child("Teams", left.transform);
            teamsRow = (RectTransform)teams.transform;
            var tv = teams.AddComponent<VerticalLayoutGroup>();
            tv.spacing = Tokens.Space.M;
            tv.childControlWidth = tv.childControlHeight = true; tv.childForceExpandWidth = true; tv.childForceExpandHeight = false;
            Rule(left.transform);
            matchFacts = KitControls.FactRows(left.transform);
            Kit.Child("Space", left.transform).AddComponent<LayoutElement>().flexibleHeight = 1f;   // pushes the tip to the lower edge

            tipCard = Kit.Child("Tip", left.transform);
            var tl = tipCard.AddComponent<VerticalLayoutGroup>();
            tl.spacing = Tokens.Space.M;
            tl.childControlWidth = tl.childControlHeight = true; tl.childForceExpandWidth = true; tl.childForceExpandHeight = false;
            Rule(tipCard.transform);
            var tr = Kit.Child("Row", tipCard.transform);
            var rh = tr.AddComponent<HorizontalLayoutGroup>();
            rh.spacing = Tokens.Space.M; rh.childAlignment = TextAnchor.MiddleLeft;
            rh.childControlWidth = rh.childControlHeight = true; rh.childForceExpandWidth = rh.childForceExpandHeight = false;
            tipRow = (RectTransform)tr.transform;
            tipText = Kit.Txt(Kit.Child("Text", tr.transform), "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            tipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var tle = tipText.gameObject.AddComponent<LayoutElement>(); tle.flexibleWidth = 1f; tle.preferredWidth = 0f;   // takes what the button picture leaves

            // Band: stage, the game's status, percent, Accent bar; under it the steps to the deploy screen.
            band = new LoadingBand(root.transform);
            for (int i = 0; i < steps.Length; i++)
            {
                if (i > 0) Kit.Txt(Kit.Child("Then", band.FactsRow), "›", TS.SmallStatus, FontStyle.Normal, Theme.TextDisabled, TextAnchor.MiddleLeft);
                steps[i] = Kit.Txt(Kit.Child("Step", band.FactsRow), "", TS.SmallStatus, FontStyle.Bold, Theme.TextDisabled, TextAnchor.MiddleLeft);
            }

            root.SetActive(false);
        }

        static void Rule(Transform parent)
        {
            var box = Kit.Child("Rule", parent);
            box.AddComponent<LayoutElement>().preferredHeight = Tokens.Space.L;
            Kit.Img(Kit.Place(Kit.Child("Line", box.transform), new Vector2(0, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(0, 1)), Theme.Divider, false).raycastTarget = false;
        }
    }

    internal static class LoadingPatches
    {
        // TR-1: only when the start really runs. RavenM's prefix can hold it (host waiting for a guest's mods).
        [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "StartLevel")]
        static void StartLevel(bool __runOriginal) { if (__runOriginal) { MenuMusicPlayer.LevelStarting(); Loading.Begin(false); } }

        // TR-1: map list next map and AAR Change map arm the game's restart and go through the menu scene
        // (SceneManager.LoadScene(1), synchronous). The curtain goes up now, in restart mode, so the frozen AAR and the
        // menu frame never show. LoadScene applies next frame, so the curtain is drawn before the load blocks.
        static readonly System.Reflection.FieldInfo restartArmed = AccessTools.Field(typeof(GameManager), "restartArmed");
        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), "ReturnToMenu")]
        static void ReturnToMenu()
        {
            try
            {
                bool armed = restartArmed != null && GameManager.instance != null && (bool)restartArmed.GetValue(GameManager.instance);
                if (armed) { MenuMusicPlayer.LevelStarting(); Loading.Begin(true); }
                else { MenuMusicPlayer.LeavingMatch(); ReturnCover.Begin(); }   // TR-2: every other return to the menu gets a blackout
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Loading] return: " + e.Message); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), "RestartLevel")]
        static void RestartLevel()
        {
            bool noGameplay;
            if (GameManager.IsIngame(out noGameplay)) { MenuMusicPlayer.LevelStarting(); Loading.Begin(true); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(LoadingScreen), "Start")]
        static void Screen() => Loading.OnLoadingScreen();

        [HarmonyPostfix, HarmonyPatch(typeof(LoadingScreen), "SetProgress")]
        static void Progress(float progress) => Loading.Progress(progress);

        [HarmonyPostfix, HarmonyPatch(typeof(LoadingScreen), "SetStatus")]
        static void Status(string text) => Loading.Status(text);
    }
}
