// The Sno-Cat (Nick, 2 Jan 2027: "I thought a sno-cat would be really cool for snow levels"; look approved the same day): the Tucker 1600 the Marines train with in the mountains, white, for your side on maps with snow. Driver, a passenger, four in the
// back and a man at an M2 in a ring on the roof. It runs on four separate tracks, two to an axle; both axles steer, against each other, and each track rocks by itself.
// A vehicle on separate tracks counts as a car whose "wheels" are its tracks (Tracks below): each is shot off and repaired alone, one gone = slower and it pulls to that side, half of them gone = stuck.
// Numbers and rules only, no Unity; same space as the cars. On the vehicle: OwnTracked.cs. Measures: snocat.py, in docs/vehicles/source of the project files. All numbers of damage and speed are our choices.
using System;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        // Where each track stands (its middle; Y: as the wheels' WheelY), the left ones from front to rear, then the right ones, two for each of the Axles. null = it has wheels.
        public P3[] Tracks; public float TrackLong, PivotY, TrackTurn, Rocks = 12f;      // how long one is; how high the axle it rocks about; how far the front ones turn (degrees, the rear ones as far against it); how far one rocks
        public bool Tracked { get { return Tracks != null; } }

        static VehicleZone[] SnocatZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -545, 545, 1380, 2180, -2235, -940), Zone(VehiclePart.Fuel, 620, 1060, 1420, 1790, -1900, -1060), Zone(VehiclePart.Gunner, -240, 240, 2060, 3820, -790, -410, true),
                Zone(VehiclePart.Driver, -660, -200, 1700, 2600, 940, 1400), Zone(VehiclePart.Passenger1, 200, 660, 1700, 2600, 940, 1400),
                Zone(VehiclePart.Passenger2, -675, -215, 1700, 2600, 40, 500), Zone(VehiclePart.Passenger3, 215, 675, 1700, 2600, 40, 500), Zone(VehiclePart.Passenger4, -675, -215, 1700, 2600, -720, -260), Zone(VehiclePart.Passenger5, 215, 675, 1700, 2600, -720, -260),
                Zone(VehiclePart.Wheel0, -1220, -560, 0, 620, 660, 3090), Zone(VehiclePart.Wheel0, -1220, -560, 620, 940, 1275, 2475), Zone(VehiclePart.Wheel1, -1220, -560, 0, 620, -3090, -660), Zone(VehiclePart.Wheel1, -1220, -560, 620, 940, -2475, -1275), Zone(VehiclePart.Wheel2, 560, 1220, 0, 620, 660, 3090), Zone(VehiclePart.Wheel2, 560, 1220, 620, 940, 1275, 2475), Zone(VehiclePart.Wheel3, 560, 1220, 0, 620, -3090, -660), Zone(VehiclePart.Wheel3, 560, 1220, 620, 940, -2475, -1275),
            };
        }
        // Thin sheet and glass all around: nothing of the cab stops a bullet. The frame, the axles and the ends of the tracks do.
        static VehicleBox[] SnocatBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("floor", h, -.7f, .7f, 1.28f, 1.34f, -.86f, 2.25f, thin: 2), new VehicleBox("side L", h, -.86f, -.78f, 1.32f, 1.91f, -.89f, 2.26f, thin: 2), new VehicleBox("side R", h, .78f, .86f, 1.32f, 1.91f, -.89f, 2.26f, thin: 2),
                new VehicleBox("upper side L", h, -.83f, -.76f, 1.91f, 2.21f, -.89f, .99f, thin: 2), new VehicleBox("upper side R", h, .76f, .83f, 1.91f, 2.21f, -.89f, .99f, thin: 2),
                new VehicleBox("header L", h, -.81f, -.72f, 2.58f, 2.81f, -.89f, 1.98f, thin: 2), new VehicleBox("header R", h, .72f, .81f, 2.58f, 2.81f, -.89f, 1.98f, thin: 2),
                new VehicleBox("front post L", h, -.82f, -.74f, 1.91f, 2.6f, 1.97f, 2.1f, thin: 2), new VehicleBox("front post R", h, .74f, .82f, 1.91f, 2.6f, 1.97f, 2.1f, thin: 2), new VehicleBox("door post L", h, -.82f, -.74f, 2.21f, 2.58f, .71f, .99f, thin: 2), new VehicleBox("door post R", h, .74f, .82f, 2.21f, 2.58f, .71f, .99f, thin: 2),
                new VehicleBox("middle post L", h, -.82f, -.74f, 2.21f, 2.58f, -.12f, .07f, thin: 2), new VehicleBox("middle post R", h, .74f, .82f, 2.21f, 2.58f, -.12f, .07f, thin: 2), new VehicleBox("rear post L", h, -.82f, -.74f, 2.21f, 2.58f, -.89f, -.73f, thin: 2), new VehicleBox("rear post R", h, .74f, .82f, 2.21f, 2.58f, -.89f, -.73f, thin: 2),
                new VehicleBox("front", h, -.78f, .78f, 1.32f, 1.55f, 2.22f, 2.27f, thin: 2), new VehicleBox("windshield header", h, -.76f, .76f, 2.67f, 2.81f, 1.96f, 2.05f, thin: 2),
                // the roof in four parts around the ring
                new VehicleBox("roof front", h, -.77f, .77f, 2.81f, 2.877f, -.085f, 2.04f, thin: 2), new VehicleBox("roof L", h, -.77f, -.345f, 2.81f, 2.877f, -.775f, -.085f, thin: 2), new VehicleBox("roof R", h, .345f, .77f, 2.81f, 2.877f, -.775f, -.085f, thin: 2), new VehicleBox("roof back", h, -.77f, .77f, 2.81f, 2.877f, -.89f, -.775f, thin: 2),
                new VehicleBox("back low", h, -.78f, .78f, 1.32f, 2.25f, -.9f, -.86f, thin: 2), new VehicleBox("back top", h, -.78f, .78f, 2.59f, 2.81f, -.9f, -.86f, thin: 2), new VehicleBox("back L", h, -.78f, -.55f, 2.25f, 2.59f, -.9f, -.86f, thin: 2), new VehicleBox("back R", h, .55f, .78f, 2.25f, 2.59f, -.9f, -.86f, thin: 2),
                new VehicleBox("engine lid", h, -.55f, .55f, 2.14f, 2.19f, -2.24f, -.9f, thin: 2), new VehicleBox("engine side L", h, -.56f, -.52f, 1.35f, 2.14f, -2.24f, -.9f, thin: 2), new VehicleBox("engine side R", h, .52f, .56f, 1.35f, 2.14f, -2.24f, -.9f, thin: 2), new VehicleBox("engine back", h, -.55f, .55f, 1.35f, 2.14f, -2.25f, -2.21f, thin: 2),
                new VehicleBox("engine box", h, -.4f, .4f, 1.4f, 2.05f, -2.1f, -1.05f, true),
                new VehicleBox("deck box L", h, -1.11f, -.56f, 1.375f, 1.85f, -2.96f, -1f, thin: 2), new VehicleBox("deck box R", h, .56f, 1.11f, 1.375f, 1.85f, -2.96f, -1f, thin: 2), new VehicleBox("deck", h, -.56f, .56f, 1.2f, 1.375f, -2.96f, -.9f, thin: 1),
                new VehicleBox("walkway L", h, -1.14f, -.64f, 1.18f, 1.206f, -.95f, .62f, thin: 2), new VehicleBox("walkway R", h, .64f, 1.14f, 1.18f, 1.206f, -.95f, .62f, thin: 2),
                new VehicleBox("frame L", h, -.47f, -.39f, 1f, 1.16f, -2.9f, 2.3f), new VehicleBox("frame R", h, .39f, .47f, 1f, 1.16f, -2.9f, 2.3f), new VehicleBox("bumper", h, -.5f, .5f, .98f, 1.25f, 2.27f, 2.45f, thin: 1), new VehicleBox("gearbox", h, -.25f, .25f, .75f, 1.18f, -.5f, .5f),
                new VehicleBox("glass0", h, -.74f, -.048f, 1.55f, 2.67f, 2.128f, 2.16f, true, -10.2f, 2), new VehicleBox("glass1", h, .048f, .74f, 1.55f, 2.67f, 2.128f, 2.16f, true, -10.2f, 2),
                new VehicleBox("glass2", h, -.815f, -.735f, 1.93f, 2.58f, 1.003f, 1.963f, true, thin: 2), new VehicleBox("glass3", h, .735f, .815f, 1.93f, 2.58f, 1.003f, 1.963f, true, thin: 2), new VehicleBox("glass4", h, -.815f, -.735f, 2.214f, 2.577f, .075f, .701f, true, thin: 2), new VehicleBox("glass5", h, .735f, .815f, 2.214f, 2.577f, .075f, .701f, true, thin: 2),
                new VehicleBox("glass6", h, -.815f, -.735f, 2.214f, 2.577f, -.722f, -.126f, true, thin: 2), new VehicleBox("glass7", h, .735f, .815f, 2.214f, 2.577f, -.722f, -.126f, true, thin: 2), new VehicleBox("glass8", h, -.55f, .55f, 2.25f, 2.59f, -.9f, -.86f, true, thin: 2),
                new VehicleBox("wheel box0", h, -1.22f, -.56f, .05f, .62f, .675f, 3.075f, true), new VehicleBox("wheel top0", h, -1.22f, -.56f, .62f, .9f, 1.275f, 2.475f, true), new VehicleBox("wheel box1", h, -1.22f, -.56f, .05f, .62f, -3.075f, -.675f, true), new VehicleBox("wheel top1", h, -1.22f, -.56f, .62f, .9f, -2.475f, -1.275f, true), new VehicleBox("wheel box2", h, .56f, 1.22f, .05f, .62f, .675f, 3.075f, true), new VehicleBox("wheel top2", h, .56f, 1.22f, .62f, .9f, 1.275f, 2.475f, true), new VehicleBox("wheel box3", h, .56f, 1.22f, .05f, .62f, -3.075f, -.675f, true), new VehicleBox("wheel top3", h, .56f, 1.22f, .62f, .9f, -2.475f, -1.275f, true),
                // what of the tracks meets a wall: their upper ends, so that a slope doesn't stop it
                new VehicleBox("track front L", h, -1.18f, -.6f, .62f, .8f, 2.55f, 2.8f, thin: 2), new VehicleBox("track front R", h, .6f, 1.18f, .62f, .8f, 2.55f, 2.8f, thin: 2), new VehicleBox("track rear L", h, -1.18f, -.6f, .62f, .8f, -2.8f, -2.55f, thin: 2), new VehicleBox("track rear R", h, .6f, 1.18f, .62f, .8f, -2.8f, -2.55f, thin: 2),
            };
        }
        public static readonly VehicleSpec Snocat = new VehicleSpec
        {
            Id = "snocat", Name = "SNO-CAT", Model = "snocat", Car = true, Cabin = true, Under = .734f, Health = 1400f, FireHurts = 50f, Crew = 7, Tires = 16f, Mass = 2f, Steady = .1f, Pull = .6f, Turning = 1.3f, TopKmh = 45f,
            Tracks = new[] { new P3(-.89f, .48f, 1.875f), new P3(-.89f, .48f, -1.875f), new P3(.89f, .48f, 1.875f), new P3(.89f, .48f, -1.875f) }, TrackLong = 2.43f, TrackW = .66f, Pitch = .11763f, PivotY = .64f, SprocketR = .222f, TrackTurn = 14f,
            WheelX = .89f, WheelY = .48f, Axles = new[] { 1.875f, -1.875f }, WheelR = .48f, HubR = .405f, Panes = 9, Windows = new VehicleWindow[0], Steering = new P3(-.43f, 2.06f, 1.68f), SteerRim = .215f, SteerTilt = 48f,
            Seats = new[] { new P3(-.43f, 1.7f, 1.23f), new P3(.43f, 1.7f, 1.23f), new P3(-.445f, 1.7f, .33f), new P3(.445f, 1.7f, .33f), new P3(-.445f, 1.7f, -.43f), new P3(.445f, 1.7f, -.43f) }, Floor = 1.34f,
            Ring = new P3(0f, 2.843f, -.43f), RoofGun = new P3(0f, 3.305f, .15f), RoofGunner = new P3(0f, 2.06f, -.6f), RoofGunMount = "m2", GunUp = 45f, GunDown = 10f, EyeUp = .05f,
            TurretY = 2.9f, Zones = SnocatZones(), Boxes = SnocatBoxes(), Wide = 2.44f, Long = 6.2f, Smoke = new P3(0f, 2.3f, -1.6f), AmmoFire = new P3(.84f, 1.9f, -1.5f),
        };
    }
}
