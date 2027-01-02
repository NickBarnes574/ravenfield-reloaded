// A scrolling list of setting rows (label left, value right) driven by SettingDefs. Used by the MATCH
// tab and the map list editor. Rows are re-bound in place, so focus and scroll survive every change.
// Values set in this layer (overrides) get an accent dot and accent value; inherited ones stay white.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class SettingsPanel
    {
        public readonly KitList Rows;
        public readonly List<SettingDef> Defs = new List<SettingDef>();
        public Action Changed;   // after any value change made through the panel
        // UX-01 (v0.75.1): rows change directly (A toggles, left/right step) instead of A-to-edit. Settings and
        // Match turn this on; the other panels keep edit mode until the pilot is verified.
        public bool Direct;
        // UX-02 (0.76.3, Nick 11 Dec): graphical rows on the same row and the same input contract: a switch for
        // toggles (A flips), a slider for bounded numbers (track, fill, thumb, value; left/right step, hold repeats, mouse drags; no editing mode), a value between arrows for
        // choices, "value >" for routes, a button for actions, and a second line for state. Set in the constructor
        // (rows are created there). Settings and the F9 gallery use it.
        public readonly bool Graphic;

        public SettingsPanel(Transform parent, bool graphic = false)
        {
            Graphic = graphic;
            Rows = new KitList(parent, "Rows", 6, Create, (go, i) => Bind(go, Defs[i]));
        }

        public SettingDef DefOf(GameObject go) { int i = Rows.IndexOf(go); return i >= 0 && i < Defs.Count ? Defs[i] : null; }

        // Replace the rows, keeping focus on the row with the same label if there is one.
        public void Set(IEnumerable<SettingDef> defs)
        {
            var focusLabel = DefOf(MenuNav.CurrentFocus)?.Label;
            int focusIndex = Rows.IndexOf(MenuNav.CurrentFocus);
            Defs.Clear();
            Defs.AddRange(defs);
            Rows.SetCount(Defs.Count);
            if (focusLabel != null)
            {
                // UX-01 focus restore: the same row by label, else the row now at the same place (never top-left).
                var labels = new List<string>(); foreach (var d in Defs) labels.Add(d.Header ? null : d.Label);
                int i = InteractionModel.RestoreIndex(labels, focusLabel, focusIndex);
                while (i >= 0 && i < Defs.Count && Defs[i].Header) i = i + 1 < Defs.Count ? i + 1 : -1;
                if (i >= 0) MenuNav.RequestFocus(Rows.Row(i));
            }
        }

        public void Refresh() => Rows.Refresh();

        void Done() { Rows.Refresh(); Changed?.Invoke(); }

        // A value row (‹ value ›) that the pad edits through MenuNav's edit mode: A, then left/right, then A or B.
        public bool EditableHere(SettingDef d) => !Direct && Editable(d);
        public static bool Editable(SettingDef d) => d != null && !d.Header && d.Change != null && d.Activate == null && (d.Locked == null || d.Locked() == null);

        // The footer prompt for a value row: the pad presses A to edit it (v0.63.0); the keyboard keeps the arrows.
        public void AddPrompts(List<KeyValuePair<string, string>> p, SettingDef d)
        {
            if (d == null) return;
            if (Direct) { InteractionModel.Prompts(d.Kind, d.IsOn != null && d.IsOn(), d.RouteLabel, p); return; }
            AddPrompt(p, d);
        }

        public static void AddPrompt(List<KeyValuePair<string, string>> p, SettingDef d)
        {
            if (d == null || d.Change == null) return;
            p.Add(UiInput.UsingPad && Editable(d) ? new KeyValuePair<string, string>("A", "Change") : new KeyValuePair<string, string>("DLR", "Change"));
        }

        // Left/right on a value row, when not in edit mode. Returns true if it was used. With the pad, left/right
        // only move the highlight (v0.63.0): A starts editing (MenuNav), so a sideways move never changes a value.
        public bool Direction(GameObject focus, Vector2 d)
        {
            if (d.x == 0f) return false;
            var def = DefOf(focus);
            if (def == null || def.Change == null) return false;
            if (Direct) return false;   // MenuNav already handled it (KitValueRow.Input)
            if (UiInput.UsingPad) return false;   // locked rows too: A explains why (v0.63.3)
            def.Change(d.x > 0 ? 1 : -1);
            Done();
            return true;
        }

        // UX-01 direct input on a row. Returns true when the row owns the input (so it never also moves focus).
        public bool Handle(SettingDef d, RowInput input)
        {
            if (d == null) return false;
            var kind = d.Kind;
            bool on = d.IsOn != null && d.IsOn();
            var o = InteractionModel.Outcome(kind, input, on);
            switch (o)
            {
                case RowOutcome.Flip:
                case RowOutcome.SetOff:
                case RowOutcome.SetOn:
                case RowOutcome.StepUp: d.Change(1); Done(); break;
                case RowOutcome.StepDown: d.Change(-1); Done(); break;
                case RowOutcome.Activate: d.Activate(); break;
                case RowOutcome.ExplainLock: { string why = d.Locked != null ? d.Locked() : null; if (why != null) Toast.Show(why); break; }
                case RowOutcome.OpenList: OpenList(d); break;
            }
            return input == RowInput.A || InteractionModel.OwnsSideways(kind);
        }

        // Long choice: every option in an action menu, the current one marked; picking one steps there.
        void OpenList(SettingDef d)
        {
            var names = d.Choices();
            int cur = d.ChoiceIndex != null ? d.ChoiceIndex() : -1;
            var items = new List<KeyValuePair<string, Action>>();
            for (int i = 0; i < names.Length; i++)
            {
                int target = i;
                items.Add(new KeyValuePair<string, Action>((i == cur ? "✓  " : "") + names[i], () =>
                {
                    int now = d.ChoiceIndex != null ? d.ChoiceIndex() : cur;
                    int steps = target - now;
                    for (int k = 0; k < Math.Abs(steps); k++) d.Change(steps > 0 ? 1 : -1);
                    Done();
                }));
            }
            ActionMenu.Show(d.Label, items);
        }

        public bool Reset(GameObject focus, bool toast = true)
        {
            var def = DefOf(focus);
            if (def == null || def.Reset == null) return false;
            def.Reset();
            Done();
            if (toast) Toast.Show(def.Label + " reset");
            return true;
        }

        GameObject Create(RectTransform parent)
        {
            var go = Kit.Child("RF Setting", parent);
            go.AddComponent<LayoutElement>().preferredHeight = Tokens.Metrics.SettingsRowHeight;
            var b = Kit.MakeCard(go, Theme.Interactive);
            var l = Kit.Label(go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(-380, 0));
            l.name = "Label"; l.supportRichText = true;
            Kit.Label(go.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-420, 0), new Vector2(-22, 0)).name = "Value";
            if (Graphic) AddGraphics(go);
            b.onClick.AddListener(() => { var d = DefOf(go); if (d == null) return; if (d.Activate != null) d.Activate(); else if (d.Change != null) { d.Change(1); Done(); } });
            var vr = go.AddComponent<KitValueRow>();
            vr.Editable = () => EditableHere(DefOf(go));
            vr.Direct = () => Direct && DefOf(go) != null;
            vr.Input = i => Handle(DefOf(go), i);
            vr.Step = dir => { var d = DefOf(go); if (d != null && d.Change != null) { d.Change(dir); Done(); } };
            go.AddComponent<KitRightClick>().action = () => { var d = DefOf(go); if (d != null && d.Change != null) { d.Change(-1); Done(); } };
            if (Graphic)
            {
                // UX-02 slider (0.76.5): click or drag on the track sets the value (mouse); the pad and keys keep left/right.
                var ks = go.transform.Find("Slider").GetComponent<KitSlider>();
                ks.OnFraction = f =>
                {
                    var d = DefOf(go);
                    if (d == null || d.SetFraction == null || (d.Locked != null && d.Locked() != null)) return;
                    if (MenuNav.CurrentFocus != go) MenuNav.RequestFocus(go);
                    d.SetFraction(f); Done();
                };
            }
            return go;
        }

        // Sizes in canvas units at the 1080p reference (spec 7.1 row anatomy); colors are tokens only.
        // UI Kit 2.0 (UX-03a): switch and slider sizes are tokens now (58 x 32 switch, 8 px track, 22 px thumb).
        const float HeadRise = 14;   // keeps a heading clear of the focus ring round the row below it
        const float SwitchW = Tokens.Metrics.SwitchWidth, SwitchH = Tokens.Metrics.SwitchHeight, Edge = 22, Gap = 18;
        // Slider (Nick 11 Dec, UX-02 follow-up): track, fill, thumb and the value; no chevrons. Same 1080p reference units.
        const float TrackW = 320, TrackH = Tokens.Metrics.SliderTrackHeight, Thumb = Tokens.Metrics.SliderThumbDiameter, SliderValueW = 110, HitH = 40;

        static void AddGraphics(GameObject go)
        {
            var sub = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(Edge, 6), new Vector2(-380, -30));
            sub.name = "Sub"; sub.supportRichText = true;
            var sw = KitControls.Switch(go.transform);   // UI Kit 2.0 switch, shared with list items
            Kit.Fill(sw, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-Edge - SwitchW, -SwitchH / 2), new Vector2(-Edge, SwitchH / 2));
            var sl = Kit.Child("Slider", go.transform);
            Kit.Fill(sl, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-Edge - SliderValueW - Gap - TrackW, -HitH / 2), new Vector2(-Edge - SliderValueW - Gap, HitH / 2));
            Kit.Img(sl, Theme.Clear, false).raycastTarget = true;   // the mouse target: taller than the track so it's easy to hit
            var track = Kit.Child("Track", sl.transform);
            Kit.Fill(track, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -TrackH / 2), new Vector2(0, TrackH / 2));
            Pill(track, Theme.Track);
            var sfill = Kit.Child("Fill", track.transform);
            Pill(sfill, Theme.SwitchOn);
            var thumb = Kit.Child("Thumb", sl.transform);
            var ti = thumb.AddComponent<Image>(); ti.sprite = Skin.Knob(); ti.color = Theme.TextPrimary; ti.raycastTarget = false;
            // Route rows: a chevron icon instead of the text "›" (Kit 2.0 route row).
            var chev = Icons.Place(go.transform, IconId.ChevronRight, new Vector2(1, 0.5f), new Vector2(-Edge + 4, 0), 24f, Theme.TextSecondary);
            if (chev != null) chev.gameObject.name = "Chevron";
            var ks = sl.AddComponent<KitSlider>(); ks.Track = (RectTransform)track.transform;
            sl.SetActive(false);
            var chip = Kit.Child("Chip", go.transform);
            chip.transform.SetSiblingIndex(go.transform.Find("Value").GetSiblingIndex());   // behind the value text
            Kit.Img(chip, Theme.Divider, true);
            sw.SetActive(false); chip.SetActive(false);
        }


        void Bind(GameObject go, SettingDef d)
        {
            var label = go.transform.Find("Label").GetComponent<Text>();
            var value = go.transform.Find("Value").GetComponent<Text>();
            var img = go.GetComponent<Image>();
            var b = go.GetComponent<Button>();
            go.GetComponent<LayoutElement>().preferredHeight = d.Header ? 52 : Tokens.Metrics.SettingsRowHeight;   // headers stay a little shorter than rows
            if (d.Header)
            {
                label.text = d.Label; label.fontSize = TS.SectionLabel; label.fontStyle = FontStyle.Bold; label.color = Theme.TextSecondary; label.alignment = TextAnchor.LowerLeft;
                value.text = ""; img.color = Theme.Clear; b.interactable = false;
                if (Graphic) HideGraphics(go, label, value);
                label.rectTransform.offsetMin = new Vector2(Edge, HeadRise);
                return;
            }
            label.rectTransform.offsetMin = new Vector2(Edge, 0);
            b.interactable = true; img.color = Theme.Interactive;
            bool over = d.Overridden;
            string locked = d.Locked != null ? d.Locked() : null;
            label.text = over ? "●  " + d.Label : d.Label;   // changed here: a dot and the full-strength value (spec 6.2: text or icon, not color alone)
            label.fontSize = TS.Body; label.fontStyle = FontStyle.Normal; label.color = Theme.TextPrimary; label.alignment = TextAnchor.MiddleLeft;
            string v = d.Value != null ? d.Value() : "";
            // Graphical rows say "Locked: why" below the label, so the word isn't repeated beside it (the two ran into each other in narrow panels).
            value.text = locked != null ? (Graphic ? v : v + "   ·   LOCKED") : d.Activate != null ? v + "  ›" : d.Change != null ? "‹  " + v + "  ›" : v;
            // UX-02: not applied yet. The word, not only a color (spec 6.2); Warning = pending, as elsewhere.
            if (!Graphic && d.IsChanged != null && d.IsChanged()) { value.supportRichText = true; value.text = Theme.Rich(Tokens.Colors.Warning) + "UNSAVED</color>   " + value.text; }
            value.color = locked != null ? Theme.TextDim : Theme.TextPrimary;
            if (locked != null) label.color = Theme.TextDim;
            if (Graphic) BindGraphics(go, d, label, value, locked, v);
        }

        static Image Pill(GameObject go, Color c)
        {
            var i = go.AddComponent<Image>(); i.sprite = Skin.Pill(); i.type = Image.Type.Sliced; i.color = c; i.raycastTarget = false;
            i.pixelsPerUnitMultiplier = KitModel.PillMultiplier(Tokens.Metrics.SliderTrackHeight);   // round caps on the 8 px track
            return i;
        }

        static void HideGraphics(GameObject go, Text label, Text value)
        {
            go.transform.Find("Switch").gameObject.SetActive(false);
            var chev = go.transform.Find("Chevron"); if (chev != null) chev.gameObject.SetActive(false);
            go.transform.Find("Slider").gameObject.SetActive(false);
            go.transform.Find("Chip").gameObject.SetActive(false);
            go.transform.Find("Sub").GetComponent<Text>().text = "";
            label.rectTransform.offsetMin = new Vector2(Edge, 0); label.rectTransform.offsetMax = new Vector2(-380, 0);
            value.rectTransform.offsetMin = new Vector2(-420, 0); value.rectTransform.offsetMax = new Vector2(-Edge, 0);
            value.alignment = TextAnchor.MiddleRight;
        }

        // The graphical variant of a bound row. Same words as the plain row, so nothing depends on color alone.
        static void BindGraphics(GameObject go, SettingDef d, Text label, Text value, string locked, string v)
        {
            HideGraphics(go, label, value);
            var sub = go.transform.Find("Sub").GetComponent<Text>();
            bool changed = d.IsChanged != null && d.IsChanged();
            string subText = changed ? Theme.Rich(Tokens.Colors.Warning) + "●  Unsaved</color>" : locked != null ? "Locked: " + locked : d.Sub != null ? d.Sub() : null;
            if (!string.IsNullOrEmpty(subText))
            {
                sub.text = subText;
                label.rectTransform.offsetMin = new Vector2(Edge, 18);   // the label moves up; the second line sits below it
            }
            var kind = d.Kind;
            float dim = locked != null ? 0.45f : 1f;
            if (d.IsAction && d.Activate != null)
            {
                var chip = go.transform.Find("Chip");
                chip.gameObject.SetActive(true);
                value.text = v.ToUpperInvariant();
                float w = Mathf.Clamp(value.preferredWidth + 2 * Edge, 120, 400);
                Kit.Fill(chip.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-Edge / 2 - w, -19), new Vector2(-Edge / 2, 19));
                chip.GetComponent<Image>().color = Theme.Alpha(Theme.Divider, dim);
                value.alignment = TextAnchor.MiddleCenter;
                value.rectTransform.offsetMin = new Vector2(-Edge / 2 - w, 0); value.rectTransform.offsetMax = new Vector2(-Edge / 2, 0);
                return;
            }
            if (d.Activate != null && locked == null)
            {
                // Route (opens a page, list or editor): the value, then a chevron icon (Kit 2.0). Text "›" if no icon.
                var chev = go.transform.Find("Chevron");
                if (chev != null)
                {
                    chev.gameObject.SetActive(true);
                    value.text = v;
                    value.rectTransform.offsetMax = new Vector2(-Edge - 28, 0);
                }
                return;
            }
            if (kind == RowKind.Toggle || (kind == RowKind.Locked && d.IsToggle))
            {
                bool on = d.IsOn != null && d.IsOn();
                var sw = go.transform.Find("Switch");
                sw.gameObject.SetActive(true);
                KitControls.SetSwitch(sw.gameObject, on, locked != null);   // Kit 2.0: Track off, SwitchOn on, white thumb
                value.text = on ? "On" : "Off";
                value.rectTransform.offsetMax = new Vector2(-Edge - SwitchW - 14, 0);
                return;
            }
            float frac = d.Fraction != null ? d.Fraction() : -1f;
            if ((kind == RowKind.Number || (kind == RowKind.Locked && d.IsNumber)) && frac >= 0f)
            {
                // Slider (Kit 2.0): Track-colored track, SwitchOn fill up to the value, white thumb; disabled = all dimmed.
                // The value stays as text beside it (spec 6.2: not color or position alone).
                frac = Mathf.Clamp01(frac);
                var sl = go.transform.Find("Slider");
                sl.gameObject.SetActive(true);
                var track = sl.Find("Track");
                track.GetComponent<Image>().color = Theme.Alpha(Theme.Track, dim);
                var fill = track.Find("Fill");
                Kit.Fill(fill.gameObject, Vector2.zero, new Vector2(frac, 1), Vector2.zero, Vector2.zero);
                fill.GetComponent<Image>().color = Theme.Alpha(Theme.SwitchOn, dim);
                fill.gameObject.SetActive(frac > 0f);
                var thumb = sl.Find("Thumb");
                Kit.Fill(thumb.gameObject, new Vector2(frac, 0.5f), new Vector2(frac, 0.5f), new Vector2(-Thumb / 2, -Thumb / 2), new Vector2(Thumb / 2, Thumb / 2));
                thumb.GetComponent<Image>().color = Theme.Alpha(Theme.TextPrimary, dim);
                value.text = v;   // locked: the dimmed slider + the "Locked: why" line below the label say it
                value.rectTransform.offsetMin = new Vector2(-Edge - SliderValueW, 0);
            }
        }

    }

    // UX-02 slider (0.76.5): mouse press and drag on a slider's hit area report where along the track it is (0..1).
    internal class KitSlider : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public RectTransform Track;
        public Action<float> OnFraction;

        void At(PointerEventData e)
        {
            if (Track == null || OnFraction == null || e.button != PointerEventData.InputButton.Left) return;
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Track, e.position, e.pressEventCamera, out lp)) return;
            var r = Track.rect;
            if (r.width <= 0f) return;
            OnFraction(Mathf.Clamp01((lp.x - r.xMin) / r.width));
        }

        public void OnPointerDown(PointerEventData e) => At(e);
        public void OnDrag(PointerEventData e) => At(e);
    }

    // Marks a row that MenuNav edits in place: A starts editing, left/right call Step, A / B / up / down stop.
    internal class KitValueRow : MonoBehaviour
    {
        public Func<bool> Editable;
        public Action<int> Step;
        // UX-01 direct rows: MenuNav sends A and left/right here; returns true when the row used the input.
        public Func<bool> Direct;
        public Func<RowInput, bool> Input;
        public bool IsDirect => Direct != null && Direct() && Input != null;
    }
}
