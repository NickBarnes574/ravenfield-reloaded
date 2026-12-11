// COOP-04b (Milestone 03): pure rules and words for coordinated Spec Ops insertion (Nick 11 Dec, plan decision 3).
// In co-op Spec Ops the deploy button is READY. Both ready = insert together at once. Host ready and the guest not:
// a 15 s countdown (CoopLoadWait timing), then the host chooses "Insert now" (the guest follows when they press READY)
// or "Keep waiting" (another 15 s). A player who is still loading is never inserted: the loading barrier comes first.
// No Unity, no RavenM: tests in tests/CoopInsertTests.cs.
namespace RavenfieldController
{
    public struct CoopInsertFacts
    {
        public bool Host, LocalReady, PeerPresent, PeerReady, PeerLoading, Inserted;
        public string PeerName;
    }

    public static class CoopInsertModel
    {
        // The host's countdown runs while the host is ready and a present guest is not, before the insert.
        public static bool CountingDown(CoopInsertFacts f) { return f.Host && f.LocalReady && f.PeerPresent && !f.PeerReady && !f.Inserted; }

        static string Who(CoopInsertFacts f) { return string.IsNullOrEmpty(f.PeerName) ? (f.Host ? "your guest" : "the host") : f.PeerName; }

        public static string DeployLabel(CoopInsertFacts f)
        {
            if (f.Inserted) return "INSERT";          // the host went in: pressing follows at once
            return f.LocalReady ? "CANCEL READY" : "READY";
        }

        public static string LocalStatus(CoopInsertFacts f) { return f.LocalReady ? "READY" : "PREPARING"; }

        public static string PeerStatus(CoopInsertFacts f)
        {
            if (!f.PeerPresent) return "LEFT";
            if (f.PeerLoading) return "LOADING";
            if (!f.Host && f.Inserted) return "INSERTED";
            return f.PeerReady ? "READY" : "PREPARING";
        }

        public static string Heading(CoopInsertFacts f, int remaining)
        {
            if (!f.Host && f.Inserted) return Who(f) + " has inserted";
            if (!f.LocalReady) return "Prepare for insertion";
            if (!f.PeerPresent || f.PeerReady) return "Inserting";
            if (CountingDown(f)) return remaining > 0 ? "Waiting for " + Who(f) + " · " + remaining + " s" : "Waiting for " + Who(f);
            return "Waiting for " + Who(f) + " to ready up";
        }

        public static string Hint(CoopInsertFacts f)
        {
            if (!f.Host && f.Inserted) return "Press INSERT to follow them in.";
            if (!f.LocalReady) return "Choose your loadout, then press READY. You insert together.";
            if (f.Host) return f.PeerLoading ? "They are still loading. You can insert without them after 15 s." : "You insert together. After 15 s you can insert without them.";
            return "You insert together when the host is ready. Press again to cancel.";
        }

        public static string AskTitle(CoopInsertFacts f) { return (string.IsNullOrEmpty(f.PeerName) ? "Your guest" : f.PeerName) + " isn't ready"; }
        public const string AskText = "Insert now and they follow when they press READY, or keep waiting.";
        public const string InsertNow = "Insert now";
        public const string KeepWaiting = "Keep waiting";
    }
}
