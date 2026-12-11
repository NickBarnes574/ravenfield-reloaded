// Milestone 01 (FE-03/FE-04, v0.68.2, mocks 02/03/06/07/08): the MATCH QUEUE column of the Match screen.
// Numbered rows (thumbnail, map, effective mode and time of day) and the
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
        public GameObject SettingsCard, EmptyCard;
        Text count, settingsSub;
        int grabbed;                        // entry id being moved (0 = none)
        readonly Queue<KeyValuePair<Image, string>> thumbs = new Queue<KeyValuePair<Image, string>>();
        const float RowH = 88f, BtnH = 64f, CardH = 104f;   // as the old Map Lists rows; buttons = settings row height + 8

        public QueueColumn(KitScreen owner, Transform col, Action changed)
        {
            this.owner = owner; this.changed = changed;
            Caption = Kit.Label(col, "MATCH QUEUE", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            count = Kit.Label(col, "", TS.SectionLabel, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -30), new Vector2(-4, 0));

            // Bottom block (fixed): LOAD | SAVE, Queue settings. (ADD MAPS removed v0.68.6: ADD TO QUEUE does it.)
            float gap = Tokens.Metrics.CardGap;
            float bottom = CardH + gap;   // LOAD / SAVE LIST removed v0.68.7 (Nick: noise he won't use)
            SettingsCard = Kit.Child("RF Queue Settings", col);
            Kit.Fill(SettingsCard, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, CardH));
            Kit.MakeCard(SettingsCard, Theme.Interactive).onClick.AddListener(() => G(OpenSettings));
            Kit.Label(SettingsCard.transform, "Queue settings", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(24, 0), new Vector2(-48, -6));
            settingsSub = Kit.Label(SettingsCard.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(24, 6), new Vector2(-48, -4));
            Kit.Label(SettingsCard.transform, "›", TS.Heading, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-48, 0), new Vector2(-20, 0));

            // The entries scroll between the caption and the bottom block.
            Rows = new KitList(col, "Queue", gap, CreateRow, BindRow);
            Kit.Fill(Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(0, bottom + gap), new Vector2(0, -40));
            // Empty state (mock 02): a drawn "list +" mark, a title and one line, centered on a surface card.
            EmptyCard = Kit.Child("Empty", col);
            Kit.Fill(EmptyCard, Vector2.zero, Vector2.one, new Vector2(0, bottom + gap), new Vector2(0, -40));
            Kit.Img(EmptyCard, Theme.Surface, true);
            var icon = Kit.Child("Icon", EmptyCard.transform);
            Kit.Fill(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-60, 70), new Vector2(60, 120));
            // Icon geometry: three list bars and a plus, 4 px strokes (drawn, so no new asset).
            for (int i = 0; i < 3; i++) Bar(icon.transform, 0, 14 + i * 17, 64, 4);
            Bar(icon.transform, 74, 26, 46, 4);     // plus, horizontal
            Bar(icon.transform, 95, 5, 4, 46);      // plus, vertical
            var et = Kit.Label(EmptyCard.transform, "No matches queued", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter,
                new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(24, 0), new Vector2(-24, 56));
            var eb = Kit.Label(EmptyCard.transform, "Add your configured match to play multiple maps in succession.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperCenter,
                new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(48, -70), new Vector2(-48, -8));
            eb.horizontalOverflow = HorizontalWrapMode.Wrap; eb.lineSpacing = 1.25f;
        }

        static void Bar(Transform parent, float x, float y, float w, float h)
        {
            var g = Kit.Child("Bar", parent);
            Kit.Fill(g, new Vector2(0, 0), new Vector2(0, 0), new Vector2(x, y), new Vector2(x + w, y + h));
            Kit.Img(g, Theme.TextSecondary, false);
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
            count.text = empty ? "0 matches" : Q.Count + (Q.Count == 1 ? " match" : " matches");
            var l = Q.List;
            var parts = new List<string> { MapLists.AutoAdvance ? "Auto-advance on" : "Auto-advance off", l.Shuffle ? "Shuffled" : "Play in order" };
            if (l.Repeat) parts.Add("Repeat");
            settingsSub.text = string.Join("  ·  ", parts.ToArray());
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
            else if (Q.Empty) MenuNav.RequestFocus(SettingsCard);
        }

        public void FocusFirst() { if (!Q.Empty) Rows.Focus(0); else MenuNav.RequestFocus(SettingsCard); }

        // ---------- actions ----------
        public void AddDraft(string map, MatchSettings draft)
        {
            if (Lookup.Map(map) == null) { Toast.Show("Choose a map first"); return; }
            int id = Q.AddDraft(map, draft);
            Changed(0);
            Rows.Focus(Q.IndexOf(id));   // scrolls the new entry into view
            Toast.Show("Queued " + Lookup.MapName(map) + " as match " + Q.Count);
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
            items.Add(new KeyValuePair<string, Action>("Clear the queue...", () => ActionMenu.Show("Clear the queue?", "All " + Q.Count + " queued matches are removed.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Clear the queue", () => { Q.Clear(); grabbed = 0; Changed(0); MenuNav.RequestFocus(SettingsCard); }),
            })));
            ActionMenu.Show(Lookup.MapName(e.Map), items);
        }

        // ---------- queue settings (mock 08): the list's real playback options and after-match rules ----------
        void OpenSettings()
        {
            MapListSettings.Show(Q.List, () => { Q.Dirty = true; Refresh(); changed?.Invoke(); }, false, null);
        }

        // ---------- input ----------
        public Text Caption;
        public bool Owns(GameObject focus) => Rows.IndexOf(focus) >= 0 || focus == SettingsCard;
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
