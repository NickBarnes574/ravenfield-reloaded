// UX-03a visual review aid (0.77.0, developer). F6 or the controller's Share button saves what is on screen
// as a reference picture (RefPictures.cs); in the F9 component gallery F6 walks every gallery page. Those and the capture tours go to BepInEx/ux03a-shots/<version>/<width>x<height>/
// so before/after sets and resolutions never overwrite each other, and Claude reads them straight from the laptop.
// Read-only: it never changes settings or game state. Debug.ReviewShots turns it off.
using System;
using System.Reflection;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class ReviewShots
    {
        static ConfigEntry<bool> on;
        static ConfigEntry<KeyCode> key;
        static int seq;
        static string toastNext;
        static FieldInfo orderDebug;

        public static bool On => on != null && on.Value;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Debug", "ReviewShots", true, "Developer (UX-03a visual review): the review key and the controller's Share button save a picture of the screen, or a recording when held (press again to stop), to BepInEx/reference-pictures/<version>/; the first start of another build deletes the older ones. In the F9 gallery the key saves every gallery page to BepInEx/ux03a-shots/. Read-only.");
            // F6: Ravenfield itself uses F7-F11 in a match (F10 toggles its AI debug overlay, F9 the orders debug, F11 FPS).
            key = c.Bind("Debug", "ReviewShotKey", KeyCode.F6, "Key for Debug.ReviewShots. Avoid F7-F11: the game uses them in a match.");
            if (key.Value == KeyCode.F10) key.Value = KeyCode.F6;   // 0.77.0-0.77.4.2 default collided with the game's F10 debug overlay
            RefPictures.Clean();
        }

        // BepInEx/ux03a-shots/<version>/<width>x<height>/ (created on demand).
        public static string Dir()
        {
            string d = Path.Combine(Path.Combine(Path.Combine(Paths.BepInExRootPath, "ux03a-shots"), Plugin.Version), Screen.width + "x" + Screen.height);
            Directory.CreateDirectory(d);
            return d;
        }

        public static string Safe(string s) => new string((s ?? "").Select(ch => char.IsLetterOrDigit(ch) || ch == '-' ? ch : '_').ToArray());

        // Saves the frame being drawn now (ScreenCapture writes it at the end of this frame).
        public static string Capture(string name)
        {
            try
            {
                // Ravenfield's own in-match debug views (F9 orders, F10 actors) draw over everything; name such shots
                // so they are never mistaken for clean evidence.
                bool dbg = false;
                try
                {
                    if (orderDebug == null) orderDebug = typeof(OrderManager).GetField("debug", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);   // private in EA41
                    dbg = (OrderManager.instance != null && orderDebug != null && (bool)orderDebug.GetValue(OrderManager.instance)) || (ActorManager.instance != null && ActorManager.instance.debug);
                }
                catch { }
                if (dbg) { name += "-GAME-DEBUG-OVERLAY"; Plugin.Log.LogWarning("[ReviewShots] the game's debug overlay is on (press F9 / F10 in the match to hide it)"); }
                string n = DateTime.Now.ToString("HHmmss") + "-" + (++seq).ToString("000") + "-" + Safe(name);
                if (n.Length > 120) n = n.Substring(0, 120);
                string path = Path.Combine(Dir(), n + ".png");
                if (!Save(path)) return null;
                Plugin.Log.LogInfo("[ReviewShots] " + path);
                return path;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Review shot: " + e.Message); return null; }
        }

        // Unity writes the frame being drawn now to path, at the end of this frame.
        public static bool Save(string path)
        {
            var sc = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            var m = sc?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
            if (m == null) { Plugin.Log.LogWarning("Review shot: ScreenCapture not available"); return false; }
            m.Invoke(null, new object[] { path });
            return true;
        }

        // A capture sequence: each step puts the screen in a state, waits for it to settle (layout, fade-in), saves it.
        static List<KeyValuePair<string, Action>> plan;
        static int step, saved;
        static float next;
        static bool captured;
        static float hold;
        static Action abort;
        public static bool Running => plan != null;
        // Ends a running sequence now (its abort action restores state).
        public static void Stop() { if (plan == null) return; var a = abort; plan = null; abort = null; if (a != null) a(); }
        public const string NoShot = "!";   // a step name starting with this sets up state and saves no picture

        // A step may ask for a longer settle (a resolution change re-lays out every canvas).
        public static void Hold(float seconds) { hold = Mathf.Max(hold, seconds); }

        public static void Run(List<KeyValuePair<string, Action>> p, Action onAbort = null)
        {
            if (p == null || p.Count == 0) return;
            plan = p; step = 0; saved = 0; captured = false; abort = onAbort;
            Apply();
        }

        static void Apply()
        {
            hold = 0f;
            try { plan[step].Value?.Invoke(); } catch (Exception e) { Plugin.Log.LogWarning("Review shot step " + plan[step].Key + ": " + e.Message); }
            if (plan == null) return;   // the step stopped the run (e.g. GameplayTour: the player died)
            next = Time.unscaledTime + 0.7f + hold;   // longer than the 140 ms screen intro and a layout pass
            captured = plan[step].Key.StartsWith(NoShot);
        }

        static string ScreenName()
        {
            var top = Kit.Top;
            if (top != null) return top.GetType().Name;
            if (InputScope.Paused) return "Pause";
            return MenuNav.MenuMode ? "Menu" : "Game";
        }

        // Every frame from Plugin.Update.
        public static void Tick()
        {
            if (toastNext != null) { Toast.Show(toastNext); toastNext = null; }
            if (!On) { if (plan != null && abort != null) { var a = abort; abort = null; a(); } plan = null; return; }
            if (plan != null)
            {
                if (Time.unscaledTime < next) return;
                if (!captured)
                {
                    if (Capture(plan[step].Key) != null) saved++;
                    captured = true; next = Time.unscaledTime + 0.2f;
                    return;
                }
                step++;
                if (step >= plan.Count) { plan = null; abort = null; toastNext = "SAVED " + saved + " REVIEW SHOTS"; Plugin.Log.LogInfo("[ReviewShots] done: " + saved + " shots"); return; }
                Apply();
                return;
            }
            RefPictures.Tick();
            bool alone = !UiInput.Typing && !ComponentGallery.Instance.IsOpen && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift) && !Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl);
            RefPictures.Button(ShareButton.Held(Plugin.Pad.ShareHeld) || alone && Input.GetKey(key.Value), ScreenName());   // F6 alone is the same as Share
            if (UiInput.Typing || !Input.GetKeyDown(key.Value)) return;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && GameManager.instance != null && GameManager.instance.ingame && VehicleBrowser.Instance.IsOpen) { VehicleAudit.LimitTest(); return; }   // explicit test action: spawns
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) { if (GameManager.instance != null && GameManager.instance.ingame && LoadoutUi.IsOpen()) DeployTour.TryStart(); else if (GameManager.instance != null && GameManager.instance.ingame && VehicleBrowser.Instance.IsOpen) { VehicleAudit.DumpMatch(); VehicleAudit.TryStartSpawner(); } else if (GameManager.instance != null && GameManager.instance.ingame) { VehicleAudit.DumpMatch(); GameplayTour.TryStart(); } else if (TeamEditor.Instance.IsOpen) VehicleAudit.TryStart(); else CaptureTour.TryStart(); return; }
            if (ComponentGallery.Instance.IsOpen) Run(ComponentGallery.Instance.ShotPlan());
        }
    }
}
