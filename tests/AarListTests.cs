// After Action Report for map lists (AarListModel.cs; boards AAR 5-7).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class AarListTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static ListSession Session(int n)
    {
        var s = new ListSession { Name = "Operation Nightfall" };
        for (int i = 0; i < n; i++) s.Rows.Add(new ListRow { Map = "Map " + (i + 1), Mode = "Battle" });
        return s;
    }

    public static int Run()
    {
        // Results: one row per entry, retries add attempts, the last result counts.
        var s = Session(5);
        s.Record(0, AarOutcome.Victory, 600f);
        s.Record(1, AarOutcome.MissionFailed, 700f);
        s.Record(1, AarOutcome.MissionComplete, 800f);
        Eq(2, s.Rows[1].Attempts, "retry adds an attempt");
        Eq(EntryResult.Win, s.Rows[1].Result, "last result of the entry");
        Eq("2 attempts", AarListModel.Attempts(s.Rows[1].Attempts), "attempts text");
        Eq("", AarListModel.Attempts(1), "one attempt: no text");
        Eq(2, s.Played, "played counts entries");
        Eq(2, s.Victories, "victories count entries, not attempts");
        Eq(0, s.Defeats, "a retried defeat that was won is not a defeat");
        Eq(2100f, s.Seconds, "session time adds match clocks");
        s.Record(2, AarOutcome.Draw, -1f);
        Eq(EntryResult.Draw, s.Rows[2].Result, "draw");
        Eq(2100f, s.Seconds, "unknown match time adds nothing");
        s.Record(9, AarOutcome.Victory, 10f);
        Eq(3, s.Played, "unknown entry ignored");

        // Strip in running order (shuffled lists keep each entry's result).
        var strip = AarListModel.Strip(s, new List<int> { 1, 0, 3, 2, 4 });
        Eq("Win,Win,None,Draw,None", string.Join(",", strip.Select(x => x.ToString()).ToArray()), "strip follows the running order");

        // Summary.
        Eq("MAP LIST ENDED", AarListModel.Heading(s), "partial summary heading");
        var t = AarListModel.Tiles(s);
        Eq("3 / 5|Maps played", t[0].Key + "|" + t[0].Value, "partial: maps played");
        Eq("35 min|Session time", t[3].Key + "|" + t[3].Value, "session time tile");
        var full = Session(2); full.Record(0, AarOutcome.Victory, 3720f); full.Record(1, AarOutcome.Defeat, 4000f);
        Eq("MAP LIST COMPLETE", AarListModel.Heading(full), "complete heading");
        var ft = AarListModel.Tiles(full);
        Eq("2|Maps", ft[0].Key + "|" + ft[0].Value, "complete: maps");
        Eq("1|1", ft[1].Key + "|" + ft[2].Key, "victories / defeats");
        Eq("2 h 08", ft[3].Key, "hours");
        Eq(3, AarListModel.Tiles(Session(3)).Count, "no session time under a minute");
        Eq("Not played", AarListModel.Word(EntryResult.None), "unplayed word");

        // Actions (AAR 5/6/7).
        var c = new ListContext { Index = 1, Count = 5, NextMap = "Citadel", NextLine = "Battle", Auto = true };
        var lose = new MatchRecord { Winner = 1, PlayerTeam = 0 };
        var win = new MatchRecord { Winner = 0, PlayerTeam = 0 };
        Eq("NextMap,Retry,PauseCountdown,EndList", string.Join(",", AarListModel.Actions(c).Select(a => a.ToString()).ToArray()), "next map first, whatever the result");
        c.Auto = false;
        Eq("NextMap,Retry,EndList", string.Join(",", AarListModel.Actions(c).Select(a => a.ToString()).ToArray()), "auto-advance off: no pause action");
        c.Last = true;
        Eq("ListSummary,Retry", string.Join(",", AarListModel.Actions(c).Select(a => a.ToString()).ToArray()), "last map: summary first");
        Eq("ReplayList,EditList,EndSession", string.Join(",", AarListModel.SummaryActions().Select(a => a.ToString()).ToArray()), "summary actions");
        Eq("Retry this map", AarListModel.Label(AarAction.Retry, lose, c), "retry label after a defeat");
        Eq("Play this map again", AarListModel.Label(AarAction.Retry, win, c), "retry label after a victory");
        Eq("Replays map 2. The list stays on map 2", AarListModel.Detail(AarAction.Retry, win, c), "retry keeps the position");
        Eq("Citadel  ·  Battle", AarListModel.Detail(AarAction.NextMap, win, c), "next map detail");
        Eq("Pause countdown", AarListModel.Label(AarAction.PauseCountdown, win, c), "pause label");
        c.Paused = true;
        Eq("Resume countdown", AarListModel.Label(AarAction.PauseCountdown, win, c), "resume label");
        Eq("End game", AarListModel.Label(AarAction.EndGame, win, c), "falls back to single-match labels");
        Eq("map 2 of 5", AarListModel.Position(1, 5), "position");

        // Countdown.
        var cd = new ListCountdown();
        cd.Start(15f, true);
        Eq("Next map in 15 s", cd.Text, "countdown text");
        Eq(false, cd.Tick(5f), "not yet");
        Eq("Next map in 10 s", cd.Text, "counts down");
        cd.Pause();
        Eq(false, cd.Tick(20f), "paused does not fire");
        Eq(10f, cd.Left, "paused keeps the time");
        Eq(true, cd.ShowPauseMark, "pause mark");
        Eq("Paused. The next map waits for you.", cd.Text, "paused text");
        cd.Toggle();
        Eq(false, cd.Paused, "X resumes");
        Eq(true, cd.Tick(10f), "fires at zero");
        Eq(0f, cd.Fraction, "bar empty");
        var off = new ListCountdown(); off.Start(15f, false);
        Eq(false, off.Tick(100f), "auto-advance off never fires");
        off.Toggle();
        Eq(false, off.Running, "toggle does nothing when off");
        Eq(false, off.ShowBar, "no bar when off");
        Eq(true, off.ShowPauseMark, "off looks paused");

        // List rules (v0.62.6, boards Rules 1-3).
        var lr = new MapList { Name = "N" };
        Eq(true, lr.Rules.IsDefault, "new list: default rules");
        Eq(false, MapListFormat.Lines(lr).Any(x => x.StartsWith("rule.")), "default rules write nothing");
        lr.Rules.AfterLoss = ListStep.Retry; lr.Rules.Attempts = 5; lr.Rules.AfterWin = ListStep.Wait; lr.Rules.Countdown = 30; lr.Rules.EndToMenu = true;
        var back = MapListFormat.Parse(MapListFormat.Lines(lr).ToArray(), null, "x");
        Eq("Retry|5|Wait|30|True", back.Rules.AfterLoss + "|" + back.Rules.Attempts + "|" + back.Rules.AfterWin + "|" + back.Rules.Countdown + "|" + back.Rules.EndToMenu, "rules round-trip");
        Eq(true, lr.Clone().Rules != lr.Rules && lr.Clone().Rules.Attempts == 5, "clone copies the rules");
        var odd = MapListFormat.Parse(new[] { "rule.win=retry", "rule.countdown=500", "rule.attempts=1" }, null, "x");
        Eq("Next|60|2", odd.Rules.AfterWin + "|" + odd.Rules.Countdown + "|" + odd.Rules.Attempts, "bad values clamp; no retry after a win");
        Eq("30 s countdown  ·  waits after a victory  ·  retries a defeat (5 attempts)  ·  ends in Instant Action", lr.Rules.Summary(), "rules summary");

        var rr = new ListRules { AfterLoss = ListStep.Retry, Attempts = 3 };
        var rc = new ListContext { Index = 1, Count = 5 };
        AarListModel.Apply(rc, rr, AarOutcome.Defeat, 1, true, 15f);
        Eq("Retry|15|True", rc.Step + "|" + rc.Seconds + "|" + rc.Auto, "defeat + retry rule: countdown to retry");
        Eq("Retry,NextMap,PauseCountdown,EndList", string.Join(",", AarListModel.Actions(rc).Select(a => a.ToString()).ToArray()), "retry first");
        Eq("Attempt 2 of 3. The list stays on map 2", AarListModel.Detail(AarAction.Retry, lose, rc), "retry detail counts attempts");
        Eq("Retrying  ·  attempt 2 of 3", AarListModel.CardCaption(rc), "retry card caption");
        var rcd = new ListCountdown(); rcd.Start(rc.Seconds, rc.Auto); AarListModel.Words(rc, rcd);
        Eq("Retrying in 15 s", rcd.Text, "retry countdown text");
        AarListModel.Apply(rc, rr, AarOutcome.Defeat, 3, true, 15f);
        Eq("Next|True", rc.Step + "|" + rc.Exhausted, "attempts used up: moves on");
        AarListModel.Words(rc, rcd);
        Eq("Next map in 15 s  ·  3 of 3 attempts used", rcd.Text, "used-up note");
        AarListModel.Apply(rc, rr, AarOutcome.Victory, 2, true, 15f);
        Eq("Next|False", rc.Step + "|" + rc.Exhausted, "victory after retries: next map");
        var rw = new ListRules { AfterWin = ListStep.Wait };
        AarListModel.Apply(rc, rw, AarOutcome.Victory, 1, true, 15f);
        Eq("Wait|False", rc.Step + "|" + rc.Auto, "wait rule: no countdown");
        Eq("NextMap,Retry,EndList", string.Join(",", AarListModel.Actions(rc).Select(a => a.ToString()).ToArray()), "wait: no pause action");
        var wcd = new ListCountdown(); wcd.Start(rc.Seconds, rc.Auto); AarListModel.Words(rc, wcd);
        Eq("Waiting for you  ·  list rule: wait after a victory", wcd.Text, "wait text");
        AarListModel.Apply(rc, new ListRules { Countdown = 30 }, AarOutcome.Victory, 1, false, 15f);
        Eq("30|True", rc.Seconds + "|" + rc.Auto, "list countdown beats the global off");
        AarListModel.Apply(rc, new ListRules { Countdown = ListRules.Off }, AarOutcome.Victory, 1, true, 15f);
        Eq(false, rc.Auto, "list countdown off");
        AarListModel.Apply(rc, new ListRules(), AarOutcome.Victory, 1, false, 15f);
        Eq(false, rc.Auto, "global auto-advance off still applies by default");
        var last = new ListContext { Index = 4, Count = 5, Last = true };
        AarListModel.Apply(last, rr, AarOutcome.Defeat, 1, true, 15f);
        Eq("Retry,ListSummary|True", string.Join(",", AarListModel.Actions(last).Select(a => a.ToString()).ToArray()) + "|" + last.Auto, "last map + retry rule");
        AarListModel.Apply(last, new ListRules { EndToMenu = true }, AarOutcome.Victory, 1, true, 15f);
        Eq("ListSummary,Retry|False", string.Join(",", AarListModel.Actions(last).Select(a => a.ToString()).ToArray()) + "|" + last.Auto, "last map: no countdown");
        Eq("Back to Instant Action", AarListModel.Detail(AarAction.ListSummary, win, last), "end rule detail");

        Console.WriteLine("AarList: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
