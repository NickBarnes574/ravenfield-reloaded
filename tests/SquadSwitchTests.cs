// Spec Ops squad switch rules (SquadSwitchModel.cs): when it is allowed, the hold afterwards, health and camera path.
using System;
using System.Collections.Generic;
using RavenfieldController;
using M = RavenfieldController.SquadSwitchModel;

static class SquadSwitchTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL SquadSwitch " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        Eq(null, M.Block(new SwitchFacts()), "free to switch");
        Eq("down", M.Block(new SwitchFacts { Down = true, Busy = true, SinceHit = 0f }), "his own state first");
        Eq("in a vehicle", M.Block(new SwitchFacts { Seated = true }), "on foot only");
        Eq("get out of the vehicle first", M.Block(new SwitchFacts { YouSeated = true }), "you too");
        Eq(true, M.Block(new SwitchFacts { Boarding = true }) != null, "boarding");
        Eq(true, M.Block(new SwitchFacts { Awkward = true }) != null, "knocked over");
        Eq(true, M.Block(new SwitchFacts { YouAwkward = true }) != null, "you are falling");
        Eq(true, M.Block(new SwitchFacts { Busy = true }) != null, "one at a time");
        Eq("you're under fire", M.Block(new SwitchFacts { SinceHit = 2.9f }), "just hit");
        Eq(null, M.Block(new SwitchFacts { SinceHit = 3f }), "hit a while ago");
        Eq("ready in 5 s", M.Block(new SwitchFacts { SinceSwitch = 0f }), "cooldown starts");
        Eq("ready in 1 s", M.Block(new SwitchFacts { SinceSwitch = 4.5f }), "cooldown ends");
        Eq(null, M.Block(new SwitchFacts { SinceSwitch = 5f }), "cooldown over");

        Eq(false, M.HoldOver(7.9f, false, false), "holds");
        Eq(true, M.HoldOver(8f, false, false), "time is up");
        Eq(true, M.HoldOver(1f, true, false), "an order counts at once");
        Eq(true, M.HoldOver(1f, false, true), "you got into a vehicle");

        Eq("80%", M.Health(80f, 100f), "health"); Eq("100%", M.Health(130f, 100f), "never above 100"); Eq("0%", M.Health(5f, 0f), "no maximum");
        Eq(40f, M.Carry(40f, 100f, 100f), "same health"); Eq(100f, M.Carry(50f, 100f, 200f), "scaled"); Eq(1f, M.Carry(0f, 100f, 100f), "never dead");

        Eq(M.MinGlide, M.GlideSeconds(2f), "short hop"); Eq(M.MaxGlide, M.GlideSeconds(500f), "far away");
        Eq(0f, M.Arc(2f), "side by side"); Eq(18f, M.Arc(500f), "capped");
        Eq(0f, M.Ease(0f), "start"); Eq(1f, M.Ease(1f), "end"); Eq(1f, M.Ease(3f), "clamped");
        Eq(true, M.Lift(0f, 10f) < 0.001f && M.Lift(1f, 10f) < 0.001f && M.Lift(0.5f, 10f) > 9.99f, "up and down again");

        Eq(true, So01Settings.From(null).Switch, "default on");
        Eq(false, So01Settings.From(new Dictionary<string, string> { { M.KOn, "0" } }).Switch, "off");
        Eq(true, So01Settings.From(new Dictionary<string, string> { { M.KOn, "0" } }).ToString().Contains("squad switch off"), "logged when off");

        Console.WriteLine("SquadSwitchTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
