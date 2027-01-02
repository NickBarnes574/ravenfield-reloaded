// The enemy's anti-air vehicle on tracks, the ZSU-23-4 Shilka (Nick, 2 Jan 2027: one of the last thirteen; it is there to threaten your helicopters). Measures, weak spots and the radar's rules, no Unity:
// shilka.py, in docs/vehicles/source/shilka of the project files. It is a tracked carrier without anybody in the back (VehicleCarriers.cs). Its walls are thin, the turret's too: a .50 goes through both.
// The round is the game's anti-air emplacement's, as on our ZU-23-2 (MountFlak.cs). With the radar on the roof broken the shells no longer burst beside an aircraft, and its crew no longer sees one all around.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // What the dish on the roof is good for.
    internal static class AntiAirRadar
    {
        public const float Reach = 600f, Low = 6f, Every = .5f;      // how far it finds an aircraft, how high that has to fly, and how often it looks
        public const float Lasts = 1.5f, Stays = .7f;                // how long it holds on to what it last saw, and how much nearer another one has to be to draw it off
        public const float Holds = 12f;                              // a rifle's bullets until it breaks; a .50 counts for four
        public const float BlindFuse = .5f;                          // with it broken a shell has to hit
        public const float Tips = .9f, Droops = 35f;                 // the dish goes up with the guns, a little less; broken it hangs down, degrees
        public static bool Finds(float metres, float high) { return metres <= Reach && high >= Low; }
        // Which aircraft it takes: the nearest, but it doesn't swing back and forth between two.
        public static float Counts(float metres, bool same) { return same ? metres * Stays : metres; }
        // How far the dish leans back, degrees, by the guns' elevation.
        public static float Lean(float guns, bool broken) { return broken ? -Droops : guns * Tips; }
        // Where on the sight a shell and an aircraft that crosses at this speed meet: the lead in thousandths, as the shell's own speed has it.
        public static float Lead(float speed, float shell) { return shell <= 0f ? 0f : speed / shell * 1000f; }
        public static readonly float[] Rings = { 25f, 50f, 75f };    // the rings of its sight: how fast an aircraft crosses, m/s
    }

    internal sealed partial class VehicleSpec
    {
        public bool ThinTurret;                                    // a .50 goes through the turret too, all but its front
        public bool Radar; public P3 RadarAt;                      // the axis its dish tips about; from the ring, height from the ground
        public string LoaderName = "Loader";

        static VehicleZone[] ShilkaZones()
        {
            return new[]      // the boxes of shilka.py, in millimetres
            {
                Zone(VehiclePart.Driver, -740, -200, 620, 1540, 1650, 2420), Zone(VehiclePart.Gunner, -280, 260, 1020, 2300, -420, 230, true), Zone(VehiclePart.Commander, -1060, -540, 1020, 2330, -420, 260, true), Zone(VehiclePart.Loader, 560, 1080, 1020, 2300, -520, 160, true),
                Zone(VehiclePart.Engine, -420, 900, 520, 1480, -2260, -1080), Zone(VehiclePart.Engine, -900, 900, 480, 1060, -2880, -2290),      // the second is the gearbox
                Zone(VehiclePart.Fuel, -1080, -480, 520, 1480, -2260, -1100), Zone(VehiclePart.Ammo, -1260, -380, 1840, 2270, 420, 1300, true), Zone(VehiclePart.Ammo, 380, 1260, 1840, 2270, 420, 1300, true),
                Zone(VehiclePart.Gun, -300, 300, 1760, 2240, 560, 1380, true), Zone(VehiclePart.Radar, -500, 500, 2580, 3570, -1440, -930, true),
            };
        }
        static VehicleBox[] ShilkaBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; return new[]
            {
                Slope("front plate", 1.075f, .79f, 3.2f, 1.61f, 2.56f, .1f), Slope("low front", 1.1f, .4f, 2.79f, .79f, 3.2f, .1f),
                new VehicleBox("tub", h, -1.12f, 1.12f, .42f, 1.085f, -2.95f, 2.72f), new VehicleBox("hull box", h, -1.465f, 1.465f, 1.085f, 1.615f, -2.6f, 2.18f), new VehicleBox("hull front", h, -1.07f, 1.07f, 1.085f, 1.6f, 2.18f, 2.45f), new VehicleBox("back", h, -1.465f, 1.465f, 1.085f, 1.42f, -2.86f, -2.6f),
                new VehicleBox("front side L", h, -1.465f, -1.075f, 1.085f, 1.36f, 2.18f, 2.6f), new VehicleBox("front side R", h, 1.075f, 1.465f, 1.085f, 1.6f, 2.18f, 2.64f),
                new VehicleBox("track box L", h, -1.521f, -1.139f, .04f, 1.06f, -2.6f, 2.95f, true), new VehicleBox("track box R", h, 1.139f, 1.521f, .04f, 1.06f, -2.6f, 2.95f, true),      // shots only, as the tanks'
                new VehicleBox("ring", t, -1.25f, 1.25f, 1.63f, 1.772f, -1.25f, 1.25f), new VehicleBox("turret box", t, -1.38f, 1.38f, 1.772f, 2.37f, -1.72f, .31f), new VehicleBox("cheek L", t, -1.36f, -.3f, 1.772f, 2.38f, .31f, 1f), new VehicleBox("cheek R", t, .3f, 1.36f, 1.772f, 2.38f, .31f, 1f),
                new VehicleBox("turret front L", t, -1.08f, -.3f, 1.772f, 2.38f, 1f, 1.38f), new VehicleBox("turret front R", t, .3f, 1.08f, 1.772f, 2.38f, 1f, 1.38f), new VehicleBox("cupola", t, -1.1f, -.5f, 2.37f, 2.53f, -.97f, -.35f), new VehicleBox("radar box", t, -.5f, .5f, 2.58f, 3.57f, -1.63f, -1.12f, true),
                new VehicleBox("mantlet box", g, -.29f, .29f, -.2f, .2f, -.3f, .9f), new VehicleBox("barrel box", g, -.28f, .28f, -.2f, .24f, .9f, 2.27f, true),
            };
        }
        // Three men in the turret, the driver in front on the left, the engine behind beside the fuel, its belts in both cheeks of the turret. Nobody in the back: the game's driver is driver and gunner in one, as in all of ours with a gun.
        public static readonly VehicleSpec Shilka = new VehicleSpec
        {
            Id = "shilka", Name = "ZSU-23-4 SHILKA", Model = "shilka", GunName = "four 23 mm guns", Carrier = true, ThinSides = true, ThinTurret = true, Radar = true, LoaderName = "Radar operator", Health = 1600f, FireHurts = 50f, Crew = 4, Up = 85f, Down = 4f, TurnSpeed = 70f, FrontArmor = .3f, Recoil = .05f, RecoilTime = .08f, Push = 7f, TurnPush = 2.4f,
            MainGun = new VehicleGun { Name = "Four 23 mm guns", Blast = 26f, BlastRange = 5.5f, Soldiers = .5f, Fuse = 6f, Ends = 650f, AimFov = 40f, Muzzles = new[] { new P3(-.235f, -.15f, 2.29f), new P3(.13f, .16f, 1.99f), new P3(.235f, -.15f, 2.29f), new P3(-.13f, .16f, 1.99f) },
                Shots = new GunShots { Damage = 45f, Balance = 120f, Push = 120f, Speed = 970f, Full = 1000f, Far = 1001f, Least = 1f, Rpm = 1000f, Auto = true, Reach = 600f, Rounds = 200, Spare = -2, Reload = 8f, Hard = true } },
            Wheels = new[] { 2.028f, 1.161f, .436f, -.296f, -1.007f, -1.737f }, WheelY = .375f, WheelR = .335f, TrackX = 1.33f, TrackW = .382f, IdlerY = .645f, IdlerZ = 2.77f, IdlerR = .235f, SprocketY = .64f, SprocketZ = -2.4f, SprocketR = .275f, Pitch = .1309f, MuzzleZ = 3.19f,
            Hatch = new P3(-.47f, 1.575f, 2.638f), HatchOpens = new P3(-130f, 0f, 0f), Head = new P3(-.47f, 1.6f, 2.53f), Ring = new P3(0f, 1.615f, .19f), Trunnion = new P3(0f, 1.99f, .9f), Sight = new P3(.06f, 2.5f, .36f), RadarAt = new P3(0f, 3.072f, -1.38f),
            TurretY = 1.625f, TrackTop = .96f, TrackIn = 1.13f, Zones = ShilkaZones(), Boxes = ShilkaBoxes(), Wide = 3.125f, Long = 6.535f, Smoke = new P3(.4f, 1.7f, -1.9f), AmmoFire = new P3(0f, 2.35f, 1f), FuelFire = new P3(-.78f, 1.65f, -1.7f),
            Windows = new[] { new VehicleWindow(new P3(.07f, 1.47f, 2.741f), new P3(0f, -.14f, .99f)) }, WindowW = .24f, WindowH = .09f, GlassStays = true,
            Seats = new[] { new P3(-.47f, .64f, 1.95f) }, SeatTurn = new[] { 0f }, Floor = .43f, Ceiling = 1.57f,
        };
    }

    internal sealed partial class VehicleState
    {
        public bool Radar; float radarWorn;                        // true = broken
        string WearRadar(VehicleShot k, float now)
        {
            if (Radar) return null; Hurt = now; radarWorn += k == VehicleShot.Bullet ? 1f : k == VehicleShot.Heavy ? 4f : AntiAirRadar.Holds; if (radarWorn < AntiAirRadar.Holds) return null; radarWorn = 0f; return Break(VehiclePart.Radar, now);
        }
    }
}
