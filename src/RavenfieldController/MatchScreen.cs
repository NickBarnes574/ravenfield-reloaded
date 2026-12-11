// Match tab of the Instant Action hub (v0.26): replaces the game's Instant Action form.
// Left: the map card (A opens the map browser) and recently played maps. Right: one settings list with
// common settings, the Armies & mutators preset and the selected mode's own settings, all changed in
// place with left/right. Settings are remembered between sessions (BepInEx/Reloaded/last-match.txt),
// Map Lists inherit them, and Quick Play on the main menu relaunches the last match.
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
        public static string CurrentMap;
        static bool loaded;
        static string File => Path.Combine(Reloaded.Folder, "last-match.txt");

        public static void Bind(ConfigFile c)
        {
            modern = c.Bind("Interface", "ModernMatchSetup", true, "Instant Action opens the rebuilt match setup (Match with the match queue, Armies & Mutators). Off keeps the game's own Instant Action screen.");
            favorites = c.Bind("Game", "FavoriteMaps", "", "Favorite maps (scene names separated by |). Toggle with R3 or right-click in the map browser.");
            recent = c.Bind("Game", "RecentMaps", "", "Recently played maps, newest first.");
            MapGrid.Bind(c); ModsView.Bind(c);
            ArmiesScreen.Bind(c);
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
                var m = fSelectedMap?.GetValue(ia) as MapEntryData;
                CurrentMap = m != null ? m.sceneName : Lookup.Maps().Select(x => x.sceneName).FirstOrDefault();
            }
            // The remembered Armies & mutators preset.
            if (!string.IsNullOrEmpty(Current.Preset)) ApplyPreset(Current.Preset, false);
        }

        public static void SaveLast()
        {
            try
            {
                Directory.CreateDirectory(Reloaded.Folder);
                var lines = new List<string> { "# Ravenfield: Reloaded last match", "map=" + CurrentMap };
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
        // Milestone 01 (FE-03, v0.68.2, mock 02/03): three columns, BATTLEFIELD | MATCH SETTINGS | MATCH QUEUE.
        // The draft (Current/CurrentMap) and the working queue are separate: START MATCH plays the draft only,
        // START QUEUE (N) plays exactly the queue.
        internal static readonly WorkingQueue Queue = new WorkingQueue();
        Image mapPic;
        Text mapName, midCaption;
        GameObject mapCard, addToQueue, editBanner;
        KitList rows;
        SettingsPanel panel;
        QueueColumn queueCol;
        Button startBtn, saveBtn, cancelBtn;
        List<SettingDef> defs => panel.Defs;
        int heldSteps; float lastChange;

        // Column split as the mock (~32 / 35 / 33 %), with ColumnGap gutters.
        const float ColA = 0.32f, ColB = 0.67f;

        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            float g = Tokens.Metrics.ColumnGap / 2f;
            var leftCol = Kit.Child("Battlefield", Body);
            Kit.Fill(leftCol, new Vector2(0, 0), new Vector2(ColA, 1), Vector2.zero, new Vector2(-g, 0));
            var leftCaption = Kit.Label(leftCol.transform, "BATTLEFIELD", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            mapCard = Kit.Child("RF Map Card", leftCol.transform);
            Kit.Fill(mapCard, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, new Vector2(0, -40));
            var b = Kit.MakeCard(mapCard, Theme.Interactive);
            b.onClick.AddListener(ChooseMap);
            mapCard.AddComponent<KitRightClick>().action = () => { ToggleFavorite(CurrentMap); RefreshMap(); };   // = R3
            // Tall cover-cropped art (EnvelopeParent), no metadata block (mock 02).
            mapPic = Kit.Picture(mapCard.transform, new Vector2(6, 6), new Vector2(-6, -6), Vector2.zero, Vector2.one);
            var strip = Kit.Child("Strip", mapCard.transform);
            Kit.Fill(strip, new Vector2(0, 0), new Vector2(1, 0), new Vector2(6, 6), new Vector2(-6, 118));
            Kit.Img(strip, Theme.Surface, false);
            mapName = Kit.Label(strip.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(24, 0), new Vector2(-16, -6));
            mapName.horizontalOverflow = HorizontalWrapMode.Wrap; mapName.resizeTextForBestFit = true; mapName.resizeTextMinSize = TS.ItemTitle; mapName.resizeTextMaxSize = TS.Heading;
            var hint = Kit.Child("Hint", strip.transform);
            Kit.Fill(hint, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(20, 6), new Vector2(-16, -4));
            var hl = hint.AddComponent<HorizontalLayoutGroup>(); hl.childAlignment = TextAnchor.MiddleLeft; hl.spacing = 16; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            Kit.Prompt((RectTransform)hint.transform, "A", "Change map", UiInput.UsingPad);
            Kit.Prompt((RectTransform)hint.transform, "R3", "Favorite", UiInput.UsingPad);

            var midCol = Kit.Child("Settings", Body);
            Kit.Fill(midCol, new Vector2(ColA, 0), new Vector2(ColB, 1), new Vector2(g, 0), new Vector2(-g, 0));
            // EDITING MATCH N: a confirmed-selection (green) band, not Accent (Nick 9 Dec pick).
            editBanner = Kit.Child("RF Editing", midCol.transform);
            Kit.Fill(editBanner, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), Vector2.zero);
            Kit.Img(editBanner, Theme.SelectedSurface, false);
            midCaption = Kit.Label(midCol.transform, "MATCH SETTINGS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -34), new Vector2(-12, 0));
            panel = new SettingsPanel(midCol.transform);
            rows = panel.Rows;
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(0, 64 + Tokens.Metrics.CardGap), new Vector2(0, -40));
            addToQueue = Kit.Child("RF Add To Queue", midCol.transform);
            Kit.Fill(addToQueue, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 64));
            Kit.MakeCard(addToQueue, Theme.Interactive).onClick.AddListener(() => queueCol.AddDraft(CurrentMap, Current));
            Kit.Label(addToQueue.transform, "+  ADD TO QUEUE", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var rightCol = Kit.Child("Queue", Body);
            Kit.Fill(rightCol, new Vector2(ColB, 0), new Vector2(1, 1), new Vector2(g, 0), Vector2.zero);
            queueCol = new QueueColumn(this, rightCol.transform, RefreshActions);

            cancelBtn = Kit.Button(ActionRow, "CANCEL", Kit.Style.Secondary, () => Finish(false), 220);
            saveBtn = Kit.Button(ActionRow, "SAVE CHANGES", Kit.Style.Primary, () => Finish(true), 280);
            // One START (Nick 9 Dec, v0.68.6): plays the queue when it has matches ("START (N)"), else the match set up here.
            startBtn = Kit.Button(ActionRow, "START", Kit.Style.Primary, () => Start(), 280);

            // UX-01 Match pilot (Nick 11 Dec): three navigation regions, LT/RT (Q/E) cycle them. The footer's
            // START / SAVE / CANCEL belong to the Queue region, so down from the queue still reaches them.
            regions = new[] { Region(leftCol, "BATTLEFIELD", leftCaption), Region(midCol, "MATCH SETTINGS", midCaption), Region(rightCol, "QUEUE", queueCol.Caption) };
            regions[2].Also.Add(ActionRow);
            panel.Direct = true;   // UX-01: A toggles, left/right step (no edit mode)

            // v0.75.4 (Nick 11 Dec, after trying 0.75.3): the three sections are visible cards. The D-pad moves between
            // the cards, A enters one, B steps back out to its card; LT/RT still jump straight into the next section.
            var sections = Kit.Child("Sections", Body).AddComponent<NavRegion>();
            sections.Title = "SECTIONS";
            cards = new GameObject[regions.Length];
            for (int i = 0; i < regions.Length; i++) cards[i] = SectionCard(regions[i], sections, i);
        }

        GameObject[] cards;
        GameObject[] activeRings;

        // A Surface card behind the section (it extends 8 px past the column, inside the 24 px column gap), and the
        // card-level focus target. Clicking its empty area enters the section too.
        GameObject SectionCard(NavRegion r, NavRegion sections, int i)
        {
            var go = Kit.Child("RF Section " + r.Title, r.transform);
            go.transform.SetAsFirstSibling();   // behind the section's own content
            Kit.Fill(go, Vector2.zero, Vector2.one, new Vector2(-8, -8), new Vector2(8, 8));   // technically necessary: half the column gap
            var b = Kit.MakeCard(go, Theme.Surface);
            b.onClick.AddListener(() => EnterSection(i));
            var link = go.AddComponent<NavRegionLink>(); link.Region = sections; link.BehindContent = true;
            // While the highlight is inside this section: a neutral outline (Kit.CurrentMark), so "which section am
            // I in" is visible without the orange focus ring.
            var ring = Kit.Child("Active", go.transform);
            Kit.Fill(ring, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var ri = ring.AddComponent<Image>(); ri.sprite = Kit.RingFor(go, 2f); ri.type = Image.Type.Sliced; ri.color = Kit.CurrentMark; ri.raycastTarget = false;
            if (activeRings == null) activeRings = new GameObject[3];
            activeRings[i] = ring;
            ring.SetActive(false);
            return go;
        }

        void EnterSection(int i) { if (i >= 0 && i < regions.Length) MenuNav.FocusRegion(regions[i]); }
        int SectionOfCard(GameObject f) => cards == null ? -1 : Array.IndexOf(cards, f);
        int SectionOfFocus(GameObject f) { int c = SectionOfCard(f); return c >= 0 ? c : Array.IndexOf(regions, MenuNav.RegionOf(f)); }
        bool OnCards => SectionOfCard(MenuNav.CurrentFocus) >= 0;

        NavRegion[] regions;
        static string Title(Button b) { var t = b.GetComponentInChildren<Text>(); string s = t != null ? t.text : "Start"; return s.Length > 1 ? s.Substring(0, 1) + s.Substring(1).ToLowerInvariant() : s; }

        static NavRegion Region(GameObject col, string title, Text caption)
        {
            var r = col.AddComponent<NavRegion>();
            r.Title = title; r.Caption = caption;
            return r;
        }

        // LT/RT: the previous/next region, landing where its highlight was last.
        void CycleRegion(int dir)
        {
            int cur = SectionOfFocus(MenuNav.CurrentFocus);
            int next = InteractionModel.CycleRegion(cur, regions.Length, dir);
            if (next >= 0) MenuNav.FocusRegion(regions[next]);
        }

        // The active region's caption at full strength (the others stay secondary), so the shortcut has a visible target.
        void PaintRegions()
        {
            if (regions == null) return;
            var on = MenuNav.CurrentRegion;
            for (int i = 0; i < regions.Length; i++)
            {
                var r = regions[i];
                if (r != null && r.Caption != null) r.Caption.color = r == on || (cards != null && MenuNav.CurrentFocus == cards[i]) ? Theme.TextPrimary : Theme.TextSecondary;
                if (activeRings != null && activeRings[i] != null && activeRings[i].activeSelf != (r == on)) activeRings[i].SetActive(r == on);
            }
        }

        // ---------- editing a queued match or the queue defaults in place (FE-05, v0.68.3, mock 04/05) ----------
        // The edit borrows Current/CurrentMap, so the Battlefield and Match Settings columns (and every picker and
        // preset action) work on it unchanged; the draft waits in the stash and comes back on Save or Cancel.
        static QueueEdit editing;
        static MatchSettings draftStash;
        static string draftMapStash;
        internal static bool Editing => editing != null;
        internal static int EditingId => editing != null ? editing.Id : -1;
        internal static MatchSettings Draft => editing != null ? draftStash : Current;

        string EditLabel => editing == null ? "" : editing.IsDefaults ? "the queue defaults" : "match " + (Queue.IndexOf(editing.Id) + 1);

        internal void BeginEdit(int id)
        {
            if (editing != null && editing.Id == id) { rows.Focus(FirstRow()); return; }
            EndEdit(false);
            var ed = Queue.BeginEdit(id);
            if (ed == null) return;
            editing = ed; draftStash = Current; draftMapStash = CurrentMap;
            Current = ed.Settings.Clone();
            if (!ed.IsDefaults) CurrentMap = ed.Map;
            RefreshAll();
            rows.Focus(FirstRow());
        }

        int FirstRow() { for (int i = 0; i < defs.Count; i++) if (!defs[i].Header) return i; return 0; }

        static void EndEdit(bool save)
        {
            if (editing == null) return;
            if (save) { editing.Settings = Current; if (!editing.IsDefaults) editing.Map = CurrentMap; Queue.Commit(editing); }
            Current = draftStash; CurrentMap = draftMapStash;
            editing = null; draftStash = null; draftMapStash = null;
        }

        bool EditChanged()
        {
            if (editing == null) return false;
            return Queue.EditChanged(new QueueEdit { Id = editing.Id, Map = editing.IsDefaults ? null : CurrentMap, Settings = Current });
        }

        void Finish(bool save)
        {
            if (editing == null) return;
            int id = editing.Id; string label = EditLabel;
            bool changed = save && EditChanged();
            EndEdit(save);
            RefreshAll();
            if (changed) Toast.Show("Saved changes to " + label);
            if (id != 0) queueCol.FocusId(id); else MenuNav.RequestFocus(queueCol.SettingsCard);
        }

        // Leave guard: anything that would end the edit asks first when it changed something.
        internal void Guard(Action then)
        {
            if (editing == null) { then?.Invoke(); return; }
            if (!EditChanged()) { Finish(false); then?.Invoke(); return; }
            ActionMenu.Show("Save changes to " + EditLabel + "?", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Save changes", () => { Finish(true); then?.Invoke(); }),
                new KeyValuePair<string, Action>("Discard changes", () => { Finish(false); then?.Invoke(); }),
                new KeyValuePair<string, Action>("Keep editing", null),
            });
        }

        void RefreshAll()
        {
            RefreshMap(); Rebuild(); queueCol.Refresh(); RefreshActions();
        }

        void UpdateEditUi()
        {
            bool ed = editing != null;
            editBanner.SetActive(ed);
            midCaption.text = !ed ? "MATCH SETTINGS" : editing.IsDefaults ? "EDITING QUEUE DEFAULTS" : "EDITING MATCH " + (Queue.IndexOf(editing.Id) + 1);
            midCaption.color = ed ? Theme.TextPrimary : Theme.TextSecondary;
            addToQueue.SetActive(!ed);
            var rrt = (RectTransform)rows.Rect;
            rrt.offsetMin = new Vector2(0, ed ? 0 : 64 + Tokens.Metrics.CardGap);
            SubText.text = !ed ? "Set up a match and play it, or queue several. START plays the queue when it has matches."
                : editing.IsDefaults ? "Settings that ADD MAPS gives new matches. Matches already queued keep theirs."
                : "Changes apply to this queued match only.";
        }

        void RefreshActions()
        {
            bool q = !Queue.Empty, ed = editing != null;
            UpdateEditUi();
            saveBtn.gameObject.SetActive(ed); cancelBtn.gameObject.SetActive(ed);
            startBtn.gameObject.SetActive(!ed);
            startBtn.GetComponentInChildren<Text>().text = q ? "START (" + Queue.Count + ")" : "START";
            UpdatePrompts();
        }

        static void Start() { if (!Queue.Empty) StartQueue(); else StartMatch(); }
        internal static void StartFromHub() => Start();

        // COOP-02a: in a co-op session only the host launches, and only with a ready guest (brief section 4).
        static bool CoopBlocks()
        {
            var why = CoopBridge.LaunchBlock;
            if (why == null) return false;
            Toast.Show(why, 3f);
            return true;
        }

        public static bool StartQueue()
        {
            if (CoopBlocks()) return false;
            EndEdit(false);
            if (Queue.Empty) { Toast.Show("The queue is empty"); return false; }
            if (Queue.Playable(sc => Lookup.Map(sc) != null) == 0) { Toast.Show("None of the queued maps are installed"); return false; }
            Current.Preset = PresetLabel() == "DEFAULT" ? null : PresetLabel();
            SaveLast();
            MapLists.Start(Queue.ToRun("Queue"));
            return true;
        }

        // ---------- the Instant Action hub: MATCH / MAP LISTS / ARMIES & MUTATORS ----------
        // COOP-02a: during a co-op session the hub gains CO-OP between MATCH and ARMIES (brief section 3); never in solo.
        // Nick 11 Dec: only the host changes match settings, so a guest's hub is the CO-OP tab alone (the host's
        // match shows there read-only).
        static KitScreen[] Hub => !CoopBridge.Active ? new KitScreen[] { Instance, ArmiesScreen.Instance }
            : CoopBridge.IsHost ? new KitScreen[] { LobbyScreen.Instance, Instance, ArmiesScreen.Instance } : new KitScreen[] { LobbyScreen.Instance };
        // Nick 11 Dec: host tabs LOBBY | MATCH SETTINGS | ARMIES & MUTATORS; a guest has one screen, so no tab row.
        static string[] HubNames => !CoopBridge.Active ? new[] { "MATCH SETTINGS", "ARMIES & MUTATORS" }
            : CoopBridge.IsHost ? new[] { "LOBBY", "MATCH SETTINGS", "ARMIES & MUTATORS" } : new[] { "LOBBY" };

        // B on MATCH / ARMIES: in a session it goes to the CO-OP tab (which offers close/leave); solo leaves the hub.
        internal static void BackFromHub(KitScreen self)
        {
            if (CoopBridge.Active) { Kit.Swap(self, LobbyScreen.Instance); return; }
            LeaveHub();
        }
        internal static KitScreen ReopenTab;   // shown when Instant Action comes back (e.g. after the game's team editor)

        public static void BuildHubTabs(RectTransform row, KitScreen self)
        {
            Kit.Clear(row);
            var hub = Hub; var names = HubNames;
            if (hub.Length < 2) return;   // a co-op guest: one screen, no tabs
            Kit.Glyph(row, "LB");
            for (int i = 0; i < hub.Length; i++)
            {
                var target = hub[i];
                Kit.Tab(row, names[i], target == self, target == self ? (Action)null : () => Kit.Swap(self, target));
            }
            Kit.Glyph(row, "RB");
        }

        public static void HubTab(KitScreen self, int dir)
        {
            var hub = Hub;
            int i = Array.IndexOf(hub, self);
            if (i < 0) i = 0;
            Kit.Swap(self, hub[Wrap(i + dir, hub.Length)]);
        }

        public override void OnShown()
        {
            EnsureLoaded();
            if (PendingMap != null) { if (Lookup.Map(PendingMap) != null) CurrentMap = PendingMap; PendingMap = null; }
            BuildHubTabs(TabRow, this);
            RefreshMap();
            Rebuild();
            queueCol.Refresh();
            RefreshActions();
            if (editing != null) rows.Focus(FirstRow()); else MenuNav.RequestFocus(cards != null ? cards[0] : mapCard);   // v0.75.4: start on the BATTLEFIELD card
        }

        public override void OnHidden() { queueCol.ClearThumbs(); }
        public override void Tick() { queueCol.Tick(); PaintRegions(); }

        void RefreshMap()
        {
            var m = Lookup.Map(CurrentMap);
            try { Kit.SetPicture(mapPic, m != null ? m.GetOrLoadImage() : null); } catch { Kit.SetPicture(mapPic, null); }
            mapName.text = editing != null && editing.IsDefaults ? "QUEUE DEFAULTS"
                : (m != null ? Lookup.MapName(m) : "Choose a map").ToUpperInvariant() + (m != null && Favorites.Contains(m.sceneName) ? "  ★" : "");
        }

        // ---------- rows ----------
        SettingDef DefOf(GameObject go) => panel.DefOf(go);

        void Rebuild()
        {
            panel.Set(MakeDefs(Current, () => Lookup.Map(CurrentMap), () => { rows.Refresh(); }, () => Rebuild(), "Match"));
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
            var mode = Lookup.Mode(s.Mode ?? bb.Mode) ?? GameManager.GetDefaultGameMode();
            var cfg = mode.configuration;
            bool scripted = map() != null && map().metaData.hasBuiltInGameMode;

            list.Add(new SettingDef
            {
                Label = "Game mode",
                RouteLabel = "Choose mode",
                Value = () => scripted ? "Map's own mode" : mode.name,
                IsOverridden = () => layered && s.Mode != null && !scripted,
                Activate = scripted ? (Action)(() => Toast.Show("This map uses its own game mode")) : () => ModePicker.Show("For: " + context, mode.name, m =>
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
                    Value = () => { int t = cur(); return t < 0 ? "Spectate" : GameManager.instance.GetTeamName(t); },
                    IsOverridden = () => layered && s.Team.HasValue,
                    Change = d => { int t = cur(); int idx = t < 0 ? 2 : t; idx = Wrap(idx + d, 3); s.Team = idx == 2 ? -1 : idx; },
                    Reset = () => s.Team = null,
                });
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
                        Label = "Bots: " + GameManager.instance.GetTeamName(tm),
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
                list.Add(new SettingDef { Label = "Respawn time", IsNumber = true, Value = () => cur() + " s", IsOverridden = () => layered && s.Respawn.HasValue, Change = d => s.Respawn = Mathf.Clamp(cur() + d * Instance.Step(), 1, 120), Reset = () => s.Respawn = null });
            }
            bool haunted = mode.name.Equals("haunted", StringComparison.InvariantCultureIgnoreCase);
            {
                Func<bool> cur = () => s.Night ?? bb.Night ?? false;
                list.Add(new SettingDef { Label = "Time of day", Value = () => haunted ? "Night (always)" : cur() ? "Night" : "Day", IsOverridden = () => layered && s.Night.HasValue && !haunted, Change = haunted ? (Action<int>)null : d => s.Night = !cur(), Reset = () => s.Night = null });
            }
            if (mode.canConfigureFlags)
            {
                Func<bool> cur = () => s.Flags ?? bb.Flags ?? false;
                list.Add(new SettingDef { Label = "Configure flags", IsToggle = true, IsOn = cur, Value = () => cur() ? "On" : "Off", IsOverridden = () => layered && s.Flags.HasValue, Change = d => s.Flags = !cur(), Reset = () => s.Flags = null });
            }
            // Armies & mutators: its own tab (Nick 9 Dec, v0.68.6), not a row here.

            // The mode's own settings.
            if (cfg != null && !scripted)
            {
                var fields = new List<SortableConfigurationField>();
                Action<IEnumerable<SortableConfigurationField>> add = fs => { if (fs != null) foreach (var f in fs) if (f != null && !string.IsNullOrEmpty(f.displayName)) fields.Add(f); };
                add(cfg.integers); add(cfg.floats); add(cfg.ranges); add(cfg.bools); add(cfg.dropdowns);
                fields = fields.OrderBy(f => f.orderPriority).ToList();
                if (fields.Count > 0) list.Add(new SettingDef { Label = mode.name.ToUpperInvariant() + " SETTINGS", Header = true });
                foreach (var f in fields) { var d = FieldDef(s, bb, layered, mode, f); if (d != null) list.Add(d); }
            }
            return list;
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
            string kk = k;
            d.Reset = () => set(kk, null);
            d.IsOverridden = () => layered && own(kk) != null;
            return d;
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
        void ChooseMap()
        {
            if (editing != null && editing.IsDefaults) { Toast.Show("The queue defaults have no map"); return; }
            MapBrowser.Show("CHOOSE MAP", editing != null ? "For: " + EditLabel + " in the queue  ·  replaces only its map" : "For: Standalone match", false, maps =>
            {
                if (maps.Count == 0) return;
                CurrentMap = maps[0].sceneName;
                RefreshMap(); Rebuild();
                MenuNav.RequestFocus(mapCard);
            }, CurrentMap, () => MenuNav.RequestFocus(mapCard), editing != null ? "REPLACE MAP" : "SELECT MAP");
        }

        void RandomMap()
        {
            var maps = Lookup.Maps().ToList();
            if (maps.Count == 0) return;
            var m = maps[UnityEngine.Random.Range(0, maps.Count)];
            CurrentMap = m.sceneName;
            RefreshMap(); Rebuild();
            MenuNav.RequestFocus(mapCard);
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
            if (names.Count == 0) { Toast.Show("No match presets yet  ·  View > Save as match preset"); return; }
            var items = names.Select(n => new KeyValuePair<string, Action>(n, () =>
            {
                if (!MatchPresets.Load(n, out var s, out var map)) return;
                Current = s;
                if (map != null && Lookup.Map(map) != null) CurrentMap = map;
                if (!string.IsNullOrEmpty(s.Preset)) ApplyPreset(s.Preset, true);
                RefreshMap(); Rebuild();
                Toast.Show("Loaded " + n);
            })).ToList();
            items.Add(new KeyValuePair<string, Action>("Delete a preset...", () =>
                ActionMenu.Show("Delete which preset?", names.Select(n => new KeyValuePair<string, Action>(n, () => { MatchPresets.Delete(n); Toast.Show("Deleted " + n); })).ToList())));
            ActionMenu.Show("Load match preset", items);
        }

        static void ClassicSetup()
        {
            classic = true;
            Kit.CloseAll();
            Toast.Show("Game's Instant Action screen  ·  MODERN SETUP returns");
        }

        public static bool StartMatch()
        {
            if (CoopBlocks()) return false;
            if (editing != null) { var keep = CurrentMap; EndEdit(false); CurrentMap = keep; }   // a start from elsewhere (Quick Play) ends an edit
            var map = Lookup.Map(CurrentMap);
            if (map == null) { Toast.Show("Choose a map first"); return false; }
            Current.Preset = PresetLabel() == "DEFAULT" ? null : PresetLabel();
            SaveLast();
            PushRecent(map.sceneName);
            Kit.CloseAll();
            Plugin.Log.LogInfo("Match: " + Lookup.MapName(map) + " (" + (Current.Mode ?? "default mode") + ")");
            GameManager.StartLevel(map, Current.Build(map));
            return true;
        }

        public override bool OnPrimary() { if (editing != null) Finish(true); else Start(); return true; }
        public override bool OnTab(int dir) { Guard(() => HubTab(this, dir)); return true; }
        public static void LeaveHub()
        {
            Kit.CloseAll();
            if (MainMenu.instance != null) MainMenu.instance.GoBack();
        }

        // Value rows go through the shared panel (v0.63.3): with the pad, A starts editing first (Nick, 8 Dec).
        public override bool OnDirection(Vector2 d) => queueCol.OnDirection(d) || panel.Direction(MenuNav.CurrentFocus, d);

        public override bool OnBack()
        {
            if (queueCol.Moving) { queueCol.Drop(); return true; }
            // v0.75.4: B inside a section goes back to its card; from the cards, B leaves as before.
            int sec = Array.IndexOf(regions, MenuNav.CurrentRegion);
            if (sec >= 0 && cards != null) { MenuNav.RequestFocus(cards[sec]); return true; }
            if (editing != null) { Guard(null); return true; }
            BackFromHub(this); return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            int rs = UiInput.RegionStep(pad);
            if (rs != 0 && !queueCol.Moving) { CycleRegion(rs); return true; }
            if (queueCol.OnInput(pad, focus)) return true;
            var def = DefOf(focus);
            if (def != null && pad.Pressed(Btn.X) && def.Reset != null) { def.Reset(); rows.Refresh(); Toast.Show(def.Label + " reset"); }
            if (focus == mapCard && pad.Pressed(Btn.RStick)) { ToggleFavorite(CurrentMap); RefreshMap(); }
            if (pad.Pressed(Btn.Back))
            {
                var items = new List<KeyValuePair<string, Action>>();
                if (editing == null) items.Add(new KeyValuePair<string, Action>("Add to queue", () => queueCol.AddDraft(CurrentMap, Current)));
                if (editing == null || !editing.IsDefaults) items.Add(new KeyValuePair<string, Action>("Random map", RandomMap));
                items.Add(new KeyValuePair<string, Action>("Save as match preset", SaveMatchPreset));
                items.Add(new KeyValuePair<string, Action>("Load match preset", LoadMatchPreset));
                items.Add(new KeyValuePair<string, Action>("Reset all settings", () => { var m = Current.Mode; Current = new MatchSettings { Mode = m }; Rebuild(); }));
                items.Add(new KeyValuePair<string, Action>("Edit teams and mutators (game screen)", () => Guard(ClassicSetup)));
                ActionMenu.Show(editing != null ? "Editing " + EditLabel : "Match", items);
            }
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (queueCol.Prompts(p, focus))
            {
                if (!queueCol.Moving) { p.Add(new KeyValuePair<string, string>("LT RT", "Section")); p.Add(new KeyValuePair<string, string>("LB RB", "Tabs")); p.Add(new KeyValuePair<string, string>("B", "Sections")); }
                return;
            }
            if (SectionOfCard(focus) >= 0)
            {
                p.Add(new KeyValuePair<string, string>("A", "Open"));
                p.Add(new KeyValuePair<string, string>("View", "More"));
                p.Add(new KeyValuePair<string, string>("LT RT", "Section"));
                p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
                p.Add(new KeyValuePair<string, string>("Start", startBtn != null && startBtn.gameObject.activeSelf ? Title(startBtn) : "Save"));
                p.Add(new KeyValuePair<string, string>("B", editing != null ? "Cancel" : "Back"));
                return;
            }
            var def = DefOf(focus);
            if (focus == mapCard) { p.Add(new KeyValuePair<string, string>("A", "Change map")); p.Add(new KeyValuePair<string, string>("R3", "Favorite")); }
            else if (def != null)
            {
                panel.AddPrompts(p, def);   // UX-01: only the actions this row has
                if (def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset"));
            }
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("View", "More"));
            p.Add(new KeyValuePair<string, string>("LT RT", "Section"));   // UX-01 pilot (replaces the old Y map/settings hop)
            p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            p.Add(new KeyValuePair<string, string>("B", "Sections"));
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
            if ((!wasActive || ReopenTab != null) && !classic && !Kit.AnyOpen) { wasActive = true; (ReopenTab ?? (CoopBridge.Active ? (KitScreen)LobbyScreen.Instance : Instance)).Open(); ReopenTab = null; }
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
