// UX-03c Saved Map Lists (package visual 06), opened from the Rotation workspace. Left: the saved lists. Right: the
// focused list's matches and its management actions. Loading copies a list into the working rotation (confirm before
// replacing unsaved changes); Save As New, Update Existing, Rename and Delete are separate and explicit. Nothing is
// ever saved automatically, and a different list is never overwritten. File format unchanged (MapListFormat).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class SavedListsScreen : KitScreen
    {
        public static readonly SavedListsScreen Instance = new SavedListsScreen();
        static WorkingQueue Q => MatchScreen.Queue;

        List<MapList> lists = new List<MapList>();
        KitList rows, matches;
        MapList shownList;
        Text detailTitle, detailMeta, detailNote, caption;
        GameObject listSide, detailSide, emptyState, detailBody, updateWhy, detailEmpty;
        Button saveNewBtn, updateBtn, renameBtn, deleteBtn, loadBtn;
        NavRegion listRegion, detailRegion;
        const float Split = 0.42f;   // as visual 06

        protected override void Build()
        {
            TitleText.text = "SAVED MAP LISTS";
            SubText.text = "Load a copy, or explicitly save the working rotation.";
            float g = Tokens.Metrics.ColumnGap / 2f, pad = Tokens.Space.XL, btn = Tokens.Metrics.MinimumControlHeight + 8, gap = Tokens.Space.M;

            // ---------- left: the saved lists ----------
            listSide = Kit.Child("Saved lists", Body);
            Kit.Fill(listSide, Vector2.zero, new Vector2(Split, 1), Vector2.zero, new Vector2(-g, 0));
            Kit.Round(Kit.Img(listSide, Theme.Surface, false), Kit.Radius.Panel);
            caption = Kit.Label(listSide.transform, "SAVED LISTS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 32), new Vector2(-pad, -pad));
            var lw = Kit.Child("List", listSide.transform);
            Kit.Fill(lw, Vector2.zero, Vector2.one, new Vector2(pad, pad + btn + gap), new Vector2(-pad, -pad - 44));
            rows = new KitList(lw.transform, "Lists", Tokens.Metrics.CardGap, CreateListRow, BindListRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            emptyState = KitControls.EmptyState(lw.transform, EmptyKind.Empty, "No saved map lists yet", "Build a rotation, then save it here as a new list.");
            Kit.Fill(emptyState, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var sw = Kit.Child("Save new", listSide.transform);
            Kit.Fill(sw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + btn));
            var sh = sw.AddComponent<HorizontalLayoutGroup>(); sh.childControlWidth = sh.childControlHeight = true; sh.childForceExpandWidth = sh.childForceExpandHeight = true;
            saveNewBtn = Kit.Button(sw.transform, "SAVE WORKING ROTATION AS NEW", Kit.Style.Secondary, SaveAsNew, 0f, IconId.Save, true);
            saveNewBtn.GetComponent<LayoutElement>().flexibleWidth = 1;

            // ---------- right: the focused list ----------
            detailSide = Kit.Child("List details", Body);
            Kit.Fill(detailSide, new Vector2(Split, 0), Vector2.one, new Vector2(g, 0), Vector2.zero);
            Kit.Round(Kit.Img(detailSide, Theme.Surface, false), Kit.Radius.Panel);
            detailEmpty = KitControls.EmptyDetail(detailSide.transform, "No list selected");
            detailBody = Kit.Child("Body", detailSide.transform);
            Kit.Fill(detailBody, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            detailTitle = Kit.Label(detailBody.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 44), new Vector2(-pad, -pad));
            KitFitLabel.Attach(detailTitle);   // names as typed (content names keep their case)
            detailMeta = Kit.Label(detailBody.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 76), new Vector2(-pad, -pad - 48));
            var mw = Kit.Child("Matches", detailBody.transform);
            Kit.Fill(mw, Vector2.zero, Vector2.one, new Vector2(pad, pad + btn + gap + 92), new Vector2(-pad, -pad - 88));
            matches = new KitList(mw.transform, "Matches", Tokens.Space.S, CreateMatchRow, BindMatchRow);
            Kit.Fill(matches.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            detailNote = Kit.Label(detailBody.transform, "Loading creates a working copy. Changes do not update the saved list unless you choose Update Existing.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad + btn + gap + 36), new Vector2(-pad, pad + btn + gap + 88));
            detailNote.horizontalOverflow = HorizontalWrapMode.Wrap; detailNote.verticalOverflow = VerticalWrapMode.Truncate;
            var uw = Kit.Child("Update reason", detailBody.transform);
            Kit.Fill(uw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad + btn + gap), new Vector2(-pad, pad + btn + gap + 30));
            updateWhy = KitControls.Status(uw.transform, StatusKind.Info, "");
            Kit.Fill(updateWhy, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var aw = Kit.Child("Actions", detailBody.transform);
            Kit.Fill(aw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + btn));
            var ah = aw.AddComponent<HorizontalLayoutGroup>(); ah.spacing = gap;
            ah.childControlWidth = ah.childControlHeight = true; ah.childForceExpandWidth = ah.childForceExpandHeight = true;
            updateBtn = Kit.Button(aw.transform, "UPDATE EXISTING", Kit.Style.Secondary, () => UpdateExisting(shownList), 0f, IconId.RefreshCw, true);
            renameBtn = Kit.Button(aw.transform, "RENAME", Kit.Style.Secondary, () => Rename(shownList), 0f);
            deleteBtn = Kit.Button(aw.transform, "DELETE...", Kit.Style.Secondary, () => ConfirmDelete(shownList), 0f, IconId.Trash2, true);
            foreach (var b in new[] { updateBtn, renameBtn, deleteBtn }) b.GetComponent<LayoutElement>().flexibleWidth = 1;

            loadBtn = Kit.Button(ActionRow, "LOAD COPY", Kit.Style.Primary, () => OnPrimary(), 280, IconId.Folder, true);

            listRegion = listSide.AddComponent<NavRegion>(); listRegion.Title = "SAVED LISTS"; listRegion.Caption = caption;
            detailRegion = detailSide.AddComponent<NavRegion>(); detailRegion.Title = "LIST";
            detailRegion.Also.Add(ActionRow);   // LOAD COPY is reachable from the list actions, as Start Rotation on Rotation
        }

        public static void Show() { Instance.Open(); }

        public override void OnShown()
        {
            Reload(Q.LoadedFrom);
        }

        // Reads the folder again (after every change) and focuses the named list, else the first.
        void Reload(string focus, int fallback = 0)
        {
            lists = MapLists.LoadAll();
            rows.SetCount(lists.Count);
            bool none = lists.Count == 0;
            emptyState.SetActive(none);
            rows.Rect.gameObject.SetActive(!none);
            detailBody.SetActive(!none);
            detailEmpty.SetActive(none);
            caption.text = "SAVED LISTS  /  " + lists.Count;
            Kit.SetEnabled(saveNewBtn, !Q.Empty, Kit.Style.Secondary);
            int i = focus != null ? lists.FindIndex(l => string.Equals(l.Name, focus, StringComparison.OrdinalIgnoreCase)) : -1;
            if (i < 0) i = Mathf.Clamp(fallback, 0, Mathf.Max(0, lists.Count - 1));
            shownList = null;
            if (!none) { rows.Focus(i); ShowList(lists[i]); }
            else { ShowList(null); if (!Q.Empty) MenuNav.RequestFocus(saveNewBtn.gameObject); }
        }

        MapList Focused() { int i = rows.IndexOf(MenuNav.CurrentFocus); return i >= 0 && i < lists.Count ? lists[i] : null; }

        void ShowList(MapList l)
        {
            shownList = l;
            Kit.SetEnabled(loadBtn, l != null && l.Entries.Count > 0, Kit.Style.Primary);
            if (l == null) return;
            bool source = string.Equals(l.Name, Q.LoadedFrom, StringComparison.OrdinalIgnoreCase);
            KitFitLabel.SetText(detailTitle, l.Name);
            detailMeta.text = WorkspaceModel.ListMeta(l.Entries.Count, source, source && Q.Dirty);
            matches.SetCount(l.Entries.Count);
            bool can = WorkspaceModel.CanUpdate(l.Name, Q.LoadedFrom, Q.Count);
            Kit.SetEnabled(updateBtn, can, Kit.Style.Secondary);
            Kit.SetEnabled(renameBtn, true, Kit.Style.Secondary);
            Kit.SetEnabled(deleteBtn, true, Kit.Style.Secondary);
            // Why Update is unavailable, in words (an explicit disabled reason).
            string why = can ? "Update Existing replaces this list with the working rotation (" + WorkspaceModel.ListCount(Q.Count) + ")."
                : Q.Empty ? "The working rotation is empty, so there is nothing to update this list with."
                : "Update Existing only saves into the list the working rotation was loaded from.";
            KitControls.SetStatus(updateWhy, StatusKind.Info, why);
        }

        // ---------- rows ----------
        GameObject CreateListRow(RectTransform parent)
        {
            var go = Kit.Child("RF Saved List", parent);
            go.AddComponent<LayoutElement>().preferredHeight = Tokens.Metrics.MinimumControlHeight + Tokens.Space.M;
            var b = Kit.MakeCard(go, Theme.Interactive);
            Kit.Round(go.GetComponent<Image>(), Kit.Radius.Control);
            var n = Kit.Label(go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0.7f, 1), new Vector2(Tokens.Space.L, 0), Vector2.zero);
            n.name = "Name"; KitFitLabel.Attach(n);
            var c = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.7f, 0), Vector2.one, Vector2.zero, new Vector2(-Tokens.Space.L, 0));
            c.name = "Count";
            b.onClick.AddListener(() => { int i = rows.IndexOf(go); if (i >= 0 && i < lists.Count) { ShowList(lists[i]); MenuNav.FocusRegion(detailRegion); } });
            return go;
        }

        void BindListRow(GameObject go, int i)
        {
            var l = lists[i];
            KitFitLabel.SetText(go.transform.Find("Name").GetComponent<Text>(), l.Name);
            go.transform.Find("Count").GetComponent<Text>().text = WorkspaceModel.ListCount(l.Entries.Count);
        }

        // A list's matches: read-only rows (number, map, mode · time). Not focusable; the right stick scrolls them.
        GameObject CreateMatchRow(RectTransform parent)
        {
            var go = Kit.Child("Match", parent);
            go.AddComponent<LayoutElement>().preferredHeight = Tokens.Metrics.MinimumControlHeight + Tokens.Space.XS;
            Kit.Round(Kit.Img(go, Theme.Interactive, false), Kit.Radius.Control);
            var num = Kit.Label(go.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0, 1), new Vector2(Tokens.Space.L, 0), new Vector2(Tokens.Space.L + 40, 0));
            num.name = "Num";
            var n = Kit.Label(go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0.6f, 1), new Vector2(Tokens.Space.L + 44, 0), Vector2.zero);
            n.name = "Map"; KitFitLabel.Attach(n);
            var s = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.6f, 0), Vector2.one, Vector2.zero, new Vector2(-Tokens.Space.L, 0));
            s.name = "Summary";
            return go;
        }

        void BindMatchRow(GameObject go, int i)
        {
            if (shownList == null || i >= shownList.Entries.Count) return;
            var e = shownList.Entries[i];
            bool installed = Lookup.Map(e.Map) != null;
            go.transform.Find("Num").GetComponent<Text>().text = (i + 1).ToString("00");
            var n = go.transform.Find("Map").GetComponent<Text>();
            KitFitLabel.SetText(n, Lookup.MapName(e.Map));
            n.color = installed ? Theme.TextPrimary : Theme.TextDisabled;
            go.transform.Find("Summary").GetComponent<Text>().text = installed ? RotationScreen.Summary(e.Map, shownList.Effective(e)) : "Not installed · skipped, never replaced";
        }

        // ---------- actions ----------
        public override bool OnPrimary()
        {
            var l = shownList;
            if (l == null || l.Entries.Count == 0) return true;
            RotationScreen.Instance.LoadCopy(l, () => Close());
            return true;
        }

        void SaveAsNew() { AskName("Save as a new list", Q.LoadedFrom ?? "My rotation"); }

        void AskName(string heading, string suggestion)
        {
            if (Q.Empty) { Toast.Show("The working rotation is empty. Add matches first."); return; }
            RenameBox.Show(heading, suggestion, name =>
            {
                name = (name ?? "").Trim();
                if (name.Length == 0) return;
                if (WorkspaceModel.NameTaken(name, lists.Select(x => x.Name)))
                {
                    // Save As never overwrites another list (spec 5): choose another name, or use Update Existing.
                    Toast.Show("A list named \"" + name + "\" already exists. Choose another name.", 3f);
                    AskName(heading, name);
                    return;
                }
                MapLists.Save(Q.SaveAs(name), null);
                Toast.Show("Saved map list \"" + name + "\"  ·  " + WorkspaceModel.ListCount(Q.Count));
                Reload(name);
                RotationScreen.Instance.Changed(0);
            });
        }

        void UpdateExisting(MapList l)
        {
            if (l == null || !WorkspaceModel.CanUpdate(l.Name, Q.LoadedFrom, Q.Count)) return;
            ActionMenu.Show("Update \"" + l.Name + "\"?", "The saved list (" + WorkspaceModel.ListCount(l.Entries.Count) + ") is replaced by the working rotation (" + WorkspaceModel.ListCount(Q.Count) + ").", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Update \"" + l.Name + "\"", () =>
                {
                    var l2 = Q.UpdateOf(l);
                    l2.Extra = new List<string>(l.Extra);   // lines the file had that this version doesn't know
                    MapLists.Save(l2, null);
                    Toast.Show("Updated \"" + l.Name + "\"");
                    Reload(l.Name);
                    RotationScreen.Instance.Changed(0);
                }),
            });
        }

        void Rename(MapList l)
        {
            if (l == null) return;
            string old = l.Name;
            RenameBox.Show("Rename \"" + old + "\"", old, name =>
            {
                name = (name ?? "").Trim();
                if (name.Length == 0 || name == old) return;
                if (WorkspaceModel.NameTaken(name, lists.Select(x => x.Name), old))
                {
                    Toast.Show("A list named \"" + name + "\" already exists. Choose another name.", 3f);
                    return;
                }
                l.Name = name;
                MapLists.Save(l, null);   // writes the new file, then removes the old one
                if (string.Equals(Q.LoadedFrom, old, StringComparison.OrdinalIgnoreCase)) Q.LoadedFrom = name;
                Toast.Show("Renamed to \"" + name + "\"");
                Reload(name);
            });
        }

        void ConfirmDelete(MapList l)
        {
            if (l == null) return;
            ActionMenu.Show("Delete \"" + l.Name + "\"?", "The saved list file is removed. The working rotation is not changed.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Delete \"" + l.Name + "\"", () =>
                {
                    MapLists.Delete(l);
                    if (string.Equals(Q.LoadedFrom, l.Name, StringComparison.OrdinalIgnoreCase)) Q.LoadedFrom = null;   // nothing left to update
                    Toast.Show("Deleted \"" + l.Name + "\"");
                    Reload(null, lists.IndexOf(l));   // the list that took its place (or the one before)
                }),
            });
        }

        // ---------- screen contract ----------
        public override void Tick()
        {
            if (Kit.Top != this) return;
            var f = Focused();
            if (f != null && f != shownList) ShowList(f);
            caption.color = MenuNav.CurrentRegion == listRegion ? Theme.TextPrimary : Theme.TextSecondary;
        }

        public override bool OnBack()
        {
            if (MenuNav.CurrentRegion == detailRegion && lists.Count > 0)
            {
                int i = shownList != null ? lists.IndexOf(shownList) : 0;
                rows.Focus(Mathf.Max(0, i));
                return true;
            }
            Close();
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            var l = Focused();
            if (pad.Pressed(Btn.Y) && l != null) { Rename(l); return true; }
            if (pad.Pressed(Btn.X) && l != null) { ConfirmDelete(l); return true; }
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            bool onList = rows.IndexOf(focus) >= 0;
            p.Add(new KeyValuePair<string, string>("A", onList ? "Actions" : "Select"));
            if (onList) { p.Add(new KeyValuePair<string, string>("Y", "Rename")); p.Add(new KeyValuePair<string, string>("X", "Delete")); }
            if (shownList != null && shownList.Entries.Count > 0) p.Add(new KeyValuePair<string, string>("Start", "Load copy"));
            p.Add(new KeyValuePair<string, string>("B", onList ? "Back to Rotation" : "Back"));
        }
    }
}
