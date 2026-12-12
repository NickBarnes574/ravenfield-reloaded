// Arcade HUD revision review captures (developer-only; Nick 12 Dec: automate capture runs, never click through by
// hand). In a match, the HUD shot key (F4) walks each resolution in Debug.HudShotResolutions and saves: the live HUD,
// the cluster with 12 / 16 / 24 synthetic objectives (capture modes only), and one real HQ radio transmission (not in
// Spec Ops, where the game's radio owns the channel). Shots go to the review folder (ReviewShots), then the original
// resolution comes back and the fixture is cleared.
// Verification pass (Nick 12 Dec 22:37): capture modes also shoot HUD setting states (compass off, objectives off,
// 50% opacity, HUD scale 150); Spec Ops shoots a long mission name (minimal + expanded) at HUD scale 100/125/150.
// Those settings are changed through the config for one shot each and ALWAYS put back (Finish restores them, also
// when the run stops early). Every live shot logs a heading cross-check (HUD compass vs Camera.main yaw, camera kind).
// Shift + key = quick shot: the live HUD at the current resolution + heading line (for vehicles and third person).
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
        static readonly Dictionary<string, object> restore = new Dictionary<string, object>();
        const string LongName = "Neutralize the enemy communications officer near the radar station before the convoy reaches the northern checkpoint";

        // Change one Hud config value for the capture, remembering the original once.
        static void Set(string key, object v)
        {
            var cfg = Plugin.Cfg; if (cfg == null) return;
            var d = new ConfigDefinition("Hud", key);
            if (!cfg.ContainsKey(d)) return;
            var e = cfg[d];
            if (!restore.ContainsKey(key)) restore[key] = e.BoxedValue;
            e.BoxedValue = v;
        }

        static void RestoreAll()
        {
            var cfg = Plugin.Cfg;
            if (cfg != null)
                foreach (var kv in restore)
                {
                    var d = new ConfigDefinition("Hud", kv.Key);
                    if (cfg.ContainsKey(d)) cfg[d].BoxedValue = kv.Value;
                }
            restore.Clear();
            Objectives.SetFixture(null, false);
        }

        static void LogHeading(string name)
        {
            string camKind = "none"; float camYaw = float.NaN;
            var cam = Camera.main;
            if (cam != null) { var f = cam.transform.forward; camYaw = (Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg + 360f) % 360f; }
            try
            {
                var a = ActorManager.instance != null ? FpsActorController.instance != null ? FpsActorController.instance.actor : null : null;
                if (a != null) camKind = a.IsSeated() && a.seat != null && a.seat.vehicle != null ? "vehicle '" + a.seat.vehicle.name + "'" + (a.seat.HasActiveWeapon() ? " armed seat" : "") : "on foot";
                if (FpsActorController.instance != null) camKind += (FpsActorController.instance.UseThirdPersonVehicleCamera() ? ", third-person vehicle camera" : ", first-person or chase camera");
            }
            catch { }
            float hud = Hud.CompassHeading;
            float diff = float.IsNaN(camYaw) ? float.NaN : Mathf.Abs(Mathf.DeltaAngle(hud, camYaw));
            Plugin.Log.LogInfo("[HudShots] heading " + name + ": compass " + hud.ToString("0") + ", camera " + (float.IsNaN(camYaw) ? "?" : camYaw.ToString("0")) + " (diff " + (float.IsNaN(diff) ? "?" : diff.ToString("0.0")) + "), " + camKind);
        }

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Debug", "HudShots", true, "Developer (Arcade HUD revision review): in a match the HUD shot key saves the HUD at each review resolution, with sample objective counts and a test HQ radio line, to BepInEx/ux03a-shots/<version>/<resolution>/. Capture-only setting changes are always restored. Shift + key: one quick shot + heading check. Turn off after the review.");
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

        static void Start(bool quick)
        {
            plan.Clear(); restore.Clear();
            startW = Screen.width; startH = Screen.height; startMode = Screen.fullScreenMode;
            var mode = GameModeBase.activeGameMode;
            bool specOps = mode is SpecOpsMode;
            bool capture = mode is BattleMode || mode is PointMatch;
            string tag = (specOps ? "specops" : mode != null ? mode.GetType().Name.Replace("Mode", "").ToLowerInvariant() : "match") + "-" + ReviewShots.Safe(SceneManager.GetActiveScene().name);
            if (quick)
            {
                Add("hud-" + tag + "-quick", null);
                step = -1; saved = 0; Advance();
                Plugin.Log.LogInfo("[HudShots] quick shot, " + tag);
                return;
            }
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
                if (capture)
                {
                    Add("hud-" + tag + "-compass-off", () => { Hud.FixtureFlags = 0; Set("ShowCompass", false); });
                    Add("hud-" + tag + "-objectives-off", () => { RestoreAll(); Set("ShowObjectives", false); });
                    Add("hud-" + tag + "-opacity50", () => { RestoreAll(); Set("CompassOpacity", 50); Set("ObjectivesOpacity", 50); });
                    Add("hud-" + tag + "-hudscale150", () => { RestoreAll(); Set("HudScale", 150); Hud.FixtureFlags = 16; });
                    Add("!restore", () => { RestoreAll(); Hud.FixtureFlags = 0; });
                }
                if (specOps)
                {
                    Add("hud-" + tag + "-longname", () => { Objectives.SetFixture(LongName, false); });
                    Add("hud-" + tag + "-longname-expanded", () => { Objectives.SetFixture(LongName, true); });
                    Add("hud-" + tag + "-hudscale125", () => { Objectives.SetFixture(LongName, false); Set("HudScale", 125); });
                    Add("hud-" + tag + "-hudscale150", () => { Set("HudScale", 150); });
                    Add("hud-" + tag + "-hudscale150-expanded", () => { Objectives.SetFixture(LongName, true); });
                    Add("!restore", () => { RestoreAll(); });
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
            if (plan[step].Key.EndsWith("-live") || plan[step].Key.EndsWith("-quick")) LogHeading(plan[step].Key);
            try { plan[step].Value?.Invoke(); } catch (Exception e) { Plugin.Log.LogWarning("[HudShots] " + plan[step].Key + ": " + e.Message); }
            bool res = plan[step].Key.StartsWith("!res");
            // A resolution change re-lays out every canvas; the HQ line needs its typing to finish.
            next = Time.unscaledTime + (res ? 2.0f : plan[step].Key.EndsWith("hqradio") ? 3.5f : 0.8f);
            shotTaken = plan[step].Key.StartsWith("!");
        }

        static void Finish(string toast)
        {
            Hud.FixtureFlags = 0;
            RestoreAll();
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
            Start(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }
    }
}
