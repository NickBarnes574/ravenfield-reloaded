using System;
using System.Collections.Generic;
using RavenfieldController;

// UX-01: the interaction contract (InteractionModel). Acceptance: toggles in one press, left/right step simple
// values, focus/left/right never mutate where they shouldn't, prompts only list real actions.
static class InteractionTests
{
    public static int Run()
    {
        int run = 0, failed = 0;
        Action<object, object, string> eq = (w, g, what) => { run++; if (!Equals(w, g)) { failed++; Console.WriteLine("FAIL Interaction " + what + ": want " + w + " got " + g); } };
        Func<bool, bool, bool, bool, bool, bool, bool, int, RowKind> C = InteractionModel.Classify;

        // Classify(header, hasValue, hasChange, hasActivate, locked, toggle, number, options)
        eq(RowKind.Header, C(true, false, false, false, false, false, false, 0), "header");
        eq(RowKind.Info, C(false, true, false, false, false, false, false, 0), "info row");
        eq(RowKind.Toggle, C(false, true, true, false, false, true, false, 2), "toggle");
        eq(RowKind.Number, C(false, true, true, false, false, false, true, 0), "number");
        eq(RowKind.ShortChoice, C(false, true, true, false, false, false, false, 3), "short choice");
        eq(RowKind.ShortChoice, C(false, true, true, false, false, false, false, InteractionModel.ShortChoiceMax), "short at the limit");
        eq(RowKind.LongChoice, C(false, true, true, false, false, false, false, InteractionModel.ShortChoiceMax + 1), "long choice");
        eq(RowKind.ShortChoice, C(false, true, true, false, false, false, false, 0), "unknown count = short");
        eq(RowKind.Route, C(false, true, false, true, false, false, false, 0), "route");
        eq(RowKind.Route, C(false, true, true, true, false, false, false, 0), "activate wins over change (picker rows)");
        eq(RowKind.Locked, C(false, true, true, false, true, true, false, 2), "locked toggle");
        eq(RowKind.Info, C(false, true, false, false, true, false, false, 0), "locked info stays info");

        // Toggle: one A press flips; left/right set explicitly and never flip back.
        eq(RowOutcome.Flip, InteractionModel.Outcome(RowKind.Toggle, RowInput.A, false), "toggle A off");
        eq(RowOutcome.Flip, InteractionModel.Outcome(RowKind.Toggle, RowInput.A, true), "toggle A on");
        eq(RowOutcome.SetOff, InteractionModel.Outcome(RowKind.Toggle, RowInput.Left, true), "toggle left when on");
        eq(RowOutcome.None, InteractionModel.Outcome(RowKind.Toggle, RowInput.Left, false), "toggle left when off");
        eq(RowOutcome.SetOn, InteractionModel.Outcome(RowKind.Toggle, RowInput.Right, false), "toggle right when off");
        eq(RowOutcome.None, InteractionModel.Outcome(RowKind.Toggle, RowInput.Right, true), "toggle right when on");
        // Simple values: left/right step, A is not a silent shortcut.
        eq(RowOutcome.StepUp, InteractionModel.Outcome(RowKind.ShortChoice, RowInput.Right, false), "choice right");
        eq(RowOutcome.StepDown, InteractionModel.Outcome(RowKind.ShortChoice, RowInput.Left, false), "choice left");
        eq(RowOutcome.None, InteractionModel.Outcome(RowKind.ShortChoice, RowInput.A, false), "choice A");
        eq(RowOutcome.StepUp, InteractionModel.Outcome(RowKind.Number, RowInput.Right, false), "number right");
        eq(RowOutcome.None, InteractionModel.Outcome(RowKind.Number, RowInput.A, false), "number A");
        eq(RowOutcome.OpenList, InteractionModel.Outcome(RowKind.LongChoice, RowInput.A, false), "long A opens list");
        eq(RowOutcome.StepDown, InteractionModel.Outcome(RowKind.LongChoice, RowInput.Left, false), "long left");
        eq(RowOutcome.Activate, InteractionModel.Outcome(RowKind.Route, RowInput.A, false), "route A");
        eq(RowOutcome.None, InteractionModel.Outcome(RowKind.Route, RowInput.Right, false), "route right");
        eq(RowOutcome.ExplainLock, InteractionModel.Outcome(RowKind.Locked, RowInput.A, false), "locked A");
        eq(RowOutcome.ExplainLock, InteractionModel.Outcome(RowKind.Locked, RowInput.Left, false), "locked left");
        eq(RowOutcome.None, InteractionModel.Outcome(RowKind.Info, RowInput.A, false), "info A");
        eq(RowOutcome.None, InteractionModel.Outcome(RowKind.Header, RowInput.Right, false), "header right");

        // Left/right belong to value rows, so they never leave the region from there.
        foreach (RowKind k in new[] { RowKind.Toggle, RowKind.ShortChoice, RowKind.Number, RowKind.LongChoice, RowKind.Locked })
            eq(true, InteractionModel.OwnsSideways(k), "owns sideways " + k);
        foreach (RowKind k in new[] { RowKind.Route, RowKind.Info, RowKind.Header })
            eq(false, InteractionModel.OwnsSideways(k), "free sideways " + k);

        // Prompts list only real actions.
        var p = new List<KeyValuePair<string, string>>();
        InteractionModel.Prompts(RowKind.Toggle, false, null, p);
        eq("A:Turn on", Join(p), "toggle prompt off");
        p.Clear(); InteractionModel.Prompts(RowKind.Toggle, true, null, p);
        eq("A:Turn off", Join(p), "toggle prompt on");
        p.Clear(); InteractionModel.Prompts(RowKind.Number, false, null, p);
        eq("DLR:Change", Join(p), "number prompt has no A");
        p.Clear(); InteractionModel.Prompts(RowKind.LongChoice, false, null, p);
        eq("A:Choose,DLR:Change", Join(p), "long prompt");
        p.Clear(); InteractionModel.Prompts(RowKind.Route, false, "Edit teams", p);
        eq("A:Edit teams", Join(p), "route prompt label");
        p.Clear(); InteractionModel.Prompts(RowKind.Route, false, null, p);
        eq("A:Open", Join(p), "route default");
        p.Clear(); InteractionModel.Prompts(RowKind.Info, false, null, p);
        eq("", Join(p), "info has no prompt");
        foreach (var x in new[] { "A", "DLR" }) eq(true, UiRules.IsKnownKey(x), "known key " + x);

        // Region cycling wraps; no regions = -1.
        eq(1, InteractionModel.CycleRegion(0, 3, 1), "next region");
        eq(0, InteractionModel.CycleRegion(2, 3, 1), "next wraps");
        eq(2, InteractionModel.CycleRegion(0, 3, -1), "previous wraps");
        eq(0, InteractionModel.CycleRegion(-1, 3, 1), "from none forward");
        eq(2, InteractionModel.CycleRegion(-1, 3, -1), "from none back");
        eq(-1, InteractionModel.CycleRegion(0, 0, 1), "no regions");

        // Focus restore: same id, else same index, else the last row; empty list = -1.
        var ids = new List<string> { "Mode", "Bots", "Length" };
        eq(2, InteractionModel.RestoreIndex(ids, "Length", 0), "restore by id");
        eq(1, InteractionModel.RestoreIndex(ids, "Gone", 1), "restore by index");
        eq(2, InteractionModel.RestoreIndex(ids, "Gone", 7), "restore past the end -> last");
        eq(0, InteractionModel.RestoreIndex(ids, null, -1), "no memory -> first");
        eq(-1, InteractionModel.RestoreIndex(new List<string>(), "Mode", 0), "empty");

        Console.WriteLine("Interaction: " + run + " checks, " + failed + " failed");
        return failed;
    }

    static string Join(List<KeyValuePair<string, string>> p)
    {
        var s = new List<string>();
        foreach (var kv in p) s.Add(kv.Key + ":" + kv.Value);
        return string.Join(",", s);
    }
}
