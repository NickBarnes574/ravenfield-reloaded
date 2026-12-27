using System;
using System.Collections.Generic;
using RavenfieldController;

static class ControlsRefTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL ControlsRef " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        // Opens on the player's context.
        Eq(RefTab.Infantry, ControlsRefModel.OpenTab(true, false, false, false), "on foot");
        Eq(RefTab.Infantry, ControlsRefModel.OpenTab(false, true, true, false), "dead -> infantry");
        Eq(RefTab.Aircraft, ControlsRefModel.OpenTab(true, true, true, false), "plane");
        Eq(RefTab.Helicopter, ControlsRefModel.OpenTab(true, true, false, true), "heli");
        Eq(RefTab.Ground, ControlsRefModel.OpenTab(true, true, false, false), "car / boat");

        // LB / RB wrap.
        Eq(RefTab.Squad, ControlsRefModel.Cycle(RefTab.Infantry, -1), "LB wraps");
        Eq(RefTab.Infantry, ControlsRefModel.Cycle(RefTab.Squad, 1), "RB wraps");
        Eq(RefTab.Ground, ControlsRefModel.Cycle(RefTab.Infantry, 1), "RB");
        Eq(ControlsRefModel.TabCount, ControlsRefModel.TabNames.Length, "names");

        // Diagram tables = Layouts.Ctx (OnFoot 0, Ground 1, Plane 2, Helicopter 3).
        Eq(0, ControlsRefModel.LayoutIndex(RefTab.Infantry), "infantry ctx");
        Eq(1, ControlsRefModel.LayoutIndex(RefTab.Ground), "ground ctx");
        Eq(2, ControlsRefModel.LayoutIndex(RefTab.Aircraft), "plane ctx");
        Eq(3, ControlsRefModel.LayoutIndex(RefTab.Helicopter), "heli ctx");
        Eq(-1, ControlsRefModel.LayoutIndex(RefTab.Squad), "squad own table");

        Eq("Your current context", ControlsRefModel.ContextNote(RefTab.Ground, RefTab.Ground), "note");
        Eq("", ControlsRefModel.ContextNote(RefTab.Squad, RefTab.Ground), "no note");

        var sq = ControlsRefModel.SquadPad(true);
        Eq(true, sq.ContainsKey("LB"), "squad LB");
        Eq("Map", ControlsRefModel.SquadPad(false)["View"], "View without tactical map");
        Eq("Silencers: on or off for you and the squad", ControlsRefModel.SquadWheel(false)[2], "wheel: silencers");
        Eq("Squad map", ControlsRefModel.SquadWheel(false)[5], "wheel: maps after the orders");

        // Keyboard rows: every tab has rows, no empty bind lists, no duplicate labels.
        foreach (RefTab t in Enum.GetValues(typeof(RefTab)))
        {
            var rows = ControlsRefModel.Keyboard(t);
            Eq(true, rows.Count > 0, t + " has rows");
            var seen = new HashSet<string>();
            foreach (var r in rows)
            {
                Eq(true, r.Binds != null && r.Binds.Length > 0, t + " " + r.Label + " binds");
                Eq(true, seen.Add(r.Label), t + " " + r.Label + " unique");
            }
        }
        bool alt;
        Eq("Horizontal", ControlsRefModel.BindName("Horizontal~", out alt), "alt name"); Eq(true, alt, "alt flag");
        Eq("Fire", ControlsRefModel.BindName("Fire", out alt), "name"); Eq(false, alt, "no alt");

        var caps = ControlsRefModel.Keycaps(new[] { "W", "None", "LeftShift", "", "W", "Alpha1" });
        Eq(3, caps.Count, "keycaps skip unbound + repeats");
        Eq("Shift", caps[1], "keycap name");
        Eq("1", caps[2], "alpha keycap");

        Console.WriteLine("ControlsRef: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
