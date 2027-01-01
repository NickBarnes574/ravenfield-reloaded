// Reloaded frontend (v0.31; Milestone 01 v0.68.0): replaces the game's main menu and PLAY page with three
// tabs switched with LB/RB: PLAY (the landing: Instant Action, Service Record; Menu = Quick Play), MODS (installed
// mods, Workshop, Map Editor) and SETTINGS. HOME and CONTENT (v0.31-v0.67) and the MAP LISTS screen were removed
// in v0.68.5: saved lists live in the Match screen's queue, the map library in the shared map browser. The tabs only route: every card opens a screen that already exists
// (the Instant Action hub, the service record, the game's mods and options pages), so nothing is built twice.
// It opens whenever the game's menu sits on its MENU or PLAY page, and closes when a route leaves it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Frontend
    {
        static ConfigEntry<bool> enabled, animations;
        static ConfigEntry<int> menuScale;
        static readonly FieldInfo fPage = AccessTools.Field(typeof(MainMenu), "page");
        internal static FrontTab Last;
        static Func<bool> pending; static float pendingAt;

        public static void Bind(ConfigFile c)
        {
            animations = c.Bind("Interface", "MenuAnimations", true, "Motion in the menus and on the HUD: sliding pages and highlight, fades between screens, draining health bar. Off shows every change at once.");
            enabled = c.Bind("Interface", "ReloadedFrontend", true, "Replace the game's main menu with the Reloaded frontend (Home, Play, Content, Settings tabs).");
            menuScale = c.Bind("Interface", "MenuScale", 100, new ConfigDescription("Size of the Reloaded menus and Settings (bigger for a TV across the room).", new AcceptableValueRange<int>(85, 115)));
            menuScale.SettingChanged += (s, e) => Kit.SetMenuScale(menuScale.Value);
            Kit.SetMenuScale(menuScale.Value);
        }

        public static bool Enabled => enabled.Value && Skin.RebuiltScreens;
        internal static FrontTab[] Tabs => new FrontTab[] { PlayTab.Instance, ModsTab.Instance, SettingsTab.Instance };
        static bool AnyTabOpen => Tabs.Any(t => t.IsOpen);

        static int Page(MainMenu m) { try { return (int)fPage.GetValue(m); } catch { return -1; } }

        static bool hadMenu;
        public static void Tick()
        {
            Kit.Animations = animations.Value;
            var menu = MainMenu.instance;
            // Leaving the menu for a level: close what the menu had open (Kit canvases survive the load).
            // Only on that change, so screens opened in a match (Settings from the pause menu) stay open.
            if (menu == null) { pending = null; CoopEntry.AfterHub = CoopEntry.Resume.None; if (hadMenu && Kit.AnyOpen) Kit.CloseAll(); hadMenu = false; return; }
            hadMenu = true;
            if (!Enabled || Reloaded.SplashShowing || Startup.HoldHome || !menu.isActiveAndEnabled) return;
            bool loaded = ModManager.instance != null && ModManager.instance.contentHasFinishedLoading;
            int page = Page(menu);

            if (pending != null)
            {
                var ia = InstantActionConfigMenu.instance;
                if (Time.unscaledTime > pendingAt + 10f) pending = null;
                else if (ia != null && ia.isActiveAndEnabled && Time.unscaledTime > pendingAt + 0.5f)
                {
                    var a = pending; pending = null;
                    bool started = false;
                    try { started = a(); } catch (Exception e) { Plugin.Log.LogWarning("Frontend: " + e); }
                    // Nothing started (e.g. the map is gone): show the hub rather than the game's form.
                    // (When something did start, the level is loading: opening a screen now would sit on top of it.)
                    if (!started && !Kit.AnyOpen) MatchScreen.Instance.Open();
                }
                return;
            }

            // "Press any key" is skipped: the frontend is the first thing after the splash.
            if (page == 0 && loaded) { menu.OpenPageIndex(1); return; }
            // Options closed (B saves and hides it but leaves the menu on its empty page): back to the tabs.
            if (page == 5 && loaded && !Options.IsOpen()) { menu.OpenPageIndex(1); return; }
            // MENU, or PLAY (where backing out of Instant Action or Campaign lands): the tab that routed there.
            if ((page == 1 || page == 2) && loaded && !Kit.AnyOpen && !Plugin.SettingsOpen)
                { Backup.Once(); (Last ?? PlayTab.Instance).Open(); }
        }

        // ---------- cover: our background over the game's menu between screens ----------
        // Routing closes our screens in one frame and the next screen opens a frame (or, for Instant
        // Action, half a second) later; without this the game's own menu shows in between.
        static GameObject cover;
        static Text coverText;
        static float hubWaitUntil;
        internal static bool CoverOn;

        public static void LateTick()
        {
            bool on = false;
            string text = "";
            var menu = MainMenu.instance;
            if (menu != null && Enabled && menu.isActiveAndEnabled && !Plugin.SettingsOpen)
            {
                int page = Page(menu);
                bool loaded = ModManager.instance != null && ModManager.instance.contentHasFinishedLoading;
                if (!Kit.AnyOpen)
                {
                    if (loaded && (page == 0 || page == 1 || page == 2)) on = true;
                    else if (page == 3 && pending != null) { on = true; text = "STARTING"; }
                    else if (page == 3 && Time.unscaledTime < hubWaitUntil) on = true;
                    else if (page == 3 && Blackout.Pending) { on = true; text = "STARTING"; }   // Quick Play: the start waits for the fade
                    else if (page == 5 && !Options.IsOpen()) on = true;
                }
            }
            if (on && cover == null)
            {
                cover = Kit.MakeCanvas("RF Cover", 19);
                var bg = Kit.Child("Backdrop", cover.transform);
                Kit.Fill(bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Kit.Img(bg, Kit.Bg, false).raycastTarget = true;
                coverText = Kit.Label(cover.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }
            if (cover != null)
            {
                if (cover.activeSelf != on) cover.SetActive(on);
                if (on) coverText.text = text;
            }
            if (on && !CoverOn) Kit.HideGameOverlays(true);
            CoverOn = on;
        }

        // ---------- routes ----------
        public static void Go(int page)
        {
            var menu = MainMenu.instance;
            if (menu == null) return;
            Kit.CloseAll();
            menu.OpenPageIndex(page);
        }

        // Opens the Instant Action hub on a tab (null = MATCH), optionally with a map picked.
        public static void OpenHub(KitScreen tab, string map = null)
        {
            MatchScreen.ReopenTab = tab;
            MatchScreen.PendingMap = map;
            hubWaitUntil = Time.unscaledTime + 2f;
            Go(3);
        }

        // Runs an action once Instant Action is loaded (presets, defaults), without showing its screens.
        public static void RunInInstantAction(Func<bool> a)
        {
            pending = a; pendingAt = Time.unscaledTime;
            MatchScreen.SuppressAutoOpen();
            Go(3);
        }

        public static void QuickPlay()
        {
            // COOP-01b: Quick Play is solo only; it must not launch a local match inside a co-op session.
            if (!CoopEntryModel.QuickPlayAllowed(CoopBridge.Present ? CoopBridge.Phase : null)) { Toast.Show("Quick Play is for solo matches. Leave the co-op session first.", 3f); return; }
            if (MatchScreen.HasLast) RunInInstantAction(() => { MatchScreen.EnsureLoaded(); return MatchScreen.StartMatch(); });
            else OpenHub(null);
        }

        public static void PlayList(string name)
        {
            RunInInstantAction(() =>
            {
                var l = MapLists.LoadAll().FirstOrDefault(x => x.Name == name);
                if (l != null) MapLists.Start(l); else Toast.Show("Map list not found: " + name);
                return MapLists.Running;
            });
        }

        public static void Quit()
        {
            ActionMenu.Show("Quit Ravenfield?", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Quit game", () => { if (MainMenu.instance != null) MainMenu.instance.Shutdown(); }),
            });
        }

        public static void Workshop()
        {
            var page = Resources.FindObjectsOfTypeAll<ModPage>().FirstOrDefault();
            if (page != null) page.OpenWorkshopInSteam(); else Application.OpenURL("steam://url/SteamWorkshopPage/636480");
        }

        public static void MapEditor()
        {
            var menu = MainMenu.instance;
            if (menu == null) return;
            Kit.CloseAll();
            menu.StartMapEditor();
        }

        // ---------- shared pieces ----------
        // A selectable map tile: picture, name strip. click == null makes it a plain picture.
        public static Button MapTile(Transform parent, string scene, string caption, Action click)
        {
            var go = Kit.Child("RF Tile " + caption, parent);
            var b = Kit.MakeCard(go, Theme.Interactive);
            if (click != null) b.onClick.AddListener(() => click());
            var pic = Kit.Picture(go.transform, new Vector2(4, 4), new Vector2(-4, -4), Vector2.zero, Vector2.one);
            var m = Lookup.Map(scene);
            try { Kit.SetPicture(pic, m != null ? m.GetOrLoadImage() : null); } catch { Kit.SetPicture(pic, null); }
            var strip = Kit.Child("Strip", go.transform);
            Kit.Fill(strip, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 4), new Vector2(-4, 44));
            Kit.Img(strip, Theme.Alpha(Theme.Background, 0.86f), false);
            var t = Kit.Label(strip.transform, caption, TS.Body, FontStyle.Bold, Theme.Text, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-8, 0));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = TS.SmallStatus; t.resizeTextMaxSize = TS.Body;   // spec 4: nothing critical under 16
            return b;
        }

        // A big card with a title, a line under it and an optional detail line.
        public static Button RouteCard(Transform parent, string title, string line, string detail, Action click, int titleSize = TS.Heading)
        {
            var go = Kit.Child("RF Card " + title, parent);
            var b = Kit.MakeCard(go, Theme.Interactive);
            if (click != null) b.onClick.AddListener(() => click());
            Kit.Label(go.transform, title, titleSize, FontStyle.Bold, Theme.Text, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(22, 0), new Vector2(-16, -6));
            var l = Kit.Label(go.transform, line, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(22, 4), new Vector2(-16, -6));
            l.supportRichText = true;
            if (!string.IsNullOrEmpty(detail)) l.text += "\n" + Theme.Rich(Tokens.Colors.TextSecondary) + detail + "</color>";
            return b;
        }

        public static RectTransform Row(Transform parent, string name, float spacing)
        {
            var go = Kit.Child(name, parent);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = spacing; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            return (RectTransform)go.transform;
        }

        public static Text Caption(Transform parent, string text, float y)
        {
            return Kit.Label(parent, text, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, y - 30), new Vector2(0, y));
        }
    }

    // One of the four frontend tabs: wordmark header, tab row, version note; LB/RB switch tabs.
    internal abstract class FrontTab : KitScreen
    {
        protected abstract string TabName { get; }
        protected abstract void BuildTab();
        protected virtual void Shown() { }

        protected override void Build()
        {
            TitleText.supportRichText = true;
            TitleText.text = "RAVENFIELD  " + Theme.Rich(Tokens.Colors.Accent) + "RELOADED</color>";   // wordmark (Nick 7 Dec: plain text); Accent is the brand mark here
            BuildTab();
        }

        // The wordmark stands alone in the header with the version beside it; Settings opened from a match has a title and a
        // line under it like every other screen.
        protected void PlaceTitle(bool wordmark)
        {
            var t = TitleText.rectTransform; var s = SubText.rectTransform;
            if (titleMin == Vector2.zero) { titleMin = t.offsetMin; titleMax = t.offsetMax; subMin = s.offsetMin; subMax = s.offsetMax; }
            t.offsetMin = wordmark ? new Vector2(0, -78) : titleMin; t.offsetMax = wordmark ? new Vector2(0, -16) : titleMax;
            TitleText.alignment = wordmark ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft;
            SubText.alignment = wordmark ? TextAnchor.LowerLeft : TextAnchor.UpperLeft;
            s.offsetMin = wordmark ? new Vector2(TitleText.preferredWidth + Tokens.Space.M, -66) : subMin; s.offsetMax = wordmark ? new Vector2(0, -30) : subMax;
        }
        Vector2 titleMin, titleMax, subMin, subMax;

        public override void OnShown()
        {
            Frontend.Last = this;
            // The version stands beside the wordmark: the footer's right side holds the tab's buttons (QUIT).
            SubText.fontSize = TS.SmallStatus; SubText.fontStyle = FontStyle.Normal; SubText.color = Theme.TextSecondary;
            SubText.text = "v" + Plugin.Version;
            PlaceTitle(true);
            Kit.Clear(TabRow);
            Kit.Glyph(TabRow, "LB");
            foreach (var t in Frontend.Tabs)
            {
                var target = t;
                Kit.Tab(TabRow, t.TabName, t == this, t == this ? (Action)null : () => Kit.Swap(this, target));
            }
            Kit.Glyph(TabRow, "RB");
            Shown();
            // Back on a tab: the same item as last time, if it's still there.
            if (lastFocus != null)
            {
                var t = FindActive(Root.transform, lastFocus);
                if (t != null) MenuNav.RequestFocus(t.gameObject);
            }
        }

        string lastFocus;
        public override void OnHidden()
        {
            var f = MenuNav.CurrentFocus;
            lastFocus = f != null && Root != null && f.transform.IsChildOf(Root.transform) && f.name.StartsWith("RF ") && f.name != "RF Setting" ? f.name : null;
        }

        static Transform FindActive(Transform t, string name)
        {
            foreach (Transform c in t)
            {
                if (!c.gameObject.activeInHierarchy) continue;
                if (c.name == name) return c;
                var r = FindActive(c, name);
                if (r != null) return r;
            }
            return null;
        }

        public override bool OnTab(int dir)
        {
            var tabs = Frontend.Tabs;
            int i = Array.IndexOf(tabs, this);
            Kit.Swap(this, tabs[((i + dir) % tabs.Length + tabs.Length) % tabs.Length]);
            return true;
        }

        // B: back to PLAY; on PLAY (the root) it asks to quit.
        public override bool OnBack()
        {
            if (Plugin.SettingsOpen) return true;
            if (this == PlayTab.Instance) Frontend.Quit(); else Kit.Swap(this, PlayTab.Instance);
            return true;
        }

        public override bool OnPrimary() { Frontend.QuickPlay(); return true; }

        protected void Std(List<KeyValuePair<string, string>> p, string a)
        {
            p.Add(new KeyValuePair<string, string>("A", a));
            p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            if (PlayTab.QuickReady) p.Add(new KeyValuePair<string, string>("Start", "Quick Play"));   // only when the row can launch
        }
    }

    // ================= PLAY (v0.68.0, mock 01): the landing =================
    internal class PlayTab : FrontTab
    {
        public static readonly PlayTab Instance = new PlayTab();
        internal static bool QuickReady;   // last Quick Play row state (footer prompt follows it)
        protected override string TabName => "PLAY";
        RectTransform row;
        GameObject first, sdlBar;
        Button quickBtn;
        Text quickLine, quickNote, quickResult, quickResultCaption;
        Image quickPic;
        GameObject quickKey;
        // v0.66.0 (board Safe 5): "Controller support is off" when SDL2 didn't load; DISMISS hides it this session.
        static bool sdlDismissed;
        const float CardEdge = 13f;  // the cards are framed inside their own rect: this far wider than the page
        const float RowTop = 25f;    // the frames start where the other tabs' housings do (their title band)
        const float SdlBarH = 76f;   // two text lines + buttons (no bar-height token; same as the Mods reload bar)
        const float QuickH = 110f, QuickPicW = 196f;    // three lines beside a 16:9 map picture (approved picture, 27 Dec)
        // The strip's outer edges line up with the cards' frames and with where the other tabs' panels end.
        const float QuickIn = 30f - CardEdge, QuickLow = 7f - CardEdge;

        protected override void BuildTab()
        {
            row = Frontend.Row(Body, "Cards", Tokens.Metrics.ColumnGap);
            Kit.Fill(row.gameObject, Vector2.zero, Vector2.one, new Vector2(-CardEdge, QuickLow + QuickH + 7f + Tokens.Space.M), new Vector2(CardEdge, RowTop));
            BuildSdlBar();
            // UX-03d (visual 01, spec 2): Quick Play is an explicit, visible row with the real last solo match, or the
            // honest reason it can't run (disabled). It replaces the footer button that appeared only after a match.
            var q = Kit.Child("RF Quick Play", Body);
            Kit.Fill(q, new Vector2(0, 0), new Vector2(1, 0), new Vector2(QuickIn, QuickLow), new Vector2(-QuickIn, QuickLow + QuickH));
            quickBtn = Kit.MakeCard(q, Theme.Surface);
            Kit.Round(q.GetComponent<Image>(), Kit.Radius.Panel);
            KitHousing.Card(q, HousingKind.Strip);
            quickBtn.onClick.AddListener(Frontend.QuickPlay);
            quickPic = Kit.Picture(q.transform, Vector2.zero, new Vector2(QuickPicW, 0), Vector2.zero, new Vector2(0, 1));
            float qx = QuickPicW + Tokens.Space.XL, right = 330f;
            Kit.Label(q.transform, PlayModel.QuickTitle, TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(qx, -50), new Vector2(-right, -10));
            quickLine = Kit.Label(q.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(qx, -76), new Vector2(-right, -50));
            quickNote = Kit.Label(q.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(qx, -102), new Vector2(-right, -76));
            KitFitLabel.Attach(quickLine); KitFitLabel.Attach(quickNote);
            const float KeyW = 132f;     // the Menu button's picture, behind a line
            quickResultCaption = Kit.Label(q.transform, "Last result", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerRight, new Vector2(1, 0.5f), Vector2.one, new Vector2(-right, 2), new Vector2(-KeyW - Tokens.Space.M, 0));
            quickResult = Kit.Label(q.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperRight, new Vector2(1, 0), new Vector2(1, 0.5f), new Vector2(-right, 0), new Vector2(-KeyW - Tokens.Space.M, 0));
            quickKey = Kit.Place(Kit.Child("Key", q.transform), new Vector2(1, 0), Vector2.one, new Vector2(-KeyW, 0), Vector2.zero);
            var line = Kit.Place(Kit.Child("Line", quickKey.transform), Vector2.zero, new Vector2(0, 1), new Vector2(0, 22), new Vector2(1, -22));
            Kit.Img(line, Theme.Divider, false);
            var kr = Kit.Place(Kit.Child("Glyph", quickKey.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var kl = kr.AddComponent<HorizontalLayoutGroup>(); kl.childAlignment = TextAnchor.MiddleCenter; kl.childControlWidth = kl.childControlHeight = true; kl.childForceExpandWidth = kl.childForceExpandHeight = false;
            Kit.Glyph((RectTransform)kr.transform, "Start");
            Kit.Button(ActionRow, "QUIT", Kit.Style.Secondary, Frontend.Quit, 200);
        }

        void BuildSdlBar()
        {
            sdlBar = Kit.Child("RF Sdl Bar", Body);
            Kit.Fill(sdlBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -SdlBarH), Vector2.zero);
            Kit.Img(sdlBar, Theme.Surface, true);
            var stripe = Kit.Child("Stripe", sdlBar.transform);
            Kit.Fill(stripe, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(4, 0));
            Kit.Img(stripe, Theme.Warning, false);
            Kit.Label(sdlBar.transform, AboutModel.SdlBarTitle, TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(20, 0), new Vector2(-480, -8));
            var t = Kit.Label(sdlBar.transform, AboutModel.SdlBarText, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(20, 8), new Vector2(-480, -2));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var bh = Kit.Child("Buttons", sdlBar.transform);
            Kit.Fill(bh, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-464, -24), new Vector2(-14, 24));
            var hl = bh.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            Kit.Button(bh.transform, "DETAILS", Kit.Style.Secondary, () => SettingsTab.OpenInFrontend(SettingsTab.AboutCat), 200).gameObject.name = "RF Sdl Details";
            Kit.Button(bh.transform, "DISMISS", Kit.Style.Ghost, () => { sdlDismissed = true; UpdateSdlBar(); if (first != null) MenuNav.RequestFocus(first); }, 200).gameObject.name = "RF Sdl Dismiss";
        }

        void UpdateSdlBar()
        {
            bool on = AboutModel.ShowSdlBar(Plugin.Pad != null && Plugin.Pad.Available, sdlDismissed);
            if (sdlBar.activeSelf != on) sdlBar.SetActive(on);
            row.offsetMax = new Vector2(row.offsetMax.x, on ? -(SdlBarH + Tokens.Space.M) : RowTop);
        }

        protected override void Shown()
        {
            Kit.Clear(row);
            string map; MatchScreen.PeekLast(out map);
            try { if (map != null && Lookup.Map(map) != null) KitBackdrop.Show(Lookup.Map(map).GetOrLoadImage()); } catch { }
            // Instant Action takes about two thirds of the width (mock 01), the Service Record the rest (0.85.20.79, Nick: never uses Campaign).
            first = Card("INSTANT ACTION", "Configure a match or play a map rotation.", map != null && Lookup.Map(map) != null ? "Last: " + Lookup.MapName(map) : "Pick a map, mode and armies", map,
                CoopEntry.OpenInstantAction, ArtSlot.InstantAction, 2f).gameObject;
            Card("SERVICE RECORD", "Your matches, kills and favorites.", "", null, ServiceScreen.Instance.Open, ArtSlot.ServiceRecord, 1f);   // artwork only, the numbers are on its screen (Nick 27 Dec)
            UpdateQuick(map);
            UpdateSdlBar();
            MenuNav.RequestFocus(first);
            resume = CoopEntry.AfterHub != CoopEntry.Resume.None;   // back from the hub: reopen the choice next frame
        }

        void UpdateQuick(string map)
        {
            string mode = null, resultMode = null; bool installed = false; string name = null; bool? night = null; string time = null; Sprite art = null;
            try
            {
                var last = MatchScreen.PeekLast(out map);
                var md = map != null ? Lookup.Map(map) : null;
                installed = md != null;
                name = map != null ? (installed ? Lookup.MapName(map) : System.IO.Path.GetFileNameWithoutExtension(map)) : null;
                var gm = last != null ? Lookup.Mode(last.Mode) : null;
                bool own = installed && md.metaData.hasBuiltInGameMode;
                mode = own ? "Map's own mode" : gm != null ? gm.name : last != null ? last.Mode : null;
                resultMode = own ? null : mode;
                if (last != null) { night = last.Night; time = last.TimeWord(OwnMaps.Is(md)); }
                if (installed) art = md.GetOrLoadImage();
            }
            catch { }
            bool enabled;
            string reason = PlayModel.QuickPlay(MatchScreen.HasLast, name, installed, mode, CoopBridge.Active, out enabled);
            KitFitLabel.SetText(quickLine, enabled ? PlayModel.QuickLine(name, mode, night, time) : reason);
            quickLine.color = enabled ? Theme.TextPrimary : Theme.TextSecondary;
            KitFitLabel.SetText(quickNote, enabled ? PlayModel.QuickNote : "");
            Kit.SetPicture(quickPic, art);
            AarOutcome result = AarOutcome.Draw;
            bool has = enabled && LastResult.For(map, resultMode, out result);
            quickResultCaption.gameObject.SetActive(has); quickResult.gameObject.SetActive(has);
            if (has)
            {
                quickResult.text = AarModel.Phrase(result);
                quickResult.color = AarModel.Good(result) ? Theme.Success : AarModel.Bad(result) ? Theme.Danger : Theme.TextPrimary;
            }
            quickKey.SetActive(enabled);
            quickBtn.interactable = enabled;
            QuickReady = enabled;
        }

        Button Panel(string title, Action click, float share)
        {
            var go = Kit.Child("RF Card " + title, row);
            go.AddComponent<LayoutElement>().flexibleWidth = share;
            var b = Kit.MakeCard(go, Theme.Interactive);
            b.onClick.AddListener(() => click());
            KitHousing.Inside(go);
            return b;
        }

        // Title, line and detail at the foot of a card; returns the detail.
        internal static Text CardText(Transform t, string title, string line, string detail)
        {
            Kit.Label(t, title, TS.Display, FontStyle.Bold, Theme.Text, TextAnchor.LowerLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -84), new Vector2(-20, -16));
            Kit.Label(t, line, TS.Body, FontStyle.Normal, Theme.Text, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -128), new Vector2(-20, -92));
            return Kit.Label(t, detail, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -170), new Vector2(-20, -134));
        }

        // The user's picture from BepInEx/Reloaded/Images wins over the map picture.
        Button Card(string title, string line, string detail, string scene, Action click, ArtSlot art, float share)
        {
            var b = Panel(title, click, share);
            var go = b.gameObject;
            var own = CustomImages.Sprite(art) ?? CustomImages.BuiltInSprite(art);
            if (own != null)
            {
                var pic = Kit.Picture(go.transform, new Vector2(CardEdge, CardEdge), new Vector2(-CardEdge, -CardEdge), Vector2.zero, Vector2.one);
                Kit.SetPicture(pic, own);
            }
            else if (scene != null && Lookup.Map(scene) != null)
            {
                var pic = Kit.Picture(go.transform, new Vector2(CardEdge, CardEdge), new Vector2(-CardEdge, -CardEdge), Vector2.zero, Vector2.one);
                try { Kit.SetPicture(pic, Lookup.Map(scene).GetOrLoadImage()); } catch { Kit.SetPicture(pic, null); }
            }
            var shade = Kit.Child("Shade", go.transform);
            Kit.Fill(shade, new Vector2(0, 0), new Vector2(1, 0), new Vector2(CardEdge, CardEdge), new Vector2(-CardEdge, 217));
            Kit.Img(shade, Theme.Alpha(Theme.Background, 0.9f), false);
            CardText(shade.transform, title, line, detail);
            return b;
        }

        // COOP-01b: after OnShown has restored focus on PLAY, so the choice screen's Back returns to the card.
        bool resume;
        public override void Tick() { if (resume && Kit.Top == this) { resume = false; CoopEntry.ResumeOnPlay(); } }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            Std(p, "Open");
            p.Add(new KeyValuePair<string, string>("B", "Quit"));
        }
    }

    // ================= MODS (v0.68.0, mock 09): the installed-mod manager directly, Workshop and Map Editor =================
    internal class ModsTab : FrontTab
    {
        public static readonly ModsTab Instance = new ModsTab();
        protected override string TabName => "MODS";
        ModsView modsView;
        internal void ReviewLongestName() { if (modsView != null) modsView.FocusLongestName(); }
        bool ltWas, rtWas;
        const float DetailsW = 440f, ToolH = 48f;   // ModsView's details width and toolbar height

        public static void Show() => Kit.Swap(Kit.Top as KitScreen ?? PlayTab.Instance, Instance);

        protected override void BuildTab()
        {
            modsView = new ModsView(this, Body, 0f, DetailsW, Tokens.Metrics.ColumnGap);
            // Workshop and Map Editor sit above the details pane, level with the search / filter toolbar (mock 09).
            ((RectTransform)modsView.Details.transform).offsetMax = new Vector2(0, -(ToolH + Tokens.Metrics.CardGap + HudFrameModel.Top(HousingKind.Frame)));
            var acts = Kit.Child("Mod Actions", Body);
            Kit.Fill(acts, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-DetailsW, -ToolH), Vector2.zero);
            var hl = acts.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            // UX-03d: Lucide icons on centered icon buttons instead of a text arrow (secondary routes, visual 13).
            Kit.Button(acts.transform, "WORKSHOP", Kit.Style.Secondary, Frontend.Workshop, 200, IconId.ExternalLink, true).gameObject.name = "RF Workshop";
            Kit.Button(acts.transform, "MAP EDITOR", Kit.Style.Secondary, Frontend.MapEditor, 200, IconId.Map, true).gameObject.name = "RF Map Editor";
        }

        protected override void Shown() { modsView.SetActive(true); modsView.Load(true); }

        // v0.65.3: Menu reloads content while changes wait (board Mods 2); else Quick Play.
        public override bool OnPrimary()
        {
            if (ModsView.Changes.Count > 0) { ModsView.ReloadContent(); return true; }
            return base.OnPrimary();
        }

        public override void OnHidden() { base.OnHidden(); ModsView.AskAfterLeave(); }
        public override bool OnInput(Gamepad pad, GameObject focus) => modsView.OnInput(pad, focus, ref ltWas, ref rtWas);
        public override void Tick() => modsView.Tick();

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (modsView == null) return;
            modsView.Prompts(p, focus);
            p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            p.Add(new KeyValuePair<string, string>("B", "Play"));
        }
    }

    // One-time copy of the files Milestone 01 changes how they're written (map lists, match presets, last match).
    internal static class Backup
    {
        static bool done;
        public static void Once()
        {
            if (done) return;
            done = true;
            try
            {
                string to = System.IO.Path.Combine(Reloaded.Folder, "backup-before-v0.68");
                if (System.IO.Directory.Exists(to)) return;
                System.IO.Directory.CreateDirectory(to);
                CopyDir(System.IO.Path.Combine(Reloaded.Folder, "MapLists"), System.IO.Path.Combine(to, "MapLists"));
                CopyDir(System.IO.Path.Combine(Reloaded.Folder, "MatchPresets"), System.IO.Path.Combine(to, "MatchPresets"));
                string last = System.IO.Path.Combine(Reloaded.Folder, "last-match.txt");
                if (System.IO.File.Exists(last)) System.IO.File.Copy(last, System.IO.Path.Combine(to, "last-match.txt"));
                Plugin.Log.LogInfo("Backed up map lists, match presets and last match to " + to);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Backup before v0.68: " + e.Message); }
        }

        static void CopyDir(string from, string to)
        {
            if (!System.IO.Directory.Exists(from)) return;
            System.IO.Directory.CreateDirectory(to);
            foreach (var f in System.IO.Directory.GetFiles(from)) System.IO.File.Copy(f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f)), true);
            foreach (var d in System.IO.Directory.GetDirectories(from)) CopyDir(d, System.IO.Path.Combine(to, System.IO.Path.GetFileName(d)));
        }
    }


}
