// Spec Ops squad specialists (SquadRolesModel.cs): who gets which job, what can be recovered, when kits are picked up.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class SquadRolesTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static string S(int[] a) { return string.Join(",", a.Select(x => x.ToString()).ToArray()); }

    public static int Run()
    {
        // AntiTank, Drone, Radio, Medic, Ammo, Engineer
        Eq("0,1,2,3,4,5", S(SquadRolesModel.Assign(6, 0, true, true)), "six squadmates: one job each");
        Eq("0,1,2,3,4,5", S(SquadRolesModel.Assign(9, 0, true, true)), "more squadmates: the rest are plain soldiers");
        Eq("0,1,2,0,1,2", S(SquadRolesModel.Assign(3, 0, true, true)), "three squadmates: two jobs each");
        Eq("0,0,0,0,0,0", S(SquadRolesModel.Assign(1, 0, true, true)), "one squadmate does it all");
        Eq("2,0,1,3,0,1", S(SquadRolesModel.Assign(4, 2, true, true)), "the launcher stays with its carrier");
        Eq("0,-1,-1,1,2,3", S(SquadRolesModel.Assign(6, 0, false, false)), "no drones or call-ins this match: nobody for them");
        Eq("-1,0,1,2,3,4", S(SquadRolesModel.Assign(6, -1, true, true)), "no launcher in this army");
        Eq("-1,-1,-1,-1,-1,-1", S(SquadRolesModel.Assign(0, -1, true, true)), "alone");

        var kits = Enum.GetValues(typeof(SquadJob)).Cast<SquadJob>().Where(SquadRolesModel.Recoverable).ToArray();
        Eq("AntiTank,Drone,Radio", string.Join(",", kits.Select(k => k.ToString()).ToArray()), "equipment can be picked up, skills can't");
        foreach (SquadJob j in Enum.GetValues(typeof(SquadJob)))
        {
            Eq(SquadRolesModel.Recoverable(j), SquadRolesModel.LostRadio(j, "TALON-2").Contains("still with the body"), j + " radio line");
            Eq(!SquadRolesModel.Recoverable(j), SquadRolesModel.Lost(j).Contains("this mission"), j + " message");
        }
        Eq(6, Enum.GetValues(typeof(SquadJob)).Cast<SquadJob>().Select(SquadRolesModel.Icon).Distinct().Count(), "an icon each");
        Eq(6, Enum.GetValues(typeof(SquadJob)).Cast<SquadJob>().Select(SquadRolesModel.Gear).Distinct().Count(), "a look each");

        Eq(null, SquadRolesModel.Block(SquadJob.Drone, false, false, false, false), "roles off: drones as before");
        Eq(null, SquadRolesModel.Block(SquadJob.Drone, true, true, false, false), "operator alive");
        Eq("Pick up the drone kit first", SquadRolesModel.Block(SquadJob.Drone, true, false, false, false), "operator dead");
        Eq("Pick up the radio first", SquadRolesModel.Block(SquadJob.Radio, true, false, false, false), "radio operator dead");
        Eq("Your operator is in a vehicle", SquadRolesModel.Block(SquadJob.Drone, true, true, true, false), "operator seated");
        Eq(null, SquadRolesModel.Block(SquadJob.Radio, true, true, true, false), "the radio works from a vehicle");

        Eq(4, SquadRolesModel.FreeSlot(new[] { true, true, true, true, false }, 4, 3, 2), "free slot");
        Eq(-1, SquadRolesModel.FreeSlot(new[] { true, true, true, true, true }, 4, 3, 2), "no free slot");
        Eq(SquadJob.Medic, SquadRolesModel.Shown(new[] { SquadJob.Drone, SquadJob.Medic }).Value, "the irreplaceable job shows");
        Eq(false, SquadRolesModel.Shown(new SquadJob[0]).HasValue, "plain soldier");

        Eq(true, SquadRolesModel.PicksUp(true, 2f, 0.5f, 0f), "you pick it up at once");
        Eq(false, SquadRolesModel.PicksUp(false, 2f, 0.5f, 1f), "a squadmate not yet");
        Eq(true, SquadRolesModel.PicksUp(false, 2f, 0.5f, 5f), "a squadmate after a moment");
        Eq(false, SquadRolesModel.PicksUp(true, 2f, 6f, 9f), "not from the floor above");
        Eq(false, SquadRolesModel.PicksUp(true, 4f, 0f, 9f), "too far");

        Eq(true, SquadRolesModel.Repairable(false, false, 500f, 1000f, 0f, false, false), "damaged and parked");
        Eq(false, SquadRolesModel.Repairable(false, false, 990f, 1000f, 0f, false, false), "a scratch");
        Eq(false, SquadRolesModel.Repairable(false, false, 500f, 1000f, 5f, false, false), "moving");
        Eq(false, SquadRolesModel.Repairable(false, false, 500f, 1000f, 0f, true, false), "theirs");
        Eq(false, SquadRolesModel.Repairable(true, false, 0f, 1000f, 0f, false, false), "a wreck");

        Eq(true, SquadRolesModel.Cancel(false, true, false, false, 1f), "new order: back to the squad");
        Eq(false, SquadRolesModel.Cancel(true, true, false, true, 30f), "what you asked for goes on");
        Eq(true, SquadRolesModel.Cancel(true, false, true, false, 1f), "everybody aboard");
        Eq(true, SquadRolesModel.Cancel(false, false, false, false, 21f), "taking too long");

        Eq(true, So01Settings.From(null).Roles, "default on");
        Eq(false, So01Settings.From(new Dictionary<string, string> { { SquadRolesModel.KOn, "0" } }).Roles, "off");

        Console.WriteLine("SquadRolesTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
