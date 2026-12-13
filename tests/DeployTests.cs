// Tests for the UX-04 deployment workspace rules (DeployModel.cs). Run: ./tests/run.sh
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class DeployTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL deploy " + what + ": want " + want + ", got " + got); }
    }

    static DeployPoint P(string letter, string name, int owner, bool contested = false, bool front = false, bool active = true)
    {
        return new DeployPoint { Id = DeployModel.Id(letter, name), Letter = letter, Name = name, Active = active,
            Facts = new SpawnFacts { Name = name, Owner = owner, PlayerTeam = 0, Contested = contested, FrontLine = front } };
    }

    public static int Run()
    {
        var all = new List<DeployPoint> { P("C", "Hill", 1), P("A", "Base", 0), P("E", "Depot", 0, contested: true), P("B", "Farm", -1), P("D", "Gate", 0, front: true), P("F", "Old", 0, active: false) };
        var list = DeployModel.ListPoints(all);
        Eq("A,D,E", string.Join(",", list.Select(p => p.Letter)), "list = active friendly points in letter order");
        var many = DeployModel.ListPoints(new[] { P("AA", "x", 0), P("Z", "y", 0), P("B", "z", 0) });
        Eq("B,Z,AA", string.Join(",", many.Select(p => p.Letter)), "letters past Z sort after Z");

        // Looks: focus and selection are independent; contested is a warning, not a block (D3).
        var e = list[2];
        var look = DeployModel.Look(e, e.Id, null, true);
        Eq(true, look.Focused, "focused"); Eq(false, look.Selected, "focused only is not selected");
        Eq(true, look.Available, "contested friendly is deployable"); Eq(true, look.Warning, "contested warns");
        look = DeployModel.Look(e, list[0].Id, e.Id, true);
        Eq(false, look.Focused, "selected only is not focused"); Eq(true, look.Selected, "selected");
        look = DeployModel.Look(e, e.Id, e.Id, true);
        Eq(true, look.Focused && look.Selected, "focused and selected together");
        Eq("Enemy held", DeployModel.Look(all[0], null, null, true).Reason, "enemy reason");
        Eq("Neutral", DeployModel.Look(all[3], null, null, true).Reason, "neutral reason");
        Eq("Spawn choice locked", DeployModel.Look(list[0], null, null, false).Reason, "game locks spawn choice");
        Eq(false, DeployModel.Look(all[5], null, null, true).Available, "inactive point unavailable");

        Eq("Contested · deployable", DeployModel.RowStatus(e.Facts), "contested status");
        Eq("Ready", DeployModel.RowStatus(list[0].Facts), "ready status");
        list[1].Facts.Vehicles.Add("Jeep"); list[1].Facts.Vehicles.Add("Tank");
        Eq("Front line · 2 vehicles", DeployModel.RowStatus(list[1].Facts), "front line with vehicles");
        Eq("Enemy held", DeployModel.RowStatus(all[0].Facts), "enemy status has no vehicles");

        // Destination: confirmed, else the game's default; a lost confirmed point blocks and is never swapped.
        bool lost;
        var f = new DeployFacts { DefaultId = list[1].Id };
        Eq(list[1].Id, DeployModel.Destination(list, f, out lost), "no choice: game default");
        Eq(false, lost, "default is not lost");
        f.ConfirmedId = list[2].Id;
        Eq(list[2].Id, DeployModel.Destination(list, f, out lost), "confirmed point wins");
        var listLost = DeployModel.ListPoints(new[] { P("A", "Base", 0), P("D", "Gate", 0), P("E", "Depot", 1) });
        Eq(null, DeployModel.Destination(listLost, f, out lost), "confirmed point lost: no silent swap");
        Eq(true, lost, "lost flag");
        Eq("Your spawn point was lost. Choose another", DeployModel.Blocked(listLost, f), "lost blocks deploy");
        Eq("CHOOSE A SPAWN POINT", DeployModel.PrimaryLabel(listLost, f), "lost label");
        Eq(null, DeployModel.Blocked(list, f), "confirmed valid: not blocked");
        Eq("DEPLOY AT E", DeployModel.PrimaryLabel(list, f), "deploy label names the destination");
        f.Alive = true;
        Eq("RESPAWN AT E", DeployModel.PrimaryLabel(list, f), "alive: respawn label");
        var none = new DeployFacts();
        Eq("No spawn point available", DeployModel.Blocked(new List<DeployPoint>(), none), "no points blocks");
        Eq(null, DeployModel.Blocked(new List<DeployPoint>(), new DeployFacts { SpecOps = true }), "Spec Ops never blocked here");
        Eq("DEPLOY", DeployModel.PrimaryLabel(new List<DeployPoint>(), new DeployFacts { SpecOps = true }), "Spec Ops label");
        Eq("Default spawn point (A on a row to choose)", DeployModel.Summary(list, new DeployFacts { DefaultId = list[0].Id }), "default summary");
        Eq("Ready to deploy", DeployModel.Summary(list, new DeployFacts { ConfirmedId = list[0].Id }), "confirmed summary");

        // Initial focus: destination row, else first available, -1 for Spec Ops / empty.
        Eq(2, DeployModel.InitialRow(list, new DeployFacts { ConfirmedId = list[2].Id }), "initial = confirmed row");
        Eq(1, DeployModel.InitialRow(list, new DeployFacts { DefaultId = list[1].Id }), "initial = default row");
        Eq(0, DeployModel.InitialRow(listLost, new DeployFacts { ConfirmedId = "E|Depot" }), "lost: first available row");
        Eq(-1, DeployModel.InitialRow(list, new DeployFacts { SpecOps = true }), "Spec Ops: no row");
        Eq(-1, DeployModel.InitialRow(new List<DeployPoint>(), new DeployFacts()), "empty: no row");
        Eq(-1, DeployModel.InitialRow(list, new DeployFacts { CanPick = false }), "spawn choice locked: no row");

        // Regions (D1).
        var r = DeployModel.Regions(3, true, 6, false);
        Eq("Map,List,Loadout", string.Join(",", r), "all regions, screen order");
        Eq("List,Loadout", string.Join(",", DeployModel.Regions(2, true, 0, false)), "map skipped without points");
        Eq("List,Loadout", string.Join(",", DeployModel.Regions(0, true, 4, true)), "Spec Ops: briefing list, no map");
        Eq("Map,Loadout", string.Join(",", DeployModel.Regions(0, true, 4, false)), "no rows: list skipped");
        Eq(DeployRegion.Loadout, DeployModel.Cycle(r, DeployRegion.List, 1), "RT: list -> loadout");
        Eq(DeployRegion.Map, DeployModel.Cycle(r, DeployRegion.Loadout, 1), "RT wraps loadout -> map");
        Eq(DeployRegion.Map, DeployModel.Cycle(r, DeployRegion.List, -1), "LT: list -> map");
        Eq(DeployRegion.Map, DeployModel.Cycle(r, null, 1), "RT with no region -> first");
        Eq((DeployRegion?)null, DeployModel.Cycle(new List<DeployRegion>(), DeployRegion.List, 1), "no regions");
        var rp = DeployModel.Regions(3, true, 6, false, true);
        Eq("Presets,Map,List,Loadout", string.Join(",", rp), "presets column first (left)");
        Eq("Presets,List,Loadout", string.Join(",", DeployModel.Regions(0, true, 4, true, true)), "Spec Ops keeps presets");
        Eq(DeployRegion.Map, DeployModel.Cycle(rp, DeployRegion.Presets, 1), "RT: presets -> map");
        Eq(DeployRegion.Presets, DeployModel.Cycle(rp, DeployRegion.Map, -1), "LT: map -> presets");
        Eq(DeployRegion.Presets, DeployModel.Cycle(rp, DeployRegion.Loadout, 1), "RT wraps loadout -> presets");

        // Shortcut ownership (D4: no leaks into pickers, dialogs, pause, Battle Plan, typing).
        Eq(true, DeployModel.ShortcutOwned(new DeployFacts()), "plain deploy owns Start");
        Eq(false, DeployModel.ShortcutOwned(new DeployFacts { PickerOpen = true }), "picker");
        Eq(false, DeployModel.ShortcutOwned(new DeployFacts { ModalOpen = true }), "dialog");
        Eq(false, DeployModel.ShortcutOwned(new DeployFacts { Paused = true }), "pause");
        Eq(false, DeployModel.ShortcutOwned(new DeployFacts { BattlePlanTab = true }), "battle plan tab");
        Eq(false, DeployModel.ShortcutOwned(new DeployFacts { Typing = true }), "typing");

        Console.WriteLine("Deploy: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
