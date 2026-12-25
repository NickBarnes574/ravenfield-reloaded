// PERF-0 (M04 loading performance): the pure half of PerfTrace. Stages, timed probes, frame samples, stall
// attribution and summaries. No Unity calls: times come in as milliseconds from the adapter (PerfTrace.cs).
//
// Words used here:
//   stage  = a named span the player would recognise ("ContentLoad", "LevelLoad", "StartGame"). Several can be open.
//   probe  = one timed call of a named game or mod method. Nested probes are kept, but only the outermost one
//            counts toward a frame's main-thread work so nothing is counted twice.
//   stall  = a frame longer than StallMs. It is charged to the stages open during it and to the probes that ran in it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RavenfieldController
{
    internal class PerfStat
    {
        public string Name;
        public int Count;
        public double TotalMs, MaxMs;
        public void Add(double ms) { Count++; TotalMs += ms; if (ms > MaxMs) MaxMs = ms; }
    }

    // Per-stage numbers: wall time, frames, how much of it was probed main-thread work, and the probes inside it.
    internal class PerfStageStat
    {
        public string Name;
        public double StartMs = -1, WallMs;
        public int Runs, Frames, Over50, Over100, Over250, Over1000;
        public double LongestFrameMs, ProbedMs;
        public readonly Dictionary<string, PerfStat> Probes = new Dictionary<string, PerfStat>();
    }

    internal class PerfStall
    {
        public double AtMs, FrameMs, ProbedMs;
        public string Stages = "";
        public List<KeyValuePair<string, double>> Probes = new List<KeyValuePair<string, double>>();
        public int Gc0, Gc1, Gc2;
    }

    internal class PerfModel
    {
        public double StallMs = 50;
        public const int Histogram = 2001;   // 0..2000 ms in 1 ms buckets, the last one is "2000 ms or more"
        public const int RecentFrames = 240;

        readonly Dictionary<string, PerfStageStat> stages = new Dictionary<string, PerfStageStat>();
        readonly List<string> stageOrder = new List<string>();
        readonly List<string> open = new List<string>();
        readonly List<string> frameStages = new List<string>();   // stages open at any point in the current frame
        readonly Dictionary<string, PerfStat> probes = new Dictionary<string, PerfStat>();
        readonly List<string> probeOrder = new List<string>();
        readonly List<KeyValuePair<string, double>> probeStack = new List<KeyValuePair<string, double>>();   // name, start ms
        readonly Dictionary<string, double> frameProbes = new Dictionary<string, double>();
        double frameProbedMs;
        readonly int[] hist = new int[Histogram];
        public readonly float[] Recent = new float[RecentFrames];
        public int RecentHead;   // next slot to write; oldest frame is at RecentHead
        public int Frames, Over50, Over100, Over250, Over1000;
        public double LongestFrameMs, TotalProbedMs, TotalFrameMs;
        public readonly List<PerfStall> Stalls = new List<PerfStall>();
        public const int MaxStalls = 500;
        readonly List<string> lines = new List<string>();

        public IList<string> OpenStages => open;
        public IEnumerable<PerfStageStat> Stages { get { foreach (var n in stageOrder) yield return stages[n]; } }
        public IEnumerable<PerfStat> Probes { get { foreach (var n in probeOrder) yield return probes[n]; } }
        public PerfStageStat Stage(string name) { PerfStageStat s; return stages.TryGetValue(name, out s) ? s : null; }
        public PerfStat Probe(string name) { PerfStat s; return probes.TryGetValue(name, out s) ? s : null; }
        public int ProbeDepth => probeStack.Count;
        // The timed methods running right now, outermost first.
        public string OpenProbes()
        {
            var n = new List<string>();
            foreach (var p in probeStack) n.Add(p.Key);
            return n.Count > 0 ? string.Join(" > ", n.ToArray()) : "nothing timed";
        }

        // Lines for the log file since the last call.
        public List<string> Drain() { var l = new List<string>(lines); lines.Clear(); return l; }

        public static string Ms(double ms) { return ms.ToString(ms >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture); }
        public static string Sec(double ms) { return (ms / 1000.0).ToString("0.000", CultureInfo.InvariantCulture); }

        public void BeginStage(string name, double now, string detail = null)
        {
            if (string.IsNullOrEmpty(name)) return;
            PerfStageStat s;
            if (!stages.TryGetValue(name, out s)) { s = new PerfStageStat { Name = name }; stages[name] = s; stageOrder.Add(name); }
            if (open.Contains(name)) EndStage(name, now, "restarted");
            s.StartMs = now; s.Runs++;
            open.Add(name);
            if (!frameStages.Contains(name)) frameStages.Add(name);
            lines.Add(Sec(now) + " stage+ " + name + (string.IsNullOrEmpty(detail) ? "" : "  " + detail));
        }

        // Returns the stage's wall time in ms, or -1 when it was not open.
        public double EndStage(string name, double now, string detail = null)
        {
            PerfStageStat s;
            if (!open.Contains(name) || !stages.TryGetValue(name, out s)) return -1;
            open.Remove(name);
            double wall = Math.Max(0, now - s.StartMs);
            s.WallMs += wall; s.StartMs = -1;
            lines.Add(Sec(now) + " stage- " + name + " " + Ms(wall) + " ms" + (string.IsNullOrEmpty(detail) ? "" : "  " + detail));
            return wall;
        }

        public bool IsOpen(string stage) { return open.Contains(stage); }

        public void BeginProbe(string name, double now) { probeStack.Add(new KeyValuePair<string, double>(name, now)); }

        // Ends the innermost probe with this name (probes left open by an exception further in are closed with it).
        public double EndProbe(string name, double now, string detail = null)
        {
            int i = probeStack.Count - 1;
            while (i >= 0 && probeStack[i].Key != name) i--;
            if (i < 0) return -1;
            double ms = Math.Max(0, now - probeStack[i].Value);
            probeStack.RemoveRange(i, probeStack.Count - i);
            PerfStat p;
            if (!probes.TryGetValue(name, out p)) { p = new PerfStat { Name = name }; probes[name] = p; probeOrder.Add(name); }
            p.Add(ms);
            double f; frameProbes.TryGetValue(name, out f); frameProbes[name] = f + ms;
            bool outer = i == 0;
            if (outer) { frameProbedMs += ms; TotalProbedMs += ms; }
            foreach (var st in open)
            {
                var s = stages[st];
                if (outer) s.ProbedMs += ms;
                PerfStat sp;
                if (!s.Probes.TryGetValue(name, out sp)) { sp = new PerfStat { Name = name }; s.Probes[name] = sp; }
                sp.Add(ms);
            }
            // Log the call itself when it matters: 5 ms or more inside a stage, 50 ms or more anywhere, or with a detail.
            if ((ms >= 5 && open.Count > 0) || ms >= 50 || !string.IsNullOrEmpty(detail))
                lines.Add(Sec(now) + " probe " + name + " " + Ms(ms) + " ms" + (outer ? "" : " (nested)") + (string.IsNullOrEmpty(detail) ? "" : "  " + detail));
            return ms;
        }

        // One rendered frame of frameMs that ended at now. gc = collection counts during the frame (gen 0, 1, 2).
        public PerfStall Frame(double frameMs, double now, int gc0 = 0, int gc1 = 0, int gc2 = 0)
        {
            Frames++; TotalFrameMs += frameMs;
            if (frameMs > LongestFrameMs) LongestFrameMs = frameMs;
            if (frameMs > 50) Over50++;
            if (frameMs > 100) Over100++;
            if (frameMs > 250) Over250++;
            if (frameMs > 1000) Over1000++;
            hist[Math.Min(Histogram - 1, Math.Max(0, (int)frameMs))]++;
            Recent[RecentHead] = (float)frameMs; RecentHead = (RecentHead + 1) % RecentFrames;
            // A frame belongs to every stage that was open at any point in it: a stage that began and ended inside one
            // long frame (StartGame) still owns that frame.
            foreach (var st in open) if (!frameStages.Contains(st)) frameStages.Add(st);
            foreach (var st in frameStages)
            {
                var s = stages[st];
                s.Frames++;
                if (frameMs > s.LongestFrameMs) s.LongestFrameMs = frameMs;
                if (frameMs > 50) s.Over50++;
                if (frameMs > 100) s.Over100++;
                if (frameMs > 250) s.Over250++;
                if (frameMs > 1000) s.Over1000++;
            }
            PerfStall stall = null;
            if (frameMs > StallMs)
            {
                stall = new PerfStall { AtMs = now, FrameMs = frameMs, ProbedMs = frameProbedMs, Stages = string.Join(",", frameStages.ToArray()), Gc0 = gc0, Gc1 = gc1, Gc2 = gc2 };
                foreach (var kv in frameProbes) stall.Probes.Add(kv);
                stall.Probes.Sort((a, b) => b.Value.CompareTo(a.Value));
                if (Stalls.Count < MaxStalls) Stalls.Add(stall);
                lines.Add(StallLine(stall));
            }
            frameProbes.Clear(); frameProbedMs = 0;
            frameStages.Clear(); frameStages.AddRange(open);
            return stall;
        }

        public static string StallLine(PerfStall s)
        {
            var b = new StringBuilder();
            b.Append(Sec(s.AtMs)).Append(" stall ").Append(Ms(s.FrameMs)).Append(" ms");
            b.Append("  stages [").Append(s.Stages).Append("]");
            b.Append("  probed ").Append(Ms(s.ProbedMs)).Append(" ms");
            if (s.Gc0 + s.Gc1 + s.Gc2 > 0) b.Append("  gc ").Append(s.Gc0).Append('/').Append(s.Gc1).Append('/').Append(s.Gc2);
            int n = 0;
            foreach (var kv in s.Probes)
            {
                if (n++ == 6) { b.Append(" ..."); break; }
                b.Append(n == 1 ? "  top " : ", ").Append(kv.Key).Append(' ').Append(Ms(kv.Value));
            }
            return b.ToString();
        }

        // Frame time at percentile p (0..100) over the whole session, from the 1 ms histogram.
        public int Percentile(double p)
        {
            if (Frames == 0) return 0;
            long want = (long)Math.Ceiling(Frames * p / 100.0), seen = 0;
            if (want < 1) want = 1;
            for (int i = 0; i < Histogram; i++) { seen += hist[i]; if (seen >= want) return i; }
            return Histogram - 1;
        }

        // Recent frame times, oldest first.
        public float[] RecentOrdered()
        {
            var r = new float[RecentFrames];
            for (int i = 0; i < RecentFrames; i++) r[i] = Recent[(RecentHead + i) % RecentFrames];
            return r;
        }

        public string Summary(double now)
        {
            var b = new StringBuilder();
            b.Append("== summary at ").Append(Sec(now)).Append(" s\n");
            b.Append("frames ").Append(Frames).Append("  longest ").Append(Ms(LongestFrameMs)).Append(" ms  p50 ").Append(Percentile(50))
             .Append("  p90 ").Append(Percentile(90)).Append("  p99 ").Append(Percentile(99))
             .Append("  over 50/100/250/1000 ms ").Append(Over50).Append('/').Append(Over100).Append('/').Append(Over250).Append('/').Append(Over1000)
             .Append("  probed ").Append(Ms(TotalProbedMs)).Append(" ms\n");
            foreach (var s in Stages)
            {
                b.Append("stage ").Append(s.Name).Append("  runs ").Append(s.Runs).Append("  wall ").Append(Ms(s.WallMs)).Append(" ms")
                 .Append("  frames ").Append(s.Frames).Append("  longest ").Append(Ms(s.LongestFrameMs)).Append(" ms")
                 .Append("  over 50/100/250/1000 ").Append(s.Over50).Append('/').Append(s.Over100).Append('/').Append(s.Over250).Append('/').Append(s.Over1000)
                 .Append("  probed ").Append(Ms(s.ProbedMs)).Append(" ms").Append(IsOpen(s.Name) ? "  (open)" : "").Append('\n');
                var ps = new List<PerfStat>(s.Probes.Values);
                ps.Sort((x, y) => y.TotalMs.CompareTo(x.TotalMs));
                foreach (var p in ps) b.Append("    ").Append(ProbeLine(p)).Append('\n');
            }
            b.Append("all probes\n");
            var all = new List<PerfStat>(probes.Values);
            all.Sort((x, y) => y.TotalMs.CompareTo(x.TotalMs));
            foreach (var p in all) b.Append("    ").Append(ProbeLine(p)).Append('\n');
            return b.ToString();
        }

        public static string ProbeLine(PerfStat p)
        {
            return p.Name + "  x" + p.Count + "  total " + Ms(p.TotalMs) + " ms  max " + Ms(p.MaxMs) + " ms  avg " + Ms(p.Count > 0 ? p.TotalMs / p.Count : 0) + " ms";
        }

        // Bars for the overlay's OPERATION BREAKDOWN: the biggest probes by total time, largest first.
        public List<PerfStat> TopProbes(int n)
        {
            var all = new List<PerfStat>(probes.Values);
            all.Sort((x, y) => y.TotalMs.CompareTo(x.TotalMs));
            if (all.Count > n) all.RemoveRange(n, all.Count - n);
            return all;
        }

        // The run's file name: perf-20261211-1304[-tag].log. Tags keep only letters, digits, '-' and '_'.
        public static string FileName(DateTime t, string tag)
        {
            var clean = new StringBuilder();
            if (tag != null) foreach (char c in tag) if (char.IsLetterOrDigit(c) || c == '-' || c == '_') clean.Append(c);
            return "perf-" + t.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + (clean.Length > 0 ? "-" + clean : "") + ".log";
        }

        // "-reloaded-perf-tag v1" on the command line, else the config value.
        public static string TagFrom(string[] args, string fallback)
        {
            if (args != null)
                for (int i = 0; i + 1 < args.Length; i++)
                    if (args[i] == "-reloaded-perf-tag") return args[i + 1];
            return fallback ?? "";
        }
    }
}
