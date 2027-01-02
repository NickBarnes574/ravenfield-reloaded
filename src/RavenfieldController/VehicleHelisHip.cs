// The Mi-17 (2 Jan 2027): numbers only, as in VehicleHelis.cs, same space. Model: mi17.py and mi17_in.py, in docs/vehicles/source/mi17 of the project files.
namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        // ---------- theirs: the Mi-17 ----------
        // Takes the place of the game's transport helicopter: the pilot on the LEFT as in every Mi-8, the copilot beside him, a PKM in the sliding door behind him and one in the hatch on the right, eight on the benches along the sides.
        // Two engines side by side over the cabin, the fuel in two tanks outside along its sides.
        static VehicleZone[] Mi17Zones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, -730, -210, 1600, 2560, 3720, 4290), Zone(VehiclePart.Copilot, 210, 730, 1600, 2560, 3720, 4290), Zone(VehiclePart.Gunner, -890, -390, 1340, 2290, 2600, 3100), Zone(VehiclePart.GunnerR, 390, 890, 1340, 2290, 1790, 2290),
                Zone(VehiclePart.Engine, -660, -180, 3140, 3620, 700, 2500), Zone(VehiclePart.EngineR, 180, 660, 3140, 3620, 700, 2500), Zone(VehiclePart.Fuel, -1740, -1140, 850, 1620, -2050, 2000), Zone(VehiclePart.Fuel, 1140, 1740, 850, 1640, -2050, 2400),
                Zone(VehiclePart.MainRotor, -400, 400, 3050, 4100, -400, 400), Zone(VehiclePart.MainRotor, -420, 420, 4100, 4920, -420, 420),
                Zone(VehiclePart.TailRotor, -940, -440, 3567, 4067, -12928, -12428), Zone(VehiclePart.TailRotor, -70, 70, 3000, 3460, -3400, -400), Zone(VehiclePart.TailRotor, -70, 70, 2770, 3090, -7100, -3400), Zone(VehiclePart.TailRotor, -70, 70, 2540, 2870, -10800, -7100),
                Zone(VehiclePart.TailRotor, -80, 80, 2540, 3060, -11430, -10800), Zone(VehiclePart.TailRotor, -80, 80, 2950, 3460, -12050, -11430), Zone(VehiclePart.TailRotor, -80, 80, 3360, 3860, -12700, -12050),
                Zone(VehiclePart.Passenger1, -1130, -640, 1350, 2300, 1410, 1890), Zone(VehiclePart.Passenger2, -1130, -640, 1320, 2270, 860, 1340), Zone(VehiclePart.Passenger3, -1130, -640, 1280, 2230, 310, 790), Zone(VehiclePart.Passenger4, -1130, -640, 1240, 2190, -240, 240),
                Zone(VehiclePart.Passenger5, 640, 1130, 1320, 2270, 910, 1390), Zone(VehiclePart.Passenger6, 640, 1130, 1280, 2230, 360, 840), Zone(VehiclePart.Passenger7, 640, 1130, 1250, 2200, -190, 290), Zone(VehiclePart.Passenger8, 640, 1130, 1210, 2160, -740, -260),
            };
        }
        static VehicleBox[] Mi17Boxes()
        {
            return new[]
            {
                Skin("nose", -.6f, .6f, 1.25f, 1.46f, 4.9f, 5.35f), Skin("floor", -1.15f, 1.15f, .66f, .92f, -2.2f, 1.5f), Skin("front floor", -1.1f, 1.1f, .92f, 1.25f, 1.5f, 4.9f), Skin("cockpit roof", -.85f, .85f, 2.79f, 3.05f, 3.3f, 4.75f), Skin("roof", -1f, 1f, 2.86f, 3.1f, -2.4f, 3.3f),
                Skin("cheek L", -1.05f, -.76f, 1.25f, 1.93f, 4.46f, 5.05f), Skin("cheek R", .76f, 1.05f, 1.25f, 1.93f, 4.46f, 5.05f), Skin("cockpit side L", -1.2f, -1.06f, 1.25f, 1.85f, 3.35f, 4.46f), Skin("cockpit side R", 1.06f, 1.2f, 1.25f, 1.85f, 3.35f, 4.46f), Skin("post L", -1.22f, -1.06f, 1.25f, 2.79f, 3.31f, 3.76f), Skin("post R", 1.06f, 1.24f, 1.25f, 2.79f, 2.3f, 3.76f),
                // The sides: under and over the round windows, and between them. The opened door and hatch are left out.
                Skin("side L", -1.26f, -1.14f, .92f, 1.6f, -2.2f, 2.4f), Skin("side R", 1.14f, 1.26f, .92f, 1.6f, -2.2f, 2.3f), Skin("upper side L", -1.24f, -1.1f, 2.26f, 2.86f, -2.2f, 2.4f), Skin("upper side R", 1.1f, 1.24f, 2.34f, 2.86f, -2.2f, 2.3f),
                Skin("side L1", -1.27f, -1.16f, 1.6f, 2.26f, -2.2f, -1.66f), Skin("side L2", -1.27f, -1.16f, 1.6f, 2.26f, -1.25f, .05f), Skin("side L3", -1.27f, -1.16f, 1.6f, 2.26f, .45f, 1.03f), Skin("side L4", -1.27f, -1.16f, 1.6f, 2.26f, 1.43f, 1.89f),
                Skin("side R1", 1.16f, 1.27f, 1.6f, 2.34f, -2.2f, -1.66f), Skin("side R2", 1.16f, 1.27f, 1.6f, 2.34f, -1.25f, .05f), Skin("side R3", 1.16f, 1.27f, 1.6f, 2.34f, .45f, .97f), Skin("side R4", 1.16f, 1.27f, 1.6f, 2.34f, 1.37f, 1.78f),
                Skin("engines", -.82f, .82f, 3.1f, 3.75f, .6f, 2.95f), Skin("dust balls", -.58f, .58f, 3.15f, 3.7f, 2.95f, 3.5f), Skin("fairing", -.72f, .72f, 3.1f, 4.05f, -1.9f, .6f), Skin("rear fairing", -.5f, .5f, 2.8f, 3.25f, -4.2f, -1.9f), Skin("back", -1.02f, 1.02f, .92f, 2.8f, -3.6f, -2.2f), Skin("back end", -.52f, .52f, 1.85f, 2.8f, -4.6f, -3.6f),
                Skin("boom", -.38f, .38f, 2.36f, 3.08f, -7.5f, -4.6f), Skin("boom end", -.27f, .27f, 2.15f, 2.88f, -11f, -7.5f), Skin("fin", -.13f, .13f, 1.9f, 4.1f, -12.25f, -11.3f, -47f), Skin("stabilizer", -1.65f, 1.65f, 2.42f, 2.6f, -9.97f, -9.15f),
                Skin("tank L", -1.74f, -1.14f, .8f, 1.66f, -2.1f, 2.08f), Skin("tank R", 1.14f, 1.74f, .8f, 1.74f, -2.1f, 3.39f), Skin("mast", -.42f, .42f, 4.05f, 4.9f, -.42f, .42f, 0f, true), Skin("tail rotor", -.94f, -.44f, 3.567f, 4.067f, -12.93f, -12.43f, 0f, true),
                // The windshield in three, the front and the sliding windows beside the pilots, three in the nose under them, the round ones of each side as one.
                Skin("glass0", -.23f, .23f, 2.24f, 2.79f, 4.84f, 5.34f, 0f, true), Skin("glass1", -.78f, -.26f, 2.08f, 2.77f, 4.81f, 5.33f, 0f, true), Skin("glass2", .26f, .78f, 2.08f, 2.77f, 4.81f, 5.33f, 0f, true), Skin("glass3", -1.05f, -.79f, 1.94f, 2.68f, 4.47f, 4.99f, 0f, true), Skin("glass4", .79f, 1.05f, 1.94f, 2.68f, 4.47f, 4.99f, 0f, true),
                Skin("glass5", -1.19f, -1.06f, 1.86f, 2.57f, 3.77f, 4.46f, 0f, true), Skin("glass6", 1.06f, 1.19f, 1.86f, 2.57f, 3.77f, 4.46f, 0f, true), Skin("glass7", -.25f, .25f, 1.46f, 2.2f, 5.34f, 5.49f, 0f, true), Skin("glass8", -.74f, -.28f, 1.5f, 2.07f, 5.11f, 5.42f, 0f, true), Skin("glass9", .28f, .74f, 1.5f, 2.07f, 5.11f, 5.42f, 0f, true),
                Skin("glass10", -1.24f, -1.19f, 1.62f, 2.24f, -1.66f, 2.3f, 0f, true), Skin("glass11", 1.19f, 1.24f, 1.62f, 2.19f, -1.66f, 1.37f, 0f, true),
            };
        }
        public static readonly VehicleSpec Mi17 = new VehicleSpec
        {
            Id = "mi17", Name = "MI-17", Model = "mi17", Under = 1.9f, Health = 2600f, Crew = 4, Panes = 12, Windows = new VehicleWindow[0], Zones = Mi17Zones(), Boxes = Mi17Boxes(), Wide = 2.5f, Long = 18.2f, Smoke = new P3(.75f, 3.45f, .75f), AmmoFire = new P3(-1.44f, 1.3f, 0f),
            Heli = new HeliSpec
            {
                Inside = "mi17_in", Crew = new[] { VehiclePart.Driver, VehiclePart.Gunner, VehiclePart.GunnerR, VehiclePart.Copilot, VehiclePart.Passenger1, VehiclePart.Passenger2, VehiclePart.Passenger3, VehiclePart.Passenger4, VehiclePart.Passenger5, VehiclePart.Passenger6, VehiclePart.Passenger7, VehiclePart.Passenger8 },
                // The benches follow the floor, which slopes up to the nose as it stands. They look across.
                Seats = new[] { new P3(-.47f, 1.69f, 4.01f), new P3(-.64f, 1.44f, 2.85f), new P3(.64f, 1.44f, 2.04f), new P3(.47f, 1.69f, 4.01f), new P3(-.88f, 1.454f, 1.65f), new P3(-.88f, 1.417f, 1.1f), new P3(-.88f, 1.379f, .55f), new P3(-.88f, 1.342f, 0f), new P3(.88f, 1.42f, 1.15f), new P3(.88f, 1.383f, .6f), new P3(.88f, 1.345f, .05f), new P3(.88f, 1.308f, -.5f) }, SeatTurn = new[] { 0f, -90f, 90f, 0f, 90f, 90f, 90f, 90f, -90f, -90f, -90f, -90f },
                PilotEye = new P3(-.47f, 2.39f, 4.1f), SecondEye = new P3(.47f, 2.39f, 4.1f), Engines = 2, Hub = new P3(0f, 4.581f, 0f), TailHub = new P3(-.69f, 3.817f, -12.678f), RotorR = 10.645f, TailR = 1.954f, FuelHolds = 20f, FuelFire = new P3(-1.44f, 1.3f, 0f),
                Fans = new[] { new HeliFan { At = new P3(-.215f, 2.335f, 5.175f), Yaw = -12f, Pitch = 4f }, new HeliFan { At = new P3(.215f, 2.335f, 5.175f), Yaw = 12f, Pitch = 4f } },
                Gear = new[] { 3.231f, .297f, .6f, -1.028f, .43f, 4.47f }, Agile = 2.3f,      // heavier than the Black Hawk
                DoorGuns = new[] { new HeliGun { Who = VehiclePart.Gunner, Name = "PKM", Piece = "gunL", At = new P3(-1.25f, 1.93f, 2.85f), Eye = new P3(-.84f, 2.11f, 2.85f), Turn = -90f, Muzzle = .66f, Cooldown = .085f, SightY = .074f, SightZ = -.405f, Aside = 55f, Up = 20f, Down = 45f, Hands = PkmHands }, new HeliGun { Who = VehiclePart.GunnerR, Name = "PKM", Piece = "gunR", At = new P3(1.25f, 1.93f, 2.042f), Eye = new P3(.84f, 2.11f, 2.042f), Turn = 90f, Muzzle = .66f, Cooldown = .085f, SightY = .074f, SightZ = -.405f, Aside = 40f, Up = 20f, Down = 45f, Hands = PkmHands } },
            },
        };
        static P3[] PkmHands { get { return new[] { new P3(-.035f, -.03f, -.42f), new P3(.02f, -.11f, -.19f) }; } }      // the left on the stock, the right on the pistol grip
    }
}
