// UX-02 pilot review aid (0.76.3, developer): while Settings is open, one screenshot per category/page/expanded
// state/resolution, once settled, to BepInEx/ux02-shots/. Lets Claude read the real screens for the pilot review
// without asking Nick to capture them. At most 60 per launch; Debug.SettingsShots turns it off.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class SettingsShots
    {
        static ConfigEntry<bool> on;
        static readonly HashSet<string> taken = new HashSet<string>();
        static string pending; static float since;
        static int count;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Debug", "SettingsShots", true, "Developer (UX-02 pilot review): save a screenshot of each Settings page you open to BepInEx/ux02-shots. Read-only; turn off after the review.");
        }

        // From SettingsTab.Tick with what is on screen now.
        public static void Seen(string state)
        {
            if (on == null || !on.Value || count >= 60) return;
            string key = state + "|" + Screen.width + "x" + Screen.height;
            if (taken.Contains(key)) { pending = null; return; }
            if (key != pending) { pending = key; since = Time.unscaledTime; return; }
            if (Time.unscaledTime - since < 1.0f) return;
            pending = null;
            taken.Add(key);
            count++;
            try
            {
                string dir = Path.Combine(Paths.BepInExRootPath, "ux02-shots");
                Directory.CreateDirectory(dir);
                string name = System.DateTime.Now.ToString("HHmmss") + "-" + new string(key.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
                if (name.Length > 120) name = name.Substring(0, 120);
                var sc = System.Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
                var m = sc?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
                m?.Invoke(null, new object[] { Path.Combine(dir, name + ".png") });
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Settings shot: " + e.Message); }
        }
    }
}
