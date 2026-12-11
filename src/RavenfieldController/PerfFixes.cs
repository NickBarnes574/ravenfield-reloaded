// PERF-1 and PERF-2 (M04 loading performance, plan doc "Loading performance investigation").
// Each fix sits behind its own [Settings] switch (not saved in pad profiles), off by default until Nick has
// verified one run with them on (plan decision 2).
//   PERF-1 LoadingPriority (Game / Normal / High): while mod content or a level loads, Unity may spend up to
//          10 / 50 ms a frame finishing async loads instead of the 4 ms the game leaves it at (BelowNormal).
//   PERF-1 LoadingFrameCap: frame cap while loading (0 = the game's refresh-rate cap). R2/R3 showed uncapped
//          (-1) made content load slower (24 s vs 20 s): more loading-screen frames compete with the loader
//          threads. The game's own cap comes back when the load ends.
//   PERF-2 LightMenuScans: cheaper per-frame work in Reloaded's own menu code (MenuNav, Skin, Screens).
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
        static ConfigEntry<string> priorityCfg;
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
            priorityCfg = c.Bind("Settings", "LoadingPriority", "Game", new ConfigDescription(
                "Performance (PERF-1): how much of each frame Unity may spend finishing loads while mod content or a level loads. Game = unchanged (4 ms), Normal = 10 ms, High = 50 ms.",
                new AcceptableValueList<string>("Game", "Normal", "High")));
            capCfg = c.Bind("Settings", "LoadingFrameCap", 0, new ConfigDescription(
                "Performance (PERF-1): frame rate cap while mod content or a level loads. 0 = the game's (screen refresh rate), -1 = uncapped, 15-120 = that cap. Uncapped made loading slower on the laptop (R2/R3): the loading screen competes with the loader threads.",
                new AcceptableValueRange<int>(-1, 240)));
            c.Remove(new ConfigDefinition("Settings", "UncapLoadingFrameRate"));   // 0.73.2-0.73.3 experiment, replaced by LoadingFrameCap
            lightCfg = c.Bind("Settings", "LightMenuScans", false, "Performance (PERF-2): cheaper per-frame menu work in Reloaded (focus scope, main menu lookup, menu restyling, hidden pause and deploy screens).");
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
            int p = LoadBoostModel.Priority(priorityCfg.Value);
            appliedPriority = p >= 0;
            loadCap = capCfg.Value == 0 ? 0 : capCfg.Value < 0 ? -1 : Mathf.Clamp(capCfg.Value, 15, 240);
            appliedUncap = loadCap != 0;
            if (!appliedPriority && !appliedUncap) return;
            if (appliedPriority)
            {
                savedPriority = Application.backgroundLoadingPriority;
                Application.backgroundLoadingPriority = (ThreadPriority)p;
                // R2 (11 Dec, Linux laptop): asking for High read back as Low, which made loading slower. Unity
                // likely cannot raise its loading thread's OS priority without privileges and drops to Low.
                // Fall back to Normal whenever the requested value does not stick.
                if ((int)Application.backgroundLoadingPriority != p && p != 2)
                {
                    Plugin.Log.LogWarning("[Perf] loading priority " + (ThreadPriority)p + " did not stick (reads " + Application.backgroundLoadingPriority + "): using Normal");
                    Application.backgroundLoadingPriority = ThreadPriority.Normal;
                }
                if ((int)Application.backgroundLoadingPriority != 2 && (int)Application.backgroundLoadingPriority != p)
                {
                    Plugin.Log.LogWarning("[Perf] loading priority Normal did not stick either: leaving the game's");
                    Application.backgroundLoadingPriority = savedPriority;
                }
            }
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
