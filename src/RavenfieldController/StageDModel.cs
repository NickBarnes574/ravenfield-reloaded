// UX-03d pure presentation rules (no Unity): army cards, the mutator manager, the co-op lobby texts and the Play
// page's Quick Play row. Screens feed real game facts in; tests/StageDTests.cs pins the wording and the edge cases.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // ---------- Armies & Mutators overview (visual 07, spec 6) ----------
    public class ArmyFactsInput
    {
        public string Skin;              // TeamInfo.skin.name, null = the default skin
        public int Weapons, WeaponsFromMods;
        public int Vehicles, SlotsFilled, SlotsTotal;
        public string TeamFile;          // TeamConfigPanel.loadedConfigs[t], null/"" = none loaded
        public bool TeamFileChanged;     // InstantActionConfigMenu.isTeamDirty[t]
    }

    public static class ArmyCard
    {
        public const string Action = "Customize army";

        static KeyValuePair<string, string> F(string k, string v) => new KeyValuePair<string, string>(k, v);

        // The card's heading under the team name: the team file it came from, else the game's own default.
        public static string Heading(ArmyFactsInput a)
        {
            if (a == null || string.IsNullOrEmpty(a.TeamFile)) return a != null && a.TeamFileChanged ? "Custom army" : "Default army";
            return a.TeamFile + (a.TeamFileChanged ? " (changed)" : "");
        }

        public static List<KeyValuePair<string, string>> Rows(ArmyFactsInput a)
        {
            var r = new List<KeyValuePair<string, string>>();
            if (a == null) return r;
            // UX-03e (Nick): plain counts; the row label already says what is counted. Empty slots only when some are.
            int empty = a.SlotsTotal - a.SlotsFilled;
            r.Add(F("Soldiers", string.IsNullOrEmpty(a.Skin) ? "Default" : a.Skin));
            r.Add(F("Weapons", a.Weapons == 0 ? "None" : a.Weapons + (a.WeaponsFromMods > 0 ? " · " + a.WeaponsFromMods + " from mods" : "")));
            r.Add(F("Vehicles", a.Vehicles == 0 ? "None" : a.Vehicles + (a.SlotsTotal > 0 && empty > 0 ? " · " + empty + (empty == 1 ? " empty slot" : " empty slots") : "")));
            return r;
        }

        // Mutators bar: "6 enabled of 37" (count of all active, never only the shown ones).
        public static string MutatorLine(int enabled, int total)
        {
            if (total <= 0) return "No mutators installed";
            return (enabled == 0 ? "None enabled" : enabled + " enabled") + " of " + total + " · Modify gameplay rules";
        }

        public static string PresetName(string label)
        {
            if (string.IsNullOrEmpty(label) || label == "DEFAULT") return "Vanilla";
            return label;
        }
    }

    // ---------- mutator manager (visual 08, spec 6) ----------
    public enum MutEmpty { None, Missing, NoneEnabled, AllEnabled, NoMatch }

    public static class MutatorView
    {
        public static readonly string[] Pills = { "All", "Enabled", "Disabled" };

        // The pills own MutFilter.State ("" / "on" / "off"); the stored filter key is unchanged.
        public static int PillOf(string state) => state == "on" ? 1 : state == "off" ? 2 : 0;
        public static string StateOf(int pill) => pill == 1 ? "on" : pill == 2 ? "off" : "";

        public static string Subtitle(int enabled) => "Configure gameplay modifications · " + (enabled == 0 ? "none enabled" : enabled + " enabled");

        // "12 of 37 shown" when a search, pill or filter hides some; else "37 mutators".
        public static string CountLine(int shown, int total) => shown == total ? total + (total == 1 ? " mutator" : " mutators") : shown + " of " + total + " shown";

        // Spec 6: a toggle in a filtered view can hide the focused row; focus the nearest remaining one (-1 = none).
        public static int NextFocus(int oldIndex, int newCount)
        {
            if (newCount <= 0) return -1;
            if (oldIndex < 0) return 0;
            return Math.Min(oldIndex, newCount - 1);
        }

        public static MutEmpty Empty(int total, int shown, int pill, bool searching, int otherFilters)
        {
            if (total <= 0) return MutEmpty.Missing;
            if (shown > 0) return MutEmpty.None;
            if (!searching && otherFilters == 0 && pill == 1) return MutEmpty.NoneEnabled;
            if (!searching && otherFilters == 0 && pill == 2) return MutEmpty.AllEnabled;
            return MutEmpty.NoMatch;
        }

        public static string EmptyTitle(MutEmpty e) => e == MutEmpty.Missing ? "No mutators installed" : e == MutEmpty.NoneEnabled ? "No mutators enabled"
            : e == MutEmpty.AllEnabled ? "Every mutator is enabled" : e == MutEmpty.NoMatch ? "Nothing matches" : "";
        public static string EmptyBody(MutEmpty e) => e == MutEmpty.Missing ? "Mutators come with the game and with Workshop mods."
            : e == MutEmpty.NoneEnabled ? "Turn one on from All." : e == MutEmpty.AllEnabled ? "Nothing is disabled right now."
            : e == MutEmpty.NoMatch ? "Clear the search or the filters to see more." : "";

        public static string Source(bool official, string mod) => official ? "Official" : string.IsNullOrEmpty(mod) ? "From a mod" : "From " + mod;
        public static string StatusText(bool on) => on ? "Enabled" : "Disabled";
        public static string Description(string d) => string.IsNullOrEmpty(d) || d.Trim().Length == 0 ? "No description." : d.Trim();
        public static string SettingsNote(bool has, bool on)
        {
            if (!has) return "This mutator has no settings.";
            return on ? "Settings are saved with game configuration presets." : "Configure turns it on first.";
        }
    }

    // ---------- co-op lobby (visuals 11 / 12, spec 7) ----------
    public class LobbyFacts
    {
        public bool Host;
        public int Peers;
        public string Me, Other;
        public int Rtt = -1;
        public bool MyReady, PeerReady;
        public string Block;            // CoopEntryModel.LaunchBlock (null = the host may start)
        public string Lan; public int Port;
        public string Code;             // the host's Steam friend code ("" = local network only)
        public bool HostEditing;
        public string GuardNote;        // CoopReadyGuard.Note ("" = none)
    }

    public class LobbyRow
    {
        public string Name = "", Role = "", State = "";
        public bool Ok;                 // state shown as confirmed (ready / owner)
        public bool Open;               // the empty guest slot
    }

    public static class LobbyModel
    {
        public const string Ownership = "Only the host can change shared match rules. Your local Settings remain yours.";

        static string Or(string a, string b) => string.IsNullOrEmpty(a) ? b : a;

        public static string Subtitle(LobbyFacts f) => (f.Host ? "Hosting" : "In " + Or(f.Other, "the host") + "'s session") + " · " + (f.Host ? "Host view" : "Guest view");

        public static LobbyRow HostRow(LobbyFacts f) => new LobbyRow
        {
            Name = f.Host ? Or(f.Me, "You") : Or(f.Other, "Host"),
            Role = f.Host ? "Host · you" : "Host",
            State = "Session owner", Ok = true,
        };

        public static LobbyRow GuestRow(LobbyFacts f)
        {
            if (f.Host && f.Peers <= 0)
                return new LobbyRow { Name = "Open slot", Open = true, Role = !string.IsNullOrEmpty(f.Code) ? "Steam friend code " + f.Code + (string.IsNullOrEmpty(f.Lan) ? "" : "  ·  same network: " + f.Lan + "  port " + f.Port) : string.IsNullOrEmpty(f.Lan) ? "No network address found" : "Your guest joins with " + f.Lan + "  port " + f.Port };
            bool ready = f.Host ? f.PeerReady : f.MyReady;
            return new LobbyRow { Name = f.Host ? Or(f.Other, "Guest") : Or(f.Me, "You"), Role = f.Host ? "Guest" : "Guest · you", State = ready ? "Ready" : "Not ready", Ok = ready };
        }

        // Connection line (Success when connected, neutral while waiting).
        public static string Connection(LobbyFacts f, out bool ok)
        {
            ok = !(f.Host && f.Peers <= 0);
            if (!ok) return "Waiting for a guest to join";
            return f.Rtt >= 0 ? "Connected · ping " + f.Rtt + " ms" : "Connected";
        }

        // The status line above the footer: the truthful blocker or what happens next.
        public static string Status(LobbyFacts f, out bool attention)
        {
            attention = false;
            if (f.Host)
            {
                if (f.Block != null) { attention = true; return f.Block; }
                return "Everyone is ready. Start the match when you are.";
            }
            if (f.HostEditing) { attention = true; return "The host is changing the match."; }
            if (!string.IsNullOrEmpty(f.GuardNote)) { attention = true; return f.GuardNote; }
            return f.MyReady ? "You're ready. The host starts the match." : "Mark yourself ready to continue.";
        }

        public static string PrimaryLabel(LobbyFacts f) => f.Host ? "START MATCH" : f.MyReady ? "NOT READY" : "READY UP";
        public static bool PrimaryEnabled(LobbyFacts f) => !f.Host || f.Block == null;
        // UX-03e: the footer names the primary only when pressing it does that; a blocked START is explained by the status line.
        public static string StartPrompt(LobbyFacts f) => !PrimaryEnabled(f) ? null : f.Host ? "Start match" : f.MyReady ? "Not ready" : "Ready up";
        public static string SetupValue(LobbyFacts f) => f.Host ? "Edit" : "Host only";
        public static string LeaveLabel(LobbyFacts f) => f.Host ? "Close session..." : "Leave session...";
    }

    // ---------- Play landing (visual 01, spec 2) ----------
    public static class PlayModel
    {
        public const string QuickTitle = "QUICK PLAY", QuickNote = "Your last match, same armies and settings";

        // Value on the right ("Archipelago / Battle") or, when it can't run, the honest reason (enabled = false).
        public static string QuickPlay(bool hasLast, string mapName, bool mapInstalled, string mode, bool coopActive, out bool enabled)
        {
            enabled = false;
            if (coopActive) return "Leave the co-op session to use Quick Play";
            if (!hasLast) return "Play a match first: Quick Play repeats your last solo match";
            if (!mapInstalled) return (string.IsNullOrEmpty(mapName) ? "The last map" : mapName) + " isn't installed: open Instant Action";
            enabled = true;
            return mapName + (string.IsNullOrEmpty(mode) ? "" : " / " + mode);
        }

        // The strip's line: what will be played. night = null when the match leaves it to the map.
        public static string QuickLine(string mapName, string mode, bool? night, string time = null)
            => mapName + (string.IsNullOrEmpty(mode) ? "" : "  ·  " + mode) + (night.HasValue ? "  ·  " + (time ?? (night.Value ? "Night" : "Day")) : "");

        // The stored result only counts for the match Quick Play would repeat (same map, same mode); the map's own mode has no
        // name in the settings, so there only the map has to match.
        public static bool ResultFits(string map, string mode, string lastMap, string lastMode)
            => !string.IsNullOrEmpty(map) && string.Equals(map, lastMap, System.StringComparison.OrdinalIgnoreCase)
               && (string.IsNullOrEmpty(lastMode) || string.IsNullOrEmpty(mode) || string.Equals(mode, lastMode, System.StringComparison.OrdinalIgnoreCase));
    }
}
