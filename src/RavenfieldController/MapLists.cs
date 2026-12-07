// Map lists (formerly Playlists): data, files and running a list.
// Files live in BepInEx/Reloaded/MapLists/<name>.txt. Old BepInEx/Reloaded/Playlists/*.txt files are
// converted on first use and the originals moved to Playlists/migrated/.
// A list has defaults (empty = the current Instant Action settings) and entries that override them.
// Starting a list launches each map with GameManager.StartLevel; after a match the victory screen
// shows a countdown to the next map.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class MapListEntry
    {
        public string Map;
        public MatchSettings Over = new MatchSettings();
        public MapListEntry Clone() => new MapListEntry { Map = Map, Over = Over.Clone() };
    }

    internal class MapList
    {
        public string Name = "", File;
        public MatchSettings Defaults = new MatchSettings();
        public List<MapListEntry> Entries = new List<MapListEntry>();
        public bool Shuffle, Repeat;
        public MapList Clone() => new MapList { Name = Name, File = File, Defaults = Defaults.Clone(), Entries = Entries.Select(e => e.Clone()).ToList(), Shuffle = Shuffle, Repeat = Repeat };
    }

    internal static class MapLists
    {
        static ConfigEntry<bool> autoAdvance;
        static ConfigEntry<int> countdown;
        static ConfigEntry<string> lastList;
        static readonly FieldInfo restartArmed = AccessTools.Field(typeof(GameManager), "restartArmed");

        public static string Folder => Path.Combine(Reloaded.Folder, "MapLists");
        static string OldFolder => Path.Combine(Reloaded.Folder, "Playlists");

        public static bool AutoAdvance { get => autoAdvance.Value; set => autoAdvance.Value = value; }
        public static string LastList { get => lastList.Value; set => lastList.Value = value ?? ""; }

        public static void Bind(ConfigFile c)
        {
            autoAdvance = c.Bind("MapLists", "AutoAdvance", true, "After a map list match ends, start the next map automatically after a countdown. Off waits on the victory screen until you press Enter or hold Y.");
            countdown = c.Bind("MapLists", "CountdownSeconds", 15, new ConfigDescription("Seconds from the end of a map list match to the next map.", new AcceptableValueRange<int>(5, 60)));
            lastList = c.Bind("Game", "LastMapList", "", "Map list shown first when Map Lists opens.");
        }

        public static void Patch(Harmony h) { h.PatchAll(typeof(GameEndedPatch)); h.PatchAll(typeof(MainMenuEscapePatch)); }

        // ================= files =================
        public static List<MapList> LoadAll()
        {
            Migrate();
            var list = new List<MapList>();
            try
            {
                Directory.CreateDirectory(Folder);
                foreach (var f in Directory.GetFiles(Folder, "*.txt").OrderBy(x => x)) { var l = Load(f); if (l != null) list.Add(l); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Map lists: " + e.Message); }
            return list;
        }

        static MapList Load(string f)
        {
            try { return Parse(System.IO.File.ReadAllLines(f), f, Path.GetFileNameWithoutExtension(f)); }
            catch (Exception e) { Plugin.Log.LogWarning("Map list " + f + ": " + e.Message); return null; }
        }

        // Sharing: the same text as the file, through the clipboard.
        public static string ToText(MapList l) => string.Join("\n", Lines(l).ToArray());
        public static MapList FromText(string text)
        {
            if (string.IsNullOrEmpty(text) || (!text.Contains("entry=") && !text.Contains("map="))) return null;
            var l = Parse(text.Replace("\r", "").Split('\n'), null, "Imported map list");
            return l != null && l.Entries.Count > 0 ? l : null;
        }

        static MapList Parse(string[] fileLines, string f, string fallbackName)
        {
            {
                var l = new MapList { File = f, Name = fallbackName };
                MapListEntry cur = null;
                foreach (var raw in fileLines)
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    if (k == "name") l.Name = v;
                    else if (k == "shuffle") l.Shuffle = v == "1";
                    else if (k == "repeat") l.Repeat = v == "1";
                    else if (k == "entry") { cur = new MapListEntry { Map = v }; l.Entries.Add(cur); }
                    else if (k == "map")   // old Playlists format: map=<scene>|<mode>
                    {
                        var parts = v.Split('|');
                        cur = new MapListEntry { Map = parts[0].Trim() };
                        if (parts.Length > 1 && parts[1].Trim().Length > 0) cur.Over.Mode = parts[1].Trim();
                        l.Entries.Add(cur);
                    }
                    else if (k.StartsWith("default.")) l.Defaults.Read(k.Substring(8), v);
                    else if (k.StartsWith("entry.") && cur != null) cur.Over.Read(k.Substring(6), v);
                }
                return l;
            }
        }

        static List<string> Lines(MapList l)
        {
            var lines = new List<string> { "# Ravenfield: Reloaded map list", "name=" + l.Name };
            if (l.Shuffle) lines.Add("shuffle=1");
            if (l.Repeat) lines.Add("repeat=1");
            l.Defaults.Write(lines, "default.");
            foreach (var e in l.Entries) { lines.Add("entry=" + e.Map); e.Over.Write(lines, "entry."); }
            return lines;
        }

        static void Migrate()
        {
            try
            {
                if (!Directory.Exists(OldFolder)) return;
                var old = Directory.GetFiles(OldFolder, "*.txt");
                if (old.Length == 0) return;
                Directory.CreateDirectory(Folder);
                string done = Path.Combine(OldFolder, "migrated");
                Directory.CreateDirectory(done);
                foreach (var f in old)
                {
                    var l = Load(f);
                    if (l == null) continue;
                    l.File = null;
                    Save(l, null);
                    string to = Path.Combine(done, Path.GetFileName(f));
                    if (System.IO.File.Exists(to)) System.IO.File.Delete(to);
                    System.IO.File.Move(f, to);
                    Plugin.Log.LogInfo("Migrated playlist '" + l.Name + "' to Map Lists");
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Playlist migration: " + e.Message); }
        }

        public static void Save(MapList l, List<MapList> others)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string safe = new string(l.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray()).Trim();
                if (safe.Length == 0) safe = "Map list";
                string target = Path.Combine(Folder, safe + ".txt");
                if (!string.Equals(l.File, target, StringComparison.OrdinalIgnoreCase))
                {
                    int n = 2;
                    while (System.IO.File.Exists(target)) target = Path.Combine(Folder, safe + " " + n++ + ".txt");
                    if (l.File != null && System.IO.File.Exists(l.File)) System.IO.File.Delete(l.File);
                }
                var lines = Lines(l);
                System.IO.File.WriteAllLines(target, lines.ToArray());
                l.File = target;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Map list save failed: " + e.Message); }
        }

        public static void Delete(MapList l)
        {
            try { if (l.File != null && System.IO.File.Exists(l.File)) System.IO.File.Delete(l.File); }
            catch (Exception e) { Plugin.Log.LogWarning("Map list delete failed: " + e.Message); }
        }

        // ================= running =================
        static MapList running;
        static MatchSettings runBase;
        static int runIndex;
        static bool startingFromMenu, waiting;
        static float menuTime, endedAt = -1f, holdY, holdB;
        static VictoryUi seenVictory;

        public static bool Running => running != null;
        public static string Status() => running != null ? "MAP LIST " + (runIndex + 1) + "/" + running.Entries.Count : "";

        public static MatchSettings Effective(MapList l, MapListEntry e, MatchSettings baseS) => MatchSettings.Merge(MatchSettings.Merge(baseS, l.Defaults), e.Over);

        public static void Start(MapList l)
        {
            var ia = InstantActionConfigMenu.instance;
            if (FirstPlayable(l, 0) < 0) { Toast.Show("None of these maps are installed"); return; }
            running = l.Clone();
            nextRound = null;
            if (running.Shuffle) ShuffleRun(-1);
            if (MatchScreen.Enabled) { MatchScreen.EnsureLoaded(); runBase = MatchScreen.Current.Clone(); }
            else runBase = MatchSettings.FromInstantAction(ia);
            int first = FirstPlayable(running, 0);
            runIndex = first;
            startingFromMenu = true;
            Kit.CloseAll();
            try
            {
                var e = running.Entries[first];
                var map = Lookup.Map(e.Map);
                Plugin.Log.LogInfo("Map list '" + l.Name + "': starting " + Lookup.MapName(map));
                GameManager.StartLevel(map, Effective(running, e, runBase).Build(map));
            }
            catch (Exception ex)
            {
                running = null;
                Plugin.Log.LogWarning("Map list start failed: " + ex);
                Toast.Show("Couldn't start the map list");
            }
        }

        // Shuffle the running copy (Fisher-Yates).
        static void ShuffleRun(int unused) { Shuffled(running.Entries, null); }

        static List<MapListEntry> Shuffled(List<MapListEntry> e, string avoidFirst)
        {
            for (int i = e.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); var t = e[i]; e[i] = e[j]; e[j] = t; }
            if (avoidFirst != null && e.Count > 1 && e[0].Map == avoidFirst) { var t = e[0]; e[0] = e[e.Count - 1]; e[e.Count - 1] = t; }
            return e;
        }

        // A repeating, shuffled list gets its next round's order ready before it's needed, so the
        // victory screen can show the real next map.
        static List<MapListEntry> nextRound;

        static List<MapListEntry> NextRound()
        {
            if (!running.Shuffle) return running.Entries;
            if (nextRound == null) nextRound = Shuffled(new List<MapListEntry>(running.Entries), running.Entries[runIndex].Map);
            return nextRound;
        }

        static int FirstPlayableIn(List<MapListEntry> e)
        {
            for (int i = 0; i < e.Count; i++) if (Lookup.Map(e[i].Map) != null) return i;
            return -1;
        }

        // The map after the current one (wrapping round when the list repeats), without moving on.
        static MapListEntry PeekNext()
        {
            int next = FirstPlayable(running, runIndex + 1);
            if (next >= 0) return running.Entries[next];
            if (!running.Repeat) return null;
            var r = NextRound(); int i = FirstPlayableIn(r);
            return i >= 0 ? r[i] : null;
        }

        // Moves on: returns the next index into running.Entries (switching to the new round if it wrapped).
        static int NextIndex(bool commit)
        {
            int next = FirstPlayable(running, runIndex + 1);
            if (next >= 0 || !running.Repeat) return next;
            var r = NextRound();
            if (commit) { running.Entries = r; nextRound = null; }
            return FirstPlayableIn(r);
        }

        static int FirstPlayable(MapList l, int from)
        {
            for (int i = from; i < l.Entries.Count; i++) if (Lookup.Map(l.Entries[i].Map) != null) return i;
            return -1;
        }

        // Next map through the game's own restart path (menu scene, which immediately loads the armed level).
        static void Advance()
        {
            if (running == null) return;
            int next = NextIndex(true);
            if (next < 0) { Plugin.Log.LogInfo("Map list finished"); running = null; GameManager.ReturnToMenu(); return; }
            var e = running.Entries[next];
            var map = Lookup.Map(e.Map);
            var p = Effective(running, e, runBase).Build(map);
            runIndex = next;
            Plugin.Log.LogInfo("Map list: next map " + Lookup.MapName(map) + " (" + p.gameMode.name + ")");
            GameManager.instance.lastMapEntry = map;
            GameManager.SetGameModeParameters(p);
            if (restartArmed != null) { restartArmed.SetValue(GameManager.instance, true); GameManager.ReturnToMenu(); }
            else GameManager.StartLevel(map, p);
        }

        static bool IsLast() => running != null && NextIndex(false) < 0;

        [HarmonyPatch(typeof(GameManager), nameof(GameManager.OnGameEnded))]
        static class GameEndedPatch
        {
            static bool Prefix()
            {
                if (running == null || GameManager.IsPlayingCampaign()) return true;
                if (IsLast()) { running = null; return true; }
                if (!autoAdvance.Value) waiting = true;   // stay on the victory screen; the countdown or the player moves on
                return false;
            }
        }

        [HarmonyPatch(typeof(MainMenu), "Update")]
        static class MainMenuEscapePatch
        {
            // Esc belongs to the rebuilt screens while one is open.
            static bool Prefix() => !Kit.AnyOpen;
        }

        public static void Tick()
        {
            bool ingame = GameManager.instance != null && GameManager.IsIngame(out _) && !GameManager.IsInLoadingScreen();
            if (ingame) { startingFromMenu = false; menuTime = 0f; }
            // Quitting to the menu mid-list ends it (the quick pass through the menu while advancing doesn't).
            if (running != null && !startingFromMenu && MainMenu.instance != null && MainMenu.instance.isActiveAndEnabled && !ingame)
            {
                menuTime += Time.unscaledDeltaTime;
                if (menuTime > 2f) { running = null; Toast.Show("Map list ended"); }
            }
            else if (MainMenu.instance == null) menuTime = 0f;

            var ia = InstantActionConfigMenu.instance;
            if (ia != null && ia.isActiveAndEnabled) EnsureMenuButton(ia);
            if (MapListsScreen.Instance.IsOpen && (ia == null || !ia.isActiveAndEnabled)) Kit.CloseAll();
            TickVictory(ingame);
        }

        // ================= Instant Action tab entry =================
        static InstantActionConfigMenu buttonFor;
        static GameObject menuButton;

        static void EnsureMenuButton(InstantActionConfigMenu ia)
        {
            if (buttonFor == ia && menuButton != null) return;
            buttonFor = ia;
            var play = ia.transform.Find("Play Btn") as RectTransform;
            if (play == null) return;
            menuButton = new GameObject("RF Map Lists Button", typeof(RectTransform));
            menuButton.layer = play.gameObject.layer;
            menuButton.transform.SetParent(play.parent, false);
            var rt = (RectTransform)menuButton.transform;
            rt.anchorMin = play.anchorMin; rt.anchorMax = play.anchorMax; rt.pivot = play.pivot;
            rt.sizeDelta = play.sizeDelta;
            rt.anchoredPosition = play.anchoredPosition + new Vector2(-(play.sizeDelta.x + 16f), 0f);
            var b = Kit.MakeCard(menuButton, new Color(0.17f, 0.19f, 0.23f, 0.98f));
            b.onClick.AddListener(() => MapListsScreen.Instance.Open());
            Kit.Label(menuButton.transform, "MAP LISTS", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public static void OpenFromInstantAction() => MapListsScreen.Instance.Open();
        public static GameObject MenuButton => menuButton;

        // ================= victory overlay =================
        static GameObject nextRoot;
        static Text nextTitle, nextLine, nextHint;
        static Image nextBar;

        static void TickVictory(bool ingame)
        {
            var v = VictoryUi.instance;
            if (v != seenVictory) { seenVictory = v; endedAt = -1f; waiting = false; holdY = holdB = 0f; }
            bool ended = running != null && ingame && v != null && VictoryUi.GameHasEnded();
            if (!ended) { if (nextRoot != null) nextRoot.SetActive(false); return; }
            if (endedAt < 0f) endedAt = Time.unscaledTime;
            EnsureNextUi();
            nextRoot.SetActive(true);

            bool last = IsLast();
            var nextEntry = last ? null : PeekNext();
            float left = countdown.Value - (Time.unscaledTime - endedAt);
            bool auto = autoAdvance.Value && !waiting;
            var pad = Plugin.Pad;
            holdY = pad != null && pad.Connected && pad.Held(Btn.Y) ? holdY + Time.unscaledDeltaTime : 0f;
            holdB = waiting && pad != null && pad.Connected && pad.Held(Btn.B) ? holdB + Time.unscaledDeltaTime : 0f;
            if (!last && (holdY > 0.8f || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || (auto && left <= 0f)))
            { nextRoot.SetActive(false); Advance(); return; }
            if (holdB > 0.8f || (waiting && Input.GetKeyDown(KeyCode.Backspace)))
            { running = null; nextRoot.SetActive(false); GameManager.ReturnToMenu(); return; }

            nextTitle.text = (running.Name.Length > 0 ? running.Name.ToUpperInvariant() + "  ·  " : "") + Status();
            if (last) { nextLine.text = "MAP LIST COMPLETE"; nextHint.text = ""; nextBar.fillAmount = 0f; return; }
            var e = nextEntry;
            var eff = Effective(running, e, runBase);
            string modeName = Lookup.Scripted(e.Map) ? "Scripted" : eff.Mode ?? "";
            nextLine.text = "NEXT:  " + Lookup.MapName(e.Map).ToUpperInvariant() + (modeName.Length > 0 ? "  ·  " + modeName.ToUpperInvariant() : "")
                + (auto ? "   in " + Mathf.Max(0, Mathf.CeilToInt(left)) + " s" : "");
            nextHint.text = waiting || !auto ? "Hold Y or press Enter to continue  ·  Hold B or press Backspace to end the map list"
                                             : "Hold Y or press Enter to skip the wait";
            nextBar.fillAmount = auto ? Mathf.Clamp01(left / countdown.Value) : (holdY / 0.8f);
        }

        static void EnsureNextUi()
        {
            if (nextRoot != null) return;
            nextRoot = new GameObject("RF Map List Next", typeof(RectTransform));
            var cv = nextRoot.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 60;
            var sc = nextRoot.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            var panel = Kit.Child("Panel", nextRoot.transform);
            Kit.Fill(panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-520, 120), new Vector2(520, 290));
            Kit.Img(panel, new Color(Kit.Bg.r, Kit.Bg.g, Kit.Bg.b, 0.95f), true);
            nextTitle = Kit.Label(panel.transform, "", 18, FontStyle.Bold, Kit.Accent, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -50), new Vector2(-32, -18));
            nextLine = Kit.Label(panel.transform, "", 32, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -100), new Vector2(-32, -52));
            nextHint = Kit.Label(panel.transform, "", 17, FontStyle.Normal, Kit.Muted, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(32, 26), new Vector2(-32, 56));
            var track = Kit.Child("Track", panel.transform);
            Kit.Fill(track, new Vector2(0, 0), new Vector2(1, 0), new Vector2(32, 12), new Vector2(-32, 18));
            Kit.Img(track, new Color(1, 1, 1, 0.08f), true);
            var bar = Kit.Child("Bar", track.transform);
            Kit.Fill(bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            nextBar = bar.AddComponent<Image>();
            var tx = new Texture2D(4, 4); var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = Color.white; tx.SetPixels(px); tx.Apply();
            nextBar.sprite = Sprite.Create(tx, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            nextBar.type = Image.Type.Filled; nextBar.fillMethod = Image.FillMethod.Horizontal;
            nextBar.color = Kit.Accent; nextBar.raycastTarget = false;
        }
    }
}
