// UX-V01b-1: vehicle roster / browser rules (VehicleQuery.cs) and the browser sorts it adds to EquipmentQuery.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class VehicleQueryTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        // identity
        Eq("Tank@official", VehicleQuery.Key("Tank", 0, "x", true), "official key");
        Eq("Leo|2".Replace('|', '/') + "@ws:123", VehicleQuery.Key("Leo|2", 123, "", false), "workshop key, separator cleaned");
        Eq("Leo@dir:MyMod", VehicleQuery.Key("Leo", 0, "MyMod", false), "local mod key");
        Eq("a@ws:1", string.Join(",", VehicleQuery.Collisions(new[] { "a@ws:1", "b@ws:1", "a@ws:1" }).ToArray()), "collisions");
        Eq(0, VehicleQuery.Collisions(new[] { "a@ws:1", "a@ws:2" }).Count, "same prefab, other pack = no collision");

        // pools
        var none = new List<PoolEntry>();
        var one = new List<PoolEntry> { new PoolEntry("t@official", "Tank", 0) };
        var mix = new List<PoolEntry> { new PoolEntry("a", "A", 2), new PoolEntry("b", "B", 0), new PoolEntry("c", "C", 0) };
        Eq("None · maps spawn nothing here", VehicleQuery.PoolLine(none), "empty line");
        Eq("Only this vehicle", VehicleQuery.PoolLine(one), "single line");
        Eq("3 vehicles · 2 Common · 1 Rare", VehicleQuery.PoolLine(mix), "mixed line, no percentages");
        Eq("B", VehicleQuery.MainOf(mix).Name, "main = most common tier first, then order");
        Eq("A, B +1 more", VehicleQuery.Short(mix), "short pool line for 3");
        Eq("Tank", VehicleQuery.Short(one), "short pool line for 1");
        Eq("None", VehicleQuery.Short(none), "short pool line, empty");
        Eq(null, VehicleQuery.MainOf(none), "no main");
        Eq(AssignKind.Direct, VehicleQuery.Assign(none, "x"), "empty pool: direct");
        Eq(AssignKind.Direct, VehicleQuery.Assign(one, "x"), "single pool: direct replace");
        Eq(AssignKind.Same, VehicleQuery.Assign(one, "t@official"), "already only this");
        Eq(AssignKind.Direct, VehicleQuery.Assign(new List<PoolEntry> { new PoolEntry("t", "T", 2) }, "t"), "same vehicle at Rare: direct (becomes Common)");
        Eq(AssignKind.Confirm, VehicleQuery.Assign(mix, "a"), "mixed pool: confirm");
        var rc = VehicleQuery.ReplaceConfirm("Tank", mix, "Leo");
        Eq("Replace 3 vehicles in Tank?", rc[0], "replace heading");
        Eq(true, rc[1].Contains("A (Rare)") && rc[1].Contains("only Leo (Common)"), "replace body names tiers");
        Eq("Clear slot", VehicleQuery.ClearConfirm("Tank", 3, "EAGLE")[2], "clear confirm label");
        Eq(true, VehicleQuery.ClearConfirm("Tank", 1, "EAGLE")[1].Contains("1 vehicle from"), "clear singular");

        // copy preview
        var slots = new List<string> { "Tank", "Boat", "AA turret" };
        var turrets = new HashSet<string> { "AA turret" };
        var src = new Dictionary<string, IList<PoolEntry>> { { "Tank", one }, { "Boat", none }, { "AA turret", new List<PoolEntry> { new PoolEntry("aa", "AA", 0) } } };
        var dst = new Dictionary<string, IList<PoolEntry>> { { "Tank", mix }, { "Boat", none }, { "AA turret", none } };
        var p = VehicleQuery.CopyPreview(slots, turrets, src, dst, false);
        Eq(true, p[0].Changed, "tank changes");
        Eq("A (Rare), B, C", p[0].Before, "before text");
        Eq("Tank", p[0].After, "after text");
        Eq(false, p[1].Changed, "boat same");
        Eq(false, p[2].Changed, "turrets excluded stay");
        Eq(true, VehicleQuery.CopyPreview(slots, turrets, src, dst, true)[2].Changed, "turrets included change");
        Eq(true, VehicleQuery.CopySummary(p, "RAVEN", "EAGLE", false).Contains("1 slot changes"), "summary count");
        Eq(false, VehicleQuery.CopyPreview(slots, turrets, dst, dst, true).Any(r => r.Changed), "copy onto same = no change");

        // facts
        var f = VehicleQuery.Facts(new PrefabFacts { Category = "Tank", MadeFor = "Tank", Seats = 2, Weapons = 2, Health = 3000.4f, DamagedBy = 2, Source = "Official" });
        Eq("Category,Made for,Type,Seats,Mounted weapons,Health,Damaged by,Source", string.Join(",", f.Select(k => k.Key).ToArray()), "fact rows");
        Eq("Anti-tank only", f.First(k => k.Key == "Damaged by").Value, "armor words");
        Eq("3000", f.First(k => k.Key == "Health").Value, "health rounded");
        Eq("Category,Type", string.Join(",", VehicleQuery.Facts(new PrefabFacts { Category = "Boat" }).Select(k => k.Key).ToArray()), "unknown facts omitted");
        Eq("Aircraft", VehicleQuery.ClassName(new PrefabFacts { Aircraft = true }), "class");

        // favorites set
        string s = VehicleQuery.Toggle("", "b@ws:1", true); s = VehicleQuery.Toggle(s, "a@official", true);
        Eq("a@official|b@ws:1", s, "favorites sorted set");
        Eq("b@ws:1", VehicleQuery.Toggle(s, "a@official", false), "unfavorite");

        // browser sorts on vehicle items (EquipmentQuery)
        var items = new List<EquipItem>
        {
            new EquipItem { Name = "Jeep", Pack = "Vanilla", Seats = 4, Health = 400, Order = 0 },
            new EquipItem { Name = "Abrams", Pack = "Zeta pack", Seats = 2, Health = 3000, Order = 1 },
            new EquipItem { Name = "Mystery", Pack = "Alpha pack", Order = 2 },
        };
        Func<EquipSort, string> order = so => string.Join(",", EquipmentQuery.List(items, EquipmentQuery.AllTab, EquipmentQuery.AllTags, EquipmentQuery.AllPacks, "", so, false).Select(i => i.Name).ToArray());
        Eq("Jeep,Abrams,Mystery", order(EquipSort.Default), "default order");
        Eq("Mystery,Jeep,Abrams", order(EquipSort.Source), "source order");
        Eq("Jeep,Abrams,Mystery", order(EquipSort.Seats), "seats, unknown last");
        Eq("Abrams,Jeep,Mystery", order(EquipSort.Health), "health, unknown last");
        Eq(EquipSort.Name, EquipmentQuery.NextSort(EquipSort.Default, VehicleQuery.Sorts), "vehicle cycle");
        Eq(EquipSort.Default, EquipmentQuery.NextSort(EquipSort.Health, VehicleQuery.Sorts), "vehicle cycle wraps");
        Eq(EquipSort.Default, EquipmentQuery.NextSort(EquipSort.Reload), "weapon cycle unchanged");
        Eq("Seats", EquipmentQuery.SortName(EquipSort.Seats), "sort name");
        items[0].CustomFacts = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("Seats", "4") };
        Eq(1, EquipmentQuery.Facts(items[0]).Count, "custom facts replace weapon stats");
        Eq("Nothing picked recently|Vehicles you assign show up here.", string.Join("|", EquipmentQuery.EmptyText(EquipmentQuery.RecentTab, null, null, "", 0, "Vehicles you assign show up here.")), "recent hint");

        // picture crop (0.85.0.104)
        var grey = new[] { 40, 40, 40 }; var green = new[] { 30, 120, 30 };
        Eq(1, VehicleQuery.Background(new[] { green, grey, grey, grey }), "vehicle on a corner is not the background");
        Eq(0, VehicleQuery.Background(new[] { grey, grey, grey, grey }), "plain background");
        var sq = VehicleQuery.Crop(30, 30, 59, 59, 96, 1f);
        Eq(true, Math.Abs(sq[2] - sq[3]) < 1e-4 && Math.Abs(sq[2] - 30 * 1.2f / 96) < 1e-3, "square crop with margin");
        var wide = VehicleQuery.Crop(20, 40, 75, 55, 96, 1.5f);
        Eq(true, Math.Abs(wide[2] / wide[3] - 1.5f) < 1e-3 && wide[0] >= 0 && wide[0] + wide[2] <= 1.0001f, "3:2 crop stays inside");
        var tiny = VehicleQuery.Crop(47, 47, 48, 48, 96, 1f);
        Eq(true, Math.Abs(tiny[3] - 0.25f) < 1e-3, "never zooms past 4x");
        var tall = VehicleQuery.Crop(40, 0, 55, 95, 96, 1.5f);
        Eq(true, tall[2] <= 1.6001f && Math.Abs(tall[2] / tall[3] - 1.5f) < 1e-3, "tall vehicle in a wide picture keeps the aspect, capped");

        Console.WriteLine("VehicleQuery: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
