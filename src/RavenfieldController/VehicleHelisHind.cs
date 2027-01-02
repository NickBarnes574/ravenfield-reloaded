// The Mi-24 and the AH-6 Little Bird (looks approved by Nick, 2 Jan 2027): numbers only, as in VehicleHelis.cs, same space. Models: hind.py and bird.py, in docs/vehicles/source/mi24-ah6 of the project files.
namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        // ---------- theirs: the Mi-24 ----------
        // Takes the place of the game's attack helicopter: the pilot behind and above fires rockets from four pods, the gunner sits in the nose. Two engines side by side over the cabin, both men behind glass.
        static VehicleZone[] Mi24Zones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, -280, 280, 1675, 2620, 3330, 3890), Zone(VehiclePart.Gunner, -280, 280, 1100, 2040, 4440, 5000),
                Zone(VehiclePart.Engine, -600, -100, 2600, 3110, 700, 2500), Zone(VehiclePart.EngineR, 100, 600, 2600, 3110, 700, 2500), Zone(VehiclePart.Fuel, -620, 620, 1100, 2250, -2150, -1480),
                Zone(VehiclePart.MainRotor, -360, 360, 2750, 3500, -360, 360), Zone(VehiclePart.MainRotor, -420, 420, 3500, 4300, -420, 420),
                Zone(VehiclePart.TailRotor, -1010, -510, 3340, 3840, -10680, -10180), Zone(VehiclePart.TailRotor, -70, 70, 2630, 3020, -2900, -400), Zone(VehiclePart.TailRotor, -70, 70, 2440, 2770, -5750, -2900), Zone(VehiclePart.TailRotor, -70, 70, 2260, 2590, -8600, -5750),
                Zone(VehiclePart.TailRotor, -80, 80, 2260, 2820, -9200, -8600), Zone(VehiclePart.TailRotor, -80, 80, 2670, 3270, -9850, -9200), Zone(VehiclePart.TailRotor, -80, 80, 3110, 3670, -10500, -9850),
            };
        }
        static VehicleBox[] Mi24Boxes()
        {
            return new[]
            {
                Skin("nose", -.43f, .43f, .75f, 1.46f, 5.2f, 6f), Skin("front floor", -.64f, .64f, .8f, 1.18f, 3.3f, 5.2f), Skin("chin", -.6f, .6f, .42f, .8f, 4.25f, 5.65f),
                Skin("front side L", -.65f, -.5f, 1.18f, 1.64f, 4.5f, 5.3f), Skin("front side R", .5f, .65f, 1.18f, 1.64f, 4.5f, 5.3f), Skin("rear side L", -.82f, -.6f, 1.18f, 2f, 3.3f, 4.5f), Skin("rear side R", .6f, .82f, 1.18f, 2f, 3.3f, 4.5f), Skin("cockpit roof", -.55f, .55f, 2.62f, 2.72f, 3.3f, 4.05f),
                Skin("cabin", -.87f, .87f, .78f, 2.35f, -2.2f, 3.3f), Skin("engines", -.85f, .85f, 2.35f, 3.18f, -1.3f, 2.85f), Skin("fairing", -.48f, .48f, 3.18f, 3.63f, -1.7f, 1.4f), Skin("back", -.72f, .72f, 1f, 2.9f, -4.3f, -2.2f),
                Skin("boom", -.47f, .47f, 1.4f, 2.6f, -7.4f, -4.3f), Skin("boom end", -.33f, .33f, 1.7f, 2.45f, -9.6f, -7.4f), Skin("fin", -.13f, .13f, 1.85f, 4.05f, -10.7f, -9.5f, -38f), Skin("stabilizer", -1.63f, 1.63f, 2.1f, 2.22f, -9f, -8.3f),
                Skin("wing L", -2f, -.87f, 1.92f, 2.3f, -1.9f, -.25f), Skin("wing R", .87f, 2f, 1.92f, 2.3f, -1.9f, -.25f), Skin("wing end L", -3.3f, -2f, 1.33f, 1.95f, -1.6f, -.65f), Skin("wing end R", 2f, 3.3f, 1.33f, 1.95f, -1.6f, -.65f),
                new VehicleBox("pods L", VehicleOn.Hull, -2.62f, -1.53f, .84f, 1.42f, -1.64f, .29f, thin: 1), new VehicleBox("pods R", VehicleOn.Hull, 1.53f, 2.62f, .84f, 1.42f, -1.64f, .29f, thin: 1),
                Skin("mast", -.4f, .4f, 3.63f, 4.35f, -.4f, .4f, 0f, true), Skin("tail rotor", -1f, -.52f, 3.34f, 3.84f, -10.68f, -10.18f, 0f, true),
                // The panes are bulged, so each is a whole box: the front one, the gunner's sides and roof, the pilot's rear right, sides and windshield.
                Skin("glass0", -.26f, .26f, 1.46f, 1.9f, 5.41f, 5.74f, 0f, true), Skin("glass1", -.52f, -.26f, 1.44f, 1.91f, 5.25f, 5.63f, 0f, true), Skin("glass2", .29f, .53f, 1.46f, 2.09f, 4.72f, 5.6f, 0f, true), Skin("glass3", -.53f, .29f, 1.66f, 2.19f, 4.57f, 5.33f, 0f, true),
                Skin("glass4", .44f, .61f, 2.16f, 2.54f, 3.59f, 3.96f, 0f, true), Skin("glass5", -.65f, -.29f, 1.97f, 2.66f, 3.53f, 4.62f, 0f, true), Skin("glass6", .29f, .56f, 1.98f, 2.64f, 3.96f, 4.62f, 0f, true), Skin("glass7", -.29f, .29f, 2.22f, 2.64f, 3.96f, 4.48f, 0f, true),
            };
        }
        public static readonly VehicleSpec Mi24 = new VehicleSpec
        {
            Id = "mi24", Name = "MI-24", Model = "mi24", Under = 1.9f, Health = 2800f, Crew = 2, Panes = 8, Windows = new VehicleWindow[0], Zones = Mi24Zones(), Boxes = Mi24Boxes(), Wide = 1.9f, Long = 17.5f, Smoke = new P3(.75f, 2.9f, .9f), AmmoFire = new P3(0f, 1.7f, -1.8f),
            Heli = new HeliSpec
            {
                Crew = new[] { VehiclePart.Driver, VehiclePart.Gunner }, SecondPilot = VehiclePart.Gunner, Seats = new[] { new P3(0f, 1.775f, 3.6f), new P3(0f, 1.2f, 4.71f) }, SeatTurn = new[] { 0f, 0f },      // the real gunner has a stick too
                Inside = "mi24_in", PilotEye = new P3(0f, 2.48f, 3.73f), HudGlass = new[] { new P3(-.085f, 2.402f, 4.15f), new P3(.085f, 2.402f, 4.15f), new P3(.085f, 2.47f, 4.1345f), new P3(.0808f, 2.4922f, 4.1294f), new P3(.0688f, 2.5123f, 4.1248f), new P3(.05f, 2.5282f, 4.1212f), new P3(.0263f, 2.5385f, 4.1188f), new P3(0f, 2.542f, 4.118f), new P3(-.0263f, 2.5385f, 4.1188f), new P3(-.05f, 2.5282f, 4.1212f), new P3(-.0688f, 2.5123f, 4.1248f), new P3(-.0808f, 2.4922f, 4.1294f), new P3(-.085f, 2.47f, 4.1345f) }, SecondEye = new P3(0f, 1.895f, 4.79f), Engines = 2, Hub = new P3(0f, 4.062f, 0f), TailHub = new P3(-.76f, 3.59f, -10.43f), RotorR = 8.65f, TailR = 1.954f, FuelHolds = 20f, FuelFire = new P3(0f, 1.7f, -1.8f),
                Fans = new[] { new HeliFan { At = new P3(.25f, 2.436f, 4.15f), Yaw = 30f, Pitch = 10f }, new HeliFan { At = new P3(.292f, 1.845f, 5.085f), Yaw = 25f, Pitch = 12f } },      // the pilot's and the gunner's
                Gear = new[] { 3.33f, .24f, .6f, -1.086f, .36f, 3.2f }, Agile = 2.8f, Attack = true, Pods = new[] { new P3(1.77f, 1.18f, .4f), new P3(-1.77f, 1.18f, .4f), new P3(2.38f, 1.085f, .4f), new P3(-2.38f, 1.085f, .4f) },
                NoseGun = new HeliNose
                {
                    Gun = new VehicleGun { Name = "YAK-B 12.7 MM", Blast = 20f, BlastRange = 1.2f, AimFov = 20f, Shots = new GunShots { Damage = 25f, Balance = 120f, Push = 180f, Speed = 700f, Full = 600f, Far = 1300f, Least = .6f, Rpm = 900f, Auto = true, Reach = 750f, Rounds = 150, Spare = -2, Reload = 8f } },
                    Turns = new P3(0f, .925f, 5.395f), At = new P3(0f, .925f, 5.48f), Sight = new P3(-.395f, .56f, 4.93f), Ahead = 1.15f, Muzzle = 1.03f, Aside = 60f, Up = 15f, Down = 60f, Speed = 80f,      // it looks out of the ball under the nose, past the gun's own belly
                },
                Missiles = new HeliMissiles { Name = "9M114 SHTURM", At = new[] { new P3(3.385f, 1f, -1f), new P3(-3.385f, 1f, -1f), new P3(3.085f, 1f, -1f), new P3(-3.085f, 1f, -1f) }, Nose = 1.05f },      // in tubes, part of the hull
            },
        };

        // ---------- yours: the AH-6 Little Bird ----------
        // Small, quick and without doors: the pilot fires two fixed miniguns and two seven-tube pods, the copilot beside him has a screen for the camera under the nose and two guided missiles, and can take over. One engine behind the cabin, a small tank under it.
        static VehicleZone[] LittleBirdZones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, 75, 595, 870, 1810, 400, 960), Zone(VehiclePart.Copilot, -595, -75, 870, 1810, 400, 960), Zone(VehiclePart.Engine, -200, 200, 950, 1430, -1420, -440), Zone(VehiclePart.Fuel, -470, 470, 500, 690, -560, 560),
                Zone(VehiclePart.MainRotor, -200, 200, 1740, 2120, -200, 200), Zone(VehiclePart.MainRotor, -270, 270, 2120, 2790, -270, 270), Zone(VehiclePart.TailRotor, -400, -150, 1350, 1720, -5070, -4690),
                Zone(VehiclePart.TailRotor, -40, 40, 1630, 1800, -1700, -300), Zone(VehiclePart.TailRotor, -40, 40, 1550, 1750, -3290, -1700), Zone(VehiclePart.TailRotor, -40, 40, 1470, 1670, -4880, -3290),
            };
        }
        static VehicleBox[] LittleBirdBoxes()
        {
            return new[]
            {
                Skin("nose", -.45f, .45f, .42f, .8f, 1.2f, 2f), Skin("nose post", -.09f, .09f, .8f, 1.44f, 1.86f, 2.05f), Skin("floor", -.66f, .66f, .4f, .54f, -1f, 1.25f), Skin("roof", -.5f, .5f, 1.93f, 2.05f, -.9f, .49f), Skin("rear", -.6f, .6f, .5f, 1.93f, -1.72f, -.78f),
                Skin("post L", -.71f, -.6f, .54f, 1.9f, .02f, .24f), Skin("post R", .6f, .71f, .54f, 1.9f, .02f, .24f), Skin("doghouse", -.25f, .25f, 2.05f, 2.28f, -1.3f, .3f), Skin("boom", -.24f, .24f, 1.2f, 1.84f, -2.4f, -1.72f), Skin("boom end", -.1f, .1f, 1.4f, 1.64f, -5f, -2.4f),
                Skin("fin", -.06f, .06f, .85f, 2.6f, -4.95f, -4.5f, -12f), Skin("tailplane", -.84f, .84f, 2.54f, 2.64f, -4.98f, -4.62f), new VehicleBox("pod L", VehicleOn.Hull, -1.37f, -1.11f, .5f, .77f, -.6f, 1.06f, thin: 1), new VehicleBox("missile pod L", VehicleOn.Hull, -1.67f, -1.41f, .45f, .71f, -.62f, 1f, thin: 1), new VehicleBox("missile pod R", VehicleOn.Hull, 1.41f, 1.67f, .45f, .71f, -.62f, 1f, thin: 1), new VehicleBox("pod R", VehicleOn.Hull, 1.11f, 1.37f, .5f, .77f, -.6f, 1.06f, thin: 1),
                Skin("mast", -.25f, .25f, 2.28f, 2.78f, -.25f, .25f, 0f, true), Skin("tail rotor", -.4f, -.16f, 1.35f, 1.72f, -5.07f, -4.69f, 0f, true), Skin("open L", -.71f, -.62f, .56f, 1.88f, .25f, 1.2f, 0f, true), Skin("open R", .62f, .71f, .56f, 1.88f, .25f, 1.2f, 0f, true),
                Skin("glass0", -.36f, .36f, 1.9f, 2.02f, .5f, .88f, 0f, true), Skin("glass1", -.51f, -.1f, .81f, 1.41f, 1.61f, 1.99f, 0f, true), Skin("glass2", .1f, .51f, .81f, 1.41f, 1.61f, 1.99f, 0f, true), Skin("glass3", -.48f, -.03f, 1.46f, 1.94f, .97f, 1.85f, 0f, true), Skin("glass4", .03f, .48f, 1.46f, 1.94f, .97f, 1.85f, 0f, true),
            };
        }
        public static readonly VehicleSpec LittleBird = new VehicleSpec
        {
            Id = "littlebird", Name = "AH-6 LITTLE BIRD", Model = "littlebird", Under = 1.9f, Health = 1200f, Crew = 2, Panes = 5, Windows = new VehicleWindow[0], Zones = LittleBirdZones(), Boxes = LittleBirdBoxes(), Wide = 1.4f, Long = 7.2f, Smoke = new P3(0f, 1.3f, -1.6f), AmmoFire = new P3(0f, .7f, 0f),
            Heli = new HeliSpec
            {
                Crew = new[] { VehiclePart.Driver, VehiclePart.Copilot }, Seats = new[] { new P3(.335f, .97f, .67f), new P3(-.335f, .97f, .67f) }, SeatTurn = new[] { 0f, 0f },
                PilotEye = new P3(.335f, 1.66f, .76f), SecondEye = new P3(-.335f, 1.66f, .76f), Hub = new P3(0f, 2.43f, 0f), TailHub = new P3(-.25f, 1.535f, -4.88f), RotorR = 4.19f, TailR = .775f, FuelFire = new P3(0f, .7f, 0f),
                Gear = new[] { 1.1f, .2f, 2.2f, -.4f, .2f, 2.2f }, Agile = 5.5f, Attack = true, Pods = new[] { new P3(1.24f, .635f, 1.15f), new P3(-1.24f, .635f, 1.15f) }, FixedGuns = new[] { new P3(.93f, .635f, 1.15f), new P3(-.93f, .635f, 1.15f) },
                NoseGun = new HeliNose { Who = VehiclePart.Copilot, Turns = new P3(0f, .465f, 1.81f), At = new P3(0f, .465f, 1.81f), Sight = new P3(0f, .465f, 1.81f), Ahead = .25f, Muzzle = .5f, Aside = 45f, Up = 12f, Down = 60f, Speed = 90f, Screen = new[] { new P3(-.4715f, 1.3808f, 1.2624f), new P3(-.2718f, 1.3782f, 1.2726f), new P3(-.2718f, 1.5238f, 1.3089f), new P3(-.4715f, 1.5263f, 1.2987f) } },
                Missiles = new HeliMissiles { Name = "AGM-114 HELLFIRE", At = new[] { new P3(1.54f, .58f, .2f), new P3(-1.54f, .58f, .2f) } },      // one outside each rocket pod: two is what the real AH-6M is listed with
            },
        };
    }
}
