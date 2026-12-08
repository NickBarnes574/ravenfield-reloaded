// Vehicle HUD (v0.56) as data: what the vehicle panel, flight readouts and vehicle chips show, from plain
// facts read off the game (Hud.cs). Unity-free so tests/run.sh checks units, rounding and wording.
using System;

namespace RavenfieldController
{
    public enum VehicleKind { Vehicle, Car, Tank, Boat, Helicopter, Plane, Turret }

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
            if (f.Driver) return IsAircraft(f.Kind) ? "PILOT" : f.Kind == VehicleKind.Turret ? "GUNNER" : "DRIVER";
            return f.Armed ? "GUNNER" : "PASSENGER";
        }

        public static string Caption(VehicleFacts f) => KindName(f.Kind) + "  ·  " + Role(f);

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

        // Ground vehicles and boats show their speed in the vehicle panel; aircraft have the flight readouts.
        public static string SpeedLine(VehicleFacts f) => IsAircraft(f.Kind) || f.Kind == VehicleKind.Turret ? "" : SpeedText(f.Speed);

        // Flight readouts, bottom center: label and value per column.
        public static int Readouts(VehicleFacts f, string[] labels, string[] values)
        {
            if (f.Kind == VehicleKind.Helicopter)
            {
                labels[0] = "SPEED"; values[0] = SpeedText(f.Speed);
                labels[1] = "ALTITUDE"; values[1] = AltitudeText(f.Altitude);
                labels[2] = "CLIMB"; values[2] = ClimbText(f.Climb);
                return 3;
            }
            if (f.Kind == VehicleKind.Plane)
            {
                labels[0] = "SPEED"; values[0] = SpeedText(f.Speed);
                labels[1] = "ALTITUDE"; values[1] = AltitudeText(f.Altitude);
                labels[2] = "HEADING"; values[2] = HeadingText(f.Heading);
                return 3;
            }
            return 0;
        }

        public static string CmName(VehicleFacts f) => IsAircraft(f.Kind) ? "Flares" : "Smoke";
        public static string CmState(VehicleFacts f)
        {
            if (f.CmReady) return "READY";
            float left = (1f - (f.CmRatio < 0f ? 0f : f.CmRatio > 1f ? 1f : f.CmRatio)) * f.CmCooldown;
            int s = (int)Math.Ceiling(left);
            return (s < 1 ? 1 : s) + " s";
        }

        // Seat squares: the player's seat, taken seats, free seats (capped; more seats show as "+N").
        public static int SeatsShown(VehicleFacts f) => f.SeatCount < MaxSeatsShown ? f.SeatCount : MaxSeatsShown;
        public static string MoreSeats(VehicleFacts f) => f.SeatCount > MaxSeatsShown ? "+" + (f.SeatCount - MaxSeatsShown) : "";
    }
}
