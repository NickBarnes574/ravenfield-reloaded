// SO-07 enemy style, rising alert, search, moving extraction, unreliable intel (So07ThreatModel.cs + settings keys).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class So07ThreatTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool c, string what) { Eq("True", c.ToString(), what); }

    public static int Run()
    {
        // Settings: everything on by default, style Random, "0" turns one off, junk styles clamp.
        var s = So01Settings.From(null);
        True(s.Alert && s.Search && s.ExfilMoves && s.Intel && s.Officer && s.Style == EnemyStyle.Random, "defaults");
        s = So01Settings.From(new Dictionary<string, string> { { So01Settings.KStyle, "3" }, { So01Settings.KAlert, "0" }, { So01Settings.KOfficer, "0" } });
        True(s.Style == EnemyStyle.Armored && !s.Alert && !s.Officer && s.Search && s.Intel && s.ExfilMoves, "parse");
        True(So01Settings.From(new Dictionary<string, string> { { So01Settings.KStyle, "99" } }).Style == EnemyStyle.Ambush, "style clamps");
        True(So01Settings.So07Keys.All(k => k.StartsWith("x:so07.")), "keys are Reloaded fields");
        Eq(Enum.GetValues(typeof(EnemyStyle)).Length.ToString(), So07ThreatModel.Styles.Length.ToString(), "a row per style");

        // Styles: random never says Random, never repeats, same fixed seed = same style, flares off = no Airborne.
        var seen = new HashSet<EnemyStyle>();
        bool repeat = false, air = false, same = true;
        for (int i = 1; i < 400; i++)
        {
            var p = So07ThreatModel.Pick(EnemyStyle.Random, i, false, EnemyStyle.Drones, true);
            seen.Add(p); if (p == EnemyStyle.Drones) repeat = true;
            if (So07ThreatModel.Pick(EnemyStyle.Random, i, false, EnemyStyle.Random, false) == EnemyStyle.Airborne) air = true;
            if (So07ThreatModel.Pick(EnemyStyle.Random, i, true, EnemyStyle.Drones, true) != So07ThreatModel.Pick(EnemyStyle.Random, i, true, EnemyStyle.Ambush, true)) same = false;
        }
        Eq("4", seen.Count.ToString(), "all other styles come up");
        True(!repeat && !seen.Contains(EnemyStyle.Random), "no repeat, never Random");
        True(!air, "no Airborne without flares");
        True(same, "a fixed seed repeats the style");
        True(So07ThreatModel.Pick(EnemyStyle.Armored, 5, false, EnemyStyle.Armored, false) == EnemyStyle.Armored, "a chosen style always wins");

        Eq("0", So07ThreatModel.Count(0, 1, 0).ToString(), "Light gets nothing extra");
        Eq("1", So07ThreatModel.Count(0, 1, 1).ToString(), "a style can bring a type in");
        Eq("0", So07ThreatModel.Count(2, -9, 2).ToString(), "never below zero");
        True(So07ThreatModel.Weight(EnemyStyle.Airborne, "paras", 0) > So07ThreatModel.Weight(EnemyStyle.Airborne, "vehicle", 0), "airborne likes paratroopers");
        True(So07ThreatModel.Weight(EnemyStyle.Armored, "vehicle", 0) > So07ThreatModel.Weight(EnemyStyle.Armored, "paras", 0), "armored likes vehicles");
        True(So07ThreatModel.Weight(EnemyStyle.Regular, "air", 3) > So07ThreatModel.Weight(EnemyStyle.Regular, "air", 0), "alert brings support");
        Eq("1", So07ThreatModel.Weight(EnemyStyle.Regular, "something new", 3).ToString(), "unknown kinds stay neutral");
        foreach (var k in So06SupportModel.Specials)
            True(So07ThreatModel.Weight(EnemyStyle.Regular, k, 3) > 1f, "SO-06 kind id is known here: " + k);
        True(So07ThreatModel.Weight(EnemyStyle.Ambush, So06SupportModel.Patrols, 0) > 1f, "SO-06 patrols id is known here");

        // Alert: quiet play stays low, a loud fight climbs, the floor never fades, no flicker at a boundary.
        var a = new So07Alert(); float t = 0f;
        for (; t < 1200f; t += 0.5f) a.Tick(0.5f, t, false, false, false);
        True(a.Level == 0 && a.Score > 18f && a.Score < 22f, "20 quiet minutes: " + a.Score);
        a.Permanent(So07ThreatModel.ObjectiveDone);
        Eq("1", a.Level.ToString(), "then one objective");
        float floor = a.Floor;
        for (int i = 0; i < 120; i++, t += 0.5f) a.Tick(0.5f, t, true, true, false);
        True(a.Level >= 2, "a minute of fighting: " + a.Score);
        float hot = a.Score;
        for (int i = 0; i < 1200; i++, t += 0.5f) a.Tick(0.5f, t, false, false, false);
        True(a.Score < hot && a.Score >= floor, "fades to the floor");
        var o = new So07Alert(); var n = new So07Alert();
        for (int i = 0; i < 60; i++) { o.Tick(1f, i, true, false, true); n.Tick(1f, i, true, false, false); }
        True(o.Score > n.Score, "the officer speeds it up");
        o.Add(500f, 0f); True(o.Score <= 100f, "capped");
        Eq("2", So07ThreatModel.NextLevel(2, 45f).ToString(), "small dip keeps the level");
        Eq("1", So07ThreatModel.NextLevel(2, 41f).ToString(), "a real drop gives it up");
        Eq("3", So07ThreatModel.NextLevel(1, 80f).ToString(), "jumps up at once");
        True(So07ThreatModel.Cooldown(3, 1) < So07ThreatModel.Cooldown(3, 0) && So07ThreatModel.Cooldown(3, 0) < So07ThreatModel.Cooldown(3, -1), "officer and calls");
        True(So07ThreatModel.ExtraCalls(3, 0) == 0 && So07ThreatModel.ExtraCalls(3, 2) == 2 && So07ThreatModel.ExtraHunters(3, 1) == 1 && So07ThreatModel.ExtraHunters(2, 2) == 0, "extras by level");
        True(So07ThreatModel.CounterChance(1f, 3) == 1f, "chance capped");

        // Search: starts at the last known position and widens.
        var last = new[] { 10f, 5f, 20f };
        var p0 = So07ThreatModel.SearchPoint(last, 0, 1f);
        True(p0[0] == 10f && p0[2] == 20f, "first the last known position");
        float far = 0f; bool wider = true;
        for (int i = 1; i < So07ThreatModel.SearchSteps; i++) { float d = So04EncounterModel.Ground(So07ThreatModel.SearchPoint(last, i, 1f), last); if (d <= far) wider = false; far = d; }
        True(wider && far < 100f, "then wider, within 100 m: " + far);
        True(So07ThreatModel.SendProblem(0, 60f, 999f, false) != null, "quiet: nobody sent");
        Eq("", So07ThreatModel.SendProblem(1, 6f, 999f, false) ?? "", "suspicious: a patrol goes");
        True(So07ThreatModel.SendProblem(3, 60f, 10f, false) != null && So07ThreatModel.SendProblem(3, 60f, 999f, true) != null, "gap and exfil");

        // Extraction.
        Eq("", So07ThreatModel.DivertProblem(false, false, false, 400f, 3, 200f) ?? "", "hot LZ moves");
        True(So07ThreatModel.DivertProblem(true, false, false, 400f, 9, 200f) != null, "only once");
        True(So07ThreatModel.DivertProblem(false, true, false, 400f, 9, 200f) != null, "never while landing");
        True(So07ThreatModel.DivertProblem(false, false, true, 400f, 9, 200f) != null, "never with you aboard");
        True(So07ThreatModel.DivertProblem(false, false, false, 100f, 9, 200f) != null, "never when it is close");
        True(So07ThreatModel.DivertProblem(false, false, false, 400f, 2, 200f) != null, "not for two enemies");
        True(So07ThreatModel.DivertProblem(false, false, false, 400f, 9, 30f) != null, "not when you stand on it");
        True(So07ThreatModel.LzScore(50f, 200f, 0) < 0f && So07ThreatModel.LzScore(300f, 700f, 0) < 0f && So07ThreatModel.LzScore(300f, 200f, 3) < 0f, "bad landing zones");
        True(So07ThreatModel.LzScore(300f, 200f, 0) > So07ThreatModel.LzScore(300f, 300f, 0) && So07ThreatModel.LzScore(300f, 300f, 0) > So07ThreatModel.LzScore(300f, 300f, 2), "closest quiet one wins");

        // Intel: reported + missing = the real garrisons, the false one is really empty.
        bool ok = true, anyFalse = false, anyMissing = false;
        for (int i = 0; i < 200; i++)
        {
            var p = So07ThreatModel.Intel(new[] { 1, 2, 3 }, new[] { 7, 8 }, new Random(i));
            var real = p.Reported.Where(x => x != p.False).Concat(p.Missing).OrderBy(x => x).ToArray();
            if (string.Join(",", real.Select(x => x.ToString()).ToArray()) != "1,2,3") ok = false;
            if (p.False >= 0) { anyFalse = true; if (p.False < 7 || !p.Reported.Contains(p.False)) ok = false; }
            if (p.Missing.Count > 0) anyMissing = true;
        }
        True(ok && anyFalse && anyMissing, "intel adds up");
        bool few = true;
        for (int i = 0; i < 200; i++)
        {
            var p = So07ThreatModel.Intel(Enumerable.Range(1, 12).ToArray(), new[] { 20 }, new Random(i));
            if (p.Reported.Count > So07ThreatModel.MaxReported || p.Reported.Count + p.Missing.Count - (p.False >= 0 ? 1 : 0) != 12 || (p.False >= 0 && !p.Reported.Contains(p.False))) few = false;
        }
        True(few, "at most 4 flags in the radio line, none lost, the false one stays");
        Eq("0", So07ThreatModel.Intel(new int[0], new[] { 7 }, new Random(1)).Reported.Count.ToString(), "no garrisons: nothing made up");
        True(So07ThreatModel.IntelLine(new[] { "A", "B", "C" }).Contains("A, B and C") && So07ThreatModel.IntelLine(new[] { "A" }).Contains("at A."), "intel line");

        Console.WriteLine("So07ThreatTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
