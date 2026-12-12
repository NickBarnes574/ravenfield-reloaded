// UX-03b (0.78.4, board 04): the rotation entry editor. Its own screen over the Rotation workspace, built from
// the same Battlefield + Match Settings parts as Match (MatchBuilder), working on a temporary entry draft keyed
// by the entry's stable id (QueueEdit). Save Entry commits only that entry; Cancel Edit discards; a dirty Back,
// Cancel or tab switch asks Save / Discard / Keep editing with Keep editing focused. Nothing here launches, and
// the standalone draft and saved lists are never touched. Also edits the rotation defaults (id 0, no map).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class RotationEntryEditor : KitScreen
    {
        public static readonly RotationEntryEditor Instance = new RotationEntryEditor();
        static WorkingQueue Q => MatchScreen.Queue;

        MatchBuilder builder;
        QueueEdit edit;
        GameObject pending, shared;

        public static void Show(int id)
        {
            var ed = Q.BeginEdit(id);
            if (ed == null) return;
            Instance.edit = ed;
            Instance.Open();
        }

        public static void ShowDefaults()
        {
            Instance.edit = Q.BeginEdit(0);
            Instance.Open();
        }

        int Index => edit == null || edit.IsDefaults ? -1 : Q.IndexOf(edit.Id);

        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            builder = new MatchBuilder(this)
            {
                Settings = () => edit.Settings,
                Map = () => edit.Map,
                SetMap = m => edit.Map = m,
                HasMap = () => edit != null && !edit.IsDefaults,
                Context = () => WorkspaceModel.EditContext(Index),
                EntryIndex = () => Index,
                Changed = RefreshState,
            };
            // Under the list: the pending count and the shared armies line (two status lines, no buttons).
            builder.Build(Body, 28 * 2 + Tokens.Space.S);
            var col = Kit.Child("Status", builder.SettingsBottom);
            Kit.Fill(col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S; v.childAlignment = TextAnchor.LowerLeft;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;
            pending = KitControls.Status(col.transform, StatusKind.Info, "");
            shared = KitControls.Status(col.transform, StatusKind.Info, "Armies & Mutators: the current configuration, shared by all matches in the rotation.");

            Kit.Button(ActionRow, "CANCEL EDIT", Kit.Style.Secondary, () => Guard(null), 220);
            Kit.Button(ActionRow, "SAVE ENTRY", Kit.Style.Primary, () => Finish(true), 260, IconId.Check, true);
            builder.Regions[1].Also.Add(ActionRow);
        }

        public override void OnShown()
        {
            // The workspace tabs stay visible with Rotation current (board 04); switching guards the edit.
            MatchScreen.BuildHubTabs(TabRow, this);
            builder.Refresh();
            RefreshState();
            builder.FocusSettings();
        }

        void RefreshState()
        {
            int n = Changes();
            SubText.text = WorkspaceModel.EditContext(Index).ToUpperInvariant() + "   ·   " + (edit.IsDefaults ? "Changes affect maps added with Add Maps that follow the defaults." : "Changes affect only this entry. The standalone match and saved lists are unchanged.");
            KitControls.SetStatus(pending, n > 0 ? StatusKind.Pending : StatusKind.Info, WorkspaceModel.PendingChanges(n), n > 0 ? (Color?)Theme.Warning : null);
            builder.Panel.Refresh();
            UpdatePrompts();
        }

        // Pending changes against what is stored: changed settings, plus the map.
        int Changes()
        {
            if (edit == null) return 0;
            var now = edit.IsDefaults ? Q.List.Defaults : Q.Effective(edit.Id);
            if (now == null) return 0;
            int n = MatchSettings.Diff(now, edit.Settings).OverrideCount;
            // Diff counts what the edit sets; also count what it cleared.
            int back = MatchSettings.Diff(edit.Settings, now).OverrideCount;
            n = Math.Max(n, back);
            if (!edit.IsDefaults && Q.Entry(edit.Id) != null && Q.Entry(edit.Id).Map != edit.Map) n++;
            return n;
        }

        bool Dirty => edit != null && Q.EditChanged(edit);

        void Finish(bool save)
        {
            if (edit == null) { Close(); return; }
            int id = edit.Id;
            bool changed = save && Dirty;
            string label = edit.IsDefaults ? "the rotation defaults" : "match " + (Q.IndexOf(id) + 1).ToString("00");
            if (save) Q.Commit(edit);
            edit = null;
            Close();
            if (Kit.Top == RotationScreen.Instance) RotationScreen.Instance.Returned(id);   // restore the opener
            if (save) Toast.Show(changed ? "Saved changes to " + label : "No changes to " + label);
        }

        // Any way out with pending changes asks first; Keep editing is focused (the safe default).
        internal void Guard(Action then)
        {
            if (edit == null || !Dirty) { Finish(false); then?.Invoke(); return; }
            string label = edit.IsDefaults ? "the rotation defaults" : "match " + (Q.IndexOf(edit.Id) + 1).ToString("00");
            ActionMenu.Show("Save changes to " + label + "?", WorkspaceModel.PendingChanges(Changes()) + ". The standalone match and saved lists are unchanged either way.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Save changes", () => { Finish(true); then?.Invoke(); }),
                new KeyValuePair<string, Action>("Discard changes", () => { Finish(false); then?.Invoke(); }),
                new KeyValuePair<string, Action>("Keep editing", null),
            }, 2);
        }

        public override void Tick() { builder.Tick(); }

        public override bool OnPrimary() { Finish(true); return true; }   // Save Entry; never a launch
        public override bool OnTab(int dir) { MatchScreen.HubTab(this, dir); return true; }   // HubTab guards the edit
        public override bool OnDirection(Vector2 d) => builder.OnDirection(d);

        public override bool OnBack()
        {
            if (builder.BackToCard()) return true;
            Guard(null);
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (builder.OnInput(pad, focus)) return true;
            if (pad.Pressed(Btn.Back))
            {
                ActionMenu.Show(WorkspaceModel.EditContext(Index), new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Save entry", () => Finish(true)),
                    new KeyValuePair<string, Action>("Cancel edit", () => Guard(null)),
                });
            }
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (!builder.Prompts(p, focus)) p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("LT RT", "Section"));
            p.Add(new KeyValuePair<string, string>("Start", "Save entry"));
            p.Add(new KeyValuePair<string, string>("B", builder.InSection ? "Sections" : "Cancel edit"));
        }
    }
}
