// UX-04c (0.83.0, Controller First Proposal rev 2, visual 03): the list-based equipment browser used by the
// player's loadout picker (EquipmentBrowser) and the saved-preset slot picker (PresetSlotBrowser).
// Three panels: left COLLECTION (All / Favorites / Recent) + GAME TAGS (the game's own weapon tags), center a
// vertical list (thumbnail, name, source pack, state), right the focused item (art, real stats as label/value
// rows with units, what is equipped now, slot impact). Search, Source (Workshop / mod pack) and Sort are
// separate toolbar controls. Moving focus, searching and filtering never equip: only A / click / EQUIP does,
// once, through the host's OnPick. The team editor keeps the accepted grid (EquipmentView); both read the same
// EquipItems and EquipmentQuery (pure, tested) and the same WeaponPicker helpers (sprites, slot impact).
// Rows are pooled and re-bound (0.83.1, after 0.83.0 measured 113 rows at 120-470 ms and 600 at 740 ms when
// rebuilt from scratch); the timing log "[Equip] list" says what each rebuild costs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class EquipmentList
    {
        public Action<EquipItem> OnPick, OnSecondary;    // A / click / EQUIP; R3 / right-click (favorite)
        public Func<EquipItem, string> DetailNote;       // preset editing: "Not allowed for RAVEN" notes
        public string BaseContext = "";
        public string EquipVerb = "EQUIP";               // preset editing: "PUT IN PRESET"
        public string Footnote = "A equips  ·  browsing does not change equipment";
        public Text SubText;
        public Button EquipButton;                       // the host's primary action (label follows the focus)

        // Layout (reference pixels inside Body, 1080 high). Rail and details are fixed; the list takes the rest.
        const float RailW = 300f, DetailsW = 540f, RowH = 80f, RailRowH = 48f, ThumbW = 176f, Cap = 40f;
        float Gap => Tokens.Metrics.ColumnGap;

        List<EquipItem> items = new List<EquipItem>();
        List<string> tagOrder = new List<string>(), tags = new List<string>(), packs = new List<string>();
        string collection = EquipmentQuery.AllTab, tag = EquipmentQuery.AllTags, pack = EquipmentQuery.AllPacks, search = "";
        static EquipSort sort = EquipSort.Default;      // remembered for the session (the only filter kept between opens)
        bool showRestricted;
        EquipItem equippedItem, shown; bool shownAny;
        readonly Dictionary<GameObject, EquipItem> rows = new Dictionary<GameObject, EquipItem>();
        readonly Dictionary<GameObject, string> railRows = new Dictionary<GameObject, string>();   // "c:" collection, "t:" tag
        List<EquipItem> listed = new List<EquipItem>();

        RectTransform railContent, listContent;
        ScrollRect railScroll, listScroll;
        Text listCaption, listCount, searchLabel, packLabel, sortLabel;
        GameObject emptyBox, clearRow;
        Image detailImage;
        Text detailName, detailMeta, detailState, equippedName, impactLabel, impactText, compareText, footText;
        KitFacts facts;
        bool refocus;

        readonly KitScreen host;

        public EquipmentList(KitScreen host, Transform body, RectTransform toolbar)
        {
            this.host = host;
            searchLabel = HeaderControl(toolbar, "RF Search", 340, () => OpenSearch());
            packLabel = HeaderControl(toolbar, "RF Source", 300, () => CyclePack());
            sortLabel = HeaderControl(toolbar, "RF Sort", 240, () => CycleSort());

            // Left rail.
            var rail = Kit.Child("RF Equip Rail", body);
            Kit.Fill(rail, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(RailW, 0));
            Kit.Img(rail, Theme.Surface, true);
            railContent = Kit.VScroll(rail.transform, "Rail", out railScroll);
            Kit.Fill(railScroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Tokens.Space.M));
            Kit.VLayout(railContent, 4, 0);

            // Center list.
            var mid = Kit.Child("RF Equip List", body);
            Kit.Fill(mid, new Vector2(0, 0), new Vector2(1, 1), new Vector2(RailW + Gap, 0), new Vector2(-(DetailsW + Gap), 0));
            Kit.Img(mid, Theme.Surface, true);
            float p = Tokens.Space.L;
            listCaption = Kit.Label(mid.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(p, -Cap), new Vector2(0, 0));
            listCount = Kit.Label(mid.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -Cap), new Vector2(-p, 0));
            listContent = Kit.VScroll(mid.transform, "Rows", out listScroll);
            Kit.Fill(listScroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Cap));
            Kit.VLayout(listContent, Tokens.Metrics.CardGap, 4);

            BuildDetails(body);
        }

        static Text HeaderControl(RectTransform row, string name, float width, Action click)
        {
            var go = Kit.Child(name, row);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = width; le.minWidth = width;
            Kit.MakeCard(go, Theme.Surface).onClick.AddListener(() => click());
            var t = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.L, 0), new Vector2(-Tokens.Space.M, 0));
            t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        void BuildDetails(Transform body)
        {
            var dp = Kit.Child("RF Equip Details", body);
            Kit.Fill(dp, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-DetailsW, 0), Vector2.zero);
            Kit.Img(dp, Theme.Surface, true);
            var col = Kit.Child("Column", dp.transform);
            float pad = Tokens.Space.XL;
            Kit.Fill(col, Vector2.zero, Vector2.one, new Vector2(pad, pad + 30), new Vector2(-pad, -Tokens.Space.L));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.XS;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            Line(col, "FOCUSED ITEM", 26, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary);
            detailName = Line(col, "", 40, TS.Heading, FontStyle.Bold, Theme.TextPrimary);
            detailMeta = Line(col, "", 28, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            var pic = Kit.Child("Art", col.transform);
            pic.AddComponent<LayoutElement>().preferredHeight = 170;
            Kit.Img(pic, Theme.Thumbnail, true);
            var im = Kit.Child("Sprite", pic.transform);
            Kit.Fill(im, Vector2.zero, Vector2.one, new Vector2(24, 14), new Vector2(-24, -14));
            detailImage = Kit.Img(im, Theme.White(), false); detailImage.preserveAspect = true;
            detailState = Line(col, "", 30, TS.Secondary, FontStyle.Bold, Theme.Success);
            facts = KitControls.FactRows(col.transform, 32);
            Spacer(col, 8);
            Line(col, "CURRENTLY EQUIPPED", 24, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary);
            equippedName = Line(col, "", 30, TS.Body, FontStyle.Bold, Theme.TextPrimary);
            impactLabel = Line(col, "Slot impact", 24, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            impactText = Line(col, "", 30, TS.Secondary, FontStyle.Bold, Theme.Warning);
            compareText = Line(col, "", 46, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary);
            footText = Kit.Label(dp.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, Tokens.Space.L), new Vector2(-pad, Tokens.Space.L + 26));
        }

        static Text Line(GameObject col, string text, float h, int size, FontStyle style, Color c)
        {
            var go = Kit.Child("Line", col.transform);
            go.AddComponent<LayoutElement>().preferredHeight = h;
            var t = Kit.Txt(go, text, size, style, c, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;   // Truncate draws nothing if one line is taller
            return t;
        }

        static void Spacer(GameObject col, float h) { Kit.Child("Space", col.transform).AddComponent<LayoutElement>().preferredHeight = h; }

        // ---------- showing ----------
        public void Load(List<EquipItem> list, List<string> order)
        {
            var sw = Stopwatch.StartNew();
            items = list; tagOrder = order;
            equippedItem = items.FirstOrDefault(i => i.Equipped);
            search = ""; showRestricted = false; pack = EquipmentQuery.AllPacks;
            collection = EquipmentQuery.AllTab; tag = EquipmentQuery.AllTags;
            packs = EquipmentQuery.Packs(items);
            tags = EquipmentQuery.TagList(items, tagOrder);
            shownAny = false;
            railContent.anchoredPosition = Vector2.zero;   // 0.83.1 shots: the rail kept the last picker's scroll (COLLECTION hidden)
            Rebuild(null, true);
            LastOpenMs = sw.Elapsed.TotalMilliseconds;
        }

        public double LastOpenMs, LastRowsMs;
        public List<EquipItem> Items => items;
        public int RowCount => rows.Count;

        public void Rebuild(EquipItem keep, bool focusEquipped = false)
        {
            var sw = Stopwatch.StartNew();
            var focusRail = MenuNav.CurrentFocus != null && railRows.TryGetValue(MenuNav.CurrentFocus, out var railKey) ? railKey : null;
            float pos = listContent.anchoredPosition.y;
            if (!tags.Contains(tag)) tag = EquipmentQuery.AllTags;
            listed = EquipmentQuery.List(items, collection, tag, pack, search, sort, showRestricted);
            BuildRail();

            string grey = "<color=#" + Tokens.Colors.TextSecondary.ToString("X6") + ">";
            searchLabel.text = search.Length == 0 ? grey + "Search equipment</color>" : grey + "Search:</color> " + search;
            packLabel.text = grey + "Source:</color> " + (pack == EquipmentQuery.AllPacks ? "All packs" : pack);
            sortLabel.text = grey + "Sort:</color> " + EquipmentQuery.SortName(sort);
            listCaption.text = (collection != EquipmentQuery.AllTab ? EquipmentQuery.CollectionName(collection).ToUpperInvariant() + (tag != EquipmentQuery.AllTags ? "  ·  " : "") : "")
                + (tag != EquipmentQuery.AllTags ? tag.ToUpperInvariant() : collection == EquipmentQuery.AllTab ? "ALL EQUIPMENT" : "");
            listCount.text = EquipmentQuery.ItemsLine(listed);
            int restricted = EquipmentQuery.RestrictedCount(items);
            if (SubText != null) SubText.text = BaseContext + "  ·  " + EquipmentQuery.CountLine(EquipmentQuery.CollectionCount(items, EquipmentQuery.AllTab), restricted, showRestricted).Replace("weapon", "item");

            var rs = Stopwatch.StartNew();
            // 0.83.1: rows are pooled and re-bound (0.83.0 measured 113 rows at 120-470 ms when rebuilt from scratch).
            rows.Clear();
            if (emptyBox != null) { UnityEngine.Object.Destroy(emptyBox); emptyBox = null; }
            while (pool.Count < listed.Count) pool.Add(MakeRow());
            for (int i = 0; i < pool.Count; i++)
            {
                var r = pool[i];
                bool on = i < listed.Count;
                if (r.go.activeSelf != on) r.go.SetActive(on);
                if (!on) continue;
                Bind(r, listed[i]);
                rows[r.go] = listed[i];
            }
            bool filtered = EquipmentQuery.Filtered(collection, tag, pack, search);
            if (listed.Count == 0)
            {
                var e = EquipmentQuery.EmptyText(collection, tag, pack, search, showRestricted ? 0 : EquipmentQuery.List(items, collection, tag, pack, search, sort, true).Count(i => i.Restricted));
                emptyBox = KitControls.EmptyState(listContent, filtered ? EmptyKind.Filtered : EmptyKind.Empty, e[0], e[1], filtered ? "CLEAR FILTERS" : null, ClearFilters, IconId.ListFilter, 240);
                emptyBox.AddComponent<LayoutElement>().preferredHeight = 320;
            }
            // The equipped item hidden by the filters: a Clear filters row at the top of the list.
            bool hidden = listed.Count > 0 && filtered && EquipmentQuery.EquippedHidden(items, listed);
            if (hidden && clearRow == null) MakeClearRow();
            if (clearRow != null) { clearRow.SetActive(hidden); if (hidden) clearRow.transform.SetAsFirstSibling(); }
            LastRowsMs = rs.Elapsed.TotalMilliseconds;

            Canvas.ForceUpdateCanvases();
            listContent.anchoredPosition = new Vector2(0, keep != null || focusRail != null ? Mathf.Clamp(pos, 0, Mathf.Max(0, listContent.rect.height - listScroll.viewport.rect.height)) : 0);
            GameObject f = null;
            if (focusRail != null) f = railRows.FirstOrDefault(kv => kv.Value == focusRail).Key;
            if (f == null && keep != null) f = rows.FirstOrDefault(kv => kv.Value == keep).Key;
            if (f == null && focusEquipped && equippedItem != null) f = rows.FirstOrDefault(kv => kv.Value == equippedItem).Key;
            if (f == null) f = rows.FirstOrDefault(kv => !kv.Value.Nothing && !kv.Value.Restricted).Key ?? rows.Keys.FirstOrDefault();
            if (f == null && emptyBox != null) { var b = emptyBox.GetComponentInChildren<Button>(); if (b != null) f = b.gameObject; }
            if (f == null) f = railRows.FirstOrDefault(kv => kv.Value == "t:" + tag).Key;
            shownAny = false;
            Plugin.Log.LogInfo("[Equip] list " + listed.Count + " rows (" + items.Count + " items, " + tags.Count + " tags, " + packs.Count + " sources) built in " + LastRowsMs.ToString("0.0") + " ms, rebuild " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");
            if (Kit.Top != host) { refocus = true; return; }   // live search under the on-screen keyboard
            refocus = false;
            if (f != null)
            {
                MenuNav.RequestFocus(f);
                if (rows.ContainsKey(f)) Kit.ScrollTo(listScroll, (RectTransform)f.transform);
            }
        }

        void BuildRail()
        {
            Kit.Clear(railContent); railRows.Clear();
            RailCaption("COLLECTION");
            foreach (var c in EquipmentQuery.Collections)
            {
                string key = c;
                int n = EquipmentQuery.CollectionCount(items, c);
                RailRow("c:" + c, EquipmentQuery.CollectionName(c), c == EquipmentQuery.AllTab ? "" : n.ToString(), collection == c, () => { collection = key; Rebuild(null); });
            }
            var div = Kit.Child("Divider", railContent);
            div.AddComponent<LayoutElement>().preferredHeight = 17;
            var line = Kit.Child("Line", div.transform);
            Kit.Fill(line, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(Tokens.Space.S, 0), new Vector2(-Tokens.Space.S, 1));
            Kit.Img(line, Theme.Divider, false).raycastTarget = false;
            RailCaption("GAME TAGS");
            foreach (var t in tags)
            {
                string key = t;
                RailRow("t:" + t, t == EquipmentQuery.AllTags ? "All tags" : t, "", tag == t, () => { tag = key; Rebuild(null); });
            }
        }

        void RailCaption(string text)
        {
            var go = Kit.Child("Caption", railContent);
            go.AddComponent<LayoutElement>().preferredHeight = 34;
            Kit.Txt(go, text, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft).rectTransform.offsetMin = new Vector2(Tokens.Space.S, 6);
        }

        void RailRow(string key, string label, string count, bool selected, Action click)
        {
            var go = Kit.Child("RF Rail " + label, railContent);
            go.AddComponent<LayoutElement>().preferredHeight = RailRowH;
            var b = Kit.MakeCard(go, Theme.Surface);
            b.onClick.AddListener(() => click());
            var t = Kit.Label(go.transform, label, TS.Body, selected ? FontStyle.Bold : FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, 0), new Vector2(-84, 0));
            KitFitLabel.Attach(t);
            if (count.Length > 0)
                Kit.Label(go.transform, count, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-84, 0), new Vector2(-44, 0));
            Selection.Mark(go, selected, Theme.Surface, new Vector2(1, 0.5f), new Vector2(-10, 12));
            railRows[go] = key;
        }

        class Row
        {
            public GameObject go; public Image fill, pic, lockIcon; public Text name, source, state, star; public EquipItem item;
        }
        readonly List<Row> pool = new List<Row>();

        Row MakeRow()
        {
            var r = new Row();
            var go = r.go = Kit.Child("RF Equip Row", listContent);
            go.AddComponent<LayoutElement>().preferredHeight = RowH;
            var b = Kit.MakeCard(go, Theme.Interactive);
            r.fill = go.GetComponent<Image>();
            b.onClick.AddListener(() => Pick(r.item));
            go.AddComponent<KitRightClick>().action = () => { if (r.item != null && !r.item.Nothing && OnSecondary != null) OnSecondary(r.item); };

            // Thumbnail: the game's own 2D weapon picture on the Thumbnail backing.
            var th = Kit.Child("Thumb", go.transform);
            Kit.Fill(th, new Vector2(0, 0), new Vector2(0, 1), new Vector2(8, 8), new Vector2(8 + ThumbW, -8));
            Kit.Img(th, Theme.Thumbnail, true).raycastTarget = false;
            var pic = Kit.Child("Pic", th.transform);
            Kit.Fill(pic, Vector2.zero, Vector2.one, new Vector2(10, 6), new Vector2(-10, -6));
            r.pic = Kit.Img(pic, Theme.White(), false); r.pic.preserveAspect = true; r.pic.raycastTarget = false;

            float x = 8 + ThumbW + Tokens.Space.L;
            r.name = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(x, 0), new Vector2(-210, -6));
            KitFitLabel.Attach(r.name);
            r.source = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(x, 6), new Vector2(-210, -2));
            KitFitLabel.Attach(r.source);
            // State column: Equipped (green, with the Selected check) / why not allowed / preset note; star = favorite.
            r.state = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-250, 0), new Vector2(-50, 0));
            r.state.horizontalOverflow = HorizontalWrapMode.Wrap; r.state.verticalOverflow = VerticalWrapMode.Overflow;
            r.lockIcon = Icons.Place(go.transform, IconId.Lock, new Vector2(1, 0.5f), new Vector2(-30, 0), 20, Theme.Warning);
            r.star = Kit.Label(go.transform, "★", TS.ItemTitle, FontStyle.Normal, Theme.Accent, TextAnchor.MiddleCenter, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-44, 4), new Vector2(-14, 32));
            r.star.name = "Star";
            return r;
        }

        void Bind(Row r, EquipItem it)
        {
            r.item = it;
            r.go.name = it.Nothing ? "RF Equip NOTHING" : "RF Equip " + it.Name;
            Color fill = it.Restricted ? Theme.InteractiveDisabled : Theme.Interactive;
            r.pic.color = Theme.White(it.Restricted ? 0.3f : 1f);
            r.pic.sprite = it.Nothing ? WeaponPicker.NothingSprite : WeaponPicker.SpriteOf(it.Ref as Entry);
            r.pic.enabled = r.pic.sprite != null;
            r.name.text = it.Nothing ? "Nothing" : it.Name;
            r.name.color = it.Restricted ? Theme.TextDisabled : Theme.TextPrimary;
            r.source.text = it.Nothing ? "Leave the slot empty" : it.Pack;
            r.source.color = it.Restricted ? Theme.TextDisabled : Theme.TextSecondary;
            r.state.text = it.Restricted ? it.RestrictReason : it.Equipped ? "Equipped" : it.Note ?? "";
            r.state.color = it.Restricted ? Theme.Warning : it.Equipped ? Theme.Success : Theme.TextSecondary;
            if (r.lockIcon != null) r.lockIcon.enabled = it.Restricted;
            r.star.enabled = it.Favorite && !it.Nothing;
            Selection.Mark(r.go, it.Equipped, fill, Selection.TopRight, new Vector2(-10, -10));   // also sets the card fill
        }

        void MakeClearRow()
        {
            clearRow = Kit.Child("RF Equip Clear", listContent);
            clearRow.AddComponent<LayoutElement>().preferredHeight = 56;
            Kit.MakeCard(clearRow, Theme.Surface).onClick.AddListener(() => ClearFilters());
            Kit.Label(clearRow.transform, "The equipped item is hidden by the filters.  Clear filters", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        // ---------- actions (none of these equip) ----------
        public void Pick(EquipItem it)
        {
            if (it == null) return;
            if (it.Restricted) { Toast.Show(it.RestrictReason.ToUpperInvariant()); return; }
            OnPick?.Invoke(it);
        }

        public void ClearFilters()
        {
            collection = EquipmentQuery.AllTab; tag = EquipmentQuery.AllTags; pack = EquipmentQuery.AllPacks; search = "";
            Rebuild(equippedItem, true);
        }

        public void OpenSearch()
        {
            RenameBox.Show("Search equipment", search, s => { search = s ?? ""; Rebuild(null); }, 30, s => { search = s ?? ""; Rebuild(null); });
        }

        public void CyclePack()
        {
            if (packs.Count < 2) return;
            pack = packs[(packs.IndexOf(pack) + 1) % packs.Count];
            Rebuild(Focused());
        }

        public void CycleSort() { sort = EquipmentQuery.NextSort(sort); Rebuild(Focused()); }

        public void CycleTag(int dir)
        {
            if (tags.Count < 2) return;
            tag = tags[(tags.IndexOf(tag) + dir + tags.Count) % tags.Count];
            Rebuild(null);
        }

        public void ToggleRestricted()
        {
            if (EquipmentQuery.RestrictedCount(items) == 0) return;
            showRestricted = !showRestricted;
            Rebuild(Focused());
        }

        internal void SetFavorite(Entry e, bool fav)
        {
            var it = items.FirstOrDefault(i => i.Ref == e);
            if (it == null) return;
            it.Favorite = fav;
            Rebuild(Focused() ?? it);
        }

        public bool HasRestricted => EquipmentQuery.RestrictedCount(items) > 0;
        public bool ShowingRestricted => showRestricted;
        public bool HasPacks => packs.Count > 1;
        public bool HasTags => tags.Count > 1;
        public bool OnRail => MenuNav.CurrentFocus != null && railRows.ContainsKey(MenuNav.CurrentFocus);

        // What the EQUIP button acts on: the focused row, else the last one shown (the mouse left the list for the button).
        public EquipItem Current => Focused() ?? (shownAny ? shown : null);

        public EquipItem Focused()
        {
            var f = MenuNav.CurrentFocus;
            if (f == null) return null;
            for (var t = f.transform; t != null; t = t.parent) if (rows.TryGetValue(t.gameObject, out var it)) return it;
            return null;
        }

        public void Tick()
        {
            if (refocus && Kit.Top == host) Rebuild(Focused());
            UpdateDetails();
        }

        // ---------- details: the focused row, else what's equipped ----------
        void UpdateDetails()
        {
            var it = Focused() ?? (shownAny ? shown : null) ?? equippedItem;
            if (shownAny && it == shown) return;
            shown = it; shownAny = true;
            footText.text = Footnote;
            equippedName.text = equippedItem == null || equippedItem.Nothing ? "Nothing" : equippedItem.Name;
            if (EquipButton != null)
            {
                var lbl = EquipButton.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = it == null ? EquipVerb : it.Restricted ? "NOT ALLOWED" : EquipVerb + " " + (it.Nothing ? "NOTHING" : it.Name.ToUpperInvariant());
                EquipButton.interactable = it != null && !it.Restricted;
            }
            if (it == null) { detailName.text = ""; detailMeta.text = ""; detailState.text = ""; facts.Set(null); impactText.text = ""; compareText.text = ""; detailImage.enabled = false; return; }
            var e = it.Ref as Entry;
            var spr = it.Nothing ? WeaponPicker.NothingSprite : WeaponPicker.SpriteOf(e);
            detailImage.sprite = spr; detailImage.enabled = spr != null;
            detailImage.color = Theme.White(it.Restricted ? 0.4f : 1f);
            detailName.text = it.Nothing ? "Nothing" : it.Name;
            if (it.Nothing)
            {
                detailMeta.text = "Leave this slot empty";
                detailState.text = it.Equipped ? "Equipped" : ""; detailState.color = Theme.Success;
                facts.Set(null); compareText.text = "";
            }
            else
            {
                var meta = new List<string> { it.Pack };
                meta.AddRange(it.Tags);
                detailMeta.text = string.Join("  ·  ", meta.ToArray());
                var states = new List<string>();
                if (it.Restricted) states.Add(it.RestrictReason);
                else if (it.Equipped) states.Add("Equipped");
                if (DetailNote != null) { var n = DetailNote(it); if (!string.IsNullOrEmpty(n)) states.Add(n); }
                if (it.Favorite) states.Add("★ Favorite");
                detailState.text = string.Join("  ·  ", states.ToArray());
                detailState.color = it.Restricted ? Theme.Warning : it.Equipped ? Theme.Success : Theme.TextPrimary;
                var f = EquipmentQuery.Facts(it);
                if (f.Count == 0) { string k = "Stats"; f.Add(new KeyValuePair<string, string>(k, "this item lists none")); }
                facts.Set(f);
                compareText.text = EquipmentQuery.Compare(it, equippedItem);
            }
            string impact = it.Restricted ? "" : WeaponPicker.EffectLine(e);
            impactText.text = impact;
            impactLabel.gameObject.SetActive(impact.Length > 0);
            impactText.gameObject.SetActive(impact.Length > 0);
        }

        // ---------- capture tour fixtures (display only: in-memory flags, nothing is saved) ----------
        internal void TourState(string kind)
        {
            var real = items.Where(i => !i.Nothing).ToList();
            switch (kind)
            {
                case "tag":
                    if (tags.Count > 1) tag = tags[Mathf.Min(2, tags.Count - 1)];
                    break;
                case "search":
                    search = real.Count > 1 ? real[1].Name.Split(' ')[0] : "a";
                    break;
                case "source":
                    if (packs.Count > 2) pack = packs[2]; else if (packs.Count > 1) pack = packs[1];
                    break;
                case "favorites":
                    for (int i = 0; i < real.Count && i < 3; i++) real[i * 2 % real.Count].Favorite = true;
                    collection = EquipmentQuery.FavTab;
                    break;
                case "favorites-empty":
                    foreach (var i in real) i.Favorite = false;
                    collection = EquipmentQuery.FavTab;
                    break;
                case "recent":
                    for (int i = 0; i < real.Count && i < 4; i++) real[real.Count - 1 - i].RecentRank = i;
                    collection = EquipmentQuery.RecentTab;
                    break;
                case "empty":
                    search = "no such equipment";
                    break;
                case "restricted":
                    if (EquipmentQuery.RestrictedCount(items) == 0)
                        for (int i = 0; i < real.Count && i < 3; i++) { var r = real[real.Count - 1 - i]; if (r.Equipped) continue; r.Restricted = true; r.RestrictReason = "Not allowed for this team (sample)"; }
                    showRestricted = true;
                    Rebuild(null);
                    var rr = rows.FirstOrDefault(kv => kv.Value.Restricted).Key;
                    if (rr != null) { MenuNav.RequestFocus(rr); Kit.ScrollTo(listScroll, (RectTransform)rr.transform); }
                    return;
                case "large":
                    // Measurement fixture: the real items repeated to 600 rows (like a big Workshop library).
                    var big = new List<EquipItem>(items);
                    for (int n = 0; big.Count < 600 && real.Count > 0; n++)
                    {
                        var s = real[n % real.Count];
                        big.Add(new EquipItem { Name = s.Name + " #" + (n / real.Count + 2), Pack = "Sample pack " + (n % 7 + 1), Tags = new List<string>(s.Tags), Order = 1000 + n, Ref = s.Ref, Damage = s.Damage, FireRate = s.FireRate, Magazine = s.Magazine, Reload = s.Reload, Zoom = s.Zoom, Pellets = s.Pellets, Auto = s.Auto });
                    }
                    var sw = Stopwatch.StartNew();
                    items = big; packs = EquipmentQuery.Packs(items); tags = EquipmentQuery.TagList(items, tagOrder);
                    Rebuild(null, true);
                    Plugin.Log.LogInfo("[Equip] large fixture: " + items.Count + " items, " + rows.Count + " rows, rows " + LastRowsMs.ToString("0.0") + " ms, total " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");
                    sw = Stopwatch.StartNew();
                    Rebuild(null, true);   // the same list again, rows already pooled (what every later open costs)
                    Plugin.Log.LogInfo("[Equip] large fixture warm: " + rows.Count + " rows re-bound in " + LastRowsMs.ToString("0.0") + " ms, total " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");
                    return;
                case "large-gear":
                    var lg = rows.FirstOrDefault(kv => kv.Value.Ref is Entry en && en.slot == WeaponManager.WeaponSlot.LargeGear).Key;
                    if (lg != null) { MenuNav.RequestFocus(lg); Kit.ScrollTo(listScroll, (RectTransform)lg.transform); }
                    else Plugin.Log.LogInfo("[Equip] tour: no large gear in this list");
                    return;
                case "filter-hides-equipped":
                    if (equippedItem != null && !equippedItem.Nothing) { var other = tags.FirstOrDefault(t => t != EquipmentQuery.AllTags && !equippedItem.Tags.Contains(t)); if (other != null) tag = other; }
                    break;
            }
            Rebuild(null);
        }

        // Timing line the review reads ("[Equip] open").
        internal void LogOpen(string slot, double buildMs)
        {
            Plugin.Log.LogInfo("[Equip] open " + slot + ": " + items.Count + " items (" + (packs.Count - 1) + " sources, " + (tags.Count - 1) + " tags), items " + buildMs.ToString("0.0") + " ms, view " + LastOpenMs.ToString("0.0") + " ms (rows " + LastRowsMs.ToString("0.0") + " ms)");
        }
    }
}
