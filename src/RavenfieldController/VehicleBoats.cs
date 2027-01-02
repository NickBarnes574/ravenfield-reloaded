// The enemy's patrol boat (Nick, 2 Jan 2027: "come up with weapons and vehicles to fill out the rest of the list"): the BL-680 in place of the game's boat, so also the two at Mountain Base's lake dock, one of the ways out.
// An open boat with a stiff hull and a collar of five air chambers. It counts as a car whose "wheels" are those chambers: each goes flat by itself, and then the boat lies lower there and is slower, but it never stops for it.
// Numbers and rules only, no Unity. Same space as the cars, except that the zero is the lowest point of its keel, in the middle of its length. Measures: bl680.py, in docs/vehicles/source of the project files. All numbers of damage and speed are our choices.
using System;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        public int Chambers; public P3[] ChamberAt, ChamberSize;      // the collar's air chambers, in the order of Wheel0...: left front, left rear, right front, right rear, bow. Their middles and sizes as the drawing on screen has them
        public bool Boat { get { return Chambers > 0; } }
        public int WheelCount { get { return !Car ? 0 : Bike != null ? Bike.At.Length : Boat ? Chambers : Tracked ? Tracks.Length : Axles.Length * 2; } }
        public float Waterline;                                       // how high the water stands on it when it floats. Push (VehicleCarriers.cs): how hard its screw pushes, m/s2
        public float FloatX, FloatZ, Sags;                            // the four points that carry it, from its middle; how much lower a corner lies without its chamber
        public const float GameFloats = .49f;                         // how deep the game's boat has those points under water when it lies still: 9.81 of 20, over one meter

        // How much higher the point that carries a corner sits, for the chambers it has lost: the boat sinks until that point is as deep as before. corner: 0 left front, 1 left rear, 2 right front, 3 right rear. The bow's chamber is shared by the front two.
        public float Sunk(bool[] flat, int corner) { return Jets ? 0f : (flat[corner] ? Sags : 0f) + (corner % 2 == 0 && flat[4] ? Sags / 2f : 0f); }

        static VehicleZone[] Bl680Zones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -230, 230, 490, 880, -2960, -1900), Zone(VehiclePart.Fuel, -300, 300, 200, 450, -1000, 0), Zone(VehiclePart.Gunner, -240, 240, 480, 2250, 1130, 1490, true),
                Zone(VehiclePart.Driver, -520, -60, 1000, 1930, -700, -150), Zone(VehiclePart.Passenger1, 60, 520, 1000, 1930, -700, -150),
                Zone(VehiclePart.Passenger2, -500, -20, 945, 1880, -1640, -1140), Zone(VehiclePart.Passenger3, 20, 500, 945, 1880, -1730, -1230), Zone(VehiclePart.Passenger4, -500, -20, 945, 1880, -2240, -1740), Zone(VehiclePart.Passenger5, 20, 500, 945, 1880, -2360, -1860), Zone(VehiclePart.Passenger6, -500, -20, 945, 1880, -2840, -2340),
                Zone(VehiclePart.Wheel0, -1245, -740, 550, 1095, 300, 1400), Zone(VehiclePart.Wheel0, -1190, -640, 600, 1140, 1400, 1980), Zone(VehiclePart.Wheel1, -1245, -750, 550, 1055, -3100, 300),
                Zone(VehiclePart.Wheel2, 740, 1245, 550, 1095, 300, 1400), Zone(VehiclePart.Wheel2, 640, 1190, 600, 1140, 1400, 1980), Zone(VehiclePart.Wheel3, 750, 1245, 550, 1055, -3100, 300),
                Zone(VehiclePart.Wheel4, -1100, -560, 650, 1190, 1980, 2450), Zone(VehiclePart.Wheel4, 560, 1100, 650, 1190, 1980, 2450), Zone(VehiclePart.Wheel4, -900, -300, 700, 1250, 2450, 2870), Zone(VehiclePart.Wheel4, 300, 900, 700, 1250, 2450, 2870), Zone(VehiclePart.Wheel4, -560, 560, 760, 1266, 2870, 3370),
            };
        }
        // Plastic, thin metal and air: no bullet stops before the engine.
        static VehicleBox[] Bl680Boxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("keel", h, -.35f, .35f, .06f, .3f, -3f, 1.7f, thin: 2), new VehicleBox("bottom", h, -.9f, .9f, .3f, .48f, -3f, 1.1f, thin: 2), new VehicleBox("bottom front", h, -.6f, .6f, .3f, .48f, 1.1f, 2f, thin: 2), new VehicleBox("stem", h, -.34f, .34f, .5f, .92f, 2f, 2.9f, thin: 2),
                new VehicleBox("transom", h, -.93f, .93f, .48f, .87f, -3.05f, -2.96f, thin: 2), new VehicleBox("locker", h, -.6f, .6f, .48f, .945f, 2.04f, 2.8f, thin: 2), new VehicleBox("lid", h, -.385f, .385f, .48f, .9f, -2.86f, -1.13f, thin: 2),
                new VehicleBox("seat box", h, -.5f, .5f, .48f, .93f, -.69f, -.26f, thin: 2), new VehicleBox("seat backs", h, -.49f, .49f, .95f, 1.42f, -.8f, -.74f, thin: 2), new VehicleBox("console", h, -.51f, .51f, .48f, 1.55f, .23f, .8f, thin: 2), new VehicleBox("post", h, -.07f, .07f, .48f, 1.42f, 1.75f, 1.89f, thin: 1),
                new VehicleBox("collar L", h, -1.24f, -.77f, .56f, 1.05f, -3.3f, 1.4f, thin: 2), new VehicleBox("collar R", h, .77f, 1.24f, .56f, 1.05f, -3.3f, 1.4f, thin: 2), new VehicleBox("collar front L", h, -1.17f, -.66f, .62f, 1.12f, 1.4f, 2.1f, thin: 2), new VehicleBox("collar front R", h, .66f, 1.17f, .62f, 1.12f, 1.4f, 2.1f, thin: 2),
                new VehicleBox("collar bow L", h, -.98f, -.5f, .68f, 1.19f, 2.1f, 2.6f, thin: 2), new VehicleBox("collar bow R", h, .5f, .98f, .68f, 1.19f, 2.1f, 2.6f, thin: 2), new VehicleBox("collar bow", h, -.72f, .72f, .75f, 1.25f, 2.6f, 3.1f, thin: 2), new VehicleBox("nose", h, -.45f, .45f, .77f, 1.26f, 3.1f, 3.36f, thin: 2),
                new VehicleBox("engine box", h, -.21f, .21f, .5f, .82f, -2.75f, -1.95f, true), new VehicleBox("glass0", h, -.455f, .455f, 1.572f, 2.18f, .735f, .765f, true, 0f, 2),
            };
        }
        public static readonly VehicleSpec Bl680 = new VehicleSpec
        {
            Id = "bl680", Name = "BL-680", Model = "bl680", Car = true, Chambers = 5, Under = .41f, Waterline = .36f, Health = 900f, FireHurts = 40f, Crew = 8,
            TopKmh = 46f, Push = 3.5f, FloatX = .95f, FloatZ = 2.3f, Sags = .2f, Tires = 8f, Panes = 1, Windows = new VehicleWindow[0], Steering = new P3(-.29f, 1.37f, .13f), SteerRim = .185f, SteerTilt = 32f, Floor = .48f,
            // Driver and mate beside each other, then back to back on the engine's lid: left, right, left, right, left.
            Seats = new[] { new P3(-.29f, 1.01f, -.47f), new P3(.29f, 1.01f, -.47f), new P3(-.235f, .955f, -1.39f), new P3(.235f, .955f, -1.48f), new P3(-.235f, .955f, -1.99f), new P3(.235f, .955f, -2.11f), new P3(-.235f, .955f, -2.59f) }, SeatTurn = new[] { 0f, 0f, -90f, 90f, -90f, 90f, -90f },
            // The gun on its post in the bow. It turns as far as he can walk round it between console and locker.
            Ring = new P3(0f, 1.43f, 1.82f), RoofGun = new P3(0f, 1.73f, 2.07f), RoofGunner = new P3(0f, .48f, 1.31f), RoofGunMount = "pkb", Aside = 110f, GunUp = 45f, GunDown = 15f, EyeUp = .1f, TurretY = 2f,
            ChamberAt = new[] { new P3(-1f, .8f, 1.14f), new P3(-1f, .8f, -1.45f), new P3(1f, .8f, 1.14f), new P3(1f, .8f, -1.45f), new P3(0f, 1f, 2.95f) }, ChamberSize = new[] { new P3(.46f, .5f, 1.55f), new P3(.46f, .5f, 3.4f), new P3(.46f, .5f, 1.55f), new P3(.46f, .5f, 3.4f), new P3(1.6f, .5f, .7f) },
            Zones = Bl680Zones(), Boxes = Bl680Boxes(), Wide = 2.5f, Long = 6.84f, Smoke = new P3(0f, 1f, -2.3f), AmmoFire = new P3(0f, .9f, -.9f),
        };
    }

    internal sealed partial class VehicleState
    {
        static readonly string[] chamber = { "Left front", "Left rear", "Right front", "Right rear", "Bow" };
        // What is left of its speed and its steering: a flat chamber drags through the water.
        float BoatPace { get { return Spec.Jets ? 1f - .5f * WheelsOff : 1f - .14f * WheelsOff; } }      // of two jets one pushes half as hard
        float BoatSteers { get { return Spec.Jets ? WheelsOff == 0 ? 1f : WheelsOff == 1 ? .6f : 0f : 1f - .1f * WheelsOff; } }
        // To which side it pulls: the left chambers' drag turns it left (negative), and so does the right jet when it pushes alone.
        public float Pulls { get { return Spec.Jets ? WheelsOff == 1 ? Wheel[0] ? -1f : 1f : 0f : (Wheel[2] ? 1f : 0f) + (Wheel[3] ? 1f : 0f) - (Wheel[0] ? 1f : 0f) - (Wheel[1] ? 1f : 0f); } }
    }
}
