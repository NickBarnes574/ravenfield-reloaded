// IM-01 Battlefield Immersion probes: pure rules (no Unity, unit tested in tests/ImProbeTests.cs).
// The runtime (ImProbe.cs, developer builds only) measures and feeds plain numbers in here; this file turns them into
// verdicts against the pass marks of docs/so-immersion/SO-IMMERSION_FEASIBILITY.md section 11.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    // Time spent in one system, per frame.
    internal class ImCost
    {
        public readonly string Name;
        double frameMs, sumMs; float maxMs; int frames; long calls;
        public ImCost(string name) { Name = name; }
        public void Add(double ms) { frameMs += ms; calls++; }
        // Once per frame, after everything ran.
        public void EndFrame() { sumMs += frameMs; if (frameMs > maxMs) maxMs = (float)frameMs; frameMs = 0; frames++; }
        public void Clear() { frameMs = 0; sumMs = 0; maxMs = 0f; frames = 0; calls = 0; }
        public float AvgMs { get { return frames == 0 ? 0f : (float)(sumMs / frames); } }
        public float MaxMs { get { return maxMs; } }
        public float CallsPerFrame { get { return frames == 0 ? 0f : (float)calls / frames; } }
    }

    internal class ImGunRun
    {
        public string Flag = "", Gun = "";
        public bool Walked;            // got into the gun on foot
        public float WalkSeconds, Closest = -1f;
        public bool Placed;            // could be put straight into the seat
        public bool Stayed, Alerted;   // over the watch time in the seat
        public bool GotOut;
        public bool Interrupted;       // died or the gun was destroyed: says nothing about manning
    }

    // P6: one boat run to a shore.
    internal class ImShoreRun
    {
        public string Where = "", Boat = ""; public int People, Ashore;
        public bool Reached, Lost; public float Stopped = -1f, Seconds;       // metres from the shore point where it stopped
    }

    internal class ImWithdrawRun
    {
        public float WorstCreateMs, WorstRemoveMs;
        public bool Reused;            // soldiers came from the game's own pool of dead ones
        public int KillsBefore, KillsAfter, ObjectivesBefore, ObjectivesAfter, AlertBefore, AlertAfter, LivingBefore, LivingAfter;
    }

    internal struct ImFlightSample { public float T, Flat, Height, Speed, VSpeed; }   // from the landing point

    internal class ImFlight
    {
        public string Heli = "", Where = "";
        public bool Custom, Approach, Landing, NativeLanded, Lost, Flipped, Water;
        public float Closest = float.MaxValue, Seconds;
        public readonly List<ImFlightSample> Samples = new List<ImFlightSample>();
    }

    internal static class ImProbeModel
    {
        public const int MaxGuns = 30, GunsAtOnce = 6;
        public const float WalkSeconds = 45f, WatchSeconds = 20f, ExitSeconds = 5f;
        public const float GunPass = 0.8f;
        public const int WithdrawRounds = 6, WithdrawSquad = 4;
        public const float FramePassMs = 8f;
        public const int FlightsPerHeli = 10, FlightsAtOnce = 3, MaxCustomHelis = 2;
        public const float FlightTimeout = 150f, LandingTimeout = 60f;   // the second one counts from the landing order
        public const float LandingMinutes = 20f;                         // no new flights after this (maps with one landing zone)
        public const float HoldRadius = 5.1f;   // native: the final descent only starts within about 5 m, momentum included
        public const float LandingPass = 0.9f;
        public const float SettledSeconds = 5f;

        // Takes guns flag by flag, so a map with one big base still tests every flag. counts = guns per flag.
        public static List<KeyValuePair<int, int>> PickGuns(IList<int> counts, int max)
        {
            var l = new List<KeyValuePair<int, int>>();
            for (int i = 0; l.Count < max && counts.Any(c => c > i); i++)
                for (int f = 0; f < counts.Count && l.Count < max; f++)
                    if (counts[f] > i) l.Add(new KeyValuePair<int, int>(f, i));
            return l;
        }

        public static string GunVerdict(ImGunRun r)
        {
            if (r.Interrupted) return "interrupted";
            if (!r.Placed) return "can't be used";
            if (r.Alerted) return "alerted while seated";
            if (!r.Stayed) return "left the gun by himself";
            if (!r.GotOut) return "couldn't get out";
            return r.Walked ? "OK on foot" : "OK only when placed";
        }

        public static string GunSummary(IList<ImGunRun> runs)
        {
            var valid = runs.Where(r => !r.Interrupted).ToList();
            if (valid.Count == 0) return "P1 guns: NO DATA";
            int foot = valid.Count(r => GunVerdict(r) == "OK on foot"), placed = valid.Count(r => GunVerdict(r) == "OK only when placed");
            float footShare = (float)foot / valid.Count, allShare = (float)(foot + placed) / valid.Count;
            return "P1 guns: " + (footShare >= GunPass ? "PASS on foot" : allShare >= GunPass ? "PASS only when placed in the seat" : "FAIL")
                + ", " + valid.Count + " tested, " + foot + " on foot, " + placed + " only when placed, " + (valid.Count - foot - placed) + " failed, " + (runs.Count - valid.Count) + " interrupted";
        }

        // What removing an unseen squad changed that it must not change. Alerts are reported apart: other soldiers move too.
        public static string WithdrawProblem(ImWithdrawRun r)
        {
            var l = new List<string>();
            if (r.KillsAfter != r.KillsBefore) l.Add("kill count " + r.KillsBefore + " to " + r.KillsAfter);
            if (r.ObjectivesAfter != r.ObjectivesBefore) l.Add("finished objectives " + r.ObjectivesBefore + " to " + r.ObjectivesAfter);
            if (r.AlertAfter > r.AlertBefore) l.Add("alert squads " + r.AlertBefore + " to " + r.AlertAfter);
            if (r.WorstCreateMs > FramePassMs) l.Add("creating one soldier took " + Ms(r.WorstCreateMs));
            if (r.WorstRemoveMs > FramePassMs) l.Add("removing one soldier took " + Ms(r.WorstRemoveMs));
            return l.Count == 0 ? null : string.Join(", ", l.ToArray());
        }

        public static string WithdrawSummary(IList<ImWithdrawRun> runs)
        {
            if (runs.Count == 0) return "P2 withdrawal: NO DATA";
            int bad = runs.Count(r => WithdrawProblem(r) != null);
            Func<bool, string> worst = reused => { var x = runs.Where(r => r.Reused == reused).ToList(); return x.Count == 0 ? "none" : Ms(x.Max(r => r.WorstCreateMs)); };
            return "P2 withdrawal: " + (bad == 0 ? "PASS" : "FAIL") + ", " + runs.Count + " rounds, " + bad + " with a problem; worst single soldier: new " + worst(false)
                + ", reused " + worst(true) + ", removed " + Ms(runs.Max(r => r.WorstRemoveMs));
        }

        // Low and still for SettledSeconds: on the ground, whatever the game reports.
        public static bool Settled(IList<ImFlightSample> s)
        {
            if (s.Count == 0) return false;
            float end = s[s.Count - 1].T, from = end - SettledSeconds;
            if (s[0].T > from) return false;
            var tail = s.Where(x => x.T >= from).ToList();
            return tail.All(x => x.Speed < 0.5f) && tail.Max(x => x.Height) - tail.Min(x => x.Height) < 0.3f && tail[tail.Count - 1].Height < 6f;
        }

        public static string FlightVerdict(ImFlight f)
        {
            if (f.Lost) return "helicopter lost";
            string fixedNote = f.Flipped ? " (flipped on the way)" : f.Water ? " (touched water on the way)" : "";
            if (f.NativeLanded) return "landed" + fixedNote;
            if (f.Landing && Settled(f.Samples)) return "on the ground, but the game never reported it" + fixedNote;
            if (!f.Landing) return "never reached the landing stage, closest " + f.Closest.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m" + fixedNote;
            float end = f.Samples.Count == 0 ? 0f : f.Samples[f.Samples.Count - 1].T;
            var tail = f.Samples.Where(x => x.T >= end - 20f).ToList();
            if (tail.Count == 0) return "no samples" + fixedNote;
            float outside = (float)tail.Count(x => x.Flat > HoldRadius) / tail.Count;
            if (outside > 0.5f) return "drifts around the spot, never holds it" + fixedNote;
            return "holds the spot but doesn't come down" + fixedNote;
        }

        public static bool FlightOk(ImFlight f) { return !f.Lost && !f.Flipped && !f.Water && (f.NativeLanded || (f.Landing && Settled(f.Samples))); }

        public const int ShoreRuns = 5, ShorePeople = 4;
        public const float ShoreTimeout = 70f, WalkTimeout = 25f, ShoreReach = 25f, ShoreGap = 20f, ShoreStep = 3f, AshoreWithin = 20f;
        public static bool ShoreOk(ImShoreRun r) { return !r.Lost && r.Reached && r.People > 0 && r.Ashore == r.People; }
        public static string ShoreSummary(IList<ImShoreRun> all, int shores)
        {
            if (shores == 0) return "P6 shores: this map has none a boat can reach";
            if (all.Count == 0) return "P6 shores: NO DATA";
            int ok = all.Count(ShoreOk);
            return "P6 shores: " + ok + " of " + all.Count + " runs put everybody ashore" + (all.Count < ShoreRuns ? " (fewer than " + ShoreRuns + " runs)" : ok * 10 >= all.Count * 9 ? ": PASS on this map" : ": FAIL on this map");
        }

        public static List<string> FlightSummary(IList<ImFlight> all)
        {
            var l = new List<string>();
            if (all.Count == 0) { l.Add("P3 landings: NO DATA"); return l; }
            foreach (var g in all.GroupBy(f => f.Heli + (f.Custom ? "" : " (built in)")))
            {
                int ok = g.Count(FlightOk), n = g.Count();
                var why = g.GroupBy(f => Reason(FlightVerdict(f))).OrderByDescending(x => x.Count()).Select(x => x.Count() + "x " + x.Key).ToArray();
                l.Add("P3 landings, " + g.Key + ": " + (n < FlightsPerHeli ? "TOO FEW, " : (float)ok / n >= LandingPass ? "PASS, " : "FAIL, ")
                    + ok + " of " + n + " landed; " + string.Join("; ", why));
            }
            return l;
        }

        static string Reason(string verdict) { int i = verdict.IndexOf(", closest", StringComparison.Ordinal); return i < 0 ? verdict : verdict.Substring(0, i); }

        // Helicopters in turn, so a run stopped early still compares them.
        public static List<int> FlightOrder(int helis, int each)
        {
            var l = new List<int>();
            for (int i = 0; i < each; i++) for (int h = 0; h < helis; h++) l.Add(h);
            return l;
        }

        public static string Ms(float v) { return v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms"; }
    }
}
