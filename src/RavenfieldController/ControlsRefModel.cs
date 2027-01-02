// Pause > CONTROLS reference (v0.67.4, board Ref 2): which tab opens, the tab order, the squad tab, and the
// keyboard rows (the game's own key binds, by name, resolved by ControlsScreen). Pure: no Unity, no game.
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum RefTab { Infantry, Ground, Helicopter, Aircraft, Squad }

    internal struct KbRow
    {
        public string Label;
        // SteelInput.KeyBinds names; a trailing "~" means the bind's other key (the negative half of an axis).
        public string[] Binds;
        public KbRow(string label, params string[] binds) { Label = label; Binds = binds; }
    }

    internal static class ControlsRefModel
    {
        public static readonly string[] TabNames = { "INFANTRY", "GROUND", "HELICOPTER", "AIRCRAFT", "SQUAD" };
        public const int TabCount = 5;

        // The tab that matches where the player is (Layouts.Current): on foot / plane / helicopter / anything else.
        public static RefTab OpenTab(bool alive, bool seated, bool plane, bool heli)
        {
            if (!alive || !seated) return RefTab.Infantry;
            if (plane) return RefTab.Aircraft;
            if (heli) return RefTab.Helicopter;
            return RefTab.Ground;
        }

        public static RefTab Cycle(RefTab t, int dir) => (RefTab)((((int)t + dir) % TabCount + TabCount) % TabCount);

        // Layouts.Ctx index for the controller diagram (Layouts.For); -1 = the squad tab (its own table).
        public static int LayoutIndex(RefTab t)
        {
            switch (t)
            {
                case RefTab.Infantry: return 0;     // Ctx.OnFoot
                case RefTab.Ground: return 1;       // Ctx.Ground
                case RefTab.Aircraft: return 2;     // Ctx.Plane
                case RefTab.Helicopter: return 3;   // Ctx.Helicopter
            }
            return -1;
        }

        public static string ContextNote(RefTab shown, RefTab opened) => shown == opened ? "Your current context" : "";

        // Squad tab on a controller: the buttons that give orders (Plugin.HandleWheelButton, Wheels, Tactical).
        public static Dictionary<string, string> SquadPad(bool tactical)
        {
            var d = new Dictionary<string, string>();
            d["LB"] = "Squad order (hold: wheel)";
            d["DUp"] = "Switch soldier (Spec Ops, hold: wheel)";
            d["A"] = "Wheel: open the sub-wheel you point at (or RB, or wait)";
            d["B"] = "Wheel: back, then cancel";
            d["RS"] = "Wheel: flick to pick, release to choose";
            d["DLR"] = "Right: PDA (Spec Ops, hold: beacon)";
            d["View"] = tactical ? "Tactical map (hold: deploy)" : "Map";
            return d;
        }

        // What the squad wheel offers (Wheels.BuildSquadWheel), in its order.
        public static List<string> SquadWheel(bool tactical)
        {
            var l = new List<string>
            {
                "Go / Capture / Defend / Board: where you aim",
                "Follow me",
                "Silencers: on or off for you and the squad",
                "Vehicles: a window with nearby vehicles and your squad",
                "Hold fire, Recruit",
            };
            l.Add(tactical ? "Map and Tactical map" : "Squad map");
            l.Add("Spec Ops sub-wheels: Tactics, Soldiers, Support, Drones");
            l.Add("Spec Ops More: repair, recover, silencers, recruit, maps, PDA");
            return l;
        }

        static readonly string[] Seats = { "Seat1", "Seat2", "Seat3", "Seat4" };

        // Keyboard and mouse: the game's actions with the keys bound in its own Options.
        public const string GunKey = "GunLight";      // our own key, not one of the game's
        public static List<KbRow> Keyboard(RefTab t)
        {
            var l = new List<KbRow>();
            switch (t)
            {
                case RefTab.Infantry:
                    l.Add(new KbRow("Move", "Vertical", "Horizontal", "Vertical~", "Horizontal~"));
                    l.Add(new KbRow("Sprint", "Sprint"));
                    l.Add(new KbRow("Jump", "Jump"));
                    l.Add(new KbRow("Crouch", "Crouch"));
                    l.Add(new KbRow("Prone", "Prone"));
                    l.Add(new KbRow("Aim", "Aim"));
                    l.Add(new KbRow("Fire", "Fire"));
                    l.Add(new KbRow("Reload", "Reload"));
                    l.Add(new KbRow("Use / get in", "Use"));
                    l.Add(new KbRow("Knife / kick", "Kick"));
                    l.Add(new KbRow("Lean", "Lean", "Lean~"));
                    l.Add(new KbRow("Next / previous weapon", "NextWeapon", "PreviousWeapon"));
                    l.Add(new KbRow("Weapon slots", "Weapon1", "Weapon2", "Weapon3", "Weapon4", "Weapon5"));
                    l.Add(new KbRow("Fire mode / launcher", "FireMode"));
                    l.Add(new KbRow("Scope zoom (or the mouse wheel)", "NextScope", "PreviousScope"));
                    l.Add(new KbRow("Gun light (hold: gun wheel)", GunKey));
                    l.Add(new KbRow("Squad leader kit", "SquadLeaderKit"));
                    l.Add(new KbRow("Loadout", "OpenLoadout"));
                    l.Add(new KbRow("Map", "Map"));
                    l.Add(new KbRow("Squad order", "Call"));
                    l.Add(new KbRow("Scoreboard", "Scoreboard"));
                    break;
                case RefTab.Ground:
                    l.Add(new KbRow("Throttle", "CarThrottle", "CarThrottle~"));
                    l.Add(new KbRow("Steer", "CarSteer", "CarSteer~"));
                    l.Add(new KbRow("Fire", "Fire"));
                    l.Add(new KbRow("Zoom", "Aim"));
                    l.Add(new KbRow("Next weapon", "NextWeapon"));
                    l.Add(new KbRow("Countermeasures", "Countermeasures"));
                    l.Add(new KbRow("Motorcycle: lean further", "Lean", "Lean~"));
                    l.Add(new KbRow("Motorcycle: weight back / ahead", "Sprint", "Crouch"));
                    l.Add(new KbRow("Motorcycle: rear brake (slide)", "Jump"));
                    l.Add(new KbRow("1st / 3rd person", "ThirdPersonToggle"));
                    l.Add(new KbRow("Get out", "Use"));
                    l.Add(new KbRow("Seats", Seats));
                    l.Add(new KbRow("Squad order", "Call"));
                    l.Add(new KbRow("Map", "Map"));
                    break;
                case RefTab.Helicopter:
                    l.Add(new KbRow("Throttle", "HeliThrottle", "HeliThrottle~"));
                    l.Add(new KbRow("Yaw", "HeliYaw", "HeliYaw~"));
                    l.Add(new KbRow("Pitch", "HeliPitch", "HeliPitch~"));
                    l.Add(new KbRow("Roll", "HeliRoll", "HeliRoll~"));
                    l.Add(new KbRow("Fire", "Fire"));
                    l.Add(new KbRow("Zoom", "Aim"));
                    l.Add(new KbRow("Next weapon", "NextWeapon"));
                    l.Add(new KbRow("Flares", "Countermeasures"));
                    l.Add(new KbRow("Auto-hover", "AutoHover"));
                    l.Add(new KbRow("1st / 3rd person", "ThirdPersonToggle"));
                    l.Add(new KbRow("Get out", "Use"));
                    l.Add(new KbRow("Seats", Seats));
                    l.Add(new KbRow("Map", "Map"));
                    break;
                case RefTab.Aircraft:
                    l.Add(new KbRow("Throttle", "PlaneThrottle", "PlaneThrottle~"));
                    l.Add(new KbRow("Pitch", "PlanePitch", "PlanePitch~"));
                    l.Add(new KbRow("Roll", "PlaneRoll", "PlaneRoll~"));
                    l.Add(new KbRow("Yaw", "PlaneYaw", "PlaneYaw~"));
                    l.Add(new KbRow("Fire", "Fire"));
                    l.Add(new KbRow("Zoom", "Aim"));
                    l.Add(new KbRow("Next weapon", "NextWeapon"));
                    l.Add(new KbRow("Flares", "Countermeasures"));
                    l.Add(new KbRow("1st / 3rd person", "ThirdPersonToggle"));
                    l.Add(new KbRow("Get out", "Use"));
                    l.Add(new KbRow("Seats", Seats));
                    l.Add(new KbRow("Map", "Map"));
                    break;
                case RefTab.Squad:
                    l.Add(new KbRow("Squad order where you aim", "Call"));
                    l.Add(new KbRow("Map", "Map"));
                    l.Add(new KbRow("Scoreboard", "Scoreboard"));
                    break;
            }
            return l;
        }

        // "Horizontal~" -> ("Horizontal", true).
        public static string BindName(string spec, out bool alt)
        {
            alt = spec.EndsWith("~");
            return alt ? spec.Substring(0, spec.Length - 1) : spec;
        }

        // Keycaps for one row: unbound keys are left out, repeats too (an axis bound to one key twice).
        public static List<string> Keycaps(IList<string> keyCodes)
        {
            var l = new List<string>();
            foreach (var k in keyCodes)
            {
                if (string.IsNullOrEmpty(k) || k == "None") continue;
                string n = PromptModel.KeyName(k);
                if (!l.Contains(n)) l.Add(n);
            }
            return l;
        }
    }
}
