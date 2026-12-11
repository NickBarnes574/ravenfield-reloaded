// Tests for the shared settings registry (SettingsCore.cs) and Reloaded's config adapter (ModSettings.cs),
// including saving and reloading through a real BepInEx ConfigFile. Run: ./tests/run.sh
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using RavenfieldController;

enum TestPress { Hold, Toggle }

static class SettingsTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }

    static Setting Num(double min, double max, object def, bool whole = false, bool range = true)
    {
        object v = def;
        return new Setting { Id = "t." + Guid.NewGuid(), Kind = SettingKind.Number, Min = min, Max = max, HasRange = range, Whole = whole, Default = def, Get = () => v, Set = x => v = x };
    }

    public static int Run(string src)
    {
        // ---------- numbers ----------
        var f = Num(0, 10, 1.5f);
        Eq(0.1, f.StepSize, "float 0-10 step");
        f.TryChange(1, SettingsContext.Frontend); Eq(1.6f, (float)f.Value, "float step up");
        Eq(10f, (float)f.Validate(20f), "clamp high");
        Eq(0f, (float)f.Validate(-3f), "clamp low");
        Eq(1.5f, (float)f.Validate(float.NaN), "NaN -> default");
        Eq(1.5f, (float)f.Validate("junk"), "junk -> default");
        f.Set(10f); f.TryChange(1, SettingsContext.Frontend); Eq(10f, (float)f.Value, "stays at max");
        var big = Num(10, 400, 200f);
        Eq(5.0, big.StepSize, "wide range steps by 5");
        var i = Num(0, 60, 15, whole: true); i.Step = 1;
        i.TryChange(-1, SettingsContext.Frontend); Eq(14, (int)i.Value, "int step");
        Eq(60, (int)i.Validate(99), "int clamp");
        Eq(3, (int)i.Validate(2.6), "int rounds");
        Eq(true, Num(0, 1, 0.5f).Equal(0.5f, 0.501f), "near-equal floats count as equal");
        Eq(false, Num(0, 1, 0.5f).Equal(0.5f, 0.6f), "different floats");

        // ---------- toggles and choices ----------
        bool b = false;
        var t = new Setting { Id = "t.toggle", Kind = SettingKind.Toggle, Default = true, Get = () => b, Set = x => b = (bool)x };
        Eq(false, t.IsDefault, "toggle not default");
        t.TryChange(-1, SettingsContext.Frontend); Eq(true, b, "toggle flips either way");
        Eq("On", t.Text, "toggle text");
        object c = TestPress.Toggle;
        var ch = new Setting { Id = "t.choice", Kind = SettingKind.Choice, Options = new object[] { TestPress.Hold, TestPress.Toggle }, OptionNames = new[] { "Hold", "Toggle" }, Default = TestPress.Hold, Get = () => c, Set = x => c = x };
        ch.TryChange(1, SettingsContext.Frontend); Eq(TestPress.Hold, (TestPress)c, "choice wraps right");
        ch.TryChange(-1, SettingsContext.Frontend); Eq(TestPress.Toggle, (TestPress)c, "choice wraps left");
        Eq(TestPress.Hold, (TestPress)ch.Validate(7), "unknown choice -> default");
        Eq(true, ch.TryReset(SettingsContext.Frontend), "reset changes value");
        Eq(false, ch.TryReset(SettingsContext.Frontend), "reset at default does nothing");

        // ---------- availability ----------
        var menu = Num(0, 1, 0.5f); menu.Where = SettingWhere.MenuOnly;
        Eq(false, menu.TryChange(1, SettingsContext.InMatch), "menu-only blocked in match");
        Eq(0.5f, (float)menu.Value, "blocked change leaves value");
        string why; menu.CanChange(SettingsContext.InMatch, out why);
        Eq(true, why != null && why.Length > 0, "blocked change has a reason");
        Eq(true, menu.TryChange(1, SettingsContext.Frontend), "menu-only allowed in menu");
        var spawn = Num(0, 1, 0.5f); spawn.TakesEffect = SettingTakesEffect.NextSpawn;
        Eq("Applies when you next deploy.", spawn.EffectNote(SettingsContext.InMatch), "next-spawn note in match");
        Eq("", spawn.EffectNote(SettingsContext.Frontend), "no note in menu");

        // ---------- registry ----------
        var reg = new SettingsRegistry();
        reg.Add(new Setting { Id = "a", Category = "X", Group = "G1" });
        reg.Add(new Setting { Id = "b", Category = "X", Group = "G2" });
        reg.Add(new Setting { Id = "c", Category = "X", Group = "G1", Advanced = true });
        bool threw = false; try { reg.Add(new Setting { Id = "a" }); } catch (ArgumentException) { threw = true; }
        Eq(true, threw, "duplicate id refused");
        Eq("a,b", string.Join(",", reg.InCategory("X", false).Select(s => s.Id).ToArray()), "advanced hidden");
        Eq("a,c,b", string.Join(",", reg.InCategory("X", true).Select(s => s.Id).ToArray()), "grouped in first-seen order");

        // ---------- Reloaded config through BepInEx ----------
        string dir = Path.Combine(Path.GetTempPath(), "rf-settings-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "BepInEx", "config"));
        typeof(BepInEx.Paths).GetMethod("SetExecutablePath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            .Invoke(null, new object[] { Path.Combine(dir, "game.x86_64"), Path.Combine(dir, "BepInEx"), dir, null });
        string file = Path.Combine(dir, "test.cfg");
        // An existing config from an older version, with values the player changed.
        File.WriteAllText(file, "[Look]\nYawSpeed = 250\nResponseCurve = 3\n\n[Controls]\nAimButton = Toggle\nGrenadeSlot = false\n");
        Func<ConfigFile> load = () =>
        {
            var cfg = new ConfigFile(file, false);
            cfg.Bind("Look", "YawSpeed", 200f, new ConfigDescription("Yaw", new AcceptableValueRange<float>(30f, 600f)));
            cfg.Bind("Look", "ResponseCurve", 2.2f, new ConfigDescription("Curve", new AcceptableValueRange<float>(1f, 4f)));
            cfg.Bind("Controls", "AimButton", TestPress.Hold, "Aim");
            cfg.Bind("Controls", "GrenadeSlot", true, "Grenade slot");
            cfg.Bind("Controls", "WheelHoldTime", 0.22f, "No range");
            cfg.Bind("Interface", "MenuMusicVolume", 0.8f, new ConfigDescription("Music", new AcceptableValueRange<float>(0f, 1f)));
            cfg.Bind("Interface", "ReloadedFrontend", true, "Frontend");
            cfg.Bind("Camera", "HeliAimFOV", 0f, new ConfigDescription("Zoom", new AcceptableValueRange<float>(0f, 60f)));
            cfg.Bind("Camera", "HelicopterCamFOV", 0f, new ConfigDescription("FOV", new AcceptableValueRange<float>(0f, 150f)));
            cfg.Bind("Camera", "ArmoredCamFirstPersonFOV", 5f, new ConfigDescription("FP", new AcceptableValueRange<float>(-30f, 30f)));
            cfg.Bind("Camera", "ArmoredCamDistance", 0.9f, new ConfigDescription("D", new AcceptableValueRange<float>(0.3f, 3f)));
            cfg.Bind("Game", "FavoriteMaps", "", "Stored data");
            cfg.Bind("Debug", "ShowOverlay", false, "Debug");
            return cfg;
        };
        var c1 = load();
        var r1 = new SettingsRegistry();
        ModSettings.Register(r1, c1);
        Eq(250f, (float)r1.Find("Look.YawSpeed").Value, "existing value kept");
        Eq(TestPress.Toggle, (TestPress)r1.Find("Controls.AimButton").Value, "existing enum kept");
        Eq(null, r1.Find("Game.FavoriteMaps"), "stored strings not shown");
        Eq(null, r1.Find("Debug.ShowOverlay"), "debug section not shown");
        Eq("AIMING", r1.Find("Look.YawSpeed").Category, "Look -> AIMING");
        Eq("AUDIO & MUSIC", r1.Find("Interface.MenuMusicVolume").Category, "menu music -> AUDIO & MUSIC");
        Eq("INTERFACE", r1.Find("Interface.ReloadedFrontend").Category, "interface");
        Eq(true, r1.Find("Look.ResponseCurve").Advanced, "advanced flag");
        Eq(SettingTakesEffect.NextSpawn, r1.Find("Controls.GrenadeSlot").TakesEffect, "grenade slot next spawn");
        Eq(SettingWhere.MenuOnly, r1.Find("Interface.ReloadedFrontend").Where, "frontend toggle menu-only");
        Eq(null, r1.Find("Camera.HeliAimFOV"), "pre-CAM-3 camera rows hidden");
        Eq("Game default", r1.Find("Camera.HelicopterCamFOV").Text, "type FOV 0 text");
        Eq("Third-person FOV", r1.Find("Camera.HelicopterCamFOV").Label, "camera label without type");
        Eq("Helicopter", r1.Find("Camera.HelicopterCamFOV").Group, "camera group = type");
        Eq("Native +5°", r1.Find("Camera.ArmoredCamFirstPersonFOV").Text, "first-person offset text");
        Eq("90%", r1.Find("Camera.ArmoredCamDistance").Text, "distance as %");
        CameraModel.EditingType = () => VehCategory.Armored;
        Eq(false, r1.Find("Camera.HelicopterCamFOV").Visible(), "other type's rows hidden");
        Eq(true, r1.Find("Camera.ArmoredCamDistance").Visible(), "edited type's rows shown");
        CameraModel.EditingType = () => VehCategory.Helicopter;
        Eq("Yaw Speed", r1.Find("Look.YawSpeed").Label, "label");
        Eq(1.0, r1.Find("Controls.WheelHoldTime").Max, "float without range is 0-1 (as before)");

        // Change through the registry, save, reload: same values come back.
        r1.Find("Look.YawSpeed").TryChange(1, SettingsContext.Frontend);
        r1.Find("Controls.AimButton").TryChange(1, SettingsContext.Frontend);
        r1.Find("Interface.MenuMusicVolume").TrySet(5f, SettingsContext.Frontend);
        Eq(1, r1.ResetCategory("CONTROLS", SettingsContext.Frontend), "reset category resets only changed ones there");
        c1.Save();
        var c2 = load(); var r2 = new SettingsRegistry(); ModSettings.Register(r2, c2);
        Eq(255f, (float)r2.Find("Look.YawSpeed").Value, "saved number reloads");
        Eq(TestPress.Hold, (TestPress)r2.Find("Controls.AimButton").Value, "reset enum reloads");
        Eq(true, (bool)r2.Find("Controls.GrenadeSlot").Value, "reset bool reloads");
        Eq(1f, (float)r2.Find("Interface.MenuMusicVolume").Value, "validated value saved");
        Eq(3f, (float)r2.Find("Look.ResponseCurve").Value, "untouched value survives a save");
        Directory.Delete(dir, true);

        // ---------- every config section in the source is shown or deliberately hidden ----------
        foreach (var path in Directory.GetFiles(src, "*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(path), "Bind\\(\"([A-Za-z]+)\", \"([A-Za-z0-9]+)\""))
            {
                string sec = m.Groups[1].Value, key = m.Groups[2].Value;
                bool ok = ModSettings.CategoryOf(sec, key) != null || ModSettings.HiddenSections.Contains(sec) || ModSettings.HiddenKeys.Contains(sec + "." + key);
                if (!ok) Eq("a category", "none", "config " + sec + "." + key + " has no settings category");
                else run++;
            }

        Console.WriteLine("Settings: " + (failed == 0 ? run + " checks passed" : failed + " of " + run + " checks FAILED"));
        return failed;
    }
}
