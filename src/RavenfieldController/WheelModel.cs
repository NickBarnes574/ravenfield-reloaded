// Pure rules for the radial wheels and world markers (v0.57, wireframes Wheel 1-3 and Markers 1-2).
// No Unity types: tested by tests/WheelTests.cs.
using System;

namespace RavenfieldController
{
    // What the squad wheel's first item points at when the wheel opens (contextual orders, backlog T03).
    internal enum SquadAim { Nothing, Ground, EnemyFlag, OwnFlag, Vehicle, VehicleOut }

    // One marker family (backlog T02): the shape size says what it is, the color whose it is.
    internal enum MarkerKind { Spot, EnemyVehicle, FriendlyVehicle, EnemySoldier }
    internal enum MarkerTint { Primary, Danger, Team }

    // What a tagged enemy is up to (Nick 26 Dec, as in Sniper Elite 4 and 5): white, amber, red.
    internal enum EnemyAlert { Unaware, Wary, Fighting }

    // Spec Ops world markers (Hud.MissionMarkers).
    internal enum MissionMarkers { Off, Tracked, All }

    // Letting go of the button: run the item, open its sub-wheel, leave the wheel open, or close it without choosing.
    internal enum WheelRelease { Run, Enter, Stay, Cancel }

    // Sub-wheels (Nick, 26 Dec). Pointing at an item with a sub-wheel for a moment opens it, or RB / A, or letting go on
    // it: a quick flick then leaves the sub-wheel open without the button, and pressing and releasing the button again
    // (or A) chooses. The stick has to pass the centre before it picks on a wheel that has just opened.
    internal class WheelNav
    {
        public const float Dwell = 0.35f, LeftOpen = 6f;
        public int Depth { get; private set; }
        public bool Latched { get; private set; }       // open without the button held
        public bool Armed { get; private set; }
        bool need; int over = -1; float overFor, idle;

        public void Reset() { Depth = 0; Turned(); need = Latched = false; }
        public void Enter() { Depth++; Turned(); }
        public bool Back() { if (Depth == 0) return false; Depth--; Turned(); return true; }
        public void Stay() { Turned(); Latched = true; }    // something was chosen and the wheel stays for the next one
        void Turned() { need = true; Armed = false; over = -1; overFor = idle = 0f; }

        // May the stick pick yet? always = the wheel wants the centre first even at the top (left stick wheels).
        public bool Arm(float stick, bool always, float centre)
        {
            if (!need && !always) Armed = true;
            else if (!Armed && stick < centre) Armed = true;
            return Armed;
        }

        // group = the pointed-at item if it has a sub-wheel, else -1. True = open it now.
        public bool Wait(int group, float dt)
        {
            if (group != over) { over = group; overFor = 0f; }
            if (group < 0) return false;
            overFor += dt;
            return overFor >= Dwell;
        }

        // Left open by a flick and then forgotten: true = close it, so it never keeps the stick from aiming.
        public bool Forgotten(float stick, float centre, float dt)
        {
            idle = Latched && stick < centre ? idle + dt : 0f;
            return idle >= LeftOpen;
        }

        public WheelRelease Release(bool chosen, bool group)
        {
            if (chosen && !group) return WheelRelease.Run;
            if (!chosen && (Latched || Armed || Depth == 0)) return WheelRelease.Cancel;
            Latched = true;
            return chosen ? WheelRelease.Enter : WheelRelease.Stay;
        }
    }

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

        // UX-05c (D7): a disabled item under the stick invalidates the choice (release cancels, its reason shows); the
        // previous item is no longer kept. current is unused and stays for call-site compatibility.
        public static int Select(int current, int hovered, bool hoveredEnabled)
        {
            if (hovered < 0) return -1;
            return hoveredEnabled ? hovered : -1;
        }

        // ---- UX-05c selection geometry ----
        public const float DefaultDeadzone = 0.5f, MinDeadzone = 0.3f, MaxDeadzone = 0.8f;
        public const float HysteresisDeg = 8f;      // the pointed-at item holds until the stick is this far into a neighbour
        public static float ClampDeadzone(float v) => float.IsNaN(v) ? DefaultDeadzone : Math.Max(MinDeadzone, Math.Min(MaxDeadzone, v));

        // IndexAt with angular hysteresis: while the stick stays out of the centre, the previous item keeps the pick
        // until the stick is HysteresisDeg past its edge, so a stick resting on a boundary doesn't flicker (and rumble).
        public static int IndexAt(float x, float y, int count, float deadzone, int previous, float hysteresisDeg = HysteresisDeg)
        {
            int raw = IndexAt(x, y, count, deadzone);
            if (raw < 0 || previous < 0 || previous >= count || raw == previous || count < 2) return raw;
            double a = Math.Atan2(x, y) * 180.0 / Math.PI;
            if (a < 0) a += 360.0;
            double step = 360.0 / count;
            double centre = previous * step;
            double off = Math.Abs(((a - centre) % 360.0 + 540.0) % 360.0 - 180.0);   // 0..180 from the previous item's centre
            return off <= step / 2.0 + hysteresisDeg ? previous : raw;
        }

        // ---- UX-05c seat roles (D7: role labels, driver first, ordinal fallback) ----
        public enum SeatRole { Driver, Gunner, Passenger }

        // Slot order: the driver (pilot) first, then gunners, then passengers, each in the vehicle's own seat order.
        public static int[] SeatOrder(SeatRole[] roles)
        {
            var o = new System.Collections.Generic.List<int>();
            foreach (SeatRole want in new[] { SeatRole.Driver, SeatRole.Gunner, SeatRole.Passenger })
                for (int i = 0; i < roles.Length; i++) if (roles[i] == want) o.Add(i);
            return o.ToArray();
        }

        // Labels by role, numbered only when a vehicle has more than one of that role: "Driver" / "Pilot",
        // "Gunner" or "Gunner 1", "Gunner 2", "Passenger 1"...  Seats are listed in the vehicle's own order.
        public static string[] SeatLabels(SeatRole[] roles, bool aircraft)
        {
            int drivers = 0, gunners = 0, passengers = 0;
            foreach (var r in roles) { if (r == SeatRole.Driver) drivers++; else if (r == SeatRole.Gunner) gunners++; else passengers++; }
            var l = new string[roles.Length];
            int d = 0, g = 0, p = 0;
            for (int i = 0; i < roles.Length; i++)
            {
                switch (roles[i])
                {
                    case SeatRole.Driver: d++; l[i] = (aircraft ? "Pilot" : "Driver") + (drivers > 1 ? " " + d : ""); break;
                    case SeatRole.Gunner: g++; l[i] = "Gunner" + (gunners > 1 ? " " + g : ""); break;
                    default: p++; l[i] = "Passenger" + (passengers > 1 ? " " + p : ""); break;
                }
            }
            return l;
        }

        public static string SeatIcon(SeatRole r, bool aircraft) => r == SeatRole.Driver ? (aircraft ? IconId.Plane : IconId.SteeringWheel) : r == SeatRole.Gunner ? IconId.Crosshair : IconId.User;

        // Weapon names as the wheel shows them: the game's display name with underscores as spaces ("SPEC_HK417" ->
        // "SPEC HK417"), trimmed to a bounded length with an ellipsis.
        public const int MaxLabel = 18;
        public static string WheelLabel(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string n = name.Replace('_', ' ').Trim();
            while (n.Contains("  ")) n = n.Replace("  ", " ");
            return n.Length > MaxLabel ? n.Substring(0, MaxLabel - 1).TrimEnd() + "\u2026" : n;
        }

        // UX-05c (0.85.1.1, Nick 14 Dec "the text still doesn't fit"): the widest label block (w x h, centred on
        // the segment's mid radius) that stays inside segment `index` of `count`, margin m. Reference px, 0 = up,
        // clockwise. Side segments of a thin ring are narrow, top/bottom ones wide, so this is per slot.
        public static float LabelWidth(float outer, float inner, int count, int index, float h, float m, float gapDeg)
        {
            if (count < 1 || outer <= inner) return 0f;
            float mid = (outer + inner) / 2f;
            float a = index * (float)Math.PI * 2f / count;
            float cx = (float)Math.Sin(a) * mid, cy = -(float)Math.Cos(a) * mid;
            float half = (float)Math.PI / count - gapDeg * (float)Math.PI / 180f;
            float lo = 0f, hi = outer * 2f;
            for (int k = 0; k < 24; k++)
            {
                float w = (lo + hi) / 2f;
                if (RectInside(cx, cy, w, h, inner, outer, a, half, m, count)) lo = w; else hi = w;
            }
            return lo;
        }

        static bool RectInside(float cx, float cy, float w, float h, float inner, float outer, float centre, float half, float m, int count)
        {
            const int S = 6;
            for (int i = 0; i <= S; i++)
            {
                float t = (float)i / S;
                float x = cx - w / 2f + w * t, y = cy - h / 2f + h * t;
                if (!PointInside(x, cy - h / 2f, inner, outer, centre, half, m, count)) return false;
                if (!PointInside(x, cy + h / 2f, inner, outer, centre, half, m, count)) return false;
                if (!PointInside(cx - w / 2f, y, inner, outer, centre, half, m, count)) return false;
                if (!PointInside(cx + w / 2f, y, inner, outer, centre, half, m, count)) return false;
            }
            return true;
        }

        static bool PointInside(float x, float y, float inner, float outer, float centre, float half, float m, int count)
        {
            float d = (float)Math.Sqrt(x * x + y * y);
            if (d < inner + m || d > outer - m) return false;
            if (count == 1) return true;
            float ang = (float)Math.Atan2(x, -y);                       // 0 = up, clockwise (screen y grows down)
            float diff = (float)Math.IEEERemainder(ang - centre, 2.0 * Math.PI);
            return (half - Math.Abs(diff)) * d >= m;
        }

        // UX-05c 0.85.1.3: alpha that keys out the near-black background of the game's weapon pictures.
        // Brightest channel <= KeyLo -> transparent, >= KeyHi -> opaque, smooth in between (soft edges).
        public const float KeyLo = 0.03f, KeyHi = 0.12f;
        public static float KeyAlpha(float r, float g, float b)
        {
            float m = Math.Max(r, Math.Max(g, b));
            float a = (m - KeyLo) / (KeyHi - KeyLo);
            return a < 0f ? 0f : a > 1f ? 1f : a;
        }

        // Two balanced lines split at a space ("Squad leader kit" -> "Squad leader" / "kit"); null = one word.
        public static string[] SplitLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return null;
            int best = -1, bestCost = int.MaxValue;
            for (int i = 1; i < label.Length - 1; i++)
            {
                if (label[i] != ' ') continue;
                int cost = Math.Max(i, label.Length - i - 1);
                if (cost < bestCost) { bestCost = cost; best = i; }
            }
            return best < 0 ? null : new[] { label.Substring(0, best).TrimEnd(), label.Substring(best + 1).TrimStart() };
        }

        // ---- contextual squad order ----
        public static string GoLabel(SquadAim aim, string name)
        {
            switch (aim)
            {
                case SquadAim.EnemyFlag: return "Capture " + name;
                case SquadAim.OwnFlag: return "Defend " + name;
                case SquadAim.Vehicle: return "Board " + name;
                case SquadAim.VehicleOut: return "Get out of " + name;
                default: return "Go here";
            }
        }

        // The same on the ring of the icon wheel: one word (Nick, 26 Dec).
        public static string GoWord(SquadAim aim) => aim == SquadAim.EnemyFlag ? "Capture" : aim == SquadAim.OwnFlag ? "Defend" : aim == SquadAim.Vehicle ? "Board" : aim == SquadAim.VehicleOut ? "Exit" : "Go";

        public static string GoSub(SquadAim aim)
        {
            switch (aim)
            {
                case SquadAim.EnemyFlag: case SquadAim.OwnFlag: return "the flag";
                case SquadAim.Vehicle: return "take the vehicle";
                case SquadAim.VehicleOut: return "leave the vehicle";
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
                case SquadAim.VehicleOut: return "Everybody leaves the " + name;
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
                case MarkerKind.EnemySoldier: return 18f;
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

        // alert = the soldier's own alert flag; noticing = he is making something out, or his squad went to look; fighting =
        // he has a target or is being shot at. sinceFight = seconds since he last was (the tag color holds a moment so it doesn't blink
        // while he changes targets).
        public const float FightHold = 1.5f;
        public static EnemyAlert AlertOf(bool alert, bool noticing, bool fighting, float sinceFight)
        {
            if (fighting || alert && sinceFight < FightHold) return EnemyAlert.Fighting;
            return alert || noticing ? EnemyAlert.Wary : EnemyAlert.Unaware;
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
