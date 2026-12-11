using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using RavenfieldController;

// UX-02 0.76.1.1: the save guard and partial-Apply recovery, on a real BepInEx ConfigFile in a temp folder with the
// production Harmony patch (ConfigFileSavePatch) applied. Checks what reaches the file, not only memory.
static class SettingsGuardTests
{
    static string FileValue(string path, string key)
    {
        foreach (var line in File.ReadAllLines(path))
        {
            var t = line.Trim();
            if (t.StartsWith(key + " = ")) return t.Substring(key.Length + 3);
        }
        return null;
    }

    public static int Run()
    {
        int run = 0, failed = 0;
        Action<object, object, string> eq = (w, g, what) => { run++; if (!Equals(w, g)) { failed++; Console.WriteLine("FAIL SettingsGuard " + what + ": want " + w + " got " + g); } };
        var ctx = SettingsContext.Frontend;
        string dir = Path.Combine(Path.GetTempPath(), "rr-guard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "test.cfg");
        var harmony = new Harmony("test.settings.guard");
        var oldDraft = Setting.Draft;
        try
        {
            harmony.PatchAll(typeof(ConfigFileSavePatch));
            var cfg = new ConfigFile(path, true);
            var dz = cfg.Bind("Sticks", "Deadzone", 0.15f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 0.5f)));
            var swap = cfg.Bind("Sticks", "SwapSticks", false, "");
            var front = cfg.Bind("Interface", "ReloadedFrontend", true, "");
            var fav = cfg.Bind("Game", "FavoriteMaps", "a", "");
            cfg.Save();
            cfg.SaveOnConfigSet = false;   // what SettingsSession.Begin does
            ConfigSaveGuard.Target = cfg;

            var sDz = ModSettings.From(dz); var sSwap = ModSettings.From(swap); var sFront = ModSettings.From(front);
            var d = new SettingsDraft { Policy = s => SettingsMeta.PreviewOf(s.Id), Bypass = s => SettingsMeta.ScopeOf(s.Id) == SettingScope.UiState };
            Setting.Draft = d;

            eq(false, ConfigSaveGuard.Guards(cfg), "no guard while clean");
            sDz.TrySet(0.3f, ctx); sSwap.TrySet(true, ctx); sFront.TrySet(false, ctx);
            eq(3, d.Count, "three pending");
            eq(0.3f, dz.Value, "live preview in memory");
            eq(true, front.Value, "deferred not in memory");
            eq(true, ConfigSaveGuard.Guards(cfg), "guard while dirty");

            // SilentSet does not raise SettingChanged.
            int changed = 0; EventHandler<SettingChangedEventArgs> h = (o, e) => changed++;
            cfg.SettingChanged += h;
            ConfigSaveGuard.SilentSet(dz, 0.3f);
            eq(0, changed, "silent set fires no SettingChanged");
            cfg.SettingChanged -= h;

            // Another system saves explicitly while Settings is dirty.
            fav.Value = "b";
            cfg.Save();
            eq("0.15", FileValue(path, "Deadzone"), "explicit save writes committed live value");
            eq("false", FileValue(path, "SwapSticks"), "explicit save writes committed toggle");
            eq("true", FileValue(path, "ReloadedFrontend"), "explicit save writes committed deferred value");
            eq("b", FileValue(path, "FavoriteMaps"), "explicit save keeps the other system's change");
            eq(0.3f, dz.Value, "memory keeps the preview after a guarded save");
            eq(true, swap.Value, "memory keeps the toggle preview");
            eq(3, d.Count, "draft intact after a guarded save");

            // Another system with save-on-set turned back on (a set triggers Save internally).
            cfg.SaveOnConfigSet = true;
            fav.Value = "c";
            cfg.SaveOnConfigSet = false;
            eq("c", FileValue(path, "FavoriteMaps"), "auto save writes the other change");
            eq("0.15", FileValue(path, "Deadzone"), "auto save still holds committed value");

            // Unexpected termination now: what a fresh launch would read.
            var crash = new ConfigFile(path, false);
            var cDz = crash.Bind("Sticks", "Deadzone", 0.15f, "");
            var cSwap = crash.Bind("Sticks", "SwapSticks", false, "");
            eq(0.15f, cDz.Value, "after a crash: committed deadzone");
            eq(false, cSwap.Value, "after a crash: committed toggle");

            // Discard: previews back, other data untouched.
            d.Discard();
            eq(0.15f, dz.Value, "discard restores live value");
            eq(false, swap.Value, "discard restores toggle");
            eq(true, front.Value, "discard leaves deferred as committed");
            eq("c", fav.Value, "discard leaves unrelated memory");
            cfg.Save();
            eq("c", FileValue(path, "FavoriteMaps"), "discard leaves unrelated stored data");
            eq(false, ConfigSaveGuard.Guards(cfg), "guard off after discard");

            // Apply: new values reach the file.
            sDz.TrySet(0.25f, ctx); sFront.TrySet(false, ctx);
            ConfigSaveGuard.Applying = true;
            try
            {
                d.WriteDeferred();
                var rep = ApplyRunner.Run(new List<ApplyStep> { new ApplyStep { Name = "cfg", Write = () => cfg.Save(), Rollback = () => cfg.Save() } },
                    () => { d.RevertDeferred(); ConfigSaveGuard.Applying = false; });
                eq(true, rep.Ok, "apply ok");
            }
            finally { ConfigSaveGuard.Applying = false; }
            d.Commit();
            eq("0.25", FileValue(path, "Deadzone"), "apply writes live value");
            eq("false", FileValue(path, "ReloadedFrontend"), "apply writes deferred value");
            eq(0, d.Count, "draft empty after apply");

            // Partial Apply failure: the config file was written, the profile failed. Both go back to committed,
            // the draft stays, and the report says so.
            string profile = Path.Combine(dir, "profile.txt");
            File.WriteAllText(profile, "Sticks\tDeadzone\t0.25");
            bool failProfile = true;
            Action writeProfile = () =>
            {
                if (failProfile) throw new IOException("disk full");
                File.WriteAllText(profile, "Sticks\tDeadzone\t" + ConfigSaveGuard_Committed(d, sDz, dz));
            };
            sDz.TrySet(0.4f, ctx); sFront.TrySet(true, ctx);
            ApplyReport r;
            ConfigSaveGuard.Applying = true;
            try
            {
                d.WriteDeferred();
                r = ApplyRunner.Run(new List<ApplyStep>
                {
                    new ApplyStep { Name = "cfg", Write = () => cfg.Save(), Rollback = () => cfg.Save() },
                    new ApplyStep { Name = "profile", Write = () => writeProfile(), Rollback = () => { failProfile = false; writeProfile(); } },
                    new ApplyStep { Name = "native", Write = () => { throw new Exception("must not run"); } },
                }, () => { d.RevertDeferred(); ConfigSaveGuard.Applying = false; });
            }
            finally { ConfigSaveGuard.Applying = false; }
            eq(false, r.Ok, "partial: not ok");
            eq("profile", r.Failed, "partial: failed step named");
            eq("cfg", string.Join(",", r.Written.ToArray()), "partial: only cfg written");
            eq("profile,cfg", string.Join(",", r.RolledBack.ToArray()), "partial: rolled back in reverse");
            eq(true, r.Clean, "partial: clean rollback");
            eq("0.25", FileValue(path, "Deadzone"), "partial: cfg file back to committed");
            eq("false", FileValue(path, "ReloadedFrontend"), "partial: deferred file value back to committed");
            eq("Sticks\tDeadzone\t0.25", File.ReadAllText(profile), "partial: profile holds committed");
            eq(2, d.Count, "partial: draft kept");
            eq(0.4f, dz.Value, "partial: preview still shown");
            eq(false, front.Value, "partial: deferred memory back to committed");

            // A rollback that fails is reported, not hidden.
            var r2 = ApplyRunner.Run(new List<ApplyStep>
            {
                new ApplyStep { Name = "a", Write = () => { }, Rollback = () => { throw new IOException("locked"); } },
                new ApplyStep { Name = "b", Write = () => { throw new IOException("x"); }, Rollback = () => { } },
            }, null);
            eq(false, r2.Clean, "rollback failure: not clean");
            eq("a", string.Join(",", r2.RollbackFailed.ToArray()), "rollback failure named");
            eq("x", r2.Error, "error kept");
            var r3 = ApplyRunner.Run(new List<ApplyStep> { new ApplyStep { Name = "a", Write = () => { throw new Exception("first"); }, Rollback = () => { } } }, () => { throw new Exception("mem"); });
            eq(true, r3.Error.Contains("mem"), "prepare failure reported");
            eq("a", string.Join(",", r3.RolledBack.ToArray()), "rollback still runs after prepare failure");

            // Session over: saves are normal again.
            d.Discard();
            Setting.Draft = null;
            cfg.SaveOnConfigSet = true;
            eq(false, ConfigSaveGuard.Guards(cfg), "no guard after the session");
            dz.Value = 0.35f;
            eq("0.35", FileValue(path, "Deadzone"), "normal save-on-set restored");

            // Another config file is never guarded.
            var other = new ConfigFile(Path.Combine(dir, "other.cfg"), true);
            Setting.Draft = d; sDz.TrySet(0.1f, ctx);
            eq(false, ConfigSaveGuard.Guards(other), "other config files pass through");
            eq(true, ConfigSaveGuard.Guards(cfg), "own file guarded again in a new dirty session");
            d.Discard();
        }
        catch (Exception e) { failed++; Console.WriteLine("FAIL SettingsGuard threw: " + e); }
        finally
        {
            Setting.Draft = oldDraft; ConfigSaveGuard.Target = null; ConfigSaveGuard.Applying = false;
            harmony.UnpatchSelf();
            try { Directory.Delete(dir, true); } catch { }
        }
        Console.WriteLine("SettingsGuard: " + (run - failed) + "/" + run);
        return failed;
    }

    // What Profiles.Save writes for a key while a guarded save is in progress (the committed value when dirty).
    static string ConfigSaveGuard_Committed(SettingsDraft d, Setting s, ConfigEntry<float> e)
    {
        string v = null;
        ConfigSaveGuard.WithCommitted(ConfigSaveGuard.Applying ? null : d, () => v = e.GetSerializedValue());
        return v;
    }
}
