// What helicopters have and nothing else does (plan shown to Nick, 2 Jan 2027): pilots behind glass, a copilot who takes over, one or two engines, a main rotor and a tail rotor that keep them in the air and straight.
// Numbers and rules only, no Unity; the rest of the damage by part is in VehicleParts.cs and VehicleCars.cs (points a part stands). Same space, but zero is on the ground under the rotor's mast.
// Every helicopter is a VehicleSpec with a Heli. Its skin is thin everywhere: a bullet goes on through it, and ends in an engine, a tank, the gearbox or a rotor if one is on its way.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal sealed class HeliSpec
    {
        public VehiclePart[] Crew;                       // who has which of the game's seats, in the game's order; the pilot (Driver) first
        public VehiclePart SecondPilot = VehiclePart.Copilot;      // who flies on when the pilot is hit; None = nobody
        // Roofs: how high the canopy is over each one's head, 2 cm under the glass, where no upright box says it (a slanted or rounded one), read off the model. Under those the men sit 6 to 14 cm deep in their cushions, which no one sees from outside: shrinking alone made them too small.
        public float[] Roofs;
        public P3[] Seats; public float[] SeatTurn;      // as Crew: top of the cushion, and which way he looks (degrees to the right)
        public P3 PilotEye, SecondEye;
        // The pilot's own reflex sight, in a file of its own (pieces "bracket", "sight", "sightglass", zero on its hinge, as it hangs in front of his eye). Folded up it is turned by SightTwist about its arm, then by SightFold about a line to the nose; VehicleSights.PilotAim brings it down.
        // SightGlass: the middle of its glass when it is down, SightR its radius; 0 = no such sight. The lit ring is VehicleSights'.
        public P3[] HudGlass;      // the glass its pilot's display or gun sight shines on: its corners in order, convex (PilotLooks.cs); null = none
        public string Sight; public P3 SightHinge, SightGlass; public float SightR, SightFold, SightTwist;
        public float Folded(float down, bool twist) { return (twist ? SightTwist : SightFold) * (1f - Math.Max(0f, Math.Min(1f, down))); }
        public int Engines = 1; public P3 Hub, TailHub, TailAxis = new P3(1f, 0f, 0f); public float RotorR, TailR;
        public float RotorHolds = 40f, TailHolds = 20f, FuelHolds = 10f;      // points, see VehicleState
        public P3 FuelFire;
        public float[] Gear;                             // where it stands: z and radius and width of the front pair, then of the rear one
        public float Agile = 2.5f;                       // the game's manouverability
        public bool Attack;                              // soldiers use it as the game's attack helicopter, else as its transport
        public HeliGun[] DoorGuns = new HeliGun[0]; public P3[] Pods = new P3[0], FixedGuns = new P3[0];      // Pods, FixedGuns: where a rocket and a bullet leave
        public HeliNose NoseGun; public HeliMissiles Missiles;      // the gunner's (VehiclePart.Gunner): VehicleHelisAttack.cs
        // A cockpit with all its lettering, dials and switches, in a file of its own (piece "inside", own 28 colors, up to InsideMost triangles): only the one the player sits in and looks out of shows it. Everybody else sees the hull file's "cabin", the plain one.
        public string Inside; public const int InsideMost = 37000;

        public HeliFan[] Fans = new HeliFan[0];          // small fans in the cockpit, piece "fan"

        // They start and stop with the engine, a little behind it: share of full speed after dt, and degrees a second at full speed.
        public const float FanSpeed = 1100f; public static float FanTurns(float now, float engine, float dt) { float to = Math.Max(0f, Math.Min(1f, engine)); return now + (to - now) * (1f - (float)Math.Exp(-dt / (to > now ? .9f : 2f))); }

        // ---------- how it flies with something broken ----------
        // What is left of the pull: one of two engines carries it, but hardly lifts it.
        public static float Pull(int engines, int lost) { return lost <= 0 ? 1f : lost < engines ? .5f : 0f; }
        // Without any engine the rotor turns by itself and lets it down, metres a second: slower while you pull up. pull: -1 to 1.
        public static float Sinks(float pull) { return 9.5f - 4.5f * Math.Max(-1f, Math.Min(1f, pull)); }
        // The last bit of speed in the rotor, spent by pulling up close to the ground: how much is left after dt.
        public const float FlareHeight = 14f, FlareSeconds = 2.5f, FlareForce = 7f;
        public static bool Flares(float pull, float height, float left) { return left > 0f && pull > .3f && height < FlareHeight; }
        // How hard it turns about itself without a tail rotor; the fin helps while it flies fast.
        public static float Spin(float speed) { return 3.2f * (1f - .65f * Math.Max(0f, Math.Min(1f, speed / 35f))); }
        // What the front and the rear pair of its gear weigh: they hang on the body as weights of their own, and the lift pulls only at the body's middle. Together as heavy as the game's, and shared out so that they pull neither end down:
        // with the game's own 50 and 10 kg a helicopter whose front pair is far ahead and whose rear pair is near falls on its nose by itself. They hang under the middle and the lift leans forward a little, hence Leans.
        public const float GearWeight = 60f, MiddleY = 1.5f, MiddleZ = .1f, Leans = .0526f;      // kg; the body's middle of weight, from the ground and from the mast
        public static float GearArm(float z, float radius) { return z - MiddleZ + Leans * (MiddleY - radius); }
        public float FrontWeight { get { float front = GearArm(Gear[0], Gear[1]), rear = GearArm(Gear[3], Gear[4]); return Math.Max(3f, Math.Min(GearWeight - 3f, GearWeight * -rear / (front - rear))); } }
        // The game lights up what is around a muzzle for one frame, 10 m far and 20 m for a mounted gun, and that light has no shadow: it went through the hull, and the whole panel flashed with every shot (0.85.20.579, Nick's recordings).
        // So a shot whose light would reach whoever looks out of a helicopter of ours gives none. The flame itself is drawn on its own (GunFx.cs) and stays.
        public static bool FlashReaches(float distance, bool mounted) { return distance < (mounted ? 20f : 10f) + 1f; }
        public const float TakeOver = .6f, FireHurts = 90f;      // seconds until the second pilot has it; health a second
    }
    internal sealed class HeliFan { public P3 At; public float Yaw, Pitch; }      // middle of its blades; turned to the right and down, degrees
    // Eye: the gunner's, which swings with his gun about At. Further than some 45 cm behind it, it sweeps into the door's or the window's frame (0.85.20.589); Aside: how far the gun turns each way, until that frame is all he would see.
    internal sealed class HeliGun { public VehiclePart Who; public string Name, Piece, Mount; public P3 At, Eye; public float SightY = .135f, SightZ = -.45f;      // the eye when aiming, from the gun's axis
        public float GripX = .065f, Turn, Muzzle, Cooldown, Aside = 65f, Up = 25f, Down = 55f; public P3[] Hands; }      // Hands: left, right, from the gun's axis; null = on upright grips behind it

    internal sealed partial class VehicleSpec
    {
        public HeliSpec Heli;
        // What shots meet on a helicopter: its skin, and every part inside that isn't a man as a box of its own. Without those a bullet through an open door, or past the edge of the skin, went through a gearbox and met nothing.
        VehicleBox[] met; public VehicleBox[] Met
        {
            get
            {
                if (met != null) return met; var all = new List<VehicleBox>(Boxes); int n = 0; foreach (var z in Zones) if (!IsHeliMan(z.Part)) all.Add(Skin("inside" + n++, z.X0, z.X1, z.Y0, z.Y1, z.Z0, z.Z1, 0f, true)); return met = all.ToArray();
            }
        }
        public static bool IsHeliMan(VehiclePart p) { return p == VehiclePart.Driver || p == VehiclePart.Gunner || p >= VehiclePart.Passenger1 && p <= VehiclePart.GunnerR; }

        public static bool IsOpen(string box) { return box.StartsWith("open"); }      // a doorway without a door: its pilots are hit through it as through a window

        // What a round meets. glass: it came in through a window (or an open doorway), and then a bullet counts for a pilot behind it at once; whoever sits in the open is hit by the game itself.
        public VehicleHit HeliMeet(P3 p, P3 d, VehicleShot k, bool glass)
        {
            d = d.Unit; bool small = k <= VehicleShot.Heavy; float reach = small ? 4f : Depth(k); var h = new VehicleHit { Side = SideOf(d), Window = -1 }; var met = new List<KeyValuePair<float, VehiclePart>>();
            foreach (var z in Zones) { bool man = IsHeliMan(z.Part); if (small && man && !(glass && (z.Part == VehiclePart.Driver || z.Part == Heli.SecondPilot))) continue; float at = z.Meets(p, d); if (at >= 0f && at <= reach) met.Add(new KeyValuePair<float, VehiclePart>(at, z.Part)); }
            met.Sort((a, b) => a.Key.CompareTo(b.Key)); foreach (var m in met) { if (h.Parts.Count >= (small || k == VehicleShot.Cannon ? 1 : 2)) break; if (!h.Parts.Contains(m.Value)) h.Parts.Add(m.Value); }
            return h;
        }

        // Which pilot a bullet on this line gets first; None = neither. The places count, not how far the game's own bodies stick out of them.
        public VehiclePart PilotOn(P3 p, P3 d)
        {
            d = d.Unit; var who = VehiclePart.None; float best = 4f; foreach (var z in Zones) if (z.Part == VehiclePart.Driver || z.Part == Heli.SecondPilot) { float at = z.Meets(p, d); if (at >= 0f && at < best) { best = at; who = z.Part; } } return who;
        }

        // ---------- yours: the UH-60L Black Hawk ----------
        // Takes the place of the game's transport helicopter: two pilots, two miniguns in the windows behind them, eight on the two benches. blackhawk.py, in docs/vehicles/source of the project files.
        static VehicleZone[] BlackHawkZones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, 230, 710, 900, 1830, 2300, 2860), Zone(VehiclePart.Copilot, -710, -230, 900, 1830, 2300, 2860), Zone(VehiclePart.Gunner, -850, -350, 900, 1830, 1400, 1900), Zone(VehiclePart.GunnerR, 350, 850, 900, 1830, 1400, 1900),
                Zone(VehiclePart.Engine, -1150, -590, 2230, 2770, -1700, 200), Zone(VehiclePart.EngineR, 590, 1150, 2230, 2770, -1700, 200), Zone(VehiclePart.Fuel, -1000, 1000, 720, 1700, -2550, -1800),
                Zone(VehiclePart.MainRotor, -400, 400, 2330, 2850, -420, 420), Zone(VehiclePart.MainRotor, -420, 420, 2850, 3790, -420, 420),
                Zone(VehiclePart.TailRotor, 200, 650, 3350, 3850, -10155, -9655), Zone(VehiclePart.TailRotor, -70, 70, 2270, 2620, -3500, -500), Zone(VehiclePart.TailRotor, -70, 70, 1900, 2330, -5000, -3500), Zone(VehiclePart.TailRotor, -70, 70, 1610, 1960, -8300, -5000), Zone(VehiclePart.TailRotor, -80, 80, 1620, 2620, -9100, -8300), Zone(VehiclePart.TailRotor, -80, 80, 2600, 3600, -9950, -9100),
                Zone(VehiclePart.Passenger1, -930, -470, 950, 1880, -1560, -1080), Zone(VehiclePart.Passenger2, -465, -5, 950, 1880, -1560, -1080), Zone(VehiclePart.Passenger3, 5, 465, 950, 1880, -1560, -1080), Zone(VehiclePart.Passenger4, 470, 930, 950, 1880, -1560, -1080),
                Zone(VehiclePart.Passenger5, -930, -470, 950, 1880, -480, 0), Zone(VehiclePart.Passenger6, -465, -5, 950, 1880, -480, 0), Zone(VehiclePart.Passenger7, 5, 465, 950, 1880, -480, 0), Zone(VehiclePart.Passenger8, 470, 930, 950, 1880, -480, 0),
            };
        }
        static VehicleBox Skin(string name, float x0, float x1, float y0, float y1, float z0, float z1, float tilt = 0f, bool pass = false) { return new VehicleBox(name, VehicleOn.Hull, x0, x1, y0, y1, z0, z1, pass, tilt, 2); }
        static VehicleBox[] BlackHawkBoxes()
        {
            return new[]
            {
                Skin("nose", -.85f, .85f, .76f, 1.4f, 3.5f, 4.46f), Skin("floor", -1.15f, 1.15f, .5f, .66f, -2.6f, 3.5f), Skin("roof", -1f, 1f, 2.12f, 2.3f, -2.6f, 2.75f), Skin("fairing", -.66f, .66f, 2.3f, 2.83f, -2.9f, 1.9f), Skin("engine L", -1.18f, -.57f, 2.19f, 2.8f, -2.56f, .3f), Skin("engine R", .57f, 1.18f, 2.19f, 2.8f, -2.56f, .3f),
                Skin("door L", -1.17f, -1.08f, .66f, 1.27f, .76f, 3.45f), Skin("door R", 1.08f, 1.17f, .66f, 1.27f, .76f, 3.45f), Skin("post L", -1.17f, -1.06f, 1.27f, 2.12f, 1.96f, 2.42f), Skin("post R", 1.06f, 1.17f, 1.27f, 2.12f, 1.96f, 2.42f), Skin("strut L", -1.25f, -1.06f, 1.27f, 2.12f, .98f, 1.34f), Skin("strut R", 1.06f, 1.25f, 1.27f, 2.12f, .98f, 1.34f),
                Skin("rear side L", -1.25f, -1.1f, .66f, 2.1f, -2.62f, -.94f), Skin("rear side R", 1.1f, 1.25f, .66f, 2.1f, -2.62f, -.94f), Skin("tail", -.9f, .9f, .6f, 2.15f, -4.3f, -1.7f), Skin("tail middle", -.52f, .52f, .72f, 1.95f, -7.4f, -4.3f), Skin("tail end", -.28f, .28f, .98f, 1.66f, -9.87f, -7.4f),
                Skin("fin", -.13f, .13f, 1.6f, 3.6f, -9.85f, -8.75f, -30f), Skin("stabilator", -2.18f, 2.18f, 1.63f, 1.75f, -9.98f, -8.8f), Skin("mast", -.4f, .4f, 2.83f, 3.77f, -.4f, .4f, 0f, true), Skin("tail rotor", .24f, .62f, 3.35f, 3.85f, -10.15f, -9.65f, 0f, true),
                Skin("glass0", -.98f, -.3f, 1.36f, 2.34f, 3.31f, 3.36f, -45f, true), Skin("glass1", .3f, .98f, 1.36f, 2.34f, 3.31f, 3.36f, -45f, true), Skin("glass2", -.28f, .28f, 1.36f, 2.34f, 3.36f, 3.41f, -45f, true), Skin("glass3", -1.12f, -1.05f, 1.27f, 1.93f, 2.43f, 3.2f, 0f, true), Skin("glass4", 1.05f, 1.12f, 1.27f, 1.93f, 2.43f, 3.2f, 0f, true),
            };
        }
        public static readonly VehicleSpec BlackHawk = new VehicleSpec
        {
            Id = "blackhawk", Name = "UH-60 BLACK HAWK", Model = "blackhawk", Under = 1.9f, Health = 2500f, Crew = 4, Panes = 5, Windows = new VehicleWindow[0], Zones = BlackHawkZones(), Boxes = BlackHawkBoxes(), Wide = 2.5f, Long = 15.3f, Smoke = new P3(.9f, 2.6f, -2f), AmmoFire = new P3(0f, 1.3f, -2.2f),
            Heli = new HeliSpec
            {
                Inside = "blackhawk_in", Crew = new[] { VehiclePart.Driver, VehiclePart.Gunner, VehiclePart.GunnerR, VehiclePart.Copilot, VehiclePart.Passenger1, VehiclePart.Passenger2, VehiclePart.Passenger3, VehiclePart.Passenger4, VehiclePart.Passenger5, VehiclePart.Passenger6, VehiclePart.Passenger7, VehiclePart.Passenger8 },
                Seats = new[] { new P3(.47f, 1f, 2.56f), new P3(-.6f, 1f, 1.65f), new P3(.6f, 1f, 1.65f), new P3(-.47f, 1f, 2.56f), new P3(-.7f, 1.05f, -1.33f), new P3(-.235f, 1.05f, -1.33f), new P3(.235f, 1.05f, -1.33f), new P3(.7f, 1.05f, -1.33f), new P3(-.7f, 1.05f, -.25f), new P3(-.235f, 1.05f, -.25f), new P3(.235f, 1.05f, -.25f), new P3(.7f, 1.05f, -.25f) }, SeatTurn = new[] { 0f, -90f, 90f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f },
                PilotEye = new P3(.47f, 1.69f, 2.65f), SecondEye = new P3(-.47f, 1.69f, 2.65f), Engines = 2, Hub = new P3(0f, 3.56f, 0f), TailHub = new P3(.43f, 3.6f, -9.905f), TailAxis = new P3(.9397f, -.342f, 0f), RotorR = 8.18f, TailR = 1.675f, FuelHolds = 20f, FuelFire = new P3(0f, 1.3f, -2.2f),      // its tanks close a rifle's holes
                Gear = new[] { 1.1f, .33f, 2.9f, -7.73f, .195f, .6f },
                DoorGuns = new[] { new HeliGun { Who = VehiclePart.Gunner, Name = "M134 MINIGUN", Piece = "gunL", At = new P3(-1.29f, 1.4f, 1.65f), Eye = new P3(-.91f, 1.62f, 1.65f), Turn = -90f, Muzzle = .85f, SightZ = -.38f, Aside = 50f, Down = 45f }, new HeliGun { Who = VehiclePart.GunnerR, Name = "M134 MINIGUN", Piece = "gunR", At = new P3(1.29f, 1.4f, 1.65f), Eye = new P3(.91f, 1.62f, 1.65f), Turn = 90f, Muzzle = .85f, SightZ = -.38f, Aside = 50f, Down = 45f } },
            },
        };

        // ---------- yours: the armed UH-1H Huey ----------
        // Takes the place of the game's attack helicopter: the pilot fires rockets and two fixed miniguns, a door gunner with an M240 sits in the open on each side, three more on the bench. huey.py.
        static VehicleZone[] HueyZones()
        {
            return new[]
            {
                Zone(VehiclePart.Driver, 230, 710, 950, 1900, 1570, 2130), Zone(VehiclePart.Copilot, -710, -230, 950, 1900, 1570, 2130), Zone(VehiclePart.Gunner, -950, -450, 1000, 1950, 50, 550), Zone(VehiclePart.GunnerR, 450, 950, 1000, 1950, 50, 550),
                Zone(VehiclePart.Engine, -280, 280, 1950, 2490, -2100, -700), Zone(VehiclePart.Fuel, -1000, 1000, 620, 1500, -1800, -1150), Zone(VehiclePart.MainRotor, -320, 320, 1500, 2520, -330, 330), Zone(VehiclePart.MainRotor, -260, 260, 2520, 4000, -260, 260),
                Zone(VehiclePart.TailRotor, -460, -200, 2830, 3330, -8890, -8390), Zone(VehiclePart.TailRotor, -60, 60, 1780, 1930, -7700, -2030), Zone(VehiclePart.TailRotor, -60, 60, 1800, 2500, -8250, -7700), Zone(VehiclePart.TailRotor, -60, 60, 2450, 3130, -8700, -8200),
                Zone(VehiclePart.Passenger1, -730, -270, 1050, 2000, -630, -150), Zone(VehiclePart.Passenger2, -230, 230, 1050, 2000, -630, -150), Zone(VehiclePart.Passenger3, 270, 730, 1050, 2000, -630, -150),
            };
        }
        static VehicleBox[] HueyBoxes()
        {
            return new[]
            {
                Skin("nose", -.88f, .88f, .7f, 1.45f, 2.95f, 3.7f), Skin("floor", -1.1f, 1.1f, .5f, .68f, -1.6f, 2.95f), Skin("roof", -.95f, .95f, 2.15f, 2.33f, -1.5f, 1.85f), Skin("cowl", -.5f, .5f, 2.33f, 2.53f, -2.15f, .9f),
                Skin("door L", -1.21f, -1.1f, .68f, 1.25f, 1.13f, 2.9f), Skin("door R", 1.1f, 1.21f, .68f, 1.25f, 1.13f, 2.9f), Skin("post L", -1.2f, -1.07f, 1.25f, 2.15f, 1.54f, 2.06f), Skin("post R", 1.07f, 1.2f, 1.25f, 2.15f, 1.54f, 2.06f), Skin("rear side L", -1.24f, -1.08f, .68f, 2.1f, -2.4f, -.7f), Skin("rear side R", 1.08f, 1.24f, .68f, 2.1f, -2.4f, -.7f),
                Skin("back", -.95f, .95f, .6f, 2.2f, -2.35f, -1.35f), Skin("boom", -.45f, .45f, .92f, 1.82f, -5f, -2.35f), Skin("boom end", -.25f, .25f, 1.22f, 1.84f, -7.9f, -5f), Skin("fin", -.1f, .1f, 1.5f, 3.1f, -8.45f, -7.7f, -35f), Skin("elevator", -1.42f, 1.42f, 1.42f, 1.52f, -6.2f, -5.48f),
                new VehicleBox("pod L", VehicleOn.Hull, -1.89f, -1.49f, .35f, .74f, -.75f, .95f, thin: 1), new VehicleBox("pod R", VehicleOn.Hull, 1.49f, 1.89f, .35f, .74f, -.75f, .95f, thin: 1), Skin("mast", -.25f, .25f, 2.53f, 3.98f, -.25f, .25f, 0f, true), Skin("tail rotor", -.46f, -.16f, 2.83f, 3.33f, -8.89f, -8.39f, 0f, true),
                Skin("glass0", -.95f, -.05f, 1.39f, 2.37f, 2.89f, 2.94f, -38f, true), Skin("glass1", .05f, .95f, 1.39f, 2.37f, 2.89f, 2.94f, -38f, true), Skin("glass2", -1.14f, -1.07f, 1.24f, 1.92f, 2.07f, 2.72f, 0f, true), Skin("glass3", 1.07f, 1.14f, 1.24f, 1.92f, 2.07f, 2.72f, 0f, true), Skin("glass4", -1.2f, -1.14f, 1.29f, 1.89f, 1.26f, 1.53f, 0f, true), Skin("glass5", 1.14f, 1.2f, 1.29f, 1.89f, 1.26f, 1.53f, 0f, true),
                Skin("glass6", -.85f, -.1f, 2.27f, 2.33f, 1.85f, 2.5f, 0f, true), Skin("glass7", .1f, .85f, 2.27f, 2.33f, 1.85f, 2.5f, 0f, true),
                Skin("glass8", -.95f, -.3f, .8f, 1.17f, 3.7f, 3.73f, 0f, true), Skin("glass9", .3f, .95f, .8f, 1.17f, 3.7f, 3.73f, 0f, true),      // the windows in the nose, under the panel: in front of the box "nose", which fills their rounding
            };
        }
        public static readonly VehicleSpec Huey = new VehicleSpec
        {
            Id = "huey", Name = "UH-1 HUEY", Model = "huey", Under = 1.9f, Health = 1900f, Crew = 4, Panes = 10, Windows = new VehicleWindow[0], Zones = HueyZones(), Boxes = HueyBoxes(), Wide = 2.6f, Long = 12.8f, Smoke = new P3(0f, 2.45f, -2f), AmmoFire = new P3(0f, 1.2f, -1.5f),
            Heli = new HeliSpec
            {
                Inside = "huey_in", Crew = new[] { VehiclePart.Driver, VehiclePart.Gunner, VehiclePart.GunnerR, VehiclePart.Copilot, VehiclePart.Passenger1, VehiclePart.Passenger2, VehiclePart.Passenger3 },
                Seats = new[] { new P3(.47f, 1.06f, 1.83f), new P3(-.7f, 1.12f, .3f), new P3(.7f, 1.12f, .3f), new P3(-.47f, 1.06f, 1.83f), new P3(-.5f, 1.15f, -.4f), new P3(0f, 1.15f, -.4f), new P3(.5f, 1.15f, -.4f) }, SeatTurn = new[] { 0f, -90f, 90f, 0f, 0f, 0f, 0f },
                PilotEye = new P3(.47f, 1.9f, 2.1f), SecondEye = new P3(-.47f, 1.9f, 2.1f),      // high and close to the glass: 13 degrees and more below level are free over the nose, and the guns point 1 down
                Sight = "huey_sight", SightHinge = new P3(.47f, 2.228f, 2.515f), SightGlass = new P3(.47f, 1.893f, 2.5f), SightR = .056f, SightFold = -79f, SightTwist = -90f,
                Hub = new P3(0f, 3.75f, 0f), TailHub = new P3(-.33f, 3.08f, -8.64f), RotorR = 7.315f, TailR = 1.295f, FuelFire = new P3(0f, 1.2f, -1.5f), Gear = new[] { 1.75f, .3f, 2.8f, -.8f, .3f, 2.8f }, Agile = 4.5f, Attack = true,
                DoorGuns = new[] { new HeliGun { Who = VehiclePart.Gunner, Name = "M240", Piece = "gunL", At = new P3(-1.3f, 1.33f, .33f), Eye = new P3(-.85f, 1.58f, .33f), Turn = -90f, Muzzle = .8f, Cooldown = .08f, SightY = .105f, Aside = 75f }, new HeliGun { Who = VehiclePart.GunnerR, Name = "M240", Piece = "gunR", At = new P3(1.3f, 1.33f, .33f), Eye = new P3(.85f, 1.58f, .33f), Turn = 90f, Muzzle = .8f, Cooldown = .08f, SightY = .105f, Aside = 75f } },
                Pods = new[] { new P3(1.69f, .545f, 1.05f), new P3(-1.69f, .545f, 1.05f) }, FixedGuns = new[] { new P3(1.72f, .83f, 1.3f), new P3(-1.72f, .83f, 1.3f) },
            },
        };
    }

    internal sealed partial class VehicleState
    {
        // A helicopter's: Engine is the only or the left one. A rotor takes its gearbox with it, the tail rotor its shaft. They are mended only on the ground.
        public bool EngineR, MainRotor, TailRotor; float engineRWorn, rotorWorn, tailWorn;
        public int EnginesLost { get { return (Engine ? 1 : 0) + (EngineR ? 1 : 0); } }
        public bool Glides { get { return Spec.Heli != null && EnginesLost >= Spec.Heli.Engines; } }

        // A hit on one of its parts; what broke in a few words, null = it holds.
        public string HeliWear(VehiclePart p, VehicleShot k, float now)
        {
            var h = Spec.Heli; float holds = p == VehiclePart.Fuel ? h.FuelHolds : p == VehiclePart.MainRotor ? h.RotorHolds : p == VehiclePart.TailRotor ? h.TailHolds : EngineHolds, add = k == VehicleShot.Bullet ? 1f : k == VehicleShot.Heavy ? 4f : k == VehicleShot.Cannon ? 6f : holds, had; Hurt = now;
            switch (p)
            {
                case VehiclePart.Engine: had = engineWorn += add; break; case VehiclePart.EngineR: had = engineRWorn += add; break; case VehiclePart.Fuel: had = fuelWorn += add; break; case VehiclePart.Ammo: had = ammoWorn += add; break;
                case VehiclePart.MainRotor: had = rotorWorn += add; break; case VehiclePart.TailRotor: had = tailWorn += add; break; default: return null;
            }
            if (had < holds) return null; string s = HeliBreak(p); if (s != null) Work = 0f; return s;
        }
        string HeliBreak(VehiclePart p)
        {
            bool two = Spec.Heli.Engines > 1;
            switch (p)
            {
                case VehiclePart.Engine: engineWorn = 0f; if (!Engine) { Engine = true; return two ? EngineR ? "Both engines out" : "Left engine out" : "Engine out"; } return Lit("Engine on fire");
                case VehiclePart.EngineR: engineRWorn = 0f; if (!two) return null; if (!EngineR) { EngineR = true; return Engine ? "Both engines out" : "Right engine out"; } return Lit("Engine on fire");
                case VehiclePart.Fuel: fuelWorn = 0f; return Lit("Fuel tank on fire");
                case VehiclePart.Ammo: ammoWorn = 0f; return Lit("Ammunition on fire");
                case VehiclePart.MainRotor: if (MainRotor) return null; MainRotor = true; return "Main rotor lost";
                case VehiclePart.TailRotor: if (TailRotor) return null; TailRotor = true; return "Tail rotor lost";
            }
            return null;
        }
        string Lit(string what) { if (Fire) return null; Fire = true; return what; }
        bool HeliBroken { get { return EngineR || MainRotor || TailRotor; } }
        VehiclePart HeliMended()
        {
            if (MainRotor) { MainRotor = false; rotorWorn = 0f; return VehiclePart.MainRotor; } if (TailRotor) { TailRotor = false; tailWorn = 0f; return VehiclePart.TailRotor; }
            EngineR = false; engineRWorn = 0f; return VehiclePart.EngineR;
        }
        string HeliLine(bool stands)
        {
            if (Fire) return stands ? "On fire, putting it out " + Left(PutOut) : "On fire, land to put it out"; if (!Broken) return "";
            string what = MainRotor ? "Main rotor" : TailRotor ? "Tail rotor" : "Engine"; if (stands) return what + ", repair " + Left(RepairSeconds);
            return MainRotor ? "Main rotor lost" : TailRotor ? "Tail rotor lost, get down" : Glides ? "No engine, gliding down" : "One engine out, less power";
        }
    }
}
