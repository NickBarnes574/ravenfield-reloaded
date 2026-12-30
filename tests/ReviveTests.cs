// Spec Ops revive rules (ReviveModel.cs): health, who goes, when they drag, waiting for a squadmate, and the words.
using System;
using System.Collections.Generic;
using RavenfieldController;
using M = RavenfieldController.ReviveModel;

static class ReviveTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL Revive " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        Eq("30", M.Health(100f).ToString("0.##"), "30% health");
        Eq(1f, M.Health(1f), "never revived dead");

        // Squadmates: further while following you, not far in a fight or on hold.
        Eq(true, M.SquadGoes(35f, true, false), "following");
        Eq(false, M.SquadGoes(35f, false, false), "holding");
        Eq(false, M.SquadGoes(35f, true, true), "in a fight");
        Eq(true, M.SquadGoes(15f, false, true), "close by in a fight");

        // Others.
        Eq(true, M.OtherGoes(20f, 0f, true, false, -1f), "alert and quiet");
        Eq(false, M.OtherGoes(20f, 0f, false, false, -1f), "an unaware guard doesn't");
        Eq(false, M.OtherGoes(20f, 0f, true, true, -1f), "not under fire");
        Eq(false, M.OtherGoes(20f, 0f, true, false, 15f), "not with an enemy close");
        Eq(true, M.OtherGoes(20f, 0f, true, false, 80f), "with one far away");
        Eq(false, M.OtherGoes(40f, 0f, true, false, -1f), "too far");
        Eq(false, M.OtherGoes(20f, -9f, true, false, -1f), "another floor");
        Eq(true, M.TurnsBack(true, 15f), "turns back under fire");
        Eq(false, M.TurnsBack(true, 5f), "almost there");

        Eq(true, M.SafeSpot(8f, true), "behind a wall");
        Eq(false, M.SafeSpot(8f, false), "in the open");
        Eq(false, M.SafeSpot(1f, true), "is there already");
        Eq(false, M.SafeSpot(30f, true), "too far to drag");

        // You are down.
        Eq(true, M.WaitsForYou(true, false, 12f, 0, 0f), "a squadmate is near");
        Eq(false, M.WaitsForYou(false, false, 12f, 0, 0f), "your shot is used");
        Eq(false, M.WaitsForYou(true, false, -1f, 0, 0f), "nobody can come");
        Eq(false, M.WaitsForYou(true, true, 12f, 0, 0f), "in the water");
        Eq(false, M.WaitsForYou(true, false, 12f, M.YouTries, 5f), "two tries");
        Eq(false, M.WaitsForYou(true, false, 12f, 1, 25f), "too long ago");

        // The job is only lost with the soldier.
        Eq(true, SquadRolesModel.Down(SquadJob.Support, false, true).Contains("revive"), "support can come back");
        Eq(false, SquadRolesModel.Lost(SquadJob.Support, false, true).Contains("revive"), "or is lost");
        Eq(true, SquadRolesModel.Down(SquadJob.Radio, false, true).Contains("give the role to somebody else"), "or somebody takes over");
        Eq(true, M.Down("TALON-3", false).Contains("used up"), "no second time");
        Eq("TALON-2 got you back up", M.Back("TALON-1", "TALON-2", true, false), "you are back");

        string c, v;
        DeathModel.Countdown(new DeathFacts { ReviveBy = "TALON-2" }, out c, out v);
        Eq("Help is coming|TALON-2", c + "|" + v, "death card");

        Eq(true, So01Settings.From(null).Revive, "default on");
        Eq(false, So01Settings.From(new Dictionary<string, string> { { M.KOn, "0" } }).Revive, "off");
        Eq(true, M.KOn.StartsWith("x:"), "a Reloaded field");

        Console.WriteLine("ReviveTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
