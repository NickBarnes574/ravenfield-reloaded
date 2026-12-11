// UX-01 interaction contract as data (Nick approved 11 Dec 2026, Reloaded_UX-01_Interaction_Standards).
// Unity-free so tests/run.sh checks it. What a focused row is, and what A / left / right do to it:
//   Toggle       A flips it; left = Off, right = On (no change if it already is); never moves focus.
//   ShortChoice  left/right step it (held input repeats, MenuNav); A does nothing (no silent shortcut).
//   Number       left/right step it; A does nothing.
//   LongChoice   left/right step it; A opens the list of choices.
//   Route        A opens its picker/screen; left/right do nothing.
//   Locked       A or left/right explain why (nothing changes).
//   Info/Header  nothing.
// Focus alone never changes a value: only these inputs do.
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum RowKind { Header, Info, Toggle, ShortChoice, LongChoice, Number, Route, Locked }
    internal enum RowInput { A, Left, Right }
    internal enum RowOutcome { None, Flip, SetOff, SetOn, StepUp, StepDown, OpenList, Activate, ExplainLock }

    internal static class InteractionModel
    {
        // A choice with more options than this opens a list with A (spec 1: "A may open a choice list for a long
        // enumeration"). Shorter ones are stepped only.
        public const int ShortChoiceMax = 6;

        // optionCount: number of choices if known (0 = unknown: treated as a short choice).
        public static RowKind Classify(bool header, bool hasValue, bool hasChange, bool hasActivate, bool locked, bool toggle, bool number, int optionCount)
        {
            if (header) return RowKind.Header;
            if (locked && (hasChange || hasActivate)) return RowKind.Locked;
            if (hasActivate) return RowKind.Route;
            if (!hasChange) return RowKind.Info;
            if (toggle) return RowKind.Toggle;
            if (number) return RowKind.Number;
            return optionCount > ShortChoiceMax ? RowKind.LongChoice : RowKind.ShortChoice;
        }

        // isOn: the toggle's current state (ignored for other kinds).
        public static RowOutcome Outcome(RowKind k, RowInput i, bool isOn)
        {
            switch (k)
            {
                case RowKind.Toggle:
                    if (i == RowInput.A) return RowOutcome.Flip;
                    if (i == RowInput.Left) return isOn ? RowOutcome.SetOff : RowOutcome.None;
                    return isOn ? RowOutcome.None : RowOutcome.SetOn;
                case RowKind.ShortChoice:
                case RowKind.Number:
                    return i == RowInput.A ? RowOutcome.None : i == RowInput.Right ? RowOutcome.StepUp : RowOutcome.StepDown;
                case RowKind.LongChoice:
                    return i == RowInput.A ? RowOutcome.OpenList : i == RowInput.Right ? RowOutcome.StepUp : RowOutcome.StepDown;
                case RowKind.Route:
                    return i == RowInput.A ? RowOutcome.Activate : RowOutcome.None;
                case RowKind.Locked:
                    return RowOutcome.ExplainLock;
                default:
                    return RowOutcome.None;
            }
        }

        // Does left/right belong to the row (so it must never move focus)? True for every kind that holds a value,
        // and for locked rows (they explain instead). Route/Info rows leave left/right to the screen's region.
        public static bool OwnsSideways(RowKind k) =>
            k == RowKind.Toggle || k == RowKind.ShortChoice || k == RowKind.Number || k == RowKind.LongChoice || k == RowKind.Locked;

        // Footer prompts for the focused row: only actions that exist (spec 5). A route's A label comes from the screen.
        public static void Prompts(RowKind k, bool isOn, string routeLabel, List<KeyValuePair<string, string>> p)
        {
            switch (k)
            {
                case RowKind.Toggle: p.Add(new KeyValuePair<string, string>("A", isOn ? "Turn off" : "Turn on")); break;
                case RowKind.ShortChoice:
                case RowKind.Number: p.Add(new KeyValuePair<string, string>("DLR", "Change")); break;
                case RowKind.LongChoice:
                    p.Add(new KeyValuePair<string, string>("A", "Choose"));
                    p.Add(new KeyValuePair<string, string>("DLR", "Change"));
                    break;
                case RowKind.Route: p.Add(new KeyValuePair<string, string>("A", string.IsNullOrEmpty(routeLabel) ? "Open" : routeLabel)); break;
                case RowKind.Locked: p.Add(new KeyValuePair<string, string>("A", "Why locked")); break;
            }
        }

        // Region cycling (Match pilot: LT/RT): wraps both ways. count < 1 = no regions.
        public static int CycleRegion(int cur, int count, int dir)
        {
            if (count < 1) return -1;
            if (cur < 0 || cur >= count) return dir < 0 ? count - 1 : 0;
            return ((cur + dir) % count + count) % count;
        }

        // Focus restore when the remembered row is gone (spec 6): the row now at the same index, else the last row,
        // never an unrelated top-left item. -1 = the list is empty (the screen picks its documented default).
        public static int FallbackIndex(int oldIndex, int newCount)
        {
            if (newCount <= 0) return -1;
            if (oldIndex < 0) return 0;
            return oldIndex < newCount ? oldIndex : newCount - 1;
        }

        // Restore by stable identity first (label/id), then by index.
        public static int RestoreIndex(IList<string> ids, string wantedId, int oldIndex)
        {
            if (wantedId != null) for (int i = 0; i < ids.Count; i++) if (ids[i] == wantedId) return i;
            return FallbackIndex(oldIndex, ids.Count);
        }
    }
}
