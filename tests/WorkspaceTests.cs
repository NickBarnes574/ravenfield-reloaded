// Tests for the UX-03b workspace rules (WorkspaceModel.cs) and the rotation contract they rely on
// (QueueModel.cs: Add to Rotation vs Add Maps, duplicates, stable ids, edit by id, undo remove). Run: ./tests/run.sh
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class WorkspaceTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL Workspace " + what + ": want " + want + ", got " + got); }
    }

    static WorkspaceFacts Solo(int count, int playable, bool map = true) => new WorkspaceFacts { RotationCount = count, RotationPlayable = playable, DraftHasMap = map };

    public static int Run()
    {
        // ---------- tabs ----------
        Eq("Match|Rotation · 0|Armies & Mutators", string.Join("|", WorkspaceModel.Tabs(false, false).Select(w => WorkspaceModel.TabLabel(w, 0)).ToArray()), "solo tabs, count includes zero");
        Eq("Lobby|Match|Rotation · 3|Armies & Mutators", string.Join("|", WorkspaceModel.Tabs(true, true).Select(w => WorkspaceModel.TabLabel(w, 3)).ToArray()), "host tabs: lobby first");
        Eq(1, WorkspaceModel.Tabs(true, false).Count, "guest: lobby only");

        // ---------- Start Match: always the standalone draft ----------
        var pm = WorkspaceModel.Primary(Workspace.Match, Solo(3, 3));
        Eq(PrimaryKind.StartMatch, pm.Kind, "Match primary is Start Match even with a populated rotation");
        Eq("Start Match", pm.Label, "Match label never changes with the rotation");
        Eq(true, pm.Enabled, "Start Match enabled with a map");
        Eq(WorkspaceModel.DraftNoMap, WorkspaceModel.Primary(Workspace.Match, Solo(0, 0, false)).Reason, "no map: reason");
        var coopReady = new WorkspaceFacts { RotationCount = 2, RotationPlayable = 2, DraftHasMap = true, CoopActive = true };
        Eq(true, WorkspaceModel.Primary(Workspace.Match, coopReady).Enabled, "co-op host with a ready guest may start the match");
        coopReady.CoopBlock = "Waiting for Sam to be ready.";
        Eq("Waiting for Sam to be ready.", WorkspaceModel.Primary(Workspace.Match, coopReady).Reason, "co-op gate passes through to Start Match");

        // ---------- Start Rotation: exactly the rotation, solo only ----------
        var pr = WorkspaceModel.Primary(Workspace.Rotation, Solo(0, 0));
        Eq(PrimaryKind.StartRotation, pr.Kind, "Rotation primary");
        Eq(false, pr.Enabled, "empty rotation can't start");
        Eq(WorkspaceModel.RotationEmpty, pr.Reason, "empty: reason");
        Eq("Start Rotation", pr.Label, "empty label has no count");
        Eq("Start Rotation (3)", WorkspaceModel.Primary(Workspace.Rotation, Solo(3, 2)).Label, "label counts entries");
        Eq(true, WorkspaceModel.Primary(Workspace.Rotation, Solo(3, 2)).Enabled, "some installed: may start (missing ones are skipped, never substituted)");
        Eq(WorkspaceModel.RotationNothingInstalled, WorkspaceModel.RotationBlock(Solo(2, 0)), "nothing installed: refused");
        var coopFree = new WorkspaceFacts { RotationCount = 3, RotationPlayable = 3, DraftHasMap = true, CoopActive = true };
        Eq(WorkspaceModel.RotationSoloOnly, WorkspaceModel.RotationBlock(coopFree), "co-op: rotation refused even when the gate is open");
        Eq(false, WorkspaceModel.Primary(Workspace.Rotation, coopFree).Enabled, "co-op: Start Rotation disabled");
        Eq(WorkspaceModel.RotationSoloOnly, WorkspaceModel.RotationBlock(new WorkspaceFacts { CoopActive = true }), "co-op wins over empty");

        // ---------- Done / editor never launch ----------
        Eq(PrimaryKind.Done, WorkspaceModel.Primary(Workspace.Armies, Solo(3, 3)).Kind, "Armies primary is Done");
        Eq(PrimaryKind.SaveEntry, WorkspaceModel.Primary(Workspace.EntryEditor, Solo(3, 3)).Kind, "editor primary is Save Entry");
        Eq(Workspace.Rotation, WorkspaceModel.DoneTarget(Workspace.Rotation), "Done returns to Rotation");
        Eq(Workspace.Match, WorkspaceModel.DoneTarget(Workspace.Match), "Done returns to Match");
        Eq(Workspace.Lobby, WorkspaceModel.DoneTarget(Workspace.Lobby), "Done returns to Lobby");
        Eq(Workspace.Match, WorkspaceModel.DoneTarget(null), "no origin: Match");
        Eq(Workspace.Match, WorkspaceModel.DoneTarget(Workspace.Armies), "Armies isn't its own origin");
        Eq(Workspace.Rotation, WorkspaceModel.ReturnTo(true), "rotation run returns to Rotation");
        Eq(Workspace.Match, WorkspaceModel.ReturnTo(false), "standalone returns to Match");

        // ---------- labels ----------
        Eq("No matches yet", WorkspaceModel.RotationState(0, false, null), "state: empty");
        Eq("2 matches · not saved (kept until you quit)", WorkspaceModel.RotationState(2, true, null), "state: unsaved, session only");
        Eq("1 match · saved list \"Weekend\"", WorkspaceModel.RotationState(1, false, "Weekend"), "state: saved");
        Eq(true, WorkspaceModel.RotationState(3, true, "Weekend").Contains("unsaved changes"), "state: dirty loaded list");
        Eq("Rotation / Edit Match 02", WorkspaceModel.EditContext(1), "edit context");
        Eq("Rotation / Edit Defaults", WorkspaceModel.EditContext(-1), "defaults context");
        Eq("Pending changes: 2", WorkspaceModel.PendingChanges(2), "pending");
        Eq("No changes yet", WorkspaceModel.PendingChanges(0), "no pending");
        Eq(1, WorkspaceModel.ChangedRules(new[] { new KeyValuePair<string, string>("300", "300.0"), new KeyValuePair<string, string>("10", "5"), new KeyValuePair<string, string>(null, "1") }), "changed rules: numbers compare by value, unset = default");
        Eq("Battle rules · 1 changed", WorkspaceModel.MoreSummary("Battle", 4, 1), "more summary changed");
        Eq("Battle rules · defaults", WorkspaceModel.MoreSummary("Battle", 4, 0), "more summary defaults");

        // ---------- rotation contract the workspaces rely on ----------
        var q = new WorkingQueue();
        var draft = new MatchSettings { Mode = "Battle", Bots0 = 20, Bots1 = 20, Night = false };
        int a = q.AddDraft("Island", draft);                                  // Add to Rotation = a copy
        draft.Night = true; draft.Bots0 = 50;
        Eq(false, q.Effective(a).Night, "Add to Rotation copies; later draft edits stay out");
        Eq(true, draft.Night.Value, "adding never changes the draft");
        var plain = q.AddMaps(new[] { "Island", "Desert" }, draft);           // Add Maps = rotation defaults
        Eq(20, q.Effective(plain[0]).Bots0, "Add Maps uses the rotation defaults (the first add), not the later draft");
        Eq(true, plain[0] != a, "same map twice = two entries");
        // Edit one duplicate: the other is untouched.
        var ed = q.BeginEdit(plain[0]);
        ed.Settings.Night = true;
        q.Commit(ed);
        Eq(true, q.Effective(plain[0]).Night, "edited duplicate");
        Eq(false, q.Effective(a).Night, "other Island entry untouched");
        // Reorder keeps identity.
        q.Move(plain[1], 0);
        Eq(plain[1], q.IdAt(0), "moved entry keeps its id");
        Eq(1, q.IndexOf(a), "others shift");
        // Remove + undo restores position and id.
        int idx = q.IndexOf(a);
        int next = q.Remove(a);
        Eq(true, q.CanUndo, "undo available after remove");
        Eq(2, q.Count, "removed");
        Eq(true, next != 0 && next != a, "focus moves to a neighbor");
        Eq(a, q.UndoRemove(), "undo returns the same id");
        Eq(idx, q.IndexOf(a), "undo restores the position");
        Eq(false, q.CanUndo, "undo is one step");
        Eq(false, q.Effective(a).Night, "undo restores the settings");
        q.Remove(a); q.Clear();
        Eq(false, q.CanUndo, "clearing forgets the undo");
        // Starting the rotation hands over a copy: the working list isn't consumed.
        int b = q.AddDraft("Canyon", draft);
        var run1 = q.ToRun("Rotation");
        run1.Entries.Clear();
        Eq(1, q.Count, "ToRun is a copy; launching doesn't empty the rotation");
        Eq(b, q.IdAt(0), "rotation ids stable across a launch");

        // ---------- UX-03c: entry facts (only the mode's rules), browser callers, saved lists ----------
        var fi = new EntryFactsInput { Mode = "Spec Ops", Night = false, Length = "Short", Team = "TALON", Team0Name = "TALON", Team1Name = "RAVEN", Bots0 = "16", Bots1 = "16", Respawn = "5 s", Own = 8, ShowLength = true, ShowBots = false };
        var facts = WorkspaceModel.EntryFacts(fi);
        Eq(false, facts.Any(f => f.Key.StartsWith("Bots")), "mode without bot counts: no bot rows");
        Eq(false, facts.Any(f => f.Key == "Respawn time"), "respawn only when the mode shows it");
        Eq("8 own settings", facts.First(f => f.Key == "Settings").Value, "own settings counted");
        Eq("Shared by all matches", facts.First(f => f.Key == "Armies & Mutators").Value, "armies shared, stated in details");
        fi.ShowBots = true; fi.ShowLength = false; fi.Own = 0;
        facts = WorkspaceModel.EntryFacts(fi);
        Eq("TALON 16  ·  RAVEN 16", facts.First(f => f.Key == "Bots").Value, "one bots row, both teams, when the mode shows bot counts");
        Eq(false, facts.Any(f => f.Key == "Game length"), "no length row when the mode hides it");
        Eq("Rotation defaults", facts.First(f => f.Key == "Settings").Value, "plain Add Maps entry");
        fi.Scripted = true;
        Eq("Map's own mode", WorkspaceModel.EntryFacts(fi)[0].Value, "scripted map");
        Eq("Select Map", WorkspaceModel.BrowserPrimary(BrowserCaller.Standalone, 0), "standalone primary");
        Eq("Replace Map", WorkspaceModel.BrowserPrimary(BrowserCaller.Entry, 0), "entry primary");
        Eq("Add Selected (2)", WorkspaceModel.BrowserPrimary(BrowserCaller.Batch, 2), "batch primary counts marked");
        Eq(WorkspaceModel.BatchNothingMarked, WorkspaceModel.BrowserReason(BrowserCaller.Batch, 0), "batch with nothing marked is disabled with reason");
        Eq(null, WorkspaceModel.BrowserReason(BrowserCaller.Standalone, 0), "single pick never blocked");
        Eq(true, WorkspaceModel.BrowserSubtitle(BrowserCaller.Entry, 1).Contains("Match 02"), "entry caller named");
        Eq(true, WorkspaceModel.NameTaken("island BATTLES", new[] { "Island battles", "Desert" }), "duplicate name, any case");
        Eq(false, WorkspaceModel.NameTaken("Island battles", new[] { "Island battles", "Desert" }, "Island battles"), "keeping its own name is fine");
        Eq(true, WorkspaceModel.NameTaken("Desert", new[] { "Island battles", "Desert" }, "Island battles"), "rename onto another list refused");
        Eq(true, WorkspaceModel.CanUpdate("Desert", "desert", 3), "update the list it came from");
        Eq(false, WorkspaceModel.CanUpdate("Desert", "Island", 3), "never update a different list");
        Eq(false, WorkspaceModel.CanUpdate("Desert", "Desert", 0), "never update with an empty rotation");
        Eq("1 match", WorkspaceModel.ListCount(1), "count words");

        Console.WriteLine("Workspace: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
