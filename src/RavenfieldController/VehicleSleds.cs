// Snowmobiles for the Arctic map (Nick, 2 Jan 2027: "it would be really cool to add snowmobiles"): the Polaris Military 850 TITAN for your side, the Russian A-1 for the enemy. They count as cars with one axle:
// its two "wheels" are the skis, and behind them runs one track (TrackL). Driver and a passenger with his own gun, both in the open. Numbers and rules only, no Unity; same space as the cars, zero on the ground midway between
// the skis' bolts and the springs under the track. Measures: titan.py and a1.py, in docs/vehicles/source/snowmobiles of the project files. All numbers of damage and speed are our choices.
using System;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        public bool Sled; public bool Saddle { get { return Sled || Bike != null; } }      // astride and at a handlebar: a snowmobile or a motorcycle
        public float SpringX, SkiTurn = 28f, BarsTilt, Slide = 1f; public P3 Bars, Grip, Eyes;      // where the two springs under the track are (from the middle); how far the skis turn; where the handlebar turns, how far its post leans back, the right grip from there; the driver's eyes from his seat, lower and further back than the game's, so that bars and hands come up in the picture; how well it holds sideways, as a share of the game's quad
        public float Belt = VehicleState.TrackHolds, Motor = VehicleState.EngineHolds, Tank = VehicleState.FuelHolds;      // points each of them stands, see VehicleState.Wear

        // What a blast beside it takes: the nearest wheel; on a snowmobile a ski or the track, whichever is nearer; on a boat a chamber of its collar, on separate tracks the nearest of them.
        public VehiclePart BlastTakes(P3 p, float reach, P3? rp = null)
        {
            if (!Saddle && !Boat && !Tracked) return WheelNear(p, reach); var best = VehiclePart.None;
            foreach (var z in Zones) { if (!IsWheel(z.Part) && z.Part != VehiclePart.TrackL) continue; var q = Behind((z.Z0 + z.Z1) / 2f) ? rp ?? p : p; float far = new P3(Out(q.X, z.X0, z.X1), Out(q.Y, z.Y0, z.Y1), Out(q.Z, z.Z0, z.Z1)).Length; if (far <= reach && (best == VehiclePart.None || far < reach)) { reach = far; best = z.Part; } } return best;
        }
        static float Out(float v, float a, float b) { return Math.Max(0f, Math.Max(a - v, v - b)); }

        // ---------- yours: the TITAN ----------
        static VehicleZone[] TitanZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -180, 180, 400, 790, 670, 1090), Zone(VehiclePart.Fuel, -150, 150, 600, 900, 250, 630), Zone(VehiclePart.Driver, -230, 230, 830, 1800, -200, 200), Zone(VehiclePart.Passenger1, -230, 230, 910, 1890, -560, -200),
                Zone(VehiclePart.Wheel0, -580, -415, 0, 380, 520, 1590), Zone(VehiclePart.Wheel1, 415, 580, 0, 380, 520, 1590), Zone(VehiclePart.TrackL, -254, 254, 0, 420, -1590, 530),
            };
        }
        static VehicleBox[] TitanBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("nose", h, -.19f, .19f, .3f, .6f, 1.05f, 1.43f, thin: 2), new VehicleBox("hood", h, -.32f, .32f, .42f, .74f, .7f, 1.05f, thin: 2), new VehicleBox("side L", h, -.487f, -.32f, .27f, .62f, .47f, .85f, thin: 2), new VehicleBox("side R", h, .32f, .487f, .27f, .62f, .47f, .85f, thin: 2),
                new VehicleBox("cowl", h, -.2f, .2f, .74f, .97f, .5f, .93f, thin: 2), new VehicleBox("belly", h, -.25f, .25f, .27f, .42f, .55f, 1.2f, thin: 2), new VehicleBox("console", h, -.25f, .25f, .45f, .8f, .1f, .5f, thin: 2), new VehicleBox("seat", h, -.19f, .19f, .7f, .82f, -.25f, .1f, thin: 2), new VehicleBox("seat rear", h, -.2f, .2f, .7f, .91f, -.68f, -.25f, thin: 2),
                new VehicleBox("tunnel", h, -.28f, .28f, .52f, .7f, -1.6f, .1f, thin: 2), new VehicleBox("board L", h, -.46f, -.28f, .25f, .3f, 0f, .47f, thin: 2), new VehicleBox("board R", h, .28f, .46f, .25f, .3f, 0f, .47f, thin: 2), new VehicleBox("backrest", h, -.19f, .19f, .95f, 1.28f, -.77f, -.68f, thin: 2), new VehicleBox("rack", h, -.34f, .34f, .78f, .85f, -1.6f, -.72f, thin: 2),
                new VehicleBox("engine box", h, -.15f, .15f, .42f, .74f, .72f, 1.04f, true), new VehicleBox("glass0", h, -.25f, .25f, .9f, 1.31f, .885f, .915f, true, -33f, 2), new VehicleBox("track box", h, -.254f, .254f, .03f, .42f, -1.55f, .46f, true),
                new VehicleBox("wheel box0", h, -.58f, -.415f, .02f, .36f, .55f, 1.55f, true), new VehicleBox("wheel box1", h, .415f, .58f, .02f, .36f, .55f, 1.55f, true),
            };
        }
        public static readonly VehicleSpec Titan = new VehicleSpec
        {
            Id = "titan", Name = "TITAN 155", Model = "titan", Car = true, Sled = true, Under = .85f, Health = 600f, FireHurts = 35f, Crew = 2, Pull = .9f, Turning = 1f,
            WheelX = .497f, WheelY = .15f, Axles = new[] { 1.009f }, WheelR = .4f, HubR = .32f, SpringX = .25f, Tires = 6f, Belt = 12f, Motor = 10f, Tank = 8f, Panes = 1, Windows = new VehicleWindow[0],
            Bars = new P3(0f, 1.06f, .46f), BarsTilt = 26f, Grip = new P3(.325f, .034f, -.119f), Seats = new[] { new P3(0f, .832f, -.03f), new P3(0f, .92f, -.37f) }, Eyes = new P3(0f, .638f, -.13f), TrackW = .508f, Pitch = .13979f,
            Ring = new P3(0f, 1.4f, 0f), TurretY = 2f, Zones = TitanZones(), Boxes = TitanBoxes(), Wide = 1.18f, Long = 3.3f, Smoke = new P3(0f, .85f, .85f), AmmoFire = new P3(0f, .85f, .35f),
        };

        // ---------- the enemy's: the A-1 ----------
        // Wider track, heavier and slower: the real one does about 90 km/h, the TITAN more.
        static VehicleZone[] A1Zones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -260, 260, 330, 680, 480, 1060), Zone(VehiclePart.Fuel, -200, 200, 420, 760, 20, 350), Zone(VehiclePart.Driver, -230, 230, 710, 1700, -430, -30), Zone(VehiclePart.Passenger1, -230, 230, 740, 1730, -860, -430),
                Zone(VehiclePart.Wheel0, -575, -385, 0, 260, 486, 1600), Zone(VehiclePart.Wheel1, 385, 575, 0, 260, 486, 1600), Zone(VehiclePart.TrackL, -300, 300, 0, 300, -1340, 450),
            };
        }
        static VehicleBox[] A1Boxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("pan", h, -.52f, .52f, .2f, .46f, .4f, 1.05f, thin: 2), new VehicleBox("nose", h, -.45f, .45f, .28f, .5f, 1.05f, 1.25f, thin: 2), new VehicleBox("hood", h, -.48f, .48f, .46f, .6f, .35f, 1f, thin: 2), new VehicleBox("hood top", h, -.3f, .3f, .6f, .74f, .38f, .85f, thin: 2), new VehicleBox("cowl", h, -.25f, .25f, .74f, .9f, .38f, .72f, thin: 2),
                new VehicleBox("tank", h, -.24f, .24f, .41f, .8f, .03f, .35f, thin: 2), new VehicleBox("seat", h, -.22f, .22f, .41f, .7f, -.5f, .03f, thin: 2), new VehicleBox("seat rear", h, -.22f, .22f, .41f, .74f, -.95f, -.5f, thin: 2), new VehicleBox("deck", h, -.325f, .325f, .3f, .41f, -1.4f, .35f, thin: 2),
                new VehicleBox("board L", h, -.48f, -.325f, .235f, .26f, -1.45f, .25f, thin: 2), new VehicleBox("board R", h, .325f, .48f, .235f, .26f, -1.45f, .25f, thin: 2), new VehicleBox("backrest", h, -.23f, .23f, 1.01f, 1.32f, -1.09f, -.95f, thin: 2), new VehicleBox("cans", h, -.355f, .355f, .41f, .74f, -1.24f, -1.07f, thin: 2), new VehicleBox("basket", h, -.45f, .45f, .41f, .61f, -1.46f, -1.4f, thin: 2),
                new VehicleBox("engine box", h, -.2f, .2f, .35f, .6f, .6f, 1f, true), new VehicleBox("glass0", h, -.28f, .28f, .8f, 1.38f, .56f, .59f, true, -29f, 2), new VehicleBox("track box", h, -.3f, .3f, .03f, .3f, -1.3f, .4f, true),
                new VehicleBox("wheel box0", h, -.575f, -.385f, .02f, .24f, .52f, 1.56f, true), new VehicleBox("wheel box1", h, .385f, .575f, .02f, .24f, .52f, 1.56f, true),
            };
        }
        public static readonly VehicleSpec A1 = new VehicleSpec
        {
            Id = "a1", Name = "A-1", Model = "a1", Car = true, Sled = true, Under = .85f, Health = 700f, FireHurts = 40f, Crew = 2, Pull = .65f, Turning = .9f,
            WheelX = .48f, WheelY = .12f, Axles = new[] { .9f }, WheelR = .4f, HubR = .33f, SpringX = .28f, Tires = 6f, Belt = 14f, Motor = 10f, Tank = 8f, Panes = 1, Windows = new VehicleWindow[0],
            Bars = new P3(0f, .919f, .131f), BarsTilt = 24f, Grip = new P3(.32f, .023f, -.113f), Seats = new[] { new P3(0f, .715f, -.3f), new P3(0f, .745f, -.72f) }, Eyes = new P3(0f, .575f, -.15f), TrackW = .6f, Pitch = .12227f,
            Ring = new P3(0f, 1.4f, 0f), TurretY = 2f, Zones = A1Zones(), Boxes = A1Boxes(), Wide = 1.15f, Long = 3.1f, Smoke = new P3(0f, .75f, .8f), AmmoFire = new P3(0f, .8f, .2f),
        };
    }

    internal sealed partial class VehicleState
    {
        // How much of its steering is left: a car without a front wheel half; one on separate tracks, which steers with all of them, less for each that is gone; a snowmobile without one ski half, without both hardly any.
        public float Steers { get { if (Spec.Bike != null) return WheelsOff == 0 ? 1f : .5f; if (Spec.Boat) return BoatSteers; if (Spec.Tracked) return 1f - .3f * WheelsOff; if (!Spec.Sled) return !Wheel[0] && !Wheel[Spec.Axles.Length] ? 1f : .5f; int n = WheelsOff; return n == 0 ? 1f : n == 1 ? .5f : .12f; } }
        // A snowmobile without a ski, slower than a crawl: the push its track adds to the game's, which gives none with fewer than three springs on the ground. ask: what the driver wants, ahead 1, back -1.
        public const float Crawl = 2.5f;
        public float Crawls(int springs, float ask, float speed, float push)
        {
            if (!Spec.Sled || WheelsOff == 0 || TrackL || springs < 1 || Math.Abs(ask) < .1f || speed * Math.Sign(ask) > Crawl) return 0f; return ask * (springs >= 3 ? 2.5f : push + 2.5f);
        }
        // How hard what is left of it drags, a second: no track = it stops at once and stays; a bare ski leg plows the snow; no engine = it rolls out.
        public float Drags(float speed) { if (Spec.Bike != null) return BikeDrags; if (Spec.Jets) return .03f * WheelsOff; if (Spec.Boat) return .06f * WheelsOff; if (Spec.Sled) return TrackL ? speed > 2f ? 2.5f : 8f : .25f * WheelsOff * Math.Min(1f, speed / 3f) + (Engine ? .4f : 0f); int n = WheelsOff; return n == 0 ? .3f : Pace <= 0f ? 2.5f : 2f * n / Wheel.Length; }
    }
}
