// What cars have and tanks don't (Nick, 1 Jan 2027: "knocking off wheels"): wheels that come off, an engine in front, fuel, glass, thin sheet metal, and people who are simply there.
// Numbers and rules only, no Unity; the rest of the damage by part is in VehicleParts.cs. Same space. Wheels always in this order: the left ones from front to rear, then the right ones; Wheel0 is the front left one.
// Bullets go through thin boxes and on along their way, so whoever sits behind a door is hit by the game itself. A shell or a rocket bursts where it hits, so those look for what is behind.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        public bool Car;
        public float[] Axles; public int Steered = 1; public float WheelX, HubR;      // Steered: how many of the axles steer; where the wheels are (Axles: z from front to rear; WheelY: their height, WheelR: their radius), and how big what is left of one is
        public float Under = .96f;                                 // how deep the ground is under the game's own zero: its tank .96, its jeep .734
        public int Panes; public P3[] Seats; public float[] SeatTurn; public P3 Steering;   // SeatTurn: which way each looks, degrees to the right; none = ahead. Seats: top of the cushion, driver first, then the others as the game has them; the gunner is not among them (RoofGunner)
        public string[] Extras = new string[0];                    // more pieces of the model that hang on the hull
        public bool Cabin;                                         // blasts outside don't hurt those inside
        public float Aside, GunUp = 38f, GunDown = 12f, EyeUp;     // how far the gun turns (0 = all around) and tips, and how far over the sight the gunner looks while he doesn't aim
        public float FireHurts = 80f;                              // health a second

        public static bool IsWheel(VehiclePart p) { return p >= VehiclePart.Wheel0 && p <= VehiclePart.Wheel7; }
        public static bool IsMan(VehiclePart p) { return p == VehiclePart.Driver || p == VehiclePart.Gunner || p >= VehiclePart.Passenger1; }
        // The place of whoever that is among the game's seats; its gunner has the second one.
        public int SeatOf(VehiclePart p) { bool gun = RoofGunMount != null; return p == VehiclePart.Driver ? 0 : p == VehiclePart.Gunner ? gun ? 1 : -1 : p - VehiclePart.Passenger1 + (gun ? 2 : 1); }

        // What a round meets behind the place where it came in. A bullet ends in the engine or in a wheel; the people are not its business.
        public VehicleHit Meet(P3 p, P3 d, float yaw, VehicleShot k)
        {
            d = d.Unit; var h = new VehicleHit { Side = SideOf(d), Window = -1 }; bool small = k <= VehicleShot.Heavy; float reach = small ? 3f : Depth(k); var tp = p.Unturned(yaw, Ring.Z); var td = d.Unturned(yaw, Ring.Z, true);
            var met = new List<KeyValuePair<float, VehiclePart>>(); foreach (var z in Zones) { if (small && IsMan(z.Part)) continue; float at = z.Turns ? z.Meets(tp, td) : z.Meets(p, d); if (at >= 0f && at <= reach) met.Add(new KeyValuePair<float, VehiclePart>(at, z.Part)); }
            met.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (var m in met) { if (h.Parts.Count > 1) break; if (!h.Parts.Contains(m.Value)) h.Parts.Add(m.Value); if (small && (IsWheel(m.Value) || m.Value == VehiclePart.Engine)) break; }
            if (h.Parts.Contains(VehiclePart.Engine)) h.Times = 1.5f; return h;
        }
        public P3 WheelAt(int i) { int n = Axles.Length; return new P3(i < n ? -WheelX : WheelX, WheelY, Axles[i % n]); }
        // The wheel an explosion takes: the nearest one whose tire is within reach.
        public VehiclePart WheelNear(P3 p, float reach)
        {
            var best = VehiclePart.None; for (int i = 0; i < Axles.Length * 2; i++) { float far = (p - WheelAt(i)).Length - WheelR; if (far <= reach) { reach = far; best = VehiclePart.Wheel0 + i; } } return best;
        }

        static VehicleZone Zone(VehiclePart part, int x0, int x1, int y0, int y1, int z0, int z1, bool turns = false) { return new VehicleZone(part, turns, x0, x1, y0, y1, z0, z1); }

        // ---------- yours: the Humvee ----------
        // Look approved by Nick, 2 Jan 2027, with the plates around the gunner. Sheet metal stops a rifle, not a .50; the side windows are open, the windshield is glass. humvee.py, in docs/vehicles/source of the project files.
        static VehicleZone[] HumveeZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -480, 480, 645, 1175, 880, 2120), Zone(VehiclePart.Fuel, -540, 540, 625, 945, -2300, -1900), Zone(VehiclePart.Gunner, -240, 240, 965, 2725, -690, -310, true),
                Zone(VehiclePart.Driver, -900, -470, 805, 1695, -120, 420), Zone(VehiclePart.Passenger1, 470, 900, 805, 1695, -120, 420), Zone(VehiclePart.Passenger2, -900, -470, 805, 1695, -1000, -460), Zone(VehiclePart.Passenger3, 470, 900, 805, 1695, -1000, -460),
                Zone(VehiclePart.Wheel0, -1068, -750, 0, 940, 1181, 2121), Zone(VehiclePart.Wheel1, -1068, -750, 0, 940, -2121, -1181), Zone(VehiclePart.Wheel2, 750, 1068, 0, 940, 1181, 2121), Zone(VehiclePart.Wheel3, 750, 1068, 0, 940, -2121, -1181),
            };
        }
        static VehicleBox[] HumveeBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret; return new[]
            {
                new VehicleBox("floor", h, -.74f, .74f, .56f, .78f, -2.35f, 2.1f, thin: 1), new VehicleBox("side L", h, -1.08f, -.95f, .5f, 1.25f, -1.12f, .98f, thin: 1), new VehicleBox("side R", h, .95f, 1.08f, .5f, 1.25f, -1.12f, .98f, thin: 1),
                new VehicleBox("front post L", h, -1.06f, -.92f, 1.25f, 1.7f, .55f, .8f, thin: 1), new VehicleBox("front post R", h, .92f, 1.06f, 1.25f, 1.7f, .55f, .8f, thin: 1), new VehicleBox("middle post L", h, -1.06f, -.95f, 1.25f, 1.7f, -.34f, -.05f, thin: 1), new VehicleBox("middle post R", h, .95f, 1.06f, 1.25f, 1.7f, -.34f, -.05f, thin: 1),
                new VehicleBox("rear post L", h, -1.06f, -.95f, 1.25f, 1.7f, -1.12f, -.85f, thin: 1), new VehicleBox("rear post R", h, .95f, 1.06f, 1.25f, 1.7f, -1.12f, -.85f, thin: 1), new VehicleBox("roof", h, -1.02f, 1.02f, 1.69f, 1.8f, -1.07f, .81f, thin: 1),
                new VehicleBox("hood", h, -1.06f, 1.06f, 1.04f, 1.17f, 1.25f, 2.11f, thin: 1), new VehicleBox("hood back", h, -1.06f, 1.06f, 1.04f, 1.26f, .8f, 1.25f, thin: 1), new VehicleBox("cowl", h, -1f, 1f, 1.2f, 1.33f, .76f, .85f, thin: 1), new VehicleBox("grille", h, -.58f, .58f, .76f, 1.07f, 2.11f, 2.22f, thin: 2),
                new VehicleBox("fender L", h, -1.07f, -.74f, .84f, 1.05f, 2f, 2.11f, thin: 2), new VehicleBox("fender R", h, .74f, 1.07f, .84f, 1.05f, 2f, 2.11f, thin: 2), new VehicleBox("bumper", h, -.4f, .4f, .54f, .71f, 2.22f, 2.33f),
                new VehicleBox("load", h, -1.07f, 1.07f, 1f, 1.4f, -2.38f, -1.12f, thin: 1), new VehicleBox("load low", h, -.56f, .56f, .78f, 1f, -2.38f, -1.12f, thin: 1), new VehicleBox("lid", h, -1f, 1f, 1.44f, 1.56f, -2.31f, -1.07f, tilt: -12.4f, thin: 1), new VehicleBox("rear bumper", h, -.74f, .74f, .56f, .71f, -2.5f, -2.38f),
                new VehicleBox("engine box", h, -.3f, .3f, .78f, 1.04f, .95f, 2.05f, true), new VehicleBox("glass0", h, -.94f, -.044f, 1.35f, 1.7f, .765f, .81f, true, -6f, 2), new VehicleBox("glass1", h, .044f, .94f, 1.35f, 1.7f, .765f, .81f, true, -6f, 2),
                new VehicleBox("wheel box0", h, -1.07f, -.75f, .06f, .9f, 1.24f, 2.06f, true), new VehicleBox("wheel box1", h, -1.07f, -.75f, .06f, .9f, -2.06f, -1.24f, true), new VehicleBox("wheel box2", h, .75f, 1.07f, .06f, .9f, 1.24f, 2.06f, true), new VehicleBox("wheel box3", h, .75f, 1.07f, .06f, .9f, -2.06f, -1.24f, true),
                new VehicleBox("plate L", t, -.53f, -.13f, 1.9f, 2.45f, .34f, .5f, true), new VehicleBox("plate R", t, .13f, .53f, 1.9f, 2.45f, .34f, .5f, true), new VehicleBox("plate side L", t, -.53f, -.51f, 1.9f, 2.3f, -.42f, .34f, true), new VehicleBox("plate side R", t, .51f, .53f, 1.9f, 2.3f, -.42f, .34f, true),
            };
        }
        public static readonly VehicleSpec Humvee = new VehicleSpec
        {
            Id = "humvee", Name = "HUMVEE", Model = "humvee", Car = true, Under = .734f, Health = 1300f, FireHurts = 50f, Cabin = true, Crew = 5,
            WheelX = .909f, WheelY = .47f, Axles = new[] { 1.651f, -1.651f }, WheelR = .47f, HubR = .145f, Panes = 2, Windows = new VehicleWindow[0], Steering = new P3(-.69f, 1.165f, .56f),
            Seats = new[] { new P3(-.69f, .815f, .09f), new P3(.69f, .815f, .09f), new P3(-.69f, .815f, -.79f), new P3(.69f, .815f, -.79f) },
            Ring = new P3(0f, 1.8f, -.19f), RoofGun = new P3(0f, 2.21f, .24f), RoofGunner = new P3(0f, .965f, -.51f), RoofGunMount = "m2", EyeUp = .05f,
            TurretY = 1.85f, Zones = HumveeZones(), Boxes = HumveeBoxes(), Wide = 2.16f, Long = 4.8f, Smoke = new P3(0f, 1.25f, 1.5f), AmmoFire = new P3(0f, 1f, -2.1f),
        };

        // ---------- the enemy's: the UAZ ----------
        // Look and weak spots approved by Nick the same day. Thin metal everywhere: a rifle goes through the doors. No roof, a tank on each side under the seats, the DShK on a post over a raised deck. uaz.py.
        static VehicleZone[] UazZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -330, 330, 560, 1130, 720, 1560), Zone(VehiclePart.Fuel, -760, -260, 520, 760, -330, 300), Zone(VehiclePart.Fuel, 260, 760, 520, 760, -330, 300), Zone(VehiclePart.Gunner, -240, 240, 830, 2580, -1560, -1200, true),
                Zone(VehiclePart.Driver, -600, -170, 820, 1720, -200, 330), Zone(VehiclePart.Passenger1, 170, 600, 820, 1720, -200, 330),
                Zone(VehiclePart.Wheel0, -834, -618, 0, 770, 805, 1575), Zone(VehiclePart.Wheel1, -834, -618, 0, 770, -1575, -805), Zone(VehiclePart.Wheel2, 618, 834, 0, 770, 805, 1575), Zone(VehiclePart.Wheel3, 618, 834, 0, 770, -1575, -805),
            };
        }
        static VehicleBox[] UazBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("floor", h, -.6f, .6f, .5f, .82f, -2.05f, .56f, thin: 2), new VehicleBox("side L", h, -.89f, -.77f, .5f, 1.25f, -.73f, .73f, thin: 2), new VehicleBox("side R", h, .77f, .89f, .5f, 1.25f, -.73f, .73f, thin: 2),
                new VehicleBox("rear side L", h, -.88f, -.77f, .87f, 1.25f, -2.05f, -.73f, thin: 2), new VehicleBox("rear side R", h, .77f, .88f, .87f, 1.25f, -2.05f, -.73f, thin: 2), new VehicleBox("rear corner L", h, -.88f, -.6f, .56f, .87f, -2.05f, -1.66f, thin: 2), new VehicleBox("rear corner R", h, .6f, .88f, .56f, .87f, -2.05f, -1.66f, thin: 2),
                new VehicleBox("tailgate", h, -.77f, .77f, .82f, 1.25f, -2.05f, -2.01f, thin: 2), new VehicleBox("hood", h, -.6f, .6f, .84f, 1.14f, .56f, 1.83f, thin: 2), new VehicleBox("front low", h, -.55f, .55f, .56f, .84f, 1.66f, 1.83f, thin: 2),
                new VehicleBox("fender L", h, -.89f, -.6f, .87f, 1.06f, .73f, 1.83f, thin: 2), new VehicleBox("fender R", h, .6f, .89f, .87f, 1.06f, .73f, 1.83f, thin: 2), new VehicleBox("front corner L", h, -.89f, -.55f, .6f, .87f, 1.67f, 1.83f, thin: 2), new VehicleBox("front corner R", h, .55f, .89f, .6f, .87f, 1.67f, 1.83f, thin: 2),
                new VehicleBox("dashboard", h, -.8f, .8f, 1.06f, 1.26f, .5f, .6f, thin: 2), new VehicleBox("bumper", h, -.88f, .88f, .59f, .7f, 1.83f, 1.94f, thin: 1), new VehicleBox("spare box", h, .0f, .71f, .58f, 1.28f, -2.31f, -2.09f, thin: 1),
                new VehicleBox("engine box", h, -.17f, .17f, .56f, 1.04f, .78f, 1.45f, true), new VehicleBox("glass0", h, -.666f, -.024f, 1.3f, 1.82f, .44f, .48f, true, -18f, 2), new VehicleBox("glass1", h, .024f, .666f, 1.3f, 1.82f, .44f, .48f, true, -18f, 2),
                new VehicleBox("wheel box0", h, -.834f, -.618f, .05f, .72f, .86f, 1.52f, true), new VehicleBox("wheel box1", h, -.834f, -.618f, .05f, .72f, -1.52f, -.86f, true), new VehicleBox("wheel box2", h, .618f, .834f, .05f, .72f, .86f, 1.52f, true), new VehicleBox("wheel box3", h, .618f, .834f, .05f, .72f, -1.52f, -.86f, true),
            };
        }
        public static readonly VehicleSpec Uaz = new VehicleSpec
        {
            Id = "uaz", Name = "UAZ-469", Model = "uaz", Car = true, Under = .734f, Health = 1000f, FireHurts = 50f, Crew = 3,
            WheelX = .726f, WheelY = .385f, Axles = new[] { 1.19f, -1.19f }, WheelR = .385f, HubR = .135f, Panes = 2, Windows = new VehicleWindow[0], Steering = new P3(-.38f, 1.17f, .37f),
            Seats = new[] { new P3(-.38f, .83f, 0f), new P3(.38f, .83f, 0f) },
            Ring = new P3(0f, 1.75f, -.64f), RoofGun = new P3(0f, 2.075f, -.64f), RoofGunner = new P3(0f, .83f, -1.4f), RoofGunMount = "dshk", Aside = 110f, GunUp = 45f, GunDown = 15f, EyeUp = .2f,
            TurretY = 1.9f, Zones = UazZones(), Boxes = UazBoxes(), Wide = 1.79f, Long = 4.03f, Smoke = new P3(0f, 1.2f, 1.2f), AmmoFire = new P3(0f, .9f, 0f),
        };
    }

    internal sealed partial class VehicleState
    {
        // How much each thing of a car stands: points, a rifle's bullet 1, a .50 caliber 4; anything bigger breaks it at once.
        public const float WheelHolds = 8f, EngineHolds = 16f, FuelHolds = 10f;
        public readonly bool[] Wheel; readonly float[] worn; float engineWorn, fuelWorn;      // Wheel: true = it is off
        public int WheelsOff { get { int n = 0; foreach (bool w in Wheel) if (w) n++; return n; } }
        // How fast it still is: one wheel of four less, half; one of six, two thirds (1 - 2/6). With half of them gone it lies there.
        public float Pace { get { int n = WheelsOff; return n == 0 ? 1f : Math.Max(0f, 1f - 2f * n / Wheel.Length); } }
        string WheelName(int i) { int axles = Wheel.Length / 2, a = i % axles; return (a == 0 ? "Front " : a == axles - 1 ? "Rear " : "Middle ") + (i < axles ? "left" : "right"); }

        // A hit on one of a car's parts; what broke in a few words, null = it holds.
        public string Wear(VehiclePart p, VehicleShot k, float now)
        {
            bool wheel = VehicleSpec.IsWheel(p); int i = wheel ? p - VehiclePart.Wheel0 : -1; if (wheel && (i >= Wheel.Length || Wheel[i]) || !wheel && p != VehiclePart.Engine && p != VehiclePart.Fuel) return null;
            float holds = wheel ? WheelHolds : p == VehiclePart.Engine ? EngineHolds : FuelHolds, add = k == VehicleShot.Bullet ? 1f : k == VehicleShot.Heavy ? 4f : holds; Hurt = now; float had = wheel ? worn[i] += add : p == VehiclePart.Engine ? engineWorn += add : fuelWorn += add; if (had < holds) return null;
            if (wheel) worn[i] = 0f; else if (p == VehiclePart.Engine) engineWorn = 0f; else fuelWorn = 0f; return Break(p, now);
        }
    }
}
