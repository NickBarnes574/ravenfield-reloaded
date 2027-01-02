// Damage by part for our own vehicles (Nick, 1 Jan 2027: "blowing off tank tracks, shooting a tank hull in the engine does a lot more damage than attacking it
// from the front, knocking off wheels, sniping the driver through the driver port, knowing where to aim your tank turret so that you can take out the gunner with
// a sabot round"). Rules and numbers only, no Unity: what a shot meets, what that breaks, the crew and the repairs. The plan Nick approved: docs/VEHICLES.md.
// Space: metres, x right, y up from the ground, z forward, zero in the middle of the hull. "Turret space" is the same with the turret turned back to straight ahead.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum VehiclePart { None, TrackL, TrackR, Engine, Gun, Ammo, Driver, Gunner, Commander, Loader, Window, Fuel, Wheel0, Wheel1, Wheel2, Wheel3, Wheel4, Wheel5, Wheel6, Wheel7, Passenger1, Passenger2, Passenger3, Passenger4, Passenger5, Passenger6, Passenger7, Passenger8, Passenger9, Passenger10, Passenger11, Copilot, GunnerR, EngineR, MainRotor, TailRotor, Radar }      // from Fuel on: only on cars, VehicleCars.cs; from Copilot on: only on helicopters, VehicleHelis.cs; Radar: VehicleAntiAir.cs
    internal enum VehicleSide { Front, Side, Back, Roof }
    // What hit it: a rifle's bullet, a .50 caliber, a small shell of a fast gun (20 to 30 mm), a shaped charge (rockets, missiles), a tank's shell.
    internal enum VehicleShot { Bullet, Heavy, Cannon, Rocket, Shell }

    internal struct P3
    {
        public float X, Y, Z; public P3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static P3 operator +(P3 a, P3 b) { return new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static P3 operator -(P3 a, P3 b) { return new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static P3 operator *(P3 a, float k) { return new P3(a.X * k, a.Y * k, a.Z * k); }
        public float Dot(P3 b) { return X * b.X + Y * b.Y + Z * b.Z; }
        public float Length { get { return (float)Math.Sqrt(Dot(this)); } }
        public P3 Unit { get { float l = Length; return l > 1e-6f ? this * (1f / l) : this; } }
        // Turned about the upright through (0, z): where a point of the hull is in turret space when the turret stands at this many degrees to the right.
        public P3 Unturned(float degrees, float ringZ, bool direction = false, float ringX = 0f)
        {
            double a = -degrees * Math.PI / 180.0; float s = (float)Math.Sin(a), c = (float)Math.Cos(a), z = direction ? Z : Z - ringZ, x = direction ? X : X - ringX;
            return new P3(x * c + z * s + (direction ? 0f : ringX), Y, -x * s + z * c + (direction ? 0f : ringZ));
        }
    }

    // A box with something in it that matters.
    internal sealed class VehicleZone
    {
        public VehiclePart Part; public float X0, X1, Y0, Y1, Z0, Z1; public bool Turns;
        public VehicleZone(VehiclePart part, bool turns, int x0, int x1, int y0, int y1, int z0, int z1)
        { Part = part; Turns = turns; X0 = x0 / 1000f; X1 = x1 / 1000f; Y0 = y0 / 1000f; Y1 = y1 / 1000f; Z0 = z0 / 1000f; Z1 = z1 / 1000f; }
        // How far along the line from p the box begins; negative = the line misses it.
        public float Meets(P3 p, P3 d)
        {
            float near = 0f, far = 1000f;
            if (!Slab(p.X, d.X, X0, X1, ref near, ref far) || !Slab(p.Y, d.Y, Y0, Y1, ref near, ref far) || !Slab(p.Z, d.Z, Z0, Z1, ref near, ref far)) return -1f;
            return near;
        }
        static bool Slab(float p, float d, float a, float b, ref float near, ref float far)
        {
            if (Math.Abs(d) < 1e-6f) return p >= a && p <= b;
            float t = (a - p) / d, u = (b - p) / d; if (t > u) { float w = t; t = u; u = w; }
            near = Math.Max(near, t); far = Math.Min(far, u); return near <= far;
        }
    }

    // A box that shots and the world meet. On: what it turns with. Pass: only shots meet it. Tilt: its front lower (degrees), about its middle.
    internal enum VehicleOn { Hull, Turret, Gun, Launcher, Side }      // Side: on each of its SideGuns, from that gun's axis
    internal sealed class VehicleBox
    {
        public string Name; public VehicleOn On; public float X0, X1, Y0, Y1, Z0, Z1, Tilt; public bool Pass; public int Thin;      // Thin, on cars: 1 = a .50 goes through, 2 = any bullet. On the gun and the launcher: from its pivot; else from the ground
        public VehicleBox(string name, VehicleOn on, float x0, float x1, float y0, float y1, float z0, float z1, bool pass = false, float tilt = 0f, int thin = 0) { Name = name; On = on; X0 = x0; X1 = x1; Y0 = y0; Y1 = y1; Z0 = z0; Z1 = z1; Pass = pass; Tilt = tilt; Thin = thin; }
    }

    // One of the driver's windows: middle and the way it looks.
    internal struct VehicleWindow { public P3 At, Out; public VehicleWindow(P3 at, P3 look) { At = at; Out = look.Unit; } }

    internal sealed partial class VehicleSpec
    {
        public string Id, Name, Model, GunName; public float Health = 4000f;
        // the look: where its pieces go
        public float[] Wheels; public float WheelY, WheelR, TrackX, TrackW, IdlerY, IdlerZ, IdlerR, SprocketY, SprocketZ, SprocketR, Pitch, MuzzleZ, Recoil = .33f;
        public P3 Hatch, Head, Ring, Trunnion, Sight, RoofGun, RoofGunner;
        public int Skirts, Phases = 6; public float Up = 20f, Down = 10f, TurnSpeed = 45f; public string RoofGunMount;
        // what a shot meets
        public VehicleZone[] Zones; public VehicleWindow[] Windows; public float WindowW = .2f, WindowH = .1f, HeadR = .17f;      // a little more than the glass itself (15 x 6 cm): it has to be possible at 150 m
        public float TurretY, TrackTop, TrackIn;                 // above: the turret was hit; below and further out: the track
        public float FrontArmor = 1f;                            // as much of a shot's way is used up by the thick front
        public float LowFrontY, LowFrontZ = 99f;                 // a hit from ahead below and in front of this meets plain armor
        public bool TurretFlies;                                 // ammunition under the turret: a hit there blows it off and ends the tank
        public VehicleBox[] Boxes; public float Wide, Long; public P3 Smoke, AmmoFire;
        public int Crew = 4;

        public static VehicleSide SideOf(P3 d)
        {
            d = d.Unit; if (d.Y < -.6f) return VehicleSide.Roof;
            double a = Math.Abs(Math.Atan2(-d.X, -d.Z)) * 180.0 / Math.PI;      // 0 = it comes from straight ahead
            return a < 40.0 ? VehicleSide.Front : a > 145.0 ? VehicleSide.Back : VehicleSide.Side;
        }
        public static float Armor(VehicleSide s) { return s == VehicleSide.Front ? .5f : s == VehicleSide.Back ? 2f : s == VehicleSide.Roof ? 1.5f : 1f; }
        static float Depth(VehicleShot k) { return k == VehicleShot.Shell ? 2.6f : k == VehicleShot.Rocket ? 1.5f : k == VehicleShot.Cannon ? 1f : 0f; }

        // Everything a shot does besides its damage. p, d: where it hit and its way, in tank space; yaw: the turret's; gun: it hit the barrel; open: the driver looks out.
        public VehicleHit Hit(P3 p, P3 d, float yaw, VehicleShot k, bool gun = false, bool open = false)
        {
            d = d.Unit; bool onTurret = p.Y > TurretY; var tp = p.Unturned(yaw, Ring.Z, false, Ring.X); var td = d.Unturned(yaw, Ring.Z, true); var h = new VehicleHit { Side = SideOf(onTurret ? td : d), Window = -1 }; h.Times = Armor(h.Side); if (!onTurret && h.Side == VehicleSide.Front && p.Y < LowFrontY && p.Z > LowFrontZ) h.Times = 1f;
            if (k == VehicleShot.Bullet || k == VehicleShot.Heavy)      // the armor stops them, except where there is none
            {
                if (open && Passes(p, d, Head) <= HeadR) h.Parts.Add(VehiclePart.Driver);
                else if (!open || GlassStays) for (int i = 0; i < Windows.Length; i++) if (Through(Windows[i], p, d)) { h.Window = i; h.Parts.Add(VehiclePart.Window); break; }
                if (Radar && k == VehicleShot.Bullet && OnDish(tp, td)) { h.Parts.Add(VehiclePart.Radar); h.Times = 0f; return h; }
                if (ThinSides && k == VehicleShot.Heavy) {
                    bool dish = Radar && OnDish(tp, td); if (dish) { h.Parts.Add(VehiclePart.Radar); h.Times = 0f; return h; }
                    bool thin = (!onTurret || ThinTurret) && (h.Side == VehicleSide.Side || h.Side == VehicleSide.Back || onTurret && h.Side == VehicleSide.Roof) && (onTurret || !OnTrack(p)); h.Times = thin ? 1f : 0f; if (thin && h.Parts.Count == 0) Inside(h, p, d, tp, td, 3f, 1, true); }      // through the side of a light one, and into the first thing behind it
                return h;
            }
            if (Radar && p.Y > RadarFrom && (!RadarBeside || OnDish(tp, td))) { h.Parts.Add(VehiclePart.Radar); h.Times = .25f; return h; }      // all there is up there
            if (gun) { h.Parts.Add(VehiclePart.Gun); h.Times = .25f; return h; }      // the barrel takes it, the tank hardly notices
            bool small = k == VehicleShot.Cannon; if (small && !Carrier) h.Times = h.Side == VehicleSide.Front ? .1f : h.Side == VehicleSide.Side ? .3f : h.Side == VehicleSide.Roof ? .5f : 1f;      // a tank's armor stops a small shell, except from behind
            if (!onTurret && OnTrack(p)) { h.Parts.Add(p.X < 0f ? VehiclePart.TrackL : VehiclePart.TrackR); return h; }
            if (small && !Carrier && h.Side != VehicleSide.Back) return h;
            Inside(h, p, d, tp, td, Depth(k) - (h.Side == VehicleSide.Front ? FrontArmor : 0f), small ? 1 : 2, false); return h;      // after two things it is spent, a small shell after one
        }
        bool OnDish(P3 tp, P3 td) { if (tp.Y < RadarFrom) return false; foreach (var z in Zones) if (z.Part == VehiclePart.Radar) { float at = z.Meets(tp, td); return at >= 0f && at < (RadarBeside ? .1f : 1f); } return false; }
        bool OnTrack(P3 p) { return Math.Abs(p.X) > TrackIn && p.Y < TrackTop; }
        // What is on its way within `reach`, in order. A bullet doesn't light ammunition and doesn't break the gun.
        void Inside(VehicleHit h, P3 p, P3 d, P3 tp, P3 td, float reach, int most, bool bullet)
        {
            var met = new List<KeyValuePair<float, VehiclePart>>();
            foreach (var z in Zones) { if (z.Part == VehiclePart.Radar || bullet && (z.Part == VehiclePart.Ammo || z.Part == VehiclePart.Gun)) continue; float at = z.Turns ? z.Meets(tp, td) : z.Meets(p, d); if (at >= 0f && at <= reach) met.Add(new KeyValuePair<float, VehiclePart>(at, z.Part)); }
            met.Sort((a, b) => a.Key.CompareTo(b.Key)); foreach (var m in met) if (h.Parts.Count < most && !h.Parts.Contains(m.Value)) h.Parts.Add(m.Value);
        }
        static float Passes(P3 p, P3 d, P3 at) { var w = at - p; float t = w.Dot(d); return (w - d * t).Length; }
        bool Through(VehicleWindow w, P3 p, P3 d)
        {
            float into = -d.Dot(w.Out); if (into < .25f) return false; var q = p + d * ((p - w.At).Dot(w.Out) / into) - w.At;      // where its way crosses the glass
            return Math.Abs(q.Y) <= WindowH / 2f && Math.Abs(q.X * w.Out.Z - q.Z * w.Out.X) <= WindowW / 2f;
        }
        // Which track an explosion beside it or a mine under it takes: the nearer one, if it is near enough. None = it did nothing to them.
        public VehiclePart TrackNear(P3 p, float reach)
        {
            float z = Math.Max(0f, Math.Abs(p.Z) - Math.Abs(IdlerZ) - .3f), x = Math.Max(0f, Math.Abs(Math.Abs(p.X) - TrackX) - TrackW / 2f), y = Math.Max(0f, p.Y - TrackTop);
            return Math.Sqrt(x * x + y * y + z * z) <= reach ? p.X < 0f ? VehiclePart.TrackL : VehiclePart.TrackR : VehiclePart.None;
        }

        static VehicleZone[] AbramsZones()
        {
            return new[]      // the boxes of abrams.py, in millimetres
            {
                new VehicleZone(VehiclePart.Driver, false, -260, 260, 620, 1290, 1180, 2300), new VehicleZone(VehiclePart.Gunner, true, 330, 830, 1150, 2030, 420, 980),
                new VehicleZone(VehiclePart.Commander, true, 330, 830, 1380, 2390, -320, 220), new VehicleZone(VehiclePart.Loader, true, -800, -250, 1120, 2300, -450, 250),
                new VehicleZone(VehiclePart.Engine, false, -700, 700, 640, 1480, -3000, -1560), new VehicleZone(VehiclePart.Engine, false, -900, 900, 560, 1250, -3640, -3060),      // the second is the gearbox
                new VehicleZone(VehiclePart.Ammo, true, -1130, 1130, 1680, 2290, -1960, -880), new VehicleZone(VehiclePart.Gun, true, -210, 210, 1700, 2080, 300, 1500),
            };
        }
        // From its boxes: where the drawing on screen puts a part. turret: from the ring.
        public bool Middle(VehiclePart part, out float x, out float z)
        {
            x = z = 0f; if (Car && part == VehiclePart.Driver) { x = Seats[0].X; z = Seats[0].Z; return true; } if (Car && part == VehiclePart.Gunner && Manned) { x = RoofGunner.X - (Below ? 0f : Ring.X); z = RoofGunner.Z - (Below ? 0f : Ring.Z); return true; } foreach (var b in Zones) if (b.Part == part) { x = (b.X0 + b.X1) / 2f - (b.Turns ? Ring.X : 0f); z = (b.Z0 + b.Z1) / 2f - (b.Turns ? Ring.Z : 0f); return true; } return false;
        }
        static VehicleBox[] AbramsBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; return new[]
            {
                new VehicleBox("nose", h, -1.8f, 1.8f, .62f, 1.1f, 1.9f, 3.5f), new VehicleBox("hull box", h, -1.8f, 1.8f, .62f, 1.4f, -3.76f, 1.95f), new VehicleBox("deck", h, -1.72f, 1.72f, 1.4f, 1.54f, -3.76f, -1.9f),
                new VehicleBox("hatch box", h, -.37f, .37f, 1.38f, 1.53f, 1.88f, 2.42f), new VehicleBox("front plate", h, -1.7f, 1.7f, 1.06f, 1.26f, 1.91f, 3.81f, false, 8.26f),
                new VehicleBox("track box L", h, -1.8f, -1.08f, .04f, .62f, -3.1f, 3.3f, true), new VehicleBox("track box R", h, 1.08f, 1.8f, .04f, .62f, -3.1f, 3.3f, true),      // shots only: the wheels' springs carry it over bumps, so these may not touch the ground
                new VehicleBox("turret box", t, -1.42f, 1.42f, 1.47f, 2.33f, -2.37f, .9f), new VehicleBox("turret front", t, -1.32f, 1.32f, 1.5f, 2.22f, .9f, 1.55f), new VehicleBox("turret sides", t, -1.69f, 1.69f, 1.68f, 2.15f, -1.67f, -.1f), new VehicleBox("rack", t, -1.38f, 1.38f, 1.7f, 2.1f, -2.99f, -2.37f),
                new VehicleBox("sight box", t, .4f, .83f, 2.33f, 2.59f, .22f, .71f), new VehicleBox("cupola", t, .14f, .98f, 2.33f, 2.49f, -.73f, .11f),
                new VehicleBox("barrel box", g, -.15f, .15f, -.15f, .15f, .6f, 2.4f), new VehicleBox("barrel box 2", g, -.14f, .14f, -.14f, .14f, 2.4f, 4.54f, true),      // the long end only stops shots, or it would hang on every tree
            };
        }
        public static readonly VehicleSpec Abrams = new VehicleSpec
        {
            Id = "abrams", Name = "M1 ABRAMS", Model = "abrams", GunName = "120 mm gun",
            Wheels = new[] { 2.33f, 1.51f, .76f, .01f, -.74f, -1.49f, -2.245f }, WheelY = .393f, WheelR = .318f, TrackX = 1.4225f, TrackW = .635f, IdlerY = .8f, IdlerZ = 3.16f, IdlerR = .3f, SprocketY = .8f, SprocketZ = -3.205f, SprocketR = .3f,
            Pitch = .1937f, MuzzleZ = 5.87f, Skirts = 7, Hatch = new P3(.36f, 1.416f, 1.895f), Head = new P3(0f, 1.57f, 2.12f), Ring = new P3(0f, 1.41f, .25f), Trunnion = new P3(0f, 1.89f, 1.33f), Sight = new P3(.53f, 2.5f, 1.05f),
            RoofGun = new P3(.56f, 2.79f, .5f), RoofGunner = new P3(.56f, 1.545f, -.2f), RoofGunMount = "m2",
            TurretY = 1.5f, TrackTop = .74f, TrackIn = 1.05f, Zones = AbramsZones(), Boxes = AbramsBoxes(), Wide = 3.66f, Long = 7.92f, Smoke = new P3(0f, 1.6f, -2.5f), AmmoFire = new P3(0f, 2.3f, -1.42f),
            Windows = new[] { new VehicleWindow(new P3(-.264f, 1.472f, 2.285f), new P3(-.559f, 0f, .829f)), new VehicleWindow(new P3(0f, 1.472f, 2.364f), new P3(0f, 0f, 1f)), new VehicleWindow(new P3(.264f, 1.472f, 2.285f), new P3(.559f, 0f, .829f)) },
        };

        // The enemy's tank (look and weak spots approved by Nick, 2 Jan 2027). Lower and smaller than the Abrams, three men, one window for the driver, and its ammunition lies under the
        // crew: a hit low in the side, over the wheels and under the turret, throws the turret off. Measures: t72.py, in docs/vehicles/source of the project files.
        static VehicleZone[] T72Zones()
        {
            return new[]
            {
                new VehicleZone(VehiclePart.Driver, false, -280, 280, 620, 1385, 1400, 2330), new VehicleZone(VehiclePart.Gunner, true, -820, -330, 1000, 2060, 70, 750), new VehicleZone(VehiclePart.Commander, true, 330, 800, 1050, 2150, 0, 630),
                new VehicleZone(VehiclePart.Engine, false, -780, 780, 560, 1370, -2080, -1320), new VehicleZone(VehiclePart.Engine, false, -980, 980, 520, 1330, -2980, -2280),      // the second is the gearbox
                new VehicleZone(VehiclePart.Ammo, false, -800, 800, 510, 950, -470, 1130), new VehicleZone(VehiclePart.Gun, true, -210, 210, 1480, 1820, 80, 1300),
            };
        }
        static VehicleBox[] T72Boxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret, g = VehicleOn.Gun; return new[]
            {
                new VehicleBox("nose", h, -1.08f, 1.08f, .62f, .95f, 1.9f, 3.15f), new VehicleBox("hull box", h, -1.79f, 1.79f, .62f, 1.38f, -3.1f, 1.98f), new VehicleBox("front plate", h, -1.08f, 1.08f, 1.006f, 1.166f, 2.075f, 3.245f, false, 22.6f),
                new VehicleBox("fender L", h, -1.76f, -1.08f, .95f, 1.16f, 1.98f, 3.35f), new VehicleBox("fender R", h, 1.08f, 1.76f, .95f, 1.16f, 1.98f, 3.35f), new VehicleBox("hatch box", h, -.4f, .4f, 1.33f, 1.45f, 1.76f, 2.31f), new VehicleBox("drums", h, -.93f, .93f, .96f, 1.52f, -3.73f, -3.1f),
                new VehicleBox("track box L", h, -1.76f, -1.1f, .04f, .62f, -3.1f, 3.1f, true), new VehicleBox("track box R", h, 1.1f, 1.76f, .04f, .62f, -3.1f, 3.1f, true),      // shots only, as the Abrams'
                new VehicleBox("turret box", t, -1.02f, 1.02f, 1.47f, 1.98f, -.7f, 1.25f), new VehicleBox("turret sides", t, -1.38f, 1.38f, 1.48f, 1.84f, -.35f, .95f), new VehicleBox("turret front", t, -.75f, .75f, 1.47f, 1.86f, 1.25f, 1.52f), new VehicleBox("turret back", t, -.95f, .95f, 1.55f, 1.84f, -1.1f, -.7f),
                new VehicleBox("turret roof", t, -.68f, .68f, 1.98f, 2.11f, -.3f, .8f), new VehicleBox("cupola", t, .06f, .88f, 2.04f, 2.2f, -.25f, .58f), new VehicleBox("sight box", t, -.69f, -.39f, 1.98f, 2.2f, .62f, .97f),
                new VehicleBox("barrel box", g, -.14f, .14f, -.14f, .14f, .5f, 2.4f), new VehicleBox("barrel box 2", g, -.13f, .13f, -.13f, .13f, 2.4f, 4.82f, true),
            };
        }
        public static readonly VehicleSpec T72 = new VehicleSpec
        {
            Id = "t72", Name = "T-72", Model = "t72", GunName = "125 mm gun", Crew = 3, TurretFlies = true, Up = 14f, Down = 6f, TurnSpeed = 35f,
            Wheels = new[] { 2.139f, 1.29f, .44f, -.41f, -1.26f, -2.139f }, WheelY = .375f, WheelR = .345f, TrackX = 1.395f, TrackW = .58f, IdlerY = .735f, IdlerZ = 2.89f, IdlerR = .275f, SprocketY = .76f, SprocketZ = -2.9f, SprocketR = .29f,
            Pitch = .1401f, MuzzleZ = 6.055f, Skirts = 5, Hatch = new P3(-.3f, 1.4f, 1.76f), Head = new P3(-.26f, 1.56f, 2f), Ring = new P3(0f, 1.4f, .33f), Trunnion = new P3(0f, 1.65f, 1.23f), Sight = new P3(-.54f, 2.12f, 1.02f),      // he leans out beside the gun, which hangs low over his hatch
            RoofGun = new P3(.47f, 2.45f, .73f), RoofGunner = new P3(.47f, 1.205f, .03f), RoofGunMount = "dshk",
            TurretY = 1.46f, TrackTop = .7f, TrackIn = 1.05f, LowFrontY = .94f, LowFrontZ = 2.5f, Zones = T72Zones(), Boxes = T72Boxes(), Wide = 3.59f, Long = 7.1f, Smoke = new P3(0f, 1.45f, -2.5f), AmmoFire = new P3(0f, 1.5f, .33f),
            Windows = new[] { new VehicleWindow(new P3(0f, 1.397f, 2.3f), new P3(0f, 0f, 1f)) }, WindowW = .36f,
        };
        static VehicleSpec[] all; public static VehicleSpec[] All { get { return all ?? (all = new[] { Abrams, T72, Bradley, Bmp2, M113, Mtlb, Humvee, Uaz, Jeep, JeepGun, Lmtv, Ural, Grad, Stryker, Btr80, Shilka, M163, BlackHawk, Huey, Apache, Cobra, Mi24, LittleBird, Mi17, Titan, A1, DirtBike, UralMoto, Bl680, Socr, Snocat, Vityaz }); } }      // not a field: the cars' file may be set up after this one
        public static VehicleSpec Of(string id) { if (id != null && id.IndexOf(':') > 0) { var b = VehicleBuild.Parse(id); return b != null ? b.Spec : null; } foreach (var s in All) if (s.Id == id) return s; return null; }
    }

    internal sealed class VehicleHit { public VehicleSide Side; public float Times = 1f; public int Window = -1; public readonly List<VehiclePart> Parts = new List<VehiclePart>(); }

    // What is left of one vehicle.
    internal sealed partial class VehicleState
    {
        public const float Swap = 10f, RepairSeconds = 20f, Quiet = 5f, FireSeconds = 20f, PutOut = 10f;
        const int SledTrack = 2; public readonly VehicleSpec Spec; public bool TrackL, TrackR, Engine, Fire, Gun, Ammo; public readonly bool[] Glass; public int Men; public float DriverAt, GunnerAt, Work, Hurt = -100f; bool spareUsed;      // true = broken, lost, burnt
        public VehicleState(VehicleSpec s) { Spec = s; Glass = new bool[Math.Max(s.Windows.Length, s.Panes)]; Wheel = new bool[s.WheelCount]; worn = new float[Math.Max(SledTrack + 1, Wheel.Length)]; Men = s.Crew; DriverAt = GunnerAt = -1f; }

        public bool Track { get { return TrackL || TrackR; } }
        public bool Drives(float now) { return !Track && (Spec.Bike != null ? BikePace > 0f : Spec.Sled || Spec.Boat && !Spec.Jets || WheelsOff == 0 || WheelsOff * 2 < Wheel.Length || Spec.Jets && WheelsOff == 1) && !Engine && Men > 0 && now >= DriverAt; }
        // One man alone drives; the gun needs a second.
        public bool Shoots(float now) { return !Gun && !Ammo && Men > 1 && now >= GunnerAt; }
        public bool Aims(float now) { return Men > 1 && now >= GunnerAt; }
        public bool Broken { get { return Track || WheelsOff > 0 || Engine || Gun || Radar || HeliBroken; } }

        // Does it, and says what it was in a few words; null = nothing (there was nobody, or it was broken already).
        public string Break(VehiclePart p, float now, int window = -1)
        {
            string s = Do(p, now, window); if (s != null) { Hurt = now; Work = 0f; } return s;
        }
        string Do(VehiclePart p, float now, int window)
        {
            if (VehicleSpec.IsWheel(p)) { int w = p - VehiclePart.Wheel0; if (w >= Wheel.Length || Wheel[w]) return null; Wheel[w] = true; return WheelName(w) + (Spec.Jets ? " broken" : Spec.Boat ? " flat" : " off"); }
            switch (p)
            {
                case VehiclePart.Fuel: if (Fire) return null; Fire = true; return "Fuel tank on fire";
                case VehiclePart.TrackL: if (TrackL) return null; TrackL = true; return Spec.Sled ? "Track torn off" : "Left track broken";
                case VehiclePart.TrackR: if (TrackR) return null; TrackR = true; return "Right track broken";
                case VehiclePart.Engine: if (!Engine) { Engine = true; return "Engine hit"; } if (Fire) return null; Fire = true; return "Engine on fire";
                case VehiclePart.Gun: if (Gun) return null; Gun = true; return "Main gun broken";
                case VehiclePart.Radar: if (Radar) return null; Radar = true; return "Radar broken";
                case VehiclePart.Ammo: if (Ammo) return null; Ammo = true; return "Ammunition burning";
                case VehiclePart.Window: if (window < 0) return null; if (!Glass[window]) { Glass[window] = true; return "Window broken"; } return Do(window < Spec.DriverWindows ? VehiclePart.Driver : VehiclePart.Gunner, now, -1);
                case VehiclePart.Driver: if (Men < 1 || now < DriverAt) return null; DriverAt = now + Swap; return Lose("Driver");
                case VehiclePart.Gunner: if (Men < 2 || now < GunnerAt) return null; GunnerAt = now + Swap; return Lose("Gunner");
                case VehiclePart.Commander: return Men < 3 ? null : Lose("Commander");
                case VehiclePart.Loader: return Men < 4 || Spec.Crew < 4 ? null : Lose(Spec.LoaderName);
            }
            return null;
        }
        string Lose(string who) { Men--; return Men == 0 ? "Crew knocked out" : who + " hit"; }
        // A .50 caliber goes through the glass at once.
        public string Snipe(int window, bool heavy, float now) { if (heavy && !Glass[window]) { Glass[window] = true; } return Break(VehiclePart.Window, now, window); }

        // Somebody gets into one whose crew is gone: he and one more.
        public void Taken() { if (Men == 0) { Men = Math.Min(2, Spec.Crew); DriverAt = GunnerAt = -1f; } }

        // The crew mends one thing after the other while it stands still and nobody has hit it for a moment; with a mechanic outside it takes half the time. Returns what is ready.
        public VehiclePart Mend(float dt, float now, bool stands, bool mechanic)
        {
            if (Fire) { if (!stands || Men < 1 && !mechanic) Work = 0f; else if ((Work += dt) >= PutOut) { Work = 0f; Fire = false; fuelWorn = 0f; return VehiclePart.Ammo; } return VehiclePart.None; }      // Ammo = the fire is out, see Ready
            if (!Broken || !stands || now - Hurt < Quiet || Men < 1 && !mechanic) { if (!stands) Work = 0f; return VehiclePart.None; }
            Work += mechanic ? dt * 2f : dt; if (Work < Takes) return VehiclePart.None; Work = 0f;
            for (int i = 0; i < Wheel.Length; i++) if (Wheel[i]) { Wheel[i] = false; worn[i] = 0f; spareUsed = true; return VehiclePart.Wheel0 + i; }
            if (TrackL) { TrackL = false; worn[Spec.Sled ? SledTrack : 0] = 0f; return VehiclePart.TrackL; } if (TrackR) { TrackR = false; worn[1] = 0f; return VehiclePart.TrackR; }
            if (MainRotor || TailRotor) return HeliMended(); if (Engine) { Engine = false; engineWorn = 0f; return VehiclePart.Engine; } if (EngineR) return HeliMended(); if (Gun) { Gun = false; gunWorn = 0f; return VehiclePart.Gun; } Radar = false; return VehiclePart.Radar;
        }
        // How long the next thing takes: the first wheel is quick with a spare one on the back.
        float Takes { get { return WheelsOff > 0 && !spareUsed ? Spec.FirstWheel : RepairSeconds; } }
        public static string Ready(VehiclePart p, bool sled = false, bool boat = false, bool jets = false, bool tracked = false) { return VehicleSpec.IsWheel(p) ? jets ? "Waterjet repaired" : boat ? "Collar patched" : sled ? "Ski back on" : tracked ? "Track back on" : "Wheel back on" : p == VehiclePart.TrackL || p == VehiclePart.TrackR ? "Track repaired" : p == VehiclePart.Engine || p == VehiclePart.EngineR ? "Engine repaired" : p == VehiclePart.MainRotor ? "Main rotor repaired" : p == VehiclePart.TailRotor ? "Tail rotor repaired" : p == VehiclePart.Gun ? "Main gun repaired" : p == VehiclePart.Radar ? "Radar repaired" : p == VehiclePart.Ammo ? "Fire put out" : null; }
        VehiclePart Next { get { return WheelsOff > 0 ? VehiclePart.Wheel0 : TrackL ? VehiclePart.TrackL : TrackR ? VehiclePart.TrackR : Engine ? VehiclePart.Engine : Gun ? VehiclePart.Gun : Radar ? VehiclePart.Radar : VehiclePart.None; } }

        // The one line under the outline: what holds you up and for how long. Empty = all well.
        public string Line(float now, bool stands)
        {
            if (Spec.Heli != null) return HeliLine(stands);
            if (Fire) return stands ? "On fire, putting it out " + Left(PutOut) : "On fire, stop to put it out";
            if (Men > 0 && now < DriverAt) return "New driver in " + Seconds(DriverAt - now);
            if (Men > 1 && now < GunnerAt) return "New gunner in " + Seconds(GunnerAt - now);
            var n = Next; if (n != VehiclePart.None) { string what = n == VehiclePart.Wheel0 ? Spec.Jets ? "Waterjet broken" : Spec.Boat ? "Collar flat" : Spec.Sled ? "Ski off" : Spec.Tracked ? "Track off" : "Wheel off" : n == VehiclePart.Engine ? "Engine" : n == VehiclePart.Gun ? "Main gun" : n == VehiclePart.Radar ? "Radar" : "Track"; return what + (stands ? ", repair " + Left(Takes) : ", stop to repair"); }
            return Ammo ? "No ammunition left" : Men == 1 && !(Spec.Carrier && Spec.MainGun == null) ? "Nobody left to fire the gun" : "";
        }
        string Left(float of) { return Seconds(of - Work); }
        static string Seconds(float s) { return Math.Max(1, (int)Math.Ceiling(s)) + " s"; }
    }
}
