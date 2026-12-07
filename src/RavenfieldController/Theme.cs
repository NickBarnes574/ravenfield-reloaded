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

        // In-match screens (deploy now; HUD, tactical map and match lifecycle later): flatter and more muted
        // than the menu palette above, from Nick's v0.44 wireframe spec. Menu screens keep the palette above.
        public static class Tactical
        {
            public static readonly Color Screen = Hex(0x161A1E);
            public static readonly Color Panel = Hex(0x21242C);
            public static readonly Color Card = Hex(0x2E343D);
            public static readonly Color CardUnavailable = Hex(0x232830);
            public static readonly Color CardSelected = Hex(0x393E4A);
            public static readonly Color Thumb = Hex(0x464E59);
            public static readonly Color Text = Hex(0xF2F3F5);
            public static readonly Color TextSecondary = Hex(0xA1A8B3);
            public static readonly Color TextDisabled = Hex(0x686E78);
            public static readonly Color Eagle = Hex(0x5B9AF5);
            public static readonly Color Raven = Hex(0xE45454);
            public static readonly Color Neutral = Hex(0xA1A8B3);
            public static readonly Color Accent = Hex(0xFFAA2F);
            public static readonly Color OnColor = Hex(0x171A1F);   // letters on markers, text on the accent button
            public static readonly Color Warning = Hex(0xE6B76A);  // contested points (spec: Warning)
            public static readonly Color Destructive = Raven;

            // Muted team colours for the vanilla defaults; a custom team colour is shown as chosen.
            public static Color TeamColor(int team, Color gameColor, Color builtIn)
            {
                if (team < 0 || team > 1) return Neutral;
                bool vanilla = Mathf.Abs(gameColor.r - builtIn.r) + Mathf.Abs(gameColor.g - builtIn.g) + Mathf.Abs(gameColor.b - builtIn.b) < 0.03f;
                return vanilla ? (team == 0 ? Eagle : Raven) : gameColor;
            }
        }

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
