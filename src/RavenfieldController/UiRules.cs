// The controller interaction rules (docs/CONTROLLER_UX_SPEC.md) that are pure data: which keyboard key
// stands for each controller button on Reloaded screens, and the order footer prompts appear in.
// Unity-free so tests/run.sh can check it; Kit and UiInput use it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal static class UiRules
    {
        // Prompt key names (as written in KitScreen.Prompts) -> keyboard/mouse label.
        // Every key here really works on every Reloaded screen: UiInput turns the keyboard key into the
        // controller button (X, Y, View, D-pad), or Kit/uGUI handle it (Esc, Enter, Tab, clicks, wheel).
        public static readonly Dictionary<string, string> Keyboard = new Dictionary<string, string>
        {
            { "A", "Click" }, { "B", "Esc" }, { "X", "Del" }, { "Y", "F" }, { "View", "M" }, { "Start", "Enter" },
            { "LB", "Tab" }, { "RB", "" }, { "LT", "Q" }, { "RT", "E" },
            { "DUp", "↑" }, { "DDown", "↓" }, { "DLeft", "←" }, { "DRight", "→" }, { "DLR", "← →" }, { "DAll", "Arrows" },
            { "R3", "Right-click" }, { "L3", "Shift" }, { "RS", "Wheel" },
        };

        // Footer prompt order: what the highlighted item does first, then screen actions, then leaving.
        static readonly string[] order = { "A", "DLR", "DUp", "DDown", "X", "Y", "R3", "View", "RT", "LT", "LB", "Start", "B" };

        public static int Rank(string keys)
        {
            string first = keys.Split(' ', '|')[0];      // "X|X" = X, with its own keyboard key
            int i = Array.IndexOf(order, first);
            return i < 0 ? order.Length : i;
        }

        // Stable sort into the standard order (screens may add prompts in any order).
        public static List<KeyValuePair<string, string>> Ordered(IEnumerable<KeyValuePair<string, string>> prompts)
            => prompts.Select((p, i) => new { p, i }).OrderBy(x => Rank(x.p.Key)).ThenBy(x => x.i).Select(x => x.p).ToList();

        // Keyboard labels for a prompt's keys ("LB RB" -> ["Tab"]), or null when one has no keyboard key.
        public static List<string> KeyboardLabels(string keys)
        {
            var list = new List<string>();
            foreach (var k in keys.Split(' '))
            {
                if (!Keyboard.TryGetValue(k, out var n)) return null;
                if (n.Length > 0) list.Add(n);
            }
            return list;
        }

        public static bool IsKnownKey(string k) => Keyboard.ContainsKey(k);
    }
}
