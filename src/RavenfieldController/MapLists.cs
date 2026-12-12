// Map lists (formerly Playlists): data, files and running a list.
// Files live in BepInEx/Reloaded/MapLists/<name>.txt. Old BepInEx/Reloaded/Playlists/*.txt files are
// converted on first use and the originals moved to Playlists/migrated/.
// A list owns its defaults (a copy of the MATCH settings when it was made; see MapListModel.cs) and
// entries that override them.
// Starting a list launches each map with GameManager.StartLevel; after a match the victory screen
// shows a countdown to the next map; with the After Action Report on (v0.62.3) the report runs that instead.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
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
            autoAdvance = c.Bind("MapLists", "AutoAdvance", true, "After a map list match ends, start the next map automatically after a countdown (on the After Action Report, from when it opens). Off waits until you pick Next map (or press Enter / hold Y when the report is off).");
            countdown = c.Bind("MapLists", "CountdownSeconds", 15, new ConfigDescription("Seconds from the end of a map list match to the next map.", new AcceptableValueRange<int>(5, 60)));
            lastList = c.Bind("Game", "LastMapList", "", "Map list shown first when Map Lists opens.");
        }

        public static void Patch(Harmony h) { h.PatchAll(typeof(GameEndedPatch)); }

        // ================= files =================
        public static List<MapList> LoadAll()
        {
            Migrate();
            var list = new List<MapList>();
            try
            {
                Directory.CreateDirectory(Folder);
                foreach (var f in Directory.GetFiles(Folder, "*.txt").OrderBy(x => x))
                {
                    var l = Load(f);
                    if (l == null) continue;
                    if (l.OwnDefaults(CurrentMatch()))
                    {
                        // Keep the original next to it, in case the copied MATCH settings aren't what was wanted.
                        try
                        {
                            string bak = Path.Combine(Folder, "before-v0.41");
                            Directory.CreateDirectory(bak);
                            string to = Path.Combine(bak, Path.GetFileName(f));
                            if (!System.IO.File.Exists(to)) System.IO.File.Copy(f, to);
                        }
                        catch (Exception e) { Plugin.Log.LogWarning("Map list backup: " + e.Message); }
                        Save(l, null);
                        Plugin.Log.LogInfo("Map list '" + l.Name + "' now keeps its own settings (copied from MATCH)");
                    }
                    list.Add(l);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Map lists: " + e.Message); }
            return list;
        }

        static MapList Load(string f)
        {
            try { return MapListFormat.Parse(System.IO.File.ReadAllLines(f), f, Path.GetFileNameWithoutExtension(f)); }
            catch (Exception e) { Plugin.Log.LogWarning("Map list " + f + ": " + e.Message); return null; }
        }

        // Sharing: the same text as the file, through the clipboard.
        public static string ToText(MapList l) => string.Join("\n", MapListFormat.Lines(l).ToArray());
        public static MapList FromText(string text)
        {
            if (string.IsNullOrEmpty(text) || (!text.Contains("entry=") && !text.Contains("map="))) return null;
            var l = MapListFormat.Parse(text.Replace("\r", "").Split('\n'), null, "Imported map list");
            if (l == null || l.Entries.Count == 0) return null;
            l.OwnDefaults(CurrentMatch());   // shared before v0.41: take today's MATCH settings
            return l;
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
                var lines = MapListFormat.Lines(l);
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
        static int runIndex;
        static bool startingFromMenu, waiting;
        static float menuTime, endedAt = -1f, holdY, holdB;
        static VictoryUi seenVictory;

        public static bool Running => running != null;

        // For the pause menu: the running list, where it is, and what comes next (null = last map).
        public static bool RunInfo(out string name, out int index, out int count, out string nextMap, out string nextMode)
        {
            name = nextMap = nextMode = null; index = count = 0;
            if (running == null) return false;
            name = running.Name; index = runIndex; count = running.Entries.Count;
            var n = PeekNext();
            if (n != null)
            {
                nextMap = Lookup.MapName(n.Map);
                var m = Lookup.Scripted(n.Map) ? null : Effective(running, n).Mode;
                nextMode = Lookup.Scripted(n.Map) ? "map's own mode" : m ?? (GameManager.GetDefaultGameMode() != null ? GameManager.GetDefaultGameMode().name : null);
            }
            return true;
        }
        public static string Status() => running != null ? "MAP LIST " + (runIndex + 1) + "/" + running.Entries.Count : "";

        public static MatchSettings Effective(MapList l, MapListEntry e) => l.Effective(e);

        // The MATCH tab's settings (or the game's Instant Action screen when the MATCH tab is off):
        // what a new list starts from, and what old lists are migrated with.
        public static MatchSettings CurrentMatch()
        {
            if (MatchScreen.Enabled) { MatchScreen.EnsureLoaded(); if (MatchScreen.Current != null) return MatchScreen.Current.Clone(); }
            var ia = InstantActionConfigMenu.instance;
            return ia != null ? MatchSettings.FromInstantAction(ia) : new MatchSettings();
        }

        public static MapList Create(string name) => MapList.Create(name, CurrentMatch());

        // ---------- the After Action Report's view of the running list (boards AAR 5-7) ----------
        static MapList source;                  // the list as started (Replay / Edit use it)
        static List<MapListEntry> ids;          // entry id = position when the list started (before shuffling)
        internal static ListSession Session;    // results so far, in memory only
        public static float CountdownSeconds => countdown.Value;

        static void BeginSession(MapList l)
        {
            source = l;
            running = l.Clone();
            nextRound = null;
            ids = new List<MapListEntry>(running.Entries);
            Session = new ListSession { Name = l.Name };
            foreach (var e in ids)
                Session.Rows.Add(new ListRow { Map = Lookup.MapName(e.Map), Mode = Lookup.Scripted(e.Map) ? "Scripted" : Effective(running, e).Mode ?? DefaultMode() });
            if (running.Shuffle) ShuffleRun(-1);
        }

        static string DefaultMode() { var m = GameManager.GetDefaultGameMode(); return m != null ? m.name : ""; }

        // The match just played (called when the report captures the result).
        public static void RecordResult(AarOutcome o, float seconds)
        {
            if (running == null || Session == null || runIndex < 0 || runIndex >= running.Entries.Count) return;
            Session.Record(ids.IndexOf(running.Entries[runIndex]), o, seconds);
        }

        public static List<int> Order()
        {
            var l = new List<int>();
            if (running != null) foreach (var e in running.Entries) l.Add(ids.IndexOf(e));
            return l;
        }

        public static ListContext Context(AarOutcome outcome)
        {
            var c = new ListContext { Auto = autoAdvance.Value };
            if (running == null) { c.Last = true; return c; }
            c.Index = runIndex; c.Count = running.Entries.Count; c.Last = IsLast();
            var cur = running.Entries[runIndex];
            c.CurMap = Lookup.MapName(cur.Map);
            c.CurLine = Lookup.Scripted(cur.Map) ? "Map's own mode" : Effective(running, cur).Mode ?? DefaultMode();
            int id = ids.IndexOf(cur);
            int attempts = Session != null && id >= 0 && id < Session.Rows.Count ? Session.Rows[id].Attempts : 1;
            AarListModel.Apply(c, running.Rules, outcome, attempts, autoAdvance.Value, countdown.Value);
            var n = c.Last ? null : PeekNext();
            if (n != null)
            {
                c.NextMap = Lookup.MapName(n.Map);
                var eff = Effective(running, n);
                c.NextLine = Lookup.Scripted(n.Map) ? "Map's own mode" : eff.Mode != null ? eff.Summary(3) : DefaultMode();
            }
            return c;
        }

        public static string CurrentMapId() => running != null && runIndex >= 0 && runIndex < running.Entries.Count ? running.Entries[runIndex].Map : null;
        public static string NextMapId() { var n = running != null && !IsLast() ? PeekNext() : null; return n != null ? n.Map : null; }
        public static string ListName => source != null ? source.Name : Session != null ? Session.Name : "";

        public static void NextMap() => Advance();

        // Ends the run but keeps the results for the summary (End map list, or the last map's Finish).
        public static void Finish() { running = null; nextRound = null; }

        public static void EndSession() { running = null; GameManager.ReturnToMenu(); }

        // From the summary: back to Instant Action with this list open in Map Lists.
        public static void EditList()
        {
            running = null;
            if (source != null && !string.IsNullOrEmpty(source.Name)) LastList = source.Name;
            MatchScreen.ReopenTab = RotationScreen.Instance;   // UX-03b: the rotation has its own workspace
            GameManager.ReturnToMenu();
        }

        // From the summary: the same list again from map 1, through the game's restart path (we are in a level).
        public static void Replay()
        {
            if (source == null || FirstPlayable(source, 0) < 0) { EndSession(); return; }
            BeginSession(source);
            runIndex = FirstPlayable(running, 0);
            Plugin.Log.LogInfo("Map list '" + source.Name + "': replaying");
            Launch(running.Entries[runIndex]);
        }

        // UX-03b: where Instant Action reopens after a match (a rotation run comes back to Rotation).
        internal static bool ReturnToRotation;

        public static void Start(MapList l)
        {
            // Nick 12 Dec: rotation playback is solo only for now. Enforced in the engine entry, so no path starts one
            // in a co-op session (the Rotation tab, Menu, a saved list from elsewhere).
            if (CoopBridge.Active) { Toast.Show(WorkspaceModel.RotationSoloOnly, 3f); return; }
            if (FirstPlayable(l, 0) < 0) { Toast.Show("None of these maps are installed"); return; }
            ReturnToRotation = true;
            BeginSession(l);
            int first = FirstPlayable(running, 0);
            runIndex = first;
            startingFromMenu = true;
            Kit.CloseAll();
            try
            {
                var e = running.Entries[first];
                var map = Lookup.Map(e.Map);
                Plugin.Log.LogInfo("Map list '" + l.Name + "': starting " + Lookup.MapName(map));
                GameManager.StartLevel(map, Effective(running, e).Build(map));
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
            runIndex = next;
            Launch(running.Entries[next]);
        }

        static void Launch(MapListEntry e)
        {
            var map = Lookup.Map(e.Map);
            var p = Effective(running, e).Build(map);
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
                if (Aar.OwnsList) return false;   // the After Action Report runs the list from here (its own prefix holds this)
                if (IsLast()) { running = null; return true; }
                if (!autoAdvance.Value) waiting = true;   // stay on the victory screen; the countdown or the player moves on
                return false;
            }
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
            var b = Kit.MakeCard(menuButton, Theme.InteractiveHi);
            b.onClick.AddListener(() => MatchScreen.Instance.Open());   // relabeled MODERN SETUP by MatchScreen
            Kit.Label(menuButton.transform, "MAP LISTS", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public static GameObject MenuButton => menuButton;

        // ================= victory overlay =================
        static GameObject nextRoot;
        static Text nextTitle, nextLine, nextHint;
        static Image nextBar;

        static void TickVictory(bool ingame)
        {
            var v = VictoryUi.instance;
            if (v != seenVictory) { seenVictory = v; endedAt = -1f; waiting = false; holdY = holdB = 0f; }
            bool ended = running != null && ingame && v != null && VictoryUi.GameHasEnded() && !Aar.OwnsList;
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
            var eff = Effective(running, e);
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
            Kit.Img(panel, Theme.HudBacking, true);
            nextTitle = Kit.Label(panel.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -50), new Vector2(-32, -18));
            nextLine = Kit.Label(panel.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -100), new Vector2(-32, -52));
            nextHint = Kit.Label(panel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(32, 26), new Vector2(-32, 56));
            var track = Kit.Child("Track", panel.transform);
            Kit.Fill(track, new Vector2(0, 0), new Vector2(1, 0), new Vector2(32, 12), new Vector2(-32, 18));
            Kit.Img(track, Theme.Interactive, true);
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
