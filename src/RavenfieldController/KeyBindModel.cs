// Key bindings and screen sizes of our own Settings (menu rebuild step 1, Nick 2 Jan 2027: no old screens left): which
// actions there are, which half of a two-way bind a row sets, clashes, and the order of the screen sizes. Pure.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal sealed class KeyRow
    {
        public string Label;
        public string Spec;       // SteelInput.KeyBinds name; "~" at the end = the bind's other half (as in ControlsRefModel)
        public string Group;
        public bool Mouse;        // moving the mouse can steer it (aircraft)
        public string Bind { get { bool alt; return ControlsRefModel.BindName(Spec, out alt); } }
        public bool Alt => Spec.EndsWith("~");
    }

    internal static class KeyBindModel
    {
        public const string OnFoot = "ON FOOT", Weapons = "WEAPONS", Squad = "SQUAD & MAP", Ground = "GROUND VEHICLES & BOATS", Heli = "HELICOPTERS", Plane = "PLANES", Seats = "VEHICLES", Other = "OTHER";

        static KeyRow K(string g, string label, string spec, bool mouse = false) => new KeyRow { Group = g, Label = label, Spec = spec, Mouse = mouse };

        // The game's first half of a two-way bind is forward, left, or nose down (read in CarInput, HelicopterInput,
        // AirplaneInput and GetLeanInput, which turn the sideways ones around).
        public static readonly KeyRow[] Rows =
        {
            K(OnFoot, "Forward", "Vertical"), K(OnFoot, "Back", "Vertical~"), K(OnFoot, "Left", "Horizontal"), K(OnFoot, "Right", "Horizontal~"),
            K(OnFoot, "Sprint", "Sprint"), K(OnFoot, "Jump", "Jump"), K(OnFoot, "Crouch", "Crouch"), K(OnFoot, "Prone", "Prone"),
            K(OnFoot, "Lean left", "Lean"), K(OnFoot, "Lean right", "Lean~"), K(OnFoot, "Use / get in or out", "Use"), K(OnFoot, "Knife", "Kick"),
            K(Weapons, "Fire", "Fire"), K(Weapons, "Aim / zoom", "Aim"), K(Weapons, "Reload", "Reload"), K(Weapons, "Fire mode / launcher", "FireMode"),
            K(Weapons, "Next weapon", "NextWeapon"), K(Weapons, "Previous weapon", "PreviousWeapon"),
            K(Weapons, "Weapon 1", "Weapon1"), K(Weapons, "Weapon 2", "Weapon2"), K(Weapons, "Weapon 3", "Weapon3"), K(Weapons, "Weapon 4", "Weapon4"), K(Weapons, "Weapon 5", "Weapon5"),
            K(Weapons, "Scope: zoom in", "NextScope"), K(Weapons, "Scope: zoom out", "PreviousScope"), K(Weapons, "Scope: hold for the mouse wheel", "ScopeModifier"),
            K(Squad, "Squad order", "Call"), K(Squad, "Squad leader kit", "SquadLeaderKit"), K(Squad, "Map", "Map"), K(Squad, "Loadout", "OpenLoadout"), K(Squad, "Scoreboard", "Scoreboard"),
            K(Ground, "Forward", "CarThrottle"), K(Ground, "Back", "CarThrottle~"), K(Ground, "Left", "CarSteer"), K(Ground, "Right", "CarSteer~"),
            K(Heli, "Up", "HeliThrottle"), K(Heli, "Down", "HeliThrottle~"), K(Heli, "Turn left", "HeliYaw", true), K(Heli, "Turn right", "HeliYaw~", true),
            K(Heli, "Nose down", "HeliPitch", true), K(Heli, "Nose up", "HeliPitch~", true), K(Heli, "Roll left", "HeliRoll", true), K(Heli, "Roll right", "HeliRoll~", true),
            K(Heli, "Hover on its own", "AutoHover"),
            K(Plane, "Faster", "PlaneThrottle"), K(Plane, "Slower", "PlaneThrottle~"), K(Plane, "Turn left", "PlaneYaw", true), K(Plane, "Turn right", "PlaneYaw~", true),
            K(Plane, "Nose down", "PlanePitch", true), K(Plane, "Nose up", "PlanePitch~", true), K(Plane, "Roll left", "PlaneRoll", true), K(Plane, "Roll right", "PlaneRoll~", true),
            K(Seats, "1st / 3rd person", "ThirdPersonToggle"), K(Seats, "Flares / smoke", "Countermeasures"),
            K(Seats, "Seat 1", "Seat1"), K(Seats, "Seat 2", "Seat2"), K(Seats, "Seat 3", "Seat3"), K(Seats, "Seat 4", "Seat4"), K(Seats, "Seat 5", "Seat5"), K(Seats, "Seat 6", "Seat6"), K(Seats, "Seat 7", "Seat7"),
            K(Other, "Night vision", "Goggles"), K(Other, "Slow motion", "Slowmotion"), K(Other, "Console", "Console"), K(Other, "Reload scripts", "ReloadScripts"),
        };

        // The groups whose keys are live at the same time as a group's own.
        static bool Together(string a, string b)
        {
            if (a == b) return true;
            if (a == Other || b == Other) return true;
            bool va = a == Ground || a == Heli || a == Plane, vb = b == Ground || b == Heli || b == Plane;
            if (va && vb) return false;
            if (va || vb) { string o = va ? b : a; return o == Seats || o == Squad; }
            return !((a == OnFoot && b == Seats) || (a == Seats && b == OnFoot) || (a == Weapons && b == Seats) || (a == Seats && b == Weapons));
        }

        // Other actions on the same key that can be meant at the same moment. key: a row's key name ("" = not bound).
        public static List<KeyRow> Clashes(KeyRow row, Func<KeyRow, string> key)
        {
            string k = key(row);
            if (string.IsNullOrEmpty(k)) return new List<KeyRow>();
            return Rows.Where(r => r != row && Together(r.Group, row.Group) && key(r) == k).ToList();
        }

        // An axis bound to a row, in words. inverted: the game reads the axis the other way around.
        public static string AxisName(string axis, bool inverted, bool alt)
        {
            bool up = inverted == alt;
            switch (axis)
            {
                case "Mouse ScrollWheel": return up ? "Wheel up" : "Wheel down";
                case "Mouse X": return up ? "Mouse right" : "Mouse left";
                case "Mouse Y": return up ? "Mouse up" : "Mouse down";
            }
            return (axis ?? "") + (up ? " +" : " -");
        }

        // What the game must be told so that this movement of an axis runs this row (as its own rebinding does).
        public static bool Invert(bool alt, float moved) => alt ^ (moved < 0f);

        // A key a player can bind: not the pad's (Unity's joystick buttons), not Esc (it cancels).
        public static bool Bindable(string keyCode) => !string.IsNullOrEmpty(keyCode) && keyCode != "None" && keyCode != "Escape" && !keyCode.StartsWith("Joystick");
    }

    internal struct ScreenSize
    {
        public int W, H;
        public ScreenSize(int w, int h) { W = w; H = h; }
        public override string ToString() => W + " × " + H;
        public bool Is(int w, int h) => W == w && H == h;
    }

    internal static class ScreenSizeModel
    {
        public const int MinHeight = 720;      // the menus are made for 720 lines and more; the size in use always shows

        public static bool SameShape(ScreenSize a, int w, int h) => h > 0 && a.H > 0 && Math.Abs((float)a.W / a.H - (float)w / h) < 0.02f;

        // Each size once, largest first.
        public static List<ScreenSize> List(IEnumerable<ScreenSize> all, ScreenSize now)
        {
            var l = new List<ScreenSize>();
            foreach (var s in all.Concat(new[] { now }))
                if ((s.H >= MinHeight || s.Is(now.W, now.H)) && !l.Any(x => x.Is(s.W, s.H))) l.Add(s);
            return l.OrderByDescending(x => x.W * (long)x.H).ThenByDescending(x => x.W).ToList();
        }
    }
}
