// Reloaded frontend (v0.31; Milestone 01 v0.68.0): replaces the game's main menu and PLAY page with three
// tabs switched with LB/RB: PLAY (the landing: Instant Action, Campaign; Menu = Quick Play), MODS (installed
// mods, Workshop, Map Editor) and SETTINGS. HOME and CONTENT (v0.31-v0.67) are no longer reachable; their
// classes stay until the consolidated Match screen covers everything they did (v0.68.5). The tabs only route: every card opens a screen that already exists
// (the Instant Action hub, the game's campaign, mods and options pages), so nothing is built twice.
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
            animations = c.Bind("Interface", "MenuAnimations", true, "Short fade when Reloaded screens and tabs open.");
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
            if (menu == null) { pending = null; if (hadMenu && Kit.AnyOpen) Kit.CloseAll(); hadMenu = false; return; }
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
            TitleText.fontSize = TS.Display;
            TitleText.text = "RAVENFIELD  " + Theme.Rich(Tokens.Colors.Accent) + "RELOADED</color>";   // wordmark (Nick 7 Dec: plain text); Accent is the brand mark here
            BuildTab();
        }

        public override void OnShown()
        {
            Frontend.Last = this;
            // Version under the wordmark (v0.68.0): the footer's right side holds the tab's buttons (QUICK PLAY, QUIT).
            SubText.fontSize = TS.SectionLabel; SubText.fontStyle = FontStyle.Bold; SubText.color = Theme.Disabled;
            SubText.text = "RELOADED v" + Plugin.Version;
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
            if (MatchScreen.HasLast) p.Add(new KeyValuePair<string, string>("Start", "Quick Play"));
        }
    }

    // ================= HOME =================
    internal class HomeTab : FrontTab
    {
        public static readonly HomeTab Instance = new HomeTab();
        protected override string TabName => "HOME";

        Image qpPic;
        Text qpName, qpMode, qpInfo, qpLabel;
        Button startBtn, editBtn, listBtn;
        Text listLine;
        RectTransform recentRow, favRow;
        GameObject listCard;
        // v0.66.0 (board Safe 5): "Controller support is off" when SDL2 didn't load; DISMISS hides it this session.
        GameObject sdlBar, leftCol, rightCol;
        static bool sdlDismissed;
        const float SdlBarH = 76f;   // two text lines + buttons (no bar-height token; same as the Mods reload bar)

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
            Kit.Button(bh.transform, "DISMISS", Kit.Style.Ghost, () => { sdlDismissed = true; UpdateSdlBar(); MenuNav.RequestFocus(startBtn.gameObject); }, 200).gameObject.name = "RF Sdl Dismiss";
        }

        void UpdateSdlBar()
        {
            bool on = AboutModel.ShowSdlBar(Plugin.Pad != null && Plugin.Pad.Available, sdlDismissed);
            if (sdlBar.activeSelf != on) sdlBar.SetActive(on);
            float top = on ? -(SdlBarH + Tokens.Metrics.CardGap) : 0f;
            ((RectTransform)leftCol.transform).offsetMax = new Vector2(((RectTransform)leftCol.transform).offsetMax.x, top);
            ((RectTransform)rightCol.transform).offsetMax = new Vector2(((RectTransform)rightCol.transform).offsetMax.x, top);
        }

        protected override void BuildTab()
        {
            BuildSdlBar();
            var left = Kit.Child("Left", Body);
            leftCol = left;
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(1040, 0));

            // Quick Play card (a panel; its buttons are the selectables).
            var qp = Kit.Child("RF Quick Play Card", left.transform);
            Kit.Fill(qp, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -600), Vector2.zero);
            Kit.Img(qp, Theme.Surface, true);
            qpPic = Kit.Picture(qp.transform, new Vector2(6, 6), new Vector2(-6, -6), Vector2.zero, Vector2.one);
            var shade = Kit.Child("Shade", qp.transform);
            Kit.Fill(shade, new Vector2(0, 0), new Vector2(1, 0), new Vector2(6, 6), new Vector2(-6, 280));
            Kit.Img(shade, Theme.Alpha(Theme.Background, 0.88f), false);
            var tag = Kit.Child("Tag", qp.transform);
            Kit.Fill(tag, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -62), new Vector2(380, -20));
            Kit.Img(tag, Theme.Alpha(Theme.Background, 0.8f), true);
            qpLabel = Kit.Label(tag.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-10, 0));
            qpLabel.supportRichText = true;
            qpName = Kit.Label(shade.transform, "", TS.Display, FontStyle.Bold, Theme.Text, TextAnchor.LowerLeft, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(26, -86), new Vector2(0, -14));
            qpMode = Kit.Label(shade.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerRight, new Vector2(0.6f, 1), new Vector2(1, 1), new Vector2(0, -80), new Vector2(-26, -14));
            qpInfo = Kit.Label(shade.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -150), new Vector2(-26, -96));
            qpInfo.supportRichText = true;
            var btns = Kit.Child("Buttons", shade.transform);
            Kit.Fill(btns, new Vector2(0, 0), new Vector2(1, 0), new Vector2(26, 22), new Vector2(-26, 86));
            var bh = btns.AddComponent<HorizontalLayoutGroup>(); bh.spacing = 14; bh.childControlWidth = true; bh.childControlHeight = true; bh.childForceExpandWidth = false; bh.childForceExpandHeight = true; bh.childAlignment = TextAnchor.MiddleLeft;
            startBtn = Kit.Button(btns.transform, "START", Kit.Style.Primary, Frontend.QuickPlay, 260);
            editBtn = Kit.Button(btns.transform, "EDIT MATCH", Kit.Style.Secondary, () => Frontend.OpenHub(null), 240);

            // Map lists strip.
            listCard = Kit.Child("RF Map Lists Card", left.transform);
            Kit.Fill(listCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -760), new Vector2(-300, -624));
            Kit.MakeCard(listCard, Theme.Interactive).onClick.AddListener(() => Frontend.OpenHub(MapListsScreen.Instance));
            var accent = Kit.Child("Bar", listCard.transform);
            Kit.Fill(accent, new Vector2(0, 0), new Vector2(0, 1), new Vector2(18, 30), new Vector2(24, -30));
            Kit.Img(accent, Theme.Success, true);
            Kit.Label(listCard.transform, "MAP LISTS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(42, 2), new Vector2(-16, -10));
            listLine = Kit.Label(listCard.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.Text, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(42, 8), new Vector2(-16, -4));
            var lb = Kit.Child("Play List", left.transform);
            Kit.Fill(lb, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-284, -760), new Vector2(0, -624));
            var lbv = lb.AddComponent<VerticalLayoutGroup>(); lbv.childControlWidth = true; lbv.childControlHeight = true; lbv.childForceExpandHeight = true;
            listBtn = Kit.Button(lb.transform, "PLAY LIST", Kit.Style.Secondary, () => { if (!string.IsNullOrEmpty(MapLists.LastList)) Frontend.PlayList(MapLists.LastList); }, 200);

            // Right column: recent, favorites, shortcuts.
            var right = Kit.Child("Right", Body);
            rightCol = right;
            Kit.Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(1040 + Tokens.Metrics.ColumnGap, 0), Vector2.zero);
            Frontend.Caption(right.transform, "RECENT", 0);
            recentRow = Frontend.Row(right.transform, "Recent", Tokens.Metrics.CardGap);
            Kit.Fill(recentRow.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -220), new Vector2(0, -40));
            Frontend.Caption(right.transform, "★ FAVORITES", -240);
            favRow = Frontend.Row(right.transform, "Favorites", Tokens.Metrics.CardGap);
            Kit.Fill(favRow.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -460), new Vector2(0, -280));
            Frontend.Caption(right.transform, "SHORTCUTS", -480);
            var sc = Kit.Child("Shortcuts", right.transform);
            Kit.Fill(sc, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -760), new Vector2(0, -520));
            var g = sc.AddComponent<GridLayoutGroup>(); g.cellSize = new Vector2(400, 110); g.spacing = new Vector2(Tokens.Metrics.CardGap, Tokens.Metrics.CardGap); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
            Frontend.RouteCard(sc.transform, "Armies & mutators", "Teams, weapons, vehicles", null, () => Frontend.OpenHub(ArmiesScreen.Instance), TS.ItemTitle);
            Frontend.RouteCard(sc.transform, "Campaign", "Conquer a map, battle by battle", null, () => Frontend.Go(4), TS.ItemTitle);
            Frontend.RouteCard(sc.transform, "Mods", "Turn mods on or off", null, ContentTab.OpenMods, TS.ItemTitle);
            Frontend.RouteCard(sc.transform, "Reloaded settings", "Controls, aiming, vehicles", null, Plugin.OpenModSettings, TS.ItemTitle);
            // Shortcut cells share the column width.
            g.cellSize = new Vector2(Mathf.Max(200f, (Tokens.ReferenceWidth - 2 * Tokens.Metrics.PageInset - 1040f - Tokens.Metrics.ColumnGap - Tokens.Metrics.CardGap) / 2f), 110);
        }

        protected override void Shown()
        {
            UpdateSdlBar();
            string map;
            var s = MatchScreen.PeekLast(out map);
            var m = Lookup.Map(map);
            try { Kit.SetPicture(qpPic, m != null ? m.GetOrLoadImage() : null); } catch { Kit.SetPicture(qpPic, null); }
            if (s != null && m != null)
            {
                qpLabel.text = "QUICK PLAY  " + Theme.Rich(Tokens.Colors.TextSecondary) + "·  your last match</color>";
                qpName.text = Lookup.MapName(m).ToUpperInvariant() + (MatchScreen.Favorites.Contains(m.sceneName) ? "  ★" : "");
                qpMode.text = s.Mode ?? "Default mode";
                var parts = new List<string>();
                parts.Add((s.Bots0.HasValue ? s.Bots0.Value.ToString() : "auto") + " vs " + (s.Bots1.HasValue ? s.Bots1.Value.ToString() : "auto") + " bots");
                if (s.Night == true) parts.Add("Night");
                parts.Add(string.IsNullOrEmpty(s.Preset) ? "Default armies" : s.Preset);
                if (s.Respawn.HasValue) parts.Add(Mathf.RoundToInt(s.Respawn.Value) + " s respawn");
                if (s.Fields.Count > 0) parts.Add(s.Fields.Count + (s.Fields.Count == 1 ? " mode setting" : " mode settings"));
                qpInfo.text = string.Join("   ·   ", parts.ToArray());
                startBtn.gameObject.SetActive(true);
            }
            else
            {
                qpLabel.text = "QUICK PLAY";
                qpName.text = "NO MATCH YET";
                qpMode.text = "";
                qpInfo.text = "Set up a match once and it waits here for next time.";
                startBtn.gameObject.SetActive(false);
            }

            // Map lists.
            var lists = MapLists.LoadAll();
            var last = lists.FirstOrDefault(l => l.Name == MapLists.LastList);
            listLine.text = last != null ? last.Name + "  ·  " + last.Entries.Count + (last.Entries.Count == 1 ? " map" : " maps")
                : lists.Count > 0 ? lists.Count + " saved" : "Play maps back to back";
            listBtn.gameObject.SetActive(last != null && last.Entries.Count > 0);

            // Recent and favorites (current Quick Play map left out of recent).
            Kit.Clear(recentRow);
            var recent = MatchScreen.Recent.Where(x => Lookup.Map(x) != null && !string.Equals(x, map, StringComparison.OrdinalIgnoreCase)).Take(3).ToList();
            foreach (var sc in recent) { var scene = sc; Frontend.MapTile(recentRow, scene, Lookup.MapName(scene), () => Frontend.OpenHub(null, scene)); }
            if (recent.Count == 0) Empty(recentRow, "Maps you play show up here");
            Kit.Clear(favRow);
            var favs = MatchScreen.Favorites.Where(x => Lookup.Map(x) != null).OrderBy(x => Lookup.MapName(x)).ToList();
            foreach (var f in favs.Take(favs.Count > 3 ? 2 : 3)) { var scene = f; Frontend.MapTile(favRow, scene, "★ " + Lookup.MapName(scene), () => Frontend.OpenHub(null, scene)); }
            if (favs.Count > 3) Frontend.RouteCard(favRow, "All favorites", favs.Count + " maps", null, () => ContentTab.BrowseMaps("★ FAVORITES"), TS.ItemTitle);
            if (favs.Count == 0) Empty(favRow, "R3 on a map adds it to your favorites");

            MenuNav.RequestFocus(startBtn.gameObject.activeSelf ? startBtn.gameObject : editBtn.gameObject);
        }

        static void Empty(RectTransform row, string text)
        {
            var go = Kit.Child("Empty", row);
            Kit.Img(go, Theme.Surface, true);
            Kit.Label(go.transform, text, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-16, 0));
        }

        public override bool OnBack() { if (!Plugin.SettingsOpen) Frontend.Quit(); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            bool tile = focus != null && focus.name.StartsWith("RF Tile");
            Std(p, tile ? "Set up match" : "Select");
            p.Add(new KeyValuePair<string, string>("B", "Quit"));
        }
    }

    // ================= PLAY (v0.68.0, mock 01): the landing =================
    internal class PlayTab : FrontTab
    {
        public static readonly PlayTab Instance = new PlayTab();
        protected override string TabName => "PLAY";
        RectTransform row;
        GameObject first, sdlBar;
        Button quickBtn;
        // v0.66.0 (board Safe 5): "Controller support is off" when SDL2 didn't load; DISMISS hides it this session.
        static bool sdlDismissed;
        const float SdlBarH = 76f;   // two text lines + buttons (no bar-height token; same as the Mods reload bar)

        protected override void BuildTab()
        {
            row = Frontend.Row(Body, "Cards", Tokens.Metrics.ColumnGap);
            Kit.Fill(row.gameObject, Vector2.zero, Vector2.one, new Vector2(0, 40), new Vector2(0, -20));
            BuildSdlBar();
            Kit.Button(ActionRow, "QUIT", Kit.Style.Secondary, Frontend.Quit, 200);
            quickBtn = Kit.Button(ActionRow, "QUICK PLAY", Kit.Style.Secondary, Frontend.QuickPlay, 260);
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
            row.offsetMax = new Vector2(row.offsetMax.x, on ? -(SdlBarH + Tokens.Metrics.CardGap + 20) : -20);
        }

        protected override void Shown()
        {
            Kit.Clear(row);
            string map; MatchScreen.PeekLast(out map);
            // Instant Action takes about two thirds of the width (mock 01), Campaign the rest.
            first = Card("INSTANT ACTION", "Configure a match or play a map rotation.", map != null && Lookup.Map(map) != null ? "Last: " + Lookup.MapName(map) : "Pick a map, mode and armies", map,
                () => Frontend.OpenHub(null), ArtSlot.InstantAction, 2f).gameObject;
            Card("CAMPAIGN", "Conquer a map, battle by battle.", "The game's campaign screens", null, () => Frontend.Go(4), ArtSlot.Campaign, 1f);
            quickBtn.gameObject.SetActive(MatchScreen.HasLast);
            UpdateSdlBar();
            MenuNav.RequestFocus(first);
        }

        // The user's picture from BepInEx/Reloaded/Images wins over the map picture.
        Button Card(string title, string line, string detail, string scene, Action click, ArtSlot art, float share)
        {
            var go = Kit.Child("RF Card " + title, row);
            go.AddComponent<LayoutElement>().flexibleWidth = share;
            var b = Kit.MakeCard(go, Theme.Interactive);
            b.onClick.AddListener(() => click());
            var own = CustomImages.Sprite(art);
            if (own != null)
            {
                var pic = Kit.Picture(go.transform, new Vector2(6, 6), new Vector2(-6, -6), Vector2.zero, Vector2.one);
                Kit.SetPicture(pic, own);
            }
            else if (scene != null && Lookup.Map(scene) != null)
            {
                var pic = Kit.Picture(go.transform, new Vector2(6, 6), new Vector2(-6, -6), Vector2.zero, Vector2.one);
                try { Kit.SetPicture(pic, Lookup.Map(scene).GetOrLoadImage()); } catch { Kit.SetPicture(pic, null); }
            }
            var shade = Kit.Child("Shade", go.transform);
            Kit.Fill(shade, new Vector2(0, 0), new Vector2(1, 0), new Vector2(6, 6), new Vector2(-6, 210));
            Kit.Img(shade, Theme.Alpha(Theme.Background, 0.9f), false);
            Kit.Label(shade.transform, title, TS.Display, FontStyle.Bold, Theme.Text, TextAnchor.LowerLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -84), new Vector2(-20, -16));
            Kit.Label(shade.transform, line, TS.Body, FontStyle.Normal, Theme.Text, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -128), new Vector2(-20, -92));
            Kit.Label(shade.transform, detail, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -170), new Vector2(-20, -134));
            return b;
        }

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
        bool ltWas, rtWas;
        const float DetailsW = 440f, ToolH = 48f;   // ModsView's details width and toolbar height

        public static void Show() => Kit.Swap(Kit.Top as KitScreen ?? PlayTab.Instance, Instance);

        protected override void BuildTab()
        {
            modsView = new ModsView(this, Body, 0f, DetailsW, Tokens.Metrics.ColumnGap);
            // Workshop and Map Editor sit above the details pane, level with the search / filter toolbar (mock 09).
            ((RectTransform)modsView.Details.transform).offsetMax = new Vector2(0, -(ToolH + Tokens.Metrics.CardGap));
            var acts = Kit.Child("Mod Actions", Body);
            Kit.Fill(acts, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-DetailsW, -ToolH), Vector2.zero);
            var hl = acts.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            Kit.Button(acts.transform, "WORKSHOP  ↗", Kit.Style.Secondary, Frontend.Workshop, 200).gameObject.name = "RF Workshop";
            Kit.Button(acts.transform, "MAP EDITOR", Kit.Style.Secondary, Frontend.MapEditor, 200).gameObject.name = "RF Map Editor";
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

    // ================= CONTENT: sub-sections on the left, the map library inline =================
    internal class ContentTab : FrontTab
    {
        public static readonly ContentTab Instance = new ContentTab();
        protected override string TabName => "CONTENT";
        MapGrid grid;
        MapDetails details;
        RectTransform chips;
        GameObject libraryItem, modsItem, libRoot, detailsRoot;
        bool ltWas, rtWas;
        // v0.65.0 (board Mods 1): MODS is a section of CONTENT (0 = map library, 1 = mods).
        ModsView modsView;
        int section, pendingSection = -1;
        readonly List<GameObject> sectionItems = new List<GameObject>();

        public static void OpenMods() => ModsTab.Show();   // v0.68.0: MODS is a top-level tab

        public static void BrowseMaps(string category)
        {
            var c = Instance;
            if (category != null) { int i = Array.IndexOf(MapGrid.Cats, category); if (i >= 0) c.pendingCat = i; }
            Kit.Swap(Kit.Top as KitScreen ?? HomeTab.Instance, c);
        }
        int pendingCat = -1;

        protected override void BuildTab()
        {
            // Sections.
            var nav = Kit.Child("Sections", Body);
            Kit.Fill(nav, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(250, 0));
            var vl = nav.AddComponent<VerticalLayoutGroup>(); vl.spacing = Tokens.Metrics.CardGap; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false;
            libraryItem = Section(nav.transform, "MAP LIBRARY", true, () => { if (section != 0) ShowSection(0); var f = grid.Find(grid.Cards.Values.FirstOrDefault()); if (f != null) MenuNav.RequestFocus(f); });
            modsItem = Section(nav.transform, "MODS", false, () => { if (section != 1) ShowSection(1); else if (modsView.FirstRow() == null) MenuNav.RequestFocus(modsItem); });
            sectionItems.Add(libraryItem); sectionItems.Add(modsItem);
            Section(nav.transform, "SAVED CONFIGS", false, () => { ArmiesScreen.OpenPresetsOnShow = true; Frontend.OpenHub(ArmiesScreen.Instance); });
            Section(nav.transform, "MAP LISTS", false, () => Frontend.OpenHub(MapListsScreen.Instance));
            Section(nav.transform, "MAP EDITOR", false, Frontend.MapEditor);
            Section(nav.transform, "WORKSHOP  ↗", false, Frontend.Workshop);

            // Library: category chips, grid, details with actions.
            var lib = Kit.Child("Library", Body);
            libRoot = lib;
            Kit.Fill(lib, new Vector2(0, 0), new Vector2(1, 1), new Vector2(250 + Tokens.Metrics.ColumnGap, 0), new Vector2(-(440 + Tokens.Metrics.ColumnGap), 0));
            var cr = Kit.Child("Chips", lib.transform);
            Kit.Fill(cr, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -52), Vector2.zero);
            var hl = cr.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 4; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true; hl.childAlignment = TextAnchor.MiddleLeft;
            chips = (RectTransform)cr.transform;
            grid = new MapGrid(lib.transform, new Vector2(236, 192), 64);
            grid.OnClick = PlayNow;
            grid.Changed = Repopulate;

            var right = Kit.Child("Details", Body);
            detailsRoot = right;
            Kit.Fill(right, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-440, 0), Vector2.zero);
            details = new MapDetails(right, 240, 236);
            var acts = Kit.Child("Actions", right.transform);
            Kit.Fill(acts, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 22), new Vector2(-22, 222));
            var av = acts.AddComponent<VerticalLayoutGroup>(); av.spacing = Tokens.Metrics.CardGap; av.childControlWidth = true; av.childControlHeight = true; av.childForceExpandHeight = true;
            Kit.Button(acts.transform, "PLAY NOW", Kit.Style.Primary, () => { if (details.Shown != null) PlayNow(details.Shown); }, 200);
            Kit.Button(acts.transform, "SET UP MATCH", Kit.Style.Secondary, () => { if (details.Shown != null) SetUp(details.Shown); }, 200);
            Kit.Button(acts.transform, "ADD TO MAP LIST", Kit.Style.Secondary, () => { if (details.Shown != null) AddToList(details.Shown); }, 200);
            modsView = new ModsView(this, Body, 250 + Tokens.Metrics.ColumnGap, 440, Tokens.Metrics.ColumnGap);
        }

        // Switch the middle and right columns between the map library and MODS; the open section gets the marker.
        void ShowSection(int s)
        {
            if (section == 1 && s != 1 && ModsView.AskReload(() => ShowSection(s))) return;   // v0.65.3 ask on leave
            section = s;
            libRoot.SetActive(s == 0); detailsRoot.SetActive(s == 0);
            modsView.SetActive(s == 1);
            for (int i = 0; i < sectionItems.Count; i++) StyleSection(sectionItems[i], i == s);
            if (s == 1) modsView.Load(true);
            else { MapGrid.Search = ""; grid.Load(); Repopulate(); }
        }

        static void StyleSection(GameObject go, bool current)
        {
            go.GetComponent<Image>().color = current ? Theme.InteractiveSelected : Theme.Clear;
            var bar = go.transform.Find("Bar"); if (bar != null) bar.gameObject.SetActive(current);
            var t = go.GetComponentInChildren<Text>(); if (t != null) t.color = current ? Theme.Text : Theme.TextSecondary;
        }

        static GameObject Section(Transform parent, string label, bool current, Action click)
        {
            var go = Kit.Child("RF Section " + label, parent);
            go.AddComponent<LayoutElement>().preferredHeight = 62;
            Kit.MakeCard(go, current ? Theme.InteractiveSelected : Theme.Clear).onClick.AddListener(() => click());
            var bar = Kit.Child("Bar", go.transform);
            Kit.Fill(bar, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 10), new Vector2(4, -10));
            Kit.Img(bar, Theme.TextSecondary, false);   // the open section: neutral marker (focus is the Accent ring)
            bar.SetActive(current);
            Kit.Label(go.transform, label, TS.Body, FontStyle.Bold, current ? Theme.Text : Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(-10, 0));
            return go;
        }

        protected override void Shown()
        {
            if (pendingSection >= 0 || pendingCat >= 0) { int ps = pendingSection >= 0 ? pendingSection : 0; pendingSection = -1; if (pendingCat >= 0) { grid.Cat = pendingCat; pendingCat = -1; } ShowSection(ps); if (ps == 1) return; }
            else if (section == 1) { ShowSection(1); return; }
            MapGrid.Search = "";   // the search starts empty each time; sort and filters are kept (Nick, 8 Dec)
            grid.Load();
            Repopulate();
        }

        bool refocus;
        void Repopulate()
        {
            grid.BuildChips(chips, "LT", "RT", Repopulate);
            details.Shown = null;
            var first = grid.Populate(null);
            grid.Count.text = grid.CountText();
            details.Show(grid.Cards.Values.FirstOrDefault());
            // Live search / filter rebuilds run under the keyboard or the filter panel: focus the first map once
            // they close instead of taking their focus.
            if (Kit.Top == this) MenuNav.RequestFocus(first ?? libraryItem); else refocus = true;
        }

        // ---------- actions ----------
        static void PlayNow(MapEntryData m)
        {
            string scene = m.sceneName;
            Frontend.RunInInstantAction(() => { MatchScreen.EnsureLoaded(); MatchScreen.CurrentMap = scene; return MatchScreen.StartMatch(); });
        }

        static void SetUp(MapEntryData m) { Frontend.OpenHub(null, m.sceneName); }

        static void AddToList(MapEntryData m)
        {
            var lists = MapLists.LoadAll();
            var items = new List<KeyValuePair<string, Action>>();
            foreach (var l in lists)
            {
                var list = l;
                items.Add(new KeyValuePair<string, Action>(l.Name + "  (" + l.Entries.Count + ")", () =>
                {
                    list.Entries.Add(new MapListEntry { Map = m.sceneName });
                    MapLists.Save(list, lists);
                    MapLists.LastList = list.Name;
                    Toast.Show("Added " + Lookup.MapName(m) + " to " + list.Name);
                }));
            }
            items.Add(new KeyValuePair<string, Action>("+ New map list...", () => RenameBox.Show("New map list", "Map list", name =>
            {
                if (string.IsNullOrEmpty(name)) return;
                var nl = MapLists.Create(name);
                nl.Entries.Add(new MapListEntry { Map = m.sceneName });
                MapLists.Save(nl, lists);
                MapLists.LastList = nl.Name;
                Toast.Show("Created " + name);
            })));
            ActionMenu.Show("Add " + Lookup.MapName(m) + " to", items);
        }

        // v0.65.3: Menu reloads content while MODS has changes waiting (board Mods 2); else Quick Play.
        public override bool OnPrimary()
        {
            if (section == 1 && ModsView.Changes.Count > 0) { ModsView.ReloadContent(); return true; }
            return base.OnPrimary();
        }

        public override void OnHidden()
        {
            base.OnHidden();
            if (section == 1) ModsView.AskAfterLeave();
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (section == 1) return modsView.OnInput(pad, focus, ref ltWas, ref rtWas);
            bool lt = pad.LTHeld, rt = pad.RTHeld;
            if (lt && !ltWas) { grid.CycleCat(-1); Repopulate(); }
            if (rt && !rtWas) { grid.CycleCat(1); Repopulate(); }
            ltWas = lt; rtWas = rt;
            // v0.63.1: X search and Y sort & filter, as in every browser (Set up / Add to list: buttons + View menu).
            if (pad.Pressed(Btn.X)) { grid.OpenSearch(); return true; }
            if (pad.Pressed(Btn.Y)) { grid.OpenFilters(); return true; }
            var m = grid.At(focus);
            if (m == null)
            {
                if (pad.Pressed(Btn.Back) && grid.Cards.Count == 0 && grid.Narrowed) { grid.ClearAll(); return true; }
                return false;
            }
            if (pad.Pressed(Btn.RStick)) { grid.ToggleFav(m); details.Show(m, true); }
            else if (pad.Pressed(Btn.Back))
                ActionMenu.Show(Lookup.MapName(m), new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Play now", () => PlayNow(m)),
                    new KeyValuePair<string, Action>("Set up match", () => SetUp(m)),
                    new KeyValuePair<string, Action>("Add to map list", () => AddToList(m)),
                    new KeyValuePair<string, Action>(MatchScreen.Favorites.Contains(m.sceneName) ? "Remove from favorites" : "Add to favorites", () => { grid.ToggleFav(m); details.Shown = null; }),
                    new KeyValuePair<string, Action>("Random map", () => { var r = grid.Random(); if (r != null) details.Show(r); }),
                });
            return false;
        }

        public override void Tick()
        {
            if (section == 1) { modsView.Tick(); return; }
            grid.TickImages();
            if (refocus && Kit.Top == this) { refocus = false; var f = grid.Cards.Keys.FirstOrDefault(); MenuNav.RequestFocus(f ?? libraryItem); }
            if (Kit.Top == this && Input.GetKeyDown(KeyCode.Q)) { grid.CycleCat(-1); Repopulate(); }
            else if (Kit.Top == this && Input.GetKeyDown(KeyCode.E)) { grid.CycleCat(1); Repopulate(); }
            var m = grid.At(MenuNav.CurrentFocus);
            if (m != null) details.Show(m);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (section == 1 && modsView != null) { modsView.Prompts(p, focus); p.Add(new KeyValuePair<string, string>("LB RB", "Tabs")); }
            else if (grid != null && grid.At(focus) != null)
            {
                p.Add(new KeyValuePair<string, string>("A", "Play now"));
                p.Add(new KeyValuePair<string, string>("X", "Search"));
                p.Add(new KeyValuePair<string, string>("Y", "Sort & filter"));
                p.Add(new KeyValuePair<string, string>("View", "More"));
                p.Add(new KeyValuePair<string, string>("R3", "Favorite"));
                p.Add(new KeyValuePair<string, string>("LT RT", "Category"));
                p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            }
            else
            {
                Std(p, "Open");
                p.Add(new KeyValuePair<string, string>("X", "Search"));
                p.Add(new KeyValuePair<string, string>("Y", "Sort & filter"));
                if (grid != null && grid.Cards.Count == 0 && grid.Narrowed) p.Add(new KeyValuePair<string, string>("View", "Clear all"));
            }
            p.Add(new KeyValuePair<string, string>("B", "Home"));
        }
    }

}
