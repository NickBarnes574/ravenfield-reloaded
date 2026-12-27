// UX-04 deployment refinement (proposal 8, visual 04): the cosmetic preset icon picker. Opened from the preset
// editor's ICON row (the existing create/edit flow) and from the preset manager's More menu. A labeled grid of the
// sixteen TacticalIcons loadout icons (four per row) and a preview of the preset with the draft icon. A picks an icon
// (the draft only), Y / Start / SAVE confirms, B / CANCEL leaves without changing anything. Icons are cosmetic: only
// the preset's "icon=" line changes, never its name, equipment or army.
// Focus and selection are the standard Kit 2.0 states here (orange ring; green outline + check): white focus is the
// deploy screen's exception only (Nick 13 Dec).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class PresetIconPicker : KitScreen
    {
        public static readonly PresetIconPicker Instance = new PresetIconPicker();

        string draftIcon, presetName, presetSub;
        Action<string> onConfirm;
        readonly List<KeyValuePair<string, GameObject>> tiles = new List<KeyValuePair<string, GameObject>>();
        Image previewIcon;
        Text previewName, previewSub;

        const float TileW = 200f, TileH = 112f, Gap = 12f, PreviewW = 520f;

        // name / sub = the preset's name and its selector line ("2 / 5 · ACTIVE") for the preview; icon = its stored id.
        public static void Show(string name, string sub, string icon, Action<string> confirmed)
        {
            var e = Instance;
            e.presetName = name ?? ""; e.presetSub = sub ?? ""; e.draftIcon = TacticalIcons.Loadout(icon); e.onConfirm = confirmed;
            if (!e.IsOpen) e.Open();
            e.TitleText.text = "CHOOSE ICON";
            e.SubText.text = e.presetName;
            e.Refresh();
            var f = e.tiles.Find(t => t.Key == e.draftIcon).Value;
            MenuNav.RequestFocus(f != null ? f : e.tiles[0].Value);
        }

        protected override void Build()
        {
            float gridW = 4 * TileW + 3 * Gap;
            var left = Kit.Child("Icons", Body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(gridW + 2 * Tokens.Metrics.CardPadding, 0));
            Kit.Round(Kit.Img(left, Theme.Surface, false), Kit.Radius.Panel);
            float cp = Tokens.Metrics.CardPadding;
            Kit.Label(left.transform, "CHOOSE ICON", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(cp, -cp - 24), new Vector2(-cp, -cp));
            var grid = Kit.Child("Grid", left.transform);
            Kit.Fill(grid, Vector2.zero, Vector2.one, new Vector2(cp, cp), new Vector2(-cp, -cp - 36));
            var gl = grid.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(TileW, TileH); gl.spacing = new Vector2(Gap, Gap);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 4;
            foreach (var id in TacticalIcons.LoadoutIds)
            {
                var go = Kit.Child("RF Icon Tile " + id, grid.transform);
                string pick = id;
                Kit.MakeCard(go, Theme.Interactive).onClick.AddListener(() => Pick(pick));
                Kit.Round(go.GetComponent<Image>(), Kit.Radius.Control);
                var ic = Icons.Place(go.transform, id, new Vector2(0.5f, 1), new Vector2(0, -14), 48, Theme.TextPrimary);
                if (ic == null) Icons.Place(go.transform, TacticalIcons.CustomLoadout, new Vector2(0.5f, 1), new Vector2(0, -14), 48, Theme.TextPrimary);
                Kit.Label(go.transform, TacticalIcons.Label(id), TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(6, 8), new Vector2(-6, 40));
                tiles.Add(new KeyValuePair<string, GameObject>(id, go));
            }

            var right = Kit.Child("Preview", Body);
            Kit.Fill(right, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-PreviewW, 0), Vector2.zero);
            Kit.Round(Kit.Img(right, Theme.Surface, false), Kit.Radius.Panel);
            Kit.Label(right.transform, "PRESET PREVIEW", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(cp, -cp - 24), new Vector2(-cp, -cp));
            var card = Kit.Child("Card", right.transform);
            Kit.Fill(card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(cp, -cp - 36 - 130), new Vector2(-cp, -cp - 36));
            Kit.Round(Kit.Img(card, Theme.InteractiveSelected, false), Kit.Radius.Control);
            previewIcon = Icons.Place(card.transform, TacticalIcons.CustomLoadout, new Vector2(0, 0.5f), new Vector2(24, 0), 72, Theme.TextPrimary);
            if (previewIcon != null) previewIcon.rectTransform.pivot = new Vector2(0, 0.5f);
            previewName = Kit.Label(card.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(120, 0), new Vector2(-cp, -12));
            KitFitLabel.Attach(previewName);
            previewSub = Kit.Label(card.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(120, 12), new Vector2(-cp, -4));
            Kit.Label(right.transform, "Icon is cosmetic only.", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(cp, -cp - 36 - 130 - 56), new Vector2(-cp, -cp - 36 - 130 - 24));
            Kit.Label(right.transform, "Equipment and gameplay remain unchanged.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(cp, -cp - 36 - 130 - 88), new Vector2(-cp, -cp - 36 - 130 - 58));

            Kit.Button(ActionRow, "CANCEL", Kit.Style.Secondary, () => OnBack(), 200);
            Kit.Button(ActionRow, "SAVE ICON", Kit.Style.Primary, () => Confirm(), 220);
        }

        // Capture tour: the highlight on another icon than the selected one (focus vs selection both visible).
        internal static void TourFocus(string id)
        {
            var f = Instance.tiles.Find(t => t.Key == id).Value;
            if (f != null) MenuNav.RequestFocus(f);
        }

        void Pick(string id) { draftIcon = id; Refresh(); }

        void Refresh()
        {
            foreach (var t in tiles) Selection.Mark(t.Value, t.Key == draftIcon, Theme.Interactive);
            if (previewIcon != null) { var sp = Icons.Get(draftIcon); if (sp != null) previewIcon.sprite = sp; }
            if (previewName != null) KitFitLabel.SetText(previewName, presetName);
            if (previewSub != null) previewSub.text = TacticalIcons.Label(draftIcon) + (presetSub.Length > 0 ? "  ·  " + presetSub : "");
        }

        void Confirm()
        {
            var cb = onConfirm; var icon = draftIcon;
            onConfirm = null;
            Close();
            cb?.Invoke(icon);
        }

        public override bool OnBack() { onConfirm = null; Close(); return true; }
        public override bool OnPrimary() { Confirm(); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.Y)) Confirm();
            return false;
        }

        public override void Tick()
        {
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) OnBack();   // like the preset editor: only over deploy
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select icon"));
            p.Add(new KeyValuePair<string, string>("Y", "Save icon"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }
}
