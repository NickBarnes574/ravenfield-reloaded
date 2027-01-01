// UX-04c (0.83.0, Controller First Proposal rev 2, visual 03): the list-based equipment browser used by the
// saved-preset slot picker (PresetSlotBrowser) and the vehicle lists. Your own loadout: LoadoutScreen.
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
        // UX-04c P2 (Nick 13 Dec): no device-specific "A equips" here; the footer prompts carry the real glyph.
        public string Footnote = "Browsing does not change your equipment";
        public Text SubText;
        public Button EquipButton;                       // the host's primary action (label follows the focus)

        // Layout (reference pixels inside Body, 1080 high). Rail and details are fixed; the list takes the rest.
        const float RailW = 300f, DetailsW = 540f, RowH = 80f, RailRowH = 48f, ThumbW = 176f, Cap = 40f;
        // Fixed COLLECTION block: caption 34 + 3 rows + divider 17 + GAME TAGS caption 34, 5 gaps of RailGap.
        const float RailGap = 4f, RailCapH = 34f, RailDivH = 17f, RailTopH = RailCapH * 2 + RailRowH * 3 + RailDivH + RailGap * 5;
        float Gap => Tokens.Metrics.ColumnGap;

        List<EquipItem> items = new List<EquipItem>();
        List<string> tagOrder = new List<string>(), tags = new List<string>(), packs = new List<string>();
        string collection = EquipmentQuery.AllTab, tag = EquipmentQuery.AllTags, pack = EquipmentQuery.AllPacks, search = "";
        EquipSort sort { get => Source.Sort; set => Source.Sort = value; }   // remembered per source for the session (the only filter kept between opens)
        bool showRestricted;
        EquipItem equippedItem, shown; bool shownAny;
        readonly Dictionary<GameObject, EquipItem> rows = new Dictionary<GameObject, EquipItem>();
        readonly Dictionary<GameObject, string> railRows = new Dictionary<GameObject, string>();   // "c:" collection, "t:" tag
        List<EquipItem> listed = new List<EquipItem>();
        HashSet<string> typeTags = new HashSet<string>();

        RectTransform railTop, railContent, listContent;   // railTop: COLLECTION (fixed), railContent: GAME TAGS (scrolls)
        ScrollRect railScroll, listScroll;
        Text listCaption, listCount, searchLabel, packLabel, sortLabel;
        GameObject emptyBox, clearRow;
        Image detailImage, detailBack;
        GameObject detailArt;
        Text detailName, detailMeta, detailState, equippedName, impactLabel, impactText, compareText, footText, currentCaption;
        // UX-V01c: one browser, several contexts (the vehicle SPAWN context names these lines differently).
        public void SetCaptions(string current, string impact) { if (currentCaption != null) currentCaption.text = current; if (impactLabel != null) impactLabel.text = impact; }
        public Func<EquipItem, bool> ImpactIsGood;   // true = the impact line reads as a positive result (TextPrimary), else Warning
        KitFacts facts;
        bool refocus;
        EquipItem lastList;           // the item of the last list row with focus (rail / header -> list returns here)
        string lastRail;              // the last rail row key with focus (list -> rail returns here)
        GameObject searchCtl;

        const float SearchW = 340f, SourceW = 300f, SortW = 240f, ToolGap = 6f;   // ToolGap = the spacing of KitScreen's TabRow
        readonly KitScreen host;
        // UX-V01b-1: what the list shows (weapons by default; vehicles use VehicleSource). Fixed at construction.
        public readonly IBrowserSource Source;
        BrowserWords W => Source.Words;

        public EquipmentList(KitScreen host, Transform body, RectTransform toolbar, IBrowserSource source = null)
        {
            this.host = host;
            Source = source ?? WeaponSource.Instance;
            searchLabel = HeaderControl(toolbar, "RF Search", SearchW, () => OpenSearch());
            searchCtl = searchLabel.transform.parent.gameObject;
            packLabel = HeaderControl(toolbar, "RF Source", SourceW, () => CyclePack());
            sortLabel = HeaderControl(toolbar, "RF Sort", SortW, () => CycleSort());

            // Left rail.
            var rail = Kit.Child("RF Equip Rail", body);
            Kit.Fill(rail, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(RailW, 0));
            KitHousing.Round(rail);
            // UX-04c P1 (Nick 13 Dec): All / Favorites / Recent stay visible; only GAME TAGS scrolls.
            var top = Kit.Child("RF Rail Collections", rail.transform);
            Kit.Fill(top, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Tokens.Space.M, -(Tokens.Space.M + RailTopH)), new Vector2(-Tokens.Space.M, -Tokens.Space.M));
            railTop = (RectTransform)top.transform;
            Kit.VLayout(railTop, RailGap, 0);
            railContent = Kit.VScroll(rail.transform, "Tags", out railScroll);
            Kit.Fill(railScroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -(Tokens.Space.M + RailTopH + RailGap)));
            Kit.VLayout(railContent, RailGap, 0);

            // Center list.
            var mid = Kit.Child("RF Equip List", body);
            Kit.Fill(mid, new Vector2(0, 0), new Vector2(1, 1), new Vector2(RailW + Gap, 0), new Vector2(-(DetailsW + Gap), 0));
            KitHousing.Round(mid);
            float p = Tokens.Space.L;
            listCaption = Kit.Label(mid.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(p, -Cap), new Vector2(0, 0));
            listCount = Kit.Label(mid.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -Cap), new Vector2(-p, 0));
            listContent = Kit.VScroll(mid.transform, "Rows", out listScroll);
            Kit.Fill(listScroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Cap));
            Kit.VLayout(listContent, Tokens.Metrics.CardGap, 4);

            BuildDetails(body);
        }

        // The subtitle ends before the search box: a long line shrinks (down to the smallest text size) instead of running
        // under it. Needed at 16:10 and at larger menu scales.
        public static void KeepClearOfToolbar(Text t)
        {
            var rt = t.rectTransform;
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMax = new Vector2(-(SearchW + SourceW + SortW + 2 * ToolGap + Tokens.Space.L), rt.offsetMax.y);
            t.resizeTextMaxSize = t.fontSize; t.resizeTextMinSize = TS.SmallStatus; t.resizeTextForBestFit = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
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
            KitHousing.Round(dp);
            var col = Kit.Child("Column", dp.transform);
            float pad = Tokens.Space.XL;
            Kit.Fill(col, Vector2.zero, Vector2.one, new Vector2(pad, pad + 30), new Vector2(-pad, -Tokens.Space.L));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.XS;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            Line(col, W.FocusCaption, 26, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary);
            detailName = Line(col, "", 40, TS.Heading, FontStyle.Bold, Theme.TextPrimary);
            detailMeta = Line(col, "", 28, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            detailMeta.GetComponent<LayoutElement>().preferredHeight = -1;   // V01b 0.85.0.99: a long source + types wrapped over the name
            var pic = detailArt = Kit.Child("Art", col.transform);
            var ple = pic.AddComponent<LayoutElement>(); ple.preferredHeight = 170;
            if (W.ArtFill) { ple.minHeight = 170; ple.flexibleHeight = 1; }   // 0.85.0.104 (Nick): vehicles are picture first
            detailBack = Kit.Img(pic, Theme.Thumbnail, true);
            var im = Kit.Child("Sprite", pic.transform);
            Kit.Fill(im, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            detailImage = Kit.Img(im, Theme.White(), false); detailImage.preserveAspect = true;
            detailState = Line(col, "", 30, TS.Secondary, FontStyle.Bold, Theme.Success);
            facts = KitControls.FactRows(col.transform, 32);
            Spacer(col, 8);
            currentCaption = Line(col, W.CurrentCaption, 24, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary);
            equippedName = Line(col, "", 30, TS.Body, FontStyle.Bold, Theme.TextPrimary);
            impactLabel = Line(col, W.ImpactCaption, 24, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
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
        public void Load(List<EquipItem> list, List<string> order) { Load(list, order, null); }

        // UX-V01b: the vehicle browser opens on the slot's own type tag (LB/RB then walk the other types).
        public void Load(List<EquipItem> list, List<string> order, string startTag)
        {
            var sw = Stopwatch.StartNew();
            items = list; tagOrder = order;
            equippedItem = items.FirstOrDefault(i => i.Equipped);
            search = ""; showRestricted = false; pack = EquipmentQuery.AllPacks;
            collection = EquipmentQuery.AllTab; tag = EquipmentQuery.AllTags;
            packs = EquipmentQuery.Packs(items);
            tags = EquipmentQuery.TagList(items, tagOrder);
            typeTags = EquipmentQuery.TypeTags(items);
            shownAny = false; lastList = null; lastRail = null;
            railContent.anchoredPosition = Vector2.zero;   // 0.83.1 shots: the rail kept the last picker's scroll (COLLECTION hidden)
            if (startTag != null && tags.Contains(startTag)) tag = startTag;
            Rebuild(null, true);
            OpenCreated = LastCreated;
            LastOpenMs = sw.Elapsed.TotalMilliseconds;
        }

        public double LastOpenMs, LastRowsMs;
        public int LastCreated, OpenCreated;              // rows created by the last rebuild / by the last Load
        public long PoolManagedBytes, PoolNativeBytes;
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
            searchLabel.text = search.Length == 0 ? grey + W.SearchPrompt + "</color>" : grey + "Search:</color> " + search;
            packLabel.text = grey + "Source:</color> " + (pack == EquipmentQuery.AllPacks ? "All packs" : pack);
            sortLabel.text = grey + "Sort:</color> " + EquipmentQuery.SortName(sort);
            listCaption.text = (collection != EquipmentQuery.AllTab ? EquipmentQuery.CollectionName(collection).ToUpperInvariant() + (tag != EquipmentQuery.AllTags ? "  ·  " : "") : "")
                + (tag != EquipmentQuery.AllTags ? tag.ToUpperInvariant() : collection == EquipmentQuery.AllTab ? W.AllCaption : "");
            listCount.text = EquipmentQuery.ItemsLine(listed);
            int restricted = EquipmentQuery.RestrictedCount(items);
            if (SubText != null) SubText.text = BaseContext + "  ·  " + EquipmentQuery.CountLine(EquipmentQuery.CollectionCount(items, EquipmentQuery.AllTab), restricted, showRestricted).Replace("weapon", W.Noun).Replace("hidden by team rules", W.HiddenRule).Replace("not allowed (shown dimmed)", W.ShownRule);

            var rs = Stopwatch.StartNew();
            // 0.83.1: rows are pooled and re-bound (0.83.0 measured 113 rows at 120-470 ms when rebuilt from scratch).
            rows.Clear();
            if (emptyBox != null) { UnityEngine.Object.Destroy(emptyBox); emptyBox = null; }
            // A new item list (another picker or slot): rows are handed out again in list order.
            if (!ReferenceEquals(boundItems, items)) { byItem.Clear(); boundItems = items; foreach (var r in pool) r.item = null; }
            int need = 0;
            foreach (var it in listed) if (!byItem.ContainsKey(it)) need++;
            int free = pool.Count(r => r.item == null);
            LastCreated = Math.Max(0, need - free);
            if (LastCreated > 0)
            {
                // Retained pool cost (Nick 13 Dec: document it where practical). Managed heap + Unity native
                // allocation deltas around row creation; approximate (other allocations in the same frame count too).
                long m0 = GC.GetTotalMemory(true), n0 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                for (int n = 0; n < LastCreated; n++) pool.Add(MakeRow());
                PoolManagedBytes += Math.Max(0, GC.GetTotalMemory(true) - m0);
                PoolNativeBytes += Math.Max(0, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() - n0);
            }
            int fi = 0;
            for (int i = 0; i < listed.Count; i++)
            {
                var it = listed[i];
                if (!byItem.TryGetValue(it, out var r))
                {
                    while (pool[fi].item != null) fi++;
                    r = pool[fi]; byItem[it] = r;
                }
                Bind(r, it);          // same item: Text/Selection setters are no-ops when nothing changed
                Show(r, true);
                if (r.go.transform.GetSiblingIndex() != i) r.go.transform.SetSiblingIndex(i);
                rows[r.go] = it;
            }
            foreach (var r in pool) if (r.item == null || !rows.ContainsKey(r.go)) Show(r, false);
            bool filtered = EquipmentQuery.Filtered(collection, tag, pack, search);
            if (listed.Count == 0)
            {
                var e = EquipmentQuery.EmptyText(collection, tag, pack, search, showRestricted ? 0 : EquipmentQuery.List(items, collection, tag, pack, search, sort, true).Count(i => i.Restricted), W.RecentHint);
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

        // 0.83.9 (F2): rail rows are pooled like the list rows. 0.83.8 measured ~140 ms whenever the rail was rebuilt
        // (another slot, or a favorite/recent count change), so the COLLECTION block is built once and tag rows are
        // re-bound in place; counts and the Selected marks are updated, nothing is destroyed.
        class RailItem { public GameObject go; public Text label, count; public string key; }
        readonly List<RailItem> collectionItems = new List<RailItem>(), tagItems = new List<RailItem>();
        readonly Dictionary<GameObject, Text> railLabels = new Dictionary<GameObject, Text>();

        void BuildRail()
        {
            if (collectionItems.Count == 0)
            {
                RailCaption(railTop, "COLLECTION");
                foreach (var c in EquipmentQuery.Collections) collectionItems.Add(RailRow(railTop, "c:" + c, EquipmentQuery.CollectionName(c), c != EquipmentQuery.AllTab));
                var div = Kit.Child("Divider", railTop);
                div.AddComponent<LayoutElement>().preferredHeight = RailDivH;
                var line = Kit.Child("Line", div.transform);
                Kit.Fill(line, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(Tokens.Space.S, 0), new Vector2(-Tokens.Space.S, 1));
                Kit.Img(line, Theme.Divider, false).raycastTarget = false;
                RailCaption(railTop, W.TagsCaption);
            }
            railRows.Clear();
            for (int i = 0; i < collectionItems.Count; i++)
            {
                var ci = collectionItems[i]; var c = EquipmentQuery.Collections[i];
                if (ci.count != null) { string n = EquipmentQuery.CollectionCount(items, c).ToString(); if (ci.count.text != n) ci.count.text = n; }
                MarkRail(ci, collection == c);
            }
            while (tagItems.Count < tags.Count) tagItems.Add(RailRow(railContent, "", "", false));
            for (int i = 0; i < tagItems.Count; i++)
            {
                var ti = tagItems[i];
                bool on = i < tags.Count;
                if (ti.go.activeSelf != on) ti.go.SetActive(on);
                if (!on) continue;
                string t = tags[i];
                ti.key = "t:" + t;
                string label = t == EquipmentQuery.AllTags ? W.AllTagsLabel : t;
                if (ti.go.name != "RF Rail " + label) { ti.go.name = "RF Rail " + label; KitFitLabel.SetText(ti.label, label); }
                MarkRail(ti, tag == t);
            }
        }

        void MarkRail(RailItem ri, bool sel)
        {
            Selection.Mark(ri.go, sel, Theme.Surface, new Vector2(1, 0.5f), new Vector2(-10, 12));
            var fs = sel ? FontStyle.Bold : FontStyle.Normal;
            if (ri.label.fontStyle != fs) ri.label.fontStyle = fs;
            railRows[ri.go] = ri.key;
        }

        void RailClick(RailItem ri)
        {
            if (ri.key == null) return;
            if (ri.key.StartsWith("c:")) collection = ri.key.Substring(2); else tag = ri.key.Substring(2);
            Rebuild(null);
        }

        static void RailCaption(Transform parent, string text)
        {
            var go = Kit.Child("Caption", parent);
            go.AddComponent<LayoutElement>().preferredHeight = RailCapH;
            Kit.Txt(go, text, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft).rectTransform.offsetMin = new Vector2(Tokens.Space.S, 6);
        }

        RailItem RailRow(Transform parent, string key, string label, bool hasCount)
        {
            var ri = new RailItem { key = key };
            var go = ri.go = Kit.Child("RF Rail " + label, parent);
            go.AddComponent<LayoutElement>().preferredHeight = RailRowH;
            var b = Kit.MakeCard(go, Theme.Surface);
            b.onClick.AddListener(() => RailClick(ri));
            ri.label = Kit.Label(go.transform, label, TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, 0), new Vector2(-84, 0));
            KitFitLabel.Attach(ri.label);
            railLabels[go] = ri.label;
            if (hasCount)
                ri.count = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-84, 0), new Vector2(-44, 0));
            return ri;
        }

        class Row
        {
            public GameObject go; public Image fill, back, pic, lockIcon; public Text name, source, state, star; public EquipItem item;
            public CanvasGroup group; public LayoutElement layout; public bool shown = true;
        }
        readonly List<Row> pool = new List<Row>();
        // 0.83.7 (F2): each item keeps its row while the picker is open, so a filter change re-binds nothing (no text
        // regeneration). Rows the filters hide are not deactivated (SetActive re-registers every graphic and rebuilds
        // its mesh, which cost 60-300 ms for ~450 rows): they leave the layout and go invisible / unfocusable instead
        // (CanvasGroup alpha 0, not interactable; MenuNav.IsUsable skips them; transparent meshes are culled).
        readonly Dictionary<EquipItem, Row> byItem = new Dictionary<EquipItem, Row>();
        List<EquipItem> boundItems;

        static void Show(Row r, bool on)
        {
            if (r.shown == on) return;
            r.shown = on;
            r.layout.ignoreLayout = !on;
            r.group.alpha = on ? 1f : 0f; r.group.interactable = on; r.group.blocksRaycasts = on;
        }

        Row MakeRow()
        {
            var r = new Row();
            var go = r.go = Kit.Child("RF Equip Row", listContent);
            r.layout = go.AddComponent<LayoutElement>(); r.layout.preferredHeight = RowH;
            r.group = go.AddComponent<CanvasGroup>();
            var b = Kit.MakeCard(go, Theme.Interactive);
            r.fill = go.GetComponent<Image>();
            b.onClick.AddListener(() => Pick(r.item));
            go.AddComponent<KitRightClick>().action = () => { if (r.item != null && !r.item.Nothing && OnSecondary != null) OnSecondary(r.item); };

            // Thumbnail: the game's own 2D weapon picture. UX-04c P2: the game's art carries its own (black) background
            // at varying aspect ratios, so a grey Thumbnail backing around it read as mixed boxes. The art is now drawn
            // at the full thumbnail height on the row fill; the Thumbnail backing only shows when there is no art
            // (missing sprite, NOTHING). No new colors or rendering.
            var th = Kit.Child("Thumb", go.transform);
            Kit.Fill(th, new Vector2(0, 0), new Vector2(0, 1), new Vector2(8, 8), new Vector2(8 + ThumbW, -8));
            r.back = Kit.Img(th, Theme.Thumbnail, true); r.back.raycastTarget = false;
            var pic = Kit.Child("Pic", th.transform);
            Kit.Fill(pic, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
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
            foreach (var cr in go.GetComponentsInChildren<CanvasRenderer>(true)) cr.cullTransparentMesh = true;   // hidden rows draw nothing
            return r;
        }

        void Bind(Row r, EquipItem it)
        {
            r.item = it;
            string goName = it.Nothing ? "RF Equip NOTHING" : "RF Equip " + it.Name;
            if (r.go.name != goName) r.go.name = goName;
            Color fill = it.Restricted ? Theme.InteractiveDisabled : Theme.Interactive;
            r.pic.color = Theme.White(it.Restricted ? 0.3f : 1f);
            r.pic.sprite = Source.Art(it);
            r.pic.enabled = r.pic.sprite != null;
            r.back.enabled = !r.pic.enabled || it.Nothing;
            r.name.text = it.Nothing ? "Nothing" : it.Name;
            r.name.color = it.Restricted ? Theme.TextDisabled : Theme.TextPrimary;
            r.source.text = it.Nothing ? "Leave the slot empty" : it.Pack;
            r.source.color = it.Restricted ? Theme.TextDisabled : Theme.TextSecondary;
            r.state.text = it.Restricted ? it.RestrictReason : it.Equipped ? W.CurrentWord : it.Note ?? "";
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
            Kit.Label(clearRow.transform, W.HiddenCurrent, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        // ---------- actions (none of these equip) ----------
        public void Pick(EquipItem it)
        {
            if (it == null) return;
            if (it.Restricted) { Toast.Show(it.RestrictReason); return; }
            OnPick?.Invoke(it);
        }

        public void ClearFilters()
        {
            collection = EquipmentQuery.AllTab; tag = EquipmentQuery.AllTags; pack = EquipmentQuery.AllPacks; search = "";
            Rebuild(equippedItem, true);
        }

        public void OpenSearch()
        {
            RenameBox.Show(W.SearchPrompt, search, s => { search = s ?? ""; Rebuild(null); }, 30, s => { search = s ?? ""; Rebuild(null); });
        }

        // 0.83.7 (F3): Y / F / clicking Source opens a list of every source with its item count (28 packs took up
        // to 27 forward-only steps). A picks, B keeps the current source.
        public void CyclePack()
        {
            if (packs.Count < 2) return;
            var names = new List<string>(); var counts = new List<int>();
            foreach (var p in packs)
            {
                names.Add(p == EquipmentQuery.AllPacks ? "All packs" : p);
                counts.Add(p == EquipmentQuery.AllPacks ? items.Count(i => !i.Nothing) : items.Count(i => !i.Nothing && i.Pack == p));
            }
            SourcePicker.Show(names, counts, packs.IndexOf(pack), i => { pack = packs[i]; Rebuild(null); });
        }

        internal void SetPack(int index) { if (index >= 0 && index < packs.Count) { pack = packs[index]; Rebuild(null); } }

        public void CycleSort() { sort = EquipmentQuery.NextSort(sort, Source.Sorts); Rebuild(Focused()); }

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

        internal void SetFavorite(Entry e, bool fav) => SetFavoriteRef(e, fav);

        internal void SetFavoriteRef(object e, bool fav)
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

        // What A does on the current focus (footer prompt). 0.83.7 (F4): CLEAR FILTERS no longer reads "Equip".
        public string ALabel(string verb)
        {
            var f = MenuNav.CurrentFocus;
            if (OnRail) return "Filter";
            if (f != null && (f == clearRow || (emptyBox != null && f.transform.IsChildOf(emptyBox.transform)))) return "Clear filters";
            if (IsHeader(f)) return f == searchCtl ? "Search" : f == sortLabel.transform.parent.gameObject ? "Sort" : "Source";
            var it = Focused();
            if (it == null) return null;
            return it.Restricted ? "Why not" : verb;
        }

        // What the EQUIP button acts on (UX-04c P1): the focused row, else (focus on the rail, the header or the
        // button itself) the row the D-pad would return to. Never an item the current filters don't list: with no
        // result there is nothing to equip.
        public EquipItem Current { get { var it = Focused() ?? Target(); return it != null && !it.Restricted ? it : null; } }

        // The list row Right / Down return to: the last focused row if still listed, else the equipped item if
        // listed, else the first allowed row. Null when nothing allowed is listed.
        GameObject TargetRow()
        {
            var last = lastList != null && !lastList.Restricted ? rows.FirstOrDefault(kv => kv.Value == lastList).Key : null;
            if (last != null) return last;
            var eq = equippedItem != null ? rows.FirstOrDefault(kv => kv.Value == equippedItem).Key : null;
            if (eq != null) return eq;
            return rows.FirstOrDefault(kv => !kv.Value.Restricted && !kv.Value.Nothing).Key ?? rows.FirstOrDefault(kv => !kv.Value.Restricted).Key;
        }

        EquipItem Target() { var g = TargetRow(); return g != null ? rows[g] : null; }

        // Where the list area's D-pad entry lands: the target row, else Clear filters (empty result / hidden equipped).
        GameObject ListEntry()
        {
            var g = TargetRow();
            if (g != null) return g;
            if (clearRow != null && clearRow.activeInHierarchy) return clearRow;
            if (emptyBox != null) { var b = emptyBox.GetComponentInChildren<Button>(); if (b != null) return b.gameObject; }
            return rows.Keys.FirstOrDefault(k => k.activeInHierarchy);
        }

        GameObject RailEntry()
        {
            string key = lastRail ?? (tag != EquipmentQuery.AllTags ? "t:" + tag : "c:" + collection);
            var g = railRows.FirstOrDefault(kv => kv.Value == key).Key;
            return g ?? railRows.FirstOrDefault(kv => kv.Value == "c:" + collection).Key;
        }

        bool InList(GameObject f)
        {
            if (f == null) return false;
            if (f == clearRow) return true;
            if (emptyBox != null && f.transform.IsChildOf(emptyBox.transform)) return true;
            for (var t = f.transform; t != null; t = t.parent) if (rows.ContainsKey(t.gameObject)) return true;
            return false;
        }

        bool IsHeader(GameObject f) => f != null && (f == searchCtl || f == packLabel.transform.parent.gameObject || f == sortLabel.transform.parent.gameObject);

        bool IsFirstInList(GameObject f)
        {
            if (f == clearRow || (emptyBox != null && f.transform.IsChildOf(emptyBox.transform))) return true;
            if (clearRow != null && clearRow.activeInHierarchy) return false;
            return listed.Count > 0 && rows.TryGetValue(f, out var it) && it == listed[0];
        }

        // UX-04c P1 (Nick 13 Dec): predictable D-pad between the three areas without walking through unrelated
        // items. Rail Right -> the list row you left (or equipped / first allowed / Clear filters); list Left -> the
        // rail row you left (or the active filter); list top Up and rail top Up -> Search; header Down -> the list.
        // Everything else stays spatial (MenuNav.Move). Hosts call this from KitScreen.OnDirection.
        public bool Direction(GameObject f, Vector2 d)
        {
            if (f == null) return false;
            bool left = d.x < -0.5f, right = d.x > 0.5f, up = d.y > 0.5f, down = d.y < -0.5f;
            if (railRows.TryGetValue(f, out var key))
            {
                if (right) return Go(ListEntry());
                if (up && key == "c:" + EquipmentQuery.Collections[0]) return Go(searchCtl);
                return false;
            }
            if (InList(f))
            {
                if (left) return Go(RailEntry());
                if (up && IsFirstInList(f)) return Go(searchCtl);
                if (right) return true;   // 0.83.7 (F1): stays put; spatially it hit Search or CANCEL by row position. A / Start equip
                return false;
            }
            if (IsHeader(f))
            {
                if (down) return Go(ListEntry());
                if (up) return true;                                  // nothing above the header
                if (left && f == searchCtl) return Go(RailEntry());   // not into an arbitrary list row
                if (right && f == sortLabel.transform.parent.gameObject) return true;
            }
            return false;
        }

        bool Go(GameObject g)
        {
            if (g == null) return false;
            MenuNav.RequestFocus(g);
            if (rows.ContainsKey(g)) Kit.ScrollTo(listScroll, (RectTransform)g.transform);
            else if (g.transform.IsChildOf(railContent)) Kit.ScrollTo(railScroll, (RectTransform)g.transform);
            return true;
        }

        public EquipItem Focused()
        {
            var f = MenuNav.CurrentFocus;
            if (f == null) return null;
            for (var t = f.transform; t != null; t = t.parent) if (rows.TryGetValue(t.gameObject, out var it)) return it;
            return null;
        }

        public void Tick()
        {
            var cf = MenuNav.CurrentFocus;
            if (cf != null && rows.TryGetValue(cf, out var li)) lastList = li;
            else if (cf != null && railRows.TryGetValue(cf, out var rk)) lastRail = rk;
            if (refocus && Kit.Top == host) Rebuild(Focused());
            UpdateDetails();
        }

        // ---------- details: the focused row, else what's equipped ----------
        void UpdateDetails()
        {
            // UX-04c P1: only an item the current filters list. With no result the panel says so, the button is
            // disabled, and CURRENTLY EQUIPPED stays as context (the old fallback kept the last weapon actionable).
            var it = Focused() ?? Target();
            if (shownAny && it == shown) return;
            shown = it; shownAny = true;
            footText.text = Footnote;
            equippedName.text = Source.CurrentText(items, equippedItem);
            if (EquipButton != null)
            {
                var lbl = EquipButton.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = it == null ? EquipVerb : it.Restricted ? "NOT ALLOWED" : EquipVerb + " " + (it.Nothing ? "NOTHING" : it.Name.ToUpperInvariant());
                EquipButton.interactable = it != null && !it.Restricted;
            }
            if (it == null)
            {
                bool none = listed.Count == 0;
                detailName.text = W.NoneTitle;
                detailMeta.text = none ? W.NoneMatch : "Everything listed is not allowed here";
                detailState.text = ""; facts.Set(null); compareText.text = ""; detailImage.enabled = false;
                detailArt.SetActive(false);   // 0.83.8 (Nick F4): no empty picture box when nothing is focused
                impactText.text = ""; impactLabel.gameObject.SetActive(false); impactText.gameObject.SetActive(false);
                return;
            }
            if (!detailArt.activeSelf) detailArt.SetActive(true);
            var spr = Source.DetailArt(it);
            detailImage.sprite = spr; detailImage.enabled = spr != null;
            detailBack.enabled = spr == null || it.Nothing;   // same rule as the row thumbnails
            detailImage.color = Theme.White(it.Restricted ? 0.4f : 1f);
            detailName.text = it.Nothing ? "Nothing" : it.Name;
            if (it.Nothing)
            {
                detailMeta.text = "Leave this slot empty";
                detailState.text = it.Equipped ? W.CurrentWord : ""; detailState.color = Theme.Success;
                facts.Set(null); compareText.text = "";
            }
            else
            {
                var meta = new List<string> { it.Pack };
                int mt = W.MetaTags > 0 ? W.MetaTags : int.MaxValue;
                meta.AddRange(it.Tags.Take(mt));
                if (it.Tags.Count > mt) meta.Add("+" + (it.Tags.Count - mt) + " more");
                detailMeta.text = string.Join("  ·  ", meta.ToArray());
                var states = new List<string>();
                if (it.Restricted) states.Add(it.RestrictReason);
                else if (it.Equipped) states.Add(W.CurrentWord);
                if (DetailNote != null) { var n = DetailNote(it); if (!string.IsNullOrEmpty(n)) states.Add(n); }
                if (it.Favorite) states.Add("★ Favorite");
                detailState.text = string.Join("  ·  ", states.ToArray());
                detailState.color = it.Restricted ? Theme.Warning : it.Equipped ? Theme.Success : Theme.TextPrimary;
                var f = EquipmentQuery.Facts(it);
                if (W.FactKeys != null) f = f.Where(kv => W.FactKeys.Contains(kv.Key)).ToList();
                if (f.Count == 0) { string k = "Stats"; f.Add(new KeyValuePair<string, string>(k, "this item lists none")); }
                facts.Set(f);
                compareText.text = Source.Compare(it, equippedItem, typeTags);   // "" between incompatible types (Comparable)
            }
            string impact = it.Restricted ? "" : Source.Impact(it) ?? "";
            impactText.text = impact;
            impactText.color = ImpactIsGood != null && ImpactIsGood(it) ? Theme.TextPrimary : Theme.Warning;
            impactLabel.gameObject.SetActive(impact.Length > 0);
            impactText.gameObject.SetActive(impact.Length > 0);
        }

        // UX-V01b-1: art that arrives later (vehicle renders) re-binds only its own row and the details.
        public void RefreshArt(EquipItem it)
        {
            if (it == null || !byItem.TryGetValue(it, out var r) || r.item != it) return;
            Bind(r, it);
            if (shown == it) shownAny = false;
        }

        // Listed items whose rows are inside the list viewport now (render priority), top to bottom.
        public List<EquipItem> VisibleItems()
        {
            var l = new List<EquipItem>();
            if (listScroll == null) return l;
            float top = listContent.anchoredPosition.y, h = listScroll.viewport.rect.height;
            foreach (var it in listed)
            {
                if (!byItem.TryGetValue(it, out var r) || !r.shown) continue;
                var rt = (RectTransform)r.go.transform;
                float y = -rt.anchoredPosition.y;   // VLayout: rows go down from 0
                if (y + rt.rect.height * 0.5f >= top && y - rt.rect.height * 0.5f <= top + h) l.Add(it);
            }
            return l;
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
                        big.Add(new EquipItem { Name = s.Name + " #" + (n / real.Count + 2), Pack = "Sample pack " + (n % 7 + 1), Tags = new List<string>(s.Tags), Order = 1000 + n, Ref = s.Ref, Key = s.Key, CustomFacts = s.CustomFacts, Seats = s.Seats, Health = s.Health, Damage = s.Damage, FireRate = s.FireRate, Magazine = s.Magazine, Reload = s.Reload, Zoom = s.Zoom, Pellets = s.Pellets, Auto = s.Auto });
                    }
                    var sw = Stopwatch.StartNew();
                    items = big; packs = EquipmentQuery.Packs(items); tags = EquipmentQuery.TagList(items, tagOrder);
                    Rebuild(null, true);
                    Plugin.Log.LogInfo("[Equip] large fixture: " + items.Count + " items, " + rows.Count + " rows, rows " + LastRowsMs.ToString("0.0") + " ms, total " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");
                    sw = Stopwatch.StartNew();
                    Rebuild(null, true);   // the same list again, rows already pooled (what every later open costs)
                    Plugin.Log.LogInfo("[Equip] large fixture warm: " + rows.Count + " rows re-bound in " + LastRowsMs.ToString("0.0") + " ms, total " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");
                    LogPool();
                    return;
                case "large-gear":
                    var lg = rows.FirstOrDefault(kv => kv.Value.Ref is Entry en && en.slot == WeaponManager.WeaponSlot.LargeGear).Key;
                    if (lg != null) { MenuNav.RequestFocus(lg); Kit.ScrollTo(listScroll, (RectTransform)lg.transform); }
                    else Plugin.Log.LogInfo("[Equip] tour: no large gear in this list");
                    return;
                case "rail-focus":
                    // A tag picked on the rail, focus left there: the details show the row Right returns to.
                    if (tags.Count > 1) tag = tags[Mathf.Min(2, tags.Count - 1)];
                    Rebuild(null);
                    Go(railRows.FirstOrDefault(kv => kv.Value == "t:" + tag).Key);
                    return;
                case "source-list":
                    CyclePack();   // the Source list modal; the next step's Base() closes it without picking
                    return;
                case "tags-scrolled":
                    // GAME TAGS scrolled to the end: COLLECTION stays in place above it.
                    var lastTag = railRows.Where(kv => kv.Value.StartsWith("t:")).Select(kv => kv.Key).LastOrDefault();
                    Go(lastTag);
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
            // Cold = this open had to create rows (first open, or a longer list than any before); warm = all re-bound.
            string kind = OpenCreated > 0 ? "cold (" + OpenCreated + " new rows)" : "warm";
            Plugin.Log.LogInfo("[Equip] open " + slot + " " + kind + ": " + items.Count + " items (" + (packs.Count - 1) + " sources, " + (tags.Count - 1) + " tags), items " + buildMs.ToString("0.0") + " ms, view " + LastOpenMs.ToString("0.0") + " ms (rows " + LastRowsMs.ToString("0.0") + " ms)");
            if (OpenCreated > 0) LogPool();
        }

        internal void LogPool()
        {
            int objs = pool.Count > 0 ? pool[0].go.GetComponentsInChildren<Transform>(true).Length : 0;
            Plugin.Log.LogInfo("[Equip] row pool: " + pool.Count + " rows (" + objs + " objects each), approx managed " + (PoolManagedBytes / 1024) + " KB, native " + (PoolNativeBytes / 1024) + " KB"
                + (pool.Count > 0 ? " (~" + ((PoolManagedBytes + PoolNativeBytes) / pool.Count / 1024f).ToString("0.0") + " KB per row)" : ""));
        }
    }

    // Source list for the equipment browser (0.83.7, F3): a modal over the browser built from Kit parts, like ActionMenu,
    // but scrolling, because Workshop libraries can have dozens of packs.
    internal class SourcePicker : KitScreen
    {
        public static readonly SourcePicker Instance = new SourcePicker();
        protected override bool Modal => true;
        protected override bool CoversFooter => true;
        RectTransform list; ScrollRect scroll; Text caption;
        Action<int> pick;

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            var rt = (RectTransform)p.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(640, 720);
            KitHousing.Round(p);
            caption = Kit.Label(p.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Tokens.Space.XL, -64), new Vector2(-Tokens.Space.XL, -Tokens.Space.L));
            list = Kit.VScroll(p.transform, "Sources", out scroll);
            Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.L, Tokens.Space.L), new Vector2(-Tokens.Space.L, -72));
            Kit.VLayout(list, Tokens.Metrics.CardGap, 4);
        }

        public static void Show(List<string> names, List<int> counts, int current, Action<int> onPick, string heading = "SOURCE")
        {
            var m = Instance;
            m.Open(); m.caption.text = heading;
            m.pick = onPick;
            Kit.Clear(m.list);
            GameObject focus = null;
            for (int i = 0; i < names.Count; i++)
            {
                int idx = i;
                var go = Kit.Child("RF Source " + names[i], m.list);
                go.AddComponent<LayoutElement>().preferredHeight = 52;
                Kit.MakeCard(go, Theme.Interactive).onClick.AddListener(() => { m.Close(); m.pick?.Invoke(idx); });
                var t = Kit.Label(go.transform, names[i], TS.Body, i == current ? FontStyle.Bold : FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.L, 0), new Vector2(-120, 0));
                KitFitLabel.Attach(t);
                Kit.Label(go.transform, counts[i].ToString(), TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-110, 0), new Vector2(-48, 0));
                Selection.Mark(go, i == current, Theme.Interactive, new Vector2(1, 0.5f), new Vector2(-14, 0));
                if (i == current || focus == null) focus = go;
            }
            m.scroll.verticalNormalizedPosition = 1f;
            if (focus != null) { MenuNav.RequestFocus(focus); Kit.ScrollTo(m.scroll, (RectTransform)focus.transform); }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Choose"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }
}
