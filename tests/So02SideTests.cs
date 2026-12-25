// SO-02a optional side objectives (So02SideModel.cs): gating, counts, site rules, steal/rendezvous rules, kind mix,
// guarded preference, seeded determinism, progress texts.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class So02SideTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static So01Flag F(int i, float distIns = 400f) { return new So01Flag { Index = i, Name = "F" + i, NavmeshGap = 0.5f, DistInsertion = distIns }; }
    static So02Rendezvous R(int i, float d, bool land = true, bool scen = false) { return new So02Rendezvous { Flag = i, Name = "F" + i, Dist = d, Land = land, IsScenario = scen }; }
    static So02Site S(So01Flag f, int vehicles = 0, bool guarded = false, params So02Rendezvous[] rv)
    {
        var s = new So02Site { Flag = f, LandVehicles = vehicles, Guarded = guarded };
        s.Rendezvous.AddRange(rv);
        return s;
    }
    static So01Settings Set(int density, bool side = true) { return new So01Settings { Enhanced = true, Density = density, SideObjectives = side }; }
    static string Kinds(So02Plan p) { return string.Join(",", p.Objectives.Select(o => o.Kind + "@" + o.Flag + (o.Rendezvous >= 0 ? ">" + o.Rendezvous : "")).ToArray()); }

    public static int Run()
    {
        // Settings round trip + default Off.
        Eq("False", So01Settings.From(new Dictionary<string, string>()).SideObjectives.ToString(), "default off");
        Eq("True", So01Settings.From(new Dictionary<string, string> { { So01Settings.KSide, "1" } }).SideObjectives.ToString(), "key on");

        // Gating.
        Eq("Mission is Native", So02SideModel.Problem(new So01Settings { SideObjectives = true, Density = 1 }, false), "native");
        Eq("off in Advanced", So02SideModel.Problem(Set(1, false), false), "toggle off");
        Eq("not available in co-op yet", So02SideModel.Problem(Set(1), true), "co-op");
        Eq("Standard or Heavy density only", So02SideModel.Problem(Set(0), false), "light");
        Eq("", So02SideModel.Problem(Set(2), false) ?? "", "heavy ok");

        // Counts (D2) and tiny maps.
        Eq("0|1|2|1", So02SideModel.CountFor(Set(0), false) + "|" + So02SideModel.CountFor(Set(1), false) + "|" + So02SideModel.CountFor(Set(2), false) + "|" + So02SideModel.CountFor(Set(2), true), "counts");

        // Site rules.
        var scen = F(1); scen.IsScenario = true;
        var inactive = F(2); inactive.Active = false;
        var gap = F(3); gap.NavmeshGap = 9f;
        Eq("main objective flag", So02SideModel.SiteProblem(scen), "scenario site");
        Eq("inactive flag", So02SideModel.SiteProblem(inactive), "inactive site");
        Eq("within 150 m of insertion", So02SideModel.SiteProblem(F(4, 100f)), "insertion site");
        Eq("off the infantry navmesh (9.0 m)", So02SideModel.SiteProblem(gap), "gap site");
        var unknown = F(5); unknown.NavmeshGap = -1f;
        Eq("", So02SideModel.SiteProblem(unknown) ?? "", "unknown gap allowed (native has no check)");

        // Rendezvous + steal rules.
        Eq("main objective flag", So02SideModel.RendezvousProblem(R(1, 500, true, true)), "rv scenario");
        Eq("no land route", So02SideModel.RendezvousProblem(R(1, 500, false)), "rv land");
        Eq("closer than 300 m", So02SideModel.RendezvousProblem(R(1, 200)), "rv near");
        Eq("no land vehicle for the defenders", So02SideModel.StealProblem(S(F(1), 0, false, R(2, 500))), "steal no vehicle");
        Eq("no rendezvous 300 m+ away by land", So02SideModel.StealProblem(S(F(1), 1, false, R(2, 200), R(3, 500, false))), "steal no rv");

        // Heavy, two kinds: steal first, intel second, different flags, rendezvous never a used site.
        var sites = new List<So02Site> { S(F(1), 1, false, R(2, 500), R(3, 600)), S(F(2)), S(F(3)) };
        var p = So02SideModel.Plan(Set(2), false, false, sites, 7);
        Eq("2", p.Objectives.Count.ToString(), "heavy count");
        Eq("steal|intel", p.Objectives[0].Kind + "|" + p.Objectives[1].Kind, "kind mix");
        Eq("1", p.Objectives[0].Flag.ToString(), "steal site");
        Eq("True", (p.Objectives[1].Flag != p.Objectives[0].Rendezvous && p.Objectives[1].Flag != 1).ToString(), "intel at another flag, not the rendezvous");
        Eq("keep|recon", p.Objectives[0].Reward + "|" + p.Objectives[1].Reward, "fixed rewards (D6)");

        // Standard: one, steal preferred.
        Eq("steal@1>", Kinds(So02SideModel.Plan(Set(1), false, false, sites, 7)).Substring(0, 8), "standard = one steal");
        Eq("1", So02SideModel.Plan(Set(1), false, false, sites, 7).Objectives.Count.ToString(), "standard count");

        // No vehicles anywhere: intel only (two intels on Heavy at different flags).
        var noVeh = new List<So02Site> { S(F(1)), S(F(2)) };
        var pn = So02SideModel.Plan(Set(2), false, false, noVeh, 3);
        Eq("intel|intel|True", pn.Objectives[0].Kind + "|" + pn.Objectives[1].Kind + "|" + (pn.Objectives[0].Flag != pn.Objectives[1].Flag), "intel fallback");

        // Only one site: one objective, note for the second.
        var one = So02SideModel.Plan(Set(2), false, false, new List<So02Site> { S(F(1)) }, 3);
        Eq("1", one.Objectives.Count.ToString(), "one site");
        Eq("True", one.Notes.Any(n => n.Contains("no site left for objective 2")).ToString(), "note for missing second");

        // Nothing eligible: empty + note. Scenario flags are not noted as sites.
        var none = So02SideModel.Plan(Set(1), false, false, new List<So02Site> { S(scen), S(F(4, 50f)) }, 3);
        Eq("0", none.Objectives.Count.ToString(), "nothing eligible");
        Eq("True|False", none.Notes.Any(n => n.Contains("no eligible flag")) + "|" + none.Notes.Any(n => n.Contains("F1:")), "notes");

        // Guarded flags first.
        var g = new List<So02Site> { S(F(1)), S(F(2)), S(F(3), 0, true) };
        Eq("3", So02SideModel.Plan(Set(1), false, false, g, 11).Objectives[0].Flag.ToString(), "guarded first");

        // Seeded: same seed same plan.
        var many = Enumerable.Range(1, 8).Select(i => S(F(i), 1, false, R((i % 8) + 1, 500), R(((i + 3) % 8) + 1, 700))).ToList();
        Eq(Kinds(So02SideModel.Plan(Set(2), false, false, many, 42)), Kinds(So02SideModel.Plan(Set(2), false, false, many, 42)), "deterministic");
        Eq("0", So02SideModel.Plan(Set(1, false), false, false, many, 42).Objectives.Count.ToString(), "toggle off plans nothing");

        // Steal progress.
        bool done;
        Eq("Optional: Steal the TANK, take it to F2", So02SideModel.StealState(false, false, -1f, "TANK", "F2", out done), "steal start");
        Eq("Optional: Drive the TANK to F2|False", So02SideModel.StealState(false, true, 200f, "TANK", "F2", out done) + "|" + done, "driving");
        Eq("Optional: TANK stolen, it's yours|True", So02SideModel.StealState(false, true, 29f, "TANK", "F2", out done) + "|" + done, "arrived");
        Eq("False", (So02SideModel.StealState(false, false, 5f, "TANK", "F2", out done) != null && done).ToString(), "arriving empty is not done");
        Eq("Optional: Steal the TANK (destroyed)|False", So02SideModel.StealState(true, true, 5f, "TANK", "F2", out done) + "|" + done, "destroyed");

        // Intel progress.
        Eq("True|False|False|False", So02SideModel.InIntelRange(5f, 1f, true, true) + "|" + So02SideModel.InIntelRange(7f, 1f, true, true) + "|" + So02SideModel.InIntelRange(5f, 1f, false, true) + "|" + So02SideModel.InIntelRange(5f, 6f, true, true), "intel range");
        Eq("4", So02SideModel.IntelTick(3f, true, 1f).ToString(), "tick in range");
        Eq("3", So02SideModel.IntelTick(3f, false, 1f).ToString(), "progress pauses away");
        Eq("10", So02SideModel.IntelTick(9.5f, true, 1f).ToString(), "clamped");
        Eq("Optional: Grab the intel at F1|Optional: Grab the intel at F1 (6/10 s)|Optional: Intel grabbed at F1, enemies revealed",
            So02SideModel.IntelText("F1", 0f) + "|" + So02SideModel.IntelText("F1", 6.7f) + "|" + So02SideModel.IntelText("F1", 10f), "intel texts");
        Eq("TANK|vehicle", So02SideModel.CleanName("TANK(Clone)") + "|" + So02SideModel.CleanName(""), "clean name");

        // SO-02b/c rewards (D6 fixed, D5 combat).
        Eq("paras", string.Join(",", So02RewardModel.Earned("steal", true).ToArray()), "steal earns paratroopers");
        Eq("cas|paras", string.Join(",", So02RewardModel.Earned("intel", true).ToArray()) + "|" + string.Join(",", So02RewardModel.Earned("intel", false).ToArray()), "intel earns CAS, paratroopers without attack heli (no earned vehicle drop)");
        Eq("False|True|False", So02RewardModel.AllDoneBonus(1, 1) + "|" + So02RewardModel.AllDoneBonus(2, 2) + "|" + So02RewardModel.AllDoneBonus(2, 1), "heavy bonus");
        Eq("True|True|False", So02RewardModel.Combat("paras") + "|" + So02RewardModel.Combat("cas") + "|" + So02RewardModel.Combat("drop"), "combat rewards");
        Eq("True|False", So02RewardModel.Aimed("cas") + "|" + So02RewardModel.Aimed("drop"), "aimed rewards");
        Eq("Paratroopers|Close air support|Vehicle drop", So02RewardModel.Label("paras") + "|" + So02RewardModel.Label("cas") + "|" + So02RewardModel.Label("drop"), "labels");
        Eq("Aim at the ground", So02RewardModel.ParaProblem(false, 0f, false, 0f), "para no point");
        Eq("No walkable ground there", So02RewardModel.ParaProblem(true, -1f, false, 0f), "para no navmesh");
        Eq("No walkable ground there", So02RewardModel.ParaProblem(true, 9f, false, 0f), "para far from navmesh");
        Eq("That's water", So02RewardModel.ParaProblem(true, 1f, true, 0f), "para water");
        Eq("Under a roof or overhang", So02RewardModel.ParaProblem(true, 1f, false, 6f), "para roof");
        Eq("", So02RewardModel.ParaProblem(true, 1f, false, 2f) ?? "", "para ok");
        Eq("False|False|True|True", So02RewardModel.FollowNow(false, 999f, 0) + "|" + So02RewardModel.FollowNow(true, 10f, 2) + "|" + So02RewardModel.FollowNow(true, 10f, 0) + "|" + So02RewardModel.FollowNow(true, 120f, 3), "follow rule");
        Eq("True|False|False", So02RewardModel.NeedsFollowMove(30f, 9f) + "|" + So02RewardModel.NeedsFollowMove(10f, 9f) + "|" + So02RewardModel.NeedsFollowMove(30f, 2f), "follow moves");

        Console.WriteLine("So02Side: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
