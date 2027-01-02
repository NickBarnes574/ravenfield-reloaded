using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RavenfieldController;

// Menu rebuild step 1: key bindings and screen sizes in our own Settings, and no old screen left.
static class KeyBindTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL KeyBind " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static KeyRow Row(string spec) => KeyBindModel.Rows.First(r => r.Spec == spec);

    public static int Run(string src)
    {
        Eq(KeyBindModel.Rows.Length, KeyBindModel.Rows.Select(r => r.Spec).Distinct().Count(), "every half once");
        foreach (var r in KeyBindModel.Rows.Where(x => x.Alt)) Eq(true, KeyBindModel.Rows.Any(x => x.Spec == r.Bind), r.Spec + " has its first half");
        // A group's rows stand together (one heading each).
        var heads = new List<string>();
        foreach (var r in KeyBindModel.Rows) if (heads.LastOrDefault() != r.Group) heads.Add(r.Group);
        Eq(heads.Distinct().Count(), heads.Count, "one heading a group");

        var keys = new Dictionary<string, string> { { "Use", "F" }, { "Kick", "F" }, { "CarThrottle", "F" }, { "Seat1", "F1" }, { "AutoHover", "F1" }, { "Goggles", "F1" }, { "Prone", "" } };
        Func<KeyRow, string> key = r => { string k; return keys.TryGetValue(r.Spec, out k) ? k : ""; };
        Eq("Kick", string.Join(",", KeyBindModel.Clashes(Row("Use"), key).Select(r => r.Spec).ToArray()), "on foot and driving may share a key");
        Eq("AutoHover,Goggles", string.Join(",", KeyBindModel.Clashes(Row("Seat1"), key).Select(r => r.Spec).ToArray()), "seats count in every vehicle");
        Eq(0, KeyBindModel.Clashes(Row("Prone"), key).Count, "nothing bound, no clash");

        // What a movement binds is what the row then shows, on both halves.
        foreach (bool alt in new[] { false, true })
        {
            Eq("Wheel up", KeyBindModel.AxisName("Mouse ScrollWheel", KeyBindModel.Invert(alt, 0.1f), alt), "wheel up " + alt);
            Eq("Mouse left", KeyBindModel.AxisName("Mouse X", KeyBindModel.Invert(alt, -3f), alt), "mouse left " + alt);
            Eq("Mouse down", KeyBindModel.AxisName("Mouse Y", KeyBindModel.Invert(alt, -3f), alt), "mouse down " + alt);
        }
        Eq(false, KeyBindModel.Bindable("JoystickButton0"), "no pad buttons");
        Eq(false, KeyBindModel.Bindable("Escape"), "Esc cancels");
        Eq(true, KeyBindModel.Bindable("Mouse3"), "mouse buttons");

        var now = new ScreenSize(1280, 720);
        var l = ScreenSizeModel.List(new[] { new ScreenSize(640, 480), new ScreenSize(1280, 720), new ScreenSize(1920, 1080), new ScreenSize(1920, 1080), new ScreenSize(1920, 1200) }, now);
        Eq("1920 × 1200,1920 × 1080,1280 × 720", string.Join(",", l.Select(x => x.ToString()).ToArray()), "once each, largest first");
        Eq("640 × 480", ScreenSizeModel.List(new ScreenSize[0], new ScreenSize(640, 480))[0].ToString(), "the size in use always shows");
        Eq(true, ScreenSizeModel.SameShape(new ScreenSize(1366, 768), 1920, 1080), "1366 is 16:9");
        Eq(false, ScreenSizeModel.SameShape(new ScreenSize(1920, 1200), 1920, 1080), "16:10 is another shape");

        // Nothing opens the game's options or save page any more.
        foreach (var f in Directory.GetFiles(src, "*.cs"))
            foreach (var bad in new[] { "Options.Show()", ".SaveGameConfig()" })
                if (File.ReadAllText(f).Contains(bad)) Eq("", Path.GetFileName(f) + " " + bad, "old screen");
        Console.WriteLine("KeyBind: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
