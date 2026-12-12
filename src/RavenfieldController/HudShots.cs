// Arcade HUD revision review captures (developer-only; Nick 12 Dec: automate capture runs, never click through by
// hand). In a match, the HUD shot key (F4) walks each resolution in Debug.HudShotResolutions and saves: the live HUD,
// the cluster with 12 / 16 / 24 synthetic objectives (capture modes only), and one real HQ radio transmission (not in
// Spec Ops, where the game's radio owns the channel). Shots go to the review folder (ReviewShots), then the original
// resolution comes back and the fixture is cleared. Read-only: no setting or match state is written.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RavenfieldController
{
    internal static class HudShots
    {
        static ConfigEntry<bool> on;
        static ConfigEntry<KeyCode> key;
        static ConfigEntry<string> resolutions;
        static readonly List<KeyValuePair<string, Action>> plan = new List<KeyValuePair<string, Action>>();
        static int step = -1, saved, startW, startH;
        static FullScreenMode startMode;
        static float next;
        static bool shotTaken;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Debug", "HudShots", true, "Developer (Arcade HUD revision review): in a match the HUD shot key saves the HUD at each review resolution, with sample objective counts and a test HQ radio line, to BepInEx/ux03a-shots/<version>/<resolution>/. Read-only; turn off after the review.");
            key = c.Bind("Debug", "HudShotKey", KeyCode.F4, "Key for Debug.HudShots (in a match). Avoid F6 (review shots) and F7-F11 (the game and Unity Explorer).");
            resolutions = c.Bind("Debug", "HudShotResolutions", "1920x1080,1280x800", "Developer: resolutions the HUD shot run captures, comma separated WIDTHxHEIGHT. The original resolution is restored at the end.");
        }

        static List<KeyValuePair<int, int>> Sizes()
        {
            var l = new List<KeyValuePair<int, int>>();
            foreach (var part in (resolutions != null ? resolutions.Value : "").Split(','))
            {
                var wh = part.Trim().ToLowerInvariant().Split('x');
                int w, h;
                if (wh.Length == 2 && int.TryParse(wh[0], out w) && int.TryParse(wh[1], out h) && w >= 640 && h >= 480) l.Add(new KeyValuePair<int, int>(w, h));
            }
            if (l.Count == 0) l.Add(new KeyValuePair<int, int>(Screen.width, Screen.height));
            return l;
        }

        static void Add(string name, Action a) { plan.Add(new KeyValuePair<string, Action>(name, a)); }

        static void Start()
        {
            plan.Clear();
            startW = Screen.width; startH = Screen.height; startMode = Screen.fullScreenMode;
            var mode = GameModeBase.activeGameMode;
            bool specOps = mode is SpecOpsMode;
            bool capture = mode is BattleMode || mode is PointMatch;
            string tag = (specOps ? "specops" : mode != null ? mode.GetType().Name.Replace("Mode", "").ToLowerInvariant() : "match") + "-" + ReviewShots.Safe(SceneManager.GetActiveScene().name);
            foreach (var s in Sizes())
            {
                int w = s.Key, h = s.Value;
                Add("!res " + w + "x" + h, () => { Screen.SetResolution(w, h, startMode); Hud.FixtureFlags = 0; });
                Add("hud-" + tag + "-live", null);
                if (capture)
                    foreach (int n in new[] { 12, 16, 24 })
                    {
                        int k = n;
                        Add("hud-" + tag + "-fixture" + k, () => { Hud.FixtureFlags = k; });
                    }
                if (!specOps) Add("hud-" + tag + "-hqradio", () => { Hud.FixtureFlags = 0; HqRadio.TestTransmission(); });
                Add("!wait", () => { Hud.FixtureFlags = 0; IngameDialog.Hide(); });
            }
            step = -1; saved = 0;
            Advance();
            Plugin.Log.LogInfo("[HudShots] start: " + plan.Count + " steps, " + tag);
        }

        static void Advance()
        {
            step++;
            if (step >= plan.Count) { Finish("SAVED " + saved + " HUD SHOTS"); return; }
            try { plan[step].Value?.Invoke(); } catch (Exception e) { Plugin.Log.LogWarning("[HudShots] " + plan[step].Key + ": " + e.Message); }
            bool res = plan[step].Key.StartsWith("!res");
            // A resolution change re-lays out every canvas; the HQ line needs its typing to finish.
            next = Time.unscaledTime + (res ? 2.0f : plan[step].Key.EndsWith("hqradio") ? 3.5f : 0.8f);
            shotTaken = plan[step].Key.StartsWith("!");
        }

        static void Finish(string toast)
        {
            Hud.FixtureFlags = 0;
            if (Screen.width != startW || Screen.height != startH) Screen.SetResolution(startW, startH, startMode);
            step = -1; plan.Clear();
            Toast.Show(toast);
            Plugin.Log.LogInfo("[HudShots] " + toast.ToLowerInvariant());
        }

        public static void Tick()
        {
            if (step >= 0)
            {
                var gm = GameManager.instance;
                if (on == null || !on.Value || gm == null || !gm.ingame) { Finish("HUD SHOTS STOPPED"); return; }
                if (Time.unscaledTime < next) return;
                if (!shotTaken)
                {
                    if (ReviewShots.Capture(plan[step].Key) != null) saved++;
                    shotTaken = true; next = Time.unscaledTime + 0.25f;
                    return;
                }
                Advance();
                return;
            }
            if (on == null || !on.Value || key == null || UiInput.Typing || !Input.GetKeyDown(key.Value)) return;
            var g = GameManager.instance;
            if (g == null || !g.ingame) { Toast.Show("HUD shots: start a match first"); return; }
            Start();
        }
    }
}
