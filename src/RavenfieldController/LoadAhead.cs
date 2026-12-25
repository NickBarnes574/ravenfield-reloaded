// PERF-01b: unpack several Workshop content files at once (docs/PERF-01_FEASIBILITY.md section 4).
// The game opens (unpacks) its content files one after another, and that is most of the loading time. Here the next
// files are opened early, and the game's own loader gets the finished request when it asks for a file. Everything
// after that is the game's code: one asset load at a time, registration in the game's order, its error messages.
//   Off switch: [Interface] FasterModLoading (Settings, Support & Troubleshooting, STARTUP). Read when a load starts.
//   Falls back to the game's own way for one file (not opened yet, not readable, opening failed, or it shares inner files with
//   another mod) or for the whole load (switched off, the game's code changed, or the previous load never finished).
//   All Unity calls are on the main thread; only file headers are read on a worker thread. Files are only read.
// Pure rules: LoadAheadModel.cs (tests/LoadAheadTests.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class LoadAhead
    {
        static ConfigEntry<bool> cfg;
        static bool patched;
        static LoadAheadModel model;      // null = the game loads by itself
        static double startedAt;
        static readonly Dictionary<AheadFile, AssetBundleCreateRequest> requests = new Dictionary<AheadFile, AssetBundleCreateRequest>();
        static List<List<string>> names;  // from the header thread
        static string headerProblem;
        static volatile bool namesReady;

        public static bool UsedInLastLoad { get; private set; }
        public static string LastResult { get; private set; } = "";   // for the benchmark row

        static double Now => Time.realtimeSinceStartup * 1000.0;
        static string MarkFile => Path.Combine(Path.Combine(Paths.BepInExRootPath, "Reloaded"), "mods-loading.txt");

        public static void Bind(ConfigFile c)
        {
            cfg = c.Bind("Interface", "FasterModLoading", true,
                "Unpack several Workshop mods at once while the game loads custom content. Mods are still added in the same order, one at a time. Off: the game loads them its own way. Takes effect at the next launch or content reload.");
        }

        public static void Patch(Harmony h)
        {
            try
            {
                h.Patch(AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(LoadModWorker), nameof(LoadModWorker.LoadContentFileAsync))), transpiler: M(nameof(UseOurOpen)));
                h.Patch(AccessTools.Method(typeof(ModManager), nameof(ModManager.RequestDiskRead)), prefix: M(nameof(BeforeTurn)));
                h.Patch(AccessTools.Method(typeof(ModManager), nameof(ModManager.RequestBundleLoad)), postfix: M(nameof(AfterRequestLoad)));
                h.Patch(AccessTools.Method(typeof(ModManager), nameof(ModManager.OnAsyncWorkerJobDone)), postfix: M(nameof(AfterFile)));
                h.Patch(AccessTools.Method(typeof(ModManager), nameof(ModManager.ReloadMods)), postfix: M(nameof(AfterStopped)));
                Application.quitting += Unmark;
                patched = openReplaced;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Load] opening ahead is not available: " + e.Message); }
        }
        static HarmonyMethod M(string name) { return new HarmonyMethod(typeof(LoadAhead), name); }

        // The loader's one AssetBundle.LoadFromFileAsync(path) call becomes Open(path), which has the same shape.
        static bool openReplaced;
        static IEnumerable<CodeInstruction> UseOurOpen(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            var theirs = AccessTools.Method(typeof(AssetBundle), nameof(AssetBundle.LoadFromFileAsync), new[] { typeof(string) });
            var at = codes.Where(c => c.opcode == OpCodes.Call && Equals(c.operand, theirs)).ToList();
            openReplaced = at.Count == 1;
            if (openReplaced) at[0].operand = AccessTools.Method(typeof(LoadAhead), nameof(Open));
            else Plugin.Log.LogWarning("[Load] opening ahead is not available: the game's loader changed (" + at.Count + " open calls)");
            return codes;
        }

        // ---------- a content load, start to end ----------

        // ModManager.ReloadModContent, just before the game starts its loader.
        public static void Begin()
        {
            UsedInLastLoad = false; LastResult = "";
            bool unfinished = Marked();
            Unmark();
            if (model != null)
            {
                Release("a second load started");   // two loaders at once: leave both to the game
                return;
            }
            bool on = cfg.Value;
            if (PerfBench.Running && PerfBench.Plan.Ahead >= 0) on = PerfBench.Plan.Ahead == 1;
            else if (unfinished && on)
            {
                on = false;
                Plugin.Log.LogWarning("[Load] the last content load did not finish, so the game loads mods its own way this time");
            }
            try
            {
                var mm = ModManager.instance;
                if (!on || !patched || mm.strictModVersionFilter) { Say("the game opens the files itself (" + (!on ? "off" : !patched ? "not available" : "strict version filter") + ")"); return; }
                // The same list, order and sort as the game's LoadAllModContent.
                var files = new List<FileInfo>();
                foreach (var mod in mm.GetActiveMods()) files.AddRange(mod.content.GetGameContent());
                files.Sort((a, b) => b.Length.CompareTo(a.Length));
                int threads = SystemInfo.processorCount;
                if (!LoadAheadModel.Worth(files.Count, threads)) return;
                var m = new LoadAheadModel { Lanes = LoadAheadModel.LanesFor(threads), MaxAheadBytes = LoadAheadModel.BudgetFor(SystemInfo.systemMemorySize) };
                foreach (var f in files) m.Add(f.FullName, f.Length);
                Mark();
                namesReady = false; names = null; headerProblem = null;
                var paths = files.Select(f => f.FullName).ToList();
                new Thread(() => ReadNames(paths)) { IsBackground = true, Name = "Reloaded bundle names" }.Start();
                startedAt = Now;
                model = m;
                UsedInLastLoad = true;
                Say("opening ahead: " + files.Count + " files, " + m.Lanes + " at once, up to " + m.MaxAhead + " files or " + m.MaxAheadBytes / 1000000 + " MB waiting");
            }
            catch (Exception e) { Release(e.Message); }
        }

        // Worker thread: file IO only.
        static void ReadNames(List<string> paths)
        {
            var all = new List<List<string>>();
            string problem = null;
            foreach (var p in paths)
            {
                BundleInfo i;
                try { using (var s = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) i = BundleHeader.Read(s); }
                catch (Exception e) { i = new BundleInfo { Format = e.GetType().Name }; }
                all.Add(i.Files);
                // A real bundle whose names cannot be read could clash with one that was opened early.
                if (i.Files == null && i.Engine.Length > 0) problem = Path.GetFileName(p) + " (" + i.Format + ")";
            }
            headerProblem = problem; names = all;
            namesReady = true;
        }

        // Every frame.
        public static void Tick()
        {
            if (model == null) return;
            try
            {
                if (!model.NamesKnown)
                {
                    if (!namesReady) return;
                    if (headerProblem != null) { Release("cannot read the contents of " + headerProblem); return; }
                    model.SetNames(names);
                    int shared = model.Files.Count(f => f.Shared), odd = model.Files.Count(f => f.Inner == null);
                    if (shared + odd > 0) Say(shared + " files share contents with another mod and " + odd + " are not readable: opened by the game in turn");
                }
                foreach (var f in model.Files) if (f.Unpacking && requests[f].isDone) model.Opened(f);
                for (var f = model.Next(); f != null; f = model.Next())
                {
                    var r = AssetBundle.LoadFromFileAsync(f.Path);
                    requests[f] = r;
                    model.Opening(f);
                }
            }
            catch (Exception e) { Release(e.Message); }
        }

        // ModManager.FinalizeLoadedModContent.
        public static void End()
        {
            if (model == null) return;
            var m = model;
            LastResult = m.OutOfOrder == 0 && m.TakenCount == m.Files.Count ? "in order" : m.OutOfOrder + " out of order, " + (m.Files.Count - m.TakenCount) + " not asked for";
            Say("opened " + m.Files.Count(f => f.OpenedAhead) + " of " + m.Files.Count + " files ahead, " + LastResult + ", most waiting " + m.PeakAheadBytes / 1000000 + " MB, "
                + m.GateTimeouts + " timeouts, " + PerfModel.Ms(Now - startedAt) + " ms");
            Release(null);
        }

        // Lets go of everything the game did not take, so that a later load can open the files again.
        static void Release(string why, bool loaderStopped = false)
        {
            var m = model;
            model = null;
            Unmark();
            if (why != null) { UsedInLastLoad = false; Say("the game opens the rest itself: " + why); }
            if (m != null)
                foreach (var kv in requests)
                {
                    bool held = kv.Key.State < AheadState.Taken;
                    if (!held && !(loaderStopped && kv.Key.State == AheadState.Taken)) continue;
                    try { var b = kv.Value.assetBundle; if (b != null) b.Unload(held); }   // assetBundle waits for an unfinished open
                    catch (Exception e) { Plugin.Log.LogWarning("[Load] closing " + Path.GetFileName(kv.Key.Path) + ": " + e.Message); }
                }
            requests.Clear();
        }

        // ---------- hooks in the game's loader ----------

        static AssetBundleCreateRequest Open(string path)
        {
            if (model == null) return AssetBundle.LoadFromFileAsync(path);
            try
            {
                var f = model.Take(path, Now);
                if (f != null)
                {
                    AssetBundleCreateRequest r;
                    if (requests.TryGetValue(f, out r))
                    {
                        if (!r.isDone || r.assetBundle != null) return r;
                        Plugin.Log.LogWarning("[Load] opening " + Path.GetFileName(path) + " ahead failed, the game tries again");
                    }
                    r = AssetBundle.LoadFromFileAsync(path);
                    requests[f] = r;
                    f.Unpacking = true;
                    return r;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Load] " + e.Message); }
            return AssetBundle.LoadFromFileAsync(path);
        }

        static bool BeforeTurn(ref bool __result)
        {
            if (model == null || model.MayTakeTurn(Now)) return true;
            __result = false;
            return false;
        }

        static void AfterRequestLoad(bool __result) { if (__result && model != null) model.AssetLoadStarted(Now); }
        static void AfterFile(FileInfo file)
        {
            if (model == null || file == null) return;
            model.Finished(file.FullName, Now);
        }

        // ModManager.ReloadMods stops the loader where it is (a Workshop item was removed while loading).
        static void AfterStopped() { if (model != null) Release("the game stopped this load", true); }

        // ---------- "a load is running" mark: found again only when the game crashed or was killed while loading ----------
        static bool Marked() { try { return File.Exists(MarkFile); } catch { return false; } }
        static void Mark() { try { Directory.CreateDirectory(Path.GetDirectoryName(MarkFile)); File.WriteAllText(MarkFile, "Reloaded is loading mods. If this file is still here at the next launch, that load did not finish.\n"); } catch { } }
        static void Unmark() { try { if (File.Exists(MarkFile)) File.Delete(MarkFile); } catch { } }

        static void Say(string what) { Plugin.Log.LogInfo("[Load] " + what); PerfTrace.Mark("load: " + what); }
    }
}
