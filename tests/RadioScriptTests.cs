using System;
using System.Collections.Generic;
using RavenfieldController;

static class RadioScriptTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL RadioScript " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static int First(int n) { return 0; }

    public static int Run()
    {
        Eq(RadioRole.Control, RadioScript.RoleOf("p advisor tense", ""), "advisor tense");
        Eq(RadioRole.Overwatch, RadioScript.RoleOf("p eyes nvg", "EYES"), "eyes nvg");
        Eq(RadioRole.Pilot, RadioScript.RoleOf("p grunt", "PILOT"), "pilot by name");
        Eq(RadioRole.SquadRed, RadioScript.RoleOf("p gruntred grin", "RAVEN-2"), "red grunt");
        Eq(RadioRole.None, RadioScript.RoleOf("p runtime blue", ""), "custom skin keeps game portrait");
        Eq(RadioRole.None, RadioScript.RoleOf(null, null), "null");
        Eq("MISFIT-3", RadioScript.NameOf(RadioRole.Overwatch, "EYES", "VIPER"), "eyes renamed");
        Eq(null, RadioScript.NameOf(RadioRole.SquadBlue, "VIPER-2", "VIPER"), "squad keeps actor name");
        Eq("VIPER", RadioScript.NameOf(RadioRole.SquadBlue, "TALON", "VIPER"), "talon fallback -> callsign");
        Eq(null, RadioScript.NameOf(RadioRole.SquadBlue, "TALON", ""), "no callsign keeps game");
        Eq("portraits.pilot.jpg", RadioScript.Portrait(RadioRole.Pilot), "pilot portrait");
        Eq(null, RadioScript.Portrait(RadioRole.None), "no portrait");

        Eq("RECONNAISSANCE", RadioScript.RoleLabel(RadioRole.Overwatch), "role label");
        Eq("", RadioScript.RoleLabel(RadioRole.None), "role none");
        Eq("RED DOG", RadioScript.Clean("  red   dog!! "), "clean");
        Eq("ABCDEFGHIJKL", RadioScript.Clean("abcdefghijklmnop"), "clean max");
        Eq("", RadioScript.Clean(null), "clean null");
        Eq("Red Dog-2", RadioScript.Spoken("RED DOG-2"), "spoken");
        Eq("<team=teamf>", RadioScript.Spoken(""), "spoken default = game tag");
        Eq("Red-1", RadioScript.Addressed("RED"), "addressed");
        Eq("<team=teamf>", RadioScript.Addressed(""), "addressed default");
        Eq("VIPER-3", RadioScript.ActorName("VIPER", 2), "actor name");

        Eq("Viper-1, Badger-6. You are cleared to proceed.", RadioScript.Rewrite("<team=teamf>, the mission is go.", "VIPER", First), "start");
        Eq("<team=teamf>, Badger-6. You are cleared to proceed.", RadioScript.Rewrite("<team=teamf>, the mission is go.", "", First), "start default");
        Eq("Harbor Tower is clear.", RadioScript.Rewrite("Harbor Tower is clear!", "VIPER", First), "place capture");
        Eq("Man down! VIPER-1 is down!", RadioScript.Rewrite("Man down, man down! We lost VIPER-1!", "VIPER", First), "player");
        Eq("Viper-1, Badger-6. Come in.\nViper-1, respond.", RadioScript.Rewrite("TALON? Come in TALON...\nTAAAALOOOOOOOOOON!", "VIPER", First), "talon wipe");
        Eq("Copy. Move to LZ Beach.\nDustoff is inbound.", RadioScript.Rewrite("Get to the landing zone at Beach.\nWe have a helicopter inbound.", "VIPER", First), "lz newline");
        Eq("Some mod line.", RadioScript.Rewrite("Some mod line.", "VIPER", First), "unknown untouched");
        Eq("Clear here.", RadioScript.Rewrite("Clear!", "VIPER", n => 99), "pick clamped (last line)");
        Eq(false, RadioScript.Known("All clear!"), "not a prefix match");

        // Every game line has at least one line of ours, and none of ours is itself a game line (no double rewrite).
        for (int i = 0; i + 1 < RadioScript.Script.Length; i += 2)
        {
            Eq(true, RadioScript.Script[i + 1].Length > 0, "pool " + RadioScript.Script[i][0]);
            foreach (var l in RadioScript.Script[i + 1]) Eq(false, RadioScript.Known(l.Replace("{cs}", "Viper").Replace("{0}", "X").Replace("{1}", "Y")), "ours is not a game line: " + l);
        }
        Eq("You are Viper-1  ·  3 squad members  ·  Ready", BriefingModel.CallsignLine("VIPER", 3, 0), "callsign line");
        Eq("You are Talon-1  ·  You insert alone", BriefingModel.CallsignLine("TALON", 0, 0), "callsign alone");
        Eq("3 squad members  ·  Ready", BriefingModel.SquadSummary(3, 0), "squad summary");
        Eq("You insert alone", BriefingModel.SquadSummary(0, 0), "squad alone");
        // COOP-04c co-op callsigns: each player's squad under their own callsign, never a duplicate name.
        Eq("BLUE-2", RadioScript.GuestAiName("RED", "BLUE", 3, 0), "guest AI 1 = BLUE-2");
        Eq("BLUE-3", RadioScript.GuestAiName("RED", "BLUE", 3, 1), "guest AI 2 = BLUE-3");
        Eq("BLUE-1", RadioScript.GuestSelfName("RED", "BLUE"), "guest self = BLUE-1");
        Eq("RED-5", RadioScript.GuestAiName("RED", "", 3, 0), "guest without callsign: host numbering continues after guest (RED-4)");
        Eq("RED-5", RadioScript.GuestAiName("RED", "RED", 3, 0), "same callsign: host numbering continues");
        Eq(null, RadioScript.GuestSelfName("RED", "RED"), "same callsign: guest keeps its name");
        Eq(null, RadioScript.GuestSelfName("RED", ""), "no callsign: guest keeps its name");
        // Co-op radioman relays (Nick 11 Dec).
        Eq(true, RadioScript.IsRelay("#relay|AreaClear|RED-2"), "relay marker detected");
        Eq(false, RadioScript.IsRelay("Area clear."), "normal line is not a relay");
        Eq("Red-2, Blue-2. Misfit-3 spotted enemy activity in our AO.", RadioScript.Relay("#relay|SpottedDefenders|RED-2", "BLUE-2", n => 0), "Nick's example");
        Eq("Blue-1, Red-2. We're in contact, taking fire!", RadioScript.Relay("#relay|TakingFire|BLUE-1", "RED-2", n => 0), "to a player without AI");
        Eq("Red-2, Blue-2. Be advised, we've got enemy activity in our AO.", RadioScript.Relay("#relay|NewThing|RED-2", "BLUE-2", n => 0), "unknown routine: generic");
        Eq("All stations, Blue-2. Our area is clear. Moving on.", RadioScript.Relay("#relay|AreaClear|", "BLUE-2", n => 0), "no listener name");
        Eq(null, RadioScript.Relay("hello", "BLUE-2", n => 0), "not a relay: null");
        foreach (var kv in RadioScript.RelayLines) { Eq(true, kv.Value.Length >= 5, "relay variety: " + kv.Key); foreach (var l in kv.Value) Eq(true, l.Length > 0 && l.Length < 80, "relay line short: " + kv.Key); }
        Eq("Blue-2, this is Red-2. Be advised, enemy patrol inbound on us.", RadioScript.Relay("#relay|IncomingPatrol|BLUE-2", "RED-2", n => 1), "second opener + second line");
        Eq("Copy, Blue-2.", RadioScript.Ack("#ack|BLUE-2", n => 0), "ack");
        Eq("Roger, Blue-2. We'll keep watch.", RadioScript.Ack("#ack|BLUE-2", n => 2), "ack variant");
        Eq("Copy.", RadioScript.Ack("#ack|", n => 0), "ack without a name");
        Eq(null, RadioScript.Ack("Copy.", n => 0), "not an ack: null");
        foreach (var l in RadioScript.AckLines) Eq(true, l.Contains("{from}"), "ack names the caller");

        Console.WriteLine("RadioScript: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
