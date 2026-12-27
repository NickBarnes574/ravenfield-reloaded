// Design tokens: Tokens.cs must match docs/ui-design-tokens.json (regenerate with tools/gen_tokens.py),
// and hardcoded colors may only go down (tests/color-literals.txt is the per-file ceiling).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using RavenfieldController;

static class TokenTests
{
    static int run, failed;
    static void Check(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }

    public static int Run(string src)
    {
        string root = Path.GetFullPath(Path.Combine(src, "..", ".."));
        string json = File.ReadAllText(Path.Combine(root, "docs", "ui-design-tokens.json"));

        // Colors: every "Name": "#RRGGBB" in the JSON has Tokens.Colors.Name with the same value, and back.
        var colors = Regex.Matches(json, "\"(\\w+)\"\\s*:\\s*\"#([0-9A-Fa-f]{6})\"").Cast<Match>()
            .ToDictionary(m => m.Groups[1].Value, m => Convert.ToInt32(m.Groups[2].Value, 16));
        var fields = typeof(Tokens.Colors).GetFields(BindingFlags.Public | BindingFlags.Static);
        foreach (var kv in colors)
        {
            var f = fields.FirstOrDefault(x => x.Name == kv.Key);
            Check(f != null && (int)f.GetValue(null) == kv.Value, "token color " + kv.Key + " matches the JSON");
        }
        Check(fields.Length == colors.Count, "Tokens.Colors has exactly the JSON colors (" + fields.Length + " vs " + colors.Count + ")");

        // Metrics, typography, opacity, motion: every number under those sections.
        CheckSection(json, "metrics", typeof(Tokens.Metrics));
        CheckSection(json, "typography", typeof(Tokens.TypeScale));
        CheckSection(json, "opacity", typeof(Tokens.Opacity));
        CheckSection(json, "depth", typeof(Tokens.Depth));
        CheckSection(json, "motion", typeof(Tokens.Motion));

        // Ratchet on hardcoded colors.
        var ceiling = File.ReadAllLines(Path.Combine(root, "tests", "color-literals.txt"))
            .Where(l => l.Trim().Length > 0 && !l.StartsWith("#"))
            .Select(l => l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            .ToDictionary(p => p[0], p => int.Parse(p[1]));
        foreach (var file in Directory.GetFiles(src, "*.cs"))
        {
            string name = Path.GetFileName(file);
            if (name == "Theme.cs" || name == "Tokens.cs") continue;
            int n = Regex.Matches(File.ReadAllText(file), "new Color\\(").Count;
            int max; ceiling.TryGetValue(name, out max);
            Check(n <= max, name + " has " + n + " `new Color(` literals, ceiling " + max + " (use Theme tokens; see docs/UI_DESIGN_SYSTEM.md)");
        }

        // Ratchet on hardcoded font sizes.
        var fontCeiling = File.ReadAllLines(Path.Combine(root, "tests", "font-literals.txt"))
            .Where(l => l.Trim().Length > 0 && !l.StartsWith("#"))
            .Select(l => l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            .ToDictionary(p => p[0], p => int.Parse(p[1]));
        foreach (var file in Directory.GetFiles(src, "*.cs"))
        {
            string name = Path.GetFileName(file);
            if (name == "Tokens.cs") continue;
            int n = Regex.Matches(File.ReadAllText(file), @", \d{1,2}, FontStyle\.|fontSize = \d{1,2}\b|resizeText(Min|Max)Size = \d{1,2}\b").Count;
            int max; fontCeiling.TryGetValue(name, out max);
            Check(n <= max, name + " has " + n + " literal font sizes, ceiling " + max + " (use Tokens.TypeScale; see docs/UI_DESIGN_SYSTEM.md 4)");
        }

        Console.WriteLine("Tokens: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }

    static void CheckSection(string json, string section, Type t)
    {
        var m = Regex.Match(json, "\"" + section + "\"\\s*:\\s*\\{([^}]*)\\}");
        Check(m.Success, "JSON has section " + section);
        if (!m.Success) return;
        foreach (Match n in Regex.Matches(m.Groups[1].Value, "\"(\\w+)\"\\s*:\\s*([0-9.]+)"))
        {
            string id = char.ToUpperInvariant(n.Groups[1].Value[0]) + n.Groups[1].Value.Substring(1);
            var f = t.GetField(id, BindingFlags.Public | BindingFlags.Static);
            double want = double.Parse(n.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            Check(f != null && Math.Abs(Convert.ToDouble(f.GetValue(null)) - want) < 1e-4, section + "." + n.Groups[1].Value + " matches the JSON");
        }
    }
}
