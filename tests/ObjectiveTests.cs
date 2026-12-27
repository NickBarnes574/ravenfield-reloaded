// Spec Ops mission panel rules (ObjectiveModel.cs).
using System;
using System.Collections.Generic;
using RavenfieldController;

static class ObjectiveTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static ObjFact O(int k, string t, float d = -1f, bool done = false, bool fail = false)
        => new ObjFact { Key = k, Text = t, Distance = d, HasTarget = d >= 0f, Completed = done, Failed = fail };

    static void Parts(string text, string title, string detail)
    {
        string t, d;
        ObjectiveModel.Parts(text, out t, out d);
        Eq(title, t, "title of " + text); Eq(detail, d, "detail of " + text);
    }

    static string Fit(int max, int tracked, params ObjFact[] items) => string.Join(",", ObjectiveModel.Fit(items, max, tracked).ConvertAll(i => i.ToString()).ToArray());

    public static int Run()
    {
        // 0.85.20.66: title + detail line, and which rows show when they don't all fit.
        Parts("Destroy Ammo Crates 0/3", "Destroy Ammo Crates", "0 / 3 destroyed");
        Parts("Neutralize Patrols (2/4)", "Neutralize Patrols", "2 / 4 neutralized");
        Parts("Clear Outpost, North", "Clear Outpost, North", "");
        Parts("Clear Hill (East)", "Clear Hill (East)", "");
        Parts("Optional: Steal the TANK, take it to DOCKS", "Steal the TANK", "Optional  ·  take it to DOCKS");
        Parts("Optional: Stop the convoy (2 trucks)", "Stop the convoy", "Optional  ·  2 trucks");
        Parts("Optional: Destroy trucks 1/3", "Destroy trucks", "Optional  ·  1 / 3 destroyed");
        Parts("Optional: Grab the intel", "Grab the intel", "Optional");
        Parts("3/3", "3/3", ""); Parts(null, "", "");
        Eq("a  ·  b", ObjectiveModel.Line("a", "", null, "b"), "line skips empty parts");
        Eq("0,1", Fit(8, -1, O(1, "A"), O(2, "B")), "all fit");
        Eq("1,2", Fit(2, -1, O(1, "A", done: true), O(2, "B"), O(3, "C")), "finished gives way first");
        Eq("0,3", Fit(2, 4, O(1, "A"), O(2, "B"), O(3, "C"), O(4, "D")), "current one stays");
        Eq(ObjType.Eliminate, ObjectiveModel.TypeOf("Neutralize the commander"), "neutralize");
        Eq(ObjType.Destroy, ObjectiveModel.TypeOf("Destroy the radio tower"), "destroy");
        Eq(ObjType.Secure, ObjectiveModel.TypeOf("Clear the village"), "clear");
        Eq(ObjType.Extract, ObjectiveModel.TypeOf("Exfiltrate"), "exfiltrate");
        Eq(ObjType.Generic, ObjectiveModel.TypeOf("Find the intel"), "generic");
        Eq(ObjType.Generic, ObjectiveModel.TypeOf(null), "null text");

        Eq("", ObjectiveModel.DistanceText(-1f), "no distance");
        Eq("180 m", ObjectiveModel.DistanceText(180.7f), "metres truncate like the game");
        Eq("999 m", ObjectiveModel.DistanceText(999.9f), "under a km");
        Eq("1.2 km", ObjectiveModel.DistanceText(1230f), "kilometres");
        Eq("1 of 4 complete", ObjectiveModel.ProgressText(1, 4), "progress");
        Eq("Current|Current  ·  1 / 3 destroyed|Not started|Optional|Complete", string.Join("|", new[] { ObjectiveModel.RowLine(ObjState.Tracked, ""), ObjectiveModel.RowLine(ObjState.Tracked, "1 / 3 destroyed"), ObjectiveModel.RowLine(ObjState.Pending, ""), ObjectiveModel.RowLine(ObjState.Pending, "Optional"), ObjectiveModel.RowLine(ObjState.Complete, "x") }), "second line of a HUD row");
        Eq("0.5|1|-1|-1", ObjectiveModel.Progress("Destroy Crates 1/2") + "|" + ObjectiveModel.Progress("Clear (3/3)") + "|" + ObjectiveModel.Progress("Clear Hill") + "|" + ObjectiveModel.Progress("3/3"), "counted objectives");
        Eq("CURRENT", ObjectiveModel.StateWord(ObjState.Tracked), "current word");
        Eq("Untracked", ObjectiveModel.StateWord(ObjState.Pending), "untracked word");
        Eq("Untrack", ObjectiveModel.TrackPrompt(ObjState.Tracked), "prompt on current");
        Eq("Make current", ObjectiveModel.TrackPrompt(ObjState.Pending), "prompt on untracked");
        Eq("", ObjectiveModel.TrackPrompt(ObjState.Complete), "no prompt on complete");

        // Panel view.
        Eq(PanelView.None, ObjectiveModel.View(ObjPanelMode.Expanded, true, 0f, false), "no objectives: nothing");
        Eq(PanelView.Expanded, ObjectiveModel.View(ObjPanelMode.Hidden, true, 99f, true), "held expands even when hidden");
        Eq(PanelView.None, ObjectiveModel.View(ObjPanelMode.Hidden, false, 0f, true), "hidden");
        Eq(PanelView.Minimal, ObjectiveModel.View(ObjPanelMode.Minimal, false, 0f, true), "minimal stays minimal after a change");
        Eq(PanelView.Expanded, ObjectiveModel.View(ObjPanelMode.Dynamic, false, 4.9f, true), "dynamic expands after a change");
        Eq(PanelView.Minimal, ObjectiveModel.View(ObjPanelMode.Dynamic, false, 5f, true), "dynamic settles to minimal");

        // Presets.
        Eq(ObjPanelMode.Hidden, ObjectiveModel.ModeOf(MissionPreset.Immersive), "immersive hides");
        Eq(false, ObjectiveModel.NotesOf(MissionPreset.Immersive), "immersive: no notifications");
        Eq(ObjPanelMode.Expanded, ObjectiveModel.ModeOf(MissionPreset.Assisted), "assisted expands");
        Eq(MissionPreset.Standard, ObjectiveModel.Detect(MissionPreset.Custom, ObjPanelMode.Dynamic, true, true, MissionMarkers.All), "custom that matches standard");
        Eq(MissionPreset.Custom, ObjectiveModel.Detect(MissionPreset.Standard, ObjPanelMode.Minimal, true, true, MissionMarkers.All), "edited -> custom");
        Eq(MissionPreset.Custom, ObjectiveModel.Detect(MissionPreset.Standard, ObjPanelMode.Dynamic, true, true, MissionMarkers.Tracked), "tracked only -> custom");
        Eq(MissionPreset.Immersive, ObjectiveModel.Detect(MissionPreset.Immersive, ObjPanelMode.Hidden, false, false, MissionMarkers.Off), "immersive kept");

        // World marker edge placement.
        float ex, ey;
        Eq(true, ObjectiveModel.OnScreen(100, -50, false, 900, 480), "on screen");
        Eq(false, ObjectiveModel.OnScreen(100, -50, true, 900, 480), "behind is never on screen");
        Eq(false, ObjectiveModel.OnScreen(1000, 0, false, 900, 480), "off the right");
        ObjectiveModel.EdgePoint(1800, 0, false, 900, 480, out ex, out ey);
        Eq("900,0", ex + "," + ey, "right edge");
        ObjectiveModel.EdgePoint(1000, 1000, false, 900, 480, out ex, out ey);
        Eq("480,480", ex + "," + ey, "diagonal meets the top edge first");
        ObjectiveModel.EdgePoint(200, 100, true, 900, 480, out ex, out ey);
        Eq("-900,-450", ex + "," + ey, "behind flips to the other side");
        ObjectiveModel.EdgePoint(0, 0, true, 900, 480, out ex, out ey);
        Eq("0,-480", ex + "," + ey, "straight behind points down");

        // Tracker: opening list gives no notifications and tracks the nearest pending objective.
        var t = new ObjectiveTracker();
        t.Update(new List<ObjFact>(), 0.1f);
        Eq(-1, t.TrackedKey, "nothing yet");
        var l = new List<ObjFact> { O(1, "Destroy tower", 450f), O(2, "Neutralize officer", 180f), O(3, "Exfiltrate") };
        t.Update(l, 0.1f);
        Eq(2, t.TrackedKey, "nearest tracked at start");
        Eq(null, t.Current, "no note for the opening list");
        Eq(ObjState.Tracked, t.StateOf(t.Items[1]), "state tracked");
        Eq(ObjState.Pending, t.StateOf(t.Items[0]), "state pending");

        // Completing the tracked one: note + auto-track next with "Next:".
        t.Update(new List<ObjFact> { O(1, "Destroy tower", 450f), O(2, "Neutralize officer", 0f, true), O(3, "Exfiltrate") }, 6f);
        Eq(NoteKind.Complete, t.Current != null ? (object)t.Current.Kind : null, "complete note");
        Eq("Neutralize officer", t.Current.Title, "note title");
        Eq(1, t.TrackedKey, "auto-track next nearest with a target");
        Eq("Destroy tower", t.Current.Next, "next line");
        Eq(0f, t.SinceChange, "change restarts the dynamic timer");
        Eq(1, t.Done, "done count");

        // Notes queue 4 s each.
        t.Update(new List<ObjFact> { O(1, "Destroy tower", 400f), O(2, "Neutralize officer", 0f, true), O(3, "Exfiltrate", -1f, false, true), O(4, "Find intel") }, 0.1f);
        Eq(NoteKind.Complete, t.Current.Kind, "first note still showing");
        t.Update(new List<ObjFact> { O(1, "Destroy tower", 400f), O(2, "Neutralize officer", 0f, true), O(3, "Exfiltrate", -1f, false, true), O(4, "Find intel") }, 4f);
        Eq(NoteKind.Failed, t.Current.Kind, "failed note next");
        t.Update(new List<ObjFact> { O(1, "Destroy tower", 400f), O(2, "Neutralize officer", 0f, true), O(3, "Exfiltrate", -1f, false, true), O(4, "Find intel") }, 4f);
        Eq(NoteKind.New, t.Current.Kind, "new objective note");
        Eq("Find intel", t.Current.Title, "new title");
        t.Update(new List<ObjFact> { O(1, "Destroy tower", 400f), O(2, "Neutralize officer", 0f, true), O(3, "Exfiltrate", -1f, false, true), O(4, "Find intel") }, 4f);
        Eq(null, t.Current, "queue empties");

        // Tracking from the pause menu: only pending objectives.
        Eq(true, t.Track(4), "track a pending objective"); Eq(4, t.TrackedKey, "tracked");
        Eq(false, t.Track(2), "completed can't be tracked"); Eq(4, t.TrackedKey, "unchanged");
        Eq(false, t.Track(99), "unknown key"); Eq(4, t.TrackedKey, "unchanged");

        // Without auto-track the finished objective is not replaced.
        t.AutoTrackNext = false;
        t.Update(new List<ObjFact> { O(1, "Destroy tower", 400f), O(2, "Neutralize officer", 0f, true), O(3, "Exfiltrate", -1f, false, true), O(4, "Find intel", -1f, true) }, 0.1f);
        Eq(-1, t.TrackedKey, "manual: nothing tracked after completion");
        Eq(null, t.Current.Next, "manual: no next line");

        // Mission end replaces the queue; reported once.
        t.MissionEnd(true);
        Eq(NoteKind.MissionComplete, t.Current.Kind, "mission complete");
        t.MissionEnd(false);
        Eq(NoteKind.MissionComplete, t.Current.Kind, "reported once");
        var none = new ObjectiveTracker();
        none.MissionEnd(true);
        Eq(null, none.Current, "no mission note without objectives");

        // A destroyed entry disappears: tracked objective re-picked.
        var u = new ObjectiveTracker();
        u.Update(new List<ObjFact> { O(1, "A", 10f), O(2, "B", 20f) }, 0.1f);
        u.Update(new List<ObjFact> { O(2, "B", 20f) }, 0.1f);
        Eq(2, u.TrackedKey, "removed tracked objective -> next");
        Eq(null, u.Current, "removal is not a notification");
        // A track chosen in the pause menu survives later updates (v0.55.9).
        u.Update(new List<ObjFact> { O(2, "B", 20f), O(3, "C", 5f) }, 0.1f);
        u.Track(3); u.Update(new List<ObjFact> { O(2, "B", 20f), O(3, "C", 5f) }, 0.1f);
        Eq(3, u.TrackedKey, "manual track kept");
        u.Track(2); u.Update(new List<ObjFact> { O(2, "B", 20f), O(3, "C", 4f) }, 0.1f);
        Eq(2, u.TrackedKey, "farther manual track kept");
        // v0.65.2: A toggles. One current at a time; untracking sticks until the player picks again.
        Eq(true, u.Toggle(3), "toggle untracked -> current"); Eq(3, u.TrackedKey, "switched to 3");
        Eq(ObjState.Pending, u.StateOf(u.Items[0]), "old current is untracked again");
        Eq(true, u.Toggle(3), "toggle current -> untracked"); Eq(-1, u.TrackedKey, "nothing current");
        Eq(true, u.Cleared, "cleared by the player");
        u.Update(new List<ObjFact> { O(2, "B", 20f), O(3, "C", 4f) }, 0.1f);
        Eq(-1, u.TrackedKey, "no auto pick after untrack");
        u.Update(new List<ObjFact> { O(2, "B", 20f), O(3, "C", 4f), O(5, "E", 2f) }, 0.1f);
        Eq(-1, u.TrackedKey, "new objective doesn't re-pick after untrack");
        Eq(true, u.Toggle(2), "pick again"); Eq(false, u.Cleared, "no longer cleared"); Eq(2, u.TrackedKey, "2 current");
        u.Update(new List<ObjFact> { O(2, "B", 20f, true), O(3, "C", 4f), O(5, "E", 2f) }, 0.1f);
        Eq(5, u.TrackedKey, "auto next still works after picking again");
        Eq(false, u.Toggle(2), "completed can't toggle"); Eq(5, u.TrackedKey, "unchanged");
        u.Untrack(); u.Reset();
        Eq(false, u.Cleared, "reset clears untrack");
        Eq(0, u.Items.Count, "reset");

        Console.WriteLine("ObjectiveTests: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
