// UnityExplorer (a separate developer tool) builds its windows about a second after the start and loads its own bundle
// for that on the main thread. Unity then first finishes everything it is loading in the background, which is the whole
// menu scene: one 8.4 s frame on the splash in every launch. All benchmark launches that froze for good also stopped
// right after it (docs/SPLASH_FREEZE.md, 25 Dec). So it now waits until its own key is pressed (F7 unless changed).
// Uses UniverseLib's own start delay, which it reads again every frame. Does nothing when UnityExplorer is not installed.
using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class ExplorerOnDemand
    {
        const string ExplorerGuid = "com.sinai.unityexplorer";
        static FieldInfo delay;      // null = not installed, not supported, or already started
        static KeyCode key = KeyCode.F7;

        public static void Hold()
        {
            try
            {
                BepInEx.PluginInfo info;
                if (!Chainloader.PluginInfos.TryGetValue(ExplorerGuid, out info)) return;
                var f = AccessTools.Field(AccessTools.TypeByName("UniverseLib.Universe"), "startupDelay");
                if (f == null || f.FieldType != typeof(float)) { Plugin.Log.LogInfo("[Explorer] unknown UniverseLib version, left alone"); return; }
                ConfigEntry<KeyCode> toggle;
                if (info.Instance != null && info.Instance.Config.TryGetEntry("UnityExplorer", "UnityExplorer Toggle", out toggle)) key = toggle.Value;
                f.SetValue(null, float.MaxValue);
                delay = f;
                Plugin.Log.LogInfo("[Explorer] UnityExplorer waits for " + key);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Explorer] " + e.Message); }
        }

        public static void Tick()
        {
            if (delay == null || !Input.GetKeyDown(key)) return;
            if (ModManager.instance == null || !ModManager.instance.contentHasFinishedLoading) return;   // it would stop the load for seconds
            try { delay.SetValue(null, 0f); Toast.Show("Starting UnityExplorer. Press " + key + " again to open it.", 4f); }
            catch (Exception e) { Plugin.Log.LogWarning("[Explorer] " + e.Message); }
            delay = null;
        }
    }
}
