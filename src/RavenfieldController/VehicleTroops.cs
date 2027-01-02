// The two light tracked carriers: the M113 on your side and the MT-LB on the enemy's (Nick, 2 Jan 2027: "let's also do M113 and the equivalent on the Russian side"; both looks approved the same day).
// Measures and weak spots only, no Unity: m113.py and mtlb.py, in docs/vehicles/source of the project files. The rules are those of the other tracked carriers (VehicleCarriers.cs).
// Their walls are plates with a room between them, so nobody in it sits inside a block. A .50 that comes through a side or the back hits the first thing behind it (ThinSides).
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        // A tilted plate from its lower front edge to its upper rear one (or the other way round for a back that leans), as thick as said, its outer face on that line.
        static VehicleBox Slope(string name, float x, float y0, float z0, float y1, float z1, float thick)
        {
            float dy = y1 - y0, dz = z0 - z1, l = (float)Math.Sqrt(dy * dy + dz * dz), y = (y0 + y1) / 2f - thick / 2f * dz / l, z = (z0 + z1) / 2f - thick / 2f * dy / l;
            return new VehicleBox(name, VehicleOn.Hull, -x, x, y - thick / 2f, y + thick / 2f, z - l / 2f, z + l / 2f, false, (float)(Math.Atan2(dy, dz) * 180.0 / Math.PI));
        }
        // Eight men on two benches, four on each side from front to rear, facing each other.
        static P3[] Benches(P3 driver, float x, float y, float[] z)
        {
            var l = new List<P3> { driver }; foreach (float side in new[] { -x, x }) foreach (float at in z) l.Add(new P3(side, y, at)); return l.ToArray();
        }
        static readonly float[] FacingTurn = { 0f, 90f, 90f, 90f, 90f, -90f, -90f, -90f, -90f };
        static void BenchZones(List<VehicleZone> l, int x, int half, int y0, int y1, int[] z)
        {
            for (int i = 0; i < 8; i++) { int at = z[i % 4], side = i < 4 ? -x : x; l.Add(Zone(VehiclePart.Passenger1 + i, side - half, side + half, y0, y1, at - 210, at + 210)); }
        }

        // ---------- yours: the M113 ----------
        // The A3: engine in front on the right, driver beside it on the left, a man at our M2 behind plates in the middle, a ramp, and its fuel in two armored boxes outside beside that ramp (inetres.com), away from the men.
        static VehicleZone[] M113Zones()
        {
            var l = new List<VehicleZone>
            {
                Zone(VehiclePart.Driver, -830, -290, 620, 1860, 560, 1060), Zone(VehiclePart.Commander, -260, 260, 1125, 2885, -468, -68, true), Zone(VehiclePart.Engine, 0, 800, 520, 1560, 560, 1480), Zone(VehiclePart.Engine, -780, 780, 560, 1000, 1560, 2200),      // the second is the gearbox
                Zone(VehiclePart.Fuel, -1250, -850, 700, 1780, -2780, -2430), Zone(VehiclePart.Fuel, 850, 1250, 700, 1780, -2780, -2430),
            };
            BenchZones(l, 640, 180, 470, 1720, new[] { -500, -950, -1400, -1850 }); return l.ToArray();
        }
        static VehicleBox[] M113Boxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret; return new[]
            {
                Slope("front plate", 1.27f, .94f, 2.431f, 1.83f, 1.553f, .08f), Slope("low front", .87f, .74f, 2.395f, .94f, 2.431f, .08f), Slope("nose", .87f, .41f, 1.95f, .74f, 2.395f, .08f),
                new VehicleBox("floor", h, -.87f, .87f, .41f, .47f, -2.08f, 1.95f), new VehicleBox("roof", h, -1.25f, 1.25f, 1.77f, 1.83f, -2.4f, 1.55f),
                new VehicleBox("side L", h, -1.27f, -1.21f, .94f, 1.83f, -2.3f, 1.5f), new VehicleBox("side R", h, 1.21f, 1.27f, .94f, 1.83f, -2.3f, 1.5f), new VehicleBox("front side L", h, -1.27f, -1.21f, .94f, 1.38f, 1.5f, 1.95f), new VehicleBox("front side R", h, 1.21f, 1.27f, .94f, 1.38f, 1.5f, 1.95f),
                new VehicleBox("tub L", h, -.87f, -.83f, .47f, .94f, -2.15f, 2.1f), new VehicleBox("tub R", h, .83f, .87f, .47f, .94f, -2.15f, 2.1f), new VehicleBox("ledge L", h, -1.27f, -.83f, .94f, .98f, -2.19f, 2.3f), new VehicleBox("ledge R", h, .83f, 1.27f, .94f, .98f, -2.19f, 2.3f),
                new VehicleBox("sights", h, -.9f, -.22f, 1.83f, 1.95f, 1f, 1.25f, true),      // the driver's sight blocks on the roof: without a box a round flies over them
                new VehicleBox("engine wall", h, -1.21f, 1.21f, .47f, 1.77f, .49f, .53f),
                new VehicleBox("ramp box", h, -.8f, .8f, .482f, 1.772f, -2.336f, -2.256f, false, -13.6f), new VehicleBox("post L", h, -1.25f, -.8f, .94f, 1.83f, -2.4f, -2.3f), new VehicleBox("post R", h, .8f, 1.25f, .94f, 1.83f, -2.4f, -2.3f),
                new VehicleBox("fuel box L", h, -1.27f, -.83f, .56f, 1.82f, -2.84f, -2.41f), new VehicleBox("fuel box R", h, .83f, 1.27f, .56f, 1.82f, -2.84f, -2.41f),
                new VehicleBox("track box L", h, -1.27f, -.889f, .04f, .86f, -2.2f, 2.3f, true), new VehicleBox("track box R", h, .889f, 1.27f, .04f, .86f, -2.2f, 2.3f, true),
                new VehicleBox("cupola", t, -.45f, .45f, 1.84f, 1.98f, -.45f, .45f), new VehicleBox("plate L", t, -.47f, -.1f, 1.98f, 2.375f, .5f, .7f, true), new VehicleBox("plate R", t, .1f, .47f, 1.98f, 2.375f, .5f, .7f, true), new VehicleBox("plate side L", t, -.5f, -.48f, 2.06f, 2.31f, .17f, .5f, true), new VehicleBox("plate side R", t, .48f, .5f, 2.06f, 2.31f, .17f, .5f, true),
            };
        }
        public static readonly VehicleSpec M113 = new VehicleSpec
        {
            Id = "m113", Name = "M113", Model = "m113", Carrier = true, ThinSides = true, Cupola = true, Health = 1700f, FireHurts = 50f, Crew = 3, Push = 9f, TurnPush = 2.7f, FrontArmor = .3f, HatchOpens = new P3(0f, 0f, 105f), GlassStays = true,
            Wheels = new[] { 1.408f, .741f, .074f, -.593f, -1.26f }, WheelY = .339f, WheelR = .305f, TrackX = 1.0795f, TrackW = .381f, IdlerY = .505f, IdlerZ = -1.985f, IdlerR = .225f, SprocketY = .6f, SprocketZ = 2.085f, SprocketR = .222f, Pitch = .15139f,
            Hatch = new P3(-.86f, 1.86f, .82f), Head = new P3(-.56f, 1.99f, .84f), Ring = new P3(0f, 1.83f, -.218f), RoofGun = new P3(0f, 2.37f, .342f), RoofGunner = new P3(0f, 1.125f, -.228f), DriverEye = new P3(-.56f, 1.95f, 1.33f), RoofGunMount = "m2",
            TurretY = 1.84f, TrackTop = .82f, TrackIn = .88f, Zones = M113Zones(), Boxes = M113Boxes(), Wide = 2.54f, Long = 5.32f, Smoke = new P3(.6f, 1.95f, .9f), AmmoFire = new P3(0f, 1.9f, -.2f), FuelFire = new P3(-1.05f, 1.7f, -2.62f), Rear = new[] { new P3(0f, .5f, -2.145f) }, RearOpens = 103f,
            Windows = new[] { new VehicleWindow(new P3(-.56f, 1.891f, 1.262f), new P3(0f, 0f, 1f)), new VehicleWindow(new P3(-.788f, 1.891f, 1.199f), new P3(-.515f, 0f, .857f)), new VehicleWindow(new P3(-.332f, 1.891f, 1.199f), new P3(.515f, 0f, .857f)) },
            Seats = Benches(new P3(-.56f, .8f, .78f), .64f, .86f, new[] { -.5f, -.95f, -1.4f, -1.85f }), SeatTurn = FacingTurn, Floor = .47f,
        };

        // ---------- the enemy's: the MT-LB ----------
        // Driver on the left behind a big window, a man in a small turret with a PKT beside him, the engine right behind the driver (armyrecognition.com), two doors at the back. Four tanks at the rear, two on the floor under the men and two in the sides
        // (selhoztehnik.com): hit there it burns where they sit.
        static VehicleZone[] MtlbZones()
        {
            var l = new List<VehicleZone>
            {
                Zone(VehiclePart.Driver, -660, -200, 470, 1590, 1030, 1800), Zone(VehiclePart.Gunner, 200, 660, 500, 1800, 926, 1516, true), Zone(VehiclePart.Engine, -900, -60, 470, 1480, -250, 760), Zone(VehiclePart.Engine, -800, 800, 480, 1000, 2030, 2560),
                Zone(VehiclePart.Fuel, -1000, -515, 465, 690, -2950, -1900), Zone(VehiclePart.Fuel, 515, 1000, 465, 690, -2950, -1900), Zone(VehiclePart.Fuel, -1160, -1000, 1070, 1420, -2950, -1900), Zone(VehiclePart.Fuel, 1000, 1160, 1070, 1420, -2950, -1900), Zone(VehiclePart.Gun, 340, 520, 1660, 1810, 1036, 1546, true),
            };
            BenchZones(l, 780, 170, 460, 1570, new[] { -1010, -1560, -2110, -2660 }); return l.ToArray();
        }
        static VehicleBox[] MtlbBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; var l = new List<VehicleBox>
            {
                Slope("windshield frame", .95f, 1.29f, 1.99f, 1.605f, 1.7f, .06f), Slope("front plate", .95f, 1.096f, 3.084f, 1.29f, 1.99f, .06f), Slope("nose", 1f, .76f, 2.86f, 1.07f, 3.08f, .08f), Slope("low front", 1.03f, .42f, 2.58f, .76f, 2.86f, .08f),
                new VehicleBox("floor", h, -1.035f, 1.035f, .42f, .46f, -2.94f, 2.5f), new VehicleBox("roof", h, -1f, 1f, 1.56f, 1.605f, -3.09f, 1.7f), new VehicleBox("engine wall", h, -1f, 1f, .46f, 1.56f, -.32f, -.29f),
                new VehicleBox("low back", h, -1.03f, 1.03f, .5f, .86f, -3.1f, -3.05f), new VehicleBox("door box L", h, -.806f, -.02f, .862f, 1.574f, -3.15f, -3.1f), new VehicleBox("door box R", h, .02f, .806f, .862f, 1.574f, -3.15f, -3.1f), new VehicleBox("post L", h, -1.12f, -.81f, .86f, 1.6f, -3.1f, -3.05f), new VehicleBox("post R", h, .81f, 1.12f, .86f, 1.6f, -3.1f, -3.05f),
                new VehicleBox("tub L", h, -1.035f, -1f, .46f, 1.03f, -3.05f, 2.6f), new VehicleBox("tub R", h, 1f, 1.035f, .46f, 1.03f, -3.05f, 2.6f), new VehicleBox("ledge L", h, -1.24f, -1f, 1.03f, 1.055f, -3.09f, 1.9f), new VehicleBox("ledge R", h, 1f, 1.24f, 1.03f, 1.055f, -3.09f, 1.9f),
                new VehicleBox("track box L", h, -1.425f, -1.075f, .04f, .9f, -2.95f, 2.6f, true), new VehicleBox("track box R", h, 1.075f, 1.425f, .04f, .9f, -2.95f, 2.6f, true), new VehicleBox("turret box", t, -.33f, .33f, 1.6f, 1.88f, -.33f, .33f), new VehicleBox("barrel box", g, -.04f, .04f, -.04f, .04f, .1f, .68f, true),
            };
            for (int i = 0; i < 3; i++)      // the leaning side in three steps: a box only tilts forward
            {
                float y = 1.055f + i * .1834f, x = 1.215f - i * .08f;
                l.Add(new VehicleBox("side L" + i, h, -x, -x + .05f, y, y + .1834f, -3.09f, 1.72f - i * .06f)); l.Add(new VehicleBox("side R" + i, h, x - .05f, x, y, y + .1834f, -3.09f, 1.72f - i * .06f));
            }
            return l.ToArray();
        }
        public static readonly VehicleSpec Mtlb = new VehicleSpec
        {
            Id = "mtlb", Name = "MT-LB", Model = "mtlb", GunName = "PKT machine gun", Carrier = true, ThinSides = true, Health = 1500f, FireHurts = 50f, Crew = 2, Push = 8.5f, TurnPush = 2.6f, FrontArmor = .3f, HatchOpens = new P3(-100f, 0f, 0f), GlassStays = true, DriverWindows = 1,
            MainGun = new VehicleGun { Name = "PKT machine gun", AimFov = 40f, Shots = new GunShots { Damage = 52f, Balance = 75f, Push = 110f, Speed = 825f, Full = 300f, Far = 1000f, Least = .65f, Rpm = 700f, Auto = true, Reach = 600f, Rounds = 250, Spare = -2, Reload = 8f } },
            Wheels = new[] { 1.69f, .96f, .23f, -.5f, -1.23f, -1.96f }, WheelY = .373f, WheelR = .335f, TrackX = 1.25f, TrackW = .35f, IdlerY = .565f, IdlerZ = -2.69f, IdlerR = .235f, SprocketY = .64f, SprocketZ = 2.352f, SprocketR = .245f, Pitch = .11095f,
            Hatch = new P3(-.43f, 1.625f, .87f), Head = new P3(-.43f, 1.77f, 1.2f), Ring = new P3(.43f, 1.605f, 1.186f), Trunnion = new P3(.43f, 1.735f, 1.441f), MuzzleZ = 2.141f, Sight = new P3(.43f, 1.99f, 1.3f), Up = 30f, Down = 5f, TurnSpeed = 60f, Recoil = 0f,
            TurretY = 1.62f, TrackTop = .88f, TrackIn = 1.05f, Zones = MtlbZones(), Boxes = MtlbBoxes(), Wide = 2.85f, Long = 6.45f, Smoke = new P3(-.5f, 1.65f, .25f), AmmoFire = new P3(.43f, 1.8f, 1.186f), FuelFire = new P3(.75f, 1.3f, -2.4f), Rear = new[] { new P3(-.806f, .862f, -3.105f), new P3(.806f, .862f, -3.105f) }, RearOpens = 112f,
            Windows = new[] { new VehicleWindow(new P3(-.536f, 1.448f, 1.825f), new P3(0f, .677f, .736f)), new VehicleWindow(new P3(.536f, 1.448f, 1.825f), new P3(0f, .677f, .736f)) }, WindowW = .36f, WindowH = .2f,
            Seats = Benches(new P3(-.47f, .65f, 1.29f), .78f, .65f, new[] { -1.01f, -1.56f, -2.11f, -2.66f }), SeatTurn = FacingTurn, Floor = .462f,      // low, because there is only 1.1 m between floor and roof
        };
    }
}
