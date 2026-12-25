// PERF-01a (docs/PERF-01_FEASIBILITY.md section 3): what each Workshop content file cost, and what the machine was
// doing meanwhile. Part of PerfTrace: runs only while that is on, and patches nothing otherwise.
// Writes next to PerfTrace's log: perf-<time>-files.csv (one row per content file) and perf-<time>-samples.csv
// (CPU, memory and frames once a second).
// Only watches: a prefix and finalizer around the steps of the game's LoadModWorker coroutine read its state before
// and after. File headers are read with plain file IO on a worker thread after the load, so that they cannot slow it.
// Finish times are when the game noticed (its coroutines run once a frame), not when Unity's own thread was done.
// Pure parts: LoadProfileModel.cs (tests/LoadProfileTests.cs).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Profiling;

namespace RavenfieldController
{
    internal static class LoadProfile
    {
        public static readonly LoadProfileModel Model = new LoadProfileModel();
        public static double HomeAt { get; private set; } = -1;        // first frame Home took input after the load, ms on PerfTrace's clock
        public static bool FilesWritten { get; private set; }          // the per-file rows of the latest load are on disk
        public static double ProcessToPluginMs { get; private set; } = -1;
        public static double PeakAllocatedMb { get; private set; }
        public static int Samples { get; private set; }
        public static int UnfocusedSamples { get; private set; }

        static readonly List<LoadModWorker> workers = new List<LoadModWorker>();
        static FieldInfo fWorker, fFile, fMod;
        static bool active;
        static int loads;

        public static void Init(Harmony h)
        {
            active = true;
            WatchForFreeze();
            try
            {
                ProcessToPluginMs = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
                PerfTrace.Mark("process start was " + PerfModel.Ms(ProcessToPluginMs) + " ms before plugin load");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] process start: " + e.Message); }
            try
            {
                // By name at run time: the compiler would bake in today's numbers.
                if (StateNumber("AwaitDisk") != WorkerState.AwaitDisk || StateNumber("ReadDisk") != WorkerState.ReadDisk || StateNumber("AwaitLoadContent") != WorkerState.AwaitLoadContent
                    || StateNumber("LoadContent") != WorkerState.LoadContent || StateNumber("Failed") != WorkerState.Failed || StateNumber("Success") != WorkerState.Success)
                    throw new Exception("the game's loader states changed");
                var step = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(LoadModWorker), nameof(LoadModWorker.LoadContentFileAsync)));
                foreach (var f in step.DeclaringType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (f.FieldType == typeof(LoadModWorker)) fWorker = f;
                    else if (f.FieldType == typeof(FileInfo)) fFile = f;
                    else if (f.FieldType == typeof(ModInformation)) fMod = f;
                }
                if (fWorker == null || fFile == null || fMod == null) throw new Exception("the game's loader coroutine changed");
                h.Patch(step, prefix: new HarmonyMethod(typeof(LoadProfile), nameof(StepBegin)), finalizer: new HarmonyMethod(typeof(LoadProfile), nameof(StepEnd)));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] no per-file rows: " + e.Message); }
        }

        static int StateNumber(string name) { return (int)Enum.Parse(typeof(LoadModWorker.State), name); }

        struct StepState { public LoadModWorker Worker; public int State; public double At; }

        static void StepBegin(object __instance, out StepState __state)
        {
            __state = new StepState();
            var w = fWorker.GetValue(__instance) as LoadModWorker;
            if (w == null) return;
            __state.Worker = w; __state.State = (int)w.state; __state.At = PerfTrace.NowMs;
        }

        static void StepEnd(object __instance, StepState __state)
        {
            var w = __state.Worker;
            if (w == null) return;
            try
            {
                int i = workers.IndexOf(w);
                if (i < 0) { i = workers.Count; workers.Add(w); }
                var row = Model.Step(i, __state.State, (int)w.state, __state.At, PerfTrace.NowMs);
                if (row == null) return;
                var file = fFile.GetValue(__instance) as FileInfo;
                var mod = fMod.GetValue(__instance) as ModInformation;
                if (file != null) { row.File = file.Name; row.Path = file.FullName; row.Bytes = file.Length; }
                if (mod != null) { row.Mod = mod.title; row.ModKey = Key(mod); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] file row: " + e.Message); }
        }

        // As the game's own EnableWMod_ / EnableSMod_ preference names (ModsView uses the same keys).
        public static string Key(ModInformation m) { return m.IsWorkshopItem() ? "W" + ModsView.WorkshopId(m) : "S" + m.title; }

        // From PerfTrace.ContentLoadStarted / ContentLoadDone.
        public static void Begin()
        {
            if (!active) return;
            workers.Clear();
            HomeAt = -1; FilesWritten = false; loads++;
            Model.Begin(PerfTrace.NowMs);
        }

        public static void End()
        {
            if (!active || Model.StartMs < 0 || Model.EndMs >= 0) return;
            Model.End(PerfTrace.NowMs);
            var rows = new List<LoadFileRow>(Model.Rows);
            headersRead = false;
            var t = new Thread(() => ReadHeaders(rows)) { IsBackground = true, Name = "Reloaded bundle headers" };
            t.Start();
            waitingForHeaders = true;
        }

        static bool waitingForHeaders;
        static volatile bool headersRead;

        // Worker thread: file IO only, no Unity calls.
        static void ReadHeaders(List<LoadFileRow> rows)
        {
            foreach (var r in rows)
            {
                try { using (var s = new FileStream(r.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) r.Bundle = BundleHeader.Read(s); }
                catch (Exception e) { r.Bundle = new BundleInfo { Format = "unreadable (" + e.GetType().Name + ")" }; }
            }
            headersRead = true;
        }

        public static void Tick(double now, double frameMs)
        {
            if (!active) return;
            lastTick = Environment.TickCount;
            if (waitingForHeaders && headersRead) { waitingForHeaders = false; WriteFiles(); }
            if (HomeAt < 0 && Model.EndMs >= 0 && Kit.AnyOpen && !Startup.Showing)
            {
                HomeAt = now;
                PerfTrace.Mark("home ready: accepts input, a match can start; " + PerfModel.Ms(now - Model.EndMs) + " ms after the content load");
            }
            Sample(now, frameMs);
        }

        static void WriteFiles()
        {
            try
            {
                var b = new StringBuilder(LoadProfileModel.FileHeader).Append('\n');
                foreach (var r in Model.Rows) b.Append(LoadProfileModel.FileLine(r)).Append('\n');
                File.WriteAllText(PerfTrace.Stem + "-files" + (loads > 1 ? loads.ToString() : "") + ".csv", b.ToString(), new UTF8Encoding(false));
                foreach (var l in Model.SummaryLines()) PerfTrace.Note(l);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] file rows: " + e.Message); }
            FilesWritten = true;
        }

        // ---------- freezes ----------
        // On 25 Dec a benchmark launch stopped for good on the splash and left nothing that said where. A thread that only
        // sleeps and looks at the clock writes perf-<time>-freeze.txt when no frame has run for FreezeSeconds, with the
        // timed methods that were open. No Unity calls on it.
        const int FreezeSeconds = 15;
        static volatile int lastTick;
        static volatile bool watching;

        static void WatchForFreeze()
        {
            lastTick = Environment.TickCount;
            watching = true;
            string file = PerfTrace.Stem + "-freeze.txt";
            new Thread(() =>
            {
                bool written = false;
                while (watching)
                {
                    Thread.Sleep(1000);
                    int still = unchecked(Environment.TickCount - lastTick) / 1000;
                    if (still < FreezeSeconds) { if (written) { written = false; Append(file, "frames run again"); } continue; }
                    if (written) continue;
                    written = true;
                    Append(file, "no frame for " + still + " s at " + PerfModel.Sec(PerfTrace.NowMs) + " s, inside: " + PerfTrace.OpenProbes() + ", Unity step: " + FramePhase.Where);
                }
            }) { IsBackground = true, Name = "Reloaded freeze watch" }.Start();
        }

        static void Append(string file, string line) { try { File.AppendAllText(file, line + "\n"); } catch { } }

        // ---------- once a second: CPU, memory, frames ----------
        static StreamWriter samples;
        static double sampleAt = -1, sampleCpu, longest;
        static int frames;

        // Processor seconds used by the whole game so far (every thread), -1 = not available.
        public static double CpuSeconds()
        {
            try { using (var p = Process.GetCurrentProcess()) return p.TotalProcessorTime.TotalSeconds; } catch { return -1; }
        }

        static void Sample(double now, double frameMs)
        {
            frames++; if (frameMs > longest) longest = frameMs;
            if (sampleAt >= 0 && now - sampleAt < 1000) return;
            try
            {
                double cpu = CpuSeconds(), cores = sampleAt >= 0 && cpu >= 0 ? (cpu - sampleCpu) / ((now - sampleAt) / 1000) : 0;
                double alloc = Profiler.GetTotalAllocatedMemoryLong() / 1e6;
                if (samples == null)
                {
                    samples = new StreamWriter(PerfTrace.Stem + "-samples.csv", false, new UTF8Encoding(false));
                    samples.WriteLine("t_ms,cpu_s,cores_busy,unity_allocated_mb,unity_reserved_mb,managed_mb,frames,longest_frame_ms,focused");
                }
                samples.WriteLine(Csv.Line(now, cpu, Math.Round(cores, 2), alloc, Profiler.GetTotalReservedMemoryLong() / 1e6, GC.GetTotalMemory(false) / 1e6, frames, longest, Application.isFocused));
                samples.Flush();
                if (alloc > PeakAllocatedMb) PeakAllocatedMb = alloc;
                Samples++; if (!Application.isFocused) UnfocusedSamples++;
                sampleCpu = cpu;
            }
            catch (Exception e) { if (sampleAt < 0) Plugin.Log.LogWarning("[Perf] samples: " + e.Message); }
            sampleAt = now; frames = 0; longest = 0;
        }

        public static void Close() { watching = false; try { if (samples != null) samples.Close(); } catch { } samples = null; }
    }
}
