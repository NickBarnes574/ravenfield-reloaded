// The Vityaz (DT-10PM; Nick, 2 Jan 2027: "Let's do all of them"; look approved the same day): the enemy's big snow carrier, two tracked parts on a joint, in winter camouflage. The Sno-Cat's rival on maps with snow.
// Driver, a passenger and a man at a PKB in a ring on the cab's roof in front, the engine behind them, ten soldiers under the canvas of the rear part, who get out through its door. Four tracks as on the Sno-Cat (VehicleSnocat.cs), the joint: VehicleJoint.cs.
// Numbers only, no Unity; the space of a straight one: what is behind JointZ is on the rear part. Measures: vityaz.py, in docs/vehicles/source of the project files. All numbers of damage and speed are our choices.
using System;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        static VehicleZone[] VityazZones()
        {
            var l = new System.Collections.Generic.List<VehicleZone>
            {
                Zone(VehiclePart.Engine, -620, 620, 1120, 2080, -500, 1250), Zone(VehiclePart.Fuel, -280, 280, 460, 760, -2500, -900), Zone(VehiclePart.Fuel, -1300, 1300, 1100, 1420, -1500, -850), Zone(VehiclePart.Gunner, -240, 240, 1640, 3400, 1810, 2170, true),
                Zone(VehiclePart.Driver, -990, -530, 1440, 2400, 1870, 2330), Zone(VehiclePart.Passenger1, 670, 1130, 1440, 2400, 1870, 2330),
                // tracks: the long run on the ground, and the part over it between the drums
                Zone(VehiclePart.Wheel0, -1380, -320, 0, 500, -1950, 1900), Zone(VehiclePart.Wheel0, -1380, -320, 500, 870, -2800, 2350), Zone(VehiclePart.Wheel2, 320, 1380, 0, 500, -1950, 1900), Zone(VehiclePart.Wheel2, 320, 1380, 500, 870, -2800, 2350),
                Zone(VehiclePart.Wheel1, -1380, -320, 0, 500, -8865, -4395), Zone(VehiclePart.Wheel1, -1380, -320, 500, 870, -9685, -3885), Zone(VehiclePart.Wheel3, 320, 1380, 0, 500, -8865, -4395), Zone(VehiclePart.Wheel3, 320, 1380, 500, 870, -9685, -3885),
            };
            for (int i = 0; i < 10; i++) { int x = i < 5 ? -960 : 960, z = -6185 - i % 5 * 750; l.Add(Zone(VehiclePart.Passenger2 + i, x - 230, x + 230, 1500, 2480, z - 230, z + 230)); }
            return l.ToArray();
        }
        // Sheet metal, canvas and glass: none of it stops a bullet. The tubs between the tracks and the joint do.
        static VehicleBox[] VityazBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                // ---- the front part: cab, engine, a short bed under canvas
                new VehicleBox("floor", h, -1.36f, 1.36f, 1.03f, 1.1f, -2.97f, 2.55f, thin: 2), new VehicleBox("tub", h, -.3f, .3f, .6f, 1.03f, -2.9f, 2.2f),
                new VehicleBox("side L", h, -1.4f, -1.34f, 1.08f, 2.28f, -3f, 1.49f, thin: 2), new VehicleBox("side R", h, 1.34f, 1.4f, 1.08f, 2.28f, -3f, 1.49f, thin: 2), new VehicleBox("back wall", h, -1.36f, 1.36f, 1.08f, 2.28f, -3f, -2.95f, thin: 2), new VehicleBox("cab wall", h, -1.36f, 1.36f, 1.08f, 2.28f, 1.47f, 1.52f, thin: 2),
                new VehicleBox("engine lid", h, -1.36f, 1.36f, 2.23f, 2.28f, -.82f, 1.49f, thin: 2), new VehicleBox("engine box", h, -.5f, .5f, 1.15f, 2.05f, -.45f, 1.2f, true),
                new VehicleBox("canvas front", h, -.78f, .78f, 2.46f, 2.56f, -3f, -.82f, thin: 2), new VehicleBox("canvas front L", h, -1.39f, -.78f, 2.28f, 2.44f, -3f, -.82f, thin: 2), new VehicleBox("canvas front R", h, .78f, 1.39f, 2.28f, 2.44f, -3f, -.82f, thin: 2),
                new VehicleBox("cab side L", h, -1.4f, -1.33f, 1.08f, 1.815f, 1.52f, 2.95f, thin: 2), new VehicleBox("cab side R", h, 1.33f, 1.4f, 1.08f, 1.815f, 1.52f, 2.95f, thin: 2), new VehicleBox("rear post L", h, -1.38f, -1.28f, 1.815f, 2.3f, 1.52f, 2f, thin: 2), new VehicleBox("rear post R", h, 1.28f, 1.38f, 1.815f, 2.3f, 1.52f, 2f, thin: 2),
                new VehicleBox("front post L", h, -1.37f, -1.25f, 1.815f, 2.3f, 2.49f, 2.66f, thin: 2), new VehicleBox("front post R", h, 1.25f, 1.37f, 1.815f, 2.3f, 2.49f, 2.66f, thin: 2), new VehicleBox("cab header L", h, -1.33f, -1.18f, 2.3f, 2.44f, 1.5f, 2.55f, thin: 2), new VehicleBox("cab header R", h, 1.18f, 1.33f, 2.3f, 2.44f, 1.5f, 2.55f, thin: 2),
                // the roof in four parts around the ring
                new VehicleBox("roof front", h, -1.18f, 1.18f, 2.41f, 2.47f, 2.37f, 2.6f, thin: 2), new VehicleBox("roof L", h, -1.18f, -.36f, 2.41f, 2.47f, 1.65f, 2.37f, thin: 2), new VehicleBox("roof R", h, .36f, 1.18f, 2.41f, 2.47f, 1.65f, 2.37f, thin: 2), new VehicleBox("roof back", h, -1.18f, 1.18f, 2.41f, 2.47f, 1.5f, 1.65f, thin: 2),
                new VehicleBox("windshield header", h, -1.25f, 1.25f, 2.31f, 2.41f, 2.56f, 2.64f, thin: 2), new VehicleBox("nose", h, -1.38f, 1.38f, 1.23f, 1.65f, 2.95f, 3.28f, thin: 2), new VehicleBox("nose top", h, -1.38f, 1.38f, 1.65f, 1.79f, 2.88f, 3.05f, thin: 2), new VehicleBox("nose low", h, -1.3f, 1.3f, .92f, 1.23f, 2.5f, 2.95f, thin: 1),
                // glass: the three of the windshield lean back, the doors' windows are nearly upright
                new VehicleBox("glass0", h, -1.215f, -.47f, 1.83f, 2.345f, 2.75f, 2.782f, true, -29.6f, 2), new VehicleBox("glass1", h, -.395f, .395f, 1.83f, 2.345f, 2.75f, 2.782f, true, -29.6f, 2), new VehicleBox("glass2", h, .47f, 1.215f, 1.83f, 2.345f, 2.75f, 2.782f, true, -29.6f, 2),
                new VehicleBox("glass3", h, -1.376f, -1.304f, 1.815f, 2.29f, 2f, 2.49f, true, thin: 2), new VehicleBox("glass4", h, 1.304f, 1.376f, 1.815f, 2.29f, 2f, 2.49f, true, thin: 2),
                new VehicleBox("wheel box0", h, -1.38f, -.32f, .05f, .5f, -1.9f, 1.85f, true), new VehicleBox("wheel top0", h, -1.38f, -.32f, .5f, .87f, -2.78f, 2.33f, true), new VehicleBox("wheel box2", h, .32f, 1.38f, .05f, .5f, -1.9f, 1.85f, true), new VehicleBox("wheel top2", h, .32f, 1.38f, .5f, .87f, -2.78f, 2.33f, true),
                new VehicleBox("joint front", h, -.12f, .12f, .6f, .96f, -3.45f, -2.9f),
                // ---- the rear part: the squad's
                new VehicleBox("joint rear", h, -.12f, .12f, .6f, .96f, -4.06f, -3.52f), new VehicleBox("rear tub", h, -.3f, .3f, .6f, 1.03f, -10.3f, -4.06f), new VehicleBox("rear floor", h, -1.36f, 1.36f, 1.03f, 1.1f, -10.34f, -4f, thin: 2),
                new VehicleBox("rear side L", h, -1.4f, -1.34f, 1.08f, 2.28f, -10.37f, -3.97f, thin: 2), new VehicleBox("rear side R", h, 1.34f, 1.4f, 1.08f, 2.28f, -10.37f, -3.97f, thin: 2), new VehicleBox("rear front wall", h, -1.36f, 1.36f, 1.08f, 2.28f, -4.02f, -3.97f, thin: 2),
                new VehicleBox("rear wall L", h, -1.36f, -.43f, 1.08f, 2.28f, -10.37f, -10.32f, thin: 2), new VehicleBox("rear wall R", h, .43f, 1.36f, 1.08f, 2.28f, -10.37f, -10.32f, thin: 2), new VehicleBox("rear door", h, -.43f, .43f, 1.1f, 2.28f, -10.37f, -10.32f, thin: 2),
                new VehicleBox("canvas rear", h, -.78f, .78f, 2.57f, 2.66f, -10.37f, -3.97f, thin: 2), new VehicleBox("canvas rear L", h, -1.39f, -.78f, 2.47f, 2.52f, -10.37f, -3.97f, thin: 2), new VehicleBox("canvas rear R", h, .78f, 1.39f, 2.47f, 2.52f, -10.37f, -3.97f, thin: 2),      // the soldiers' helmets end under these
                new VehicleBox("wheel box1", h, -1.38f, -.32f, .05f, .5f, -8.82f, -4.44f, true), new VehicleBox("wheel top1", h, -1.38f, -.32f, .5f, .87f, -9.66f, -3.91f, true), new VehicleBox("wheel box3", h, .32f, 1.38f, .05f, .5f, -8.82f, -4.44f, true), new VehicleBox("wheel top3", h, .32f, 1.38f, .5f, .87f, -9.66f, -3.91f, true),
            };
        }
        static P3[] VityazSeats()
        {
            var l = new P3[12]; l[0] = new P3(-.76f, 1.44f, 2.1f); l[1] = new P3(.9f, 1.44f, 2.1f); for (int i = 0; i < 10; i++) l[i + 2] = new P3(i < 5 ? -.96f : .96f, 1.5f, -6.185f - i % 5 * .75f); return l;
        }
        public static readonly VehicleSpec Vityaz = new VehicleSpec
        {
            Id = "vityaz", Name = "VITYAZ", Model = "vityaz", Car = true, Cabin = true, Under = .734f, Health = 1800f, FireHurts = 60f, Crew = 13, Tires = 16f, Mass = 2f, Steady = .1f, Pull = .6f, Turning = 1.2f, TopKmh = 45f,
            JointZ = -3.485f, JointY = .76f, RearZ = -6.63f, RearFeet = new[] { -4.85f, -8.41f }, WholeLong = 13.65f, RamFront = new P3(.33f, .93f, -2.99f), RamRear = new P3(.33f, .93f, -3.99f),
            Rollers = new[] { new[] { 1.495f, .52f, -.48f, -1.495f }, new[] { -4.85f, -5.74f, -6.63f, -7.52f, -8.41f } }, Drums = new[] { new[] { 2.11f, -2.56f }, new[] { -4.125f, -9.445f } }, DrumY = .625f, SprocketR = .225f,
            Tracks = new[] { new P3(-.85f, .435f, 0f), new P3(-.85f, .435f, -6.63f), new P3(.85f, .435f, 0f), new P3(.85f, .435f, -6.63f) }, TrackLong = 5.3f, TrackW = 1.06f, Pitch = .14942f, RearPitch = .15056f, Rocks = 0f,
            WheelX = .85f, WheelY = .435f, Axles = new[] { 1.6f, -1.6f }, WheelR = .435f, HubR = .385f, Panes = 5, Windows = new VehicleWindow[0], EyeAhead = .125f, Steering = new P3(-.76f, 1.79f, 2.55f), SteerRim = .23f, SteerTilt = 38f,
            Extras = new[] { "cover0" }, Seats = VityazSeats(), SeatTurn = BenchTurn, Floor = 1.1f, Doors = new[] { new VehicleDoor(-.95f, .95f, .5f, 2.3f, -10.9f, -10f, 2, 10, new P3(0f, -.3f, -11.4f), 0f, -1f) }, Rear = new[] { new P3(.43f, 1.17f, -10.37f) }, RearOpens = 112f, RearLeaf = true,
            Ring = new P3(0f, 2.47f, 2.01f), RoofGun = new P3(0f, 2.83f, 2.555f), RoofGunner = new P3(0f, 1.64f, 1.99f), RoofGunMount = "pkb", GunUp = 45f, GunDown = 12f, EyeUp = .1f,
            TurretY = 2.5f, Zones = VityazZones(), Boxes = VityazBoxes(), Wide = 2.8f, Long = 6.3f, Smoke = new P3(0f, 2.3f, .4f), AmmoFire = new P3(0f, 1.5f, -1.2f),
        };
    }
}
