// UI Kit 2.0 (UX-03a) rules that are pure math/data, so tests/run.sh can check them without Unity:
// corner radii drawn from the one generated rounded sprite. Kit.cs applies them to uGUI Images.
using System;

namespace RavenfieldController
{
    internal static class KitModel
    {
        // rf_round geometry in sprite pixels (Skin.Round): 14 px corners inside a 20 px 9-slice border.
        public const float SpriteCorner = 14f, SpriteBorder = 20f;
        // rf_pill (Skin.Pill): a 64 px disc sliced with a 31 px border.
        public const float PillBorder = 31f;

        // Image.pixelsPerUnitMultiplier that makes rf_pill's end caps exactly half of `height` (a true capsule).
        // Without it a short bar squeezes both 31 px borders and the ends come out pointed.
        public static float PillMultiplier(float height) => 2f * PillBorder / Math.Max(1f, height);

        // Image.pixelsPerUnitMultiplier that makes rf_round draw corners of `radius` canvas units.
        public static float Multiplier(float radius) => SpriteCorner / Math.Max(1f, radius);

        // The corner radius actually drawn on a w x h rect: when the rect is smaller than its two borders, uGUI
        // squeezes the borders (and the corners in them) to fit.
        public static float DrawnCorner(float multiplier, float w, float h)
        {
            float m = Math.Max(0.01f, multiplier);
            float border = SpriteBorder / m, corner = SpriteCorner / m;
            float fit = Math.Min(w, h);
            return fit > 0f && fit < 2f * border ? corner * fit / (2f * border) : corner;
        }
    
    }

    // Stable Reloaded icon ids (assets/icons/icons.json keys). Screens use these, never Lucide file names:
    // icons.json maps each id to the upstream file at the pinned release, so an upstream rename touches only it.
    // Later sets (equipment, squad commands, vehicle seats) add ids here and rows there; Icons loads them the same way.
    internal static class IconId
    {
        public const string Map = "map";
        public const string Users = "users";
        public const string Puzzle = "puzzle";
        public const string ListOrdered = "list-ordered";
        public const string Gamepad2 = "gamepad-2";
        public const string Monitor = "monitor";
        public const string Camera = "camera";
        public const string Volume2 = "volume-2";
        public const string VolumeX = "volume-x";
        public const string Shield = "shield";
        public const string Settings = "settings";
        public const string Search = "search";
        public const string ListFilter = "list-filter";
        public const string Star = "star";
        public const string Save = "save";
        public const string Trash2 = "trash-2";
        public const string RotateCcw = "rotate-ccw";
        public const string Crown = "crown";
        public const string CheckCircle = "check-circle";
        public const string Lock = "lock";
        public const string Info = "info";
        public const string ChevronRight = "chevron-right";
        public const string ChevronLeft = "chevron-left";
        public const string ChevronDown = "chevron-down";
        public const string Plus = "plus";
        public const string Minus = "minus";
        public const string X = "x";
        public const string Check = "check";
        public const string Play = "play";
        public const string Folder = "folder";
        public const string ExternalLink = "external-link";
        public const string AlertTriangle = "alert-triangle";
        public const string Clock = "clock";
        public const string WifiOff = "wifi-off";
        public const string GripVertical = "grip-vertical";
        public const string ArrowUp = "arrow-up";
        public const string ArrowDown = "arrow-down";
        public const string RefreshCw = "refresh-cw";
        public const string Image = "image";
        public const string SlidersHorizontal = "sliders-horizontal";
        // UX-05c wheel orders and seat roles
        public const string Flag = "flag";
        public const string Compass = "compass";
        public const string Plane = "plane";
        public const string SteeringWheel = "steering-wheel";
        public const string Crosshair = "crosshair";
        public const string User = "user";
        public const string UserPlus = "user-plus";
        public const string Hand = "hand";
        public const string Car = "car";
        public const string MapPin = "map-pin";
        // Command wheel (Nick, 26 Dec): what the tactical library has no drawing for.
        public const string Drone = "drone";
        public const string Bomb = "bomb";
        public const string Split = "split";
        public const string Undo2 = "undo-2";
        public const string Ellipsis = "ellipsis";
        public const string Cloud = "cloud";
        public const string Flashlight = "flashlight";
        // Fire support types (Nick, 26 Dec).
        public const string Rocket = "rocket";
        public const string Flame = "flame";
        public const string Biohazard = "biohazard", SecurityCamera = "security-camera";
    }
}
