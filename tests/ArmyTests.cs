// Army customization rules (ArmyModel.cs, v0.64).
using System;
using System.Linq;
using RavenfieldController;

static class ArmyTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var rows = new[]
        {
            new VehRow { Name = "M1 Abrams", On = true, Order = 0 },
            new VehRow { Name = "Leopard 2", Official = false, Mod = "Modern Armor Pack", On = true, Tier = 2, Order = 2 },
            new VehRow { Name = "T-72", On = true, Tier = 1, Order = 1 },
            new VehRow { Name = "Maus", Official = false, Mod = "", Order = 3 },
        };
        Eq("M1 Abrams,T-72,Leopard 2,Maus", string.Join(",", VehicleFind.Apply(rows, "").Select(r => r.Name).ToArray()), "game order kept");
        Eq("Leopard 2", string.Join(",", VehicleFind.Apply(rows, "modern").Select(r => r.Name).ToArray()), "search the mod");
        Eq("T-72", string.Join(",", VehicleFind.Apply(rows, " t-7 ").Select(r => r.Name).ToArray()), "search the name");
        Eq(0, VehicleFind.Apply(rows, "abrams armor").Count, "every word must hit one field");
        Eq("Official", VehicleFind.Source(rows[0]), "official source");
        Eq("Modern Armor Pack", VehicleFind.Source(rows[1]), "mod source");
        Eq("Mod", VehicleFind.Source(rows[3]), "mod without a title");

        Eq("3 on", VehicleFind.SlotCount(3), "slot count");
        Eq("0 on  ·  none spawn", VehicleFind.SlotCount(0), "empty slot says none spawn");
        Eq("TANK  ·  3 on  ·  5 vehicles", VehicleFind.CountLine("Tank", false, 3, 5, 5, ""), "count line");
        Eq("TANK  ·  3 on  ·  2 of 5 vehicles  ·  Search: abr", VehicleFind.CountLine("Tank", false, 3, 2, 5, " abr "), "count line with search");
        Eq("ANTI-AIR TURRET  ·  1 on  ·  1 turret", VehicleFind.CountLine("Anti-air turret", true, 1, 1, 1, ""), "turret noun, singular");

        Eq("COMMON", VehicleFind.Pill(true, 0), "pill common");
        Eq("RARE", VehicleFind.Pill(true, 2), "pill rare");
        Eq("OFF", VehicleFind.Pill(false, 2), "pill off");
        Eq("Uncommon  ·  spawns less often", VehicleFind.Spawns(true, 1, "EAGLE"), "spawns uncommon");
        Eq("Off  ·  won't spawn for EAGLE", VehicleFind.Spawns(false, 0, "EAGLE"), "spawns off");
        Eq(0, VehicleFind.NextTier(false, 2), "off turns on as common");
        Eq(1, VehicleFind.NextTier(true, 0), "common > uncommon");
        Eq(0, VehicleFind.NextTier(true, 2), "rare > common");

        Eq("No vehicles in Tank match \"maus\"", VehicleFind.EmptyTitle(" maus ", "Tank"), "empty title");
        Eq("Turn on everything in Tank", VehicleFind.BulkOn("Tank", 5, false), "bulk on");
        Eq("Turn off the 2 shown", VehicleFind.BulkOff("Tank", 2, true), "bulk off with search");

        Eq("TANK  ·  4 on  ·  38 vehicles  ·  All vehicles", VehicleFind.CountLine("Tank", false, 4, 38, 38, "", true), "count line all vehicles");
        Eq("MACHINE GUN TURRET  ·  1 on  ·  6 turrets  ·  All turrets", VehicleFind.CountLine("Machine gun turret", true, 1, 6, 6, "", true), "count line all turrets");

        // v0.64.1 any vehicle in any slot
        Eq(true, VehicleSlots.CanGo(VehKind.Ground, VehKind.Helicopter), "heli in a ground slot");
        Eq(false, VehicleSlots.CanGo(VehKind.Ground, VehKind.Turret), "never a turret in a vehicle slot");
        Eq(false, VehicleSlots.CanGo(VehKind.Turret, VehKind.Boat), "never a vehicle in a turret slot");
        Eq(true, VehicleSlots.CanGo(VehKind.Turret, VehKind.Turret), "turret in another turret slot");
        Eq("ALL TURRETS", VehicleSlots.ViewsFor(true)[1], "turret view name");
        Eq("MADE FOR: ATTACK HELI", VehicleSlots.Tag("Attack helicopter"), "tag short");
        Eq("MADE FOR: TANK", VehicleSlots.Tag("Tank"), "tag");
        Eq("AA turret", VehicleSlots.Short("Anti-air turret"), "short turret");
        Eq("an APC", VehicleSlots.A("APC"), "article keeps acronyms");
        Eq("an attack helicopter", VehicleSlots.A("Attack helicopter"), "article an");
        Eq("a tank", VehicleSlots.A("Tank"), "article a");
        Eq(null, VehicleSlots.Note("Tank", VehKind.Ground, "Tank", VehKind.Ground), "own slot: no note");
        Eq("Made for an attack helicopter. It spawns where maps place a tank. A helicopter there sits on the ground until a pilot takes it.",
           VehicleSlots.Note("Tank", VehKind.Ground, "Attack helicopter", VehKind.Helicopter), "heli at a tank spawn");
        Eq("Made for an APC. It spawns where maps place a tank.", VehicleSlots.Note("Tank", VehKind.Ground, "APC", VehKind.Ground), "same kind");
        Eq(true, VehicleSlots.Note("Light vehicle", VehKind.Ground, "Small boat", VehKind.Boat).EndsWith("can't move."), "boat on land");
        Eq(true, VehicleSlots.Note("Small boat", VehKind.Boat, "Tank", VehKind.Ground).EndsWith("may sink or get stuck."), "land on water");
        Eq(true, VehicleSlots.Note("Anti-air turret", VehKind.Turret, "Machine gun turret", VehKind.Turret).EndsWith("Only the weapon differs."), "turret swap");
        Eq("Attack helicopter (Common), Tank (Rare)", VehicleSlots.AlsoIn(new[] { new System.Collections.Generic.KeyValuePair<string, int>("Attack helicopter", 0), new System.Collections.Generic.KeyValuePair<string, int>("Tank", 2) }), "also in");
        Eq("", VehicleSlots.AlsoIn(new System.Collections.Generic.KeyValuePair<string, int>[0]), "also in none");
        Eq(true, VehicleSlots.SortKey(3, 3, 50) < VehicleSlots.SortKey(0, 3, 0), "own slot first");
        Eq(true, VehicleSlots.SortKey(1, 3, 9) < VehicleSlots.SortKey(5, 3, 0), "then by slot");
        Eq(true, VehicleSlots.SortKey(-1, 3, 0) > VehicleSlots.SortKey(13, 3, 0), "unknown last");

        // v0.64.2 team files
        var f = new[]
        {
            new TeamFileRow { Name = "Default Eagle", Builtin = true },
            new TeamFileRow { Name = "Arctic Commandos", Saved = new DateTime(2026, 11, 28), Own = true },
            new TeamFileRow { Name = "Desert Eagles", Saved = new DateTime(2026, 12, 2), Own = true },
            new TeamFileRow { Name = "WW2 Allies", Mod = "WW2 Pack" },
        };
        Eq("Default Eagle,Desert Eagles,Arctic Commandos,WW2 Allies", string.Join(",", TeamFiles.Apply(f, "", true).Select(r => r.Name).ToArray()), "default pinned, newest first");
        Eq("Default Eagle,Arctic Commandos,Desert Eagles,WW2 Allies", string.Join(",", TeamFiles.Apply(f, "", false).Select(r => r.Name).ToArray()), "by name");
        Eq("WW2 Allies", string.Join(",", TeamFiles.Apply(f, "ww2 pack", true).Select(r => r.Name).ToArray()), "search mod");
        Eq("Default Eagle,Desert Eagles", string.Join(",", TeamFiles.Apply(f, "eagle", true).Select(r => r.Name).ToArray()), "default searchable");
        Eq("Saved 2 Dec 2026  ·  your file", TeamFiles.Line(f[2]), "own line");
        Eq("From mod: WW2 Pack", TeamFiles.Line(f[3]), "mod line");
        Eq("Official team  ·  built in", TeamFiles.Line(f[0]), "default line");
        Eq("4 team files", TeamFiles.CountLine(4, 4, ""), "count");
        Eq("1 of 4 team files  ·  Search: ww2", TeamFiles.CountLine(1, 4, " ww2"), "count search");
        Eq("No team files match \"zz\"  ·  X: change the search", TeamFiles.CountLine(0, 4, "zz"), "count none");
        Eq("Default Raven", TeamFiles.DefaultName(1), "default name");
        Eq("Skin only", TeamFiles.PartLabel(TeamPart.Skin), "part label");
        Eq("Load Desert Eagles into EAGLE", TeamFiles.LoadHeading("Desert Eagles", "EAGLE"), "load heading");
        Eq("Team name  EAGLE\nSkin  Default\nWeapons  14\nVehicles  11  ·  Turrets  2", TeamFiles.Contents("EAGLE", "", 14, 11, 2), "contents");
        Eq(null, TeamFiles.Skipped(new string[0], new string[0]), "nothing skipped");
        Eq("2 items weren't found (mod not installed?): M4 Custom, Leopard 2", TeamFiles.Skipped(new[] { "M4 Custom" }, new[] { "Leopard 2" }), "skipped list");
        Eq(true, TeamFiles.Skipped(Enumerable.Range(0, 8).Select(i => "W" + i).ToList(), null).EndsWith("W5 and 2 more"), "skipped capped");
        Eq("Desert Eagles  ·  changed", TeamFiles.Status("Desert Eagles", true), "status changed");
        Eq("None", TeamFiles.Status("", false), "status none");
        Eq("None  ·  not saved", TeamFiles.Status(null, true), "status none changed");
        Eq("Desert Eagles", TeamFiles.SuggestName("Desert Eagles", "EAGLE"), "suggest loaded");
        Eq("Arctic Force", TeamFiles.SuggestName("", "ARCTIC FORCE!"), "suggest from team name");
        Eq("My team", TeamFiles.SuggestName(null, "!!"), "suggest fallback");

        // v0.64.3 summary
        Eq("Skin  Arctic Commandos\nWeapons  14 on (3 from mods)\nVehicles  11 on in 9 of 14 slots", TeamFiles.Summary("Arctic Commandos", 14, 3, 11, 9, 14), "summary");
        Eq("Skin  Default\nWeapons  20 on\nVehicles  14 on in 14 of 14 slots", TeamFiles.Summary(null, 20, 0, 14, 14, 14), "summary default");
        Eq("Desert Eagles  ·  changed  ·  14 weapons  ·  11 vehicles and turrets  ·  A to edit", TeamFiles.CardLine("Desert Eagles", true, 14, 11), "card line file");
        Eq("14 weapons  ·  11 vehicles and turrets  ·  A to edit", TeamFiles.CardLine("", true, 14, 11), "card line no file");

        Console.WriteLine("ArmyTests: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
