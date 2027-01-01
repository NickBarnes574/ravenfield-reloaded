// UX-03b (0.78.0): the Instant Action workspaces as pure rules, no Unity. Match / Rotation / Armies & Mutators each
// have one explicit primary action (Start Match, Start Rotation (N), Done); nested editors never launch. The launch
// code asks these rules too, so a controller shortcut can't do what the visible button refuses.
// Tested in tests/WorkspaceTests.cs.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum Workspace { Match, Rotation, Armies, Lobby, EntryEditor }

    internal enum PrimaryKind { StartMatch, StartRotation, Done, SaveEntry, None }

    // What the footer's primary button shows and whether Menu may invoke it.
    internal class PrimaryAction
    {
        public PrimaryKind Kind;
        public string Label;
        public bool Enabled;
        public string Reason;   // why it is disabled (shown beside it); null when enabled
    }

    // The facts the rules read (the adapters fill these from MatchScreen, WorkingQueue and CoopBridge).
    internal class WorkspaceFacts
    {
        public int RotationCount;        // working rotation entries
        public int RotationPlayable;     // of those, maps installed
        public bool DraftHasMap;         // the standalone draft has an installed map
        public bool CoopActive;          // a co-op session is up
        public string CoopBlock;         // CoopEntryModel.LaunchBlock result (null = may launch)
    }

    internal static class WorkspaceModel
    {
        public const string RotationSoloOnly = "Rotation playback is available in solo sessions only.";
        public const string RotationEmpty = "Add at least one match to start.";
        public const string RotationNothingInstalled = "None of the maps in this rotation are installed.";
        public const string DraftNoMap = "Choose a map first.";

        public static string TabLabel(Workspace w, int rotationCount)
        {
            switch (w)
            {
                case Workspace.Match: return "Match";
                case Workspace.Rotation: return "Rotation · " + Math.Max(0, rotationCount);
                case Workspace.Armies: return "Armies & Mutators";
                case Workspace.Lobby: return "Lobby";
                default: return "";
            }
        }

        // Workspace tabs in order. A co-op host keeps Lobby first; a guest has the lobby alone (no tab row).
        public static List<Workspace> Tabs(bool coopActive, bool isHost)
        {
            if (!coopActive) return new List<Workspace> { Workspace.Match, Workspace.Rotation, Workspace.Armies };
            if (isHost) return new List<Workspace> { Workspace.Lobby, Workspace.Match, Workspace.Rotation, Workspace.Armies };
            return new List<Workspace> { Workspace.Lobby };
        }

        // Start Match: only the standalone draft, whatever the rotation holds.
        public static string MatchBlock(WorkspaceFacts f)
        {
            if (!f.DraftHasMap) return DraftNoMap;
            return f.CoopBlock;
        }

        // Start Rotation: exactly the working rotation. Never in co-op (Nick 12 Dec), never empty, never a substitute.
        public static string RotationBlock(WorkspaceFacts f)
        {
            if (f.CoopActive) return RotationSoloOnly;
            if (f.RotationCount <= 0) return RotationEmpty;
            if (f.RotationPlayable <= 0) return RotationNothingInstalled;
            return null;
        }

        public static string StartRotationLabel(int n) => n > 0 ? "Start Rotation (" + n + ")" : "Start Rotation";

        public static PrimaryAction Primary(Workspace w, WorkspaceFacts f)
        {
            switch (w)
            {
                case Workspace.Match:
                {
                    string r = MatchBlock(f);
                    return new PrimaryAction { Kind = PrimaryKind.StartMatch, Label = "Start Match", Enabled = r == null, Reason = r };
                }
                case Workspace.Rotation:
                {
                    string r = RotationBlock(f);
                    return new PrimaryAction { Kind = PrimaryKind.StartRotation, Label = StartRotationLabel(f.RotationCount), Enabled = r == null, Reason = r };
                }
                case Workspace.Armies: return new PrimaryAction { Kind = PrimaryKind.Done, Label = "Done", Enabled = true };
                case Workspace.EntryEditor: return new PrimaryAction { Kind = PrimaryKind.SaveEntry, Label = "Save Entry", Enabled = true };
                default: return new PrimaryAction { Kind = PrimaryKind.None, Label = "", Enabled = false };
            }
        }

        // Done on Armies & Mutators: back where it was opened from; Match when there is no origin. Never a launch.
        public static Workspace DoneTarget(Workspace? origin)
        {
            if (origin == Workspace.Match || origin == Workspace.Rotation || origin == Workspace.Lobby) return origin.Value;
            return Workspace.Match;
        }

        // Where Instant Action reopens after a match: a rotation run comes back to Rotation, a standalone match to Match.
        public static Workspace ReturnTo(bool wasRotationRun) => wasRotationRun ? Workspace.Rotation : Workspace.Match;

        // The rotation's caption state line: unsaved changes and the session-only lifetime are always visible.
        public static string RotationState(int count, bool dirty, string loadedFrom)
        {
            if (count == 0) return "No matches yet";
            string n = count == 1 ? "1 match" : count + " matches";
            if (!string.IsNullOrEmpty(loadedFrom))
                return n + " · " + (dirty ? "from \"" + loadedFrom + "\", unsaved changes (kept until you quit)" : "saved list \"" + loadedFrom + "\"");
            return n + " · not saved (kept until you quit)";
        }

        // How many of the less common rules differ from their defaults (pairs of current, default; null current = default).
        public static int ChangedRules(IEnumerable<KeyValuePair<string, string>> currentAndDefault)
        {
            int n = 0;
            foreach (var kv in currentAndDefault)
                if (kv.Key != null && !SameValue(kv.Key, kv.Value)) n++;
            return n;
        }

        static bool SameValue(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            double x, y;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (double.TryParse(a, System.Globalization.NumberStyles.Float, inv, out x) && double.TryParse(b, System.Globalization.NumberStyles.Float, inv, out y))
                return Math.Abs(x - y) < 1e-4;
            return false;
        }

        // "More Match Settings" sub line, e.g. "Battle rules · 2 changed" or "Battle rules · defaults".
        public static string MoreSummary(string modeName, int rules, int changed)
        {
            string head = string.IsNullOrEmpty(modeName) ? "Rules" : modeName + " rules";
            if (rules <= 0) return head;
            return head + " · " + (changed > 0 ? changed + " changed" : "defaults");
        }

        // Edit context label, neutral (no green band): "Rotation / Edit Match 02", "Rotation / Edit Defaults".
        public static string EditContext(int index) => index < 0 ? "Rotation / Edit Defaults" : "Rotation / Edit Match " + (index + 1).ToString("00");

        public static string PendingChanges(int n) => n <= 0 ? "No changes yet" : n == 1 ? "Pending changes: 1" : "Pending changes: " + n;
    
        // ================= UX-03c =================

        // Rotation details as label/value rows (Nick 12 Dec: structured rows; only the rules the entry's mode uses).
        // Strings arrive display-ready (team names may carry the caller's team-color rich text); null = not shown.
        public static List<KeyValuePair<string, string>> EntryFacts(EntryFactsInput f)
        {
            var r = new List<KeyValuePair<string, string>>();
            Action<string, string> add = (k, v) => { if (!string.IsNullOrEmpty(v)) r.Add(new KeyValuePair<string, string>(k, v)); };
            add("Game mode", f.Scripted ? "Map's own mode" : f.Mode);
            add("Time of day", f.Time ?? (f.Night ? "Night" : "Day"));
            if (f.ShowLength) add("Game length", f.Length);
            add("Player team", f.Team);
            if (f.ShowBots && f.Bots0 != null && f.Bots1 != null) add("Bots", f.Team0Name + " " + f.Bots0 + "  ·  " + f.Team1Name + " " + f.Bots1);   // one row, both teams
            if (f.ShowRespawn) add("Respawn time", f.Respawn);
            add("Settings", f.Own <= 0 ? "Rotation defaults" : f.Own == 1 ? "1 own setting" : f.Own + " own settings");
            add("Armies & Mutators", "Shared by all matches");
            return r;
        }

        // ---------- shared map browser (one browser, three callers) ----------
        public static string BrowserTitle(BrowserCaller c) => c == BrowserCaller.Batch ? "Add Maps to Rotation" : c == BrowserCaller.Entry ? "Replace Map" : "Select Battlefield";
        public static string BrowserSubtitle(BrowserCaller c, int entryIndex) =>
            c == BrowserCaller.Batch ? "Rotation defaults apply to added maps. Nothing is added until you confirm."
            : c == BrowserCaller.Entry ? "For: Rotation / Match " + (entryIndex + 1).ToString("00") + "  ·  only this entry changes"
            : "For: Standalone match";
        public static string BrowserPrimary(BrowserCaller c, int marked) => c == BrowserCaller.Batch ? "Add Selected (" + marked + ")" : c == BrowserCaller.Entry ? "Replace Map" : "Select Map";
        // Batch commits only marked maps (spec 5): nothing marked = disabled, with the reason.
        public const string BatchNothingMarked = "Mark maps with A to add them.";
        public static string BrowserReason(BrowserCaller c, int marked) => c == BrowserCaller.Batch && marked <= 0 ? BatchNothingMarked : null;
        public static string FocusNote(bool focusedIsCurrent, bool batch, bool marked) =>
            batch ? (marked ? "Marked  ·  added on confirmation" : "Not marked") : focusedIsCurrent ? "Current selection" : "Focused map  ·  selection unchanged";

        // ---------- saved map lists ----------
        public static string ListCount(int n) => n == 1 ? "1 match" : n + " matches";
        // A name is free if no OTHER saved list uses it (case-insensitive); renaming to its own name is fine.
        public static bool NameTaken(string name, IEnumerable<string> others, string own = null)
        {
            string n = (name ?? "").Trim();
            foreach (var o in others)
            {
                if (o == null) continue;
                if (own != null && string.Equals(o, own, StringComparison.OrdinalIgnoreCase) && string.Equals(n, own, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(o.Trim(), n, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
        public static string ListMeta(int n, bool isWorkingSource, bool workingDirty) =>
            ListCount(n) + "  ·  " + (isWorkingSource ? (workingDirty ? "loaded, working copy changed" : "loaded as the working rotation") : "Saved rotation");
        // Update Existing is offered only for the list the working rotation came from, and only with entries.
        public static bool CanUpdate(string listName, string loadedFrom, int workingCount) => workingCount > 0 && loadedFrom != null && string.Equals(listName, loadedFrom, StringComparison.OrdinalIgnoreCase);
    }

    internal enum BrowserCaller { Standalone, Entry, Batch }

    internal class EntryFactsInput
    {
        public string Mode, Length, Team, Team0Name, Team1Name, Bots0, Bots1, Respawn;
        public string Time;      // "Evening"; null = Night decides
        public bool Night, Scripted, ShowLength = true, ShowBots = true, ShowRespawn;
        public int Own;
    }
}
