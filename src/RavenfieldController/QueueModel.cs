// Milestone 01 (FE-04, v0.68.1): the working match queue and its edit sessions, Unity-free (tests/QueueTests.cs).
// The queue is a MapList with no file that lives for the game session (Nick's pick, 9 Dec). Loading a saved list
// copies it; a saved list is written only by Save as new / Update (MapLists.Save does the file). Entries carry a
// runtime id so reorder, removal, duplicate maps and UI rebuilds never confuse two entries. START QUEUE hands
// List to the existing runner (MapLists.Start): there is no second rotation engine.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    // One queue entry or the queue defaults, being edited in the Battlefield + Match Settings columns.
    internal class QueueEdit
    {
        public int Id;                  // entry id; 0 = the queue defaults
        public bool IsDefaults => Id == 0;
        public string Map;              // null for the defaults
        public MatchSettings Settings;  // effective settings, changed freely; nothing is written until Commit
    }

    internal class WorkingQueue
    {
        static int nextId;
        public MapList List = new MapList();
        readonly List<int> ids = new List<int>();
        public string LoadedFrom;        // name of the saved list it came from (Update target), null = new
        public bool Dirty;               // changed since the last load or save
        public bool HasDefaults;         // defaults set (from a load, or the draft when the first map was added)

        public int Count => List.Entries.Count;
        public bool Empty => Count == 0;
        public IList<int> Ids => ids.AsReadOnly();
        public int IdAt(int i) => i >= 0 && i < ids.Count ? ids[i] : 0;
        public int IndexOf(int id) => ids.IndexOf(id);
        public MapListEntry Entry(int id) { int i = ids.IndexOf(id); return i >= 0 ? List.Entries[i] : null; }
        public MatchSettings Effective(int id) { var e = Entry(id); return e != null ? List.Effective(e) : null; }
        // Replacing the queue (load, clear) loses something only when it has unsaved entries.
        public bool NeedsReplaceWarning => Dirty && Count > 0;

        int Insert(MapListEntry e, int at)
        {
            int id = ++nextId;
            if (at < 0 || at > Count) at = Count;
            List.Entries.Insert(at, e);
            ids.Insert(at, id);
            Dirty = true;
            return id;
        }

        // A new queue's defaults are a copy of the draft at the moment the first map goes in (as MapList.Create).
        void EnsureDefaults(MatchSettings draft)
        {
            if (HasDefaults) return;
            List.Defaults = (draft ?? new MatchSettings()).Clone();
            HasDefaults = true;
        }

        // ADD TO QUEUE: a pinned copy of the configured draft (every setting is the entry's own, so later draft or
        // queue-default changes never reach it).
        public int AddDraft(string map, MatchSettings draft)
        {
            EnsureDefaults(draft);
            return Insert(new MapListEntry { Map = map, Over = (draft ?? new MatchSettings()).Clone() }, -1);
        }

        // ADD MAPS: plain entries that play with the queue defaults. Returns the new ids in order.
        public List<int> AddMaps(IEnumerable<string> maps, MatchSettings draft)
        {
            EnsureDefaults(draft);
            var r = new List<int>();
            foreach (var m in maps) if (!string.IsNullOrEmpty(m)) r.Add(Insert(new MapListEntry { Map = m }, -1));
            return r;
        }

        // Removes an entry; returns the id to focus next (the one that took its place, else the one before; 0 = empty).
        public int Remove(int id)
        {
            int i = ids.IndexOf(id);
            if (i < 0) return 0;
            undoEntry = List.Entries[i]; undoId = id; undoIndex = i;
            List.Entries.RemoveAt(i); ids.RemoveAt(i);
            Dirty = true;
            if (Count == 0) return 0;
            return ids[Math.Min(i, Count - 1)];
        }

        // UX-03b: Undo the last removal (Nick 12 Dec: welcome if straightforward). The entry comes back at its old
        // position with its old id, so focus and edit identity survive. Anything that replaces the list forgets it.
        MapListEntry undoEntry; int undoId, undoIndex;
        public bool CanUndo => undoEntry != null && !ids.Contains(undoId);
        public int UndoRemove()
        {
            if (!CanUndo) return 0;
            int at = Math.Max(0, Math.Min(Count, undoIndex));
            List.Entries.Insert(at, undoEntry); ids.Insert(at, undoId);
            int id = undoId;
            undoEntry = null; undoId = 0;
            Dirty = true;
            return id;
        }
        void ForgetUndo() { undoEntry = null; undoId = 0; }

        // Moves an entry to a new position (clamped); its id stays, so focus follows it.
        public bool Move(int id, int to)
        {
            int i = ids.IndexOf(id);
            if (i < 0) return false;
            to = Math.Max(0, Math.Min(Count - 1, to));
            if (to == i) return false;
            var e = List.Entries[i];
            List.Entries.RemoveAt(i); ids.RemoveAt(i);
            List.Entries.Insert(to, e); ids.Insert(to, id);
            Dirty = true;
            return true;
        }

        // A separate copy right after the original (a repeated map is a valid separate entry).
        public int Duplicate(int id)
        {
            int i = ids.IndexOf(id);
            return i < 0 ? 0 : Insert(List.Entries[i].Clone(), i + 1);
        }

        public void Clear()
        {
            List = new MapList();
            ids.Clear(); ForgetUndo();
            LoadedFrom = null; HasDefaults = false; Dirty = false;
        }

        // LOAD LIST: a copy of the saved list; nothing links back to the file.
        public void Load(MapList saved)
        {
            var c = saved.Clone();
            c.File = null;
            List = new MapList { Name = c.Name, Version = c.Version, Defaults = c.Defaults, Shuffle = c.Shuffle, Repeat = c.Repeat, Rules = c.Rules, Extra = c.Extra };
            ids.Clear(); ForgetUndo();
            foreach (var e in c.Entries) { List.Entries.Add(e); ids.Add(++nextId); }
            LoadedFrom = saved.Name; HasDefaults = true; Dirty = false;
        }

        // SAVE AS NEW: the list to write (no file yet, MapLists.Save picks a free file name).
        public MapList SaveAs(string name)
        {
            var l = Snapshot(name, null);
            LoadedFrom = name; Dirty = false;
            return l;
        }

        // UPDATE: the list to write over the saved one it was loaded from (same file and name).
        public MapList UpdateOf(MapList existing)
        {
            var l = Snapshot(existing.Name, existing.File);
            LoadedFrom = existing.Name; Dirty = false;
            return l;
        }

        MapList Snapshot(string name, string file)
        {
            var l = List.Clone();
            l.Name = name; l.File = file; l.Version = MapList.CurrentVersion;
            return l;
        }

        // What START QUEUE plays: exactly the queued entries.
        public MapList ToRun(string fallbackName)
        {
            var l = List.Clone();
            l.Name = !string.IsNullOrEmpty(LoadedFrom) ? LoadedFrom : fallbackName;
            l.File = null;
            return l;
        }

        // Playback settings (QUEUE SETTINGS) mark the queue changed like any other edit.
        public void SetShuffle(bool on) { if (List.Shuffle != on) { List.Shuffle = on; Dirty = true; } }
        public void SetRepeat(bool on) { if (List.Repeat != on) { List.Repeat = on; Dirty = true; } }
        public void SetRules(ListRules r) { List.Rules = r.Clone(); Dirty = true; }

        // ---------- edit sessions (EDITING MATCH N / EDITING QUEUE DEFAULTS) ----------
        public QueueEdit BeginEdit(int id)
        {
            if (id == 0) return new QueueEdit { Id = 0, Settings = List.Defaults.Clone() };
            var e = Entry(id);
            return e == null ? null : new QueueEdit { Id = id, Map = e.Map, Settings = List.Effective(e) };
        }

        // Save Changes: writes only that entry (or the defaults). Settings the edit didn't touch keep how they
        // were stored: an entry that followed the queue defaults still follows them for those settings.
        public bool Commit(QueueEdit ed)
        {
            if (ed == null) return false;
            if (ed.IsDefaults) { List.Defaults = ed.Settings.Clone(); HasDefaults = true; Dirty = true; return true; }
            var e = Entry(ed.Id);
            if (e == null) return false;   // removed meanwhile: nothing to save into
            var before = List.Effective(e);
            e.Over = MatchSettings.Merge(e.Over, MatchSettings.Diff(before, ed.Settings));
            if (!string.IsNullOrEmpty(ed.Map)) e.Map = ed.Map;
            Dirty = true;
            return true;
        }

        // An edit changed something compared with what is stored (for Save / Discard on leave).
        public bool EditChanged(QueueEdit ed)
        {
            if (ed == null) return false;
            var now = ed.IsDefaults ? List.Defaults : Effective(ed.Id);
            if (now == null) return false;
            if (!ed.IsDefaults && Entry(ed.Id).Map != ed.Map) return true;
            return MatchSettings.Diff(now, ed.Settings).OverrideCount > 0 || MatchSettings.Diff(ed.Settings, now).OverrideCount > 0;
        }

        // Entries whose map isn't installed (shown dimmed, skipped at launch, never substituted).
        public int Playable(Func<string, bool> installed) => List.Entries.Count(e => installed(e.Map));
    }
}
