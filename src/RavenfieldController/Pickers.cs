// Reusable pickers for the rebuilt menus: action menu, game mode browser, map browser and a rename box.
// Each is a KitScreen pushed on the stack; picking calls back and closes, and focus returns to the
// element that opened it.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    // ---------- action menu (View button / right-click) ----------
    internal class ActionMenu : KitScreen
    {
        public static readonly ActionMenu Instance = new ActionMenu();
        protected override bool Modal => true;
        protected override bool CoversFooter => true;
        Text title, body;
        RectTransform list;
        RectTransform panel;

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            panel = (RectTransform)p.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f); panel.pivot = new Vector2(0.5f, 0.5f);
            KitHousing.Round(p);
            var vl = p.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(24, 24, 22, 24); vl.spacing = 10; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false;
            var fit = p.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var tgo = Kit.Child("Title", panel);
            title = Kit.Txt(tgo, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            tgo.AddComponent<LayoutElement>().preferredHeight = 40;
            // Optional explanation under the heading (confirm dialogs that list what will happen).
            var bgo = Kit.Child("Text", panel);
            body = Kit.Txt(bgo, "", Tokens.TypeScale.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap; body.verticalOverflow = VerticalWrapMode.Overflow;
            list = (RectTransform)Kit.Child("Items", panel).transform;
            var il = list.gameObject.AddComponent<VerticalLayoutGroup>();
            il.spacing = 8; il.childControlWidth = true; il.childControlHeight = true; il.childForceExpandHeight = false;
        }

        public static void Show(string heading, List<KeyValuePair<string, Action>> items) => Show(heading, null, items);

        public static void Show(string heading, string text, List<KeyValuePair<string, Action>> items) => Show(heading, text, items, 0);

        // focusIndex: the item focused first (UX-02 unsaved-changes dialog starts on "Keep editing").
        public static void Show(string heading, string text, List<KeyValuePair<string, Action>> items, int focusIndex)
        {
            var m = Instance;
            m.expired = null; m.left = null;
            m.Open();
            m.title.text = heading.ToUpperInvariant();
            bool hasText = !string.IsNullOrEmpty(text);
            m.body.text = hasText ? text : "";
            m.body.gameObject.SetActive(hasText);
            m.panel.sizeDelta = new Vector2(hasText ? 820 : 560, 0);
            Kit.Clear(m.list);
            GameObject first = null;
            int idx = 0;
            foreach (var it in items)
            {
                var act = it.Value;
                var b = Kit.Button(m.list, it.Key, it.Key.StartsWith("Delete") || it.Key.StartsWith("Remove") || it.Key.StartsWith("Quit") || it.Key.StartsWith("End") ? Kit.Style.Danger : Kit.Style.Secondary,
                    () => { m.expired = null; m.Close(); act?.Invoke(); });
                b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                if (first == null || idx == focusIndex) first = b.gameObject;
                idx++;
            }
            if (first != null) MenuNav.RequestFocus(first);
        }

        // A question that answers itself: closing it in any other way than an item (time's up, B, a scene change) runs onExpired.
        Action expired;
        Func<int, string> left;
        float until;
        public static void ShowTimed(string heading, Func<int, string> text, List<KeyValuePair<string, Action>> items, int seconds, Action onExpired)
        {
            Show(heading, text(seconds), items);
            var m = Instance;
            m.left = text; m.until = Time.unscaledTime + seconds; m.expired = onExpired;
        }

        public override void Tick()
        {
            if (expired == null || left == null) return;
            int s = Mathf.CeilToInt(until - Time.unscaledTime);
            if (s <= 0) { Close(); return; }
            string t = left(s);
            if (body.text != t) body.text = t;
        }

        public override void OnHidden()
        {
            var e = expired;
            expired = null;
            e?.Invoke();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Choose"));
            p.Add(new KeyValuePair<string, string>("B", expired != null ? "Go back" : "Cancel"));
        }
    }

    // ---------- text entry with an on-screen keyboard (names, renames; later search) ----------
    // Pad: A types the highlighted key, X deletes, Y space, L3 shift, Start done, B cancel.
    // Keyboard: just type (Backspace deletes, Enter done, Esc cancel); the mouse clicks keys.
    internal class RenameBox : KitScreen
    {
        public static readonly RenameBox Instance = new RenameBox();
        protected override bool Modal => true;
        KeyboardModel model = new KeyboardModel();
        Text title, shown, counter;
        Action<string> done;
        Action<string> changed;
        GameObject firstKey, doneKey;
        Text shiftLabel;
        readonly List<KeyValuePair<Text, char>> keyLabels = new List<KeyValuePair<Text, char>>();
        float deleteHeld, deleteRepeat;
        bool navEvents;

        public static bool IsTyping => Instance.IsOpen && Kit.Top == Instance;

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            var rt = (RectTransform)p.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(1120, 680);
            KitHousing.Round(p);
            title = Kit.Label(p.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -64), new Vector2(-40, -28));

            var f = Kit.Child("RF Text", p.transform);
            Kit.Fill(f, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -150), new Vector2(-40, -76));
            Kit.Img(f, Theme.Interactive, true);
            shown = Kit.Label(f.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(-120, 0));
            shown.supportRichText = true;
            counter = Kit.Label(f.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(-20, 0));

            var grid = Kit.Child("Keys", p.transform);
            Kit.Fill(grid, new Vector2(0, 0), new Vector2(1, 1), new Vector2(40, 36), new Vector2(-40, -176));
            var vl = grid.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 10; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = true;
            foreach (var row in KeyboardModel.Rows)
            {
                var r = Row(grid.transform);
                foreach (char c in row)
                {
                    char ch = c;
                    var k = Key(r, ch.ToString(), 1f, () => { if (model.TypeKey(ch)) Changed(); });
                    if (firstKey == null) firstKey = k.gameObject.transform.parent.gameObject;
                    keyLabels.Add(new KeyValuePair<Text, char>(k, ch));
                }
            }
            var last = Row(grid.transform);
            shiftLabel = Key(last, "SHIFT", 2f, ToggleShift);
            Key(last, "SPACE", 3f, () => { if (model.Space()) Changed(); });
            Key(last, "DELETE", 2f, () => { if (model.Backspace()) Changed(); });
            Key(last, "CLEAR", 1.5f, () => { model.Clear(); Changed(); });
            var d = Key(last, "DONE", 2.5f, () => OnPrimary(), true);
            doneKey = d.transform.parent.gameObject;
        }

        static Transform Row(Transform parent)
        {
            var r = Kit.Child("Row", parent);
            var hl = r.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            return r.transform;
        }

        static Text Key(Transform row, string label, float width, Action click, bool primary = false)
        {
            var go = Kit.Child("RF Key " + label, row);
            var le = go.AddComponent<LayoutElement>(); le.flexibleWidth = width; le.minWidth = 40;
            var b = Kit.MakeCard(go, primary ? Kit.Accent : Theme.Interactive);
            b.onClick.AddListener(() => click());
            return Kit.Label(go.transform, label, label.Length == 1 ? 30 : 19, FontStyle.Bold, primary ? Theme.OnAccent : Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        // heading: what is being named. onChanged (optional) sees every edit, for live search.
        public static void Show(string heading, string value, Action<string> onDone, int maxLength = 40, Action<string> onChanged = null)
        {
            var b = Instance;
            b.model = new KeyboardModel(value, maxLength);
            b.done = onDone;
            b.changed = onChanged;
            b.Open();
            b.title.text = heading.ToUpperInvariant();
            b.Refresh();
            // A name is already there (rename, suggested name): start on DONE so A accepts it.
            MenuNav.RequestFocus(b.model.Text.Length > 0 ? b.doneKey : b.firstKey);
        }

        void ToggleShift() { model.Shift = !model.Shift; Refresh(); }
        void Changed() { Refresh(); changed?.Invoke(model.Text); }

        bool shownShift = true;
        void Refresh()
        {
            if (shownShift != model.Shift)
            {
                shownShift = model.Shift;
                foreach (var kv in keyLabels) kv.Key.text = model.Shown(kv.Value).ToString();
                shiftLabel.text = model.Shift ? "SHIFT ●" : "SHIFT";
            }
            string caret = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f ? Theme.Rich(Tokens.Colors.Accent) + "|</color>" : "<color=#00000000>|</color>";
            string t = model.Text.Length == 0 ? caret + Theme.Rich(Tokens.Colors.TextDisabled) + "  Type a name</color>" : Escape(model.Text) + caret;
            if (shown.text != t) shown.text = t;   // only touch the canvas when something changed
            string c = model.Text.Length + " / " + model.Max;
            if (counter.text != c) counter.text = c;
        }

        static string Escape(string s) => s.Replace("<", "‹").Replace(">", "›");   // the box uses rich text for the caret

        public override void OnShown()
        {
            // uGUI would also "submit" (click) the highlighted key on Space and Enter while typing.
            if (EventSystem.current != null) { navEvents = EventSystem.current.sendNavigationEvents; EventSystem.current.sendNavigationEvents = false; }
        }
        public override void OnHidden()
        {
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = navEvents;
        }

        public override void Tick()
        {
            if (Kit.Top != this) return;
            if (model.ApplyTyped(Input.inputString)) Changed(); else Refresh();
            // Hold X: keep deleting.
            var pad = Plugin.Pad;
            if (pad != null && pad.Held(Btn.X))
            {
                deleteHeld += Time.unscaledDeltaTime;
                if (deleteHeld > 0.45f && Time.unscaledTime >= deleteRepeat) { deleteRepeat = Time.unscaledTime + 0.06f; if (model.Backspace()) Changed(); }
            }
            else deleteHeld = 0f;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X) && model.Backspace()) Changed();
            if (pad.Pressed(Btn.Y) && model.Space()) Changed();
            if (pad.Pressed(Btn.LStick)) ToggleShift();
            return false;
        }

        public override bool OnPrimary()
        {
            string s = model.Result;
            Close();
            if (s.Length > 0) done?.Invoke(s);
            return true;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Type"));
            p.Add(new KeyValuePair<string, string>("X", "Delete"));
            if (UiInput.UsingPad)   // on a keyboard, F and Shift just type
            {
                p.Add(new KeyValuePair<string, string>("Y", "Space"));
                p.Add(new KeyValuePair<string, string>("L3", "Shift"));
            }
            p.Add(new KeyValuePair<string, string>("Start", "Done"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }

    // ---------- game mode browser ----------
    internal class ModePicker : KitScreen
    {
        public static readonly ModePicker Instance = new ModePicker();
        RectTransform grid;
        Image detailImage;
        Text detailName, detailMeta, detailSettings;
        readonly Dictionary<GameObject, GameModeInfo> cards = new Dictionary<GameObject, GameModeInfo>();
        GameModeInfo current, shown;
        Action<GameModeInfo> picked;

        protected override void Build()
        {
            TitleText.text = "GAME MODE";
            var left = Kit.Child("Modes", Body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0.5f, 1), Vector2.zero, new Vector2(-16, 0));
            grid = (RectTransform)left.transform;
            var gl = left.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(420, 236); gl.spacing = new Vector2(18, 18); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;

            var right = Kit.Child("Details", Body);
            Kit.Fill(right, new Vector2(0.5f, 0), new Vector2(1, 1), new Vector2(16, 0), Vector2.zero);
            KitHousing.Round(right);
            detailImage = Kit.Picture(right.transform, new Vector2(0, -320), Vector2.zero, new Vector2(0, 1), new Vector2(1, 1));
            detailName = Kit.Label(right.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -400), new Vector2(-32, -344));
            detailMeta = Kit.Label(right.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -436), new Vector2(-32, -408));
            detailSettings = Kit.Label(right.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(32, 24), new Vector2(-32, -460));
            detailSettings.lineSpacing = 1.25f; detailSettings.supportRichText = true; detailSettings.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        public static void Show(string context, string currentName, Action<GameModeInfo> onPick)
        {
            var m = Instance;
            m.Open();
            m.SubText.text = context;
            m.current = Lookup.Mode(currentName);
            m.picked = onPick;
            m.Populate();
        }

        void Populate()
        {
            Kit.Clear(grid); cards.Clear(); shown = null;
            GameObject focus = null;
            foreach (var mode in Lookup.Modes())
            {
                var info = mode;
                var go = Kit.Child("RF Mode " + mode.name, grid);
                var b = Kit.MakeCard(go, Theme.Interactive);
                b.onClick.AddListener(() => { Close(); picked?.Invoke(info); });
                var pic = Kit.Picture(go.transform, new Vector2(6, 60), new Vector2(-6, -6), Vector2.zero, Vector2.one);
                Kit.SetPicture(pic, mode.image);
                if (pic.sprite != null) pic.color = Theme.White(0.85f);
                Kit.Label(go.transform, mode.name.ToUpperInvariant(), TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 8), new Vector2(-20, 56));
                if (mode == current)
                {
                    Selection.Mark(go, true, Theme.Interactive);   // the current mode: confirmed selection (spec 6.1.1)
                    focus = go;
                }
                cards[go] = mode;
                if (focus == null) focus = go;
            }
            if (focus != null) MenuNav.RequestFocus(focus);
        }

        public override void Tick()
        {
            var f = MenuNav.CurrentFocus;
            GameModeInfo m = null;
            if (f != null && cards.TryGetValue(f, out var mm)) m = mm;
            if (m == null) m = current ?? cards.Values.FirstOrDefault();
            if (m == shown || m == null) return;
            shown = m;
            Kit.SetPicture(detailImage, m.image);
            detailName.text = m.name.ToUpperInvariant();
            var about = Lookup.ModeAbout(m);
            detailMeta.text = about[0] + (m == current ? "  ·  CURRENT" : "");
            detailSettings.text = about[1] + "\n\n" + Theme.Rich(Tokens.Colors.TextSecondary) + "WIN BY</color>   " + about[2] + "\n" + Theme.Rich(Tokens.Colors.TextSecondary) + "RESPAWNS</color>   " + about[3];
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("B", current != null ? "Back (keep " + current.name + ")" : "Back"));
        }
    }

    // ---------- map browser (picker over other screens; grid and details from MapGrid) ----------
    // UX-03c (visuals 09/10/14): one browser, three callers (standalone, rotation entry, batch add). Single: A
    // chooses (the existing single-pick contract), the footer primary does the same for the focused map. Batch:
    // A marks / unmarks, ADD SELECTED (N) commits only marked maps, in the order they were marked; nothing marked
    // = disabled with the reason. Orange focus only previews; the green check is the committed selection.
    internal class MapBrowser : KitScreen
    {
        public static readonly MapBrowser Instance = new MapBrowser();
        bool multi;
        BrowserCaller caller;
        MapGrid grid;
        MapDetails details;
        Button confirm;
        GameObject reason;
        readonly List<MapEntryData> selected = new List<MapEntryData>();
        Action<List<MapEntryData>> done;
        Action cancelled;
        string current, pickLabel;

        protected override void Build()
        {
            var left = Kit.Child("Grid", Body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-(590 + Tokens.Metrics.ColumnGap), 0));
            grid = new MapGrid(left.transform, new Vector2(282, 220));
            grid.OnClick = Pick;
            grid.Changed = Populate;
            var right = Kit.Child("Details", Body);
            Kit.Fill(right, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-590, 0), Vector2.zero);
            details = new MapDetails(right, 250, Tokens.Space.XL);
            reason = KitControls.Status(ActionRow, StatusKind.Info, "", true);
            confirm = Kit.Button(ActionRow, "ADD SELECTED (00)", Kit.Style.Primary, () => OnPrimary(), 300, IconId.Check, true);
        }

        // The three UX-03c callers; titles, subtitle and primary come from WorkspaceModel (tested).
        public static void ShowFor(BrowserCaller c, int entryIndex, Action<List<MapEntryData>> onDone, string current = null, Action onCancel = null)
        {
            Show(WorkspaceModel.BrowserTitle(c).ToUpperInvariant(), WorkspaceModel.BrowserSubtitle(c, entryIndex), c == BrowserCaller.Batch, onDone, current, onCancel,
                WorkspaceModel.BrowserPrimary(c, 0).ToUpperInvariant());
            Instance.caller = c;
            Instance.UpdateConfirm();
        }

        // multiSelect: A toggles maps and the primary adds them all; otherwise A picks one map.
        // current (single pick): the map in use now, shown as the confirmed selection (spec 6.1.1).
        // pickLabel names the single pick's confirm action (SELECT MAP / REPLACE MAP); null = no footer button.
        public static void Show(string heading, string context, bool multiSelect, Action<List<MapEntryData>> onDone, string current = null, Action onCancel = null, string pickLabel = null)
        {
            var b = Instance;
            b.current = current; b.cancelled = onCancel; b.pickLabel = pickLabel;
            b.caller = multiSelect ? BrowserCaller.Batch : BrowserCaller.Standalone;
            b.Open();
            b.TitleText.text = heading;
            b.SubText.text = context;
            b.multi = multiSelect; b.done = onDone;
            b.selected.Clear(); b.lastCard = null; b.details.Shown = null;
            MapGrid.Search = "";   // the search starts empty each time; sort and filters are kept
            b.grid.Load();
            b.confirm.gameObject.SetActive(multiSelect || pickLabel != null);
            b.BuildTabs(); b.Populate();
            b.UpdateConfirm();
        }

        void BuildTabs() { grid.BuildChips(TabRow, "LB", "RB", () => { BuildTabs(); Populate(); }); }

        public override bool OnTab(int dir) { grid.CycleCat(dir); BuildTabs(); Populate(); return true; }

        void Populate()
        {
            details.Shown = null;
            var keep = MenuNav.CurrentFocus != null ? grid.At(MenuNav.CurrentFocus) : null;   // keep the focused map across filters
            var first = grid.Populate(m => multi ? selected.Contains(m) : IsCurrent(m));
            if (!multi && current != null) { var cur = grid.Cards.FirstOrDefault(kv => IsCurrent(kv.Value)).Key; if (cur != null) first = cur; }
            if (keep != null) { var k = grid.Find(keep); if (k != null) first = k; }
            grid.Count.text = grid.CountText(multi ? (selected.Count == 1 ? "1 marked" : selected.Count + " marked") + "  ·  added only when you confirm" : null);
            UpdateConfirm();
            if (Kit.Top == this) { if (first != null) { MenuNav.RequestFocus(first); Kit.ScrollTo(grid.Scroll, (RectTransform)first.transform); } } else refocus = true;
        }
        bool refocus;

        bool IsCurrent(MapEntryData m) => current != null && m != null && string.Equals(m.sceneName, current, StringComparison.OrdinalIgnoreCase);

        void Pick(MapEntryData m)
        {
            if (!multi) { Close(); done?.Invoke(new List<MapEntryData> { m }); return; }
            if (selected.Contains(m)) selected.Remove(m); else selected.Add(m);
            grid.SetChecked(m, selected.Contains(m));
            grid.Count.text = grid.CountText((selected.Count == 1 ? "1 marked" : selected.Count + " marked") + "  ·  added only when you confirm");
            UpdateConfirm();
            details.Shown = null;   // the note under the details changes (marked / not marked)
        }

        // Capture tour only (CaptureTour.cs): marks the first n maps so the batch picture shows marks and the count.
        internal void MarkForReview(int n)
        {
            if (!multi) return;
            foreach (var m in Lookup.Maps().Take(n).ToList()) if (!selected.Contains(m)) Pick(m);
        }

        void UpdateConfirm()
        {
            if (confirm == null) return;
            string r = WorkspaceModel.BrowserReason(caller, selected.Count);
            if (multi)
            {
                KitFitLabel.SetText(confirm.GetComponentInChildren<Text>(), WorkspaceModel.BrowserPrimary(BrowserCaller.Batch, selected.Count).ToUpperInvariant());
                Kit.SetEnabled(confirm, r == null, Kit.Style.Primary);
            }
            else if (pickLabel != null) { KitFitLabel.SetText(confirm.GetComponentInChildren<Text>(), pickLabel); Kit.SetEnabled(confirm, true, Kit.Style.Primary); }
            reason.SetActive(r != null);
            KitControls.SetStatus(reason, StatusKind.Info, r ?? "");
        }

        // B: cancel. With maps marked in a batch add, ask first so a stray B doesn't lose the marks.
        public override bool OnBack()
        {
            if (multi && selected.Count > 0)
            {
                ActionMenu.Show("Discard " + selected.Count + (selected.Count == 1 ? " marked map?" : " marked maps?"), "Nothing is added.", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Keep choosing", null),
                    new KeyValuePair<string, Action>("Discard", Cancel),
                });
                return true;
            }
            Cancel();
            return true;
        }

        void Cancel() { var c = cancelled; Close(); c?.Invoke(); }

        public override bool OnPrimary()
        {
            if (multi)
            {
                // Spec 5: only marked maps, never the highlighted one implicitly.
                if (selected.Count == 0) { Toast.Show(WorkspaceModel.BatchNothingMarked); return true; }
                var marked = new List<MapEntryData>(selected);
                Close();
                done?.Invoke(marked);
                return true;
            }
            var m = grid.At(MenuNav.CurrentFocus) ?? lastCard;
            if (m == null) return true;
            Close();
            done?.Invoke(new List<MapEntryData> { m });
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            // X search, Y sort & filter (as every browser); View random (or clear all when nothing matches).
            if (pad.Pressed(Btn.X)) { grid.OpenSearch(); return true; }
            if (pad.Pressed(Btn.Y)) { grid.OpenFilters(); return true; }
            if (pad.Pressed(Btn.Back)) { if (grid.Cards.Count == 0 && grid.Narrowed) grid.ClearAll(); else PickRandom(); return true; }
            var m = grid.At(focus);
            if (pad.Pressed(Btn.RStick) && m != null) { grid.ToggleFav(m); details.Shown = null; }
            return false;
        }

        // Random only focuses a map (and marks it in a batch); a single pick still needs A, so nothing is chosen
        // behind the player's back.
        void PickRandom()
        {
            var m = grid.Random();
            if (m == null) return;
            if (multi && !selected.Contains(m)) Pick(m);
            Toast.Show("Random: " + Lookup.MapName(m) + (multi ? "  ·  marked" : "  ·  press A to choose it"));
        }

        public override void Tick()
        {
            grid.TickImages();
            if (refocus && Kit.Top == this) { refocus = false; var f = grid.Cards.Keys.FirstOrDefault(); if (f != null) MenuNav.RequestFocus(f); }
            var at = grid.At(MenuNav.CurrentFocus);
            if (at != null) lastCard = at;   // the footer confirm (mouse) uses the last highlighted map
            var show = at ?? lastCard;
            if (show == null) return;
            bool marked = multi && selected.Contains(show);
            string note = WorkspaceModel.FocusNote(IsCurrent(show), multi, marked);
            details.Show(show, grid.FactsOf(show), note, (multi ? marked : IsCurrent(show)) ? StatusKind.Confirmed : StatusKind.Info);
        }
        MapEntryData lastCard;

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", multi ? "Mark / unmark" : "Choose"));
            if (multi && selected.Count > 0) p.Add(new KeyValuePair<string, string>("Start", "Add " + selected.Count));
            p.Add(new KeyValuePair<string, string>("X", "Search"));
            p.Add(new KeyValuePair<string, string>("Y", "Sort & filter"));
            p.Add(new KeyValuePair<string, string>("View", grid.Cards.Count == 0 && grid.Narrowed ? "Clear all" : "Random"));
            p.Add(new KeyValuePair<string, string>("R3", "Favorite"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Category"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }
}
