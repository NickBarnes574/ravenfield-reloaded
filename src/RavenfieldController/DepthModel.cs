// Depth and motion rules that are pure math (approved by Nick 27 Dec 2026; docs/UI_DESIGN_SYSTEM.md 2 and 9), so
// tests/run.sh can check them without Unity: one light from above, soft shadows, easing. KitDepth and KitMotion apply them.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // One textured rectangle, y up. A = alpha (0..1) of the shadow or light it draws.
    internal struct DepthQuad { public float X0, Y0, X1, Y1, U0, V0, U1, V1, A; }

    internal enum DepthLevel { Item, Panel, Window }

    internal static class DepthModel
    {
        // The atlas behind rf_round: the rounded fill, a soft shadow and the light top edge side by side, so an item with
        // its shadow is still one mesh with one texture. Each tile has its edge pixels repeated around it (Pad).
        public const int Tile = 64, Pad = 2, AtlasW = 3 * (Tile + 2 * Pad), AtlasH = Tile + 2 * Pad;
        public const int FillX = Pad, ShadowX = FillX + Tile + 2 * Pad, LightX = ShadowX + Tile + 2 * Pad;
        const float ShadowBorder = 31f;                                   // the 2 px in the middle are the core
        const float LightWidth = 2f;                                      // about 1 canvas unit at the control radius

        // Alpha of an atlas pixel.
        public static float Pixel(int px, int py)
        {
            int cell = Math.Min(2, px / (Tile + 2 * Pad));
            int x = Clamp(px - cell * (Tile + 2 * Pad) - Pad), y = Clamp(py - Pad);
            return cell == 0 ? Fill(x, y) : cell == 1 ? Shadow(x, y) : Light(x, y);
        }
        static int Clamp(int v) => Math.Max(0, Math.Min(Tile - 1, v));

        // Distance past the inner corner circle's center lines, 0 along the straight parts.
        static float Past(float p, float inset) => Math.Max(0f, Math.Max(inset - p - 0.5f, p + 0.5f - (Tile - inset)));
        static float Fill(int x, int y)
        {
            const float r = KitModel.SpriteCorner;
            float dx = Past(x, r), dy = Past(y, r);
            return Clamp01(r - (float)Math.Sqrt(dx * dx + dy * dy) + 0.5f);
        }
        static float Shadow(int x, int y)
        {
            float dx = Past(x, ShadowBorder), dy = Past(y, ShadowBorder);
            float t = Clamp01((float)Math.Sqrt(dx * dx + dy * dy) / ShadowBorder);
            return Smooth(1f - t);
        }
        // The edge that catches the light: full along the top, fading out around the two top corners.
        static float Light(int x, int y)
        {
            const float r = KitModel.SpriteCorner;
            float up = y + 0.5f - (Tile - r);
            if (up <= 0f) return 0f;
            float dx = Past(x, r), d = (float)Math.Sqrt(dx * dx + up * up), edge = r - d;
            return Clamp01(edge + 0.5f) * Clamp01(LightWidth - edge + 0.5f) * Clamp01(up / Math.Max(d, 0.01f));
        }

        // Items smaller than this (scroll thumbs, slider parts) stay flat.
        public const float MinSize = 20f;
        public static DepthLevel LevelOf(float radius) => radius >= Tokens.Metrics.ModalRadius ? DepthLevel.Window : radius >= Tokens.Metrics.PanelRadius ? DepthLevel.Panel : DepthLevel.Item;

        // blur, drop and strength of a level's shadow; lift 0..1 = how far an item is raised by the highlight.
        public static void ShadowOf(DepthLevel level, float lift, out float blur, out float drop, out float alpha)
        {
            if (level == DepthLevel.Window) { blur = Tokens.Depth.WindowBlur; drop = Tokens.Depth.WindowDrop; alpha = Tokens.Depth.WindowShadow; return; }
            if (level == DepthLevel.Panel) { blur = Tokens.Depth.PanelBlur; drop = Tokens.Depth.PanelDrop; alpha = Tokens.Depth.PanelShadow; return; }
            blur = Lerp(Tokens.Depth.ItemBlur, Tokens.Depth.FocusBlur, lift);
            drop = Lerp(Tokens.Depth.ItemDrop, Tokens.Depth.FocusDrop, lift);
            alpha = Lerp(Tokens.Depth.ItemShadow, Tokens.Depth.FocusShadow, lift);
        }

        // The shadow around a rounded rect: a 9-slice without its middle, which the rect itself covers. hollow = the rect is
        // see-through (HUD panels), so the shadow is also cut away behind it, except in its four rounded-off corners.
        public static void AddShadow(List<DepthQuad> into, float x0, float y0, float x1, float y1, float radius, float blur, float drop, float alpha, bool hollow = false)
        {
            int first = into.Count;
            float w = x1 - x0 + 2f * blur, h = y1 - y0 + 2f * blur;
            float b = Math.Min(blur + Math.Max(blur, radius), Math.Min(w, h) / 2f);
            Slice(into, x0 - blur, y0 - blur - drop, w, h, b, ShadowX, ShadowBorder, alpha, false);
            if (!hollow) return;
            float c = 0.3f * radius;    // a rounded corner leaves its square empty this far in along the diagonal
            Cut(into, first, x0 + c, y0, x1 - c, y1);
            Cut(into, first, x0, y0 + c, x1, y1 - c);
        }

        // Takes a rectangle out of the quads from `first` on.
        static void Cut(List<DepthQuad> l, int first, float x0, float y0, float x1, float y1)
        {
            for (int i = l.Count - 1; i >= first; i--)
            {
                var q = l[i];
                float a = Math.Max(q.X0, x0), b = Math.Min(q.X1, x1), c = Math.Max(q.Y0, y0), d = Math.Min(q.Y1, y1);
                if (a >= b || c >= d) continue;
                l.RemoveAt(i);
                Piece(l, q, q.X0, q.Y0, q.X1, c); Piece(l, q, q.X0, d, q.X1, q.Y1);     // under and over the hole
                Piece(l, q, q.X0, c, a, d); Piece(l, q, b, c, q.X1, d);                 // left and right of it
            }
        }
        static void Piece(List<DepthQuad> l, DepthQuad q, float x0, float y0, float x1, float y1)
        {
            if (x1 - x0 <= 0.001f || y1 - y0 <= 0.001f) return;
            float w = q.X1 - q.X0, h = q.Y1 - q.Y0;
            l.Add(new DepthQuad
            {
                X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, A = q.A,
                U0 = Lerp(q.U0, q.U1, (x0 - q.X0) / w), U1 = Lerp(q.U0, q.U1, (x1 - q.X0) / w),
                V0 = Lerp(q.V0, q.V1, (y0 - q.Y0) / h), V1 = Lerp(q.V0, q.V1, (y1 - q.Y0) / h),
            });
        }

        // The light top edge of the same rect: only the top row of its 9-slice.
        public static void AddLight(List<DepthQuad> into, float x0, float y0, float x1, float y1, float multiplier, float alpha)
        {
            float w = x1 - x0, h = y1 - y0;
            float b = Math.Min(KitModel.SpriteBorder / Math.Max(0.01f, multiplier), Math.Min(w, h) / 2f);   // as uGUI squeezes the fill's border
            Slice(into, x0, y0, w, h, b, LightX, KitModel.SpriteBorder, alpha, true);
        }

        static void Slice(List<DepthQuad> into, float x, float y, float w, float h, float b, int tileX, float texBorder, float alpha, bool topOnly)
        {
            for (int row = topOnly ? 2 : 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    if (row == 1 && col == 1) continue;
                    var q = new DepthQuad
                    {
                        X0 = x + At(col, w, b), X1 = x + At(col + 1, w, b), Y0 = y + At(row, h, b), Y1 = y + At(row + 1, h, b),
                        U0 = (tileX + At(col, Tile, texBorder)) / AtlasW, U1 = (tileX + At(col + 1, Tile, texBorder)) / AtlasW,
                        V0 = (Pad + At(row, Tile, texBorder)) / AtlasH, V1 = (Pad + At(row + 1, Tile, texBorder)) / AtlasH, A = alpha,
                    };
                    if (q.X1 - q.X0 > 0.001f && q.Y1 - q.Y0 > 0.001f) into.Add(q);
                }
        }
        static float At(int i, float size, float border) => i == 0 ? 0f : i == 1 ? border : i == 2 ? size - border : size;

        // A fill's channel at height t (0 bottom, 1 top): a little toward white at the top, a little darker at the bottom, the
        // hue unchanged. bright = saturated or light fills (the orange and white ones), which need more to show at all.
        public static float Shade(float channel, float t, bool bright)
        {
            float k = bright ? Tokens.Depth.TopLightBright : Tokens.Depth.TopLight;
            return Lerp(channel * Tokens.Depth.BottomShade, channel + (1f - channel) * k, Clamp01(t));
        }
        public static bool Bright(float r, float g, float b) => Math.Max(r, Math.Max(g, b)) > 0.6f;

        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float Smooth(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
    }

    internal static class MotionModel
    {
        // Fast at first, settling at the end: everything that slides or rises.
        public static float Ease(float t) { t = 1f - DepthModel.Clamp01(t); return 1f - t * t * t; }

        // 0..1 toward its goal in `ms`, linear; Ease shapes it.
        public static float Step(float now, bool on, float dt, float ms) => DepthModel.Clamp01(now + (on ? dt : -dt) * 1000f / ms);

        // Full-screen fades: slow at both ends.
        public static float Smooth(float t) => DepthModel.Smooth(t);

        // A press: fully down for PressMs, then back up in the same time. since = seconds since the press.
        public static float Press(float since)
        {
            float ms = since * 1000f;
            return ms < 0f || ms >= 2f * Tokens.Motion.PressMs ? 0f : ms <= Tokens.Motion.PressMs ? 1f : 2f - ms / Tokens.Motion.PressMs;
        }

        // Where a tab's page comes from: +1 from the right, -1 from the left, 0 when unknown.
        public static int Side(int from, int to) => from < 0 || to < 0 || from == to ? 0 : to > from ? 1 : -1;

        // The red part of a health bar: stays for a moment after a hit, then drains to the new value; never below it. The
        // whole move is over in ValueMs. from = where it stood at the hit.
        const float Wait = 0.3f;    // share of ValueMs it stays put
        public static float Drain(float from, float value, float since)
        {
            if (from <= value) return value;
            float t = (since * 1000f / Tokens.Motion.ValueMs - Wait) / (1f - Wait);
            return DepthModel.Lerp(from, value, DepthModel.Smooth(t));
        }

        // A number that just changed: 1 at once, 0 after ms.
        public static float Fade(float since, float ms) => since < 0f ? 0f : DepthModel.Clamp01(1f - since * 1000f / ms);
    }

    internal static class TitleModel
    {
        // The title font has the Latin alphabets only. Text with other letters (Cyrillic, Chinese), or with no letters or
        // digits at all (a star), stays in the text font, so one name is never drawn in two fonts.
        const string Missing = "\u0114\u0115\u012C\u0132\u0138\u013F\u0149\u014E";
        public static bool Covers(string s)
        {
            if (string.IsNullOrEmpty(s)) return true;
            bool any = false;
            foreach (char c in s)
            {
                if (!char.IsLetterOrDigit(c)) continue;
                any = true;
                if ((c > 0x17E && (c < 0x218 || c > 0x21B)) || Missing.IndexOf(c) >= 0) return false;
            }
            return any;
        }

        // Its letters are narrow, so it is set larger than the token size and still takes less width than bold Roboto.
        public static int Size(int size) => (int)Math.Round(size * Tokens.TypeScale.TitlePercent / 100f);

        // Its digits have different widths: a counter keeps room for its widest digit so nothing beside it moves.
        public const float WidestDigit = 0.459f;
        public static float NumberWidth(int digits, int fontSize) => (float)Math.Ceiling(digits * WidestDigit * fontSize) + 1f;
    }
}
