// What cars have and tanks don't (Nick, 1 Jan 2027: "knocking off wheels"): wheels that come off, an engine in front, fuel, glass, thin sheet metal, and people who are simply there.
// Numbers and rules only, no Unity; the rest of the damage by part is in VehicleParts.cs. Same space. Wheels always in this order: the left ones from front to rear, then the right ones; Wheel0 is the front left one.
// Bullets go through thin boxes and on along their way, so whoever sits behind a door is hit by the game itself. A shell or a rocket bursts where it hits, so those look for what is behind.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        public bool Car;
        public float[] Axles; public int Steered = 1; public float WheelX, HubR;      // Steered: how many of the axles steer; where the wheels are (Axles: z from front to rear; WheelY: their height, WheelR: their radius), and how big what is left of one is
        public float Under = .96f;                                 // how deep the ground is under the game's own zero: its tank .96, its jeep .734
        public int Panes; public P3[] Seats; public float[] SeatTurn; public P3 Steering; public float SteerRim, SteerTilt;   // SeatTurn: which way each looks, degrees to the right; none = ahead. Seats: top of the cushion, driver first, then the others as the game has them; the gunner is not among them (RoofGunner)
        public string[] Extras = new string[0];                    // more pieces of the model that hang on the hull
        public bool Cabin;                                         // blasts outside don't hurt those inside
        public float Aside, GunUp = 38f, GunDown = 12f, EyeUp;     // how far the gun turns (0 = all around) and tips, and how far over the sight the gunner looks while he doesn't aim
        public bool Cover;                                         // it has a canvas over its bed (pieces cover and far_cover, boxes "cover ..."), and every second one drives without
        public float Pull = 1f, Turning = 1f;                      // how hard it pulls and turns, as a share of the game's jeep
        public float[] Carry;                                      // what part of the weight each axle has, as a share of an even one, where they don't stand evenly around the middle; none = all the same
        public float FireHurts = 80f;                              // health a second

        public const float EyeHigh = .85f, EyeUsual = .2f; public float EyeAhead = EyeUsual;      // where the game puts the player's eyes, from the seat; ahead less where the glass is close. What is nearer than .2 m isn't drawn
        // How far ahead of a place the windshield is, at that height; 99 = none, or a low one he looks over.
        // May he shoot there, from a front seat behind the glass? Out at his own side, past the end of the windshield, or to the back. `yaw`: degrees to the right of straight ahead; `side`: +1 on the right seat, -1 on the left, 0 in the middle.
        public static bool PastGlass(float yaw, int side) { return yaw * side >= 45f || Math.Abs(yaw) >= 110f; }
        public float GlassAhead(P3 p)
        {
            float best = 99f; foreach (var b in Boxes)
            {
                if (!b.Name.StartsWith("glass") || b.On != VehicleOn.Hull || b.Z1 - b.Z0 > b.Y1 - b.Y0 || p.X < b.X0 - .1f || p.X > b.X1 + .1f || p.Y > b.Y1 + .15f) continue; float far = (b.Z0 + b.Z1) / 2f + (p.Y - (b.Y0 + b.Y1) / 2f) * (float)Math.Tan(b.Tilt * Math.PI / 180.0) - p.Z; if (far > 0f && far < best) best = far;
            }
            return best;
        }

        public static bool IsWheel(VehiclePart p) { return p >= VehiclePart.Wheel0 && p <= VehiclePart.Wheel7; }
        public static bool IsMan(VehiclePart p) { return p == VehiclePart.Driver || p == VehiclePart.Gunner || p >= VehiclePart.Passenger1 && p <= VehiclePart.GunnerR; }
        // The place of whoever that is among the game's seats; its gunner has the second one.
        public int SeatOf(VehiclePart p) { if (Heli != null) return Array.IndexOf(Heli.Crew, p); bool gun = Manned; return p == VehiclePart.Driver ? 0 : p == VehiclePart.Gunner ? gun ? 1 : -1 : p - VehiclePart.Passenger1 + (gun ? 2 : 1); }

        // Where whoever stands at the gun on the roof is while it points this many degrees to the right: he goes round the ring with it.
        public P3 GunnerAt(float yaw) { double a = yaw * Math.PI / 180; float x = RoofGunner.X - Ring.X, z = RoofGunner.Z - Ring.Z, c = (float)Math.Cos(a), n = (float)Math.Sin(a); return new P3(Ring.X + x * c + z * n, RoofGunner.Y, Ring.Z - x * n + z * c); }

        // What a round meets behind the place where it came in. A bullet ends in the engine or in a wheel; the people are not its business.
        // Of two parts: rp and rd are the same place and way in the rear one's space; how far along is the same in both.
        public VehicleHit Meet(P3 p, P3 d, float yaw, VehicleShot k, P3? rp = null, P3? rd = null)
        {
            d = d.Unit; P3 bp = rp ?? p, bd = rd.HasValue ? rd.Value.Unit : d; var h = new VehicleHit { Side = SideOf(d), Window = -1 }; bool small = k <= VehicleShot.Heavy; float reach = small ? Jets ? 1f : 3f : Depth(k); var tp = p.Unturned(yaw, Ring.Z, false, Ring.X); var td = d.Unturned(yaw, Ring.Z, true);
            var met = new List<KeyValuePair<float, VehiclePart>>(); foreach (var z in Zones) { if (small && IsMan(z.Part)) continue; bool back = Behind((z.Z0 + z.Z1) / 2f); P3 q = back ? bp : p, way = back ? bd : d; float at = z.Turns ? z.Meets(tp, td) : z.Meets(q, way); if (at >= 0f && at <= reach && !(small && !Saddle && IsWheel(z.Part) && FromInside(z, q, way, at))) met.Add(new KeyValuePair<float, VehiclePart>(at, z.Part)); }
            met.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (var m in met) { if (h.Parts.Count > 1) break; if (!h.Parts.Contains(m.Value)) h.Parts.Add(m.Value); if (small && (IsWheel(m.Value) && (!Boat || Jets) || m.Value == VehiclePart.Engine || m.Value == VehiclePart.TrackL || StopsHeavy)) break; }      // no bullet goes on through thick armor
            if (h.Parts.Contains(VehiclePart.Engine)) h.Times = 1.5f; return h;
        }
        // A bullet that reaches a wheel from under the car: axles, springs and frame are in its way. So a burst that took one wheel off doesn't take the one across from it as well.
        static bool FromInside(VehicleZone z, P3 p, P3 d, float at) { float x = p.X + d.X * at; return z.X0 > 0f ? d.X > 0f && x < z.X0 + .03f : z.X1 < 0f && d.X < 0f && x > z.X1 - .03f; }
        // Under how high a roof a seat is, by the metal boxes over it; none = -1. And how much smaller somebody must be to fit: tall = from his hips to the top of his helmet.
        public float Ceiling;                                      // where the roof really begins, for those whose roof box is thicker than the metal; 0 = the box
        public float RoofOver(P3 seat)
        {
            if (Heli != null && Heli.Roofs != null) for (int i = 0; i < Heli.Seats.Length; i++) if ((Heli.Seats[i] - seat).Length < .2f) return Heli.Roofs[i];
            float low = -1f; foreach (var b in Boxes) if (b.On == VehicleOn.Hull && !b.Pass && !b.Name.StartsWith("cover") && b.Y0 > seat.Y + .6f && seat.X > b.X0 && seat.X < b.X1 && seat.Z > b.Z0 && seat.Z < b.Z1 && (low < 0f || b.Y0 < low)) low = b.Y0;
            if (Heli != null) foreach (var b in Boxes) if (b.Name.StartsWith("glass") && b.Tilt == 0f && b.Y1 > seat.Y + .6f && seat.X > b.X0 && seat.X < b.X1 && seat.Z > b.Z0 && seat.Z < b.Z1 && (low < 0f || b.Y1 - .03f < low)) low = b.Y1 - .03f;      // a canopy: its box is as thick as the glass bulges, the glass is its top
            return low > 0f && Ceiling > 0f ? Ceiling : low;
        }
        public static float Shrink(float hips, float tall, float roof) { return Math.Max(.8f, Math.Min(1f, (roof - .01f - hips) / tall)); }
        public const float RimUsual = .227f;      // the steering wheel of the game's jeep: middle to rim
        // ---- how fast. The game has no top speed for a car: it goes as fast as its push and the drag allow, its jeep 132 km/h. Ours ends at the real one's (jeep and Humvee 105, UAZ 100, LMTV 94, Ural 82, Stryker 97, BTR-80 80).
        // The share of the push at that speed: all of it until close to the top, so that hills cost no more than before; at the top just what holds it there. `flat`: what push and drag alone would give. 0 = no end.
        public float TopKmh;
        public float Throttle(float kmh, float flat)
        {
            if (TopKmh <= 0f || flat <= TopKmh) return 1f; float from = .85f * TopKmh, hold = TopKmh / flat; if (kmh <= from) return 1f;
            return kmh <= TopKmh ? 1f - (1f - hold) * (kmh - from) / (TopKmh - from) : Math.Max(0f, hold * (1f - (kmh - TopKmh) / (.05f * TopKmh)));
        }

        // ---- its weight and its springs. Left alone, the engine puts the weight where the colliders are, and most of those are the seats' doors: the jeep's hung .74 m behind its middle, its front wheels carried next to nothing, and it galloped (Nick, 2 Jan 2027).
        // So it lies where every spring carries its share, low enough for the track; `Spread`: the square of how far it reaches around each axis, never closer than the wheels, or one end throws the other up.
        public P3 Weight { get { float z = 0f, all = 0f; for (int i = 0; i < Axles.Length; i++) { float c = Carry != null ? Carry[i] : 1f; z += c * Axles[i]; all += c; } return new P3(0f, Math.Min(.88f, .9f * WheelX) - Steady, z / all); } }
        public P3 Spread
        {
            get
            {
                float mid = Weight.Z, pitch = 0f, all = 0f; for (int i = 0; i < Axles.Length; i++) { float c = Carry != null ? Carry[i] : 1f; pitch += c * (Axles[i] - mid) * (Axles[i] - mid); all += c; }
                return new P3(Math.Max(pitch / all, (Long * Long + 1f) / 12f), (Long * Long + Wide * Wide) / 12f, Math.Max(WheelX * WheelX, (Wide * Wide + 1f) / 12f));
            }
        }
        // The game's jeep has a spring of .2 m on a wheel of .58; a smaller wheel gets a longer one, so that it reaches as far down. And twice the damping, shared by all axles.
        public float Spring { get { return Math.Max(.2f, .78f - WheelR); } } public float Damping { get { return 2f * 2f / Axles.Length; } }
        public P3 WheelAt(int i) { if (Bike != null) return Bike.At[i]; if (Boat) return ChamberAt[i]; if (Tracked) return Tracks[i]; int n = Axles.Length; return new P3(i < n ? -WheelX : WheelX, WheelY, Axles[i % n]); }
        // The wheel an explosion takes: the nearest one whose tire is within reach.
        public VehiclePart WheelNear(P3 p, float reach)
        {
            var best = VehiclePart.None; for (int i = 0; i < Axles.Length * 2; i++) { float far = (p - WheelAt(i)).Length - WheelR; if (far <= reach) { reach = far; best = VehiclePart.Wheel0 + i; } } return best;
        }

        static VehicleZone Zone(VehiclePart part, int x0, int x1, int y0, int y1, int z0, int z1, bool turns = false) { return new VehicleZone(part, turns, x0, x1, y0, y1, z0, z1); }

        // ---------- yours: the Humvee ----------
        // Look approved by Nick, 2 Jan 2027, with the plates around the gunner. Sheet metal stops a rifle, not a .50; the side windows are open, the windshield is glass. humvee.py, in docs/vehicles/source of the project files.
        static VehicleZone[] HumveeZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -480, 480, 645, 1175, 880, 2120), Zone(VehiclePart.Fuel, -540, 540, 625, 945, -2300, -1900), Zone(VehiclePart.Gunner, -240, 240, 965, 2725, -690, -310, true),
                Zone(VehiclePart.Driver, -900, -470, 760, 1710, -120, 420), Zone(VehiclePart.Passenger1, 470, 900, 760, 1710, -120, 420), Zone(VehiclePart.Passenger2, -900, -470, 760, 1710, -1000, -460), Zone(VehiclePart.Passenger3, 470, 900, 760, 1710, -1000, -460),
                Zone(VehiclePart.Wheel0, -1068, -750, 0, 940, 1181, 2121), Zone(VehiclePart.Wheel1, -1068, -750, 0, 940, -2121, -1181), Zone(VehiclePart.Wheel2, 750, 1068, 0, 940, 1181, 2121), Zone(VehiclePart.Wheel3, 750, 1068, 0, 940, -2121, -1181),
            };
        }
        static VehicleBox[] HumveeBoxes()
        {
            VehicleOn h = VehicleOn.Hull, t = VehicleOn.Turret; return new[]
            {
                new VehicleBox("floor", h, -.74f, .74f, .56f, .78f, -2.35f, 2.1f, thin: 1), new VehicleBox("side L", h, -1.08f, -.95f, .5f, 1.25f, -1.12f, .98f, thin: 1), new VehicleBox("side R", h, .95f, 1.08f, .5f, 1.25f, -1.12f, .98f, thin: 1),
                new VehicleBox("front post L", h, -1.06f, -.92f, 1.25f, 1.7f, .55f, .8f, thin: 1), new VehicleBox("front post R", h, .92f, 1.06f, 1.25f, 1.7f, .55f, .8f, thin: 1), new VehicleBox("middle post L", h, -1.06f, -.95f, 1.25f, 1.7f, -.34f, -.05f, thin: 1), new VehicleBox("middle post R", h, .95f, 1.06f, 1.25f, 1.7f, -.34f, -.05f, thin: 1),
                new VehicleBox("rear post L", h, -1.06f, -.95f, 1.25f, 1.7f, -1.12f, -.85f, thin: 1), new VehicleBox("rear post R", h, .95f, 1.06f, 1.25f, 1.7f, -1.12f, -.85f, thin: 1), new VehicleBox("roof", h, -1.02f, 1.02f, 1.735f, 1.84f, -1.07f, .81f, thin: 1),
                new VehicleBox("hood", h, -1.06f, 1.06f, 1.04f, 1.17f, 1.25f, 2.11f, thin: 1), new VehicleBox("hood back", h, -1.06f, 1.06f, 1.04f, 1.26f, .8f, 1.25f, thin: 1), new VehicleBox("cowl", h, -1f, 1f, 1.2f, 1.33f, .76f, .85f, thin: 1), new VehicleBox("grille", h, -.58f, .58f, .76f, 1.07f, 2.11f, 2.22f, thin: 2),
                new VehicleBox("fender L", h, -1.07f, -.74f, .84f, 1.05f, 2f, 2.11f, thin: 2), new VehicleBox("fender R", h, .74f, 1.07f, .84f, 1.05f, 2f, 2.11f, thin: 2), new VehicleBox("bumper", h, -.4f, .4f, .54f, .71f, 2.22f, 2.33f),
                new VehicleBox("load", h, -1.07f, 1.07f, 1f, 1.4f, -2.38f, -1.12f, thin: 1), new VehicleBox("load low", h, -.56f, .56f, .78f, 1f, -2.38f, -1.12f, thin: 1), new VehicleBox("lid", h, -1f, 1f, 1.44f, 1.56f, -2.31f, -1.07f, tilt: -12.4f, thin: 1), new VehicleBox("rear bumper", h, -.74f, .74f, .56f, .71f, -2.5f, -2.38f),
                new VehicleBox("engine box", h, -.3f, .3f, .78f, 1.04f, .95f, 2.05f, true), new VehicleBox("glass0", h, -.94f, -.044f, 1.35f, 1.7f, .765f, .81f, true, -6f, 2), new VehicleBox("glass1", h, .044f, .94f, 1.35f, 1.7f, .765f, .81f, true, -6f, 2),
                new VehicleBox("wheel box0", h, -1.07f, -.75f, .06f, .9f, 1.24f, 2.06f, true), new VehicleBox("wheel box1", h, -1.07f, -.75f, .06f, .9f, -2.06f, -1.24f, true), new VehicleBox("wheel box2", h, .75f, 1.07f, .06f, .9f, 1.24f, 2.06f, true), new VehicleBox("wheel box3", h, .75f, 1.07f, .06f, .9f, -2.06f, -1.24f, true),
                new VehicleBox("plate L", t, -.53f, -.13f, 1.9f, 2.45f, .34f, .5f, true), new VehicleBox("plate R", t, .13f, .53f, 1.9f, 2.45f, .34f, .5f, true), new VehicleBox("plate side L", t, -.53f, -.51f, 1.9f, 2.3f, -.42f, .34f, true), new VehicleBox("plate side R", t, .51f, .53f, 1.9f, 2.3f, -.42f, .34f, true),
            };
        }
        public static readonly VehicleSpec Humvee = new VehicleSpec
        {
            Id = "humvee", Name = "HUMVEE", Model = "humvee", Car = true, Under = .734f, Health = 1300f, FireHurts = 50f, Cabin = true, Crew = 5,
            WheelX = .909f, WheelY = .47f, Axles = new[] { 1.651f, -1.651f }, WheelR = .47f, HubR = .145f, Panes = 2, Windows = new VehicleWindow[0], TopKmh = 105f, Steering = new P3(-.69f, 1.165f, .56f), SteerRim = .2f, SteerTilt = 28f,
            Seats = new[] { new P3(-.69f, .77f, .09f), new P3(.69f, .77f, .09f), new P3(-.69f, .77f, -.79f), new P3(.69f, .77f, -.79f) },
            Ring = new P3(0f, 1.8f, -.19f), RoofGun = new P3(0f, 2.21f, .24f), RoofGunner = new P3(0f, .965f, -.51f), RoofGunMount = "m2", EyeUp = .05f,
            TurretY = 1.85f, Zones = HumveeZones(), Boxes = HumveeBoxes(), Wide = 2.16f, Long = 4.8f, Smoke = new P3(0f, 1.25f, 1.5f), AmmoFire = new P3(0f, 1f, -2.1f),
        };

        // ---------- the enemy's: the UAZ ----------
        // Look and weak spots approved by Nick the same day. Thin metal everywhere: a rifle goes through the doors. No roof, a tank on each side under the seats, the DShK on a post over a raised deck. uaz.py.
        static VehicleZone[] UazZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -330, 330, 560, 1130, 720, 1560), Zone(VehiclePart.Fuel, -760, -260, 520, 760, -330, 300), Zone(VehiclePart.Fuel, 260, 760, 520, 760, -330, 300), Zone(VehiclePart.Gunner, -240, 240, 830, 2580, -1330, -970, true),
                Zone(VehiclePart.Driver, -600, -170, 820, 1720, -330, 200), Zone(VehiclePart.Passenger1, 170, 600, 820, 1720, -330, 200),
                Zone(VehiclePart.Wheel0, -834, -618, 0, 770, 805, 1575), Zone(VehiclePart.Wheel1, -834, -618, 0, 770, -1575, -805), Zone(VehiclePart.Wheel2, 618, 834, 0, 770, 805, 1575), Zone(VehiclePart.Wheel3, 618, 834, 0, 770, -1575, -805),
            };
        }
        static VehicleBox[] UazBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("floor", h, -.6f, .6f, .5f, .82f, -2.05f, .56f, thin: 2), new VehicleBox("side L", h, -.89f, -.77f, .5f, 1.25f, -.73f, .73f, thin: 2), new VehicleBox("side R", h, .77f, .89f, .5f, 1.25f, -.73f, .73f, thin: 2),
                new VehicleBox("rear side L", h, -.88f, -.77f, .87f, 1.25f, -2.05f, -.73f, thin: 2), new VehicleBox("rear side R", h, .77f, .88f, .87f, 1.25f, -2.05f, -.73f, thin: 2), new VehicleBox("rear corner L", h, -.88f, -.6f, .56f, .87f, -2.05f, -1.66f, thin: 2), new VehicleBox("rear corner R", h, .6f, .88f, .56f, .87f, -2.05f, -1.66f, thin: 2),
                new VehicleBox("tailgate", h, -.77f, .77f, .82f, 1.25f, -2.05f, -2.01f, thin: 2), new VehicleBox("hood", h, -.6f, .6f, .84f, 1.14f, .56f, 1.83f, thin: 2), new VehicleBox("front low", h, -.55f, .55f, .56f, .84f, 1.66f, 1.83f, thin: 2),
                new VehicleBox("fender L", h, -.89f, -.6f, .87f, 1.06f, .73f, 1.83f, thin: 2), new VehicleBox("fender R", h, .6f, .89f, .87f, 1.06f, .73f, 1.83f, thin: 2), new VehicleBox("front corner L", h, -.89f, -.55f, .6f, .87f, 1.67f, 1.83f, thin: 2), new VehicleBox("front corner R", h, .55f, .89f, .6f, .87f, 1.67f, 1.83f, thin: 2),
                new VehicleBox("dashboard", h, -.8f, .8f, 1.06f, 1.26f, .5f, .6f, thin: 2), new VehicleBox("bumper", h, -.88f, .88f, .59f, .7f, 1.83f, 1.94f, thin: 1), new VehicleBox("spare box", h, .0f, .71f, .58f, 1.28f, -2.31f, -2.09f, thin: 1),
                new VehicleBox("engine box", h, -.17f, .17f, .56f, 1.04f, .78f, 1.45f, true), new VehicleBox("glass0", h, -.666f, -.024f, 1.3f, 1.82f, .44f, .48f, true, -18f, 2), new VehicleBox("glass1", h, .024f, .666f, 1.3f, 1.82f, .44f, .48f, true, -18f, 2),
                new VehicleBox("wheel box0", h, -.834f, -.618f, .05f, .72f, .86f, 1.52f, true), new VehicleBox("wheel box1", h, -.834f, -.618f, .05f, .72f, -1.52f, -.86f, true), new VehicleBox("wheel box2", h, .618f, .834f, .05f, .72f, .86f, 1.52f, true), new VehicleBox("wheel box3", h, .618f, .834f, .05f, .72f, -1.52f, -.86f, true),
            };
        }
        public static readonly VehicleSpec Uaz = new VehicleSpec
        {
            Id = "uaz", Name = "UAZ-469", Model = "uaz", Car = true, Under = .734f, Health = 1000f, FireHurts = 50f, Crew = 3,
            WheelX = .726f, WheelY = .385f, Axles = new[] { 1.19f, -1.19f }, WheelR = .385f, HubR = .135f, Panes = 2, Windows = new VehicleWindow[0], TopKmh = 100f, Steering = new P3(-.38f, 1.17f, .37f), SteerRim = .19f, SteerTilt = 34f,
            Seats = new[] { new P3(-.38f, .83f, -.13f), new P3(.38f, .83f, -.13f) }, EyeAhead = .125f,
            Ring = new P3(0f, 1.75f, -.64f), RoofGun = new P3(0f, 2.075f, -.39f), RoofGunner = new P3(0f, .83f, -1.15f), RoofGunMount = "dshk", Aside = 110f, GunUp = 45f, GunDown = 15f, EyeUp = .2f,
            TurretY = 1.9f, Zones = UazZones(), Boxes = UazBoxes(), Wide = 1.79f, Long = 4.03f, Smoke = new P3(0f, 1.2f, 1.2f), AmmoFire = new P3(0f, .9f, 0f),
        };

        // ---------- yours, without a gun: the Willys jeep ----------
        // Nick, 2 Jan 2027: "a classic G-503 Willy's jeep"; look and plain olive drab approved the same day. Everyone sits in the open, thin metal everywhere, one tank under the driver's seat as in the real one. jeep.py.
        // Two models: windshield up and four people, or folded on the hood with our M2 on a post and three. They differ in glass, back seat and far version only.
        static VehicleZone[] JeepZones(bool gun)
        {
            var l = new List<VehicleZone>
            {
                Zone(VehiclePart.Engine, -230, 230, 520, 1030, 560, 1200), Zone(VehiclePart.Fuel, -560, -130, 470, 655, -440, 20), Zone(VehiclePart.Driver, -550, -140, 690, 1590, -520, 0), Zone(VehiclePart.Passenger1, 140, 550, 690, 1590, -520, 0),
                Zone(VehiclePart.Wheel0, -702, -543, 0, 720, 656, 1376), Zone(VehiclePart.Wheel1, -702, -543, 0, 720, -1376, -656), Zone(VehiclePart.Wheel2, 543, 702, 0, 720, 656, 1376), Zone(VehiclePart.Wheel3, 543, 702, 0, 720, -1376, -656),
            };
            if (gun) l.Add(Zone(VehiclePart.Gunner, -240, 240, 470, 2230, -1250, -890, true)); else { l.Add(Zone(VehiclePart.Passenger2, -440, -20, 710, 1610, -1450, -930)); l.Add(Zone(VehiclePart.Passenger3, 20, 440, 710, 1610, -1450, -930)); }
            return l.ToArray();
        }
        static VehicleBox[] JeepBoxes(bool gun)
        {
            VehicleOn h = VehicleOn.Hull; var l = new List<VehicleBox>
            {
                new VehicleBox("floor", h, -.7f, .7f, .42f, .47f, -.52f, .45f, thin: 2), new VehicleBox("floor rear", h, -.45f, .45f, .42f, .47f, -1.58f, -.52f, thin: 2), new VehicleBox("firewall", h, -.69f, .69f, .47f, 1f, .41f, .45f, thin: 2), new VehicleBox("cowl", h, -.7f, .7f, 1f, 1.086f, .2f, .45f, thin: 2),
                new VehicleBox("sill L", h, -.722f, -.68f, .44f, .704f, -.52f, .19f, thin: 2), new VehicleBox("sill R", h, .68f, .722f, .44f, .704f, -.52f, .19f, thin: 2), new VehicleBox("front side L", h, -.722f, -.68f, .44f, 1f, .19f, .45f, thin: 2), new VehicleBox("front side R", h, .68f, .722f, .44f, 1f, .19f, .45f, thin: 2),
                new VehicleBox("rear side L", h, -.722f, -.68f, .86f, 1f, -1.59f, -.52f, thin: 2), new VehicleBox("rear side R", h, .68f, .722f, .86f, 1f, -1.59f, -.52f, thin: 2), new VehicleBox("middle side L", h, -.722f, -.68f, .44f, .86f, -.64f, -.52f, thin: 2), new VehicleBox("middle side R", h, .68f, .722f, .44f, .86f, -.64f, -.52f, thin: 2),
                new VehicleBox("rear corner L", h, -.722f, -.45f, .62f, .86f, -1.59f, -1.39f, thin: 2), new VehicleBox("rear corner R", h, .45f, .722f, .62f, .86f, -1.59f, -1.39f, thin: 2), new VehicleBox("wheel arch L", h, -.702f, -.455f, .8f, .862f, -1.54f, -.6f, thin: 2), new VehicleBox("wheel arch R", h, .455f, .702f, .8f, .862f, -1.54f, -.6f, thin: 2),
                new VehicleBox("back", h, -.7f, .7f, .56f, 1f, -1.6f, -1.56f, thin: 2), new VehicleBox("hood", h, -.55f, .55f, .88f, 1.06f, .45f, 1.31f, thin: 2), new VehicleBox("grille", h, -.44f, .44f, .55f, 1.03f, 1.305f, 1.33f, thin: 2), new VehicleBox("bumper", h, -.665f, .665f, .464f, .576f, 1.545f, 1.603f, thin: 1),
                new VehicleBox("fender L", h, -.786f, -.47f, .82f, .88f, .45f, 1.32f, thin: 2), new VehicleBox("fender R", h, .47f, .786f, .82f, .88f, .45f, 1.32f, thin: 2), new VehicleBox("frame L", h, -.372f, -.3f, .484f, .574f, 1.33f, 1.545f, thin: 1), new VehicleBox("frame R", h, .3f, .372f, .484f, .574f, 1.33f, 1.545f, thin: 1),
                new VehicleBox("spare box", h, .01f, .65f, .55f, 1.19f, -1.79f, -1.63f, thin: 1), new VehicleBox("engine box", h, -.17f, .17f, .54f, .98f, .62f, 1.15f, true),
                new VehicleBox("wheel box0", h, -.702f, -.543f, .05f, .67f, .706f, 1.326f, true), new VehicleBox("wheel box1", h, -.702f, -.543f, .05f, .67f, -1.326f, -.706f, true), new VehicleBox("wheel box2", h, .543f, .702f, .05f, .67f, .706f, 1.326f, true), new VehicleBox("wheel box3", h, .543f, .702f, .05f, .67f, -1.326f, -.706f, true),
            };
            if (gun) { l.Add(new VehicleBox("glass0", h, -.616f, -.028f, 1.09f, 1.12f, .614f, .976f, true, 0f, 2)); l.Add(new VehicleBox("glass1", h, .028f, .616f, 1.09f, 1.12f, .614f, .976f, true, 0f, 2)); }
            else { l.Add(new VehicleBox("glass0", h, -.616f, -.028f, 1.304f, 1.667f, .145f, .175f, true, -11f, 2)); l.Add(new VehicleBox("glass1", h, .028f, .616f, 1.304f, 1.667f, .145f, .175f, true, -11f, 2)); }
            return l.ToArray();
        }
        static VehicleSpec Willys(bool gun)
        {
            var s = new VehicleSpec
            {
                Id = gun ? "jeepgun" : "jeep", Name = gun ? "WILLYS JEEP M2" : "WILLYS JEEP", Model = gun ? "jeepgun" : "jeep", Car = true, Under = .734f, Health = 800f, FireHurts = 40f, Crew = gun ? 3 : 4,
                WheelX = .6225f, WheelY = .36f, Axles = new[] { 1.016f, -1.016f }, WheelR = .36f, HubR = .111f, Panes = 2, Windows = new VehicleWindow[0], TopKmh = 105f, Steering = new P3(-.345f, 1.15f, -.06f), SteerRim = .208f, SteerTilt = 48f,
                Ring = new P3(0f, 1.4f, -.56f), TurretY = 1.5f, Zones = JeepZones(gun), Boxes = JeepBoxes(gun), Wide = 1.575f, Long = 3.4f, Smoke = new P3(0f, 1.1f, .9f), AmmoFire = new P3(-.345f, .8f, -.2f),
                Seats = gun ? new[] { new P3(-.345f, .7f, -.385f), new P3(.345f, .7f, -.385f) } : new[] { new P3(-.345f, .7f, -.385f), new P3(.345f, .7f, -.385f), new P3(-.235f, .72f, -1.31f), new P3(.235f, .72f, -1.31f) }, Floor = .47f, EyeAhead = .125f,      // the game's men sit about .1 m ahead of their seat: this is their backs against the backrest (Nick, in the game: head and rifle through the windshield)
            };
            if (gun) { s.RoofGun = new P3(0f, 1.72f, -.31f); s.RoofGunner = new P3(0f, .47f, -1.07f); s.RoofGunMount = "m2"; s.Aside = 80f;      // the gun on an arm in front of the post, as on the UAZ; farther round he would stand in the front seats
                s.GunUp = 45f; s.GunDown = 15f; s.EyeUp = .2f; }
            return s;
        }
        public static readonly VehicleSpec Jeep = Willys(false), JeepGun = Willys(true);

        // ---------- trucks: the LMTV (yours) and the Ural-4320 (the enemy's) ----------
        // Nick, 2 Jan 2027: "an LMTV transport truck and whatever the russian variant is". Driver, a passenger and ten on two benches, no gun. Thin metal everywhere, canvas that hides and stops nothing; the bed's floor, frame, spare wheel
        // and batteries stop a rifle. People: Passenger1 beside the driver, 2 to 6 on the left bench from front to rear, 7 to 11 on the right one. lmtv.py and ural.py on truck.py; boxes whose name starts with "cover" are the canvas.
        static VehicleZone[] LmtvZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -400, 400, 850, 1740, 1400, 2700), Zone(VehiclePart.Driver, -920, -460, 1580, 2590, 1600, 2060), Zone(VehiclePart.Fuel, 700, 1200, 640, 1120, 170, 1210), Zone(VehiclePart.Passenger1, 460, 920, 1580, 2590, 1600, 2060),
                Zone(VehiclePart.Passenger2, -1130, -670, 1775, 2675, -145, 315), Zone(VehiclePart.Passenger3, -1130, -670, 1775, 2675, -795, -335), Zone(VehiclePart.Passenger4, -1130, -670, 1775, 2675, -1445, -985), Zone(VehiclePart.Passenger5, -1130, -670, 1775, 2675, -2095, -1635), Zone(VehiclePart.Passenger6, -1130, -670, 1775, 2675, -2745, -2285),
                Zone(VehiclePart.Passenger7, 670, 1130, 1775, 2675, -145, 315), Zone(VehiclePart.Passenger8, 670, 1130, 1775, 2675, -795, -335), Zone(VehiclePart.Passenger9, 670, 1130, 1775, 2675, -1445, -985), Zone(VehiclePart.Passenger10, 670, 1130, 1775, 2675, -2095, -1635), Zone(VehiclePart.Passenger11, 670, 1130, 1775, 2675, -2745, -2285),
                Zone(VehiclePart.Wheel0, -1158, -762, 0, 1180, 1360, 2540), Zone(VehiclePart.Wheel1, -1158, -762, 0, 1180, -2540, -1360), Zone(VehiclePart.Wheel2, 762, 1158, 0, 1180, 1360, 2540), Zone(VehiclePart.Wheel3, 762, 1158, 0, 1180, -2540, -1360),
            };
        }
        static VehicleBox[] LmtvBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("cab floor L", h, -1.11f, -.43f, 1.2f, 1.262f, 1.38f, 3.16f, thin: 2), new VehicleBox("cab floor R", h, .43f, 1.11f, 1.2f, 1.262f, 1.38f, 3.16f, thin: 2), new VehicleBox("engine cover", h, -.43f, .43f, 1.262f, 1.74f, 1.385f, 2.56f, thin: 2), new VehicleBox("door L", h, -1.15f, -1.11f, 1.46f, 1.96f, 1.356f, 2.33f, thin: 2), new VehicleBox("door R", h, 1.11f, 1.15f, 1.46f, 1.96f, 1.356f, 2.33f, thin: 2), new VehicleBox("door front L", h, -1.15f, -1.11f, 1.222f, 1.96f, 2.33f, 3.11f, thin: 2), new VehicleBox("door front R", h, 1.11f, 1.15f, 1.222f, 1.96f, 2.33f, 3.11f, thin: 2),
                new VehicleBox("rear post L", h, -1.12f, -1f, 1.96f, 2.7f, 1.346f, 1.53f, thin: 2), new VehicleBox("rear post R", h, 1f, 1.12f, 1.96f, 2.7f, 1.346f, 1.53f, thin: 2), new VehicleBox("middle post L", h, -1.12f, -1f, 1.96f, 2.7f, 1.976f, 2.146f, thin: 2), new VehicleBox("middle post R", h, 1f, 1.12f, 1.96f, 2.7f, 1.976f, 2.146f, thin: 2), new VehicleBox("front post L", h, -1.06f, -.94f, 1.96f, 2.68f, 3.02f, 3.09f, tilt: -19.7f, thin: 2), new VehicleBox("front post R", h, .94f, 1.06f, 1.96f, 2.68f, 3.02f, 3.09f, tilt: -19.7f, thin: 2), new VehicleBox("roof", h, -1.02f, 1.02f, 2.72f, 2.8f, 1.35f, 2.9f, thin: 2), new VehicleBox("cab back", h, -1.13f, 1.13f, 1.47f, 2.72f, 1.346f, 1.38f, thin: 2),
                new VehicleBox("front", h, -1.05f, 1.05f, 1.178f, 1.93f, 3.15f, 3.22f, thin: 2), new VehicleBox("bumper", h, -1.2f, 1.2f, .79f, 1.178f, 3.07f, 3.386f), new VehicleBox("step L", h, -1.184f, -.93f, .78f, 1.225f, 2.59f, 3.07f, thin: 2), new VehicleBox("step R", h, .93f, 1.184f, .78f, 1.225f, 2.59f, 3.07f, thin: 2), new VehicleBox("fuel tank", h, .7f, 1.2f, .64f, 1.12f, .17f, 1.21f, thin: 2), new VehicleBox("tool box", h, .72f, 1.2f, 1.18f, 1.4f, .76f, 1.29f, thin: 2), new VehicleBox("battery box", h, -1.19f, -.72f, .64f, 1.262f, -.12f, .69f, thin: 1),
                new VehicleBox("frame L", h, -.47f, -.39f, .93f, 1.18f, -3.06f, 3.07f, thin: 1), new VehicleBox("frame R", h, .39f, .47f, .93f, 1.18f, -3.06f, 3.07f, thin: 1), new VehicleBox("rear bumper", h, -.5f, .5f, .93f, 1.18f, -3.11f, -3f, thin: 1), new VehicleBox("air filter", h, -1.15f, -.79f, 1.53f, 1.91f, .77f, 1.15f, thin: 2), new VehicleBox("air intake", h, -1.1f, -.86f, 1.91f, 2.8f, .85f, 1.09f, thin: 2), new VehicleBox("spare box", h, .06f, 1.24f, 1.42f, 2.6f, .832f, 1.228f, thin: 1),
                new VehicleBox("bed floor", h, -1.196f, 1.196f, 1.29f, 1.42f, -3.154f, .725f, thin: 1), new VehicleBox("bed side L", h, -1.21f, -1.166f, 1.42f, 1.955f, -3.154f, .725f, thin: 2), new VehicleBox("bed side R", h, 1.166f, 1.21f, 1.42f, 1.955f, -3.154f, .725f, thin: 2), new VehicleBox("bed rail L", h, -1.21f, -1.17f, 2.17f, 2.47f, -3.154f, .725f, thin: 2), new VehicleBox("bed rail R", h, 1.17f, 1.21f, 2.17f, 2.47f, -3.154f, .725f, thin: 2), new VehicleBox("tailgate", h, -1.17f, 1.17f, 1.42f, 1.955f, -3.17f, -3.12f, thin: 2), new VehicleBox("headboard", h, -1.17f, 1.17f, 1.42f, 1.955f, .69f, .725f, thin: 2),
                new VehicleBox("cover side L", h, -1.222f, -1.19f, 1.955f, 3.12f, -3.148f, .719f, thin: 2), new VehicleBox("cover side R", h, 1.19f, 1.222f, 1.955f, 3.12f, -3.148f, .719f, thin: 2), new VehicleBox("cover top", h, -1.216f, 1.216f, 3.16f, 3.28f, -3.148f, .719f, thin: 2), new VehicleBox("cover front", h, -1.19f, 1.19f, 1.955f, 3.16f, .7f, .719f, thin: 2),
                new VehicleBox("engine box", h, -.26f, .26f, .86f, 1.45f, 1.48f, 2.5f, true), new VehicleBox("glass0", h, -.95f, .95f, 1.961f, 2.653f, 3.04f, 3.075f, true, tilt: -19.7f, thin: 2), new VehicleBox("glass1", h, -1.1f, -1.04f, 2.036f, 2.61f, 1.53f, 3.02f, true, thin: 2), new VehicleBox("glass2", h, 1.04f, 1.1f, 2.036f, 2.61f, 1.53f, 3.02f, true, thin: 2), new VehicleBox("wheel box0", h, -1.157f, -.762f, .08f, 1.1f, 1.439f, 2.461f, true), new VehicleBox("wheel box1", h, -1.157f, -.762f, .08f, 1.1f, -2.461f, -1.439f, true), new VehicleBox("wheel box2", h, .762f, 1.157f, .08f, 1.1f, 1.439f, 2.461f, true), new VehicleBox("wheel box3", h, .762f, 1.157f, .08f, 1.1f, -2.461f, -1.439f, true),
            };
        }
        static VehicleZone[] UralZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -420, 420, 900, 1780, 1720, 3080), Zone(VehiclePart.Driver, -790, -330, 1470, 2450, 700, 1160), Zone(VehiclePart.Fuel, -1205, -715, 700, 1170, -470, 560), Zone(VehiclePart.Fuel, 760, 1180, 760, 1160, 20, 520), Zone(VehiclePart.Passenger1, 330, 790, 1470, 2450, 700, 1160),
                Zone(VehiclePart.Passenger2, -1140, -680, 1760, 2660, -935, -475), Zone(VehiclePart.Passenger3, -1140, -680, 1760, 2660, -1585, -1125), Zone(VehiclePart.Passenger4, -1140, -680, 1760, 2660, -2235, -1775), Zone(VehiclePart.Passenger5, -1140, -680, 1760, 2660, -2885, -2425), Zone(VehiclePart.Passenger6, -1140, -680, 1760, 2660, -3535, -3075),
                Zone(VehiclePart.Passenger7, 680, 1140, 1760, 2660, -935, -475), Zone(VehiclePart.Passenger8, 680, 1140, 1760, 2660, -1585, -1125), Zone(VehiclePart.Passenger9, 680, 1140, 1760, 2660, -2235, -1775), Zone(VehiclePart.Passenger10, 680, 1140, 1760, 2660, -2885, -2425), Zone(VehiclePart.Passenger11, 680, 1140, 1760, 2660, -3535, -3075),
                Zone(VehiclePart.Wheel0, -1188, -812, 0, 1260, 1482, 2742), Zone(VehiclePart.Wheel1, -1188, -812, 0, 1260, -2043, -783), Zone(VehiclePart.Wheel2, -1188, -812, 0, 1260, -3443, -2183), Zone(VehiclePart.Wheel3, 812, 1188, 0, 1260, 1482, 2742), Zone(VehiclePart.Wheel4, 812, 1188, 0, 1260, -2043, -783), Zone(VehiclePart.Wheel5, 812, 1188, 0, 1260, -3443, -2183),
            };
        }
        static VehicleBox[] UralBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("cab floor", h, -1.046f, 1.046f, 1.13f, 1.185f, .6f, 1.44f, thin: 2), new VehicleBox("door L", h, -1.08f, -1.046f, 1.13f, 1.985f, .582f, 1.44f, thin: 2), new VehicleBox("door R", h, 1.046f, 1.08f, 1.13f, 1.985f, .582f, 1.44f, thin: 2), new VehicleBox("rear post L", h, -1.07f, -.97f, 1.985f, 2.49f, .582f, .79f, thin: 2), new VehicleBox("rear post R", h, .97f, 1.07f, 1.985f, 2.49f, .582f, .79f, thin: 2), new VehicleBox("front post L", h, -1.06f, -.95f, 1.985f, 2.46f, 1.31f, 1.35f, tilt: -22f, thin: 2), new VehicleBox("front post R", h, .95f, 1.06f, 1.985f, 2.46f, 1.31f, 1.35f, tilt: -22f, thin: 2), new VehicleBox("roof", h, -.98f, .98f, 2.49f, 2.67f, .574f, 1.56f, thin: 2), new VehicleBox("cab back", h, -1.07f, 1.07f, 1.15f, 2.5f, .574f, .604f, thin: 2), new VehicleBox("firewall", h, -1.046f, 1.046f, 1.185f, 1.96f, 1.425f, 1.56f, thin: 2), new VehicleBox("cowl", h, -1f, 1f, 1.76f, 2f, 1.56f, 1.716f, thin: 2),
                new VehicleBox("hood", h, -.72f, .72f, 1.5f, 1.98f, 1.716f, 2.3f, thin: 2), new VehicleBox("hood front", h, -.58f, .58f, 1.48f, 1.86f, 2.3f, 3.15f, thin: 2), new VehicleBox("grille", h, -.486f, .486f, 1.186f, 1.706f, 3.15f, 3.196f, thin: 2), new VehicleBox("bumper", h, -1.25f, 1.25f, .916f, 1.118f, 3.13f, 3.364f, thin: 1), new VehicleBox("fender L", h, -1.222f, -.5f, 1.49f, 1.524f, 1.86f, 3.15f, thin: 2), new VehicleBox("fender R", h, .5f, 1.222f, 1.49f, 1.524f, 1.86f, 3.15f, thin: 2), new VehicleBox("mudguard L", h, -1.222f, -.78f, 1.2f, 1.5f, 1.58f, 1.86f, thin: 2), new VehicleBox("mudguard R", h, .78f, 1.222f, 1.2f, 1.5f, 1.58f, 1.86f, thin: 2), new VehicleBox("headlamp L", h, -1.08f, -.5f, 1.13f, 1.49f, 3.06f, 3.1f, thin: 2), new VehicleBox("headlamp R", h, .5f, 1.08f, 1.13f, 1.49f, 3.06f, 3.1f, thin: 2),
                new VehicleBox("step L", h, -1.195f, -.8f, .72f, 1.13f, .67f, 1.23f, thin: 2), new VehicleBox("step R", h, .8f, 1.195f, .72f, 1.13f, .67f, 1.23f, thin: 2), new VehicleBox("fuel tank L", h, -1.205f, -.715f, .7f, 1.17f, -.47f, .56f, thin: 2), new VehicleBox("fuel tank R", h, .76f, 1.18f, .76f, 1.16f, .02f, .52f, thin: 2), new VehicleBox("tool box", h, .76f, 1.19f, .82f, 1.28f, -.56f, -.06f, thin: 2), new VehicleBox("air cleaner", h, .85f, 1.19f, 1.56f, 1.92f, 2.01f, 2.31f, thin: 2), new VehicleBox("air bottles", h, -.97f, -.31f, 1.2f, 1.68f, .21f, .45f, thin: 2), new VehicleBox("spare box", h, -.15f, 1.11f, 1.035f, 2.295f, .098f, .472f, thin: 1),
                new VehicleBox("frame L", h, -.44f, -.36f, .96f, 1.19f, -3.95f, 3.13f, thin: 1), new VehicleBox("frame R", h, .36f, .44f, .96f, 1.19f, -3.95f, 3.13f, thin: 1), new VehicleBox("rear bumper", h, -.46f, .46f, .96f, 1.19f, -3.96f, -3.9f, thin: 1), new VehicleBox("bed floor", h, -1.215f, 1.215f, 1.34f, 1.43f, -3.985f, -.025f, thin: 1), new VehicleBox("bed side L", h, -1.227f, -1.19f, 1.43f, 1.85f, -3.985f, -.025f, thin: 2), new VehicleBox("bed side R", h, 1.19f, 1.227f, 1.43f, 1.85f, -3.985f, -.025f, thin: 2), new VehicleBox("bed rail L", h, -1.225f, -1.195f, 1.905f, 2.3f, -3.985f, -.025f, thin: 2), new VehicleBox("bed rail R", h, 1.195f, 1.225f, 1.905f, 2.3f, -3.985f, -.025f, thin: 2), new VehicleBox("tailgate", h, -1.19f, 1.19f, 1.43f, 1.85f, -3.99f, -3.955f, thin: 2), new VehicleBox("headboard", h, -1.19f, 1.19f, 1.43f, 2.3f, -.06f, -.025f, thin: 2),
                new VehicleBox("cover side L", h, -1.246f, -1.215f, 1.85f, 2.72f, -3.979f, -.031f, thin: 2), new VehicleBox("cover side R", h, 1.215f, 1.246f, 1.85f, 2.72f, -3.979f, -.031f, thin: 2), new VehicleBox("cover top", h, -1.13f, 1.13f, 2.89f, 3.03f, -3.979f, -.031f, thin: 2), new VehicleBox("cover front", h, -1.2f, 1.2f, 2.3f, 2.89f, -.05f, -.031f, thin: 2),
                new VehicleBox("engine box", h, -.28f, .28f, .9f, 1.48f, 1.75f, 2.95f, true), new VehicleBox("glass0", h, -.87f, .87f, 1.985f, 2.462f, 1.61f, 1.64f, true, tilt: -21.3f, thin: 2), new VehicleBox("glass1", h, -1.045f, -.975f, 2.04f, 2.425f, .79f, 1.385f, true, thin: 2), new VehicleBox("glass2", h, .975f, 1.045f, 2.04f, 2.425f, .79f, 1.385f, true, thin: 2), new VehicleBox("wheel box0", h, -1.188f, -.812f, .08f, 1.18f, 1.566f, 2.658f, true), new VehicleBox("wheel box1", h, -1.188f, -.812f, .08f, 1.18f, -1.959f, -.867f, true), new VehicleBox("wheel box2", h, -1.188f, -.812f, .08f, 1.18f, -3.359f, -2.267f, true), new VehicleBox("wheel box3", h, .812f, 1.188f, .08f, 1.18f, 1.566f, 2.658f, true), new VehicleBox("wheel box4", h, .812f, 1.188f, .08f, 1.18f, -1.959f, -.867f, true), new VehicleBox("wheel box5", h, .812f, 1.188f, .08f, 1.18f, -3.359f, -2.267f, true),
            };
        }
        // Driver and passenger look ahead, the benches inward.
        static P3[] Benches(float cabX, float cabY, float cabZ, float x, float y, float first)
        {
            var l = new List<P3> { new P3(-cabX, cabY, cabZ), new P3(cabX, cabY, cabZ) }; foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 5; i++) l.Add(new P3(side * x, y, first - .65f * i)); return l.ToArray();
        }
        static readonly float[] BenchTurn = { 0f, 0f, 90f, 90f, 90f, 90f, 90f, -90f, -90f, -90f, -90f, -90f };
        public static readonly VehicleSpec Lmtv = new VehicleSpec
        {
            Id = "lmtv", Name = "LMTV", Model = "lmtv", Car = true, Under = .734f, Health = 1500f, FireHurts = 60f, Crew = 12, Cover = true, Pull = .75f, Turning = .8f,
            WheelX = .96f, WheelY = .59f, Axles = new[] { 1.95f, -1.95f }, WheelR = .59f, HubR = .215f, Panes = 3, Windows = new VehicleWindow[0], TopKmh = 94f, Steering = new P3(-.69f, 2.08f, 2.29f), SteerRim = .225f, SteerTilt = 52f,
            Seats = Benches(.69f, 1.62f, 1.83f, .9f, 1.815f, .085f), SeatTurn = BenchTurn, Ring = new P3(0f, 1.4f, 0f), TurretY = 2f, Zones = LmtvZones(), Boxes = LmtvBoxes(), Wide = 2.44f, Long = 6.6f, Smoke = new P3(0f, 1.45f, 3.25f), AmmoFire = new P3(.95f, 1.1f, .7f),
        };
        public static readonly VehicleSpec Ural = new VehicleSpec
        {
            Id = "ural", Name = "URAL-4320", Model = "ural", Car = true, Under = .734f, Health = 1500f, FireHurts = 60f, Crew = 12, Cover = true, Pull = .7f, Turning = .8f,
            WheelX = 1f, WheelY = .63f, Axles = new[] { 2.112f, -1.413f, -2.813f }, Carry = new[] { 1.5f, .75f, .75f }, WheelR = .63f, HubR = .225f, Panes = 3, Windows = new VehicleWindow[0], TopKmh = 82f, Steering = new P3(-.56f, 2f, 1.29f), SteerRim = .235f, SteerTilt = 40f,
            Seats = Benches(.56f, 1.51f, .93f, .91f, 1.77f, -.705f), SeatTurn = BenchTurn, Ring = new P3(0f, 1.4f, 0f), TurretY = 2f, Zones = UralZones(), Boxes = UralBoxes(), Wide = 2.5f, Long = 7.37f, Smoke = new P3(0f, 1.95f, 2.5f), AmmoFire = new P3(-.96f, 1.1f, .05f),
        };
    }

    internal sealed partial class VehicleState
    {
        // How much each thing of a car stands: points, a rifle's bullet 1, a .50 caliber 4, a small shell 6; anything bigger breaks it at once. A track and a main gun only count for small shells.
        public const float WheelHolds = 8f, EngineHolds = 16f, FuelHolds = 10f, TrackHolds = 24f, GunHolds = 24f;
        public readonly bool[] Wheel; readonly float[] worn; float engineWorn, fuelWorn, gunWorn, ammoWorn;      // Wheel: true = it is off
        public int WheelsOff { get { int n = 0; foreach (bool w in Wheel) if (w) n++; return n; } }
        // How fast it still is: one wheel of four less, half; one of six, two thirds (1 - 2/6). With half of them gone it lies there.
        public float Pace { get { int n = WheelsOff; return Spec.Bike != null ? BikePace : Spec.Boat ? BoatPace : Spec.Sled ? 1f - .15f * n : n == 0 ? 1f : Math.Max(0f, 1f - 2f * n / Wheel.Length); } }
        string WheelName(int i) { if (Spec.Bike != null) return BikeWheel(i); if (Spec.Jets) return jet[i] + " waterjet"; if (Spec.Boat) return chamber[i] + " chamber"; if (Spec.Sled) return (i == 0 ? "Left" : "Right") + " ski"; int axles = Wheel.Length / 2, a = i % axles; return (a == 0 ? "Front " : a == axles - 1 ? "Rear " : "Middle ") + (i < axles ? "left" : "right") + (Spec.Tracked ? " track" : " wheel"); }

        // A hit on one of a car's parts; what broke in a few words, null = it holds.
        public string Wear(VehiclePart p, VehicleShot k, float now)
        {
            if (p == VehiclePart.Radar) return WearRadar(k, now); bool wheel = VehicleSpec.IsWheel(p), track = p == VehiclePart.TrackL || p == VehiclePart.TrackR, gun = p == VehiclePart.Gun, ammo = p == VehiclePart.Ammo; int i = wheel ? p - VehiclePart.Wheel0 : p == VehiclePart.TrackR ? 1 : Spec.Sled ? SledTrack : 0;
            if (wheel && (i >= Wheel.Length || Wheel[i]) || track && (Spec.Car && !(Spec.Sled && p == VehiclePart.TrackL) || (p == VehiclePart.TrackL ? TrackL : TrackR)) || gun && Gun || ammo && Ammo || !wheel && !track && !gun && !ammo && p != VehiclePart.Engine && p != VehiclePart.Fuel) return null;
            float holds = wheel ? Spec.Tires : track ? Spec.Belt : gun || ammo ? GunHolds : p == VehiclePart.Engine ? Spec.Motor : Spec.Tank, add = k == VehicleShot.Bullet ? 1f : k == VehicleShot.Heavy ? 4f : k == VehicleShot.Cannon ? 6f : holds; Hurt = now;
            float had = wheel || track ? worn[i] += add : gun ? gunWorn += add : ammo ? ammoWorn += add : p == VehiclePart.Engine ? engineWorn += add : fuelWorn += add; if (had < holds) return null;
            if (wheel || track) worn[i] = 0f; else if (gun) gunWorn = 0f; else if (ammo) ammoWorn = 0f; else if (p == VehiclePart.Engine) engineWorn = 0f; else fuelWorn = 0f; return Break(p, now);
        }
    }
}
