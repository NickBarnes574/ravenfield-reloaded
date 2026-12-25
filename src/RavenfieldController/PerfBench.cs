// PERF-01a (docs/PERF-01_FEASIBILITY.md section 3): one benchmark launch, ordered by tools/reloaded-bench.py.
// The script leaves BepInEx/Reloaded/perf/next-run.txt and starts the game. This claims the file (reads and deletes
// it), loads the mod set it names, writes one line to perf/runs.csv once Home is up, and quits the game.
// Without that file nothing here runs and nothing is patched.
//   The mod set lives only in memory for this launch: ModInformation.enabled is set after the game lists its mods and
//   no preference is written, so the player's own setup needs no restoring.
//   The open test (mode=open) measures bundles without the game's loader: open and close every active file 1, 2 and 4
//   at a time, then open one and load its main asset without registering it, first from the Workshop files, then from
//   LZ4 copies in perf/tmp-lz4 that are deleted afterwards. LZ4 bundles are only unpacked when an asset is
//   read, so opening alone would flatter them; that is why the load pass is there.
//   Workshop files are only ever read.
// Pure parts: BenchPlan and ModSets in LoadProfileModel.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class PerfBench
    {
        public static BenchPlan Plan { get; private set; }
        public static bool Running => Plan != null;
        public static int Problems;   // content problems Startup acknowledged for us

        static string Dir => Path.Combine(Path.Combine(Paths.BepInExRootPath, "Reloaded"), "perf");
        static string TempDir => Path.Combine(Dir, "tmp-lz4");

        // First thing in PerfTrace.Init. True when this launch is a benchmark run.
        public static bool Claim()
        {
            string file = Path.Combine(Dir, "next-run.txt");
            try
            {
                if (!File.Exists(file)) return false;
                string text = File.ReadAllText(file);
                File.Delete(file);   // first: a file that cannot be deleted must not run twice
                string why;
                long now = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
                Plan = BenchPlan.Parse(text, now, out why);
                Plugin.Log.LogInfo(Plan != null ? "[Perf] benchmark run " + Plan.Tag + ": set " + Plan.Set + ", " + Plan.Temp + ", " + Plan.Mode : "[Perf] benchmark order ignored: " + why);
            }
            catch (Exception e) { Plan = null; Plugin.Log.LogWarning("[Perf] benchmark order: " + e.Message); }
            return Plan != null;
        }

        public static void Init(Harmony h)
        {
            if (!Running) return;
            h.Patch(AccessTools.Method(typeof(ModManager), nameof(ModManager.SetupModInformationList)), postfix: new HarmonyMethod(typeof(PerfBench), nameof(UseSet)));
        }

        // ---------- the mod set, for this launch only ----------
        static readonly List<ModInformation> own = new List<ModInformation>();   // what the player has switched on
        static int modsOn;

        static void UseSet(ModManager __instance)
        {
            try
            {
                var choices = new List<ModChoice>();
                own.Clear();
                foreach (var m in __instance.mods)
                {
                    if (m.hideInModList || !m.HasLoadedContent()) continue;
                    if (m.enabled) own.Add(m);
                    choices.Add(new ModChoice { Key = LoadProfile.Key(m), Active = m.enabled, Bytes = m.content.GetGameContent().Sum(f => f.Length) });
                }
                var set = new HashSet<string>(ModSets.Pick(choices, Plan.Set));
                foreach (var m in __instance.mods) if (!m.hideInModList) m.enabled = set.Contains(LoadProfile.Key(m));   // the field, not ToggleEnabled: that would save it
                modsOn = set.Count;
                var sets = Path.Combine(Dir, "sets");
                Directory.CreateDirectory(sets);
                File.WriteAllLines(Path.Combine(sets, Plan.Session + "-" + Plan.Set + ".txt"),
                    choices.Where(c => set.Contains(c.Key)).Select(c => c.Key + "\t" + c.Bytes + "\t" + (c.Active ? "on" : "off")).ToArray());
                PerfTrace.Mark("benchmark set " + Plan.Set + ": " + modsOn + " mods of " + choices.Count + " installed, " + own.Count + " on in the player's setup");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] benchmark set: " + e); Finish("set failed"); }
        }

        // ---------- the run ----------
        static bool started, finished;
        const double SettleMs = 3000;               // let Home's first frames and the mod icons finish
        const double LoadLimitMs = 15 * 60000, OpenLimitMs = 40 * 60000;

        public static void Tick(double now)
        {
            if (!Running || finished) return;
            if (now > (Plan.OpenTest ? OpenLimitMs : LoadLimitMs)) { Finish("timeout"); return; }
            if (started || !LoadProfile.FilesWritten) return;
            double end = LoadProfile.Model.EndMs;
            bool ready = LoadProfile.HomeAt >= 0 ? now - LoadProfile.HomeAt > SettleMs : now - end > 30000;   // Home may be switched off
            if (!ready) return;
            started = true;
            if (Plan.OpenTest) Plugin.Instance.StartCoroutine(OpenTest());
            else Finish("ok");
        }

        const string RunHeader = "session,run,number,set,temp,mode,version,mods,files,complete_rows,mb,process_to_plugin_ms,content_start_ms,content_end_ms,home_ms,content_wall_ms,process_to_home_ms,"
            + "open_busy_pct,open_gap_pct,load_busy_pct,load_gap_pct,open_sum_ms,load_sum_ms,register_sum_ms,frames_over_100,frames_over_250,longest_frame_ms,cpu_s,peak_allocated_mb,problems,samples,unfocused_samples,result";

        static void Finish(string result)
        {
            if (finished) return;
            finished = true;
            try
            {
                var m = LoadProfile.Model;
                var o = m.OpenSlot(); var l = m.LoadSlot();
                double p = LoadProfile.ProcessToPluginMs, home = LoadProfile.HomeAt;
                Append("runs.csv", RunHeader, Csv.Line(Plan.Session, Plan.Run, Plan.Number, Plan.Set, Plan.Temp, Plan.Mode, Plugin.Version, modsOn, m.Rows.Count, m.CompleteRows, m.Rows.Sum(r => r.Bytes) / 1e6,
                    p, m.StartMs, m.EndMs, home, m.WallMs, p >= 0 && home >= 0 ? p + home : -1,
                    m.Percent(o.BusyMs), m.Percent(o.GapMs), m.Percent(l.BusyMs), m.Percent(l.GapMs), o.SumMs, m.Rows.Sum(r => Math.Max(0, r.Load)), m.Rows.Sum(r => Math.Max(0, r.Register)),
                    PerfTrace.Over100, PerfTrace.Over250, PerfTrace.LongestFrameMs, LoadProfile.CpuSeconds(), LoadProfile.PeakAllocatedMb, Problems, LoadProfile.Samples, LoadProfile.UnfocusedSamples, result));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] benchmark result: " + e.Message); }
            PerfTrace.Mark("benchmark run finished: " + result);
            Application.Quit();
        }

        static void Append(string name, string header, string line)
        {
            string f = Path.Combine(Dir, name);
            File.AppendAllText(f, (File.Exists(f) ? "" : header + "\n") + line + "\n", new UTF8Encoding(false));
        }

        // ---------- open test ----------
        sealed class Item { public string Name, Path; public long Bytes; }
        sealed class Lane { public Item Item; public AssetBundleCreateRequest Open; public AssetBundle Bundle; public AssetBundleRequest Load; public double Start, Opened; }

        const string PassHeader = "session,pass,source,lanes,loads_asset,files,failed,mb,wall_ms,open_sum_ms,load_sum_ms,longest_frame_ms,cpu_s";
        const string ItemHeader = "pass,source,lanes,file,bytes,open_ms,load_ms,result";
        static StreamWriter items;
        static int pass;

        static IEnumerator OpenTest()
        {
            var files = own.SelectMany(m => m.content.GetGameContent()).OrderByDescending(f => f.Length)
                .Select(f => new Item { Name = f.Name, Path = f.FullName, Bytes = f.Length }).ToList();
            items = new StreamWriter(PerfTrace.Stem + "-open.csv", false, new UTF8Encoding(false)) { AutoFlush = true };
            items.WriteLine(ItemHeader);
            PerfTrace.Mark("open test: " + files.Count + " files, " + files.Sum(f => f.Bytes) / 1000000 + " MB");
            yield return ReadAll(files, "workshop");
            yield return Pass(files, "workshop", 1, false);
            yield return Pass(files, "workshop", 2, false);
            yield return Pass(files, "workshop", 4, false);
            yield return Pass(files, "workshop", 1, false);   // again: shows drift (heat, other programs)
            yield return Pass(files, "workshop", 1, true);
            var copies = new List<Item>();
            yield return MakeCopies(files, copies);
            if (copies.Count > 0)
            {
                yield return ReadAll(copies, "lz4");
                yield return Pass(copies, "lz4", 1, false);
                yield return Pass(copies, "lz4", 2, false);
                yield return Pass(copies, "lz4", 4, false);
                yield return Pass(copies, "lz4", 1, true);
            }
            DeleteCopies();
            PerfFixes.LoadEnded("bench");
            items.Close();
            Finish("ok");
        }

        // Plain file reads on a worker thread: puts the files in the system's file cache, so every pass starts equal.
        static IEnumerator ReadAll(List<Item> files, string source)
        {
            double t = PerfTrace.NowMs;
            var th = new Thread(() =>
            {
                var buf = new byte[1 << 20];
                foreach (var f in files) { try { using (var s = new FileStream(f.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) while (s.Read(buf, 0, buf.Length) > 0) { } } catch { } }
            }) { IsBackground = true, Name = "Reloaded bench read" };
            th.Start();
            while (th.IsAlive) yield return null;
            PerfTrace.Mark("open test: read " + source + " files in " + PerfModel.Ms(PerfTrace.NowMs - t) + " ms");
        }

        static IEnumerator Pass(List<Item> files, string source, int lanes, bool loadAsset)
        {
            pass++;
            string stage = "Bench " + pass + " " + source + " x" + lanes + (loadAsset ? " open+load" : " open");
            yield return Resources.UnloadUnusedAssets();
            PerfFixes.LoadStarted("bench");   // the same frame cap as a real content load
            yield return null;
            PerfTrace.Begin(stage);
            double t0 = PerfTrace.NowMs, cpu = LoadProfile.CpuSeconds(), openSum = 0, loadSum = 0, longest = 0;
            int next = 0, done = 0, failed = 0;
            var work = new Lane[lanes];
            while (done < files.Count)
            {
                for (int i = 0; i < lanes; i++)
                {
                    var l = work[i];
                    if (l != null && l.Load == null && l.Open.isDone)
                    {
                        l.Opened = PerfTrace.NowMs;
                        openSum += l.Opened - l.Start;
                        l.Bundle = l.Open.assetBundle;
                        var names = loadAsset && l.Bundle != null ? l.Bundle.GetAllAssetNames() : null;
                        if (names != null && names.Length > 0) { l.Load = l.Bundle.LoadAssetAsync<GameObject>(names[0]); continue; }
                        Close(l, source, l.Bundle == null ? "could not open" : loadAsset ? "no assets" : "ok", -1);
                        if (l.Bundle == null) failed++;
                        done++; work[i] = l = null;
                    }
                    else if (l != null && l.Load != null && l.Load.isDone)
                    {
                        double ms = PerfTrace.NowMs - l.Opened;
                        loadSum += ms;
                        bool ok = l.Load.asset != null;
                        if (!ok) failed++;
                        Close(l, source, ok ? "ok" : "no main asset", ms);
                        done++; work[i] = l = null;
                    }
                    if (l == null && next < files.Count)
                    {
                        var f = files[next++];
                        work[i] = new Lane { Item = f, Start = PerfTrace.NowMs, Open = AssetBundle.LoadFromFileAsync(f.Path) };
                    }
                }
                yield return null;
                longest = Math.Max(longest, Time.unscaledDeltaTime * 1000.0);
            }
            double wall = PerfTrace.NowMs - t0;
            PerfTrace.End(stage, "files " + files.Count + "  failed " + failed);
            Append("open-passes.csv", PassHeader, Csv.Line(Plan.Session, pass, source, lanes, loadAsset, files.Count, failed, files.Sum(f => f.Bytes) / 1e6, wall, openSum, loadSum, longest, LoadProfile.CpuSeconds() - cpu));
        }

        static void Close(Lane l, string source, string result, double loadMs)
        {
            if (l.Bundle != null) l.Bundle.Unload(true);
            items.WriteLine(Csv.Line(pass, source, l.Load != null ? "load" : "open", l.Item.Name, l.Item.Bytes, l.Opened - l.Start, loadMs, result));
        }

        static IEnumerator MakeCopies(List<Item> files, List<Item> copies)
        {
            DeleteCopies();
            long need = files.Sum(f => f.Bytes) * 2 + 1000000000L, free = -1;   // LZ4 came out at 1.7 times the Workshop size on a sample, plus 1 GB to spare
            string problem = null;
            try { Directory.CreateDirectory(TempDir); free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(TempDir))).AvailableFreeSpace; }
            catch (Exception e) { problem = e.Message; }
            if (problem != null || free < need)
            {
                PerfTrace.Mark("open test: no LZ4 copies, " + (problem ?? "free space " + free / 1000000 + " MB, wanted " + need / 1000000));
                yield break;
            }
            double t0 = PerfTrace.NowMs, cpu = LoadProfile.CpuSeconds();
            PerfTrace.Begin("Bench make LZ4 copies");
            for (int i = 0; i < files.Count; i++)
            {
                string to = Path.Combine(TempDir, i.ToString("000") + ".bundle");
                double t = PerfTrace.NowMs;
                var op = AssetBundle.RecompressAssetBundleAsync(files[i].Path, to, BuildCompression.LZ4Runtime, 0, UnityEngine.ThreadPriority.Low);
                yield return op;
                long size = op.success && File.Exists(to) ? new FileInfo(to).Length : -1;
                items.WriteLine(Csv.Line("copy", "lz4", "copy", files[i].Name, size, PerfTrace.NowMs - t, -1, op.success ? "ok" : op.result + " " + op.humanReadableResult));
                if (size > 0) copies.Add(new Item { Name = files[i].Name, Path = to, Bytes = size });
            }
            PerfTrace.End("Bench make LZ4 copies", copies.Count + " of " + files.Count + " files, " + copies.Sum(c => c.Bytes) / 1000000 + " MB");
            Append("open-passes.csv", PassHeader, Csv.Line(Plan.Session, "copy", "lz4", 1, false, files.Count, files.Count - copies.Count, copies.Sum(c => c.Bytes) / 1e6, PerfTrace.NowMs - t0, -1, -1, -1, LoadProfile.CpuSeconds() - cpu));
        }

        // Only this file's own folder, and only the files it made there.
        static void DeleteCopies()
        {
            try
            {
                if (!Directory.Exists(TempDir)) return;
                foreach (var f in Directory.GetFiles(TempDir, "*.bundle")) File.Delete(f);
                Directory.Delete(TempDir);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] LZ4 copies not removed: " + e.Message); }
        }

        // ---------- "leave it alone" label over every screen ----------
        static GUIStyle style;
        public static void DrawBanner()
        {
            if (!Running) return;
            float s = Screen.height / 1080f;   // IMGUI sized from the 1080p reference, like the PerfTrace panel
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            style.fontSize = Mathf.RoundToInt(TS.Body * s); style.normal.textColor = Theme.TextPrimary;
            var r = new Rect((Screen.width - 720 * s) / 2, 20 * s, 720 * s, 44 * s);
            PerfTrace.Fill(r, Theme.HudBacking);
            GUI.Label(r, "Loading benchmark, run " + Plan.Number + " of " + Plan.Of + ". The game closes by itself.", style);
        }
    }
}
