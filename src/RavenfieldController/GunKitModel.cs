// Guns you build yourself (Nick, 29 Dec 2026: "start with a base gun and then add attachments"): the parts, what each one
// changes, what fits together, and how a build is written down. Pure and tested (tests/GunKitTests.cs); drawing and game
// hooks are in GunKit.cs, the stage in GunScreen.cs. The strengths are our own choices, meant to be tuned.
//
// Attachments are made once and fit every gun with the same mounts (Nick, 29 Dec 2026: "all of these attachments are
// picatinny, so they should fit other weapons as well"). A part names the mount it needs, a gun (GunSpec) lists the mounts
// it has and where its rails are. A new gun is a new GunSpec with its own model file; it changes no part.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal enum GunSlot { Sight, Muzzle, Barrel, Under, Side, Magazine, Stock, Paint, MagazineColor, Sides }

    // What a part under the barrel shoots by itself.
    internal enum GunSecond { None, Grenades, Shotgun }

    internal class GunPart
    {
        public string Mount;                                                       // what the gun must have for it; null = fits every gun
        public float Back;                                                         // rail parts: from the rail's end back to the part's zero, metres. Sights: from the gun's sight point
        public GunSecond Second; public string SecondText; public float MuzzleDown, MuzzleFront;    // second weapons: the end of its barrel, below the rail and in front of its zero
        public GunSlot Slot; public string Id, Name, Text;
        public float Recoil = 1f, Hip = 1f, Aim = 1f, Reload = 1f, Prone = 1f, Speed = 1f;    // times the gun's own; Speed: the bullet's
        public float Raise;                                                        // seconds added
        public int Rounds;                                                         // 0 = as the gun has
        public float[] Zoom;                                                       // sights: one or more steps
        public float Line;                                                         // sights: height of the line of sight over the top rail, metres
        public float RestY, RestZ;                                                 // sights: a long tube would stand right before the eye, so the gun is held this much lower and further away while you don't aim, metres
        public bool Magnifier;                                                     // sights: a second tube that swings in behind it (GunKitModel.HingeX...), then you look through that
        public bool Clicks;                                                        // sights: a lever, not a ring: only the steps
        public bool Scope;                                                         // sights: you look through a tube, the gun is hidden
        public bool Heat;                                                          // sights: shows the picture of a heat camera on a small screen (HeatView, black and white)
        public float Length;                                                       // barrels and muzzle parts, metres
        public bool Quiet;
        public bool Laser, Light;                                                  // side parts: what they have
        public string Guard;                                                       // side parts: a handguard with the thing built in; it takes the place of the gun's, nothing hangs on a rail
        public string[] Away = new string[0];                                      // parts of other slots it can't sit beside, whichever comes first: those go back to the plain gun's
        public float HandFront, HandAside;                                         // magazines: how far forward and right the left hand moves for it while you load it, metres; needs GunSpec.LoadFront, as HandUp
        public float HandUp;                                                       // side parts: how far the left hand moves up for it, metres. Magazines: the same while you load it, on a gun with GunSpec.LoadFront
        public int Spare;                                                          // more spare rounds to carry
        public float HandTilt;                                                     // stocks: one that runs over the right hand turns it around the trigger finger, its back end down, degrees
        public float Rear;                                                         // stocks: where it ends behind the gun's zero, metres, if not where the gun says (GunSpec.Rear)
        public bool OnBore;                                                        // sights: over the barrel, on a gun whose other sights lie beside it (GunSpec.SightX)
        public float Damage;                                                       // magazines: what one of these does, in place of the gun's (GunShots.Damage); 0 = the same
        public GunRocket Rocket;                                                   // magazines of a launcher: what this rocket does, in place of the gun's (GunSpec.Rocket)
        public bool Folds;                                                         // under the barrel: legs that swing down when you lie down, pieces "under_" + id and that + "up"
        public bool BuiltIn;                                                       // sights: part of the gun itself, nothing goes on the rail. Under the barrel: it has a place of its own there and needs no rail
        public string Short { get { return Slot == GunSlot.Sight ? GunKitModel.ZoomText(Zoom) : ""; } }
    }

    // Where a rail lies on a barrel, metres: Out = from the bore to its face, End = its front end from the front of the receiver.
    // UnderEnd: the front end of the rail below, where it is shorter than the others (0 = End).
    // The names: pieces this barrel has in place of the gun's (GunSpec.GuardPiece and so on), for a gun whose barrels come with their own guard.
    // HandUp, HandBack: how far the left hand moves from where the borrowed animations have it, for a barrel that ends too soon. HandUp not on bare rails.
    internal class GunRails { public float UnderOut, SideOut, End, UnderEnd, HandUp, HandBack; public string Barrel, Guard, Railed, RearUp, RearDown; public float Below { get { return UnderEnd > 0f ? UnderEnd : End; } } }

    // One gun you can build on: the game's gun it replaces, its model, its mounts and where they are. Gun space: bore on
    // y = 0, front of the receiver at z = 0, metres.
    internal class GunSpec
    {
        public const string Rail = "rail", FrontPost = "AR-15 front sight", M14 = "M14", Thread = "5.56 thread", Stanag = "STANAG magazine well", BufferTube = "buffer tube", M4Barrel = "M4 barrel", M249Parts = "M249", OwnPaint = "paint of its own";
        // What pistols have, the same on every one of them (Nick, 1 Jan 2027: "pistol attachments ... will be different than rifle attachments").
        public const string PistolRail = "pistol rail", PistolSlide = "sight seat on the slide", PistolThread = "9 mm thread", M17Parts = "M17", AkParts = "AK", M107Parts = "M107", Mp5Parts = "MP5", SkParts = "Skorpion", MossParts = "590A1", At4Parts = "AT4", RpgParts = "RPG-7", M240Parts = "M240", M16Parts = "M16", Mk18Parts = "Mk 18", ScarParts = "SCAR-H", M24Parts = "M24", ValParts = "AS Val", SaigaParts = "Saiga-12", SvdParts = "SVD", RpdParts = "RPD", PmParts = "Makarov", M32Parts = "M32", PkmParts = "PKM", ShmelParts = "Shmel", XbowParts = "Crossbow";
        public const string Russian = "Russian side rail";                         // the rail on the left of the AK, the SVD, the RPD and the PKM, and the small things made for all of them
        public string Id, Name, Model, Setting;                                    // Model: the pieces only this gun has
        public string Also;                                                        // another gun's model file, for the pieces both have alike
        public string Prefab, Carrier, SecondPrefab;                               // the game's gun it stands in for in the lists, the one whose hands and animations it borrows, and that one with a second weapon under it
        public string SoundFrom;                                                   // another gun of the game that sounds more like it than the one it stands in for
        public const string OwnPrefab = "Reloaded ";                               // a Prefab that starts like this is none of the game's: the gun has a place of its own in the lists (OwnPlaces.cs)
        public bool OwnPlace { get { return Prefab.StartsWith(OwnPrefab, StringComparison.Ordinal); } }
        public string Tag;                                                         // the group it is listed under, one of the game's (WeaponManager.OFFICIAL_WEAPON_TAGS); null = that of the gun it stands in for
        public bool Borrows { get { return Prefab != Carrier; } }                  // then the sound still comes from Prefab, or SoundFrom
        public string[] Mounts; public string Plain;                               // Plain: the build it comes with
        public float Top, SightAt;                                                 // height of the top rail, and where a sight with Back = 0 sits
        public float SecondEnd;                                                    // second weapons keep one place on every barrel, where the game's hand reaches: as if the rail ended here
        // The game's gun under it: its moving pieces, where our zero lies on its body, and how high its bore is under the eye when aiming.
        public string Magazine, Pull; public float SeatY, SeatZ, BoreAtAim;
        public Dictionary<string, GunRails> Rails;                                 // by barrel
        public string[] FrontIron;                                                 // barrels without a front sight of their own: iron sights bring one
        public string TopPiece, RailsPiece;                                        // rails that only come with something on them (null = part of the gun)
        public string GuardPiece, RearUp, RearDown;                                // what the rails take the place of; its own rear sight, standing and folded under another sight
        public bool Legs;                                                          // a bipod of its own, pieces "legs" and "legsup"
        public bool Pistol;                                                        // a handgun: what you look through rides on the slide (the Pull), and its frame takes the stock's place
        public string Body;                                                        // the piece of the game's gun ours hangs on, where it isn't called like the gun
        public string[] Loose = new string[0];                                     // pieces of the game's gun next to that body, which ours takes the place of
        public float StageUp, StageFront;                                          // how far it moves up and forward in the hand of a soldier on a stage, who holds an M4's grip; for guns that are not on an M4's hands
        public bool OwnFirst;                                                      // its own parts come first in the lists
        public bool Always;                                                        // you can take it whatever the army brings
        public float LeftUp;                                                       // how far the left hand is lifted from where the borrowed animations have it, metres
        public bool RestsForScope;                                                 // those already make room for a long scope: the sight's own (GunPart.RestY, RestZ) don't come on top
        public float RestX, RestY, RestZ;                                          // a big gun is held lower and further away while you don't aim, metres
        public float FingerBack, FingerUp;                                         // where the right hand's trigger finger lies on the game's body, metres; for GunPart.HandTilt
        public float LoadFront;                                                    // how far its magazine goes in ahead of where the animations under it put theirs, metres: the left hand follows while it loads
        public bool Small;                                                         // no bigger than a pistol: the customize screen looks from as close
        // A pump gun: its forend, with all that hangs on it, rides on the Pull; the magazine is a tube of its own and rounds go in one at a time, from the game's
        // piece "Shell". BoltBack: how far the bolt runs back with it at most. PortUp: how high the game's hand brings a round to the open port, over our bore.
        // Port: where the empty ones fly out. RailedBack: how far the left hand moves back when something hangs on the forend's rails. All metres.
        public bool Pump; public float BoltBack, PortUp, RailedBack; public float[] Port;
        public bool Close { get { return Pistol || Small; } }
        public bool Fifty;                                                         // a .50: squadmates' sounds like one too, and it loads itself, so without the sound of a bolt worked by hand
        public bool NoSightSteps;                                                  // the game's animations under it know no second sight setting
        public bool Silent;                                                        // its silencer is part of it and its numbers are a silenced gun's already: no flash, never loud, nothing off its damage (SilencerModel)
        public bool LoadsItself;                                                   // stands in for, or sounds like, a gun worked by hand: without the sound of that; squadmates' sounds like it too
        public bool Bolt;                                                          // its bolt is worked by hand after every shot (BoltWork): the piece "handle" turns and slides, the right hand goes along
        public float Bow;                                                          // a crossbow: the distance its sights are set for, metres; 0 = a gun. Cocked and loaded by hand for every shot (BowLoad), and its bolts fly as "bolt_" + magazine (Bolts.cs)
        public float Zero { get { return Rocket != null ? Rocket.Zero : Bow; } }   // what it shoots falls so much that it leaves a little upward: the distance where it comes down on the line of sight; 0 = a bullet
        public bool Heavy;                                                         // a machine gun: for the squad's gunner, not for everyone
        public string[] Not;                                                       // parts its rails could hold but that don't belong on it
        public string QuietMuzzle = "silencer";                                    // its silencer, for the squad's switch
        public string[] Painted = { "metal", "poly" };                             // the colors a paint covers
        public float Rear = 0.43f, SideDown, CamoFrom = -0.45f;                    // its rear end behind the receiver's front, side rails below the bore, where a camouflage starts
        public GunShots Shots;                                                     // its own numbers
        // A launcher: what it shoots flies as our own piece "rocket_" + magazine, and "mag_" + magazine is what you see of it while it is loaded.
        public GunRocket Rocket;
        public float SightX;                                                       // a line of sight beside the bore: how far to the right, metres
        public float BoreAside;                                                    // how far right of the eye its bore is when aiming, before ours moves it
        public float BodyScale = 1f;                                               // the size of the game's piece ours hangs on, where that isn't 1
        public float PartScale = 1f;                                               // the size of that piece's own pieces (Pull, Magazine), where it isn't 1
        public float RightUp;                                                      // how far the right hand is lifted from where the animations have it, metres
        public bool Thrown { get { return Rocket != null && Rocket.Thrown; } }
        public bool Front { get { return Rocket != null && Rocket.Front; } }
        public bool Drum { get { return Rocket != null && Rocket.Drum; } }
        public float GripDown;                                                     // how much lower the left hand is on a grip below than on the bare handguard, metres
        public string RocketFrom;                                                  // the game's launcher whose rocket ours is a copy of, where its own fires a shell
        public bool PushArm;                                                       // its left hand is so far out that the shoulder has to come along
        public float LeftAside;                                                    // how far right the left hand moves from where the animations have it, metres
        public float AimFront;                                                     // how far the gun goes forward when aiming, metres: for sights that would be behind the eye
        public float[] Outside;                                                    // where our zero lies on what others see of the game's gun, where that is another mesh than in your hands: right, back, up, metres
        public string StockWord, SideWord;                                         // what the stock and the side slot are called, where the usual words don't fit
        public bool OwnColors;                                                     // its model file has a list of colors of its own; shared parts on it keep theirs
        public KeyValuePair<string, string>[] Ready;                               // builds that come with it

        public string SlotName(GunSlot s) { return StockWord != null && s == GunSlot.Stock ? StockWord : SideWord != null && s == GunSlot.Side ? SideWord : Pistol && s == GunSlot.Stock ? "Frame" : Pistol && s == GunSlot.Side ? "Rail" : Pump && s == GunSlot.Magazine ? "Spare shells" : Rocket != null && s == GunSlot.Magazine ? Drum ? "Grenades" : "Rocket" : Bow > 0f && s == GunSlot.Magazine ? "Bolts" : GunKitModel.SlotNames[(int)s]; }
        public bool Takes(GunPart p) { return p != null && (p.Mount == null || Array.IndexOf(Mounts, p.Mount) >= 0) && (Not == null || Array.IndexOf(Not, p.Id) < 0) && !((Pump || Rocket != null || Bow > 0f || OwnColors) && p.Slot == GunSlot.MagazineColor && p.Id != "own"); }
        // OwnFirst: its own parts before those any rail takes.
        public List<GunPart> Parts(GunSlot s) { var l = GunKitModel.For(s).Where(Takes); return (OwnFirst ? l.OrderBy(p => p.Mount == Rail || p.Mount == PistolSlide ? 1 : 0) : l).ToList(); }
        // The slots worth showing: those with a choice.
        public List<GunSlot> Slots() { return Enum.GetValues(typeof(GunSlot)).Cast<GunSlot>().Where(s => Parts(s).Count > 1).ToList(); }

        public static readonly GunSpec M4 = new GunSpec
        {
            Id = "m4", Name = "M4A1", Tag = "ASSAULT", Model = "m4", Setting = "GunPatriot", Prefab = "AR-15", Carrier = "AR-15", SecondPrefab = "AR-15 GL",
            Mounts = new[] { Rail, FrontPost, Thread, Stanag, BufferTube, M4Barrel }, Plain = "holo,hider,carbine,none,none,30,light,black,own",
            Top = 0.034f, SightAt = 0f, SecondEnd = 0.178f,
            Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.112f, SeatZ = 0.026f, BoreAtAim = -0.0493f, FrontIron = new[] { "long" },
            Rails = new Dictionary<string, GunRails>
            {
                { "carbine", new GunRails { UnderOut = 0.029f, SideOut = 0.029f, End = 0.178f } }, { "short", new GunRails { UnderOut = 0.029f, SideOut = 0.029f, End = 0.178f } },
                { "long", new GunRails { UnderOut = 0.025f, SideOut = 0.022f, End = 0.330f } },
            },
            Shots = new GunShots
            {
                Damage = 34f, Balance = 42f, Push = 70f, Speed = 910f, Full = 150f, Far = 500f, Least = 0.6f, Rpm = 800f, Auto = true, Reach = 500f,
                Rounds = 30, Spare = 180, Resupply = 30, Reload = 2.6f, Raise = 0.8f, Kick = 0.17f, KickRandom = 0.03f, Snap = 0.03f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.001f, Gain = 0.0015f, MaxHip = 0.02f, MaxAim = 0.005f, Stay = 0.13f, Calm = 0.3f,
            },
        };
        // Nick's favorite. On the PATRIOT's hands and animations, a little forward so its trigger lies under the finger; the sound is the SIGNAL DMR's.
        public static readonly GunSpec M21 = new GunSpec
        {
            Id = "m21", Name = "M21", Tag = "MARKSMAN", Model = "m21", Setting = "GunSignalDmr", Prefab = "DMR", Carrier = "AR-15", SecondPrefab = "AR-15 GL",
            Mounts = new[] { Rail, M14, OwnPaint }, Plain = "art,m14hider,m21,none,none,m14,walnut,own,own",
            Top = 0.040f, SightAt = 0f, SecondEnd = 0.178f,      // clear of the magazine's front (-0.026)
            Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.163f, SeatZ = 0.016f, BoreAtAim = -0.0593f, FrontIron = new string[0],
            TopPiece = "top_rail", RailsPiece = "rails", QuietMuzzle = "m14silencer", Painted = new[] { "olive", "wood" }, Rear = 0.532f, SideDown = 0.024f, CamoFrom = -0.54f,
            Rails = new Dictionary<string, GunRails> { { "m21", new GunRails { UnderOut = 0.064f, SideOut = 0.032f, End = 0.290f } } },
            Shots = new GunShots
            {
                Damage = 60f, Balance = 85f, Push = 120f, Speed = 853f, Full = 300f, Far = 900f, Least = 0.7f, Rpm = 400f, Auto = false, Reach = 900f,
                Rounds = 20, Spare = 100, Resupply = 20, Reload = 2.9f, Raise = 1f, Kick = 0.7f, KickRandom = 0.04f, Snap = 0.06f, SnapTime = 0.3f, SnapSpeed = 9f,
                Spread = 0.0003f, Gain = 0.003f, MaxHip = 0.03f, MaxAim = 0.004f, Stay = 0.2f, Calm = 0.45f,
            },
            Ready = new[]
            {
                Pair("Standard", "m21:art,m14hider,m21,none,none,m14,walnut,own,own"),
                Pair("Vietnam", "m21:art,m14silencer,m21,none,none,m14,walnut,own,own"),
                Pair("Iron sights", "m21:m14irons,m14hider,m21,none,none,m14,walnut,own,own"),
                Pair("Overwatch", "m21:art,m14hider,m21,bipod,none,m14,marksman,own,own"),
                Pair("Long range", "m21:mk5,m14hider,m21,bipod,none,m14,marksman,own,own"),
                Pair("Ghost", "m21:scope,m14silencer,m21,bipod,laser,m14,marksman,woodland,gun"),
            },
        };
        // The squad's machine gun (Nick, 1 Jan 2027). On the PATRIOT's hands like the M21, and its belt moves as the magazine; its name in the
        // lists and its sound are those of the game's HMG. Its own bipod folds out when you lie down. No launchers under it, and no sniper
        // scopes: they would lie on its rear sight.
        public static readonly GunSpec M249 = new GunSpec
        {
            Id = "m249", Name = "M249", Tag = "SUPPORT", Model = "m249", Setting = "GunHmg", Prefab = "Machine Gun", Carrier = "AR-15", SecondPrefab = "AR-15 GL",
            Mounts = new[] { Rail, Thread, M249Parts }, Not = new[] { "bipod", "launcher", "m320", "m26", "art", "m3a", "mk5", "atacr" }, Plain = "m249irons,hider,m249,none,none,box,m249,black,own",
            Top = 0.046f, SightAt = -0.028f, SecondEnd = 0.136f, Legs = true, Heavy = true, Always = true,
            Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.157f, SeatZ = 0.037f, BoreAtAim = -0.0383f, FrontIron = new string[0],      // between the trigger (0.052 further forward than the M4's) and the grip (0.035)
            RailsPiece = "rails", GuardPiece = "guard", RearUp = "rear_up", RearDown = "rear_down", Rear = 0.544f, SideDown = 0.026f, CamoFrom = -0.55f,
            Rails = new Dictionary<string, GunRails>
            {
                { "m249", new GunRails { UnderOut = 0.074f, SideOut = 0.036f, End = 0.200f, UnderEnd = 0.182f } }, { "m249short", new GunRails { UnderOut = 0.074f, SideOut = 0.036f, End = 0.200f, UnderEnd = 0.182f } },      // below: the grips in the middle of the short rail, 4 to 136 mm
            },
            Shots = new GunShots
            {
                Damage = 34f, Balance = 45f, Push = 70f, Speed = 915f, Full = 200f, Far = 700f, Least = 0.6f, Rpm = 800f, Auto = true, Reach = 700f,
                Rounds = 200, Spare = 400, Resupply = 100, Reload = 5.5f, Raise = 1.4f, Kick = 0.13f, KickRandom = 0.035f, Snap = 0.025f, SnapTime = 0.16f, SnapSpeed = 8f,
                Spread = 0.0015f, Gain = 0.0012f, MaxHip = 0.035f, MaxAim = 0.008f, Stay = 0.12f, Calm = 0.45f, Prone = 0.35f,
            },
            Ready = new[]
            {
                Pair("Standard", "m249:m249irons,hider,m249,none,none,box,m249,black,own"),
                Pair("Gunner", "m249:combat,hider,m249,vgrip,laser,box,m249,black,own"),
                Pair("Paratrooper", "m249:holo,hider,m249short,agrip,light,pouch,para,black,own"),
                Pair("Night raid", "m249:holomag,silencer,m249short,vgrip,both,pouch,para,night,gun"),
                Pair("Desert", "m249:specter,brake,m249,none,laser,box,m249,tan,sand"),
            },
        };
        // The Army's pistol (Nick, 1 Jan 2027). It stands in for the game's S-IND7 and keeps that one's hands, animations and sound: the slide
        // runs back with every shot and stays open on an empty magazine. In the side slot its light hangs below, on the rail under the barrel.
        public static readonly GunSpec M17 = new GunSpec
        {
            Id = "m17", Name = "M17", Tag = "HANDGUNS", Model = "m17", Setting = "GunPistol", Prefab = "S-IND7", Carrier = "S-IND7", SecondPrefab = "S-IND7",
            Mounts = new[] { PistolRail, PistolSlide, PistolThread, M17Parts, OwnPaint }, Plain = "m17irons,m17muzzle,m17,none,none,m17mag,m17tan,own,own",
            Top = 0.0064f, SightAt = -0.144f, SecondEnd = 0f, Pistol = true, Body = "Handle", Loose = new[] { "Mag", "Bullet hole", "Cylinder" }, StageUp = -0.017f,      // its trigger 17 mm higher than the M4's, and as far back
            Magazine = "Mag", Pull = "Top.001", SeatY = -0.172f, SeatZ = 0.092f, BoreAtAim = -0.0257f, FrontIron = new string[0],
            QuietMuzzle = "pistolsilencer", Painted = new[] { "coyote", "sand", "sand2" }, Rear = 0.2036f, CamoFrom = -0.45f,
            Rails = new Dictionary<string, GunRails> { { "m17", new GunRails { UnderOut = 0.0347f, SideOut = 0.010f, End = -0.024f } } },
            Shots = new GunShots
            {
                Damage = 28f, Balance = 32f, Push = 45f, Speed = 365f, Full = 25f, Far = 100f, Least = 0.5f, Rpm = 450f, Auto = false, Reach = 100f,
                Rounds = 17, Spare = 51, Resupply = 17, Reload = 1.7f, Raise = 0.35f, Kick = 0.3f, KickRandom = 0.05f, Snap = 0.28f, SnapTime = 0.3f, SnapSpeed = 12f,
                Spread = 0.003f, Gain = 0.005f, MaxHip = 0.028f, MaxAim = 0.010f, Stay = 0.25f, Calm = 0.45f,
            },
            Ready = new[]
            {
                Pair("Standard", "m17:m17irons,m17muzzle,m17,none,none,m17mag,m17tan,own,own"),
                Pair("Patrol", "m17:pistoldot,m17muzzle,m17,none,pistollight,m17mag,m17tan,own,own"),
                Pair("House search", "m17:pistoldot,m17muzzle,m17,none,pistollaser,m17long,m17black,own,black"),
                Pair("Ghost", "m17:m17irons,pistolsilencer,m17,none,none,m17mag,m17black,black,black"),
                Pair("Night raid", "m17:pistoldot,pistolsilencer,m17,none,pistollaser,m17long,m17black,night,black"),
            },
        };
        // The enemy's rifle (Nick, 1 Jan 2027: "an AK for the enemy, so they stop carrying the game's own rifles", then "an old school wood variant and
        // then an ak47u variant"). One gun: the barrel brings its own handguard, so the black AK-74M, the wooden one and the short AKS-74U are builds of it.
        // It stands in for the game's RK-44 and uses that one's own hands, reload and sound. No launchers: they would run into the curved magazine.
        public static readonly GunSpec AK = new GunSpec
        {
            Id = "ak", Name = "AK-74", Tag = "ASSAULT", Model = "ak", Setting = "GunAk", Prefab = "AK", Carrier = "AK", SecondPrefab = "AK", Always = true, NoSightSteps = true, OwnFirst = true,
            Mounts = new[] { Rail, AkParts, Russian }, Not = new[] { "bipod", "launcher", "m320", "m26", "art", "m3a", "mk5", "atacr" }, Plain = "akirons,akbrake,ak,none,none,ak30,aksolid,black,own",
            Top = 0.046f, SightAt = -0.040f, SecondEnd = 0f, StageUp = -0.004f, StageFront = 0.050f,      // its trigger lies 55 mm further back than the M4's, its grip 40
            Magazine = "Magazine", Pull = "Slide", SeatY = -0.095f, SeatZ = 0.004f, BoreAtAim = -0.0658f, FrontIron = new string[0],
            TopPiece = "top_rail", QuietMuzzle = "aksilencer", Rear = 0.504f, SideDown = 0.006f, CamoFrom = -0.51f,
            Rails = new Dictionary<string, GunRails>
            {
                { "ak", AkRails("ak", "guard_ak", false) }, { "akwood", AkRails("ak", "guard_akwood", false) }, { "aksu", AkRails("aksu", "guard_aksu", true) }, { "aksublack", AkRails("aksu", "guard_aksublack", true) },
            },
            Shots = new GunShots
            {
                Damage = 34f, Balance = 42f, Push = 70f, Speed = 900f, Full = 150f, Far = 500f, Least = 0.6f, Rpm = 650f, Auto = true, Reach = 500f,
                Rounds = 30, Spare = 180, Resupply = 30, Reload = 2.5f, Raise = 0.8f, Kick = 0.2f, KickRandom = 0.035f, Snap = 0.032f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.0014f, Gain = 0.0016f, MaxHip = 0.021f, MaxAim = 0.006f, Stay = 0.14f, Calm = 0.32f,
            },
            Ready = new[]
            {
                Pair("AK-74M", "ak:akirons,akbrake,ak,none,none,ak30,aksolid,black,own"),
                Pair("Old school", "ak:akirons,akbrake,akwood,none,none,akrust,akwood,black,own"),
                Pair("AKS-74U", "ak:akirons,akbooster,aksu,none,none,akrust,akfold,black,own"),
                Pair("AKS-74U black", "ak:akirons,akbooster,aksublack,none,none,ak30,akfold,black,own"),
                Pair("Patrol", "ak:kobra,akbrake,ak,akgrip,aklight,ak30,aksolid,black,own"),
                Pair("Marksman", "ak:pso,akbrake,akwood,none,none,akrust,akwood,black,own"),
                Pair("Night raid", "ak:kobra,pbs4,aksublack,akgrip,akboth,ak30,akfold,black,own"),
                Pair("Support", "ak:kashtan,akbrake,ak,akgrip,aklaser,ak45,aksolid,olive,own"),
                Pair("With rails", "ak:holo,aksilencer,ak,vgrip,both,ak30,akfold,black,own"),
            },
        };
        // Nick, 1 Jan 2027: "Next weapon I'm thinking a barrett 50 cal". It stands in for the game's sniper rifle, the SL-DEFENDER, and has its sound, but not its hands:
        // those hold a short rifle with a bolt behind the grip. On the PATRIOT's instead, with the left hand lifted to the deep receiver. One hit is enough for a
        // soldier out to 1,600 m, and it harms what heavy machine guns harm: jeeps, helicopters, planes, boats. Rails only on top, so nothing hangs below or at the side.
        public static readonly GunSpec M107 = new GunSpec
        {
            Id = "m107", Name = "Barrett M107", Tag = "MARKSMAN", Model = "m107", Setting = "GunSlDefender", Prefab = "sniper", Carrier = "AR-15", SecondPrefab = "AR-15 GL", Always = true, Fifty = true,
            Mounts = new[] { Rail, M107Parts }, Not = new[] { "vgrip", "agrip", "bipod", "launcher", "m320", "m26", "laser", "light", "both", "left", "right" }, Plain = "mk5,m107brake,m107,none,none,m107mag,m107stock,black,own",
            Top = 0.042f, SightAt = 0.012f, SecondEnd = 0f, Legs = true, LeftUp = 0.032f, RestX = 0.020f, RestY = -0.070f, RestZ = 0.040f, RestsForScope = true,
            Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.149f, SeatZ = 0.053f, BoreAtAim = -0.0223f, FrontIron = new string[0],      // trigger 170 mm behind the receiver's front and 108 below the bore, under the finger
            RearUp = "rear_up", RearDown = "rear_down", QuietMuzzle = "m107silencer", Rear = 0.583f, CamoFrom = -0.585f,
            Rails = new Dictionary<string, GunRails> { { "m107", new GunRails { UnderOut = 0.033f, SideOut = 0.028f, End = 0.385f } }, { "m107short", new GunRails { UnderOut = 0.033f, SideOut = 0.028f, End = 0.385f } } },
            Shots = new GunShots
            {
                Damage = 150f, Balance = 200f, Push = 400f, Speed = 853f, Full = 600f, Far = 1800f, Least = 0.6f, Rpm = 120f, Auto = false, Reach = 1800f, Hard = true,
                Rounds = 10, Spare = 40, Resupply = 10, Reload = 4f, Raise = 1.6f, Kick = 1f, KickRandom = 0.06f, Snap = 0.14f, SnapTime = 0.5f, SnapSpeed = 8f,
                Spread = 0.0002f, Gain = 0.02f, MaxHip = 0.07f, MaxAim = 0.006f, Stay = 0.35f, Calm = 0.9f, Prone = 0.4f,
            },
            Ready = new[]
            {
                Pair("Standard", "m107:mk5,m107brake,m107,none,none,m107mag,m107stock,black,own"),
                Pair("Extreme range", "m107:atacr,m107round,m107,none,none,m107mag,m107leg,tan,sand"),
                Pair("Ghost", "m107:mk5,m107silencer,m107short,none,none,m107mag,m107leg,woodland,gun"),
                Pair("On the move", "m107:combat,m107brake,m107short,none,none,m107five,m107stock,olive,own"),
                Pair("Iron sights", "m107:m107irons,m107brake,m107,none,none,m107mag,m107stock,black,own"),
            },
        };
        // First of Nick's list of 1 Jan 2027: "MP5, Skorpion, Mossberg 590A1, ...". On the pictures: "Looks great". It stands in for the game's RIPCORD and has its
        // sound, on the PATRIOT's hands. One gun, four fronts: the barrel brings its handguard, so the MP5A3, A2, SD and K are builds of it. Like the AK it
        // comes with its own parts. No sniper scopes: they would lie on its rear sight. No launchers and no bipod: it is too small for them.
        public static readonly GunSpec MP5 = new GunSpec
        {
            Id = "mp5", Name = "MP5", Model = "mp5", Setting = "GunMp5", Prefab = "PP90", Carrier = "AR-15", SecondPrefab = "AR-15 GL", Always = true, OwnFirst = true,
            Mounts = new[] { Rail, Mp5Parts }, Not = new[] { "bipod", "launcher", "m320", "m26", "scope", "art", "m3a", "mk5", "atacr" }, Plain = "mp5irons,mp5muzzle,mp5,none,none,mp5mag,mp5a3,black,own",
            Top = 0.047f, SightAt = -0.072f, SecondEnd = 0f,
            Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.112f, SeatZ = 0.031f, BoreAtAim = -0.0443f, FrontIron = new string[0],
            TopPiece = "top_rail", QuietMuzzle = "mp5silencer", Rear = 0.474f, SideDown = 0.002f, CamoFrom = -0.48f,
            Rails = new Dictionary<string, GunRails>
            {
                { "mp5", Mp5Rails("mp5", "guard_mp5") }, { "mp5slim", Mp5Rails("mp5", "guard_mp5slim") }, { "mp5sd", Mp5Rails("mp5sd", "guard_mp5sd") },
                { "mp5k", new GunRails { UnderOut = 0.033f, SideOut = 0.031f, End = 0.115f, UnderEnd = 0.135f, Guard = "guard_mp5k", Railed = "rails_mp5k", HandUp = -0.025f, HandBack = -0.072f } },      // the ends are not the rail's (0.068): so a grip, laser or light sits in its middle
            },
            Shots = new GunShots
            {
                Damage = 28f, Balance = 34f, Push = 50f, Speed = 400f, Full = 50f, Far = 200f, Least = 0.5f, Rpm = 800f, Auto = true, Reach = 200f,
                Rounds = 30, Spare = 180, Resupply = 30, Reload = 2.3f, Raise = 0.55f, Kick = 0.10f, KickRandom = 0.025f, Snap = 0.02f, SnapTime = 0.15f, SnapSpeed = 8f,
                Spread = 0.0018f, Gain = 0.0011f, MaxHip = 0.014f, MaxAim = 0.005f, Stay = 0.12f, Calm = 0.25f,
            },
            Ready = new[]
            {
                Pair("MP5A3", "mp5:mp5irons,mp5muzzle,mp5,none,none,mp5mag,mp5a3,black,own"),
                Pair("MP5A2", "mp5:mp5irons,mp5muzzle,mp5slim,none,none,mp5mag,mp5a2,black,own"),
                Pair("MP5SD", "mp5:mp5irons,mp5muzzle,mp5sd,none,none,mp5mag,mp5a3,black,own"),
                Pair("MP5K", "mp5:mp5irons,mp5muzzle,mp5k,none,none,mp5short,mp5cap,black,own"),
                Pair("House search", "mp5:mp5dot,mp5muzzle,mp5,none,mp5light,mp5dual,mp5in,black,own"),
                Pair("Night raid", "mp5:mp5dot,mp5silencer,mp5,none,mp5light,mp5mag,mp5in,night,own"),
                Pair("Quiet and far", "mp5:mp5scope,mp5muzzle,mp5sd,none,none,mp5mag,mp5a2,black,own"),
                Pair("With rails", "mp5:holo,mp5silencer,mp5,vgrip,both,mp5mag,mp5a3,black,own"),
            },
        };
        // Second of Nick's list: "Skorpion". On the pictures: "Looks great". The vz. 61, in the slot for sidearms: it stands in for the game's AUTOMATICO and keeps
        // that one's hands, sound and reload, because its left hand holds a grip in front of the trigger just where our magazine hangs. The game's magazine goes
        // into the grip, ours 109 mm further forward, so the left hand is moved there while it loads (LoadFront). Zero is the muzzle here, not the receiver's front.
        public static readonly GunSpec Skorpion = new GunSpec
        {
            Id = "skorpion", Name = "Skorpion", Model = "skorpion", Setting = "GunSkorpion", Prefab = "Beretta", Carrier = "Beretta", SecondPrefab = "Beretta", Always = true, OwnFirst = true, NoSightSteps = true, Small = true,
            Mounts = new[] { Rail, SkParts }, Not = new[] { "vgrip", "agrip", "bipod", "launcher", "m320", "m26", "laser", "light", "both", "left", "right", "holomag", "scope", "art", "m3a", "mk5", "atacr" }, Plain = "skirons,skmuzzle,skorpion,none,none,sk20,skfold,black,own",
            Top = 0.041f, SightAt = -0.066f, SecondEnd = 0f, StageUp = -0.012f, StageFront = 0.078f,      // its trigger 78 mm further back than the M4's and 12 higher
            Magazine = "Magazine", Pull = "Slide", SeatY = -0.150f, SeatZ = 0.073f, BoreAtAim = -0.0280f, LoadFront = 0.109f, FingerBack = 0.045f, FingerUp = 0.022f, FrontIron = new string[0],
            TopPiece = "top_rail", RearUp = "rear_up", RearDown = "rear_down", QuietMuzzle = "sksilencer", Rear = 0.270f, CamoFrom = -0.53f,
            Rails = new Dictionary<string, GunRails> { { "skorpion", new GunRails { UnderOut = 0.022f, SideOut = 0.018f, End = -0.046f } } },
            Shots = new GunShots
            {
                Damage = 24f, Balance = 28f, Push = 40f, Speed = 320f, Full = 25f, Far = 120f, Least = 0.5f, Rpm = 850f, Auto = true, Reach = 120f,
                Rounds = 20, Spare = 120, Resupply = 20, Reload = 2.0f, Raise = 0.4f, Kick = 0.10f, KickRandom = 0.03f, Snap = 0.025f, SnapTime = 0.14f, SnapSpeed = 9f,
                Spread = 0.0028f, Gain = 0.0015f, MaxHip = 0.018f, MaxAim = 0.008f, Stay = 0.12f, Calm = 0.25f,
            },
            Ready = new[]
            {
                Pair("Standard", "skorpion:skirons,skmuzzle,skorpion,none,none,sk20,skfold,black,own"),
                Pair("On the shoulder", "skorpion:skirons,skmuzzle,skorpion,none,none,sk20,skout,black,own"),
                Pair("In the pocket", "skorpion:skirons,skmuzzle,skorpion,none,none,sk10,sknone,black,own"),
                Pair("Ghost", "skorpion:skirons,sksilencer,skorpion,none,none,sk20,skoutblack,black,own"),
                Pair("House search", "skorpion:skirons,skmuzzle,skorpion,none,sklaser,sk30,skfold,black,own"),
                Pair("Night raid", "skorpion:micro,sksilencer,skorpion,none,sklight,sk30,skoutblack,night,own"),
                Pair("With a red dot", "skorpion:holo,skmuzzle,skorpion,none,none,sk20,skout,olive,own"),
            },
        };
        // Third of Nick's list: "Mossberg 590A1". On the pictures: "That looks awesome". It stands in for the game's own pump shotgun, the 76 EAGLE, and keeps that one's
        // hands, sound and animations: they pump after every shot, push the shells into the tube one by one, and lay the first one into the open port of an
        // empty gun. Buckshot: nine pellets a shot. Everything on the forend rides with it. No scopes and no grips: the hand that pumps holds the forend itself.
        public static readonly GunSpec M590 = new GunSpec
        {
            Id = "m590", Name = "Mossberg 590A1", Tag = "CLOSE QUARTERS", Model = "m590", Setting = "GunMossberg", Prefab = "Shotgun", Carrier = "Shotgun", SecondPrefab = "Shotgun", Always = true, OwnFirst = true, NoSightSteps = true,
            Mounts = new[] { Rail, MossParts }, Not = new[] { "vgrip", "agrip", "bipod", "launcher", "m320", "m26", "holomag", "combat", "scope", "art", "m3a", "mk5", "atacr" }, Plain = "m590ghost,m590muzzle,m590,none,none,m590none,m590stock,black,own",
            Top = 0.029f, SightAt = 0.014f, SecondEnd = 0f, StageUp = -0.010f, StageFront = 0.039f,      // its trigger 39 mm further back than the M4's and 10 higher
            Pull = "Pump", SeatY = -0.060f, SeatZ = -0.018f, BoreAtAim = -0.0840f, FrontIron = new string[0], Pump = true, BoltBack = 0.068f, PortUp = 0.037f, RailedBack = 0.040f, Port = new[] { 0.017f, 0.002f, -0.054f },
            TopPiece = "top_rail", RailsPiece = "rails_m590", GuardPiece = "pump_m590", RearUp = "rear_ghost", QuietMuzzle = "m590silencer", Rear = 0.526f, SideDown = 0.026f, CamoFrom = -0.53f,
            Rails = new Dictionary<string, GunRails>
            {
                { "m590", MossRails("m590", null) }, { "m590bare", MossRails("m590bare", null) }, { "m590wood", MossRails("m590bare", "pump_wood") }, { "m590short", MossRails("m590short", null) }, { "m590stub", MossRails("m590stub", null) },
            },
            Shots = new GunShots
            {
                Damage = 25f, Balance = 40f, Push = 50f, Speed = 400f, Full = 15f, Far = 70f, Least = 0.25f, Rpm = 85f, Auto = false, Reach = 60f, Pellets = 9, Each = 0.6f,
                Rounds = 9, Spare = 27, Resupply = 9, Reload = 4f, Raise = 0.8f, Kick = 2.6f, KickRandom = 0.2f, Snap = 0.3f, SnapTime = 0.6f, SnapSpeed = 4f,
                Spread = 0.014f, Gain = 0.004f, MaxHip = 0.012f, MaxAim = 0.002f, Stay = 0.3f, Calm = 0.6f,
            },
            Ready = new[]
            {
                Pair("Standard", "m590:m590ghost,m590muzzle,m590,none,none,m590none,m590stock,black,own"),
                Pair("Trench", "m590:m590ghost,m590muzzle,m590,m590bayonet,none,m590six,m590stock,black,own"),
                Pair("Old school", "m590:m590ghost,m590muzzle,m590wood,none,none,m590none,m590walnut,black,own"),
                Pair("Door opener", "m590:micro,m590breacher,m590stub,none,m590laser,m590six,m590carbine,black,own"),
                Pair("House search", "m590:holo,m590muzzle,m590short,none,m590light,m590six,m590shells,black,own"),
                Pair("Ghost", "m590:m590ghost,m590silencer,m590stub,none,none,m590six,m590carbine,night,own"),
                Pair("With rails", "m590:holo,m590muzzle,m590short,none,both,m590six,m590carbine,tan,own"),
                Pair("In the backpack", "m590:m590ghost,m590muzzle,m590stub,none,none,m590none,m590pistol,black,own"),
            },
        };
        // Fourth of the list, on the pictures: "the AT4 looks great". It stands in for the game's DAGGER, on that one's hands and sound. One rocket in a tube you throw
        // away: the next one comes up as if you took out another weapon. No lock, it flies where you aim. Its sights lie left of the tube, and so does the
        // rail for a red dot. The game's hands hold two grips under a thinner tube, ours are lifted to its skin.
        public static readonly GunSpec AT4 = new GunSpec
        {
            Id = "at4", Name = "AT4", Tag = "ANTI ARMOR", Model = "at4", Setting = "GunAt4", Prefab = "SMAW", Carrier = "SMAW", SecondPrefab = "SMAW", Body = "Smaw", Always = true, OwnFirst = true, NoSightSteps = true, OwnColors = true,
            Mounts = new[] { Rail, At4Parts, OwnPaint }, Not = new[] { "vgrip", "agrip", "bipod", "launcher", "m320", "m26", "laser", "light", "both", "left", "right", "holomag", "specter", "combat", "scope", "art", "m3a", "mk5", "atacr" },
            Plain = "at4irons,at4muzzle,at4,none,none,at4round,at4stock,own,own", QuietMuzzle = null, Painted = new[] { "tube", "tube2" },
            Top = 0.080f, SightAt = -0.216f, SightX = -0.037f, SecondEnd = 0f, StageFront = 0.28f,      // z = 0 is the muzzle, so everything lies behind it
            Magazine = "Smaw Rocket Container", Pull = "", BodyScale = 0.624f, SeatY = -0.400f, SeatZ = 0f, BoreAtAim = -0.0579f, BoreAside = 0.0421f, LeftUp = 0.072f, RightUp = 0.078f, FrontIron = new string[0],
            TopPiece = "top_rail", RearUp = "rear_up", RearDown = "rear_down", Rear = 1.020f, CamoFrom = -1.02f,
            Rails = new Dictionary<string, GunRails> { { "at4", new GunRails { UnderOut = 0.050f, SideOut = 0.050f, End = 0f } } },
            Rocket = new GunRocket { Blast = 300f, BlastRange = 7f, Zero = 200f, Thrown = true },
            Shots = new GunShots
            {
                Damage = 2000f, Balance = 400f, Push = 500f, Speed = 290f, Full = 1000f, Far = 1001f, Least = 1f, Rpm = 60f, Auto = false, Reach = 500f,
                Rounds = 1, Spare = 2, Resupply = 1, Reload = 3.2f, Raise = 1f, Kick = 1.2f, KickRandom = 0.1f, Snap = 0.1f, SnapTime = 0.5f, SnapSpeed = 4f,
                Spread = 0.001f, Gain = 0f, MaxHip = 0f, MaxAim = 0f, Stay = 0.3f, Calm = 0.5f,
            },
            Ready = new[]
            {
                Pair("Standard", "at4:at4irons,at4muzzle,at4,none,none,at4round,at4stock,own,own"),
                Pair("With a red dot", "at4:reddot,at4muzzle,at4,none,none,at4round,at4stock,own,own"),
                Pair("Desert", "at4:holo,at4muzzle,at4,none,none,at4round,at4stock,tan,own"),
            },
        };
        // Fifth of the list (Nick, 1 Jan 2027: "That looks great"). On the SLAM-R's hands, which hold two grips as ours has them, with the DAGGER's rocket: the SLAM-R's
        // own is a shell without smoke. It loads from the front, the game's from behind, so the reload is our own (FrontLoad).
        public static readonly GunSpec RPG7 = new GunSpec
        {
            Id = "rpg7", Name = "RPG-7", Tag = "ANTI ARMOR", Model = "rpg7", Setting = "GunRpg7", Prefab = "Carl Gustav", Carrier = "Carl Gustav", SecondPrefab = "Carl Gustav", RocketFrom = "SMAW", Always = true, OwnFirst = true, NoSightSteps = true, OwnColors = true,
            Mounts = new[] { Rail, RpgParts, OwnPaint }, Not = new[] { "vgrip", "agrip", "bipod", "launcher", "m320", "m26", "laser", "light", "both", "left", "right", "holomag", "specter", "combat", "scope", "art", "m3a", "mk5", "atacr" },
            Plain = "pgo,rpgmuzzle,rpg7,none,none,pg7,rpgsling,own,own", QuietMuzzle = null, Painted = new[] { "tube", "tube2" },
            Top = 0.084f, SightAt = -0.264f, SightX = -0.047f, SecondEnd = 0f, StageUp = -0.008f, StageFront = 0.061f,      // z = 0 is the muzzle; its trigger 61 mm further back than the M4's and 8 higher
            Magazine = "Carl Gustav Round", Pull = "", SeatY = -0.287f, SeatZ = -0.003f, BoreAtAim = -0.113f, BoreAside = 0.037f, LeftAside = 0.015f, AimFront = 0.14f, RestX = 0.03f, RestY = -0.05f, RestZ = 0.20f, FrontIron = new string[0],
            Outside = new[] { -0.029f, -0.684f, 0.013f },      // the soldiers' hands are 25 cm apart there: the right one on our rear grip, the left one under the tube
            TopPiece = "top_rail", RearUp = "rear_up", RearDown = "rear_down", Rear = 0.950f, CamoFrom = -0.95f,
            Rails = new Dictionary<string, GunRails> { { "rpg7", new GunRails { UnderOut = 0.030f, SideOut = 0.030f, End = 0f, HandBack = -0.095f } } },
            Rocket = new GunRocket { Direct = 1500f, Blast = 300f, BlastRange = 7f, Zero = 200f, Front = true, Ahead = 0.372f },
            Shots = new GunShots
            {
                Damage = 1500f, Balance = 400f, Push = 500f, Speed = 220f, Full = 1000f, Far = 1001f, Least = 1f, Rpm = 60f, Auto = false, Reach = 500f,
                Rounds = 1, Spare = 3, Resupply = 1, Reload = 4.5f, Raise = 1f, Kick = 1f, KickRandom = 0.1f, Snap = 0.1f, SnapTime = 0.5f, SnapSpeed = 4f,
                Spread = 0.0015f, Gain = 0f, MaxHip = 0f, MaxAim = 0f, Stay = 0.3f, Calm = 0.5f,
            },
            Ready = new[]
            {
                Pair("Standard", "rpg7:pgo,rpgmuzzle,rpg7,none,none,pg7,rpgsling,own,own"),
                Pair("Iron sights", "rpg7:rpgirons,rpgmuzzle,rpg7,none,none,pg7,rpgsling,own,own"),
                Pair("Tank hunter", "rpg7:pgo,rpgmuzzle,rpg7,none,none,pg7vr,rpgsling,own,own"),
                Pair("Against soldiers", "rpg7:rpgirons,rpgmuzzle,rpg7,none,none,og7,rpgsling,own,own"),
                Pair("House clearer", "rpg7:reddot,rpgmuzzle,rpg7,none,none,tbg7,rpgsling,black,own"),
            },
        };
        // Sixth of the list: the squad's heavier machine gun, in 7.62. On the PATRIOT's hands like the M249, and further back in them: its trigger lies 57 mm behind
        // that one's, so its left hand goes as far forward again, past the belt, to the tray under the barrel. It stands in for the SUPERNOVA, the game's
        // long range automatic rifle (it has no second machine gun), with the sound of the HMG.
        public static readonly GunSpec M240 = new GunSpec
        {
            Id = "m240", Name = "M240B", Tag = "SUPPORT", Model = "m240", Setting = "GunM240", Prefab = "L85 _SA80", Carrier = "AR-15", SecondPrefab = "AR-15 GL", SoundFrom = "Machine Gun",
            Mounts = new[] { Rail, M240Parts }, Not = new[] { "bipod", "launcher", "m320", "m26", "art", "m3a", "mk5", "atacr" }, Plain = "m240irons,m240hider,m240,none,none,soft100,m240,black,own",
            Top = 0.050f, SightAt = -0.086f, SecondEnd = 0.136f, Legs = true, Heavy = true, Always = true, OwnFirst = true, QuietMuzzle = "m240silencer",
            Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.214f, SeatZ = 0.038f, BoreAtAim = -0.0373f, LeftUp = -0.022f, LeftAside = -0.018f, LoadFront = 0.001f, PushArm = true, FrontIron = new string[0],
            RearUp = "rear_up", RearDown = "rear_down", Rear = 0.610f, SideDown = 0.038f, CamoFrom = -0.61f,
            Rails = new Dictionary<string, GunRails> { { "m240", M240Rails() }, { "m240short", M240Rails() } },
            Shots = new GunShots
            {
                Damage = 52f, Balance = 75f, Push = 110f, Speed = 853f, Full = 300f, Far = 1000f, Least = 0.65f, Rpm = 650f, Auto = true, Reach = 900f,
                Rounds = 100, Spare = 300, Resupply = 50, Reload = 5.5f, Raise = 1.7f, Kick = 0.24f, KickRandom = 0.05f, Snap = 0.035f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.0013f, Gain = 0.0017f, MaxHip = 0.042f, MaxAim = 0.010f, Stay = 0.14f, Calm = 0.5f, Prone = 0.3f,
            },
            Ready = new[]
            {
                Pair("Standard", "m240:m240irons,m240hider,m240,none,none,soft100,m240,black,own"),
                Pair("Gunner", "m240:mgo,m240hider,m240,vgrip,laser,soft100,m240,black,own"),
                Pair("Heat hunter", "m240:pas13,m240hider,m240,none,laser,soft100,m240,black,own"),
                Pair("Hold the line", "m240:mgo,m240hider,m240,none,none,can200,m240,black,own"),
                Pair("Light", "m240:holo,m240hider,m240short,agrip,light,belt50,m240slide,black,own"),
                Pair("Night raid", "m240:pas13,m240silencer,m240short,vgrip,both,soft100,m240slide,night,gun"),
            },
        };
        // Seventh of the list: the M4's receiver with a 20 inch barrel, a long handguard and a fixed stock. What both have alike comes from the M4's file (Also), and the
        // PATRIOT's hands and sound fit as they are. It stands in for the PATRIOT TAC. Like the real one it has no full auto: three rounds a pull, or one.
        public static readonly GunSpec M16 = new GunSpec
        {
            Id = "m16", Name = "M16A4", Tag = "ASSAULT", Model = "m16", Also = "m4", Setting = "GunM16", Prefab = "AR-15 Spec Ops", Carrier = "AR-15", SecondPrefab = "AR-15 GL", SoundFrom = "AR-15", Always = true,
            Mounts = new[] { Rail, FrontPost, Thread, Stanag, BufferTube, M16Parts }, Plain = "combat,hider,m16,none,none,30,m16,black,gray",
            Top = 0.034f, SightAt = 0f, SecondEnd = 0.178f, Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.112f, SeatZ = 0.026f, BoreAtAim = -0.0493f, FrontIron = new string[0], Rear = 0.465f, CamoFrom = -0.47f,
            Rails = new Dictionary<string, GunRails> { { "m16", M16Rails("guard_ras") }, { "m16bare", M16Rails("guard_bare") }, { "m16round", M16Rails("guard_round") } },
            Shots = new GunShots
            {
                Damage = 34f, Balance = 42f, Push = 70f, Speed = 948f, Full = 200f, Far = 600f, Least = 0.6f, Rpm = 800f, Auto = true, Burst = 3, Reach = 600f,
                Rounds = 30, Spare = 180, Resupply = 30, Reload = 2.6f, Raise = 0.95f, Kick = 0.15f, KickRandom = 0.025f, Snap = 0.028f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.0007f, Gain = 0.0012f, MaxHip = 0.022f, MaxAim = 0.004f, Stay = 0.13f, Calm = 0.28f,
            },
            Ready = new[]
            {
                Pair("Standard", "m16:combat,hider,m16,none,none,30,m16,black,gray"),
                Pair("Carry handle", "m16:carry,hider,m16,none,none,30,m16,black,gray"),
                Pair("Cheese grater", "m16:combat,hider,m16bare,none,none,30,m16,black,gray"),
                Pair("Old school", "m16:carry,hider,m16round,none,none,30,m16,black,gray"),
                Pair("Marine", "m16:combat,hider,m16,vgrip,laser,30,m16,black,gray"),
                Pair("Fixed bayonets", "m16:carry,hider,m16,m16bayonet,none,30,m16,black,gray"),
                Pair("Grenadier", "m16:combat,hider,m16,launcher,laser,30,m16,black,gray"),
                Pair("Marksman", "m16:scope,hider,m16,bipod,none,20,precision,black,gray"),
                Pair("Night raid", "m16:holomag,silencer,m16,agrip,both,p30,light,night,gun"),
            },
        };
        // Eighth of the list, the Dragunov. It stands in for the RECON LRR and has its sound, but the AK's hands and reload: the same kind of gun, and the same bolt on the
        // right. What both Russian guns take (sights for the side rail, grip, light, laser) comes from the AK's file (Also). The left hand holds the long handguard
        // further forward; the shoulder comes along (PushArm).
        public static readonly GunSpec SVD = new GunSpec
        {
            Id = "svd", Name = "Dragunov SVD", Tag = "MARKSMAN", Model = "svd", Also = "ak", Setting = "GunSvd", Prefab = "RFB", Carrier = "AK", SecondPrefab = "AK", Always = true, NoSightSteps = true, OwnFirst = true,
            Mounts = new[] { Rail, Russian, SvdParts }, Not = new[] { "bipod", "launcher", "m320", "m26" }, Plain = "pso,svdhider,svd,none,none,svd10,svdwood,black,own",
            Top = 0.031f, SightAt = -0.020f, SecondEnd = 0f, StageUp = -0.001f, StageFront = 0.086f, PushArm = true, RightUp = 0.030f,      // the right hand up its grip, the finger at the trigger
            Magazine = "Magazine", Pull = "Slide", SeatY = -0.131f, SeatZ = 0.007f, BoreAtAim = -0.0628f, LoadFront = 0.038f, FrontIron = new string[0],      // its trigger 36 mm further back than the AK's and 3 lower
            TopPiece = "top_rail", RailsPiece = "rails_svd", RearUp = "rear_up", RearDown = "rear_down", QuietMuzzle = "svdsilencer", Rear = 0.541f, CamoFrom = -0.55f,
            Rails = new Dictionary<string, GunRails> { { "svd", SvdRails("svd", "guard_svd") }, { "svdblack", SvdRails("svd", "guard_svdblack") }, { "svds", SvdRails("svds", "guard_svdblack") } },
            Shots = new GunShots
            {
                Damage = 64f, Balance = 88f, Push = 120f, Speed = 830f, Full = 300f, Far = 900f, Least = 0.7f, Rpm = 300f, Auto = false, Reach = 900f,
                Rounds = 10, Spare = 60, Resupply = 10, Reload = 2.7f, Raise = 0.95f, Kick = 0.75f, KickRandom = 0.05f, Snap = 0.07f, SnapTime = 0.32f, SnapSpeed = 9f,
                Spread = 0.0004f, Gain = 0.0035f, MaxHip = 0.032f, MaxAim = 0.0045f, Stay = 0.22f, Calm = 0.48f,
            },
            Ready = new[]
            {
                Pair("Standard", "svd:pso,svdhider,svd,none,none,svd10,svdwood,black,own"),
                Pair("Modern", "svd:pso,svdhider,svdblack,none,none,svd10,svdblack,black,own"),
                Pair("Paratrooper", "svd:pso,svdcone,svds,none,none,svd10,svdfold,black,own"),
                Pair("Overwatch", "svd:posp,svdhider,svd,svdbipod,none,svd10,svdwood,black,own"),
                Pair("Old school", "svd:svdirons,svdhider,svd,svdbayonet,none,svd10,svdwood,black,own"),
                Pair("Patrol", "svd:kobra,svdcone,svds,akgrip,aklight,svd20,svdfold,black,own"),
                Pair("Long range", "svd:mk5,svdhider,svdblack,svdbipod,none,svd10,svdblack,olive,own"),
                Pair("Ghost", "svd:posp,svdsilencer,svdblack,svdbipod,none,svd20,svdblack,night,gun"),
            },
        };
        // Ninth of the list, the RPD with its drum of 100. It stands in for the M1 GARRET, on the AK's hands and with its sound: the same round, a handle on the
        // right, and the AK's magazine hand holds the drum. The handguard lies just where the left hand is. The bipod is a part (Under), because the cut one has none.
        public static readonly GunSpec RPD = new GunSpec
        {
            Id = "rpd", Name = "RPD", Tag = "SUPPORT", Model = "rpd", Also = "ak", Setting = "GunRpd", Prefab = "Garand", Carrier = "AK", SecondPrefab = "AK", SoundFrom = "AK", Always = true, Heavy = true, NoSightSteps = true, OwnFirst = true,
            Mounts = new[] { Rail, Russian, RpdParts }, Not = new[] { "bipod", "launcher", "m320", "m26", "art", "m3a", "mk5", "atacr" }, Plain = "rpdirons,rpdnut,rpd,rpdbipod,none,rpddrum,rpdwood,black,own",
            Top = 0.046f, SightAt = -0.064f, SecondEnd = 0f, StageUp = -0.019f, StageFront = 0.080f, RightUp = 0.030f,      // the right hand up its grip, the finger at the trigger
            Magazine = "Magazine", Pull = "Slide", SeatY = -0.129f, SeatZ = 0.007f, BoreAtAim = -0.0628f, LoadFront = 0.001f, FrontIron = new string[0],      // LoadFront: only so that the hand follows GunPart.HandUp under the drum
            TopPiece = "top_rail", RailsPiece = "rails_rpd", RearUp = "rear_up", RearDown = "rear_down", QuietMuzzle = "rpdsilencer", Rear = 0.548f, CamoFrom = -0.55f,
            Rails = new Dictionary<string, GunRails> { { "rpd", RpdRails("rpd", "guard_rpd") }, { "rpdblack", RpdRails("rpd", "guard_rpdblack") }, { "rpdshort", RpdRails("rpdshort", "guard_rpd") }, { "rpdshortblack", RpdRails("rpdshort", "guard_rpdblack") } },
            Shots = new GunShots
            {
                Damage = 42f, Balance = 58f, Push = 90f, Speed = 735f, Full = 200f, Far = 700f, Least = 0.6f, Rpm = 650f, Auto = true, Reach = 700f,
                Rounds = 100, Spare = 300, Resupply = 50, Reload = 4.8f, Raise = 1.2f, Kick = 0.19f, KickRandom = 0.05f, Snap = 0.035f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.0016f, Gain = 0.0018f, MaxHip = 0.040f, MaxAim = 0.011f, Stay = 0.13f, Calm = 0.45f,
            },
            Ready = new[]
            {
                Pair("Standard", "rpd:rpdirons,rpdnut,rpd,rpdbipod,none,rpddrum,rpdwood,black,own"),
                Pair("Cut down", "rpd:rpdirons,rpdnut,rpdshort,none,none,rpddrum,rpdwood,black,own"),
                Pair("Overwatch", "rpd:kashtan,rpdnut,rpd,rpdbipod,none,rpdbag,rpdwood,black,own"),
                Pair("Modern", "rpd:kobra,rpdnut,rpdblack,akgrip,akboth,rpddrum,rpdblack,black,own"),
                Pair("Close quarters", "rpd:kobra,rpdnut,rpdshortblack,akgrip,aklight,rpddrum,rpdfold,black,own"),
                Pair("Ghost", "rpd:pso,rpdsilencer,rpdblack,rpdbipod,none,rpddrum,rpdblack,night,gun"),
            },
        };
        // The enemy's answer to the M240B (Nick's queue, 1 Jan 2027). The AK's hands as on the RPD; its trigger lies 58 mm further back and 25 mm lower, so the seat is that much
        // further forward and up. The belt comes in from the right. It stands in for the GREASER and sounds like the HMG. The bipod sits on the gas tube, so every barrel has it (Legs).
        public static readonly GunSpec PKM = new GunSpec
        {
            Id = "pkm", Name = "PKM", Tag = "SUPPORT", Model = "pkm", Also = "ak", Setting = "GunPkm", Prefab = "Grease Gun", Carrier = "AK", SecondPrefab = "AK", SoundFrom = "Machine Gun", Always = true, Heavy = true, NoSightSteps = true, OwnFirst = true, Legs = true,
            Mounts = new[] { Rail, Russian, PkmParts }, Not = new[] { "bipod", "launcher", "m320", "m26", "art", "m3a", "mk5", "atacr" }, Plain = "pkmirons,pkmhider,pkm,none,none,pkmbox,pkmwood,black,own",
            Top = 0.058f, SightAt = -0.122f, SecondEnd = 0f, StageUp = 0.006f, StageFront = 0.138f, RightUp = 0.030f, GripDown = 0.018f, RestY = -0.015f, RestZ = 0.030f,
            Magazine = "Magazine", Pull = "Slide", SeatY = -0.187f, SeatZ = 0.032f, BoreAtAim = -0.0378f, LoadFront = 0.001f, FrontIron = new string[0],      // LoadFront: only so that the hand follows GunPart.HandUp under the big box
            TopPiece = "top_rail", RailsPiece = "rails_pkm", GuardPiece = "guard_pkm", RearUp = "rear_up", RearDown = "rear_down", QuietMuzzle = "pkmsilencer", Rear = 0.712f, SideDown = 0.025f, CamoFrom = -0.71f,
            Rails = new Dictionary<string, GunRails> { { "pkm", PkmRails() }, { "pkmblack", PkmRails() }, { "pkp", PkmRails() }, { "pkmshort", PkmRails() } },
            Shots = new GunShots
            {
                Damage = 52f, Balance = 75f, Push = 110f, Speed = 825f, Full = 300f, Far = 1000f, Least = 0.65f, Rpm = 650f, Auto = true, Reach = 900f,
                Rounds = 100, Spare = 300, Resupply = 50, Reload = 5.3f, Raise = 1.5f, Kick = 0.25f, KickRandom = 0.06f, Snap = 0.037f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.0015f, Gain = 0.0018f, MaxHip = 0.041f, MaxAim = 0.0105f, Stay = 0.14f, Calm = 0.5f, Prone = 0.3f,
            },
            Ready = new[]
            {
                Pair("Standard", "pkm:pkmirons,pkmhider,pkm,none,none,pkmbox,pkmwood,black,own"),
                Pair("Pecheneg", "pkm:pso,pkmhider,pkp,none,none,pkmbox,pkmblack,black,own"),
                Pair("Hold the line", "pkm:kashtan,pkmhider,pkp,none,none,pkmcan,pkmblack,black,own"),
                Pair("Modern", "pkm:kobra,pkmhider,pkmblack,akgrip,akboth,pkmbox,pkmblack,black,own"),
                Pair("Light", "pkm:kobra,pkmhider,pkmshort,akgrip,aklight,pkmbelt,pkmfold,black,own"),
                Pair("Ghost", "pkm:pso,pkmsilencer,pkmshort,none,none,pkmbox,pkmblack,night,gun"),
            },
        };
        // The same on all barrels. The left hand holds the block under the barrel's root, 50 mm further forward than on the RPD; a grip sits there too.
        static GunRails PkmRails() { return new GunRails { UnderOut = 0.064f, SideOut = 0.033f, End = 0.166f, UnderEnd = 0.150f, HandBack = -0.050f, HandUp = 0.018f }; }
        // The M4 cut short for rooms (Nick's list, 1 Jan 2027). It stands in for the JOLT-20-S, on the PATRIOT's hands and with its sound. All M4 attachments fit. The long
        // handguard, its front sight, the stock and the tan silencer are its own pieces; the first version has the M4's short barrel, handguard and sight tower (Also).
        public static readonly GunSpec MK18 = new GunSpec
        {
            Id = "mk18", Name = "Mk 18", Tag = "ASSAULT", Model = "mk18", Also = "m4", Setting = "GunMk18", Prefab = "Ingram M10", Carrier = "AR-15", SecondPrefab = "AR-15 GL", SoundFrom = "AR-15", Always = true,
            Mounts = new[] { Rail, FrontPost, Thread, Stanag, BufferTube, Mk18Parts }, Plain = "holo,hider,mk18,none,none,p30,crane,black,own",
            Top = 0.034f, SightAt = 0f, SecondEnd = 0.178f, Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.112f, SeatZ = 0.026f, BoreAtAim = -0.0493f, FrontIron = new[] { "mk18", "mk18black" }, QuietMuzzle = "mk18silencer",
            Rails = new Dictionary<string, GunRails>
            {
                { "mk18", Mk18Rails("guard_mk18") }, { "mk18black", Mk18Rails("guard_mk18black") }, { "mk18mod0", new GunRails { UnderOut = 0.029f, SideOut = 0.029f, End = 0.178f, Barrel = "short" } },
            },
            Shots = new GunShots
            {
                Damage = 34f, Balance = 42f, Push = 70f, Speed = 788f, Full = 100f, Far = 400f, Least = 0.55f, Rpm = 850f, Auto = true, Reach = 300f,
                Rounds = 30, Spare = 180, Resupply = 30, Reload = 2.5f, Raise = 0.6f, Kick = 0.19f, KickRandom = 0.035f, Snap = 0.033f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.0016f, Gain = 0.0017f, MaxHip = 0.0175f, MaxAim = 0.0062f, Stay = 0.13f, Calm = 0.3f,
            },
            Ready = new[]
            {
                Pair("Standard", "mk18:holo,hider,mk18,none,none,p30,crane,black,own"),
                Pair("First version", "mk18:reddot,hider,mk18mod0,vgrip,light,30,crane,black,own"),
                Pair("Boarding party", "mk18:micro,hider,mk18,vgrip,both,p30,crane,black,own"),
                Pair("Silent entry", "mk18:holomag,mk18silencer,mk18,agrip,laser,p30,crane,black,own"),
                Pair("Recon", "mk18:specter,mk18silencer,mk18,vgrip,both,p30,crane,tan,gun"),
                Pair("Iron sights", "mk18:irons,hider,mk18,none,none,30,light,black,gray"),
                Pair("Grenadier", "mk18:holo,hider,mk18,m320,laser,p30,crane,black,own"),
                Pair("Night raid", "mk18:holomag,silencer,mk18black,agrip,both,p30,crane,night,gun"),
            },
        };
        // The Saiga-12 (Claude's suggestion, Nick, 1 Jan 2027: "Yes that sounds good"): the enemy's answer to the Mossberg, a 12 gauge on the AK's action, in the shape Russia's police and
        // army use. The same hands, grip and stocks as our AK (SeatY, SeatZ), and its Russian parts (Also); the magazine lies 17 mm further forward and hangs lower, so the hand that
        // loads does too. Nine pellets a shot like the Mossberg, each a little weaker and wider, but as fast as you pull. The rail on the cover is part of the gun.
        public static readonly GunSpec SAIGA = new GunSpec
        {
            Id = "saiga", Name = "Saiga-12", Model = "saiga", Also = "ak", Setting = "GunSaiga", Prefab = OwnPrefab + "Saiga-12", Tag = "CLOSE QUARTERS", Carrier = "AK", SecondPrefab = "AK", SoundFrom = "Shotgun", LoadsItself = true, Always = true, NoSightSteps = true, OwnFirst = true,
            Mounts = new[] { Rail, Russian, SaigaParts }, Not = new[] { "bipod", "launcher", "m320", "m26", "holomag", "combat", "specter", "scope", "pso", "art", "m3a", "mk5", "atacr" }, Plain = "saigairons,saigahider,saiga,none,none,saiga8,saigasolid,black,own",
            Top = 0.043f, SightAt = -0.043f, SecondEnd = 0f, StageUp = -0.004f, StageFront = 0.050f,
            Magazine = "Magazine", Pull = "Slide", SeatY = -0.095f, SeatZ = 0.004f, BoreAtAim = -0.0658f, LoadFront = 0.020f, FrontIron = new string[0],
            RailsPiece = "rails_saiga", RearUp = "rear_saiga", RearDown = "rear_saiga", QuietMuzzle = "saigasilencer", Rear = 0.504f, SideDown = 0.006f, CamoFrom = -0.51f,
            Rails = new Dictionary<string, GunRails> { { "saiga", SaigaRails("saiga", "guard_saiga") }, { "saigawood", SaigaRails("saiga", "guard_saigawood") }, { "saigalong", SaigaRails("saigalong", "guard_saigafore") }, { "saigahunt", SaigaRails("saigalong", "guard_saigaforewood") } },
            Shots = new GunShots
            {
                Damage = 22f, Balance = 35f, Push = 45f, Speed = 400f, Full = 15f, Far = 70f, Least = 0.25f, Rpm = 220f, Auto = false, Reach = 60f, Pellets = 9,
                Rounds = 8, Spare = 40, Resupply = 8, Reload = 2.8f, Raise = 0.8f, Kick = 2f, KickRandom = 0.2f, Snap = 0.22f, SnapTime = 0.4f, SnapSpeed = 5f,
                Spread = 0.016f, Gain = 0.005f, MaxHip = 0.016f, MaxAim = 0.006f, Stay = 0.25f, Calm = 0.5f,
            },
            Ready = new[]
            {
                Pair("Standard", "saiga:saigairons,saigahider,saiga,none,none,saiga8,saigasolid,black,own"),
                Pair("Old school", "saiga:saigairons,saigachoke,saigawood,none,none,saiga8,saigawood,black,own"),
                Pair("Hunter", "saiga:saigairons,saigachoke,saigahunt,none,none,saiga5,saigawood,black,own"),
                Pair("Trench sweeper", "saiga:kobra,saigabrake,saiga,akgrip,aklight,saigadrum,saigafold,black,own"),
                Pair("House search", "saiga:micro,saigahider,saiga,vgrip,both,saiga10,saigaslide,black,own"),
                Pair("Ghost", "saiga:kobra,saigasilencer,saiga,none,none,saiga8,saigafold,night,gun"),
            },
        };
        // The same on all barrels: the AK's guard with rails.
        static GunRails SaigaRails(string barrel, string guard) { return new GunRails { UnderOut = 0.035f, SideOut = 0.033f, End = 0.160f, Barrel = barrel, Guard = guard }; }
        // The AS Val, 22nd of the list (Nick, 1 Jan 2027): a Russian rifle whose silencer is built around the barrel, and with the other stock its sister, the VSS. It stands in
        // for the QUICKSILVER, a silenced gun, and has its sound; the hands are the AK's. Heavy, slow bullets: hard close by, weak far away. Kobra, 1P78, PSO-1, grip, light and
        // laser are the AK's (Also). The silencer never comes off. The numbers are a silenced gun's already, so a silencer takes nothing more off them (Silent).
        public static readonly GunSpec VAL = new GunSpec
        {
            Id = "val", Name = "AS Val", Tag = "STEALTH", Model = "val", Also = "ak", Setting = "GunVal", Prefab = "Quicksilver", Carrier = "AK", SecondPrefab = "AK", Always = true, NoSightSteps = true, OwnFirst = true, Silent = true,
            Mounts = new[] { Rail, Russian, ValParts }, Not = new[] { "bipod", "launcher", "m320", "m26", "art", "m3a", "mk5", "atacr" }, Plain = "valirons,valmuzzle,val,none,none,val20,valfold,black,own",
            Top = 0.046f, SightAt = 0.012f, SecondEnd = 0f, StageUp = -0.022f, StageFront = -0.017f, LeftUp = 0.015f, RightUp = 0.036f, RestZ = 0.015f,      // both hands a little higher than on the AK
            Magazine = "Magazine", Pull = "Slide", SeatY = -0.028f, SeatZ = 0.004f, BoreAtAim = -0.0658f, LoadFront = -0.015f, FrontIron = new string[0],
            TopPiece = "top_rail", RailsPiece = "rails_val", QuietMuzzle = null, Rear = 0.483f, SideDown = 0.006f, CamoFrom = -0.51f,
            Rails = new Dictionary<string, GunRails> { { "val", new GunRails { UnderOut = 0.040f, SideOut = 0.034f, End = 0.190f, UnderEnd = 0.155f, HandBack = 0.065f, HandUp = 0.007f, Guard = "guard_val" } } },
            Shots = new GunShots
            {
                Damage = 42f, Balance = 55f, Push = 90f, Speed = 295f, Full = 50f, Far = 300f, Least = 0.5f, Rpm = 850f, Auto = true, Reach = 300f,
                Rounds = 20, Spare = 160, Resupply = 20, Reload = 2.4f, Raise = 0.65f, Kick = 0.17f, KickRandom = 0.03f, Snap = 0.03f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.0012f, Gain = 0.0015f, MaxHip = 0.017f, MaxAim = 0.0055f, Stay = 0.13f, Calm = 0.3f,
            },
            Ready = new[]
            {
                Pair("Standard", "val:valirons,valmuzzle,val,none,none,val20,valfold,black,own"),
                Pair("VSS Vintorez", "val:pso,valmuzzle,val,none,none,val10,vsswood,black,own"),
                Pair("Patrol", "val:kobra,valmuzzle,val,none,none,val20,valfold,black,own"),
                Pair("Night raid", "val:kobra,valmuzzle,val,akgrip,akboth,val30,valfold,black,own"),
                Pair("Quiet marksman", "val:kashtan,valmuzzle,val,none,none,val20,vssblack,woodland,own"),
                Pair("With rails", "val:holo,valmuzzle,val,agrip,laser,val20,valfold,black,own"),
            },
        };
        // A battle rifle: 7.62 mm like the M240B, 20 rounds, and it kicks (Nick's list, 1 Jan 2027). No game gun was left to stand in for, so it is the first with a place of its
        // own in the lists (OwnPlace). On the PATRIOT's hands; the sound is the SUPERNOVA's, a slower and deeper automatic. All rail attachments fit, the rest is its own.
        public static readonly GunSpec SCAR = new GunSpec
        {
            Id = "scar", Name = "SCAR-H", Tag = "ASSAULT", Model = "scar", Setting = "GunScar", Prefab = OwnPrefab + "SCAR-H", Carrier = "AR-15", SecondPrefab = "AR-15 GL", SoundFrom = "L85 _SA80", Always = true, OwnFirst = true,
            Mounts = new[] { Rail, ScarParts, OwnPaint }, Plain = "combat,scarhider,scar,none,none,scar20,scar,own,own",
            Top = 0.042f, SightAt = 0f, SecondEnd = 0.196f, Magazine = "AR-15 Magazine", Pull = "Charging Handle", SeatY = -0.112f, SeatZ = 0.026f, BoreAtAim = -0.0493f, FrontIron = new string[0], RearUp = "rear_up", RearDown = "rear_down", QuietMuzzle = "scarsilencer",
            Painted = new[] { "sand", "coyote", "sand2" }, Rear = 0.498f, CamoFrom = -0.5f, RestY = -0.015f, RestZ = 0.02f,
            Rails = new Dictionary<string, GunRails> { { "scar", ScarRails() }, { "scarcqc", ScarRails() }, { "scarlong", ScarRails() } },
            Shots = new GunShots
            {
                Damage = 54f, Balance = 78f, Push = 110f, Speed = 750f, Full = 250f, Far = 800f, Least = 0.62f, Rpm = 600f, Auto = true, Reach = 700f,
                Rounds = 20, Spare = 120, Resupply = 20, Reload = 2.7f, Raise = 0.95f, Kick = 0.34f, KickRandom = 0.055f, Snap = 0.045f, SnapTime = 0.18f, SnapSpeed = 8f,
                Spread = 0.0007f, Gain = 0.0026f, MaxHip = 0.028f, MaxAim = 0.0075f, Stay = 0.14f, Calm = 0.35f,
            },
            Ready = new[]
            {
                Pair("Standard", "scar:combat,scarhider,scar,none,none,scar20,scar,own,own"),
                Pair("Close quarters", "scar:holo,scarhider,scarcqc,vgrip,laser,scar20,scarslid,own,own"),
                Pair("Marksman", "scar:mk5,scarbrake,scarlong,bipod,none,scar20,scarfixed,own,own"),
                Pair("Silent patrol", "scar:specter,scarsilencer,scar,agrip,both,scar20,scar,own,own"),
                Pair("Grenadier", "scar:holomag,scarbrake,scar,launcher,none,scar20,scar,own,own"),
                Pair("Iron sights", "scar:scarirons,scarhider,scar,none,none,scar20,scar,own,own"),
                Pair("Light", "scar:micro,scarhider,scarcqc,none,light,scar10,scarslid,own,own"),
                Pair("Night raid", "scar:holomag,scarsilencer,scarcqc,agrip,both,scar20,scar,night,gun"),
            },
        };
        // The Army's bolt-action sniper rifle, between the M21 and the Barrett (Claude's suggestion, Nick, 2 Jan 2027: "Actually let's do all thirteen"). A place of its own, like the
        // SCAR-H. The PATRIOT's hands and reload; the shot, with the sound of a bolt worked by hand, is the SL-DEFENDER's. The magazine comes out, as on the M24A2, so that the
        // reload fits; LoadFront is only there so that the hand follows GunPart.HandUp to it. The front iron sight sits on the barrel's end, so each barrel has its own pair.
        public static readonly GunSpec M24 = new GunSpec
        {
            Id = "m24", Name = "M24", Tag = "MARKSMAN", Model = "m24", Setting = "GunM24", Prefab = OwnPrefab + "M24", Carrier = "AR-15", SecondPrefab = "AR-15 GL", SoundFrom = "sniper", Always = true, Bolt = true,
            Mounts = new[] { Rail, M24Parts }, Not = new[] { "vgrip", "agrip", "launcher", "m320", "m26" }, Plain = "m3a,m24crown,m24,none,none,m24five,m24,black,own",
            Top = 0.029f, SightAt = -0.026f, SecondEnd = 0f, Magazine = "AR-15 Magazine", Pull = "", SeatY = -0.138f, SeatZ = 0.005f, BoreAtAim = -0.0703f, LoadFront = 0.001f, FrontIron = new string[0],
            TopPiece = "top_rail", RailsPiece = "rails", QuietMuzzle = "m24silencer", Rear = 0.505f, SideDown = 0.022f, CamoFrom = -0.51f,
            Rails = new Dictionary<string, GunRails> { { "m24", M24Rails("irons_m24") }, { "m24short", M24Rails("irons_m24short") } },
            Shots = new GunShots
            {
                Damage = 110f, Balance = 130f, Push = 220f, Speed = 790f, Full = 300f, Far = 1000f, Least = 0.65f, Rpm = 36f, Auto = false, Reach = 1000f,
                Rounds = 5, Spare = 40, Resupply = 5, Reload = 3.8f, Raise = 1.1f, Kick = 0.85f, KickRandom = 0.05f, Snap = 0.10f, SnapTime = 0.4f, SnapSpeed = 8f,
                Spread = 0.00015f, Gain = 0.006f, MaxHip = 0.05f, MaxAim = 0.003f, Stay = 0.25f, Calm = 0.6f, Prone = 0.6f,
            },
            Ready = new[]
            {
                Pair("Standard", "m24:m3a,m24crown,m24,none,none,m24five,m24,black,own"),
                Pair("Overwatch", "m24:m3a,m24crown,m24,bipod,none,m24ten,m24,black,own"),
                Pair("M24A2", "m24:mk5,m24brake,m24,bipod,none,m24ten,m24a2,tan,gun"),
                Pair("Ghost", "m24:mk5,m24silencer,m24,bipod,none,m24five,m24a2,woodland,gun"),
                Pair("On the move", "m24:combat,m24crown,m24short,none,none,m24ten,m24,black,own"),
                Pair("Iron sights", "m24:m24irons,m24crown,m24,none,none,m24five,m24,olive,own"),
            },
        };
        // The same on both barrels: the stock carries them.
        static GunRails M24Rails(string irons) { return new GunRails { UnderOut = 0.055f, SideOut = 0.031f, End = 0.300f, RearUp = irons }; }
        // The same on all barrels: the rails are on the receiver, which runs out to the gas block.
        static GunRails ScarRails() { return new GunRails { UnderOut = 0.035f, SideOut = 0.030f, End = 0.228f }; }
        // The same on all barrels. Below: a grip behind the rail's middle, where the left hand is.
        static GunRails RpdRails(string barrel, string guard) { return new GunRails { UnderOut = 0.046f, SideOut = 0.033f, End = 0.170f, UnderEnd = 0.154f, Barrel = barrel, Guard = guard }; }
        // The same on all barrels. Below: a grip where the left hand is.
        static GunRails SvdRails(string barrel, string guard) { return new GunRails { UnderOut = 0.036f, SideOut = 0.033f, End = 0.280f, UnderEnd = 0.180f, HandBack = -0.056f, Barrel = barrel, Guard = guard }; }
        static GunRails Mk18Rails(string guard) { return new GunRails { UnderOut = 0.029f, SideOut = 0.029f, End = 0.243f, Barrel = "mk18", Guard = guard }; }
        static GunRails M16Rails(string guard) { return new GunRails { UnderOut = 0.029f, SideOut = 0.029f, End = 0.315f, Barrel = "m16", Guard = guard, Railed = guard == "guard_bare" ? guard : "guard_ras" }; }
        // The enemy's weapon against buildings (Nick, 2 Jan 2027: all thirteen of the last list; its look: "This all looks great"). A thin tube with a blast that
        // goes through walls: little against armor, but it breaks a house as a missile does (Wrecks) and kills who sits in it. On the DAGGER's hands and rocket as the AT4,
        // thrown away after one shot. It has a place of its own in the lists, and the enemy brings it on our maps (EnemyShmel).
        public static readonly GunSpec SHMEL = new GunSpec
        {
            Id = "shmel", Name = "RPO-A Shmel", Tag = "ANTI ARMOR", Model = "shmel", Setting = "GunShmel", Prefab = OwnPrefab + "RPO-A Shmel", Carrier = "SMAW", SecondPrefab = "SMAW", SoundFrom = "SMAW", Body = "Smaw", Always = true, OwnFirst = true, NoSightSteps = true, OwnColors = true,
            Mounts = new[] { Rail, ShmelParts, OwnPaint }, Not = new[] { "vgrip", "agrip", "bipod", "launcher", "m320", "m26", "laser", "light", "both", "left", "right", "holomag", "specter", "combat", "scope", "art", "m3a", "mk5", "atacr" },
            Plain = "shmelirons,shmelmuzzle,shmel,none,none,shmelround,shmelsling,own,own", QuietMuzzle = null, Painted = new[] { "tube", "tube2", "spot", "spot2" },
            Top = 0.080f, SightAt = -0.138f, SightX = -0.037f, SecondEnd = 0f, StageFront = 0.24f,      // z = 0 is the muzzle, so everything lies behind it
            Magazine = "Smaw Rocket Container", Pull = "", BodyScale = 0.624f, SeatY = -0.360f, SeatZ = 0f, BoreAtAim = -0.0579f, BoreAside = 0.0421f, LeftUp = 0.050f, RightUp = 0.105f, PushArm = true, FrontIron = new string[0],
            TopPiece = "top_rail", RearUp = "rear_up", RearDown = "rear_down", Rear = 0.920f, CamoFrom = -0.92f,
            Rails = new Dictionary<string, GunRails> { { "shmel", new GunRails { UnderOut = 0.055f, SideOut = 0.055f, End = 0f, HandBack = 0.025f } } },
            Rocket = new GunRocket { Blast = 240f, BlastRange = 9f, Zero = 100f, Kill = 7f, End = 13f, Thrown = true, Wrecks = true },
            Shots = new GunShots
            {
                Damage = 900f, Balance = 400f, Push = 500f, Speed = 125f, Full = 600f, Far = 601f, Least = 1f, Rpm = 60f, Auto = false, Reach = 220f,
                Rounds = 1, Spare = 1, Resupply = 1, Reload = 3.6f, Raise = 1.1f, Kick = 1.3f, KickRandom = 0.1f, Snap = 0.1f, SnapTime = 0.5f, SnapSpeed = 4f,
                Spread = 0.0015f, Gain = 0f, MaxHip = 0f, MaxAim = 0f, Stay = 0.3f, Calm = 0.5f,
            },
            Ready = new[]
            {
                Pair("Standard", "shmel:shmelirons,shmelmuzzle,shmel,none,none,shmelround,shmelsling,own,own"),
                Pair("With a red dot", "shmel:reddot,shmelmuzzle,shmel,none,none,shmelround,shmelsling,own,own"),
                Pair("Desert", "shmel:holo,shmelmuzzle,shmel,none,none,shmelround,shmelsling,tan,own"),
            },
        };
        // The same on both barrels. Below: a grip where the left hand is.
        static GunRails M240Rails() { return new GunRails { UnderOut = 0.070f, SideOut = 0.037f, End = 0.298f, UnderEnd = 0.290f, HandBack = -0.215f }; }
        static GunRails MossRails(string barrel, string guard) { return new GunRails { UnderOut = 0.060f, SideOut = 0.030f, End = 0.325f, Barrel = barrel, Guard = guard }; }      // the end is not the rail's (0.278): so a light or laser clears the hand behind it
        static GunRails Mp5Rails(string barrel, string guard) { return new GunRails { UnderOut = 0.033f, SideOut = 0.031f, End = 0.158f, Barrel = barrel, Guard = guard, Railed = "rails_mp5" }; }
        static GunRails AkRails(string barrel, string guard, bool small)
        {
            return new GunRails { UnderOut = 0.035f, SideOut = 0.033f, End = small ? 0.132f : 0.160f, Barrel = barrel, Guard = guard, Railed = "rails_" + barrel, RearUp = "rear_" + barrel, RearDown = small ? "rear_aksudown" : "rear_ak" };
        }
        static KeyValuePair<string, string> Pair(string name, string parts) { return new KeyValuePair<string, string>(name, parts); }
        // The enemy's pistol, eleventh of the list ("Makarov: a pistol for the enemy, to match your M17", Nick, 1 Jan 2027: "That sounds great"). It stands in for the
        // game's INGRESS 700, a small pistol of the same shape, and keeps that one's hands, sound and animations. On our own maps the enemy's sidearms are this one
        // too (EnemyGuns). No rail on the real one: its light clamps to the trigger guard, and the red dot takes the rear sight's place. Zero is the slide's front.
        public static readonly GunSpec PM = new GunSpec
        {
            Id = "pm", Name = "Makarov", Tag = "HANDGUNS", Model = "pm", Setting = "GunMakarov", Prefab = "Walther_ppk", Carrier = "Walther_ppk", SecondPrefab = "Walther_ppk", Always = true, OwnFirst = true, NoSightSteps = true, OwnColors = true, StockWord = "Grip", SideWord = "Light",
            Mounts = new[] { PistolSlide, PmParts }, Plain = "pmirons,pmmuzzle,pm,none,none,pm8,pmbrown,black,own",
            Top = 0.0116f, SightAt = -0.127f, SecondEnd = 0f, Pistol = true, Body = "Walther PPK Grip_high", StageUp = -0.014f, StageFront = -0.044f,      // its trigger 14 mm higher than the M4's and 44 further forward
            Magazine = "Magazine.001", Pull = "Walther PPK Slide_high", SeatY = -0.105f, SeatZ = 0.025f, BoreAtAim = -0.0464f, PartScale = 0.8954f, FrontIron = new string[0],
            Outside = new[] { 0f, -0.102f, 0.020f },                               // what others see is a bigger pistol with the same zero: ours in the middle of its grip
            QuietMuzzle = "pmsilencer", Painted = new[] { "metal" }, Rear = 0.161f, CamoFrom = -0.45f,
            Rails = new Dictionary<string, GunRails> { { "pm", new GunRails { UnderOut = 0.018f, SideOut = 0.010f, End = -0.012f } } },
            Shots = new GunShots
            {
                Damage = 26f, Balance = 30f, Push = 42f, Speed = 315f, Full = 20f, Far = 90f, Least = 0.5f, Rpm = 450f, Auto = false, Reach = 90f,
                Rounds = 8, Spare = 40, Resupply = 8, Reload = 1.6f, Raise = 0.3f, Kick = 0.27f, KickRandom = 0.05f, Snap = 0.25f, SnapTime = 0.28f, SnapSpeed = 12f,
                Spread = 0.0034f, Gain = 0.005f, MaxHip = 0.027f, MaxAim = 0.011f, Stay = 0.24f, Calm = 0.42f,
            },
            Ready = new[]
            {
                Pair("Standard", "pm:pmirons,pmmuzzle,pm,none,none,pm8,pmbrown,black,own"),
                Pair("Ghost", "pm:pmirons,pmsilencer,pm,none,none,pm8,pmblack,black,own"),
                Pair("House search", "pm:pistoldot,pmmuzzle,pm,none,pmlight,pm12,pmblack,black,own"),
                Pair("Night raid", "pm:pistoldot,pmsilencer,pm,none,pmlaser,pm12,pmblack,night,own"),
                Pair("The officer's", "pm:pmirons,pmmuzzle,pm,none,none,pm8,pmwood,black,own"),
            },
        };
        // Thirteenth of the queue, from our own ideas (Nick, 1 Jan 2027: "That sounds great"). Six 40 mm rounds in a cylinder that turns on with every shot. It stands in for the
        // THUMPER, the game's launcher for one such round, and has its grenades and its sound; the hands are the PATRIOT's. The reload is our own (DrumLoad): barrel, cylinder and
        // sight swing out on the tube above, and one round goes in for each you fired.
        public static readonly GunSpec M32 = new GunSpec
        {
            Id = "m32", Name = "M32", Model = "m32", Also = "m4", Setting = "GunM32", Prefab = "Thumper", Carrier = "AR-15", SecondPrefab = "AR-15 GL", RocketFrom = "Thumper", Always = true, OwnFirst = true, NoSightSteps = true,
            Mounts = new[] { Rail, BufferTube, M32Parts, OwnPaint }, Not = new[] { "bipod", "launcher", "m320", "m26", "holomag", "specter", "combat", "scope", "art", "m3a", "mk5", "atacr" },
            Plain = "m2a1,m32muzzle,m32,vgrip,none,m32hedp,light,own,own", QuietMuzzle = null, Painted = new[] { "coyote" },
            Top = 0.066f, SightAt = 0.002f, SecondEnd = 0.184f, Magazine = "AR-15 Magazine", Pull = "", SeatY = -0.185f, SeatZ = 0.066f, BoreAtAim = -0.0093f, FrontIron = new string[0],      // the trigger under the finger, and the grip in the hand
            LeftUp = 0.029f, GripDown = 0.022f, PushArm = true, RestX = 0.030f, RestY = -0.060f, RestZ = 0.060f,
            Rails = new Dictionary<string, GunRails> { { "m32", M32Rails() }, { "m32short", M32Rails() } },
            Rocket = new GunRocket { Direct = 350f, Blast = 180f, BlastRange = 7f, Zero = 100f, Kill = 4f, End = 9f, Drum = true },
            Shots = new GunShots
            {
                Damage = 350f, Balance = 400f, Push = 500f, Speed = 76f, Full = 1000f, Far = 1001f, Least = 1f, Rpm = 120f, Auto = false, Reach = 200f,
                Rounds = 6, Spare = 18, Resupply = 6, Reload = 5.57f, Raise = 1.1f, Kick = 1.8f, KickRandom = 0.15f, Snap = 0.25f, SnapTime = 0.5f, SnapSpeed = 5f,
                Spread = 0.003f, Gain = 0.004f, MaxHip = 0.025f, MaxAim = 0.010f, Stay = 0.3f, Calm = 0.6f,
            },
            Ready = new[]
            {
                Pair("Standard", "m32:m2a1,m32muzzle,m32,vgrip,none,m32hedp,light,own,own"),
                Pair("Against soldiers", "m32:m2a1,m32muzzle,m32,vgrip,laser,m32he,light,own,own"),
                Pair("House clearer", "m32:holo,m32muzzle,m32short,agrip,both,m32he,light,black,own"),
                Pair("Smoke screen", "m32:micro,m32muzzle,m32short,none,none,m32smoke,light,own,own"),
                Pair("Steady", "m32:m2a1,m32muzzle,m32,vgrip,light,m32hedp,precision,olive,own"),
            },
        };
        // Our own idea, with a place of its own (Claude's suggestion, Nick, 2 Jan 2027: "Let's do all of them"): a short compound crossbow with the M4's grip and stock, for quiet kills.
        // The PATRIOT's hands; cocking and loading are our own (BowLoad), sounds too (BowModel). Nobody hears it far off, a bolt that passes warns nobody, and bolts stay where they
        // hit and come back (Bolts.cs). They are slow and fall a lot: the scope has a line for each distance. No laser on it: the box would stand in the string's way.
        public static readonly GunSpec XBOW = new GunSpec
        {
            Id = "xbow", Name = "Crossbow", Tag = "MARKSMAN", Model = "xbow", Also = "m4", Setting = "GunCrossbow", Prefab = OwnPrefab + "Crossbow", Carrier = "AR-15", SecondPrefab = "AR-15 GL", SoundFrom = "Quicksilver", Always = true, Silent = true, Bow = 30f, NoSightSteps = true, OwnFirst = true,
            Mounts = new[] { Rail, BufferTube, XbowParts }, Not = new[] { "laser", "both", "left", "right", "bipod", "launcher", "m320", "m26", "holomag", "specter", "combat", "scope", "art", "m3a", "mk5", "atacr" },
            Plain = "xbowscope,xbowmuzzle,xbow,none,none,xbroad,light,black,own", QuietMuzzle = null, Painted = new[] { "metal", "poly", "olive" },
            Top = 0.034f, SightAt = -0.060f, SecondEnd = 0f, Magazine = "AR-15 Magazine", Pull = "", SeatY = -0.112f, SeatZ = 0.026f, BoreAtAim = -0.0493f, FrontIron = new string[0],
            LeftUp = -0.020f, RestY = -0.035f, RestZ = 0.070f, SideDown = 0.027f,      // the left hand under the forend, clear of the string
            Rails = new Dictionary<string, GunRails> { { "xbow", new GunRails { UnderOut = 0.040f, SideOut = 0.027f, End = 0.178f } } },      // the rails run 18 mm further; here a grip lies in the hand, as on the M4
            Shots = new GunShots
            {
                Damage = 200f, Balance = 150f, Push = 90f, Speed = 116f, Full = 60f, Far = 150f, Least = 0.5f, Rpm = 60f, Auto = false, Reach = 90f,
                Rounds = 1, Spare = 12, Resupply = 4, Reload = 3.2f, Raise = 0.9f, Kick = 0.22f, KickRandom = 0.02f, Snap = 0.03f, SnapTime = 0.25f, SnapSpeed = 8f,
                Spread = 0.0008f, Gain = 0.002f, MaxHip = 0.02f, MaxAim = 0.002f, Stay = 0.2f, Calm = 0.4f,
            },
            Ready = new[]
            {
                Pair("Standard", "xbow:xbowscope,xbowmuzzle,xbow,none,none,xbroad,light,black,own"),
                Pair("Close by", "xbow:holo,xbowmuzzle,xbow,vgrip,none,xbroad,light,black,own"),
                Pair("Fast bolts", "xbow:xbowscope,xbowmuzzle,xbow,none,none,xlight,precision,tan,own"),
                Pair("Hunter", "xbow:xbowscope,xbowmuzzle,xbow,none,none,xbroad,wide,woodland,own"),
                Pair("Night raid", "xbow:reddot,xbowmuzzle,xbow,agrip,light,xbroad,light,night,own"),
            },
        };
        // The same on both barrels. Below: a grip where the left hand is, 60 mm ahead of where it holds the M4.
        static GunRails M32Rails() { return new GunRails { UnderOut = 0.040f, SideOut = 0.036f, End = 0.184f, HandBack = -0.060f }; }
        public static readonly GunSpec[] All = { M4, M21, M249, M17, AK, M107, MP5, Skorpion, M590, AT4, RPG7, M240, M16, SVD, RPD, PM, M32, PKM, MK18, VAL, SCAR, SAIGA, SHMEL, M24, XBOW };
    }

    // One piece of a build: its name in the gun's or the shared model file, where it goes (metres), how far it is turned around the bore.
    // Rides: on the piece that runs back with every shot, not on the body.
    internal struct GunPlace { public string Name; public float X, Y, Z, Turn; public bool Rides; }

    // A gun's own numbers (Nick, 30 Dec: our guns don't live off the game's). Real where the game allows it, tuned against its
    // rifles where not (soldiers have 100 health). docs/CUSTOM_GUNS.md has the sources and the reasons.
    internal class GunShots
    {
        public float Damage, Balance, Push;                                        // health and balance a hit takes, the shove it gives
        public float Speed, Full, Far, Least;                                      // m/s; full damage up to Full metres, then falling to Least of it at Far
        public int Burst;                                                          // automatic, but only this many rounds a pull (BurstModel); 0 = as long as you hold it
        public float Rpm; public bool Auto; public float Reach;                    // Reach: how far the gun is meant to shoot, metres
        public int Rounds, Spare, Resupply; public float Reload, Raise;            // seconds
        public float Kick, KickRandom, Snap, SnapTime, SnapSpeed;                  // the push into the shoulder, and the view's jump
        public float Spread, Gain, MaxHip, MaxAim, Stay, Calm;                     // how the shots scatter: the first, what each adds, the most, and how long until it settles
        public int Pellets = 1;                                                    // a shot of several: Damage and Balance are one pellet's
        public float Each;                                                         // rounds go in one at a time: seconds for one of them (Reload is then how long the whole takes a soldier of the squad)
        public bool Hard;                                                          // goes through a soldier, and harms what heavy machine guns harm
        public float Prone = 1f;                                                   // lying down, times the kick and scatter left there: a bipod of its own
        public float Hits(float health, float metres) { return (float)Math.Ceiling(health / (Damage * At(metres))); }
        public float At(float metres) { return metres <= Full ? 1f : metres >= Far ? Least : 1f - (1f - Least) * (metres - Full) / (Far - Full); }
    }

    // What a launcher fires (GunSpec.Rocket). The direct hit and the speed are in Shots; the blast comes on top of it.
    internal class GunRocket
    {
        public float Blast, BlastRange;                                            // damage in the middle, and how far it reaches, metres
        public float Zero;                                                         // the distance its sights are set for, metres: it leaves the tube a little upward
        public float Direct;                                                       // what a direct hit does; 0 = GunShots.Damage
        public float Kill, End;                                                    // soldiers: dead up to Kill, hurt up to End metres from it; 0 = as every rocket (BlastModel)
        public bool Front;                                                         // goes in from the front, with our own reload (FrontLoad)
        public float Ahead;                                                        // how far it sticks out of the muzzle, metres
        public bool Drum;                                                          // several, in a cylinder that swings out to load (DrumLoad)
        public string From;                                                        // the game's round it is a copy of, by name; null = the launcher's first (GunSpec.RocketFrom)
        public bool Wrecks;                                                        // breaks buildings as a missile does: effects, blast and our maps' houses go by the weapon's name, so it gets one of its own (GunKit.Own)
        public const string Wrecker = " missile";
        public bool Thrown;                                                        // one shot a tube: a reload throws it away and takes up the next (TubeSwap)
        // How far up it has to leave to come down on the line of sight there, degrees. fall: what pulls it down, m/s2.
        public static float Rise(float speed, float fall, float metres) { return speed <= 0f ? 0f : (float)(0.5 * Math.Asin(Math.Min(1.0, fall * metres / (speed * speed))) * 180.0 / Math.PI); }
    }

    // The reload of a launcher that is thrown away. It starts as the game's own reload, which lowers the muzzle; then tube and hands go down out of
    // the view, and the next tube comes up with the animation of taking out a weapon. Pure numbers: seconds since the reload began, metres.
    internal static class TubeSwap
    {
        public const float Lower = 0.25f, Gone = 0.75f, Right = 0.25f, Down = 1.1f;
        public const float UpPace = 0.8f, UpTakes = 2.0f / 1.3f;                   // how fast that animation plays, and how long it is at its own pace
        public static bool NextUp(float t) { return t >= Gone; }
        public static float Away(float t) { if (t <= Lower || NextUp(t)) return 0f; float k = (t - Lower) / (Gone - Lower); return k * k; }      // 0 = held, 1 = out of the view
        public static float Ready { get { return Gone + UpTakes / UpPace; } }
    }

    // The reload of a launcher whose rocket goes in at the muzzle: the left hand leaves the grip, comes back from below with a rocket, pushes its motor into the tube,
    // takes it again right behind the head and pushes it home. Made with docs/weapons/source/rpgload.py, which draws it: the same numbers. u = 0..1 of the
    // reload, metres. The gun's place is from where it rests; the others are on the gun (the rocket's zero lies at the muzzle when it is in).
    internal static class FrontLoad
    {
        public const float Away = 0.12f, There = 0.31f, Push1 = 0.35f, In1 = 0.48f, Push2 = 0.59f, In2 = 0.70f, Back = 0.73f, Held = 0.88f;      // the hand gone, the rocket before the muzzle, first push, second push, the hand on its way back to the grip
        public const float Blend = 0.15f, ArmPart = 0.96f;                         // seconds from the game's pose into ours and out of it; an arm is never straighter than this
        const float Far = 0.56f, Half = 0.25f, AtMotor = -0.20f, AtNeck = 0.062f;  // the rocket ahead of its place before and after the first push; where on it the hand is
        public static readonly V3 LoadAt = new V3(-0.040f, -0.036f, -0.221f), LoadWay = new V3(-0.26f, 0.40f, 0.88f), From = new V3(-0.16f, -0.42f, -0.10f), Shoulder = new V3(-0.30f, -0.80f, 0.10f);      // the gun while it loads and where it points; from how far off the rocket comes; where the left arm comes from, so its end stays out of view
        public static readonly V3 Grip = new V3(0f, -0.08f, -0.339f);              // the middle of the left hand's grip on the gun: what the hand turns around
        static float Part(float u, float a, float b) { float x = Math.Min(1f, Math.Max(0f, (u - a) / (b - a))); return x * x * (3f - 2f * x); }
        static float Down(float u) { return Part(u, 0f, 0.20f) * (1f - Part(u, 0.75f, 1f)); }
        public static V3 Gun(float u) { return LoadAt * Down(u) + new V3(0f, -0.012f, 0f) * (Part(u, Push2 + 0.05f, In2) * (1f - Part(u, In2, In2 + 0.05f))); }
        public static V3 Way(float u) { float k = Down(u); return (new V3(0f, 0f, 1f) * (1f - k) + LoadWay.Unit * k).Unit; }
        public static float Ahead(float u) { return Far + (Half - Far) * Part(u, Push1, In1) - Half * Part(u, Push2, In2); }
        public static V3 Below(float u) { return From * (1f - Part(u, Away, There)); }      // still on its way up
        public static V3 Hand(float u) { float k = Part(u, In1, Push2), side = (float)Math.Sin(Math.PI * k); return new V3(-0.06f * side, -0.05f * side, AtMotor + (AtNeck - AtMotor) * k); }      // on the rocket, around its tail when it takes it anew
        // How much the left hand holds the rocket and not the grip, and the way it swings out between the two.
        public static float OnRocket(float u) { return u < Back ? Part(u, 0.02f, Away) : 1f - Part(u, Back, Held); }
        public static V3 Swing(float u) { float s = u < Back ? 0f : (float)Math.Sin(Math.PI * Part(u, Back, Held)); return new V3(-0.07f * s, -0.05f * s, 0f); }
        public static float Reaching(float u) { return Math.Min(Part(u, 0f, Away), 1f - Part(u, Back, Held)); }      // how much the arm comes from Shoulder
        public static bool Seen(float u) { return u >= Away; }
        public static bool In(float u) { return u >= In2; }
    }

    // The reload of a launcher with a cylinder (M32): its front half turns up to the left around the tube on top, the empty cases slide out and fall, the left hand puts in
    // a round for each of them while the cylinder turns on, and it closes. Made with docs/weapons/source/drumload.py, which draws it: the same numbers. t = seconds, n = rounds
    // to load, fired = chambers that are empty. Chamber i is behind the barrel after i shots. Metres: "of the eye" = right, up, ahead; "of the gun" = its own axes.
    internal static class DrumLoad
    {
        public const int Chambers = 6;
        public const float Down = 0.048f, Base = -0.151f, Axis = 0.046f, Opens = -84f;      // the chambers' circle below the bore, their rear end, the tube it swings on above the bore, and how far, degrees
        public const float Open0 = 0.10f, Open1 = 0.60f, Let = 0.38f, First = 1.00f, Each = 0.62f, Hold = 0.56f, Close = 0.32f, Done = 0.85f;      // it opens, the hand lets go, the first round comes; each round; after the last: the hand back on the grip, it closes, all done
        const float Come = 0.42f, Push0 = 0.48f, Push1 = 0.74f, Stop = 0.125f, Slot = 210f;      // parts of a round's time: there, pushed in; how far behind its chamber it stops first; where on the circle it goes in, degrees
        static readonly V3 LoadAt = new V3(0.010f, 0.030f, 0.150f), LoadWay = new V3(0.20f, 0.34f, 0.91f), From = new V3(-0.17f, -0.33f, -0.12f), Off = new V3(-0.05f, -0.03f, -0.05f);      // where the gun goes to load (of the eye), where it points, from where a round comes, how the hand leaves the last one
        static readonly V3 Held = new V3(0f, -0.022f, 0.085f); const float Carried = -0.008f, Pushed = 0.072f;      // where in the game's left hand a round lies, of the M4 it holds; its base from there, carried and pushed
        static float Part(float u, float a, float b) { float x = Math.Min(1f, Math.Max(0f, (u - a) / (b - a))); return x * x * (3f - 2f * x); }
        public static float Last(int n) { return First + Each * n; }
        public static float Seconds(int n) { return Last(n) + Done; }
        // 0 = closed, 1 = swung out; and the gun held as always, or up to load.
        public static float Opened(float t, int n) { return Part(t, Open0, Open1) * (1f - Part(t, Last(n) + Close, Seconds(n) - 0.12f)); }
        public static float Up(float t, int n) { return Part(t, 0f, Open1) * (1f - Part(t, Last(n) + 0.10f, Seconds(n))); }
        public static V3 Gun(float t, int n) { float s = t > First && t < Last(n) ? (t - First) / Each % 1f : 0f; return LoadAt * Up(t, n) + new V3(0f, 0.004f, 0.010f) * (Part(s, Push0, Push1) * (1f - Part(s, Push1, 1f))); }      // gives a little with each push
        public static V3 Way(float t, int n) { float k = Up(t, n); return (new V3(0f, 0f, 1f) * (1f - k) + LoadWay.Unit * k).Unit; }
        // How far the cylinder is turned, degrees: 60 for each shot. Loading, the chamber whose turn it is stands at Slot.
        public static float Turn(float t, int n, int fired)
        {
            float a = 60f * fired, last = Last(n); int first = fired - n; float d = ((120f + 60f * first - a + 180f) % 360f + 360f) % 360f - 180f;      // the shorter way
            if (t < First + Each) return a + d * Part(t, Open1, First + 0.15f);
            if (t >= last) return 120f + 60f * (fired - 1) - 60f * Part(t, last, last + Close);
            int j = Math.Min(n - 1, (int)((t - First) / Each)); return 120f + 60f * (first + j) - 60f * (1f - Part((t - First) / Each - j, 0f, 0.30f));
        }
        // Where a chamber's rear end is, of the closed gun.
        public static V3 Chamber(int i, float turn) { double a = (90 - 60 * i + turn) * Math.PI / 180; return new V3(Down * (float)Math.Cos(a), -Down + Down * (float)Math.Sin(a), Base); }
        public static V3 In { get { return Chamber(0, Slot - 90f); } }              // the place a round goes in
        // The round on its way in: how far behind that place, and how far off still (of the eye). s = 0..1 of its time.
        public static float Behind(float s) { return Stop * (1f - Part(s, Push0, Push1)); }
        public static V3 Away(float s) { return From * (1f - Part(s, 0f, Come)); }
        // From the hand on the M4 to the base of the round it holds, of the gun.
        public static V3 InHand(float s) { return Held + new V3(0f, 0f, Carried + (Pushed - Carried) * Part(s, Come, Push1)); }
        // What you see of a chamber: an empty case or a round in it, a round on its way in, a case on its way out, or nothing. The cases fall one after the other.
        public enum Sees { Nothing, Case, Round, Coming, Falling }
        public static Sees Look(float t, int n, int fired, int i)
        {
            if (i >= fired) return Sees.Round; if (t < Out) return Sees.Case; int j = i - (fired - n); float s = (t - First) / Each - j;
            return j >= 0 && s >= Push1 ? Sees.Round : j >= 0 && s >= 0f ? Sees.Coming : Fall(t, n, fired, i) < Gone ? Sees.Falling : Sees.Nothing;
        }
        const float Out = Open1 - 0.05f, Gone = 0.55f;
        public static float Fall(float t, int n, int fired, int i) { return Math.Max(0f, t - Out - 0.03f * ((i - (fired - n) + Chambers) % Chambers)); }      // seconds since this one began to slide
        public static float Slid(float u) { return Math.Min(0.13f, 2.2f * u * u * u + 0.25f * u); }
        public static float Dropped(float u) { float x = Math.Max(0f, u - 0.16f); return 4.9f * x * x; }
        // The left hand: on the grip, on a round, or between the two. Round = how far it is from the grip to the round, S = that round's time; Next = how far on to the next one; Left = off the last one.
        public struct Hand { public float Round, S, Next; public V3 Left; }
        public static Hand HandAt(float t, int n)
        {
            var h = new Hand { Round = 1f }; float last = Last(n);
            if (t < First) { h.Round = Part(t, Let, First); return h; }
            if (t >= last) { h.S = 1f; h.Left = Off; h.Round = 1f - Part(t, last, last + Hold); return h; }
            float k = (t - First) / Each; int j = Math.Min(n - 1, (int)k); h.S = k - j; float off = Part(h.S, Push1, 1f); if (j < n - 1) h.Next = off; else h.Left = Off * off; return h;
        }
        public static int Home(float t, int n) { return Math.Max(0, Math.Min(n, (int)Math.Floor((t - First) / Each - Push1) + 1)); }      // how many are in by now
        public static bool Goes(int spare, int missing, out int n) { n = spare < 0 ? missing : Math.Min(missing, spare); return n > 0; }      // below zero: ammunition without end
    }

    // The game's conditions for a soldier's rocket, in the order that matters (AiActorController.AiFire), for the log.
    internal static class RocketWait
    {
        public const string Calm = "waits, the crew hasn't noticed anyone yet", Empty = "loading", Blind = "no clear view", Settling = "still aiming", Running = "running", Free = "may fire";
        // A soldier who runs looks where he goes and never gets his sight on the vehicle. So he walks while he has a shot, unless he has fallen this far behind his leader.
        public const float LeftBehind = 40f;
        public static bool Walks(bool may, bool loaded, bool sees, bool flees, float behind) { return may && loaded && sees && !flees && behind < LeftBehind; }
        public static string Why(bool may, bool loaded, bool sees, bool settled, bool running) { return !may ? Calm : !loaded ? Empty : !sees ? Blind : !settled ? Settling : running ? Running : Free; }
    }

    internal struct GunStats
    {
        public float Recoil, Hip, Aim, Reload, Prone, Raise; public int Rounds, Spare; public float Speed; public float[] Zoom; public bool Quiet, EverySecondReload;
    }

    internal static class GunKitModel
    {
        public const string None = "none";
        public static readonly string[] SlotNames = { "Sight", "Muzzle", "Barrel", "Under the barrel", "Side rail", "Magazine", "Stock", "Paint", "Magazine color", "Laser and light" };
        public static readonly GunSlot[] PartSlots = { GunSlot.Sight, GunSlot.Muzzle, GunSlot.Barrel, GunSlot.Under, GunSlot.Side, GunSlot.Magazine, GunSlot.Stock };

        // The first of each slot is what the plain gun carries.
        public static readonly GunPart[] Parts =
        {
            new GunPart { Slot = GunSlot.Sight, Id = "holo", Name = "EXPS3 holographic sight", Zoom = new[] { 2f }, Mount = GunSpec.Rail, Back = 0.084f, Line = 0.037f, Text = "A wide window with a ring and a dot. Quick to find your target." },
            new GunPart { Slot = GunSlot.Sight, Id = "reddot", Name = "M68 CCO red dot", Zoom = new[] { 2f }, Mount = GunSpec.Rail, Back = 0.070f, Line = 0.036f, Raise = -0.05f, Text = "One small dot in a short tube. A little lighter." },
            new GunPart { Slot = GunSlot.Sight, Id = "micro", Name = "Micro T-2 red dot", Zoom = new[] { 2f }, Mount = GunSpec.Rail, Back = 0.070f, Line = 0.036f, Raise = -0.08f, Text = "The smallest red dot. Hides the least of what is around it." },
            new GunPart { Slot = GunSlot.Sight, Id = "holomag", Name = "EXPS3 with 5× magnifier", Zoom = new[] { 2f, 5f }, Magnifier = true, Clicks = true, Mount = GunSpec.Rail, Back = 0.034f, Line = 0.037f, Raise = 0.1f, Text = "The holographic sight, and a magnifier that swings in behind it when you zoom in." },
            new GunPart { Slot = GunSlot.Sight, Id = "specter", Name = "SpecterDR combat scope", Zoom = new[] { 1.5f, 4f }, Clicks = true, Mount = GunSpec.Rail, Back = 0.092f, Line = 0.038f, Scope = true, Raise = 0.12f, Text = "One lever, two settings: close by and four times." },
            new GunPart { Slot = GunSlot.Sight, Id = "irons", Name = "Folding iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.FrontPost, Back = 0.172f, Line = 0.030f, Raise = -0.1f, Text = "A small folding rear sight. The lightest, with a clear view around it." },
            new GunPart { Slot = GunSlot.Sight, Id = "carry", Name = "Carry handle sight", Zoom = new[] { 1.5f }, Mount = GunSpec.FrontPost, Back = 0.014f, Line = 0.030f, Raise = -0.05f, Text = "The classic carry handle with its own rear sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "combat", Name = "ACOG 4×32 scope", Zoom = new[] { 4f }, Mount = GunSpec.Rail, Back = 0.100f, Line = 0.034f, Scope = true, Raise = 0.1f, Text = "The RCO: fixed four times zoom for medium and long range. Slower to use up close." },
            new GunPart { Slot = GunSlot.Sight, Id = "scope", Name = "Variable scope", Zoom = new[] { 1.5f, 2f, 3f, 4.5f, 6f }, Mount = GunSpec.Rail, Back = 0.084f, Line = 0.037f, Scope = true, Raise = 0.2f, Text = "Low zoom for close by, up to six times for medium range. A lit ring and dot." },
            new GunPart { Slot = GunSlot.Sight, Id = "art", Name = "ART sniper scope", Zoom = new[] { 3f, 4.5f, 6f, 9f }, Mount = GunSpec.Rail, Back = 0.056f, Line = 0.030f, Scope = true, Raise = 0.25f, Text = "The Army's sniper scope of the M21, three to nine times. A plain cross with heavy posts." },
            new GunPart { Slot = GunSlot.Sight, Id = "m3a", Name = "M3A 10× sniper scope", Zoom = new[] { 10f }, Mount = GunSpec.Rail, Back = 0.060f, Line = 0.036f, Scope = true, Raise = 0.2f, Text = "The Army's fixed scope of the M24. Always ten times, with dots to judge distance and drop. Light for its zoom." },
            new GunPart { Slot = GunSlot.Sight, Id = "mk5", Name = "Mark 5HD long range scope", Zoom = new[] { 5f, 8f, 12f, 18f, 25f }, Mount = GunSpec.Rail, Back = 0.070f, Line = 0.040f, Scope = true, RestY = -0.020f, RestZ = 0.070f, Raise = 0.35f, Text = "Five to 25 times. Numbered marks for drop and wind. Slow to raise." },
            new GunPart { Slot = GunSlot.Sight, Id = "atacr", Name = "ATACR extreme range scope", Zoom = new[] { 7f, 12f, 20f, 28f, 35f }, Mount = GunSpec.Rail, Back = 0.074f, Line = 0.041f, Scope = true, RestY = -0.020f, RestZ = 0.070f, Raise = 0.45f, Text = "Seven to 35 times, for the farthest shots there are. The heaviest sight, and hard to use up close." },
            new GunPart { Slot = GunSlot.Sight, Id = "m14irons", Name = "M14 iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.M14, BuiltIn = true, Line = -0.007f, Raise = -0.1f, Text = "The rifle's own sights, without a scope mount in the way." },
            new GunPart { Slot = GunSlot.Sight, Id = "m249irons", Name = "M249 iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.M249Parts, BuiltIn = true, Line = 0.017f, Raise = -0.1f, Text = "The gun's own sights: a ring at the back, a post in front. It folds down under any other sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "m240irons", Name = "M240 iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.M240Parts, BuiltIn = true, Line = 0.014f, Raise = -0.1f, Text = "The gun's own sights: a small ring on a high base, a post far in front. It folds down under any other sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "scarirons", Name = "SCAR iron sights", Mount = GunSpec.ScarParts, Zoom = new[] { 1.5f }, BuiltIn = true, Line = 0.032f, Raise = -0.1f, Text = "The gun's own sights: a ring close to your eye, a post between two ears far in front. Both fold down under any other sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "m24irons", Name = "M24 target sights", Mount = GunSpec.M24Parts, Zoom = new[] { 1.5f }, BuiltIn = true, Line = 0.017f, Raise = -0.1f, Text = "The spare sights from the rifle's case: a small hole close to your eye, a post in a round hood at the muzzle. Light, and nothing in the way." },
            new GunPart { Slot = GunSlot.Sight, Id = "xbowscope", Name = "Crossbow scope", Mount = GunSpec.XbowParts, Zoom = new[] { 3f }, Line = 0.033f, Scope = true, Raise = 0.08f, Text = "Always three times. The dot is set for 30 meters; the lines under it show where a broadhead comes down at 50, 70 and 90." },
            new GunPart { Slot = GunSlot.Sight, Id = "mgo", Name = "Machine gun scope", Zoom = new[] { 3.4f }, Mount = GunSpec.M240Parts, Back = 0.094f, Line = 0.040f, Scope = true, Raise = 0.12f, Text = "The M145, always 3.4 times. A lit dot in a ring, and marks to the sides to lead somebody who runs." },
            new GunPart { Slot = GunSlot.Sight, Id = "pas13", Name = "AN/PAS-13 thermal sight", Zoom = new[] { 3.3f, 10f }, Clicks = true, Heat = true, Mount = GunSpec.M240Parts, Back = 0.090f, Line = 0.054f, Scope = true, RestY = -0.030f, RestZ = 0.050f, Raise = 0.3f, Aim = 0.95f, Text = "You see heat: soldiers and vehicles are white, by day, at night and through smoke. Two settings, 3.3 and 10 times. Heavy, and slow to raise." },
            new GunPart { Slot = GunSlot.Sight, Id = "m17irons", Name = "M17 iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.M17Parts, BuiltIn = true, Line = 0.0086f, Text = "Three dots: put the front one between the two at the back." },
            new GunPart { Slot = GunSlot.Sight, Id = "pistoldot", Name = "ROMEO-M17 red dot", Zoom = new[] { 2f }, Mount = GunSpec.PistolSlide, Line = 0.0172f, Aim = 0.85f, Raise = 0.05f, Text = "A small closed red dot on the slide. Easier to aim with at a distance, a little slower to draw." },
            new GunPart { Slot = GunSlot.Sight, Id = "akirons", Name = "AK iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.AkParts, BuiltIn = true, Line = 0.003f, Raise = -0.1f, Text = "A notch and a post, as on every AK. Nothing on the side of the gun." },
            new GunPart { Slot = GunSlot.Sight, Id = "m107irons", Name = "M107 iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.M107Parts, BuiltIn = true, Line = 0.032f, Raise = -0.1f, Text = "Two small folding sights at the ends of the rail, for when the scope is broken. They fold down under any other sight." },
            // The AK's own sit on the rail on its left side (Nick, 1 Jan 2027: "AK variants also have their own attachments, scopes and silencers. Picatinny works too, but they should probably have their own as the default").
            new GunPart { Slot = GunSlot.Sight, Id = "kobra", Name = "Kobra red dot", Zoom = new[] { 2f }, Mount = GunSpec.Russian, Back = 0.060f, Line = 0.034f, Text = "The Russian red dot, on the side of the gun. A dot with a small roof under it." },
            new GunPart { Slot = GunSlot.Sight, Id = "kashtan", Name = "1P78 scope", Zoom = new[] { 2.8f }, Mount = GunSpec.Russian, Back = 0.070f, Line = 0.038f, Scope = true, RestY = -0.020f, RestZ = 0.050f, Raise = 0.08f, Text = "A short rifle scope, always 2.8 times. Arrows one below the other for shots further away." },
            new GunPart { Slot = GunSlot.Sight, Id = "pso", Name = "PSO-1 sniper scope", Zoom = new[] { 4f }, Mount = GunSpec.Russian, Back = 0.056f, Line = 0.040f, Scope = true, RestY = -0.035f, RestZ = 0.100f, Raise = 0.15f, Aim = 0.9f, Text = "The Dragunov's scope, always four times. The curve at the lower left tells the distance: put a standing soldier between it and the line." },
            new GunPart { Slot = GunSlot.Sight, Id = "svdirons", Name = "SVD iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.SvdParts, BuiltIn = true, Line = 0.007f, Raise = -0.1f, Text = "A notch and a post far in front of it. Every Dragunov has them, for when the scope breaks." },
            new GunPart { Slot = GunSlot.Sight, Id = "posp", Name = "POSP 3-9× scope", Zoom = new[] { 3f, 4.5f, 6f, 9f }, Mount = GunSpec.SvdParts, Back = 0.056f, Line = 0.040f, Scope = true, RestY = -0.035f, RestZ = 0.100f, Raise = 0.25f, Aim = 0.85f, Text = "The bigger brother of the PSO-1, three to nine times, with the same marks. Sees further, and takes longer to raise." },
            new GunPart { Slot = GunSlot.Sight, Id = "rpdirons", Name = "RPD iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.RpdParts, BuiltIn = true, Line = 0.007f, Raise = -0.1f, Text = "A notch on top of the cover and a post in a ring, far in front. They fold down under any other sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "pkmirons", Name = "PKM iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.PkmParts, BuiltIn = true, Line = 0.002f, Raise = -0.1f, Text = "A notch on the cover and a post between two ears, far in front. The notch folds away under any other sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "valirons", Name = "AS Val iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.ValParts, BuiltIn = true, Line = -0.007f, Raise = -0.1f, Text = "A notch and a post on top of the silencer. They stay low under any other sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "saigairons", Name = "Saiga-12 iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.SaigaParts, BuiltIn = true, Line = 0.006f, Raise = -0.1f, Text = "A notch and a post, as on an AK. They stay below any other sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "pmirons", Name = "Makarov iron sights", Zoom = new[] { 1.5f }, Mount = GunSpec.PmParts, BuiltIn = true, Line = 0.0022f, Text = "Three dots: put the front one between the two at the back." },
            new GunPart { Slot = GunSlot.Sight, Id = "mp5irons", Name = "MP5 iron sights", Mount = GunSpec.Mp5Parts, Zoom = new[] { 1.5f }, BuiltIn = true, Line = 0.006f, Raise = -0.05f, Text = "A ring at the back, a post in a ring in front. Put one in the other." },
            new GunPart { Slot = GunSlot.Sight, Id = "mp5dot", Name = "Claw mount red dot", Mount = GunSpec.Mp5Parts, Zoom = new[] { 2f }, Line = 0.024f, Raise = 0.05f, Text = "The long tube red dot of the eighties, on the mount made for this gun." },
            new GunPart { Slot = GunSlot.Sight, Id = "mp5scope", Name = "Claw mount 4×24 scope", Mount = GunSpec.Mp5Parts, Zoom = new[] { 4f }, Line = 0.021f, Scope = true, Raise = 0.1f, Aim = 0.9f, Text = "The short scope made for this gun, always four times. A plain cross." },
            new GunPart { Slot = GunSlot.Sight, Id = "skirons", Name = "Skorpion iron sights", Mount = GunSpec.SkParts, Zoom = new[] { 1.5f }, BuiltIn = true, Line = -0.015f, Raise = -0.05f, Text = "A small notch and a post, close over the gun. Good to about 50 meters." },
            new GunPart { Slot = GunSlot.Sight, Id = "at4irons", Name = "AT4 iron sights", Mount = GunSpec.At4Parts, Zoom = new[] { 1.5f }, BuiltIn = true, Line = 0.014f, Raise = -0.05f, Text = "A small ring and a post between two others, set for 200 meters. They fold into the tube under a red dot." },
            new GunPart { Slot = GunSlot.Sight, Id = "shmelirons", Name = "Shmel iron sights", Mount = GunSpec.ShmelParts, Zoom = new[] { 1.5f }, BuiltIn = true, Line = 0.014f, Raise = -0.05f, Text = "A small ring and a post beside the tube, set for 100 meters. They fold down under a red dot." },
            new GunPart { Slot = GunSlot.Sight, Id = "pgo", Name = "PGO-7 scope", Mount = GunSpec.RpgParts, Zoom = new[] { 2.7f }, Back = 0.077f, Line = 0.020f, Scope = true, Text = "The RPG's own scope, always 2.7 times. The numbers down the middle are hundreds of meters for the standard rocket, the marks beside them help to lead a moving vehicle." },
            new GunPart { Slot = GunSlot.Sight, Id = "rpgirons", Name = "RPG iron sights", Mount = GunSpec.RpgParts, Zoom = new[] { 1.5f }, BuiltIn = true, OnBore = true, Line = 0.002f, Raise = -0.1f, Text = "A notch and a post on top of the tube, set for 200 meters. They lie down under any other sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "m2a1", Name = "M2A1 reflex sight", Mount = GunSpec.M32Parts, Zoom = new[] { 1.5f }, Back = 0.076f, Line = 0.056f, Text = "Made for this gun. The dot is for 100 meters, the lines above and below it for 50 and 150, the small dots between them for 75 and 125." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m32muzzle", Name = "Open muzzle", Mount = GunSpec.M32Parts, Text = "As it comes." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m32", Name = "300 mm barrel", Mount = GunSpec.M32Parts, Length = 0.300f, Text = "The Marines' M32." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m32short", Name = "200 mm barrel", Mount = GunSpec.M32Parts, Length = 0.200f, Raise = -0.15f, Hip = 0.9f, Aim = 1.3f, Text = "The M32A1. Shorter and quicker to raise, scatters a little more." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m32hedp", Name = "M433, dual purpose", Mount = GunSpec.M32Parts, Text = "Gold nose. A charge against light vehicles, and fragments for soldiers up to four meters around it." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m32he", Name = "M406, fragments", Mount = GunSpec.M32Parts, Rocket = new GunRocket { Direct = 120f, Blast = 180f, BlastRange = 9f, Zero = 100f, Kill = 6f, End = 12f, Drum = true }, Text = "Against soldiers in the open: deadly up to six meters. Does little to a vehicle." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m32smoke", Name = "M713, smoke", Mount = GunSpec.M32Parts, Rocket = new GunRocket { Direct = 20f, Zero = 100f, Drum = true, From = "Thumper Smoke Grenade" }, Text = "White nose. No blast: each round puts up a cloud of smoke where it lands." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "rpgmuzzle", Name = "Open tube", Mount = GunSpec.RpgParts, Text = "As it comes." },
            new GunPart { Slot = GunSlot.Barrel, Id = "rpg7", Name = "40 mm tube", Mount = GunSpec.RpgParts, Text = "Load it again as often as you have rockets." },
            new GunPart { Slot = GunSlot.Magazine, Id = "pg7", Name = "PG-7V, standard", Mount = GunSpec.RpgParts, Text = "The one everybody knows, against vehicles. Three of them for a tank, two for an APC or a helicopter." },
            new GunPart { Slot = GunSlot.Magazine, Id = "pg7vr", Name = "PG-7VR, tandem", Mount = GunSpec.RpgParts, Spare = -1, Reload = 1.2f, Speed = 0.8f, Rocket = new GunRocket { Direct = 2600f, Blast = 300f, BlastRange = 7f, Ahead = 0.750f }, Text = "Two charges behind each other, against thick armor: two for a tank. Long, heavy and slower, and you carry one less." },
            new GunPart { Slot = GunSlot.Magazine, Id = "og7", Name = "OG-7V, fragments", Mount = GunSpec.RpgParts, Spare = 2, Reload = 0.9f, Rocket = new GunRocket { Direct = 300f, Blast = 180f, BlastRange = 9f, Kill = 7f, End = 14f, Ahead = 0.222f }, Text = "Slim and light, against soldiers in the open. Reaches further around it, does little to armor. You carry two more." },
            new GunPart { Slot = GunSlot.Magazine, Id = "tbg7", Name = "TBG-7V, thermobaric", Mount = GunSpec.RpgParts, Spare = -1, Reload = 1.15f, Speed = 0.8f, Rocket = new GunRocket { Direct = 700f, Blast = 600f, BlastRange = 12f, Kill = 9f, End = 16f, Ahead = 0.460f }, Text = "A huge blast for houses and positions. Little against a tank. Heavy and slower, and you carry one less." },
            new GunPart { Slot = GunSlot.Stock, Id = "rpgsling", Name = "Sling", Mount = GunSpec.RpgParts, Text = "As it comes." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "at4muzzle", Name = "Open tube", Mount = GunSpec.At4Parts, Text = "As it comes." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "shmelmuzzle", Name = "Open tube", Mount = GunSpec.ShmelParts, Text = "As it comes." },
            new GunPart { Slot = GunSlot.Barrel, Id = "at4", Name = "84 mm tube", Mount = GunSpec.At4Parts, Text = "One rocket, then you throw it away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "shmel", Name = "93 mm tube", Mount = GunSpec.ShmelParts, Text = "One rocket, then you throw it away." },
            new GunPart { Slot = GunSlot.Magazine, Id = "at4round", Name = "HEAT rocket", Mount = GunSpec.At4Parts, Text = "In the tube since the factory." },
            new GunPart { Slot = GunSlot.Magazine, Id = "shmelround", Name = "Thermobaric rocket", Mount = GunSpec.ShmelParts, Text = "Made for buildings: it breaks walls and kills behind them. Weak against armor." },
            new GunPart { Slot = GunSlot.Stock, Id = "at4stock", Name = "Shoulder stop and sling", Mount = GunSpec.At4Parts, Text = "As it comes." },
            new GunPart { Slot = GunSlot.Stock, Id = "shmelsling", Name = "Sling", Mount = GunSpec.ShmelParts, Text = "As it comes." },
            new GunPart { Slot = GunSlot.Sight, Id = "m590ghost", Name = "Ghost ring sights", Mount = GunSpec.MossParts, Zoom = new[] { 1.5f }, BuiltIn = true, Line = -0.001f, Raise = -0.05f, Text = "A thin ring close to your eye and a blade with an orange face. Quick, with little in the way." },

            new GunPart { Slot = GunSlot.Muzzle, Id = "hider", Name = "Flash hider", Mount = GunSpec.Thread, Length = 0.042f, Text = "The standard muzzle." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "silencer", Name = "Silencer", Mount = GunSpec.Thread, Length = 0.161f, Quiet = true, Raise = 0.05f, Text = "Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "brake", Name = "Muzzle brake", Mount = GunSpec.Thread, Length = 0.057f, Recoil = 0.8f, Text = "Pushes the gas sideways, so the gun kicks less." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "scarhider", Name = "Flash hider", Mount = GunSpec.ScarParts, Length = 0.052f, Text = "The standard muzzle, three long prongs." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "scarbrake", Name = "Muzzle brake", Mount = GunSpec.ScarParts, Length = 0.066f, Recoil = 0.8f, Text = "Pushes the gas sideways, so the gun kicks less." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "scarsilencer", Name = "7.62 silencer", Mount = GunSpec.ScarParts, Length = 0.200f, Quiet = true, Raise = 0.1f, Text = "Long and thick, for the big cartridge. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m24crown", Name = "Bare muzzle", Mount = GunSpec.M24Parts, Text = "The standard barrel ends like this, with nothing on it." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m24brake", Name = "Muzzle brake", Mount = GunSpec.M24Parts, Length = 0.054f, Recoil = 0.72f, Text = "Pushes the gas sideways, so the gun kicks less." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m24silencer", Name = "M24 silencer", Mount = GunSpec.M24Parts, Length = 0.214f, Quiet = true, Recoil = 0.9f, Raise = 0.12f, Text = "A long can that reaches back over the barrel, as on the M24A2. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "xbowmuzzle", Name = "None", Mount = GunSpec.XbowParts, Text = "A crossbow has no muzzle." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "mk18silencer", Name = "Tan quick silencer", Mount = GunSpec.Mk18Parts, Length = 0.148f, Quiet = true, Raise = 0.04f, Text = "Slides over the flash hider and locks with a ring. Your shots don't give you away. Bullets hit less hard past 40 meters. It stays tan under a paint." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m14hider", Name = "M14 flash hider", Mount = GunSpec.M14, Length = 0.066f, Text = "The standard muzzle, with the front sight on it." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m14silencer", Name = "Long silencer", Mount = GunSpec.M14, Length = 0.280f, Quiet = true, Raise = 0.1f, Text = "The long tube the Army's snipers used in Vietnam. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m17muzzle", Name = "Plain muzzle", Mount = GunSpec.M17Parts, Text = "Nothing on the barrel. Short and quick." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "pistolsilencer", Name = "Pistol silencer", Mount = GunSpec.PistolThread, Length = 0.170f, Quiet = true, Raise = 0.1f, Text = "A flat box that hangs low, so the sights stay free. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m240hider", Name = "Flash hider", Mount = GunSpec.M240Parts, Length = 0.091f, Text = "The long one with five slots. The standard muzzle." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m240silencer", Name = "7.62 silencer", Mount = GunSpec.M240Parts, Length = 0.210f, Quiet = true, Raise = 0.12f, Text = "Your shots don't give you away. Long and heavy, and bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m107brake", Name = "Arrowhead brake", Mount = GunSpec.M107Parts, Length = 0.098f, Text = "The big brake every Barrett is known for. It throws the gas back and to the sides, or nobody could hold this gun." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m107round", Name = "Round brake", Mount = GunSpec.M107Parts, Length = 0.108f, Recoil = 1.1f, Aim = 0.85f, Text = "Four even rings. The gun kicks a little more, but your shots stay closer together." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m107silencer", Name = ".50 cal silencer", Mount = GunSpec.M107Parts, Length = 0.327f, Quiet = true, Recoil = 1.1f, Raise = 0.25f, Text = "As long as your forearm, and heavy. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "akbrake", Name = "AK-74 muzzle brake", Mount = GunSpec.AkParts, Length = 0.097f, Text = "The big brake every AK-74 has. It is why this rifle kicks so little." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "akbooster", Name = "AKS-74U muzzle", Mount = GunSpec.AkParts, Length = 0.078f, Recoil = 1.1f, Raise = -0.03f, Text = "The flared muzzle of the short one. Shorter than the brake, so the gun kicks a little more." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "aksilencer", Name = "AK silencer", Mount = GunSpec.AkParts, Length = 0.184f, Quiet = true, Raise = 0.05f, Text = "Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "pbs4", Name = "PBS-4 silencer", Mount = GunSpec.AkParts, Length = 0.208f, Quiet = true, Recoil = 0.95f, Raise = 0.08f, Text = "The thick silencer made for the AKS-74U. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "svdhider", Name = "Long flash hider", Mount = GunSpec.SvdParts, Length = 0.086f, Text = "The long one with five slots. The standard muzzle." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "svdcone", Name = "Short flash hider", Mount = GunSpec.SvdParts, Length = 0.057f, Raise = -0.03f, Text = "The short cone of the folding version. Less to get caught on things." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "svdsilencer", Name = "Dragunov silencer", Mount = GunSpec.SvdParts, Length = 0.248f, Quiet = true, Recoil = 0.95f, Raise = 0.12f, Text = "A thick ribbed tube that slides over the muzzle. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "rpdnut", Name = "Plain muzzle", Mount = GunSpec.RpdParts, Length = 0.011f, Text = "Only the nut that covers the thread. The standard muzzle." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "rpdsilencer", Name = "PBS-1 silencer", Mount = GunSpec.RpdParts, Length = 0.194f, Quiet = true, Recoil = 0.95f, Raise = 0.1f, Text = "The old thick tube of the Soviet scouts. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "pkmhider", Name = "Flash hider", Mount = GunSpec.PkmParts, Length = 0.050f, Text = "The short one with five slots. The standard muzzle." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "valmuzzle", Name = "Built-in silencer", Mount = GunSpec.ValParts, Text = "The silencer is part of the gun and never comes off. Your shots don't give you away." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "saigahider", Name = "Flash hider", Mount = GunSpec.SaigaParts, Length = 0.067f, Text = "A smooth sleeve with long slots. The standard muzzle." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "saigachoke", Name = "Choke", Mount = GunSpec.SaigaParts, Length = 0.016f, Hip = 0.9f, Aim = 0.85f, Recoil = 1.05f, Text = "A short ring that narrows the barrel, so the pellets stay closer together." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "saigabrake", Name = "Big muzzle brake", Mount = GunSpec.SaigaParts, Length = 0.119f, Recoil = 0.78f, Raise = 0.06f, Text = "A long block with slanted windows. It takes a good part of the kick." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "saigasilencer", Name = "Saiga silencer", Mount = GunSpec.SaigaParts, Length = 0.246f, Quiet = true, Recoil = 0.88f, Raise = 0.15f, Text = "A thick round can. Your shots don't give you away. Long and slow to raise." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "pkmsilencer", Name = "PKM silencer", Mount = GunSpec.PkmParts, Length = 0.210f, Quiet = true, Recoil = 0.95f, Raise = 0.12f, Text = "A long thick tube. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "pmmuzzle", Name = "Plain muzzle", Mount = GunSpec.PmParts, Length = 0.0013f, Text = "Nothing on the barrel. It fits in a coat pocket." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "pmsilencer", Name = "Makarov silencer", Mount = GunSpec.PmParts, Length = 0.150f, Quiet = true, Raise = 0.08f, Text = "A round can that hangs a little low, so the sights stay free. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "mp5muzzle", Name = "Plain muzzle", Mount = GunSpec.Mp5Parts, Text = "Nothing on the barrel. Short and quick." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "mp5silencer", Name = "Snap-on silencer", Mount = GunSpec.Mp5Parts, Length = 0.163f, Quiet = true, Raise = 0.05f, Away = new[] { "mp5sd" }, Text = "Snaps onto the barrel. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "skmuzzle", Name = "Plain muzzle", Mount = GunSpec.SkParts, Text = "Nothing on the barrel. Short and quick." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "sksilencer", Name = "Skorpion silencer", Mount = GunSpec.SkParts, Length = 0.175f, Quiet = true, Recoil = 0.9f, Raise = 0.08f, Text = "The long slim tube made for this gun. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m590muzzle", Name = "Plain muzzle", Mount = GunSpec.MossParts, Text = "Nothing on the barrel." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m590breacher", Name = "Door breacher", Mount = GunSpec.MossParts, Length = 0.060f, Recoil = 0.85f, Raise = 0.03f, Text = "Steel teeth to set against a door, and slots that take some of the kick." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "m590silencer", Name = "Shotgun silencer", Mount = GunSpec.MossParts, Length = 0.248f, Quiet = true, Recoil = 0.85f, Raise = 0.15f, Away = new[] { "m590bayonet" }, Text = "A tall box of a silencer, so the sights still look over it. Your shots don't give you away. Long and slow to raise." },

            new GunPart { Slot = GunSlot.Barrel, Id = "carbine", Name = "Standard barrel", Mount = GunSpec.M4Barrel, Length = 0.368f, Text = "The middle ground, with the classic front sight." },
            new GunPart { Slot = GunSlot.Barrel, Id = "short", Name = "Short barrel", Mount = GunSpec.M4Barrel, Length = 0.262f, Speed = 0.88f, Raise = -0.15f, Aim = 1.25f, Hip = 0.9f, Text = "Quick to raise indoors. Less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "long", Name = "Long barrel", Mount = GunSpec.M4Barrel, Length = 0.457f, Speed = 1.05f, Raise = 0.15f, Aim = 0.7f, Hip = 1.1f, Text = "A long rail and a heavy barrel for accurate shots." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m21", Name = "M21 barrel", Mount = GunSpec.M14, Length = 0.532f, Text = "A selected barrel, bedded for accuracy." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m249", Name = "Standard barrel", Mount = GunSpec.M249Parts, Length = 0.459f, Text = "The long barrel with its carry handle. The best for holding a line." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m249short", Name = "Paratrooper barrel", Mount = GunSpec.M249Parts, Length = 0.342f, Speed = 0.94f, Raise = -0.2f, Aim = 1.2f, Hip = 0.9f, Text = "Shorter and lighter, for doors and vehicles. Less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m17", Name = "M17 barrel", Mount = GunSpec.M17Parts, Length = 0.0016f, Text = "The standard barrel." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m16", Name = "20 inch, rails", Mount = GunSpec.M16Parts, Length = 0.508f, Text = "The long barrel, in a handguard with four rails." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m16bare", Name = "20 inch, cheese grater", Mount = GunSpec.M16Parts, Length = 0.508f, Text = "The handguard with four rails, without the covers: bare metal teeth all around. It changes nothing else." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m16round", Name = "20 inch, round handguard", Mount = GunSpec.M16Parts, Length = 0.508f, Raise = -0.03f, Text = "The ribbed handguard of the older M16A2, a little lighter. The one with rails comes back when you hang something on it." },
            new GunPart { Slot = GunSlot.Barrel, Id = "scar", Name = "16 inch", Mount = GunSpec.ScarParts, Length = 0.425f, Text = "The standard barrel. Good at any distance." },
            new GunPart { Slot = GunSlot.Barrel, Id = "scarcqc", Name = "13 inch, short", Mount = GunSpec.ScarParts, Length = 0.349f, Speed = 0.987f, Raise = -0.12f, Aim = 1.2f, Hip = 0.9f, Text = "For rooms and vehicles. Quicker to raise, less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "scarlong", Name = "20 inch, long", Mount = GunSpec.ScarParts, Length = 0.527f, Speed = 1.052f, Raise = 0.12f, Aim = 0.85f, Hip = 1.1f, Text = "For long shots. Faster bullets and a steadier aim, slower to raise." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m24", Name = "24 inch", Mount = GunSpec.M24Parts, Length = 0.587f, Text = "The standard barrel, thick and heavy. For long shots." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m24short", Name = "20 inch, short", Mount = GunSpec.M24Parts, Length = 0.486f, Speed = 0.965f, Raise = -0.12f, Aim = 1.3f, Hip = 0.9f, Text = "Ten centimeters shorter. Quicker to raise, a little less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "xbow", Name = "Compound limbs", Mount = GunSpec.XbowParts, Length = 0.370f, Quiet = true, Text = "Short limbs with a wheel at each end. The string is drawn back by hand for every shot." },
            new GunPart { Slot = GunSlot.Barrel, Id = "mk18", Name = "10.3 inch, tan rails", Mount = GunSpec.Mk18Parts, Length = 0.262f, Text = "The long tan handguard reaches almost to the muzzle. Iron sights bring a folding front sight. It stays tan under a paint." },
            new GunPart { Slot = GunSlot.Barrel, Id = "mk18black", Name = "10.3 inch, black rails", Mount = GunSpec.Mk18Parts, Length = 0.262f, Text = "The same handguard in black. It takes a paint. It changes nothing else." },
            new GunPart { Slot = GunSlot.Barrel, Id = "mk18mod0", Name = "10.3 inch, first version", Mount = GunSpec.Mk18Parts, Length = 0.262f, Text = "The short handguard of the M4 with its tall front sight, as the first ones had. It changes nothing else." },
            new GunPart { Slot = GunSlot.Barrel, Id = "val", Name = "Silenced barrel", Mount = GunSpec.ValParts, Length = 0.400f, Quiet = true, Text = "A short barrel in a thick silencer. Slow, heavy bullets that hit hard to about 150 meters. A grip, laser or light brings a handguard with rails." },
            new GunPart { Slot = GunSlot.Barrel, Id = "saiga", Name = "Short barrel, black", Mount = GunSpec.SaigaParts, Length = 0.380f, Text = "The 430 mm barrel with the ribbed handguard of an AK. A grip, laser or light brings a metal one with rails." },
            new GunPart { Slot = GunSlot.Barrel, Id = "saigawood", Name = "Short barrel, wood", Mount = GunSpec.SaigaParts, Length = 0.380f, Text = "The short barrel with a wooden handguard. It changes nothing else." },
            new GunPart { Slot = GunSlot.Barrel, Id = "saigalong", Name = "Long barrel, black", Mount = GunSpec.SaigaParts, Length = 0.530f, Speed = 1.04f, Aim = 0.8f, Hip = 1.1f, Raise = 0.12f, Recoil = 0.95f, Text = "The hunters' 580 mm barrel with a long forend. The pellets stay closer together, but it is slower to raise." },
            new GunPart { Slot = GunSlot.Barrel, Id = "saigahunt", Name = "Long barrel, wood", Mount = GunSpec.SaigaParts, Length = 0.530f, Speed = 1.04f, Aim = 0.8f, Hip = 1.1f, Raise = 0.12f, Recoil = 0.95f, Text = "The same long barrel, its forend in wood." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m240", Name = "Standard barrel", Mount = GunSpec.M240Parts, Length = 0.562f, Text = "The long barrel with its carry handle. The best for holding a line." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m240short", Name = "Short barrel", Mount = GunSpec.M240Parts, Length = 0.460f, Speed = 0.95f, Raise = -0.2f, Aim = 1.2f, Hip = 0.9f, Text = "The M240L's, ten centimeters shorter. Easier to carry through doors, less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m107", Name = "Long barrel", Mount = GunSpec.M107Parts, Length = 0.762f, Text = "29 inches. The flattest path and the most accurate shots." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m107short", Name = "Short barrel", Mount = GunSpec.M107Parts, Length = 0.533f, Speed = 0.93f, Raise = -0.25f, Aim = 1.25f, Hip = 0.9f, Text = "20 inches. Easier to carry and quicker to raise. Less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "ak", Name = "AK-74M barrel", Mount = GunSpec.AkParts, Length = 0.342f, Text = "The long barrel with a black handguard." },
            new GunPart { Slot = GunSlot.Barrel, Id = "akwood", Name = "AK-74 barrel, wood", Mount = GunSpec.AkParts, Length = 0.342f, Text = "The long barrel with the old wooden handguard. A grip, laser or light brings a metal one with rails." },
            new GunPart { Slot = GunSlot.Barrel, Id = "aksu", Name = "AKS-74U barrel, wood", Mount = GunSpec.AkParts, Length = 0.163f, Speed = 0.82f, Raise = -0.2f, Aim = 1.3f, Hip = 0.85f, Text = "The short one, with a wooden handguard. Quick indoors, less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "aksublack", Name = "AKS-74U barrel, black", Mount = GunSpec.AkParts, Length = 0.163f, Speed = 0.82f, Raise = -0.2f, Aim = 1.3f, Hip = 0.85f, Text = "The short one, with a black handguard. Quick indoors, less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "svd", Name = "Long barrel, wood", Mount = GunSpec.SvdParts, Length = 0.604f, Text = "The long barrel with the red wooden handguard. A grip, laser or light brings a metal one with rails." },
            new GunPart { Slot = GunSlot.Barrel, Id = "svdblack", Name = "Long barrel, black", Mount = GunSpec.SvdParts, Length = 0.604f, Text = "The long barrel with the black handguard of the newer ones." },
            new GunPart { Slot = GunSlot.Barrel, Id = "svds", Name = "SVDS barrel", Mount = GunSpec.SvdParts, Length = 0.549f, Speed = 0.976f, Raise = -0.1f, Aim = 1.15f, Hip = 0.92f, Text = "The paratroopers' version, five centimeters shorter. Handier, a little less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "rpd", Name = "Long barrel, wood", Mount = GunSpec.RpdParts, Length = 0.497f, Text = "The long barrel with the wooden handguard, waisted like a spool. A grip, laser or light brings a metal one with rails." },
            new GunPart { Slot = GunSlot.Barrel, Id = "rpdblack", Name = "Long barrel, black", Mount = GunSpec.RpdParts, Length = 0.497f, Text = "The long barrel with a black handguard. It changes nothing else." },
            new GunPart { Slot = GunSlot.Barrel, Id = "rpdshort", Name = "Cut barrel, wood", Mount = GunSpec.RpdParts, Length = 0.306f, Speed = 0.92f, Raise = -0.3f, Aim = 1.3f, Hip = 0.85f, Recoil = 1.1f, Text = "Sawn off in front of the gas block, as scouts did in Vietnam. Light and quick, less accurate far away. No room for the bipod." },
            new GunPart { Slot = GunSlot.Barrel, Id = "rpdshortblack", Name = "Cut barrel, black", Mount = GunSpec.RpdParts, Length = 0.306f, Speed = 0.92f, Raise = -0.3f, Aim = 1.3f, Hip = 0.85f, Recoil = 1.1f, Text = "The sawn off one with a black handguard. Light and quick, less accurate far away. No room for the bipod." },
            new GunPart { Slot = GunSlot.Barrel, Id = "pkm", Name = "Standard barrel, wood", Mount = GunSpec.PkmParts, Length = 0.430f, Text = "The long barrel with its wooden carry handle. A grip, laser or light brings a metal handguard with rails." },
            new GunPart { Slot = GunSlot.Barrel, Id = "pkmblack", Name = "Standard barrel, black", Mount = GunSpec.PkmParts, Length = 0.430f, Text = "The long barrel with a black carry handle. It changes nothing else." },
            new GunPart { Slot = GunSlot.Barrel, Id = "pkp", Name = "Pecheneg barrel", Mount = GunSpec.PkmParts, Length = 0.430f, Raise = 0.15f, Aim = 0.85f, Recoil = 0.92f, Text = "The Pecheneg's thick barrel in a tube that air runs through. Heavier, steadier and more accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "pkmshort", Name = "Short barrel", Mount = GunSpec.PkmParts, Length = 0.350f, Speed = 0.96f, Raise = -0.2f, Aim = 1.2f, Hip = 0.9f, Text = "Eight centimeters shorter. Easier to carry through doors, less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "pm", Name = "Makarov barrel", Mount = GunSpec.PmParts, Text = "The only one it has." },
            new GunPart { Slot = GunSlot.Barrel, Id = "mp5", Name = "Wide handguard", Mount = GunSpec.Mp5Parts, Length = 0.231f, Text = "The MP5A3 as most people know it." },
            new GunPart { Slot = GunSlot.Barrel, Id = "mp5slim", Name = "Slim handguard", Mount = GunSpec.Mp5Parts, Length = 0.231f, Text = "The older, slimmer one. It changes nothing else." },
            new GunPart { Slot = GunSlot.Barrel, Id = "mp5sd", Name = "MP5SD barrel", Mount = GunSpec.Mp5Parts, Length = 0.336f, Quiet = true, Speed = 0.72f, Raise = 0.05f, Recoil = 0.9f, Away = new[] { "mp5light" }, Text = "A silencer built around the whole barrel. Slower bullets. Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Barrel, Id = "mp5k", Name = "MP5K barrel", Mount = GunSpec.Mp5Parts, Length = 0.123f, Speed = 0.94f, Raise = -0.15f, Aim = 1.3f, Hip = 0.85f, Recoil = 1.1f, Away = new[] { "mp5light", "agrip" }, Text = "The short one with a grip in front. Quick indoors, less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "skorpion", Name = "Skorpion barrel", Mount = GunSpec.SkParts, Text = "The only one it has." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m590", Name = "20 inch, heat shield", Mount = GunSpec.MossParts, Length = 0.505f, Rounds = 9, Text = "The long tube holds eight shells, and one is in the barrel. The cover keeps your hand off the hot barrel." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m590bare", Name = "20 inch, plain", Mount = GunSpec.MossParts, Length = 0.505f, Rounds = 9, Raise = -0.02f, Text = "The same without the cover. A little lighter." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m590wood", Name = "20 inch, walnut forend", Mount = GunSpec.MossParts, Length = 0.505f, Rounds = 9, Raise = -0.02f, Text = "The plain long barrel with a wooden forend, as the old ones had." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m590short", Name = "18.5 inch", Mount = GunSpec.MossParts, Length = 0.467f, Rounds = 6, Raise = -0.06f, Away = new[] { "m590bayonet" }, Text = "The short tube: five shells and one in the barrel. Quicker to raise." },
            new GunPart { Slot = GunSlot.Barrel, Id = "m590stub", Name = "14 inch", Mount = GunSpec.MossParts, Length = 0.353f, Rounds = 6, Speed = 0.94f, Recoil = 1.1f, Aim = 1.15f, Hip = 0.9f, Raise = -0.12f, Away = new[] { "m590bayonet" }, Text = "For rooms and stairs. Five shells and one in the barrel, and the shot spreads wider." },

            new GunPart { Slot = GunSlot.Under, Id = None, Name = "Nothing", Text = "Leave the rail free." },
            new GunPart { Slot = GunSlot.Under, Id = "vgrip", Name = "Magpul RVG grip", Mount = GunSpec.Rail, Back = 0.090f, Recoil = 0.85f, Text = "A straight vertical grip. A firm hold that tames the recoil." },
            new GunPart { Slot = GunSlot.Under, Id = "agrip", Name = "Magpul AFG angled grip", Mount = GunSpec.Rail, Back = 0.086f, Raise = -0.1f, Hip = 0.95f, Text = "Quicker to raise and swing around." },
            new GunPart { Slot = GunSlot.Under, Id = "bipod", Name = "Harris bipod", Folds = true, Mount = GunSpec.Rail, Back = 0.040f, Prone = 0.35f, Raise = 0.1f, Text = "Its legs swing down when you lie down. Very steady there." },
            new GunPart { Slot = GunSlot.Under, Id = "launcher", Name = "M203 grenade launcher", Mount = GunSpec.Rail, Back = -0.004f, Second = GunSecond.Grenades, MuzzleDown = 0.020f, MuzzleFront = 0.096f, SecondText = "The M203 is the second fire mode.", Raise = 0.2f, Text = "The classic 40 mm launcher. Its barrel slides forward to load." },
            new GunPart { Slot = GunSlot.Under, Id = "m320", Name = "M320 grenade launcher", Mount = GunSpec.Rail, Second = GunSecond.Grenades, MuzzleDown = 0.023f, MuzzleFront = 0.092f, SecondText = "The M320 is the second fire mode.", Raise = 0.2f, Text = "The newer 40 mm launcher, with a grip of its own. Its barrel swings out to the side to load." },
            new GunPart { Slot = GunSlot.Under, Id = "m26", Name = "M26 shotgun", Mount = GunSpec.Rail, Second = GunSecond.Shotgun, MuzzleDown = 0.026f, MuzzleFront = 0.102f, SecondText = "The M26 is the second fire mode. You aim it with the rifle's sight.", Raise = 0.2f, Text = "A small 12 gauge shotgun with a five round magazine, for rooms and corners." },
            new GunPart { Slot = GunSlot.Under, Id = "akgrip", Name = "RK-1 grip", Mount = GunSpec.Russian, Back = 0.090f, Recoil = 0.85f, Text = "A slim grip with room for each finger. A firm hold that tames the recoil." },
            new GunPart { Slot = GunSlot.Under, Id = "svdbipod", Name = "Dragunov bipod", Mount = GunSpec.SvdParts, BuiltIn = true, Folds = true, Prone = 0.35f, Raise = 0.1f, Text = "Clamped to the front of the handguard. Its legs swing down when you lie down. Very steady there." },
            new GunPart { Slot = GunSlot.Under, Id = "rpdbipod", Name = "RPD bipod", Mount = GunSpec.RpdParts, BuiltIn = true, Folds = true, Prone = 0.3f, Raise = 0.05f, Away = new[] { "rpdshort", "rpdshortblack" }, Text = "Its own two legs below the front sight. They swing down when you lie down. Very steady there." },
            new GunPart { Slot = GunSlot.Under, Id = "svdbayonet", Name = "Bayonet", Mount = GunSpec.SvdParts, BuiltIn = true, Raise = 0.05f, Away = new[] { "svds", "svdcone", "svdsilencer" }, Text = "One of the few sniper rifles that take one. For the looks: it doesn't change how you hit someone." },
            new GunPart { Slot = GunSlot.Under, Id = "m16bayonet", Name = "M9 bayonet", Mount = GunSpec.M16Parts, BuiltIn = true, Raise = 0.05f, Away = new[] { "silencer", "brake" }, Text = "On the lug under the front sight. For the looks: it doesn't change how you hit someone." },
            new GunPart { Slot = GunSlot.Under, Id = "m590bayonet", Name = "M9 bayonet", Mount = GunSpec.MossParts, BuiltIn = true, Raise = 0.05f, Away = new[] { "m590short", "m590stub", "m590silencer" }, Text = "On the lug of the long barrel. For the looks: it doesn't change how you hit someone." },

            new GunPart { Slot = GunSlot.Side, Id = None, Name = "Nothing", Text = "Leave the rail free." },
            new GunPart { Slot = GunSlot.Side, Id = "laser", Laser = true, Name = "PEQ-15 laser", Mount = GunSpec.Rail, Back = 0.060f, Hip = 0.65f, Text = "A red dot shows where you aim. Tighter shots from the hip." },
            new GunPart { Slot = GunSlot.Side, Id = "light", Light = true, Name = "Surefire flashlight", Mount = GunSpec.Rail, Back = 0.070f, Text = "Lights up night maps and tunnels." },
            new GunPart { Slot = GunSlot.Side, Id = "both", Laser = true, Light = true, Name = "PEQ-15 and flashlight", Mount = GunSpec.Rail, Hip = 0.65f, Raise = 0.05f, Text = "One on each side of the rail." },
            new GunPart { Slot = GunSlot.Side, Id = "pistollight", Light = true, Name = "Pistol light", Mount = GunSpec.PistolRail, Back = 0.018f, Raise = 0.03f, Text = "A short, bright light below the barrel." },
            new GunPart { Slot = GunSlot.Side, Id = "pistollaser", Laser = true, Light = true, Name = "Pistol light with laser", Mount = GunSpec.PistolRail, Back = 0.018f, Hip = 0.65f, Raise = 0.06f, Text = "The same light with a red laser under it. Tighter shots from the hip." },
            new GunPart { Slot = GunSlot.Side, Id = "aklight", Light = true, Name = "Klesh flashlight", Mount = GunSpec.Russian, Back = 0.070f, Text = "A square Russian flashlight. Lights up night maps and tunnels." },
            new GunPart { Slot = GunSlot.Side, Id = "aklaser", Laser = true, Name = "Perst laser", Mount = GunSpec.Russian, Back = 0.060f, Hip = 0.65f, Text = "A small Russian laser. Tighter shots from the hip." },
            new GunPart { Slot = GunSlot.Side, Id = "akboth", Laser = true, Light = true, Name = "Perst laser and flashlight", Mount = GunSpec.Russian, Hip = 0.65f, Raise = 0.05f, Text = "One on each side of the handguard." },
            new GunPart { Slot = GunSlot.Side, Id = "mp5light", Name = "Handguard with light", Mount = GunSpec.Mp5Parts, Light = true, Guard = "guard_mp5light", HandUp = -0.016f, Away = new[] { "vgrip", "agrip" }, Text = "A flashlight built into the handguard. Lights up night maps and tunnels." },
            new GunPart { Slot = GunSlot.Side, Id = "sklight", Name = "Light under the nose", Mount = GunSpec.SkParts, Light = true, Guard = "side_sklight", Raise = 0.03f, Text = "A short flashlight on a collar around the front. The stock still folds over it." },
            new GunPart { Slot = GunSlot.Side, Id = "sklaser", Name = "Light with laser", Mount = GunSpec.SkParts, Laser = true, Light = true, Guard = "side_sklaser", Hip = 0.65f, Raise = 0.05f, Text = "The same flashlight with a red laser under it. Tighter shots from the hip." },
            new GunPart { Slot = GunSlot.Side, Id = "pmlight", Name = "Light on the guard", Mount = GunSpec.PmParts, Light = true, Guard = "side_pmlight", Raise = 0.03f, Text = "A small flashlight clamped to the front of the trigger guard." },
            new GunPart { Slot = GunSlot.Side, Id = "pmlaser", Name = "Light with laser", Mount = GunSpec.PmParts, Laser = true, Light = true, Guard = "side_pmlaser", Hip = 0.65f, Raise = 0.05f, Text = "The same flashlight with a red laser under it. Tighter shots from the hip." },
            new GunPart { Slot = GunSlot.Side, Id = "m590light", Name = "Forend with light", Mount = GunSpec.MossParts, Light = true, Guard = "pump_light", Raise = 0.03f, Text = "A flashlight built into the forend, under the tube. Lights up night maps and tunnels." },
            new GunPart { Slot = GunSlot.Side, Id = "m590laser", Name = "Forend with light and laser", Mount = GunSpec.MossParts, Laser = true, Light = true, Guard = "pump_laser", Hip = 0.65f, Raise = 0.05f, Text = "The same with a red laser beside the lamp. It shows where the middle of the shot goes." },

            new GunPart { Slot = GunSlot.Magazine, Id = "30", Name = "EPM, 30 rounds", Mount = GunSpec.Stanag, Text = "The Army's tan aluminum magazine." },
            new GunPart { Slot = GunSlot.Magazine, Id = "p30", Name = "PMAG, 30 rounds", Mount = GunSpec.Stanag, Text = "Ribbed polymer with a window. Works the same." },
            new GunPart { Slot = GunSlot.Magazine, Id = "20", Name = "20 rounds", Mount = GunSpec.Stanag, Rounds = 20, Reload = 0.85f, Raise = -0.05f, Text = "Short and light, quick to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "dual", Name = "Two taped together", Mount = GunSpec.Stanag, Raise = 0.05f, Text = "Every second reload is much faster." },
            new GunPart { Slot = GunSlot.Magazine, Id = "drum", Name = "PMAG D-60, 60 rounds", Mount = GunSpec.Stanag, Rounds = 60, Reload = 1.4f, Raise = 0.2f, Text = "Fire for longer. Heavy, and slow to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "scar20", Name = "20 rounds", Mount = GunSpec.ScarParts, Text = "The standard magazine. The big cartridges are heavy, so there are fewer than in an M4's." },
            new GunPart { Slot = GunSlot.Magazine, Id = "scar10", Name = "10 rounds", Mount = GunSpec.ScarParts, Rounds = 10, Reload = 0.85f, Raise = -0.05f, Text = "Short and light, quick to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m24five", Name = "5 rounds", Mount = GunSpec.M24Parts, HandUp = 0.045f, Text = "The standard magazine. Short, so you can lie low." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m24ten", Name = "10 rounds", Mount = GunSpec.M24Parts, Rounds = 10, HandUp = 0.012f, Reload = 1.08f, Raise = 0.05f, Text = "The long magazine of the M24A2. Twice the shots before you reload." },
            new GunPart { Slot = GunSlot.Magazine, Id = "xbroad", Name = "Broadheads", Mount = GunSpec.XbowParts, Text = "Three blades. One hit kills. They stay where they hit, and you can take them back." },
            new GunPart { Slot = GunSlot.Magazine, Id = "xlight", Name = "Light bolts", Mount = GunSpec.XbowParts, Damage = 130f, Speed = 1.15f, Spare = 6, Reload = 0.92f, Text = "A plain point. Faster and flatter, and you carry more of them. One hit in the body kills, up to about 100 meters." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m14", Name = "20 rounds", Mount = GunSpec.M14, Rounds = 20, Text = "The M14's steel magazine." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m14short", Name = "10 rounds", Mount = GunSpec.M14, Rounds = 10, Reload = 0.85f, Raise = -0.05f, Text = "Short, so you can lie lower. Quick to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "box", Name = "200 round box", Mount = GunSpec.M249Parts, Rounds = 200, Text = "A hard box with the whole belt. Heavy, and slow to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "pouch", Name = "100 round pouch", Mount = GunSpec.M249Parts, Rounds = 100, Reload = 0.85f, Raise = -0.15f, Text = "A soft pouch with half the belt. Lighter, and quicker to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m17mag", Name = "17 rounds", Mount = GunSpec.M17Parts, Rounds = 17, Text = "The standard magazine, level with the grip." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m17long", Name = "21 rounds", Mount = GunSpec.M17Parts, Rounds = 21, Reload = 1.1f, Raise = 0.03f, Text = "Four more rounds. It sticks out below the grip." },
            new GunPart { Slot = GunSlot.Magazine, Id = "soft100", Name = "100 round pack", Mount = GunSpec.M240Parts, Rounds = 100, Text = "A soft pack that hangs under the belt's way in." },
            new GunPart { Slot = GunSlot.Magazine, Id = "belt50", Name = "50 round belt", Mount = GunSpec.M240Parts, Rounds = 50, HandUp = 0.075f, HandFront = 0.038f, HandAside = -0.038f, Reload = 0.75f, Raise = -0.2f, Text = "A loose belt, nothing around it. Quick to change, and soon empty." },
            new GunPart { Slot = GunSlot.Magazine, Id = "can200", Name = "200 round can", Mount = GunSpec.M240Parts, Rounds = 200, Reload = 1.2f, Raise = 0.25f, Text = "A steel ammunition can on the gun. You rarely reload, but you feel the weight." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m107mag", Name = "10 rounds", Mount = GunSpec.M107Parts, Rounds = 10, Text = "The steel magazine, heavy when full." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m107five", Name = "5 rounds", Mount = GunSpec.M107Parts, Rounds = 5, Reload = 0.85f, Raise = -0.1f, Text = "Half as long. Quicker to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "ak30", Name = "30 rounds, black", Mount = GunSpec.AkParts, Rounds = 30, Text = "The curved magazine of the AK-74M." },
            new GunPart { Slot = GunSlot.Magazine, Id = "akrust", Name = "30 rounds, rust-colored", Mount = GunSpec.AkParts, Rounds = 30, Text = "The older magazine in its reddish brown plastic. Works the same." },
            new GunPart { Slot = GunSlot.Magazine, Id = "val20", Name = "20 rounds", Mount = GunSpec.ValParts, Rounds = 20, HandUp = 0.010f, Text = "The standard magazine." },
            new GunPart { Slot = GunSlot.Magazine, Id = "val10", Name = "10 rounds", Mount = GunSpec.ValParts, Rounds = 10, Reload = 0.9f, Raise = -0.05f, HandUp = 0.010f, Text = "The short one of the VSS. Quicker to change, but soon empty." },
            new GunPart { Slot = GunSlot.Magazine, Id = "val30", Name = "30 rounds", Mount = GunSpec.ValParts, Rounds = 30, Reload = 1.12f, Raise = 0.08f, HandUp = 0.010f, Text = "A longer, curved one. Takes a little longer to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "saiga8", Name = "8 shells", Mount = GunSpec.SaigaParts, Rounds = 8, HandUp = -0.030f, Text = "The long straight magazine. The standard one." },
            new GunPart { Slot = GunSlot.Magazine, Id = "saiga5", Name = "5 shells", Mount = GunSpec.SaigaParts, Rounds = 5, HandUp = -0.015f, Reload = 0.9f, Raise = -0.06f, Text = "The short one of the hunters. Quicker to change, but soon empty." },
            new GunPart { Slot = GunSlot.Magazine, Id = "saiga10", Name = "10 shells", Mount = GunSpec.SaigaParts, Rounds = 10, HandUp = -0.030f, Reload = 1.08f, Raise = 0.06f, Text = "Two more shells. Longer, and a little slower to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "saigadrum", Name = "20 shell drum", Mount = GunSpec.SaigaParts, Rounds = 20, HandUp = -0.100f, Reload = 1.4f, Raise = 0.25f, Text = "A wheel full of shells. Heavy, and slow to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "ak45", Name = "45 rounds", Mount = GunSpec.AkParts, Rounds = 45, Reload = 1.15f, Raise = 0.08f, Text = "The long magazine of the machine gun version. Heavier, and it keeps you higher when you lie down." },
            new GunPart { Slot = GunSlot.Magazine, Id = "svd10", Name = "10 rounds", Mount = GunSpec.SvdParts, Rounds = 10, HandUp = 0.035f, Text = "The standard steel magazine." },
            new GunPart { Slot = GunSlot.Magazine, Id = "svd20", Name = "20 rounds", Mount = GunSpec.SvdParts, Rounds = 20, Reload = 1.12f, Raise = 0.08f, Text = "Twice as long and heavier, and it keeps you higher when you lie down." },
            new GunPart { Slot = GunSlot.Magazine, Id = "rpddrum", Name = "100 round drum", Mount = GunSpec.RpdParts, Rounds = 100, HandUp = -0.030f, Text = "A round steel can with the belt rolled up in it. The one it was made for." },
            new GunPart { Slot = GunSlot.Magazine, Id = "rpdbelt", Name = "50 round belt", Mount = GunSpec.RpdParts, Rounds = 50, Reload = 0.75f, Raise = -0.15f, Text = "A loose belt, nothing around it. Quick to change, and soon empty." },
            new GunPart { Slot = GunSlot.Magazine, Id = "rpdbag", Name = "200 round bag", Mount = GunSpec.RpdParts, Rounds = 200, HandUp = -0.030f, Reload = 1.2f, Raise = 0.25f, Text = "Two drums' worth in a soft bag. Heavy, and slow to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "pkmbox", Name = "100 round box", Mount = GunSpec.PkmParts, Rounds = 100, Text = "The green steel box that hangs under the gun." },
            new GunPart { Slot = GunSlot.Magazine, Id = "pkmbelt", Name = "50 round belt", Mount = GunSpec.PkmParts, Rounds = 50, Reload = 0.75f, Raise = -0.2f, Text = "A loose belt, nothing around it. Quick to change, and soon empty." },
            new GunPart { Slot = GunSlot.Magazine, Id = "pkmcan", Name = "200 round box", Mount = GunSpec.PkmParts, Rounds = 200, HandUp = -0.030f, Reload = 1.2f, Raise = 0.25f, Text = "The big box. You rarely reload, but you feel the weight." },
            new GunPart { Slot = GunSlot.Magazine, Id = "pm8", Name = "8 rounds", Mount = GunSpec.PmParts, Rounds = 8, Text = "The standard magazine, level with the grip." },
            new GunPart { Slot = GunSlot.Magazine, Id = "pm12", Name = "12 rounds", Mount = GunSpec.PmParts, Rounds = 12, Reload = 1.1f, Raise = 0.03f, Text = "Four more rounds. It sticks out below the grip." },
            new GunPart { Slot = GunSlot.Magazine, Id = "mp5mag", Name = "30 rounds", Mount = GunSpec.Mp5Parts, Rounds = 30, Text = "The slim curved magazine." },
            new GunPart { Slot = GunSlot.Magazine, Id = "mp5short", Name = "15 rounds", Mount = GunSpec.Mp5Parts, Rounds = 15, Reload = 0.85f, Raise = -0.05f, Text = "Half as long. Quicker to change, and you can lie lower." },
            new GunPart { Slot = GunSlot.Magazine, Id = "mp5dual", Name = "Two clamped together", Mount = GunSpec.Mp5Parts, Rounds = 30, Raise = 0.05f, Text = "Every second reload is much faster." },
            new GunPart { Slot = GunSlot.Magazine, Id = "sk20", Name = "20 rounds", Mount = GunSpec.SkParts, Rounds = 20, Text = "The curved magazine it is known for. Your left hand holds on to it." },
            new GunPart { Slot = GunSlot.Magazine, Id = "sk10", Name = "10 rounds", Mount = GunSpec.SkParts, Rounds = 10, Reload = 0.85f, Raise = -0.05f, HandUp = 0.045f, Text = "Short enough for a coat pocket. Quicker to change, but soon empty." },
            new GunPart { Slot = GunSlot.Magazine, Id = "sk30", Name = "30 rounds", Mount = GunSpec.SkParts, Rounds = 30, Reload = 1.1f, Raise = 0.05f, HandUp = -0.040f, Text = "A longer one. Takes a little longer to change, and it keeps you higher when you lie down." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m590none", Name = "None on the gun", Mount = GunSpec.MossParts, Text = "All spare shells are in your pockets." },
            new GunPart { Slot = GunSlot.Magazine, Id = "m590six", Name = "Six on the side", Mount = GunSpec.MossParts, Spare = 6, Reload = 0.88f, Raise = 0.04f, Text = "Six more shells in a holder on the left of the gun, close to your hand. You load a little faster." },

            new GunPart { Slot = GunSlot.Stock, Id = "m16", Name = "Fixed stock", Mount = GunSpec.M16Parts, Recoil = 0.92f, Text = "The long stock of the M16. Steady, and it kicks a little less." },
            new GunPart { Slot = GunSlot.Stock, Id = "scar", Name = "Folding stock", Mount = GunSpec.ScarParts, Text = "The standard stock, pulled out, with its cheek rest." },
            new GunPart { Slot = GunSlot.Stock, Id = "scarslid", Name = "Folding stock, pushed in", Mount = GunSpec.ScarParts, Rear = 0.446f, Recoil = 1.1f, Hip = 0.95f, Raise = -0.06f, Text = "Five centimeters shorter. Quicker to raise, and it kicks a little more." },
            new GunPart { Slot = GunSlot.Stock, Id = "scarfixed", Name = "Marksman stock", Mount = GunSpec.ScarParts, Rear = 0.506f, Recoil = 0.78f, Aim = 0.85f, Raise = 0.12f, Text = "A fixed stock with a high cheek rest. Steady, and slower to raise." },
            new GunPart { Slot = GunSlot.Stock, Id = "m24", Name = "M24 stock", Mount = GunSpec.M24Parts, Text = "The Army's black stock. Its butt plate can be screwed out." },
            new GunPart { Slot = GunSlot.Stock, Id = "m24a2", Name = "M24A2 stock", Mount = GunSpec.M24Parts, Recoil = 0.88f, Aim = 0.85f, Raise = 0.08f, Text = "Newer, with a cheek rest and a steeper grip. Steadier, and a little heavier." },
            new GunPart { Slot = GunSlot.Stock, Id = "crane", Name = "Wide stock", Mount = GunSpec.Mk18Parts, Recoil = 0.94f, Text = "A wide rest for your cheek, with a tube for spare batteries on each side." },
            new GunPart { Slot = GunSlot.Stock, Id = "valfold", Name = "Folding stock", Mount = GunSpec.ValParts, Text = "A light steel frame, and a pistol grip." },
            new GunPart { Slot = GunSlot.Stock, Id = "vsswood", Name = "VSS stock, wood", Mount = GunSpec.ValParts, Recoil = 0.88f, Raise = 0.08f, Aim = 0.9f, Rear = 0.505f, Text = "The open stock of its sister, the VSS sniper rifle. Steadier, but slower to raise." },
            new GunPart { Slot = GunSlot.Stock, Id = "vssblack", Name = "VSS stock, black", Mount = GunSpec.ValParts, Recoil = 0.88f, Raise = 0.08f, Aim = 0.9f, Rear = 0.505f, Text = "The same stock in black. It takes a paint." },
            new GunPart { Slot = GunSlot.Stock, Id = "saigasolid", Name = "Black stock", Mount = GunSpec.SaigaParts, Text = "The solid black stock and grip of the AK-74M." },
            new GunPart { Slot = GunSlot.Stock, Id = "saigawood", Name = "Wooden stock", Mount = GunSpec.SaigaParts, Recoil = 0.95f, Raise = 0.02f, Text = "Dark wood, a little heavier, so it kicks a little less." },
            new GunPart { Slot = GunSlot.Stock, Id = "saigafold", Name = "Folding steel stock", Mount = GunSpec.SaigaParts, Rear = 0.499f, Recoil = 1.1f, Raise = -0.1f, Text = "A light steel frame. Quicker to raise, but it kicks a little more." },
            new GunPart { Slot = GunSlot.Stock, Id = "saigaslide", Name = "Sliding stock", Mount = GunSpec.SaigaParts, Recoil = 1.05f, Raise = -0.05f, Rear = 0.513f, Text = "The sliding stock of a carbine, pulled out on its tube. Light and quick, but it kicks a little more." },
            new GunPart { Slot = GunSlot.Stock, Id = "light", Name = "M4 stock", Mount = GunSpec.BufferTube, Text = "The standard sliding stock." },
            new GunPart { Slot = GunSlot.Stock, Id = "wide", Name = "Padded stock", Mount = GunSpec.BufferTube, Recoil = 0.85f, Raise = 0.05f, Text = "Sits firmly in the shoulder, so the gun kicks less." },
            new GunPart { Slot = GunSlot.Stock, Id = "precision", Name = "Marksman stock", Mount = GunSpec.BufferTube, Recoil = 0.75f, Aim = 0.85f, Raise = 0.15f, Text = "A raised cheek rest. The steadiest and the slowest." },
            new GunPart { Slot = GunSlot.Stock, Id = "walnut", Name = "Walnut stock", Mount = GunSpec.M14, Text = "The classic wooden stock." },
            new GunPart { Slot = GunSlot.Stock, Id = "marksman", Name = "Fiberglass marksman stock", Mount = GunSpec.M14, Recoil = 0.85f, Aim = 0.85f, Raise = 0.1f, Text = "A thick grip and a cheek rest. Steadier, and a little slower." },
            new GunPart { Slot = GunSlot.Stock, Id = "m249", Name = "Fixed stock", Mount = GunSpec.M249Parts, Text = "The standard stock, with a rest for your shoulder." },
            new GunPart { Slot = GunSlot.Stock, Id = "para", Name = "Paratrooper stock", Mount = GunSpec.M249Parts, Recoil = 1.15f, Raise = -0.15f, Text = "A short sliding stock. Quicker to raise, but it kicks more." },
            new GunPart { Slot = GunSlot.Stock, Id = "m17tan", Name = "Tan frame", Mount = GunSpec.M17Parts, Text = "The grip as the Army issues it. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "m17black", Name = "Black frame", Mount = GunSpec.M17Parts, Text = "The same grip in black. It stays black under a paint. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "m240", Name = "Fixed stock", Mount = GunSpec.M240Parts, Text = "The long stock, with room for your other hand." },
            new GunPart { Slot = GunSlot.Stock, Id = "m240slide", Name = "Sliding stock", Mount = GunSpec.M240Parts, Rear = 0.534f, Recoil = 1.15f, Raise = -0.15f, Text = "The M240L's, pushed in. Shorter and quicker to raise, but it kicks more." },
            new GunPart { Slot = GunSlot.Stock, Id = "m107stock", Name = "Standard butt", Mount = GunSpec.M107Parts, Text = "A thick rubber pad for your shoulder." },
            new GunPart { Slot = GunSlot.Stock, Id = "m107leg", Name = "Butt with a rear leg", Mount = GunSpec.M107Parts, Prone = 0.6f, Raise = 0.1f, Text = "A leg under the butt. With the bipod in front the gun hardly moves when you lie down." },
            new GunPart { Slot = GunSlot.Stock, Id = "aksolid", Name = "Black stock", Mount = GunSpec.AkParts, Text = "The solid black stock of the AK-74M." },
            new GunPart { Slot = GunSlot.Stock, Id = "akwood", Name = "Wooden stock", Mount = GunSpec.AkParts, Text = "The old wooden stock, with a rust-colored grip. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "akfold", Name = "Folding steel stock", Mount = GunSpec.AkParts, Recoil = 1.1f, Raise = -0.1f, Text = "A light steel frame. Quicker to raise, but it kicks a little more." },
            new GunPart { Slot = GunSlot.Stock, Id = "svdwood", Name = "Wooden stock", Mount = GunSpec.SvdParts, Text = "The famous open stock in red wood, with a leather rest for your cheek." },
            new GunPart { Slot = GunSlot.Stock, Id = "svdblack", Name = "Black stock", Mount = GunSpec.SvdParts, Text = "The same shape in black plastic. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "svdfold", Name = "Folding stock", Mount = GunSpec.SvdParts, Recoil = 1.08f, Raise = -0.1f, Rear = 0.506f, Text = "Steel tubes with a round cheek rest, and a pistol grip. Quicker to raise, but it kicks a little more." },
            new GunPart { Slot = GunSlot.Stock, Id = "rpdwood", Name = "Wooden stock", Mount = GunSpec.RpdParts, Text = "The deep wooden stock with its hook for the other hand, and a wooden grip." },
            new GunPart { Slot = GunSlot.Stock, Id = "rpdblack", Name = "Black stock", Mount = GunSpec.RpdParts, Text = "The same shape in black, with a black grip. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "rpdfold", Name = "Folding stock", Mount = GunSpec.RpdParts, Recoil = 1.12f, Raise = -0.1f, Rear = 0.515f, Text = "A light steel frame with a round cheek rest. Quicker to raise, but it kicks a little more." },
            new GunPart { Slot = GunSlot.Stock, Id = "pkmwood", Name = "Wooden stock", Mount = GunSpec.PkmParts, Text = "The open stock in red wood, with a wooden grip." },
            new GunPart { Slot = GunSlot.Stock, Id = "pkmblack", Name = "Black stock", Mount = GunSpec.PkmParts, Text = "The same shape in black plastic, with a black grip. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "pkmfold", Name = "Folding stock", Mount = GunSpec.PkmParts, Recoil = 1.12f, Raise = -0.1f, Rear = 0.649f, Text = "A light steel frame with a round cheek rest. Quicker to raise, but it kicks a little more." },
            new GunPart { Slot = GunSlot.Stock, Id = "pmbrown", Name = "Brown grip", Mount = GunSpec.PmParts, Text = "The red-brown plastic with the star it is known for. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "pmblack", Name = "Black grip", Mount = GunSpec.PmParts, Text = "The same grip in black. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "pmwood", Name = "Wooden grip", Mount = GunSpec.PmParts, Text = "The same grip carved from wood. It changes nothing else." },
            new GunPart { Slot = GunSlot.Stock, Id = "mp5a3", Name = "Sliding stock, out", Mount = GunSpec.Mp5Parts, Text = "Two steel arms with a rubber butt, pulled out to your shoulder." },
            new GunPart { Slot = GunSlot.Stock, Id = "mp5in", Name = "Sliding stock, pushed in", Mount = GunSpec.Mp5Parts, Recoil = 1.1f, Raise = -0.1f, Text = "The same stock pushed in. Quicker to raise, but it kicks a little more." },
            new GunPart { Slot = GunSlot.Stock, Id = "mp5a2", Name = "Fixed stock", Mount = GunSpec.Mp5Parts, Recoil = 0.85f, Raise = 0.05f, Text = "A solid stock. Steadier, and a little slower." },
            new GunPart { Slot = GunSlot.Stock, Id = "mp5cap", Name = "Back plate", Mount = GunSpec.Mp5Parts, Recoil = 1.25f, Aim = 1.15f, Raise = -0.15f, Text = "No stock at all. The quickest to raise, and it kicks the most." },
            new GunPart { Slot = GunSlot.Stock, Id = "skfold", Name = "Folded, wooden grip", Mount = GunSpec.SkParts, Text = "The wire stock lies over the top of the gun. The size of a pistol." },
            new GunPart { Slot = GunSlot.Stock, Id = "skfoldblack", Name = "Folded, black grip", Mount = GunSpec.SkParts, Text = "The wire stock lies over the top of the gun. The size of a pistol. With a black plastic grip." },
            new GunPart { Slot = GunSlot.Stock, Id = "skout", Name = "Folded out, wooden grip", Mount = GunSpec.SkParts, Recoil = 0.75f, Aim = 0.85f, Raise = 0.08f, Rear = 0.517f, HandTilt = 8f, Text = "The wire stock against your shoulder. Steadier, and a little slower." },
            new GunPart { Slot = GunSlot.Stock, Id = "skoutblack", Name = "Folded out, black grip", Mount = GunSpec.SkParts, Recoil = 0.75f, Aim = 0.85f, Raise = 0.08f, Rear = 0.517f, HandTilt = 8f, Text = "The wire stock against your shoulder. Steadier, and a little slower. With a black plastic grip." },
            new GunPart { Slot = GunSlot.Stock, Id = "sknone", Name = "No stock, wooden grip", Mount = GunSpec.SkParts, Recoil = 1.05f, Raise = -0.05f, Text = "The stock taken off. The quickest to raise." },
            new GunPart { Slot = GunSlot.Stock, Id = "sknoneblack", Name = "No stock, black grip", Mount = GunSpec.SkParts, Recoil = 1.05f, Raise = -0.05f, Text = "The stock taken off. The quickest to raise. With a black plastic grip." },
            new GunPart { Slot = GunSlot.Stock, Id = "m590stock", Name = "Standard stock", Mount = GunSpec.MossParts, Text = "The plain black stock with a thick rubber pad." },
            new GunPart { Slot = GunSlot.Stock, Id = "m590shells", Name = "Stock with four shells", Mount = GunSpec.MossParts, Spare = 4, Raise = 0.03f, Text = "Two spare shells in each side of it. A little heavier." },
            new GunPart { Slot = GunSlot.Stock, Id = "m590walnut", Name = "Walnut stock", Mount = GunSpec.MossParts, Recoil = 0.95f, Raise = 0.02f, Text = "Dark wood, a little heavier, so it kicks a little less." },
            new GunPart { Slot = GunSlot.Stock, Id = "m590carbine", Name = "Sliding stock", Mount = GunSpec.MossParts, Recoil = 1.05f, Raise = -0.05f, Rear = 0.463f, Text = "A pistol grip and the sliding stock of a carbine. Shorter and quicker." },
            new GunPart { Slot = GunSlot.Stock, Id = "m590pistol", Name = "Pistol grip only", Mount = GunSpec.MossParts, Recoil = 1.5f, Aim = 1.15f, Hip = 1.1f, Raise = -0.2f, Rear = 0.254f, Text = "No stock at all. The quickest to raise, and it kicks like a horse." },

            new GunPart { Slot = GunSlot.Paint, Id = "black", Name = "Black" }, new GunPart { Slot = GunSlot.Paint, Id = "gray", Name = "Gray" },
            new GunPart { Slot = GunSlot.Paint, Id = "tan", Name = "Tan" }, new GunPart { Slot = GunSlot.Paint, Id = "olive", Name = "Olive" },
            new GunPart { Slot = GunSlot.Paint, Id = "woodland", Name = "Woodland" }, new GunPart { Slot = GunSlot.Paint, Id = "desert", Name = "Desert" },
            new GunPart { Slot = GunSlot.Paint, Id = "snow", Name = "Snow" }, new GunPart { Slot = GunSlot.Paint, Id = "night", Name = "Night" }, new GunPart { Slot = GunSlot.Paint, Id = "rust", Name = "Rust" },
            new GunPart { Slot = GunSlot.Paint, Id = "own", Name = "As it comes", Mount = GunSpec.OwnPaint, Text = "The colors the gun is made in." },

            // Magazines have a color of their own (Nick, 29 Dec 2026), after the ones real magazines come in.
            new GunPart { Slot = GunSlot.MagazineColor, Id = "own", Name = "As it comes", Text = "The color this magazine is made in." },
            new GunPart { Slot = GunSlot.MagazineColor, Id = "gun", Name = "Same as the gun", Text = "Painted together with the gun, camouflage too." },
            new GunPart { Slot = GunSlot.MagazineColor, Id = "black", Name = "Black" }, new GunPart { Slot = GunSlot.MagazineColor, Id = "gray", Name = "Gray" },
            new GunPart { Slot = GunSlot.MagazineColor, Id = "earth", Name = "Dark earth" }, new GunPart { Slot = GunSlot.MagazineColor, Id = "sand", Name = "Sand" },
            new GunPart { Slot = GunSlot.MagazineColor, Id = "olive", Name = "Olive" },

            // Which side of the rail (Nick, 30 Dec 2026: parts make room by themselves, choosing a side is up to you).
            new GunPart { Slot = GunSlot.Sides, Id = "auto", Name = "Automatic", Mount = GunSpec.Rail, Text = "On the left, or where there is room next to the other parts." },
            new GunPart { Slot = GunSlot.Sides, Id = "left", Name = "Laser left, light right", Mount = GunSpec.Rail, Text = "A side without room is left out: then the part goes to the other one." },
            new GunPart { Slot = GunSlot.Sides, Id = "right", Name = "Laser right, light left", Mount = GunSpec.Rail, Text = "A side without room is left out: then the part goes to the other one." },
        };

        public static List<GunPart> For(GunSlot s) { return Parts.Where(p => p.Slot == s).ToList(); }
        // How far down a shoulder goes before it comes forward for a hand that is so much too far away, metres. Up to 9 cm it just comes along, as when the M240B stands
        // still. While that gun comes up its hand is up to 20 cm too far: the shoulder came straight after it and the sleeve's open end was in the picture (test of 0.85.20.526).
        public static float ShoulderDown(float more) { return Math.Max(0f, more - 0.09f) * 6f; }
        // While it loads: how much of GunPart.HandUp the left hand takes, by how far right of the gun's middle it is. All of it on the magazine's side, nothing once it
        // has reached over to the bolt handle (6 to 11 cm right in the AK's clip): lifted there too, it hid the receiver (test of 0.85.20.497).
        public static float AtMagazine(float right) { float t = Math.Max(0f, Math.Min(1f, (0.05f - right) / 0.04f)); return t * t * (3f - 2f * t); }
        public static GunPart Find(GunSlot s, string id) { return Parts.FirstOrDefault(p => p.Slot == s && p.Id == id); }

        public static string ZoomText(float[] z)
        {
            if (z == null || z.Length == 0) return "";
            Func<float, string> t = v => v.ToString("0.0", CultureInfo.InvariantCulture) + "×";
            return z.Length == 1 ? t(z[0]) : t(z[0]) + " to " + t(z[z.Length - 1]);
        }

        // Builds that come with the mod, on the Saved builds page before your own.
        public static readonly KeyValuePair<string, string>[] Ready =
        {
            Pair("Standard", "holo,hider,carbine,none,none,30,light,black,own"),
            Pair("Patrol", "carry,hider,carbine,none,none,30,light,black,own"),
            Pair("Raider", "reddot,silencer,short,vgrip,laser,p30,light,olive,earth"),
            Pair("Grenadier", "combat,brake,carbine,m320,light,30,wide,tan,own"),
            Pair("Breacher", "holo,hider,short,m26,both,p30,light,black,own"),
            Pair("Marksman", "scope,silencer,long,bipod,none,20,precision,woodland,gun"),
        };
        static KeyValuePair<string, string> Pair(string name, string parts) { return new KeyValuePair<string, string>(name, parts); }
        // The ready builds and your own ones that belong on this gun.
        public static KeyValuePair<string, string>[] ReadyFor(GunSpec gun) { return gun.Ready ?? Ready; }
        public static List<KeyValuePair<string, string>> SavedFor(GunSpec gun, IEnumerable<KeyValuePair<string, string>> l) { return l.Where(k => GunBuild.GunOf(k.Value) == gun).ToList(); }
        public const int MaxSaved = 20;

        // Your own builds, one per line: name, a tab, the parts. Broken lines are skipped, broken parts become standard ones.
        public static List<KeyValuePair<string, string>> ReadSaved(string text)
        {
            var l = new List<KeyValuePair<string, string>>();
            foreach (var line in (text ?? "").Split('\n'))
            {
                int i = line.IndexOf('\t'); if (i <= 0) continue;
                string name = line.Substring(0, i).Trim(); if (name.Length == 0 || l.Count >= MaxSaved) continue;
                l.Add(new KeyValuePair<string, string>(name, GunBuild.Parse(line.Substring(i + 1).Trim()).ToString()));
            }
            return l;
        }
        public static string WriteSaved(IEnumerable<KeyValuePair<string, string>> l) { return string.Concat(l.Select(k => k.Key.Replace('\t', ' ').Replace('\n', ' ') + "\t" + k.Value + "\n").ToArray()); }
        // "Build 1", "Build 2"...: the first that is free.
        public static string FreeName(IEnumerable<KeyValuePair<string, string>> l) { var used = new HashSet<string>(l.Select(k => k.Key)); int n = 1; while (used.Contains("Build " + n)) n++; return "Build " + n; }

        // The magnifier's hinge, from its sight's zero, metres; how far it swings out of the way, degrees; and how long that takes.
        public const float HingeX = 0.015f, HingeY = 0.003f, HingeZ = -0.086f, HingeAngle = -90f, HingeSeconds = 0.18f;

        // One line on the build: only what differs from the standard gun.
        public static string Describe(GunBuild b)
        {
            var plain = new GunBuild(b.Gun); var l = PartSlots.Where(s => b[s] != plain[s]).Select(s => b.Part(s).Name).ToList();
            return l.Count == 0 ? "The standard parts" : string.Join(", ", l.ToArray());
        }

        // Aiming angle for a zoom, as the equipment list reads it the other way round (60 / aimFov).
        public static float Fov(float zoom) { return 60f / Math.Max(0.5f, zoom); }

        // Patches of a camouflage, for a point on the gun's side (metres): three colors in low-poly fields.
        public static int Camo(float z, float y, float cell = 0.052f)
        {
            float gx = z / cell, gy = y / cell; int cx = (int)Math.Floor(gx), cy = (int)Math.Floor(gy);
            float best = 1e9f; int pick = 0;
            for (int i = cx - 1; i <= cx + 1; i++) for (int j = cy - 1; j <= cy + 1; j++)
            {
                uint h = Hash(i, j);
                float px = i + (h & 1023) / 1023f, py = j + (h >> 10 & 1023) / 1023f, d = (px - gx) * (px - gx) + (py - gy) * (py - gy);
                if (d < best) { best = d; pick = (int)((h >> 20) % 3); }
            }
            return pick;
        }
        static uint Hash(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ h >> 13) * 1274126177; return h ^ h >> 16; } }
    }

    // Who of the enemy carries our AK or our Dragunov, and which one (Nick, 1 Jan 2027: they should stop carrying the game's own rifles on our maps;
    // and yes to "enemy marksmen on our maps to carry it").
    internal static class EnemyGunModel
    {
        // An ordinary rifle gives way to the AK, an automatic one or one with eight shots or more (some carried the M1 GARRET), a marksman's (Marksman) to the Dragunov, a belt-fed gun (Gunner) to the PKM, a silenced automatic (Quiet) to the AS Val, a shotgun (Shotgun) to the Saiga-12. Launchers stay what they are.
        public static bool Ordinary(bool primary, bool normal, bool far, bool auto, int pellets, int rounds, bool loud, bool blast) { return primary && normal && !far && (auto || rounds >= 8) && !blast && loud && pellets <= 1 && rounds > 0 && rounds <= 60; }
        // A gun for far away: a sniper's or a marksman's rifle, whether it loads itself or not.
        public static bool Marksman(bool primary, bool normal, bool far, int pellets, int rounds, bool loud, bool blast) { return primary && normal && far && loud && !blast && pellets <= 1 && rounds > 0 && rounds <= 30; }
        // An ordinary pistol, his second gun, gives way to the Makarov: one that fires single shots, loud, nothing that explodes. Silenced ones stay, machine pistols: MachinePistol.
        public static bool Sidearm(bool secondary, bool normal, bool auto, int pellets, int rounds, bool loud, bool blast) { return secondary && normal && !auto && loud && !blast && pellets <= 1 && rounds >= 5 && rounds <= 30; }
        // An automatic with a silencer, not one for far away, gives way to the AS Val: he stays as hard to hear as he was. The game lists its silenced guns as Stealth, not Normal; EnemyGuns lets both through here.
        public static bool Quiet(bool primary, bool normal, bool far, bool auto, int pellets, int rounds, bool loud, bool blast) { return primary && normal && !far && auto && !loud && !blast && pellets <= 1 && rounds > 0 && rounds <= 60; }
        // Out of four: two plain ones, one with the black stock and one VSS with its scope (lighter copies: docs/weapons/source/expval.py).
        public static readonly string[] QuietMix =
        {
            "val:valirons,valmuzzle,val,none,none,val20,valfold,black,own", "val:pso,valmuzzle,val,none,none,val10,vsswood,black,own", "val:valirons,valmuzzle,val,none,none,val20,valfold,black,own", "val:valirons,valmuzzle,val,none,none,val20,vssblack,black,own",
        };
        public static GunBuild PickQuiet(int seed) { return GunBuild.Parse(QuietMix[(int)((uint)seed % (uint)QuietMix.Length)]); }
        // A shotgun gives way to the Saiga-12. Few carry one, so one in ten of those who would get the AK does too; he has to come closer than the others.
        public static bool Shotgun(bool primary, bool normal, int pellets, int rounds, bool loud, bool blast) { return primary && normal && loud && !blast && pellets > 1 && rounds > 0; }
        public static bool Close(int rifles) { return rifles % 10 == 7; }
        // Theirs fires slower than yours, a shot every 0.9 s at most: up close four or five of its nine pellets kill.
        public const float ShotgunPause = 0.9f;
        public static float Slower(float ours, float his) { return Math.Max(ShotgunPause, Math.Max(ours, his)); }
        // Out of four: two black ones, one in wood, one with the steel stock and the drum (lighter copies: docs/weapons/source/expsg.py).
        public static readonly string[] ShotgunMix =
        {
            "saiga:saigairons,saigahider,saiga,none,none,saiga8,saigasolid,black,own", "saiga:saigairons,saigahider,saigawood,none,none,saiga8,saigawood,black,own", "saiga:saigairons,saigahider,saiga,none,none,saigadrum,saigafold,black,own", "saiga:saigairons,saigahider,saiga,none,none,saiga8,saigasolid,black,own",
        };
        public static GunBuild PickShotgun(int seed) { return GunBuild.Parse(ShotgunMix[(int)((uint)seed % (uint)ShotgunMix.Length)]); }
        // Theirs is the plain one; one in four has the black grip.
        public static readonly string[] SidearmMix = { "pm:pmirons,pmmuzzle,pm,none,none,pm8,pmbrown,black,own", "pm:pmirons,pmmuzzle,pm,none,none,pm8,pmbrown,black,own", "pm:pmirons,pmmuzzle,pm,none,none,pm8,pmblack,black,own", "pm:pmirons,pmmuzzle,pm,none,none,pm8,pmbrown,black,own" };
        public static GunBuild PickSidearm(int seed) { return GunBuild.Parse(SidearmMix[(int)((uint)seed % (uint)SidearmMix.Length)]); }
        // A machine pistol as his second gun (the game's AUTOMATICO) gives way to the Skorpion, the gun ours stands in for anyway. Two in three have the wooden grip (lighter copies: docs/weapons/source/expsk.py).
        public static bool MachinePistol(bool secondary, bool normal, bool auto, int pellets, int rounds, bool loud, bool blast) { return secondary && normal && auto && loud && !blast && pellets <= 1 && rounds >= 5 && rounds <= 40; }
        public static readonly string[] MachinePistolMix = { "skorpion:skirons,skmuzzle,skorpion,none,none,sk20,skfold,black,own", "skorpion:skirons,skmuzzle,skorpion,none,none,sk20,skfoldblack,black,own", "skorpion:skirons,skmuzzle,skorpion,none,none,sk20,skfold,black,own" };
        public static GunBuild PickMachinePistol(int seed) { return GunBuild.Parse(MachinePistolMix[(int)((uint)seed % (uint)MachinePistolMix.Length)]); }
        // A machine gun, by its belt. No army brings the game's HMG by itself, so one in ten of those who would get the AK gets the PKM too.
        public static bool Gunner(bool primary, bool normal, bool auto, int pellets, int rounds, bool loud) { return primary && normal && auto && loud && pellets <= 1 && rounds > 60; }
        public static bool Belt(int rifles) { return rifles % 10 == 4; }
        // One in eight of his launchers is for aircraft, about four in a mission (our choice).
        public static bool AntiAir(int launchers) { return launchers % 8 == 2; }
        // And one in eight is for buildings, the Shmel, never the same man's (our choice).
        public static bool Wrecker(int launchers) { return launchers % 8 == 5; }
        public const string WreckerBuild = "shmel:shmelirons,shmelmuzzle,shmel,none,none,shmelround,shmelsling,own,own";
        // His machine gun fires no faster than the gun he had.
        public static float Pace(float ours, float his) { return Math.Max(ours, his); }
        // Out of five: three in wood, a black one and a Pecheneg with a Kobra (lighter copies: docs/weapons/source/exppkm.py).
        public static readonly string[] GunnerMix =
        {
            "pkm:pkmirons,pkmhider,pkm,none,none,pkmbox,pkmwood,black,own", "pkm:pkmirons,pkmhider,pkm,none,none,pkmbox,pkmwood,black,own", "pkm:kobra,pkmhider,pkp,none,none,pkmbox,pkmblack,black,own", "pkm:pkmirons,pkmhider,pkm,none,none,pkmbox,pkmwood,black,own", "pkm:pkmirons,pkmhider,pkmblack,none,none,pkmbox,pkmblack,black,own",
        };
        public static GunBuild PickGunner(int seed) { return GunBuild.Parse(GunnerMix[(int)((uint)seed % (uint)GunnerMix.Length)]); }
        // Theirs shoots slower than yours: an aimed shot about every 1.2 s, or as slow as the gun he had. Two of its bullets kill, and the game lets its soldiers fire as fast as a quick gun can.
        public const float MarksmanPause = 1.2f;
        public static float Pause(float ours, float his) { return Math.Max(MarksmanPause, Math.Max(ours, his)); }
        // He opens fire from as far as with the gun he had, but never further than the Dragunov's reach.
        public static float Range(float ours, float his) { return Math.Min(ours, his); }
        // Out of five: three in wood, a black one and a folding one, all with the PSO-1 (lighter copies: docs/weapons/source/expsvd.py).
        public static readonly string[] MarksmanMix =
        {
            "svd:pso,svdhider,svd,none,none,svd10,svdwood,black,own", "svd:pso,svdhider,svd,none,none,svd10,svdwood,black,own", "svd:pso,svdhider,svdblack,none,none,svd10,svdblack,black,own", "svd:pso,svdhider,svd,none,none,svd10,svdwood,black,own", "svd:pso,svdcone,svds,none,none,svd10,svdfold,black,own",
        };
        public static GunBuild PickMarksman(int seed) { return GunBuild.Parse(MarksmanMix[(int)((uint)seed % (uint)MarksmanMix.Length)]); }
        // Out of ten: two AK-74M and two more with a Kobra, three in wood, two AKS-74U and a black one. Only pieces with lighter copies (docs/weapons/source/expak.py).
        public static readonly string[] Mix =
        {
            "ak:akirons,akbrake,ak,none,none,ak30,aksolid,black,own", "ak:akirons,akbrake,akwood,none,none,akrust,akwood,black,own", "ak:kobra,akbrake,ak,none,none,ak30,aksolid,black,own", "ak:akirons,akbooster,aksu,none,none,akrust,akfold,black,own", "ak:akirons,akbrake,akwood,none,none,akrust,akwood,black,own",
            "ak:akirons,akbrake,ak,none,none,ak30,aksolid,black,own", "ak:akirons,akbooster,aksublack,none,none,ak30,akfold,black,own", "ak:akirons,akbrake,akwood,none,none,akrust,akwood,black,own", "ak:kobra,akbrake,ak,none,none,ak30,aksolid,black,own", "ak:akirons,akbooster,aksu,none,none,akrust,akfold,black,own",
        };
        public static GunBuild Pick(int seed) { return GunBuild.Parse(Mix[(int)((uint)seed % (uint)Mix.Length)]); }
        // Near, middle, far: how high the gun's length would stand on the screen where the next one takes over. At 60 degrees about 10 and 40 m.
        public const int Levels = 3; public static readonly float[] Ends = { 0.085f, 0.021f };
        static readonly string[] copies = { "", "mid_", "far_" };
        public static List<GunPlace> Pieces(GunBuild b, int level)
        {
            var l = b.Pieces(false); if (level < 2) l.Add(new GunPlace { Name = b.Handle }); l.Add(new GunPlace { Name = "mag_" + b[GunSlot.Magazine] }); if (!b.Gun.Silent) l.Add(new GunPlace { Name = "muzzle_" + b[GunSlot.Muzzle], Z = b.Part(GunSlot.Barrel).Length });
            return l.Select(p => { p.Name = copies[level] + p.Name; return p; }).ToList();
        }
    }

    // What sits on one gun. Never holds a part that doesn't fit it.
    internal class GunBuild
    {
        public readonly GunSpec Gun;
        readonly string[] ids = new string[10];
        public GunBuild(GunSpec gun = null)
        {
            Gun = gun ?? GunSpec.M4; var a = Gun.Plain.Split(',');
            for (int i = 0; i < ids.Length; i++) ids[i] = i < a.Length ? a[i] : "auto";
        }

        public string this[GunSlot s] { get { return ids[(int)s]; } }
        public GunPart Part(GunSlot s) { return GunKitModel.Find(s, ids[(int)s]); }
        // Something under the barrel that shoots by itself.
        public GunSecond Second { get { var p = Part(GunSlot.Under); return p != null ? p.Second : GunSecond.None; } }
        public bool Launcher { get { return Second != GunSecond.None; } }
        // One line about it for the screens ("" = nothing there).
        public string SecondText { get { var p = Part(GunSlot.Under); return p != null ? p.SecondText ?? "" : ""; } }
        public bool HasLaser { get { var p = Part(GunSlot.Side); return p != null && p.Laser; } }
        public bool HasLight { get { var p = Part(GunSlot.Side); return p != null && p.Light; } }

        // A laser or light that could sit on either side of a rail.
        public bool OnSides { get { var p = Part(GunSlot.Side); return p != null && (p.Laser || p.Light) && p.Guard == null; } }

        // Parts that can't sit beside it (GunPart.Away) go back to what the plain gun has there.
        static bool Apart(GunPart a, GunPart b) { return Array.IndexOf(a.Away, b.Id) >= 0 || Array.IndexOf(b.Away, a.Id) >= 0; }
        public bool Fit(GunSlot s, string id)
        {
            if (!Gun.Takes(GunKitModel.Find(s, id))) return false;
            var old = Part(s); ids[(int)s] = id; var p = Part(s); var plain = Gun.Plain.Split(',');
            if (old != null) for (int i = 0; i < ids.Length && i < plain.Length; i++) if (i != (int)s && ids[i] == "none") { var q = GunKitModel.Find((GunSlot)i, plain[i]); if (q != null && Apart(old, q) && !Apart(p, q)) ids[i] = plain[i]; }      // what only the old part kept off comes back with it
            for (int i = 0; i < ids.Length; i++) if (i != (int)s) { var q = Part((GunSlot)i); if (q != null && (Array.IndexOf(p.Away, q.Id) >= 0 || Array.IndexOf(q.Away, id) >= 0)) ids[i] = plain[i] == q.Id && Gun.Takes(GunKitModel.Find((GunSlot)i, "none")) ? "none" : plain[i]; }      // the RPD comes with its bipod, the cut barrel has none
            return true;
        }

        // What else fitting it would change, in words ("" = nothing).
        public string Also(GunSlot s, string id)
        {
            var b = Copy(); b.Fit(s, id);
            for (int i = 0; i < ids.Length; i++) if (i != (int)s && b.ids[i] != ids[i]) return "Also changes: " + Gun.SlotName((GunSlot)i).ToLowerInvariant();
            if (s == GunSlot.Sides && (HasLaser && id != "auto" && b.LaserLeft != (id == "left") || HasLight && id != "auto" && b.LightLeft != (id == "right"))) return "No room there: the launcher's sight needs that side";
            if (s != GunSlot.Sides && s != GunSlot.Side)
            {
                if (HasLaser && b.LaserLeft != LaserLeft) return "The laser moves to the " + (b.LaserLeft ? "left" : "right") + (b.LaserLeft ? "" : ", the launcher's sight needs the left");
                if (HasLight && b.LightLeft != LightLeft) return "The flashlight moves to the " + (b.LightLeft ? "left" : "right");
            }
            return "";
        }

        public GunBuild Copy() { return Parse(ToString(), Gun); }
        // Builds of the first gun are written as they always were, the others with their gun in front: "m21:art,...".
        public override string ToString() { return (Gun == GunSpec.M4 || Array.IndexOf(GunSpec.All, Gun) < 0 ? "" : Gun.Id + ":") + string.Join(",", ids, 0, this[GunSlot.Sides] == "auto" ? ids.Length - 1 : ids.Length); }
        public static GunSpec GunOf(string s)
        {
            int i = (s ?? "").IndexOf(':'); if (i <= 0) return GunSpec.M4;
            return GunSpec.All.FirstOrDefault(g => g.Id == s.Substring(0, i).Trim()) ?? GunSpec.M4;
        }
        public static GunBuild Parse(string s, GunSpec gun = null)
        {
            s = s ?? ""; int from = s.IndexOf(':') + 1; var b = new GunBuild(gun ?? GunOf(s)); if (from > 0 && GunOf(s) != b.Gun) return b;      // a build of another gun
            var a = s.Substring(from).Split(',');
            for (int i = 0; i < a.Length && i < b.ids.Length; i++) b.Fit((GunSlot)i, a[i].Trim());
            return b;
        }

        public GunStats Stats()
        {
            var t = new GunStats { Recoil = 1f, Hip = 1f, Aim = 1f, Reload = 1f, Prone = 1f, Speed = 1f };
            foreach (var s in GunKitModel.PartSlots)
            {
                var p = Part(s);
                t.Recoil *= p.Recoil; t.Hip *= p.Hip; t.Aim *= p.Aim; t.Reload *= p.Reload; t.Prone *= p.Prone; t.Raise += p.Raise; t.Speed *= p.Speed; t.Quiet |= p.Quiet;
                if (p.Rounds > 0) t.Rounds = p.Rounds; t.Spare += p.Spare;
                if (p.Zoom != null) t.Zoom = p.Zoom;
                t.EverySecondReload |= p.Id == "dual" || p.Id == "mp5dual";
            }
            return t;
        }
        // From the bore's start at the receiver to the last bit of metal, metres.
        public float Reach { get { return Part(GunSlot.Barrel).Length + Part(GunSlot.Muzzle).Length; } }

        // The line of sight over the bore, metres.
        public float Line { get { return Gun.Top + Part(GunSlot.Sight).Line; } }
        // How far right of the bore you look along it, metres.
        public float SightX { get { return Part(GunSlot.Sight).OnBore ? 0f : Gun.SightX; } }
        // A launcher's rocket: what it does, and how far the gun reaches with it in the tube.
        public GunRocket Rocket { get { return Part(GunSlot.Magazine).Rocket ?? Gun.Rocket; } }
        public float Direct { get { float own = Part(GunSlot.Magazine).Damage; return Rocket != null && Rocket.Direct > 0f ? Rocket.Direct : own > 0f ? own : Gun.Shots.Damage; } }
        public float Front { get { return Reach + (Rocket != null ? Rocket.Ahead : 0f); } }
        GunRails Rails { get { return Gun.Rails[this[GunSlot.Barrel]]; } }
        // Something hangs on its rails.
        bool Railed { get { return this[GunSlot.Under] != GunKitModel.None && !Part(GunSlot.Under).BuiltIn || this[GunSlot.Side] != GunKitModel.None && Part(GunSlot.Side).Guard == null; } }
        // How far the left hand moves up and back from where the borrowed animations have it, metres.
        public float LeftUp { get { return Gun.LeftUp - (this[GunSlot.Under] != GunKitModel.None ? Gun.GripDown : 0f) + Part(GunSlot.Side).HandUp + (Railed && this[GunSlot.Under] == GunKitModel.None ? 0f : Rails.HandUp); } }
        public float LeftBack { get { return Rails.HandBack + (Railed ? Gun.RailedBack : 0f); } }
        // Where the gun is held while you don't aim, from where the animation has it: right, up and forward, metres.
        public float RestX { get { return Gun.RestX; } }
        public float RestY { get { return Gun.RestY + (Gun.RestsForScope ? 0f : Part(GunSlot.Sight).RestY); } }
        public float RestZ { get { return Gun.RestZ + (Gun.RestsForScope ? 0f : Part(GunSlot.Sight).RestZ); } }
        // How far its rear end lies behind the gun's zero, metres.
        public float Rear { get { return Part(GunSlot.Stock).Rear > 0f ? Part(GunSlot.Stock).Rear : Gun.Rear; } }

        // ---- who sits on which side of the rail. The game's launcher sight, with the M203 and the M320, lies on the left:
        // the PEQ-15 ran through it (Nick, 30 Dec 2026). The laser goes to the right then, the flashlight in front of the sight.
        // The top rail is no way out: the box is 41 mm high, the lines of sight 30 to 37.
        const float LaserRear = 0.062f, LightRear = 0.069f, LightFoot = 0.014f, GameSightEnd = 0.2068f;      // behind each part's zero; half the light's mount; the front end of the game's sight on its body
        float SightEnd { get { return Second == GunSecond.Grenades ? Gun.SeatY + GameSightEnd + 0.002f : -1f; } }
        float LaserAt { get { return Rails.End - GunKitModel.Find(GunSlot.Side, "laser").Back; } }
        float LightAt { get { return Rails.End - GunKitModel.Find(GunSlot.Side, "light").Back; } }
        public bool LaserLeft { get { return this[GunSlot.Sides] != "right" && LaserAt - LaserRear >= SightEnd; } }
        public bool LightLeft
        {
            get
            {
                if (HasLaser) return !LaserLeft;
                if (this[GunSlot.Sides] == "auto") return LightAt - LightRear >= SightEnd;
                return this[GunSlot.Sides] == "right";
            }
        }

        // The pieces this build is made of and where they go (muzzle parts sit at the end of the barrel; magazines and the
        // moving part of a second weapon are hung by themselves). prone: the bipod is folded out.
        public List<GunPlace> Pieces(bool prone)
        {
            var l = new List<GunPlace>(); Action<string> own = n => l.Add(new GunPlace { Name = n });
            own("body"); if (!Gun.Pistol) own("grip"); var r = Rails; own("barrel_" + (r.Barrel ?? this[GunSlot.Barrel])); if (Gun.Drum) { own(Frame); l.Add(new GunPlace { Name = Drum, Y = -DrumLoad.Down }); } own("stock_" + this[GunSlot.Stock]);
            string sight = this[GunSlot.Sight], under = this[GunSlot.Under], side = this[GunSlot.Side]; string railsPiece = r.Railed ?? Gun.RailsPiece, guard = Part(GunSlot.Side).Guard ?? r.Guard ?? Gun.GuardPiece, rearUp = r.RearUp ?? Gun.RearUp, rearDown = r.RearDown ?? Gun.RearDown;
            var optic = Part(GunSlot.Sight); bool ownSight = optic.BuiltIn, railed = Railed;
            if (!ownSight) { l.Add(new GunPlace { Name = "sight_" + sight, X = Gun.SightX, Y = Gun.Top, Z = Gun.SightAt - optic.Back, Rides = Gun.Pistol }); if (optic.Magnifier) l.Add(new GunPlace { Name = Magnifier, X = Gun.SightX + GunKitModel.HingeX, Y = Gun.Top + GunKitModel.HingeY, Z = Gun.SightAt - optic.Back + GunKitModel.HingeZ }); if (Gun.TopPiece != null && optic.Mount == GunSpec.Rail) own(Gun.TopPiece); }
            if (railsPiece != null && railed) l.Add(new GunPlace { Name = railsPiece, Rides = Gun.Pump }); else if (guard != null) l.Add(new GunPlace { Name = guard, Rides = Gun.Pump });
            string rear = ownSight ? rearUp : rearDown; if (rear != null) own(rear);
            if (Gun.Legs) own(Folding(prone));
            if (Gun.Bow > 0f) { own(Limbs); own(String); for (int i = 1; i <= 3; i++) own(Spare + i); }
            if ((sight == "irons" || sight == "carry") && Array.IndexOf(Gun.FrontIron, this[GunSlot.Barrel]) >= 0) own("front_iron");
            if (Launcher) l.Add(SecondPlace("under_"));
            else if (Part(GunSlot.Under) != null && Part(GunSlot.Under).BuiltIn) own(Part(GunSlot.Under).Folds ? Folding(prone) : "under_" + under);
            else if (under != GunKitModel.None) l.Add(new GunPlace { Name = Part(GunSlot.Under).Folds ? Folding(prone) : "under_" + under, Y = -r.UnderOut, Z = r.Below - Part(GunSlot.Under).Back });
            if (Part(GunSlot.Side).Mount == GunSpec.PistolRail) { l.Add(new GunPlace { Name = "side_" + side, Y = -r.UnderOut, Z = r.Below - Part(GunSlot.Side).Back }); return l; }      // one piece, below
            if (!OnSides) return l;
            string lamps = Part(GunSlot.Side).Mount == GunSpec.Russian ? "side_ak" : "side_";
            if (HasLaser) { float s = LaserLeft ? -1f : 1f; l.Add(new GunPlace { Name = lamps + "laser", X = s * r.SideOut, Y = -Gun.SideDown, Z = LaserAt, Turn = -s * 90f, Rides = Gun.Pump }); }
            if (HasLight) { float s = LightLeft ? -1f : 1f; l.Add(new GunPlace { Name = lamps + "light", X = s * r.SideOut, Y = -Gun.SideDown, Z = LightLeft ? Math.Max(LightAt, Math.Min(r.End - LightFoot, SightEnd + LightRear)) : LightAt, Turn = -s * 90f, Rides = Gun.Pump }); }
            return l;
        }
        public const string Magnifier = "moving_magnifier", Frame = "frame_m32", Drum = "drum_m32", Empty = "case_m32", Limbs = "limbs", String = "string", Spare = "spare";      // the crossbow: cocked, and the bolts in its quiver
        // A gun with a cylinder: what stays in the right hand when the rest swings out.
        public static bool Stays(string piece) { return piece == "body" || piece == "grip" || piece == "handle" || piece.StartsWith("stock_"); }
        // A launcher's rocket in flight; null = it fires bullets.
        public string Flight { get { return Gun.Rocket != null ? "rocket_" + this[GunSlot.Magazine] : Gun.Bow > 0f ? "bolt_" + this[GunSlot.Magazine] : null; } }
        // The piece that moves with the charging handle or is the slide; under a sight of its own a slide has no cover plate.
        public string Handle { get { return Gun.Pistol && !Part(GunSlot.Sight).BuiltIn ? "handle_optic" : "handle"; } }
        // The bipod's piece, folded out or up; null = no bipod.
        public string Folding(bool down) { return Gun.Legs ? down ? "legs" : "legsup" : Part(GunSlot.Under) != null && Part(GunSlot.Under).Folds ? "under_" + this[GunSlot.Under] + (down ? "" : "up") : null; }
        // "under_" = what stays still, "moving_" = its barrel or magazine.
        public GunPlace SecondPlace(string what) { return new GunPlace { Name = what + this[GunSlot.Under], Y = -Rails.UnderOut, Z = Gun.SecondEnd - Part(GunSlot.Under).Back }; }
    }

    // A bolt worked by hand. Seconds after the shot, to go with the SL-DEFENDER's sound (its bolt starts at 0.8 s): the hand goes from the grip to the knob, turns it up, draws it back,
    // pushes it home, turns it down and goes back. After the last round it stays open, until the reload ends. Pure numbers (tests/GunKitTests.cs); the picture of it is fpm24.py.
    internal static class BoltWork
    {
        public const float Turn = 62f, Back = 0.112f;                              // degrees and metres
        public static readonly V3 Knob = new V3(0.0479f, -0.0464f, -0.1905f);      // its middle on the closed bolt, gun space
        public static readonly V3 Hold = new V3(-0.022f, 0.050f, 0.096f);          // from the bone of the right hand to the knob in it
        public static readonly V3 Out = new V3(0.014f, 0.006f, 0f);                // how far the hand swings out on its way
        public static readonly V3 Shoulder = new V3(0.05f, -0.05f, -0.10f);        // the shoulder comes along, out of the view
        public static readonly V3 Port = new V3(0.012f, 0.008f, -0.084f);          // where the empty case comes out
        public static readonly V3 Up = new V3(-0.004f, 0.018f, 0.030f);            // how the gun comes up meanwhile, unless you aim: right, up, front
        public const float Tilt = 12f, AxisX = 0.085f, AxisY = -0.099f;            // and leans over to the right, around its bore
        const float go = 0.28f, there = 0.68f, up = 0.82f, back = 0.95f, hold = 1.06f, home = 1.24f, down = 1.42f, off = 1.44f, grip = 1.66f;
        public const float Seconds = grip, Throws = 0.92f;                         // all of it; when the case flies out
        // The reload, as a part of all its time: the PATRIOT's magazine is home at 0.58, and then its left hand would reach for a handle ours hasn't got.
        public const float Rests = 0.60f, Chambered = 0.78f;                       // from when on the left hand holds the gun; how much less time it takes with a round still in the barrel: the bolt stays as it is

        public struct State { public float Turned, Drawn, Hand, Lift; }            // each 0 to 1
        static float S(float x, float a, float b) { float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a))); return t * t * (3f - 2f * t); }
        public static State After(float since, bool last)
        {
            float away = last ? S(since, hold, hold + grip - off) : 0f;
            return new State
            {
                Turned = S(since, there, up) - (last ? 0f : S(since, home, down)), Drawn = S(since, up, back) - (last ? 0f : S(since, hold, home)),
                Hand = S(since, go, there) - (last ? away : S(since, off, grip)), Lift = S(since, 0.22f, there) - (last ? away : S(since, down, grip)),
            };
        }
        public static State Closing(float u) { return new State { Turned = 1f - S(u, 0.85f, 0.92f), Drawn = 1f - S(u, 0.76f, 0.85f), Hand = S(u, 0.63f, 0.75f) - S(u, 0.93f, 1f), Lift = S(u, 0.61f, 0.75f) - S(u, 0.92f, 1f) }; }
        // since: the last shot, seconds; rounds left; loading: how far the reload is, below 0 = it isn't.
        public static State At(float since, int rounds, float loading) { return rounds <= 0 && loading > Rests ? Closing(loading) : After(since, rounds <= 0); }
    }

    // How the moving part of a second weapon follows the game's loading animation. Pure numbers, metres and degrees.
    internal static class SecondMotion
    {
        public const float HingeX = 0.027f, HingeZ = 0.020f, SwingAngle = 24f;     // the M320's hinge, from the part's zero
        const float Slide = 0.1211f;                                               // how far the game pushes its launcher barrel forward

        static float Smooth(float a, float b, float v) { float k = Math.Max(0f, Math.Min(1f, (v - a) / (b - a))); return k * k * (3f - 2f * k); }
        // forward: how far the game's barrel is from its closed place. Returns the angle of the M320's barrel.
        public static float Swing(float forward) { return SwingAngle * Smooth(0f, 1f, forward / Slide); }
        // The M26's magazine goes where the game's hand carries the shell, but leaves and enters its well straight.
        // x, forward, down: the shell from its loaded place. Returns { x, y, z, tilt }.
        public static float[] Magazine(float x, float forward, float down)
        {
            down = Math.Max(0f, down); float k = Smooth(0.03f, 0.11f, down);
            return new[] { x * k, -down, forward * k, -14f * k };
        }
    }

    // A gun that fires a few rounds a pull (the M16A4). Counts the shots since the trigger was pulled. A short tap still fires all of them: the real
    // one stops when you let go, but at 800 a minute three rounds take 0.15 s, and nobody taps that evenly. Soldiers of the squad hold the trigger, so they get a pause.
    internal class BurstModel
    {
        public const float Pause = 0.35f, Stale = 0.5f;                            // seconds: between two bursts of a soldier, and after which a burst that was cut short is over
        public int Fired; float last = -9f;
        public void Shot(float now) { Fired++; last = now; }
        public void Released() { Fired = 0; }
        public bool Done(int burst) { return Fired >= burst; }
        // May the next round go? held: a soldier of the squad, who doesn't let go of the trigger by himself.
        public bool May(int burst, float now, bool held) { if (Done(burst) && held && now - last >= Pause) Fired = 0; return !Done(burst); }
        // The trigger is let go, but the rest of the burst still comes.
        public bool Running(int burst, float now) { return Fired > 0 && !Done(burst) && now - last < Stale; }
    }

    // The fire mode button (Nick, 30 Dec 2026: from semi to full auto "it wanted to also toggle the grenade launcher").
    // A tap goes between semi and full auto. Two quick taps take the second weapon, and one tap brings the gun back.
    internal static class FireModeModel
    {
        public const float TwoTaps = 0.4f;
        public enum Step { None, Semi, Auto, NextWeapon }
        // weapon: -1 = the gun itself, else the second weapon in use. canAuto: the gun came as an automatic. apart: its second
        // weapon is known to be one (ours); some Workshop guns have their fire modes there, so without a choice a tap goes on to it.
        public static Step Next(int weapon, int weapons, bool canAuto, bool auto, bool apart)
        {
            if (weapon >= 0) return Step.NextWeapon;
            if (canAuto) return auto ? Step.Semi : Step.Auto;
            return weapons > 0 && !apart ? Step.NextWeapon : Step.None;
        }
        public static string Word(bool auto, int burst) { return !auto ? "Semi-auto" : burst > 0 ? burst + " round burst" : "Full auto"; }
        // Is this tap the second of two, for the second weapon?
        public static bool Second(int weapon, int weapons, float sinceTap, bool fromGun) { return weapon < 0 && weapons > 0 && fromGun && sinceTap >= 0f && sinceTap <= TwoTaps; }
    }
}
