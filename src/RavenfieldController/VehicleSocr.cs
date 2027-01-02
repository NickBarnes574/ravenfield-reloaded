// Your side's river boat (Nick, 2 Jan 2027: "Let's actually do all thirteen", number 9): the SOC-R, the fast aluminum boat of the US Navy's river crews. At Mountain Base it lies at the lake's east shore below the landing zone, and it takes the game's small boat's place on your side.
// A boat with two waterjets in place of a collar: they are its two "wheels". One shot up leaves half its push and pulls it to that side, without both it lies there. Five guns: the M2 in the stern is the "roof gun", looking back; two miniguns in the bow and two M240s amidships are SideGuns.
// Numbers and rules only, no Unity. Same space as the BL-680 (VehicleBoats.cs): zero at the lowest point of the keel, in the middle of its length. Measures: socr.py, in docs/vehicles/source of the project files. Damage and speed are our choices; 40 knots, its size and crew are the real one's.
using System;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        public bool Jets;                                             // its "chambers" are waterjets
        public HeliGun[] SideGuns = new HeliGun[0];                   // guns beside the first one, each with its own gunner who stands behind it and turns with it. Mount: the piece that only turns
        public float RoofTurn;                                        // which way the gun of the second seat looks when it looks ahead: 180 = over the stern. Ring, RoofGun, RoofGunner, the gunner's zone and the boxes on it are given as if it looked over the bow
        public float[] Reach;                                         // a boat: from where to where (z) each place takes up its side, for who wants to get in: two for each of Seats
        public float Heft = 900f, PlaneFront = 2.2f, PlaneRear = -1.6f, PlaneLift = .5f, PlaneFrom = 5f, PlaneFromRear = 8f;      // a boat: where the two points lie that lift it when it is fast, how hard as a share of the game's, and from how many m/s on

        // Where something lies that belongs to a side gun: right, up and ahead of the axis it turns and tips about, as it points at rest.
        public static P3 AtGun(HeliGun g, float x, float y, float z) { return AtGun(g, x, y, z, 0f); }
        public static P3 AtGun(HeliGun g, float x, float y, float z, float yaw) { double a = (g.Turn + yaw) * Math.PI / 180; float c = (float)Math.Cos(a), n = (float)Math.Sin(a); return new P3(g.At.X + x * c + z * n, g.At.Y + y, g.At.Z - x * n + z * c); }

        const float SocrDeck = .68f, SocrAxis = 1.88f, SocrBack = .72f;      // its floor, the guns' axis, how far behind that the gunner stands
        static HeliGun SocrGun(VehiclePart who, bool mini, float x, float z, float turn)
        {
            var g = new HeliGun { Who = who, Name = mini ? "M134 MINIGUN" : "M240", Piece = mini ? "mini" : "m240", Mount = mini ? "minimount" : "m240mount", At = new P3(x, SocrAxis, z), Turn = turn, Muzzle = mini ? .74f : .75f, Cooldown = mini ? 0f : .08f, Aside = mini ? 54f : 65f, Up = 40f, Down = 22f, SightY = mini ? .42f : .39f, SightZ = -.47f, GripX = mini ? .078f : .065f };
            g.Eye = AtGun(g, 0f, g.SightY, -.62f); return g;      // through its ring sight, over its shield, which hides only the water close by
        }
        static readonly HeliGun[] socrGuns = { SocrGun(VehiclePart.Passenger1, true, -1.385f, 2.25f, -75f), SocrGun(VehiclePart.Passenger2, true, 1.385f, 2.25f, 75f), SocrGun(VehiclePart.Passenger3, false, -1.385f, -.95f, -90f), SocrGun(VehiclePart.Passenger4, false, 1.385f, -.95f, 90f) };
        static P3 SocrStands(int i) { var p = AtGun(socrGuns[i], 0f, 0f, -SocrBack); return new P3(p.X, SocrDeck + .005f, p.Z); }
        static VehicleZone[] SocrZones()
        {
            var z = new System.Collections.Generic.List<VehicleZone>
            {
                Zone(VehiclePart.Engine, -1150, 1150, 350, 1000, -3200, -1950), Zone(VehiclePart.Fuel, -800, 800, 220, 580, -1700, -300),
                Zone(VehiclePart.Wheel0, -830, -290, 300, 860, -5250, -4250), Zone(VehiclePart.Wheel1, 290, 830, 300, 860, -5250, -4250),
                Zone(VehiclePart.Gunner, -260, 260, 760, 2550, -4970, -4470, true), Zone(VehiclePart.Driver, 20, 490, 1200, 2250, -340, 130), Zone(VehiclePart.Passenger5, -490, -20, 1200, 2250, -340, 130),
                Zone(VehiclePart.Passenger6, -660, -180, 1056, 2000, -1930, -1450), Zone(VehiclePart.Passenger7, 180, 660, 1056, 2000, -1930, -1450), Zone(VehiclePart.Passenger8, -570, -90, 1078, 2000, 3170, 3650), Zone(VehiclePart.Passenger9, 90, 570, 1078, 2000, 3170, 3650),
            };
            for (int i = 0; i < 4; i++) { var p = SocrStands(i); int x = (int)(p.X * 1000f), q = (int)(p.Z * 1000f); z.Add(Zone(VehiclePart.Passenger1 + i, x - 260, x + 260, 680, 2460, q - 260, q + 260)); } return z.ToArray();
        }
        // Aluminum lets everything through, except where the real one has armor: round the engines, the helm and on the guns. That stops a rifle, not a .50.
        static VehicleBox[] SocrBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Side; return new[]
            {
                new VehicleBox("keel", h, -.45f, .45f, .06f, .3f, -4.15f, 2.6f, thin: 2), new VehicleBox("bottom", h, -1.38f, 1.38f, .3f, .66f, -1.85f, 1.7f, thin: 2), new VehicleBox("bottom stern", h, -1.38f, 1.38f, .3f, .74f, -4.15f, -3.3f, thin: 2), new VehicleBox("bottom engines", h, -1.38f, 1.38f, .3f, .36f, -3.3f, -1.85f, thin: 1), new VehicleBox("bottom bow", h, -.95f, .95f, .4f, .67f, 1.7f, 3f, thin: 2), new VehicleBox("bottom nose", h, -.6f, .6f, .5f, .7f, 3f, 3.9f, thin: 2),
                new VehicleBox("side rear L", h, -1.48f, -1.29f, .4f, 1.42f, -4.15f, -3.3f, thin: 2), new VehicleBox("side rear R", h, 1.29f, 1.48f, .4f, 1.42f, -4.15f, -3.3f, thin: 2), new VehicleBox("side engines L", h, -1.48f, -1.29f, .36f, 1.42f, -3.3f, -1.85f, thin: 1), new VehicleBox("side engines R", h, 1.29f, 1.48f, .36f, 1.42f, -3.3f, -1.85f, thin: 1),
                new VehicleBox("side L", h, -1.48f, -1.29f, .4f, 1.44f, -1.85f, 2.3f, thin: 2), new VehicleBox("side R", h, 1.29f, 1.48f, .4f, 1.44f, -1.85f, 2.3f, thin: 2), new VehicleBox("side bow L", h, -1.45f, -1.12f, .95f, 1.46f, 2.3f, 3.4f, thin: 2), new VehicleBox("side bow R", h, 1.12f, 1.45f, .95f, 1.46f, 2.3f, 3.4f, thin: 2),
                new VehicleBox("foredeck", h, -1.2f, 1.2f, 1.15f, 1.5f, 3.62f, 4.3f, thin: 2), new VehicleBox("nose", h, -.85f, .85f, 1.3f, 1.51f, 4.3f, 4.85f, thin: 2), new VehicleBox("stem", h, -.5f, .5f, .7f, 1.3f, 3.62f, 4.4f, thin: 2),
                new VehicleBox("engine wall rear", h, -1.29f, 1.29f, .36f, 1.1f, -3.3f, -3.25f, thin: 1), new VehicleBox("engine wall front", h, -1.29f, 1.29f, .36f, 1.1f, -1.9f, -1.85f, thin: 1), new VehicleBox("engine lid", h, -1.29f, 1.29f, 1.08f, 1.12f, -3.25f, -1.9f, thin: 1), new VehicleBox("engine plate L", h, -1.31f, -1.29f, 1.42f, 1.665f, -4.06f, -2.3f, thin: 1), new VehicleBox("engine plate R", h, 1.29f, 1.31f, 1.42f, 1.665f, -4.06f, -2.3f, thin: 1),
                new VehicleBox("transom", h, -1.3f, 1.3f, .74f, 1.4f, -4.15f, -4.11f, thin: 2), new VehicleBox("platform", h, -1.33f, 1.33f, .87f, 1.04f, -4.99f, -4.15f, thin: 2), new VehicleBox("m2 post", h, -.13f, .13f, .76f, 1.69f, -4.15f, -3.97f, thin: 1),
                new VehicleBox("helm front", h, -.52f, .52f, .68f, 2f, .924f, .96f, thin: 1), new VehicleBox("helm L", h, -.53f, -.51f, .68f, 1.9f, -.33f, .924f, thin: 1), new VehicleBox("helm R", h, .51f, .53f, .68f, 1.9f, -.33f, .924f, thin: 1), new VehicleBox("desk", h, -.5f, .5f, .68f, 1.62f, .46f, .92f, thin: 2),
                new VehicleBox("pipe L", h, -.38f, -.26f, .68f, 2.75f, -.53f, -.41f, thin: 1), new VehicleBox("pipe R", h, .26f, .38f, .68f, 2.75f, -.53f, -.41f, thin: 1), new VehicleBox("radar", h, -.33f, .33f, 2.75f, 3.4f, -.77f, -.11f, thin: 2),
                new VehicleBox("bench bow", h, -.6f, .6f, .68f, 1.07f, 3.27f, 3.62f, thin: 2), new VehicleBox("bench", h, -1f, 1f, .68f, 1.05f, -1.85f, -1.55f, thin: 2),
                new VehicleBox("engine box", h, -1.15f, 1.15f, .37f, 1f, -3.2f, -1.95f, true),
                new VehicleBox("jet L", h, -.83f, -.29f, .3f, .86f, -5.25f, -4.2f, true, 0f, 2), new VehicleBox("jet R", h, .29f, .83f, .3f, .86f, -5.25f, -4.2f, true, 0f, 2),
                new VehicleBox("m2 shield L", t, -.51f, -.15f, 1.475f, 2.03f, .38f, .4f, true, 0f, 1), new VehicleBox("m2 shield R", t, .15f, .51f, 1.475f, 2.03f, .38f, .4f, true, 0f, 1),
                new VehicleBox("gun shield L", g, -.45f, -.1f, -.425f, .23f, .2f, .25f, true, 0f, 1), new VehicleBox("gun shield R", g, .1f, .45f, -.425f, .23f, .2f, .25f, true, 0f, 1),
            };
        }
        public static readonly VehicleSpec Socr = new VehicleSpec
        {
            Id = "socr", Name = "SOC-R", Model = "socr", Car = true, Chambers = 2, Jets = true, Under = .61f, Waterline = .56f, Health = 1800f, FireHurts = 60f, Crew = 11, Heft = 4000f,
            TopKmh = 74f, Push = 6f, FloatX = 1.15f, FloatZ = 3.3f, PlaneFront = 3f, PlaneRear = -2.4f, PlaneLift = .3f, Tires = 24f, Motor = 32f, Windows = new VehicleWindow[0], Steering = new P3(.235f, 1.64f, .47f), SteerRim = .185f, SteerTilt = 38f, Floor = SocrDeck,
            // The helmsman, the four at the side guns, the one beside him, two on the bench before the engines, two at the foredeck who look back.
            Seats = new[] { new P3(.25f, 1.31f, -.12f), SocrStands(0), SocrStands(1), SocrStands(2), SocrStands(3), new P3(-.25f, 1.31f, -.12f), new P3(-.42f, 1.056f, -1.7f), new P3(.42f, 1.056f, -1.7f), new P3(-.33f, 1.078f, 3.42f), new P3(.33f, 1.078f, 3.42f) },
            SeatTurn = new[] { 0f, -75f, 75f, -90f, 90f, 0f, 0f, 0f, 180f, 180f }, Reach = new[] { -.4f, 1.5f, 1.5f, 2.6f, 1.5f, 2.6f, -1.5f, -.4f, -1.5f, -.4f, -.4f, 1.5f, -2.7f, -1.5f, -2.7f, -1.5f, 2.6f, 5.1f, 2.6f, 5.1f },
            SideGuns = socrGuns, RoofTurn = 180f, Ring = new P3(0f, 1.711f, -4.06f), RoofGun = new P3(0f, 2.065f, -4f), RoofGunner = new P3(0f, .76f, -4.72f), RoofGunMount = "m2", Aside = 90f, GunUp = 45f, GunDown = 18f, EyeUp = .22f, TurretY = 2.3f,
            ChamberAt = new[] { new P3(-.56f, .56f, -4.75f), new P3(.56f, .56f, -4.75f) }, ChamberSize = new[] { new P3(.6f, .5f, 1f), new P3(.6f, .5f, 1f) },
            Zones = SocrZones(), Boxes = SocrBoxes(), Wide = 2.97f, Long = 10.3f, Smoke = new P3(0f, 1.2f, -2.6f), AmmoFire = new P3(0f, .9f, -1.2f),
        };
    }

    internal sealed partial class VehicleState
    {
        static readonly string[] jet = { "Left", "Right" };
    }
}
