// Tests for COOP-03 shared match info + guest readiness (CoopMatchModel.cs). Run: ./tests/run.sh
using System;
using RavenfieldController;

static class CoopMatchTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL CoopMatch " + what + ": want " + want + ", got " + got); }
    }

    public static int Run()
    {
        // ---------- encode / decode ----------
        var m = new CoopMatchInfo { Map = "Maps/island.rfl", MapName = "Island", Mode = "Battle", Team = "Eagle", Bots = "20 / 20", Length = "Normal", Night = true, Respawn = 10, Queued = 3 };
        var d = CoopMatchInfo.Decode(m.Encode());
        Eq(true, d != null, "round trip decodes");
        Eq("Maps/island.rfl", d.Map, "map"); Eq("Island", d.MapName, "map name"); Eq("Battle", d.Mode, "mode");
        Eq("Eagle", d.Team, "team"); Eq("20 / 20", d.Bots, "bots"); Eq("Normal", d.Length, "length");
        Eq(true, d.Night, "night"); Eq(10, d.Respawn, "respawn"); Eq(3, d.Queued, "queued");
        Eq(m.ReadyKey, d.ReadyKey, "ready key survives");
        Eq(null, CoopMatchInfo.Decode(""), "empty -> null");
        Eq(null, CoopMatchInfo.Decode(null), "null -> null");
        Eq(null, CoopMatchInfo.Decode("2\u001fa\u001fb\u001fc\u001fd\u001fe\u001ff\u001f1\u001f5\u001f0"), "unknown format version -> null");
        Eq(null, CoopMatchInfo.Decode("1\u001fshort"), "too few fields -> null");
        var odd = new CoopMatchInfo { MapName = "A\u001fB\nC" };
        Eq("A B C", CoopMatchInfo.Decode(odd.Encode()).MapName, "separators and newlines in names are flattened");

        // ---------- card text ----------
        Eq("Battle · Night · Bots 20 / 20 · Normal length · 10 s respawn · Team Eagle", m.Line(), "full line");
        Eq("Point Match · Day", new CoopMatchInfo { Mode = "Point Match" }.Line(), "minimal line (no respawn, bots, length)");
        Eq("HOST'S QUEUE · FIRST MATCH", m.Kicker(false), "guest kicker with queue");
        Eq("HOST'S CHOICE", new CoopMatchInfo().Kicker(false), "guest kicker draft");
        Eq("QUEUE · FIRST MATCH", m.Kicker(true), "host kicker with queue");
        Eq("3 queued matches", m.QueueLine(), "queue line plural");
        Eq("1 queued match", new CoopMatchInfo { Queued = 1 }.QueueLine(), "queue line singular");
        Eq("", new CoopMatchInfo().QueueLine(), "no queue line");

        // ---------- ready key: map, mode, team only ----------
        var b = CoopMatchInfo.Decode(m.Encode()); b.Bots = "40 / 40"; b.Night = false; b.Respawn = 3; b.Length = "Long";
        Eq(m.ReadyKey, b.ReadyKey, "bots/night/respawn/length don't change the key");
        b.Map = "Maps/other.rfl"; Eq(false, m.ReadyKey == b.ReadyKey, "map changes the key");
        b = CoopMatchInfo.Decode(m.Encode()); b.Mode = "Spec Ops"; Eq(false, m.ReadyKey == b.ReadyKey, "mode changes the key");
        b = CoopMatchInfo.Decode(m.Encode()); b.Team = "Raven"; Eq(false, m.ReadyKey == b.ReadyKey, "team changes the key");

        // ---------- guard ----------
        var g = new CoopReadyGuard();
        Eq(false, g.Step(false, "A", false), "not ready: nothing"); Eq("", g.Note, "no note");
        Eq(false, g.Step(true, "A", false), "readies on A");
        Eq(false, g.Step(true, "A", false), "same match: stays ready");
        Eq(false, g.Step(true, "B", true), "host editing: never resets mid-edit");
        Eq("The host is changing the match.", g.Note, "editing note while ready");
        Eq(false, g.Step(true, "C", true), "another tweak mid-edit: still no reset");
        Eq(true, g.Step(true, "C", false), "host back with a different match: reset once");
        Eq("The host changed the match. Check it and ready up again.", g.Note, "changed note");
        Eq(false, g.Step(false, "C", false), "after reset (ready now false): no second reset");
        Eq("The host changed the match. Check it and ready up again.", g.Note, "changed note stays until ready again");
        Eq(false, g.Step(true, "C", false), "readies again on C");
        Eq("", g.Note, "note cleared on ready");
        Eq(false, g.Step(true, "A", true), "edit back to A...");
        Eq(false, g.Step(true, "C", false), "...and back to C before leaving the tab: no reset");
        Eq("", g.Note, "editing note cleared when host is back");

        g.Reset();
        Eq(false, g.Step(true, "", false), "ready before the host's match arrives: wait");
        Eq(false, g.Step(true, "A", false), "first real key becomes what the guest readied for");
        Eq(false, g.Step(true, "A", false), "no false reset after a late arrival");

        g.Reset();
        Eq(false, g.Step(false, "A", true), "not ready while host edits");
        Eq("The host is changing the match.", g.Note, "editing note shown to an unready guest too");
        Eq(false, g.Step(false, "B", false), "host back");
        Eq("", g.Note, "editing note gone");
        Eq(false, g.Step(true, "B", true), "readies while host edits (B)");
        Eq(true, g.Step(true, "D", false), "host lands on D: reset");
        Eq(false, g.Step(true, "D", false), "SetReady(false) not applied yet this frame: guard doesn't fire twice");

        Console.WriteLine("CoopMatch: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
