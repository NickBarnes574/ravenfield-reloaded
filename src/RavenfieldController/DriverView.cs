// What a driver of our cars sees of his own steering wheel: how far back his eyes are, how far down he looks at first, where his hands are on the rim, and how a sleeve ends. No Unity in here; the tests read it.
// docs/VEHICLES.md, "Hands on the wheel".
using System;

namespace RavenfieldController
{
    internal static class DriverView
    {
        public const float Back = .1f;          // the driver's eyes, further back than where the vehicle has everybody's: the rim comes up in the picture, and the glass is further away
        public const float HandsAt = 50f;       // degrees up the rim from its sides; the game's are at about 30, below the picture
        public const float Turn = 30f;          // degrees the wheel turns at full lock, hands and all; the game's 45 bring a forearm across the picture and bend the wrist until it gapes
        public const float Wrist = .09f;        // the game's hand targets are this far in front of the wheel, towards the driver
        public const float Most = 11f, Spare = 3f;      // never look further down than that; that much picture is left below the wrists
        const double Deg = Math.PI / 180;

        public static bool Has(VehicleSpec s) { return s.Saddle || s.Car && !s.Plates && s.SteerRim > 0f; }      // not behind armor: there the road matters more
        // The driver's eyes, in the vehicle.
        public static P3 Eye(VehicleSpec s) { var p = s.Seats[0]; if (s.Saddle) return p + s.Eyes; return new P3(p.X, p.Y + VehicleSpec.EyeHigh, p.Z + s.EyeAhead - (Has(s) ? Back : 0f)); }
        // How far below level something on the wheel is from there: `up` from its middle along the rim, `off` towards the driver.
        public static float Below(VehicleSpec s, float up, float off)
        {
            double t = s.SteerTilt * Deg; var e = Eye(s); double y = s.Steering.Y + up * Math.Cos(t) + off * Math.Sin(t), z = s.Steering.Z + up * Math.Sin(t) - off * Math.Cos(t); return (float)(Math.Atan2(e.Y - y, z - e.Z) / Deg);
        }
        public static float Hands(VehicleSpec s) { if (s.Saddle) { var e = Eye(s); var g = s.Bars + s.Grip; return (float)(Math.Atan2(e.Y - g.Y, g.Z - e.Z) / Deg); } return Below(s, s.SteerRim * (float)Math.Sin(HandsAt * Deg), Wrist); }
        // Degrees he looks down when he gets in, with a picture that is `high` degrees high: just enough for rim and hands, and the road stays in the middle of the windshield. He can look anywhere from there.
        public static float Down(VehicleSpec s, float high) { return Has(s) ? Math.Max(0f, Math.Min(Most, Hands(s) + Spare - high / 2f)) : 0f; }

        // A sleeve's cuff that stands out past the wrist (the game's soldiers, TALON) sticks up as a spike as soon as the hand bends. So it ends at the wrist, no wider than the sleeve. In the model at rest.
        public static P3 Cuff(P3 p, P3 elbow, P3 wrist)
        {
            var d = wrist - elbow; float l = d.Length; if (l < 1e-6f) return p; d = new P3(d.X / l, d.Y / l, d.Z / l); var o = p - elbow; float t = o.X * d.X + o.Y * d.Y + o.Z * d.Z; if (t <= l) return p;
            o = new P3(o.X - d.X * t, o.Y - d.Y * t, o.Z - d.Z * t); float r = o.Length, k = r > .2f * l ? .2f * l / r : 1f; return new P3(wrist.X + o.X * k, wrist.Y + o.Y * k, wrist.Z + o.Z * k);
        }
    }
}
