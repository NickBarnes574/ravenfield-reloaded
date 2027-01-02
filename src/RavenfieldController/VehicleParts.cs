// Damage by part for our own vehicles (Nick, 1 Jan 2027: "blowing off tank tracks, shooting a tank hull in the engine does a lot more damage than attacking it
// from the front, knocking off wheels, sniping the driver through the driver port, knowing where to aim your tank turret so that you can take out the gunner with
// a sabot round"). Rules and numbers only, no Unity: what a shot meets, what that breaks, the crew and the repairs. The plan Nick approved: docs/VEHICLES.md.
// Space: metres, x right, y up from the ground, z forward, zero in the middle of the hull. "Turret space" is the same with the turret turned back to straight ahead.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum VehiclePart { None, TrackL, TrackR, Engine, Gun, Ammo, Driver, Gunner, Commander, Loader, Window }
    internal enum VehicleSide { Front, Side, Back, Roof }
    // What hit it: a rifle's bullet, a .50 caliber, a shaped charge (rockets, missiles), a tank's shell.
    internal enum VehicleShot { Bullet, Heavy, Rocket, Shell }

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
        public P3 Unturned(float degrees, float ringZ, bool direction = false)
        {
            double a = -degrees * Math.PI / 180.0; float s = (float)Math.Sin(a), c = (float)Math.Cos(a), z = direction ? Z : Z - ringZ;
            return new P3(X * c + z * s, Y, -X * s + z * c + (direction ? 0f : ringZ));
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
    internal enum VehicleOn { Hull, Turret, Gun }
    internal sealed class VehicleBox
    {
        public string Name; public VehicleOn On; public float X0, X1, Y0, Y1, Z0, Z1, Tilt; public bool Pass;      // on the gun: from its pivot; else from the ground
        public VehicleBox(string name, VehicleOn on, float x0, float x1, float y0, float y1, float z0, float z1, bool pass = false, float tilt = 0f) { Name = name; On = on; X0 = x0; X1 = x1; Y0 = y0; Y1 = y1; Z0 = z0; Z1 = z1; Pass = pass; Tilt = tilt; }
    }

    // One of the driver's windows: middle and the way it looks.
    internal struct VehicleWindow { public P3 At, Out; public VehicleWindow(P3 at, P3 look) { At = at; Out = look.Unit; } }

    internal sealed class VehicleSpec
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
        static float Depth(VehicleShot k) { return k == VehicleShot.Shell ? 2.6f : k == VehicleShot.Rocket ? 1.5f : 0f; }

        // Everything a shot does besides its damage. p, d: where it hit and its way, in tank space; yaw: the turret's; gun: it hit the barrel; open: the driver looks out.
        public VehicleHit Hit(P3 p, P3 d, float yaw, VehicleShot k, bool gun = false, bool open = false)
        {
            d = d.Unit; bool onTurret = p.Y > TurretY; var tp = p.Unturned(yaw, Ring.Z); var td = d.Unturned(yaw, Ring.Z, true); var h = new VehicleHit { Side = SideOf(onTurret ? td : d), Window = -1 }; h.Times = Armor(h.Side); if (!onTurret && h.Side == VehicleSide.Front && p.Y < LowFrontY && p.Z > LowFrontZ) h.Times = 1f;
            if (k == VehicleShot.Bullet || k == VehicleShot.Heavy)      // the armor stops them, except where there is none
            {
                if (open) { if (Passes(p, d, Head) <= HeadR) h.Parts.Add(VehiclePart.Driver); return h; }
                for (int i = 0; i < Windows.Length; i++) if (Through(Windows[i], p, d)) { h.Window = i; h.Parts.Add(VehiclePart.Window); break; }
                return h;
            }
            if (gun) { h.Parts.Add(VehiclePart.Gun); h.Times = .25f; return h; }      // the barrel takes it, the tank hardly notices
            if (!onTurret && Math.Abs(p.X) > TrackIn && p.Y < TrackTop) { h.Parts.Add(p.X < 0f ? VehiclePart.TrackL : VehiclePart.TrackR); return h; }
            float left = Depth(k) - (h.Side == VehicleSide.Front ? FrontArmor : 0f); var met = new List<KeyValuePair<float, VehiclePart>>();
            foreach (var z in Zones) { float at = z.Turns ? z.Meets(tp, td) : z.Meets(p, d); if (at >= 0f && at <= left) met.Add(new KeyValuePair<float, VehiclePart>(at, z.Part)); }
            met.Sort((a, b) => a.Key.CompareTo(b.Key)); foreach (var m in met) if (h.Parts.Count < 2 && !h.Parts.Contains(m.Value)) h.Parts.Add(m.Value);      // after two things it is spent
            return h;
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
            float z = Math.Max(0f, Math.Abs(p.Z) - IdlerZ - .3f), x = Math.Max(0f, Math.Abs(Math.Abs(p.X) - TrackX) - TrackW / 2f), y = Math.Max(0f, p.Y - TrackTop);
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
            x = z = 0f; foreach (var b in Zones) if (b.Part == part) { x = (b.X0 + b.X1) / 2f; z = (b.Z0 + b.Z1) / 2f - (b.Turns ? Ring.Z : 0f); return true; } return false;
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
        public static readonly VehicleSpec[] All = { Abrams };
        public static VehicleSpec Of(string id) { foreach (var s in All) if (s.Id == id) return s; return null; }
    }

    internal sealed class VehicleHit { public VehicleSide Side; public float Times = 1f; public int Window = -1; public readonly List<VehiclePart> Parts = new List<VehiclePart>(); }

    // What is left of one vehicle.
    internal sealed class VehicleState
    {
        public const float Swap = 10f, RepairSeconds = 20f, Quiet = 5f, FireSeconds = 20f, PutOut = 10f, FireHurts = 80f;      // it costs the tank 80 of its health a second while it burns
        public readonly VehicleSpec Spec; public bool TrackL, TrackR, Engine, Fire, Gun, Ammo; public readonly bool[] Glass; public int Men; public float DriverAt, GunnerAt, Work, Hurt = -100f;      // true = broken, lost, burnt
        public VehicleState(VehicleSpec s) { Spec = s; Glass = new bool[s.Windows.Length]; Men = s.Crew; DriverAt = GunnerAt = -1f; }

        public bool Track { get { return TrackL || TrackR; } }
        public bool Drives(float now) { return !Track && !Engine && Men > 0 && now >= DriverAt; }
        // One man alone drives; the gun needs a second.
        public bool Shoots(float now) { return !Gun && !Ammo && Men > 1 && now >= GunnerAt; }
        public bool Aims(float now) { return Men > 1 && now >= GunnerAt; }
        public bool Broken { get { return Track || Engine || Gun; } }

        // Does it, and says what it was in a few words; null = nothing (there was nobody, or it was broken already).
        public string Break(VehiclePart p, float now, int window = -1)
        {
            string s = Do(p, now, window); if (s != null) { Hurt = now; Work = 0f; } return s;
        }
        string Do(VehiclePart p, float now, int window)
        {
            switch (p)
            {
                case VehiclePart.TrackL: if (TrackL) return null; TrackL = true; return "Left track broken";
                case VehiclePart.TrackR: if (TrackR) return null; TrackR = true; return "Right track broken";
                case VehiclePart.Engine: if (!Engine) { Engine = true; return "Engine hit"; } if (Fire) return null; Fire = true; return "Engine on fire";
                case VehiclePart.Gun: if (Gun) return null; Gun = true; return "Main gun broken";
                case VehiclePart.Ammo: if (Ammo) return null; Ammo = true; return "Ammunition burning";
                case VehiclePart.Window: if (window < 0) return null; if (!Glass[window]) { Glass[window] = true; return "Window broken"; } return Do(VehiclePart.Driver, now, -1);
                case VehiclePart.Driver: if (Men < 1 || now < DriverAt) return null; DriverAt = now + Swap; return Lose("Driver");
                case VehiclePart.Gunner: if (Men < 2 || now < GunnerAt) return null; GunnerAt = now + Swap; return Lose("Gunner");
                case VehiclePart.Commander: return Men < 3 ? null : Lose("Commander");
                case VehiclePart.Loader: return Men < 4 || Spec.Crew < 4 ? null : Lose("Loader");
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
            if (Fire) { if (!stands || Men < 1 && !mechanic) Work = 0f; else if ((Work += dt) >= PutOut) { Work = 0f; Fire = false; return VehiclePart.Ammo; } return VehiclePart.None; }      // Ammo = the fire is out, see Ready
            if (!Broken || !stands || now - Hurt < Quiet || Men < 1 && !mechanic) { if (!stands) Work = 0f; return VehiclePart.None; }
            Work += mechanic ? dt * 2f : dt; if (Work < RepairSeconds) return VehiclePart.None; Work = 0f;
            if (TrackL) { TrackL = false; return VehiclePart.TrackL; } if (TrackR) { TrackR = false; return VehiclePart.TrackR; }
            if (Engine) { Engine = false; return VehiclePart.Engine; } Gun = false; return VehiclePart.Gun;
        }
        public static string Ready(VehiclePart p) { return p == VehiclePart.TrackL || p == VehiclePart.TrackR ? "Track repaired" : p == VehiclePart.Engine ? "Engine repaired" : p == VehiclePart.Gun ? "Main gun repaired" : p == VehiclePart.Ammo ? "Fire put out" : null; }
        VehiclePart Next { get { return TrackL ? VehiclePart.TrackL : TrackR ? VehiclePart.TrackR : Engine ? VehiclePart.Engine : Gun ? VehiclePart.Gun : VehiclePart.None; } }

        // The one line under the outline: what holds you up and for how long. Empty = all well.
        public string Line(float now, bool stands)
        {
            if (Fire) return stands ? "On fire, putting it out " + Left(PutOut) : "On fire, stop to put it out";
            if (Men > 0 && now < DriverAt) return "New driver in " + Seconds(DriverAt - now);
            if (Men > 1 && now < GunnerAt) return "New gunner in " + Seconds(GunnerAt - now);
            var n = Next; if (n != VehiclePart.None) { string what = n == VehiclePart.Engine ? "Engine" : n == VehiclePart.Gun ? "Main gun" : "Track"; return what + (stands ? ", repair " + Left(RepairSeconds) : ", stop to repair"); }
            return Ammo ? "No ammunition left" : Men == 1 ? "Nobody left to fire the gun" : "";
        }
        string Left(float of) { return Seconds(of - Work); }
        static string Seconds(float s) { return Math.Max(1, (int)Math.Ceiling(s)) + " s"; }
    }
}
