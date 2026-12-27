// SO-11 difficulty presets and the limit on main threats per mission (So11ThreatModel.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.So11ThreatModel;

static class So11ThreatTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool c, string what) { Eq("True", c.ToString(), what); }

    static So01Settings Set(params string[] kv)
    {
        var d = new Dictionary<string, string> { { So01Settings.KMission, "1" } };
        for (int i = 0; i < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
        return So01Settings.From(d);
    }

    // The groups still switched on after the limit.
    static List<MainThreat> On(So01Settings s, EnemyStyle st, So11Facts f)
    {
        return Enum.GetValues(typeof(MainThreat)).Cast<MainThreat>().Where(t => t == MainThreat.Ambushes ? (s.EnemyMines && s.Mines) || s.Ambushes || s.ExfilAmbush : M.Available(t, s, st, f)).ToList();
    }

    public static int Run()
    {
        var f = new So11Facts();
        // Nick's own saved match (27 Dec): the old density 1 is Standard, the helicopter and side objectives stay on.
        var nick = Set(So01Settings.KDensity, "1", So01Settings.KHeli, "1", So01Settings.KSide, "1");
        Eq("Standard", So01Settings.Densities[nick.Density], "saved density = difficulty");
        True(nick.AttackHeli && nick.SideObjectives && nick.Mines && nick.Dogs && nick.ThreatLimit == M.ByDifficulty, "own switches kept");

        Eq("1|2|2", M.Limit(0, M.ByDifficulty) + "|" + M.Limit(1, M.ByDifficulty) + "|" + M.Limit(2, M.ByDifficulty), "limit by difficulty");
        Eq("0|1|2|-1|-1", string.Join("|", new[] { "0", "1", "2", "7", "x" }.Select(v => M.ReadLimit(v).ToString()).ToArray()), "limit parse");
        True(M.LimitOrder.All(l => l == M.ByDifficulty || M.ReadLimit(l.ToString()) == l), "limit round trip");
        True(M.About(0, M.ByDifficulty).StartsWith("1 main threat per") && M.About(1, M.ByDifficulty).StartsWith("2 main threats") && M.About(2, M.NoLimit).StartsWith("Every threat"), "about");

        // Every style and difficulty: never more than the limit, the style's own threat comes first, only possible ones.
        var styles = Enum.GetValues(typeof(EnemyStyle)).Cast<EnemyStyle>().Where(x => x != EnemyStyle.Random).ToList();
        bool count = true, lead = true, possible = true, applied = true, same = true;
        for (int d = 0; d < 3; d++)
            foreach (var st in styles)
                for (int seed = 1; seed < 60; seed++)
                {
                    var s = Set(So01Settings.KDensity, d.ToString(), So01Settings.KHeli, "1");
                    var p = M.Pick(s, st, f, seed, null);
                    if (p.Count != M.Limits[d] || p.Distinct().Count() != p.Count) count = false;
                    if (M.Leads(st).Any(t => M.Available(t, s, st, f)) && !M.Leads(st).Contains(p[0])) lead = false;
                    if (p.Any(t => !M.Available(t, s, st, f))) possible = false;
                    if (!On(M.Apply(s, p), st, f).OrderBy(t => t).SequenceEqual(p.OrderBy(t => t))) applied = false;
                    if (!M.Pick(s, st, f, seed, null).SequenceEqual(p)) same = false;
                }
        True(count, "exactly the limit"); True(lead, "the style leads"); True(possible, "only possible threats"); True(applied, "the rest is off"); True(same, "a seed repeats");

        // Missions differ: with the last two excluded, nothing repeats except what the style is about; all eight come up.
        var last = new List<MainThreat>(); var seen = new HashSet<MainThreat>(); bool repeat = false;
        var lastStyle = EnemyStyle.Random;
        for (int i = 1; i < 300; i++)
        {
            var st = So07ThreatModel.Pick(EnemyStyle.Random, i * 7919, false, lastStyle, true); lastStyle = st;
            var p = M.Pick(nick, st, f, i * 7919, last);
            if (p.Any(t => last.Contains(t) && !M.Leads(st).Contains(t))) repeat = true;
            foreach (var t in p) seen.Add(t);
            last = p;
        }
        True(!repeat, "no repeat from the last mission"); Eq("8", seen.Count.ToString(), "every threat comes up");

        // Relaxed has nothing that needs Standard.
        var relaxed = Set();
        True(!M.Available(MainThreat.Mortars, relaxed, EnemyStyle.Regular, f) && !M.Available(MainThreat.Vehicles, relaxed, EnemyStyle.Regular, f) && !M.Available(MainThreat.Helicopters, relaxed, EnemyStyle.Regular, f), "Relaxed: no mortars, vehicles, helicopters");
        True(!M.Available(MainThreat.Ambushes, relaxed, EnemyStyle.Airborne, f), "Relaxed Airborne: no mine line left");

        // Switched off stays off; the map and army decide too; nothing left = nothing picked.
        for (int seed = 1; seed < 40; seed++)
            if (M.Pick(Set(So01Settings.KDensity, "1", So01Settings.KDogs, "0"), EnemyStyle.Regular, f, seed, null).Contains(MainThreat.Dogs)) True(false, "dogs were switched off");
        True(!M.Available(MainThreat.Helicopters, nick, EnemyStyle.Regular, new So11Facts { HasHelis = false }), "no helicopter in the army");
        True(!M.Available(MainThreat.Vehicles, nick, EnemyStyle.Regular, new So11Facts { HasCars = false }), "no vehicles");
        True(!M.Available(MainThreat.Mortars, nick, EnemyStyle.Regular, new So11Facts { Garrisons = false }), "no garrison, no spotter");
        True(M.Available(MainThreat.Ambushes, Set(So01Settings.KDensity, "1", So01Settings.KMines, "0"), EnemyStyle.Regular, f), "ambushes without mines");
        True(!M.Available(MainThreat.Ambushes, Set(So01Settings.KDensity, "1", So01Settings.KMines, "0"), EnemyStyle.Regular, new So11Facts { CarRoads = false }), "ambushes need a road");
        var off = Set(So01Settings.KMines, "0", So01Settings.KCounter, "0", So01Settings.KDogs, "0", So01Settings.KDroneObs, "0", So01Settings.KFlareParas, "0");
        Eq("0", M.Pick(off, EnemyStyle.Regular, f, 5, null).Count.ToString(), "nothing on");

        // No limit = everything, as before. The copy never touches the original, and your own mines stay.
        Eq("8", M.Pick(Set(So01Settings.KDensity, "2", M.KLimit, "0"), EnemyStyle.Regular, f, 5, null).Count.ToString(), "no limit");
        var a = M.Apply(nick, new List<MainThreat> { MainThreat.Dogs });
        True(a.Dogs && a.Mines && !a.EnemyMines && !a.AttackHeli && !a.DroneObs && a.Convoy && a.SideObjectives && a.Garrisons && a.Officer && a.Tactics, "apply");
        True(nick.AttackHeli && nick.EnemyMines && nick.DroneObs, "the original is untouched");

        // The alert rises slower on Relaxed and faster on Brutal.
        var slow = new So07Alert(); var fast = new So07Alert();
        for (int i = 0; i < 60; i++) { slow.Tick(1f, i, true, true, false, M.Rate(0)); fast.Tick(1f, i, true, true, false, M.Rate(2)); }
        True(slow.Score < fast.Score * 0.6f && slow.Score > 0f, "alert speed");

        Console.WriteLine("So11ThreatTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
