using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class LoadAheadTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL LoadAhead " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static LoadAheadModel Make(params string[] inner)   // "" = unreadable, "a+b" = two inner files
    {
        var m = new LoadAheadModel();
        for (int i = 0; i < inner.Length; i++) m.Add("f" + i, 10);
        m.SetNames(inner.Select(x => x == "" ? null : x.Split('+').ToList()).ToList());
        return m;
    }
    static LoadAheadModel Plain(int n) { return Make(Enumerable.Range(0, n).Select(i => "cab" + i).ToArray()); }
    static string Fill(LoadAheadModel m)
    {
        var got = new List<string>();
        for (var f = m.Next(); f != null; f = m.Next()) { m.Opening(f); got.Add(f.Path); }
        return string.Join(",", got.ToArray());
    }

    static void Window()
    {
        var m = new LoadAheadModel();
        m.Add("f0", 10); m.Add("f1", 10);
        Eq(true, m.Next() == null, "nothing before the names are known");
        m = Plain(20);
        Eq("f0,f1,f2,f3", Fill(m), "four at once, in order");
        m.Opened(m.Files[2]);
        Eq("f4", Fill(m), "a finished one makes room");
        foreach (var f in m.Files) if (f.Unpacking) m.Opened(f);
        Eq("f5,f6,f7", Fill(m), "at most eight ahead");
        foreach (var f in m.Files) if (f.Unpacking) m.Opened(f);
        m.Take("f0", 0);
        Eq("f8", Fill(m), "taken ones no longer count as ahead");
        m = Plain(9);
        Eq("f0", m.Take("f0", 0).Path, "taken before it was opened");
        m.Files[0].Unpacking = true;
        Eq("f1,f2,f3", Fill(m), "the game's own open uses a lane");
        m = Plain(5); m.MaxAheadBytes = 25;
        Eq("f0,f1", Fill(m), "bytes limit"); Eq(20L, m.PeakAheadBytes, "peak");
        m = Plain(5); m.MaxAheadBytes = 5;
        Eq("f0", Fill(m), "one file larger than the limit still opens");
    }

    static void SharedNames()
    {
        var m = Make("a", "b+x", "", "X", "c");
        Eq("f0,f4", Fill(m), "shared and unreadable files are left to the game");
        m.Take("f0", 0); m.AssetLoadStarted(0); m.Finished("f0", 0);
        Eq(true, m.MayTakeTurn(1), "f1 may go");
        m.Take("f1", 1); m.AssetLoadStarted(2);
        Eq(true, m.MayTakeTurn(3), "f2 shares nothing"); m.Take("f2", 3); m.AssetLoadStarted(4);
        Eq(false, m.MayTakeTurn(5), "f3 waits for f1 to close");
        m.Finished("f1", 6);
        Eq(true, m.MayTakeTurn(7), "f1 closed");
    }

    static void Turns()
    {
        var m = Plain(4);
        Eq(true, m.MayTakeTurn(0), "first");
        m.Take("f0", 0);
        Eq(false, m.MayTakeTurn(100), "f0 waits for its asset load");
        m.AssetLoadStarted(200);
        Eq(true, m.MayTakeTurn(200), "next while f0 loads");
        m.Take("f1", 200);
        m.Finished("f0", 300);
        Eq(false, m.MayTakeTurn(300), "only one in the queue");
        m.Finished("f1", 400);
        Eq(true, m.MayTakeTurn(400), "f1 failed to open: go on");
        Eq(true, m.Take("f1", 400) == null, "taken once"); Eq(true, m.Take("other", 400) == null, "not ours");
        Eq(0, m.OutOfOrder, "in order");
        m.Take("f3", 500);
        Eq(1, m.OutOfOrder, "f2 was next");
        Eq(false, m.MayTakeTurn(60499), "waits"); Eq(true, m.MayTakeTurn(60500), "but not for ever"); Eq(1, m.GateTimeouts, "counted");
        m.AssetLoadStarted(60600); m.Take("f2", 60700);
        Eq(false, m.MayTakeTurn(60800), "waits again after something happened");
        Eq(4, m.TakenCount, "all taken");
    }

    static void Limits()
    {
        Eq(4, LoadAheadModel.LanesFor(16), "laptop"); Eq(2, LoadAheadModel.LanesFor(4), "four threads"); Eq(1, LoadAheadModel.LanesFor(1), "one thread");
        Eq(false, LoadAheadModel.Worth(1, 16), "one file"); Eq(false, LoadAheadModel.Worth(9, 1), "one thread"); Eq(true, LoadAheadModel.Worth(2, 2), "two");
        Eq(400000000L, LoadAheadModel.BudgetFor(31000), "31 GB"); Eq(125000000L, LoadAheadModel.BudgetFor(8000), "8 GB"); Eq(64000000L, LoadAheadModel.BudgetFor(0), "unknown");
    }

    // A whole load on a simulated loader with random times: every file taken once, in order, never two loads or clashes.
    static void Whole()
    {
        var rnd = new Random(5);
        for (int round = 0; round < 50; round++)
        {
            int n = 1 + rnd.Next(40);
            var m = Make(Enumerable.Range(0, n).Select(i => rnd.Next(8) == 0 ? "" : rnd.Next(6) == 0 ? "dup" + rnd.Next(3) : "cab" + i).ToArray());
            var ends = new Dictionary<AheadFile, int>();
            var order = new List<string>(); bool clash = false; int most = 0;
            AheadFile reading = null, queued = null, loading = null; int loadEnd = 0, t = 0;
            for (; order.Count < n && t < 100000; t++)
            {
                foreach (var f in m.Files) if (f.Unpacking && ends[f] <= t) m.Opened(f);
                for (var f = m.Next(); f != null; f = m.Next()) { m.Opening(f); ends[f] = t + 1 + rnd.Next(30); }
                most = Math.Max(most, m.Files.Count(f => f.Unpacking));
                if (loading != null && loadEnd <= t) { m.Finished(loading.Path, t); order.Add(loading.Path); loading = null; }
                if (reading != null && ends[reading] <= t) { queued = reading; reading = null; }
                if (queued != null && loading == null) { loading = queued; queued = null; loadEnd = t + 1 + rnd.Next(10); m.AssetLoadStarted(t); }
                var turn = m.Files.FirstOrDefault(f => f.State < AheadState.Taken);
                if (reading == null && turn != null && m.MayTakeTurn(t))
                {
                    if (queued != null) clash = true;
                    m.Take(turn.Path, t); reading = turn;
                    if (!ends.ContainsKey(turn)) { ends[turn] = t + 1 + rnd.Next(30); turn.Unpacking = true; }
                }
                var open = m.Files.Where(f => f.Inner != null && (f.State == AheadState.Opening || f.State == AheadState.Ready || f.State == AheadState.Taken)).SelectMany(f => f.Inner).ToList();
                if (open.Distinct().Count() != open.Count) clash = true;
            }
            Eq(string.Join(",", m.Files.Select(f => f.Path).ToArray()), string.Join(",", order.ToArray()), "round " + round + " order");
            Eq(false, clash, "round " + round + " clash"); Eq(true, most <= 5, "round " + round + " lanes"); Eq(0, m.GateTimeouts, "round " + round + " timeouts");
        }
    }

    public static int Run()
    {
        Window(); SharedNames(); Turns(); Limits(); Whole();
        Console.WriteLine("LoadAhead: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
