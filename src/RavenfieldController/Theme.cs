using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    // One palette for every Reloaded screen (Kit screens, the Skin reskin, MenuNav, Mod Settings).
    // Values are what ends up on screen: Selectable tints never multiply them (see Block).
    public static class Theme
    {
        static Color Hex(int rgb, float a = 1f) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a); }

        public static readonly Color Background = Hex(0x101319);
        public static readonly Color Surface = Hex(0x1B2028);
        public static readonly Color Interactive = Hex(0x2A2F3A);
        public static readonly Color InteractiveHi = Hex(0x363C49);
        public static readonly Color Accent = Hex(0xFFAA2B);
        public static readonly Color Success = Hex(0x4BDA80);
        public static readonly Color Destructive = Hex(0xE55353);
        public static readonly Color Text = Hex(0xF2F3F5);
        public static readonly Color TextSecondary = Hex(0xA1A8B3);
        public static readonly Color TextDim = Hex(0x8B929E);
        public static readonly Color Disabled = Hex(0x454C59);
        public static readonly Color OnAccent = Background;

        public static Color Alpha(Color c, float a) { c.a = a; return c; }

        // Selectable tints with multiplier 1. Dark fills brighten on hover; light/saturated fills
        // (the accent, red) would clip toward yellow/white if brightened, so they only dim when pressed.
        public static ColorBlock Block(ColorBlock cb, bool brightFill)
        {
            cb.normalColor = Color.white;
            cb.selectedColor = Color.white;
            cb.highlightedColor = brightFill ? Color.white : new Color(1.35f, 1.35f, 1.35f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.5f);
            cb.colorMultiplier = 1f;
            return cb;
        }

        public static bool IsBright(Color c) { return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 0.6f && c.a > 0.5f; }

        public static void Apply(Selectable s, Color fill) { s.colors = Block(s.colors, IsBright(fill)); }
    }
}
