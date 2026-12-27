// Mines (Nick 17 Dec and 27 Dec): the pure part (no Unity; tests in tests/MinefieldTests.cs, runtime in Minefields.cs).
//   - Anti-tank mines go off under vehicles, bouncing mines under soldiers. Only the other side sets a mine off.
//   - From the start of a mission: anti-tank lines on the roads (So04Encounters picks the spots) and a few bouncing mines
//     in front of objectives, on the side you come from.
//   - During the mission: anti-tank soldiers of both sides lay them when they detect a vehicle or soldiers.
// Every number here is PROVISIONAL.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum MineKind { AntiTank, Bouncing }

    internal static class MinefieldModel
    {
        // ---------- bouncing mines in front of objectives, per density (Light, Standard, Heavy) ----------
        public static readonly int[] Fields = { 1, 2, 3 };
        public const int PerField = 5;
        public const float FieldStep = 7f, FieldJitter = 2f, FieldDepth = 4f;      // about 30 m wide
        public const float FieldNear = 45f, FieldFar = 65f, FieldTurn = 25f;       // from the objective, degrees off your way in
        public const float FieldFromYou = 80f, FieldClear = 25f;

        // ---------- what sets a bouncing mine off, and what it does ----------
        public const float StepRadius = 1.6f, StepHeight = 1.5f;
        public const float Fuse = 0.7f, Jump = 0.3f, JumpHeight = 1.2f;             // a click, then a second to get away
        public const float Damage = 160f, DamageRange = 7f, Balance = 200f, BalanceRange = 8f, Force = 400f;

        // ---------- noticing the enemy's ----------
        public const float SeeOnFoot = 28f, SeeDriving = 35f, SeeAngle = 70f, SeeMate = 14f, ShowRange = 80f;

        // ---------- anti-tank soldiers laying them ----------
        public const float HearVehicle = 120f, HearSpeed = 3f;
        public const float VehicleNear = 45f, VehicleFar = 300f, SoldiersNear = 40f, SoldiersFar = 150f;
        public const float CloseThreat = 20f;            // the enemy got this close: no time for mines
        public const float RoadReach = 30f, AheadVehicle = 12f, AheadSoldiers = 8f, OtherMines = 6f;
        public const float WalkSeconds = 14f, LaySeconds = 2.5f, Arrive = 1.8f;
        public const float SoldierPause = 40f, EnemyPause = 20f, HoldSeconds = 5f, HoldMove = 10f;
        public const float MinHealth = 50f;
        public const int EnemyLoads = 1, SquadLoads = 2;  // of each kind, two mines a load
        public const int EnemyMax = 12;                   // laid by enemy soldiers and still there
        public static float Gap(MineKind k) { return k == MineKind.AntiTank ? 3.2f : 4.4f; }

        // Whose mine goes off under whom. Unknown sides (-1) set nothing off.
        public static bool SetsOff(int mineTeam, int team) { return team >= 0 && team != mineTeam; }
        // Squadmates walk around a mine the squad has noticed; you have to do that yourself.
        public static bool StepsAround(bool noticed, bool yours, bool player) { return noticed && yours && !player; }

        // An explosion close by clears a mine, unless it came from the side that laid it. -1 = nobody's.
        public static bool Clears(int mineTeam, int source, float distance) { return source != mineTeam && distance <= So04EncounterModel.MineSympathetic; }

        // 0 = lying there, 0..1 = in the air, 1 = goes off.
        public static float Rise(float sinceStep) { return sinceStep <= Fuse ? 0f : Math.Min(1f, (sinceStep - Fuse) / Jump); }

        // One field: mines across your way in, a little uneven. `from` is where you are now.
        public static List<float[]> Field(float[] objective, float[] from, Random rng)
        {
            double a = Math.Atan2(from[2] - objective[2], from[0] - objective[0]) + (rng.NextDouble() * 2 - 1) * FieldTurn * Math.PI / 180;
            float dx = (float)Math.Cos(a), dz = (float)Math.Sin(a);
            float far = FieldNear + (float)rng.NextDouble() * (FieldFar - FieldNear);
            var r = new List<float[]>();
            for (int i = 0; i < PerField; i++)
            {
                float side = (i - (PerField - 1) * 0.5f) * FieldStep + ((float)rng.NextDouble() * 2f - 1f) * FieldJitter;
                float deep = far + ((float)rng.NextDouble() * 2f - 1f) * FieldDepth;
                r.Add(new[] { objective[0] + dx * deep - dz * side, objective[1], objective[2] + dz * deep + dx * side });
            }
            return r;
        }

        // Would he lay this kind for an enemy at this distance? heard = a moving vehicle he can't see.
        public static bool Worth(MineKind k, float distance, bool heard)
        {
            if (k == MineKind.Bouncing) return !heard && distance >= SoldiersNear && distance <= SoldiersFar;
            return distance >= VehicleNear && distance <= (heard ? HearVehicle : VehicleFar);
        }

        // Where a pair goes: anti-tank mines on the road when one passes close by (and not at the vehicle's wheels), else in
        // front of him, toward the enemy. dir = the way the enemy comes; the pair lies across it.
        public static float[] Spot(MineKind k, float[] me, float[] enemy, IList<IList<float[]>> roads, out float[] dir)
        {
            float d = Math.Max(0.1f, So04EncounterModel.Ground(me, enemy));
            dir = new[] { (enemy[0] - me[0]) / d, 0f, (enemy[2] - me[2]) / d };
            if (k == MineKind.AntiTank && roads != null)
            {
                float best = RoadReach; float[] at = null, along = null;
                foreach (var road in roads)
                    for (int i = 0; i + 1 < road.Count; i++)
                    {
                        var a = road[i]; var b = road[i + 1];
                        float x = b[0] - a[0], z = b[2] - a[2], len = (float)Math.Sqrt(x * x + z * z);
                        if (len < 0.5f) continue;
                        float t = Math.Max(0f, Math.Min(1f, ((me[0] - a[0]) * x + (me[2] - a[2]) * z) / (len * len)));
                        var p = new[] { a[0] + x * t, a[1] + (b[1] - a[1]) * t, a[2] + z * t };
                        float g = So04EncounterModel.Ground(p, me);
                        if (g >= best || So04EncounterModel.Ground(p, enemy) < CloseThreat + 10f) continue;
                        best = g; at = p; along = new[] { x / len, 0f, z / len };
                    }
                if (at != null) { dir = along; return at; }
            }
            float ahead = Math.Min(k == MineKind.AntiTank ? AheadVehicle : AheadSoldiers, d * 0.4f);
            return new[] { me[0] + dir[0] * ahead, me[1], me[2] + dir[2] * ahead };
        }

        public static List<float[]> Pair(float[] at, float[] dir, MineKind k)
        {
            float o = Gap(k) * 0.5f;
            return new List<float[]> { new[] { at[0] - dir[2] * o, at[1], at[2] + dir[0] * o }, new[] { at[0] + dir[2] * o, at[1], at[2] - dir[0] * o } };
        }

        // ---------- radio ----------
        public static string Warning(bool roads, bool fields)
        {
            if (roads && fields) return "Intel reports enemy mines on the roads and in front of their positions. Watch your step.";
            return roads ? "Intel reports enemy mines on the roads. Watch your route if you take a vehicle."
                : fields ? "Intel reports enemy mines in front of their positions. Watch your step." : null;
        }
        public const string Noticed = "Mines! I've marked them. Go around, or shoot them from a distance.";
        public static string Laid(string who, MineKind k) { return who + " laid " + (k == MineKind.AntiTank ? "anti-tank" : "bouncing") + " mines"; }

        // ---------- what they look like: a little larger than life, so you can see them in grass ----------
        public static GearMesh Build(MineKind k)
        {
            var m = new GearMesh();
            var up = new V3(0f, 1f, 0f);
            if (k == MineKind.AntiTank)
            {
                m.Rod(up * -0.05f, up * 0.07f, 0.21f, 0.20f, 16, GearPaint.OliveDark);
                m.Rod(up * 0.07f, up * 0.10f, 0.13f, 0.12f, 14, GearPaint.Olive);
                m.Rod(up * 0.10f, up * 0.115f, 0.035f, 0.03f, 8, GearPaint.Black);
                return m;
            }
            m.Rod(up * -0.08f, up * 0.06f, 0.085f, 0.085f, 12, GearPaint.OliveDark);
            m.Rod(up * 0.06f, up * 0.09f, 0.03f, 0.025f, 8, GearPaint.Metal);
            for (int i = 0; i < 3; i++)
            {
                double a = i * Math.PI * 2 / 3;
                m.Rod(up * 0.09f, new V3((float)Math.Cos(a) * 0.05f, 0.17f, (float)Math.Sin(a) * 0.05f), 0.006f, 0.004f, 5, GearPaint.Metal);
            }
            return m;
        }
    }
}
