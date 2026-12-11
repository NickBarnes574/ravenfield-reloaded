// UX-02 B2 (0.76.2): controller profile files, schema 2, and the one-time migration from schema 1.
// Schema 1 (up to 0.76.1): "<pad>.txt" = every config entry outside Settings/Debug/Camera, tab-separated
// Section, Key, Value, no header. Schema 2: first line "# reloaded-profile 2", then only the controller allowlist
// (SettingsMeta.PadAllowlist, 31 keys); "_shared.txt" is the baseline a new controller starts from.
// IO + strings only (no Unity), so tests/ProfileMigrationTests.cs runs every stage, including interruptions.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RavenfieldController
{
    internal static class ProfileStore
    {
        public const string Header = "# reloaded-profile 2";
        public const string SharedName = "_shared";
        public const string BackupPrefix = "ux02-backup-";
        public const string BackupComplete = "BACKUP-COMPLETE";   // written last: a backup without it is partial
        public const string BackupUsed = "MIGRATED";              // the migration that used this backup finished

        public static string KeyOf(string section, string key) => section + "\t" + key;
        public static string IdOf(string sk) { int t = sk.IndexOf('\t'); return t < 0 ? sk : sk.Substring(0, t) + "." + sk.Substring(t + 1); }

        public sealed class Parsed
        {
            public int Schema;                                    // 1 = no header, 2 = Header, 0 = unreadable
            public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
            public int BadLines;
        }

        public static Parsed Parse(IEnumerable<string> lines)
        {
            var p = new Parsed { Schema = 1 };
            bool first = true;
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd('\r');
                if (first) { first = false; if (line == Header) { p.Schema = 2; continue; } }
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var parts = line.Split('\t');
                if (parts.Length != 3 || parts[0].Length == 0 || parts[1].Length == 0) { p.BadLines++; continue; }
                p.Values[KeyOf(parts[0], parts[1])] = parts[2];
            }
            return p;
        }

        public static string[] Format(IDictionary<string, string> values)
        {
            var l = new List<string> { Header };
            foreach (var kv in values.OrderBy(k => k.Key, StringComparer.Ordinal)) l.Add(kv.Key + "\t" + kv.Value);
            return l.ToArray();
        }

        // Writes via a temp file and a rename, so a crash leaves the old file or the new one, never half of one.
        public static void WriteAtomic(string path, string[] lines)
        {
            string tmp = path + ".tmp";
            File.WriteAllLines(tmp, lines, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }

        // The game's own Toggle Aim / Crouch / Sprint options used to override the pad's rows (native on = the pad
        // toggled whatever its row said). From 0.76.2 the pad has its own setting, so migration writes what the pad
        // actually did: Toggle wherever the game option was on.
        public sealed class NativeToggles { public bool Aim, Crouch, Sprint; }
        public static readonly string AimKey = KeyOf("Controls", "AimButton");
        public static readonly string CrouchKey = KeyOf("Controls", "CrouchButton");
        public static readonly string SprintKey = KeyOf("Controls", "SprintAutoHold");

        public static Dictionary<string, string> Effective(IDictionary<string, string> values, NativeToggles n)
        {
            var d = new Dictionary<string, string>(values);
            if (n == null) return d;
            if (n.Aim) d[AimKey] = "Toggle";
            if (n.Crouch) d[CrouchKey] = "Toggle";
            if (n.Sprint) d[SprintKey] = "true";
            return d;
        }

        public static Dictionary<string, string> PadOnly(IDictionary<string, string> values, Func<string, bool> isPad, Func<string, string, bool> valid, List<string> dropped)
        {
            var d = new Dictionary<string, string>();
            foreach (var kv in values)
            {
                if (isPad(IdOf(kv.Key)) && (valid == null || valid(kv.Key, kv.Value))) d[kv.Key] = kv.Value;
                else if (dropped != null) dropped.Add(kv.Key);
            }
            return d;
        }

        public static string SafeName(string name)
        {
            var safe = new string((name ?? "").Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_').ToArray());
            return safe.Length > 60 ? safe.Substring(0, 60) : safe;
        }
    }

    // Everything the migration touches, so tests can point it at a temp folder.
    internal sealed class MigrationEnv
    {
        public string ConfigDir;                 // BepInEx/config
        public string ConfigFile;                // the cfg file (backed up, then its pad rows updated)
        public string ProfilesDir;               // .../nick.ravenfield.controller.profiles
        public string[] ExtraFiles;              // other files to back up (vehicle camera overrides)
        public string Stamp;                     // UTC stamp for the backup folder name
        public ProfileStore.NativeToggles Native;
        public Func<string, bool> IsPad;         // id -> in the allowlist
        public Func<string, string, bool> Valid; // "Section\tKey", value -> parses as the entry's type
        public Func<Dictionary<string, string>> CurrentPad;           // the config's pad rows now (serialized)
        public Action<Dictionary<string, string>> ApplyToConfig;      // write pad rows into the config (memory)
        public Action SaveConfig;
        public Func<bool> MarkerDone;            // schema 2 already recorded
        public Action WriteMarker;               // record schema 2 (and save) - only after validation
        public Func<string> NativeJson;          // the game options read for the migration, for the backup
        public int FailAt = -1;                  // tests: throw when this stage starts
    }

    internal sealed class MigrationResult
    {
        public bool Ran, Ok;
        public string Stage, Error, BackupDir;
        public int Profiles;
        public readonly List<string> Log = new List<string>();
    }

    internal static class ProfileMigration
    {
        public const int StageBackup = 0, StageStage = 1, StageValidate = 2, StageSwap = 3, StageConfig = 4, StageMarker = 5;
        static readonly string[] names = { "backup", "build", "validate", "swap", "config", "marker" };

        static string Staging(MigrationEnv e) => e.ProfilesDir + ".v2-staging";
        static string Old(MigrationEnv e) => e.ProfilesDir + ".v1-old";

        public static MigrationResult Run(MigrationEnv e)
        {
            var r = new MigrationResult();
            if (e.MarkerDone()) return r;   // done: nothing else counts (partial v2 files never do)
            r.Ran = true;
            int stage = StageBackup;
            try
            {
                Enter(e, r, stage);
                string backup = Backup(e, r);
                r.BackupDir = backup;
                string srcProfiles = Path.Combine(backup, "profiles");

                stage = StageStage; Enter(e, r, stage);
                string staging = Staging(e);
                if (Directory.Exists(staging)) Directory.Delete(staging, true);   // a half-built one from an interrupted run
                Directory.CreateDirectory(staging);
                var expected = new Dictionary<string, Dictionary<string, string>>();
                if (Directory.Exists(srcProfiles))
                    foreach (var f in Directory.GetFiles(srcProfiles, "*.txt").OrderBy(x => x, StringComparer.Ordinal))
                    {
                        string name = Path.GetFileNameWithoutExtension(f);
                        if (name == ProfileStore.SharedName) continue;
                        var p = ProfileStore.Parse(File.ReadAllLines(f));
                        var dropped = new List<string>();
                        var pad = ProfileStore.PadOnly(p.Values, e.IsPad, e.Valid, dropped);
                        // Only the old schema had the game's toggles on top; a schema-2 file is already independent.
                        var eff = p.Schema == 1 ? ProfileStore.Effective(pad, e.Native) : pad;
                        expected[name] = eff;
                        ProfileStore.WriteAtomic(Path.Combine(staging, name + ".txt"), ProfileStore.Format(eff));
                        r.Log.Add("profile " + name + ": schema " + p.Schema + ", " + p.Values.Count + " rows -> " + eff.Count + " controller rows (" + dropped.Count + " now global" + (p.BadLines > 0 ? ", " + p.BadLines + " unreadable lines skipped" : "") + ")");
                    }
                var shared = ProfileStore.Effective(ProfileStore.PadOnly(e.CurrentPad(), e.IsPad, e.Valid, null), e.Native);
                expected[ProfileStore.SharedName] = shared;
                ProfileStore.WriteAtomic(Path.Combine(staging, ProfileStore.SharedName + ".txt"), ProfileStore.Format(shared));
                r.Profiles = expected.Count - 1;

                stage = StageValidate; Enter(e, r, stage);
                Validate(e, staging, expected);
                r.Log.Add("validated " + expected.Count + " files");

                stage = StageSwap; Enter(e, r, stage);
                string old = Old(e);
                if (Directory.Exists(old)) Directory.Delete(old, true);           // already in the backup
                if (Directory.Exists(e.ProfilesDir)) Directory.Move(e.ProfilesDir, old);
                if (e.FailAt == 99) throw new IOException("test: between the two renames");
                Directory.Move(staging, e.ProfilesDir);
                if (Directory.Exists(old)) Directory.Delete(old, true);

                stage = StageConfig; Enter(e, r, stage);
                e.ApplyToConfig(shared);
                e.SaveConfig();
                var now = ProfileStore.PadOnly(e.CurrentPad(), e.IsPad, null, null);
                foreach (var kv in shared)
                    if (!now.TryGetValue(kv.Key, out var v) || v != kv.Value) throw new InvalidDataException("config row " + kv.Key + " = " + v + ", expected " + kv.Value);

                stage = StageMarker; Enter(e, r, stage);
                Validate(e, e.ProfilesDir, expected);   // what is live now, once more, before the marker
                e.WriteMarker();
                File.WriteAllText(Path.Combine(backup, ProfileStore.BackupUsed), "schema 2 written " + e.Stamp + "\n");
                r.Ok = true;
                r.Log.Add("done");
            }
            catch (Exception ex)
            {
                r.Stage = names[stage]; r.Error = ex.Message;
                r.Log.Add("FAILED at " + r.Stage + ": " + ex.Message + " (no marker written; the next launch starts over from the backup)");
            }
            return r;
        }

        static void Enter(MigrationEnv e, MigrationResult r, int stage)
        {
            if (e.FailAt == stage) throw new IOException("test: interrupted at " + names[stage]);
        }

        // Reuses a complete backup that no finished migration used (the original files, from before any earlier
        // interrupted attempt changed the config); otherwise makes a new one. A partial backup is discarded.
        static string Backup(MigrationEnv e, MigrationResult r)
        {
            foreach (var d in Directory.GetDirectories(e.ConfigDir, ProfileStore.BackupPrefix + "*").OrderBy(x => x, StringComparer.Ordinal))
            {
                if (File.Exists(Path.Combine(d, ProfileStore.BackupUsed))) continue;
                if (File.Exists(Path.Combine(d, ProfileStore.BackupComplete))) { r.Log.Add("reusing backup " + Path.GetFileName(d)); return d; }
                Directory.Delete(d, true);
                r.Log.Add("removed partial backup " + Path.GetFileName(d));
            }
            string dir = Path.Combine(e.ConfigDir, ProfileStore.BackupPrefix + e.Stamp);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            if (File.Exists(e.ConfigFile)) File.Copy(e.ConfigFile, Path.Combine(dir, Path.GetFileName(e.ConfigFile)));
            // An interrupted swap can leave the old profiles in .v1-old with no live folder: those are the originals.
            string src = Directory.Exists(e.ProfilesDir) ? e.ProfilesDir : Directory.Exists(Old(e)) ? Old(e) : null;
            int n = 0;
            if (src != null)
            {
                string pd = Path.Combine(dir, "profiles");
                Directory.CreateDirectory(pd);
                foreach (var f in Directory.GetFiles(src)) { File.Copy(f, Path.Combine(pd, Path.GetFileName(f))); n++; }
            }
            if (e.ExtraFiles != null)
                foreach (var f in e.ExtraFiles) if (File.Exists(f)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            File.WriteAllText(Path.Combine(dir, "native.json"), e.NativeJson != null ? e.NativeJson() : "{}");
            File.WriteAllText(Path.Combine(dir, "RESTORE.txt"), RestoreText(e));
            File.WriteAllText(Path.Combine(dir, ProfileStore.BackupComplete), "files " + n + "\n");
            r.Log.Add("backup " + Path.GetFileName(dir) + ": config + " + n + " profile files");
            return dir;
        }

        static void Validate(MigrationEnv e, string dir, Dictionary<string, Dictionary<string, string>> expected)
        {
            var files = Directory.GetFiles(dir, "*.txt");
            if (files.Length != expected.Count) throw new InvalidDataException(dir + ": " + files.Length + " files, expected " + expected.Count);
            foreach (var f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f);
                if (!expected.TryGetValue(name, out var want)) throw new InvalidDataException("unexpected profile " + name);
                var p = ProfileStore.Parse(File.ReadAllLines(f));
                if (p.Schema != 2) throw new InvalidDataException(name + ": no schema 2 header");
                if (p.BadLines > 0) throw new InvalidDataException(name + ": " + p.BadLines + " unreadable lines");
                if (p.Values.Count != want.Count) throw new InvalidDataException(name + ": " + p.Values.Count + " rows, expected " + want.Count);
                foreach (var kv in p.Values)
                {
                    if (!e.IsPad(ProfileStore.IdOf(kv.Key))) throw new InvalidDataException(name + ": " + kv.Key + " is not a controller setting");
                    if (e.Valid != null && !e.Valid(kv.Key, kv.Value)) throw new InvalidDataException(name + ": bad value for " + kv.Key);
                    if (!want.TryGetValue(kv.Key, out var w) || w != kv.Value) throw new InvalidDataException(name + ": " + kv.Key + " differs");
                }
            }
        }

        public static string RestoreText(MigrationEnv e) =>
            "Ravenfield: Reloaded settings backup (UX-02 controller profile migration).\n" +
            "To go back to the settings as they were before the migration, with the game closed:\n" +
            "1. Copy " + Path.GetFileName(e.ConfigFile) + " from this folder over BepInEx/config/" + Path.GetFileName(e.ConfigFile) + ".\n" +
            "2. Delete BepInEx/config/" + Path.GetFileName(e.ProfilesDir) + " and copy this folder's 'profiles' folder there under that name.\n" +
            "3. Other files here (vehicle camera overrides) were not changed by the migration; copy them back only if you want this point in time.\n" +
            "4. native.json records the game's own options read during migration. The migration did not change them,\n" +
            "   so there is nothing to restore in Ravenfield's own settings.\n" +
            "5. Install a Reloaded version before 0.76.2: a newer one migrates again on the next launch (keeping this backup).\n";
    }

    // Which controller's settings are live (runtime, schema 2). Profiles.cs feeds it the config and the pad;
    // tests drive it directly (switching, unplugging, missing/corrupt files, profiles off/on, dirty sessions).
    internal sealed class ProfileSwitcher
    {
        public string Dir;
        public Func<string, bool> IsPad;
        public Func<string, string, bool> Valid;
        public Func<Dictionary<string, string>> CurrentPad;
        public Action<Dictionary<string, string>> Apply;
        public Action<Action> Guard = a => a();          // wraps writes (the Settings save guard in game)
        public Action<string> Log = s => { };
        public Action<string> Warn = s => { };
        public Action<string> Notify = s => { };
        public Func<string> Stamp = () => DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        public string Active { get; private set; }

        string FileFor(string name) => Path.Combine(Dir, ProfileStore.SafeName(name) + ".txt");
        string SharedFile => Path.Combine(Dir, ProfileStore.SharedName + ".txt");

        // One frame: enabled = the PerControllerProfiles row; padName null = no controller (unplugged keeps the last).
        // Profiles off = the shared controller settings (_shared) are live and edited; turning them on again saves
        // those and loads the connected controller's file. Nothing is deleted either way.
        public void Tick(bool enabled, string padName, bool dirty)
        {
            string target = !enabled ? ProfileStore.SharedName : string.IsNullOrEmpty(padName) ? Active : padName;
            if (target == null || target == Active) return;
            if (dirty) return;   // no swap under unapplied Settings changes; it switches after Apply/Discard
            if (Active != null) Save(Active, false);
            Active = target;
            Load(Active);
        }

        public bool Shared => Active == ProfileStore.SharedName;

        public void SaveActive(bool strict) { if (Active != null) Save(Active, strict); }

        public void Save(string name, bool strict)
        {
            Guard(() =>
            {
                try
                {
                    Directory.CreateDirectory(Dir);
                    ProfileStore.WriteAtomic(FileFor(name), ProfileStore.Format(ProfileStore.PadOnly(CurrentPad(), IsPad, null, null)));
                }
                catch (Exception e)
                {
                    Warn("Saving controller profile failed: " + e.Message);
                    if (strict) throw;
                }
            });
        }

        // Missing file: start from the shared baseline. Unreadable file (or no readable rows): kept aside as
        // <name>.corrupt-<time>.txt and replaced from the baseline. Rows that don't parse or aren't controller
        // settings are skipped (logged). Anything not schema 2 is rewritten in schema 2.
        public void Load(string name)
        {
            string path = FileFor(name);
            try
            {
                ProfileStore.Parsed p = null;
                string why = null;
                if (File.Exists(path))
                {
                    try { p = ProfileStore.Parse(File.ReadAllLines(path)); }
                    catch (Exception ex) { why = ex.Message; }
                    if (p != null && p.Values.Count == 0) { why = "no readable rows"; p = null; }
                    if (p == null)
                    {
                        string aside = Path.Combine(Dir, ProfileStore.SafeName(name) + ".corrupt-" + Stamp() + ".txt");
                        try { File.Move(path, aside); } catch { }
                        Warn("Controller profile for " + name + " unreadable (" + why + "); kept as " + Path.GetFileName(aside) + ", starting from the shared baseline");
                    }
                }
                bool fresh = p == null;
                // Every controller starts from the shared baseline, so a row its file lacks never keeps the previous
                // controller's value; then its own rows on top.
                var vals = new Dictionary<string, string>();
                if (name != ProfileStore.SharedName && File.Exists(SharedFile))
                {
                    try { foreach (var kv in ProfileStore.PadOnly(ProfileStore.Parse(File.ReadAllLines(SharedFile)).Values, IsPad, Valid, null)) vals[kv.Key] = kv.Value; }
                    catch (Exception ex) { Warn("Shared controller baseline unreadable: " + ex.Message); }
                }
                if (p != null)
                {
                    var dropped = new List<string>();
                    foreach (var kv in ProfileStore.PadOnly(p.Values, IsPad, Valid, dropped)) vals[kv.Key] = kv.Value;
                    if (dropped.Count > 0) Log("Controller profile " + name + ": skipped " + dropped.Count + " rows (not controller settings or bad values): " + string.Join(", ", dropped.Select(ProfileStore.IdOf).Take(8).ToArray()));
                }
                Apply(vals);
                if (fresh || p.Schema != 2 || p.BadLines > 0) Save(name, false);
                Log((fresh ? "New controller profile for " : "Loaded controller profile for ") + name + " (" + vals.Count + " rows)");
                Notify(name);
            }
            catch (Exception e) { Warn("Loading controller profile failed: " + e.Message); }
        }
    }
}
