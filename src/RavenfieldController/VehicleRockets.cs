// A truck with a rocket launcher in place of its bed (Nick, 2 Jan 2027: the enemy's BM-21 Grad on our Ural, meant as something to blow up). Numbers, and where a rocket has to go; no Unity. Built by OwnCars.cs, lived in by OwnGrad.cs.
// What is different from a car with a turret: forty tubes instead of one barrel, a crew that fires only when the map asks for it, and a load that ends the truck in one large explosion.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        public P3[] Tubes;                                         // where each rocket leaves, from the launcher's axis while it lies flat, in the order they fire; null = it has none
        public bool Rockets { get { return Tubes != null; } }

        // ---------- the enemy's: the BM-21 Grad ----------
        // Shape after photos, measured with a camera fitted to one of them (bm21.py, in docs/vehicles/source/grad of the project files). The cab, engine, wheels and tanks are the Ural's.
        const float TubePitch = .151f, TubesMiddle = .39f, TubesFront = 2.62f;
        // Four rows of ten. The real one fires from the outside in, left and right in turn; so does this.
        static P3[] GradTubes()
        {
            var l = new List<P3>(); for (int c = 0; c < 5; c++) for (int r = 0; r < 4; r++) foreach (int side in new[] { -1, 1 }) l.Add(new P3(side * (4.5f - c) * TubePitch, TubesMiddle + (1.5f - r) * TubePitch, TubesFront)); return l.ToArray();
        }
        static VehicleZone[] GradZones()
        {
            var l = UralZones().Where(z => z.Part < VehiclePart.Passenger1).ToList(); var right = UralZones().First(z => z.Part == VehiclePart.Passenger1);
            l.Add(new VehicleZone(VehiclePart.Gunner, false, 0, 1, 0, 1, 0, 1) { X0 = right.X0, X1 = right.X1, Y0 = right.Y0, Y1 = right.Y1, Z0 = right.Z0, Z1 = right.Z1 });      // he works the launcher from the cab
            l.Add(Zone(VehiclePart.Ammo, -740, 740, 2100, 2680, -3500, -600, true)); return l.ToArray();      // while it lies flat; a hit on the launcher itself counts wherever it points
        }
        static VehicleBox[] GradBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; return UralBoxes().Where(b => !b.Name.StartsWith("bed") && !b.Name.StartsWith("cover") && b.Name != "tailgate" && b.Name != "headboard").Concat(new[]
            {
                new VehicleBox("deck", h, -1.215f, 1.215f, 1.288f, 1.317f, -1.08f, .05f, thin: 1), new VehicleBox("deck side L", h, -1.215f, -.44f, 1.288f, 1.317f, .05f, .43f, thin: 1), new VehicleBox("cabinet L", h, -1f, -.44f, 1.317f, 1.66f, -.42f, .07f, thin: 1), new VehicleBox("cabinet R", h, .48f, .98f, 1.317f, 1.58f, -.42f, .02f, thin: 1), new VehicleBox("long box", h, -.985f, .985f, 1.317f, 1.72f, -.96f, -.45f, thin: 1),
                new VehicleBox("sheet", h, -1.215f, 1.215f, 1.49f, 1.52f, -2.66f, -.985f, thin: 2), new VehicleBox("sheet back L", h, -1.215f, -.52f, 1.38f, 1.42f, -3.17f, -2.63f, tilt: -16f, thin: 2), new VehicleBox("sheet back R", h, .52f, 1.215f, 1.38f, 1.42f, -3.17f, -2.63f, tilt: -16f, thin: 2), new VehicleBox("sheet low L", h, -1.215f, -.52f, 1.06f, 1.1f, -3.66f, -3.04f, tilt: -47f, thin: 2), new VehicleBox("sheet low R", h, .52f, 1.215f, 1.06f, 1.1f, -3.66f, -3.04f, tilt: -47f, thin: 2),
                new VehicleBox("rear step", h, -.54f, .54f, 1f, 1.35f, -3.985f, -3.12f, thin: 1), new VehicleBox("ring", h, -.68f, .68f, 1.35f, 1.6f, -2.8f, -1.43f, thin: 1),
                new VehicleBox("mount box", t, -.75f, .75f, 1.606f, 1.93f, -.42f, 1f, thin: 1), new VehicleBox("mount plate L", t, -.834f, -.806f, 1.61f, 2.1f, -1.14f, .15f, thin: 1), new VehicleBox("mount plate R", t, .806f, .834f, 1.61f, 2.1f, -1.14f, .15f, thin: 1), new VehicleBox("mount back", t, -.7f, .7f, 1.606f, 1.93f, -1.1f, -.85f, thin: 1), new VehicleBox("mount sight", t, -1.07f, -.93f, 1.55f, 1.93f, -1.86f, -1.7f, true),
                new VehicleBox("launcher box", g, -.785f, .785f, .14f, .7f, -.38f, 1.83f, thin: 1), new VehicleBox("launcher front", g, -.745f, .745f, .1f, .68f, 1.83f, 2.62f, thin: 1), new VehicleBox("cradle box", g, -.8f, .8f, -.22f, .1f, -.06f, 1.3f, thin: 1),
            }).ToArray();
        }
        public static readonly VehicleSpec Grad = new VehicleSpec
        {
            Id = "grad", Name = "BM-21 GRAD", Model = "grad", GunName = "122 mm rockets", Car = true, Under = .734f, Health = 1500f, FireHurts = 60f, Crew = 2, Pull = .7f, Turning = .8f,
            WheelX = 1f, WheelY = .63f, Axles = new[] { 2.112f, -1.413f, -2.813f }, Carry = new[] { 1.5f, .75f, .75f }, WheelR = .63f, HubR = .225f, Panes = 3, Windows = new VehicleWindow[0], TopKmh = 75f, Steering = new P3(-.56f, 2f, 1.29f), SteerRim = .235f, SteerTilt = 40f,
            Seats = new[] { new P3(-.56f, 1.51f, .93f) }, RoofGunner = new P3(.56f, 1.51f, .93f), Below = true,
            Ring = new P3(0f, 1.6f, -2.113f), Trunnion = new P3(0f, 2f, -3.13f), MuzzleZ = -.51f, Sight = new P3(-.98f, 2.5f, -1.4f), Up = 55f, Down = 0f, TurnSpeed = 15f, Aside = 100f, Tubes = GradTubes(),
            MainGun = new VehicleGun { Name = "122 mm rockets", Blast = 170f, BlastRange = 8f, AimFov = 30f, Shots = new GunShots { Damage = 400f, Balance = 400f, Push = 600f, Speed = 160f, Full = 9000f, Far = 9000f, Least = 1f, Rpm = 120f, Auto = true, Reach = 2000f, Rounds = 40, Spare = -2, Reload = 60f } },
            TurretY = 1.55f, Zones = GradZones(), Boxes = GradBoxes(), Wide = 2.5f, Long = 7.37f, Smoke = new P3(0f, 1.95f, 2.5f), AmmoFire = new P3(0f, 2.3f, -2.1f),
        };
    }

    // Where its rockets have to go to come down on a place, and what they and the load on the truck do.
    internal static class GradModel
    {
        public const float Nearest = 200f, Farthest = 2400f;       // closer than that it can't drop them
        public const float Between = .45f;                         // seconds from one rocket to the next
        public const float KillsTo = 6f, HurtsTo = 13f;            // soldiers around where one lands
        public const float Load = 900f, LoadRange = 15f, LoadEach = .5f;      // the explosion of the truck's own rockets: damage and reach with all forty in it; with a single one left half of that
        public const float OverCab = 14f;                          // it has to point this far up to fire over the cab, degrees
        public const float SetsOff = 2.5f;                         // an explosion this close to the launcher sets its rockets off, metres
        public const float Enough = 100f;                          // if this much damage arrives there
        public const float Flies = 45f;                            // how long a rocket stays in the air at most, seconds
        public const float Refill = 90f;                           // how long its crew needs to load all forty again, seconds
        public static readonly float[] Angles = { 50f, 54f, 46f, 42f };      // the first that clears the hills

        // How fast a rocket has to leave at this angle to land `away` metres from here and `up` metres higher; false = no speed does it.
        public static bool Throws(float away, float up, float angle, float gravity, out float speed, out float seconds)
        {
            double a = angle * Math.PI / 180.0, rise = away * Math.Tan(a) - up; speed = seconds = 0f; if (away <= 0f || rise <= 0.0) return false;
            double c = Math.Cos(a), v = Math.Sqrt(gravity * away * away / (2.0 * c * c * rise)); speed = (float)v; seconds = (float)(away / (v * c)); return true;
        }
        // How high it is over the launcher after that much of the way, 0 to 1.
        public static float Height(float away, float up, float angle, float part) { double rise = away * Math.Tan(angle * Math.PI / 180.0); return (float)(rise * part - (rise - up) * part * part); }
        // Which tubes still hold a rocket: `next` fires next, `left` of them are in.
        public static bool[] Full(int tubes, int next, int left) { var on = new bool[tubes]; for (int i = 0; i < Math.Min(left, tubes); i++) on[(next + i) % tubes] = true; return on; }
        public static float LoadShare(int left, int tubes) { return left <= 0 ? 0f : LoadEach + (1f - LoadEach) * left / tubes; }
    }
}
