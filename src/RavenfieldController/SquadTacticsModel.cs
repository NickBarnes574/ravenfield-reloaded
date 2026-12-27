// Spec Ops orders for single soldiers (Nick 26 Dec), the pure rules: who takes overwatch, where the squad stands when it
// surrounds something and how it walks around it, what the soldier orders wheel says. Runtime in SquadTactics.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum PostKind { Hold, Overwatch, Surround, FallBack, Suppress, Cover, Bound }

    // One squadmate's place around the target: bearings in degrees relative to the side you are on (0 = you, 180 = far side).
    internal struct RingSlot { public int Mate; public float Bearing; public List<float> Via; }

    internal static class SquadTacticsModel
    {
        public const float Arrive = 1.3f, LegArrive = 4f, Displaced = 4f;
        public const float GotoEvery = 1.5f, StuckSeconds = 15f, StuckAccept = 8f;
        public const float HoldCover = 3f, RingCover = 7f;            // how far cover may be from where you pointed
        public const float RejoinRange = 4f;                          // pointing this close to his post = come back
        public const float MinRadius = 12f, DefaultRadius = 25f, MaxRadius = 80f;
        public const float WideArc = 1.3f, ArcStep = 45f;             // walking around: this much further out, a corner every so often
        public const float SeenByUnalerted = 15f;                     // an unalerted enemy this close does notice a posted soldier
        public const float ReportRange = 300f, ReportArc = 40f, ReportSeconds = 6f, ReportEvery = 0.8f, CallEvery = 25f;
        public const float SuppressSeconds = 20f, BurstCycle = 2f, BurstOn = 1.3f, SuppressSpread = 1.6f, SuppressClose = 20f;
        public const float SplitCover = 10f, SplitPatience = 60f;     // covering half: cover this near; the other half gets this long
        public const float VolleySeconds = 5f, MarkRange = 200f;
        public const float MarksmanFirst = 250f;                      // overwatch is his job
        public const int MaxListed = 10;                               // soldiers per wheel page

        // ---------- surround ----------
        public static float Wrap(float deg) { deg %= 360f; if (deg > 180f) deg -= 360f; if (deg <= -180f) deg += 360f; return deg; }

        public static float Radius(float r) { return r <= 0f || float.IsNaN(r) ? DefaultRadius : Math.Max(MinRadius, Math.Min(MaxRadius, r)); }

        // You hold your own side, the squad shares the rest evenly. Order is kept, so nobody crosses anybody, and nobody
        // walks through the target: the way goes around on his own side.
        public static List<RingSlot> Ring(IList<float> bearings, float yours)
        {
            int n = bearings.Count;
            var mates = Enumerable.Range(0, n).OrderBy(i => Wrap(bearings[i] - yours)).ToList();
            var slots = Enumerable.Range(1, n).Select(k => Wrap(k * 360f / (n + 1))).OrderBy(x => x).ToList();
            var r = new List<RingSlot>();
            for (int i = 0; i < n; i++)
                r.Add(new RingSlot { Mate = mates[i], Bearing = Wrap(slots[i] + yours), Via = Way(Wrap(bearings[mates[i]] - yours), slots[i]).Select(x => Wrap(x + yours)).ToList() });
            return r;
        }

        // Corners between two bearings, both relative to your side; never past 180.
        static List<float> Way(float from, float to)
        {
            var l = new List<float>();
            float d = to - from; int steps = (int)(Math.Abs(d) / ArcStep);
            for (int i = 1; i <= steps; i++) { float x = from + Math.Sign(d) * ArcStep * i; if (Math.Abs(to - x) > 10f) l.Add(x); }
            return l;
        }

        // ---------- overwatch ----------
        // Who covers: the longest reach first, then whoever is near. Someone already holding a post only if he shoots much further.
        public static float Shooter(float range, float walk, bool posted, bool specialist)
        {
            return Math.Min(range, 400f) - walk * 0.5f - (posted ? 80f : 0f) - (specialist ? 30f : 0f);
        }

        // A spot with a view of the target. rise = above the target, best = the range the weapon likes.
        public static float Spot(float rise, float walk, float toTarget, float range, bool cover)
        {
            float far = Math.Min(Math.Max(range, 40f), 180f);
            if (toTarget < 20f || toTarget > far * 1.2f) return float.NegativeInfinity;
            return Math.Max(-10f, Math.Min(rise, 20f)) * 2.5f - walk * 0.4f + (cover ? 12f : 0f) - Math.Max(0f, 45f - toTarget) * 0.5f;
        }

        // ---------- on my shot ----------
        // An enemy per soldier (-1 = none): everybody a different one, nearest pairs first; the rest double up on their nearest.
        // d[mate][enemy] in metres, infinity = he can't see or can't hurt that one.
        public static int[] Marks(float[][] d)
        {
            int n = d.Length;
            var r = Enumerable.Repeat(-1, n).ToArray();
            var taken = new HashSet<int>();
            while (true)
            {
                int bm = -1, be = -1; float best = float.PositiveInfinity;
                for (int m = 0; m < n; m++)
                    if (r[m] < 0) for (int e = 0; e < d[m].Length; e++) if (!taken.Contains(e) && d[m][e] < best) { best = d[m][e]; bm = m; be = e; }
                if (bm < 0) break;
                r[bm] = be; taken.Add(be);
            }
            for (int m = 0; m < n; m++)
                if (r[m] < 0) { float best = float.PositiveInfinity; for (int e = 0; e < d[m].Length; e++) if (d[m][e] < best) { best = d[m][e]; r[m] = e; } }
            return r;
        }

        // ---------- places side by side ----------
        // Offset along the line for the i-th soldier: 0, 4, -4, 8, -8 ... metres.
        public static float Side(int i) { return (i + 1) / 2 * 4f * (i % 2 == 1 ? 1f : -1f); }

        // Who covers first when the squad splits: the gunner and the marksman, then the odd ones out. The bigger half covers.
        public static bool[] Covers(IList<bool> heavy)
        {
            int left = (heavy.Count + 1) / 2;
            var r = new bool[heavy.Count];
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < r.Length && left > 0; i++) if (!r[i] && (pass == 1 || heavy[i])) { r[i] = true; left--; }
            return r;
        }

        public static bool Burst(float since) { return since >= 0f && since % BurstCycle < BurstOn; }

        // ---------- moving ----------
        public static bool Seen(float nearestEnemy) { return nearestEnemy < SeenByUnalerted; }

        // Orders to the whole squad: following or boarding calls everybody back. A move leaves the posted ones where they
        // are, unless nobody would be left to move.
        public static bool CallsBack(OrderKind order, int posted, int mates)
        {
            if (posted == 0) return false;
            return order == OrderKind.Follow || order == OrderKind.Board || order != OrderKind.None && posted >= mates;
        }

        // ---------- words ----------
        public static string State(PostKind? kind, bool inPlace, float metres)
        {
            if (!kind.HasValue) return "with the squad";
            if (!inPlace) return "on the way";
            return (kind == PostKind.Overwatch ? "on overwatch" : kind == PostKind.Surround ? "in the ring" : kind == PostKind.Suppress ? "suppressing" : kind == PostKind.Cover ? "covering" : "holding") + "  ·  " + Math.Round(metres) + " m";
        }

        public static string QuietToast(int quiet, int mates)
        {
            if (quiet >= mates) return "Squad: silenced weapons only";
            if (quiet == 0) return "Squad: silenced only, but nobody carries one. They hold fire";
            return "Squad: silenced only. " + (mates - quiet) + " without one " + (mates - quiet == 1 ? "holds" : "hold") + " fire";
        }

        public static string QuietSub(bool on, int quiet, int mates) { return on ? quiet + " of " + mates + " can fire" : quiet + " of " + mates + " have one"; }

        // Squad panel title.
        public static string PanelState(int posted, int inPlace, int mates)
        {
            if (posted == 0 || mates == 0) return null;
            if (posted < mates) return posted + " POSTED";
            return inPlace >= posted ? "IN POSITION" : "MOVING";
        }

        public static int Pages(int mates) { return Math.Max(1, (mates + MaxListed - 1) / MaxListed); }
    }
}
