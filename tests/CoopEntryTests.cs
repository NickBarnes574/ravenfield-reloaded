// Tests for the co-op entry rules (CoopEntryModel.cs, Milestone 03 COOP-01b). Run: ./tests/run.sh
using System;
using RavenfieldController;

static class CoopEntryTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL CoopEntry " + what + ": want " + want + ", got " + got); }
    }

    public static int Run()
    {
        // ---------- address ----------
        Eq(null, CoopEntryModel.CheckHost("192.168.86.74"), "LAN address ok");
        Eq(null, CoopEntryModel.CheckHost(" 10.0.0.2 "), "spaces trimmed");
        Eq(true, CoopEntryModel.CheckHost("") != null, "empty refused");
        Eq(true, CoopEntryModel.CheckHost("192.168.86") != null, "three parts refused");
        Eq(true, CoopEntryModel.CheckHost("192.168.86.256") != null, "256 refused");
        Eq(true, CoopEntryModel.CheckHost("192.168..1") != null, "empty part refused");
        Eq(true, CoopEntryModel.CheckHost("desktop.local") != null, "host names refused (IP only)");
        Eq(true, CoopEntryModel.CheckHost("192.168.86.25:27515") != null, "port in the address field refused");
        Eq(true, CoopEntryModel.CheckHost("0.0.0.0") != null, "any-address refused");
        Eq(null, CoopEntryModel.CheckPort("27515"), "default port ok");
        Eq(true, CoopEntryModel.CheckPort("0") != null, "port 0 refused");
        Eq(true, CoopEntryModel.CheckPort("70000") != null, "port too big refused");
        Eq(true, CoopEntryModel.CheckPort("abc") != null, "port letters refused");
        Eq(null, CoopEntryModel.Check("192.168.1.20", "27515"), "check both ok");
        Eq("192.168.1.20:27515", CoopEntryModel.Combine(" 192.168.1.20", "27515 "), "combine");

        string h, p;
        CoopEntryModel.Split("192.168.86.25:27600", out h, out p);
        Eq("192.168.86.25", h, "split host"); Eq("27600", p, "split port");
        CoopEntryModel.Split("10.0.0.9", out h, out p);
        Eq("10.0.0.9", h, "split host without port"); Eq("27515", p, "missing port -> default");
        CoopEntryModel.Split("", out h, out p);
        Eq("", h, "split empty host"); Eq("27515", p, "split empty port");

        Eq("192.168.86.74", CoopEntryModel.FirstLan("192.168.86.74, 172.17.0.1"), "first LAN address");
        Eq("", CoopEntryModel.FirstLan("none found"), "no LAN address");
        Eq("", CoopEntryModel.FirstLan("unknown (boom)"), "LAN lookup failed");

        // ---------- failure reasons ----------
        string head, advice;
        CoopEntryModel.Explain("Host unreachable (timed out after 20 s)", 27515, out head, out advice);
        Eq("The host didn't answer.", head, "unreachable headline"); Eq(true, advice.Contains("27515"), "unreachable advice names the port");
        CoopEntryModel.Explain("Rejected: different RavenM build", 27515, out head, out advice);
        Eq("The host refused the connection.", head, "rejected headline"); Eq("different RavenM build", advice, "rejected keeps the host's reason");
        CoopEntryModel.Explain("Host closed the session: Game closed", 27515, out head, out advice);
        Eq("The host closed the session.", head, "host closed");
        CoopEntryModel.Explain("Host stopped answering", 27515, out head, out advice);
        Eq("Lost the connection to the host.", head, "silence");
        CoopEntryModel.Explain("Could not listen on port 27515 (in use?)", 27515, out head, out advice);
        Eq("Couldn't host a session.", head, "port in use");
        CoopEntryModel.Explain("Something new", 27515, out head, out advice);
        Eq("Something new", advice, "unknown error shown as is");

        // ---------- through Steam ----------
        string sa, sn;
        Eq(null, CoopEntryModel.Check("123456789", ""), "friend code needs no port");
        Eq("steam:123456789", CoopEntryModel.Combine(" 123456789 ", "27515"), "code -> steam address");
        Eq(false, CoopEntryModel.IsCode("0"), "zero is no code"); Eq(false, CoopEntryModel.IsCode("99999999999"), "too long is no code"); Eq(false, CoopEntryModel.IsCode("10.0.0.2"), "IP is no code"); Eq(false, CoopEntryModel.IsCode(""), "empty is no code");
        CoopEntryModel.Split("steam:123456789", out sa, out sn); Eq("123456789", sa, "last steam host shown as its code"); Eq("27515", sn, "port keeps its default");
        Eq(true, CoopEntryModel.Friend("steam:5|Nick|x", out sa, out sn), "friend entry"); Eq("steam:5", sa, "friend address"); Eq("Nick|x", sn, "friend name may hold a bar");
        Eq(false, CoopEntryModel.Friend("10.0.0.2:1|Bob", out sa, out sn), "only steam entries"); Eq(false, CoopEntryModel.Friend("", out sa, out sn), "empty entry");
        Eq("Nobody is hosting yet", CoopEntryModel.FriendsLine(new string[0]), "no friends"); Eq("Nick is hosting", CoopEntryModel.FriendsLine(new[] { "Nick" }), "one friend"); Eq("2 friends are hosting", CoopEntryModel.FriendsLine(new[] { "a", "b" }), "two friends");
        Eq(true, CoopEntryModel.Status("Hosting", "Host", 0, "", "", "", "192.168.86.74", 27515, "123456789").Detail.Contains("123456789"), "host sees the code");
        Eq(false, CoopEntryModel.Status("Connecting", "Guest", 0, "", "", "steam:123456789", "", 27515).Line.Contains("steam:"), "no raw steam address on screen");

        // ---------- status per phase ----------
        var v = CoopEntryModel.Status("Hosting", "Host", 0, "", "", "", "192.168.86.74", 27515);
        Eq("HOSTING", v.Title, "hosting title"); Eq(true, v.Busy, "hosting waits"); Eq(true, v.InSession, "hosting is a session");
        Eq(true, v.Detail.Contains("192.168.86.74") && v.Detail.Contains("27515"), "hosting shows address + port");
        v = CoopEntryModel.Status("Hosting", "Host", 0, "", "", "", "", 27515);
        Eq(true, v.Detail.StartsWith("No network address"), "hosting without LAN address");
        v = CoopEntryModel.Status("Connecting", "Guest", 0, "", "", "192.168.86.74:27515", "", 27515);
        Eq("CONNECTING", v.Title, "connecting title"); Eq(false, v.InSession, "connecting is not yet a session"); Eq(true, v.Line.Contains("192.168.86.74:27515"), "connecting names the address");
        v = CoopEntryModel.Status("Checking", "Guest", 1, "Jake", "", "", "", 27515);
        Eq(true, v.Line.Contains("Jake"), "checking names the host");
        v = CoopEntryModel.Status("Lobby", "Host", 1, "twolf", "", "", "", 27515);
        Eq(true, v.CanContinue, "host lobby can continue"); Eq(true, v.Line.StartsWith("twolf"), "host lobby names the guest");
        v = CoopEntryModel.Status("Lobby", "Guest", 1, "Jake", "", "", "", 27515);
        Eq(false, v.CanContinue, "guest lobby can't set up"); Eq(true, v.Line.Contains("Jake's session"), "guest lobby names the host");
        v = CoopEntryModel.Status("Playing", "Guest", 1, "Jake", "", "", "", 27515);
        Eq("IN MATCH", v.Title, "in match");
        v = CoopEntryModel.Status("Off", "None", 0, "", "Host unreachable (5003)", "", "", 27515);
        Eq(true, v.Failed, "off with error = failed"); Eq("The host didn't answer.", v.Line, "failed line explains");
        v = CoopEntryModel.Status("Off", "None", 0, "", "", "", "", 27515);
        Eq(false, v.Failed, "clean off is not a failure"); Eq(false, v.InSession, "off is no session");
        v = CoopEntryModel.Status("Closing", "Host", 0, "", "", "", "", 27515);
        Eq("CLOSING", v.Title, "host closing");

        // ---------- content (COOP-02b) ----------
        var reason = "Content differs from the host: 2 not installed (Tank pack, Map X)";
        Eq(true, CoopEntryModel.IsContent(reason), "content reason recognized");
        CoopEntryModel.Explain(reason, 27515, out head, out advice);
        Eq("Your mods don't match the host's.", head, "content headline");
        bool fx;
        Eq("Tank pack  ·  not installed", CoopEntryModel.IssueLine("Missing|Tank pack", out fx), "missing line"); Eq(true, fx, "missing is fixable");
        CoopEntryModel.IssueLine("Outdated|Map X", out fx); Eq(true, fx, "older is fixable");
        Eq(true, CoopEntryModel.IssueLine("Newer|Guns", out fx).Contains("host must update"), "newer line"); Eq(false, fx, "newer is not fixable");
        Eq("Unnamed mod  ·  not installed", CoopEntryModel.IssueLine("Missing|", out fx), "untitled mod");
        Eq("", CoopEntryModel.IssueList(new string[0], 6), "empty list");
        var many = new[] { "Missing|a", "Missing|b", "Missing|c" };
        Eq("a  ·  not installed\nb  ·  not installed\n... and 1 more", CoopEntryModel.IssueList(many, 2), "list cut with count");
        Eq("DOWNLOAD 1 MOD", CoopEntryModel.DownloadLabel(1), "singular"); Eq("DOWNLOAD 3 MODS", CoopEntryModel.DownloadLabel(3), "plural");

        // ---------- launch rules (COOP-02a) ----------
        Eq(null, CoopEntryModel.LaunchBlock("Off", "None", 0, false, ""), "solo launches");
        Eq(null, CoopEntryModel.LaunchBlock(null, null, 0, false, ""), "no RavenM launches");
        Eq("The host starts the match.", CoopEntryModel.LaunchBlock("Lobby", "Guest", 1, true, "Jake"), "guest never launches");
        Eq(true, CoopEntryModel.LaunchBlock("Hosting", "Host", 0, false, "").StartsWith("Waiting for a guest"), "host alone can't launch co-op");
        Eq("Waiting for twolf to be ready.", CoopEntryModel.LaunchBlock("Lobby", "Host", 1, false, "twolf"), "unready guest blocks");
        Eq(null, CoopEntryModel.LaunchBlock("Lobby", "Host", 1, true, "twolf"), "ready guest launches");
        Eq(true, CoopEntryModel.LaunchBlock("Loading", "Host", 1, true, "twolf") != null, "no second launch while loading");
        Eq("Hosting · 2 players", CoopEntryModel.LobbySubtitle("Host", 1, "twolf"), "host subtitle");
        Eq("Hosting · waiting for a guest", CoopEntryModel.LobbySubtitle("Host", 0, ""), "host alone subtitle");
        Eq("In Jake's session · 2 players", CoopEntryModel.LobbySubtitle("Guest", 1, "Jake"), "guest subtitle");

        Eq(true, CoopEntryModel.QuickPlayAllowed("Off"), "quick play when off");
        Eq(true, CoopEntryModel.QuickPlayAllowed(null), "quick play without RavenM");
        Eq(false, CoopEntryModel.QuickPlayAllowed("Lobby"), "no quick play in a session");
        Eq(false, CoopEntryModel.QuickPlayAllowed("Hosting"), "no quick play while hosting");

        Console.WriteLine("CoopEntry: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
