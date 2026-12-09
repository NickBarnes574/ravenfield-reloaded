// Milestone 01 (FE-03/FE-04, v0.68.2, mocks 02/03/06/07/08): the MATCH QUEUE column of the Match screen.
// Numbered rows (thumbnail, map, effective mode and time of day), ADD MAPS, LOAD LIST / SAVE LIST and the
// Queue settings card. The data is MatchScreen.Queue (QueueModel.cs, in memory for the game session): nothing
// here writes a saved list except an explicit Save as new / Update / Rename / Delete. Rows are re-bound, never
// rebuilt, and are found by entry id, so focus survives reorders and removals.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class QueueColumn
    {
        readonly KitScreen owner;
        readonly Action changed;            // queue changed: the screen refreshes its footer
        WorkingQueue Q => MatchScreen.Queue;
        public KitList Rows;
        public GameObject AddMapsBtn, LoadBtn, SaveBtn, SettingsCard, EmptyCard;
        Text count, settingsSub;
        int grabbed;                        // entry id being moved (0 = none)
        readonly Queue<KeyValuePair<Image, string>> thumbs = new Queue<KeyValuePair<Image, string>>();
        const float RowH = 88f, BtnH = 64f, CardH = 104f;   // as the old Map Lists rows; buttons = settings row height + 8

        public QueueColumn(KitScreen owner, Transform col, Action changed)
        {
            this.owner = owner; this.changed = changed;
            Kit.Label(col, "MATCH QUEUE", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            count = Kit.Label(col, "", TS.SectionLabel, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -30), new Vector2(-4, 0));

            // Bottom block (fixed): ADD MAPS, LOAD | SAVE, Queue settings.
            float gap = Tokens.Metrics.CardGap;
            float bottom = CardH + BtnH * 2 + gap * 3;
            SettingsCard = Kit.Child("RF Queue Settings", col);
            Kit.Fill(SettingsCard, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, CardH));
            Kit.MakeCard(SettingsCard, Theme.Interactive).onClick.AddListener(() => G(OpenSettings));
            Kit.Label(SettingsCard.transform, "Queue settings", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(24, 0), new Vector2(-48, -6));
            settingsSub = Kit.Label(SettingsCard.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(24, 6), new Vector2(-48, -4));
            Kit.Label(SettingsCard.transform, "›", TS.Heading, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-48, 0), new Vector2(-20, 0));

            var lr = Kit.Child("List Buttons", col);
            Kit.Fill(lr, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, CardH + gap), new Vector2(0, CardH + gap + BtnH));
            var hl = lr.AddComponent<HorizontalLayoutGroup>(); hl.spacing = gap; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            LoadBtn = Kit.Button(lr.transform, "LOAD LIST", Kit.Style.Secondary, () => G(LoadList), 100).gameObject;
            SaveBtn = Kit.Button(lr.transform, "SAVE LIST", Kit.Style.Secondary, () => G(SaveList), 100).gameObject;

            AddMapsBtn = Kit.Child("RF Add Maps", col);
            Kit.Fill(AddMapsBtn, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, CardH + BtnH + gap * 2), new Vector2(0, bottom));
            Kit.MakeCard(AddMapsBtn, Theme.Interactive).onClick.AddListener(() => G(AddMaps));
            Kit.Label(AddMapsBtn.transform, "+  ADD MAPS", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // The entries scroll between the caption and the bottom block.
            Rows = new KitList(col, "Queue", gap, CreateRow, BindRow);
            Kit.Fill(Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(0, bottom + gap), new Vector2(0, -40));
            EmptyCard = Kit.Child("Empty", col);
            Kit.Fill(EmptyCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -40 - 132), new Vector2(0, -40));
            Kit.Img(EmptyCard, Theme.Surface, true);
            var et = Kit.Label(EmptyCard.transform, "No matches queued.\nADD TO QUEUE adds the match you set up; ADD MAPS adds several with the queue defaults.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(24, 12), new Vector2(-24, -12));
            et.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        // ---------- rows ----------
        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Queue Entry", parent);
            go.AddComponent<LayoutElement>().preferredHeight = RowH;
            var b = Kit.MakeCard(go, Theme.Interactive);
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(0, 1), new Vector2(4, 0), new Vector2(52, 0)).name = "Num";
            var thumb = Kit.Picture(go.transform, new Vector2(56, 10), new Vector2(176, -10), new Vector2(0, 0), new Vector2(0, 1));
            thumb.transform.parent.name = "Thumb";
            var name = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(192, 0), new Vector2(-40, -6));
            name.name = "Map"; name.horizontalOverflow = HorizontalWrapMode.Wrap; name.resizeTextForBestFit = true; name.resizeTextMinSize = TS.SmallStatus; name.resizeTextMaxSize = TS.ItemTitle;
            var sub = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(192, 6), new Vector2(-40, -2));
            sub.name = "Sub"; sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            Kit.Label(go.transform, "›", TS.Heading, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-40, 0), new Vector2(-16, 0)).name = "Chevron";
            b.onClick.AddListener(() => { int id = IdOf(go); if (id == 0) return; if (grabbed != 0) { Drop(); return; } Edit(id); });   // Edit guards itself
            go.AddComponent<KitRightClick>().action = () => { int id = IdOf(go); if (id != 0) G(() => More(id)); };
            return go;
        }

        int IdOf(GameObject go) => Q.IdAt(Rows.IndexOf(go));

        // Queue actions end an in-place edit first (asking when it changed something).
        static void G(Action a) => MatchScreen.Instance.Guard(a);
        public int FocusedId(GameObject focus) => Q.IdAt(Rows.IndexOf(focus));

        void BindRow(GameObject go, int i)
        {
            int id = Q.IdAt(i);
            var e = Q.Entry(id);
            if (e == null) return;
            var map = Lookup.Map(e.Map);
            go.transform.Find("Num").GetComponent<Text>().text = (i + 1).ToString();
            var name = go.transform.Find("Map").GetComponent<Text>();
            name.text = Lookup.MapName(e.Map);
            name.color = map != null ? Theme.TextPrimary : Theme.TextDisabled;
            var sub = go.transform.Find("Sub").GetComponent<Text>();
            sub.text = id == grabbed ? "MOVING  ·  ↑ ↓ then A" : map == null ? "Not installed  ·  skipped" : Summary(e.Map, Q.Effective(id));
            sub.color = id == grabbed ? Theme.TextPrimary : Theme.TextSecondary;
            var fill = id == grabbed ? Theme.InteractiveSelected : Theme.Interactive;   // moving: neutral, says MOVING
            go.GetComponent<Image>().color = fill;
            Selection.Mark(go, id == MatchScreen.EditingId, fill);   // the entry being edited: confirmed selection (green)
            thumbs.Enqueue(new KeyValuePair<Image, string>(go.transform.Find("Thumb/Pic").GetComponent<Image>(), e.Map));
        }

        // "Spec Ops · Day" (mock 03): the effective mode and time of day; scripted maps play their own mode.
        public static string Summary(string scene, MatchSettings eff)
        {
            if (Lookup.Scripted(scene)) return "Map's own mode";
            string mode = eff.Mode ?? (GameManager.GetDefaultGameMode() != null ? GameManager.GetDefaultGameMode().name : "");
            return mode + "  ·  " + ((eff.Night ?? false) ? "Night" : "Day");
        }

        public void Refresh()
        {
            Rows.SetCount(Q.Count);
            bool empty = Q.Empty;
            EmptyCard.SetActive(empty);
            count.text = empty ? "" : Q.Count + (Q.Count == 1 ? " match" : " matches") + (Q.Dirty ? "  ·  unsaved" : "") + (Q.LoadedFrom != null ? "  ·  " + Q.LoadedFrom : "");
            var l = Q.List;
            var parts = new List<string> { MapLists.AutoAdvance ? "Auto-advance on" : "Auto-advance off", l.Shuffle ? "Shuffled" : "Play in order" };
            if (l.Repeat) parts.Add("Repeat");
            settingsSub.text = string.Join("  ·  ", parts.ToArray());
            SaveBtn.GetComponent<Button>().interactable = !empty;
        }

        void Changed(int focusId)
        {
            Refresh();
            changed?.Invoke();
            if (focusId != 0) FocusId(focusId);
        }

        public void FocusId(int id)
        {
            int i = Q.IndexOf(id);
            if (i >= 0) Rows.Focus(i);
            else if (Q.Empty) MenuNav.RequestFocus(AddMapsBtn);
        }

        public void FocusFirst() { if (!Q.Empty) Rows.Focus(0); else MenuNav.RequestFocus(AddMapsBtn); }

        // ---------- actions ----------
        public void AddDraft(string map, MatchSettings draft)
        {
            if (Lookup.Map(map) == null) { Toast.Show("Choose a map first"); return; }
            int id = Q.AddDraft(map, draft);
            Changed(0);
            Rows.Focus(Q.IndexOf(id));   // scrolls the new entry into view
            Toast.Show("Queued " + Lookup.MapName(map) + " as match " + Q.Count);
        }

        void AddMaps()
        {
            var draft = MatchScreen.Draft;
            var defs = Q.HasDefaults ? Q.List.Defaults : draft;
            string line = "For: Match queue  ·  adds new matches with the queue defaults (" + (defs != null ? Summary("", defs) : "") + ")  ·  the standalone match doesn't change";
            MapBrowser.Show("ADD MAPS", line, true, maps =>
            {
                if (maps.Count == 0) return;
                var ids = Q.AddMaps(maps.Select(m => m.sceneName), draft);
                Changed(ids.Count > 0 ? ids[0] : 0);
                Toast.Show(maps.Count == 1 ? "Queued " + Lookup.MapName(maps[0]) : "Queued " + maps.Count + " maps");
            }, null, () => MenuNav.RequestFocus(AddMapsBtn));
        }

        // A on a row (v0.68.3): edit it in place in the Match Settings column; Save Changes / Cancel.
        void Edit(int id)
        {
            if (Q.Entry(id) == null) return;
            if (MatchScreen.EditingId == id) { MatchScreen.Instance.BeginEdit(id); return; }
            G(() => MatchScreen.Instance.BeginEdit(id));
        }

        public void Remove(int id)
        {
            var e = Q.Entry(id);
            if (e == null) return;
            string name = Lookup.MapName(e.Map);
            int next = Q.Remove(id);
            if (grabbed == id) grabbed = 0;
            Changed(next);
            Toast.Show("Removed " + name);
        }

        void Grab(int id) { grabbed = id; Rows.Refresh(); }
        public void Drop() { if (grabbed == 0) return; int id = grabbed; grabbed = 0; Rows.Refresh(); FocusId(id); }

        void MoveBy(int id, int d)
        {
            if (Q.Move(id, Q.IndexOf(id) + d)) Changed(id);
        }

        void More(int id)
        {
            var e = Q.Entry(id);
            int i = Q.IndexOf(id);
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Edit settings", () => Edit(id)),
                new KeyValuePair<string, Action>("Change map", () => MapBrowser.Show("CHOOSE MAP", "For: match " + (Q.IndexOf(id) + 1) + " in the queue  ·  replaces only its map, its settings stay", false, maps =>
                {
                    if (maps.Count == 0 || Q.Entry(id) == null) return;
                    Q.Entry(id).Map = maps[0].sceneName; Q.Dirty = true; Changed(id);
                }, e.Map, () => FocusId(id), "REPLACE MAP")),
                new KeyValuePair<string, Action>("Move", () => { Grab(id); FocusId(id); }),
            };
            if (i > 0) items.Add(new KeyValuePair<string, Action>("Move to top", () => { if (Q.Move(id, 0)) Changed(id); }));
            if (i < Q.Count - 1) items.Add(new KeyValuePair<string, Action>("Move to bottom", () => { if (Q.Move(id, Q.Count - 1)) Changed(id); }));
            items.Add(new KeyValuePair<string, Action>("Duplicate", () => { int d = Q.Duplicate(id); Changed(d); }));
            items.Add(new KeyValuePair<string, Action>("Remove from queue", () => Remove(id)));
            ActionMenu.Show(Lookup.MapName(e.Map), items);
        }

        // ---------- saved lists (mocks 06, 07) ----------
        static string Line(MapList l) => l.Entries.Count + (l.Entries.Count == 1 ? " match" : " matches") + "  ·  " + (l.Shuffle ? "Shuffle" : "In order");

        void LoadList()
        {
            var lists = MapLists.LoadAll();
            var items = new List<KeyValuePair<string, Action>>();
            foreach (var l in lists)
            {
                var ll = l;
                items.Add(new KeyValuePair<string, Action>(l.Name + "   ·   " + Line(l), () => ConfirmReplace(() => Load(ll))));
            }
            items.Add(new KeyValuePair<string, Action>("Import a list from the clipboard", () => ConfirmReplace(Import)));
            if (lists.Count > 0) items.Add(new KeyValuePair<string, Action>("Manage saved lists...", () => Manage(lists)));
            if (!Q.Empty) items.Add(new KeyValuePair<string, Action>("Clear the queue", () => ConfirmReplace(() => { Q.Clear(); Changed(0); MenuNav.RequestFocus(AddMapsBtn); })));
            ActionMenu.Show("LOAD MAP LIST", lists.Count == 0 ? "No saved lists yet. SAVE LIST keeps the queue as one." : "Replace the working queue with a copy of a saved list. The saved list itself doesn't change.", items);
        }

        void ConfirmReplace(Action then)
        {
            if (!Q.NeedsReplaceWarning) { then(); return; }
            ActionMenu.Show("Replace the queue?", "The queue has unsaved changes. They will be replaced.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Replace", then),
            });
        }

        void Load(MapList l)
        {
            Q.Load(l);
            MapLists.LastList = l.Name;
            int missing = Q.Count - Q.Playable(s => Lookup.Map(s) != null);
            Changed(0);
            FocusFirst();
            Toast.Show("Loaded " + l.Name + (missing > 0 ? "  ·  " + missing + " not installed (skipped)" : ""));
        }

        void Import()
        {
            var l = MapLists.FromText(GUIUtility.systemCopyBuffer ?? "");
            if (l == null || l.Entries.Count == 0) { Toast.Show("No map list on the clipboard"); return; }
            Q.Load(l);
            Q.LoadedFrom = null; Q.Dirty = true;   // not saved anywhere yet
            Changed(0); FocusFirst();
            Toast.Show("Imported " + l.Name + "  ·  SAVE LIST keeps it");
        }

        void SaveList()
        {
            if (Q.Empty) { Toast.Show("Add matches to the queue first"); return; }
            var lists = MapLists.LoadAll();
            var loaded = Q.LoadedFrom != null ? lists.FirstOrDefault(l => l.Name == Q.LoadedFrom) : null;
            if (loaded == null) { SaveAsNew(lists); return; }
            ActionMenu.Show("SAVE MAP LIST", "Saved lists change only here.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Update " + loaded.Name, () => Update(loaded, lists)),
                new KeyValuePair<string, Action>("Save as a new list...", () => SaveAsNew(lists)),
                new KeyValuePair<string, Action>("Cancel", null),
            });
        }

        void SaveAsNew(List<MapList> lists)
        {
            int n = 1; while (lists.Any(x => x.Name == "Map list " + n)) n++;
            string suggest = Q.LoadedFrom != null ? Q.LoadedFrom + " copy" : "Map list " + n;
            RenameBox.Show("Name the new map list", suggest, name =>
            {
                if (string.IsNullOrEmpty(name)) return;
                var clash = lists.FirstOrDefault(x => x.Name == name);
                if (clash == null) { Write(Q.SaveAs(name), lists, "Saved " + name); return; }
                // Never overwrite silently: replace it on purpose, or keep both.
                int k = 2; while (lists.Any(x => x.Name == name + " " + k)) k++;
                string other = name + " " + k;
                ActionMenu.Show("A list named " + name + " exists", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Save as " + other, () => Write(Q.SaveAs(other), lists, "Saved " + other)),
                    new KeyValuePair<string, Action>("Replace " + name, () => Update(clash, lists)),
                    new KeyValuePair<string, Action>("Cancel", null),
                });
            });
        }

        void Update(MapList existing, List<MapList> lists) => Write(Q.UpdateOf(existing), lists, "Updated " + existing.Name);

        void Write(MapList l, List<MapList> lists, string toast)
        {
            MapLists.Save(l, lists);
            MapLists.LastList = l.Name;
            Changed(0);
            Toast.Show(toast);
        }

        void Manage(List<MapList> lists)
        {
            var items = lists.Select(l => new KeyValuePair<string, Action>(l.Name + "   ·   " + Line(l), () =>
            {
                var ll = l;
                ActionMenu.Show(ll.Name, new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Rename", () => RenameBox.Show("Rename map list", ll.Name, s =>
                    {
                        if (string.IsNullOrEmpty(s) || s == ll.Name) return;
                        if (lists.Any(x => x != ll && x.Name == s)) { Toast.Show("A list named " + s + " exists"); return; }
                        bool wasLoaded = Q.LoadedFrom == ll.Name;
                        string old = ll.Name; ll.Name = s; MapLists.Save(ll, lists);
                        if (wasLoaded) Q.LoadedFrom = s;
                        if (MapLists.LastList == old) MapLists.LastList = s;
                        Refresh(); Toast.Show("Renamed to " + s);
                    })),
                    new KeyValuePair<string, Action>("Copy to clipboard (to share)", () => { GUIUtility.systemCopyBuffer = MapLists.ToText(ll); Toast.Show("Copied " + ll.Name); }),
                    new KeyValuePair<string, Action>("Delete...", () => ActionMenu.Show("Delete " + ll.Name + "?", "The saved list is removed. The working queue keeps its copy.", new List<KeyValuePair<string, Action>>
                    {
                        new KeyValuePair<string, Action>("Cancel", null),
                        new KeyValuePair<string, Action>("Delete " + ll.Name, () =>
                        {
                            MapLists.Delete(ll);
                            if (Q.LoadedFrom == ll.Name) { Q.LoadedFrom = null; Q.Dirty = true; }
                            Refresh(); Toast.Show("Deleted " + ll.Name);
                        }),
                    })),
                });
            })).ToList();
            ActionMenu.Show("SAVED MAP LISTS", items);
        }

        // ---------- queue settings (mock 08): the list's real playback options and after-match rules ----------
        void OpenSettings()
        {
            // "Defaults for added maps" uses the same in-place edit as a queued match (EDITING QUEUE DEFAULTS).
            MapListSettings.Show(Q.List, () => { Q.Dirty = true; Refresh(); changed?.Invoke(); }, false,
                () => { MapListSettings.Instance.Close(); MatchScreen.Instance.BeginEdit(0); });
        }

        // ---------- input ----------
        public bool Owns(GameObject focus) => Rows.IndexOf(focus) >= 0 || focus == AddMapsBtn || focus == LoadBtn || focus == SaveBtn || focus == SettingsCard;
        public bool Moving => grabbed != 0;

        // Returns true when the press was used.
        public bool OnInput(Gamepad pad, GameObject focus)
        {
            int id = FocusedId(focus);
            if (grabbed != 0)
            {
                // A drops through the row's click (so it can't also open the editor); Y and B drop here.
                if (pad.Pressed(Btn.Y) || pad.Pressed(Btn.B)) { Drop(); return true; }
                return false;
            }
            if (id == 0) return false;
            if (pad.Pressed(Btn.X)) { G(() => Remove(id)); return true; }
            if (pad.Pressed(Btn.Y)) { G(() => Grab(id)); return true; }
            if (pad.Pressed(Btn.Back)) { G(() => More(id)); return true; }
            return false;
        }

        // D-pad up/down while moving an entry moves it.
        public bool OnDirection(Vector2 d)
        {
            if (grabbed == 0 || Mathf.Abs(d.y) < 0.5f) return false;
            MoveBy(grabbed, d.y > 0 ? -1 : 1);
            return true;
        }

        public void Tick()
        {
            for (int n = 0; n < 4 && thumbs.Count > 0; n++)
            {
                var kv = thumbs.Dequeue();
                if (kv.Key == null) continue;
                var m = Lookup.Map(kv.Value);
                try { Kit.SetPicture(kv.Key, m != null ? m.GetOrLoadImage() : null); } catch { }
            }
            if (Kit.Top != owner) return;
            // Keyboard: Ctrl+Up/Down moves the focused entry (Delete = X removes, see UiInput).
            int id = FocusedId(MenuNav.CurrentFocus);
            if (id != 0 && !MatchScreen.Editing && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                if (Input.GetKeyDown(KeyCode.UpArrow)) MoveBy(id, -1);
                else if (Input.GetKeyDown(KeyCode.DownArrow)) MoveBy(id, 1);
            }
        }

        public void ClearThumbs() => thumbs.Clear();

        public bool Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (grabbed != 0)
            {
                p.Add(new KeyValuePair<string, string>("DUp DDown", "Move"));
                p.Add(new KeyValuePair<string, string>("A", "Drop"));
                return true;
            }
            if (FocusedId(focus) != 0)
            {
                p.Add(new KeyValuePair<string, string>("A", "Edit"));
                p.Add(new KeyValuePair<string, string>("X", "Remove"));
                p.Add(new KeyValuePair<string, string>("Y", "Move"));
                p.Add(new KeyValuePair<string, string>("View", "More"));
                return true;
            }
            if (Owns(focus)) { p.Add(new KeyValuePair<string, string>("A", "Select")); return true; }
            return false;
        }
    }
}
