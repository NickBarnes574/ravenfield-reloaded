// The eight-wheeled troop carriers (Nick, 2 Jan 2027: "I also want APCs as well for both sides", "Strykers and BTR-80s"): a Stryker for your side, a BTR-80 for the enemy's. Cars with four axles (VehicleCars.cs),
// but with armor, a gunner who sits inside, and soldiers in the back who have their own way out. Numbers and measures only, no Unity; built by OwnCars.cs. Looks approved by Nick the same day.
// Models: stryker.py and btr80.py on apc.py, in docs/vehicles/source of the project files.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // A way in and out for some of the seats: what you look at to get in (nobody sees the seats through the walls), and where whoever gets out stands.
    internal sealed class VehicleDoor
    {
        public readonly float X0, X1, Y0, Y1, Z0, Z1; public readonly int First, Count; readonly P3 stand; readonly float wayX, wayZ;
        // first, count: which of VehicleSpec.Seats. stand: where the first two stand, beside each other; the others behind them, away from it (wayX, wayZ).
        public VehicleDoor(float x0, float x1, float y0, float y1, float z0, float z1, int first, int count, P3 stand, float wayX, float wayZ) { X0 = x0; X1 = x1; Y0 = y0; Y1 = y1; Z0 = z0; Z1 = z1; First = first; Count = count; this.stand = stand; this.wayX = wayX; this.wayZ = wayZ; }
        public bool Takes(int seat) { return seat >= First && seat < First + Count; }
        public P3 Exit(int seat)
        {
            int k = seat - First; float aside = Count == 1 ? 0f : k % 2 == 0 ? -.5f : .5f, on = k / 2 * .8f; return new P3(stand.X + wayX * on + wayZ * aside, stand.Y, stand.Z + wayZ * on + wayX * aside);
        }
    }

    internal sealed partial class VehicleSpec
    {
        public VehicleDoor[] Doors;                                // null = everybody gets out beside his seat
        public bool Below;                                         // the gunner sits in the hull (RoofGunner) and works the gun on the roof from there, looking through Sight
        public bool Plates, StopsHeavy;                            // Plates: a bullet the armor stops does no harm. StopsHeavy: that holds for a .50 everywhere, and soldiers take it for armored
        public float Tires = VehicleState.WheelHolds, Mass = 1f, Steady;      // what a wheel stands (rifle bullets); weight, as times the game's jeep; how much lower its weight lies, metres
        // Somebody at a gun has the second seat.
        public bool Manned { get { return RoofGunMount != null || Car && MainGun != null; } }
        public const string Periscopes = "periscopes";      // a piece over the driver that is hidden in his own view: he looks out through the front, and they would hang in the sky
        public VehicleDoor DoorOf(int seat) { if (Doors != null) foreach (var d in Doors) if (d.Takes(seat)) return d; return null; }
        // Which of Seats the game's seat with this number is; -1 = the gunner's.
        public int PlaceOf(int seat) { return !Manned || seat == 0 ? seat : seat == 1 ? -1 : seat - 1; }

        static VehicleZone[] EightWheels(float x, float r, float[] axles, params VehicleZone[] others)
        {
            var l = new List<VehicleZone>(others); int w = 165, rr = (int)Math.Round(r * 1000f); for (int i = 0; i < 8; i++) { int mx = (int)Math.Round((i < 4 ? -x : x) * 1000f), mz = (int)Math.Round(axles[i % 4] * 1000f); l.Add(Zone(VehiclePart.Wheel0 + i, mx - w, mx + w, 0, 2 * rr, mz - rr, mz + rr)); } return l.ToArray();
        }
        static VehicleBox[] EightBoxes(float x, float r, float[] axles, VehicleBox[] others)
        {
            var l = new List<VehicleBox>(others); float k = r - .05f; for (int i = 0; i < 8; i++) { float mx = i < 4 ? -x : x, mz = axles[i % 4]; l.Add(new VehicleBox("wheel box" + i, VehicleOn.Hull, mx - .165f, mx + .165f, .06f, 2f * r - .06f, mz - k, mz + k, true)); } return l.ToArray();
        }

        // ---------- yours: the Stryker ----------
        // M1126: its armor stops a .50 all around, so what is left to hit is outside: wheels, and the fuel in the boxes beside the ramp (that it lies outside is looked up, the exact place is read from a photo). Engine in front, right of the driver.
        // Nine in the back on two benches, out over the ramp. While the ramp is down they can be hit from behind.
        static readonly float[] StrykerAxles = { 1.96f, .74f, -.74f, -1.96f };
        static VehicleZone[] StrykerZones()
        {
            return EightWheels(1.14f, .56f, StrykerAxles, Zone(VehiclePart.Engine, 160, 700, 720, 1560, 820, 2520), Zone(VehiclePart.Fuel, -1340, -920, 680, 1300, -3240, -2560), Zone(VehiclePart.Fuel, 920, 1340, 680, 1300, -3240, -2560),
                Zone(VehiclePart.Driver, -870, -410, 960, 1880, 1070, 1590), Zone(VehiclePart.Gunner, 250, 710, 1100, 2020, -140, 380),
                Man(0, -700, 1020, -420), Man(1, -700, 1020, -940), Man(2, -700, 1020, -1460), Man(3, -700, 1020, -1980), Man(4, -700, 1020, -2500), Man(5, 700, 1020, -880), Man(6, 700, 1020, -1400), Man(7, 700, 1020, -1920), Man(8, 700, 1020, -2440));
        }
        static VehicleBox[] StrykerBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret; return EightBoxes(1.14f, .56f, StrykerAxles, new[]
            {
                new VehicleBox("floor", h, -.64f, .64f, .54f, .62f, -3.2f, -.25f), new VehicleBox("front low", h, -.64f, .64f, .54f, 1.32f, -.25f, 2.62f), new VehicleBox("nose low", h, -1f, 1f, .66f, 1.05f, 2.62f, 3.02f), new VehicleBox("nose", h, -1f, 1f, 1.05f, 1.46f, 2.62f, 3.62f),
                new VehicleBox("front body", h, -1.33f, 1.33f, 1.32f, 1.7f, -.25f, 2.33f), new VehicleBox("front side high L", h, -1.16f, -1.04f, 1.7f, 2.16f, -.25f, 1.55f), new VehicleBox("front side high R", h, 1.04f, 1.16f, 1.7f, 2.16f, -.25f, 1.55f), new VehicleBox("front roof", h, -1.1f, 1.1f, 2.11f, 2.17f, -.25f, 1.6f), new VehicleBox("front deck", h, -1f, 1f, 1.713f, 1.833f, 1.482f, 3.668f, false, 18.69f), new VehicleBox("front shoulders", h, -1.15f, 1.15f, 1.4f, 1.66f, 2.33f, 2.95f),
                new VehicleBox("side low L", h, -.97f, -.6f, .7f, .74f, -3.2f, -.25f), new VehicleBox("side low R", h, .6f, .97f, .7f, .74f, -3.2f, -.25f), new VehicleBox("side wall L", h, -.97f, -.925f, .74f, 1.32f, -3.2f, -.25f), new VehicleBox("side wall R", h, .925f, .97f, .74f, 1.32f, -3.2f, -.25f),
                new VehicleBox("side L", h, -1.36f, -1.22f, 1.3f, 1.75f, -3.27f, -.25f), new VehicleBox("side R", h, 1.22f, 1.36f, 1.3f, 1.75f, -3.27f, -.25f), new VehicleBox("side high L", h, -1.25f, -1.08f, 1.72f, 2.18f, -3.27f, -.25f), new VehicleBox("side high R", h, 1.08f, 1.25f, 1.72f, 2.18f, -3.27f, -.25f), new VehicleBox("ledge L", h, -1.34f, -.93f, 1.28f, 1.34f, -3.27f, -.25f), new VehicleBox("ledge R", h, .93f, 1.34f, 1.28f, 1.34f, -3.27f, -.25f),
                new VehicleBox("roof", h, -1.1f, 1.1f, 2.1f, 2.19f, -3.27f, -.25f), new VehicleBox("back post L", h, -1.32f, -.89f, 1.3f, 2.12f, -3.28f, -3.2f), new VehicleBox("back post R", h, .89f, 1.32f, 1.3f, 2.12f, -3.28f, -3.2f), new VehicleBox("ramp box", h, -.89f, .89f, .6f, 2.11f, -3.36f, -3.24f),
                new VehicleBox("fuel wall L", h, -.97f, -.89f, .64f, 1.3f, -3.26f, -2.5f), new VehicleBox("fuel wall R", h, .89f, .97f, .64f, 1.3f, -3.26f, -2.5f), new VehicleBox("fuel box L", h, -1.3f, -.97f, .76f, 1.3f, -3.24f, -2.56f, thin: 1), new VehicleBox("fuel box R", h, .97f, 1.3f, .76f, 1.3f, -3.24f, -2.56f, thin: 1),
                new VehicleBox("middle L", h, -1.2f, -.64f, .66f, 1.3f, -.14f, .11f), new VehicleBox("middle R", h, .64f, 1.2f, .66f, 1.3f, -.14f, .11f), new VehicleBox("gun collar", h, -.03f, .95f, 2.16f, 2.36f, -.22f, .76f), new VehicleBox("driver's lid", h, -.94f, -.18f, 1.9f, 2.14f, 1.5f, 2.2f),
                new VehicleBox("engine box", h, .2f, .68f, .76f, 1.3f, .9f, 2.4f, true), new VehicleBox("mount foot", t, -.25f, .25f, 2.37f, 2.64f, -.21f, .21f, true), new VehicleBox("mount sight", t, -.56f, -.24f, 2.6f, 2.94f, -.11f, .27f, true),
            });
        }
        public static readonly VehicleSpec Stryker = new VehicleSpec
        {
            Id = "stryker", Name = "STRYKER", Model = "stryker", Car = true, Extras = new[] { Periscopes }, Under = .734f, Health = 2200f, FireHurts = 60f, Cabin = true, Plates = true, StopsHeavy = true, Crew = 11, Tires = 16f, Mass = 4f, Steady = .35f, Pull = .8f, Turning = .9f,
            WheelX = 1.14f, WheelY = .56f, Axles = StrykerAxles, Steered = 2, WheelR = .56f, HubR = .19f, Windows = new VehicleWindow[0], TopKmh = 97f, Steering = new P3(-.64f, 1.33f, 1.83f), SteerRim = .19f, SteerTilt = 35f,
            Seats = new[] { new P3(-.64f, .98f, 1.33f), new P3(-.7f, 1.02f, -.42f), new P3(-.7f, 1.02f, -.94f), new P3(-.7f, 1.02f, -1.46f), new P3(-.7f, 1.02f, -1.98f), new P3(-.7f, 1.02f, -2.5f), new P3(.7f, 1.02f, -.88f), new P3(.7f, 1.02f, -1.4f), new P3(.7f, 1.02f, -1.92f), new P3(.7f, 1.02f, -2.44f) },
            SeatTurn = new[] { 0f, 90f, 90f, 90f, 90f, 90f, -90f, -90f, -90f, -90f },
            Doors = new[] { new VehicleDoor(-1.6f, -.2f, .9f, 2.4f, .7f, 2.3f, 0, 1, new P3(-2.1f, -.3f, 1.33f), -1f, 0f), new VehicleDoor(-.95f, .95f, .5f, 2.2f, -3.6f, -2.9f, 1, 9, new P3(0f, -.3f, -5.1f), 0f, -1f) },
            Rear = new[] { new P3(0f, .64f, -3.27f) }, RearOpens = 101f,
            Ring = new P3(.46f, 2.37f, .27f), RoofGun = new P3(.46f, 3.015f, .29f), RoofGunner = new P3(.48f, 1.12f, .12f), RoofGunMount = "m2", Below = true, Sight = new P3(.06f, 2.79f, 1.37f), GunUp = 50f, GunDown = 15f,
            TurretY = 2.37f, Zones = StrykerZones(), Boxes = StrykerBoxes(), Wide = 2.72f, Long = 6.95f, Smoke = new P3(.45f, 1.95f, 2.3f), AmmoFire = new P3(1.1f, 1.35f, -2.9f),
        };

        // ---------- the enemy's: the BTR-80 ----------
        // Thin: a .50 goes through sides, back, roof and turret, a rifle through nothing but the two windshields, whose lids are up, so its driver can be sniped. The engine lies in the back behind the men, a tank on either side of its cooler (looked up).
        // Driver, commander, a gunner who turns with the 14.5 mm, one more behind the commander, six back to back; the door in each side lies between the second and the third wheel.
        static readonly float[] BtrAxles = { 2.2f, .85f, -.85f, -2.2f };
        static VehicleZone[] BtrZones()
        {
            return EightWheels(1.205f, .565f, BtrAxles, Zone(VehiclePart.Engine, -380, 380, 640, 1500, -2950, -1350), Zone(VehiclePart.Fuel, -1180, -760, 1345, 1720, -3440, -2840), Zone(VehiclePart.Fuel, 760, 1180, 1345, 1720, -3440, -2840),
                Zone(VehiclePart.Driver, -700, -240, 840, 1760, 1870, 2390), Zone(VehiclePart.Gunner, -230, 230, 940, 1860, 640, 1160, true), Zone(VehiclePart.Passenger1, 240, 700, 840, 1760, 1870, 2390), Zone(VehiclePart.Passenger2, 330, 790, 780, 1700, 920, 1440),
                Zone(VehiclePart.Passenger3, 0, 420, 780, 1700, 60, 540), Zone(VehiclePart.Passenger4, 0, 420, 780, 1700, -460, 20), Zone(VehiclePart.Passenger5, 0, 420, 780, 1700, -980, -500), Zone(VehiclePart.Passenger6, -420, 0, 780, 1700, 60, 540), Zone(VehiclePart.Passenger7, -420, 0, 780, 1700, -460, 20), Zone(VehiclePart.Passenger8, -420, 0, 780, 1700, -980, -500));
        }
        static VehicleBox[] BtrBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; return EightBoxes(1.205f, .565f, BtrAxles, new[]
            {
                new VehicleBox("floor", h, -.74f, .74f, .49f, .55f, -3.2f, 2.8f), new VehicleBox("side low L", h, -.75f, -.7f, .55f, 1.33f, -3.2f, 2.6f, thin: 1), new VehicleBox("side low R", h, .7f, .75f, .55f, 1.33f, -3.2f, 2.6f, thin: 1), new VehicleBox("ledge L", h, -1.42f, -.74f, 1.3f, 1.34f, -3.45f, 2.47f, thin: 1), new VehicleBox("ledge R", h, .74f, 1.42f, 1.3f, 1.34f, -3.45f, 2.47f, thin: 1),
                new VehicleBox("side L", h, -1.43f, -1.28f, 1.32f, 1.55f, -3.48f, 2.45f, thin: 1), new VehicleBox("side R", h, 1.28f, 1.43f, 1.32f, 1.55f, -3.48f, 2.45f, thin: 1), new VehicleBox("side middle L", h, -1.3f, -1.15f, 1.52f, 1.75f, -3.47f, 2.4f, thin: 1), new VehicleBox("side middle R", h, 1.15f, 1.3f, 1.52f, 1.75f, -3.47f, 2.4f, thin: 1),
                new VehicleBox("side high L", h, -1.17f, -1.02f, 1.72f, 1.94f, -3.46f, 2.15f, thin: 1), new VehicleBox("side high R", h, 1.02f, 1.17f, 1.72f, 1.94f, -3.46f, 2.15f, thin: 1), new VehicleBox("roof", h, -1.05f, 1.05f, 1.89f, 1.94f, -3.44f, .5f, thin: 1), new VehicleBox("roof front", h, -1.05f, 1.05f, 1.89f, 1.94f, 1.74f, 2.12f, thin: 1), new VehicleBox("roof L", h, -1.05f, -.62f, 1.89f, 1.94f, .5f, 1.74f, thin: 1), new VehicleBox("roof R", h, .62f, 1.05f, 1.89f, 1.94f, .5f, 1.74f, thin: 1), new VehicleBox("back", h, -1.3f, 1.3f, 1f, 1.9f, -3.52f, -3.44f, thin: 1), new VehicleBox("back low", h, -1f, 1f, .62f, 1f, -3.42f, -3.34f, thin: 1), new VehicleBox("engine wall", h, -1.2f, 1.2f, .55f, 1.9f, -1.3f, -1.25f, thin: 1),
                new VehicleBox("front top", h, -.95f, .95f, 1.856f, 1.916f, 2.101f, 2.201f, false, 38.1f), new VehicleBox("front bottom", h, -.97f, .97f, 1.517f, 1.577f, 2.532f, 2.632f, false, 38.1f), new VehicleBox("front middle", h, -.104f, .104f, 1.686f, 1.746f, 2.142f, 2.591f, false, 38.1f), new VehicleBox("front side L", h, -1f, -.756f, 1.686f, 1.746f, 2.142f, 2.591f, false, 38.1f), new VehicleBox("front side R", h, .756f, 1f, 1.686f, 1.746f, 2.142f, 2.591f, false, 38.1f),
                new VehicleBox("glass0", h, -.756f, -.104f, 1.737f, 1.767f, 2.174f, 2.614f, true, 38.1f, 2), new VehicleBox("glass1", h, .104f, .756f, 1.737f, 1.767f, 2.174f, 2.614f, true, 38.1f, 2),
                new VehicleBox("front deck", h, -.98f, .98f, 1.3f, 1.48f, 2.62f, 3.95f), new VehicleBox("nose", h, -1f, 1f, 1.05f, 1.3f, 2.8f, 3.7f), new VehicleBox("nose low", h, -1f, 1f, .64f, 1.05f, 2.8f, 3.2f), new VehicleBox("front corner L", h, -1.28f, -.98f, 1f, 1.42f, 2.45f, 3.1f), new VehicleBox("front corner R", h, .98f, 1.28f, 1f, 1.42f, 2.45f, 3.1f),
                new VehicleBox("door low L", h, -1.3f, -.75f, .7f, 1.3f, -.18f, .18f, thin: 1), new VehicleBox("door low R", h, .75f, 1.3f, .7f, 1.3f, -.18f, .18f, thin: 1), new VehicleBox("exhaust L", h, -1.25f, -1f, 1.77f, 2.02f, -3.55f, -1.65f, true), new VehicleBox("exhaust R", h, 1f, 1.25f, 1.77f, 2.02f, -3.55f, -1.65f, true),
                new VehicleBox("engine box", h, -.33f, .33f, .7f, 1.45f, -2.9f, -1.4f, true), new VehicleBox("turret low", t, -.62f, .62f, 1.95f, 2.12f, -.62f, .62f, thin: 1), new VehicleBox("turret high", t, -.42f, .42f, 2.12f, 2.28f, -.42f, .42f, thin: 1), new VehicleBox("mantlet box", g, -.15f, .15f, -.11f, .11f, .2f, .5f), new VehicleBox("barrel box", g, -.05f, .05f, -.05f, .05f, .5f, 1.5f, true),
            });
        }
        public static readonly VehicleSpec Btr80 = new VehicleSpec
        {
            Id = "btr80", Name = "BTR-80", Model = "btr80", Car = true, Under = .734f, Health = 1700f, FireHurts = 60f, Cabin = true, Plates = true, Crew = 10, Tires = 16f, Mass = 3.5f, Steady = .3f, Pull = .78f, Turning = .85f,
            WheelX = 1.205f, WheelY = .565f, Axles = BtrAxles, Steered = 2, WheelR = .565f, HubR = .19f, Panes = 2, Windows = new VehicleWindow[0], TopKmh = 80f, Steering = new P3(-.47f, 1.21f, 2.59f), SteerRim = .19f, SteerTilt = 35f,
            Seats = new[] { new P3(-.47f, .86f, 2.13f), new P3(.47f, .86f, 2.13f), new P3(.56f, .8f, 1.18f), new P3(.13f, .8f, .3f), new P3(.13f, .8f, -.22f), new P3(.13f, .8f, -.74f), new P3(-.13f, .8f, .3f), new P3(-.13f, .8f, -.22f), new P3(-.13f, .8f, -.74f) }, SeatTurn = new[] { 0f, 0f, 0f, 90f, 90f, 90f, -90f, -90f, -90f },
            Doors = new[] { new VehicleDoor(-1.6f, -.1f, 1.2f, 2.4f, 1.5f, 2.9f, 0, 1, new P3(-2.1f, -.3f, 2.13f), -1f, 0f), new VehicleDoor(.1f, 1.6f, 1.2f, 2.4f, 1.5f, 2.9f, 1, 1, new P3(2.1f, -.3f, 2.13f), 1f, 0f), new VehicleDoor(.9f, 1.7f, .5f, 2f, -.9f, .7f, 2, 4, new P3(2.1f, -.3f, -.1f), 1f, 0f), new VehicleDoor(-1.7f, -.9f, .5f, 2f, -.9f, .7f, 6, 3, new P3(-2.1f, -.3f, -.1f), -1f, 0f) },
            Ring = new P3(0f, 1.94f, 1.12f), Trunnion = new P3(0f, 2.12f, 1.42f), MuzzleZ = 2.96f, Sight = new P3(.25f, 2.36f, 1.54f), RoofGunner = new P3(0f, .96f, .9f), Up = 60f, Down = 4f, TurnSpeed = 50f,
            MainGun = new VehicleGun { Name = "14.5 mm KPVT", AimFov = 30f, Shots = new GunShots { Damage = 90f, Balance = 250f, Push = 150f, Speed = 950f, Full = 700f, Far = 1800f, Least = .65f, Rpm = 450f, Auto = true, Reach = 800f, Rounds = 50, Spare = -2, Reload = 6f, Hard = true } },
            TurretY = 1.95f, Zones = BtrZones(), Boxes = BtrBoxes(), Wide = 2.9f, Long = 7.65f, Smoke = new P3(0f, 2f, -2.2f), AmmoFire = new P3(.97f, 1.9f, -3.1f),
        };
    }
}
