// P16 (M04 loading performance): load the main menu scene behind the startup splash.
// The game's intro scene (GotoMenu) waits for its timer or a key, then calls SceneManager.LoadScene(next), a
// synchronous load: the picture froze for ~5 s on the laptop (perf logs R1-d4: one 4.5 s frame right after the
// splash). Instead, the menu scene starts loading with LoadSceneAsync once the intro has settled (0.73.11), held at
// allowSceneActivation = false, and GotoNextScene only lets it activate. Frames keep running, so the splash
// stays live and most of the load happens while it is on screen anyway.
// [Settings] PreloadMenuScene (default on) turns it off: the game's own GotoNextScene then runs unchanged.
// Only the game's own scene load call is replaced; nothing runs on another thread.
using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RavenfieldController
{
    internal static class MenuPreload
    {
        static ConfigEntry<bool> cfg;
        static AsyncOperation op;
        static bool activated, readyLogged, doneLogged;
        static float startedAt, activatedAt;

        public static bool On => cfg != null && cfg.Value;

        public static void Bind(ConfigFile c)
        {
            cfg = c.Bind("Settings", "PreloadMenuScene", true,
                "Performance (P16): load the main menu in the background while the startup splash shows, instead of freezing on the splash for several seconds when it ends.");
        }

        // Loaded as far as it can without showing it, or nothing to wait for.
        public static bool Ready => !On || (op != null && op.progress >= 0.9f);

        static int NextIndex() => SceneManager.GetActiveScene().buildIndex + 1;

        static void Mark(string what)
        {
            Plugin.Log.LogInfo("[Perf] " + what);
            PerfTrace.Mark(what);
        }

        // Intro scene started: begin loading the menu, held before activation.
        public static void IntroStarted()
        {
            if (!On || op != null) return;
            try
            {
                op = SceneManager.LoadSceneAsync(NextIndex());
                if (op == null) { Mark("menu preload: LoadSceneAsync returned null, game load used"); return; }
                op.allowSceneActivation = false;
                startedAt = Time.realtimeSinceStartup;
                Mark("menu preload started (scene " + NextIndex() + ", priority " + Application.backgroundLoadingPriority + ")");
            }
            catch (Exception e) { op = null; Plugin.Log.LogWarning("[Perf] menu preload: " + e.Message); }
        }

        // Replaces GotoMenu.GotoNextScene. Returns false when the game's synchronous load should not run.
        public static bool GoNext(GotoMenu intro)
        {
            if (!On) return true;
            if (activated) return false;   // the intro stays alive a few frames while the menu activates; its LateUpdate calls again
            try
            {
                if (op == null)
                {
                    // -nointro (GotoNextScene from Start) or the preload could not start: load async right away.
                    op = SceneManager.LoadSceneAsync(NextIndex());
                    if (op == null) return true;
                    startedAt = Time.realtimeSinceStartup;
                }
                op.allowSceneActivation = true;
                activated = true; activatedAt = Time.realtimeSinceStartup;
                // What the game's GotoNextScene does besides the load.
                if (intro != null && intro.loadingIndicator != null) intro.loadingIndicator.SetActive(true);
                PlayerPrefs.SetInt("SeenIntro", 1);
                PlayerPrefs.Save();
                Mark("menu preload: activate (progress " + op.progress.ToString("0.00") + " after " + (activatedAt - startedAt).ToString("0.0") + " s)");
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Perf] menu preload, falling back to the game's load: " + e.Message);
                return !activated;
            }
        }

        static float findAt, introSeenAt = -1f;
        static GotoMenu intro;
        static int smooth;

        public static void Tick()
        {
            // Start once the boot burst is over: m1 (0.73.10) started at GotoMenu.Start and the whole menu load then
            // ran inside one 4.2 s frame (something early in boot waited for it), freezing the splash and the pad's
            // connect rumble. Wait for the intro, at least 1 s of play time and 15 smooth frames (< 50 ms) in a row.
            if (op == null && !activated && On && Time.realtimeSinceStartup < 60f)
            {
                if (Time.realtimeSinceStartup >= findAt)
                {
                    findAt = Time.realtimeSinceStartup + 0.1f;
                    if (intro == null) intro = UnityEngine.Object.FindObjectOfType<GotoMenu>();
                }
                if (intro != null)
                {
                    if (introSeenAt < 0f) introSeenAt = Time.realtimeSinceStartup;
                    smooth = Time.unscaledDeltaTime < 0.05f ? smooth + 1 : 0;
                    if (smooth >= 15 && Time.realtimeSinceStartup - introSeenAt >= 1f) IntroStarted();
                }
            }
            if (op != null && !doneLogged && Time.unscaledDeltaTime > 0.25f)
                PerfTrace.Mark("menu preload: long frame " + (Time.unscaledDeltaTime * 1000f).ToString("0") + " ms at progress " + op.progress.ToString("0.00") + (activated ? " (activating)" : ""));
            if (op == null || doneLogged) return;
            try
            {
                if (!readyLogged && op.progress >= 0.9f)
                {
                    readyLogged = true;
                    Mark("menu preload: ready to activate after " + (Time.realtimeSinceStartup - startedAt).ToString("0.0") + " s");
                }
                if (op.isDone)
                {
                    doneLogged = true;
                    Mark("menu preload: menu scene active, " + (Time.realtimeSinceStartup - activatedAt).ToString("0.00") + " s after activate");
                }
            }
            catch { doneLogged = true; }
        }
    }

    internal static class MenuPreloadPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(GotoMenu), "GotoNextScene")]
        static bool GotoNextScene(GotoMenu __instance) => !IntroVideo.HoldsMenu && MenuPreload.GoNext(__instance);
    }
}
