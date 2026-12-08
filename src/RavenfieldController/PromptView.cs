// One prompt drawn in uGUI (Kit footers, tab rows, captions): glyphs for the connected controller,
// keycaps for keyboard and mouse, "Hold" and "+" for held and combined buttons. It redraws itself when
// the player switches device or controller family, so prompts built once stay correct.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class PromptView : MonoBehaviour
    {
        string spec, label;
        PromptDevice shown = (PromptDevice)(-1);
        LayoutElement le;
        public float Height = Tokens.Metrics.GlyphVisibleHeight;

        // Adds a prompt to a HorizontalLayoutGroup row. label null = glyphs only (e.g. LB / RB beside tabs).
        public static PromptView Make(RectTransform row, string spec, string label) => Make(row, spec, label, Tokens.Metrics.GlyphVisibleHeight);

        public static PromptView Make(RectTransform row, string spec, string label, float height)
        {
            var go = Kit.Child("Prompt " + spec, row);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = Tokens.Space.XS + 2; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var v = go.AddComponent<PromptView>();
            v.le = go.AddComponent<LayoutElement>();
            v.spec = spec; v.label = label; v.Height = height;
            v.Refresh();
            return v;
        }

        void Update() { if (Glyphs.Device != shown) Refresh(); }

        // Changes the label (e.g. Details / Hide details) and redraws.
        public void SetLabel(string l) { if (l == label) return; label = l; Refresh(); }

        void Refresh()
        {
            shown = Glyphs.Device;
            for (int i = transform.childCount - 1; i >= 0; i--) { var c = transform.GetChild(i).gameObject; c.SetActive(false); Destroy(c); }
            var parts = PromptModel.Parts(spec, shown);
            le.ignoreLayout = parts == null;
            if (parts == null) return;
            var rt = (RectTransform)transform;
            foreach (var p in parts) Part(rt, p, Height);
            if (label != null)
            {
                var t = Kit.Txt(Kit.Child("Label", transform), label, Tokens.TypeScale.Body - 1, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft);
                var tle = t.gameObject.AddComponent<LayoutElement>(); tle.preferredWidth = t.preferredWidth + 2; tle.preferredHeight = Height;
            }
        }

        internal static void Part(RectTransform row, PromptPart p, float h)
        {
            switch (p.Kind)
            {
                case PartKind.Glyph:
                    var tex = Glyphs.Get(p.Button);
                    if (tex != null)
                    {
                        var go = Kit.Child("Glyph " + p.Button, row);
                        var img = go.AddComponent<Image>(); img.sprite = Kit.Sprite(tex); img.preserveAspect = true; img.raycastTarget = false;
                        var gle = go.AddComponent<LayoutElement>(); gle.preferredHeight = h; gle.preferredWidth = h * tex.width / Mathf.Max(1f, tex.height);
                    }
                    else Keycap(row, p.Text, h);   // art missing: the button's printed name
                    break;
                case PartKind.Key: Keycap(row, p.Text, h); break;
                default:
                    var t = Kit.Txt(Kit.Child(p.Kind.ToString(), row), p.Text, Tokens.TypeScale.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter);
                    var ple = t.gameObject.AddComponent<LayoutElement>(); ple.preferredWidth = t.preferredWidth + 2; ple.preferredHeight = h;
                    break;
            }
        }

        // Keyboard key or mouse button: a small rounded Thumbnail cap with the key name.
        internal static void Keycap(RectTransform row, string text, float h)
        {
            var go = Kit.Child("Key " + text, row);
            Kit.Img(go, Theme.Thumbnail, true);
            var t = Kit.Label(go.transform, text, Tokens.TypeScale.SmallStatus - 1, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0));
            var le = go.AddComponent<LayoutElement>(); le.preferredHeight = h; le.preferredWidth = Mathf.Max(h, t.preferredWidth + 18);
        }
    }
}
