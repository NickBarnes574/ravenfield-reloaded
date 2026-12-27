// The few IMGUI helpers still in use (the bottom prompt bar over game menus, and fitted labels for the
// button layout drawing). Menus themselves are uGUI (Kit); IMGUI stays for HUD-style overlays.
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal static class ImguiKit
    {
        static Texture2D white;
        static GUIStyle label, small, keycap, help;

        // Base style for all drawn text: the menus' Roboto instead of IMGUI's built-in Arial (0.85.20.66), so prompts,
        // messages, wheels and the PDA read as the same interface. Copy it: new GUIStyle(ImguiKit.Label).
        static GUIStyle baseLabel;
        internal static GUIStyle Label
        {
            get
            {
                if (baseLabel == null) baseLabel = new GUIStyle(GUI.skin.label) { font = Kit.Font };
                return baseLabel;
            }
        }

        internal static void FitLabel(Rect r, string text, GUIStyle style, int size, int minSize)
        {
            var c = new GUIContent(text);
            style.fontSize = size;
            while (style.fontSize > minSize && style.CalcSize(c).x > r.width) style.fontSize--;
            GUI.Label(r, c, style);
            style.fontSize = size;
        }

        // KitDepth's look for boxes drawn in IMGUI (Notifications): the same atlas, light and shadow. IMGUI has no vertex colors, so
        // the shading is a small ramp texture.
        static readonly List<DepthQuad> quads = new List<DepthQuad>();
        internal static void Raised(Rect r, Color c, float alpha, float radius, bool shadow = true)
        {
            if (Event.current.type != EventType.Repaint) return;
            var tex = Skin.Round().texture;
            var keep = GUI.color;
            quads.Clear();
            if (shadow)
            {
                float blur, drop, a;
                DepthModel.ShadowOf(DepthModel.LevelOf(radius), 0f, out blur, out drop, out a);
                DepthModel.AddShadow(quads, 0f, 0f, r.width, r.height, radius, blur, drop, a * alpha, true);
            }
            foreach (var q in quads) Quad(r, q, tex, Color.black);
            GUI.color = Color.white;
            GUI.DrawTexture(r, Ramp(c), ScaleMode.StretchToFill, true, 0, Theme.White(alpha), 0, radius);
            quads.Clear();
            DepthModel.AddLight(quads, 0f, 0f, r.width, r.height, KitModel.Multiplier(radius), Tokens.Depth.EdgeLight * alpha);
            foreach (var q in quads) Quad(r, q, tex, Color.white);
            GUI.color = keep;
        }
        // A fill color shaded from top to bottom, as a small texture (one per color).
        static readonly Dictionary<Color, Texture2D> ramps = new Dictionary<Color, Texture2D>();
        static Texture2D Ramp(Color c)
        {
            Texture2D t;
            if (ramps.TryGetValue(c, out t) && t != null) return t;
            const int n = 32;
            t = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            {
                float at = (y + 0.5f) / n; var p = Color.white;
                p.r = DepthModel.Shade(c.r, at, false); p.g = DepthModel.Shade(c.g, at, false); p.b = DepthModel.Shade(c.b, at, false);
                t.SetPixel(0, y, p);
            }
            t.Apply();
            return ramps[c] = t;
        }
        // A DepthQuad of box r (its y runs up, IMGUI's down).
        static void Quad(Rect r, DepthQuad q, Texture tex, Color c)
        {
            GUI.color = Theme.Alpha(c, q.A);
            GUI.DrawTextureWithTexCoords(new Rect(r.x + q.X0, r.yMax - q.Y1, q.X1 - q.X0, q.Y1 - q.Y0), tex, Rect.MinMaxRect(q.U0, q.V0, q.U1, q.V1), true);
        }
        static void Round(Rect r, Color c, float radius) => GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        const float GlyphH = Tokens.Metrics.GlyphVisibleHeight;

        // Width of one prompt part at glyph height (same rules as PromptView in uGUI).
        static float PartWidth(PromptPart p)
        {
            switch (p.Kind)
            {
                case PartKind.Glyph: return Glyphs.Get(p.Button) != null ? Mathf.Min(GlyphH * 1.7f, Glyphs.Width(p.Button, GlyphH)) : KeyWidth(p.Text);
                case PartKind.Key: return KeyWidth(p.Text);
                default: return small.CalcSize(new GUIContent(p.Text)).x + 2;
            }
        }
        static float KeyWidth(string t) => Mathf.Max(GlyphH, keycap.CalcSize(new GUIContent(t)).x + 18);

        static float PromptWidth(List<PromptPart> parts, string text)
        {
            float w = 0f;
            foreach (var p in parts) w += PartWidth(p) + 6;
            return w + 4 + label.CalcSize(new GUIContent(text)).x;
        }

        // Draws one prompt (parts, then its label) with its left edge at x, vertically centred on cy.
        static float Hint(float x, float cy, List<PromptPart> parts, string text)
        {
            foreach (var p in parts)
            {
                float w = PartWidth(p);
                var r = new Rect(x, cy - GlyphH / 2f, w, GlyphH);
                if (p.Kind == PartKind.Glyph && Glyphs.Get(p.Button) != null) Glyphs.Draw(r, p.Button, GUI.color.a);
                else if (p.Kind == PartKind.Glyph || p.Kind == PartKind.Key) { Round(r, Theme.Alpha(Theme.Thumbnail, Theme.Thumbnail.a * GUI.color.a), 8); GUI.Label(r, p.Text, keycap); }
                else GUI.Label(r, p.Text, small);
                x += w + 6;
            }
            float tw = label.CalcSize(new GUIContent(text)).x;
            GUI.Label(new Rect(x + 4, cy - 14, tw + 4, 28), text, label);
            return x + 4 + tw;
        }

        // A rounded bar of button prompts centred at the bottom of the screen (used by the game menus).
        // leftAt >= 0: a footer row starting at that x (reference pixels, 1080 high), no backing pill,
        // centred `fromBottom` px above the bottom edge (the deploy screen's footer).
        // Prompts with no input on the current device (keyboard with no key) are left out.
        internal static void HintBar(List<KeyValuePair<string, string>> items, float leftAt = -1f, float fromBottom = 40f)
        {
            Styles();
            var dev = Glyphs.Device;
            var shown = new List<KeyValuePair<List<PromptPart>, string>>();
            foreach (var it in items) { var parts = PromptModel.Parts(it.Key, dev); if (parts != null) shown.Add(new KeyValuePair<List<PromptPart>, string>(parts, it.Value)); }
            if (shown.Count == 0) return;
            float scale = Screen.height / 1080f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            const float gap = 26f, pad = 16f;
            float total = 0f;
            foreach (var it in shown) total += PromptWidth(it.Key, it.Value) + gap;
            total += 2 * pad - gap;
            var bar = leftAt >= 0f ? new Rect(leftAt - pad, h - fromBottom - 23, total, 46) : new Rect((w - total) / 2f, h - 64, total, 46);
            if (leftAt < 0f) Round(bar, Theme.HudBacking, 23);
            float x = bar.x + pad;
            foreach (var it in shown) x = Hint(x, bar.center.y, it.Key, it.Value) + gap;
            GUI.matrix = old;
        }

        // The same prompts in one centred row without a bar, its middle this far above the lower edge: printed on the PDA's casing.
        // Smaller when there is no room for it between the two sides.
        internal static void HintRow(List<KeyValuePair<string, string>> items, float above, float side)
        {
            Styles();
            var shown = new List<KeyValuePair<List<PromptPart>, string>>();
            const float gap = Tokens.Space.XL; float total = -gap;
            foreach (var it in items)
            {
                var parts = PromptModel.Parts(it.Key, Glyphs.Device); if (parts == null) continue;
                shown.Add(new KeyValuePair<List<PromptPart>, string>(parts, it.Value)); total += PromptWidth(parts, it.Value) + gap;
            }
            if (shown.Count == 0) return;
            float scale = Screen.height / 1080f, w = Screen.width / scale, h = Screen.height / scale, k = Mathf.Min(1f, (w - 2f * side) / total);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width / 2f, (h - above) * scale, 0f), Quaternion.identity, new Vector3(scale * k, scale * k, 1f));
            float x = -total / 2f;
            foreach (var it in shown) x = Hint(x, 0f, it.Key, it.Value) + gap;
            GUI.matrix = old;
        }

        // UX-05b (D6): a transient hold hint, one prompt in the HintBar pill with the hold progress filling its lower
        // edge. Shown only while a hold is under way (Plugin.ViewHoldProgress), never as permanent HUD.
        internal static void HoldHint(string spec, string text, float progress)
        {
            Styles();
            var parts = PromptModel.Parts(spec, Glyphs.Device);
            if (parts == null) return;
            float scale = Screen.height / 1080f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            const float pad = 16f;
            float total = PromptWidth(parts, text) + 2 * pad;
            var bar = new Rect((w - total) / 2f, h - 64, total, 46);
            Round(bar, Theme.HudBacking, 23);
            // Progress track: 4 px (the focus ring width, Tokens) along the pill's lower edge, inset by its radius.
            var track = new Rect(bar.x + 23, bar.yMax - 8, bar.width - 46, 4);
            Round(track, Theme.Alpha(Theme.TextPrimary, 0.18f), 2);
            Round(new Rect(track.x, track.y, track.width * Mathf.Clamp01(progress), track.height), Theme.Accent, 2);
            Hint(bar.x + pad, bar.center.y - 2, parts, text);
            GUI.matrix = old;
        }

        // First-time control hint (ControlHints): the prompt with its title, and one line of help under it. Same pill, place and
        // backing as HoldHint, as a panel (radius 12) because it has two rows.
        internal static void HintCard(string spec, string title, string line, float alpha)
        {
            Styles();
            var parts = PromptModel.Parts(spec, Glyphs.Device);
            if (parts == null) return;
            float scale = Screen.height / 1080f;
            var old = GUI.matrix; var oldColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            GUI.color = Theme.White(alpha);
            float w = Screen.width / scale, h = Screen.height / scale;
            const float pad = Tokens.Space.L, maxW = 620f;      // clear of the health and weapon panels at 16:10 and up
            var c = new GUIContent(line);
            float top = PromptWidth(parts, title), lw = Mathf.Min(maxW, help.CalcSize(c).x + 2f), lh = help.CalcHeight(c, lw);
            float width = Mathf.Max(top, lw) + 2f * pad, height = GlyphH + Tokens.Space.S + lh + 2f * Tokens.Space.M;
            var card = new Rect((w - width) / 2f, h - 18f - height, width, height);      // same bottom edge as the pills
            Round(card, Theme.Alpha(Theme.HudBacking, Theme.HudBacking.a * alpha), Tokens.Metrics.PanelRadius);
            Hint(card.center.x - top / 2f, card.y + Tokens.Space.M + GlyphH / 2f, parts, title);
            GUI.Label(new Rect(card.center.x - lw / 2f, card.yMax - Tokens.Space.M - lh, lw, lh), c, help);
            GUI.matrix = old; GUI.color = oldColor;
        }

        static void Styles()
        {
            if (white != null) return;
            white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
            label = new GUIStyle(Label) { fontSize = Tokens.TypeScale.Body - 1, alignment = TextAnchor.MiddleLeft };
            label.normal.textColor = Theme.TextPrimary;
            small = new GUIStyle(label) { fontSize = Tokens.TypeScale.Secondary, alignment = TextAnchor.MiddleCenter };
            small.normal.textColor = Theme.TextSecondary;
            help = new GUIStyle(small) { wordWrap = true };
            keycap = new GUIStyle(label) { fontSize = Tokens.TypeScale.SmallStatus - 1, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            keycap.normal.textColor = Theme.TextPrimary;
        }
    }
}
