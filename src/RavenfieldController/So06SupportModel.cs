// SO-06 Enhanced Spec Ops enemy support flares: the pure part (no Unity; unit tested in tests/So06SupportTests.cs).
// Nick 25 Dec: enemies call different support with different flare colors (vehicles, paratroopers from a plane like
// Skirmish, air support), less predictable; and flares that can be stopped (the soldier needs a few seconds, a quick
// kill prevents the call, some calls fail or bring two kinds).
// The runtime (So06Support.cs) reads native facts, asks this model what is called, and creates it through native calls.
// Every number here is PROVISIONAL, like the SO-01 budgets.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    // What one flare will do, decided when the soldier starts to fire it.
    internal class So06Call
    {
        public List<string> Kinds = new List<string>();   // 1 kind, or 2 for a double call (two flares)
        public bool Fails;                                 // the flare goes up but nobody answers
        public override string ToString() { return string.Join(" + ", Kinds.ToArray()) + (Fails ? " (will go unanswered)" : ""); }
    }

    internal static class So06SupportModel
    {
        // Kind ids: also the ids the SO-07 enemy style weights use (So06Support.KindWeight).
        public const string Patrols = "patrols", Paras = "paras", Vehicle = "vehicle", Air = "air";
        public static readonly string[] Specials = { Paras, Vehicle, Air };

        // ---------- flare colors ----------
        // World effect colors (a burning flare), not interface colors, so they are not design tokens. Red = null: the
        // game's own flare is left as it is. Lightness differs as well as hue (yellow brightest, purple darkest).
        public static float[] FlareColor(string kind)
        {
            switch (kind)
            {
                case Paras: return new[] { 0.25f, 1f, 0.30f };
                case Vehicle: return new[] { 1f, 0.85f, 0.15f };
                case Air: return new[] { 0.60f, 0.20f, 1f };
                default: return null;
            }
        }
        public static string ColorName(string kind) { return kind == Paras ? "green" : kind == Vehicle ? "yellow" : kind == Air ? "purple" : "red"; }

        // ---------- limits per density (Light, Standard, Heavy) ----------
        public static readonly int[] CallMax = { 1, 2, 4 };               // special calls that go up per mission
        public static readonly int[] ParaMax = { 1, 1, 2 };
        public static readonly int[] VehicleMax = { 0, 1, 2 };
        public static readonly int[] AirMax = { 0, 1, 1 };
        public static readonly int[] ParaBots = { 4, 6, 8 };
        public const int VehicleCrew = 4;                                  // native patrol vehicles carry at most 4
        public const int AirCrew = 3;                                      // So01DirectorModel.HeliCrewMax
        public static readonly int[] ActorBudget = { 4, 14, 24 };
        public const int ExtraCallBudget = 6;                              // actors added per extra call (SO-07 alert level)

        // ---------- weights ----------
        static readonly float[] WPatrols = { 50f, 35f, 25f }, WParas = { 50f, 30f, 30f }, WVehicle = { 0f, 22f, 27f }, WAir = { 0f, 13f, 18f };
        public const float RepeatFactor = 0.35f;                           // the kind used last time is less likely
        public static readonly float[] DoubleChance = { 0f, 0.10f, 0.20f };
        public static readonly float[] FailChance = { 0.15f, 0.12f, 0.10f };

        // ---------- timing ----------
        public const float WindUpMin = 3.5f, WindUpMax = 5f;               // the soldier holds the burning flare this long
        public const float StoppedHold = 25f;                              // no new flare attempt after a stopped one
        public const float FlareCooldown = 120f;                           // native SpecOpsMode.flareCooldown
        public const float AnswerDelay = 3f;                               // native AttractPatrol waits 3 s too
        public const float UnansweredAfter = 20f;
        public const float ContactBeforeCall = 10f;                        // native prepareFireFlareAction
        public const float FirstMinute = 60f;                              // no patrol-fired flare in the first minute

        // ---------- paratroopers ----------
        public const float DropHeight = 100f;                              // native AIRDROP_SPAWN_ACTOR_SPAWN_HEIGHT
        public const float DropSpread = 40f;                               // native AIRDROP_SPAWN_ACTOR_SPAWN_RANGE
        public const float JumpAfter = 10f;                                // native: 8.5 + 1.5 s after the plane appears
        public const float KnockForce = 130f;                              // native push out of the plane
        public const float ForceChuteAfter = 3f;                           // safety: chute opens at the latest this long after the jump
        public const float DropMin = 45f, DropMax = 100f;                  // landing ring around the last seen position
        public const float DropGapMax = 8f, DropRoofMax = 4f, DropRiseMax = 12f;
        public const float InsertionClear = 150f;

        // ---------- vehicle and air ----------
        public const float VehicleMin = 200f, VehicleMaxDist = 700f, VehicleIdeal = 320f;
        public static readonly float[] ApcChance = { 0f, 0.35f, 0.60f };
        public const float AirDistance = 1000f, AirStation = 90f, AirOnStation = 250f, AirMaxTransit = 90f;
        public const float Refresh = 10f, Lose = 150f;

        static int D(int density) { return Math.Max(0, Math.Min(2, density)); }
        public static int Of(int[] t, int density) { return t[D(density)]; }
        public static float Of(float[] t, int density) { return t[D(density)]; }

        public static int KindMax(string kind, int density)
        {
            return kind == Paras ? Of(ParaMax, density) : kind == Vehicle ? Of(VehicleMax, density) : kind == Air ? Of(AirMax, density) : int.MaxValue;
        }
        public static int Bots(string kind, int density) { return kind == Paras ? Of(ParaBots, density) : kind == Vehicle ? VehicleCrew : kind == Air ? AirCrew : 0; }
        public static int Budget(int density, int extraCalls) { return Of(ActorBudget, density) + Math.Max(0, extraCalls) * ExtraCallBudget; }

        public static float BaseWeight(string kind, int density)
        {
            return kind == Patrols ? Of(WPatrols, density) : kind == Paras ? Of(WParas, density) : kind == Vehicle ? Of(WVehicle, density) : kind == Air ? Of(WAir, density) : 0f;
        }

        // Rules that need no world facts (null = allowed). Extra calls raise the mission limit and each kind's limit, but
        // never unlock a kind this density doesn't have.
        public static string Problem(string kind, int density, bool on, int usedOfKind, int callsUp, int extraCalls, bool exfilCalled)
        {
            int extra = Math.Max(0, extraCalls);
            if (!on) return "off in Advanced";
            if (KindMax(kind, density) == 0) return "Standard or Heavy only";
            if (exfilCalled) return "exfil called";
            if (callsUp >= Of(CallMax, density) + extra) return "limit " + (Of(CallMax, density) + extra) + " calls reached";
            if (usedOfKind >= KindMax(kind, density) + extra) return "limit " + (KindMax(kind, density) + extra) + " reached";
            return null;
        }

        static string Roll(IList<string> kinds, int density, Func<string, float> weight, string last, Random rng)
        {
            var w = kinds.Select(k =>
            {
                float m = 1f;
                if (weight != null) { m = weight(k); if (float.IsNaN(m) || m < 0f) m = 0f; }
                return BaseWeight(k, density) * m * (k == last && k != Patrols ? RepeatFactor : 1f);
            }).ToList();
            float total = w.Sum();
            if (total <= 0f) return null;
            float r = (float)rng.NextDouble() * total;
            for (int i = 0; i < kinds.Count; i++) { if (w[i] <= 0f) continue; r -= w[i]; if (r <= 0f) return kinds[i]; }
            for (int i = kinds.Count - 1; i >= 0; i--) if (w[i] > 0f) return kinds[i];
            return null;
        }

        // What this flare calls. `eligible` = the special kinds that could really be created now. allowPatrols: native
        // flares (scenario squads, observers) may be plain red; patrols only ever call special support. A native flare
        // always gives something (red when nothing else fits); null = don't fire (patrols only).
        // slotsLeft = special calls left this mission: a double special needs two.
        public static So06Call Pick(IList<string> eligible, bool allowPatrols, int density, Func<string, float> weight, string last, int slotsLeft, Random rng)
        {
            var kinds = new List<string>();
            if (allowPatrols) kinds.Add(Patrols);
            if (slotsLeft > 0) kinds.AddRange(eligible.Where(k => Specials.Contains(k)));
            var first = kinds.Count > 0 ? Roll(kinds, density, weight, last, rng) : null;
            if (first == null) { if (!allowPatrols) return null; first = Patrols; }
            var c = new So06Call();
            c.Kinds.Add(first);
            if (first == Patrols) return c;
            if (rng.NextDouble() < Of(DoubleChance, density))
            {
                var rest = kinds.Where(k => k != first && (k == Patrols || slotsLeft > 1)).ToList();
                var second = rest.Count > 0 ? Roll(rest, density, weight, last, rng) : null;
                if (second != null) { c.Kinds.Add(second); return c; }
            }
            c.Fails = rng.NextDouble() < Of(FailChance, density);
            return c;
        }

        public static float WindUp(Random rng) { return WindUpMin + (float)rng.NextDouble() * (WindUpMax - WindUpMin); }
        public static float Cooldown(float scale) { return FlareCooldown * (float.IsNaN(scale) ? 1f : Math.Max(0.25f, Math.Min(2f, scale))); }

        public static float Ground(float[] a, float[] b) { float dx = a[0] - b[0], dz = a[2] - b[2]; return (float)Math.Sqrt(dx * dx + dz * dz); }

        // Landing point candidates in the ring around the last seen position.
        public static float[] DropCandidate(float[] aim, Random rng)
        {
            double a = rng.NextDouble() * Math.PI * 2;
            float r = DropMin + (float)rng.NextDouble() * (DropMax - DropMin);
            return new[] { aim[0] + (float)Math.Cos(a) * r, aim[1], aim[2] + (float)Math.Sin(a) * r };
        }

        // Landing point rules (null = OK). gap < 0 = no walkable ground known. roof = something above the point. rise =
        // how far the highest ground under the jump line stands above the point (the chutes need room to open).
        public static string DropProblem(float gap, bool water, float roof, float rise, float toAim, float toInsertion, float sincePlay)
        {
            if (gap < 0f || gap > DropGapMax) return "no walkable ground";
            if (water) return "water";
            if (roof > DropRoofMax) return "under a roof";
            if (rise > DropRiseMax) return "high ground under the jump line";
            if (toAim < DropMin * 0.6f) return "too close to the player";
            if (sincePlay < FirstMinute && toInsertion < InsertionClear) return "first minute near insertion";
            return null;
        }

        // Index of the best vehicle start: inside the band, closest to the ideal distance. -1 = none.
        public static int VehicleStart(IList<float> distances, IList<bool> blocked)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < distances.Count; i++)
            {
                if (blocked[i] || distances[i] < VehicleMin || distances[i] > VehicleMaxDist) continue;
                float d = Math.Abs(distances[i] - VehicleIdeal);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        // ---------- radio ----------
        public const string WindUpLine = "He's lighting a flare! Drop him before he fires it!";
        public const string StoppedLine = "Good kill. That flare never went up.";
        public const string UnansweredLine = "Nobody's answering that flare. You got lucky.";
        public static string Line(string kind, bool first)
        {
            switch (kind)
            {
                case Paras: return first ? "Green flare! That's paratroopers. Watch the sky for a plane." : "Green flare! More paratroopers on the way.";
                case Vehicle: return first ? "Yellow flare! That means enemy armor and vehicles are coming your way." : "Yellow flare! Another vehicle is coming.";
                case Air: return first ? "Purple flare! They're calling an attack helicopter. Find cover." : "Purple flare! Another attack helicopter inbound.";
                default: return null;                       // red: the game's own patrol lines
            }
        }
    }
}
