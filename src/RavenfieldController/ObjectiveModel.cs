// Spec Ops mission panel (v0.55.5) as data: objective states, tracking, notifications and what the panel shows.
// Unity-free so tests/run.sh checks the rules. The game-side adapter and the drawing live in Objectives.cs.
using System.Collections.Generic;

namespace RavenfieldController
{
    // Objective types are not in the game's data; they are guessed from the text Spec Ops writes
    // ("Neutralize ...", "Destroy ...", "Clear ...", "Exfiltrate ..."). Used for the type icons once the art exists.
    public enum ObjType { Generic, Eliminate, Destroy, Secure, Extract }
    public enum ObjState { Pending, Tracked, Complete, Failed }
    public enum ObjPanelMode { Hidden, Minimal, Expanded, Dynamic }
    public enum PanelView { None, Minimal, Expanded }
    public enum MissionPreset { Immersive, Standard, Assisted, Custom }
    public enum NoteKind { Complete, Failed, New, MissionComplete, MissionFailed }

    internal class ObjFact
    {
        public int Key;                 // stable per objective (the entry's instance id)
        public string Text = "";
        public bool Completed, Failed, HasTarget;
        public float Distance = -1f;    // metres from the player, < 0 = unknown / no target
    }

    internal class ObjNote
    {
        public NoteKind Kind;
        public string Title = "";
        public string Next;             // "Next: <objective>" when auto-track picked the following one
    }

    internal static class ObjectiveModel
    {
        public const float NoteSeconds = 4f;       // wireframe: each notification shows 4 s, queued
        public const float DynamicSeconds = 5f;    // Dynamic: expanded for 5 s after any change
        public const int MaxQueued = 4;            // a burst (mission start scripts) never queues forever

        public static ObjType TypeOf(string text)
        {
            string t = (text ?? "").ToLowerInvariant();
            if (t.Contains("neutraliz") || t.Contains("eliminat") || t.Contains("kill")) return ObjType.Eliminate;
            if (t.Contains("destroy") || t.Contains("sabotage")) return ObjType.Destroy;
            if (t.Contains("clear") || t.Contains("secure") || t.Contains("capture")) return ObjType.Secure;
            if (t.Contains("exfil") || t.Contains("extract") || t.Contains("escape")) return ObjType.Extract;
            return ObjType.Generic;
        }

        public static string DistanceText(float metres)
        {
            if (metres < 0f) return "";
            if (metres < 1000f) return ((int)metres) + " m";
            return (metres / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";
        }

        public static string ProgressText(int done, int total) => done + " of " + total + " complete";

        public static string StateWord(ObjState s)
        {
            switch (s)
            {
                case ObjState.Tracked: return "TRACKED";
                case ObjState.Complete: return "COMPLETE";
                case ObjState.Failed: return "FAILED";
                default: return "Pending";
            }
        }

        public static string Caption(NoteKind k)
        {
            switch (k)
            {
                case NoteKind.Complete: return "OBJECTIVE COMPLETE";
                case NoteKind.Failed: return "OBJECTIVE FAILED";
                case NoteKind.New: return "NEW OBJECTIVE";
                case NoteKind.MissionComplete: return "MISSION COMPLETE";
                default: return "MISSION FAILED";
            }
        }

        // What the panel shows. Holding View / Tab always expands it (also in Hidden: that's the "look" button).
        public static PanelView View(ObjPanelMode mode, bool held, float sinceChange, bool any)
        {
            if (!any) return PanelView.None;
            if (held) return PanelView.Expanded;
            switch (mode)
            {
                case ObjPanelMode.Hidden: return PanelView.None;
                case ObjPanelMode.Minimal: return PanelView.Minimal;
                case ObjPanelMode.Expanded: return PanelView.Expanded;
                default: return sinceChange < DynamicSeconds ? PanelView.Expanded : PanelView.Minimal;
            }
        }

        // Immersion presets: Immersive = nothing until you look, Standard = Dynamic, Assisted = always expanded.
        public static ObjPanelMode ModeOf(MissionPreset p)
            => p == MissionPreset.Immersive ? ObjPanelMode.Hidden : p == MissionPreset.Assisted ? ObjPanelMode.Expanded : ObjPanelMode.Dynamic;
        public static bool NotesOf(MissionPreset p) => p != MissionPreset.Immersive;
        public static bool AutoTrackOf(MissionPreset p) => p != MissionPreset.Immersive;

        public static bool Matches(MissionPreset p, ObjPanelMode mode, bool notes, bool autoTrack)
            => p != MissionPreset.Custom && ModeOf(p) == mode && NotesOf(p) == notes && AutoTrackOf(p) == autoTrack;

        public static MissionPreset Detect(MissionPreset current, ObjPanelMode mode, bool notes, bool autoTrack)
        {
            if (Matches(current, mode, notes, autoTrack)) return current;
            foreach (var p in new[] { MissionPreset.Standard, MissionPreset.Immersive, MissionPreset.Assisted })
                if (Matches(p, mode, notes, autoTrack)) return p;
            return MissionPreset.Custom;
        }
    }

    // Follows the game's objective list between frames: who is tracked, what changed, which note shows now.
    internal class ObjectiveTracker
    {
        public readonly List<ObjFact> Items = new List<ObjFact>();
        public int TrackedKey = -1;
        public bool AutoTrackNext = true;
        public float SinceChange = 999f;
        public ObjNote Current;                     // notification on screen, null = none
        readonly Queue<ObjNote> queue = new Queue<ObjNote>();
        float noteLeft;
        bool started, ended;

        public void Reset()
        {
            Items.Clear(); queue.Clear(); Current = null; TrackedKey = -1;
            SinceChange = 999f; noteLeft = 0f; started = false; ended = false;
        }

        public int Done { get { int n = 0; foreach (var o in Items) if (o.Completed) n++; return n; } }

        public ObjFact Tracked { get { foreach (var o in Items) if (o.Key == TrackedKey) return o; return null; } }

        public ObjState StateOf(ObjFact o)
        {
            if (o.Failed) return ObjState.Failed;
            if (o.Completed) return ObjState.Complete;
            return o.Key == TrackedKey ? ObjState.Tracked : ObjState.Pending;
        }

        static bool Pending(ObjFact o) => !o.Completed && !o.Failed;

        // Nearest pending objective with a world target, else the first pending one.
        ObjFact Nearest()
        {
            ObjFact best = null;
            foreach (var o in Items)
            {
                if (!Pending(o)) continue;
                if (best == null) { best = o; continue; }
                bool oKnown = o.HasTarget && o.Distance >= 0f, bKnown = best.HasTarget && best.Distance >= 0f;
                if (oKnown && (!bKnown || o.Distance < best.Distance)) best = o;
            }
            return best;
        }

        // facts = the game's list this frame (already deduplicated), dt = seconds since the last call.
        public void Update(List<ObjFact> facts, float dt)
        {
            SinceChange += dt;
            TickNotes(dt);
            if (!started)
            {
                Items.Clear(); Items.AddRange(Copy(facts));
                if (Items.Count == 0) return;
                started = true;                     // the mission's opening list: no notifications for it
                var n = Nearest(); TrackedKey = n != null ? n.Key : -1;
                SinceChange = 0f;
                return;
            }

            var old = new Dictionary<int, ObjFact>();
            foreach (var o in Items) old[o.Key] = o;
            var now = Copy(facts);
            ObjFact trackedDone = null;
            ObjNote doneNote = null;
            var notes = new List<ObjNote>();
            foreach (var o in now)
            {
                ObjFact was;
                if (!old.TryGetValue(o.Key, out was))
                {
                    if (Pending(o)) notes.Add(new ObjNote { Kind = NoteKind.New, Title = o.Text });
                    continue;
                }
                ObjNote n = null;
                if (o.Completed && !was.Completed) n = new ObjNote { Kind = NoteKind.Complete, Title = o.Text };
                else if (o.Failed && !was.Failed) n = new ObjNote { Kind = NoteKind.Failed, Title = o.Text };
                if (n == null) continue;
                notes.Add(n);
                if (o.Key == TrackedKey) { trackedDone = o; doneNote = n; }
            }
            bool trackedGone = TrackedKey >= 0 && !now.Exists(o => o.Key == TrackedKey);
            bool listChanged = notes.Count > 0 || now.Count != Items.Count;
            Items.Clear(); Items.AddRange(now);

            // Re-pick the tracked objective when it finished or vanished (auto-track), or when nothing is tracked.
            if (trackedDone != null || trackedGone || TrackedKey < 0)
            {
                bool had = TrackedKey >= 0;
                TrackedKey = -1;
                if (AutoTrackNext || !had)
                {
                    var n = Nearest();
                    if (n != null)
                    {
                        TrackedKey = n.Key;
                        // "Next: X" on the completion note of the objective that was tracked.
                        if (doneNote != null) doneNote.Next = n.Text;
                    }
                }
            }
            foreach (var x in notes) Push(x);
            if (listChanged) SinceChange = 0f;
        }

        // D-pad up/down (Up/Down arrows) while the panel is held: step through the pending objectives.
        public void Cycle(int dir)
        {
            var pend = Items.FindAll(Pending);
            if (pend.Count == 0) return;
            int i = pend.FindIndex(o => o.Key == TrackedKey);
            i = i < 0 ? (dir > 0 ? 0 : pend.Count - 1) : ((i + dir) % pend.Count + pend.Count) % pend.Count;
            TrackedKey = pend[i].Key;
            SinceChange = 0f;
        }

        // The match ended (VictoryUi.EndGame). Only reported for a mission that had objectives.
        public void MissionEnd(bool won)
        {
            if (!started || ended) return;
            ended = true;
            queue.Clear(); Current = null; noteLeft = 0f;   // the result replaces anything still queued
            Push(new ObjNote { Kind = won ? NoteKind.MissionComplete : NoteKind.MissionFailed, Title = "" });
        }

        void Push(ObjNote n)
        {
            if (Current == null) { Current = n; noteLeft = ObjectiveModel.NoteSeconds; return; }
            if (queue.Count < ObjectiveModel.MaxQueued) queue.Enqueue(n);
        }

        void TickNotes(float dt)
        {
            if (Current == null) return;
            noteLeft -= dt;
            if (noteLeft > 0f) return;
            Current = queue.Count > 0 ? queue.Dequeue() : null;
            noteLeft = Current != null ? ObjectiveModel.NoteSeconds : 0f;
        }

        static List<ObjFact> Copy(List<ObjFact> src)
        {
            var l = new List<ObjFact>(src.Count);
            foreach (var o in src) l.Add(new ObjFact { Key = o.Key, Text = o.Text, Completed = o.Completed, Failed = o.Failed, HasTarget = o.HasTarget, Distance = o.Distance });
            return l;
        }
    }
}
