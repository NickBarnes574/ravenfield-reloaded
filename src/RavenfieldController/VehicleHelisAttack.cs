// Attack helicopters with two men one behind the other (Nick, 2 Jan 2027: Apache and SuperCobra): the pilot behind with the rockets, the gunner in front with a gun under the nose and guided missiles.
// Numbers only, no Unity. Nose gun and missiles belong to any helicopter that has them (HeliSpec.NoseGun, Missiles): OwnHelisNose.cs builds them. Same space as VehicleHelis.cs: zero on the ground under the rotor's mast.
namespace RavenfieldController
{
    // The gun under the nose and the sight that leads it. The gunner looks out of his cockpit; while he aims, through the sight.
    // Pieces of the model: gunN (turns and tips, zero in At, barrel along z), gunT (only turns, zero in Turns; may be missing), sightN (the ball with the sight, zero in Sight; missing = it is part of the hull).
    internal sealed class HeliNose
    {
        public VehicleGun Gun;                          // null: no gun, only the camera that leads the missiles (Little Bird)
        public VehiclePart Who = VehiclePart.Gunner;    // who works it
        public P3[] Screen;                             // his screen in the cockpit, corners from the lower left round to the upper left: shows the camera's live picture while the player sits there. null = none
        public P3 Turns, At, Sight;                     // the axis it turns about, the one it tips about, and where the sight looks from
        public float Ahead = .35f, Muzzle = 1f;         // how far in front of Sight its camera is, clear of the model; from At to where the rounds leave
        public float Aside = 90f, Up = 15f, Down = 55f, Speed = 90f;      // degrees to each side, up, down, and a second
    }
    internal sealed class HeliMissiles
    {
        public string Name; public P3[] At;             // one place for each, in the order they leave; the piece missile hangs there (zero in its middle) until it is fired. Without that piece they are part of the hull
        public float Nose = .9f, Aside = 45f, Reload = 25f, Steers = 1200f;      // from its middle to where it leaves; how far to the side he can fire it, degrees; seconds for all of them; metres it can be led
    }

    internal sealed partial class VehicleSpec
    {
        // The same box on both sides, with L and R behind its name.
        static VehicleBox[] Both(VehicleBox[] boxes, params VehicleBox[] right) { var l = new System.Collections.Generic.List<VehicleBox>(boxes); foreach (var b in right) { l.Add(new VehicleBox(b.Name + " R", b.On, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1, b.Pass, b.Tilt, b.Thin)); l.Add(new VehicleBox(b.Name + " L", b.On, -b.X1, -b.X0, b.Y0, b.Y1, b.Z0, b.Z1, b.Pass, b.Tilt, b.Thin)); } return l.ToArray(); }
        static P3[] Racks(float in_, float out_, float top, float low, float z) { return new[] { new P3(out_, top, z), new P3(-out_, top, z), new P3(in_, top, z), new P3(-in_, top, z), new P3(out_, low, z), new P3(-out_, low, z), new P3(in_, low, z), new P3(-in_, low, z) }; }

        // ---------- yours: the AH-64D Apache ----------
        // One of the three that take the place of the game's attack helicopter. apache.py, in docs/vehicles/source/apache-supercobra of the project files.
        static VehicleZone[] ApacheZones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, -280, 280, 1850, 2900, 1560, 2130), Zone(VehiclePart.Gunner, -280, 280, 1480, 2560, 2600, 3170), Zone(VehiclePart.Engine, -1250, -790, 2150, 2610, -2500, -350), Zone(VehiclePart.EngineR, 790, 1250, 2150, 2610, -2500, -350),
                Zone(VehiclePart.Fuel, -380, 380, 1000, 1500, 500, 1000), Zone(VehiclePart.Fuel, -400, 400, 960, 1560, -2250, -1250), Zone(VehiclePart.Ammo, -360, 360, 1000, 1420, -850, 250),
                Zone(VehiclePart.MainRotor, -320, 320, 2430, 3200, -320, 320), Zone(VehiclePart.MainRotor, -260, 260, 3200, 4050, -260, 260), Zone(VehiclePart.TailRotor, -650, -150, 2880, 3380, -9480, -8980),
                Zone(VehiclePart.TailRotor, -60, 60, 2130, 2620, -2600, -400), Zone(VehiclePart.TailRotor, -60, 60, 1680, 2180, -4200, -2600), Zone(VehiclePart.TailRotor, -60, 60, 1430, 1720, -7700, -4200), Zone(VehiclePart.TailRotor, -60, 60, 1420, 1560, -8400, -7700), Zone(VehiclePart.TailRotor, -80, 80, 1480, 3130, -9230, -8400),
            };
        }
        static VehicleBox[] ApacheBoxes()
        {
            return Both(new[]
            {
                Skin("nose", -.45f, .45f, 1.13f, 2.06f, 3.76f, 4.42f), Skin("sights", -.43f, .43f, 1.32f, 2.05f, 4.42f, 4.98f), Skin("front tub", -.5f, .5f, 1.05f, 1.84f, 2.35f, 3.76f), Skin("rear tub", -.55f, .55f, .96f, 2.1f, 1.05f, 2.35f),
                Skin("body", -.63f, .63f, .88f, 2.62f, -1.8f, 1.05f), Skin("gearbox", -.45f, .45f, 2.62f, 3.2f, -1.2f, 1.05f), Skin("tail", -.45f, .45f, .8f, 2.05f, -4.2f, -1.8f), Skin("tail middle", -.33f, .33f, .74f, 1.72f, -7f, -4.2f), Skin("tail end", -.22f, .22f, .65f, 1.48f, -8.85f, -7f),
                Skin("fin", -.13f, .13f, 1.5f, 3.62f, -9.65f, -8.75f, -28f), Skin("stabilator", -1.7f, 1.7f, 1.24f, 1.36f, -9.45f, -8.3f), Skin("mast", -.35f, .35f, 3.2f, 4.38f, -.35f, .35f, 0f, true), Skin("radar", -.8f, .8f, 4.4f, 4.86f, -.8f, .8f), Skin("tail rotor", -.65f, -.15f, 2.88f, 3.38f, -9.48f, -8.98f, 0f, true),
                Skin("glass0", .33f, .4f, 1.86f, 2.55f, 2.4f, 3.5f, 0f, true), Skin("glass1", -.4f, -.33f, 1.86f, 2.55f, 2.4f, 3.5f, 0f, true), Skin("glass2", .37f, .44f, 2.16f, 2.85f, 1.2f, 2.2f, 0f, true), Skin("glass3", -.44f, -.37f, 2.16f, 2.85f, 1.2f, 2.2f, 0f, true),
                Skin("glass4", -.32f, .32f, 2.12f, 2.61f, 3.505f, 3.555f, -51f, true), Skin("glass5", -.27f, .27f, 2.22f, 3.23f, 2.78f, 2.83f, -70f, true),
            },
                Skin("bay", .56f, 1.07f, 1f, 1.9f, .3f, 3.6f), Skin("engine", .79f, 1.38f, 2.2f, 2.58f, -3.1f, -.25f), Skin("wing", .78f, 2.6f, 1.58f, 1.74f, -.7f, .4f), new VehicleBox("pod", VehicleOn.Hull, 2.05f, 2.47f, .95f, 1.36f, -.74f, .96f, thin: 1), new VehicleBox("missiles", VehicleOn.Hull, 1.3f, 1.84f, .8f, 1.3f, -.76f, .87f, thin: 1));
        }
        public static readonly VehicleSpec Apache = new VehicleSpec
        {
            Id = "apache", Name = "AH-64 APACHE", Model = "apache", Under = 1.9f, Health = 2400f, Crew = 2, Panes = 6, Windows = new VehicleWindow[0], Zones = ApacheZones(), Boxes = ApacheBoxes(), Wide = 2.2f, Long = 15f, Smoke = new P3(1.02f, 2.4f, -2.6f), AmmoFire = new P3(0f, 1.2f, -.3f),
            Heli = new HeliSpec
            {
                Crew = new[] { VehiclePart.Driver, VehiclePart.Gunner }, Inside = "apache_in", SecondPilot = VehiclePart.Gunner, Seats = new[] { new P3(0f, 1.93f, 1.84f), new P3(0f, 1.58f, 2.88f) }, Roofs = new[] { 2.92f, 2.58f }, SeatTurn = new[] { 0f, 0f }, PilotEye = new P3(0f, 2.7f, 1.85f), HudGlass = new[] { new P3(-.085f, 2.618f, 2.455f), new P3(.085f, 2.618f, 2.455f), new P3(.085f, 2.765f, 2.43f), new P3(-.085f, 2.765f, 2.43f) }, SecondEye = new P3(0f, 2.36f, 2.885f),
                Engines = 2, Hub = new P3(0f, 3.8f, 0f), TailHub = new P3(-.4f, 3.13f, -9.23f), RotorR = 7.315f, TailR = 1.395f, RotorHolds = 50f, FuelHolds = 20f, FuelFire = new P3(0f, 1.3f, -1.75f), Gear = new[] { 1.26f, .33f, 2.25f, -9.38f, .18f, .5f }, Agile = 4f, Attack = true,      // its blades and its tanks are made to take hits
                Pods = new[] { new P3(2.26f, 1.155f, .98f), new P3(-2.26f, 1.155f, .98f) },
                NoseGun = new HeliNose
                {
                    Gun = new VehicleGun { Name = "M230 CHAIN GUN", Blast = 85f, BlastRange = 2.4f, AimFov = 20f, Shots = new GunShots { Damage = 60f, Balance = 250f, Push = 350f, Speed = 500f, Full = 700f, Far = 1500f, Least = .7f, Rpm = 300f, Auto = true, Reach = 900f, Rounds = 60, Spare = -2, Reload = 7f } },
                    Turns = new P3(0f, .8f, 2.45f), At = new P3(0f, .8f, 2.45f), Sight = new P3(0f, 1.61f, 4.69f), Ahead = .35f, Muzzle = 1.4f, Aside = 86f, Up = 11f, Down = 60f,
                },
                Missiles = new HeliMissiles { Name = "AGM-114 HELLFIRE", At = Racks(1.395f, 1.725f, 1.179f, .909f, .06f) },
            },
        };

        // ---------- yours: the AH-1W SuperCobra ----------
        // supercobra.py, beside the Apache's.
        static VehicleZone[] CobraZones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, -270, 270, 1500, 2500, 1220, 1800), Zone(VehiclePart.Gunner, -270, 270, 1290, 2290, 2560, 3140), Zone(VehiclePart.Engine, -880, -400, 1810, 2290, -1900, -300), Zone(VehiclePart.EngineR, 400, 880, 1810, 2290, -1900, -300),
                Zone(VehiclePart.Fuel, -420, 420, 620, 1150, 300, 1100), Zone(VehiclePart.Fuel, -400, 400, 640, 1350, -1900, -1100), Zone(VehiclePart.Ammo, -400, 400, 520, 1000, 1900, 2900),
                Zone(VehiclePart.MainRotor, -320, 320, 1950, 2950, -320, 320), Zone(VehiclePart.MainRotor, -260, 260, 2950, 4350, -260, 260), Zone(VehiclePart.TailRotor, 190, 690, 2580, 3080, -9130, -8630),
                Zone(VehiclePart.TailRotor, -60, 60, 1780, 2270, -2400, -320), Zone(VehiclePart.TailRotor, -60, 60, 1590, 1820, -3000, -2400), Zone(VehiclePart.TailRotor, -60, 60, 1540, 1660, -6900, -3000), Zone(VehiclePart.TailRotor, -60, 60, 1550, 2250, -7900, -6900), Zone(VehiclePart.TailRotor, -80, 80, 2150, 2850, -8884, -7900),
            };
        }
        static VehicleBox[] CobraBoxes()
        {
            return Both(new[]
            {
                Skin("nose", -.42f, .42f, 1f, 1.75f, 3.7f, 4.5f), Skin("sights", -.24f, .24f, .98f, 1.43f, 4.5f, 4.62f), Skin("front tub", -.57f, .57f, .46f, 1.5f, 2.55f, 3.7f), Skin("rear tub", -.57f, .57f, .46f, 1.8f, 1.2f, 2.55f), Skin("body", -.57f, .57f, .5f, 2.5f, -2.2f, 1.2f),
                Skin("gearbox", -.36f, .36f, 2.5f, 3.15f, -1.1f, .75f), Skin("tail", -.48f, .48f, .6f, 1.7f, -4.2f, -2.2f), Skin("tail middle", -.34f, .34f, .73f, 1.64f, -6.8f, -4.2f), Skin("tail end", -.2f, .2f, .95f, 1.62f, -8.1f, -6.8f), Skin("fin", -.1f, .1f, 1.4f, 3f, -8.85f, -8.15f, -33f), Skin("elevator", -1.06f, 1.06f, 1.14f, 1.26f, -5.67f, -4.91f),
                Skin("mast", -.25f, .25f, 3.15f, 4.32f, -.25f, .25f, 0f, true), Skin("tail rotor", .19f, .69f, 2.58f, 3.08f, -9.13f, -8.63f, 0f, true),
                Skin("glass0", .44f, .51f, 1.55f, 2.3f, 2.6f, 3.6f, 0f, true), Skin("glass1", .44f, .51f, 1.84f, 2.42f, 1.3f, 2.55f, 0f, true), Skin("glass2", -.51f, -.44f, 1.55f, 2.3f, 2.6f, 3.6f, 0f, true), Skin("glass3", -.51f, -.44f, 1.84f, 2.42f, 1.3f, 2.55f, 0f, true),
                Skin("glass4", -.24f, .24f, 1.515f, 2.745f, 3.34f, 3.39f, -58f, true), Skin("glass5", -.26f, .26f, 2.45f, 2.52f, 1.4f, 2.7f, 0f, true),
            },
                Skin("engine", .58f, 1.2f, 1.76f, 2.5f, -3.2f, 0f), Skin("wing", .58f, 1.62f, 1.5f, 1.65f, -.6f, .35f), new VehicleBox("pod", VehicleOn.Hull, .8f, 1.22f, .92f, 1.34f, -.72f, .84f, thin: 1), new VehicleBox("missiles", VehicleOn.Hull, 1.28f, 1.82f, .76f, 1.25f, -.78f, .85f, thin: 1));
        }
        public static readonly VehicleSpec Cobra = new VehicleSpec
        {
            Id = "cobra", Name = "AH-1W SUPERCOBRA", Model = "cobra", Under = 1.9f, Health = 2000f, Crew = 2, Panes = 6, Windows = new VehicleWindow[0], Zones = CobraZones(), Boxes = CobraBoxes(), Wide = 2f, Long = 13.9f, Smoke = new P3(.64f, 2.1f, -2.4f), AmmoFire = new P3(0f, .9f, 2.4f),
            Heli = new HeliSpec
            {
                Crew = new[] { VehiclePart.Driver, VehiclePart.Gunner }, Inside = "cobra_in", SecondPilot = VehiclePart.Gunner, Seats = new[] { new P3(0f, 1.51f, 1.5f), new P3(0f, 1.36f, 2.84f) }, Roofs = new[] { 2.485f, 2.36f }, SeatTurn = new[] { 0f, 0f }, PilotEye = new P3(0f, 2.35f, 1.59f), HudGlass = new[] { new P3(.078f, 2.228f, 2.239f), new P3(.078f, 2.348f, 2.277f), new P3(.0588f, 2.372f, 2.285f), new P3(-.0588f, 2.372f, 2.285f), new P3(-.078f, 2.348f, 2.277f), new P3(-.078f, 2.228f, 2.239f) }, SecondEye = new P3(0f, 2.13f, 2.93f),
                Engines = 2, Hub = new P3(0f, 4.095f, 0f), TailHub = new P3(.44f, 2.828f, -8.884f), RotorR = 7.315f, TailR = 1.485f, FuelHolds = 20f, FuelFire = new P3(0f, 1f, -1.5f), Gear = new[] { 1.9f, .3f, 2.5f, -.8f, .3f, 2.5f }, Agile = 4.8f, Attack = true,
                Pods = new[] { new P3(1.01f, 1.13f, .86f), new P3(-1.01f, 1.13f, .86f) },
                NoseGun = new HeliNose
                {
                    Gun = new VehicleGun { Name = "M197 20 MM", Blast = 60f, BlastRange = 2f, AimFov = 20f, Shots = new GunShots { Damage = 45f, Balance = 200f, Push = 250f, Speed = 600f, Full = 700f, Far = 1500f, Least = .7f, Rpm = 420f, Auto = true, Reach = 800f, Rounds = 75, Spare = -2, Reload = 7f } },
                    Turns = new P3(0f, .61f, 3.48f), At = new P3(0f, .61f, 3.48f), Sight = new P3(0f, 1.205f, 4.262f), Ahead = .55f, Muzzle = 1.45f, Aside = 110f, Up = 18f, Down = 50f,
                },
                Missiles = new HeliMissiles { Name = "AGM-114 HELLFIRE", At = Racks(1.375f, 1.705f, 1.144f, .874f, .04f) },
            },
        };
    }
}
