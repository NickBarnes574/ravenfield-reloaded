// Tests for the working queue contract (QueueModel.cs, Milestone 01 FE-04). Run: ./tests/run.sh
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class QueueTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL Queue " + what + ": want " + want + ", got " + got); }
    }

    static MatchSettings Draft(string mode, int bots, bool night = false)
    {
        var m = new MatchSettings { Mode = mode, Bots0 = bots, Bots1 = bots, Night = night, Length = 2, Respawn = 5f, FieldsMode = mode };
        m.Fields["i:tickets"] = "300";
        return m;
    }

    public static int Run()
    {
        // ---------- add to queue: pinned copies, draft independence ----------
        var q = new WorkingQueue();
        Eq(true, q.Empty, "starts empty");
        Eq(false, q.NeedsReplaceWarning, "empty queue needs no warning");
        var draft = Draft("Battle", 20);
        int a = q.AddDraft("Island", draft);
        draft.Bots0 = 99; draft.Mode = "Point Match"; draft.Night = true;     // keep editing the standalone draft...
        Eq(20, q.Effective(a).Bots0, "draft edits don't reach a queued match (bots)");
        Eq("Battle", q.Effective(a).Mode, "draft edits don't reach a queued match (mode)");
        Eq(false, q.Effective(a).Night, "draft edits don't reach a queued match (night)");
        Eq(true, q.Dirty, "adding marks the queue changed");
        Eq(20, q.List.Defaults.Bots0, "a new queue's defaults are the draft when the first map went in");

        // ---------- add maps: follow the queue defaults ----------
        var added = q.AddMaps(new[] { "Desert", "Island" }, Draft("Spec Ops", 5));
        Eq(2, added.Count, "two maps added");
        Eq(3, q.Count, "three entries");
        Eq("Battle", q.Effective(added[0]).Mode, "added maps use the queue defaults, not the later draft");
        Eq(true, added[1] != a, "a repeated map is a separate entry");
        // Changing the queue defaults reaches plain entries, not pinned ones.
        var dEdit = q.BeginEdit(0);
        Eq(true, dEdit.IsDefaults, "id 0 edits the defaults");
        dEdit.Settings.Bots0 = 40;
        q.Commit(dEdit);
        Eq(40, q.Effective(added[0]).Bots0, "defaults reach maps that follow them");
        Eq(20, q.Effective(a).Bots0, "defaults don't reach a pinned match");

        // ---------- edit one entry: only that one changes ----------
        var ed = q.BeginEdit(added[0]);
        ed.Settings.Night = true; ed.Map = "Canyon";
        Eq(true, q.EditChanged(ed), "edit changed something");
        Eq(false, q.Effective(added[0]).Night, "nothing written before Save");
        q.Commit(ed);
        Eq(true, q.Effective(added[0]).Night, "Save writes the entry");
        Eq("Canyon", q.Entry(added[0]).Map, "Save writes the replaced map");
        Eq(false, q.Effective(added[1]).Night, "other entries untouched");
        Eq(false, q.Effective(a).Night, "pinned entry untouched");
        dEdit = q.BeginEdit(0); dEdit.Settings.Bots0 = 60; q.Commit(dEdit);
        Eq(60, q.Effective(added[0]).Bots0, "an edited entry still follows defaults it didn't change");
        var cancel = q.BeginEdit(added[1]);
        cancel.Settings.Mode = "Skirmish";
        Eq("Battle", q.Effective(added[1]).Mode, "Cancel = drop the edit: nothing written");
        var same = q.BeginEdit(added[1]);
        Eq(false, q.EditChanged(same), "an untouched edit is not a change");
        var modeEd = q.BeginEdit(a);
        modeEd.Settings.Mode = "Spec Ops"; modeEd.Settings.FieldsMode = "Spec Ops"; modeEd.Settings.Fields = new Dictionary<string, string> { { "i:squad", "3" } };
        q.Commit(modeEd);
        Eq("Spec Ops", q.Effective(a).Mode, "mode change saved");
        Eq(false, q.Effective(a).Fields.ContainsKey("i:tickets"), "old mode's settings dropped with a mode change");
        Eq("3", q.Effective(a).Fields["i:squad"], "new mode's settings saved");

        // ---------- reorder, remove, duplicate keep identity ----------
        int third = q.IdAt(2);
        Eq(true, q.Move(third, 0), "move to top");
        Eq(0, q.IndexOf(third), "moved entry keeps its id");
        Eq(false, q.Move(third, -5), "move past the top is clamped (no change)");
        int dup = q.Duplicate(a);
        Eq(q.IndexOf(a) + 1, q.IndexOf(dup), "duplicate goes right after");
        Eq(q.Entry(a).Map, q.Entry(dup).Map, "duplicate same map");
        q.Entry(dup).Over.Night = true;
        Eq(false, q.Effective(a).Night == true, "duplicate is independent");
        int before = q.Count;
        int last = q.IdAt(q.Count - 1);
        int next = q.Remove(last);
        Eq(before - 1, q.Count, "removed");
        Eq(q.IdAt(q.Count - 1), next, "removing the last focuses the one before");
        int firstId = q.IdAt(0), secondId = q.IdAt(1);
        Eq(secondId, q.Remove(firstId), "removing focuses the one that took its place");
        Eq(0, q.Remove(12345), "unknown id");
        var gone = q.BeginEdit(secondId); q.Remove(secondId);
        Eq(false, q.Commit(gone), "saving an edit of a removed entry writes nothing");

        // ---------- save / load / update ----------
        var saved = q.SaveAs("Weekend");
        Eq("Weekend", saved.Name, "save as name");
        Eq(null, saved.File, "save as is a new file");
        Eq(false, q.Dirty, "saved = clean");
        Eq("Weekend", q.LoadedFrom, "saved list becomes the update target");
        Eq(q.Count, saved.Entries.Count, "saved all entries");
        q.SetShuffle(true);
        Eq(true, q.Dirty, "playback change marks changed");
        Eq(false, saved.Shuffle, "a saved copy doesn't follow later queue changes");
        Eq(true, q.NeedsReplaceWarning, "unsaved changes warn before replacing");

        var file = new MapList { Name = "Night run", File = "/x/Night run.txt", Defaults = Draft("Spec Ops", 3, true) };
        file.Entries.Add(new MapListEntry { Map = "Island" });
        file.Entries.Add(new MapListEntry { Map = "Island", Over = new MatchSettings { Night = false } });
        file.Repeat = true;
        q.Load(file);
        Eq(2, q.Count, "loaded entries");
        Eq(false, q.Dirty, "loaded = clean");
        Eq("Night run", q.LoadedFrom, "load remembers its source");
        Eq(true, q.List.Repeat, "load copies playback settings");
        Eq(true, q.IdAt(0) != q.IdAt(1), "duplicate maps get separate ids");
        var ed2 = q.BeginEdit(q.IdAt(0)); ed2.Settings.Bots0 = 77; q.Commit(ed2);
        Eq(null, file.Entries[0].Over.Bots0, "editing the queue never touches the saved list");
        Eq(3, file.Defaults.Bots0, "saved defaults untouched");
        var upd = q.UpdateOf(file);
        Eq("/x/Night run.txt", upd.File, "update writes the same file");
        Eq("Night run", upd.Name, "update keeps the name");
        Eq(77, upd.Effective(upd.Entries[0]).Bots0, "update carries the edit");
        Eq(MapList.CurrentVersion, upd.Version, "update writes the current format");

        var runL = q.ToRun("Queue");
        Eq(q.Count, runL.Entries.Count, "start queue = exactly the queued entries");
        Eq(null, runL.File, "running copy has no file");
        q.Clear();
        Eq(true, q.Empty && !q.HasDefaults && q.LoadedFrom == null, "clear resets");
        Eq(1, MapListsPlayable(), "playable count skips missing maps");

        Console.WriteLine("Queue: " + (run - failed) + "/" + run + " passed");
        return failed;
    }

    static int MapListsPlayable()
    {
        var q = new WorkingQueue();
        q.AddMaps(new[] { "Island", "Gone" }, new MatchSettings());
        return q.Playable(m => m != "Gone");
    }
}
