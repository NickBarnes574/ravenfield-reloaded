// PERF-01a (docs/PERF-01_FEASIBILITY.md section 3): the measurement side of Workshop content loading.
// Pure (no Unity), tests in tests/LoadProfileTests.cs. Adapters: LoadProfile.cs (per-file rows, samples) and
// PerfBench.cs (benchmark runs, open-only test). Nothing here changes how the game loads content.
//   BundleHeader     what a .rfc file is: engine version, data compression, unpacked size (from its UnityFS header)
//   LoadProfileModel one row per content file from the game's LoadModWorker state changes, and how busy its two
//                    one-at-a-time slots (opening bundles, loading assets) were
//   BenchPlan        the one-launch order file the benchmark script leaves for the game
//   ModSets          which mods a benchmark run loads
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace RavenfieldController
{
    internal sealed class BundleInfo
    {
        public string Format = "";    // LZMA, LZ4, LZ4HC, none, "LZMA+none", or why it could not be read
        public string Engine = "";
        public long RawBytes = -1;    // unpacked size of the data blocks, -1 = unknown
        public int Blocks;
        public List<string> Files;    // names of the files inside, null = not readable
    }

    internal static class BundleHeader
    {
        const int MaxIndex = 64 * 1024 * 1024;   // a block index is a few KB; anything huge is a damaged file
        static readonly string[] Names = { "none", "LZMA", "LZ4", "LZ4HC", "LZHAM" };

        // Reads the header and the block index only. The header's own compression flag describes the index; the
        // data format is in the flags of each block.
        public static BundleInfo Read(Stream s)
        {
            var r = new BundleInfo();
            try
            {
                if (CString(s) != "UnityFS") { r.Format = "not UnityFS"; return r; }
                uint version = U32(s);
                CString(s);
                r.Engine = CString(s);
                U32(s); U32(s);   // file size (i64)
                uint packed = U32(s), raw = U32(s), flags = U32(s);
                if (packed > MaxIndex || raw > MaxIndex) { r.Format = "damaged header"; return r; }
                if ((flags & 0x80) != 0) s.Seek(-(long)packed, SeekOrigin.End);
                else if (version >= 7) s.Seek((s.Position + 15) & ~15L, SeekOrigin.Begin);
                byte[] index = Bytes(s, (int)packed);
                uint kind = flags & 0x3f;
                if (kind == 2 || kind == 3) index = Lz4(index, (int)raw);
                else if (kind != 0) { r.Format = "unknown (" + Name(kind) + " index)"; return r; }
                var m = new MemoryStream(index);
                m.Seek(16, SeekOrigin.Begin);   // hash
                uint n = U32(m);
                var kinds = new List<string>();
                long total = 0;
                for (uint i = 0; i < n; i++)
                {
                    total += U32(m); U32(m);
                    string k = Name((uint)(Byte(m) << 8 | Byte(m)) & 0x3f);
                    if (!kinds.Contains(k)) kinds.Add(k);
                }
                r.Blocks = (int)n; r.RawBytes = total;
                r.Format = kinds.Count == 0 ? "empty" : string.Join("+", kinds.ToArray());
                r.Files = Inner(m);
            }
            catch (Exception e) { r.Format = "unreadable (" + e.GetType().Name + ")"; }
            return r;
        }

        // The list after the blocks: offset, size, flags and name of each file inside.
        static List<string> Inner(Stream m)
        {
            try
            {
                uint n = U32(m);
                var names = new List<string>();
                for (uint i = 0; i < n; i++) { for (int k = 0; k < 5; k++) U32(m); names.Add(CString(m, 1024)); }
                return names.Count > 0 && names.TrueForAll(x => x.Length > 0) ? names : null;
            }
            catch (EndOfStreamException) { return null; }
        }

        static string Name(uint k) { return k < Names.Length ? Names[k] : "type " + k; }

        static int Byte(Stream s) { int b = s.ReadByte(); if (b < 0) throw new EndOfStreamException(); return b; }
        static uint U32(Stream s) { uint v = 0; for (int i = 0; i < 4; i++) v = v << 8 | (uint)Byte(s); return v; }
        static string CString(Stream s, int longest = 64)
        {
            var b = new StringBuilder();
            for (int c = Byte(s); c != 0; c = Byte(s)) { b.Append((char)c); if (b.Length > longest) return ""; }
            return b.ToString();
        }
        static byte[] Bytes(Stream s, int n)
        {
            var b = new byte[n];
            for (int at = 0; at < n;) { int got = s.Read(b, at, n - at); if (got <= 0) throw new EndOfStreamException(); at += got; }
            return b;
        }

        // LZ4 block format (no frame). Bad input ends in an exception, which Read reports.
        public static byte[] Lz4(byte[] src, int rawSize)
        {
            var dst = new byte[rawSize];
            int i = 0, o = 0;
            while (i < src.Length)
            {
                int token = src[i++];
                int lit = token >> 4;
                if (lit == 15) { int b; do { b = src[i++]; lit += b; } while (b == 255); }
                Buffer.BlockCopy(src, i, dst, o, lit);
                i += lit; o += lit;
                if (i >= src.Length) break;   // the last sequence has no match
                int back = src[i] | src[i + 1] << 8; i += 2;
                int len = token & 15;
                if (len == 15) { int b; do { b = src[i++]; len += b; } while (b == 255); }
                len += 4;
                if (back == 0 || back > o) throw new InvalidDataException();
                for (int k = 0; k < len; k++, o++) dst[o] = dst[o - back];
            }
            if (o != rawSize) throw new InvalidDataException();
            return dst;
        }
    }

    // LoadModWorker.State, by number, so this file stays free of game types (LoadProfile checks they still match).
    internal static class WorkerState
    {
        public const int Idle = 0, AwaitDisk = 1, ReadDisk = 2, AwaitLoadContent = 3, LoadContent = 4, Failed = 5, Success = 6;
    }

    internal sealed class LoadFileRow
    {
        public int Order, Worker;
        public string File = "", Mod = "", ModKey = "", Path = "";
        public long Bytes;
        // Times in ms on the profiler clock, -1 = never got there.
        public double Dispatched = -1, OpenStart = -1, OpenEnd = -1, LoadStart = -1, LoadEnd = -1, Done = -1;
        public double MainMs;        // main-thread time inside the worker's own steps (includes registration)
        public string Result = "";   // ok, or where it stopped
        public BundleInfo Bundle;

        static double Span(double a, double b) { return a < 0 || b < 0 ? -1 : Math.Max(0, b - a); }
        public double WaitOpen => Span(Dispatched, OpenStart);
        public double Open => Span(OpenStart, OpenEnd);
        public double WaitLoad => Span(OpenEnd, LoadStart);
        public double Load => Span(LoadStart, LoadEnd);
        public double Register => Span(LoadEnd, Done);
        public double Total => Span(Dispatched, Done);
        public bool Complete => Result == "ok" && WaitOpen >= 0 && Open >= 0 && WaitLoad >= 0 && Load >= 0 && Register >= 0;
    }

    internal struct SlotUse
    {
        public double BusyMs;     // at least one file was using the slot
        public double WaitMs;     // file-milliseconds spent queueing for it
        public double GapMs;      // the slot was free while a file was queueing (hand-over between frames)
        public double SumMs;      // sum of the files' own times in the slot
    }

    internal sealed class LoadProfileModel
    {
        public double StartMs = -1, EndMs = -1;
        public readonly List<LoadFileRow> Rows = new List<LoadFileRow>();
        readonly Dictionary<int, LoadFileRow> current = new Dictionary<int, LoadFileRow>();

        public double WallMs => StartMs < 0 || EndMs < 0 ? -1 : EndMs - StartMs;

        public void Begin(double now) { Rows.Clear(); current.Clear(); StartMs = now; EndMs = -1; }
        public void End(double now) { EndMs = now; }

        // The game's worker coroutine ran one step from t0 to t1 and its state went from before to after.
        // Returns the row when this step started a new file, so the adapter can fill in what it is.
        public LoadFileRow Step(int worker, int before, int after, double t0, double t1)
        {
            LoadFileRow r;
            bool idle = before == WorkerState.Idle || before == WorkerState.Failed || before == WorkerState.Success;
            bool ended = after == WorkerState.Failed || after == WorkerState.Success;
            if (idle && (after == WorkerState.AwaitDisk || after == WorkerState.Failed))
            {
                r = new LoadFileRow { Order = Rows.Count, Worker = worker, Dispatched = t0, MainMs = t1 - t0 };
                Rows.Add(r);
                if (ended) { r.Done = t1; r.Result = "skipped"; current.Remove(worker); }
                else current[worker] = r;
                return r;
            }
            if (!current.TryGetValue(worker, out r)) return null;
            r.MainMs += t1 - t0;
            if (before == WorkerState.AwaitDisk && after == WorkerState.ReadDisk) r.OpenStart = t0;
            else if (before == WorkerState.ReadDisk && after != before) r.OpenEnd = t0;
            else if (before == WorkerState.AwaitLoadContent && after == WorkerState.LoadContent) r.LoadStart = t0;
            else if (before == WorkerState.LoadContent && after != before) r.LoadEnd = t0;
            if (ended)
            {
                r.Done = t1;
                r.Result = after == WorkerState.Success ? "ok" : r.LoadEnd >= 0 ? "no main asset" : "could not open";
                current.Remove(worker);
            }
            return null;
        }

        public int CompleteRows { get { int n = 0; foreach (var r in Rows) if (r.Complete) n++; return n; } }

        public SlotUse OpenSlot() { return Use(r => r.OpenStart, r => r.OpenEnd, r => r.Dispatched, r => r.OpenStart); }
        // Registration blocks the main thread, so nothing else can start loading until it is done: it counts as busy.
        public SlotUse LoadSlot() { return Use(r => r.LoadStart, r => r.Done, r => r.OpenEnd, r => r.LoadStart); }

        SlotUse Use(Func<LoadFileRow, double> from, Func<LoadFileRow, double> to, Func<LoadFileRow, double> queued, Func<LoadFileRow, double> served)
        {
            var busy = new List<double[]>(); var waiting = new List<double[]>();
            var u = new SlotUse();
            foreach (var r in Rows)
            {
                if (from(r) >= 0 && to(r) >= 0) { busy.Add(new[] { from(r), to(r) }); u.SumMs += to(r) - from(r); }
                if (queued(r) >= 0 && served(r) >= 0) { waiting.Add(new[] { queued(r), served(r) }); u.WaitMs += served(r) - queued(r); }
            }
            u.BusyMs = Covered(busy);
            var both = new List<double[]>(busy); both.AddRange(waiting);
            u.GapMs = Covered(both) - u.BusyMs;
            return u;
        }

        // Length covered by a set of possibly overlapping spans.
        public static double Covered(List<double[]> spans)
        {
            var s = new List<double[]>(spans);
            s.Sort((a, b) => a[0].CompareTo(b[0]));
            double sum = 0, end = double.MinValue;
            foreach (var x in s)
            {
                if (x[1] <= end) continue;
                sum += x[1] - Math.Max(x[0], end);
                end = x[1];
            }
            return sum;
        }

        public const string FileHeader = "order,worker,file,mod,mod_key,bytes,format,raw_bytes,blocks,engine,dispatched_ms,wait_open_ms,open_ms,wait_load_ms,load_ms,register_ms,total_ms,main_thread_ms,result,cache";

        public static string FileLine(LoadFileRow r)
        {
            var b = r.Bundle ?? new BundleInfo();
            return Csv.Line(r.Order, r.Worker, r.File, r.Mod, r.ModKey, r.Bytes, b.Format, b.RawBytes, b.Blocks, b.Engine,
                r.Dispatched, r.WaitOpen, r.Open, r.WaitLoad, r.Load, r.Register, r.Total, r.MainMs, r.Result, "-");
        }

        public List<string> SummaryLines()
        {
            double open = 0, load = 0, reg = 0, main = 0; long bytes = 0, raw = 0;
            var formats = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var r in Rows)
            {
                open += Math.Max(0, r.Open); load += Math.Max(0, r.Load); reg += Math.Max(0, r.Register); main += r.MainMs; bytes += r.Bytes;
                if (r.Bundle == null) continue;
                raw += Math.Max(0, r.Bundle.RawBytes);
                int n; formats.TryGetValue(r.Bundle.Format, out n); formats[r.Bundle.Format] = n + 1;
            }
            var l = new List<string>();
            l.Add("content files " + Rows.Count + "  complete rows " + CompleteRows + "  MB " + bytes / 1000000 + "  unpacked MB " + raw / 1000000 + "  wall " + PerfModel.Ms(WallMs) + " ms");
            l.Add("content sums  open " + PerfModel.Ms(open) + "  load " + PerfModel.Ms(load) + "  register " + PerfModel.Ms(reg) + "  main thread in workers " + PerfModel.Ms(main) + " ms");
            l.Add("slot open  " + SlotLine(OpenSlot()));
            l.Add("slot load  " + SlotLine(LoadSlot()));
            var f = new List<string>();
            foreach (var kv in formats) f.Add(kv.Key + " " + kv.Value);
            l.Add("formats  " + string.Join(", ", f.ToArray()));
            return l;
        }

        string SlotLine(SlotUse u)
        {
            return "busy " + PerfModel.Ms(u.BusyMs) + " ms (" + Percent(u.BusyMs) + "%)  free while queued " + PerfModel.Ms(u.GapMs) + " ms (" + Percent(u.GapMs) + "%)  files queued " + PerfModel.Ms(u.WaitMs) + " ms in total";
        }

        public int Percent(double ms) { return WallMs > 0 ? (int)Math.Round(100 * ms / WallMs) : 0; }
    }

    internal static class Csv
    {
        // Numbers with a decimal point whatever the system language; text quoted when it needs to be.
        public static string Line(params object[] cells)
        {
            var b = new StringBuilder();
            for (int i = 0; i < cells.Length; i++) { if (i > 0) b.Append(','); b.Append(Cell(cells[i])); }
            return b.ToString();
        }

        static string Cell(object o)
        {
            if (o == null) return "";
            if (o is double) return ((double)o).ToString("0.0", CultureInfo.InvariantCulture);
            if (o is float) return ((float)o).ToString("0.0", CultureInfo.InvariantCulture);
            if (o is bool) return (bool)o ? "1" : "0";
            string s = Convert.ToString(o, CultureInfo.InvariantCulture);
            return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        }
    }

    // One launch's orders: BepInEx/Reloaded/perf/next-run.txt, key=value lines written by tools/reloaded-bench.py just
    // before it starts the game. The game deletes the file as it reads it and ignores an old one, so an interrupted
    // benchmark can never change a normal launch.
    internal sealed class BenchPlan
    {
        public const int MaxAgeSeconds = 600;
        public string Session = "", Run = "", Set = "current", Temp = "warm", Mode = "load";
        public int Number, Of;
        public bool Probes = true;   // false: no timing patches in the game, RavenM or Reloaded
        public int Ahead = -1;   // PERF-01b: 1 = open files ahead, 0 = the game's own loading, -1 = as set in Settings

        public bool OpenTest => Mode == "open";
        public string Tag => Session + "-" + Run;

        public static BenchPlan Parse(string text, long nowUnix, out string problem)
        {
            problem = "";
            var p = new BenchPlan();
            long created = 0;
            foreach (var line in (text ?? "").Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "created": long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out created); break;
                    case "session": p.Session = v; break;
                    case "run": p.Run = v; break;
                    case "set": p.Set = v; break;
                    case "temp": p.Temp = v; break;
                    case "mode": p.Mode = v; break;
                    case "number": int.TryParse(v, out p.Number); break;
                    case "probes": p.Probes = v != "0"; break;
                    case "ahead": if (!int.TryParse(v, out p.Ahead)) p.Ahead = -1; break;
                    case "of": int.TryParse(v, out p.Of); break;
                }
            }
            int n;
            if (created == 0 || p.Session.Length == 0 || p.Run.Length == 0) problem = "incomplete";
            else if (nowUnix - created > MaxAgeSeconds || created - nowUnix > 60) problem = "written " + (nowUnix - created) + " s ago";
            else if (p.Mode != "load" && p.Mode != "open") problem = "unknown mode " + p.Mode;
            else if (p.Set != "current" && p.Set != "all" && !(int.TryParse(p.Set, out n) && n >= 0)) problem = "unknown set " + p.Set;
            return problem.Length == 0 ? p : null;
        }
    }

    internal sealed class ModChoice
    {
        public string Key = "";
        public long Bytes;
        public bool Active;   // on in the player's own setup
    }

    internal static class ModSets
    {
        // "current" = the player's own setup, "all" = every installed mod, a number = that many: spread evenly over the
        // player's mods from largest to smallest, so a small set has the same mix of sizes. More than the player has on
        // adds switched-off mods, picked the same way. The same mods always give the same set.
        public static List<string> Pick(List<ModChoice> mods, string set)
        {
            var on = new List<ModChoice>(); var off = new List<ModChoice>();
            foreach (var m in mods) (m.Active ? on : off).Add(m);
            int want;
            if (set == "all") want = mods.Count;
            else if (!int.TryParse(set, out want)) want = on.Count;
            var r = new List<string>();
            Spread(on, want, r);
            Spread(off, want - on.Count, r);
            return r;
        }

        static void Spread(List<ModChoice> from, int want, List<string> into)
        {
            if (want <= 0) return;
            from.Sort((a, b) => a.Bytes != b.Bytes ? b.Bytes.CompareTo(a.Bytes) : string.CompareOrdinal(a.Key, b.Key));
            if (want > from.Count) want = from.Count;
            for (int i = 0; i < want; i++) into.Add(from[(int)((i + 0.5) * from.Count / want)].Key);
        }
    }
}
