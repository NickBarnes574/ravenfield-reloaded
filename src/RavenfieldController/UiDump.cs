// Development aid for the menu overhaul: whenever a new menu screen appears, writes its UI tree
// (objects, components, sizes, texts, sprites) and a screenshot to BepInEx/ui-dump/. Each screen is
// captured once per game session. Turned off with Debug.UiDump.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class UiDump
    {
        static ConfigEntry<bool> on;
        static readonly HashSet<string> seen = new HashSet<string>();
        static string pending; static float pendingSince;
        static float nextCheck;
        static int count;
        static string Dir => Path.Combine(Paths.BepInExRootPath, "ui-dump");

        public static void Bind(ConfigFile c)
        {
            // New key with an "off" default (v0.43): the old Debug.UiDump defaulted to on, and existing configs kept it.
            on = c.Bind("Debug", "SaveScreenDumps", false, "Developer aid: save each new menu screen's layout and a screenshot to BepInEx/ui-dump. Off unless you're reporting a menu problem.");
            c.Remove(new ConfigDefinition("Debug", "UiDump"));
        }

        static List<Canvas> RootCanvases() =>
            Object.FindObjectsOfType<Canvas>().Where(cv => cv.isRootCanvas && cv.enabled && cv.gameObject.activeInHierarchy).ToList();

        static string Signature(List<Canvas> roots)
        {
            var parts = new List<string>();
            foreach (var cv in roots.OrderBy(c => c.name))
            {
                var kids = new List<string>();
                foreach (Transform t in cv.transform)
                    if (t.gameObject.activeInHierarchy) kids.Add(t.name);
                parts.Add(cv.name + "[" + string.Join(",", kids) + "]");
            }
            return string.Join(" ", parts);
        }

        public static void Tick()
        {
            if (on == null || !on.Value || count >= 60 || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            var roots = RootCanvases();
            string sig = Signature(roots);
            if (seen.Contains(sig)) { pending = null; return; }
            if (sig != pending) { pending = sig; pendingSince = Time.unscaledTime; return; }
            if (Time.unscaledTime - pendingSince < 1.5f) return; // wait for the screen to settle
            pending = null;
            seen.Add(sig);
            try { Dump(roots, sig); } catch (System.Exception e) { Plugin.Log.LogWarning("UI dump failed: " + e); }
        }

        static void Dump(List<Canvas> roots, string sig)
        {
            Directory.CreateDirectory(Dir);
            count++;
            string name = (count).ToString("00") + "-" + Safe(Context());
            var sb = new StringBuilder();
            sb.AppendLine("Screen " + Screen.width + "x" + Screen.height + "  signature: " + sig);
            foreach (var cv in roots)
            {
                sb.AppendLine();
                sb.AppendLine("=== Canvas " + cv.name + " mode=" + cv.renderMode + " sort=" + cv.sortingOrder + " scale=" + cv.scaleFactor);
                Walk(cv.transform, 0, sb);
            }
            File.WriteAllText(Path.Combine(Dir, name + ".txt"), sb.ToString());
            var sc = System.Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            var m = sc?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
            m?.Invoke(null, new object[] { Path.Combine(Dir, name + ".png") });
            Plugin.Log.LogInfo("UI dump saved: " + name);
        }

        static string Context()
        {
            try { return ContextInner(); } catch { return MainMenu.instance != null ? "mainmenu" : "screen"; }
        }

        static string ContextInner()
        {
            if (Options.IsOpen()) return "options";
            if (LoadoutUi.IsOpen()) return "loadout";
            if (StrategyUi.IsOpen()) return "strategy";
            if (IngameMenuUi.IsOpen()) return "pause";
            if (MainMenu.instance != null) return "mainmenu";
            return LocalPlayer.actor != null ? "ingame" : "screen";
        }

        static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

        static void Walk(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 14 || sb.Length > 400000) return;
            var go = t.gameObject;
            if (!go.activeInHierarchy) return; // only what's on screen
            var line = new StringBuilder();
            line.Append(new string(' ', depth * 2)).Append(t.name);
            var rt = t as RectTransform;
            if (rt != null) line.Append($"  [{rt.rect.width:0}x{rt.rect.height:0} @ {rt.anchoredPosition.x:0},{rt.anchoredPosition.y:0}]");
            var comps = go.GetComponents<Component>().Where(c => c != null && !(c is Transform) && !(c is CanvasRenderer)).Select(c => c.GetType().Name);
            line.Append("  {").Append(string.Join(",", comps)).Append("}");
            var txt = go.GetComponent<Text>();
            if (txt != null) line.Append($"  text=\"{Short(txt.text)}\" font={txt.font?.name} size={txt.fontSize} col={ColorUtility.ToHtmlStringRGBA(txt.color)}");
            var tmp = go.GetComponent<TMP_Text>();
            if (tmp != null) line.Append($"  tmp=\"{Short(tmp.text)}\" font={tmp.font?.name} size={tmp.fontSize:0} col={ColorUtility.ToHtmlStringRGBA(tmp.color)}");
            var img = go.GetComponent<Image>();
            if (img != null) line.Append($"  img={img.sprite?.name} type={img.type} col={ColorUtility.ToHtmlStringRGBA(img.color)}");
            var raw = go.GetComponent<RawImage>();
            if (raw != null) line.Append($"  raw={raw.texture?.name}");
            sb.AppendLine(line.ToString());
            foreach (Transform c in t) Walk(c, depth + 1, sb);
        }

        static string Short(string s)
        {
            if (s == null) return "";
            s = s.Replace("\n", "\\n");
            return s.Length > 60 ? s.Substring(0, 60) + "…" : s;
        }
    }
}
