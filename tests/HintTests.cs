// First-time control hints (HintModel.cs): the words and buttons, one at a time and once, only in quiet moments.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.HintModel;

static class HintTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL Hint " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static string S(Hint h, PromptDevice d, bool legacy = false, string soldiers = "H")
    {
        var p = PromptModel.Parts(M.Spec(h, legacy, "F", "J", "P", "B", soldiers, "U", "X"), d);
        return p == null ? "null" : string.Join(" ", p.Select(x => x.Text.Length > 0 && x.Kind != PartKind.Glyph ? x.Text : x.Button).ToArray());
    }

    // Frames of 0.1 s; returns the time after them.
    static float Run(HintPlan p, float from, float seconds, bool calm, bool hide, Func<Hint, bool> can)
    {
        int n = (int)Math.Round(seconds * 10f);
        for (int i = 1; i <= n; i++) p.Step(from + i * 0.1f, calm, hide, can);
        return from + n * 0.1f;
    }

    public static int Run()
    {
        // The button for the device, held where the control is held, on the keyboard too.
        Eq("Hold LB", S(Hint.SquadWheel, PromptDevice.Xbox), "squad wheel on a pad");
        Eq("Hold J", S(Hint.SquadWheel, PromptDevice.Keyboard), "squad wheel on a keyboard");
        Eq("DRight", S(Hint.Pda, PromptDevice.PlayStation), "PDA on a pad");
        Eq("P", S(Hint.Pda, PromptDevice.Keyboard), "PDA on a keyboard");
        Eq("Hold P", S(Hint.Beacon, PromptDevice.Keyboard), "beacon: the PDA key, held");
        Eq("Hold X", S(Hint.Revive, PromptDevice.Xbox), "revive");
        Eq("U", S(Hint.Silencers, PromptDevice.Keyboard), "silencers have their own key");
        Eq("Hold LB", S(Hint.Silencers, PromptDevice.Xbox), "and are on the wheel on a pad");
        Eq("DUp", S(Hint.Launcher, PromptDevice.Xbox), "launcher on a pad"); Eq("X", S(Hint.Launcher, PromptDevice.Keyboard), "and on the game's fire mode key");
        Eq("DLeft", S(Hint.GunWheel, PromptDevice.Xbox), "gun wheel on a pad");
        Eq("LT + RT", string.Join(" ", PromptModel.Parts(M.Spec(Hint.SetOff, false, "F", "J", "P", "B", "H", "U", "X", "L", "Mouse1"), PromptDevice.Xbox).Select(x => x.Kind == PartKind.Plus ? "+" : x.Button).ToArray()), "set off charges on a pad"); Eq(1, PromptModel.Parts(M.Spec(Hint.SetOff, false, "F", "J", "P", "B", "H", "U", "X", "L", "Mouse1"), PromptDevice.Keyboard).Count, "and the aim key on a keyboard");
        Eq("null", S(Hint.Switch, PromptDevice.Keyboard, false, "None"), "no key bound: no hint");
        Eq("null", S(Hint.Switch, PromptDevice.Xbox, true), "legacy hold-map: D-pad up is deployment");
        Eq("Hold H", S(Hint.Switch, PromptDevice.Keyboard, true), "but the keyboard still has it");
        foreach (var h in M.All)
        {
            var t = M.Text(h);
            Eq(true, t.Title.Length > 0 && t.Title.Length <= 28, h + " has a short title");
            foreach (bool k in new[] { false, true }) Eq(true, t.Line(k).Length > 0 && t.Line(k).Length <= 90 && !t.Line(k).EndsWith("."), h + " has one line of help");
            Eq(false, t.Line(true).Contains("stick"), h + " doesn't mention a stick on a keyboard");
        }

        // Waits for a quiet moment.
        Func<Hint, bool> all = h => true;
        var p = new HintPlan(null);
        float now = Run(p, 0f, M.Quiet - 1f, true, false, all);
        Eq(null, p.Up, "not at once");
        now = Run(p, now, 0.1f, false, false, all);
        now = Run(p, now, M.Quiet - 1f, true, false, all);
        Eq(null, p.Up, "a prompt in between starts the wait again");
        now = Run(p, now, 1.5f, true, false, all);
        Eq(Hint.Revive, p.Up, "the most urgent one first");
        Eq(false, p.Changed, "not counted yet");

        // A fight takes it away; cut short, it comes back.
        now = Run(p, now, 1f, false, true, all);
        Eq(null, p.Up, "gone in a fight");
        Eq(false, p.Seen(Hint.Revive), "too short to count");
        now = Run(p, now, 300f, false, true, all);
        Eq(null, p.Up, "nothing during the fight");
        now = Run(p, now, M.Quiet + 0.5f, true, false, all);
        Eq(Hint.Revive, p.Up, "comes back afterwards");
        now = Run(p, now, M.CountsAfter + 0.5f, true, false, all);
        now = Run(p, now, 0.1f, false, true, all);
        Eq(true, p.Seen(Hint.Revive), "long enough to have been read");
        Eq(true, p.Changed, "to be saved");

        // Something else to read doesn't remove a hint that is up.
        now = Run(p, now, M.Gap - 5f, true, false, all);
        Eq(null, p.Up, "a pause between hints");
        now = Run(p, now, 6f, true, false, all);
        Eq(Hint.BeaconBack, p.Up, "then the next one");
        now = Run(p, now, 2f, false, false, all);
        Eq(Hint.BeaconBack, p.Up, "a message elsewhere on screen leaves it up");
        now = Run(p, now, M.Shows, true, false, all);
        Eq(null, p.Up, "ends by itself");
        Eq(true, p.Seen(Hint.BeaconBack), "and counts");

        // Using the control ends its hint, or means it never shows.
        now = Run(p, now, M.Gap + 0.5f, true, false, all);
        Eq(Hint.SquadWheel, p.Up, "third");
        p.Used(Hint.SquadWheel);
        Eq(null, p.Up, "you did it");
        p.Used(Hint.Vehicles);
        now = Run(p, now, M.Gap + 1f, true, false, all);
        Eq(Hint.Beacon, p.Up, "vehicles skipped: used already");
        now = Run(p, now, 0.2f, true, false, h => h != Hint.Beacon);
        Eq(null, p.Up, "gone when it can't be used any more");
        Eq(false, p.Seen(Hint.Beacon), "and not counted");

        // Only what can be used now, every one once, then never again.
        p = new HintPlan(new[] { "Pda", " Switch ", "", "SomethingNewer" });
        Eq(2, p.Count, "two known from the file");
        var shown = new List<Hint>(); Hint? was = null; now = 0f;
        for (int i = 0; i < 10000; i++) { now += 0.1f; p.Step(now, true, false, h => h != Hint.Drones); if (p.Up != was && p.Up != null) shown.Add(p.Up.Value); was = p.Up; }
        Eq("Revive BeaconBack SquadWheel Vehicles Beacon Support Mortar Launcher GunWheel Silencers ScopeZoom TopDirect SetOff", string.Join(" ", shown.Select(h => h.ToString()).ToArray()), "each once");
        Eq(true, p.Lines.Contains("SomethingNewer"), "lines of another version are kept");
        Eq(M.All.Length - 1, p.Count, "all but the drones");

        p.Changed = false; p.Forget();
        Eq(0, p.Count, "show again"); Eq(true, p.Changed, "is saved");
        now = Run(p, now, M.Quiet + 0.5f, true, false, all);
        Eq(Hint.Revive, p.Up, "and starts over");
        Eq(0f, new HintPlan(null).Alpha(5f), "nothing up is invisible");
        Eq(1f, p.Alpha(now + 2f), "fully there in the middle");

        Console.WriteLine("HintTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
