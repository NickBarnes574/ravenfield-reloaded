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
            Kit.Round(Kit.Img(listRegionGo, Theme.Surface, false), Kit.Radius.Panel);
            caption = Kit.Label(listRegionGo.transform, "WORKING ROTATION", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 32), new Vector2(-pad, -pad));
            stateLine = Kit.Label(listRegionGo.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 64), new Vector2(-pad, -pad - 34));
            stateLine.horizontalOverflow = HorizontalWrapMode.Wrap; stateLine.verticalOverflow = VerticalWrapMode.Truncate;
            listButtons = Kit.Child("Buttons", listRegionGo.transform);
            Kit.Fill(listButtons, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + btn));
            var hl = listButtons.AddComponent<HorizontalLayoutGroup>(); hl.spacing = gap;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            Flex(Kit.Button(listButtons.transform, "ADD MAPS", Kit.Style.Secondary, AddMaps, 0f, IconId.Plus));
            Flex(Kit.Button(listButtons.transform, "SAVED MAP LISTS", Kit.Style.Secondary, SavedLists, 0f, IconId.Folder));
            listPanel = Kit.Child("List", listRegionGo.transform);
            Kit.Fill(listPanel, Vector2.zero, Vector2.one, new Vector2(pad, pad + btn + gap), new Vector2(-pad, -pad - 72));
            rows = new KitList(listPanel.transform, "Rotation", Tokens.Metrics.CardGap, CreateRow, BindRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // Empty (board 05): what to do next, with both ways to begin. Start Rotation is disabled with its reason.
            emptyState = KitControls.EmptyState(listRegionGo.transform, EmptyKind.Empty, "No matches in this rotation", "Add maps, or load a saved map list to begin. Add to Rotation on the Match tab copies a configured match here.", "ADD MAPS", AddMaps, IconId.Plus, EmptyActionW);
            Kit.Button(emptyState.transform, "LOAD SAVED LIST", Kit.Style.Secondary, LoadList, EmptyActionW, IconId.Folder);
            Kit.Fill(emptyState, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad - 72));

            // ---------- right: the focused entry ----------
            detailRegionGo = Kit.Child("Details", Body);
            Kit.Fill(detailRegionGo, new Vector2(Split, 0), Vector2.one, new Vector2(g, 0), Vector2.zero);
            var dwrap = Kit.Child("Detail", detailRegionGo.transform);
            Kit.Fill(dwrap, Vector2.zero, Vector2.one, new Vector2(0, btn + gap), Vector2.zero);
            detail = KitControls.DetailPanel(dwrap.transform, "EDIT MATCH", Kit.Style.Secondary, () => { int id = Q.IdAt(Q.IndexOf(shownId)); if (id != 0) Edit(id); });
            detail.Body.lineSpacing = 1.35f;   // four fact lines read as a list, not a block (0.78.4 shot)
            Kit.Fill(detail.Root.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var swrap = Kit.Child("Rotation settings", detailRegionGo.transform);
            Kit.Fill(swrap, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, btn));
            var sh = swrap.AddComponent<HorizontalLayoutGroup>(); sh.childControlWidth = sh.childControlHeight = true; sh.childForceExpandWidth = sh.childForceExpandHeight = true;
            settingsBtn = Kit.Button(swrap.transform, "ROTATION SETTINGS", Kit.Style.Secondary, OpenSettings, 0f, IconId.SlidersHorizontal);
            Flex(settingsBtn);

            reason = KitControls.Status(ActionRow, StatusKind.Info, "");
            startBtn = Kit.Button(ActionRow, "START ROTATION (00)", Kit.Style.Primary, () => MatchScreen.StartRotation(), 380, IconId.Play);   // sized for the count (0.78.4 shot: "(3)" wrapped)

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
            string mode = eff.Mode ?? (GameManager.GetDefaultGameMode() != null ? GameManager.GetDefaultGameMode().name : "");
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
            detail.Set(Lookup.MapName(e.Map), caption2, DetailBody(e, eff, map), art);
        }

        // The entry's effective settings in words, where they come from, and the shared armies (Nick 12 Dec).
        static string DetailBody(MapListEntry e, MatchSettings eff, MapEntryData map)
        {
            var lines = new List<string>();
            if (map == null) lines.Add("Not installed: this entry is skipped when the rotation plays. It is never replaced by another map.");
            lines.Add(Summary(e.Map, eff) + "  ·  " + LengthWord(eff) + "  ·  " + TeamWord(eff));
            lines.Add("Bots: " + BotsWord(eff.Bots0, map) + " / " + BotsWord(eff.Bots1, map));
            int own = e.Over.OverrideCount;
            lines.Add(own == 0 ? "Settings: the rotation defaults (added with Add Maps)." : "Settings: " + own + (own == 1 ? " own setting" : " own settings") + " over the rotation defaults.");
            lines.Add("Armies & Mutators: the current configuration, shared by all matches in the rotation.");
            return string.Join("\n", lines.ToArray());
        }

        static string LengthWord(MatchSettings s) { var l = MatchScreen.LengthLabels(); return l[Mathf.Clamp(s.Length ?? 1, 0, l.Length - 1)]; }
        static string TeamWord(MatchSettings s) { int t = s.Team ?? 0; try { return t < 0 ? "Spectate" : GameManager.instance.GetTeamName(t); } catch { return ""; } }
        static string BotsWord(int? v, MapEntryData map) => v.HasValue ? v.Value.ToString() : "Auto (" + (map != null ? map.metaData.suggestedBots / 2 : 15) + ")";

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

        void Changed(int focusId)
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
            MapBrowser.Show("ADD MAPS", "For: the working rotation  ·  added maps use the rotation defaults (Add to Rotation on Match copies a configured match instead)", true, maps =>
            {
                if (maps.Count == 0) return;
                var ids = Q.AddMaps(maps.Select(m => m.sceneName), MatchScreen.Current);
                Changed(ids.Count > 0 ? ids[ids.Count - 1] : 0);
                Toast.Show("Added " + ids.Count + (ids.Count == 1 ? " map" : " maps") + " with the rotation defaults  ·  " + Q.Count + (Q.Count == 1 ? " match" : " matches"));
            }, null, () => { if (!Q.Empty) rows.Focus(0); }, "ADD SELECTED");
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
                new KeyValuePair<string, Action>("Change map", () => MapBrowser.Show("CHOOSE MAP", "For: Rotation / Match " + (Q.IndexOf(id) + 1).ToString("00") + "  ·  replaces only its map, its settings stay", false, maps =>
                {
                    if (maps.Count == 0 || Q.Entry(id) == null) return;
                    Q.Entry(id).Map = maps[0].sceneName; Q.Dirty = true; Changed(id);
                }, e.Map, () => FocusId(id), "REPLACE MAP")),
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

        // ---------- saved map lists (UX-03b minimal: load a copy, save as, update; full management is UX-03c) ----------
        void SavedLists()
        {
            var items = new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Load a saved list...", LoadList) };
            if (!Q.Empty)
            {
                items.Add(new KeyValuePair<string, Action>("Save as a new list...", SaveAs));
                var src = Q.LoadedFrom != null ? MapLists.LoadAll().FirstOrDefault(l => l.Name == Q.LoadedFrom) : null;
                if (src != null) items.Add(new KeyValuePair<string, Action>("Update \"" + src.Name + "\"...", () => ConfirmOverwrite(src)));
            }
            ActionMenu.Show("Saved map lists", "Loading copies a list into the working rotation. A saved list changes only when you save it.", items);
        }

        void LoadList()
        {
            var all = MapLists.LoadAll();
            if (all.Count == 0) { Toast.Show("No saved map lists yet. Build a rotation, then Saved Map Lists > Save as a new list."); return; }
            var items = all.Select(l => new KeyValuePair<string, Action>(l.Name + "  (" + l.Entries.Count + ")", () => ConfirmReplace(l))).ToList();
            ActionMenu.Show("Load a saved list", "A copy goes into the working rotation; the saved list itself is not changed.", items);
        }

        void ConfirmReplace(MapList l)
        {
            Action load = () =>
            {
                Q.Load(l);
                Changed(Q.Empty ? 0 : Q.IdAt(0));
                int missing = l.Entries.Count(e => Lookup.Map(e.Map) == null);
                Toast.Show("Loaded \"" + l.Name + "\"  ·  " + l.Entries.Count + (l.Entries.Count == 1 ? " match" : " matches") + (missing > 0 ? "  ·  " + missing + " not installed (skipped)" : ""), 3f);
            };
            if (!Q.NeedsReplaceWarning) { load(); return; }
            ActionMenu.Show("Replace the working rotation?", "It has " + Q.Count + " matches with unsaved changes. They are lost unless you save them first.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Replace with \"" + l.Name + "\"", load),
            });
        }

        void SaveAs()
        {
            RenameBox.Show("Name this map list", Q.LoadedFrom ?? "My rotation", name =>
            {
                name = (name ?? "").Trim();
                if (name.Length == 0) return;
                var existing = MapLists.LoadAll().FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
                if (existing != null) { ConfirmOverwrite(existing); return; }
                var l2 = Q.SaveAs(name);
                MapLists.Save(l2, null);
                Refresh();
                Toast.Show("Saved map list \"" + name + "\"");
            });
        }

        void ConfirmOverwrite(MapList existing)
        {
            ActionMenu.Show("Overwrite \"" + existing.Name + "\"?", "The saved list (" + existing.Entries.Count + " maps) is replaced by the working rotation (" + Q.Count + " matches).", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Overwrite \"" + existing.Name + "\"", () =>
                {
                    var l2 = Q.UpdateOf(existing);
                    l2.Extra = new List<string>(existing.Extra);   // lines the file had that this version doesn't know
                    MapLists.Save(l2, null);
                    Refresh();
                    Toast.Show("Updated \"" + existing.Name + "\"");
                }),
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
