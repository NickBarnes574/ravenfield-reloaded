using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.SquadStealthModel;

// Bigger squads get noticed sooner.
static class SquadStealthTests
{
    static int run, failed;
    static void Eq(object want, object got, string what) { run++; if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL SquadStealthTests " + what + ": want [" + want + "] got [" + got + "]"); } }
    static void True(bool b, string what) { Eq(true, b, what); }

    public static int Run()
    {
        Eq(1f, M.Factor(4), "four = the game's own value"); True(Math.Abs(M.Factor(1) - 0.7f) < 0.001f, "alone"); True(Math.Abs(M.Factor(8) - 1.4f) < 0.001f, "full squad");
        for (int n = 1; n < M.Most; n++) True(M.Factor(n + 1) > M.Factor(n), "every soldier costs something: " + (n + 1));
        Eq(M.Factor(1), M.Factor(0), "never below one"); Eq(M.Factor(8), M.Factor(12), "never above eight"); Eq(SquadSetup.Places + 1, M.Most, "a full squad and you");

        Func<float, float[]> at = x => new[] { x, 0f };
        Eq("8,8,8,8,8,8,8,8", string.Join(",", M.Groups(Enumerable.Range(0, 8).Select(i => at(i * 5f)).ToList())), "one group");
        Eq("2,2,3,3,3", string.Join(",", M.Groups(new List<float[]> { at(0f), at(10f), at(200f), at(210f), at(220f) })), "two went ahead");
        Eq("2,2,1", string.Join(",", M.Groups(new List<float[]> { at(0f), at(M.Together), at(M.Together * 2f + 1f) })), "the edge counts, beyond it doesn't");
        Eq(0, M.Groups(new List<float[]>()).Length, "nobody");

        Eq("Guards notice you together from about 140 m", M.Brief(8, 100f), "full squad by day"); Eq("Guards notice you together from about 90 m", M.Brief(3, 100f), "three by day");
        Eq("Guards notice you together from about 40 m", M.Brief(1, 60f), "alone at night");
        Eq(true, So01Settings.From(null).SquadSize, "on from the start"); Eq(false, So01Settings.From(new Dictionary<string, string> { { M.KOn, "0" } }).SquadSize, "off");
        Console.WriteLine("SquadStealthTests: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
