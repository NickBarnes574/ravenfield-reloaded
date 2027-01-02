// Tracked troop carriers (Nick, 2 Jan 2027: a Bradley for your side, a BMP-2 for the enemy's) and the small turret with a fast gun, which other vehicles use with numbers of their own.
// Numbers and measures only, no Unity; the rules are those of the tanks (VehicleParts.cs). What is different: the engine is in front, soldiers sit in the back, a small shell wears things down instead of
// breaking them at once, and the walls may be thin enough for a .50 (ThinSides). Built by OwnVehicles.cs (Carrier) and SmallTurrets.cs. Same space as the tanks.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // The gun of a small turret. With a Blast its rounds are small shells that burst, without one plain bullets.
    internal sealed class VehicleGun
    {
        public string Name; public GunShots Shots; public float Blast, BlastRange, AimFov = 35f;
        public float Fuse, Ends, Soldiers = 1f;                    // an anti-air shell (VehicleAntiAir.cs): bursts this near to an aircraft, or after this way; its share for people
        public float Spin;                                         // several barrels that turn as it fires, degrees a second; its sound is then the fast one of the game's helicopter
        public P3[] Muzzles;                                       // more than one barrel: where each ends, from the axis they tip about, in the order they fire
        public bool Shells { get { return Blast > 0f; } }
    }
    // A guided missile beside it, the second weapon of the same seat: the round of one of our mounted launchers (MountSpec), which follows the sight.
    internal sealed class VehicleMissile
    {
        public string Mount, Name; public int Rounds = 1; public float Reload = 10f;
        public P3 At, Muzzle;                                      // what the launcher swings up about (x and z from the ring, y from the ground) and where the missile leaves it (from there)
        public float Swings;                                       // folded down beside the turret, it swings up this far to fire, degrees; 0 = always up, and tips with the gun
        public const float Seconds = 1.6f;                         // how long that takes
    }

    internal sealed partial class VehicleSpec
    {
        public bool Carrier;                                       // made from the game's armored carrier (six seats, swims, throws smoke) in place of its tank
        public bool ThinSides;                                     // a .50 goes through its sides and its back, and hurts it
        public VehicleGun MainGun; public VehicleMissile Missile;  // MainGun null = the game's own gun on a tank, none on a carrier
        public float Push = 8f, PushBack = 5f, TurnPush = 2.4f;    // how hard it drives and turns, carriers only: top speed is about twice Push, m/s
        public P3[] Rear; public float RearOpens;                  // hinges of what the soldiers get out through: one = a ramp, two = doors, left first; degrees
        public P3 FuelFire; public float RecoilTime = .7f;
        public bool Cupola;                                        // no gun of its own, but the ring around the gun on the roof is a piece of ours (`turret`) and turns with it
        public P3 HatchOpens = new P3(0f, -105f, 0f);              // how the driver's hatch swings, degrees about x, y, z
        public bool GlassStays; public int DriverWindows = 99;     // the windows are not in that hatch, so they are still there while he looks out; the first so many are his, the others the gunner's

        public P3 DriverEye;                                       // where a driver without a gun looks out (MainGun = null): in front of his sight blocks
        public float Floor;                                        // how high the floor is, where the seats are too close to it for the game's sitting soldiers: they stretch their legs (SeatLegs.cs). 0 = they sit as on a chair
        public float[] Floors; public float FloorOf(int place) { return Floors != null ? Floors[place] : Floor; }      // one for each of `Seats`, where they differ
        // How far somebody's knees go up and his lower legs forward, in radians, so that his feet stand on the floor: hip = the joint's height, thigh and shin = their lengths. False: they reach it, or hang over it, as he sits.
        public static bool Legs(float hip, float thigh, float shin, float floor, out float rise, out float swing)
        {
            const float Ankle = .09f, Most = .175f, Flat = 1.3f; rise = swing = 0f; float drop = hip - floor - Ankle; if (drop >= shin) return false;
            rise = (float)Math.Min(Most, Math.Asin(Math.Min(1f, (shin - drop) / thigh))); drop += thigh * (float)Math.Sin(rise); swing = Math.Min(Flat, (float)Math.Acos(Math.Max(0f, Math.Min(1f, drop / shin)))); return true;
        }

        // One seat's place for shots: a sitting man over its cushion.
        static VehicleZone Man(int i, int x, int y, int z) { return Zone(VehiclePart.Passenger1 + i, x - 250, x + 250, y - 60, y + 900, z - 250, z + 250); }

        // ---------- yours: the M2 Bradley ----------
        // Look and weak spots approved by Nick, 2 Jan 2027. Its armor stops a .50; engine and gearbox lie in front, beside and before the driver. bradley.py, in docs/vehicles/source of the project files.
        static VehicleZone[] BradleyZones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, -880, -330, 700, 1900, 560, 1500), Zone(VehiclePart.Gunner, -560, -90, 1150, 2400, -730, -170, true), Zone(VehiclePart.Commander, 330, 800, 1150, 2450, -730, -170, true),
                Zone(VehiclePart.Engine, -60, 930, 560, 1560, 700, 2150), Zone(VehiclePart.Engine, -800, 800, 560, 1060, 2200, 2960), Zone(VehiclePart.Ammo, -480, 760, 520, 1060, -860, 260), Zone(VehiclePart.Fuel, 560, 1020, 1120, 1600, -1180, 420), Zone(VehiclePart.Gun, -60, 360, 2240, 2520, -360, 500, true),
                Man(0, -640, 760, -1600), Man(1, -640, 760, -2180), Man(2, -640, 760, -2760), Man(3, 640, 760, -1600), Man(4, 640, 760, -2180), Man(5, 640, 760, -2760),
            };
        }
        static VehicleBox[] BradleyBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; return new[]
            {
                new VehicleBox("nose", h, -.945f, .945f, .6f, 1.12f, 1.9f, 3.15f), new VehicleBox("hull box", h, -1.64f, 1.64f, .62f, 1.74f, -2.95f, 1.85f), new VehicleBox("roof", h, -1.06f, 1.06f, 1.74f, 1.958f, -3.05f, 1.27f), new VehicleBox("front plate", h, -1.04f, 1.04f, 1.39f, 1.55f, 1.174f, 3.294f, false, 23f),
                new VehicleBox("front side L", h, -1.6f, -1.04f, .8f, 1.4f, 1.85f, 2.8f), new VehicleBox("front side R", h, 1.04f, 1.6f, .8f, 1.4f, 1.85f, 2.8f), new VehicleBox("lamps L", h, -1.58f, -1.2f, 1.4f, 1.66f, 2.42f, 2.72f), new VehicleBox("lamps R", h, 1.2f, 1.58f, 1.4f, 1.66f, 2.42f, 2.72f),
                new VehicleBox("hatch box", h, -.95f, -.27f, 1.93f, 2.04f, .68f, 1.34f), new VehicleBox("ramp box", h, -.93f, .93f, .6f, 1.9f, -3.3f, -2.95f), new VehicleBox("rear box L", h, -1.6f, -.985f, .82f, 1.5f, -3.21f, -2.95f), new VehicleBox("rear box R", h, .985f, 1.6f, .82f, 1.5f, -3.21f, -2.95f),
                new VehicleBox("track box L", h, -1.64f, -.96f, .04f, .62f, -2.95f, 2.85f, true), new VehicleBox("track box R", h, .96f, 1.64f, .04f, .62f, -2.95f, 2.85f, true),      // shots only, as the tanks'
                new VehicleBox("turret box", t, -.86f, .86f, 1.98f, 2.55f, -.85f, .55f), new VehicleBox("turret sides", t, -1.04f, 1.04f, 2.05f, 2.35f, -.95f, .32f), new VehicleBox("turret front", t, -.55f, .55f, 2f, 2.5f, .55f, .98f), new VehicleBox("turret back", t, -.87f, .87f, 2.15f, 2.5f, -1.38f, -.85f),
                new VehicleBox("sight box", t, -.62f, -.13f, 2.53f, 2.9f, .06f, .55f), new VehicleBox("cupola", t, .07f, .79f, 2.55f, 2.7f, -.69f, .03f), new VehicleBox("launcher box", VehicleOn.Launcher, -.5f, -.02f, -.49f, .06f, -.96f, .33f, true),
                new VehicleBox("mantlet box", g, -.33f, .33f, -.2f, .19f, .0f, .62f), new VehicleBox("barrel box", g, -.1f, .1f, -.1f, .1f, .62f, 1.92f),
            };
        }
        public static readonly VehicleSpec Bradley = new VehicleSpec
        {
            Id = "bradley", Name = "M2 BRADLEY", Model = "bradley", Ceiling = 1.94f, GunName = "25 mm gun", Carrier = true, Health = 2400f, Crew = 3, Up = 50f, Down = 9f, TurnSpeed = 60f, FrontArmor = .5f, Recoil = .07f, RecoilTime = .12f, Push = 8f,
            MainGun = new VehicleGun { Name = "25 mm gun", Blast = 80f, BlastRange = 2.2f, Shots = new GunShots { Damage = 70f, Balance = 300f, Push = 400f, Speed = 700f, Full = 700f, Far = 1400f, Least = .7f, Rpm = 200f, Auto = true, Reach = 900f, Rounds = 30, Spare = -2, Reload = 6f } },
            Missile = new VehicleMissile { Mount = "tow", Name = "TOW 2", Rounds = 2, Reload = 12f, At = new P3(-1.075f, 2.5f, 0f), Muzzle = new P3(-.26f, -.225f, .4f), Swings = 90f },
            Wheels = new[] { 1.795f, 1.035f, .255f, -.625f, -1.37f, -2.115f }, WheelY = .339f, WheelR = .305f, TrackX = 1.22f, TrackW = .53f, IdlerY = .61f, IdlerZ = -2.79f, IdlerR = .265f, SprocketY = .655f, SprocketZ = 2.69f, SprocketR = .285f,
            Pitch = .1564f, MuzzleZ = 2.18f, Skirts = 6, Hatch = new P3(-.87f, 1.95f, .79f), Head = new P3(-.61f, 2.12f, 1.01f), Ring = new P3(.15f, 1.96f, -.3f), Trunnion = new P3(.15f, 2.385f, .26f), Sight = new P3(-.22f, 2.76f, .34f),
            TurretY = 1.97f, TrackTop = .72f, TrackIn = .95f, Zones = BradleyZones(), Boxes = BradleyBoxes(), Wide = 3.28f, Long = 6.55f, Smoke = new P3(.55f, 2f, 1f), AmmoFire = new P3(.15f, 2.1f, -.3f), FuelFire = new P3(.8f, 1.75f, -.4f),
            Seats = new[] { new P3(-.61f, .88f, .88f), new P3(-.64f, .76f, -1.6f), new P3(-.64f, .76f, -2.18f), new P3(-.64f, .76f, -2.76f), new P3(.64f, .76f, -1.6f), new P3(.64f, .76f, -2.18f), new P3(.64f, .76f, -2.76f) }, SeatTurn = new[] { 0f, 90f, 90f, 90f, -90f, -90f, -90f },
            Rear = new[] { new P3(0f, .56f, -3.15f) }, RearOpens = 97f,
            Windows = new[] { Port(-.9f, 2.003f, 1.225f, -38f), Port(-.72f, 2.003f, 1.345f, -8f), Port(-.5f, 2.003f, 1.345f, 8f) },
        };

        // ---------- the enemy's: the BMP-2 ----------
        // Approved with it. Lower and flatter, thin: a .50 goes through its sides and finds the men back to back on the fuel tank, the fuel in both rear doors, or the engine. Its ammunition lies under the turret, which flies. bmp2.py.
        static VehicleZone[] Bmp2Zones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, -770, -230, 620, 1790, 480, 1400), Zone(VehiclePart.Gunner, -580, -100, 950, 2290, -760, -160, true), Zone(VehiclePart.Commander, 70, 560, 950, 2350, -730, -140, true),
                Zone(VehiclePart.Engine, -40, 1000, 520, 1500, 420, 1900), Zone(VehiclePart.Engine, -900, 900, 560, 1120, 1980, 2600), Zone(VehiclePart.Ammo, -620, 620, 480, 800, -950, 290),
                Zone(VehiclePart.Fuel, -170, 170, 560, 1400, -2900, -1250), Zone(VehiclePart.Fuel, -870, -130, 760, 1620, -3420, -3240), Zone(VehiclePart.Fuel, 130, 870, 760, 1620, -3420, -3240), Zone(VehiclePart.Gun, -110, 110, 1920, 2170, -450, 230, true),
                Man(0, -440, 700, -1500), Man(1, -440, 700, -2050), Man(2, -440, 700, -2600), Man(3, 440, 700, -1500), Man(4, 440, 700, -2050), Man(5, 440, 700, -2600),
            };
        }
        static VehicleBox[] Bmp2Boxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; return new[]
            {
                new VehicleBox("nose", h, -1.08f, 1.08f, .75f, 1.14f, 1.7f, 3.15f), new VehicleBox("hull box", h, -1.57f, 1.57f, .62f, 1.5f, -3.15f, 1.7f), new VehicleBox("roof", h, -1.15f, 1.15f, 1.5f, 1.845f, -3.13f, .9f), new VehicleBox("front plate", h, -1.1f, 1.1f, 1.325f, 1.485f, .859f, 3.361f, false, 14.7f),
                new VehicleBox("front side L", h, -1.56f, -1.08f, .83f, 1.35f, 1.7f, 2.95f), new VehicleBox("front side R", h, 1.08f, 1.56f, .83f, 1.35f, 1.7f, 2.95f), new VehicleBox("hatch box", h, -.84f, -.16f, 1.8f, 1.88f, .55f, 1.265f), new VehicleBox("doors", h, -.93f, .93f, .62f, 1.77f, -3.45f, -3.15f),
                new VehicleBox("track box L", h, -1.57f, -1.1f, .04f, .62f, -2.85f, 2.5f, true), new VehicleBox("track box R", h, 1.1f, 1.57f, .04f, .62f, -2.85f, 2.5f, true),
                new VehicleBox("turret low", t, -.8f, .8f, 1.87f, 2.05f, -.5f, .5f), new VehicleBox("turret low 2", t, -.5f, .5f, 1.87f, 2.05f, -.8f, .8f), new VehicleBox("turret box", t, -.56f, .56f, 2.05f, 2.23f, -.56f, .5f), new VehicleBox("turret front", t, -.25f, .25f, 1.89f, 2.18f, .5f, .86f),
                new VehicleBox("cupola", t, -.03f, .63f, 2.2f, 2.36f, -.44f, .22f), new VehicleBox("hatch 2", t, -.63f, -.03f, 2.2f, 2.3f, -.43f, .17f), new VehicleBox("launcher box", VehicleOn.Launcher, -.1f, .1f, -.02f, .2f, -.56f, .64f, true),
                new VehicleBox("mantlet box", g, -.2f, .2f, -.12f, .15f, .0f, .48f), new VehicleBox("barrel box", g, -.09f, .09f, -.09f, .09f, .48f, 1.6f), new VehicleBox("barrel box 2", g, -.08f, .08f, -.08f, .08f, 1.6f, 2.94f, true),
            };
        }
        public static readonly VehicleSpec Bmp2 = new VehicleSpec
        {
            Id = "bmp2", Name = "BMP-2", Model = "bmp2", Ceiling = 1.8f, GunName = "30 mm gun", Carrier = true, ThinSides = true, TurretFlies = true, Health = 1900f, Crew = 3, Up = 60f, Down = 5f, TurnSpeed = 45f, FrontArmor = .5f, Recoil = .06f, RecoilTime = .11f, Push = 9f, TurnPush = 2.7f,
            MainGun = new VehicleGun { Name = "30 mm gun", Blast = 90f, BlastRange = 2.4f, Shots = new GunShots { Damage = 75f, Balance = 300f, Push = 450f, Speed = 650f, Full = 700f, Far = 1400f, Least = .7f, Rpm = 240f, Auto = true, Reach = 800f, Rounds = 25, Spare = -2, Reload = 7f } },
            Missile = new VehicleMissile { Mount = "kornet", Name = "Konkurs", Rounds = 1, Reload = 12f, At = new P3(-.036f, 2.42f, -.02f), Muzzle = new P3(0f, .105f, .7f) },
            Wheels = new[] { 1.56f, .87f, .17f, -.54f, -1.25f, -1.95f }, WheelY = .336f, WheelR = .306f, TrackX = 1.275f, TrackW = .3f, IdlerY = .725f, IdlerZ = -2.7f, IdlerR = .245f, SprocketY = .77f, SprocketZ = 2.29f, SprocketR = .262f,
            Pitch = .1393f, MuzzleZ = 3.13f, Skirts = 4, Hatch = new P3(-.78f, 1.812f, .72f), Head = new P3(-.5f, 1.98f, .93f), Ring = new P3(0f, 1.86f, -.33f), Trunnion = new P3(0f, 2.045f, .19f), Sight = new P3(-.34f, 2.27f, .22f),
            TurretY = 1.865f, TrackTop = .6f, TrackIn = 1.08f, Zones = Bmp2Zones(), Boxes = Bmp2Boxes(), Wide = 3.15f, Long = 6.73f, Smoke = new P3(.5f, 1.9f, .75f), AmmoFire = new P3(0f, 1.95f, -.33f), FuelFire = new P3(0f, 1.5f, -3.35f),
            Seats = new[] { new P3(-.5f, .7f, .78f), new P3(-.44f, .7f, -1.5f), new P3(-.44f, .7f, -2.05f), new P3(-.44f, .7f, -2.6f), new P3(.44f, .7f, -1.5f), new P3(.44f, .7f, -2.05f), new P3(.44f, .7f, -2.6f) }, SeatTurn = new[] { 0f, -90f, -90f, -90f, 90f, 90f, 90f },
            Rear = new[] { new P3(-.93f, .62f, -3.262f), new P3(.93f, .62f, -3.262f) }, RearOpens = 115f,
            Windows = new[] { Port(-.76f, 1.841f, 1.205f, -32f), Port(-.5f, 1.841f, 1.268f, 0f), Port(-.24f, 1.841f, 1.205f, 32f) }, WindowW = .19f,
        };
        // A driver's window that looks this many degrees to the right of ahead.
        static VehicleWindow Port(float x, float y, float z, float degrees) { double a = degrees * Math.PI / 180.0; return new VehicleWindow(new P3(x, y, z), new P3((float)Math.Sin(a), 0f, (float)Math.Cos(a))); }
    }
}
