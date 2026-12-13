// UI Kit 2.0 pure rules (KitModel.cs): corner radii from the one rounded sprite. Run: ./tests/run.sh
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using RavenfieldController;

static class KitTests
{
    static int run, failed;
    static void Near(float want, float got, string what) { run++; if (Math.Abs(want - got) > 0.01f) { failed++; Console.WriteLine("FAIL Kit " + what + ": want " + want + " got " + got); } }

    static void Check(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL Kit " + what); } }

    public static int Run(string src)
    {
        // Token radii: controls 8, panels 12, dialogs 16 (docs/ui-design-tokens.json rev 2.0).
        Near(8f, Tokens.Metrics.SmallRadius, "control radius token");
        Near(12f, Tokens.Metrics.PanelRadius, "panel radius token");
        Near(16f, Tokens.Metrics.ModalRadius, "modal radius token");
        foreach (var r in new[] { Tokens.Metrics.SmallRadius, Tokens.Metrics.PanelRadius, Tokens.Metrics.ModalRadius })
        {
            float m = KitModel.Multiplier(r);
            Near(r, KitModel.DrawnCorner(m, 400f, 60f), "radius " + r + " on a 400x60 row");
            Near(r, KitModel.DrawnCorner(m, 400f, Tokens.Metrics.MinimumControlHeight), "radius " + r + " on a 48 high control");
        }
        Near(1.75f, KitModel.Multiplier(8f), "multiplier for 8");
        Near(14f, KitModel.DrawnCorner(1f, 200f, 200f), "pre-Kit-2.0 sprite radius");
        // A 16 high chip with radius 8: borders 11.43 each do not fit, so the corner shrinks with them.
        Near(8f * 16f / (2f * 20f / 1.75f), KitModel.DrawnCorner(1.75f, 100f, 16f), "squeezed corner");
        Near(1f, KitModel.Multiplier(0f) / 14f, "radius below 1 clamps");
        // rf_pill end caps = half the bar height (8 px slider track, 32 px switch): no pointed ends.
        Near(4f, KitModel.PillBorder / KitModel.PillMultiplier(Tokens.Metrics.SliderTrackHeight), "slider track caps are 4 px");
        Near(16f, KitModel.PillBorder / KitModel.PillMultiplier(Tokens.Metrics.SwitchHeight), "switch caps are 16 px");
        // Icon registry (assets/icons/icons.json): every Reloaded id has its rendered PNG and its pinned upstream SVG,
        // IconId (the ids code uses) is exactly the registry, and the upstream licence is shipped whole.
        string root = Path.GetFullPath(Path.Combine(src, "..", ".."));
        string dir = Path.Combine(root, "assets", "icons");
        string json = File.ReadAllText(Path.Combine(dir, "icons.json"));
        var icons = Regex.Match(json, "\"icons\"\\s*:\\s*\\{([^}]*)\\}").Groups[1].Value;
        var map = Regex.Matches(icons, "\"([\\w-]+)\"\\s*:\\s*\"([\\w-]+)\"").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        Check(map.Count >= 39, "registry has the 39 approved icons (" + map.Count + ")");
        foreach (var kv in map)
        {
            Check(File.Exists(Path.Combine(dir, kv.Key + ".png")), "icon " + kv.Key + " has assets/icons/" + kv.Key + ".png");
            Check(File.Exists(Path.Combine(Path.Combine(dir, "src"), kv.Value + ".svg")), "icon " + kv.Key + " has its upstream svg " + kv.Value);
        }
        // Tactical icon namespaces (deployment refinement): loadout.* / vehicle.* ids resolve to assets/icons/<ns>/<name>.png
        // (embedded as icons.<ns>.<name>.png) with their source SVG kept in assets/icons/src-reloaded.
        foreach (var id in TacticalIcons.LoadoutIds.Concat(TacticalIcons.VehicleIds))
        {
            var rel = id.Replace('.', Path.DirectorySeparatorChar);
            Check(File.Exists(Path.Combine(dir, rel + ".png")), "tactical icon " + id + " has its png");
            Check(File.Exists(Path.Combine(Path.Combine(dir, "src-reloaded"), rel + ".svg")), "tactical icon " + id + " has its source svg");
        }
        var ids = typeof(IconId).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)).ToList();
        Check(ids.Count == map.Count && ids.All(map.ContainsKey), "IconId constants match the registry ids");
        Check(map["check-circle"] == "circle-check-big" && map["alert-triangle"] == "triangle-exclamation-point" && map["trash-2"] == "trash", "renamed upstream icons keep their Reloaded ids");
        Check(json.Contains("\"tag\": \"1.90.0\"") && json.Contains("a0a9aa6f81ba6d9edce3d93eef9ca1326d24b3a0"), "registry pins Lucide 1.90.0 by commit");
        string lic = File.ReadAllText(Path.Combine(dir, "LICENSE"));
        Check(lic.StartsWith("ISC License") && lic.Contains("Cole Bemis") && lic.Contains("Feather"), "Lucide LICENSE (ISC + Feather MIT) present in full");
        Check(File.ReadAllText(Path.Combine(root, "assets", "CREDITS.txt")).Contains("Lucide"), "CREDITS.txt credits Lucide");
        // Settings pilot: every category has its own registered rail icon.
        var railIcons = SettingsLayout.Categories.Select(SettingsLayout.IconOf).ToList();
        Check(railIcons.All(map.ContainsKey), "every Settings category icon is a registry id");
        Check(railIcons.Distinct().Count() == railIcons.Count, "Settings category icons are distinct");

        Console.WriteLine("Kit: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
