// Vehicle HUD (v0.56) as data: what the vehicle panel, flight readouts and vehicle chips show, from plain
// facts read off the game (Hud.cs). Unity-free so tests/run.sh checks units, rounding and wording.
using System;

namespace RavenfieldController
{
    public enum VehicleKind { Vehicle, Car, Tank, Boat, Helicopter, Plane, Turret }
    public enum VehicleHudDetail { Minimal, Detailed }

    internal class VehicleFacts
    {
        public VehicleKind Kind;
        public string Name = "";
        public bool Driver;                 // the player's seat is the vehicle's driver seat
        public bool Armed;                  // the player's seat has mounted weapons
        public float Health, MaxHealth = 1000f;
        public int SeatCount, MySeat = -1;
        public bool[] Taken = new bool[VehicleModel.MaxSeatsShown];
        public float Speed;                 // m/s (ground speed; planes: forward speed)
        public float Altitude;              // m above ground or water (aircraft)
        public float Climb;                 // m/s, vertical speed (helicopters)
        public float Heading;               // degrees, 0 = north (+z)
        public bool Countermeasures;        // the vehicle has them and the player drives
        public bool CmReady;
        public float CmRatio;               // 0..1 of the cooldown passed
        public float CmCooldown;            // seconds
        public bool GearDown, Airbrake, AutoHover;
        public bool Tracked, Locking;        // a missile is tracking the vehicle / something is locking on
    }

    internal static class VehicleModel
    {
        public const int MaxSeatsShown = 8;

        public static bool IsAircraft(VehicleKind k) => k == VehicleKind.Helicopter || k == VehicleKind.Plane;

        public static string KindName(VehicleKind k)
        {
            switch (k)
            {
                case VehicleKind.Car: return "CAR";
                case VehicleKind.Tank: return "TANK";
                case VehicleKind.Boat: return "BOAT";
                case VehicleKind.Helicopter: return "HELICOPTER";
                case VehicleKind.Plane: return "PLANE";
                case VehicleKind.Turret: return "TURRET";
                default: return "VEHICLE";
            }
        }

        public static string Role(VehicleFacts f)
        {
            if (f.Driver) return IsAircraft(f.Kind) ? "Pilot" : f.Kind == VehicleKind.Turret ? "Gunner" : "Driver";
            return f.Armed ? "Gunner" : "Passenger";
        }

        public static string Caption(VehicleFacts f) => Role(f);   // v0.67.1: the name already says what it is

        public static int HealthPercent(VehicleFacts f)
        {
            if (f.MaxHealth <= 0f) return 100;
            float p = f.Health / f.MaxHealth * 100f;
            if (p <= 0f) return 0;
            int i = (int)Math.Ceiling(p - 0.0001f);       // 0.2% left still shows 1%, never a false 0
            return i > 100 ? 100 : i;
        }
        public static string HealthText(VehicleFacts f) => HealthPercent(f) + "%";
        public static float HealthFraction(VehicleFacts f) => HealthPercent(f) / 100f;
        public static bool HealthLow(VehicleFacts f) => HealthPercent(f) < 30;   // the game's own red threshold

        public static string SpeedText(float mps) => (int)Math.Round(Math.Abs(mps) * 3.6f) + " km/h";
        public static string AltitudeText(float m) => (int)Math.Round(m < 0f ? 0f : m) + " m";
        public static string ClimbText(float mps)
        {
            int v = (int)Math.Round(mps);
            return (v > 0 ? "+" : "") + v + " m/s";
        }
        public static string HeadingText(float deg)
        {
            int d = (int)Math.Round(deg) % 360;
            if (d < 0) d += 360;
            return d.ToString("000") + "°";
        }

        // Telemetry strip, bottom center, only with Vehicle HUD = Detailed (v0.67.1). Aircraft: speed, altitude,
        // climb (helicopter) or heading (plane). Ground vehicles and boats: speed only. Emplacements: nothing.
        public static int Readouts(VehicleFacts f, string[] labels, string[] values, bool detailed = true)
        {
            if (!detailed) return 0;
            if (f.Kind == VehicleKind.Helicopter)
            {
                labels[0] = "Speed"; values[0] = SpeedText(f.Speed);
                labels[1] = "Altitude"; values[1] = AltitudeText(f.Altitude);
                labels[2] = "Climb"; values[2] = ClimbText(f.Climb);
                return 3;
            }
            if (f.Kind == VehicleKind.Plane)
            {
                labels[0] = "Speed"; values[0] = SpeedText(f.Speed);
                labels[1] = "Altitude"; values[1] = AltitudeText(f.Altitude);
                labels[2] = "Heading"; values[2] = HeadingText(f.Heading);
                return 3;
            }
            if (f.Kind == VehicleKind.Turret) return 0;
            labels[0] = "Speed"; values[0] = SpeedText(f.Speed);
            return 1;
        }

        // The widest value a readout shows, to keep its place.
        public static string Widest(string label) => label == "Speed" ? "888 km/h" : label == "Altitude" ? "8888 m" : label == "Climb" ? "+88 m/s" : "888°";

        // Event-driven indicators (v0.67.1, HUD hierarchy): shown for EventSeconds after a change, or while sticky.
        public const float EventSeconds = 2f;
        public const float GearLowAltitude = 40f;   // m: gear state matters near the ground (landing, take-off)
        public static bool EventShown(float changedAt, float now, bool sticky) => sticky || (changedAt > -1000f && now - changedAt < EventSeconds);
        public static bool GearSticky(VehicleFacts f) => f.Kind == VehicleKind.Plane && f.GearDown && f.Altitude < GearLowAltitude;
        public static string GearText(VehicleFacts f) => f.GearDown ? "Down" : "Up";
        public static string HoverText(VehicleFacts f) => f.AutoHover ? "On" : "Off";

        // Warnings always show, in both HUD modes.
        public static string Warning(VehicleFacts f) => f.Tracked ? "Missile lock" : f.Locking ? "Locking on" : null;
        // Under the warning: what to do about it, null when there is nothing to press.
        public static string WarningHint(VehicleFacts f)
            => !f.Countermeasures ? null : f.CmReady ? (IsAircraft(f.Kind) ? "Drop flares" : "Drop smoke") : CmName(f) + " in " + CmState(f);
        public static float CmFraction(VehicleFacts f) => f.CmReady ? 1f : f.CmRatio < 0f ? 0f : f.CmRatio > 1f ? 1f : f.CmRatio;

        public static string CmName(VehicleFacts f) => IsAircraft(f.Kind) ? "Flares" : "Smoke";
        public static string CmState(VehicleFacts f)
        {
            if (f.CmReady) return "Ready";
            float left = (1f - (f.CmRatio < 0f ? 0f : f.CmRatio > 1f ? 1f : f.CmRatio)) * f.CmCooldown;
            int s = (int)Math.Ceiling(left);
            return (s < 1 ? 1 : s) + " s";
        }

        // Seat squares: the player's seat, taken seats, free seats (capped; more seats show as "+N").
        public static int SeatsShown(VehicleFacts f) => f.SeatCount < MaxSeatsShown ? f.SeatCount : MaxSeatsShown;
        public static string MoreSeats(VehicleFacts f) => f.SeatCount > MaxSeatsShown ? "+" + (f.SeatCount - MaxSeatsShown) : "";
    }
}
