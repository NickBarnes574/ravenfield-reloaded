using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    // One palette for every Reloaded screen: menus, in-match screens, IMGUI overlays. The values come from
    // the design system's token file (docs/ui-design-tokens.json -> Tokens.cs); change them there, never here.
    // Values are what ends up on screen: Selectable tints never multiply them (see Block).
    public static class Theme
    {
        public static Color Hex(int rgb, float a = 1f) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a); }

        // ---- Semantic tokens (names as in docs/UI_DESIGN_SYSTEM.md) ----
        public static readonly Color Background = Hex(Tokens.Colors.Background);
        public static readonly Color Surface = Hex(Tokens.Colors.Surface);
        public static readonly Color Interactive = Hex(Tokens.Colors.Interactive);
        public static readonly Color InteractiveSelected = Hex(Tokens.Colors.InteractiveSelected);
        public static readonly Color InteractiveDisabled = Hex(Tokens.Colors.InteractiveDisabled);
        // SelectedSurface: the muted green band of the Match screen's EDITING state (kept until UX-03, Nick 11 Dec).
        // Confirmed selection itself (Selection.Mark) keeps the card's neutral fill since UI Kit 2.0 (D1): green outline + check.
        public static readonly Color SelectedSurface = Hex(Tokens.Colors.SelectedSurface);
        public static readonly Color SelectedOutline = Hex(Tokens.Colors.SelectedOutline);
        public static readonly Color Thumbnail = Hex(Tokens.Colors.Thumbnail);
        public static readonly Color Divider = Hex(Tokens.Colors.Divider);
        public static readonly Color TextPrimary = Hex(Tokens.Colors.TextPrimary);
        public static readonly Color TextSecondary = Hex(Tokens.Colors.TextSecondary);
        public static readonly Color TextDisabled = Hex(Tokens.Colors.TextDisabled);
        public static readonly Color Accent = Hex(Tokens.Colors.Accent);
        public static readonly Color OnAccent = Hex(Tokens.Colors.OnAccent);
        public static readonly Color Success = Hex(Tokens.Colors.Success);
        public static readonly Color Warning = Hex(Tokens.Colors.Warning);
        public static readonly Color Danger = Hex(Tokens.Colors.Danger);
        public static readonly Color TeamEagle = Hex(Tokens.Colors.TeamEagle);
        public static readonly Color TeamRaven = Hex(Tokens.Colors.TeamRaven);
        public static readonly Color TeamNeutral = Hex(Tokens.Colors.TeamNeutral);
        public static readonly Color OnMarker = Hex(Tokens.Colors.OnMarker);
        // UI Kit 2.0 (UX-03a): a switch that is on and a slider's filled part. Its own token, not team ownership,
        // even though the value matches TeamEagle today. Track = the empty slider / off switch track.
        public static readonly Color SwitchOn = Hex(Tokens.Colors.SwitchOn);
        public static readonly Color Track = Hex(Tokens.Colors.Track);
        // Navigation-current (current tab, category, section): neutral off-white, never the Accent (UX-01 decision 4).
        public static readonly Color Current = Hex(Tokens.Colors.Current);
        // Focus on an Accent-filled primary button: an Accent ring would vanish against the fill, so it gets
        // an off-white outer ring separated from the button by a charcoal gap (spec 6.1.2).
        public static readonly Color PrimaryFocusOutline = Hex(Tokens.Colors.PrimaryFocusOutline);
        public static readonly Color PrimaryFocusGap = Hex(Tokens.Colors.PrimaryFocusGap);

        // Scrims and backings (opacity tokens over the background color).
        public static readonly Color ModalScrim = Hex(Tokens.Colors.Background, Tokens.Opacity.ModalScrim);
        public static readonly Color PauseScrim = Hex(Tokens.Colors.Background, Tokens.Opacity.PauseScrim);
        public static readonly Color HudBacking = Hex(Tokens.Colors.Background, Tokens.Opacity.HudBacking);

        // Technical colors, not design colors: a white tint keeps a sprite's own pixels (alpha fades it),
        // Clear hides a graphic that must stay for raycasts, Shadow is the drop shadow under text over art.
        public static Color White(float a = 1f) { return new Color(1f, 1f, 1f, a); }
        public static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
        public static readonly Color RaycastOnly = new Color(0f, 0f, 0f, 0.001f);
        public static Color Shadow(float a = 0.6f) { return new Color(0f, 0f, 0f, a); }

        // ---- Legacy names (pre-v0.45 code). They now point at the spec tokens; new code uses the names above.
        public static readonly Color InteractiveHi = InteractiveSelected;
        public static readonly Color Destructive = Danger;
        public static readonly Color Text = TextPrimary;
        public static readonly Color TextDim = TextSecondary;
        public static readonly Color Disabled = TextDisabled;

        public static Color Alpha(Color c, float a) { c.a = a; return c; }
        // Opening rich-text color tag for a token, e.g. Theme.Rich(Tokens.Colors.TextSecondary) + "Slot</color>".
        public static string Rich(int rgb) => "<color=#" + rgb.ToString("X6") + ">";

        // In-match names used by the deploy screen. Same palette as everything else since v0.45.
        public static class Tactical
        {
            public static readonly Color Screen = Background;
            public static readonly Color Panel = Surface;
            public static readonly Color Card = Interactive;
            public static readonly Color CardUnavailable = InteractiveDisabled;
            public static readonly Color CardSelected = InteractiveSelected;
            public static readonly Color Thumb = Thumbnail;
            public static readonly Color Text = TextPrimary;
            public static readonly Color TextSecondary = Theme.TextSecondary;
            public static readonly Color TextDisabled = Theme.TextDisabled;
            public static readonly Color Eagle = TeamEagle;
            public static readonly Color Raven = TeamRaven;
            public static readonly Color Neutral = TeamNeutral;
            public static readonly Color Accent = Theme.Accent;
            public static readonly Color OnColor = OnMarker;   // letters on markers, text on the accent button
            public static readonly Color Warning = Theme.Warning;
            public static readonly Color Destructive = Danger;

            // Muted team colours for the vanilla defaults; a custom team colour is shown as chosen.
            public static Color TeamColor(int team, Color gameColor, Color builtIn)
            {
                if (team < 0 || team > 1) return Neutral;
                bool vanilla = Mathf.Abs(gameColor.r - builtIn.r) + Mathf.Abs(gameColor.g - builtIn.g) + Mathf.Abs(gameColor.b - builtIn.b) < 0.03f;
                return vanilla ? (team == 0 ? Eagle : Raven) : gameColor;
            }
        }

        // Selectable tints with multiplier 1 (the graphic keeps its fill color; the tint multiplies it).
        // Dark fills: hover and controller focus (selected) turn Interactive into exactly InteractiveSelected,
        // pressed into Thumbnail, disabled into InteractiveDisabled (spec 6.1). Light/saturated fills (the
        // accent) would clip toward yellow/white if brightened, so they keep their color and only dim when
        // pressed; their focus shows as the outline.
        static Color Ratio(Color from, Color to) => new Color(to.r / from.r, to.g / from.g, to.b / from.b, 1f);
        public static readonly Color HoverTint = Ratio(Interactive, InteractiveSelected);
        public static readonly Color PressedTint = Ratio(Interactive, Thumbnail);
        public static readonly Color DisabledTint = Ratio(Interactive, InteractiveDisabled);

        public static ColorBlock Block(ColorBlock cb, bool brightFill)
        {
            cb.normalColor = Color.white;
            cb.highlightedColor = brightFill ? Color.white : HoverTint;
            cb.selectedColor = cb.highlightedColor;
            cb.pressedColor = brightFill ? new Color(0.85f, 0.85f, 0.85f, 1f) : PressedTint;
            cb.disabledColor = brightFill ? new Color(0.6f, 0.6f, 0.6f, 1f) : DisabledTint;
            cb.colorMultiplier = 1f;
            return cb;
        }

        public static bool IsBright(Color c) { return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 0.6f && c.a > 0.5f; }

        public static void Apply(Selectable s, Color fill) { s.colors = Block(s.colors, IsBright(fill)); }
    }
}
