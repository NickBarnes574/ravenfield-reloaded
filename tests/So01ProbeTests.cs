// SO-01a capability probe rules (So01ProbeModel.cs): garrison / QRF / patrol eligibility, marksman role, Light preview.
using System;
using System.Collections.Generic;
using RavenfieldController;

static class So01ProbeTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static So01Flag Ok(int i, float distScenario)
    {
        return new So01Flag { Index = i, Name = "F" + i, ContainerPoints = 4, NavmeshGap = 0.5f, LandToScenario = true, DistInsertion = 400, DistScenario = distScenario };
    }

    public static int Run()
    {
        run = failed = 0;
        // Garrison rules, one reason each.
        Eq("True", So01ProbeModel.Garrison(Ok(1, 200)).Eligible.ToString(), "plain unused flag is eligible");
        var s = Ok(2, 0); s.IsScenario = true; s.ScenarioType = "Clear";
        Eq("native objective flag (Clear)", So01ProbeModel.Garrison(s).Reason, "objective flags belong to native");
        var a = Ok(3, 200); a.Active = false;
        Eq("flag inactive", So01ProbeModel.Garrison(a).Reason, "inactive flag");
        var n = Ok(4, 200); n.DistInsertion = 120;
        Eq("False", So01ProbeModel.Garrison(n).Eligible.ToString(), "too close to insertion");
        var l = Ok(5, 200); l.LandToScenario = false;
        Eq("no land connection to an objective flag", So01ProbeModel.Garrison(l).Reason, "island / water flag");
        var m = Ok(6, 200); m.NavmeshGap = 7.5f;
        Eq("True|some spawn positions 7.5 m off the infantry navmesh", So01ProbeModel.Garrison(m).Eligible + "|" + So01ProbeModel.Garrison(m).Reason, "off navmesh is fine, Battle spawns there too");
        var u = Ok(7, 200); u.NavmeshGap = -1f;
        Eq("True", So01ProbeModel.Garrison(u).Eligible.ToString(), "unknown navmesh is fine");
        Eq("True", (So01ProbeModel.Garrison(Ok(8, 900)).Eligible && So01ProbeModel.Far(Ok(8, 900))).ToString(), "far flags are allowed, but last");
        var t = Ok(9, 200); t.TurretsActive = 2; t.ContainerPoints = 0;
        Eq("no authored spawn positions, native random capture-zone points; 2 active turret(s) to man", So01ProbeModel.Garrison(t).Reason, "eligible notes");

        // QRF source needs more distance from insertion.
        var q = Ok(10, 200); q.DistInsertion = 180;
        Eq("False", So01ProbeModel.QrfSource(q).Eligible.ToString(), "QRF source too close to insertion");
        Eq("True", So01ProbeModel.QrfSource(Ok(11, 200)).Eligible.ToString(), "QRF source ok");

        // Patrol loops.
        var loops = new List<So01Loop> { new So01Loop { Type = "Infantry", Points = 6, Length = 900 }, new So01Loop { Type = "Car", Points = 4, Length = 1500 } };
        var pv = So01ProbeModel.Patrols(loops);
        Eq("True", pv[0].Eligible.ToString(), "infantry loop eligible");
        Eq("False", pv[1].Eligible.ToString(), "car loop reported, not MVP");
        Eq("native generator registered no boat loop", pv[2].Reason, "no boat loop");
        Eq("False", So01ProbeModel.Patrols(new List<So01Loop> { new So01Loop { Type = "Infantry", Points = 1 } })[0].Eligible.ToString(), "1-point loop");

        // Marksman role from the army's real weapons.
        Eq("True", So01ProbeModel.MarksmanRole(new So01Mission { ArmyFarSniper = 2, ArmyFar = 3 }).StartsWith("marksman").ToString(), "sniper weapon present");
        Eq("True", So01ProbeModel.MarksmanRole(new So01Mission { ArmyFar = 1 }).StartsWith("long-range rifleman").ToString(), "Far only");
        Eq("True", So01ProbeModel.MarksmanRole(new So01Mission()).StartsWith("degraded").ToString(), "no Far weapon");

        // Budgets: live cap and co-op scaling.
        Eq("6", So01ProbeModel.LiveBudget(new So01Mission { NativeDefendersAlive = 20 }, 6).ToString(), "Light budget single player");
        Eq("4", So01ProbeModel.LiveBudget(new So01Mission { NativeDefendersAlive = 20, Coop = true }, 6).ToString(), "co-op x0.75 floors");
        Eq("2", So01ProbeModel.LiveBudget(new So01Mission { NativeDefendersAlive = 54 }, 6).ToString(), "cap leaves room for 2");
        Eq("0", So01ProbeModel.LiveBudget(new So01Mission { NativeDefendersAlive = 61 }, 6).ToString(), "over cap = 0, never negative");

        // Light preview: nearest garrisons first, then patrols, within budget.
        var flags = new List<So01Flag> { Ok(1, 500), Ok(2, 100), Ok(3, 300), s };
        var p = So01ProbeModel.PreviewLight(new So01Mission { NativeDefendersAlive = 20 }, flags, loops);
        Eq("2 0 6", p.Garrisons + " " + p.Patrols + " " + p.ExtraBots, "6 bots = two garrisons, no room for a patrol");
        var tiny = So01ProbeModel.PreviewLight(new So01Mission { NativeDefendersAlive = 20, TinyMap = true }, flags, loops);
        Eq("1 0 3", tiny.Garrisons + " " + tiny.Patrols + " " + tiny.ExtraBots, "tiny map: one garrison");
        var none = So01ProbeModel.PreviewLight(new So01Mission { NativeDefendersAlive = 20 }, new List<So01Flag> { s }, new List<So01Loop>());
        Eq("nothing eligible: map stays native", none.Note, "nothing eligible");
        var full = So01ProbeModel.PreviewLight(new So01Mission { NativeDefendersAlive = 60 }, flags, loops);
        Eq("no budget: 60 defenders alive vs cap 56", full.Note, "no budget note");
        var onlyLoop = So01ProbeModel.PreviewLight(new So01Mission { NativeDefendersAlive = 10 }, new List<So01Flag>(), loops);
        Eq("0 1 4", onlyLoop.Garrisons + " " + onlyLoop.Patrols + " " + onlyLoop.ExtraBots, "patrol only when no flag qualifies");

        Console.WriteLine("So01Probe: " + (run - failed) + "/" + run);
        return failed + So01DirectorTests.Run();   // SO-01b director suite (chained here so tests/Main.cs stays untouched for stacked branches)
    }
}
