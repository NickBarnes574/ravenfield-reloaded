// COOP-03 (Milestone 03): pure rules for showing the host's next match to the guest and for the guest's READY.
// The host encodes what its NEXT MATCH card shows into one line of lobby data (CoopApi v7 MatchInfo); the guest decodes
// it for its own card. Readiness (Nick 11 Dec): no reset on every tweak; while the host is on its settings tabs the guest
// sees "Host is changing the match"; when the host is back and the map, mode or team differs from what the guest
// readied for, READY resets once. No Unity, no RavenM: tests in tests/CoopMatchTests.cs.
using System;
using System.Collections.Generic;
using System.Text;

namespace RavenfieldController
{
    public class CoopMatchInfo
    {
        public string Map = "";       // map path or id the guest looks up for the picture (may be unknown there)
        public string MapName = "";   // display name, so the card reads right even without the map file
        public string Mode = "";
        public string Team = "";      // players' team name ("" = not shown)
        public string Bots = "";      // "20 / 20" or "Auto"
        public string Length = "";    // "Normal"
        public bool Night;
        public int Respawn = -1;      // seconds, -1 = mode has none
        public int Queued;            // 0 = no queue (the draft); n = first of n queued matches

        const char Sep = '\u001f';   // unit separator: never typed in names

        public string Encode()
        {
            var f = new[] { "1", Map, MapName, Mode, Team, Bots, Length, Night ? "1" : "0", Respawn.ToString(), Queued.ToString() };
            for (int i = 0; i < f.Length; i++) f[i] = (f[i] ?? "").Replace(Sep, ' ').Replace('\n', ' ');
            return string.Join(Sep.ToString(), f);
        }

        // null when empty or not understood (an older or newer Reloaded on the host).
        public static CoopMatchInfo Decode(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var f = s.Split(Sep);
            if (f.Length < 10 || f[0] != "1") return null;
            var m = new CoopMatchInfo { Map = f[1], MapName = f[2], Mode = f[3], Team = f[4], Bots = f[5], Length = f[6], Night = f[7] == "1" };
            int.TryParse(f[8], out m.Respawn);
            int.TryParse(f[9], out m.Queued);
            return m;
        }

        // What a ready guest agreed to: map, mode and team (Nick 11 Dec). Bots, length etc. don't un-ready.
        public string ReadyKey { get { return (Map ?? "") + "|" + (Mode ?? "") + "|" + (Team ?? ""); } }

        // The card's detail line, e.g. "Battle · Night · Bots 20 / 20 · Normal length · 10 s respawn".
        public string Line()
        {
            var p = new List<string>();
            if (Mode.Length > 0) p.Add(Mode);
            p.Add(Night ? "Night" : "Day");
            if (Bots.Length > 0) p.Add("Bots " + Bots);
            if (Length.Length > 0) p.Add(Length + " length");
            if (Respawn >= 0) p.Add(Respawn + " s respawn");
            if (Team.Length > 0) p.Add("Team " + Team);
            return string.Join(" · ", p.ToArray());
        }

        public string Kicker(bool host)
        {
            string head = host ? (Queued > 0 ? "QUEUE · FIRST MATCH" : "MATCH SET UP") : (Queued > 0 ? "HOST'S QUEUE · FIRST MATCH" : "HOST'S CHOICE");
            return head;
        }

        public string QueueLine() { return Queued > 0 ? Queued + (Queued == 1 ? " queued match" : " queued matches") : ""; }
    }

    // Guest side readiness. Feed it every frame; it says when to clear READY and what to tell the player.
    public class CoopReadyGuard
    {
        string readyFor;     // ReadyKey the guest readied for; null = not ready
        public string Note { get; private set; } = "";   // shown on the guest's lobby ("" = none)

        public void Reset() { readyFor = null; Note = ""; }

        // Returns true when READY must be cleared now.
        public bool Step(bool localReady, string key, bool hostEditing)
        {
            key = key ?? "";
            if (!localReady) { readyFor = null; if (hostEditing) Note = "The host is changing the match."; else if (Note == "The host is changing the match.") Note = ""; return false; }
            if (key.Length == 0) return false;   // the host's match hasn't arrived yet: nothing to compare
            if (readyFor == null) { readyFor = key; Note = hostEditing ? "The host is changing the match." : ""; return false; }
            if (hostEditing) { Note = "The host is changing the match."; return false; }
            if (key != readyFor)
            {
                readyFor = null;
                Note = "The host changed the match. Check it and ready up again.";
                return true;
            }
            if (Note == "The host is changing the match.") Note = "";
            return false;
        }
    }
}
