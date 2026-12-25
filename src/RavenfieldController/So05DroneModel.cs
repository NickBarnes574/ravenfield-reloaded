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
        public const string KOn = "x:so05.on", KRecon = "x:so05.recon", KBomb = "x:so05.bomb", KFpv = "x:so05.fpv", KAcro = "x:so05.acro";
        public static readonly string[] Keys = { KOn, KRecon, KBomb, KFpv, KAcro };
        public const int MaxCharges = 5, DefaultCharges = 2;

        public bool On;                                   // D3: off by default, like vehicle drops
        public int Recon = DefaultCharges, Bomb = DefaultCharges, Fpv = DefaultCharges;
        public bool Acro;                                 // SO-05d: FPV flight mode, Helicopter (default) or Acro

        public static So05Settings From(IDictionary<string, string> f)
        {
            var s = new So05Settings();
            if (f == null) return s;
            string v;
            if (f.TryGetValue(KOn, out v)) s.On = v == "1";
            if (f.TryGetValue(KAcro, out v)) s.Acro = v == "1";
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
        public override string ToString() { return (On ? "On" : "Off") + " (recon " + Recon + ", bomb " + Bomb + ", FPV " + Fpv + (Acro ? ", FPV Acro" : "") + ")"; }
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

        public const int BombsPerDrone = 2;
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
        public static float RangeScale(DroneType t) { return t == DroneType.Fpv ? 2f : 1f; }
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

        // Chance per second that one bot engaging a drone hits it.
        public static float HitChance(float distance, float speed, float heightAboveGround)
        {
            if (distance >= FireRange || distance < 0f) return 0f;
            float p = 0.08f * (1f - distance / FireRange);   // Nick 17 Dec: hitting your drone should be hard
            if (speed > 10f) p *= 0.5f;
            if (heightAboveGround > 60f) p *= 0.5f;
            return p;
        }

        // ---------- enemy drones (plan section 4, D6 and D8) ----------
        public static readonly int[] EnemyObs = { 1, 1, 2 };
        public static readonly int[] EnemyBomb = { 0, 1, 1 };
        public static readonly int[] EnemyFpv = { 0, 0, 2 };
        public const int MaxEnemyInAir = 2;
        public static int Count(int[] table, int density) { return table[Math.Max(0, Math.Min(table.Length - 1, density))]; }
        public static int[] Table(DroneType t) { return t == DroneType.Recon ? EnemyObs : t == DroneType.Bomb ? EnemyBomb : EnemyFpv; }

        public static readonly DroneSpec EnemyObsSpec = new DroneSpec { Name = "Enemy observation drone", Short = "DRONE", Speed = 8f, Climb = 5f, Hp = 60f, Hearing = 35f };
        public static readonly DroneSpec EnemyBombSpec = new DroneSpec { Name = "Enemy bomb drone", Short = "DRONE", Speed = 12f, Climb = 6f, Hp = 90f, Hearing = 45f };
        public static readonly DroneSpec EnemyFpvSpec = new DroneSpec { Name = "Enemy FPV drone", Short = "FPV", Speed = 18f, Climb = 8f, Hp = 20f, Hearing = 60f };
        public static DroneSpec EnemyOf(DroneType t) { return t == DroneType.Recon ? EnemyObsSpec : t == DroneType.Bomb ? EnemyBombSpec : EnemyFpvSpec; }

        public const float ObsHeight = 45f, ObsOrbit = 60f, ObsSight = 80f, ObsCone = 60f, ObsDetect = 3f, ObsFollow = 60f, ObsReport = 20f, ObsFollowOrbit = 40f;
        public const float BombHeight = 30f, BombHover = 2f, BombInterval = 8f, BombGiveUp = 20f;
        public const int BombDrops = 4;
        public const float FpvHeight = 20f, FpvDiveAt = 70f, FpvDiveSpeed = 18f, FpvBlast = 2f;
        // An FPV detonating this close to a soldier on foot is a direct hit: lethal (Nick, 25 Dec), on top of the blast.
        public const float FpvKillRadius = 3f;
        public static bool FpvKills(float distance, bool seated) { return !seated && distance <= FpvKillRadius; }
        public const float LaunchRange = 300f, LaunchCooldown = 45f, FirstAttackDelay = 60f, LzSafe = 40f, LeaveDistance = 250f;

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
        public static string Detail(DroneType t)
        {
            switch (t)
            {
                case DroneType.Recon: return "Fly it, RB tags what you see; it keeps orbiting and tagging when you leave it";
                case DroneType.Bomb: return BombsPerDrone + " bombs, dropped with RB where the marker shows";
                default: return "Fast and one way: RB or a hit at speed sets it off";
            }
        }

        // ---------- SO-05d FPV flight (our own model; the Workshop mod was a reference for feel only) ----------
        public const float FpvMaxThrust = 32f;        // m/s² at full throttle (about 3.3 g)
        public const float FpvDrag = 0.02f;           // quadratic drag: full throttle level flight tops out near 40 m/s
        public const float FpvAngleTilt = 65f;        // reference tilt for the cruise-speed check (tests)
        public const float FpvAngleClimb = 12f;       // Helicopter mode: full collective climb/descend rate (m/s); holds height at centre
        public const float FpvHeliRate = 200f;        // Helicopter mode: full stick pitch/roll rate (°/s); the tilt stays where you leave it
        public const float FpvAcroRate = 420f;        // Acro mode: full stick rotation rate (°/s)
        public const float FpvYawRate = 220f;         // both modes (°/s)
        public const float FpvCamTilt = 20f;          // camera tilted up like a real FPV
        public const float FpvAirBrake = 2.5f;        // LT in Acro: extra linear drag (1/s)

        // Helicopter mode (0.85.20.31): the left stick is the collective. Centre = exactly 1 g of thrust along the body's
        // up axis (not tilt compensated, as the game's own helicopters), up = more to full power, down = less to zero.
        public static float Collective(float stick, float g)
        {
            stick = Math.Max(-1f, Math.Min(1f, stick));
            return stick >= 0f ? g + stick * (FpvMaxThrust - g) : g * (1f + stick);
        }

        // Drag in body axes (local x right, y up, z forward): all-round quadratic drag, plus a flat-plate term when air
        // hits the underside (moving against the body's up axis). So pitching up at speed flares: it brakes and climbs;
        // pitching down keeps the plate edge-on and dives fast. Full collective at about 70° tilt cruises near 39 m/s.
        public const float FpvDragPlate = 0.10f;
        public static float[] BodyDrag(float[] v)
        {
            float m = (float)Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
            var a = new[] { -FpvDrag * v[0] * m, -FpvDrag * v[1] * m, -FpvDrag * v[2] * m };
            if (v[1] < 0f) a[1] -= FpvDragPlate * v[1] * m;
            return a;
        }

        // Stick expo: fine control near centre, full rate at the edge.
        public static float Expo(float x, float e) { return (1f - e) * x + e * x * x * x; }

        // Angle mode thrust: hold the asked climb rate at the current tilt. tiltDeg = angle between body up and world up.
        public static float AngleThrust(float wantVy, float vy, float tiltDeg, float g)
        {
            float need = (wantVy - vy) * 3f + g;
            float c = (float)Math.Cos(Math.Min(80.0, Math.Abs(tiltDeg)) * Math.PI / 180.0);
            return Math.Max(0f, Math.Min(FpvMaxThrust, need / Math.Max(0.17f, c)));
        }

        // Terminal speed for a horizontal thrust component (level flight): a = k v².
        public static float TerminalSpeed(float horizontalAccel) { return (float)Math.Sqrt(Math.Max(0f, horizontalAccel) / FpvDrag); }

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
