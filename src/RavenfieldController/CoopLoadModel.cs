// COOP-04a (Milestone 03): pure rules for the co-op loading barrier before the first deploy. Nick 11 Dec: both
// players are listed; the host waits up to 15 s for a guest that is still loading, then chooses "Start without" (the
// guest drops in when loaded) or keeps waiting (asked again 15 s later). The guest never decides for the host.
// No Unity, no RavenM: tests in tests/CoopLoadTests.cs.
namespace RavenfieldController
{
    public class CoopLoadWait
    {
        public const float Wait = 15f;
        float since = -1f, askAt = -1f;
        bool asking;

        public bool Waiting { get { return since >= 0f; } }
        public int Seconds(float now) { return since < 0f ? 0 : (int)(now - since); }
        // Seconds until the host is asked (counts down again after "Keep waiting"). COOP-04b insert countdown.
        public int Remaining(float now) { if (since < 0f || asking) return 0; float r = askAt - now; return r <= 0f ? 0 : (int)System.Math.Ceiling(r); }

        // Call every frame. barrier = this player's first deploy is held for the other player.
        // Returns true on the frame the host should be asked (once per 15 s of waiting, never while the question is up).
        public bool Step(bool barrier, bool host, bool questionOpen, float now)
        {
            if (!barrier) { since = askAt = -1f; asking = false; return false; }
            if (since < 0f) { since = now; askAt = now + Wait; }
            if (asking)
            {
                // Closed without "Start without": keep waiting, ask again later.
                if (!questionOpen) { asking = false; askAt = now + Wait; }
                return false;
            }
            if (!host || questionOpen || now < askAt) return false;
            asking = true;
            return true;
        }

        // The rows of the players panel. peerLoad: None, Loading, Ready.
        public static string PeerStatus(string peerLoad, int seconds)
        {
            if (peerLoad == "Ready") return "READY";
            if (peerLoad == "Loading") return seconds > 0 ? "LOADING · " + seconds + " s" : "LOADING";
            return "LEFT";
        }

        public static string Heading(bool host, string peerName)
        {
            string who = string.IsNullOrEmpty(peerName) ? (host ? "your guest" : "the host") : peerName;
            return "Waiting for " + who + " to finish loading";
        }

        public static string Hint(bool host)
        {
            return host ? "You deploy together. After 15 s you can start without them." : "You deploy together once the host has loaded.";
        }

        public static string AskTitle(string peerName) { return (string.IsNullOrEmpty(peerName) ? "Your guest" : peerName) + " is still loading"; }
        public static string AskText { get { return "Start now and they drop in when their game has loaded, or keep waiting."; } }
        public static string StartWithout(string peerName) { return "Start without " + (string.IsNullOrEmpty(peerName) ? "guest" : peerName); }
    }
}
