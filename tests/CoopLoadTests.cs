// Tests for the COOP-04a loading barrier (CoopLoadModel.cs). Run: ./tests/run.sh
using System;
using RavenfieldController;

static class CoopLoadTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL CoopLoad " + what + ": want " + want + ", got " + got); }
    }

    public static int Run()
    {
        var w = new CoopLoadWait();
        Eq(false, w.Step(false, true, false, 0f), "no barrier: no question");
        Eq(false, w.Waiting, "not waiting");
        Eq(false, w.Step(true, true, false, 10f), "barrier starts the clock");
        Eq(true, w.Waiting, "waiting");
        Eq(4, w.Seconds(14.5f), "seconds waited");
        Eq(false, w.Step(true, true, false, 24.9f), "14.9 s: not yet");
        Eq(true, w.Step(true, true, false, 25f), "15 s: ask the host");
        Eq(false, w.Step(true, true, true, 25.1f), "question up: not again");
        Eq(false, w.Step(true, true, true, 60f), "question up a long time: still once");
        Eq(false, w.Step(true, true, false, 61f), "closed (keep waiting): no immediate re-ask");
        Eq(false, w.Step(true, true, false, 75.9f), "keep waiting: 15 s more");
        Eq(true, w.Step(true, true, false, 76f), "asked again after 15 more s");
        Eq(false, w.Step(false, true, true, 77f), "start without / guest loaded: barrier gone");
        Eq(false, w.Waiting, "clock reset");
        Eq(false, w.Step(true, true, false, 100f), "new wait starts fresh");
        Eq(false, w.Step(true, true, false, 114f), "fresh 15 s");
        Eq(true, w.Step(true, true, false, 115f), "asked at 15 s of the new wait");

        var g = new CoopLoadWait();
        g.Step(true, false, false, 0f);
        Eq(false, g.Step(true, false, false, 100f), "guest is never asked");
        Eq(100, g.Seconds(100f), "guest still counts");

        var o = new CoopLoadWait();
        o.Step(true, true, true, 0f);
        Eq(false, o.Step(true, true, true, 20f), "another menu open at 15 s: wait for it to close");
        Eq(true, o.Step(true, true, false, 21f), "then ask");

        Eq("READY", CoopLoadWait.PeerStatus("Ready", 9), "ready");
        Eq("LOADING · 7 s", CoopLoadWait.PeerStatus("Loading", 7), "loading with time");
        Eq("LOADING", CoopLoadWait.PeerStatus("Loading", 0), "loading no time");
        Eq("LEFT", CoopLoadWait.PeerStatus("None", 3), "left");
        Eq("Waiting for Jake to finish loading", CoopLoadWait.Heading(true, "Jake"), "heading");
        Eq("Waiting for your guest to finish loading", CoopLoadWait.Heading(true, ""), "heading host no name");
        Eq("Waiting for the host to finish loading", CoopLoadWait.Heading(false, null), "heading guest no name");
        Eq("Start without Jake", CoopLoadWait.StartWithout("Jake"), "start without label");

        Console.WriteLine("CoopLoad: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
