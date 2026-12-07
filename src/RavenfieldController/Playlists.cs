// Map playlists (Ravenfield: Reloaded v0.24). A PLAYLISTS button next to Instant Action's Play opens
// an editor: saved playlists on the left, a map browser in the middle and the running order on the
// right (mode per map, reorder, remove). Playlists save themselves to BepInEx/Reloaded/Playlists/*.txt.
// Starting one plays the first map with the Instant Action settings (bots, team, respawn, length,
// mutators); after each match the next map starts automatically, with a countdown on the victory
// screen. Single matches are untouched: the game's own Play button works as before.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Ravenfield.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class Playlists
    {
        internal class Item { public string map, mode; }
        internal class Playlist { public string name = "", file; public List<Item> items = new List<Item>(); }

        static ConfigEntry<bool> autoAdvance;
        static ConfigEntry<int> countdown;
        static ConfigEntry<string> lastEdited;
        static readonly FieldInfo restartArmed = AccessTools.Field(typeof(GameManager), "restartArmed");

        public static string Folder => Path.Combine(Reloaded.Folder, "Playlists");

        public static void Bind(ConfigFile c)
        {
            autoAdvance = c.Bind("Playlists", "AutoAdvance", true, "After a playlist match ends, start the next map automatically after a countdown. Off waits on the victory screen until you press Enter or hold Y.");
            countdown = c.Bind("Playlists", "CountdownSeconds", 15, new ConfigDescription("Seconds from the end of a playlist match to the next map.", new AcceptableValueRange<int>(5, 60)));
            lastEdited = c.Bind("Game", "LastPlaylist", "", "Playlist shown first when the editor opens.");
        }

        public static void Patch(Harmony h) { h.PatchAll(typeof(GameEndedPatch)); h.PatchAll(typeof(MainMenuEscapePatch)); }

        // ================= storage =================
        static List<Playlist> LoadAll()
        {
            var list = new List<Playlist>();
            try
            {
                Directory.CreateDirectory(Folder);
                foreach (var f in Directory.GetFiles(Folder, "*.txt").OrderBy(x => x))
                {
                    var p = new Playlist { file = f, name = Path.GetFileNameWithoutExtension(f) };
                    foreach (var raw in File.ReadAllLines(f))
                    {
                        var line = raw.Trim();
                        if (line.StartsWith("#") || line.Length == 0) continue;
                        if (line.StartsWith("name=")) p.name = line.Substring(5).Trim();
                        else if (line.StartsWith("map="))
                        {
                            var parts = line.Substring(4).Split('|');
                            p.items.Add(new Item { map = parts[0].Trim(), mode = parts.Length > 1 ? parts[1].Trim() : "" });
                        }
                    }
                    list.Add(p);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Playlists: " + e.Message); }
            return list;
        }

        static void Save(Playlist p)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string safe = new string(p.name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray()).Trim();
                if (safe.Length == 0) safe = "Playlist";
                string target = Path.Combine(Folder, safe + ".txt");
                if (p.file != null && !string.Equals(p.file, target, StringComparison.OrdinalIgnoreCase))
                {
                    // Renamed: don't overwrite another playlist's file.
                    int n = 2;
                    while (File.Exists(target)) target = Path.Combine(Folder, safe + " " + n++ + ".txt");
                    if (File.Exists(p.file)) File.Delete(p.file);
                }
                var lines = new List<string> { "# Ravenfield: Reloaded playlist. One map per line: map=<scene>|<game mode>", "name=" + p.name };
                foreach (var it in p.items) lines.Add("map=" + it.map + "|" + it.mode);
                File.WriteAllLines(target, lines.ToArray());
                p.file = target;
                lastEdited.Value = p.name;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Playlist save failed: " + e.Message); }
        }

        static void Delete(Playlist p)
        {
            try { if (p.file != null && File.Exists(p.file)) File.Delete(p.file); }
            catch (Exception e) { Plugin.Log.LogWarning("Playlist delete failed: " + e.Message); }
        }

        // ================= game data =================
        static List<MapEntryData> AllMaps()
        {
            var list = new List<MapEntryData>();
            try
            {
                foreach (var m in ModManager.AllBuiltInMaps()) if (m != null && m.metaData.visibleInInstantAction) list.Add(m);
                foreach (var m in ModManager.AllCustomMaps())
                {
                    if (m == null) continue;
                    try { m.GetOrLoadMetadata(); } catch { }
                    if (m.metaData.visibleInInstantAction) list.Add(m);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Playlists: map list: " + e.Message); }
            return list;
        }

        static MapEntryData FindMap(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return null;
            foreach (var m in ModManager.AllAvailableMaps())
                if (m != null && string.Equals(m.sceneName, scene, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }

        static string MapName(MapEntryData m)
        {
            if (m == null) return "?";
            string n = m.metaData.displayName;
            return string.IsNullOrEmpty(n) ? Path.GetFileNameWithoutExtension(m.sceneName) : n;
        }
        static string MapName(string scene) { var m = FindMap(scene); return m != null ? MapName(m) : Path.GetFileNameWithoutExtension(scene ?? "?") + " (missing)"; }

        static List<GameModeInfo> Modes() => GameManager.AvailableGameModes().Where(x => x != null).ToList();
        static GameModeInfo FindMode(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var m in Modes()) if (string.Equals(m.name, name, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }
        static bool Scripted(string scene) { var m = FindMap(scene); return m != null && m.metaData.hasBuiltInGameMode; }

        // ================= running a playlist =================
        static Playlist running;
        static int runIndex;
        static bool startingFromMenu, nextRequested;
        static float menuTime;
        static VictoryUi seenVictory;
        static float endedAt = -1f, holdY, holdB;

        public static bool Running => running != null;
        public static string Status() => running != null ? "PLAYLIST " + (runIndex + 1) + "/" + running.items.Count : "";

        static void StartPlaylist(Playlist p)
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia == null || p.items.Count == 0) return;
            var first = FirstPlayable(p, 0);
            if (first < 0) { Toast.Show("None of these maps are installed"); return; }
            var map = FindMap(p.items[first].map);
            var mode = FindMode(p.items[first].mode);
            running = new Playlist { name = p.name, file = p.file, items = p.items.Select(x => new Item { map = x.map, mode = x.mode }).ToList() };
            runIndex = first;
            startingFromMenu = true;
            Close();
            try
            {
                ia.SelectMap(map);
                if (mode != null && mode != ia.selectedGameMode) ia.SetGameMode(mode, true);
                Plugin.Log.LogInfo("Playlist '" + p.name + "': starting " + MapName(map));
                ia.StartGame();
            }
            catch (Exception e)
            {
                running = null;
                Plugin.Log.LogWarning("Playlist start failed: " + e);
                Toast.Show("Couldn't start the playlist");
            }
        }

        static int FirstPlayable(Playlist p, int from)
        {
            for (int i = from; i < p.items.Count; i++) if (FindMap(p.items[i].map) != null) return i;
            return -1;
        }

        // Start the next map of the running playlist. Goes through the game's own restart path
        // (back to the menu scene, which immediately loads the armed level) so the game cleans up as usual.
        static void Advance()
        {
            if (running == null) return;
            int next = FirstPlayable(running, runIndex + 1);
            if (next < 0) { Plugin.Log.LogInfo("Playlist finished"); running = null; GameManager.ReturnToMenu(); return; }
            var item = running.items[next];
            var map = FindMap(item.map);
            var cur = GameManager.GameParameters();
            var mode = FindMode(item.mode) ?? cur.gameMode;
            var p = new GameModeParameters
            {
                gameMode = mode,
                playerHasAllWeapons = cur.playerHasAllWeapons,
                nightMode = cur.nightMode,
                configFlags = cur.configFlags && mode.canConfigureFlags,
                playerTeam = cur.playerTeam,
            };
            if (mode == cur.gameMode && cur.configuration != null) p.configuration = cur.configuration;
            else
            {
                p.configuration = new ConfigurationData(mode.configuration);
                var c = cur.configuration;
                if (c != null)
                {
                    if (c.HasInt("countTeam0")) p.configuration.SetInt("countTeam0", c.GetInt("countTeam0"));
                    if (c.HasInt("countTeam1")) p.configuration.SetInt("countTeam1", c.GetInt("countTeam1"));
                    if (c.HasFloat("respawnTime")) p.configuration.SetFloat("respawnTime", c.GetFloat("respawnTime"));
                    if (c.HasDropdown("gameLength")) p.configuration.SetDropdown("gameLength", c.GetDropdown("gameLength"));
                }
            }
            if (mode.sourceMod.isOfficialContent && mode.name.Equals("haunted", StringComparison.InvariantCultureIgnoreCase)) p.nightMode = true;
            runIndex = next;
            Plugin.Log.LogInfo("Playlist: next map " + MapName(map) + " (" + mode.name + ")");
            GameManager.instance.lastMapEntry = map;
            GameManager.SetGameModeParameters(p);
            if (restartArmed != null) { restartArmed.SetValue(GameManager.instance, true); GameManager.ReturnToMenu(); }
            else GameManager.StartLevel(map, p);
        }

        static bool IsLast() => running != null && FirstPlayable(running, runIndex + 1) < 0;

        [HarmonyPatch(typeof(GameManager), nameof(GameManager.OnGameEnded))]
        static class GameEndedPatch
        {
            static bool Prefix()
            {
                if (running == null || GameManager.IsPlayingCampaign()) return true;
                if (IsLast()) { running = null; return true; }
                // Stay on the victory screen: the countdown (or the player) starts the next map.
                if (!autoAdvance.Value) waiting = true;
                return false;
            }
        }
        static bool waiting;

        [HarmonyPatch(typeof(MainMenu), "Update")]
        static class MainMenuEscapePatch
        {
            // Esc closes the playlist editor instead of leaving Instant Action.
            static bool Prefix() => !Open;
        }

        public static void Tick()
        {
            bool ingame = GameManager.instance != null && GameManager.IsIngame(out _) && !GameManager.IsInLoadingScreen();
            if (ingame) { startingFromMenu = false; menuTime = 0f; }

            // Quitting to the menu mid-playlist ends it (a quick pass through the menu while advancing doesn't).
            if (running != null && !startingFromMenu && MainMenu.instance != null && MainMenu.instance.isActiveAndEnabled && !ingame)
            {
                menuTime += Time.unscaledDeltaTime;
                if (menuTime > 2f) { running = null; Toast.Show("Playlist ended"); }
            }
            else if (MainMenu.instance == null) menuTime = 0f;

            // Instant Action: the PLAYLISTS button.
            var ia = InstantActionConfigMenu.instance;
            if (ia != null && ia.isActiveAndEnabled) EnsureMenuButton(ia);
            if (Open && (ia == null || !ia.isActiveAndEnabled)) Close();
            if (Open) TickEditor();

            // Victory screen countdown.
            TickVictory(ingame);
        }

        // ================= victory overlay =================
        static GameObject nextRoot;
        static Text nextTitle, nextLine, nextHint;
        static Image nextBar;

        static void TickVictory(bool ingame)
        {
            var v = VictoryUi.instance;
            if (v != seenVictory) { seenVictory = v; endedAt = -1f; waiting = false; nextRequested = false; holdY = holdB = 0f; }
            bool ended = running != null && ingame && v != null && VictoryUi.GameHasEnded();
            if (!ended) { if (nextRoot != null) nextRoot.SetActive(false); return; }
            if (endedAt < 0f) endedAt = Time.unscaledTime;
            EnsureNextUi();
            nextRoot.SetActive(true);

            bool last = IsLast();
            int next = last ? -1 : FirstPlayable(running, runIndex + 1);
            float left = countdown.Value - (Time.unscaledTime - endedAt);
            bool auto = autoAdvance.Value && !waiting;

            // Hold Y (or Enter) = next map now. Hold B (or Backspace) while waiting = end the playlist.
            var pad = Plugin.Pad;
            holdY = pad != null && pad.Connected && pad.Held(Btn.Y) ? holdY + Time.unscaledDeltaTime : 0f;
            holdB = waiting && pad != null && pad.Connected && pad.Held(Btn.B) ? holdB + Time.unscaledDeltaTime : 0f;
            if (!last && (holdY > 0.8f || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || (auto && left <= 0f)))
            { nextRoot.SetActive(false); nextRequested = true; Advance(); return; }
            if (holdB > 0.8f || (waiting && Input.GetKeyDown(KeyCode.Backspace)))
            { running = null; nextRoot.SetActive(false); GameManager.ReturnToMenu(); return; }

            nextTitle.text = (running.name.Length > 0 ? running.name.ToUpperInvariant() + "  ·  " : "") + Status();
            if (last) { nextLine.text = "PLAYLIST COMPLETE"; nextHint.text = ""; nextBar.fillAmount = 0f; return; }
            var it = running.items[next];
            var mode = FindMode(it.mode);
            string modeName = Scripted(it.map) ? "Scripted" : mode != null ? mode.name : "";
            nextLine.text = "NEXT:  " + MapName(it.map).ToUpperInvariant() + (modeName.Length > 0 ? "  ·  " + modeName.ToUpperInvariant() : "")
                + (auto ? "   in " + Mathf.Max(0, Mathf.CeilToInt(left)) + " s" : "");
            nextHint.text = waiting || !auto ? "Hold Y or press Enter to continue  ·  Hold B or press Backspace to end the playlist"
                                             : "Hold Y or press Enter to skip the wait";
            nextBar.fillAmount = auto ? Mathf.Clamp01(left / countdown.Value) : (holdY / 0.8f);
        }

        static void EnsureNextUi()
        {
            if (nextRoot != null) return;
            nextRoot = new GameObject("RF Playlist Next", typeof(RectTransform));
            var cv = nextRoot.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 60;
            var sc = nextRoot.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            FontFrom(null);
            var panel = Child("Panel", nextRoot.transform);
            Fill(panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-520, 120), new Vector2(520, 290));
            Img(panel, new Color(Skin.Panel.r, Skin.Panel.g, Skin.Panel.b, 0.94f), true);
            var t = Child("Title", panel.transform);
            Fill(t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -50), new Vector2(-32, -18));
            nextTitle = Txt(t, "", 18, FontStyle.Bold, Skin.Accent, TextAnchor.UpperLeft);
            var l = Child("Next", panel.transform);
            Fill(l, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -100), new Vector2(-32, -52));
            nextLine = Txt(l, "", 32, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            var h = Child("Hint", panel.transform);
            Fill(h, new Vector2(0, 0), new Vector2(1, 0), new Vector2(32, 26), new Vector2(-32, 56));
            nextHint = Txt(h, "", 17, FontStyle.Normal, new Color(0.75f, 0.77f, 0.8f), TextAnchor.LowerLeft);
            var track = Child("Track", panel.transform);
            Fill(track, new Vector2(0, 0), new Vector2(1, 0), new Vector2(32, 12), new Vector2(-32, 18));
            Img(track, new Color(1, 1, 1, 0.08f), true);
            var bar = Child("Bar", track.transform);
            Fill(bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            nextBar = bar.AddComponent<Image>();
            nextBar.sprite = WhiteSprite(); nextBar.type = Image.Type.Filled; nextBar.fillMethod = Image.FillMethod.Horizontal;
            nextBar.color = Skin.Accent; nextBar.raycastTarget = false;
        }

        static Sprite white;
        static Sprite WhiteSprite()
        {
            if (white != null) return white;
            var tx = new Texture2D(4, 4); var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = Color.white; tx.SetPixels(px); tx.Apply();
            white = Sprite.Create(tx, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            return white;
        }

        // ================= Instant Action button =================
        static InstantActionConfigMenu buttonFor;
        static Text menuButtonLabel;

        static void EnsureMenuButton(InstantActionConfigMenu ia)
        {
            if (buttonFor == ia && menuButtonLabel != null) return;
            buttonFor = ia;
            var play = ia.transform.Find("Play Btn") as RectTransform;
            if (play == null) return;
            var go = new GameObject("RF Playlists Button", typeof(RectTransform));
            go.layer = play.gameObject.layer;
            go.transform.SetParent(play.parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = play.anchorMin; rt.anchorMax = play.anchorMax; rt.pivot = play.pivot;
            rt.sizeDelta = play.sizeDelta;
            rt.anchoredPosition = play.anchoredPosition + new Vector2(-(play.sizeDelta.x + 16f), 0f);
            var bg = go.AddComponent<Image>();
            bg.sprite = Skin.Round(); bg.type = Image.Type.Sliced; bg.color = new Color(0.12f, 0.13f, 0.16f, 0.96f);
            var b = go.AddComponent<Button>(); b.targetGraphic = bg;
            var cb = b.colors; cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f); cb.colorMultiplier = 1.6f; b.colors = cb;
            b.onClick.AddListener(OpenEditor);
            var lbl = Child("Text", go.transform);
            Fill(lbl, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            FontFrom(ia.transform);
            menuButtonLabel = Txt(lbl, "PLAYLISTS", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        }

        // ================= editor =================
        static GameObject root;
        static Font font;
        static List<Playlist> saved = new List<Playlist>();
        static Playlist editing;
        static RectTransform savedContent, tabContent, mapContent, rowContent;
        static ScrollRect mapScroll, rowScroll;
        static InputField nameField;
        static Text countText, autoLabel, deleteLabel, mapCountText;
        static Image autoBg;
        static int mapTab;
        static float deleteArmedUntil;
        static readonly string[] MapTabs = { "ALL MAPS", "OFFICIAL", "CUSTOM" };
        static readonly Dictionary<GameObject, MapEntryData> cardMap = new Dictionary<GameObject, MapEntryData>();
        static readonly Queue<KeyValuePair<Image, MapEntryData>> imageQueue = new Queue<KeyValuePair<Image, MapEntryData>>();

        public static bool Open => root != null && root.activeSelf;

        static void OpenEditor()
        {
            EnsureUi();
            root.SetActive(true);
            saved = LoadAll();
            editing = saved.FirstOrDefault(p => p.name == lastEdited.Value) ?? saved.FirstOrDefault();
            if (editing == null) { editing = NewPlaylist(); }
            BuildSaved(); BuildTabs(); BuildMaps(); BuildEditor();
            FocusFirstMap();
        }

        public static void Close()
        {
            if (root != null) root.SetActive(false);
            imageQueue.Clear();
            if (buttonFor != null)
            {
                var b = buttonFor.transform.Find("Play Btn");
                var mine = b != null ? b.parent.Find("RF Playlists Button") : null;
                if (mine != null) MenuNav.RequestFocus(mine.gameObject);
            }
        }

        static Playlist NewPlaylist()
        {
            int n = 1;
            while (saved.Any(p => p.name == "Playlist " + n)) n++;
            var p2 = new Playlist { name = "Playlist " + n };
            saved.Add(p2);
            return p2;
        }

        static void TickEditor()
        {
            // Map previews load a few per frame so opening stays instant.
            for (int i = 0; i < 3 && imageQueue.Count > 0; i++)
            {
                var kv = imageQueue.Dequeue();
                if (kv.Key == null) continue;
                try { var s = kv.Value.GetOrLoadImage(); if (s != null) { kv.Key.sprite = s; kv.Key.color = Color.white; } } catch { }
            }
            if (Input.GetKeyDown(KeyCode.Escape) && (nameField == null || !nameField.isFocused)) Close();
            if (deleteLabel != null) deleteLabel.text = Time.unscaledTime < deleteArmedUntil ? "PRESS AGAIN" : "DELETE";
        }

        public static void CycleTab(int dir)
        {
            mapTab = (mapTab + dir + MapTabs.Length) % MapTabs.Length;
            BuildTabs(); BuildMaps(); FocusFirstMap();
        }

        static void EnsureUi()
        {
            if (root != null) return;
            root = new GameObject("RF Playlists", typeof(RectTransform));
            UnityEngine.Object.DontDestroyOnLoad(root);
            var cv = root.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 12;
            var sc = root.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            FontFrom(InstantActionConfigMenu.instance != null ? InstantActionConfigMenu.instance.transform : null);

            var bg = Child("Backdrop", root.transform);
            Fill(bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Img(bg, new Color(0.04f, 0.045f, 0.06f, 0.97f), false).raycastTarget = true;

            var t = Child("Title", root.transform);
            Fill(t, new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(64, -96), new Vector2(0, -36));
            Txt(t, "PLAYLISTS", 44, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            var accent = Child("Accent", root.transform);
            Fill(accent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(66, -106), new Vector2(130, -101));
            Img(accent, Skin.Accent, true);
            var st = Child("Subtitle", root.transform);
            Fill(st, new Vector2(0, 1), new Vector2(1, 1), new Vector2(64, -140), new Vector2(-64, -110));
            Txt(st, "Maps play in order using your Instant Action settings (bots, team, respawn time, length, mutators). Changes save automatically.",
                19, FontStyle.Normal, new Color(0.75f, 0.77f, 0.8f), TextAnchor.UpperLeft);

            // Left: saved playlists.
            Header("SAVED", new Vector2(48, -196), new Vector2(460, -160));
            savedContent = VScroll("Saved", new Vector2(0, 0), new Vector2(0, 1), new Vector2(48, 96), new Vector2(460, -204), out _);
            var vl = savedContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 8; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false; vl.padding = new RectOffset(2, 2, 2, 2);

            // Middle: map browser.
            tabContent = HRow("Map Tabs", new Vector2(500, -206), new Vector2(1180, -152));
            mapCountText = Txt(Place(Child("Map Count", root.transform), new Vector2(0, 1), new Vector2(500, -240), new Vector2(1180, -212)),
                "", 16, FontStyle.Normal, new Color(0.6f, 0.62f, 0.66f), TextAnchor.MiddleLeft);
            mapContent = VScroll("Maps", new Vector2(0, 0), new Vector2(0, 1), new Vector2(500, 96), new Vector2(1180, -248), out mapScroll);
            var gl = mapContent.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(214, 160); gl.spacing = new Vector2(12, 12); gl.padding = new RectOffset(4, 4, 4, 4);

            // Right: the playlist being edited.
            var right = Child("Editor", root.transform);
            Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(1220, 96), new Vector2(-48, -152));
            Img(right, new Color(Skin.Panel.r, Skin.Panel.g, Skin.Panel.b, 1f), true);
            nameField = MakeInput(right.transform);
            Fill(nameField.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -76), new Vector2(-20, -20));
            nameField.onEndEdit.AddListener(s => { s = (s ?? "").Trim(); if (s.Length == 0 || editing == null) { nameField.text = editing != null ? editing.name : ""; return; } editing.name = s; Save(editing); BuildSaved(); });
            countText = Txt(Place(Child("Count", right.transform), new Vector2(0, 1), new Vector2(24, -112), new Vector2(-24, -84), true),
                "", 16, FontStyle.Normal, new Color(0.6f, 0.62f, 0.66f), TextAnchor.MiddleLeft);
            rowContent = VScroll("Rows", new Vector2(0, 0), new Vector2(1, 1), new Vector2(12, 150), new Vector2(-12, -118), out rowScroll, right.transform);
            var rl = rowContent.gameObject.AddComponent<VerticalLayoutGroup>();
            rl.spacing = 6; rl.childControlWidth = true; rl.childControlHeight = true; rl.childForceExpandHeight = false; rl.padding = new RectOffset(8, 8, 4, 4);

            // Footer buttons.
            var auto = FooterButton(right.transform, "Auto", new Vector2(20, 84), new Vector2(330, 136), () => { autoAdvance.Value = !autoAdvance.Value; UpdateAuto(); });
            autoBg = auto.GetComponent<Image>(); autoLabel = auto.GetComponentInChildren<Text>();
            var del = FooterButton(right.transform, "DELETE", new Vector2(342, 84), new Vector2(-20, 136), DeleteClicked);
            ((RectTransform)del.transform).anchorMax = new Vector2(1, 0);
            deleteLabel = del.GetComponentInChildren<Text>();
            var start = FooterButton(right.transform, "START PLAYLIST", new Vector2(20, 18), new Vector2(-20, 72), () => { if (editing != null && editing.items.Count > 0) StartPlaylist(editing); else Toast.Show("Add some maps first"); });
            ((RectTransform)start.transform).anchorMax = new Vector2(1, 0);
            start.GetComponent<Image>().color = Skin.Accent;
            var st2 = start.GetComponentInChildren<Text>(); st2.color = new Color(0.07f, 0.07f, 0.08f); st2.fontSize = 24;
            start.name = "RF Start Playlist";

            // Back (mouse).
            var back = FooterButton(root.transform, "BACK", new Vector2(48, 24), new Vector2(298, 80), Close);
            ((RectTransform)back.transform).anchorMax = Vector2.zero;
            root.SetActive(false);
        }

        static void UpdateAuto()
        {
            if (autoLabel == null) return;
            autoLabel.text = autoAdvance.Value ? "AUTO-ADVANCE: ON" : "AUTO-ADVANCE: OFF";
            autoBg.color = autoAdvance.Value ? new Color(0.20f, 0.55f, 0.32f, 1f) : new Color(1, 1, 1, 0.08f);
        }

        static void DeleteClicked()
        {
            if (editing == null) return;
            if (Time.unscaledTime > deleteArmedUntil) { deleteArmedUntil = Time.unscaledTime + 3f; return; }
            deleteArmedUntil = 0f;
            Delete(editing);
            saved.Remove(editing);
            Toast.Show("Deleted " + editing.name);
            editing = saved.FirstOrDefault() ?? NewPlaylist();
            BuildSaved(); BuildEditor();
            FocusFirstMap();
        }

        // ---------- builders ----------
        static void BuildSaved()
        {
            Clear(savedContent);
            var add = ListButton(savedContent, "+  NEW PLAYLIST", "", false);
            add.GetComponent<Button>().onClick.AddListener(() => { editing = NewPlaylist(); BuildSaved(); BuildEditor(); FocusFirstMap(); });
            foreach (var p in saved)
            {
                var pl = p;
                var go = ListButton(savedContent, p.name, p.items.Count + (p.items.Count == 1 ? " map" : " maps"), p == editing);
                go.name = "RF Playlist " + p.name;
                go.GetComponent<Button>().onClick.AddListener(() => { editing = pl; lastEdited.Value = pl.name; BuildSaved(); BuildEditor(); });
            }
        }

        static void BuildTabs()
        {
            Clear(tabContent);
            for (int i = 0; i < MapTabs.Length; i++)
            {
                int idx = i;
                Pill(tabContent, MapTabs[i], i == mapTab, () => { mapTab = idx; BuildTabs(); BuildMaps(); });
            }
        }

        static void BuildMaps()
        {
            Clear(mapContent);
            cardMap.Clear(); imageQueue.Clear();
            var maps = AllMaps().Where(m => mapTab == 0 || (mapTab == 1) == m.IsOfficial()).OrderBy(m => m.IsOfficial() ? 0 : 1).ThenBy(m => MapName(m)).ToList();
            foreach (var m in maps) AddMapCard(m);
            mapCountText.text = maps.Count + (maps.Count == 1 ? " map" : " maps") + "  ·  A adds a map to the end of the playlist";
            mapScroll.verticalNormalizedPosition = 1f;
        }

        static void AddMapCard(MapEntryData m)
        {
            var go = Child("RF Map " + MapName(m), mapContent);
            var bg = Img(go, Skin.Card, true); bg.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = bg;
            var cb = b.colors; cb.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f); cb.colorMultiplier = 1.5f; b.colors = cb;
            var map = m;
            b.onClick.AddListener(() => AddMap(map));
            var imgGo = Child("Image", go.transform);
            Fill(imgGo, new Vector2(0, 0), new Vector2(1, 1), new Vector2(6, 40), new Vector2(-6, -6));
            imgGo.AddComponent<RectMask2D>();
            var pic = Child("Pic", imgGo.transform);
            Fill(pic, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = pic.AddComponent<Image>(); img.color = new Color(1, 1, 1, 0.05f); img.preserveAspect = false; img.raycastTarget = false;
            var fit = pic.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            imageQueue.Enqueue(new KeyValuePair<Image, MapEntryData>(img, m));
            var name = Child("Name", go.transform);
            Fill(name, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 6), new Vector2(-12, 38));
            var tx = Txt(name, MapName(m).ToUpperInvariant(), 16, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 11; tx.resizeTextMaxSize = 16;
            if (!m.IsOfficial())
            {
                var tag = Child("Source", go.transform);
                Fill(tag, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -30), new Vector2(-10, -8));
                var st = Txt(tag, m.GetModTitle(), 12, FontStyle.Bold, new Color(1, 1, 1, 0.85f), TextAnchor.UpperLeft);
                st.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);
            }
            cardMap[go] = m;
        }

        static void AddMap(MapEntryData m)
        {
            if (editing == null) return;
            var ia = InstantActionConfigMenu.instance;
            string mode = ia != null && ia.selectedGameMode != null ? ia.selectedGameMode.name : (Modes().FirstOrDefault()?.name ?? "");
            editing.items.Add(new Item { map = m.sceneName, mode = mode });
            Save(editing);
            BuildSaved(); BuildEditor();
            rowScroll.verticalNormalizedPosition = 0f;
            Toast.Show("Added " + MapName(m));
        }

        static void BuildEditor()
        {
            Clear(rowContent);
            if (editing == null) return;
            nameField.text = editing.name;
            countText.text = editing.items.Count == 0 ? "Empty: pick maps from the list on the left"
                : editing.items.Count + (editing.items.Count == 1 ? " map" : " maps") + "  ·  A on the mode button changes it";
            for (int i = 0; i < editing.items.Count; i++) AddRow(i);
            UpdateAuto();
        }

        static void AddRow(int i)
        {
            var it = editing.items[i];
            var row = Child("RF Row " + i, rowContent);
            row.AddComponent<LayoutElement>().preferredHeight = 58;
            Img(row, new Color(1, 1, 1, 0.04f), true);
            var num = Child("Num", row.transform);
            Fill(num, new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 0), new Vector2(46, 0));
            Txt(num, (i + 1).ToString(), 20, FontStyle.Bold, Skin.Accent, TextAnchor.MiddleCenter);
            var nm = Child("Map", row.transform);
            Fill(nm, new Vector2(0, 0), new Vector2(1, 1), new Vector2(52, 0), new Vector2(-366, 0));
            var nt = Txt(nm, MapName(it.map), 19, FontStyle.Bold, FindMap(it.map) != null ? Color.white : new Color(1f, 0.5f, 0.45f), TextAnchor.MiddleLeft);
            nt.horizontalOverflow = HorizontalWrapMode.Wrap; nt.resizeTextForBestFit = true; nt.resizeTextMinSize = 12; nt.resizeTextMaxSize = 19;

            int idx = i;
            bool scripted = Scripted(it.map);
            var mode = FindMode(it.mode);
            var mb = RowButton(row.transform, scripted ? "SCRIPTED" : (mode != null ? mode.name : "?").ToUpperInvariant(), -360, -172, () => CycleMode(idx, 1));
            mb.name = "Mode";
            if (scripted) mb.GetComponent<Button>().interactable = false;
            else mb.AddComponent<RightClick>().action = () => CycleMode(idx, -1);
            RowButton(row.transform, "▲", -166, -118, () => Move(idx, -1, "Up")).name = "Up";
            RowButton(row.transform, "▼", -114, -66, () => Move(idx, 1, "Down")).name = "Down";
            var x = RowButton(row.transform, "✕", -62, -8, () => Remove(idx));
            x.name = "Remove";
            x.GetComponent<Image>().color = new Color(0.55f, 0.18f, 0.18f, 0.9f);
        }

        static void CycleMode(int i, int dir)
        {
            var modes = Modes();
            if (modes.Count == 0) return;
            var it = editing.items[i];
            int cur = modes.FindIndex(m => string.Equals(m.name, it.mode, StringComparison.OrdinalIgnoreCase));
            it.mode = modes[((cur < 0 ? 0 : cur + dir) % modes.Count + modes.Count) % modes.Count].name;
            Save(editing);
            BuildEditor();
            FocusRow(i, "Mode");
        }

        static void Move(int i, int dir, string keep)
        {
            int j = i + dir;
            if (j < 0 || j >= editing.items.Count) return;
            var t = editing.items[i]; editing.items[i] = editing.items[j]; editing.items[j] = t;
            Save(editing);
            BuildEditor();
            FocusRow(j, keep);
        }

        static void Remove(int i)
        {
            editing.items.RemoveAt(i);
            Save(editing);
            BuildSaved(); BuildEditor();
            if (editing.items.Count > 0) FocusRow(Mathf.Min(i, editing.items.Count - 1), "Remove");
            else FocusFirstMap();
        }

        static void FocusRow(int i, string child)
        {
            if (i < 0 || i >= rowContent.childCount) return;
            var row = rowContent.GetChild(i);
            var c = row.Find(child);
            if (c == null || !c.GetComponent<Selectable>().IsInteractable()) c = row.Find("Remove");
            if (c != null) MenuNav.RequestFocus(c.gameObject);
        }

        static void FocusFirstMap()
        {
            if (mapContent != null && mapContent.childCount > 0) MenuNav.RequestFocus(mapContent.GetChild(0).gameObject);
        }

        // ---------- small UI helpers ----------
        internal class RightClick : MonoBehaviour, IPointerClickHandler
        {
            public Action action;
            public void OnPointerClick(PointerEventData d) { if (d.button == PointerEventData.InputButton.Right && action != null) action(); }
        }

        static void FontFrom(Transform t)
        {
            if (font != null) return;
            var any = t != null ? t.GetComponentInChildren<Text>(true) : null;
            if (any == null) foreach (var x in Resources.FindObjectsOfTypeAll<Text>()) if (x != null && x.font != null) { any = x; break; }
            font = any != null ? any.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        static void Header(string s, Vector2 offMin, Vector2 offMax)
        {
            var h = Child("Header " + s, root.transform);
            Fill(h, new Vector2(0, 1), new Vector2(0, 1), offMin, offMax);
            Txt(h, s, 18, FontStyle.Bold, new Color(0.6f, 0.62f, 0.66f), TextAnchor.MiddleLeft);
        }

        static GameObject Place(GameObject go, Vector2 anchor, Vector2 offMin, Vector2 offMax, bool stretchX = false)
        {
            Fill(go, anchor, stretchX ? new Vector2(1, anchor.y) : anchor, offMin, offMax);
            return go;
        }
        static Text Txt(GameObject go, string s, int size, FontStyle style, Color c, TextAnchor a)
        {
            var t = go.AddComponent<Text>();
            t.font = font; t.text = s; t.fontSize = size; t.fontStyle = style; t.color = c; t.alignment = a;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        static RectTransform VScroll(string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, out ScrollRect sr, Transform parent = null)
        {
            var panel = Child(name, parent ?? root.transform);
            Fill(panel, aMin, aMax, offMin, offMax);
            var vp = Child("Viewport", panel.transform);
            Fill(vp, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vp.AddComponent<RectMask2D>();
            Img(vp, new Color(0, 0, 0, 0.001f), false).raycastTarget = true;
            var content = Child("Content", vp.transform);
            var rt = (RectTransform)content.transform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr = panel.AddComponent<ScrollRect>();
            sr.viewport = (RectTransform)vp.transform; sr.content = rt; sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f;
            return rt;
        }

        static RectTransform HRow(string name, Vector2 offMin, Vector2 offMax)
        {
            var panel = Child(name, root.transform);
            Fill(panel, new Vector2(0, 1), new Vector2(0, 1), offMin, offMax);
            var hl = panel.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            return (RectTransform)panel.transform;
        }

        static void Pill(RectTransform parent, string label, bool selected, Action click)
        {
            var go = Child("RF Tab " + label, parent);
            var le = go.AddComponent<LayoutElement>();
            var img = Img(go, new Color(1, 1, 1, selected ? 0.10f : 0.03f), true); img.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f); cb.colorMultiplier = 1.5f; b.colors = cb;
            b.onClick.AddListener(() => click());
            var t = Child("Text", go.transform);
            Fill(t, Vector2.zero, Vector2.one, new Vector2(18, 0), new Vector2(-18, 0));
            var txt = Txt(t, label, 20, FontStyle.Bold, selected ? Color.white : new Color(1, 1, 1, 0.5f), TextAnchor.MiddleCenter);
            le.preferredWidth = Mathf.Max(140, txt.preferredWidth + 40);
            var u = Child("Selection Panel", go.transform);
            Fill(u, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 2), new Vector2(-14, 6));
            Img(u, Skin.Accent, true).enabled = selected;
        }

        static GameObject ListButton(RectTransform parent, string label, string meta, bool selected)
        {
            var go = Child("Item", parent);
            go.AddComponent<LayoutElement>().preferredHeight = meta.Length > 0 ? 64 : 52;
            var img = Img(go, selected ? new Color(1, 1, 1, 0.12f) : new Color(1, 1, 1, 0.04f), true); img.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f); cb.colorMultiplier = 1.6f; b.colors = cb;
            if (selected)
            {
                var s = Child("Stripe", go.transform);
                Fill(s, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 8), new Vector2(5, -8));
                Img(s, Skin.Accent, true);
            }
            var t = Child("Text", go.transform);
            Fill(t, new Vector2(0, meta.Length > 0 ? 0.42f : 0), new Vector2(1, 1), new Vector2(18, 0), new Vector2(-12, 0));
            Txt(t, label, 19, FontStyle.Bold, Color.white, meta.Length > 0 ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft);
            if (meta.Length > 0)
            {
                var m = Child("Meta", go.transform);
                Fill(m, new Vector2(0, 0), new Vector2(1, 0.42f), new Vector2(18, 4), new Vector2(-12, 0));
                Txt(m, meta, 14, FontStyle.Normal, new Color(0.65f, 0.67f, 0.7f), TextAnchor.UpperLeft);
            }
            return go;
        }

        static GameObject RowButton(Transform row, string label, float x0, float x1, Action click)
        {
            var go = Child("Btn", row);
            Fill(go, new Vector2(1, 0), new Vector2(1, 1), new Vector2(x0, 7), new Vector2(x1, -7));
            var img = Img(go, new Color(1, 1, 1, 0.09f), true); img.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f); cb.colorMultiplier = 1.6f;
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f); b.colors = cb;
            b.onClick.AddListener(() => click());
            var t = Child("Text", go.transform);
            Fill(t, Vector2.zero, Vector2.one, new Vector2(6, 0), new Vector2(-6, 0));
            var tx = Txt(t, label, label.Length > 2 ? 16 : 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 10; tx.resizeTextMaxSize = tx.fontSize;
            return go;
        }

        static GameObject FooterButton(Transform parent, string label, Vector2 offMin, Vector2 offMax, Action click)
        {
            var go = Child("RF " + label, parent);
            Fill(go, new Vector2(0, 0), new Vector2(0.5f, 0), offMin, offMax);
            var img = Img(go, new Color(1, 1, 1, 0.08f), true); img.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f); cb.colorMultiplier = 1.6f; b.colors = cb;
            b.onClick.AddListener(() => click());
            var t = Child("Text", go.transform);
            Fill(t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Txt(t, label, 19, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            return go;
        }

        static InputField MakeInput(Transform parent)
        {
            var go = Child("RF Playlist Name", parent);
            var img = Img(go, new Color(1, 1, 1, 0.07f), true); img.raycastTarget = true;
            var f = go.AddComponent<InputField>(); f.targetGraphic = img;
            var t = Child("Text", go.transform);
            Fill(t, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-16, 0));
            var tx = Txt(t, "", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            tx.supportRichText = false; tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = Child("Placeholder", go.transform);
            Fill(ph, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-16, 0));
            var pt = Txt(ph, "Playlist name", 26, FontStyle.Italic, new Color(1, 1, 1, 0.3f), TextAnchor.MiddleLeft);
            f.textComponent = tx; f.placeholder = pt; f.characterLimit = 40; f.lineType = InputField.LineType.SingleLine;
            return f;
        }

        static void Clear(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--) { var c = rt.GetChild(i).gameObject; c.SetActive(false); UnityEngine.Object.Destroy(c); }
        }
        static GameObject Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }
        static void Fill(GameObject go, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f); rt.offsetMin = offMin; rt.offsetMax = offMax;
        }
        static Image Img(GameObject go, Color c, bool rounded)
        {
            var i = go.AddComponent<Image>();
            if (rounded) { i.sprite = Skin.Round(); i.type = Image.Type.Sliced; }
            i.color = c; i.raycastTarget = false;
            return i;
        }
    }
}
