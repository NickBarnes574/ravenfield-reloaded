// Match workspace of Instant Action (UX-03b, 0.78.2; replaces the game's Instant Action form since v0.26).
// Battlefield + Match Settings (MatchBuilder), common rules here and the rest on More Match Settings. The standalone
// draft (Current/CurrentMap) is remembered between sessions (BepInEx/Reloaded/last-match.txt) and Home's START MISSION
// relaunches it. Start Match plays only this draft; the working rotation (Queue) is separate.
// Also here: the static workspace hub (tabs, Done routing), MakeDefs (setting rows) and the Instant Action hooks.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Ravenfield.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    // How the last solo match ended, for Quick Play. Its own small file beside last-match.txt.
    internal static class LastResult
    {
        static string File => Path.Combine(Reloaded.Folder, "last-result.txt");

        public static void Save(MatchRecord r)
        {
            try
            {
                var gm = GameManager.instance;
                if (gm == null || gm.lastMapEntry == null) return;
                Directory.CreateDirectory(Reloaded.Folder);
                System.IO.File.WriteAllLines(File, new[] { "map=" + gm.lastMapEntry.sceneName, "mode=" + r.Mode, "result=" + AarModel.Outcome(r) });
            }
            catch (Exception e) { Plugin.Log.LogWarning("last-result save: " + e.Message); }
        }

        // The result, if it belongs to the match with this map and mode (null = the map's own mode).
        public static bool For(string map, string mode, out AarOutcome result)
        {
            result = AarOutcome.Draw;
            try
            {
                if (!System.IO.File.Exists(File)) return false;
                string m = null, md = null, r = null;
                foreach (var raw in System.IO.File.ReadAllLines(File))
                {
                    if (raw.StartsWith("map=")) m = raw.Substring(4);
                    else if (raw.StartsWith("mode=")) md = raw.Substring(5);
                    else if (raw.StartsWith("result=")) r = raw.Substring(7);
                }
                if (r == null || !PlayModel.ResultFits(m, md, map, mode)) return false;
                result = (AarOutcome)Enum.Parse(typeof(AarOutcome), r);
                return true;
            }
            catch { return false; }
        }
    }

    internal class SettingDef
    {
        public string Label;
        public bool Header;
        public Func<string> Value;
        public Action<int> Change;      // left/right (and mouse clicks)
        public Action Activate;         // A (pickers); defaults to Change(+1)
        public Action Reset;            // X
        public Func<bool> IsOverridden; // set in this layer (map list defaults / entries), not inherited
        public Func<bool> IsChanged;    // UX-02: changed in this settings session, not applied yet
        public Func<string> Locked;     // non-null: can't be changed here right now (the reason); shown dimmed
        public bool Overridden => IsOverridden != null && IsOverridden();
        // UX-01 direct controls (SettingsPanel.Direct): what kind of value this is. Unset = a short choice.
        public bool IsToggle, IsNumber;
        public Func<bool> IsOn;          // toggle state
        public Func<string[]> Choices;   // all option names, in order (long choices open these as a list)
        public Func<int> ChoiceIndex;    // the current option's index in Choices
        public string RouteLabel;        // A prompt for an Activate row ("Change map"); default "Open"
        // UX-02 graphical rows (SettingsPanel.Graphic): where a number sits in its range (0..1, <0 = no bar), an action
        // button row (drawn as a button, A runs it), and a second line under the label (state, scope).
        public Func<float> Fraction;
        public Action<float> SetFraction;   // UX-02 slider: mouse click / drag on the track (null = no slider)
        public bool IsAction;
        public Func<string> Sub;
        // UX-03b: the row belongs to More Match Settings (less common and mode-specific rules), and whether its value
        // differs from the game's default (counted on the More Match Settings row, marked on the row itself).
        public bool More;
        public bool Hidden;             // SO-11: inside a closed group; still counted with the others
        public Func<bool> Differs;
        public RowKind Kind
        {
            get
            {
                string locked = Locked != null ? Locked() : null;
                int n = Choices != null ? (Choices()?.Length ?? 0) : 0;
                return InteractionModel.Classify(Header, Value != null, Change != null, Activate != null, locked != null, IsToggle, IsNumber, n);
            }
        }
    }

    internal class MatchScreen : KitScreen
    {
        public static readonly MatchScreen Instance = new MatchScreen();
        static ConfigEntry<bool> modern;
        static ConfigEntry<string> favorites, recent;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static MatchSettings Current;
        // Setting it is a choice: only picking or starting a map may change what Home's START MISSION plays.
        public static string CurrentMap { get { return map; } set { map = value; before = null; } }
        static string map, before;   // before: the chosen map while the game's maps are only looked at (Other maps)
        internal static void Look(string scene) { if (before == null) before = map; map = scene; }
        internal static void EndLook() { if (before != null) CurrentMap = before; }
        static bool loaded;
        static string File => Path.Combine(Reloaded.Folder, "last-match.txt");

        public static void Bind(ConfigFile c)
        {
            modern = c.Bind("Interface", "ModernMatchSetup", true, "Instant Action opens the rebuilt match setup (Match with the match queue, Armies & Mutators). Off keeps the game's own Instant Action screen.");
            favorites = c.Bind("Game", "FavoriteMaps", "", "Favorite maps (scene names separated by |). Toggle with R3 or right-click in the map browser.");
            recent = c.Bind("Game", "RecentMaps", "", "Recently played maps, newest first.");
            MapGrid.Bind(c); ModsView.Bind(c);
        }

        public static bool Enabled => modern.Value && Skin.RebuiltScreens;
        public static HashSet<string> Favorites => new HashSet<string>((favorites.Value ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        public static void ToggleFavorite(string scene)
        {
            var f = Favorites;
            if (!f.Remove(scene)) f.Add(scene);
            favorites.Value = string.Join("|", f.ToArray());
        }
        public static List<string> Recent => (recent.Value ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        internal static void PushRecent(string scene)
        {
            var r = Recent; r.RemoveAll(x => string.Equals(x, scene, StringComparison.OrdinalIgnoreCase)); r.Insert(0, scene);
            recent.Value = string.Join("|", r.Take(8).ToArray());
        }

        // ================= state and persistence =================
        static readonly FieldInfo fSelectedMap = AccessTools.Field(typeof(InstantActionConfigMenu), "selectedMap");
        static readonly FieldInfo fLength = AccessTools.Field(typeof(InstantActionConfigMenu), "gameLengthDD");

        public static void EnsureLoaded()
        {
            if (loaded) return;
            var ia = InstantActionConfigMenu.instance;
            if (ia == null) return;
            loaded = true;
            Current = null;
            try
            {
                if (System.IO.File.Exists(File))
                {
                    var s = new MatchSettings();
                    foreach (var raw in System.IO.File.ReadAllLines(File))
                    {
                        int eq = raw.IndexOf('=');
                        if (eq < 0 || raw.StartsWith("#")) continue;
                        string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                        if (k == "map") CurrentMap = v; else s.Read(k, v);
                    }
                    Current = s;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("last-match: " + e.Message); }
            if (Current == null) Current = MatchSettings.FromInstantAction(ia);
            if (Lookup.Map(CurrentMap) == null)
            {
                // No match yet, or its map is gone: our first mission, which is what Home offers then.
                string own = MissionsScreen.Scenes().FirstOrDefault();
                var m = fSelectedMap?.GetValue(ia) as MapEntryData;
                if (own != null) MissionsScreen.Use(own);
                else CurrentMap = m != null ? m.sceneName : Lookup.Maps().Select(x => x.sceneName).FirstOrDefault();
            }
            // The remembered Armies & mutators preset.
            if (!string.IsNullOrEmpty(Current.Preset)) ApplyPreset(Current.Preset, false);
        }

        public static void SaveLast()
        {
            try
            {
                Directory.CreateDirectory(Reloaded.Folder);
                var lines = new List<string> { "# Ravenfield: Reloaded last match", "map=" + (before ?? CurrentMap) };
                Current.Write(lines, "");
                System.IO.File.WriteAllLines(File, lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("last-match save: " + e.Message); }
        }

        public static bool HasLast => System.IO.File.Exists(File);
        internal static string PendingMap;   // set by the frontend: open MATCH with this map

        // The remembered match without needing Instant Action loaded (for the frontend's Quick Play card).
        internal static MatchSettings PeekLast(out string map)
        {
            map = null;
            if (loaded && Current != null) { map = CurrentMap; return Current; }
            try
            {
                if (!System.IO.File.Exists(File)) return null;
                var s = new MatchSettings();
                foreach (var raw in System.IO.File.ReadAllLines(File))
                {
                    int eq = raw.IndexOf('=');
                    if (eq < 0 || raw.StartsWith("#")) continue;
                    string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                    if (k == "map") map = v; else s.Read(k, v);
                }
                return s;
            }
            catch { return null; }
        }
        public static string LastSummary()
        {
            try
            {
                string map = null, mode = null;
                foreach (var raw in System.IO.File.ReadAllLines(File))
                {
                    if (raw.StartsWith("map=")) map = raw.Substring(4);
                    else if (raw.StartsWith("mode=")) mode = raw.Substring(5);
                }
                return Lookup.MapName(map) + (mode != null ? "  ·  " + mode : "");
            }
            catch { return ""; }
        }

        // ================= presets (the game's configurations) =================
        internal static List<string> PresetNames()
        {
            var ia = InstantActionConfigMenu.instance;
            return ia != null && ia.loadedGameConfigsDD != null ? new List<string>(ia.loadedGameConfigsDD.options) : new List<string>();
        }
        internal static string PresetLabel()
        {
            var ia = InstantActionConfigMenu.instance;
            return ia != null && ia.loadedGameConfigsDD != null ? ia.loadedGameConfigsDD.GetLabelText() : "";
        }
        internal static void ApplyPreset(string name, bool toast)
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia == null) return;
            var opts = PresetNames();
            int i = opts.IndexOf(name);
            if (i < 0) { if (toast) Toast.Show("Preset not found: " + name); return; }
            try
            {
                if (i == 0) ia.LoadGameConfiguration(0);
                else { ia.SelectGameConfiguration(name); ia.LoadGameConfiguration(i); }
                Current.Preset = i == 0 ? null : name;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Preset " + name + ": " + e.Message); }
        }

        // ================= screen =================
        // UX-03b (0.78.2, board 02): the Match workspace. Two regions, Battlefield and Match Settings (MatchBuilder,
        // shared with the rotation entry editor). Start Match plays this standalone draft only, whatever the rotation
        // holds; Add to Rotation copies it into the working rotation without leaving this tab.
        internal static readonly WorkingQueue Queue = new WorkingQueue();
        MatchBuilder builder;
        GameObject rotationStatus;
        Button startBtn, presetsBtn, addBtn;
        int heldSteps; float lastChange;

        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            builder = new MatchBuilder(this)
            {
                Settings = () => Current,
                Map = () => CurrentMap,
                SetMap = m => { CurrentMap = m; },
                Context = () => "Standalone match",
                Changed = RefreshActions,
            };
            // Under the list: Match Presets | Add to Rotation, then the rotation line (control height + status).
            float btn = Tokens.Metrics.MinimumControlHeight + 8;
            builder.Build(Body, btn + Tokens.Space.M + 28);
            var row = Kit.Child("Buttons", builder.SettingsBottom);
            Kit.Fill(row, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -btn), Vector2.zero);
            var hl = row.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.M;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            presetsBtn = Kit.Button(row.transform, "MATCH PRESETS", Kit.Style.Secondary, MatchPresetsMenu, 0f, IconId.Save, true);
            addBtn = Kit.Button(row.transform, "ADD TO ROTATION", Kit.Style.Secondary, AddToRotation, 0f, IconId.Plus, true);
            presetsBtn.GetComponent<LayoutElement>().flexibleWidth = 1; addBtn.GetComponent<LayoutElement>().flexibleWidth = 1;
            var st = Kit.Child("Rotation line", builder.SettingsBottom);
            Kit.Fill(st, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 28));
            st.AddComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            rotationStatus = KitControls.Status(st.transform, StatusKind.Info, "");

            startBtn = Kit.Button(ActionRow, "START MATCH", Kit.Style.Primary, () => StartMatchFromUi(), 280, IconId.Play, true);
            // The footer's Start Match belongs to the Match Settings region, so down from the settings reaches it.
            builder.Regions[1].Also.Add(ActionRow);
        }

        void RefreshActions()
        {
            var f = Facts();
            var pa = WorkspaceModel.Primary(Workspace.Match, f);
            Kit.SetEnabled(startBtn, pa.Enabled, Kit.Style.Primary);
            int n = Queue.Count;
            KitControls.SetStatus(rotationStatus, StatusKind.Info, n == 0 ? "Rotation is empty. Add to Rotation copies this match there."
                : "Rotation: " + (n == 1 ? "1 match" : n + " matches") + ". Start Match leaves it unchanged.");
            var m = Lookup.Map(CurrentMap);
            string mode = m != null && m.metaData.hasBuiltInGameMode ? "Map's own mode" : (Lookup.Mode(Current.Mode) ?? GameManager.GetDefaultGameMode())?.name;
            SubText.text = (CoopBridge.Active ? "Co-op host" : "Solo") + "  ·  " + (m != null ? Lookup.MapName(m) + "  ·  " + mode + "  ·  " + Current.TimeWord(OwnMaps.Is(m)) : "Set up a single battle")
                + (pa.Enabled ? "" : "  ·  " + pa.Reason);
            UpdatePrompts();
        }

        // The facts the workspace rules read, from the live state.
        internal static WorkspaceFacts Facts()
        {
            return new WorkspaceFacts
            {
                RotationCount = Queue.Count,
                RotationPlayable = Queue.Playable(sc => Lookup.Map(sc) != null),
                DraftHasMap = Lookup.Map(CurrentMap) != null,
                CoopActive = CoopBridge.Active,
                CoopBlock = CoopBridge.LaunchBlock,
            };
        }

        // Add to Rotation: a copy of the configured match (pinned: later draft edits don't reach it). Stays here.
        void AddToRotation()
        {
            if (Lookup.Map(CurrentMap) == null) { Toast.Show("Choose a map first"); return; }
            Current.Preset = PresetLabel() == "DEFAULT" ? null : PresetLabel();   // the association it always stored
            Queue.AddDraft(CurrentMap, Current);
            BuildHubTabs(TabRow, this);   // "ROTATION · N"
            RefreshActions();
            Toast.Show("Added " + Lookup.MapName(CurrentMap) + " to the rotation as match " + Queue.Count.ToString("00") + "  ·  " + Queue.Count + (Queue.Count == 1 ? " match" : " matches"));
        }

        void MatchPresetsMenu()
        {
            ActionMenu.Show("Match presets", "Saved maps and match settings. Armies & Mutators keep their own presets.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Load a match preset", LoadMatchPreset),
                new KeyValuePair<string, Action>("Save this match as a preset", SaveMatchPreset),
            });
        }

        static void StartMatchFromUi() { StartMatch(); }

        // COOP-02a: in a co-op session only the host launches, and only with a ready guest (brief section 4).
        static bool CoopBlocks()
        {
            var why = CoopBridge.LaunchBlock;
            if (why == null) return false;
            Toast.Show(why, 3f);
            return true;
        }

        // Start Rotation: exactly the working rotation, solo only (Nick 12 Dec). Enforced here, so every entry point
        // (footer, Menu, shortcuts) gets the same answer as the visible button.
        public static bool StartRotation()
        {
            var why = WorkspaceModel.RotationBlock(Facts());
            if (why != null) { Toast.Show(why, 3f); return false; }
            Current.Preset = PresetLabel() == "DEFAULT" ? null : PresetLabel();
            SaveLast();
            MapLists.Start(Queue.ToRun("Rotation"));
            return true;
        }
        // ---------- the Instant Action workspaces (UX-03b): Match / Rotation · N / Armies & Mutators ----------
        // Co-op host: Lobby first, then the same three (Rotation stays visible; Start Rotation says solo only).
        // A guest's hub is the lobby alone (Nick 11 Dec). Order and labels come from WorkspaceModel.
        internal static KitScreen ScreenOf(Workspace w)
        {
            switch (w)
            {
                case Workspace.Rotation: return RotationScreen.Instance;
                case Workspace.Armies: return ArmiesScreen.Instance;
                case Workspace.Lobby: return LobbyScreen.Instance;
                default: return Instance;
            }
        }
        internal static Workspace? WorkspaceOf(KitScreen s)
        {
            if (s == Instance) return Workspace.Match;
            if (s == RotationScreen.Instance || s == RotationEntryEditor.Instance) return Workspace.Rotation;
            if (s == ArmiesScreen.Instance) return Workspace.Armies;
            if (s == LobbyScreen.Instance) return Workspace.Lobby;
            return null;
        }
        static List<Workspace> Tabs => WorkspaceModel.Tabs(CoopBridge.Active, CoopBridge.IsHost);
        static KitScreen[] Hub => Tabs.Select(ScreenOf).ToArray();

        // B on a workspace: in a session it goes to the Lobby tab (which offers close/leave); solo leaves the hub.
        internal static void BackFromHub(KitScreen self)
        {
            if (CoopBridge.Active) { Kit.Swap(self, LobbyScreen.Instance); return; }
            if (MissionsScreen.Any) { Kit.Swap(self, MissionsScreen.Instance); return; }   // Other maps: back to Missions
            LeaveHub();
        }
        // Where a single match is set up: Missions for our own maps.
        internal static KitScreen Setup { get { string m; PeekLast(out m); return MissionsScreen.Any && (m == null || OwnMaps.Is(m)) ? MissionsScreen.Instance : (KitScreen)Instance; } }
        internal static KitScreen ReopenTab;   // shown when Instant Action comes back (e.g. after the game's team editor)

        // The workspace Armies & Mutators was opened from (Done returns there).
        internal static Workspace? ArmiesOrigin;

        public static void BuildHubTabs(RectTransform row, KitScreen self)
        {
            Kit.Clear(row);
            var tabs = Tabs;
            if (tabs.Count < 2) return;   // a co-op guest: one screen, no tabs
            var me = WorkspaceOf(self);
            Kit.Glyph(row, "LB");
            foreach (var w in tabs)
            {
                var target = ScreenOf(w);
                bool cur = me == w;
                Kit.Tab(row, WorkspaceModel.TabLabel(w, Queue.Count).ToUpperInvariant(), cur, cur ? (Action)null : () => SwapTo(self, w));
            }
            Kit.Glyph(row, "RB");
        }

        // Tab switch: the editor guards its pending changes first (Save / Discard / Keep editing).
        static void SwapTo(KitScreen self, Workspace w)
        {
            if (self == RotationEntryEditor.Instance) { RotationEntryEditor.Instance.Guard(() => { if (Kit.Top == RotationScreen.Instance) Go(RotationScreen.Instance, w); }); return; }
            Go(self, w);
        }

        static void Go(KitScreen self, Workspace w)
        {
            if (w == Workspace.Armies) { var o = WorkspaceOf(self); if (o != Workspace.Armies) ArmiesOrigin = o; }
            var target = ScreenOf(w);
            if (target != self) Kit.Swap(self, target);
        }

        public static void HubTab(KitScreen self, int dir)
        {
            var tabs = Tabs;
            var me = WorkspaceOf(self);
            int i = me.HasValue ? tabs.IndexOf(me.Value) : 0;
            if (i < 0) i = 0;
            SwapTo(self, tabs[Wrap(i + dir, tabs.Count)]);
        }

        // Done on Armies & Mutators: back to the workspace it came from (Match if none). Never a launch.
        internal static void DoneFromArmies(KitScreen self)
        {
            var t = WorkspaceModel.DoneTarget(ArmiesOrigin);
            if (t == Workspace.Lobby && !CoopBridge.Active) t = Workspace.Match;
            Kit.Swap(self, ScreenOf(t));
        }
        public override void OnShown()
        {
            EnsureLoaded();
            if (PendingMap != null) { if (Lookup.Map(PendingMap) != null) CurrentMap = PendingMap; PendingMap = null; }
            BuildHubTabs(TabRow, this);
            builder.Refresh();
            RefreshActions();
            builder.FocusStart();   // v0.75.4: start on the Battlefield panel
        }

        public override void Tick() { builder.Tick(); }

        // ---------- UX-03c: shared facts (team colors, mode-relevant rules) ----------
        // A team's name in its color (custom team colors as chosen, vanilla ones muted; as deploy and markers).
        internal static string TeamName(int t, bool colored = true)
        {
            string n;
            try { n = t < 0 ? "Spectate" : GameManager.instance.GetTeamName(t); } catch { n = t == 0 ? "Eagle" : "Raven"; }
            if (!colored || t < 0 || t > 1) return n;
            Color c;
            try { c = Screens.TeamColorOf(t); } catch { return n; }
            return "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">" + n + "</color>";
        }

        // Which common rules this mode uses (its own configuration flags; scripted maps play their own mode).
        internal static void ModeShows(string modeName, MapEntryData map, out bool length, out bool bots, out bool respawn)
        {
            length = bots = respawn = true;
            if (map != null && map.metaData.hasBuiltInGameMode) { length = bots = respawn = false; return; }
            var mode = Lookup.Mode(OwnMaps.Mode(map, modeName)) ?? GameManager.GetDefaultGameMode();
            var cfg = mode != null ? mode.configuration : null;
            if (cfg == null) return;
            length = cfg.showGameLengthConfig; bots = cfg.showBotCountConfig; respawn = cfg.showRespawnTimeConfig;
        }

        // A rotation entry's details as rows: only the rules its mode uses, team names in team colors.
        internal static EntryFactsInput FactsInput(string scene, MatchSettings eff, int own)
        {
            var map = Lookup.Map(scene);
            bool len, bots, resp;
            ModeShows(eff.Mode, map, out len, out bots, out resp);
            var labels = LengthLabels();
            int suggested = map != null ? map.metaData.suggestedBots / 2 : 15;
            Func<int?, string> botWord = v => v.HasValue ? v.Value.ToString() : "Auto (" + suggested + ")";
            int team = eff.Team ?? 0;
            return new EntryFactsInput
            {
                Mode = OwnMaps.Mode(map, eff.Mode) ?? (GameManager.GetDefaultGameMode() != null ? GameManager.GetDefaultGameMode().name : ""),
                Scripted = map != null && map.metaData.hasBuiltInGameMode,
                Night = eff.Night ?? false, Time = eff.TimeWord(OwnMaps.Is(map)),
                Length = labels[Mathf.Clamp(eff.Length ?? 1, 0, labels.Length - 1)],
                Team = TeamName(team),
                Team0Name = TeamName(0), Team1Name = TeamName(1),   // team colors
                Bots0 = botWord(eff.Bots0), Bots1 = botWord(eff.Bots1),
                Respawn = Mathf.RoundToInt(eff.Respawn ?? 5f) + " s",
                ShowLength = len, ShowBots = bots, ShowRespawn = resp && eff.Respawn.HasValue && Mathf.RoundToInt(eff.Respawn.Value) != 5,
                Own = own,
            };
        }

        internal static string[] LengthLabels()
        {
            var ia = InstantActionConfigMenu.instance;
            var dd = ia != null ? fLength?.GetValue(ia) as TMP_Dropdown : null;
            if (dd != null && dd.options.Count > 0) return dd.options.Select(o => o.text).ToArray();
            return new[] { "Short", "Normal", "Long", "Very long" };
        }

        static int Wrap(int v, int n) => ((v % n) + n) % n;

        // Setting rows for a MatchSettings layer. b = what this layer inherits (null on the Match tab):
        // unset values show the inherited one, set values are marked as overrides and X puts them back.
        public static List<SettingDef> MakeDefs(MatchSettings s, Func<MapEntryData> map, Action refresh, Action rebuild, string context, MatchSettings b = null)
        {
            var list = new List<SettingDef>();
            var bb = b ?? new MatchSettings();
            bool layered = b != null;
            string only = OwnMaps.ModeOf(map());   // Reloaded's own maps are made for one mode
            var mode = Lookup.Mode(only ?? s.Mode ?? bb.Mode) ?? GameManager.GetDefaultGameMode();
            var cfg = mode.configuration;
            bool scripted = map() != null && map().metaData.hasBuiltInGameMode;

            list.Add(new SettingDef
            {
                Label = "Game mode",
                RouteLabel = "Choose mode",
                Value = () => scripted ? "Map's own mode" : mode.name,
                IsOverridden = () => layered && s.Mode != null && !scripted && only == null,
                Activate = scripted ? (Action)(() => Toast.Show("This map uses its own game mode")) : only != null ? (Action)(() => Toast.Show("This map is made for " + only)) : () => ModePicker.Show("For: " + context, mode.name, m =>
                {
                    s.Mode = m.name;
                    if (s.FieldsMode != null && s.FieldsMode != m.name) { s.Fields.Clear(); s.FieldsMode = null; }
                    rebuild();
                }),
                Reset = layered ? (Action)(() => { s.Mode = null; if (s.FieldsMode != null && s.FieldsMode != bb.Mode) { s.Fields.Clear(); s.FieldsMode = null; } rebuild(); }) : null,
            });
            if (cfg == null || cfg.showGameLengthConfig)
            {
                var labels = LengthLabels();
                Func<int> cur = () => s.Length ?? bb.Length ?? 1;
                list.Add(new SettingDef { Label = "Game length", Choices = () => labels, ChoiceIndex = cur, Value = () => labels[Mathf.Clamp(cur(), 0, labels.Length - 1)], IsOverridden = () => layered && s.Length.HasValue, Change = d => s.Length = Wrap(cur() + d, labels.Length), Reset = () => s.Length = null });
            }
            {
                Func<int> cur = () => s.Team ?? bb.Team ?? 0;
                list.Add(new SettingDef
                {
                    Label = "Player team",
                    Value = () => TeamName(cur()),   // UX-03c: in the team's color
                    IsOverridden = () => layered && s.Team.HasValue,
                    Change = d => { int t = cur(); int idx = t < 0 ? 2 : t; idx = Wrap(idx + d, 3); s.Team = idx == 2 ? -1 : idx; },
                    Reset = () => s.Team = null,
                });
            }
            if (!layered && SoldierKit.Skin("raven", "red") != null)
            {
                // The enemy's soldiers (Nick 31 Dec: "I have no way of picking the enemy faction"). Kept by SoldierSides, not by the match.
                Func<int> foe = () => (s.Team ?? bb.Team ?? 0) == 1 ? 0 : 1;
                foreach (var slot in new[] { SoldierSlot.Faction, SoldierSlot.Color })
                {
                    var sl = slot; var parts = SoldierBuild.All(sl).ToArray();
                    Func<SoldierBuild> now = () => SoldierKit.Team(foe());
                    Func<int> cur = () => { var b2 = now(); return b2 == null ? parts.Length : Array.FindIndex(parts, p => p.Key == b2[sl]); };
                    // another pack's skin is one more entry as long as it is worn: moving on from it picks one of ours
                    Func<string[]> labels = () => parts.Select(p => p.Name).Concat(now() == null ? new[] { sl == SoldierSlot.Faction ? SoldierSides.Label(foe()) : "The skin's own" } : new string[0]).ToArray();
                    list.Add(new SettingDef
                    {
                        Label = sl == SoldierSlot.Faction ? "Enemy faction" : "Enemy color",
                        Choices = labels, ChoiceIndex = cur, Value = () => labels()[cur()],
                        Locked = () => sl == SoldierSlot.Color && now() == null ? "Pick a faction first" : null,
                        Change = d =>
                        {
                            int i = Wrap(cur() + d, labels().Length); if (i >= parts.Length) return;
                            var b2 = now() ?? SoldierSides.DefaultOf(foe());
                            SoldierKit.SetTeam(foe(), sl == SoldierSlot.Faction ? parts[i].Key : b2.Faction, sl == SoldierSlot.Color ? parts[i].Key : b2.Color);
                            try { GamePreview.UpdatePreview(); } catch { }
                        },
                        Reset = () => SoldierSides.Reset(foe()),
                    });
                }
            }
            if (cfg == null || cfg.showBotCountConfig)
            {
                for (int team = 0; team < 2; team++)
                {
                    int tm = team;
                    Func<int> suggested = () => map() != null ? map().metaData.suggestedBots / 2 : 15;
                    Func<int?> own = () => tm == 0 ? s.Bots0 : s.Bots1;
                    Func<int?> eff = () => own() ?? (tm == 0 ? bb.Bots0 : bb.Bots1);
                    list.Add(new SettingDef
                    {
                        Label = "Bots: " + TeamName(tm),   // team color (UX-03c)
                    IsNumber = true,
                        Value = () => { int? v = eff(); return v.HasValue ? v.Value.ToString() : "Auto (" + suggested() + ")"; },
                        IsOverridden = () => layered && own().HasValue,
                        Change = d =>
                        {
                            int v = eff() ?? suggested();
                            v = Mathf.Clamp(v + d * Instance.Step(), 0, 250);
                            if (tm == 0) s.Bots0 = v; else s.Bots1 = v;
                        },
                        Reset = () => { if (tm == 0) s.Bots0 = null; else s.Bots1 = null; },
                    });
                }
            }
            if (cfg == null || cfg.showRespawnTimeConfig)
            {
                Func<int> cur = () => Mathf.RoundToInt(s.Respawn ?? bb.Respawn ?? 5f);
                list.Add(new SettingDef { Label = "Respawn time", IsNumber = true, More = true, Differs = () => cur() != 5, Value = () => cur() + " s", IsOverridden = () => layered && s.Respawn.HasValue, Change = d => s.Respawn = Mathf.Clamp(cur() + d * Instance.Step(), 1, 120), Reset = () => s.Respawn = null,
                    Fraction = () => (cur() - 1) / 119f, SetFraction = f => s.Respawn = Mathf.Clamp(Mathf.RoundToInt(1 + f * 119f), 1, 120) });
            }
            bool haunted = mode.name.Equals("haunted", StringComparison.InvariantCultureIgnoreCase);
            {
                Func<bool> cur = () => s.Night ?? bb.Night ?? false;
                Func<bool> ours = () => OwnMaps.Is(CurrentMap);      // our own maps have four times of day, the others two
                Func<MatchSettings> at = () => s.Night.HasValue ? s : bb;
                list.Add(new SettingDef { Label = "Time of day", Value = () => haunted ? "Night (always)" : at().TimeWord(ours()), IsOverridden = () => layered && s.Night.HasValue && !haunted, Change = haunted ? (Action<int>)null : d => { if (ours()) s.SetTime((Daytime)Wrap((int)at().Time + d, 4)); else s.SetTime(cur() ? Daytime.Day : Daytime.Night); }, Reset = () => { s.Night = null; s.Hour = null; } });
            }
            if (mode.canConfigureFlags)
            {
                Func<bool> cur = () => s.Flags ?? bb.Flags ?? false;
                list.Add(new SettingDef { Label = "Configure flags", IsToggle = true, More = true, Differs = cur, IsOn = cur, Value = () => cur() ? "On" : "Off", IsOverridden = () => layered && s.Flags.HasValue, Change = d => s.Flags = !cur(), Reset = () => s.Flags = null });
            }
            // Armies & mutators: its own tab (Nick 9 Dec, v0.68.6), not a row here.

            // The mode's own settings.
            if (cfg != null && !scripted)
            {
                var fields = new List<SortableConfigurationField>();
                Action<IEnumerable<SortableConfigurationField>> add = fs => { if (fs != null) foreach (var f in fs) if (f != null && !string.IsNullOrEmpty(f.displayName)) fields.Add(f); };
                add(cfg.integers); add(cfg.floats); add(cfg.ranges); add(cfg.bools); add(cfg.dropdowns);
                fields = fields.OrderBy(f => f.orderPriority).ToList();
                if (fields.Count > 0) list.Add(new SettingDef { Label = mode.name.ToUpperInvariant() + " RULES", Header = true, More = true });
                foreach (var f in fields) { var d = FieldDef(s, bb, layered, mode, f); if (d != null) { d.More = true; list.Add(d); } }
            }
            // SO-01b: Enhanced Spec Ops (Reloaded's own rows, stored as "x:so01.*" fields of the Spec Ops mode).
            if (!scripted && mode.sourceMod != null && mode.sourceMod.isOfficialContent && mode.name.Equals("spec ops", StringComparison.OrdinalIgnoreCase))
            {
                TakeoverDef(s, bb, layered, mode, list); // squad takeover (Native and Enhanced, single player)
                if (only == null) EnhancedDefs(s, bb, layered, mode, list, rebuild);   // an own map brings its own mission
                DropDefs(s, bb, layered, mode, list);   // SO-03 vehicle drops (Native and Enhanced, co-op too)
                FireDefs(s, bb, layered, mode, list);   // FS-01b fire support (Native and Enhanced, single player)
                DroneDefs(s, bb, layered, mode, list);  // SO-05 drones (Native and Enhanced, single player)
            }
            // UX-03b: rows that differ from the game's default say so on a second line (Nick 12 Dec: "indicate when
            // additional match rules differ from their defaults").
            foreach (var d in list) if (d.Differs != null && d.Sub == null) { var df = d.Differs; d.Sub = () => df() ? "Changed from default" : null; }
            return list;
        }

        // UX-03b: part 1 = the common rows (Match / entry editor), 2 = More Match Settings, 0 = all.
        public static List<SettingDef> MakeDefs(MatchSettings s, Func<MapEntryData> map, Action refresh, Action rebuild, string context, MatchSettings b, int part)
        {
            var all = MakeDefs(s, map, refresh, rebuild, context, b);
            if (part == 0) return all;
            return all.Where(d => d.More == (part == 2)).ToList();
        }

        // The More Match Settings route row: mode name, how many rules and how many differ from the defaults.
        public static SettingDef MoreRow(MatchSettings s, Func<MapEntryData> map, Action open)
        {
            Func<List<SettingDef>> more = () => MakeDefs(s, map, null, null, "", null, 2).Where(d => !d.Header).ToList();
            Func<string> modeName = () =>
            {
                var m = map();
                if (m != null && m.metaData.hasBuiltInGameMode) return "Map's own mode";
                var mode = Lookup.Mode(OwnMaps.Mode(m, s.Mode)) ?? GameManager.GetDefaultGameMode();
                return mode != null ? mode.name : "";
            };
            return new SettingDef
            {
                Label = "More Match Settings",
                RouteLabel = "Open",
                Activate = open,
                Value = () => { var l = more(); return WorkspaceModel.MoreSummary(modeName(), l.Count, l.Count(d => d.Differs != null && d.Differs())); },
            };
        }

        static SettingDef FieldDef(MatchSettings s, MatchSettings bb, bool layered, GameModeInfo mode, SortableConfigurationField f)
        {
            Func<string, string> own = key => s.FieldsMode == mode.name && s.Fields.TryGetValue(key, out var v) ? v : null;
            Func<string, string> get = key => own(key) ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(key, out var v) ? v : null);
            Action<string, string> set = (key, v) =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(key); else s.Fields[key] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            SettingDef d = null;
            string k = null;
            if (f is IntegerConfigurationField fi)
            {
                string key = k = "i:" + f.id;
                Func<int> cur = () => int.TryParse(get(key), NumberStyles.Integer, Inv, out int v) ? v : fi.value;
                d = new SettingDef { Label = f.displayName, IsNumber = true, Value = () => cur().ToString(), Change = x => set(key, Mathf.Max(0, cur() + x * Instance.Step()).ToString(Inv)) };
            }
            else if (f is FloatConfigurationField ff)
            {
                string key = k = "f:" + f.id;
                Func<float> cur = () => float.TryParse(get(key), NumberStyles.Float, Inv, out float v) ? v : ff.value;
                float step = Mathf.Abs(ff.value) >= 10f ? 1f : 0.1f;
                d = new SettingDef { Label = f.displayName, IsNumber = true, Value = () => cur().ToString("0.##", Inv), Change = x => set(key, Mathf.Max(0f, cur() + x * step * Instance.Step()).ToString(Inv)) };
            }
            else if (f is RangeConfigurationField fr && fr.value != null)
            {
                string key = k = "r:" + f.id;
                var data = fr.value;
                Func<float> cur = () => float.TryParse(get(key), NumberStyles.Float, Inv, out float v) ? v : data.value;
                float step = data.wholeNumbers ? 1f : Mathf.Max(0.01f, (data.max - data.min) / 20f);
                d = new SettingDef { Label = f.displayName, IsNumber = true, Value = () => data.wholeNumbers ? Mathf.RoundToInt(cur()).ToString() : cur().ToString("0.##", Inv), Change = x => set(key, Mathf.Clamp(cur() + x * step, data.min, data.max).ToString(Inv)) };
            }
            else if (f is BoolConfigurationField fb)
            {
                string key = k = "b:" + f.id;
                Func<bool> cur = () => { var v = get(key); return v != null ? v == "1" : fb.value; };
                d = new SettingDef { Label = f.displayName, IsToggle = true, IsOn = cur, Value = () => cur() ? "On" : "Off", Change = x => set(key, cur() ? "0" : "1") };
            }
            else if (f is DropdownConfigurationField fd && fd.value != null && fd.value.labels != null && fd.value.labels.Length > 0)
            {
                string key = k = "d:" + f.id;
                var labels = fd.value.labels;
                Func<int> cur = () => int.TryParse(get(key), NumberStyles.Integer, Inv, out int v) ? v : fd.value.index;
                d = new SettingDef { Label = f.displayName, Choices = () => labels, ChoiceIndex = cur, Value = () => labels[Mathf.Clamp(cur(), 0, labels.Length - 1)], Change = x => set(key, Wrap(cur() + x, labels.Length).ToString(Inv)) };
            }
            if (d == null) return null;
            string kk = k, def = FieldDefault(f);
            d.Differs = () => { var v = get(kk); return v != null && def != null && WorkspaceModel.ChangedRules(new[] { new KeyValuePair<string, string>(v, def) }) > 0; };
            if (f is RangeConfigurationField rf && rf.value != null && rf.value.max > rf.value.min)
            {
                var data = rf.value; string rk = kk;
                Func<float> rc = () => float.TryParse(get(rk), NumberStyles.Float, Inv, out float v) ? v : data.value;
                d.Fraction = () => (rc() - data.min) / (data.max - data.min);
                d.SetFraction = x => { float v = data.min + Mathf.Clamp01(x) * (data.max - data.min); if (data.wholeNumbers) v = Mathf.Round(v); set(rk, v.ToString(Inv)); };
            }
            d.Reset = () => set(kk, null);
            d.IsOverridden = () => layered && own(kk) != null;
            return d;
        }

        // Squad takeover (Nick 25 Dec): killed in Spec Ops = you take over the next soldier of your squad. Default On.
        static void TakeoverDef(MatchSettings s, MatchSettings bb, bool layered, GameModeInfo mode, List<SettingDef> list)
        {
            const string key = SquadTakeoverModel.KOn;
            Func<string> own = () => s.FieldsMode == mode.name && s.Fields.TryGetValue(key, out var v) ? v : null;
            Func<bool> on = () => (own() ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(key, out var v) ? v : null)) != "0";
            Action<string> set = v =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(key); else s.Fields[key] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            list.Add(new SettingDef { Label = "YOUR SQUAD", Header = true, More = true });
            list.Add(new SettingDef
            {
                Label = "Take over a squadmate when killed", IsToggle = true, More = true,
                IsOn = on, Value = () => on() ? "On" : "Off",
                Change = x => set(on() ? "0" : "1"),
                Reset = () => set(null),
                IsOverridden = () => layered && own() != null,
                Locked = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : null,
                Differs = () => !on(),
                Sub = () => on() ? "The next soldier takes command. The mission fails when nobody is left" : "The mission fails when you are killed",
            });
            // Revive (Nick 27 Dec). Default On.
            const string vk = ReviveModel.KOn;
            Func<string> vown = () => s.FieldsMode == mode.name && s.Fields.TryGetValue(vk, out var v) ? v : null;
            Func<bool> von = () => (vown() ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(vk, out var v) ? v : null)) != "0";
            Action<string> vset = v =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(vk); else s.Fields[vk] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            list.Add(new SettingDef
            {
                Label = "Revive wounded soldiers", IsToggle = true, More = true,
                IsOn = von, Value = () => von() ? "On" : "Off",
                Change = x => vset(von() ? "0" : "1"),
                Reset = () => vset(null),
                IsOverridden = () => layered && vown() != null,
                Locked = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : null,
                Differs = () => !von(),
                Sub = () => von() ? "Everyone on both sides carries one shot. Hold Use at the body, back up with 30% health" : "Nobody gets up again",
            });
            // Squad specialists (Nick 26 Dec). Default On.
            const string rk = SquadRolesModel.KOn;
            Func<string> rown = () => s.FieldsMode == mode.name && s.Fields.TryGetValue(rk, out var v) ? v : null;
            Func<bool> ron = () => (rown() ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(rk, out var v) ? v : null)) != "0";
            Action<string> rset = v =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(rk); else s.Fields[rk] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            list.Add(new SettingDef
            {
                Label = "Squad specialists", IsToggle = true, More = true,
                IsOn = ron, Value = () => ron() ? "On" : "Off",
                Change = x => rset(ron() ? "0" : "1"),
                Reset = () => rset(null),
                IsOverridden = () => layered && rown() != null,
                Locked = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : null,
                Differs = () => !ron(),
                Sub = () => ron() ? "Each soldier has a role. You carry a primary, a secondary and a handgun" : "Every soldier is the same, and call-ins always work",
            });
            // Role switching (Nick 30 Dec: "add a switch for allow role switching"). Default On, part of the specialists.
            const string swk = SquadRolesModel.KSwitch;
            Func<string> swown = () => s.FieldsMode == mode.name && s.Fields.TryGetValue(swk, out var v) ? v : null;
            Func<bool> swon = () => (swown() ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(swk, out var v) ? v : null)) != "0";
            Action<string> swset = v =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(swk); else s.Fields[swk] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            list.Add(new SettingDef
            {
                Label = "Allow role switching", IsToggle = true, More = true,
                IsOn = swon, Value = () => swon() ? "On" : "Off",
                Change = x => swset(swon() ? "0" : "1"),
                Reset = () => swset(null),
                IsOverridden = () => layered && swown() != null,
                Locked = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : ron() ? null : "Turn on Squad specialists first",
                Differs = () => !swon(),
                Sub = () => swon() ? "Give a fallen soldier's role to anyone. It takes a few seconds and refills nothing" : "A fallen soldier's role is only back when you revive that soldier",
            });
            // Mortarman (Nick 27 Dec). Default On, part of the specialists.
            const string mok = MortarModel.KOn;
            Func<string> moown = () => s.FieldsMode == mode.name && s.Fields.TryGetValue(mok, out var v) ? v : null;
            Func<bool> moon = () => (moown() ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(mok, out var v) ? v : null)) != "0";
            Action<string> moset = v =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(mok); else s.Fields[mok] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            list.Add(new SettingDef
            {
                Label = "Mortarman", IsToggle = true, More = true,
                IsOn = moon, Value = () => moon() ? "On" : "Off",
                Change = x => moset(moon() ? "0" : "1"),
                Reset = () => moset(null),
                IsOverridden = () => layered && moown() != null,
                Locked = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : ron() ? null : "Turn on Squad specialists first",
                Differs = () => !moon(),
                Sub = () => moon() ? "Carries a mortar you can set up and fire. A full squad of 6 becomes 7" : "No mortar, the squad is as large as you choose",
            });
            // Bigger squads get noticed sooner (Nick 30 Dec). Default On.
            const string zk = SquadStealthModel.KOn;
            Func<string> zown = () => s.FieldsMode == mode.name && s.Fields.TryGetValue(zk, out var v) ? v : null;
            Func<bool> zon = () => (zown() ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(zk, out var v) ? v : null)) != "0";
            Action<string> zset = v =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(zk); else s.Fields[zk] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            list.Add(new SettingDef
            {
                Label = "Squad size affects stealth", IsToggle = true, More = true,
                IsOn = zon, Value = () => zon() ? "On" : "Off",
                Change = x => zset(zon() ? "0" : "1"),
                Reset = () => zset(null),
                IsOverridden = () => layered && zown() != null,
                Locked = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : null,
                Differs = () => !zon(),
                Sub = () => zon() ? SquadStealthModel.On : SquadStealthModel.Off,
            });
            // Squad switch (Nick 26 Dec). Default On.
            const string sk = SquadSwitchModel.KOn;
            Func<string> sown = () => s.FieldsMode == mode.name && s.Fields.TryGetValue(sk, out var v) ? v : null;
            Func<bool> son = () => (sown() ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(sk, out var v) ? v : null)) != "0";
            Action<string> sset = v =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(sk); else s.Fields[sk] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            list.Add(new SettingDef
            {
                Label = "Switch between squadmates", IsToggle = true, More = true,
                IsOn = son, Value = () => son() ? "On" : "Off",
                Change = x => sset(son() ? "0" : "1"),
                Reset = () => sset(null),
                IsOverridden = () => layered && sown() != null,
                Locked = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : null,
                Differs = () => !son(),
                Sub = () => son() ? "On foot, hold D-pad up (keyboard: " + SquadSwitch.Key + ") and pick a soldier" : "You stay the soldier you start as",
            });
            // PDA command view (Nick 26 Dec). Default On.
            const string pk = PdaModel.KOn;
            Func<string> pown = () => s.FieldsMode == mode.name && s.Fields.TryGetValue(pk, out var v) ? v : null;
            Func<bool> pon = () => (pown() ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(pk, out var v) ? v : null)) != "0";
            Action<string> pset = v =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(pk); else s.Fields[pk] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            list.Add(new SettingDef
            {
                Label = "PDA command view", IsToggle = true, More = true,
                IsOn = pon, Value = () => pon() ? "On" : "Off",
                Change = x => pset(pon() ? "0" : "1"),
                Reset = () => pset(null),
                IsOverridden = () => layered && pown() != null,
                Locked = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : null,
                Differs = () => !pon(),
                Sub = () => pon() ? "D-pad right shows the battlefield live from above, within range of a beacon you set up" : "No PDA, and fire support needs no beacon",
            });
        }

        static bool enhancedOpen;       // SO-11: the Advanced switches are shown (this game session)

        // SO-01b rows: Mission (Native default), difficulty (SO-11, the former density; Relaxed default), insertion, and the
        // single switches in a group that opens in place.
        static void EnhancedDefs(MatchSettings s, MatchSettings bb, bool layered, GameModeInfo mode, List<SettingDef> list, Action rebuild)
        {
            Func<string, string> own = key => s.FieldsMode == mode.name && s.Fields.TryGetValue(key, out var v) ? v : null;
            Func<string, string> get = key => own(key) ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(key, out var v) ? v : null);
            Action<string, string> set = (key, v) =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(key); else s.Fields[key] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            Func<So01Settings> cur = () =>
            {
                var d = new Dictionary<string, string>();
                foreach (var k in new[] { So01Settings.KMission, So01Settings.KDensity, So01Settings.KGarrisons, So01Settings.KPatrols, So01Settings.KMarksmen, So01Settings.KObservers, So01Settings.KHeli, So01Settings.KSide, So01Settings.KConvoy, So01Settings.KPilot, So01Settings.KRadar, So01Settings.KDogs, So01Settings.KTactics, So11ThreatModel.KLimit, So01Settings.KSeed, ImInsertionModel.Key }.Concat(So01Settings.So04Keys).Concat(So01Settings.So05Keys).Concat(So01Settings.So06Keys).Concat(So01Settings.So07Keys))
                { var v = get(k); if (v != null) d[k] = v; }
                return So01Settings.From(d);
            };
            Func<string> coop = () => CoopBridge.Present && CoopBridge.Active ? "Native only in co-op for now" : null;
            Func<string> needsEnhanced = () => coop() ?? (cur().Enhanced ? null : "Set Mission to Enhanced first");
            Action<SettingDef, string> finish = (d, key) =>
            {
                d.More = true;
                d.Reset = () => set(key, null);
                d.IsOverridden = () => layered && own(key) != null;
                list.Add(d);
            };
            var mission = new[] { "Native", "Enhanced" };
            list.Add(new SettingDef { Label = "ENHANCED SPEC OPS", Header = true, More = true });
            finish(new SettingDef
            {
                Label = "Mission",
                Choices = () => mission, ChoiceIndex = () => cur().Enhanced ? 1 : 0,
                Value = () => mission[cur().Enhanced ? 1 : 0],
                Change = x => set(So01Settings.KMission, cur().Enhanced ? "0" : "1"),
                Locked = coop,
                Differs = () => cur().Enhanced,
                Sub = () => cur().Enhanced ? "Adds outpost garrisons and extra patrols to the game's own mission" : "The game's own mission, unchanged",
            }, So01Settings.KMission);
            finish(new SettingDef
            {
                Label = "Difficulty",
                Choices = () => So01Settings.Densities, ChoiceIndex = () => cur().Density,
                Value = () => So01Settings.Densities[cur().Density],
                Change = x => set(So01Settings.KDensity, Wrap(cur().Density + x, So01Settings.Densities.Length).ToString(Inv)),
                Locked = needsEnhanced,
                Differs = () => cur().Density != 0,
                Sub = () => So11ThreatModel.About(cur().Density, cur().ThreatLimit),
            }, So01Settings.KDensity);
            // SO-11 (Nick 27 Dec): the single switches sit behind this row. The difficulty never changes them.
            int first = list.Count + 1;
            Func<int> changed = () => list.Skip(first).TakeWhile(d => !d.Header).Count(d => d.Differs != null && d.Differs());
            list.Add(new SettingDef
            {
                Label = "Advanced: enemy switches", More = true,
                RouteLabel = enhancedOpen ? "Hide" : "Show",
                Value = () => (changed() == 0 ? "All default" : changed() + " changed") + (enhancedOpen ? "  ·  Hide" : "  ·  Show"),
                Activate = () => { enhancedOpen = !enhancedOpen; if (rebuild != null) rebuild(); },
                Sub = () => "What the enemy may use. Your choices stay the same at every difficulty",
            });
            finish(new SettingDef
            {
                Label = "Main threats per mission",
                Choices = () => So11ThreatModel.LimitOrder.Select(i => So11ThreatModel.LimitLabel(cur().Density, i)).ToArray(), ChoiceIndex = () => Array.IndexOf(So11ThreatModel.LimitOrder, cur().ThreatLimit),
                Value = () => So11ThreatModel.LimitLabel(cur().Density, cur().ThreatLimit),
                Change = x => { int l = So11ThreatModel.LimitOrder[Wrap(Array.IndexOf(So11ThreatModel.LimitOrder, cur().ThreatLimit) + x, So11ThreatModel.LimitOrder.Length)]; set(So11ThreatModel.KLimit, l == So11ThreatModel.ByDifficulty ? null : l.ToString(Inv)); },
                Locked = needsEnhanced,
                Differs = () => cur().ThreatLimit != So11ThreatModel.ByDifficulty,
                Sub = () => "Mines and ambushes, hunter teams, dogs, drones, paratroopers, vehicles, helicopters or mortars",
            }, So11ThreatModel.KLimit);
            Action<string, string, Func<So01Settings, bool>> toggle = (label, key, read) => finish(new SettingDef
            {
                Label = label, IsToggle = true,
                IsOn = () => read(cur()), Value = () => read(cur()) ? "On" : "Off",
                Change = x => set(key, read(cur()) ? "0" : "1"),
                Locked = needsEnhanced,
                Differs = () => !read(cur()),
            }, key);
            toggle("Outpost garrisons", So01Settings.KGarrisons, c => c.Garrisons);
            toggle("Extra infantry patrols", So01Settings.KPatrols, c => c.Patrols);
            toggle("Marksmen in garrisons", So01Settings.KMarksmen, c => c.Marksmen);
            toggle("Observers in garrisons (flares)", So01Settings.KObservers, c => c.Observers);
            // IM-04: enemy eyes in the air, one row for the observation drones (default On) and the helicopter patrol (Nick 16 Dec: default Off).
            finish(new SettingDef
            {
                Label = "Enemy aerial reconnaissance",
                Choices = () => cur().AirReconIndex == 3 ? So01Settings.AirRecon : So01Settings.AirRecon.Take(3).ToArray(), ChoiceIndex = () => cur().AirReconIndex,
                Value = () => So01Settings.AirRecon[cur().AirReconIndex],
                Change = x =>
                {
                    int i = So01Settings.NextAirRecon(cur().AirReconIndex, x);
                    set(So01Settings.KDroneObs, i == 0 ? "0" : null); set(So01Settings.KHeli, i == 2 ? "1" : null);
                },
                Locked = needsEnhanced,
                Differs = () => cur().AirReconIndex != 1,
                Sub = () => cur().AttackHeli && cur().Density < 1 ? "The helicopter needs Standard or Brutal"
                    : "They report you after 3 s in view, and patrols come looking. Shoot the drones down or stay under cover",
            }, So01Settings.KDroneObs);
            var air = list[list.Count - 1];
            air.Reset = () => { set(So01Settings.KDroneObs, null); set(So01Settings.KHeli, null); };
            air.IsOverridden = () => layered && (own(So01Settings.KDroneObs) != null || own(So01Settings.KHeli) != null);
            // SO-02 (Nick 16 Dec): default Off; Standard = 1, Heavy = 2 optional objectives with fixed rewards.
            finish(new SettingDef
            {
                Label = "Optional side objectives", IsToggle = true,
                IsOn = () => cur().SideObjectives, Value = () => cur().SideObjectives ? "On" : "Off",
                Change = x => set(So01Settings.KSide, cur().SideObjectives ? null : "1"),
                Locked = () => needsEnhanced() ?? (cur().Density < 1 ? "Not on Relaxed" : null),
                Differs = () => cur().SideObjectives,
                Sub = () => "Steal a vehicle or grab intel for a reward. Standard adds 1, Brutal 2. They never block the mission",
            }, So01Settings.KSide);
            // SO-04 enemy encounters (Nick 17 Dec, D8): own toggles, default On with Enhanced; each still follows its density table.
            Action<string, string, Func<So01Settings, bool>, string, Func<string>> toggle4 = (label, key, read, sub, lockWhy) => finish(new SettingDef
            {
                Label = label, IsToggle = true,
                IsOn = () => read(cur()), Value = () => read(cur()) ? "On" : "Off",
                Change = x => set(key, read(cur()) ? "0" : null),
                Locked = () => needsEnhanced() ?? (lockWhy != null ? lockWhy() : null),
                Differs = () => !read(cur()),
                Sub = () => sub,
            }, key);
            Func<string> stdPlus = () => cur().Density < 1 ? "Not on Relaxed" : null;
            toggle4("Mines", So01Settings.KMines, c => c.Mines, "Anti-tank mines on roads, bouncing mines near objectives. Anti-tank soldiers on both sides lay more. Shoot a mine to clear it", null);
            toggle4("Road ambushes", So01Settings.KAmbush, c => c.Ambushes, "Enemies hidden beside a road open fire on passing vehicles. Standard adds 1, Brutal 2", stdPlus);
            toggle4("Hunter-killer team", So01Settings.KHunter, c => c.Hunters, "Stay in contact too long and veterans move on your last known position", stdPlus);
            toggle4("Counterattacks", So01Settings.KCounter, c => c.Counters, "Enemy reinforcements may retake a flag after you clear it or wipe out its garrison", null);
            toggle4("Mortar spotters", So01Settings.KSpotter, c => c.Spotters, "A garrison observer calls mortar fire on you while he can see you. Kill him to stop it", () => stdPlus() ?? (cur().Observers ? null : "Needs observers in garrisons"));
            toggle4("Exfil ambush", So01Settings.KExfil, c => c.ExfilAmbush, "Enemies hit the landing zone as the extraction helicopter comes in. The helicopter can't be shot down", stdPlus);
            // SO-08 (Nick 25 Dec): optional objective, own toggle.
            toggle4("Enemy convoy", So01Settings.KConvoy, c => c.Convoy, "Some missions have a cargo convoy circling the map. Destroy it for a reward. It never fails the mission", stdPlus);
            toggle4("Downed pilot", So01Settings.KPilot, c => c.Pilot, "Some missions have a pilot to rescue: get him up and bring him to a helicopter for a reward. It never fails the mission", stdPlus);
            toggle4("Radar sabotage", So01Settings.KRadar, c => c.Radar, "Some missions have a radar to destroy: enemy aircraft stay away and you get a strike. It never fails the mission", stdPlus);
            // SO-05 enemy drones (Nick 17 Dec, D8): own toggles, default On with Enhanced; each follows its density table.
            toggle4("Enemy bomb drones", So01Settings.KDroneBomb, c => c.DroneBomb, "Once alerted, the enemy sends a drone that hovers over you and drops grenades", stdPlus);
            toggle4("Enemy FPV drones", So01Settings.KDroneFpv, c => c.DroneFpv, "Explosive drones dive at you or your vehicle. Listen for the whine and shoot them", () => cur().Density < 2 ? "Brutal only" : null);
            // SO-06 support flares (Nick 25 Dec): the flare color tells what is coming. Red stays the game's own reaction.
            toggle4("Paratrooper flares (green)", So01Settings.KFlareParas, c => c.FlareParas, "A plane drops a squad near where you were last seen. Kill the soldier before he fires the flare to stop it", null);
            toggle4("Vehicle flares (yellow)", So01Settings.KFlareVehicles, c => c.FlareVehicles, "A crewed jeep or APC drives in from out of sight. Kill the soldier before he fires the flare to stop it", stdPlus);
            toggle4("Air support flares (purple)", So01Settings.KFlareAir, c => c.FlareAir, "An attack helicopter hunts you for a while, then leaves. Kill the soldier before he fires the flare to stop it", stdPlus);
            // SO-07 (Nick 25 Dec): what makes missions less predictable. Default Random / On with Enhanced.
            var styles = So07ThreatModel.Styles.Select(z => z.Label).ToArray();
            finish(new SettingDef
            {
                Label = "Enemy style",
                Choices = () => styles, ChoiceIndex = () => (int)cur().Style,
                Value = () => styles[(int)cur().Style],
                Change = z => { int v = Wrap((int)cur().Style + z, styles.Length); set(So01Settings.KStyle, v == 0 ? null : v.ToString(Inv)); },
                Locked = needsEnhanced,
                Differs = () => cur().Style != EnemyStyle.Random,
                Sub = () => So07ThreatModel.Of(cur().Style).Sub,
            }, So01Settings.KStyle);
            toggle4("Rising alert", So01Settings.KAlert, c => c.Alert, "Noise, finished objectives and time on the map bring a stronger response. Staying quiet calms it down", null);
            toggle4("Enemies search for you", So01Settings.KSearch, c => c.Search, "They go to where you were last seen and search there. Get out of sight and move to lose them", null);
            toggle4("Smarter soldiers", So01Settings.KTactics, c => c.Tactics, "They notice a fallen comrade, take cover, fall back when beaten and search in a line. Aim and numbers stay the same", null);
            toggle4("Attack dogs", So01Settings.KDogs, c => c.Dogs, "Some patrols and guards have a dog. After losing you, they may also send a team that tracks you. Water and vehicles break the trail", null);
            toggle4("Unreliable intel", So01Settings.KIntel, c => c.Intel, "HQ marks enemy outposts on the map, but some are missing or wrong. One objective may have extra guards", null);
            toggle4("Enemy officer", So01Settings.KOfficer, c => c.Officer, "An officer with a radio pack speeds up the enemy response. Kill him to slow it down", stdPlus);
            toggle4("Extraction can move", So01Settings.KExfilMoves, c => c.ExfilMoves, "If enemies hold the landing zone, the helicopter may send you to another one", null);
            finish(new SettingDef
            {
                Label = "Encounter seed", IsNumber = true,
                Value = () => cur().Seed == 0 ? "Random each match" : cur().Seed.ToString(Inv),
                Change = x => { int v = Mathf.Clamp(cur().Seed + x * Instance.Step(), 0, 999999); set(So01Settings.KSeed, v == 0 ? null : v.ToString(Inv)); },
                Locked = needsEnhanced,
                Differs = () => cur().Seed != 0,
                Sub = () => "Repeats our encounter choices only; the game's own mission stays random",
            }, So01Settings.KSeed);
            if (!enhancedOpen) for (int i = first; i < list.Count; i++) list[i].Hidden = true;
        }

        // SO-03 (Nick 16 Dec): vehicle drops picked per player, called in from the squad wheel with a smoke grenade.
        // Player 1 = you (the host in co-op), Player 2 = the co-op guest. Stored as "x:so03.*" fields of Spec Ops.
        static void DropDefs(MatchSettings s, MatchSettings bb, bool layered, GameModeInfo mode, List<SettingDef> list)
        {
            Func<string, string> own = key => s.FieldsMode == mode.name && s.Fields.TryGetValue(key, out var v) ? v : null;
            Func<string, string> get = key => own(key) ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(key, out var v) ? v : null);
            Action<string, string> set = (key, v) =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (string.IsNullOrEmpty(v)) s.Fields.Remove(key); else s.Fields[key] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            Func<So03Settings> cur = () =>
            {
                var d = new Dictionary<string, string>();
                foreach (var k in new[] { So03DropModel.KOn, So03DropModel.KP1, So03DropModel.KP2 }) { var v = get(k); if (v != null) d[k] = v; }
                return So03Settings.From(d);
            };
            Action<SettingDef, string> finish = (d, key) =>
            {
                d.More = true;
                d.Reset = () => set(key, null);
                d.IsOverridden = () => layered && own(key) != null;
                list.Add(d);
            };
            list.Add(new SettingDef { Label = "VEHICLE DROPS", Header = true, More = true });
            finish(new SettingDef
            {
                Label = "Vehicle drops", IsToggle = true,
                IsOn = () => cur().On, Value = () => cur().On ? "On" : "Off",
                Change = x => set(So03DropModel.KOn, cur().On ? null : "1"),
                Differs = () => cur().On,
                Sub = () => "Hold LB, pick a drop, throw the smoke: about 10 s later it comes down on parachutes (helicopters are flown in)",
            }, So03DropModel.KOn);
            Func<string> needsOn = () => cur().On ? null : "Turn Vehicle drops on first";
            Action<int> player = p =>
            {
                string key = p == 2 ? So03DropModel.KP2 : So03DropModel.KP1;
                finish(new SettingDef
                {
                    Label = p == 2 ? "Player 2 drops (co-op guest)" : "Player 1 drops (you / co-op host)",
                    RouteLabel = "Choose",
                    Value = () => So03Drops.Summary(cur().For(p)),
                    Activate = () => So03Drops.EditSlots(p, cur().For(p), v => set(key, v)),
                    Locked = needsOn,
                    Differs = () => cur().Count(p) > 0,
                    Sub = () => p == 2 ? "Used when a friend joins your co-op match" : "Up to " + So03DropModel.MaxSlots + " drops, each used once per mission",
                }, key);
            };
            player(1); player(2);
        }

        // FS-01b fire support: a budget per mission, Off by default (Nick 14 Dec).
        static void FireDefs(MatchSettings s, MatchSettings bb, bool layered, GameModeInfo mode, List<SettingDef> list)
        {
            Func<string, string> own = key => s.FieldsMode == mode.name && s.Fields.TryGetValue(key, out var v) ? v : null;
            Func<string, string> get = key => own(key) ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(key, out var v) ? v : null);
            Action<string, string> set = (key, v) =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (string.IsNullOrEmpty(v)) s.Fields.Remove(key); else s.Fields[key] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            Func<FireSettings> cur = () =>
            {
                var d = new Dictionary<string, string>();
                foreach (var k in FireSettings.Keys) { var v = get(k); if (v != null) d[k] = v; }
                return FireSettings.From(d);
            };
            Action<SettingDef, string> finish = (d, key) =>
            {
                d.More = true;
                d.Reset = () => set(key, null);
                d.IsOverridden = () => layered && own(key) != null;
                list.Add(d);
            };
            Func<string> coop = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : null;
            list.Add(new SettingDef { Label = "FIRE SUPPORT", Header = true, More = true });
            finish(new SettingDef
            {
                Label = "Fire support", IsToggle = true,
                IsOn = () => cur().On, Value = () => cur().On ? "On" : "Off",
                Change = x => set(FireSettings.KOn, cur().On ? null : "1"),
                Locked = coop,
                Differs = () => cur().On,
                Sub = () => "Called from the PDA, or raise binoculars and hold LB. Needs your radio operator",
            }, FireSettings.KOn);
            Func<string> needsOn = () => coop() ?? (cur().On ? null : "Turn Fire support on first");
            Action<FireKind, string> calls = (k, sub) => finish(new SettingDef
            {
                Label = FireSupportModel.Name(k), IsNumber = true,
                Value = () => cur().Calls[(int)k] + " per mission",
                Change = x =>
                {
                    int n = Mathf.Clamp(cur().Calls[(int)k] + x, 0, FireSettings.MaxCalls);
                    set(FireSettings.Key(k), n == FireSettings.Default(k) && get(FireSettings.Key(k)) == own(FireSettings.Key(k)) ? null : n.ToString(Inv));
                },
                Locked = () => needsOn() ?? (FireSupportModel.Spec(k).Mod && !FireSupport.ModThere ? FireSupportModel.NeedsMod : null),
                Differs = () => cur().Calls[(int)k] != FireSettings.Default(k),
                Sub = () => sub,
            }, FireSettings.Key(k));
            finish(new SettingDef
            {
                Label = "Calls in total", IsNumber = true,
                Value = () => cur().Limit + " per mission",
                Change = x =>
                {
                    int n = Mathf.Clamp(cur().Limit + x, 1, FireSettings.MaxLimit);
                    set(FireSettings.KMax, n == FireSettings.DefaultLimit && get(FireSettings.KMax) == own(FireSettings.KMax) ? null : n.ToString(Inv));
                },
                Locked = needsOn,
                Differs = () => cur().Limit != FireSettings.DefaultLimit,
                Sub = () => "Of all types together. The numbers below are the most of each type",
            }, FireSettings.KMax);
            foreach (FireGroup g in Enum.GetValues(typeof(FireGroup)))
                foreach (var k in FireSettings.Kinds)
                    if (FireSupportModel.Spec(k).Group == g) calls(k, FireSupportModel.Detail(k) + ". About " + FireSupportModel.Spec(k).Delay.ToString("0", Inv) + " seconds after the call");
        }

        // SO-05 (Nick 17 Dec, D3): your own drones, a number of charges per type per mission, launched from the squad
        // wheel (over you), the call-in wheel (binoculars up + LB: to the mark) or the tactical map. Native and Enhanced.
        static void DroneDefs(MatchSettings s, MatchSettings bb, bool layered, GameModeInfo mode, List<SettingDef> list)
        {
            Func<string, string> own = key => s.FieldsMode == mode.name && s.Fields.TryGetValue(key, out var v) ? v : null;
            Func<string, string> get = key => own(key) ?? (bb.FieldsMode == mode.name && bb.Fields.TryGetValue(key, out var v) ? v : null);
            Action<string, string> set = (key, v) =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (string.IsNullOrEmpty(v)) s.Fields.Remove(key); else s.Fields[key] = v;
                if (s.Fields.Count == 0) s.FieldsMode = null;
            };
            Func<So05Settings> cur = () =>
            {
                var d = new Dictionary<string, string>();
                foreach (var k in So05Settings.Keys) { var v = get(k); if (v != null) d[k] = v; }
                return So05Settings.From(d);
            };
            Action<SettingDef, string> finish = (d, key) =>
            {
                d.More = true;
                d.Reset = () => set(key, null);
                d.IsOverridden = () => layered && own(key) != null;
                list.Add(d);
            };
            Func<string> coop = () => CoopBridge.Present && CoopBridge.Active ? "Single player only for now" : null;
            list.Add(new SettingDef { Label = "DRONES", Header = true, More = true });
            finish(new SettingDef
            {
                Label = "Drones", IsToggle = true,
                IsOn = () => cur().On, Value = () => cur().On ? "On" : "Off",
                Change = x => set(So05Settings.KOn, cur().On ? null : "1"),
                Locked = coop,
                Differs = () => cur().On,
                Sub = () => "Hold LB to launch one over you, or raise binoculars and hold LB to send it to a spot. You fly it from its camera",
            }, So05Settings.KOn);
            Func<string> needsOn = () => coop() ?? (cur().On ? null : "Turn Drones on first");
            Action<string, string, DroneType, string> charges = (label, key, type, sub) => finish(new SettingDef
            {
                Label = label, IsNumber = true,
                Value = () => cur().For(type) + " per mission",
                Change = x => set(key, Mathf.Clamp(cur().For(type) + x, 0, So05Settings.MaxCharges) == So05Settings.DefaultCharges ? null : Mathf.Clamp(cur().For(type) + x, 0, So05Settings.MaxCharges).ToString(Inv)),
                Locked = needsOn,
                Differs = () => cur().For(type) != So05Settings.DefaultCharges,
                Sub = () => sub,
            }, key);
            finish(new SettingDef
            {
                Label = "Drone jammers", IsToggle = true,
                IsOn = () => cur().Jammers, Value = () => cur().Jammers ? "On" : "Off",
                Change = x => set(So05Settings.KJam, cur().Jammers ? "0" : null),
                Locked = needsOn,
                Differs = () => !cur().Jammers,
                Sub = () => "The enemy keeps drones away from some objectives until you destroy the jammer there. C4 is the quickest way",
            }, So05Settings.KJam);
            charges("Recon drones", So05Settings.KRecon, DroneType.Recon, "Tag enemies from the air. Keeps circling and tagging when you go back to your soldier");
            charges("Bomb drones", So05Settings.KBomb, DroneType.Bomb, So05DroneModel.BombsPerDrone + " bombs each, dropped where the marker shows");
            charges("FPV drones", So05Settings.KFpv, DroneType.Fpv, "Fast, one way, explodes on impact. Wrecks light vehicles, hurts armor");
        }

        static string FieldDefault(SortableConfigurationField f)
        {
            if (f is IntegerConfigurationField fi) return fi.value.ToString(Inv);
            if (f is FloatConfigurationField ff) return ff.value.ToString(Inv);
            if (f is RangeConfigurationField fr && fr.value != null) return fr.value.value.ToString(Inv);
            if (f is BoolConfigurationField fb) return fb.value ? "1" : "0";
            if (f is DropdownConfigurationField fd && fd.value != null) return fd.value.index.ToString(Inv);
            return null;
        }

        // Held direction speeds number changes up: 1, then 5, then 10 per step.
        int Step()
        {
            float now = Time.unscaledTime;
            heldSteps = now - lastChange < 0.2f ? heldSteps + 1 : 0;
            lastChange = now;
            return heldSteps > 18 ? 10 : heldSteps > 6 ? 5 : 1;
        }

        // ---------- actions ----------
        void RandomMap()
        {
            var maps = Lookup.Maps().ToList();
            if (maps.Count == 0) return;
            var m = maps[UnityEngine.Random.Range(0, maps.Count)];
            CurrentMap = m.sceneName;
            builder.Refresh(); RefreshActions();
            Toast.Show("Random: " + Lookup.MapName(m));
        }

        void SaveMatchPreset()
        {
            string suggest = Lookup.MapName(CurrentMap) + " " + (Current.Mode ?? "");
            RenameBox.Show("Name this match preset", suggest.Trim(), name =>
            {
                if (string.IsNullOrEmpty(name)) return;
                Current.Preset = PresetLabel() == "DEFAULT" ? null : PresetLabel();
                MatchPresets.Save(name, Current, CurrentMap);
                Toast.Show("Saved match preset " + name);
            });
        }

        void LoadMatchPreset()
        {
            var names = MatchPresets.Names();
            if (names.Count == 0) { Toast.Show("No match presets yet  ·  Match Presets > Save this match as a preset"); return; }
            var items = names.Select(n => new KeyValuePair<string, Action>(n, () =>
            {
                if (!MatchPresets.Load(n, out var s, out var map)) return;
                Current = s;
                if (map != null && Lookup.Map(map) != null) CurrentMap = map;
                if (!string.IsNullOrEmpty(s.Preset)) ApplyPreset(s.Preset, true);
                builder.Refresh(); RefreshActions();
                Toast.Show("Loaded " + n);
            })).ToList();
            items.Add(new KeyValuePair<string, Action>("Delete a preset...", () =>
                ActionMenu.Show("Delete which preset?", names.Select(n => new KeyValuePair<string, Action>(n, () => ConfirmDeletePreset(n))).ToList())));
            ActionMenu.Show("Load match preset", items);
        }

        static void ConfirmDeletePreset(string n)
        {
            ActionMenu.Show("Delete match preset \"" + n + "\"?", "The preset file is removed. This can't be undone.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Delete preset", () => { MatchPresets.Delete(n); Toast.Show("Deleted " + n); }),
            });
        }

        // Reset all match settings: confirmed, and only this standalone match (map and mode stay).
        void ResetAll()
        {
            ActionMenu.Show("Reset all match settings?", "Every setting of this standalone match goes back to its default. The map, game mode and rotation stay as they are.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Reset settings", () => { var m = Current.Mode; Current = new MatchSettings { Mode = m }; builder.Refresh(); RefreshActions(); Toast.Show("Match settings reset"); }),
            });
        }

        static void ClassicSetup()
        {
            classic = true;
            Kit.CloseAll();
            Toast.Show("Game's Instant Action screen  ·  MODERN SETUP returns");
        }

        // Start Match: the standalone draft only. Never touches the working rotation or saved lists.
        public static bool StartMatch()
        {
            var why = WorkspaceModel.MatchBlock(Facts());
            if (why != null) { Toast.Show(why, 3f); return false; }
            var map = Lookup.Map(CurrentMap);
            CurrentMap = map.sceneName;   // started, so chosen
            Current.Preset = PresetLabel() == "DEFAULT" ? null : PresetLabel();
            MissionRules.Ensure(Current, map);     // our own missions: the support they start with
            SaveLast();
            PushRecent(map.sceneName);
            MapLists.ReturnToRotation = false;
            var p = Current.Build(map);
            Plugin.Log.LogInfo("Match: " + Lookup.MapName(map) + " (" + (OwnMaps.Mode(map, Current.Mode) ?? "default mode") + ")");
            Blackout.Through("start match", () => { Kit.CloseAll(); GameManager.StartLevel(map, p); });
            return true;
        }

        public override bool OnPrimary() { StartMatch(); return true; }
        public override bool OnTab(int dir) { HubTab(this, dir); return true; }
        public static void LeaveHub()
        {
            Kit.CloseAll();
            if (MainMenu.instance != null) MainMenu.instance.GoBack();
        }

        public override bool OnDirection(Vector2 d) => builder.OnDirection(d);

        public override bool OnBack()
        {
            // v0.75.4: B inside a section goes back to its panel; from the panels, B leaves as before.
            if (builder.BackToCard()) return true;
            BackFromHub(this); return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (builder.OnInput(pad, focus)) return true;
            if (pad.Pressed(Btn.Back))
            {
                var items = new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Add to rotation (copy this match)", AddToRotation),
                    new KeyValuePair<string, Action>("Random map", RandomMap),
                    new KeyValuePair<string, Action>("Load a match preset", LoadMatchPreset),
                    new KeyValuePair<string, Action>("Save this match as a preset", SaveMatchPreset),
                    new KeyValuePair<string, Action>("Reset all match settings...", ResetAll),
                    new KeyValuePair<string, Action>("Edit teams and mutators (game screen)", ClassicSetup),
                };
                ActionMenu.Show("Match", items);
            }
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (!builder.Prompts(p, focus)) p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("View", "More"));
            p.Add(new KeyValuePair<string, string>("LT RT", "Section"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Workspaces"));
            p.Add(new KeyValuePair<string, string>("B", builder.InSection ? "Sections" : "Back"));
        }
        // ================= opening with Instant Action =================
        static bool classic;
        static bool wasActive;
        static InstantActionConfigMenu modernButtonFor;

        // Quick Play opens Instant Action only to start a match; don't show the hub over it.
        public static void SuppressAutoOpen() { classic = true; }

        public static void UpdateHub()
        {
            var ia = InstantActionConfigMenu.instance;
            bool active = ia != null && ia.isActiveAndEnabled;
            if (!active) { wasActive = false; classic = false; return; }
            if (!Enabled) return;
            EnsureModernButton(ia);
            // Open the hub when Instant Action appears (unless the player chose the game's screen).
            // ReopenTab set while Instant Action was already showing (a co-op guest: RavenM opened the page under the
            // CONNECTING screen) also opens the hub (COOP-02a).
            // UX-03b: with no explicit tab, a rotation run comes back to Rotation, a standalone match to Match.
            if ((!wasActive || ReopenTab != null) && !classic && !Kit.AnyOpen)
            {
                wasActive = true;
                var tab = ReopenTab ?? (CoopBridge.Active ? (KitScreen)LobbyScreen.Instance : MapLists.ReturnToRotation ? RotationScreen.Instance : Setup);
                ReopenTab = null;
                tab.Open();
            }
            wasActive = true;
        }

        static void EnsureModernButton(InstantActionConfigMenu ia)
        {
            var btn = MapLists.MenuButton;
            if (btn == null || modernButtonFor == ia) return;
            modernButtonFor = ia;
            var t = btn.GetComponentInChildren<Text>();
            if (t != null) t.text = "MODERN SETUP";
            var b = btn.GetComponent<Button>();
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => { classic = false; Instance.Open(); });
        }
    }

    // Quick Play: a main menu button that relaunches the last match.
    internal static class QuickPlay
    {
        static GameObject button;
        static Text sub;
        static bool pending; static float pendingAt;

        public static void Tick()
        {
            var menu = MainMenu.instance;
            if (menu == null || !MatchScreen.Enabled) { if (button != null) button.SetActive(false); return; }
            var container = menu.transform.Find("Menu Panel/Menu Container");
            if (container != null && button == null) Make(container);
            if (button != null)
            {
                bool show = container != null && container.gameObject.activeInHierarchy && MatchScreen.HasLast && !Kit.AnyOpen && !Frontend.Enabled;
                if (button.activeSelf != show) button.SetActive(show);
                if (show) PlaceQuickPlay();
                if (show && sub != null && Time.frameCount % 60 == 0) sub.text = MatchScreen.LastSummary();
            }
            // After opening Instant Action (so presets and defaults are loaded), start the remembered match.
            if (pending)
            {
                var ia = InstantActionConfigMenu.instance;
                if (Time.unscaledTime > pendingAt + 10f) pending = false;
                else if (ia != null && ia.isActiveAndEnabled && Time.unscaledTime > pendingAt + 0.5f)
                {
                    pending = false;
                    MatchScreen.EnsureLoaded();
                    MatchScreen.StartMatch();
                }
            }
        }

        static void Make(Transform container)
        {
            var play = container.Find("Play Button") as RectTransform;
            var crt = container as RectTransform;
            if (play == null || crt == null) return;
            button = new GameObject("RF Quick Play", typeof(RectTransform));
            button.layer = container.gameObject.layer;
            button.transform.SetParent(container.parent, false);
            var rt = (RectTransform)button.transform;
            // Fixed size, placed just above the menu buttons. Anchored to a point in the parent so the
            // container's own (stretching) anchors can't blow it up.
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0f);
            float w = (play.rect.width > 10f ? play.rect.width : 437f);
            rt.sizeDelta = new Vector2(w, 92f);
            PlaceQuickPlay();
            var b = Kit.MakeCard(button, Kit.Accent);
            b.onClick.AddListener(Go);
            Kit.Label(button.transform, "QUICK PLAY", TS.Heading, FontStyle.Bold, Theme.OnAccent, TextAnchor.LowerCenter, new Vector2(0, 0.45f), Vector2.one, Vector2.zero, new Vector2(0, -8));
            sub = Kit.Label(button.transform, MatchScreen.LastSummary(), TS.SectionLabel, FontStyle.Bold, Theme.OnAccent, TextAnchor.UpperCenter, Vector2.zero, new Vector2(1, 0.45f), new Vector2(10, 6), new Vector2(-10, 0));
        }

        // Above the top-most active button of the main menu container, in the parent's space.
        static void PlaceQuickPlay()
        {
            var menu = MainMenu.instance;
            var container = menu != null ? menu.transform.Find("Menu Panel/Menu Container") as RectTransform : null;
            if (container == null || button == null) return;
            var parent = (RectTransform)button.transform.parent;
            float top = float.MinValue, cx = 0f;
            var corners = new Vector3[4];
            foreach (RectTransform c in container)
            {
                if (!c.gameObject.activeInHierarchy) continue;
                c.GetWorldCorners(corners);
                var tl = parent.InverseTransformPoint(corners[1]);
                var br = parent.InverseTransformPoint(corners[3]);
                if (tl.y > top) { top = tl.y; cx = (tl.x + br.x) / 2f; }
            }
            if (top == float.MinValue) return;
            var rt = (RectTransform)button.transform;
            // Parent-local point -> anchoredPosition relative to the parent's centre.
            var centre = parent.rect.center;
            rt.anchoredPosition = new Vector2(cx - centre.x, top - centre.y + 16f);
        }

        internal static void Go()
        {
            var menu = MainMenu.instance;
            if (menu == null) return;
            pending = true; pendingAt = Time.unscaledTime;
            MatchScreen.SuppressAutoOpen();
            menu.OpenPageIndex(3);
        }
    }
}
