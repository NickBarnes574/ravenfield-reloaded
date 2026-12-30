// Drone jammers in Spec Ops (Nick, 30 Dec: "that way drones can't always be a hammer to everything that looks like a nail").
// The pure part: numbers, which objectives are covered, the lost link, texts (no Unity; tests/JammerTests.cs).
// Runtime: DroneJammers.cs, the demolition soldier's charges: Demolition.cs.
//
// Rules:
//   - A jammer stands beside an objective and takes your drones' signal around it. Static warns you at the edge; inside, the
//     drone has no link and flies back out. The enemy's own drones are not affected.
//   - Below Brutal at least one objective stays open to drones, so an operator is never a wasted place.
//   - C4 is the quick way: 2.5 s, then a fuse. Without it: cut the cables by hand (slow, but quiet), or rockets and strikes.
//     Rifles do nothing, and drones can't get there.
// Every number is PROVISIONAL.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal enum JammerEnd { Standing, Destroyed, Cut }

    internal static class JammerModel
    {
        public static readonly int[] Count = { 1, 2, 3 };              // Relaxed, Standard, Brutal; without Enhanced: 1
        public const float ReachMin = 90f, ReachMax = 160f, ReachShare = 0.3f;   // of the way from the insertion to that objective
        public const float Edge = 1.35f;                               // static from here on in

        public const float Near = 14f, Far = 38f, Ring = 2f, Room = 1.4f, Slope = 1f, RoofMax = 2f, GapMax = 2f;   // beside its objective

        public const float Health = 900f, HeavyShare = 0.5f, TankShare = 1f;     // the radar is twice as easy for rockets
        public const float CutSeconds = 12f;                           // by hand, no noise
        public const float C4Seconds = 2.5f, FuseSeconds = 12f;
        public const float BlastScale = 2.2f;

        public static int Wanted(int density) { return Count[Math.Max(0, Math.Min(Count.Length - 1, density))]; }
        public static float Reach(float fromInsertion) { return Math.Max(ReachMin, Math.Min(ReachMax, fromInsertion * ReachShare)); }

        // The jammer in the drone's own signal units (So05DroneModel.Signal): 0 = not felt, SignalLost and more = no link.
        public static float Units(float flat, float reach)
        {
            float edge = reach * Edge;
            if (flat >= edge) return 0f;
            if (flat <= reach) return So05DroneModel.SignalLost;
            return So05DroneModel.SignalFull + (So05DroneModel.SignalLost - So05DroneModel.SignalFull) * (edge - flat) / (edge - reach);
        }

        // Which objectives get one. at = their places (x, z), reach = of a jammer there. keepOpen: at least this many stay outside every circle.
        public static List<int> Choose(IList<float[]> at, IList<float> reach, int wanted, int keepOpen, Random rng)
        {
            var got = new List<int>();
            foreach (int i in Enumerable.Range(0, at.Count).OrderBy(x => rng.Next()).ToList())
            {
                if (got.Count >= wanted) break;
                if (got.Any(g => Flat(at[g], at[i]) < reach[g])) continue;             // covered already
                var with = got.Concat(new[] { i }).ToList();
                int open = Enumerable.Range(0, at.Count).Count(o => with.All(g => Flat(at[g], at[o]) > reach[g] + Far));
                if (open >= keepOpen) got = with;
            }
            return got;
        }
        static float Flat(float[] a, float[] b) { double x = a[0] - b[0], z = a[1] - b[1]; return (float)Math.Sqrt(x * x + z * z); }
        public static int KeepOpen(int density) { return density >= 2 ? 0 : 1; }

        // Why it can't stand there, null = good.
        public static string SpotProblem(float gap, bool water, float roof, float slope, bool clear)
        {
            if (gap < 0f || gap > GapMax) return "no walkable ground";
            if (water) return "water";
            if (roof > RoofMax) return "under a roof";
            if (slope > Slope) return "not flat";
            return clear ? null : "no room";
        }

        // ---------- words ----------
        static string N(float f) { return Math.Ceiling(f).ToString("0", CultureInfo.InvariantCulture); }
        public static string Text(JammerEnd s, float fuse, string place)
        {
            if (s == JammerEnd.Destroyed) return "Optional: Drone jammer at " + place + " destroyed";
            if (s == JammerEnd.Cut) return "Optional: Drone jammer at " + place + " is off";
            return fuse >= 0f ? "Optional: Get away from the jammer, " + N(fuse) + " s" : "Optional: Destroy the drone jammer at " + place;
        }
        public static string List(IList<string> places)
        {
            return places.Count == 0 ? "" : places.Count == 1 ? places[0] : string.Join(", ", places.Take(places.Count - 1).ToArray()) + " and " + places[places.Count - 1];
        }
        // Squad screen, before you choose who comes.
        public static string Brief(IList<string> places) { return places.Count == 0 ? "" : (places.Count == 1 ? "Drone jammer at " : "Drone jammers at ") + List(places); }
        public static string Radio(IList<string> places, bool c4)
        {
            return "They are jamming our drones around " + List(places) + ". " + (c4 ? "Get our C4 to the jammer, or keep the drones out of there." : "Knock the jammer out, or keep the drones out of there.");
        }
        public static string Prompt(bool c4, int left) { return c4 ? "Plant C4, " + left + " left" : "Cut the jammer's cables"; }
        public static string Holding(bool c4) { return c4 ? "Planting C4" : "Cutting the cables"; }
    }

    // The demolition soldier (SquadJob.Demolition): his charges are equipment, whoever has them can plant them.
    internal static class DemolitionModel
    {
        public const int Charges = 4;              // per mission, nothing refills them
        public const float HandReach = 40f;        // you plant one yourself while he is this close (as the mortar)
        public const float SendRange = 120f, SendSeconds = 90f;
        public const float WorkReach = 2.6f, WorkSeconds = 4f, Clear = 16f;     // he runs this far before he follows orders again

        // Why nobody can plant a charge now, null = go ahead. block = no such soldier, or his kit lies on the ground.
        public static string Problem(string block, bool holder, bool you, float distance, int left)
        {
            if (block != null) return block;
            if (!holder) return "Nobody has the C4";
            if (left <= 0) return "No C4 left";
            return !you && distance > HandReach ? "Your demolition soldier is too far away" : null;
        }
        public static string Sending(string block, bool holder, bool you, bool busy, bool seated, int left, float distance)
        {
            var why = Problem(block, holder, true, 0f, left);
            if (why != null) return why;
            return you ? "You have the C4: hold Use at it" : busy ? "busy" : seated ? "in a vehicle" : distance > SendRange ? "too far away" : null;
        }
    }
}
