// Map Lists screen (Instant Action hub, MAP LISTS tab). Saved lists on the left, the selected list's
// maps on the right. Each map is one selectable row: A game mode, X remove (Y undoes), Y move
// (up/down, A to drop), View or right-click for more. Rows are re-bound, never rebuilt, so focus and
// scroll stay put while editing. Every change saves immediately.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class MapListsScreen : KitScreen
    {
        public static readonly MapListsScreen Instance = new MapListsScreen();

        List<MapList> lists = new List<MapList>();
        MapList cur;
        KitList left, right;
        Text listName, listMeta, emptyHint;
        Button autoBtn;
        GameObject defaultsRow;
        Text defaultsSub, defaultsInfo;
        int grabbed = -1;
        MapListEntry undoEntry; int undoIndex; float undoUntil;
        readonly Queue<KeyValuePair<Image, string>> thumbs = new Queue<KeyValuePair<Image, string>>();

        // ---------- build ----------
        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            // Left column: saved lists.
            var lcol = Kit.Child("Saved", Body);
            Kit.Fill(lcol, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(470, 0));
            Kit.Label(lcol.transform, "SAVED MAP LISTS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -32), Vector2.zero);
            left = new KitList(lcol.transform, "Lists", 10, CreateListRow, BindListRow);
            Kit.Fill(left.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -44));
            var add = Kit.Child("RF New List", left.Content);
            add.AddComponent<LayoutElement>().preferredHeight = 64;
            var ab = Kit.MakeCard(add, Theme.Interactive);
            ab.onClick.AddListener(NewList);
            add.AddComponent<KitRightClick>().action = () => NewListActions();
            Kit.Label(add.transform, "+  New map list", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(-12, 0));
            left.Leader = add;

            // Right column: the selected list.
            var rcol = Kit.Child("List", Body);
            Kit.Fill(rcol, new Vector2(0, 0), new Vector2(1, 1), new Vector2(510, 0), Vector2.zero);
            listName = Kit.Label(rcol.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(4, -48), Vector2.zero);
            listMeta = Kit.Label(rcol.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-4, 0));
            right = new KitList(rcol.transform, "Maps", 10, CreateEntryRow, BindEntryRow);
            Kit.Fill(right.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -62));
            var more = Kit.Child("RF Add Maps", right.Content);
            more.AddComponent<LayoutElement>().preferredHeight = 70;
            var mb = Kit.MakeCard(more, Theme.Interactive);
            mb.onClick.AddListener(AddMaps);
            Kit.Label(more.transform, "+  Add maps", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            right.Trailer = more;
            // List defaults: one row above the maps.
            defaultsRow = Kit.Child("RF List Defaults", right.Content);
            defaultsRow.AddComponent<LayoutElement>().preferredHeight = 74;
            var db = Kit.MakeCard(defaultsRow, Theme.Interactive);
            db.onClick.AddListener(() => { if (grabbed < 0) EntryEditor.Show(cur, null, Changed); });
            defaultsRow.AddComponent<KitRightClick>().action = () => ListActions(cur);
            Kit.Label(defaultsRow.transform, "⚙", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(0, 1), new Vector2(8, 0), new Vector2(60, 0));
            Kit.Label(defaultsRow.transform, "LIST DEFAULTS", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(0.5f, 1), new Vector2(74, 0), new Vector2(0, -6));
            defaultsSub = Kit.Label(defaultsRow.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(74, 6), new Vector2(-24, -2));
            defaultsInfo = Kit.Label(defaultsRow.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.5f, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-24, 0));
            right.Leader = defaultsRow;
            emptyHint = Kit.Label(rcol.transform, "This list is empty. Add some maps to get started.", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter,
                new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 40), new Vector2(0, 100));

            // Footer actions.
            autoBtn = Kit.Button(ActionRow, "AUTO-ADVANCE: ON", Kit.Style.Secondary, () => { MapLists.AutoAdvance = !MapLists.AutoAdvance; UpdateFooter(); }, 290);
            Kit.Button(ActionRow, "START MAP LIST", Kit.Style.Primary, () => OnPrimary(), 300);
        }

        void BuildTabs()
        {
            if (MatchScreen.Enabled) { MatchScreen.BuildHubTabs(TabRow, this); return; }
            Kit.Clear(TabRow);
            Kit.Glyph(TabRow, "LB");
            Kit.Tab(TabRow, "MATCH", false, () => Close());
            Kit.Tab(TabRow, "MAP LISTS", true, null);
            Kit.Glyph(TabRow, "RB");
        }

        public override void OnShown()
        {
            SubText.text = MatchScreen.Enabled ? "Maps use the list defaults, which belong to the list. Open a map to change just that map." : "Maps play in order. Each map uses the list defaults unless you change it here.";
            BuildTabs();
            lists = MapLists.LoadAll();
            cur = lists.FirstOrDefault(l => l.Name == MapLists.LastList) ?? lists.FirstOrDefault();
            if (cur == null) { cur = MakeList(); }
            grabbed = -1; undoEntry = null;
            left.SetCount(lists.Count);
            ShowList(cur);
            if (cur.Entries.Count > 0) right.Focus(0); else MenuNav.RequestFocus(right.Trailer);
        }

        public override void OnHidden() { thumbs.Clear(); }

        // ---------- left rows ----------
        GameObject CreateListRow(RectTransform parent)
        {
            var go = Kit.Child("RF Saved List", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 76;
            var b = Kit.MakeCard(go, Theme.Interactive);
            var stripe = Kit.Child("Stripe", go.transform);
            Kit.Fill(stripe, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 10), new Vector2(6, -10));
            Kit.Img(stripe, Theme.TextSecondary, true);   // the open list: a neutral marker (focus is the Accent ring)
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(22, 0), new Vector2(-12, -6)).name = "Name";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(22, 6), new Vector2(-12, -2)).name = "Meta";
            b.onClick.AddListener(() => { int i = left.IndexOf(go); if (i >= 0) { ShowList(lists[i]); FocusEntries(); } });
            go.AddComponent<KitRightClick>().action = () => { int i = left.IndexOf(go); if (i >= 0) ListActions(lists[i]); };
            return go;
        }

        void BindListRow(GameObject go, int i)
        {
            var l = lists[i];
            go.transform.Find("Name").GetComponent<Text>().text = l.Name;
            go.transform.Find("Meta").GetComponent<Text>().text = l.Entries.Count + (l.Entries.Count == 1 ? " map" : " maps");
            go.transform.Find("Stripe").gameObject.SetActive(l == cur);
            go.GetComponent<Image>().color = l == cur ? Theme.InteractiveSelected : Theme.Interactive;
        }

        // ---------- right rows ----------
        GameObject CreateEntryRow(RectTransform parent)
        {
            var go = Kit.Child("RF Map Entry", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 88;
            var b = Kit.MakeCard(go, Theme.Interactive);
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(0, 1), new Vector2(8, 0), new Vector2(60, 0)).name = "Num";
            var thumb = Kit.Picture(go.transform, new Vector2(70, 10), new Vector2(194, -10), new Vector2(0, 0), new Vector2(0, 1));
            thumb.transform.parent.name = "Thumb";
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(0.6f, 1), new Vector2(214, 0), new Vector2(0, -8)).name = "Map";
            Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(0.6f, 0.5f), new Vector2(214, 8), new Vector2(0, -2)).name = "Mode";
            Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.6f, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-24, 0)).name = "Info";
            b.onClick.AddListener(() => { int i = right.IndexOf(go); if (i < 0) return; if (grabbed >= 0) { Drop(); return; } EntryEditor.Show(cur, cur.Entries[i], Changed); });
            go.AddComponent<KitRightClick>().action = () => { int i = right.IndexOf(go); if (i >= 0) EntryActions(i); };
            return go;
        }

        void BindEntryRow(GameObject go, int i)
        {
            var e = cur.Entries[i];
            var map = Lookup.Map(e.Map);
            go.transform.Find("Num").GetComponent<Text>().text = (i + 1).ToString();
            var name = go.transform.Find("Map").GetComponent<Text>();
            name.text = Lookup.MapName(e.Map);
            name.color = map != null ? Theme.TextPrimary : Theme.Danger;
            bool scripted = map != null && map.metaData.hasBuiltInGameMode;
            var eff = MapLists.Effective(cur, e);
            var modeText = go.transform.Find("Mode").GetComponent<Text>();
            modeText.supportRichText = true;
            modeText.text = scripted ? "Map's own mode (scripted)" : (eff.Mode ?? (GameManager.GetDefaultGameMode()?.name ?? "")) + ((eff.Night ?? false) ? "  ·  Night" : "");
            int n = e.Over.OverrideCount;
            var info = go.transform.Find("Info").GetComponent<Text>();
            info.text = i == grabbed ? "MOVING  ·  ↑ ↓ then A" : map == null ? "Not installed" : n == 0 ? "List defaults" : "● " + e.Over.Summary(3);
            info.color = i == grabbed || n > 0 ? Theme.TextPrimary : Theme.TextSecondary;   // overrides: "●" + summary
            go.GetComponent<Image>().color = i == grabbed ? Theme.InteractiveSelected : Theme.Interactive;   // moving: neutral, says MOVING
            var thumb = go.transform.Find("Thumb/Pic").GetComponent<Image>();
            thumbs.Enqueue(new KeyValuePair<Image, string>(thumb, e.Map));
        }

        // ---------- data ----------
        MapList MakeList()
        {
            int n = 1;
            while (lists.Any(x => x.Name == "Map list " + n)) n++;
            var l = MapLists.Create("Map list " + n);
            lists.Add(l);
            MapLists.Save(l, lists);
            return l;
        }

        void NewListActions()
        {
            ActionMenu.Show("New map list", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Empty map list", NewList),
                new KeyValuePair<string, Action>("Import from the clipboard", ImportList),
            });
        }

        void NewList()
        {
            var l = MakeList();
            left.SetCount(lists.Count);
            ShowList(l);
            MenuNav.RequestFocus(right.Trailer);
            Toast.Show("Created " + l.Name);
        }

        void ShowList(MapList l)
        {
            cur = l;
            MapLists.LastList = l.Name;
            grabbed = -1;
            right.SetCount(cur.Entries.Count);
            left.Refresh();
            UpdateHeader();
            right.Scroll.verticalNormalizedPosition = 1f;
        }

        void UpdateHeader()
        {
            listName.text = cur.Name;
            int n = cur.Entries.Count;
            listMeta.text = Meta();
            if (defaultsSub != null)
            {
                int dn = cur.Defaults.OverrideCount;
                defaultsSub.text = dn == 0 ? "Game defaults" : cur.Defaults.Summary(4);
                defaultsSub.color = Theme.TextSecondary;
                string rules = cur.Rules.Summary();
                defaultsInfo.text = (cur.Shuffle ? "Shuffled" : "In order") + (cur.Repeat ? "  ·  Repeat" : "") + (rules.Length > 0 ? "  ·  " + rules : "");
            }
            emptyHint.gameObject.SetActive(n == 0);
            UpdateFooter();
        }

        void UpdateFooter()
        {
            if (autoBtn == null) return;
            autoBtn.GetComponentInChildren<Text>().text = MapLists.AutoAdvance ? "AUTO-ADVANCE: ON" : "AUTO-ADVANCE: OFF";
            autoBtn.GetComponent<Image>().color = MapLists.AutoAdvance ? Theme.SelectedSurface : Theme.InteractiveSelected;   // toggle: restrained green ON + written state
            if (cur != null) listMeta.text = Meta();
        }

        string Meta()
        {
            int n = cur.Entries.Count;
            if (n == 0) return "";
            return n + (n == 1 ? " map" : " maps") + (cur.Shuffle ? "  ·  shuffled" : "") + (cur.Repeat ? "  ·  repeat" : "") + "  ·  auto-advance " + (MapLists.AutoAdvance ? "on" : "off");
        }

        void Changed()
        {
            MapLists.Save(cur, lists);
            right.Refresh();
            left.Refresh();
            UpdateHeader();
        }

        void FocusEntries()
        {
            if (cur.Entries.Count > 0) right.Focus(0); else MenuNav.RequestFocus(right.Trailer);
        }

        // ---------- actions ----------
        string DefaultMode()
        {
            var ia = InstantActionConfigMenu.instance;
            return ia != null && ia.selectedGameMode != null ? ia.selectedGameMode.name : null;
        }

        void AddMaps()
        {
            MapBrowser.Show("ADD MAPS", "To: " + cur.Name, true, maps =>
            {
                foreach (var m in maps) cur.Entries.Add(new MapListEntry { Map = m.sceneName });
                Changed();
                right.Focus(cur.Entries.Count - 1);
                Toast.Show(maps.Count == 1 ? "Added " + Lookup.MapName(maps[0]) : "Added " + maps.Count + " maps");
            });
        }

        void ChangeMode(int i)
        {
            var e = cur.Entries[i];
            if (Lookup.Scripted(e.Map)) { Toast.Show(Lookup.MapName(e.Map) + " uses its own game mode"); return; }
            var row = right.Row(i);
            ModePicker.Show("For: " + Lookup.MapName(e.Map) + "  ·  " + cur.Name, MapLists.Effective(cur, e).Mode ?? DefaultMode(), mode =>
            {
                e.Over.Mode = mode.name;
                if (e.Over.FieldsMode != null && e.Over.FieldsMode != mode.name) { e.Over.Fields.Clear(); e.Over.FieldsMode = null; }
                Changed();
                if (row != null) MenuNav.RequestFocus(row);
            });
        }

        void Remove(int i)
        {
            if (i < 0 || i >= cur.Entries.Count) return;
            undoEntry = cur.Entries[i]; undoIndex = i; undoUntil = Time.unscaledTime + 5f;
            cur.Entries.RemoveAt(i);
            Changed();
            if (cur.Entries.Count > 0) right.Focus(Mathf.Min(i, cur.Entries.Count - 1)); else MenuNav.RequestFocus(right.Trailer);
            Toast.Show("Removed " + Lookup.MapName(undoEntry.Map) + "  ·  Y to undo");
        }

        void Undo()
        {
            if (undoEntry == null) return;
            int i = Mathf.Clamp(undoIndex, 0, cur.Entries.Count);
            cur.Entries.Insert(i, undoEntry);
            undoEntry = null;
            Changed();
            right.Focus(i);
            Toast.Show("Restored");
        }

        void Move(int from, int to)
        {
            if (from < 0 || to < 0 || from >= cur.Entries.Count || to >= cur.Entries.Count || from == to) return;
            var e = cur.Entries[from];
            cur.Entries.RemoveAt(from);
            cur.Entries.Insert(to, e);
            if (grabbed == from) grabbed = to;
            Changed();
            right.Focus(to);
        }

        void Grab(int i) { grabbed = i; right.Refresh(); }
        void Drop() { grabbed = -1; right.Refresh(); }

        void Duplicate(int i)
        {
            cur.Entries.Insert(i + 1, cur.Entries[i].Clone());
            Changed();
            right.Focus(i + 1);
        }

        void EntryActions(int i)
        {
            var e = cur.Entries[i];
            var items = new List<KeyValuePair<string, Action>>();
            items.Add(new KeyValuePair<string, Action>("Edit settings", () => EntryEditor.Show(cur, e, Changed)));
            if (!Lookup.Scripted(e.Map)) items.Add(new KeyValuePair<string, Action>("Change game mode", () => ChangeMode(i)));
            items.Add(new KeyValuePair<string, Action>("Move", () => { Grab(i); right.Focus(i); }));
            if (i > 0) items.Add(new KeyValuePair<string, Action>("Move to top", () => Move(i, 0)));
            if (i < cur.Entries.Count - 1) items.Add(new KeyValuePair<string, Action>("Move to bottom", () => Move(i, cur.Entries.Count - 1)));
            items.Add(new KeyValuePair<string, Action>("Duplicate", () => Duplicate(i)));
            if (e.Over.OverrideCount > 0)
            {
                items.Add(new KeyValuePair<string, Action>("Apply its changes to every map", () =>
                {
                    foreach (var o in cur.Entries) if (o != e) o.Over = MatchSettings.Merge(o.Over, e.Over);
                    Changed(); right.Focus(i); Toast.Show("Applied to every map");
                }));
                items.Add(new KeyValuePair<string, Action>("Reset to list defaults", () => { e.Over.Clear(); Changed(); right.Focus(i); }));
            }
            items.Add(new KeyValuePair<string, Action>("Remove from list", () => Remove(i)));
            ActionMenu.Show(Lookup.MapName(e.Map), items);
        }

        // MAP LIST SETTINGS (v0.62.6): order, repeat and the after-match rules, saved in the list file.
        void OpenSettings(MapList l)
        {
            if (l == null) return;
            MapListSettings.Show(l, () => { if (l == cur) UpdateHeader(); left.Refresh(); });
        }

        void ListActions(MapList l)
        {
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Edit list defaults", () => { ShowList(l); EntryEditor.Show(l, null, Changed); }),
                new KeyValuePair<string, Action>("Map list settings (order, repeat, after each match)", () => OpenSettings(l)),
                new KeyValuePair<string, Action>("Copy to clipboard (to share)", () => { GUIUtility.systemCopyBuffer = MapLists.ToText(l); Toast.Show("Copied " + l.Name + "  ·  paste it to a friend"); }),
                new KeyValuePair<string, Action>("Import a map list from the clipboard", ImportList),
                new KeyValuePair<string, Action>("Rename", () => RenameBox.Show("Rename map list", l.Name, s => { l.Name = s; MapLists.Save(l, lists); if (l == cur) MapLists.LastList = s; left.Refresh(); UpdateHeader(); FocusList(l); })),
                new KeyValuePair<string, Action>("Duplicate", () =>
                {
                    var c = l.Clone(); c.File = null; c.Name = l.Name + " copy";
                    lists.Add(c); MapLists.Save(c, lists); left.SetCount(lists.Count); ShowList(c); FocusList(c);
                }),
                new KeyValuePair<string, Action>("Delete " + l.Name, () => ActionMenu.Show("Delete " + l.Name + "?", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Keep it", () => FocusList(l)),
                    new KeyValuePair<string, Action>("Delete for good", () => DeleteList(l)),
                })),
            };
            ActionMenu.Show(l.Name, items);
        }

        void ImportList()
        {
            var l = MapLists.FromText(GUIUtility.systemCopyBuffer);
            if (l == null) { Toast.Show("The clipboard doesn't hold a map list"); return; }
            string baseName = l.Name; int n = 2;
            while (lists.Any(x => x.Name == l.Name)) l.Name = baseName + " " + n++;
            int missing = l.Entries.Count(e => Lookup.Map(e.Map) == null);
            lists.Add(l); MapLists.Save(l, lists); left.SetCount(lists.Count); ShowList(l); FocusList(l);
            Toast.Show("Imported " + l.Name + (missing > 0 ? "  ·  " + missing + " map" + (missing == 1 ? " isn't" : "s aren't") + " installed" : ""));
        }

        void DeleteList(MapList l)
        {
            int i = lists.IndexOf(l);
            MapLists.Delete(l);
            lists.Remove(l);
            Toast.Show("Deleted " + l.Name);
            if (lists.Count == 0) MakeList();
            left.SetCount(lists.Count);
            var next = lists[Mathf.Clamp(i, 0, lists.Count - 1)];
            ShowList(next);
            FocusList(next);
        }

        void FocusList(MapList l)
        {
            int i = lists.IndexOf(l);
            var r = left.Row(i);
            if (r != null) { MenuNav.RequestFocus(r); Kit.ScrollTo(left.Scroll, (RectTransform)r.transform); }
        }

        // ---------- input ----------
        public override bool OnTab(int dir)
        {
            if (grabbed >= 0) return true;
            if (MatchScreen.Enabled) MatchScreen.HubTab(this, dir); else Close();
            return true;
        }

        public override bool OnPrimary()
        {
            if (cur == null || cur.Entries.Count == 0) { Toast.Show("Add some maps first"); return true; }
            MapLists.Start(cur);
            return true;
        }

        public override bool OnBack()
        {
            if (grabbed >= 0) { Drop(); return true; }
            if (MatchScreen.Enabled) { MatchScreen.LeaveHub(); return true; }
            Close();
            if (MapLists.MenuButton != null) MenuNav.RequestFocus(MapLists.MenuButton);
            return true;
        }

        public override bool OnDirection(Vector2 d)
        {
            if (grabbed < 0 || d.y == 0f) return grabbed >= 0;   // while moving, left/right do nothing
            Move(grabbed, grabbed + (d.y > 0 ? -1 : 1));
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            int i = right.IndexOf(focus);
            int li = left.IndexOf(focus);
            if (grabbed >= 0)
            {
                if (pad.Pressed(Btn.A) || pad.Pressed(Btn.Y)) { Drop(); return true; }
                return false;
            }
            if (pad.Pressed(Btn.Y) && undoEntry != null && Time.unscaledTime < undoUntil) { Undo(); return false; }
            if (i >= 0)
            {
                if (pad.Pressed(Btn.X)) Remove(i);
                else if (pad.Pressed(Btn.Y)) Grab(i);
                else if (pad.Pressed(Btn.Back)) EntryActions(i);
            }
            else if (li >= 0 && pad.Pressed(Btn.Back)) ListActions(lists[li]);
            else if (focus == defaultsRow && pad.Pressed(Btn.Back)) OpenSettings(cur);
            else if (focus == left.Leader && pad.Pressed(Btn.Back)) NewListActions();
            return false;
        }

        public override void Tick()
        {
            // Map thumbnails load a few per frame.
            for (int n = 0; n < 4 && thumbs.Count > 0; n++)
            {
                var kv = thumbs.Dequeue();
                if (kv.Key == null) continue;
                var m = Lookup.Map(kv.Value);
                try { Kit.SetPicture(kv.Key, m != null ? m.GetOrLoadImage() : null); } catch { }
            }
            // Highlighting a saved list previews it.
            int li = left.IndexOf(MenuNav.CurrentFocus);
            if (li >= 0 && lists[li] != cur) ShowList(lists[li]);
            if (undoEntry != null && Time.unscaledTime > undoUntil) undoEntry = null;

            // Keyboard: Ctrl+Up/Down moves (Delete = X, removes; see UiInput).
            int i = right.IndexOf(MenuNav.CurrentFocus);
            if (i >= 0)
            {
                bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (ctrl && Input.GetKeyDown(KeyCode.UpArrow)) Move(i, i - 1);
                else if (ctrl && Input.GetKeyDown(KeyCode.DownArrow)) Move(i, i + 1);
                else if (ctrl && Input.GetKeyDown(KeyCode.Z)) Undo();
            }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            int i = right.IndexOf(focus);
            if (grabbed >= 0)
            {
                p.Add(new KeyValuePair<string, string>("DUp DDown", "Move"));
                p.Add(new KeyValuePair<string, string>("A", "Drop"));
                return;
            }
            if (i >= 0)
            {
                p.Add(new KeyValuePair<string, string>("A", "Edit"));
                p.Add(new KeyValuePair<string, string>("X", "Remove"));
                p.Add(new KeyValuePair<string, string>("Y", undoEntry != null ? "Undo" : "Move"));
                p.Add(new KeyValuePair<string, string>("View", "More"));
            }
            else if (focus == defaultsRow)
            {
                p.Add(new KeyValuePair<string, string>("A", "Edit defaults"));
                p.Add(new KeyValuePair<string, string>("View", "List settings"));
            }
            else if (focus == left.Leader)
            {
                p.Add(new KeyValuePair<string, string>("A", "New list"));
                p.Add(new KeyValuePair<string, string>("View", "Import"));
            }
            else if (left.IndexOf(focus) >= 0)
            {
                p.Add(new KeyValuePair<string, string>("A", "Open"));
                p.Add(new KeyValuePair<string, string>("View", "More"));
            }
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (undoEntry != null && i < 0) p.Add(new KeyValuePair<string, string>("Y", "Undo"));
            p.Add(new KeyValuePair<string, string>("Start", "Start list"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
