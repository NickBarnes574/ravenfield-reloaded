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
        public int Key;                 // stable per objective, >= 0 (-1 = none)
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

        static readonly System.Text.RegularExpressions.Regex Count = new System.Text.RegularExpressions.Regex(@"\s*\(?(\d+)\s*/\s*(\d+)\)?\s*$");
        const string OptionalMark = "Optional:";

        // One objective line -> a short title and a second line (0.85.20.66: long names wrapped over the next row).
        // "Destroy Ammo Crates 0/3" -> "Destroy Ammo Crates" + "0 / 3 destroyed".
        // "Optional: Steal the TANK, take it to DOCKS" -> "Steal the TANK" + "Optional  ·  take it to DOCKS".
        // Only our own optional objectives split at a comma or a closing bracket: the game's flag names stay whole.
        public static void Parts(string text, out string title, out string detail)
        {
            title = (text ?? "").Trim(); detail = "";
            bool optional = title.StartsWith(OptionalMark, System.StringComparison.Ordinal);
            if (optional) title = title.Substring(OptionalMark.Length).Trim();
            var m = Count.Match(title);
            if (m.Success && m.Index > 0)
            {
                detail = m.Groups[1].Value + " / " + m.Groups[2].Value + " " + CountVerb(title);
                title = title.Substring(0, m.Index).Trim();
            }
            else if (optional)
            {
                int open = title.LastIndexOf(" (", System.StringComparison.Ordinal), comma = title.IndexOf(", ", System.StringComparison.Ordinal);
                if (open > 0 && title.EndsWith(")", System.StringComparison.Ordinal)) { detail = title.Substring(open + 2, title.Length - open - 3); title = title.Substring(0, open); }
                else if (comma > 0) { detail = title.Substring(comma + 2); title = title.Substring(0, comma); }
            }
            if (optional) detail = detail.Length > 0 ? "Optional  ·  " + detail : "Optional";
        }

        // How far a counted objective is ("Destroy Ammo Crates 1/3"), 0..1; -1 = it has no count.
        public static float Progress(string text)
        {
            var m = Count.Match((text ?? "").Trim());
            int done, of;
            if (!m.Success || m.Index == 0 || !int.TryParse(m.Groups[1].Value, out done) || !int.TryParse(m.Groups[2].Value, out of) || of <= 0) return -1f;
            return System.Math.Min(1f, (float)done / of);
        }

        // Second line of a row in the HUD's mission panel.
        public static string RowLine(ObjState s, string detail)
        {
            switch (s)
            {
                case ObjState.Tracked: return Line("Current", detail);
                case ObjState.Complete: return "Complete";
                case ObjState.Failed: return "Failed";
                default: return string.IsNullOrEmpty(detail) ? "Not started" : detail;
            }
        }
        public static string DoneText(int done, int total) => done + " of " + total;

        // Joins the parts of a status line, leaving out the empty ones.
        public static string Line(params string[] parts)
        {
            string r = "";
            foreach (var p in parts) if (!string.IsNullOrEmpty(p)) r += (r.Length > 0 ? "  ·  " : "") + p;
            return r;
        }

        static string CountVerb(string text)
        {
            switch (TypeOf(text))
            {
                case ObjType.Destroy: return "destroyed";
                case ObjType.Eliminate: return "neutralized";
                case ObjType.Secure: return "cleared";
                default: return "done";
            }
        }

        // Which rows a list of `max` rows shows, in the game's order. When they don't all fit, finished objectives
        // give way first, then the last open ones; the current one always stays.
        public static List<int> Fit(IList<ObjFact> items, int max, int trackedKey)
        {
            var r = new List<int>();
            for (int i = 0; i < items.Count; i++) r.Add(i);
            for (int pass = 0; pass < 2; pass++)
                for (int i = r.Count - 1; i >= 0 && r.Count > max; i--)
                {
                    var o = items[r[i]];
                    if (o.Key == trackedKey || (pass == 0 && !o.Completed && !o.Failed)) continue;
                    r.RemoveAt(i);
                }
            return r;
        }

        public static string ProgressText(int done, int total) => done + " of " + total + " complete";

        public static string StateWord(ObjState s)
        {
            switch (s)
            {
                case ObjState.Tracked: return "CURRENT";      // v0.65.2 (Nick): was TRACKED
                case ObjState.Complete: return "COMPLETE";
                case ObjState.Failed: return "FAILED";
                default: return "Untracked";                  // v0.65.2 (Nick): was Pending
            }
        }

        // A prompt for the focused objective: A makes an untracked one current, or untracks the current one.
        public static string TrackPrompt(ObjState s)
            => s == ObjState.Tracked ? "Untrack" : s == ObjState.Pending ? "Make current" : "";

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
        public static MissionMarkers MarkerOf(MissionPreset p) => p == MissionPreset.Immersive ? MissionMarkers.Off : MissionMarkers.All;

        public static bool Matches(MissionPreset p, ObjPanelMode mode, bool notes, bool autoTrack, MissionMarkers marker)
            => p != MissionPreset.Custom && ModeOf(p) == mode && NotesOf(p) == notes && AutoTrackOf(p) == autoTrack && MarkerOf(p) == marker;

        public static MissionPreset Detect(MissionPreset current, ObjPanelMode mode, bool notes, bool autoTrack, MissionMarkers marker)
        {
            if (Matches(current, mode, notes, autoTrack, marker)) return current;
            foreach (var p in new[] { MissionPreset.Standard, MissionPreset.Immersive, MissionPreset.Assisted })
                if (Matches(p, mode, notes, autoTrack, marker)) return p;
            return MissionPreset.Custom;
        }

        // World marker (v0.55.8): x, y = the target's screen position relative to the screen center (canvas units),
        // behind = the target is behind the camera. On screen inside the half extents: the diamond stays there.
        // Otherwise the chevron sits where the line from the center toward the target meets the inset edge box.
        public static bool OnScreen(float x, float y, bool behind, float halfW, float halfH)
            => !behind && x >= -halfW && x <= halfW && y >= -halfH && y <= halfH;

        public static void EdgePoint(float x, float y, bool behind, float halfW, float halfH, out float ex, out float ey)
        {
            if (behind) { x = -x; y = -y; }                  // projected through the camera: flip to the side it really is
            if (behind && x == 0f && y == 0f) y = -1f;       // straight behind: point down
            float ax = x < 0 ? -x : x, ay = y < 0 ? -y : y;
            float s = float.MaxValue;
            if (ax > 0f) s = halfW / ax;
            if (ay > 0f && halfH / ay < s) s = halfH / ay;
            if (s == float.MaxValue) s = 0f;
            ex = x * s; ey = y * s;
        }
    }

    // Follows the game's objective list between frames: who is tracked, what changed, which note shows now.
    internal class ObjectiveTracker
    {
        public readonly List<ObjFact> Items = new List<ObjFact>();
        public int TrackedKey = -1;
        public bool AutoTrackNext = true;
        public bool Cleared;                        // the player untracked: nothing is picked for them until they choose
        public float SinceChange = 999f;
        public ObjNote Current;                     // notification on screen, null = none
        readonly Queue<ObjNote> queue = new Queue<ObjNote>();
        float noteLeft;
        bool started, ended;

        public void Reset()
        {
            Items.Clear(); queue.Clear(); Current = null; TrackedKey = -1; Cleared = false;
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
            if (trackedDone != null || trackedGone || (TrackedKey < 0 && !Cleared))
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

        // Makes a pending objective the current one. False when it can't be tracked.
        public bool Track(int key)
        {
            var o = Items.Find(x => x.Key == key);
            if (o == null || !Pending(o)) return false;
            TrackedKey = key;
            Cleared = false;
            SinceChange = 0f;
            return true;
        }

        // Only one current objective (Nick 2026-12-08): A on the current one untracks it, A on an untracked
        // one makes it current. False when it can't be either (complete, failed, unknown).
        public bool Toggle(int key)
        {
            if (key >= 0 && key == TrackedKey) { Untrack(); return true; }
            return Track(key);
        }

        public void Untrack()
        {
            if (TrackedKey < 0) return;
            TrackedKey = -1;
            Cleared = true;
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
