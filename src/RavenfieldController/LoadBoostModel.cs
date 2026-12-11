// PERF-1 (M04 loading performance): which loads are running and whether the loading boost is on.
// Pure (no Unity), tests in tests/PerfTests.cs. The adapter is PerfFixes.cs.
// A boost has one or more reasons ("content", "level"); it is on while any reason is open. A reason that
// never ends (an aborted load) expires after Timeout ms so the game's own settings always come back.
using System.Collections.Generic;

namespace RavenfieldController
{
    internal sealed class LoadBoostModel
    {
        public double TimeoutMs = 180000;
        readonly Dictionary<string, double> open = new Dictionary<string, double>();

        public bool Active => open.Count > 0;
        public int Count => open.Count;
        public bool Has(string reason) => open.ContainsKey(reason);

        // True when the boost just turned on.
        public bool Begin(string reason, double now)
        {
            bool was = Active;
            open[reason] = now;
            return !was;
        }

        // True when the boost just turned off.
        public bool End(string reason)
        {
            if (!open.Remove(reason)) return false;
            return !Active;
        }

        // Drops reasons older than TimeoutMs. True when that turned the boost off.
        public bool Expire(double now, List<string> expired = null)
        {
            if (open.Count == 0) return false;
            List<string> old = null;
            foreach (var kv in open) if (now - kv.Value > TimeoutMs) { if (old == null) old = new List<string>(); old.Add(kv.Key); }
            if (old == null) return false;
            foreach (var k in old) { open.Remove(k); if (expired != null) expired.Add(k); }
            return !Active;
        }

        // Config value -> Unity ThreadPriority number (Low 0, BelowNormal 1, Normal 2, High 4), or -1 = leave the game's.
        public static int Priority(string setting)
        {
            switch ((setting ?? "").Trim().ToLowerInvariant())
            {
                case "normal": return 2;
                case "high": return 4;
                default: return -1;
            }
        }

        // Unity's per-frame time slice for integrating async loads at that priority (ms), from the 2020.3 docs.
        public static int SliceMs(int priority)
        {
            switch (priority) { case 0: return 2; case 1: return 4; case 2: return 10; case 4: return 50; default: return 0; }
        }
    }
}
