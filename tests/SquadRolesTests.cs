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
        // AntiTank, Drone, Radio, Support, Engineer, Gunner, Marksman, Mortar
        Eq("0,1,2,3,4,5,1,-1,-1", S(SquadRolesModel.Assign(6, 0, true, true)), "six squadmates: one job each, the drone operator is the marksman");
        Eq("0,1,2,3,4,5,1,-1,-1", S(SquadRolesModel.Assign(9, 0, true, true)), "more squadmates: the rest are plain soldiers");
        Eq("0,1,2,0,1,2,1,-1,-1", S(SquadRolesModel.Assign(3, 0, true, true)), "three squadmates: two jobs each");
        Eq("0,0,0,0,0,0,-1,-1,-1", S(SquadRolesModel.Assign(1, 0, true, true)), "one squadmate does it all, with the machine gun");
        Eq("2,0,1,3,0,1,0,-1,-1", S(SquadRolesModel.Assign(4, 2, true, true)), "the launcher stays with its carrier");
        Eq("0,-1,-1,1,2,3,4,-1,-1", S(SquadRolesModel.Assign(6, 0, false, false)), "no drones or call-ins this match: nobody for them, the marksman has his own place");
        Eq("-1,0,1,2,3,4,0,-1,-1", S(SquadRolesModel.Assign(6, -1, true, true)), "no launcher in this army");
        Eq("-1,-1,-1,-1,-1,-1,-1,-1,-1", S(SquadRolesModel.Assign(0, -1, true, true)), "alone");

        Eq("0,1,2,3,4,5,1,6,-1", S(SquadRolesModel.Assign(7, 0, true, true, true)), "seven squadmates: the seventh is the mortarman");
        Eq("0,1,2,0,1,2,1,0,-1", S(SquadRolesModel.Assign(3, 0, true, true, true)), "a small squad shares the mortar too");
        Eq("0,1,2,3,4,5,1,6,0", S(SquadRolesModel.Assign(7, 0, true, true, true, true)), "something to blow up: somebody takes the C4 as well");

        var kits = Enum.GetValues(typeof(SquadJob)).Cast<SquadJob>().Where(SquadRolesModel.Recoverable).ToArray();
        Eq("AntiTank,Drone,Radio,Mortar,Demolition", string.Join(",", kits.Select(k => k.ToString()).ToArray()), "equipment can be picked up, skills can't");
        foreach (SquadJob j in Enum.GetValues(typeof(SquadJob)))
        {
            Eq(SquadRolesModel.Recoverable(j), SquadRolesModel.LostRadio(j, "TALON-2", false).Contains("still with the body"), j + " radio line");
            Eq(!SquadRolesModel.Recoverable(j), SquadRolesModel.Lost(j, false).Contains("this mission"), j + " message");
        }
        Eq(9, Enum.GetValues(typeof(SquadJob)).Cast<SquadJob>().Select(SquadRolesModel.Icon).Distinct().Count(), "an icon each");
        Eq(9, Enum.GetValues(typeof(SquadJob)).Cast<SquadJob>().Select(SquadRolesModel.Gear).Distinct().Count(), "a look each");

        Eq(null, SquadRolesModel.Block(SquadJob.Drone, false, false, false, false), "roles off: drones as before");
        Eq(null, SquadRolesModel.Block(SquadJob.Drone, true, true, false, false), "operator alive");
        Eq("Pick up the drone kit first", SquadRolesModel.Block(SquadJob.Drone, true, false, false, false), "operator dead");
        Eq("Pick up the radio first", SquadRolesModel.Block(SquadJob.Radio, true, false, false, false), "radio operator dead");
        Eq("Your operator is in a vehicle", SquadRolesModel.Block(SquadJob.Drone, true, true, true, false), "operator seated");
        Eq(null, SquadRolesModel.Block(SquadJob.Radio, true, true, true, false), "the radio works from a vehicle");

        Eq(4, SquadRolesModel.FreeSlot(new[] { true, true, true, true, false }, 4, 3, 2), "free slot");
        Eq(-1, SquadRolesModel.FreeSlot(new[] { true, true, true, true, true }, 4, 3, 2), "no free slot");
        Eq(SquadJob.Support, SquadRolesModel.Shown(new[] { SquadJob.Drone, SquadJob.Support }).Value, "the irreplaceable job shows");
        Eq(false, SquadRolesModel.Shown(new SquadJob[0]).HasValue, "plain soldier");

        Eq("0,1,0,1,0,1,0,-1,-1", S(SquadRolesModel.Assign(2, 0, true, true)), "two squadmates: the machine gunner is never the marksman");
        Eq("Marksman + drone", SquadRolesModel.Label(new[] { SquadJob.Drone, SquadJob.Marksman }), "one soldier, both jobs");
        Eq("Marksman", SquadRolesModel.Label(new[] { SquadJob.Marksman }), "marksman without a drone");
        Eq(null, SquadRolesModel.Label(new SquadJob[0]), "no label for a plain soldier");
        Eq(true, SquadRolesModel.Lost(SquadJob.Drone, true).StartsWith("Drone operator and marksman down"), "one message for both");
        Eq(true, SquadRolesModel.LostRadio(SquadJob.Drone, "TALON-2", true).Contains("drone operator and marksman."), "one radio line for both");

        Eq(2, SquadRolesModel.PickGun(new[] { true, false, true, true }, new[] { 30, 100, 100, 200 }), "the belt-fed gun, not the rifle or the bolt action");
        Eq(3, SquadRolesModel.PickGun(new[] { true, true, true, true }, new[] { 30, 999, 45, 75 }), "a drum rather than a minigun");
        Eq(-1, SquadRolesModel.PickGun(new[] { true }, new[] { 30 }), "no machine gun");

        var pin = new SquadRolesModel.Pin();
        Eq(false, pin.Round(10f) || pin.Round(10.1f) || pin.Round(10.2f), "three rounds don't pin");
        Eq(true, pin.Round(10.3f), "the fourth does");
        Eq(false, pin.Round(12f), "he is already down");
        Eq(true, pin.Down(14.9f), "every round keeps him down");
        Eq(false, pin.Down(15.1f), "and he is up again when it stops");
        var slow = new SquadRolesModel.Pin();
        Eq(false, Enumerable.Range(0, 12).Any(i => slow.Round(20f + i)), "a round a second pins nobody");
        Eq(true, SquadRolesModel.HeadDown(2.9f, 0) && !SquadRolesModel.HeadDown(3.1f, 0), "behind cover he looks up now and then");
        Eq(true, SquadRolesModel.SpotSeconds(50f) < 2f && SquadRolesModel.SpotSeconds(400f) >= 3.5f, "marking takes longer from far away");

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
        Eq(true, SquadRolesModel.Cancel(false, false, false, false, 41f), "taking too long");

        Eq(0, SquadRolesModel.BagWait(100f, 130f), "your next bag after 30 s");
        Eq(12, SquadRolesModel.BagWait(100f, 118.4f), "and how long until then");
        Eq(0, SquadRolesModel.BagWait(0f, 500f), "a soldier you take over with an empty bag gets one at once");
        Eq(true, SquadRolesModel.LowAmmo(60, 120, 30), "half the spare rounds gone");
        Eq(false, SquadRolesModel.LowAmmo(90, 120, 30), "enough left");
        Eq(false, SquadRolesModel.LowAmmo(0, 0, 0), "a bag is not a weapon that needs ammo (0.85.20.62 threw bags at himself all mission)");
        Eq(false, SquadRolesModel.LowAmmo(0, 1, 0), "nor is something a bag can't refill");

        Eq(true, SquadRolesModel.InRange(35f, true, false), "medic: the whole squad when it's quiet");
        Eq(false, SquadRolesModel.InRange(35f, false, false), "holding a position: not that far");
        Eq(true, SquadRolesModel.InRange(15f, true, true), "in a fight: someone close");
        Eq(false, SquadRolesModel.InRange(35f, true, true), "in a fight: not across the field");
        Eq(true, SquadRolesModel.AtVehicle(2f, 5f), "hull within reach");
        Eq(true, SquadRolesModel.AtVehicle(3.5f, 1f), "as near as the ground allows (0.85.20.55 waited here until the time was up)");
        Eq(false, SquadRolesModel.AtVehicle(3.5f, 6f), "still walking");
        Eq(false, SquadRolesModel.AtVehicle(9f, 0f), "nowhere near it");

        Eq(true, So01Settings.From(null).Roles, "default on");
        Eq(false, So01Settings.From(new Dictionary<string, string> { { SquadRolesModel.KOn, "0" } }).Roles, "off");

        Console.WriteLine("SquadRolesTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
