// UX-03d presentation rules (StageDModel.cs): army cards, mutator manager, co-op lobby, Quick Play row. Run: ./tests/run.sh
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class StageDTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL StageD " + what + ": want " + want + ", got " + got); }
    }
    static string J(List<KeyValuePair<string, string>> r) => string.Join("|", r.Select(kv => kv.Key + "=" + kv.Value).ToArray());

    public static int Run()
    {
        // ---------- army cards ----------
        var a = new ArmyFactsInput { Skin = null, Weapons = 24, WeaponsFromMods = 3, Vehicles = 8, SlotsFilled = 6, SlotsTotal = 11 };
        Eq("Soldiers=Default|Weapons=24 · 3 from mods|Vehicles=8 · 5 empty slots", J(ArmyCard.Rows(a)), "army rows");
        var full = new ArmyFactsInput { Weapons = 148, WeaponsFromMods = 114, Vehicles = 14, SlotsFilled = 14, SlotsTotal = 14 };
        Eq("Soldiers=Default|Weapons=148 · 114 from mods|Vehicles=14", J(ArmyCard.Rows(full)), "army rows, all slots filled: no slot wording");
        Eq("Default army", ArmyCard.Heading(a), "no team file");
        a.TeamFileChanged = true;
        Eq("Custom army", ArmyCard.Heading(a), "edited without a file");
        a.TeamFile = "Marines"; a.TeamFileChanged = false;
        Eq("Marines", ArmyCard.Heading(a), "team file");
        a.TeamFileChanged = true;
        Eq("Marines (changed)", ArmyCard.Heading(a), "team file changed");
        var z = new ArmyFactsInput { Skin = "Desert", Weapons = 0, Vehicles = 0, SlotsTotal = 11 };
        Eq("Soldiers=Desert|Weapons=None|Vehicles=None", J(ArmyCard.Rows(z)), "empty army honest");
        Eq(0, ArmyCard.Rows(null).Count, "null safe");
        Eq("6 enabled of 37 · Modify gameplay rules", ArmyCard.MutatorLine(6, 37), "mutator line");
        Eq("None enabled of 37 · Modify gameplay rules", ArmyCard.MutatorLine(0, 37), "mutator line none");
        Eq("No mutators installed", ArmyCard.MutatorLine(0, 0), "no mutators");
        Eq("Vanilla", ArmyCard.PresetName("DEFAULT"), "default preset");
        Eq("Modern Warfare", ArmyCard.PresetName("Modern Warfare"), "named preset");

        // ---------- mutator manager ----------
        for (int p = 0; p < 3; p++) Eq(p, MutatorView.PillOf(MutatorView.StateOf(p)), "pill round trip " + p);
        Eq("", MutatorView.StateOf(0), "All = no state filter");
        Eq(1, MutatorView.PillOf("on"), "stored on -> Enabled pill");
        Eq("37 mutators", MutatorView.CountLine(37, 37), "count all");
        Eq("1 mutator", MutatorView.CountLine(1, 1), "count one");
        Eq("4 of 37 shown", MutatorView.CountLine(4, 37), "count filtered");
        Eq("Configure gameplay modifications · 3 enabled", MutatorView.Subtitle(3), "subtitle");
        Eq("Configure gameplay modifications · none enabled", MutatorView.Subtitle(0), "subtitle none");
        Eq(2, MutatorView.NextFocus(2, 5), "focus stays");
        Eq(3, MutatorView.NextFocus(4, 4), "last row hidden -> new last");
        Eq(-1, MutatorView.NextFocus(0, 0), "empty -> recovery");
        Eq(0, MutatorView.NextFocus(-1, 3), "no focus -> first");
        Eq(MutEmpty.Missing, MutatorView.Empty(0, 0, 0, false, 0), "missing content");
        Eq(MutEmpty.None, MutatorView.Empty(10, 3, 1, false, 0), "rows shown");
        Eq(MutEmpty.NoneEnabled, MutatorView.Empty(10, 0, 1, false, 0), "enabled pill empty");
        Eq(MutEmpty.AllEnabled, MutatorView.Empty(10, 0, 2, false, 0), "disabled pill empty");
        Eq(MutEmpty.NoMatch, MutatorView.Empty(10, 0, 1, true, 0), "search empty");
        Eq(MutEmpty.NoMatch, MutatorView.Empty(10, 0, 0, false, 1), "filter empty");
        Eq("Nothing matches", MutatorView.EmptyTitle(MutEmpty.NoMatch), "no match title");
        Eq("Official", MutatorView.Source(true, "x"), "official source");
        Eq("From Zombies", MutatorView.Source(false, "Zombies"), "mod source");
        Eq("From a mod", MutatorView.Source(false, ""), "unknown mod");
        Eq("No description.", MutatorView.Description("  "), "blank description");
        Eq("This mutator has no settings.", MutatorView.SettingsNote(false, true), "no settings");
        Eq("Configure turns it on first.", MutatorView.SettingsNote(true, false), "configure enables");

        // ---------- lobby ----------
        var h = new LobbyFacts { Host = true, Peers = 0, Me = "Nick", Lan = "192.168.86.20", Port = 7777, Block = "Waiting for a guest to join. Close the session to play solo." };
        bool ok, att;
        Eq("Nick", LobbyModel.HostRow(h).Name, "host row name");
        Eq("Session owner", LobbyModel.HostRow(h).State, "host owner");
        var g0 = LobbyModel.GuestRow(h);
        Eq(true, g0.Open, "open slot");
        Eq("Your guest joins with 192.168.86.20  port 7777", g0.Role, "open slot address");
        h.Code = "123456789";
        Eq("Steam friend code 123456789  ·  same network: 192.168.86.20  port 7777", LobbyModel.GuestRow(h).Role, "open slot steam code");
        Eq("Waiting for a guest to join", LobbyModel.Connection(h, out ok), "waiting connection");
        Eq(false, ok, "waiting not ok");
        Eq(h.Block, LobbyModel.Status(h, out att), "host blocker shown verbatim");
        Eq(true, att, "blocker is attention");
        Eq(false, LobbyModel.PrimaryEnabled(h), "start blocked");
        Eq("START MATCH", LobbyModel.PrimaryLabel(h), "host primary");
        Eq(null, LobbyModel.StartPrompt(h), "blocked START: no footer prompt");
        h.Peers = 1; h.Other = "Friend"; h.Rtt = 34; h.PeerReady = false; h.Block = "Waiting for Friend to be ready.";
        Eq("Friend|Guest|Not ready|False", string.Join("|", new[] { LobbyModel.GuestRow(h).Name, LobbyModel.GuestRow(h).Role, LobbyModel.GuestRow(h).State, LobbyModel.GuestRow(h).Ok.ToString() }), "host sees guest not ready");
        Eq("Connected · ping 34 ms", LobbyModel.Connection(h, out ok), "ping");
        h.PeerReady = true; h.Block = null;
        Eq(true, LobbyModel.PrimaryEnabled(h), "start allowed");
        Eq("Start match", LobbyModel.StartPrompt(h), "START prompt once allowed");
        Eq("Everyone is ready. Start the match when you are.", LobbyModel.Status(h, out att), "ready status");
        Eq(false, att, "ready not attention");
        Eq("Edit", LobbyModel.SetupValue(h), "host edits setup");
        Eq("Close session...", LobbyModel.LeaveLabel(h), "host leave label");
        var g = new LobbyFacts { Host = false, Peers = 1, Me = "Pal", Other = "Nick", MyReady = false, Block = "The host starts the match." };
        Eq("Nick", LobbyModel.HostRow(g).Name, "guest sees host name");
        Eq("Pal|Guest · you|Not ready", LobbyModel.GuestRow(g).Name + "|" + LobbyModel.GuestRow(g).Role + "|" + LobbyModel.GuestRow(g).State, "guest row");
        Eq("READY UP", LobbyModel.PrimaryLabel(g), "guest primary");
        Eq("Ready up", LobbyModel.StartPrompt(g), "guest prompt follows the button");
        Eq(true, LobbyModel.PrimaryEnabled(g), "guest may always toggle ready");
        Eq("Host only", LobbyModel.SetupValue(g), "guest read only");
        Eq("Mark yourself ready to continue.", LobbyModel.Status(g, out att), "guest prompt");
        g.MyReady = true;
        Eq("NOT READY", LobbyModel.PrimaryLabel(g), "guest unready");
        Eq("You're ready. The host starts the match.", LobbyModel.Status(g, out att), "guest ready status");
        g.HostEditing = true;
        Eq("The host is changing the match.", LobbyModel.Status(g, out att), "host editing");
        Eq(true, att, "editing attention");
        g.HostEditing = false; g.GuardNote = "The host changed the match. Ready again when you are.";
        Eq(g.GuardNote, LobbyModel.Status(g, out att), "guard note");
        Eq("In Nick's session · Guest view", LobbyModel.Subtitle(g), "guest subtitle");
        Eq("Hosting · Host view", LobbyModel.Subtitle(h), "host subtitle");

        // ---------- Quick Play row ----------
        bool en;
        Eq("Archipelago / Battle", PlayModel.QuickPlay(true, "Archipelago", true, "Battle", false, out en), "quick play value");
        Eq(true, en, "quick play enabled");
        Eq("Leave the co-op session to use Quick Play", PlayModel.QuickPlay(true, "Archipelago", true, "Battle", true, out en), "co-op blocks");
        Eq(false, en, "co-op disabled");
        Eq("Play a match first: Quick Play repeats your last solo match", PlayModel.QuickPlay(false, null, false, null, false, out en), "no last match");
        Eq("Canyon isn't installed: open Instant Action", PlayModel.QuickPlay(true, "Canyon", false, "Battle", false, out en), "missing map honest");
        Eq(false, en, "missing map disabled");
        Eq("Citadel  ·  Spec Ops  ·  Night", PlayModel.QuickLine("Citadel", "Spec Ops", true), "quick play line");
        Eq("Citadel", PlayModel.QuickLine("Citadel", null, null), "quick play line, map only");
        Eq(true, PlayModel.ResultFits("citadel", "Spec Ops", "Citadel", "Spec Ops"), "result of the same match");
        Eq(false, PlayModel.ResultFits("citadel", "Battle", "citadel", "Spec Ops"), "result of another mode");
        Eq(false, PlayModel.ResultFits("island", "Spec Ops", "citadel", "Spec Ops"), "result of another map");
        Eq(true, PlayModel.ResultFits("citadel", "Custom", "citadel", null), "the map's own mode has no name in the settings");
        Eq(false, PlayModel.ResultFits(null, null, null, null), "no result");

        Console.WriteLine("StageD: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
