// Your side's anti-air vehicle on tracks, the M163 (Nick, 2 Jan 2027: one of the last thirteen): our M113 with the six barrels of our M167 on its roof. Measures and weak spots, no Unity (its sight's rules: LeadSight in VehicleSightModel.cs):
// m163.py, in docs/vehicles/source/m163 of the project files. A tracked carrier without anybody in the back (VehicleTroops.cs); round, fuse and sound are the M167's (MountModel.cs).
// Other than in the Shilka the man at the gun sits in the open: the turret is a wall to his shoulders, so a rifle gets him over it, and a .50 or a shell through it. Whoever drives sits there, and is hit there.
// Its radar beside him only measures how far an aircraft is, for the sight: broken, the sight no longer leads, and its crew no longer sees an aircraft all around (AntiAirRadar).

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        public bool OpenTurret;                                    // who drives sits in the turret, seen and not behind armor, and turns with it: its Gunner (Seats[0], in the hull's space with the turret ahead)
        public float RadarFrom = 2.56f;                            // all the dish is higher than this
        public bool RadarBeside;                                   // and other things are as high: only what hits the dish itself counts
        public P3 SightAxis;                                       // what the sight in front of his eye tips about, for a turret with a piece of its own for that (`sight`)

        static VehicleZone[] M163Zones()
        {
            return new[]      // the boxes of m163.py, in millimetres
            {
                Zone(VehiclePart.Driver, -830, -290, 620, 1860, 560, 1060), Zone(VehiclePart.Gunner, -260, 260, 1480, 2900, -778, -178, true), Zone(VehiclePart.Commander, 120, 620, 620, 1760, -1800, -1280), Zone(VehiclePart.Engine, 0, 800, 520, 1560, 560, 1480), Zone(VehiclePart.Engine, -780, 780, 560, 1000, 1560, 2200),      // the second is the gearbox
                Zone(VehiclePart.Fuel, -1200, -880, 960, 1700, -2150, -1100), Zone(VehiclePart.Ammo, -520, -100, 1470, 2012, -468, -48, true), Zone(VehiclePart.Ammo, -780, -300, 480, 1100, -2050, -1000),      // the drum beside him, and more in boxes behind
                Zone(VehiclePart.Gun, -200, 200, 2170, 2480, -98, 502, true), Zone(VehiclePart.Radar, 380, 1020, 2400, 3040, -238, 42, true),
            };
        }
        static VehicleBox[] M163Boxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; var trim = Slope("trim box", 1f, 1.13f, 2.58f, 1.815f, 1.906f, .2f); trim.X0 = -.72f; trim.X1 = .96f;      // the box for swimming on the front plate
            return new[]
            {
                Slope("front plate", 1.27f, .94f, 2.431f, 1.83f, 1.553f, .08f), trim, Slope("low front", .87f, .74f, 2.395f, .94f, 2.431f, .08f), Slope("nose", .87f, .41f, 1.95f, .74f, 2.395f, .08f),
                new VehicleBox("floor", h, -.87f, .87f, .41f, .47f, -2.08f, 1.95f), new VehicleBox("roof", h, -1.25f, 1.25f, 1.77f, 1.83f, -2.4f, 1.55f),
                new VehicleBox("side L", h, -1.4275f, -1.21f, .97f, 1.75f, -2.2f, 1.5f), new VehicleBox("side R", h, 1.21f, 1.4275f, .97f, 1.75f, -2.2f, 1.5f), new VehicleBox("front side L", h, -1.4275f, -1.21f, .97f, 1.38f, 1.5f, 1.95f), new VehicleBox("front side R", h, 1.21f, 1.4275f, .97f, 1.38f, 1.5f, 1.95f),      // with the floats
                new VehicleBox("top side L", h, -1.27f, -1.21f, 1.75f, 1.83f, -2.3f, 1.5f), new VehicleBox("top side R", h, 1.21f, 1.27f, 1.75f, 1.83f, -2.3f, 1.5f),
                new VehicleBox("tub L", h, -.87f, -.83f, .47f, .94f, -2.15f, 2.1f), new VehicleBox("tub R", h, .83f, .87f, .47f, .94f, -2.15f, 2.1f), new VehicleBox("ledge L", h, -1.27f, -.83f, .94f, .98f, -2.19f, 2.3f), new VehicleBox("ledge R", h, .83f, 1.27f, .94f, .98f, -2.19f, 2.3f),
                new VehicleBox("sights", h, -.9f, -.22f, 1.83f, 1.95f, 1f, 1.25f, true),      // the driver's sight blocks, as the M113's
                new VehicleBox("engine wall", h, -1.21f, 1.21f, .47f, 1.77f, .49f, .53f),
                new VehicleBox("ramp box", h, -.8f, .8f, .482f, 1.772f, -2.336f, -2.256f, false, -13.6f), new VehicleBox("post L", h, -1.25f, -.8f, .94f, 1.83f, -2.4f, -2.3f), new VehicleBox("post R", h, .8f, 1.25f, .94f, 1.83f, -2.4f, -2.3f),
                new VehicleBox("track box L", h, -1.27f, -.889f, .04f, .86f, -2.2f, 2.3f, true), new VehicleBox("track box R", h, .889f, 1.27f, .04f, .86f, -2.2f, 2.3f, true),
                // the turret, from its ring: its foot, the wall behind and beside him, the radar's box in the wall on the right, the two cheeks of the gun. Open in front and above
                new VehicleBox("foot", t, -.58f, .58f, 1.84f, 2.11f, -.58f, .3f), new VehicleBox("wall L", t, -.57f, -.47f, 2.11f, 2.5f, -.35f, .2f), new VehicleBox("wall back", t, -.5f, .2f, 2.11f, 2.5f, -.57f, -.47f), new VehicleBox("radar case", t, .2f, .69f, 2.2f, 2.59f, -.69f, -.4f), new VehicleBox("radar case side", t, .48f, .69f, 2.11f, 2.59f, -.4f, .2f),
                new VehicleBox("bin", t, -.72f, -.57f, 2.11f, 2.4f, -.5f, .15f, true), new VehicleBox("cheek L", t, -.26f, -.21f, 1.84f, 2.4f, .42f, .7f), new VehicleBox("cheek R", t, .21f, .26f, 1.84f, 2.4f, .42f, .7f), new VehicleBox("radar box", t, .38f, 1.02f, 2.4f, 3.04f, .06f, .34f, true),
                new VehicleBox("mantlet box", g, -.2f, .2f, -.17f, .14f, -.36f, .33f), new VehicleBox("barrel box", g, -.1f, .1f, -.1f, .1f, .33f, 1.65f, true),
            };
        }
        public static readonly VehicleSpec M163 = new VehicleSpec
        {
            Id = "m163", Name = "M163 VULCAN", Model = "m163", GunName = "20 mm Vulcan", Carrier = true, ThinSides = true, ThinTurret = true, OpenTurret = true, Radar = true, RadarBeside = true, RadarFrom = 2.4f, Health = 1700f, FireHurts = 50f, Crew = 3, Up = 80f, Down = 5f, TurnSpeed = 75f, FrontArmor = .3f, Recoil = 0f, Push = 9f, TurnPush = 2.7f,
            MainGun = new VehicleGun { Name = "20 mm Vulcan", Blast = 16f, BlastRange = 5f, Soldiers = .5f, Fuse = 6f, Ends = 650f, AimFov = 45f, Spin = 1200f, Shots = new GunShots { Damage = 25f, Balance = 80f, Push = 80f, Speed = 1030f, Full = 1000f, Far = 1001f, Least = 1f, Rpm = 1200f, Auto = true, Reach = 600f, Rounds = 400, Spare = -2, Reload = 9f, Hard = true } },
            Wheels = new[] { 1.408f, .741f, .074f, -.593f, -1.26f }, WheelY = .339f, WheelR = .305f, TrackX = 1.0795f, TrackW = .381f, IdlerY = .505f, IdlerZ = -1.985f, IdlerR = .225f, SprocketY = .6f, SprocketZ = 2.085f, SprocketR = .222f, Pitch = .15139f,
            Hatch = new P3(-.86f, 1.86f, .82f), HatchOpens = new P3(0f, 0f, 105f), Head = new P3(-.56f, 1.99f, .84f), GlassStays = true, Ring = new P3(0f, 1.83f, -.298f), Trunnion = new P3(0f, 2.325f, .297f), MuzzleZ = 1.947f, Sight = new P3(0f, 2.847f, -.498f), SightAxis = new P3(0f, 2.745f, -.228f), RadarAt = new P3(.7f, 2.72f, .215f),
            TurretY = 1.84f, TrackTop = .82f, TrackIn = .88f, Zones = M163Zones(), Boxes = M163Boxes(), Wide = 2.855f, Long = 5f, Smoke = new P3(.6f, 1.95f, .9f), AmmoFire = new P3(-.31f, 2.05f, -.258f), FuelFire = new P3(-1.05f, 1.75f, -1.6f), Rear = new[] { new P3(0f, .5f, -2.145f) },
            Windows = new[] { new VehicleWindow(new P3(-.56f, 1.891f, 1.262f), new P3(0f, 0f, 1f)), new VehicleWindow(new P3(-.788f, 1.891f, 1.199f), new P3(-.515f, 0f, .857f)), new VehicleWindow(new P3(-.332f, 1.891f, 1.199f), new P3(.515f, 0f, .857f)) },
            Seats = new[] { new P3(0f, 2.04f, -.598f) }, SeatTurn = new[] { 0f }, Grips = new P3(.166f, 2.354f, -.302f),
        };
        public P3 Grips;                                           // and where his right hand holds on, the left as far on the other side
    }
}
