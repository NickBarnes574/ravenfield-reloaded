// COOP-01b (Milestone 03): pure rules for the co-op entry screens. Address/port validation for the direct-IP LAN
// join (decision 2), joining a Steam friend over the internet (27 Dec), and what the session screen says for each co-op phase. No Unity, no RavenM: tests in
// tests/CoopEntryTests.cs.
using System;

namespace RavenfieldController
{
    public struct CoopStatusView
    {
        public string Title;      // big line: HOSTING, CONNECTING, CONNECTED...
        public string Line;       // what is happening, in a sentence
        public string Detail;     // advice or the reason (may be empty)
        public bool Busy;         // waiting on the network: show progress
        public bool Failed;       // ended with an error: offer Retry / Back
        public bool InSession;    // a live session (host or guest): offer Leave / Close
        public bool CanContinue;  // host: go set up the match
    }

    public static class CoopEntryModel
    {
        public const int DefaultPort = 27515;

        // ---------- through Steam (RavenM SteamRoute): "steam:<friend code>", no port ----------
        public const string Steam = "steam:";
        public static bool IsSteam(string address) { return (address ?? "").StartsWith(Steam); }
        // A friend code typed in place of an IP address: digits only.
        public static bool IsCode(string host)
        {
            host = (host ?? "").Trim();
            uint n;
            foreach (var c in host) if (c < '0' || c > '9') return false;
            return uint.TryParse(host, out n) && n > 0;
        }

        // One "address|name" entry of CoopBridge.FriendsHosting.
        public static bool Friend(string entry, out string address, out string name)
        {
            int i = (entry ?? "").IndexOf('|');
            address = i > 0 ? entry.Substring(0, i) : ""; name = i > 0 ? entry.Substring(i + 1).Trim() : "";
            if (name.Length == 0) name = "Steam friend";
            return IsSteam(address);
        }
        public static string FriendsLine(string[] names)
        {
            if (names == null || names.Length == 0) return "Nobody is hosting yet";
            return names.Length == 1 ? names[0] + " is hosting" : names.Length + " friends are hosting";
        }

        // How the guest gets in, for the host's waiting screen. code / lan may be empty.
        public static string Invite(string code, string lan, int port)
        {
            string local = string.IsNullOrEmpty(lan) ? "" : lan + "  port " + port;
            if (string.IsNullOrEmpty(code)) return local.Length > 0 ? "Your guest joins with  " + local + "." : "No network address found. Check this computer is connected to your network.";
            return "A Steam friend picks you under Join Session, or types your friend code  " + code + "." + (local.Length > 0 ? "\nOn the same network they can also use  " + local + "." : "");
        }

        // Host part of a direct-IP address: IPv4 only (Steam's IP parser takes no host names).
        public static string CheckHost(string host)
        {
            host = (host ?? "").Trim();
            if (host.Length == 0) return "Enter the host's Steam friend code, or their address on your network.";
            if (IsCode(host)) return null;
            var parts = host.Split('.');
            if (parts.Length != 4) return "Use the host's Steam friend code (numbers only) or an address like 192.168.1.20.";
            foreach (var p in parts)
            {
                int n;
                if (p.Length == 0 || p.Length > 3 || !int.TryParse(p, out n) || n < 0 || n > 255 || p.Trim() != p)
                    return "Each part of the address must be a number from 0 to 255.";
            }
            if (host == "0.0.0.0" || host.StartsWith("255.")) return "That address can't be a host.";
            return null;
        }

        public static string CheckPort(string port)
        {
            int n;
            if (!int.TryParse((port ?? "").Trim(), out n) || n < 1 || n > 65535) return "The port must be a number from 1 to 65535.";
            return null;
        }

        // null when both are fine; otherwise the first problem.
        public static string Check(string host, string port) { return CheckHost(host) ?? (IsCode(host) ? null : CheckPort(port)); }

        public static string Combine(string host, string port) { return IsCode(host) ? Steam + host.Trim() : (host ?? "").Trim() + ":" + (port ?? "").Trim(); }

        // "192.168.1.20:27515" -> host + port; missing parts fall back to "" and the default port.
        public static void Split(string address, out string host, out string port)
        {
            host = ""; port = DefaultPort.ToString();
            address = (address ?? "").Trim();
            if (address.Length == 0) return;
            if (IsSteam(address)) { host = address.Substring(Steam.Length); return; }
            int i = address.LastIndexOf(':');
            if (i < 0) { host = address; return; }
            host = address.Substring(0, i);
            var p = address.Substring(i + 1);
            if (p.Length > 0) port = p;
        }

        // The first LAN address from RavenM's comma separated list ("" when none was found).
        public static string FirstLan(string list)
        {
            if (string.IsNullOrEmpty(list) || list.StartsWith("none") || list.StartsWith("unknown")) return "";
            var first = list.Split(',')[0].Trim();
            return CheckHost(first) == null ? first : "";
        }

        // RavenM's LastError text -> a headline the player understands, plus advice.
        public static void Explain(string error, int port, out string headline, out string advice)
        {
            error = error ?? "";
            advice = "";
            if (error.StartsWith("Host unreachable") || error.StartsWith("No answer"))
            {
                headline = "The host didn't answer.";
                advice = "Check that the host chose Host Session and that Steam is online on both computers. By address, both computers must be on the same network with UDP port " + port + " open.";
            }
            else if (error.StartsWith("Rejected"))
            {
                headline = "The host refused the connection.";
                var why = error.Substring("Rejected".Length).TrimStart(':', ' ');
                advice = why.Length > 0 ? why : "Both players need the same game, Reloaded and RavenM versions.";
            }
            else if (IsContent(error))
            {
                headline = "Your mods don't match the host's.";
                advice = "Both players need the same Workshop mods, at the same version.";
            }
            else if (error.StartsWith("Host closed")) { headline = "The host closed the session."; }
            else if (error.StartsWith("Host stopped answering") || error.StartsWith("Connection lost") || error.StartsWith("Host timed you out"))
            {
                headline = "Lost the connection to the host.";
                advice = "Check that both computers are still online, then join again.";
            }
            else if (error.StartsWith("Could not listen"))
            {
                headline = "Couldn't host a session.";
                advice = "UDP port " + port + " is in use. Close other copies of the game and try again.";
            }
            else if (error.StartsWith("That is your own")) { headline = "That is your own friend code."; advice = "Type the code from the host's screen."; }
            else if (error.StartsWith("Not an address")) { headline = "That isn't a valid address."; }
            else if (error.Length == 0) { headline = "The session ended."; }
            else { headline = "Co-op stopped."; advice = error; }
        }

        // ---------- COOP-02b: content check (RavenM Gate F) ----------
        public static bool IsContent(string error) { return (error ?? "").StartsWith("Content differs from the host"); }

        // One RavenM issue "Kind|Title" -> a line for the list; fixable = the guest can download it.
        public static string IssueLine(string issue, out bool fixable)
        {
            issue = issue ?? "";
            int bar = issue.IndexOf('|');
            string kind = bar < 0 ? "" : issue.Substring(0, bar);
            string title = bar < 0 ? issue : issue.Substring(bar + 1);
            if (title.Length == 0) title = "Unnamed mod";
            fixable = kind == "Missing" || kind == "Outdated";
            switch (kind)
            {
                case "Missing": return title + "  ·  not installed";
                case "Outdated": return title + "  ·  older version than the host's";
                case "Newer": return title + "  ·  newer than the host's (the host must update)";
                default: return title;
            }
        }

        // The list under the headline: up to max lines, then "and N more".
        public static string IssueList(string[] issues, int max)
        {
            if (issues == null || issues.Length == 0) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < issues.Length && i < max; i++) { bool f; if (i > 0) sb.Append('\n'); sb.Append(IssueLine(issues[i], out f)); }
            if (issues.Length > max) sb.Append("\n... and " + (issues.Length - max) + " more");
            return sb.ToString();
        }

        public static string DownloadLabel(int fixable) { return "DOWNLOAD " + fixable + (fixable == 1 ? " MOD" : " MODS"); }

        // What the session screen shows. phase/role are CoopApi strings ("Hosting", "Host"...).
        public static CoopStatusView Status(string phase, string role, int peers, string peerName, string error, string address, string lan, int port, string code = "")
        {
            var v = new CoopStatusView();
            bool host = role == "Host";
            string peer = string.IsNullOrEmpty(peerName) ? (host ? "Your guest" : "the host") : peerName;
            switch (phase)
            {
                case "Hosting":
                    v.Title = "HOSTING"; v.Busy = true; v.InSession = true; v.CanContinue = true;
                    v.Line = "Waiting for a guest to join.";
                    v.Detail = Invite(code, lan, port);
                    break;
                case "Connecting":
                    v.Title = "CONNECTING"; v.Busy = true;
                    v.Line = IsSteam(address) ? "Connecting to your friend through Steam..." : "Connecting to " + address + "...";
                    v.Detail = IsSteam(address) ? "This can take up to 40 seconds." : "This can take up to 20 seconds.";
                    break;
                case "Checking":
                    v.Title = "CONNECTED"; v.Busy = true; v.InSession = true;
                    v.Line = "Connected to " + peer + ". Waiting for the host's lobby.";
                    break;
                case "Lobby":
                    v.Title = "CONNECTED"; v.InSession = true; v.CanContinue = host;
                    v.Line = host ? peer + " joined your session." : "You're in " + peer + "'s session.";
                    v.Detail = host ? "Set up a match and start it: your guest follows you in." : "The host chooses the match. You join it when it starts.";
                    break;
                case "Loading": case "Deploying": case "Playing": case "Results": case "Returning":
                    v.Title = "IN MATCH"; v.InSession = true;
                    v.Line = host ? "Playing with " + peer + "." : "Playing in " + peer + "'s session.";
                    break;
                case "Closing":
                    v.Title = host ? "CLOSING" : "LEAVING"; v.Busy = true;
                    v.Line = host ? "Closing the session..." : "Leaving the session...";
                    break;
                default:   // Off
                    if (string.IsNullOrEmpty(error)) { v.Title = "NOT CONNECTED"; v.Line = "No co-op session is running."; }
                    else
                    {
                        string head, advice; Explain(error, port, out head, out advice);
                        v.Title = "NOT CONNECTED"; v.Failed = true; v.Line = head; v.Detail = advice;
                    }
                    break;
            }
            if (v.Detail == null) v.Detail = "";
            return v;
        }

        // COOP-02a: why the host's START can't launch now (null = it can). Brief section 4 default: the connected
        // guest must be ready for the initial launch; the guest never launches; no co-op launch without a guest.
        public static string LaunchBlock(string phase, string role, int peers, bool peerReady, string peerName)
        {
            if (string.IsNullOrEmpty(phase) || phase == "Off") return null;
            if (role != "Host") return "The host starts the match.";
            if (phase != "Lobby" && phase != "Hosting") return "The session is busy. Try again in a moment.";
            if (peers <= 0) return "Waiting for a guest to join. Close the session to play solo.";
            if (!peerReady) return "Waiting for " + (string.IsNullOrEmpty(peerName) ? "your guest" : peerName) + " to be ready.";
            return null;
        }

        // The lobby's subtitle, e.g. "Hosting · 2 players" (visual 12).
        public static string LobbySubtitle(string role, int peers, string peerName)
        {
            if (role == "Host") return "Hosting · " + (peers > 0 ? (1 + peers) + " players" : "waiting for a guest");
            return "In " + (string.IsNullOrEmpty(peerName) ? "the host" : peerName) + "'s session · 2 players";
        }

        // Quick Play only launches solo: never while a session is running (brief section 3).
        public static bool QuickPlayAllowed(string phase) { return string.IsNullOrEmpty(phase) || phase == "Off"; }
    }
}
