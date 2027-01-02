// The enemy's motorcycle with a sidecar (Nick, 2 Jan 2027: "Let's do all of them"; look approved the same day, "Yes, in camouflage"): a Ural Gear-Up, with a PKM on the sidecar's nose. Two or three men, in the place of the enemy's UAZ every other time, and the
// hunters' ride (So04Encounters.cs). Numbers only, no Unity; same space as the dirt bike (VehicleBikes.cs), the sidecar on its right. Measures: uralmoto.py, in docs/vehicles/source/uralmoto of the project files. All numbers of damage and speed are our choices.
namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        static VehicleZone[] UralMotoZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -325, 325, 180, 670, -300, 235), Zone(VehiclePart.Fuel, -140, 140, 725, 940, -225, 340), Zone(VehiclePart.Driver, -230, 230, 830, 1800, -510, -110), Zone(VehiclePart.Passenger1, -230, 230, 850, 1830, -900, -520),
                Zone(VehiclePart.Gunner, 315, 775, 480, 1450, -820, -360),
                Zone(VehiclePart.Wheel0, -70, 70, 0, 690, 405, 1095), Zone(VehiclePart.Wheel1, -70, 70, 0, 690, -1095, -405), Zone(VehiclePart.Wheel2, 1054, 1194, 0, 690, -1035, -345),
            };
        }
        static VehicleBox[] UralMotoBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("frame", h, -.12f, .12f, .2f, .74f, -.42f, .33f, thin: 2), new VehicleBox("tank", h, -.14f, .14f, .72f, .94f, -.22f, .35f, thin: 2), new VehicleBox("seat", h, -.15f, .15f, .7f, .83f, -.83f, -.22f, thin: 2), new VehicleBox("lamp", h, -.1f, .1f, .87f, 1.08f, .4f, .63f, thin: 2),
                new VehicleBox("front", h, -.07f, .07f, .2f, .82f, .42f, 1.08f, thin: 2), new VehicleBox("rear", h, -.07f, .07f, .2f, .81f, -1.1f, -.42f, thin: 2),
                new VehicleBox("nose", h, .3f, .84f, .33f, .8f, .07f, .52f, thin: 2), new VehicleBox("nose tip", h, .38f, .74f, .39f, .68f, .52f, .69f, thin: 2), new VehicleBox("tub floor", h, .29f, .87f, .36f, .47f, -.8f, .07f, thin: 2), new VehicleBox("tub inner", h, .28f, .32f, .47f, .78f, -.8f, .07f, thin: 2),
                new VehicleBox("tub outer", h, .84f, .89f, .47f, .7f, -.8f, -.33f, thin: 2), new VehicleBox("trunk", h, .3f, .9f, .46f, .88f, -1.24f, -.8f, thin: 2), new VehicleBox("rack", h, .32f, .88f, .92f, 1.15f, -1.33f, -.72f, thin: 2), new VehicleBox("can", h, .91f, 1.03f, .52f, .9f, -1.17f, -.84f, thin: 2), new VehicleBox("side wheel", h, 1.06f, 1.19f, .2f, .78f, -1.02f, -.36f, thin: 2),
                new VehicleBox("engine box", h, -.32f, .32f, .2f, .5f, -.03f, .22f, true), new VehicleBox("wheel box0", h, -.065f, .065f, .02f, .67f, .42f, 1.08f, true), new VehicleBox("wheel box1", h, -.065f, .065f, .02f, .67f, -1.08f, -.42f, true), new VehicleBox("wheel box2", h, 1.06f, 1.19f, .02f, .67f, -1.02f, -.36f, true),
            };
        }
        static VehicleSpec Gearup()
        {
            return new VehicleSpec
            {
                Id = "uralmoto", Name = "URAL GEAR-UP", Model = "uralmoto", Car = true, Under = .85f, Health = 700f, FireHurts = 40f, Crew = 3, Pull = .9f, TopKmh = 95f,
                WheelX = .17f, WheelY = .345f, Axles = new[] { .75f }, WheelR = .345f, HubR = .257f, Tires = 6f, Motor = 10f, Tank = 8f, Windows = new VehicleWindow[0],
                Bars = new P3(0f, .93f, .395f), BarsTilt = 27f, Grip = new P3(.365f, .16f, -.135f), SkiTurn = 30f, Seats = new[] { new P3(0f, .835f, -.33f), new P3(0f, .86f, -.72f) }, Eyes = new P3(0f, .69f, -.13f),
                Ring = new P3(.56f, 1.4f, .11f), RoofGunMount = "pku", RoofGun = new P3(.56f, 1.092f, .11f), RoofGunner = new P3(.545f, .52f, -.59f), Aside = 35f, GunUp = 35f, GunDown = 12f, TurretY = 2f, Zones = UralMotoZones(), Boxes = UralMotoBoxes(), Wide = 1.65f, Long = 2.5f, Smoke = new P3(0f, .6f, .1f), AmmoFire = new P3(0f, .85f, .1f),
                Bike = new BikeSpec
                {
                    At = new[] { new P3(0f, .345f, .75f), new P3(0f, .345f, -.75f), new P3(1.124f, .345f, -.69f) }, R = new[] { .345f, .345f, .345f }, HubR = new[] { .257f, .257f, .257f }, Side = 1, SideX = 1.124f,
                    Peg = new P3(.222f, .252f, -.215f), PegRear = new P3(.21f, .362f, -.47f), GunnerFeet = new P3(.655f, .42f, .04f), Follows = .4f, Twists = .3f, Sways = .6f, Pieces = new[] { "side" }, FarSide = "far_side",
                },
            };
        }
        public static readonly VehicleSpec UralMoto = Gearup();
    }
}
