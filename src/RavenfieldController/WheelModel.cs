// Pure rules for the radial wheels and world markers (v0.57, wireframes Wheel 1-3 and Markers 1-2).
// No Unity types: tested by tests/WheelTests.cs.
using System;

namespace RavenfieldController
{
    // What the squad wheel's first item points at when the wheel opens (contextual orders, backlog T03).
    internal enum SquadAim { Nothing, Ground, EnemyFlag, OwnFlag, Vehicle }

    // One marker family (backlog T02): the shape size says what it is, the color whose it is.
    internal enum MarkerKind { Spot, EnemyVehicle, FriendlyVehicle, EnemySoldier }
    internal enum MarkerTint { Primary, Danger, Team }

    // Spec Ops world markers (Hud.MissionMarkers).
    internal enum MissionMarkers { Off, Tracked, All }

    internal static class WheelModel
    {
        // Item under the stick: 0 = up, clockwise. -1 = stick near the centre (no choice: release cancels).
        // A disabled item is never highlighted: the previous choice stays.
        public static int IndexAt(float x, float y, int count, float deadzone = 0.5f)
        {
            if (count <= 0 || Math.Sqrt(x * x + y * y) < deadzone) return -1;
            double a = Math.Atan2(x, y) * 180.0 / Math.PI;
            if (a < 0) a += 360.0;
            double step = 360.0 / count;
            return (int)Math.Round(a / step) % count;
        }

        // Face buttons sit under the right thumb, so their wheel is picked with the left stick; LB and the D-pad leave
        // the right thumb free (right stick).
        public static bool PickWithLeftStick(string button) => button == "A" || button == "B" || button == "X" || button == "Y";

        public static int Select(int current, int hovered, bool hoveredEnabled)
        {
            if (hovered < 0) return -1;
            return hoveredEnabled ? hovered : current;
        }

        // ---- contextual squad order ----
        public static string GoLabel(SquadAim aim, string name)
        {
            switch (aim)
            {
                case SquadAim.EnemyFlag: return "Capture " + name;
                case SquadAim.OwnFlag: return "Defend " + name;
                case SquadAim.Vehicle: return "Board " + name;
                default: return "Go here";
            }
        }

        public static string GoSub(SquadAim aim)
        {
            switch (aim)
            {
                case SquadAim.EnemyFlag: case SquadAim.OwnFlag: return "the flag";
                case SquadAim.Vehicle: return "take the vehicle";
                case SquadAim.Ground: return "where you aim";
                default: return "aim at the ground";
            }
        }

        public static string GoDetail(SquadAim aim, string name)
        {
            switch (aim)
            {
                case SquadAim.EnemyFlag: return "Send the squad to capture " + name;
                case SquadAim.OwnFlag: return "Send the squad to defend " + name;
                case SquadAim.Vehicle: return "Squad boards the " + name;
                case SquadAim.Ground: return "Squad moves to where you aim";
                default: return "Nothing to send the squad to";
            }
        }

        public static bool GoEnabled(SquadAim aim, bool hasSquad) => hasSquad && aim != SquadAim.Nothing;

        // A flag counts as aimed at when the aim point is inside its capture radius (flat distance).
        public static bool OnFlag(float dx, float dz, float captureRange) => dx * dx + dz * dz <= captureRange * captureRange;

        public static string FlagName(string letter, string shortName)
        {
            if (!string.IsNullOrEmpty(letter)) return letter;
            return string.IsNullOrEmpty(shortName) ? "the flag" : shortName;
        }

        // Squad size line in the wheel's centre: "Squad · 3" (members besides you), "Squad" when alone.
        public static string SquadTitle(int others) => others > 0 ? "Squad  ·  " + others : "Squad";

        // Ammo line under a weapon: "30 / 120", "1" with no spare, "" when the weapon has no ammo count.
        public static string AmmoLine(int mag, int spare)
        {
            if (mag < 0) return "";
            return spare >= 0 ? mag + " / " + spare : mag.ToString();
        }

        // ---- markers ----
        public static float MarkerSize(MarkerKind k)
        {
            switch (k)
            {
                case MarkerKind.EnemyVehicle: case MarkerKind.FriendlyVehicle: return 28f;
                case MarkerKind.EnemySoldier: return 16f;
                default: return 22f;
            }
        }

        public static MarkerTint TintOf(MarkerKind k)
        {
            switch (k)
            {
                case MarkerKind.EnemyVehicle: case MarkerKind.EnemySoldier: return MarkerTint.Danger;
                case MarkerKind.FriendlyVehicle: return MarkerTint.Team;
                default: return MarkerTint.Primary;
            }
        }

        public static MarkerKind KindOf(bool isVehicle, bool isSoldier, bool enemy)
        {
            if (isSoldier) return MarkerKind.EnemySoldier;
            if (isVehicle) return enemy ? MarkerKind.EnemyVehicle : MarkerKind.FriendlyVehicle;
            return MarkerKind.Spot;
        }

        // "name  ·  320 m"; distance alone when there is no name; the name alone when distance is off.
        public static string MarkerLabel(string name, float metres, bool showDistance)
        {
            string d = showDistance ? ObjectiveModel.DistanceText(metres) : "";
            if (string.IsNullOrEmpty(name)) return d;
            return d.Length == 0 ? name : name + "  ·  " + d;
        }

        // Fade over the last 3 s of a limited lifetime (0 = forever).
        public static float LifeAlpha(float lifetime, float age)
        {
            if (lifetime <= 0f) return 1f;
            float left = lifetime - age;
            return left <= 0f ? 0f : left >= 3f ? 1f : left / 3f;
        }

        // ---- Spec Ops ----
        public const float UntrackedLabelAngle = 8f;     // degrees off the crosshair that still shows a name

        public static bool ShowTracked(MissionMarkers m) => m != MissionMarkers.Off;
        public static bool ShowUntracked(MissionMarkers m) => m == MissionMarkers.All;
        public static bool UntrackedLabel(float degreesOffAim) => degreesOffAim >= 0f && degreesOffAim <= UntrackedLabelAngle;
    }
}
