// The few IMGUI helpers still in use (the bottom prompt bar over game menus, and fitted labels for the
// button layout drawing). Menus themselves are uGUI (Kit); IMGUI stays for HUD-style overlays.
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal static class ImguiKit
    {
        static Texture2D white;
        static GUIStyle label, small, glyph;

        internal static void FitLabel(Rect r, string text, GUIStyle style, int size, int minSize)
        {
            var c = new GUIContent(text);
            style.fontSize = size;
            while (style.fontSize > minSize && style.CalcSize(c).x > r.width) style.fontSize--;
            GUI.Label(r, c, style);
            style.fontSize = size;
        }

        static void Round(Rect r, Color c, float radius) => GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        static float Hint(float x, float y, string g, string text, Color c)
        {
            string[] keys = g == "✥" ? new[] { "DAll" } : g.Split(' ');
            if (Glyphs.Get(keys[0]) != null)
            {
                float gx = x;
                foreach (var k in keys)
                {
                    float w = Mathf.Min(48f, Glyphs.Width(k, 28));
                    Glyphs.Draw(new Rect(gx, y - 2, w, 28), k);
                    gx += w + 4;
                }
                float tw0 = small.CalcSize(new GUIContent(text)).x;
                GUI.Label(new Rect(gx + 4, y, tw0 + 4, 24), text, small);
                return gx + 4 + tw0 + 26;
            }
            float gw = Mathf.Max(28, glyph.CalcSize(new GUIContent(g)).x + 16);
            var r = new Rect(x, y, gw, 24);
            Round(r, c, 12);
            glyph.normal.textColor = Color.white;
            GUI.Label(r, g, glyph);
            float tw = small.CalcSize(new GUIContent(text)).x;
            GUI.Label(new Rect(r.xMax + 8, y, tw + 4, 24), text, small);
            return r.xMax + 8 + tw + 28;
        }

        // A rounded bar of button prompts centred at the bottom of the screen (used by the game menus).
        // leftAt >= 0: a footer row starting at that x (reference pixels, 1080 high), no backing pill,
        // centred `fromBottom` px above the bottom edge (the deploy screen's footer).
        internal static void HintBar(List<KeyValuePair<string, string>> items, float leftAt = -1f, float fromBottom = 40f)
        {
            Styles();
            float scale = Screen.height / 1080f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            float total = 0f;
            foreach (var it in items)
            {
                foreach (var k in it.Key.Split(' ')) total += Mathf.Min(48f, Glyphs.Width(k, 28)) + 4;
                total += 4 + small.CalcSize(new GUIContent(it.Value)).x + 26;
            }
            total += 30 - 26;
            var bar = leftAt >= 0f ? new Rect(leftAt - 15, h - fromBottom - 22, total, 44) : new Rect((w - total) / 2f, h - 62, total, 44);
            var bg = Theme.Background;
            if (leftAt < 0f) Round(bar, new Color(bg.r, bg.g, bg.b, 0.88f), 22);
            float x = bar.x + 15;
            foreach (var it in items) x = Hint(x, bar.y + 10, it.Key, it.Value, Theme.Accent);
            GUI.matrix = old;
        }

        static void Styles()
        {
            if (white != null) return;
            white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
            label = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleLeft };
            label.normal.textColor = new Color(0.9f, 0.91f, 0.93f);
            small = new GUIStyle(label) { fontSize = 16, wordWrap = true, alignment = TextAnchor.UpperLeft };
            small.normal.textColor = new Color(0.78f, 0.8f, 0.84f);
            glyph = new GUIStyle(label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
    }
}
