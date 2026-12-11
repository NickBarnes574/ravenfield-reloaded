// PERF-1 and PERF-2 (M04 loading performance, plan doc "Loading performance investigation").
// Each fix has its own [Settings] switch (not saved in pad profiles). Nick 11 Dec, after runs R2-R4: both on
// by default.
//   PERF-1 LoadingFrameCap (default 30): frame cap while mod content or a level loads (0 = the game's
//          refresh-rate cap, -1 = uncapped). Loading is bound by the loader threads, not frames: uncapped took
//          24 s, the game's 60 fps 20 s, 30 fps 19.1 s (laptop). The game's own cap comes back when the load ends.
//   PERF-2 LightMenuScans (default on): cheaper per-frame work in Reloaded's own menu code (MenuNav, Skin, Screens).
//   Dropped: raising Application.backgroundLoadingPriority (R2/R3: Unity on Linux would not take High or
//          Normal, and loads were no faster).
// Only Unity settings and Reloaded's own code change; no game method moves or runs on another thread.
// Pure state: LoadBoostModel.cs (tests/PerfTests.cs).
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class PerfFixes
    {
        static ConfigEntry<bool> lightCfg;
        static ConfigEntry<int> capCfg;
        static readonly LoadBoostModel boost = new LoadBoostModel();
        static readonly List<string> expired = new List<string>();
        static ThreadPriority savedPriority;
        static int gameFps = int.MinValue;   // the cap the game wants (it sets it again on every scene)
        static bool appliedPriority, appliedUncap;   // appliedUncap = our loading frame cap is in force
        static int loadCap;

        public static bool LightMenus => lightCfg != null && lightCfg.Value;
        public static bool Boosting => boost.Active;

        public static void Bind(ConfigFile c)
        {
            c.Remove(new ConfigDefinition("Settings", "LoadingPriority"));   // R2/R3: Unity on Linux would not take a higher priority, and it made no difference
            capCfg = c.Bind("Settings", "LoadingFrameCap", 30, new ConfigDescription(
                "Performance (PERF-1): frame rate cap while mod content or a level loads. 0 = the game's (screen refresh rate), -1 = uncapped, 15-240 = that cap. Uncapped made loading slower on the laptop (R2/R3): the loading screen competes with the loader threads.",
                new AcceptableValueRange<int>(-1, 240)));
            c.Remove(new ConfigDefinition("Settings", "UncapLoadingFrameRate"));   // 0.73.2-0.73.3 experiment, replaced by LoadingFrameCap
            lightCfg = c.Bind("Settings", "LightMenuScans", true, "Performance (PERF-2): cheaper per-frame menu work in Reloaded (focus scope, main menu lookup, menu restyling, hidden pause and deploy screens).");
        }

        static double Now => Time.realtimeSinceStartup * 1000.0;

        public static void LoadStarted(string reason)
        {
            try
            {
                bool turnedOn = boost.Begin(reason, Now);
                if (turnedOn) Apply(reason);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] boost: " + e.Message); }
        }

        public static void LoadEnded(string reason)
        {
            try { if (boost.End(reason)) Restore(reason + " done"); }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] boost: " + e.Message); }
        }

        static void Apply(string reason)
        {
            appliedPriority = false;
            loadCap = capCfg.Value == 0 ? 0 : capCfg.Value < 0 ? -1 : Mathf.Clamp(capCfg.Value, 15, 240);
            appliedUncap = loadCap != 0;
            if (!appliedUncap) return;
            if (appliedUncap) { gameFps = Application.targetFrameRate; Application.targetFrameRate = loadCap; }
            string what = "loading boost on (" + reason + "): priority " + Application.backgroundLoadingPriority + ", fps cap " + (appliedUncap ? loadCap + " (game " + gameFps + ")" : Application.targetFrameRate.ToString());
            Plugin.Log.LogInfo("[Perf] " + what);
            PerfTrace.Mark(what);
        }

        static void Restore(string why)
        {
            if (!appliedPriority && !appliedUncap) return;
            if (appliedPriority) Application.backgroundLoadingPriority = savedPriority;
            if (appliedUncap && gameFps != int.MinValue && Application.targetFrameRate == loadCap) Application.targetFrameRate = gameFps;
            string what = "loading boost off (" + why + "): priority " + Application.backgroundLoadingPriority + ", fps cap " + Application.targetFrameRate;
            appliedPriority = appliedUncap = false;
            Plugin.Log.LogInfo("[Perf] " + what);
            PerfTrace.Mark(what);
        }

        // Every frame: an aborted load never leaves the boost on.
        public static void Tick()
        {
            if (!boost.Active) return;
            expired.Clear();
            if (boost.Expire(Now, expired)) Restore("timed out: " + string.Join(",", expired.ToArray()));
        }

        // The game set its own cap for a new scene while we were boosting: remember it, keep loading uncapped.
        internal static void SceneCapSet()
        {
            if (!boost.Active || !appliedUncap) return;
            gameFps = Application.targetFrameRate;   // what the game just chose for this scene, -1 included (in game)
            Application.targetFrameRate = loadCap;
        }
    }

    internal static class PerfFixPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.StartLevel))]
        static void StartLevel() => PerfFixes.LoadStarted("level");

        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.RestartLevel))]
        static void RestartLevel() => PerfFixes.LoadStarted("level");

        // The match's first frame is over: back to the game's frame cap (it plays uncapped anyway unless vsync).
        [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "StartGame")]
        static void StartGame() => PerfFixes.LoadEnded("level");

        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.ReturnToMenu))]
        static void ReturnToMenu() => PerfFixes.LoadEnded("level");

        [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "OnLevelConstructed")]
        static void LevelConstructed() { try { PerfFixes.SceneCapSet(); } catch { } }
    }
}
