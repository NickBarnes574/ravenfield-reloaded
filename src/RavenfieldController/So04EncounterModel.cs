// SO-04 Enhanced Spec Ops enemy encounters and road mines: the pure part (no Unity; unit tested in
// tests/So04EncounterTests.cs). Plan: docs/so-04/SO-04_ENCOUNTERS_PLAN.md, all decisions D1-D10 approved as
// recommended by Nick (17 Dec 00:24 UTC). The runtime (So04Encounters.cs) reads native facts, asks this model where
// and when, and creates everything through native calls.
// Every number here is PROVISIONAL, like the SO-01 budgets.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal class So04RoadSpot
    {
        public float[] Pos;          // x, y, z on the native car loop
        public float[] Dir;          // unit loop direction on the ground (x, 0, z)
        public int Loop;
        public override string ToString() { return "loop " + Loop + " @ (" + Pos[0].ToString("0") + ", " + Pos[2].ToString("0") + ")"; }
    }

    // Continuous contact: some defender has an attacker spotted, with gaps shorter than the native forget time.
    internal class So04Contact
    {
        public float Start = -1f, LastSpotted = -1f;
        public void Feed(float t, bool spotted)
        {
            if (spotted)
            {
                if (Start < 0f || t - LastSpotted > So04EncounterModel.ContactGap) Start = t;
                LastSpotted = t;
            }
            else if (Start >= 0f && t - LastSpotted > So04EncounterModel.ContactGap) Start = -1f;
        }
        public float Seconds(float t) { return Start < 0f ? 0f : Math.Max(0f, t - Start); }
        public void Reset() { Start = -1f; LastSpotted = -1f; }
    }

    internal static class So04EncounterModel
    {
        // ---------- budgets and counts per density (Light, Standard, Heavy), plan section 4 ----------
        public static readonly int[] AmbushMax = { 0, 1, 2 };
        public static readonly int[] AmbushBudget = { 0, 4, 8 };        // setup budget 8/16/28 = SO-01 8/12/20 + this
        public static readonly int[] MineLines = { 1, 2, 4 };
        public static readonly int[] ResponseBudget = { 4, 12, 20 };
        public static readonly int[] HunterMax = { 0, 1, 2 };
        public static readonly int[] CounterMax = { 1, 1, 2 };
        public static readonly int[] ExfilMax = { 0, 1, 1 };
        public static readonly int[] SpotterMax = { 0, 1, 2 };
        public static readonly float[] CounterChance = { 0.5f, 0.75f, 1f };
        public static readonly float[] HunterContact = { float.MaxValue, 90f, 60f };
        public const int SquadBots = 4;

        // ---------- placement along the native car loops ----------
        public const float RoadInsertionClear = 250f, RoadInsertionTight = 120f, RoadAvoidTight = 40f;   // tight: a small map with no spot otherwise
        public const float RoadFlagClear = 40f;
        public const float RoadSpacing = 150f;
        public const float RoadSample = 25f;
        public const float StealClear = 100f;
        public const float LzClear = 100f;
        public const int MinesPerLine = 5;               // about 16 m with the reach of a hull: a road and its shoulders
        public const float MineLineGap = 3.2f;
        public const int WidthTries = 24;
        public const float AmbushOffsetMin = 15f, AmbushOffsetMax = 30f;

        // ---------- mines ----------
        public const float MineTrigger = 1.5f;          // vehicle hull (closest collider point) to the mine
        public const float MineSympathetic = 4f;        // any other explosion this close sets a mine off
        public const float ArmoredLeft = 0.4f;          // D3: armored vehicles are left at about 40% health
        public const float MineTagAngle = 3f, MineTagRange = 250f;

        // ---------- ambush ----------
        public const float AmbushTrigger = 60f;         // a vehicle with the player's team this close

        // ---------- responses ----------
        public const float ContactGap = 20f;            // native: a defender drops alert 20 s after his last target
        public const float HunterFlagMin = 300f, HunterFlagMax = 600f, HunterRefresh = 15f, HunterLose = 120f, HunterGap = 300f;
        // Hunters on motorcycles with sidecars (Nick, 2 Jan 2027: "enemy patrols can chase you"): two with two men each instead of four on foot. All numbers are our choice.
        // They ride to where you were last seen, hunt you from the saddle as long as somebody sees you, and get off to search on foot when they lose you.
        public static readonly float[] RideChance = { 0f, .6f, .6f };
        public const int RiderBikes = 2, RiderCrew = 2;
        public const float RideStartGap = 60f, RideEndGap = 60f, RideOff = 30f, RideMost = 90f, RideApart = 7f;      // how far the road may be from their flag and from you; they get off this close to the place, or after this many seconds
        // null = they ride. startGap, endGap: from the flag and from your last known place to ground a car can use; below 0 = none. joined: one piece of it.
        public static string RideProblem(float roll, int density, float startGap, float endGap, bool joined)
        {
            if (roll >= Of(RideChance, density)) return "on foot this time"; if (startGap < 0f || startGap > RideStartGap) return "no road at their flag"; if (endGap < 0f || endGap > RideEndGap) return "no road near you"; return joined ? null : "no road from there to you";
        }
        public static bool GetsOff(float left, float since) { return left <= RideOff || since >= RideMost; }

        public const float CounterDelayMin = 45f, CounterDelayMax = 90f, CounterFlagMin = 250f, CounterFlagMax = 700f;
        public const float ExfilFlagMax = 450f;
        public const float FirstMinute = 60f, InsertionClear = 150f;

        // ---------- mortar spotter (D1: simulated off-map battery) ----------
        public const float SpotterSetup = 10f, SpotterInterval = 5f, SpotterCooldown = 60f;
        public static readonly float[] Bracket = { 30f, 20f, 12f, 12f, 12f, 12f };   // spread per round, walking in
        public const float DefenderSafe = 25f, RoundDrop = 120f;

        public static float Ground(float[] a, float[] b) { float dx = a[0] - b[0], dz = a[2] - b[2]; return (float)Math.Sqrt(dx * dx + dz * dz); }
        static int D(int density) { return Math.Max(0, Math.Min(2, density)); }
        public static int Of(int[] table, int density) { return table[D(density)]; }
        public static float Of(float[] table, int density) { return table[D(density)]; }

        // Candidate spots every RoadSample metres along every car loop that pass the clearances, then a seeded greedy
        // pick with RoadSpacing between picks. Returns at most n spots.
        public static List<So04RoadSpot> RoadSpots(IList<IList<float[]>> carLoops, float[] insertion, IList<float[]> flags, IList<float[]> avoid, float avoidRadius, int n, Random rng, List<string> notes, bool closed = true, Func<So04RoadSpot, float> width = null, float insertionClear = RoadInsertionClear)
        {
            var cands = new List<So04RoadSpot>();
            if (n <= 0) return cands;
            if (carLoops == null || carLoops.Count == 0) { if (notes != null) notes.Add("no road a car can take on this map"); return cands; }
            int rejected = 0;
            for (int li = 0; li < carLoops.Count; li++)
            {
                var path = carLoops[li];
                if (path == null || path.Count < 2) continue;
                for (int i = 0; i < (closed ? path.Count : path.Count - 1); i++)
                {
                    var a = path[i]; var b = path[(i + 1) % path.Count];
                    float len = Ground(a, b);
                    if (len < 0.5f) continue;
                    var dir = new[] { (b[0] - a[0]) / len, 0f, (b[2] - a[2]) / len };
                    for (float s = 0f; s < len; s += RoadSample)
                    {
                        float k = s / len;
                        var p = new[] { a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, a[2] + (b[2] - a[2]) * k };
                        if (Ground(p, insertion) < insertionClear) { rejected++; continue; }
                        if (flags != null && flags.Any(f => Ground(p, f) < RoadFlagClear)) { rejected++; continue; }
                        if (avoid != null && avoid.Any(f => Ground(p, f) < avoidRadius)) { rejected++; continue; }
                        cands.Add(new So04RoadSpot { Pos = p, Dir = dir, Loop = li });
                    }
                }
            }
            var picked = new List<So04RoadSpot>();
            // Seeded order (Fisher-Yates), then keep spacing.
            for (int i = cands.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = cands[i]; cands[i] = cands[j]; cands[j] = t; }
            // Narrow places first (4 m steps), among as many as are worth measuring.
            if (width != null) cands = cands.Take(WidthTries).OrderBy(c => (int)(width(c) / 4f)).Concat(cands.Skip(WidthTries)).ToList();
            foreach (var c in cands)
            {
                if (picked.Count >= n) break;
                if (picked.Any(x => Ground(x.Pos, c.Pos) < RoadSpacing)) continue;
                picked.Add(c);
            }
            if (notes != null && picked.Count < n) notes.Add("road: wanted " + n + " spot(s), found " + picked.Count + " (" + cands.Count + " candidate points, " + rejected + " too close to insertion/flags/exclusions)");
            return picked;
        }

        // A mine line across the road: MinesPerLine mines at right angles to the loop direction, MineLineGap apart.
        public static List<float[]> MineLine(So04RoadSpot s)
        {
            var r = new List<float[]>();
            float px = -s.Dir[2], pz = s.Dir[0];   // perpendicular on the ground
            for (int i = 0; i < MinesPerLine; i++)
            {
                float o = (i - (MinesPerLine - 1) * 0.5f) * MineLineGap;
                r.Add(new[] { s.Pos[0] + px * o, s.Pos[1], s.Pos[2] + pz * o });
            }
            return r;
        }

        // Where an ambush squad waits: beside the road, side and distance seeded. The runtime snaps it to the navmesh.
        public static float[] AmbushSpot(So04RoadSpot s, Random rng)
        {
            float side = rng.Next(2) == 0 ? -1f : 1f;
            float off = AmbushOffsetMin + (float)rng.NextDouble() * (AmbushOffsetMax - AmbushOffsetMin);
            return new[] { s.Pos[0] - s.Dir[2] * side * off, s.Pos[1], s.Pos[2] + s.Dir[0] * side * off };
        }

        // D3: unarmored = destroyed outright; armored (damaged only by anti-tank) = left at about 40% health; armored
        // already at or under that takes another quarter of its maximum.
        public static float MineDamage(float health, float maxHealth, bool armored)
        {
            if (!armored) return maxHealth * 2f;
            float left = ArmoredLeft * maxHealth;
            return health > left ? health - left : 0.25f * maxHealth;
        }

        // ---------- response eligibility (null = go) ----------
        public static string HunterProblem(int density, bool on, int used, float t, float lastAt, float contact, bool exfilCalled, int max = -1, float contactScale = 1f)
        {
            if (!on) return "off in Advanced";
            if (max < 0) max = Of(HunterMax, density);      // SO-07 raises it with the alert level
            if (max <= used) return "limit " + max + " reached";
            if (exfilCalled) return "exfil called";
            if (lastAt >= 0f && t - lastAt < HunterGap) return "less than " + HunterGap + " s since the last one";
            if (contact < Of(HunterContact, density) * contactScale) return "contact " + contact.ToString("0") + " s";
            return null;
        }

        public static string CounterProblem(int density, bool on, int used, bool endgame, bool exfilCalled)
        {
            if (!on) return "off in Advanced";
            if (Of(CounterMax, density) <= used) return "limit " + Of(CounterMax, density) + " reached";
            if (endgame) return "last objective done (endgame)";
            if (exfilCalled) return "exfil called";
            return null;
        }

        public static string ExfilProblem(int density, bool on, int used, bool stealthVictory)
        {
            if (!on) return "off in Advanced";
            if (stealthVictory) return "stealth victory, no exfil";
            if (Of(ExfilMax, density) <= used) return Of(ExfilMax, density) == 0 ? "not on Relaxed" : "already used";
            return null;
        }

        // A flag a response may come from: not an objective flag, not a garrison flag, within the distance band from
        // the reference point, and not seen by any attacker (the runtime does the eye line test).
        public static bool InBand(float d, float min, float max) { return d >= min && d <= max; }

        // ---------- mortar spotter ----------
        // Spread for round i (0-based) of a salvo; -1 = salvo over.
        public static float Spread(int round) { return round >= 0 && round < Bracket.Length ? Bracket[round] : -1f; }

        // Impact point for a round: a seeded offset at 60-100% of the spread from the aim point.
        public static float[] Impact(float[] aim, float spread, Random rng)
        {
            double ang = rng.NextDouble() * Math.PI * 2;
            float r = spread * (0.6f + 0.4f * (float)rng.NextDouble());
            return new[] { aim[0] + (float)Math.Cos(ang) * r, aim[1], aim[2] + (float)Math.Sin(ang) * r };
        }

        // Safety rules for one impact point (null = safe).
        public static string ImpactProblem(float[] p, IList<float[]> defenders, float[] insertion, float sincePlay, float[] lz)
        {
            if (defenders != null && defenders.Any(d => Ground(p, d) < DefenderSafe)) return "a defender within " + DefenderSafe + " m";
            if (sincePlay < FirstMinute && Ground(p, insertion) < InsertionClear) return "first minute near insertion";
            if (lz != null && Ground(p, lz) < LzClear) return "exfil landing zone";
            return null;
        }
    }
}
