using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using RavenfieldController;

// UX-02 B2 (0.76.2): controller profile schema 2 and the one-time migration, on synthetic fixtures in a temp folder
// with a real BepInEx ConfigFile. Covers interruption at every stage, idempotence, validation before the marker,
// partial v2 files, rollback from the backup, and runtime switching / unplugging / missing / corrupt / off-on / dirty.
static class ProfileMigrationTests
{
    enum TestPress { Hold, Toggle }

    sealed class Fixture
    {
        public string Root, ConfigDir, CfgPath, ProfDir;
        public ConfigFile Cfg;
        public ConfigEntry<int> Schema;
        public ProfileStore.NativeToggles Native = new ProfileStore.NativeToggles { Crouch = true };
        public Func<string, string, bool> ValidOverride;

        public static readonly string[] Pad = { "Look.YawSpeed", "Look.InvertY", "Sticks.Deadzone", "Controls.AimButton", "Controls.CrouchButton", "Controls.SprintAutoHold" };

        public Fixture(bool withProfiles)
        {
            Root = Path.Combine(Path.GetTempPath(), "rr-mig-" + Guid.NewGuid().ToString("N"));
            ConfigDir = Path.Combine(Root, "config");
            Directory.CreateDirectory(ConfigDir);
            CfgPath = Path.Combine(ConfigDir, "test.controller.cfg");
            ProfDir = Path.Combine(ConfigDir, "test.profiles");
            Cfg = new ConfigFile(CfgPath, true);
            Cfg.Bind("Look", "YawSpeed", 1.5f, "");
            Cfg.Bind("Look", "InvertY", false, "");
            Cfg.Bind("Sticks", "Deadzone", 0.15f, "");
            Cfg.Bind("Controls", "AimButton", TestPress.Hold, "");
            Cfg.Bind("Controls", "CrouchButton", TestPress.Hold, "");
            Cfg.Bind("Controls", "SprintAutoHold", false, "");
            Cfg.Bind("Game", "FavoriteMaps", "Island|Canyon", "");
            Cfg.Bind("Hud", "Preset", "Standard", "");
            Schema = Cfg.Bind("Profiles", "Schema", 1, "");
            Cfg.Save();
            File.WriteAllText(Path.Combine(ConfigDir, "vehicle-cameras.json"), "{\"veh\":{\"d\":1.2}}");
            if (!withProfiles) return;
            Directory.CreateDirectory(ProfDir);
            // Schema 1: whole config minus a few sections, no header.
            File.WriteAllLines(Path.Combine(ProfDir, "Pad_A.txt"), new[]
            {
                "Look\tYawSpeed\t2", "Look\tInvertY\ttrue", "Sticks\tDeadzone\t0.2", "Controls\tAimButton\tHold", "Controls\tCrouchButton\tHold",
                "Controls\tSprintAutoHold\tfalse", "Game\tFavoriteMaps\tOld|List", "Hud\tPreset\tMinimal",
            });
            File.WriteAllLines(Path.Combine(ProfDir, "Pad_B.txt"), new[]
            {
                "Look\tYawSpeed\t3", "Sticks\tDeadzone\tabc", "this line is broken", "Controls\tCrouchButton\tToggle", "Controls\tAimButton\tToggle",
            });
            File.WriteAllLines(Path.Combine(ProfDir, "Pad_C.txt"), new[] { "Look\tYawSpeed\t4" });
        }

        public bool IsPad(string id) => Pad.Contains(id);

        public bool Valid(string sk, string v)
        {
            if (ValidOverride != null && !ValidOverride(sk, v)) return false;
            int t = sk.IndexOf('\t');
            var def = new ConfigDefinition(sk.Substring(0, t), sk.Substring(t + 1));
            if (!Cfg.ContainsKey(def)) return false;
            try { TomlTypeConverter.ConvertToValue(v, Cfg[def].SettingType); return true; } catch { return false; }
        }

        public Dictionary<string, string> Current()
        {
            var d = new Dictionary<string, string>();
            foreach (var k in Cfg.Keys) d[ProfileStore.KeyOf(k.Section, k.Key)] = Cfg[k].GetSerializedValue();
            return d;
        }

        public void ApplyRows(Dictionary<string, string> rows)
        {
            foreach (var kv in rows)
            {
                int t = kv.Key.IndexOf('\t');
                var def = new ConfigDefinition(kv.Key.Substring(0, t), kv.Key.Substring(t + 1));
                if (Cfg.ContainsKey(def)) Cfg[def].SetSerializedValue(kv.Value);
            }
        }

        public MigrationEnv Env(int failAt, string stamp)
        {
            return new MigrationEnv
            {
                ConfigDir = ConfigDir, ConfigFile = CfgPath, ProfilesDir = ProfDir,
                ExtraFiles = new[] { Path.Combine(ConfigDir, "vehicle-cameras.json") },
                Stamp = stamp, Native = Native, IsPad = IsPad, Valid = Valid,
                CurrentPad = Current, ApplyToConfig = ApplyRows, SaveConfig = () => Cfg.Save(),
                MarkerDone = () => Schema.Value >= 2, WriteMarker = () => { Schema.Value = 2; Cfg.Save(); },
                NativeJson = () => "{\"ToggleCrouch\": " + (Native.Crouch ? 1 : 0) + "}\n",
                FailAt = failAt,
            };
        }

        public string Snapshot()
        {
            var parts = new List<string>();
            if (Directory.Exists(ProfDir))
                foreach (var f in Directory.GetFiles(ProfDir).OrderBy(x => x, StringComparer.Ordinal))
                    parts.Add(Path.GetFileName(f) + ":" + File.ReadAllText(f));
            var c = Current();
            foreach (var k in c.Keys.OrderBy(x => x, StringComparer.Ordinal)) if (!k.StartsWith("Profiles")) parts.Add(k + "=" + c[k]);
            return string.Join("|", parts.ToArray());
        }

        public void Reopen() { Cfg = new ConfigFile(CfgPath, true); Rebind(); }   // what a fresh launch reads
        void Rebind()
        {
            Cfg.Bind("Look", "YawSpeed", 1.5f, ""); Cfg.Bind("Look", "InvertY", false, ""); Cfg.Bind("Sticks", "Deadzone", 0.15f, "");
            Cfg.Bind("Controls", "AimButton", TestPress.Hold, ""); Cfg.Bind("Controls", "CrouchButton", TestPress.Hold, "");
            Cfg.Bind("Controls", "SprintAutoHold", false, ""); Cfg.Bind("Game", "FavoriteMaps", "Island|Canyon", ""); Cfg.Bind("Hud", "Preset", "Standard", "");
            Schema = Cfg.Bind("Profiles", "Schema", 1, "");
        }

        public void Dispose() { try { Directory.Delete(Root, true); } catch { } }
    }

    static Dictionary<string, string> Read(string path) => ProfileStore.Parse(File.ReadAllLines(path)).Values;

    public static int Run()
    {
        int run = 0, failed = 0;
        Action<object, object, string> eq = (w, g, what) => { run++; if (!Equals(w, g)) { failed++; Console.WriteLine("FAIL ProfileMigration " + what + ": want " + w + " got " + g); } };
        var all = new List<Fixture>();
        try
        {
            // Parse / format.
            var p = ProfileStore.Parse(new[] { ProfileStore.Header, "A\tB\t1", "bad", "# note", "C\tD\tx\ty" });
            eq(2, p.Schema, "header = schema 2"); eq(1, p.Values.Count, "one good row"); eq(2, p.BadLines, "bad lines counted");
            eq(1, ProfileStore.Parse(new[] { "A\tB\t1" }).Schema, "no header = schema 1");
            eq(ProfileStore.Header, ProfileStore.Format(new Dictionary<string, string> { { "A\tB", "1" } })[0], "format writes header");
            eq("Look.YawSpeed", ProfileStore.IdOf("Look\tYawSpeed"), "id of key");
            var eff = ProfileStore.Effective(new Dictionary<string, string> { { ProfileStore.AimKey, "Hold" } }, new ProfileStore.NativeToggles { Aim = true, Sprint = true });
            eq("Toggle", eff[ProfileStore.AimKey], "native aim on -> pad toggle");
            eq("true", eff[ProfileStore.SprintKey], "native sprint on -> auto hold");
            eq(false, eff.ContainsKey(ProfileStore.CrouchKey), "native crouch off -> untouched");

            // 1. Clean migration.
            var f = new Fixture(true); all.Add(f);
            var r = ProfileMigration.Run(f.Env(-1, "T1"));
            eq(true, r.Ok, "clean: ok " + r.Error);
            eq(2, f.Schema.Value, "clean: marker");
            eq(3, r.Profiles, "clean: 3 profiles");
            string bdir = Path.Combine(f.ConfigDir, ProfileStore.BackupPrefix + "T1");
            eq(true, File.Exists(Path.Combine(bdir, "test.controller.cfg")), "backup: cfg");
            eq(3, Directory.GetFiles(Path.Combine(bdir, "profiles")).Length, "backup: 3 v1 profiles");
            eq(true, File.Exists(Path.Combine(bdir, "vehicle-cameras.json")), "backup: vehicle cameras");
            eq(true, File.Exists(Path.Combine(bdir, "native.json")), "backup: native.json");
            eq(true, File.Exists(Path.Combine(bdir, "RESTORE.txt")), "backup: restore notes");
            eq(true, File.Exists(Path.Combine(bdir, ProfileStore.BackupComplete)), "backup: complete");
            eq(true, File.Exists(Path.Combine(bdir, ProfileStore.BackupUsed)), "backup: marked used");
            eq(4, Directory.GetFiles(f.ProfDir, "*.txt").Length, "live: 3 profiles + shared");
            var a = Read(Path.Combine(f.ProfDir, "Pad_A.txt"));
            eq(6, a.Count, "A: only pad rows");
            eq(false, a.ContainsKey("Game\tFavoriteMaps"), "A: favorites not in profile");
            eq(false, a.ContainsKey("Hud\tPreset"), "A: HUD not in profile");
            eq("2", a["Look\tYawSpeed"], "A: yaw kept");
            eq("Toggle", a["Controls\tCrouchButton"], "A: crouch = effective toggle (native on)");
            eq("Hold", a["Controls\tAimButton"], "A: aim hold kept (native off)");
            var b = Read(Path.Combine(f.ProfDir, "Pad_B.txt"));
            eq(false, b.ContainsKey("Sticks\tDeadzone"), "B: bad value dropped");
            eq("Toggle", b["Controls\tAimButton"], "B: aim toggle kept");
            var c = Read(Path.Combine(f.ProfDir, "Pad_C.txt"));
            eq("Toggle", c["Controls\tCrouchButton"], "C: missing crouch row gets effective toggle");
            var sh = Read(Path.Combine(f.ProfDir, "_shared.txt"));
            eq(6, sh.Count, "shared: all pad rows");
            eq("Toggle", sh["Controls\tCrouchButton"], "shared: crouch effective");
            eq("Toggle", f.Cfg[new ConfigDefinition("Controls", "CrouchButton")].GetSerializedValue(), "config: crouch effective");
            eq("Island|Canyon", f.Cfg[new ConfigDefinition("Game", "FavoriteMaps")].GetSerializedValue(), "config: favorites untouched");
            eq(ProfileStore.Header, File.ReadAllLines(Path.Combine(f.ProfDir, "Pad_A.txt"))[0], "live file has header");
            eq(false, Directory.Exists(f.ProfDir + ".v2-staging"), "no staging left");
            eq(false, Directory.Exists(f.ProfDir + ".v1-old"), "no old folder left");
            string cleanSnap = f.Snapshot();

            // 2. Idempotent: a second run does nothing.
            var r2 = ProfileMigration.Run(f.Env(-1, "T2"));
            eq(false, r2.Ran, "rerun: skipped by marker");
            eq(cleanSnap, f.Snapshot(), "rerun: nothing changed");
            eq(1, Directory.GetDirectories(f.ConfigDir, ProfileStore.BackupPrefix + "*").Length, "rerun: no second backup");

            // 3. Interrupted at every stage, then the next launch finishes: same result as a clean run, original backup.
            foreach (int stage in new[] { 0, 1, 2, 3, 99, 4, 5 })
            {
                var g = new Fixture(true); all.Add(g);
                var ri = ProfileMigration.Run(g.Env(stage, "S1"));
                eq(false, ri.Ok, "stage " + stage + ": fails");
                eq(1, g.Schema.Value, "stage " + stage + ": no marker");
                g.Reopen();   // a fresh launch reads the files
                eq(1, g.Schema.Value, "stage " + stage + ": still no marker after relaunch");
                var rf = ProfileMigration.Run(g.Env(-1, "S2"));
                eq(true, rf.Ok, "stage " + stage + ": resumes ok " + rf.Error);
                eq(cleanSnap, g.Snapshot(), "stage " + stage + ": same result as a clean run");
                var backs = Directory.GetDirectories(g.ConfigDir, ProfileStore.BackupPrefix + "*");
                eq(1, backs.Length, "stage " + stage + ": one backup");
                var orig = File.ReadAllText(Path.Combine(backs[0], "profiles", "Pad_A.txt"));
                eq(true, orig.Contains("FavoriteMaps") && !orig.StartsWith("#"), "stage " + stage + ": backup holds the original v1 file");
                eq(true, File.ReadAllText(Path.Combine(backs[0], "test.controller.cfg")).Contains("CrouchButton = Hold"), "stage " + stage + ": backup holds the original config");
            }

            // 4. A partial backup (no BACKUP-COMPLETE) is discarded and redone.
            var h = new Fixture(true); all.Add(h);
            Directory.CreateDirectory(Path.Combine(h.ConfigDir, ProfileStore.BackupPrefix + "P0"));
            File.WriteAllText(Path.Combine(h.ConfigDir, ProfileStore.BackupPrefix + "P0", "junk"), "x");
            eq(true, ProfileMigration.Run(h.Env(-1, "P1")).Ok, "partial backup: ok");
            eq(false, Directory.Exists(Path.Combine(h.ConfigDir, ProfileStore.BackupPrefix + "P0")), "partial backup removed");

            // 5. Partial v2 files with no marker never cause a skip.
            var k = new Fixture(true); all.Add(k);
            File.WriteAllLines(Path.Combine(k.ProfDir, "Pad_A.txt"), new[] { ProfileStore.Header, "Look\tYawSpeed\t9" });
            Directory.CreateDirectory(k.ProfDir + ".v2-staging");
            File.WriteAllLines(Path.Combine(k.ProfDir + ".v2-staging", "Pad_Z.txt"), new[] { ProfileStore.Header });
            var rk = ProfileMigration.Run(k.Env(-1, "K1"));
            eq(true, rk.Ran && rk.Ok, "partial v2: migration ran");
            eq("9", Read(Path.Combine(k.ProfDir, "Pad_A.txt"))["Look\tYawSpeed"], "partial v2: schema-2 rows kept");
            eq("Hold", Read(Path.Combine(k.ProfDir, "Pad_B.txt")).ContainsKey("Controls\tCrouchButton") ? "Hold" : "?", "partial v2: others migrated");
            eq(false, File.Exists(Path.Combine(k.ProfDir, "Pad_Z.txt")), "partial v2: stale staging file not carried over");

            // 6. Validation failure before the marker: no marker, files left for the next launch to redo.
            var v = new Fixture(true); all.Add(v);
            int seen = 0;
            v.ValidOverride = (sk, val) => !(sk == "Look\tYawSpeed" && val == "2" && ++seen > 1);   // passes the build, fails validation
            var rv = ProfileMigration.Run(v.Env(-1, "V1"));
            eq(false, rv.Ok, "validation: fails");
            eq("validate", rv.Stage, "validation: stage named");
            eq(1, v.Schema.Value, "validation: no marker");
            eq(true, File.ReadAllText(Path.Combine(v.ProfDir, "Pad_A.txt")).Contains("FavoriteMaps"), "validation: live v1 files untouched");
            v.ValidOverride = null;
            eq(true, ProfileMigration.Run(v.Env(-1, "V2")).Ok, "validation: next launch succeeds");

            // 7. Fresh install (no profiles) and native toggles all off.
            var n = new Fixture(false); all.Add(n);
            n.Native = new ProfileStore.NativeToggles();
            eq(true, ProfileMigration.Run(n.Env(-1, "N1")).Ok, "fresh: ok");
            eq(1, Directory.GetFiles(n.ProfDir, "*.txt").Length, "fresh: only shared");
            eq("Hold", Read(Path.Combine(n.ProfDir, "_shared.txt"))["Controls\tCrouchButton"], "native off: crouch row kept");

            // 8. Rollback by the RESTORE steps gives back the original files byte for byte.
            var rb = new Fixture(true); all.Add(rb);
            string origCfg = File.ReadAllText(rb.CfgPath);
            var origProf = Directory.GetFiles(rb.ProfDir).ToDictionary(x => Path.GetFileName(x), x => File.ReadAllText(x));
            eq(true, ProfileMigration.Run(rb.Env(-1, "R1")).Ok, "rollback fixture migrated");
            string bk = Path.Combine(rb.ConfigDir, ProfileStore.BackupPrefix + "R1");
            File.Copy(Path.Combine(bk, "test.controller.cfg"), rb.CfgPath, true);
            Directory.Delete(rb.ProfDir, true);
            Directory.CreateDirectory(rb.ProfDir);
            foreach (var x in Directory.GetFiles(Path.Combine(bk, "profiles"))) File.Copy(x, Path.Combine(rb.ProfDir, Path.GetFileName(x)));
            eq(origCfg, File.ReadAllText(rb.CfgPath), "rollback: config identical");
            bool same = origProf.All(kv => File.ReadAllText(Path.Combine(rb.ProfDir, kv.Key)) == kv.Value) && Directory.GetFiles(rb.ProfDir).Length == origProf.Count;
            eq(true, same, "rollback: profiles identical");
            rb.Reopen();
            eq(1, rb.Schema.Value, "rollback: marker gone with the restored config");
            var rr = ProfileMigration.Run(rb.Env(-1, "R2"));
            eq(true, rr.Ok, "rollback: migrates again");
            eq(true, rr.BackupDir.EndsWith("R2"), "rollback: new backup (the used one is not reused)");

            // 9. Runtime switching on the migrated fixture f.
            var sw = new ProfileSwitcher { Dir = f.ProfDir, IsPad = f.IsPad, Valid = f.Valid, CurrentPad = f.Current, Apply = f.ApplyRows, Stamp = () => "X" };
            var yaw = f.Cfg[new ConfigDefinition("Look", "YawSpeed")];
            var fav = f.Cfg[new ConfigDefinition("Game", "FavoriteMaps")];
            sw.Tick(true, "Pad_A", false);
            eq("Pad_A", sw.Active, "switch: A active");
            eq("2", yaw.GetSerializedValue(), "switch: A's yaw loaded");
            yaw.SetSerializedValue("2.5");
            fav.SetSerializedValue("Mine");
            sw.Tick(true, "Pad_B", false);
            eq("3", yaw.GetSerializedValue(), "switch: B's yaw loaded");
            eq("Mine", fav.GetSerializedValue(), "switch: favorites global, not swapped");
            eq("2.5", Read(Path.Combine(f.ProfDir, "Pad_A.txt"))["Look\tYawSpeed"], "switch: A saved on leaving");
            eq(false, Read(Path.Combine(f.ProfDir, "Pad_A.txt")).ContainsKey("Game\tFavoriteMaps"), "switch: saved A has no global rows");
            sw.Tick(true, null, false);
            eq("Pad_B", sw.Active, "unplug: keeps B");
            sw.Tick(true, "Pad_B", false);
            eq("3", yaw.GetSerializedValue(), "replug same: no reload");
            sw.Tick(true, "Pad_A", true);
            eq("Pad_B", sw.Active, "dirty: no swap");
            sw.Tick(true, "Pad_A", false);
            eq("Pad_A", sw.Active, "after apply/discard: swaps");
            eq("2.5", yaw.GetSerializedValue(), "back to A's value");

            // Missing profile: from the shared baseline, then written in schema 2.
            sw.Tick(true, "Pad_New", false);
            eq("1.5", yaw.GetSerializedValue(), "missing: shared baseline yaw");
            eq(true, File.Exists(Path.Combine(f.ProfDir, "Pad_New.txt")), "missing: created");
            eq(ProfileStore.Header, File.ReadAllLines(Path.Combine(f.ProfDir, "Pad_New.txt"))[0], "missing: schema 2");

            // Corrupt profile: kept aside, replaced from the baseline.
            File.WriteAllText(Path.Combine(f.ProfDir, "Pad_Bad.txt"), "\u0000\u0001garbage");
            yaw.SetSerializedValue("7");
            sw.Tick(true, "Pad_Bad", false);
            eq("1.5", yaw.GetSerializedValue(), "corrupt: baseline loaded");
            eq(true, File.Exists(Path.Combine(f.ProfDir, "Pad_Bad.corrupt-X.txt")), "corrupt: kept aside");
            eq(ProfileStore.Header, File.ReadAllLines(Path.Combine(f.ProfDir, "Pad_Bad.txt"))[0], "corrupt: rewritten");
            eq("7", Read(Path.Combine(f.ProfDir, "Pad_New.txt"))["Look\tYawSpeed"], "corrupt: previous pad saved first");

            // A schema-1 file appearing later (copied back by hand): only pad rows applied, rewritten as schema 2.
            File.WriteAllLines(Path.Combine(f.ProfDir, "Pad_Old.txt"), new[] { "Look\tYawSpeed\t6", "Game\tFavoriteMaps\tNope" });
            sw.Tick(true, "Pad_Old", false);
            eq("6", yaw.GetSerializedValue(), "legacy file: pad row applied");
            eq("Mine", fav.GetSerializedValue(), "legacy file: global row ignored");
            eq(ProfileStore.Header, File.ReadAllLines(Path.Combine(f.ProfDir, "Pad_Old.txt"))[0], "legacy file: rewritten");

            // A row the controller's file lacks comes from the shared baseline, not the previous controller.
            var inv = f.Cfg[new ConfigDefinition("Look", "InvertY")];
            sw.Tick(true, "Pad_A", false);
            eq("true", inv.GetSerializedValue(), "A inverts");
            File.WriteAllLines(Path.Combine(f.ProfDir, "Pad_Short.txt"), new[] { ProfileStore.Header, "Look\tYawSpeed\t5" });
            sw.Tick(true, "Pad_Short", false);
            eq("false", inv.GetSerializedValue(), "no leak: missing row = shared baseline, not A's");
            eq("5", yaw.GetSerializedValue(), "short file's own row applied");

            // Profiles off = the shared settings are live and edited; on again = the controller's own file.
            sw.Tick(false, "Pad_Old", false);
            eq(true, sw.Shared, "off: shared settings active");
            eq("1.5", yaw.GetSerializedValue(), "off: shared yaw");
            yaw.SetSerializedValue("8");
            sw.Tick(false, "Pad_A", false);
            eq("8", yaw.GetSerializedValue(), "off: another pad changes nothing");
            sw.Tick(true, "Pad_A", false);
            eq("Pad_A", sw.Active, "on again: A active");
            eq("2.5", yaw.GetSerializedValue(), "on again: A's profile loaded");
            eq("8", Read(Path.Combine(f.ProfDir, "_shared.txt"))["Look\tYawSpeed"], "off-period edit saved to shared");
            eq("6", Read(Path.Combine(f.ProfDir, "Pad_Old.txt"))["Look\tYawSpeed"], "on again: Old's file not overwritten by the off-period value");
            eq(true, File.Exists(Path.Combine(f.ProfDir, "Pad_B.txt")), "off/on deletes nothing");
            sw.Tick(false, null, true);
            eq("Pad_A", sw.Active, "off while dirty: waits");

            // Strict save failure is thrown (Settings Apply reports it).
            var bad = new ProfileSwitcher { Dir = Path.Combine(f.ProfDir, "Pad_A.txt", "nope"), IsPad = f.IsPad, Valid = f.Valid, CurrentPad = f.Current, Apply = f.ApplyRows };
            bad.Tick(true, "P", false);
            bool threw = false; try { bad.SaveActive(true); } catch { threw = true; }
            eq(true, threw, "strict save throws on failure");
            threw = false; try { bad.SaveActive(false); } catch { threw = true; }
            eq(false, threw, "non-strict save only logs");
        }
        catch (Exception e) { failed++; Console.WriteLine("FAIL ProfileMigration threw: " + e); }
        finally { foreach (var x in all) x.Dispose(); }
        Console.WriteLine("ProfileMigration: " + (run - failed) + "/" + run);
        return failed;
    }
}
