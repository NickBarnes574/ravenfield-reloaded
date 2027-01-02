// Motorcycles (Nick, 2 Jan 2027: "a military dirt bike ... add ons could be like a side car with a machine gun"): your side's Christini AWD 450 in olive green. They count as cars whose wheels are Wheel0 (front), Wheel1 (rear) and Wheel2 (a sidecar's).
// Numbers and rules only, no Unity; the riding is in RidingModel.cs, the vehicle in OwnBikes.cs. Same space as the cars: metres, zero on the ground midway between the two wheels, on the bike's own middle line also with a sidecar.
// Measures: dirtbike.py and dirtbike.json, in docs/vehicles/source/dirtbike of the project files. All numbers of damage and speed are our choices.
using System;

namespace RavenfieldController
{
    // What a motorcycle has for itself. Everything a second one needs is here: its frame, the places on it, and a sidecar on either side.
    internal sealed class BikeSpec
    {
        public P3[] At; public float[] R, HubR;      // its wheels' middles and how big they are, whole and bare: front, rear, and the sidecar's
        public P3 Peg, PegRear;                      // the right foot of the driver and of whoever sits behind, sole on the peg
        public int Side; public float SideX;         // a sidecar on a fixed frame: -1 on the left, +1 on the right, its wheel that far out; 0 = none
        public string[] Pieces = new string[0]; public string FarSide;      // more of the model that is always there, and the sidecar from far away
        public string Third = "";                    // before the names of the sidecar's wheel and hub: "+" = they are the kit's
        public P3 GunnerFeet; public float Follows = .4f, Twists = .3f, Sways = .5f;      // the right foot of the man at the sidecar's gun, and how much of his gun's turn he takes along in his seat, in his back, and leans over to where its grips swing (the gun is VehicleSpec.RoofGunMount, its axis Ring and RoofGun, his seat RoofGunner)
        public float FallHurts = 1f;                 // a fall's damage to whoever sits on it, as a share
        public string Wheel(int i, bool bare = false) { return (i == 2 ? Third : "") + (bare ? "hub" : "wheel") + "FRS"[i]; }
        public BikeSpec Copy() { return (BikeSpec)MemberwiseClone(); }
        public bool Leans { get { return Side == 0; } }      // on two wheels it leans and can fall; with a sidecar it does neither, whoever drives
        // Where the game's four springs stand, to the side: close together under a bike alone, which OwnBike keeps upright; with a sidecar one pair under the bike and the other under its wheel.
        public float SpringAt(bool left) { if (Leans) return left ? -.17f : .17f; bool under = left == (Side > 0); return under ? -.12f * Side : Side * (SideX - .05f); }
        public float Middle { get { return (SpringAt(true) + SpringAt(false)) / 2f; } }

        public const float Lies = 72f, Sinks = .06f, Stands = -9f;      // degrees over once it lies there, its peg in the ground, and how high that leaves it; degrees on its stand
        // How low the lowest of its solid boxes comes when it leans that far, in metres over the ground.
        public static float Lowest(VehicleSpec s, float lean) { double a = Math.Abs(lean) * Math.PI / 180; float low = 9f; foreach (var b in s.Boxes) if (!b.Pass) low = Math.Min(low, (float)(b.Y0 * Math.Cos(a) - Math.Max(Math.Abs(b.X0), Math.Abs(b.X1)) * Math.Sin(a))); return low; }
    }

    internal sealed partial class VehicleSpec
    {
        public BikeSpec Bike;

        static VehicleZone[] ChristiniZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -135, 135, 380, 860, -215, 140), Zone(VehiclePart.Fuel, -112, 112, 900, 1130, -130, 250), Zone(VehiclePart.Driver, -230, 230, 950, 1920, -420, -20), Zone(VehiclePart.Passenger1, -230, 230, 960, 1930, -840, -430),
                Zone(VehiclePart.Wheel0, -60, 60, 0, 700, 389, 1089), Zone(VehiclePart.Wheel1, -60, 60, 0, 664, -1071, -407),
            };
        }
        static VehicleBox[] ChristiniBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("frame", h, -.1f, .1f, .38f, .95f, -.35f, .26f, thin: 2), new VehicleBox("tank", h, -.13f, .13f, .9f, 1.1f, -.13f, .28f, thin: 2), new VehicleBox("seat", h, -.1f, .1f, .8f, .94f, -.82f, -.13f, thin: 2),
                new VehicleBox("fork", h, -.12f, .12f, .55f, 1.15f, .28f, .6f, thin: 2), new VehicleBox("front", h, -.05f, .05f, .2f, .72f, .42f, 1.07f, thin: 2), new VehicleBox("rear", h, -.05f, .05f, .2f, .66f, -1.05f, -.42f, thin: 2),
                new VehicleBox("engine box", h, -.13f, .13f, .4f, .84f, -.2f, .13f, true), new VehicleBox("wheel box0", h, -.055f, .055f, .02f, .68f, .41f, 1.07f, true), new VehicleBox("wheel box1", h, -.055f, .055f, .02f, .64f, -1.05f, -.43f, true),
            };
        }
        static VehicleSpec Christini()
        {
            return new VehicleSpec
            {
                Id = "dirtbike", Name = "CHRISTINI AWD 450", Model = "dirtbike", Car = true, Under = .85f, Health = 450f, FireHurts = 30f, Crew = 2, Pull = 1.05f, TopKmh = 115f,
                WheelX = .17f, WheelY = .34f, Axles = new[] { .739f }, WheelR = .34f, HubR = .27f, Tires = 5f, Motor = 8f, Tank = 7f, Windows = new VehicleWindow[0],
                Bars = new P3(0f, 1.1462f, .2654f), BarsTilt = 30.74f, Grip = new P3(.345f, .1238f, -.1304f), SkiTurn = 30f, Seats = new[] { new P3(0f, .955f, -.235f), new P3(0f, .965f, -.6f) }, Eyes = new P3(0f, .69f, -.13f),
                Ring = new P3(0f, 1.4f, 0f), TurretY = 2f, Zones = ChristiniZones(), Boxes = ChristiniBoxes(), Wide = .8f, Long = 2.2f, Smoke = new P3(0f, .8f, 0f), AmmoFire = new P3(0f, 1f, .05f),
                Bike = new BikeSpec { At = new[] { new P3(0f, .35f, .739f), new P3(0f, .332f, -.739f) }, R = new[] { .35f, .332f }, HubR = new[] { .284f, .266f }, Peg = new P3(.2f, .345f, -.215f), PegRear = new P3(.2f, .41f, -.5f), Pieces = new[] { "muffler" } },
            };
        }
        public static readonly VehicleSpec DirtBike = Christini();
    }

    internal sealed partial class VehicleState
    {
        // Without its front or rear wheel it stays where it is; without the sidecar's it drags itself on.
        float BikePace { get { return Wheel[0] || Wheel[1] ? 0f : Wheel.Length > 2 && Wheel[2] ? .35f : 1f; } }
        float BikeDrags { get { return Wheel[0] || Wheel[1] ? 3f : Wheel.Length > 2 && Wheel[2] ? .8f : .3f; } }
        static string BikeWheel(int i) { return i == 0 ? "Front wheel" : i == 1 ? "Rear wheel" : "Sidecar wheel"; }
    }
}
