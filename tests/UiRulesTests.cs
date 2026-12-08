// Tests for the controller interaction rules (UiRules.cs, docs/CONTROLLER_UX_SPEC.md). Run: ./tests/run.sh
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RavenfieldController;

static class UiRulesTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }
    static KeyValuePair<string, string> P(string k, string v) => new KeyValuePair<string, string>(k, v);

    public static int Run(string src)
    {
        // Prompt order: item actions, then screen actions, then leaving; stable within a rank.
        var o = UiRules.Ordered(new[] { P("B", "Back"), P("LB RB", "Tabs"), P("View", "More"), P("X", "Reset"), P("A", "Choose"), P("Start", "Play"), P("DLR", "Change"), P("Y", "Map") });
        Eq("A,DLR,X,Y,View,LB RB,Start,B", string.Join(",", o.Select(p => p.Key)), "prompt order");
        var s = UiRules.Ordered(new[] { P("A", "one"), P("A", "two") });
        Eq("one,two", s[0].Value + "," + s[1].Value, "stable order");

        // Keyboard labels.
        Eq("Tab", string.Join("+", UiRules.KeyboardLabels("LB RB")), "LB RB on keyboard");
        Eq("Del", string.Join("+", UiRules.KeyboardLabels("X")), "X on keyboard");
        Eq("↑+↓", string.Join("+", UiRules.KeyboardLabels("DUp DDown")), "D-pad on keyboard");
        Eq(true, UiRules.KeyboardLabels("Guide") == null, "unknown key has no keyboard label");

        // v0.63.3 (Nick: left/right changed MATCH values without A): no screen's OnDirection may change a value
        // itself; value rows go through SettingsPanel.Direction, which leaves the pad to MenuNav's edit mode.
        foreach (var file in System.IO.Directory.GetFiles(src, "*.cs"))
        {
            var text = System.IO.File.ReadAllText(file);
            int at = 0;
            while ((at = text.IndexOf("override bool OnDirection(", at)) >= 0)
            {
                int end = text.IndexOf("\n        }", at); int line = text.IndexOf('\n', at);
                string body = text.Contains("=>") && text.IndexOf("=>", at) < line ? text.Substring(at, line - at) : text.Substring(at, Math.Max(0, (end < 0 ? text.Length : end) - at));
                Eq(false, body.Contains(".Change("), "OnDirection changes no value directly: " + System.IO.Path.GetFileName(file));
                at += 10;
            }
        }

        // Every prompt any screen shows uses known keys (so it has a keyboard equivalent).
        var prompt = new Regex("KeyValuePair<string, string>\\(\"([^\"]+)\"");
        int prompts = 0;
        foreach (var file in Directory.GetFiles(src, "*.cs"))
        {
            if (file.EndsWith("Layouts.cs")) continue;   // the button-layout page lists gameplay buttons, not prompts
            if (file.EndsWith("ComponentGallery.cs")) continue;   // shows prompt forms on purpose, incl. one with no key
            foreach (Match m in prompt.Matches(File.ReadAllText(file)))
                // Gameplay specs "pad|key" carry the player's own key; only the pad side is checked here.
                foreach (var k in m.Groups[1].Value.Replace("hold:", "").Split('|')[0].Split(' ', '+'))
                {
                    prompts++;
                    run++;
                    if (!UiRules.IsKnownKey(k)) { failed++; Console.WriteLine("FAIL " + Path.GetFileName(file) + ": prompt key '" + k + "' has no keyboard key in UiRules"); }
                }
        }
        Eq(true, prompts > 50, "found the screens' prompts");

        // Keys that UiInput turns into buttons are not also read directly by screens (that would act twice).
        var direct = new Regex("GetKey(Down)?\\(KeyCode\\.(Delete|F|M)\\)");
        foreach (var file in Directory.GetFiles(src, "*.cs"))
        {
            if (file.EndsWith("UiInput.cs")) continue;
            run++;
            var m = direct.Match(File.ReadAllText(file));
            if (m.Success) { failed++; Console.WriteLine("FAIL " + Path.GetFileName(file) + " reads " + m.Value + " directly; it is a controller button on Reloaded screens"); }
        }

        Console.WriteLine("UiRules: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
