// After Action Report for map lists (L05; boards AAR 5-7). Pure: no Unity, tested by tests/AarListTests.cs.
// A session is the running list's results, kept in memory only (decision AAR 7): one row per list entry,
// whatever its number of attempts.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum EntryResult { None, Win, Loss, Draw }

    internal class ListRow
    {
        public string Map = "", Mode = "";
        public int Attempts;
        public EntryResult Result;          // the entry's last result
    }

    internal class ListSession
    {
        public string Name = "";
        public List<ListRow> Rows = new List<ListRow>();   // by entry id (position in the list when it started)
        public float Seconds;                               // match clocks added up (loading and menus excluded)

        public void Record(int id, AarOutcome o, float seconds)
        {
            if (id < 0 || id >= Rows.Count) return;
            Rows[id].Attempts++;
            Rows[id].Result = AarListModel.Result(o);
            if (seconds > 0f) Seconds += seconds;
        }

        public int Played { get { int n = 0; foreach (var r in Rows) if (r.Attempts > 0) n++; return n; } }
        public int Victories { get { int n = 0; foreach (var r in Rows) if (r.Result == EntryResult.Win) n++; return n; } }
        public int Defeats { get { int n = 0; foreach (var r in Rows) if (r.Result == EntryResult.Loss) n++; return n; } }
    }

    // What the list part of the report needs to know about where the list is.
    internal class ListContext
    {
        public int Index, Count;           // position of the map just played in the running order
        public bool Last;                  // nothing follows (the list does not repeat)
        public string NextMap = "", NextLine = "";
        public bool Auto;                  // MapLists.AutoAdvance
        public bool Paused;
    }

    // Countdown to the next map (AAR 5/6): starts when the report opens; paused by moving focus off Next map or X,
    // and stays paused until X or an action. With auto-advance off it never runs.
    internal class ListCountdown
    {
        public float Total { get; private set; }
        public float Left { get; private set; }
        public bool Auto { get; private set; }
        public bool Paused { get; private set; }

        public void Start(float seconds, bool auto) { Total = Math.Max(1f, seconds); Left = Total; Auto = auto; Paused = false; }
        public void Pause() { Paused = true; }
        public void Toggle() { if (Auto) Paused = !Paused; }
        public bool Running => Auto && !Paused && Left > 0f;

        // True on the frame the countdown reaches zero (the transition lock makes sure it acts once).
        public bool Tick(float dt)
        {
            if (!Running) return false;
            Left = Math.Max(0f, Left - dt);
            return Left <= 0f;
        }

        public float Fraction => Total > 0f ? Math.Max(0f, Math.Min(1f, Left / Total)) : 0f;
        public bool ShowBar => Auto;
        public bool ShowPauseMark => !Auto || Paused;
        public string Text => Auto && !Paused ? "Next map in " + (int)Math.Ceiling(Left) + " s" : "Paused. The next map waits for you.";
    }

    internal static class AarListModel
    {
        public static EntryResult Result(AarOutcome o) => AarModel.Good(o) ? EntryResult.Win : AarModel.Bad(o) ? EntryResult.Loss : EntryResult.Draw;

        public static string Word(EntryResult r)
        {
            switch (r)
            {
                case EntryResult.Win: return "Victory";
                case EntryResult.Loss: return "Defeat";
                case EntryResult.Draw: return "Draw";
            }
            return "Not played";
        }

        public static string Attempts(int n) => n > 1 ? n + " attempts" : "";
        public static string Position(int index, int count) => "map " + (index + 1) + " of " + count;

        // Strip segments in running order: the entry id at each position (results come from the session).
        public static List<EntryResult> Strip(ListSession s, IList<int> order)
        {
            var l = new List<EntryResult>();
            foreach (int id in order) l.Add(id >= 0 && id < s.Rows.Count ? s.Rows[id].Result : EntryResult.None);
            return l;
        }

        // The report's actions for a list match. Next map is first whatever the result (decision AAR 5).
        public static List<AarAction> Actions(ListContext c)
        {
            if (c.Last) return new List<AarAction> { AarAction.ListSummary, AarAction.Retry };
            var l = new List<AarAction> { AarAction.NextMap, AarAction.Retry };
            if (c.Auto) l.Add(AarAction.PauseCountdown);
            l.Add(AarAction.EndList);
            return l;
        }

        public static List<AarAction> SummaryActions() => new List<AarAction> { AarAction.ReplayList, AarAction.EditList, AarAction.EndSession };

        public static string Label(AarAction a, MatchRecord r, ListContext c)
        {
            switch (a)
            {
                case AarAction.Retry: return AarModel.Bad(AarModel.Outcome(r)) ? "Retry this map" : "Play this map again";
                case AarAction.NextMap: return "Next map";
                case AarAction.PauseCountdown: return c != null && c.Paused ? "Resume countdown" : "Pause countdown";
                case AarAction.EndList: return "End map list";
                case AarAction.ListSummary: return "Finish map list";
                case AarAction.ReplayList: return "Replay map list";
                case AarAction.EditList: return "Edit map list";
                case AarAction.EndSession: return "End session";
            }
            return AarModel.Label(a, r);
        }

        public static string Detail(AarAction a, MatchRecord r, ListContext c)
        {
            int n = c != null ? c.Index + 1 : 1;
            switch (a)
            {
                case AarAction.Retry: return "Replays map " + n + ". The list stays on map " + n;
                case AarAction.NextMap: return c != null ? Join(c.NextMap, c.NextLine) : "";
                case AarAction.PauseCountdown: return "";
                case AarAction.EndList: return "Asks first. Results so far go to the summary";
                case AarAction.ListSummary: return "See how the whole list went";
                case AarAction.ReplayList: return "From map 1, same list settings";
                case AarAction.EditList: return "Open it in Map Lists";
                case AarAction.EndSession: return "Back to Instant Action";
            }
            return AarModel.Detail(a, r);
        }

        public static string Icon(AarAction a, ListContext c)
        {
            switch (a)
            {
                case AarAction.NextMap: case AarAction.ListSummary: return "→";
                case AarAction.PauseCountdown: return c != null && c.Paused ? "▶" : "II";
                case AarAction.EndList: case AarAction.EndSession: return "⏏";
                case AarAction.ReplayList: return "↻";
                case AarAction.EditList: return "⚙";
            }
            return AarModel.Icon(a);
        }

        // Summary heading and tiles (AAR 7). Victories and defeats count entries, not attempts.
        public static string Heading(ListSession s) => s.Played >= s.Rows.Count ? "MAP LIST COMPLETE" : "MAP LIST ENDED";

        public static List<KeyValuePair<string, string>> Tiles(ListSession s)
        {
            var l = new List<KeyValuePair<string, string>>();
            bool all = s.Played >= s.Rows.Count;
            l.Add(new KeyValuePair<string, string>(all ? s.Rows.Count.ToString() : s.Played + " / " + s.Rows.Count, all ? "Maps" : "Maps played"));
            l.Add(new KeyValuePair<string, string>(s.Victories.ToString(), "Victories"));
            l.Add(new KeyValuePair<string, string>(s.Defeats.ToString(), "Defeats"));
            if (s.Seconds >= 60f) l.Add(new KeyValuePair<string, string>(AarModel.Minutes(s.Seconds), "Session time"));
            return l;
        }

        static string Join(string a, string b) => string.IsNullOrEmpty(b) ? a ?? "" : string.IsNullOrEmpty(a) ? b : a + "  ·  " + b;
    }
}
