// Reads what Settings > ABOUT and the problem report show (v0.66.0). Game/BepInEx/SDL facts only; words in AboutModel.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Diagnostics
    {
        static readonly List<string> problems = new List<string>();
        static float loadStart = -1f, loadSeconds = -1f;
        static int loadFiles = -1;
        static long loadBytes;
        public static int LoadFiles => loadFiles;
        public static long LoadBytes => loadBytes;

        // Keeps the last warnings and errors from every BepInEx source (Unity's own log included when BepInEx
        // forwards it), for the problem report.
        class Listener : ILogListener
        {
            public void LogEvent(object sender, LogEventArgs e)
            {
                try
                {
                    if ((e.Level & (LogLevel.Warning | LogLevel.Error | LogLevel.Fatal)) == 0) return;
                    lock (problems) AboutModel.AddProblem(problems, "[" + e.Level + ": " + (e.Source != null ? e.Source.SourceName : "?") + "] " + e.Data);
                }
                catch { }
            }
            public void Dispose() { }
        }

        public static void Init()
        {
            try { BepInEx.Logging.Logger.Listeners.Add(new Listener()); } catch (Exception e) { Plugin.Log.LogWarning("Diagnostics: " + e.Message); }
        }

        // From StartupPatches: ModManager.ReloadModContent prefix / FinalizeLoadedModContent postfix.
        public static void ContentLoadStarted()
        {
            loadStart = Time.realtimeSinceStartup; loadSeconds = -1f; loadFiles = 0; loadBytes = 0;
            try { foreach (var m in ModManager.instance.GetActiveMods()) foreach (var f in m.content.GetGameContent()) { loadFiles++; loadBytes += f.Length; } } catch { loadFiles = -1; }
        }
        public static void ContentLoadDone() { if (loadStart >= 0f) loadSeconds = Time.realtimeSinceStartup - loadStart; }

        public static string LogPath => Path.Combine(Paths.BepInExRootPath, "LogOutput.log");

        public static AboutFacts Collect()
        {
            var f = new AboutFacts { Version = Plugin.Version, LogPath = LogPath };
            try { f.Os = SystemInfo.operatingSystem; } catch { }
            try { var v = typeof(Paths).Assembly.GetName().Version; f.BepInEx = v.ToString(); } catch { }
            try { if (GameManager.instance != null) { f.GameBuild = GameManager.instance.buildNumber; f.GameBeta = GameManager.instance.isBeta; } } catch { }
            var pad = Plugin.Pad;
            if (pad != null)
            {
                f.SdlOk = pad.Available;
                f.SdlVersion = pad.Status.StartsWith("SDL ") ? pad.Status.Substring(4) : pad.Status;
                f.SdlError = pad.Available ? "" : pad.Status;
                f.SdlFrom = SDL.LoadedFrom;
                f.PadConnected = pad.Connected; f.PadName = pad.Name; f.PadType = pad.TypeName;
            }
            try
            {
                var mm = ModManager.instance;
                if (mm != null && mm.contentHasFinishedLoading)
                {
                    var on = mm.GetActiveMods();
                    int n = 0;
                    foreach (var m in on)
                    {
                        if (m == null || m.isOfficialContent || m.hideInModList) continue;
                        n++; f.Mods.Add(string.IsNullOrEmpty(m.title) ? "Untitled mod" : m.title);
                    }
                    f.ModsOn = n; f.ContentFiles = loadFiles; f.LoadSeconds = loadSeconds;
                }
            }
            catch { }
            try { f.PlayerLog = Application.consoleLogPath ?? ""; } catch { }
            lock (problems) f.Problems.AddRange(problems);
            return f;
        }

        public static void OpenLogFolder()
        {
            string dir = Paths.BepInExRootPath;
            try { Application.OpenURL("file://" + dir); Toast.Show("Opening " + dir); }
            catch (Exception e) { Plugin.Log.LogWarning("Open log folder: " + e.Message); Toast.Show("Log folder: " + dir); }
        }

        // Clipboard (when the system allows it) and a file next to the log, so it can always be sent.
        public static void CopyReport()
        {
            string text = AboutModel.Report(Collect(), DateTime.Now);
            string file = Path.Combine(Reloaded.Folder, "problem-report.txt");
            bool saved = false;
            try { Directory.CreateDirectory(Reloaded.Folder); File.WriteAllText(file, text); saved = true; } catch (Exception e) { Plugin.Log.LogWarning("Problem report: " + e.Message); }
            try { GUIUtility.systemCopyBuffer = text; } catch { }
            Toast.Show(saved ? "Problem report copied  ·  also saved as BepInEx/Reloaded/problem-report.txt" : "Problem report copied");
        }
    }
}
