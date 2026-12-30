// SO-05 Spec Ops drones: the pure part (no Unity; unit tested in tests/So05DroneTests.cs).
// Plan: docs/so-05/SO-05_DRONES_PLAN.md. Nick 17 Dec 01:52 UTC: "all recommended with the exception that drones both
// player and enemy should be able to be shot down" (D1 both; D5 = enemies can shoot your drones, just with a low chance).
// The runtime (So05Drones.cs) flies the drones, asks this model for limits, chances and eligibility, and uses native
// explosions, projectiles, damage and the native camera override for everything else.
// Every number here is PROVISIONAL, like the SO-01 and SO-04 budgets.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal enum DroneType { Recon, Bomb, Fpv }

    // Player drone settings: the "DRONES" section of the Spec Ops match settings (Native and Enhanced).
    internal class So05Settings
    {
        public const string KOn = "x:so05.on", KRecon = "x:so05.recon", KBomb = "x:so05.bomb", KFpv = "x:so05.fpv", KJam = "x:so05.jam";
        public static readonly string[] Keys = { KOn, KRecon, KBomb, KFpv, KJam };
        public const int MaxCharges = 5, DefaultCharges = 2;

        public bool On;                                   // D3: off by default, like vehicle drops
        public bool Jammers = true;                       // Nick, 30 Dec: drones shouldn't work everywhere
        public int Recon = DefaultCharges, Bomb = DefaultCharges, Fpv = DefaultCharges;

        public static So05Settings From(IDictionary<string, string> f)
        {
            var s = new So05Settings();
            if (f == null) return s;
            string v;
            if (f.TryGetValue(KOn, out v)) s.On = v == "1";
            if (f.TryGetValue(KJam, out v)) s.Jammers = v != "0";
            s.Recon = Charges(f, KRecon); s.Bomb = Charges(f, KBomb); s.Fpv = Charges(f, KFpv);
            return s;
        }

        static int Charges(IDictionary<string, string> f, string key)
        {
            string v; int i;
            if (!f.TryGetValue(key, out v) || !int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) return DefaultCharges;
            return Math.Max(0, Math.Min(MaxCharges, i));
        }

        public int For(DroneType t) { return t == DroneType.Recon ? Recon : t == DroneType.Bomb ? Bomb : Fpv; }
        public int Total { get { return Recon + Bomb + Fpv; } }
        public override string ToString() { return (On ? "On" : "Off") + " (recon " + Recon + ", bomb " + Bomb + ", FPV " + Fpv + (Jammers ? ", jammers" : "") + ")"; }
    }

    internal class DroneSpec
    {
        public string Name = "", Short = "";
        public float Battery, Speed, Climb, Hp, Hearing, Fov;
    }

    internal static class So05DroneModel
    {
        // ---------- player drones (plan section 3) ----------
        public static readonly DroneSpec Recon = new DroneSpec { Name = "Recon drone", Short = "RECON", Battery = 150f, Speed = 12f, Climb = 6f, Hp = 100f, Hearing = 25f, Fov = 70f };
        public static readonly DroneSpec Bomb = new DroneSpec { Name = "Bomb drone", Short = "BOMB", Battery = 120f, Speed = 10f, Climb = 5f, Hp = 100f, Hearing = 40f, Fov = 70f };
        public static readonly DroneSpec Fpv = new DroneSpec { Name = "FPV drone", Short = "FPV", Battery = 75f, Speed = 40f, Climb = 10f, Hp = 50f, Hearing = 40f, Fov = 110f };   // SO-05d: fast and nimble (was 60 s, 28 m/s, 95°)
        public static DroneSpec Of(DroneType t) { return t == DroneType.Recon ? Recon : t == DroneType.Bomb ? Bomb : Fpv; }

        public const int BombsPerDrone = 3;   // Nick, 27 Dec (was 2)
        public const float ZoomFov = 25f;
        public const float MinHeight = 3f, FpvMinHeight = 0.5f, MaxHeight = 120f;   // above the ground under the drone
        public const float LaunchHeight = 25f, CruiseHeight = 40f, FpvCruiseHeight = 25f;
        public const float ArriveRadius = 6f;
        public const float OrbitRadius = 30f, OrbitSpeed = 6f;
        public const float TagRange = 150f, TagSeconds = 2f, TagLife = 20f;
        public const int TagCap = 12;
        public const float CrashSpeed = 12f;            // into geometry faster than this = destroyed
        public const float FpvArmSpeed = 8f;            // an FPV detonates on contact above this speed
        public const float SoldierHitPullBack = 2f;     // D4: the feed flashes, then you're back in your soldier

        // ---------- signal (plan 3.2): full to 250 m, static grows to 300 m, forced return beyond ----------
        public const float SignalFull = 250f, SignalLost = 300f, SignalBack = 280f;
        public static float Signal(float distance)
        {
            if (distance <= SignalFull) return 1f;
            if (distance >= SignalLost) return 0f;
            return 1f - (distance - SignalFull) / (SignalLost - SignalFull);
        }
        // SO-05d: the FPV flies at 40 m/s, so its link reaches twice as far (600 m); others keep 300 m.
        // 0.85.20.42 (Nick, 25 Dec: range far too short): doubled for every drone. Recon/bomb 600 m, FPV 1200 m.
        public static float RangeScale(DroneType t) { return t == DroneType.Fpv ? 4f : 2f; }
        public static int SignalBars(float signal) { return signal >= 0.99f ? 4 : signal > 0.66f ? 3 : signal > 0.33f ? 2 : signal > 0f ? 1 : 0; }

        // Height the drone may fly at, given the ground under it (y) and the wanted height.
        public static float ClampHeight(float y, float groundY, DroneType t)
        {
            float min = groundY + (t == DroneType.Fpv ? FpvMinHeight : MinHeight);
            return Math.Max(min, Math.Min(groundY + MaxHeight, y));
        }

        // Battery fraction left (0..1).
        public static float BatteryLeft(DroneSpec s, float used) { return s.Battery <= 0f ? 0f : Math.Max(0f, Math.Min(1f, 1f - used / s.Battery)); }

        // Free-fall impact: where a bomb released at (x, y, z) with velocity (vx, vy, vz) lands on ground at groundY,
        // and after how many seconds (the native BombCamera maths, no drag). Null when it never gets there.
        public static float[] Impact(float[] p, float[] v, float groundY, float g, out float seconds)
        {
            seconds = -1f;
            float h = p[1] - groundY;
            if (h < 0f || g <= 0f) return null;
            // h + vy t - g t^2 / 2 = 0
            float disc = v[1] * v[1] + 2f * g * h;
            if (disc < 0f) return null;
            float t = (v[1] + (float)Math.Sqrt(disc)) / g;
            seconds = t;
            return new[] { p[0] + v[0] * t, groundY, p[2] + v[2] * t };
        }

        // ---------- shooting drones down (D5, Nick: both sides can be shot down; hitting yours is harder) ----------
        public const float FireRange = 150f;
        public const float HitDamage = 25f;             // simulated hit on a drone (yours: 4 hits; the enemy's: their own Hp)
        public const float NoticeSeconds = 10f;         // a bot that heard a drone engages it this long
        public const float LookSeconds = 4f;

        // Chance per second that one bot engaging a drone hits it. IM-04: any speed helps now (was: half above 10 m/s, which
        // the bomb drone's top speed never reached), so hovering is the risk.
        public static float HitChance(float distance, float speed, float heightAboveGround)
        {
            if (distance >= FireRange || distance < 0f) return 0f;
            float p = 0.08f * (1f - distance / FireRange);   // Nick 17 Dec: hitting your drone should be hard
            p *= Math.Max(0.35f, 1f - 0.05f * Math.Max(0f, speed));
            if (heightAboveGround > 60f) p *= 0.5f;
            return p;
        }

        // IM-04 (both sides, same rules): at most two soldiers shoot at one drone, each has to notice it first and then
        // follow it for a moment. Before, everyone alert within 150 m rolled every second.
        public const float FireTick = 0.5f;
        public const int MaxShooters = 2;
        public const float TrackSeconds = 1.5f;
        public const float SightFactor = 2f;            // seen up to this many times the distance it is heard at
        public static float NoticeChance(float distance, float hearing, bool alert)   // per second, with a clear line
        {
            if (distance <= hearing) return 1f;
            float far = hearing * SightFactor;
            return distance >= far ? 0f : (alert ? 0.25f : 0.08f) * (1f - (distance - hearing) / (far - hearing));
        }

        // Who shoots: those already following it keep doing so, the nearest others fill up.
        public static List<T> Shooters<T>(IEnumerable<T> nearestFirst, ICollection<T> now)
        {
            var all = nearestFirst.ToList();
            return all.Where(x => now.Contains(x)).Concat(all.Where(x => !now.Contains(x))).Take(MaxShooters).ToList();
        }

        // ---------- enemy drones (plan section 4, D6 and D8) ----------
        public static readonly int[] EnemyObs = { 1, 1, 2 };
        public static readonly int[] EnemyBomb = { 0, 1, 1 };
        public static readonly int[] EnemyFpv = { 0, 0, 2 };
        public const int MaxEnemyInAir = 2;
        public static int Count(int[] table, int density) { return table[Math.Max(0, Math.Min(table.Length - 1, density))]; }
        // Return to the operator (Nick, 27 Dec): an intact drone flies back, lands in the operator's hands and goes back in
        // the kit, with the bombs it still has (a fresh battery). It cruises over at RecallHeight, then comes down.
        public const float RecallHeight = 15f, RecallLand = 8f, RecallCatch = 2.5f, RecallDescend = 3f;
        // Where the drone heads now: above the operator until it is close, then down to the operator's hands.
        public static float RecallAim(float flatDist, float handsY, float groundY)
        {
            return flatDist > RecallLand ? Math.Max(handsY, groundY) + RecallHeight : handsY;
        }
        public static bool Caught(float dist) { return dist <= RecallCatch; }

        // Attack drone targets (Nick, 27 Dec): players and AI alike, whichever is the better target. Score for one
        // soldier the drone can see; below 0 = not a target. A group, a soft vehicle (FPV) and being out in the open
        // count for more; distance a little against; the player counts a bit more (the biggest threat); the current
        // target keeps a margin so the drone doesn't switch back and forth.
        public const float TargetSticky = 25f, TargetRepick = 2f;
        public static float TargetScore(bool fpv, float dist, int othersNear, bool seated, bool armored, bool roofed, bool isPlayer, bool current)
        {
            if (!fpv && roofed) return -1f;                       // a bomb can't reach under a roof
            float s = 100f - dist * 0.2f + Math.Min(3, Math.Max(0, othersNear)) * 35f;
            if (!roofed) s += 20f;
            if (seated) s += fpv ? (armored ? 15f : 40f) : 10f;
            if (isPlayer) s += 15f;
            if (current) s += TargetSticky;
            return s;
        }

        // Drone operators (Nick, 26 Dec): enemy drones come only from a few dedicated soldiers, not from anyone alerted.
        // Each flies one drone at a time; once killed, an operator's drone in the air falls and they launch no more.
        public static readonly int[] Operators = { 1, 2, 3 };   // Light, Standard, Heavy
        public const float OperatorRange = 450f;                // an operator launches at contacts up to this far away
        public const float OperatorMinRange = 60f;
        public const float OperatorFromInsertion = 250f;       // never picked near your start
        // Which operator flies observation drone i (round robin; more drones than operators = some wait).
        public static int ObsOperator(int i, int operators) { return operators <= 0 ? -1 : i < operators ? i : -1; }
        public static bool OperatorCanLaunch(bool alive, bool busy, float distToContact)
        {
            return alive && !busy && distToContact >= OperatorMinRange && distToContact <= OperatorRange;
        }
        public static int[] Table(DroneType t) { return t == DroneType.Recon ? EnemyObs : t == DroneType.Bomb ? EnemyBomb : EnemyFpv; }

        public static readonly DroneSpec EnemyObsSpec = new DroneSpec { Name = "Enemy observation drone", Short = "DRONE", Speed = 8f, Climb = 5f, Hp = 60f, Hearing = 35f };
        public static readonly DroneSpec EnemyBombSpec = new DroneSpec { Name = "Enemy bomb drone", Short = "DRONE", Speed = 12f, Climb = 6f, Hp = 90f, Hearing = 45f };
        public static readonly DroneSpec EnemyFpvSpec = new DroneSpec { Name = "Enemy FPV drone", Short = "FPV", Speed = 18f, Climb = 8f, Hp = 20f, Hearing = 60f };
        public static DroneSpec EnemyOf(DroneType t) { return t == DroneType.Recon ? EnemyObsSpec : t == DroneType.Bomb ? EnemyBombSpec : EnemyFpvSpec; }

        public const float ObsHeight = 45f, ObsOrbit = 60f, ObsSight = 80f, ObsCone = 60f, ObsDetect = 3f, ObsFollow = 60f, ObsReport = 20f, ObsFollowOrbit = 40f;
        public const float BombHeight = 30f, BombHover = 1.2f, BombInterval = 8f;
        public const int BombDrops = 4;
        public const float FpvHeight = 20f, FpvDiveAt = 70f, FpvDiveSpeed = 18f, FpvBlast = 2f;
        // An FPV detonating this close to a soldier on foot is a direct hit: lethal (Nick, 25 Dec), on top of the blast.
        public const float FpvKillRadius = 3f;
        public static bool FpvKills(float distance, bool seated) { return !seated && distance <= FpvKillRadius; }
        public const float LaunchRange = 300f, LaunchCooldown = 45f, FirstAttackDelay = 60f, LzSafe = 40f, LeaveDistance = 250f;

        // ---------- IM-04 flying: varied legs and loops, reactions to hits ----------
        public const float DodgeSeconds = 2.5f, DodgeFlip = 0.8f;       // hit: jink sideways and climb
        public const float LeaveHealth = 0.5f;                          // below this share an observation or bomb drone goes home
        public const float LegReached = 6f, LegLimit = 25f;
        public const float BombLoop = 25f, BombReturn = 3f;             // between drops it circles, and starts back this long before the next
        public const float WeaveFrom = 40f, WeaveWidth = 8f;            // approach: not a straight line

        public static bool Leaves(DroneType t, float hp, float full) { return t != DroneType.Fpv && hp > 0f && hp < full * LeaveHealth; }

        // 0.85.20.46: in three missions no observation drone ever came near the player, because they only watched their own flag.
        // Now they also look at a fresh contact in their area. They still have to see you themselves to report.
        public const float ObsLookRange = 350f, ObsLookSeconds = 45f;
        // 0.85.20.48: one that kept you in sight reported you every 20 s until it was shot down, each time with the same call.
        // After three reports in a row it breaks off to its own flag for a while; the call comes only for a new sighting.
        public const float RiseAhead = 25f;            // an attack drone looks this far ahead for a slope
        public const int ObsReportsInARow = 3;
        public const float ObsBreak = 75f, ObsCallGap = 90f;
        public static bool ObsBreaksOff(int reports) { return reports >= ObsReportsInARow; }
        public static bool ObsCalls(float sinceLastReport) { return sinceLastReport >= ObsCallGap; }

        public static bool ObsLooks(float fromHome, float sinceSeen) { return fromHome <= ObsLookRange && sinceSeen <= ObsLookSeconds; }

        public class Leg { public float Angle, Radius, Height, Pause, Loop; }
        // The next stretch of an observation drone around its flag, or closer around a contact. r = four random numbers 0..1.
        // The angle jumps well over a quarter turn, so a leg usually crosses the area. One in three ends in a short loop.
        public static Leg NextLeg(float lastAngle, bool follow, float[] r)
        {
            var g = new Leg { Angle = (lastAngle + 100f + 160f * r[0]) % 360f, Radius = follow ? 15f + 30f * r[1] : 25f + 60f * r[1], Height = follow ? 40f + 15f * r[2] : 40f + 30f * r[2] };
            if (r[3] < 0.33f) g.Loop = 6f + 18f * r[3]; else if (r[3] > 0.6f) g.Pause = 3f * (r[3] - 0.6f) / 0.4f;
            return g;
        }

        // Observation drone: can it see the player? Within range, below the drone in its cone (line of sight checked
        // by the runtime, smoke included).
        public static bool ObsCanSee(float[] drone, float[] player)
        {
            float dx = player[0] - drone[0], dy = player[1] - drone[1], dz = player[2] - drone[2];
            float d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (d > ObsSight || d < 0.01f) return false;
            float down = (float)(Math.Acos(Math.Max(-1f, Math.Min(1f, -dy / d))) * 180.0 / Math.PI);
            return down <= ObsCone;
        }

        // Why an enemy attack drone (bomb or FPV) may not launch now (null = go).
        public static string LaunchProblem(DroneType t, int density, bool on, int used, int inAir, bool alerted, float sinceAlert, float sinceLast,
            bool exfilApproach, bool playerNearLz, bool playerExposed, int limit = -1, float cooldownScale = 1f)
        {
            if (!on) return "toggle off";
            if (t == DroneType.Recon) return "observation drones launch at the start";
            int max = limit >= 0 ? limit : Count(Table(t), density);   // SO-07: the enemy style changes the limits
            if (max == 0) return "none at this density";
            if (used >= max) return "limit reached (" + max + ")";
            if (inAir >= MaxEnemyInAir) return MaxEnemyInAir + " enemy drones already in the air";
            if (!alerted) return "the enemy is not alerted";
            if (sinceAlert < FirstAttackDelay) return "alerted " + sinceAlert.ToString("0", CultureInfo.InvariantCulture) + " s ago (waits " + FirstAttackDelay.ToString("0", CultureInfo.InvariantCulture) + " s)";
            if (sinceLast < LaunchCooldown * cooldownScale) return "cooldown";
            if (exfilApproach) return "extraction helicopter inbound";
            if (playerNearLz) return "player at the landing zone";
            if (t == DroneType.Fpv && !playerExposed) return "player under cover";
            return null;
        }

        // FPV dive: starts within FpvDiveAt, so the warning lasts about FpvDiveAt / FpvDiveSpeed seconds.
        public static float DiveWarningSeconds { get { return FpvDiveAt / FpvDiveSpeed; } }

        // Charges: what the wheel offers for one type.
        public static string Unavailable(int left, bool alive, bool seated, bool inAir, bool coop)
        {
            if (coop) return "Single player only for now";
            if (!alive) return "You're down";
            if (left <= 0) return "None left";
            if (inAir) return "A drone is already up";
            if (seated) return "Get out of the vehicle first";
            return null;
        }

        public static string Label(DroneType t) { return "Launch " + Of(t).Name.ToLowerInvariant(); }
        // On the ring of the icon wheels: one word.
        public static string Word(DroneType t) { return t == DroneType.Recon ? "Recon" : t == DroneType.Bomb ? "Bomber" : "FPV"; }
        public static string Detail(DroneType t)
        {
            switch (t)
            {
                case DroneType.Recon: return "Fly it, RB tags what you see; it keeps orbiting and tagging when you leave it";
                case DroneType.Bomb: return BombsPerDrone + " bombs, dropped with RB where the marker shows";
                default: return "Fast and one way: starts hovering, X switches to flight; RB or a hit at speed sets it off";
            }
        }

        // ---------- launch (0.85.20.41): every player drone leaves your hands in third person ----------
        // Nick, 25 Dec: show the soldier releasing it in third person, let it climb about 10 feet, then the feed. It also
        // keeps an FPV from blowing you up at your own height.
        public const float LaunchRise = 3.05f;          // 10 ft
        public const float LaunchHold = 0.4f;           // the throw, before it rises (s)
        public const float LaunchClimb = 1.2f;          // the rise (s)
        public const float LaunchSeconds = 1.9f;        // then the feed
        public static float LaunchOffset(float t)
        {
            float k = Math.Max(0f, Math.Min(1f, (t - LaunchHold) / LaunchClimb));
            return LaunchRise * k * k * (3f - 2f * k);   // smoothstep
        }
        // Player FPV safety: it arms only once it has been FpvSafeDistance from you (no contact or RB detonation before).
        public const float FpvSafeDistance = 10f;
        public static bool FpvArmed(bool wasArmed, float distFromYou) { return wasArmed || distFromYou >= FpvSafeDistance; }

        // ---------- FPV hover and flight modes (0.85.20.41) ----------
        // Nick, 25 Dec: two modes instead of one combined scheme. Hover (the start) flies like the bomb drone; X
        // switches to flight, which flies like our planes (Standard): LS up/down throttle, LS left/right rudder,
        // RS pitch and roll, and banking turns it.
        public const float FpvHoverSpeed = 16f, FpvHoverClimb = 8f;
        public const float FpvFlightMin = 14f, FpvFlightCruise = 26f;   // max = Fpv.Speed (40)
        public const float FpvPitchRate = 110f, FpvRollRate = 220f, FpvRudderRate = 45f;   // °/s at full stick
        public const float FpvSpeedAccel = 9f;          // m/s² towards the throttle's speed
        public const float FpvStall = 10f;              // below this the nose drops
        public const float FpvTopSpeed = 55f;           // a long dive tops out here
        public const float FpvHoverPitch = 10f;         // hover: the camera is fixed, slightly down (Nick, 25 Dec: it shouldn't move)
        // Switching modes eases the speed in and out (Nick, 25 Dec: the jump made it easy to lose control).
        public const float FpvModeEase = 3f;            // s after a switch
        public const float FpvModeAccel = 5f;           // m/s² while easing (normal: FpvSpeedAccel in flight, 45 in hover)
        public static bool Easing(float sinceSwitch) { return sinceSwitch >= 0f && sinceSwitch < FpvModeEase; }
        // Rotation rates build up over the ease too, from 40 %.
        public static float RateScale(float sinceSwitch) { return sinceSwitch < 0f ? 1f : 0.4f + 0.6f * Math.Min(1f, sinceSwitch / FpvModeEase); }
        public const float FpvFlightBodyTilt = 25f;     // flight: the frame leans nose down along its path (look only)
        // Throttle stick: centre = cruise, up = full speed, down = slow.
        public static float FlightTargetSpeed(float stick)
        {
            stick = Math.Max(-1f, Math.Min(1f, stick));
            return stick >= 0f ? FpvFlightCruise + stick * (Fpv.Speed - FpvFlightCruise) : FpvFlightCruise + stick * (FpvFlightCruise - FpvFlightMin);
        }
        // Airspeed: eases towards the throttle's speed, and gravity along the path speeds a dive and slows a climb.
        // pitchDeg: nose below the horizon is positive.
        public static float FlightSpeedStep(float speed, float target, float pitchDeg, float g, float dt) { return FlightSpeedStep(speed, target, pitchDeg, g, dt, FpvSpeedAccel, 1f); }
        // accel: the most the throttle changes speed (m/s²); gravity: share of the dive/climb effect (eased in after a switch).
        public static float FlightSpeedStep(float speed, float target, float pitchDeg, float g, float dt, float accel, float gravity)
        {
            float a = Math.Max(-accel, Math.Min(accel, (target - speed) * 1.5f));
            a += gravity * g * (float)Math.Sin(pitchDeg * Math.PI / 180.0);
            return Math.Max(0f, Math.Min(FpvTopSpeed, speed + a * dt));
        }
        // Banked turn (coordinated): yaw rate in °/s from bank angle and airspeed.
        public static float TurnRate(float bankDeg, float speed, float g)
        {
            double b = Math.Max(-80.0, Math.Min(80.0, bankDeg)) * Math.PI / 180.0;
            return (float)(g * Math.Tan(b) / Math.Max(6.0, speed) * 180.0 / Math.PI);
        }

        // Stick expo: fine control near centre, full rate at the edge.
        public static float Expo(float x, float e) { return (1f - e) * x + e * x * x * x; }

        // ---------- SO-05d feed screen (OSD) values ----------
        public static float Capacity(DroneType t) { return t == DroneType.Fpv ? 1300f : t == DroneType.Bomb ? 5200f : 3850f; }   // mAh
        public static int Cells(DroneType t) { return t == DroneType.Fpv ? 6 : t == DroneType.Bomb ? 6 : 4; }
        // Cell voltage from charge left (LiPo: 4.20 V full, steep tail near empty); sag under load.
        public static float CellVolts(float left, float load)
        {
            left = Math.Max(0f, Math.Min(1f, left));
            float v = 3.3f + 0.9f * (float)Math.Pow(left, 0.6) - 0.25f * Math.Max(0f, Math.Min(1f, load));
            return Math.Max(3.0f, v);
        }
        public static int MahUsed(DroneType t, float left) { return (int)Math.Round(Capacity(t) * (1f - Math.Max(0f, Math.Min(1f, left)))); }
        public static string Clock(float seconds) { int s = Math.Max(0, (int)seconds); return (s / 60).ToString("00") + ":" + (s % 60).ToString("00"); }
        public static int Rssi(float signal) { return (int)Math.Round(Math.Max(0f, Math.Min(1f, signal)) * 99f); }
        public static string Lq(float signal) { int q = (int)Math.Round(Math.Max(0f, Math.Min(1f, signal)) * 99f); return (signal > 0.5f ? "9" : signal > 0f ? "4" : "0") + ":" + q.ToString("00"); }
        public static bool LowBattery(float left) { return left < 0.2f; }
    }
}
