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
    }
}
