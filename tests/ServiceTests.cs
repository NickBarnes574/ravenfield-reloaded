// Service Record rules (ServiceModel.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class ServiceTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static readonly DateTime Now = new DateTime(2027, 1, 3, 20, 0, 0);

    static ServiceEntry E(string map, string mode, AarOutcome o, DateTime when, int kills = 0, string weapon = null, float seconds = 600f)
    {
        var e = new ServiceEntry { Scene = map.ToLower(), Map = map, Mode = mode, Outcome = o, When = when, Seconds = seconds, HasStats = true, Kills = kills, Deaths = 1, Streak = kills, Vehicles = 1 };
        if (weapon != null) e.Weapons.Add(new KeyValuePair<string, int>(weapon, kills));
        return e;
    }

    static string Join(IEnumerable<KeyValuePair<string, string>> f) => string.Join("; ", f.Select(k => k.Key + "=" + k.Value).ToArray());

    public static int Run()
    {
        // From the report's record.
        var r = new MatchRecord { Winner = 0, PlayerTeam = 0, SpecOps = true, Mode = "Spec Ops", Map = "Wooded Hills", Seconds = 912.6f, HasTracker = true, Kills = 14, Deaths = 1, Streak = 9, Vehicles = 2 };
        r.Objectives.Add(new AarObjective { Text = "A", Done = true }); r.Objectives.Add(new AarObjective { Text = "B" });
        var e = ServiceModel.From(r, "wooded\\hills.rfl", true, true, Now, new Dictionary<string, int> { { "RK-44", 3 }, { "M4\tCustom", 8 }, { "None", 0 } });
        Eq(AarOutcome.MissionComplete, e.Outcome, "outcome"); Eq(true, e.Won, "won"); Eq("M4\tCustom", e.Weapons[0].Key, "most used first"); Eq(2, e.Weapons.Count, "no empty weapon");

        // One line, there and back, also with a tab, a backslash or a line break in a name.
        e.Map = "Wooded\nHills = 2";
        string line = ServiceModel.Line(e);
        Eq(false, line.Contains("\n"), "one line");
        var b = ServiceModel.Parse(line);
        Eq(line, ServiceModel.Line(b), "round trip"); Eq(e.Map, b.Map, "map name"); Eq(e.Scene, b.Scene, "scene"); Eq("M4\tCustom", b.Weapons[0].Key, "weapon name");
        Eq(912f, b.Seconds, "seconds"); Eq(true, b.Night && b.Coop && b.HasStats, "flags"); Eq("1/2", b.Done + "/" + b.Objectives, "objectives"); Eq(Now, b.When, "when");

        // Damaged lines are skipped, unknown parts ignored.
        Eq(null, ServiceModel.Parse(ServiceModel.Header), "comment"); Eq(null, ServiceModel.Parse(""), "empty"); Eq(null, ServiceModel.Parse(null), "null");
        Eq(null, ServiceModel.Parse("when=2027-01-03T20:00:00\tmap=X"), "no result"); Eq(null, ServiceModel.Parse("when=soon\tresult=Victory"), "bad time");
        Eq(null, ServiceModel.Parse("when=2027-01-03T20:00:00\tresult=99"), "unknown result");
        var old = ServiceModel.Parse("when=2027-01-03T20:00:00\tresult=Defeat\tstats=1,x,3,4\tweapon=many,M4\tnew=1");
        Eq(false, old.HasStats, "bad numbers"); Eq(0, old.Weapons.Count, "bad weapon"); Eq(-1f, old.Seconds, "time unknown"); Eq("", Join(ServiceModel.Facts(old)), "nothing made up");

        // Newest first, whatever the order in the file.
        var d = Now.Date;
        var file = new[] { E("Island", "Battle", AarOutcome.Defeat, d.AddDays(-7), 5, "RK-44"), E("Citadel", "Spec Ops", AarOutcome.MissionComplete, d.AddHours(19), 10, "M4"), E("Citadel", "Spec Ops", AarOutcome.MissionFailed, d.AddDays(-1).AddHours(21), 7, "RK-44"), E("Island", "Domination", AarOutcome.Draw, d.AddDays(-2), 2) };
        var all = ServiceModel.Read(file.Select(ServiceModel.Line).Concat(new[] { "junk" }));
        Eq("Spec Ops,Spec Ops,Domination,Battle", string.Join(",", all.Select(x => x.Mode).ToArray()), "newest first");

        var t = ServiceModel.Totals(all);
        Eq("4 1 2", t.Matches + " " + t.Won + " " + t.Lost, "won and lost, a draw is neither"); Eq("33%", t.Rate, "rate without draws");
        Eq("24 4 10 4", t.Kills + " " + t.Deaths + " " + t.Streak + " " + t.Vehicles, "sums and best streak"); Eq(2400f, t.Seconds, "time");
        Eq("RK-44 12", t.Weapon + " " + t.WeaponKills, "favorite weapon over all matches");
        Eq("Citadel 2 1", t.MapName + " " + t.MapMatches + " " + t.MapWon, "as often: the more recent map");
        Eq("4 matches since 27 Dec 2026", ServiceModel.Since(t, Now), "since, another year"); Eq("1 match since 3 Jan", ServiceModel.Since(ServiceModel.Totals(all.Take(1).ToList()), Now), "one match");
        var none = ServiceModel.Totals(new List<ServiceEntry>());
        Eq("0 - ", none.Matches + " " + none.Rate + " " + ServiceModel.Since(none, Now), "empty"); Eq("", none.Weapon, "no weapon");
        Eq("-", ServiceModel.Totals(all.Where(x => x.Mode == "Domination").ToList()).Rate, "only a draw");

        // Tabs.
        Eq("*,Spec Ops,Battle,Domination", string.Join(",", ServiceModel.Modes(all).Select(m => m ?? "*").ToArray()), "all, then most played");
        Eq(0, ServiceModel.Modes(all.Take(2)).Count, "one mode: no tabs"); Eq(2, ServiceModel.Of(all, "spec ops").Count, "filter"); Eq(4, ServiceModel.Of(all, null).Count, "all");
        Eq(ServiceModel.MaxTabs, ServiceModel.Modes(all.Concat(new[] { E("A", "Haunted", AarOutcome.Victory, d), E("A", "Skirmish", AarOutcome.Victory, d) })).Count, "never more tabs than fit");

        // Words.
        Eq("19:00", ServiceModel.WhenShort(all[0].When, Now), "today"); Eq("Yesterday", ServiceModel.WhenShort(all[1].When, Now), "yesterday"); Eq("1 Jan", ServiceModel.WhenShort(all[2].When, Now), "this year"); Eq("27 Dec 2026", ServiceModel.WhenShort(all[3].When, Now), "last year");
        Eq("Spec Ops  ·  Day  ·  Today 19:00", ServiceModel.About(all[0], Now), "about"); Eq("Night  ·  Co-op  ·  Yesterday 21:00", ServiceModel.About(new ServiceEntry { When = all[1].When, Night = true, Coop = true }, Now), "about without a mode");
        Eq("15 min", ServiceModel.Played(912f), "minutes"); Eq("7 h 48 min", ServiceModel.Played(28080f), "hours"); Eq("1 h 0 min", ServiceModel.Played(3590f), "rounds up to the hour");
        Eq("59 min", ServiceModel.PlayedShort(3560f), "short minutes"); Eq("1.0 h", ServiceModel.PlayedShort(3590f), "short hour"); Eq("7.8 h", ServiceModel.PlayedShort(28080f), "short hours"); Eq("120 h", ServiceModel.PlayedShort(432000f), "many hours");
        Eq("1 kill", ServiceModel.Count(1, "kill"), "one"); Eq("9 matches", ServiceModel.Count(9, "match"), "many");
        Eq("Time=15 min; Objectives=1 of 2; Kills=14; Deaths=1; Longest streak=9; Vehicles destroyed=2", Join(ServiceModel.Facts(b)), "facts");

        Console.WriteLine("Service record: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
