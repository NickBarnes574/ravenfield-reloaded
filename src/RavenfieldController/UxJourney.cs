// UX-01 evidence: Debug.UxJourneyLog writes every menu input and every value change to BepInEx/ux-journeys.txt,
// so the before/after input counts of the recorded journeys come from real presses (Claude reads the file;
// nobody copies anything by hand). Off by default; developer only (Debug section, never shown in Settings).
// One line per event:  <seconds>  <screen>  <device>  <INPUT|VALUE|FOCUS|SCREEN>  <detail>
using System;
using System.IO;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class UxJourney
    {
        static ConfigEntry<bool> on;
        static StreamWriter w;
        static GameObject lastFocus;
        static string lastValue, lastScreen;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Debug", "UxJourneyLog", false, "Developer: log every menu input and setting change to BepInEx/ux-journeys.txt (UX-01 before/after input counts).");
        }

        public static bool On => on != null && on.Value;

        static readonly Btn[] buttons = { Btn.A, Btn.B, Btn.X, Btn.Y, Btn.Back, Btn.Start, Btn.LB, Btn.RB, Btn.LStick, Btn.RStick, Btn.DUp, Btn.DDown, Btn.DLeft, Btn.DRight };
        static readonly KeyCode[] keys = { KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Escape, KeyCode.Tab, KeyCode.Q, KeyCode.E, KeyCode.Delete, KeyCode.F, KeyCode.M, KeyCode.Space, KeyCode.Backspace };

        // Called every frame from MenuNav.Update while menus own input. pad may be null.
        public static void Tick(Gamepad pad, GameObject focus)
        {
            if (!On) { if (w != null) { w.Dispose(); w = null; } return; }
            try
            {
                string screen = Screen();
                if (screen != lastScreen) { Write(screen, "SCREEN", lastScreen + " -> " + screen); lastScreen = screen; }
                string dev = UiInput.UsingPad ? "pad" : "kbm";
                if (pad != null)
                {
                    foreach (var b in buttons) if (pad.Pressed(b)) Write(screen, "INPUT", dev + " " + b);
                    if (pad.LTPressed) Write(screen, "INPUT", "pad LT");
                    if (pad.RTPressed) Write(screen, "INPUT", "pad RT");
                }
                if (!UiInput.Typing)
                    foreach (var k in keys) if (Input.GetKeyDown(k)) Write(screen, "INPUT", "key " + k);
                if (Input.GetMouseButtonDown(0)) Write(screen, "INPUT", "mouse left");
                if (Input.GetMouseButtonDown(1)) Write(screen, "INPUT", "mouse right");

                string v = ValueOf(focus);
                if (focus != lastFocus)
                {
                    Write(screen, "FOCUS", LabelOf(focus) + (v != null ? " = " + v : ""));
                    lastFocus = focus; lastValue = v;
                }
                else if (v != lastValue)
                {
                    Write(screen, "VALUE", LabelOf(focus) + ": " + lastValue + " -> " + v);
                    lastValue = v;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[UX] journey log: " + e.Message); on.Value = false; }
        }

        static string Screen()
        {
            if (Kit.AnyOpen) return Kit.Top.GetType().Name;
            if (IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) return "Pause";
            if (Screens.DeployActive) return "Deploy";
            return "Game";
        }

        static string LabelOf(GameObject go)
        {
            if (go == null) return "(none)";
            var l = go.transform.Find("Label");
            var t = l != null ? l.GetComponent<Text>() : go.GetComponentInChildren<Text>();
            string s = t != null ? t.text : go.name;
            return s.Replace("\n", " ").Trim();
        }

        static string ValueOf(GameObject go)
        {
            if (go == null) return null;
            var v = go.transform.Find("Value");
            var t = v != null ? v.GetComponent<Text>() : null;
            if (t != null) return t.text.Replace("\n", " ").Trim();
            var sl = go.GetComponent<Slider>();
            if (sl != null) return sl.value.ToString("0.###");
            var tg = go.GetComponent<Toggle>();
            if (tg != null) return tg.isOn ? "On" : "Off";
            return null;
        }

        // Other events worth counting (UX-02: settings session begin/apply/discard/end).
        public static void Note(string kind, string detail)
        {
            if (!On) return;
            try { Write(Screen(), kind, detail); } catch { }
        }

        static void Write(string screen, string kind, string detail)
        {
            if (w == null)
            {
                string path = Path.Combine(BepInEx.Paths.BepInExRootPath, "ux-journeys.txt");
                w = new StreamWriter(path, true, new UTF8Encoding(false)) { AutoFlush = true };
                w.WriteLine("# Reloaded " + Plugin.Version + " journey log started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            w.WriteLine(Time.unscaledTime.ToString("0.00") + "\t" + screen + "\t" + kind + "\t" + detail);
        }
    }
}
