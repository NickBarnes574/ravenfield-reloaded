// Our own mounted guns: what each one is, how it reloads and when a guard goes to it. No Unity in here (tests/MountTests.cs).
// Mounts.cs puts them on the game's own emplacement. How to add the next one: docs/MOUNTED_GUNS.md.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum MountSlot { MachineGun, AntiTank, AntiAir }      // the game's three kinds of emplacement, in its order
    internal enum MountSide { Ours, Theirs }                       // your army's gun or the enemy's

    // All lengths in metres, in gun space: x right, y up, z to the muzzle, bore on y = 0, z = 0 over the axis it tips about.
    internal class MountSpec
    {
        public string Id, Name; public MountSlot Slot; public MountSide Side; public string Model;
        public float Bore = .09f;                                  // the bore over the axis
        public float Muzzle;                                       // z of the end of the barrel
        public float GripX, GripY, GripZ;                          // middle of the right grip, the left one mirrors it
        public float SightY, EyeZ;                                 // line of sight, and where the eye sits behind it
        public float HingeY, HingeZ;                               // the cover's hinge: its model has its zero there
        public float LatchZ = -.44f, BoxZ = -.05f;                 // where the left hand goes in the reload: the cover's latch, behind the hinge; the back of the can
        public float LatchX = -.05f, LatchY = .02f;                // the same hand, beside and above the hinge
        public float KnobX = .12f, KnobY = -.01f, KnobZ = -.33f;   // where the right wrist goes to draw the cocking handle
        public float Kickback;                                     // how far the barrel runs back at a shot
        public float CaseX, CaseY, CaseZ;                          // where the empty ones fall out
        public int BeltSteps = 3;                                  // pieces belt0, belt1...: the belt moved on by a part of a round
        public float Up = 60f, Down = 25f, Aside = 85f;            // how far it tips and turns, degrees
        public float AimFov = 42f;
        public GunShots Shots;
        public GunRocket Rocket;                                   // a launcher: what its round does where it lands; null = a plain bullet. Its model is the piece "round"
        public string RocketFrom;                                  // the game's launcher it has the round and the sound of a shot from, by prefab name
        public string Fires = "";                                  // added to the gun's name in the game, where the explosions and flight paths read what it fires ("grenade")
        public float HeatShot, HeatLost;                           // what a shot adds and a second takes away; 1 = too hot to fire
        public MountReload Reload = new MountReload();
        public MountTube Tube;                                     // a missile launcher (MountTubes.cs): what only those have; null = a gun

        // The game's gunner: his wrists lie this far behind and outside of the grip, and he stands this far behind it (measured on the game's own gun).
        public const float WristBack = .14f, WristOut = .025f, StandBack = .11f;
        public const float GameGripZ = -.31f;                      // the grips of the game's own gun: everything that belongs to the gunner moves by the difference
        public float GunnerBack { get { return GripZ - GameGripZ; } }

        public static readonly MountSpec M2 = new MountSpec
        {
            Id = "m2", Name = "M2 Browning", Slot = MountSlot.MachineGun, Side = MountSide.Ours, Model = "m2.bin",
            Muzzle = 1.125f, GripX = .063f, GripY = -.028f, GripZ = -.505f, SightY = .086f, EyeZ = -.62f, HingeY = .024f, HingeZ = .176f, Kickback = .028f,
            CaseX = 0f, CaseY = -.15f, CaseZ = .03f, HeatShot = .0085f, HeatLost = .25f,
            // Two hits for a soldier, the first throws him down; a jeep (1,000) after 15. The real one fires 450 to 600 a minute; 480 is close to what the game's sound was made for (461).
            Shots = new GunShots { Damage = 70f, Balance = 200f, Push = 120f, Speed = 880f, Full = 700f, Far = 1800f, Least = .6f, Rpm = 480f, Auto = true, Reach = 700f, Rounds = 100, Spare = -2, Reload = 6f, Hard = true },
        };
        // The enemy's: as hard a round, a little faster, but half the belt, so he stops to reload twice as often.
        public static readonly MountSpec Dshk = new MountSpec
        {
            Id = "dshk", Name = "DShK", Slot = MountSlot.MachineGun, Side = MountSide.Theirs, Model = "dshk.bin",
            Muzzle = 1.098f, GripX = .06f, GripY = .004f, GripZ = -.505f, SightY = .112f, EyeZ = -.62f, HingeY = .056f, HingeZ = .03f, LatchZ = -.23f, BoxZ = -.22f, Kickback = .01f,
            CaseX = 0f, CaseY = -.12f, CaseZ = -.03f, HeatShot = .0085f, HeatLost = .25f,
            // The real one fires about 600 a minute; 540 stays nearer to what the game's sound was made for (461).
            Shots = new GunShots { Damage = 70f, Balance = 200f, Push = 120f, Speed = 850f, Full = 700f, Far = 1800f, Least = .6f, Rpm = 540f, Auto = true, Reach = 700f, Rounds = 50, Spare = -2, Reload = 5.5f, Hard = true },
        };
        // Anti-tank missiles, steered by wire as the game's own (WireGuidedMissile): the missile follows your sight until it hits. Two hits for a tank (4,000), one for anything lighter.
        // The same hit for both sides; the enemy's takes a second longer to load.
        public static readonly MountSpec Tow = new MountSpec
        {
            Id = "tow", Name = "TOW", Slot = MountSlot.AntiTank, Side = MountSide.Ours, Model = "tow.bin",
            Bore = .15f, Muzzle = 1.33f, GripX = .225f, GripY = -.03f, GripZ = -.25f, SightY = .3f, EyeZ = -.33f, HingeY = .07f, HingeZ = -.062f, BeltSteps = 0, Up = 30f, Down = 20f, Aside = 180f, AimFov = 20f,
            Shots = new GunShots { Damage = 3000f, Balance = 400f, Push = 500f, Speed = 250f, Full = 1000f, Far = 2000f, Least = 1f, Rpm = 300f, Reach = 600f, Rounds = 1, Spare = -2, Reload = 5f },
            Tube = new MountTube { Axis = 1.019f, Apart = .075f, EyeX = .227f, EyeZ = 1.2f, SeatX = .33f, SeatZ = -.76f, Back = -.806f, Wide = .1f, Loader = -1, HoldX = .09f, HoldY = .02f, HoldZ = -.44f, Aside = -.12f, BoxY = .19f, BoxZ = -.02f, BoxW = .21f, BoxH = .44f, BoxL = .34f, Air = true },
        };
        public static readonly MountSpec Kornet = new MountSpec
        {
            Id = "kornet", Name = "Kornet", Slot = MountSlot.AntiTank, Side = MountSide.Theirs, Model = "kornet.bin",
            Bore = .27f, Muzzle = .69f, GripX = -.205f, GripY = -.33f, GripZ = -.21f, SightY = -.17f, EyeZ = -.33f, HingeY = 0f, HingeZ = .118f, BeltSteps = 0, Up = 25f, Down = 20f, Aside = 180f, AimFov = 20f,
            Shots = new GunShots { Damage = 3000f, Balance = 400f, Push = 500f, Speed = 250f, Full = 1000f, Far = 2000f, Least = 1f, Rpm = 300f, Reach = 600f, Rounds = 1, Spare = -2, Reload = 6f },
            Tube = new MountTube { Axis = 1.25f, Apart = .085f, EyeX = -.15f, EyeZ = .62f, SeatX = -.33f, SeatZ = -.72f, Back = -.606f, Wide = .105f, Loader = 1, HoldX = -.1f, HoldY = .02f, HoldZ = -.4f, ClampX = -.099f, Sideways = true, Aside = .12f, BoxY = -.205f, BoxZ = .025f, BoxW = .17f, BoxH = .17f, BoxL = .38f, Air = false },
        };
        // Yours, for a place a map asks for by name: the M2 stays the first of your side. 40 mm grenades, slow enough to fall a good deal: the lines on its sight are for 200 to 600 m.
        public static readonly MountSpec Mk19 = new MountSpec
        {
            Id = "mk19", Name = "Mk 19", Slot = MountSlot.MachineGun, Side = MountSide.Ours, Model = "mk19.bin", Bore = .115f,
            Muzzle = .582f, GripX = .066f, GripY = .004f, GripZ = -.49f, SightY = .16f, EyeZ = -.62f, HingeY = .058f, HingeZ = .14f, LatchX = -.085f, LatchY = .035f, LatchZ = -.37f, BoxZ = -.11f,
            KnobX = .115f, KnobY = .034f, KnobZ = -.30f, Kickback = .006f, CaseX = 0f, CaseY = -.13f, CaseZ = .03f, HeatShot = .012f, HeatLost = .2f, AimFov = 40f,
            RocketFrom = "Thumper", Fires = "grenade",
            // As the M32's grenade, with less blast for each one: six of them come every second. A jeep (1,000) after four hits. The real one fires 325 to 375 a minute, 230 to 240 m/s.
            Rocket = new GunRocket { Direct = 180f, Blast = 120f, BlastRange = 5f, Zero = 200f, Kill = 3f, End = 7f },
            Shots = new GunShots { Damage = 180f, Balance = 300f, Push = 350f, Speed = 230f, Full = 1000f, Far = 1001f, Least = 1f, Rpm = 350f, Auto = true, Reach = 600f, Rounds = 48, Spare = -2, Reload = 7f, Hard = true },
        };
        public static readonly MountSpec[] All = { M2, Dshk, Mk19, Tow, Kornet };

        // Which of our guns stands in a place. A side without one of its own gets the other side's, so nothing of the game's own is left on our maps
        // once there is any gun of that kind; null = the game's.
        public static MountSpec For(MountSlot slot, MountSide side) { return For(All, slot, side); }
        public static MountSpec For(IEnumerable<MountSpec> all, MountSlot slot, MountSide side)
        {
            MountSpec other = null;
            foreach (var m in all) if (m.Slot == slot) { if (m.Side == side) return m; if (other == null) other = m; }
            return other;
        }
    }

    // What a missile launcher has beyond a gun. Metres, in the same gun space. Its pieces: gun, can (the container, slides out backwards), load (what shows that it is loaded, goes with
    // the container), cover (the clamp over it), missile (in flight), head, stand, far, far_stand. GripX, GripY, GripZ are the middle between its two knobs, Apart how far each is from there.
    internal class MountTube
    {
        public float Axis, Apart;                                  // the height it tips at, over the ground
        public float EyeX, EyeZ;                                   // what you look through: in front of the sight and beside the tube, so that nothing of it is in the picture (its height is SightY)
        public float SeatX, SeatZ;                                 // where the gunner stands: beside the tube, or his head would be in it
        public float Back, Wide;                                   // the rear end of the container, half its width
        public int Loader; public float HoldX, HoldY, HoldZ;       // the hand that takes the container out, -1 left, and where it takes hold
        public float Slide = .8f, Drop = .75f, Aside;              // the container's way out: back, then down and aside
        public float Clamp = 62f, ClampX; public bool Sideways;    // how far the clamp opens, degrees; x of its hinge; whether it swings up to the side instead of to the front
        public float BoxY, BoxZ, BoxW, BoxH, BoxL;                 // the sight, for bullets (its x is EyeX)
        public bool Air;                                           // soldiers fire it at aircraft too
        public TubeReload Reload = new TubeReload();
    }

    internal struct TubePose { public float Clamp, Away, Hand; public bool Can, Load; }      // clamp 0 shut, 1 open; the container 0 in its place, 1 gone; the hand 0 at its knob, 1 at the container

    // Clamp open, the empty container out to the back and down, the next one up and in, clamp shut. Shares of the whole time.
    internal class TubeReload
    {
        public const float Gone = .40f, Next = .48f;
        static float Ramp(float t, float a, float b) { float x = Math.Max(0f, Math.Min(1f, (t - a) / (b - a))); return x * x * (3f - 2f * x); }
        static float Bump(float t, float a, float b, float c, float d) { return Ramp(t, a, b) * (1f - Ramp(t, c, d)); }
        public TubePose At(float t)
        {
            var p = new TubePose(); t = Math.Max(0f, Math.Min(1f, t)); bool next = t >= Next;
            p.Clamp = Bump(t, .05f, .13f, .85f, .93f); p.Can = t < Gone || next; p.Load = next; p.Away = next ? 1f - Ramp(t, Next, .80f) : Ramp(t, .17f, Gone);
            p.Hand = next ? Bump(t, .62f, .70f, .84f, .93f) : Bump(t, .07f, .15f, .22f, .30f); return p;      // he lets go before it is out of his reach
        }
        public static TubePose Rest(bool loaded) { return new TubePose { Can = true, Load = loaded }; }
        // How far back, and how far down and aside, 0 to 1 each, for a share of the way: first straight out.
        public static float Out(float away) { return Ramp(away, 0f, .7f); }
        public static float Off(float away) { return Ramp(away, .55f, 1f); }
    }

    // One moment of a reload.
    internal struct MountPose
    {
        public float Cover;                // 0 shut, 1 open
        public bool Can, Belt;             // there at all
        public float CanDown, CanOut;      // the can on its way, metres
        public float Handle;               // cocking handle, 0 in front, 1 drawn back
        public float Left, Right;          // how far each hand has gone from its grip to what it does, 0 to 1
        public int LeftAt;                 // what the left hand goes to: 0 the cover's latch, 1 the can
    }

    // Cover up, empty can away, full one in, belt over, cover shut, handle back once. Shares of the whole time, so a slower gun only needs its own seconds.
    internal class MountReload
    {
        public float CoverAngle = 82f, CanDrop = .45f, CanAside = .12f, Draw = .19f;      // degrees, metres

        static float Ramp(float t, float a, float b) { float x = Math.Max(0f, Math.Min(1f, (t - a) / (b - a))); return x * x * (3f - 2f * x); }
        static float Bump(float t, float a, float b, float c, float d) { return Ramp(t, a, b) * (1f - Ramp(t, c, d)); }

        // t: 0 to 1 over the whole reload. had: there were rounds left, so the old belt lies there until the can goes.
        public MountPose At(float t, bool had)
        {
            var p = new MountPose(); t = Math.Max(0f, Math.Min(1f, t));
            p.Cover = Bump(t, .08f, .18f, .70f, .77f);
            p.Can = t < .34f || t >= .42f; p.Belt = t < .20f ? had : t >= .58f;
            float away = t < .38f ? Ramp(t, .22f, .34f) : 1f - Ramp(t, .42f, .55f);
            p.CanDown = away * CanDrop; p.CanOut = away * CanAside;
            p.Handle = Bump(t, .83f, .89f, .90f, .93f);
            p.LeftAt = t >= .19f && t < .64f ? 1 : 0;
            p.Left = p.LeftAt == 1 ? Bump(t, .19f, .24f, .58f, .64f) : t < .19f ? Bump(t, .0f, .07f, .15f, .19f) : Bump(t, .64f, .69f, .76f, .82f);
            p.Right = Bump(t, .77f, .82f, .93f, .99f);
            return p;
        }
        // Not reloading: everything in its place, the belt gone when the last round is.
        public static MountPose Rest(int rounds) { return new MountPose { Can = true, Belt = rounds != 0 }; }
    }

    // Guards and the guns beside them on our maps (Nick, 16 Dec: one guard at a time goes to a mounted gun once they are alert).
    internal static class MountCrew
    {
        public const float Near = 25f, Closest = 15f, Farthest = 450f, Arc = 80f, GiveUp = 25f, Again = 40f;

        // Worth manning: somebody to shoot at where it can turn to. angle: between the gun's front and him.
        public static bool Useful(float metres, float angle) { return metres >= Closest && metres <= Farthest && Math.Abs(angle) <= Arc; }
        // A missile is for who sits in something that drives, not for a man on foot; the launcher turns all the way round.
        public const float TubeClosest = 30f, TubeFarthest = 600f;
        public static bool Useful(MountSpec m, float metres, float angle, bool driving) { return m == null || m.Tube == null ? Useful(metres, angle) : driving && metres >= TubeClosest && metres <= TubeFarthest; }
        // Which guard goes: the nearest alert one in reach, -1 = nobody.
        public static int Pick(IList<float> metres, IList<bool> alert)
        {
            int best = -1;
            for (int i = 0; i < metres.Count; i++) if (alert[i] && metres[i] <= Near && (best < 0 || metres[i] < metres[best])) best = i;
            return best;
        }
        // He stays while there was something to shoot at a short while ago.
        public static bool Stays(float sinceUseful) { return sinceUseful < GiveUp; }
    }
}
