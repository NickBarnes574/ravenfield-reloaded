// Button prompts as data: what to draw for a prompt on the current device. Unity-free so tests/run.sh
// checks it; Kit (uGUI) and ImguiKit (IMGUI) both draw from it, so every prompt in the mod looks the same.
//
// Prompt spec (the key string screens already use):
//   "A"          one button
//   "LB RB"      buttons shown side by side (either works, e.g. tabs)
//   "LT+RB"      a combination: hold the first, press the second
//   "hold:B"     hold the button
//   "RB|G"       gameplay prompt: pad button(s) left of the bar, the bound keyboard KeyCode name right of it
//   "LB|hold:J"  the same, and the key is held too
// Button names: A B X Y LB RB LT RT LS RS L3 R3 View Start DUp DDown DLeft DRight DLR DAll.
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum PromptDevice { Xbox, PlayStation, Keyboard }

    internal enum PartKind { Glyph, Key, Plus, Hold }

    internal struct PromptPart
    {
        public PartKind Kind;
        public string Button;   // controller button name (Glyph), or the button a Key stands for
        public string Text;     // keycap text (Key), or the fallback label when a Glyph's art is missing
        public PromptPart(PartKind k, string button, string text) { Kind = k; Button = button; Text = text; }
        public override string ToString() => Kind + ":" + (Kind == PartKind.Glyph ? Button : Text);
    }

    internal static class PromptModel
    {
        // Parts to draw, or null when the prompt has no input on this device (it is then left out).
        public static List<PromptPart> Parts(string spec, PromptDevice device)
        {
            if (string.IsNullOrEmpty(spec)) return null;
            var parts = new List<PromptPart>();
            bool hold = spec.StartsWith("hold:");
            if (hold) { spec = spec.Substring(5); parts.Add(new PromptPart(PartKind.Hold, "", "Hold")); }
            if (spec == "✥") spec = "DAll";
            int bar = spec.IndexOf('|');
            if (bar >= 0)
            {
                string key = spec.Substring(bar + 1);
                spec = spec.Substring(0, bar);
                if (device == PromptDevice.Keyboard)
                {
                    bool holdKey = key.StartsWith("hold:");
                    if (holdKey) key = key.Substring(5);
                    if (key.Length == 0 || key == "None") return null;
                    parts.Clear();   // a "hold:" in front belongs to the pad side (the mod's hold layout); keys are pressed unless they say so
                    if (holdKey) parts.Add(new PromptPart(PartKind.Hold, "", "Hold"));
                    parts.Add(new PromptPart(PartKind.Key, spec, KeyName(key)));
                    return parts;
                }
            }
            var alternatives = spec.Split(' ');
            bool anyKey = false;
            for (int a = 0; a < alternatives.Length; a++)
            {
                var combo = alternatives[a].Split('+');
                for (int c = 0; c < combo.Length; c++)
                {
                    string b = combo[c];
                    if (b.Length == 0) return null;
                    if (c > 0) parts.Add(new PromptPart(PartKind.Plus, "", "+"));
                    if (device == PromptDevice.Keyboard)
                    {
                        string k = KeyboardLabel(b);
                        if (k == null) return null;          // no key for this button: leave the prompt out
                        if (k.Length == 0) continue;         // covered by the other alternative (LB RB -> Tab)
                        parts.Add(new PromptPart(PartKind.Key, b, k));
                        anyKey = true;
                    }
                    else parts.Add(new PromptPart(PartKind.Glyph, b, ButtonName(b, device)));
                }
            }
            if (device == PromptDevice.Keyboard && !anyKey) return null;
            return parts;
        }

        // Keyboard / mouse label for a controller button on menus (UiRules: the keys that really work there).
        // Gameplay prompts (HUD, v0.54) will resolve the player's bound keys and pad layout instead.
        public static string KeyboardLabel(string button) => UiRules.Keyboard.TryGetValue(button, out var k) ? k : null;

        // The button's printed name on that controller: the fallback when its art is missing.
        public static string ButtonName(string b, PromptDevice d)
        {
            if (d == PromptDevice.PlayStation)
            {
                switch (b)
                {
                    case "A": return "Cross";
                    case "B": return "Circle";
                    case "X": return "Square";
                    case "Y": return "Triangle";
                    case "LB": return "L1";
                    case "RB": return "R1";
                    case "LT": return "L2";
                    case "RT": return "R2";
                    case "Start": return "Options";
                    case "View": return "Share";
                }
            }
            switch (b)
            {
                case "Start": return d == PromptDevice.Xbox ? "Menu" : "Start";
                case "LS": return "L stick";
                case "RS": return "R stick";
                case "DUp": return "D-pad up";
                case "DDown": return "D-pad down";
                case "DLeft": return "D-pad left";
                case "DRight": return "D-pad right";
                case "DLR": return "D-pad";
                case "DAll": return "D-pad";
            }
            return b;
        }

        // Keyboard key names as shown on a keycap (Unity KeyCode names are not what players read).
        public static string KeyName(string keyCode)
        {
            switch (keyCode)
            {
                case "Return": return "Enter";
                case "KeypadEnter": return "Enter";
                case "Escape": return "Esc";
                case "Delete": return "Del";
                case "Backspace": return "Backspace";
                case "Space": return "Space";
                case "LeftShift": case "RightShift": return "Shift";
                case "LeftControl": case "RightControl": return "Ctrl";
                case "LeftAlt": case "RightAlt": return "Alt";
                case "Mouse0": return "Click";
                case "Mouse1": return "Right-click";
                case "Mouse2": return "Middle-click";
                case "UpArrow": return "↑";
                case "DownArrow": return "↓";
                case "LeftArrow": return "←";
                case "RightArrow": return "→";
            }
            if (keyCode != null && keyCode.StartsWith("Alpha") && keyCode.Length == 6) return keyCode.Substring(5);
            return keyCode ?? "";
        }
    }
}
