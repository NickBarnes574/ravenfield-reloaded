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
        public const string KOn = "x:so05.on", KRecon = "x:so05.recon", KBomb = "x:so05.bomb", KFpv = "x:so05.fpv";
        public static readonly string[] Keys = { KOn, KRecon, KBomb, KFpv };
        public const int MaxCharges = 5, DefaultCharges = 2;

        public bool On;                                   // D3: off by default, like vehicle drops
        public int Recon = DefaultCharges, Bomb = DefaultCharges, Fpv = DefaultCharges;

        public static So05Settings From(IDictionary<string, string> f)
        {
            var s = new So05Settings();
            if (f == null) return s;
            string v;
            if (f.TryGetValue(KOn, out v)) s.On = v == "1";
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
        public override string ToString() { return (On ? "On" : "Off") + " (recon " + Recon + ", bomb " + Bomb + ", FPV " + Fpv + ")"; }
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
        public static readonly DroneSpec Fpv = new DroneSpec { Name = "FPV drone", Short = "FPV", Battery = 60f, Speed = 28f, Climb = 10f, Hp = 50f, Hearing = 40f, Fov = 95f };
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
            bool exfilApproach, bool playerNearLz, bool playerExposed)
        {
            if (!on) return "toggle off";
            if (t == DroneType.Recon) return "observation drones launch at the start";
            int max = Count(Table(t), density);
            if (max == 0) return "none at this density";
            if (used >= max) return "limit reached (" + max + ")";
            if (inAir >= MaxEnemyInAir) return MaxEnemyInAir + " enemy drones already in the air";
            if (!alerted) return "the enemy is not alerted";
            if (sinceAlert < FirstAttackDelay) return "alerted " + sinceAlert.ToString("0", CultureInfo.InvariantCulture) + " s ago (waits " + FirstAttackDelay.ToString("0", CultureInfo.InvariantCulture) + " s)";
            if (sinceLast < LaunchCooldown) return "cooldown";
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
    }
}
