// GENERATED from docs/ui-design-tokens.json by tools/gen_tokens.py. Do not edit by hand.
// Pure C# (no Unity) so the unit tests can check it against the JSON. Theme.cs turns these into Colors.
namespace RavenfieldController
{
    public static class Tokens
    {
        public const string Revision = "2.0";
        public const float ReferenceWidth = 1920f, ReferenceHeight = 1080f;

        // sRGB hex, 0xRRGGBB.
        public static class Colors
        {
            public const int Background = 0x171A1F;
            public const int Surface = 0x21242C;
            public const int Interactive = 0x2E333D;
            public const int InteractiveSelected = 0x393E4A;
            public const int InteractiveDisabled = 0x232830;
            public const int SelectedSurface = 0x243D30;
            public const int SelectedOutline = 0x4BDA80;
            public const int Thumbnail = 0x464E59;
            public const int Divider = 0x393E4A;
            public const int TextPrimary = 0xF2F3F5;
            public const int TextSecondary = 0xA1A8B3;
            public const int TextDisabled = 0x686E78;
            public const int Accent = 0xFFAA2F;
            public const int OnAccent = 0x171A1F;
            public const int Success = 0x4BDA80;
            public const int Warning = 0xE6B76A;
            public const int Danger = 0xE45454;
            public const int TeamEagle = 0x5B9AF5;
            public const int TeamRaven = 0xE45454;
            public const int TeamNeutral = 0xA1A8B3;
            public const int OnMarker = 0x171A1F;
            public const int PrimaryFocusOutline = 0xF2F3F5;
            public const int PrimaryFocusGap = 0x171A1F;
            public const int SwitchOn = 0x5B9AF5;
            public const int Track = 0x464E59;
            public const int Current = 0xF2F3F5;
        }

        // Spacing scale (reference pixels).
        public static class Space
        {
            public const float XS = 4;
            public const float S = 8;
            public const float M = 12;
            public const float L = 16;
            public const float XL = 24;
            public const float XXL = 32;
            public const float XXXL = 48;
        }

        public static class Metrics
        {
            public const float PageInset = 52;
            public const float ColumnGap = 24;
            public const float CardPadding = 16;
            public const float CardGap = 8;
            public const float PanelRadius = 12;
            public const float SmallRadius = 8;
            public const float FocusOutline = 3;
            public const float PrimaryFocusOutline = 3;
            public const float PrimaryFocusGap = 3;
            public const float FooterHeight = 80;
            public const float SettingsRowHeight = 60;
            public const float LoadoutCardHeight = 84;
            public const float PrimaryButtonHeight = 66;
            public const float GlyphVisibleHeight = 30;
            public const float MapMarkerDiameter = 42;
            public const float SelectedOutline = 2;
            public const float CheckIndicator = 20;
            public const float ModalRadius = 16;
            public const float MinimumControlHeight = 48;
            public const float SliderTrackHeight = 8;
            public const float SliderThumbDiameter = 22;
            public const float SwitchWidth = 58;
            public const float SwitchHeight = 32;
            public const float IconSize = 32;
            public const float IconSourceGrid = 24;
            public const float IconSourceStroke = 2;
        }

        public static class TypeScale
        {
            public const string Family = "Roboto";
            public const int Display = 44;
            public const int Heading = 30;
            public const int ItemTitle = 22;
            public const int Body = 20;
            public const int Secondary = 17;
            public const int SectionLabel = 16;
            public const int SmallStatus = 16;
        }

        public static class Opacity
        {
            public const float ModalScrim = 0.72f;
            public const float PauseScrim = 0.45f;
            public const float HudBacking = 0.85f;
        }

        public static class Motion
        {
            public const int TransitionMs = 140;
        }
    }
}
