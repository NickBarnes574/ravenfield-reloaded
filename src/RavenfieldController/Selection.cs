// Confirmed selection on a card (docs/UI_DESIGN_SYSTEM.md 6.1.1, UI Kit 2.0 D1): the card's own neutral fill, a thin
// green outline (SelectedOutline) and a green check. Focus is separate: MenuNav draws the Accent ring around
// whatever has focus. When a selected card has focus it keeps the check and its green outline stays inside the
// Accent ring, so both states read at once (Kit 2.0 render 03). Focus and selection can coexist.
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class SelectionMark : MonoBehaviour
    {
        internal Image outline, check;
        internal bool on;

        void LateUpdate()
        {
            if (outline == null) return;
            bool show = on;   // UI Kit 2.0: the green outline stays when focused too (inside the Accent ring)
            if (outline.enabled != show) outline.enabled = show;
        }
    }

    internal static class Selection
    {
        // Default check position: top right corner, inside the card.
        public static readonly Vector2 TopRight = new Vector2(1, 1);
        static readonly Vector2 Inset = new Vector2(-10, -10);

        // Marks a card selected or not. offFill = the card's fill when not selected (Interactive for most cards).
        public static void Mark(GameObject card, bool on, Color offFill) { Mark(card, on, offFill, TopRight, Inset); }

        // anchor/pos place the check (its pivot is the anchor), for cards whose top right corner is taken.
        public static void Mark(GameObject card, bool on, Color offFill, Vector2 anchor, Vector2 pos)
        {
            if (card == null) return;
            var m = card.GetComponent<SelectionMark>() ?? Build(card);
            var crt = (RectTransform)m.check.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = anchor; crt.anchoredPosition = pos;
            var img = card.GetComponent<Image>();
            // UI Kit 2.0 (D1, Nick 11 Dec): the card keeps its neutral fill; the green outline and check say "selected".
            if (img != null && img.color != offFill) img.color = offFill;
            m.on = on;
            if (m.check.enabled != on) m.check.enabled = on;
            if (!on && m.outline != null && m.outline.enabled) m.outline.enabled = false;
            // Keep the marks on top of content added later (without touching the hierarchy every frame).
            int last = card.transform.childCount - 1;
            if (m.check.transform.GetSiblingIndex() != last) { if (m.outline != null) m.outline.transform.SetAsLastSibling(); m.check.transform.SetAsLastSibling(); }
        }

        public static bool IsMarked(GameObject card)
        {
            var m = card != null ? card.GetComponent<SelectionMark>() : null;
            return m != null && m.on;
        }

        static SelectionMark Build(GameObject card)
        {
            var m = card.AddComponent<SelectionMark>();
            m.outline = Child(card, "RF Selected Outline", Kit.RingFor(card, Tokens.Metrics.SelectedOutline));
            m.outline.type = Image.Type.Sliced;
            var ort = m.outline.rectTransform;
            ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one; ort.offsetMin = ort.offsetMax = Vector2.zero;
            m.check = Child(card, "RF Selected Check", Skin.Check());
            m.check.rectTransform.sizeDelta = new Vector2(Tokens.Metrics.CheckIndicator, Tokens.Metrics.CheckIndicator);
            m.outline.enabled = m.check.enabled = false;
            return m;
        }

        static Image Child(GameObject card, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = card.layer;
            go.transform.SetParent(card.transform, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var img = go.AddComponent<Image>();
            img.sprite = sprite; img.color = Theme.SelectedOutline; img.raycastTarget = false;
            return img;
        }
    }
}
