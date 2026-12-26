// IM-02 garrisons on approach (ImGarrisonModel.cs): post sizes and roles, limits, when to fill and when to take away.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.ImGarrisonModel;

static class ImGarrisonTests
{
    static int run, failed;
    static void Eq(string want, string got, string what) { run++; if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); } }
    static So01Flag F(int i, int guns = 0, float scen = 200f) { return new So01Flag { Index = i, Name = "F" + i, TurretsActive = guns, DistScenario = scen }; }
    static string S(IEnumerable<ImPost> p) { return string.Join(";", p.Select(x => x.Size + ":" + string.Join(",", x.Roles.ToArray())).ToArray()); }

    public static int Run()
    {
        run = failed = 0;
        // Sizes and roles.
        Eq("garrison:observer,rifleman,marksman;garrison:observer,gunner,marksman;garrison:observer,gunner,marksman", S(M.Posts(new[] { F(0), F(1, 1), F(2, 5) }, 0, false, true, true)), "Light: 3 soldiers, one gunner where there is a gun, no strongpoint");
        Eq("strongpoint:observer,gunner,gunner,rifleman,marksman;garrison:observer,gunner,marksman", S(M.Posts(new[] { F(0, 3), F(1, 4) }, 1, false, true, true)), "Standard: one strongpoint with two gunners");
        Eq("2", M.Posts(new[] { F(0, 3), F(1, 4), F(2, 9) }, 2, false, true, true).Count(p => p.Size == "strongpoint").ToString(), "Heavy: two strongpoints");
        Eq("4", M.Posts(new[] { F(0) }, 2, false, true, true)[0].Bots.ToString(), "Heavy garrison: 4");
        Eq("outpost:observer,rifleman", S(M.Posts(new[] { F(0, 0, 900f) }, 1, false, true, true)), "far flag without guns: 2 soldiers");
        Eq("garrison:observer,gunner,marksman", S(M.Posts(new[] { F(0, 5, 900f) }, 1, false, true, true)), "far flag with guns is never a strongpoint");
        Eq("garrison:rifleman,gunner,rifleman", S(M.Posts(new[] { F(0, 1) }, 1, false, false, false)), "observers and marksmen off");
        Eq("False", M.Posts(Enumerable.Range(0, 9).Select(i => F(i, i, i % 2 == 0 ? 900f : 100f)).ToList(), 2, false, true, true).Any(p => p.Roles[0] == "gunner").ToString(), "a gunner never leads the squad");
        Eq("1", M.Posts(new[] { F(0), F(1) }, 2, true, true, true).Count.ToString(), "tiny map: one post");

        // Room.
        string why;
        Eq("3", M.Fit(3, 0, 0, 40, 56, out why).ToString(), "fits");
        Eq("2|", M.Fit(5, 7, 1, 40, 56, out why) + "|" + why, "a smaller group when the post limit is near");
        Eq("0|post limit (5 of 6 alive)", M.Fit(3, 5, 0, 40, 56, out why) + "|" + why, "one soldier alone is not a garrison");
        Eq("0|defender cap (55 of 56 alive)", M.Fit(3, 0, 2, 55, 56, out why) + "|" + why, "defender cap");
        Eq("2", M.Fit(4, 0, 2, 54, 56, out why).ToString(), "never above the cap");
        bool over = false;
        for (int d = 0; d < 3; d++) for (int alive = 0; alive < 60; alive++) for (int posts = 0; posts < 20; posts++)
            { int n = M.Fit(5, posts, d, alive, 56, out why); if (n > 0 && (alive + n > 56 || posts + n > M.Living[d])) over = true; }
        Eq("False", over.ToString(), "no combination breaks a limit");

        // Filling and taking away.
        Eq("True,True,False,True", string.Join(",", new[] { M.FillProblem(300f, 0, 12, 4) == null, M.FillProblem(200f, 0, 5, 5) == null, M.FillProblem(300f, 0, 11, 4) == null, M.FillProblem(250f, 0, 0, 4) == null }.Select(x => x.ToString()).ToArray()), "far garrisons leave room for 8 others, near ones come anyway");
        Eq("False,True,True,True", string.Join(",", new[] { M.FillProblem(209f, 0, 7, 4, true) == null, M.FillProblem(209f, 0, 8, 4, true) == null, M.FillProblem(179f, 0, 4, 4, true) == null, M.FillProblem(209f, 0, 4, 4) == null }.Select(x => x.ToString()).ToArray()), "close garrisons leave room for a convoy that has not started");
        Eq("far||you were already within 150 m|an enemy squad is already there", string.Join("|", new[] { M.FillProblem(401f, 0), M.FillProblem(300f, 1), M.FillProblem(149f, 0), M.FillProblem(300f, 2) }), "when a post is filled");
        Eq("null", M.WithdrawProblem(false, false, false, 600f, false) ?? "null", "far, unaware, unhurt, unseen: taken away");
        Eq("fixed post|alerted|someone was hurt|you are near|in view", string.Join("|", new[] { M.WithdrawProblem(true, false, false, 600f, false), M.WithdrawProblem(false, true, false, 600f, false),
            M.WithdrawProblem(false, false, true, 600f, false), M.WithdrawProblem(false, false, false, 549f, false), M.WithdrawProblem(false, false, false, 600f, true) }), "every reason to stay");
        Eq("True", (M.WithdrawRange > M.SpawnRange + 100f).ToString(), "no flicker between the two ranges");

        // Guns: machine gun before anti-tank before anti-air, then the nearest.
        Eq("3,1,2,0", string.Join(",", M.GunOrder(new[] { 2, 0, 1, 0 }, new[] { 1f, 30f, 5f, 10f }).Select(i => i.ToString()).ToArray()), "gun order");

        Console.WriteLine("ImGarrisonTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
