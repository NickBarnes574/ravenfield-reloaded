// Pure tests for CoopInsertModel.cs (COOP-04b) and CoopLoadWait.Remaining. Run: ./tests/run.sh
using System;
using RavenfieldController;

static class CoopInsertTests
{
    static int fails, checks;
    static void T(bool ok, string what) { checks++; if (!ok) { fails++; Console.WriteLine("FAIL: " + what); } }

    static CoopInsertFacts F(bool host, bool me, bool peer, bool present = true, bool inserted = false, bool loading = false)
    { return new CoopInsertFacts { Host = host, LocalReady = me, PeerReady = peer, PeerPresent = present, Inserted = inserted, PeerLoading = loading, PeerName = host ? "Jake" : "Nick" }; }

    public static int Run()
    {
        // Countdown only for a ready host waiting on a present, unready guest.
        T(CoopInsertModel.CountingDown(F(true, true, false)), "host ready, guest not: countdown");
        T(!CoopInsertModel.CountingDown(F(true, false, false)), "host not ready: no countdown");
        T(!CoopInsertModel.CountingDown(F(true, true, true)), "both ready: no countdown");
        T(!CoopInsertModel.CountingDown(F(true, true, false, present: false)), "guest gone: no countdown");
        T(!CoopInsertModel.CountingDown(F(true, true, false, inserted: true)), "after insert: no countdown");
        T(!CoopInsertModel.CountingDown(F(false, true, false)), "guest never counts down");

        // Button.
        T(CoopInsertModel.DeployLabel(F(true, false, false)) == "READY", "label READY");
        T(CoopInsertModel.DeployLabel(F(true, true, false)) == "CANCEL READY", "label CANCEL READY");
        T(CoopInsertModel.DeployLabel(F(false, false, false, inserted: true)) == "INSERT", "guest after insert: INSERT");

        // Rows.
        T(CoopInsertModel.PeerStatus(F(true, true, false, loading: true)) == "LOADING", "peer loading");
        T(CoopInsertModel.PeerStatus(F(true, true, true)) == "READY", "peer ready");
        T(CoopInsertModel.PeerStatus(F(true, true, false)) == "PREPARING", "peer preparing");
        T(CoopInsertModel.PeerStatus(F(true, true, false, present: false)) == "LEFT", "peer left");
        T(CoopInsertModel.PeerStatus(F(false, false, false, inserted: true)) == "INSERTED", "guest sees host inserted");
        T(CoopInsertModel.LocalStatus(F(true, true, false)) == "READY" && CoopInsertModel.LocalStatus(F(true, false, false)) == "PREPARING", "local rows");

        // Headings.
        T(CoopInsertModel.Heading(F(true, false, false), 0) == "Prepare for insertion", "heading prepare");
        T(CoopInsertModel.Heading(F(true, true, false), 12) == "Waiting for Jake · 12 s", "heading countdown");
        T(CoopInsertModel.Heading(F(true, true, false), 0) == "Waiting for Jake", "heading countdown expired");
        T(CoopInsertModel.Heading(F(false, true, false), 0) == "Waiting for Nick to ready up", "guest waits on host");
        T(CoopInsertModel.Heading(F(true, true, true), 0) == "Inserting", "heading both ready");
        T(CoopInsertModel.Heading(F(false, false, false, inserted: true), 0) == "Nick has inserted", "guest after insert");
        T(CoopInsertModel.Hint(F(false, false, false, inserted: true)).Contains("INSERT"), "hint follow");
        T(CoopInsertModel.AskTitle(F(true, true, false)) == "Jake isn't ready", "ask title");

        // Countdown timing (CoopLoadWait reused): 15 s, ask once, Keep waiting restarts.
        var w = new CoopLoadWait();
        T(!w.Step(true, true, false, 100f) && w.Remaining(100f) == 15, "starts at 15 s");
        T(!w.Step(true, true, false, 107.5f) && w.Remaining(107.5f) == 8, "counts down");
        T(w.Step(true, true, false, 115f), "asks at 0");
        T(w.Remaining(115.5f) == 0, "0 while asking");
        T(!w.Step(true, true, true, 116f), "no repeat while the question is open");
        T(!w.Step(true, true, false, 117f) && w.Remaining(117f) == 15, "keep waiting: 15 s again");
        T(!w.Step(false, true, false, 118f) && w.Remaining(118f) == 0, "cancelled: reset");

        Console.WriteLine("CoopInsert: " + (checks - fails) + "/" + checks + " passed");
        return fails;
    }
}
