// Tests for map list ownership (MapListModel.cs + MatchSettingsCore.cs): lists keep their own defaults,
// old files migrate without changing how they play, and the text format round-trips. Run: ./tests/run.sh
using System;
using System.Linq;
using RavenfieldController;

static class MapListTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }

    static MatchSettings Match(string mode = "Battle", int bots = 20, bool night = false)
    {
        var m = new MatchSettings { Mode = mode, Bots0 = bots, Bots1 = bots, Night = night, Length = 2, Respawn = 5f, FieldsMode = mode };
        m.Fields["i:tickets"] = "300";
        return m;
    }

    static MapList RoundTrip(MapList l) => MapListFormat.Parse(MapListFormat.Lines(l).ToArray(), null, "x");

    public static int Run()
    {
        // ---------- a new list owns a copy of MATCH ----------
        var match = Match();
        var l = MapList.Create("Weekend", match);
        l.Entries.Add(new MapListEntry { Map = "Island" });
        l.Entries.Add(new MapListEntry { Map = "Desert", Over = new MatchSettings { Night = true } });
        match.Bots0 = 99; match.Mode = "Point Match";                 // editing MATCH afterwards...
        Eq(20, l.Effective(l.Entries[0]).Bots0, "MATCH edits don't reach a list (bots)");
        Eq("Battle", l.Effective(l.Entries[0]).Mode, "MATCH edits don't reach a list (mode)");
        Eq(true, l.Effective(l.Entries[1]).Night, "a map's own change applies");
        Eq(false, l.Effective(l.Entries[0]).Night, "other maps use the list default");
        Eq("300", l.Effective(l.Entries[1]).Fields["i:tickets"], "mode settings come from the list");
        Eq(MapList.CurrentVersion, l.Version, "new list is current version");

        // List default edits reach maps that don't override, not maps that do.
        l.Defaults.Night = true; l.Defaults.Bots0 = 30;
        Eq(true, l.Effective(l.Entries[0]).Night, "list default change reaches maps");
        l.Entries[1].Over.Night = false;
        Eq(false, l.Effective(l.Entries[1]).Night, "map override beats list default");
        Eq(30, l.Effective(l.Entries[1]).Bots0, "map without bots override uses list bots");

        // A map that changes mode drops the list's mode settings (they belong to the other mode).
        var e3 = new MapListEntry { Map = "Hills", Over = new MatchSettings { Mode = "Point Match" } };
        Eq(true, l.Effective(e3).Fields.ContainsKey("i:tickets") && l.Effective(e3).FieldsMode == "Battle", "other mode's fields stay tagged with their mode (Build ignores them)");

        // ---------- file format ----------
        var back = RoundTrip(l);
        Eq(MapList.CurrentVersion, back.Version, "version saved");
        Eq(l.Defaults.Mode, back.Defaults.Mode, "defaults mode round-trips");
        Eq(30, back.Defaults.Bots0, "defaults bots round-trip");
        Eq(true, back.Defaults.Night, "defaults night round-trips");
        Eq(5f, back.Defaults.Respawn, "defaults respawn round-trips");
        Eq("300", back.Defaults.Fields["i:tickets"], "defaults fields round-trip");
        Eq(2, back.Entries.Count, "entries round-trip");
        Eq(false, back.Entries[1].Over.Night, "entry override round-trips");
        Eq(false, back.OwnDefaults(Match("Other", 1)), "a current-version list is never migrated again");
        Eq(30, back.Defaults.Bots0, "...and keeps its defaults");

        // ---------- migrating a v0.40 file ----------
        var old = MapListFormat.Parse(new[] { "name=Old", "default.night=1", "entry=Island", "entry=Desert", "entry.bots0=5" }, null, "x");
        Eq(1, old.Version, "no version line = old format");
        var today = Match("Battle", 24, false);
        Eq(true, old.OwnDefaults(today), "old list migrates");
        Eq("Battle", old.Defaults.Mode, "migration takes MATCH's mode");
        Eq(24, old.Defaults.Bots1, "migration takes MATCH's bots");
        Eq(true, old.Defaults.Night, "the list's own default still wins");
        Eq(5, old.Effective(old.Entries[1]).Bots0, "map overrides still win");
        Eq(24, old.Effective(old.Entries[0]).Bots0, "plays the same as before migration");
        today.Bots0 = 50;
        Eq(24, old.Effective(old.Entries[0]).Bots0, "after migration MATCH no longer reaches the list");
        Eq(true, MapListFormat.Lines(old).Contains("version=2"), "migrated list saves as version 2");
        Eq(false, old.OwnDefaults(today), "migration runs once");

        // Old Playlists format still reads.
        var pl = MapListFormat.Parse(new[] { "name=P", "map=Island|Battle", "map=Desert|" }, null, "x");
        Eq("Battle", pl.Entries[0].Over.Mode, "playlist map=scene|mode");
        Eq(null, pl.Entries[1].Over.Mode, "playlist map with no mode");

        // Clone is deep.
        var c = l.Clone(); c.Defaults.Bots0 = 1; c.Entries[0].Over.Night = false;
        Eq(30, l.Defaults.Bots0, "clone defaults are separate");
        Eq(2, c.Version, "clone keeps version");

        // UX-03b: unknown lines from a newer version survive load -> working rotation -> Update (Nick 12 Dec).
        var fut = MapListFormat.Parse(new[] { "name=F", "version=2", "future.flag=7", "default.bots0=12", "default.newthing=x", "rule.later=1",
            "entry=Island", "entry.night=1", "entry.newer=abc", "tag=fav", "entry=Desert" }, "f.txt", "x");
        var wq = new WorkingQueue(); wq.Load(fut);
        wq.Move(wq.IdAt(1), 0);
        var outLines = MapListFormat.Lines(wq.UpdateOf(fut));
        string all = string.Join("\n", outLines.ToArray());
        Eq(true, all.Contains("future.flag=7"), "unknown list line kept");
        Eq(true, all.Contains("default.newthing=x"), "unknown default kept");
        Eq(true, all.Contains("rule.later=1"), "unknown rule kept");
        Eq(true, all.Contains("entry.newer=abc") && all.Contains("tag=fav"), "unknown entry lines kept");
        Eq(true, all.IndexOf("entry=Desert") < all.IndexOf("entry=Island") && all.IndexOf("entry.newer=abc") > all.IndexOf("entry=Island"), "unknown entry lines move with their entry");
        Eq(true, all.Contains("default.bots0=12") && all.Contains("entry.night=1"), "known values kept");
        var again = MapListFormat.Parse(outLines.ToArray(), "f.txt", "x");
        Eq(string.Join("|", outLines.ToArray()), string.Join("|", MapListFormat.Lines(again).ToArray()), "round trip is stable");

        // ---------- UX-03c: file operations on a disposable folder (never the real MapLists folder) ----------
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rr-maplists-" + Guid.NewGuid().ToString("N"));
        try
        {
            var a = MapList.Create("Island battles", Match());
            a.Entries.Add(new MapListEntry { Map = "Island" }); a.Entries.Add(new MapListEntry { Map = "Island" });   // duplicate maps stay two entries
            a.Extra.Add("future=kept");
            string fa = MapListFiles.Save(dir, a);
            Eq(true, System.IO.File.Exists(fa), "save writes the file");
            Eq(0, System.IO.Directory.GetFiles(dir, "*.tmp").Length, "no temp file left behind");
            var onDisk = MapListFormat.Parse(System.IO.File.ReadAllLines(fa), fa, "x");
            Eq(2, onDisk.Entries.Count, "duplicates kept on disk");
            Eq(true, onDisk.Extra.Contains("future=kept"), "unknown line kept on disk");
            // A different list with the same name never overwrites the first.
            var b2 = MapList.Create("Island battles", Match()); b2.Entries.Add(new MapListEntry { Map = "Canyon" });
            string fb = MapListFiles.Save(dir, b2);
            Eq(false, fa == fb, "same name, different list: own file");
            Eq(2, MapListFormat.Parse(System.IO.File.ReadAllLines(fa), fa, "x").Entries.Count, "first list untouched");
            // Rename: new file written, old removed, content identical.
            string before = string.Join("\n", System.IO.File.ReadAllLines(fa));
            a.Name = "Islands"; string fr = MapListFiles.Save(dir, a);
            Eq(false, System.IO.File.Exists(fa), "rename removes the old file");
            Eq(true, System.IO.File.Exists(fr), "rename writes the new file");
            Eq(before.Replace("Island battles", "Islands"), string.Join("\n", System.IO.File.ReadAllLines(fr)), "rename changes only the name");
            // Saving again in place keeps one file.
            MapListFiles.Save(dir, a);
            Eq(2, System.IO.Directory.GetFiles(dir, "*.txt").Length, "update in place: no extra file");
            MapListFiles.Delete(b2);
            Eq(1, System.IO.Directory.GetFiles(dir, "*.txt").Length, "delete removes only that list");
            Eq("a_b", MapListFiles.SafeName("a/b"), "unsafe file characters replaced");
        }
        finally { try { System.IO.Directory.Delete(dir, true); } catch { } }

        Console.WriteLine("MapLists: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
