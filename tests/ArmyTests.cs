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

        Console.WriteLine("ArmyTests: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
