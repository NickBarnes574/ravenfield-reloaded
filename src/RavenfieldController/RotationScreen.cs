// UX-03b (0.78.3, boards 03 and 05): the Rotation workspace. Left: the working rotation, numbered rows with real
// map art and each entry's effective settings. Right: the focused entry's details, Edit Match and Rotation
// Settings. Start Rotation (N) plays exactly the working rotation through the one engine (MapLists.Start), solo
// only, never the standalone draft. The data is MatchScreen.Queue (QueueModel.cs, in memory for the game session);
// nothing here writes a saved list except an explicit Save as / Update. Rows are found by stable entry id, so
// focus survives reorders, removals and duplicate maps.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class RotationScreen : KitScreen
    {
        public static readonly RotationScreen Instance = new RotationScreen();
        static WorkingQueue Q => MatchScreen.Queue;

        KitList rows;
        GameObject listPanel, emptyState, listButtons, listRegionGo, detailRegionGo;
        Text caption, stateLine;
        KitDetail detail;
        KitFacts facts;
        Button startBtn, settingsBtn;
        GameObject reason;
        NavRegion listRegion, detailRegion;
        int grabbed;                 // entry id being moved (0 = none)
        int shownId = -1;
        readonly Queue<KeyValuePair<Image, string>> thumbs = new Queue<KeyValuePair<Image, string>>();
        const float RowH = 96f;
        const float Split = 0.56f;   // list / details, as board 03

        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            float g = Tokens.Metrics.ColumnGap / 2f, pad = Tokens.Space.XL, btn = Tokens.Metrics.MinimumControlHeight + 8, gap = Tokens.Space.M;

            // ---------- left: the working rotation ----------
            listRegionGo = Kit.Child("Rotation", Body);
            Kit.Fill(listRegionGo, Vector2.zero, new Vector2(Split, 1), Vector2.zero, new Vector2(-g, 0));
            KitHousing.Round(listRegionGo);
            caption = Kit.Label(listRegionGo.transform, "WORKING ROTATION", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 32), new Vector2(-pad, -pad));
            stateLine = Kit.Label(listRegionGo.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 64), new Vector2(-pad, -pad - 34));
            stateLine.horizontalOverflow = HorizontalWrapMode.Wrap; stateLine.verticalOverflow = VerticalWrapMode.Truncate;
            listButtons = Kit.Child("Buttons", listRegionGo.transform);
            Kit.Fill(listButtons, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + btn));
            var hl = listButtons.AddComponent<HorizontalLayoutGroup>(); hl.spacing = gap;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            Flex(Kit.Button(listButtons.transform, "ADD MAPS", Kit.Style.Secondary, AddMaps, 0f, IconId.Plus, true));
            Flex(Kit.Button(listButtons.transform, "SAVED MAP LISTS", Kit.Style.Secondary, SavedLists, 0f, IconId.Folder, true));
            listPanel = Kit.Child("List", listRegionGo.transform);
            Kit.Fill(listPanel, Vector2.zero, Vector2.one, new Vector2(pad, pad + btn + gap), new Vector2(-pad, -pad - 72));
            rows = new KitList(listPanel.transform, "Rotation", Tokens.Metrics.CardGap, CreateRow, BindRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // Empty (board 05): what to do next, with both ways to begin. Start Rotation is disabled with its reason.
            emptyState = KitControls.EmptyState(listRegionGo.transform, EmptyKind.Empty, "No matches in this rotation", "Add maps, or load a saved map list to begin. Add to Rotation on the Match tab copies a configured match here.", "ADD MAPS", AddMaps, IconId.Plus, EmptyActionW);
            Kit.Button(emptyState.transform, "LOAD SAVED LIST", Kit.Style.Secondary, SavedLists, EmptyActionW, IconId.Folder, true);
            Kit.Fill(emptyState, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad - 72));

            // ---------- right: the focused entry ----------
            detailRegionGo = Kit.Child("Details", Body);
            Kit.Fill(detailRegionGo, new Vector2(Split, 0), Vector2.one, new Vector2(g, 0), Vector2.zero);
            var dwrap = Kit.Child("Detail", detailRegionGo.transform);
            Kit.Fill(dwrap, Vector2.zero, Vector2.one, new Vector2(0, btn + gap + HudFrameModel.Bottom(HousingKind.Frame)), Vector2.zero);
            detail = KitControls.DetailPanel(dwrap.transform, "EDIT MATCH", Kit.Style.Secondary, () => { int id = Q.IdAt(Q.IndexOf(shownId)); if (id != 0) Edit(id); });
            facts = KitControls.FactRows(detail.Body.transform.parent, 34f);   // UX-03c: label/value rows under the title
            if (detail.PictureBox != null) detail.PictureBox.GetComponent<LayoutElement>().preferredHeight = 150;   // room for the rows at 1080 logical height
            facts.Root.SetSiblingIndex(detail.Body.transform.GetSiblingIndex() + 1);
            Kit.Fill(detail.Root.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var swrap = Kit.Child("Rotation settings", detailRegionGo.transform);
            Kit.Fill(swrap, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, btn));
            var sh = swrap.AddComponent<HorizontalLayoutGroup>(); sh.childControlWidth = sh.childControlHeight = true; sh.childForceExpandWidth = sh.childForceExpandHeight = true;
            settingsBtn = Kit.Button(swrap.transform, "ROTATION SETTINGS", Kit.Style.Secondary, OpenSettings, 0f, IconId.SlidersHorizontal, true);
            Flex(settingsBtn);

            reason = KitControls.Status(ActionRow, StatusKind.Info, "", true);   // prominent (Nick 12 Dec)
            startBtn = Kit.Button(ActionRow, "START ROTATION (00)", Kit.Style.Primary, () => MatchScreen.StartRotation(), 380, IconId.Play, true);   // sized for the count (0.78.4 shot: "(3)" wrapped)

            // Two regions (LT/RT), as Match: the list (+ its buttons) and the details (+ the footer's Start Rotation).
            listRegion = listRegionGo.AddComponent<NavRegion>(); listRegion.Title = "WORKING ROTATION"; listRegion.Caption = caption;
            detailRegion = detailRegionGo.AddComponent<NavRegion>(); detailRegion.Title = "DETAILS";
            detailRegion.Also.Add(ActionRow);
        }

        const float EmptyActionW = 280f;   // both empty-state actions one width, with icons (0.78.5 1280x800: 200 vs 186 px, one icon)
        static void Flex(Button b) { b.GetComponent<LayoutElement>().flexibleWidth = 1; }

        // ---------- rows ----------
        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Rotation Entry", parent);
            go.AddComponent<LayoutElement>().preferredHeight = RowH;
            var b = Kit.MakeCard(go, Theme.Interactive);
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(0, 1), new Vector2(8, 0), new Vector2(60, 0)).name = "Num";
            var thumb = Kit.Picture(go.transform, new Vector2(68, 10), new Vector2(68 + 136, -10), new Vector2(0, 0), new Vector2(0, 1));
            thumb.transform.parent.name = "Thumb";
            Kit.Round(thumb.transform.parent.GetComponent<Image>(), Kit.Radius.Control);
            float x = 68 + 136 + Tokens.Space.L;
            var name = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(x, 0), new Vector2(-48, -8));
            name.name = "Map"; name.horizontalOverflow = HorizontalWrapMode.Wrap; name.verticalOverflow = VerticalWrapMode.Truncate;
            KitFitLabel.Attach(name);
            var sub = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(x, 6), new Vector2(-48, -4));
            sub.name = "Sub"; sub.horizontalOverflow = HorizontalWrapMode.Wrap; sub.verticalOverflow = VerticalWrapMode.Truncate;
            var chev = Icons.Place(go.transform, IconId.ChevronRight, new Vector2(1, 0.5f), new Vector2(-28, 0), 24f, Theme.TextSecondary);
            if (chev != null) chev.gameObject.name = "Chevron";
            b.onClick.AddListener(() => { int id = IdOf(go); if (id == 0) return; if (grabbed != 0) { Drop(); return; } Edit(id); });
            go.AddComponent<KitRightClick>().action = () => { int id = IdOf(go); if (id != 0) More(id); };
            return go;
        }

        int IdOf(GameObject go) => Q.IdAt(rows.IndexOf(go));
        public int FocusedId(GameObject focus) => Q.IdAt(rows.IndexOf(focus));

        void BindRow(GameObject go, int i)
        {
            int id = Q.IdAt(i);
            var e = Q.Entry(id);
            if (e == null) return;
            var map = Lookup.Map(e.Map);
            go.transform.Find("Num").GetComponent<Text>().text = (i + 1).ToString("00");
            var name = go.transform.Find("Map").GetComponent<Text>();
            name.text = Lookup.MapName(e.Map);
            name.color = map != null ? Theme.TextPrimary : Theme.TextDisabled;
            var sub = go.transform.Find("Sub").GetComponent<Text>();
            sub.text = id == grabbed ? "Moving  ·  up/down, then A to drop" : map == null ? "Not installed  ·  skipped, never replaced" : Summary(e.Map, Q.Effective(id));
            sub.color = id == grabbed ? Theme.TextPrimary : Theme.TextSecondary;
            go.GetComponent<Image>().color = id == grabbed ? Theme.InteractiveSelected : Theme.Interactive;   // moving: neutral, the words say it
            thumbs.Enqueue(new KeyValuePair<Image, string>(go.transform.Find("Thumb/Pic").GetComponent<Image>(), e.Map));
        }

        // "Battle  ·  Night" (board 03): the effective mode and time of day; scripted maps play their own mode.
        public static string Summary(string scene, MatchSettings eff)
        {
            if (!string.IsNullOrEmpty(scene) && Lookup.Scripted(scene)) return "Map's own mode";
            string mode = OwnMaps.Mode(scene, eff.Mode) ?? (GameManager.GetDefaultGameMode() != null ? GameManager.GetDefaultGameMode().name : "");
            return mode + "  ·  " + ((eff.Night ?? false) ? "Night" : "Day");
        }

        // ---------- refresh ----------
        public void Refresh()
        {
            rows.SetCount(Q.Count);
            bool empty = Q.Empty;
            emptyState.SetActive(empty);
            listPanel.SetActive(!empty);
            listButtons.SetActive(!empty);
            caption.text = "WORKING ROTATION  /  " + (Q.Count == 1 ? "1 MATCH" : Q.Count + " MATCHES");
            stateLine.text = WorkspaceModel.RotationState(Q.Count, Q.Dirty, Q.LoadedFrom);
            stateLine.color = Q.Dirty && Q.Count > 0 ? Theme.Warning : Theme.TextSecondary;   // unsaved: Warning + the words
            var pa = WorkspaceModel.Primary(Workspace.Rotation, MatchScreen.Facts());
            startBtn.GetComponentInChildren<Text>().text = pa.Label.ToUpperInvariant();
            Kit.SetEnabled(startBtn, pa.Enabled, Kit.Style.Primary);
            // Only a disabled Start Rotation needs words beside it (its reason); the header says what it plays.
            reason.SetActive(!pa.Enabled);
            KitControls.SetStatus(reason, CoopBridge.Active ? StatusKind.Locked : StatusKind.Info, pa.Enabled ? "" : pa.Reason);
            SubText.text = (CoopBridge.Active ? "Co-op host" : "Solo") + "  ·  Build a series of battles. Start Rotation plays these; your standalone match is preserved.";
            shownId = -1;
            ShowDetail();
            MatchScreen.BuildHubTabs(TabRow, this);
            UpdatePrompts();
        }

        void ShowDetail()
        {
            int id = FocusedId(MenuNav.CurrentFocus);
            if (id == 0 && shownId > 0 && Q.IndexOf(shownId) >= 0) id = shownId;   // keep the last entry while on the details
            if (id == 0 && !Q.Empty) id = Q.IdAt(0);
            if (id == shownId) return;
            shownId = id;
            var e = Q.Entry(id);
            if (e == null)
            {
                detail.Set("Rotation details", "", "Your standalone match is preserved. A rotation starts only after you add at least one valid entry.\n\nArmies & Mutators: the current configuration is shared by all matches in the rotation.", null, false);
                facts.Set(null);
                if (detail.PictureBox != null) detail.PictureBox.SetActive(false);
                detail.Action.gameObject.SetActive(false);
                return;
            }
            if (detail.PictureBox != null) detail.PictureBox.SetActive(true);
            detail.Action.gameObject.SetActive(true);
            var map = Lookup.Map(e.Map);
            var eff = Q.Effective(id);
            Sprite art = null;
            try { art = map != null ? map.GetOrLoadImage() : null; } catch { }
            string caption2 = "MATCH " + (Q.IndexOf(id) + 1).ToString("00") + "  /  DETAILS";
            detail.Set(Lookup.MapName(e.Map), caption2, map == null ? "Not installed: this entry is skipped when the rotation plays. It is never replaced by another map." : null, art);
            facts.Set(WorkspaceModel.EntryFacts(MatchScreen.FactsInput(e.Map, eff, e.Over.OverrideCount)));
        }

        public override void OnShown()
        {
            MatchScreen.EnsureLoaded();
            grabbed = 0;
            Refresh();
            if (pendingFocus != 0 && Q.IndexOf(pendingFocus) >= 0) { FocusId(pendingFocus); pendingFocus = 0; }
            else if (!Q.Empty) rows.Focus(0);
            else MenuNav.RequestFocus(emptyState.GetComponentInChildren<Button>().gameObject);
        }

        // The editor closed: show its result and focus the entry it edited (Pop doesn't re-run OnShown).
        internal void Returned(int id)
        {
            Refresh();
            if (Q.IndexOf(id) >= 0) FocusId(id);
        }
        static int pendingFocus;
        KitScreen closeWatch;

        public override void OnHidden() { thumbs.Clear(); grabbed = 0; }

        public override void Tick()
        {
            for (int n = 0; n < 4 && thumbs.Count > 0; n++)
            {
                var kv = thumbs.Dequeue();
                if (kv.Key == null) continue;
                var m = Lookup.Map(kv.Value);
                try { Kit.SetPicture(kv.Key, m != null ? m.GetOrLoadImage() : null); } catch { }
            }
            if (closeWatch != null && !closeWatch.IsOpen) { closeWatch = null; Refresh(); }
            if (Kit.Top != this) return;
            ShowDetail();
            var on = MenuNav.CurrentRegion;
            caption.color = on == listRegion ? Theme.TextPrimary : Theme.TextSecondary;
            // Keyboard: Ctrl+Up/Down moves the focused entry (Delete = X removes, see UiInput).
            int id = FocusedId(MenuNav.CurrentFocus);
            if (id != 0 && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                if (Input.GetKeyDown(KeyCode.UpArrow)) MoveBy(id, -1);
                else if (Input.GetKeyDown(KeyCode.DownArrow)) MoveBy(id, 1);
            }
        }

        internal void Changed(int focusId)
        {
            Refresh();
            if (focusId != 0) FocusId(focusId);
            else if (Q.Empty) MenuNav.RequestFocus(emptyState.GetComponentInChildren<Button>().gameObject);
        }

        public void FocusId(int id)
        {
            int i = Q.IndexOf(id);
            if (i >= 0) rows.Focus(i);
        }

        // ---------- actions ----------
        void Edit(int id)
        {
            if (Q.Entry(id) == null) return;
            RotationEntryEditor.Show(id);
        }

        void AddMaps()
        {
            MapBrowser.ShowFor(BrowserCaller.Batch, -1, maps =>
            {
                if (maps.Count == 0) return;
                var ids = Q.AddMaps(maps.Select(m => m.sceneName), MatchScreen.Current);
                Changed(ids.Count > 0 ? ids[ids.Count - 1] : 0);
                Toast.Show("Added " + ids.Count + (ids.Count == 1 ? " map" : " maps") + " with the rotation defaults  ·  " + Q.Count + (Q.Count == 1 ? " match" : " matches"));
            }, null, () => { if (!Q.Empty) rows.Focus(0); });
        }

        public void Remove(int id)
        {
            var e = Q.Entry(id);
            if (e == null) return;
            string name = Lookup.MapName(e.Map);
            int num = Q.IndexOf(id) + 1;
            int next = Q.Remove(id);
            if (grabbed == id) grabbed = 0;
            Changed(next);
            Toast.Show("Removed match " + num.ToString("00") + " (" + name + ")  ·  View > Undo remove");
        }

        void Undo()
        {
            int id = Q.UndoRemove();
            if (id == 0) return;
            Changed(id);
            Toast.Show("Restored " + Lookup.MapName(Q.Entry(id).Map));
        }

        void Grab(int id) { grabbed = id; rows.Refresh(); UpdatePrompts(); }
        public void Drop() { if (grabbed == 0) return; int id = grabbed; grabbed = 0; rows.Refresh(); FocusId(id); UpdatePrompts(); }
        void MoveBy(int id, int d) { if (Q.Move(id, Q.IndexOf(id) + d)) Changed(id); }

        void More(int id)
        {
            var e = Q.Entry(id);
            int i = Q.IndexOf(id);
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Edit match", () => Edit(id)),
                new KeyValuePair<string, Action>("Change map", () => MapBrowser.ShowFor(BrowserCaller.Entry, Q.IndexOf(id), maps =>
                {
                    if (maps.Count == 0 || Q.Entry(id) == null) return;
                    Q.Entry(id).Map = maps[0].sceneName; Q.Dirty = true; Changed(id);
                }, e.Map, () => FocusId(id))),
                new KeyValuePair<string, Action>("Move", () => { Grab(id); FocusId(id); }),
            };
            if (i > 0) items.Add(new KeyValuePair<string, Action>("Move to top", () => { if (Q.Move(id, 0)) Changed(id); }));
            if (i < Q.Count - 1) items.Add(new KeyValuePair<string, Action>("Move to bottom", () => { if (Q.Move(id, Q.Count - 1)) Changed(id); }));
            items.Add(new KeyValuePair<string, Action>("Duplicate", () => { int d = Q.Duplicate(id); Changed(d); Toast.Show("Duplicated as match " + (Q.IndexOf(d) + 1).ToString("00")); }));
            items.Add(new KeyValuePair<string, Action>("Remove from rotation", () => Remove(id)));
            AddCommon(items);
            ActionMenu.Show(Lookup.MapName(e.Map), items);
        }

        void AddCommon(List<KeyValuePair<string, Action>> items)
        {
            if (Q.CanUndo) items.Add(new KeyValuePair<string, Action>("Undo remove", Undo));
            items.Add(new KeyValuePair<string, Action>("Saved map lists...", SavedLists));
            items.Add(new KeyValuePair<string, Action>("Rotation settings", OpenSettings));
            if (!Q.Empty) items.Add(new KeyValuePair<string, Action>("Clear the rotation...", () => ActionMenu.Show("Clear the rotation?", "All " + Q.Count + " matches are removed from the working rotation. Saved map lists are not changed.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Clear the rotation", () => { Q.Clear(); grabbed = 0; Changed(0); Toast.Show("Rotation cleared"); }),
            })));
        }

        void OpenSettings()
        {
            MapListSettings.Show(Q.List, () => { Q.Dirty = true; Refresh(); }, false, () => RotationEntryEditor.ShowDefaults());
            // Refresh when it closes too (playback rows change the list without a callback on every step).
            closeWatch = MapListSettings.Instance;
        }

        // ---------- saved map lists (UX-03c: the Saved Map Lists screen, visual 06) ----------
        void SavedLists() { SavedListsScreen.Show(); closeWatch = SavedListsScreen.Instance; }   // refresh on close (rename/delete change the source name)

        // Load a copy of a saved list into the working rotation; confirm first if that replaces unsaved changes
        // (Cancel is the first, focused choice). done runs after a load (the saved-lists screen closes).
        internal void LoadCopy(MapList l, Action done)
        {
            Action load = () =>
            {
                Q.Load(l);
                if (done != null) done();
                Changed(Q.Empty ? 0 : Q.IdAt(0));
                int missing = l.Entries.Count(e => Lookup.Map(e.Map) == null);
                Toast.Show("Loaded a copy of \"" + l.Name + "\"  ·  " + WorkspaceModel.ListCount(l.Entries.Count) + (missing > 0 ? "  ·  " + missing + " not installed (skipped, never replaced)" : ""), 3f);
            };
            if (!Q.NeedsReplaceWarning) { load(); return; }
            ActionMenu.Show("Replace the working rotation?", "It has " + WorkspaceModel.ListCount(Q.Count) + " with unsaved changes. They are lost unless you save them first.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Replace with \"" + l.Name + "\"", load),
            });
        }

        // ---------- screen contract ----------
        public override bool OnPrimary() { MatchScreen.StartRotation(); return true; }   // refused (with the reason) when disabled
        public override bool OnTab(int dir) { if (grabbed != 0) Drop(); MatchScreen.HubTab(this, dir); return true; }

        public override bool OnBack()
        {
            if (grabbed != 0) { Drop(); return true; }
            if (MenuNav.CurrentRegion == detailRegion && !Q.Empty) { FocusId(shownId > 0 ? shownId : Q.IdAt(0)); return true; }
            MatchScreen.BackFromHub(this);
            return true;
        }

        public override bool OnDirection(Vector2 d)
        {
            if (grabbed == 0 || Mathf.Abs(d.y) < 0.5f) return false;
            MoveBy(grabbed, d.y > 0 ? -1 : 1);
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            int rs = UiInput.RegionStep(pad);
            if (rs != 0 && grabbed == 0 && !Q.Empty)
            {
                if (MenuNav.CurrentRegion == detailRegion) FocusId(shownId > 0 ? shownId : Q.IdAt(0));
                else MenuNav.FocusRegion(detailRegion);
                return true;
            }
            int id = FocusedId(focus);
            if (grabbed != 0)
            {
                if (pad.Pressed(Btn.Y) || pad.Pressed(Btn.B)) { Drop(); return true; }
                return false;
            }
            if (id != 0)
            {
                if (pad.Pressed(Btn.X)) { Remove(id); return true; }
                if (pad.Pressed(Btn.Y)) { Grab(id); return true; }
                if (pad.Pressed(Btn.Back)) { More(id); return true; }
                return false;
            }
            if (pad.Pressed(Btn.Back))
            {
                var items = new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Add maps", AddMaps) };
                AddCommon(items);
                ActionMenu.Show("Rotation", items);
            }
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (grabbed != 0)
            {
                p.Add(new KeyValuePair<string, string>("DUp DDown", "Move"));
                p.Add(new KeyValuePair<string, string>("A", "Drop"));
                p.Add(new KeyValuePair<string, string>("B", "Done"));
                return;
            }
            if (FocusedId(focus) != 0)
            {
                p.Add(new KeyValuePair<string, string>("A", "Edit entry"));
                p.Add(new KeyValuePair<string, string>("X", "Remove"));
                p.Add(new KeyValuePair<string, string>("Y", "Move"));
            }
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("View", "More"));
            if (!Q.Empty) p.Add(new KeyValuePair<string, string>("LT RT", "Section"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Workspaces"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
