// A scrolling list of setting rows (label left, value right) driven by SettingDefs. Used by the MATCH
// tab and the map list editor. Rows are re-bound in place, so focus and scroll survive every change.
// Values set in this layer (overrides) get an accent dot and accent value; inherited ones stay white.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class SettingsPanel
    {
        public readonly KitList Rows;
        public readonly List<SettingDef> Defs = new List<SettingDef>();
        public Action Changed;   // after any value change made through the panel

        public SettingsPanel(Transform parent)
        {
            Rows = new KitList(parent, "Rows", 6, Create, (go, i) => Bind(go, Defs[i]));
        }

        public SettingDef DefOf(GameObject go) { int i = Rows.IndexOf(go); return i >= 0 && i < Defs.Count ? Defs[i] : null; }

        // Replace the rows, keeping focus on the row with the same label if there is one.
        public void Set(IEnumerable<SettingDef> defs)
        {
            var focusLabel = DefOf(MenuNav.CurrentFocus)?.Label;
            Defs.Clear();
            Defs.AddRange(defs);
            Rows.SetCount(Defs.Count);
            if (focusLabel != null) { int i = Defs.FindIndex(d => d.Label == focusLabel); if (i >= 0) MenuNav.RequestFocus(Rows.Row(i)); }
        }

        public void Refresh() => Rows.Refresh();

        void Done() { Rows.Refresh(); Changed?.Invoke(); }

        // Left/right on a value row. Returns true if it was used.
        public bool Direction(GameObject focus, Vector2 d)
        {
            if (d.x == 0f) return false;
            var def = DefOf(focus);
            if (def == null || def.Change == null) return false;
            def.Change(d.x > 0 ? 1 : -1);
            Done();
            return true;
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
            b.onClick.AddListener(() => { var d = DefOf(go); if (d == null) return; if (d.Activate != null) d.Activate(); else if (d.Change != null) { d.Change(1); Done(); } });
            go.AddComponent<KitRightClick>().action = () => { var d = DefOf(go); if (d != null && d.Change != null) { d.Change(-1); Done(); } };
            return go;
        }

        static void Bind(GameObject go, SettingDef d)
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
                return;
            }
            b.interactable = true; img.color = Theme.Interactive;
            bool over = d.Overridden;
            string locked = d.Locked != null ? d.Locked() : null;
            label.text = over ? "●  " + d.Label : d.Label;   // changed here: a dot and the full-strength value (spec 6.2: text or icon, not color alone)
            label.fontSize = TS.Body; label.fontStyle = FontStyle.Normal; label.color = Theme.TextPrimary; label.alignment = TextAnchor.MiddleLeft;
            string v = d.Value != null ? d.Value() : "";
            value.text = locked != null ? v + "   ·   LOCKED" : d.Activate != null ? v + "  ›" : d.Change != null ? "‹  " + v + "  ›" : v;
            value.color = locked != null ? Theme.TextDim : Theme.TextPrimary;
            if (locked != null) label.color = Theme.TextDim;
        }
    }
}
