// UX-03d pure presentation rules (no Unity): army cards, the mutator manager, the co-op lobby texts and the Play
// page's Quick Play row. Screens feed real game facts in; tests/StageDTests.cs pins the wording and the edge cases.
using System;
using System.Collections.Generic;
using System.Linq;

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

    // ---------- mutators on one screen (menu rebuild step 5) ----------
    public static class MutatorView
    {
        public const int SearchFrom = 8;      // more mutators than fit on the screen: a search field

        public static string Subtitle(int on) { return on == 0 ? "None on" : on + " on, for every mission until you turn " + (on == 1 ? "it" : "them") + " off"; }
        // Those that were on when the screen opened come first, then the game's order.
        public static List<MutRow> List(IEnumerable<MutRow> rows, string search) { return rows.Where(r => FindText.Hit(search, r.Name, r.Desc, r.Mod)).OrderBy(r => r.First ? 0 : 1).ThenBy(r => r.Order).ToList(); }
        public static string EmptyTitle(int total) { return total == 0 ? "No mutators installed" : "Nothing matches"; }
        public static string EmptyBody(int total) { return total == 0 ? "Mutators come with the game and with Workshop mods." : "Clear the search to see them all."; }
        public static string Source(bool official, string mod) { return official ? "The game" : string.IsNullOrEmpty(mod) ? "Workshop" : "Workshop  ·  " + mod; }
        public static string Meta(bool official, string mod, int settings) { return Source(official, mod) + (settings == 0 ? "" : "  ·  " + settings + (settings == 1 ? " setting" : " settings")); }
        public static string Description(string d) { return string.IsNullOrEmpty(d) || d.Trim().Length == 0 ? "No description." : d.Trim(); }
        public static string SettingsCaption(bool on) { return on ? "ITS SETTINGS" : "ITS SETTINGS, USED ONCE IT IS ON"; }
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
        // The stored result only counts for the match Quick Play would repeat (same map, same mode); the map's own mode has no
        // name in the settings, so there only the map has to match.
        public static bool ResultFits(string map, string mode, string lastMap, string lastMode)
            => !string.IsNullOrEmpty(map) && string.Equals(map, lastMap, System.StringComparison.OrdinalIgnoreCase)
               && (string.IsNullOrEmpty(lastMode) || string.IsNullOrEmpty(mode) || string.Equals(mode, lastMode, System.StringComparison.OrdinalIgnoreCase));
    }
}
