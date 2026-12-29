// Equipment grid (v0.49, wireframe "Equipment browser"; since UX-04c 0.83.0 only the team editor's WEAPONS page
// uses the grid, the player and preset pickers use the list in EquipmentList.cs): a KitScreen with category tabs (LB/RB), search
// (X, on-screen keyboard), weapon pack filter (Y), sorting (LT / Q), favorites (R3 / right-click), recent picks,
// an optional dimmed list of weapons the team's rules don't allow (View), and a details pane with stats.
// Highlighting only previews; A (or a click) equips through WeaponPicker.Confirm. B / Esc / Backspace cancel.
// The list logic is EquipmentQuery (pure, tested); this file only draws it.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    // The browser itself (categories, toolbar, card grid, details), hosted by a screen: the player's
    // EquipmentBrowser (equip mode) or the team editor's WEAPONS page (team mode: A turns a weapon on or off).
    internal class EquipmentView
    {
        public bool TeamMode;
        public Action<EquipItem> OnPick, OnSecondary;   // A / click; R3 / right-click (favorite, or rarity in team mode)
        public Action OnRebuilt;                        // the host updates its subtitle
        public Func<EquipItem, string> DetailNote;      // team mode: rarity line in the details pane
        public string BaseContext = "";
        public Text SubText;                            // host's subtitle (optional)

        // Layout (reference pixels inside Body). Spec: card gap 8, column gap 24.
        const float DetailsW = 560f, TabsH = 52f;
        static readonly Vector2 Cell = new Vector2(294, 204);

        List<EquipItem> items = new List<EquipItem>();
        List<string> tagOrder = new List<string>(), tabs = new List<string>(), packs = new List<string>();
        string tab = EquipmentQuery.AllTab, pack = EquipmentQuery.AllPacks, search = "";
        EquipSort sort = EquipSort.Default;
        bool showRestricted;
        EquipItem equippedItem, shown; bool shownAny;
        readonly Dictionary<GameObject, EquipItem> cards = new Dictionary<GameObject, EquipItem>();

        RectTransform tabContent, gridContent;
        ScrollRect tabScroll, gridScroll;
        Text emptyText, searchLabel, packLabel, sortLabel;
        Image detailImage;
        Text detailName, detailMeta, effectText, compareText, tagsText;
        readonly List<StatRow> stats = new List<StatRow>();
        bool refocus;

        class StatRow { public Text label, value; public RectTransform fill; public GameObject bar; }

        Transform Body;
        KitScreen host;

        // ---------- building ----------
        // body: where the categories, grid and details go; toolbar: a right-aligned row for search / pack / sort.
        public EquipmentView(KitScreen host, Transform body, RectTransform toolbar)
        {
            this.host = host; Body = body;
            // Toolbar controls: search, pack, sort. Each is clickable; the pad has buttons for them.
            searchLabel = HeaderControl(toolbar, "RF Search", 300, () => OpenSearch());
            packLabel = HeaderControl(toolbar, "RF Pack", 260, () => CyclePack());
            sortLabel = HeaderControl(toolbar, "RF Sort", 220, () => CycleSort());

            // Category tabs across the grid column.
            var tp = Kit.Child("Categories", Body);
            Kit.Fill(tp, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -TabsH), new Vector2(-(DetailsW + Tokens.Metrics.ColumnGap), 0));
            var vp = Kit.Child("Viewport", tp.transform);
            Kit.Fill(vp, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vp.AddComponent<RectMask2D>();
            Kit.Img(vp, Theme.RaycastOnly, false).raycastTarget = true;
            var tc = Kit.Child("Content", vp.transform);
            tabContent = (RectTransform)tc.transform;
            tabContent.anchorMin = new Vector2(0, 0); tabContent.anchorMax = new Vector2(0, 1); tabContent.pivot = new Vector2(0, 0.5f);
            tabContent.anchoredPosition = Vector2.zero; tabContent.sizeDelta = Vector2.zero;
            var hl = tc.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            tc.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            tabScroll = tp.AddComponent<ScrollRect>();
            tabScroll.viewport = (RectTransform)vp.transform; tabScroll.content = tabContent; tabScroll.vertical = false; tabScroll.horizontal = true;
            tabScroll.movementType = ScrollRect.MovementType.Clamped; tabScroll.scrollSensitivity = 40f;

            // Card grid.
            gridContent = Kit.VScroll(Body, "Grid", out gridScroll);
            Kit.Fill(gridScroll.gameObject, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-(DetailsW + Tokens.Metrics.ColumnGap), -(TabsH + Tokens.Space.M)));
            var gl = gridContent.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = Cell; gl.spacing = new Vector2(Tokens.Metrics.CardGap, Tokens.Metrics.CardGap); gl.padding = new RectOffset(4, 4, 4, 4);
            gl.constraint = GridLayoutGroup.Constraint.Flexible;
            emptyText = Kit.Label(gridScroll.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -260), new Vector2(0, -180));
            emptyText.horizontalOverflow = HorizontalWrapMode.Wrap;

            BuildDetails();
        }

        static Text HeaderControl(RectTransform row, string name, float width, Action click)
        {
            var go = Kit.Child(name, row);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = width; le.minWidth = width;
            var b = Kit.MakeCard(go, Theme.Surface);
            b.onClick.AddListener(() => click());
            var t = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.L, 0), new Vector2(-Tokens.Space.M, 0));
            t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        void BuildDetails()
        {
            var dp = Kit.Child("Details", Body);
            Kit.Fill(dp, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-DetailsW, 0), Vector2.zero);
            KitHousing.Round(dp);
            float pad = Tokens.Space.XL;
            var pic = Kit.Child("Image", dp.transform);
            Kit.Fill(pic, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 230), new Vector2(-pad, -pad));
            Kit.Img(pic, Theme.Thumbnail, true);
            var im = Kit.Child("Sprite", pic.transform);
            Kit.Fill(im, Vector2.zero, Vector2.one, new Vector2(24, 16), new Vector2(-24, -16));
            detailImage = Kit.Img(im, Theme.White(), false); detailImage.preserveAspect = true;
            float y = -pad - 230 - Tokens.Space.L;
            detailName = Line(dp, ref y, 40, TS.Heading, FontStyle.Bold, Theme.TextPrimary);
            detailMeta = Line(dp, ref y, 28, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            effectText = Line(dp, ref y, 48, TS.Secondary, FontStyle.Bold, Theme.Warning);
            foreach (var n in new[] { "Damage", "Fire rate", "Magazine", "Reload", "Zoom" }) stats.Add(Stat(dp, ref y, n));
            y -= Tokens.Space.S;
            compareText = Line(dp, ref y, 52, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary);
            compareText.supportRichText = true;
            tagsText = Kit.Label(dp.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + 48));
            tagsText.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        static Text Line(GameObject dp, ref float y, float h, int size, FontStyle style, Color c)
        {
            float pad = Tokens.Space.XL;
            var t = Kit.Label(dp.transform, "", size, style, c, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, y - h), new Vector2(-pad, y));
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            y -= h;
            return t;
        }

        static StatRow Stat(GameObject dp, ref float y, string name)
        {
            float pad = Tokens.Space.XL, h = 34;
            var row = Kit.Child("Stat " + name, dp.transform);
            Kit.Fill(row, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, y - h), new Vector2(-pad, y));
            var s = new StatRow();
            s.label = Kit.Label(row.transform, name, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(120, 0));
            s.bar = Kit.Child("Bar", row.transform);
            Kit.Fill(s.bar, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(128, -4), new Vector2(-190, 4));
            Kit.Img(s.bar, Theme.Interactive, true);
            var f = Kit.Child("Fill", s.bar.transform);
            s.fill = (RectTransform)f.transform;
            Kit.Fill(f, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            Kit.Img(f, Theme.TextPrimary, true);
            s.value = Kit.Label(row.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-182, 0), Vector2.zero);
            y -= h + 4;
            return s;
        }

        // ---------- showing ----------
        public void Load(List<EquipItem> list, List<string> tagOrder, string startTab = null)
        {
            items = list; this.tagOrder = tagOrder;
            equippedItem = TeamMode ? null : items.FirstOrDefault(i => i.Equipped);
            search = ""; showRestricted = false; pack = EquipmentQuery.AllPacks;
            packs = EquipmentQuery.Packs(items);
            tabs = EquipmentQuery.Tabs(items, tagOrder);
            // Start on the tab that holds what's equipped (else All).
            tab = startTab != null && tabs.Contains(startTab) ? startTab : EquipmentQuery.AllTab;
            if (startTab == null && equippedItem != null && !equippedItem.Nothing)
                foreach (var t in tagOrder) if (equippedItem.Tags.Contains(t) && tabs.Contains(t)) { tab = t; break; }
            shownAny = false;
            Rebuild(null, true);
        }

        public List<EquipItem> Items => items;
        public string Tab => tab;
        public List<EquipItem> Shown => cards.Values.Where(i => !i.Nothing).ToList();

        // After the host changed items (team mode toggles): retab and redraw, keeping focus and scroll.
        public void Refresh(EquipItem keep) { tabs = EquipmentQuery.Tabs(items, tagOrder); Rebuild(keep ?? Focused()); }

        // Rebuilds tabs, header controls and cards. keep: the item to keep focused; focusEquipped on first show.
        public void Rebuild(EquipItem keep, bool focusEquipped = false)
        {
            float pos = gridScroll.verticalNormalizedPosition;
            if (!tabs.Contains(tab)) tab = EquipmentQuery.AllTab;
            BuildTabs();
            var list = EquipmentQuery.Filter(items, tab, pack, search, sort, showRestricted);
            int allowed = list.Count(i => !i.Nothing && !i.Restricted);
            int restricted = EquipmentQuery.RestrictedCount(items);
            if (SubText != null) SubText.text = BaseContext + "  ·  " + (TeamMode ? ShownLine(list) : EquipmentQuery.CountLine(allowed, restricted, showRestricted));
            searchLabel.text = search.Length == 0 ? "<color=#" + Tokens.Colors.TextSecondary.ToString("X6") + ">Search weapons</color>" : "Search: " + search;
            packLabel.text = "<color=#" + Tokens.Colors.TextSecondary.ToString("X6") + ">Pack</color>  " + Title(pack);
            sortLabel.text = "<color=#" + Tokens.Colors.TextSecondary.ToString("X6") + ">Sort</color>  " + EquipmentQuery.SortName(sort);

            Kit.Clear(gridContent); cards.Clear();
            foreach (var it in list) AddCard(it);
            emptyText.text = list.Count > 0 ? "" : search.Length > 0 ? "Nothing matches \"" + search + "\".  X: change the search" : pack != EquipmentQuery.AllPacks ? "No " + pack + " weapons here.  Y: next weapon pack" : "No weapons here.";
            Canvas.ForceUpdateCanvases();
            if (keep != null) gridScroll.verticalNormalizedPosition = pos; else gridScroll.verticalNormalizedPosition = 1f;
            GameObject f = null;
            if (keep != null) f = cards.FirstOrDefault(kv => kv.Value == keep).Key;
            if (f == null && focusEquipped && equippedItem != null) f = cards.FirstOrDefault(kv => kv.Value == equippedItem).Key;
            if (f == null) f = cards.FirstOrDefault(kv => !kv.Value.Nothing && !kv.Value.Restricted).Key ?? cards.Keys.FirstOrDefault();
            if (f == null && tabContent.childCount > 0) f = tabContent.GetChild(Mathf.Max(0, tabs.IndexOf(tab))).gameObject;
            shownAny = false;
            OnRebuilt?.Invoke();
            // Live search rebuilds under the on-screen keyboard: don't take its focus; refocus once it closes.
            if (Kit.Top != host) { refocus = true; return; }
            refocus = false;
            if (f != null) { MenuNav.RequestFocus(f); if (cards.ContainsKey(f)) Kit.ScrollTo(gridScroll, (RectTransform)f.transform); }
        }

        static string Title(string s) => s == EquipmentQuery.AllPacks ? "All packs" : s;
        static string ShownLine(List<EquipItem> l) { int n = l.Count(i => !i.Nothing); return n + (n == 1 ? " weapon shown" : " weapons shown"); }

        void BuildTabs()
        {
            Kit.Clear(tabContent);
            foreach (var t in tabs)
            {
                string name = t;
                var label = t == EquipmentQuery.AllTab ? "ALL" : t.ToUpperInvariant();
                Kit.Tab(tabContent, label, t == tab, () => { tab = name; Rebuild(null); });
            }
            // Bring the active tab into view.
            int i = tabs.IndexOf(tab);
            Canvas.ForceUpdateCanvases();
            if (i >= 0 && i < tabContent.childCount)
            {
                var tr = (RectTransform)tabContent.GetChild(i);
                float vw = tabScroll.viewport.rect.width, cw = tabContent.rect.width;
                if (cw > vw) tabScroll.horizontalNormalizedPosition = Mathf.Clamp01((tr.anchoredPosition.x - vw / 2f) / (cw - vw));
            }
        }

        void AddCard(EquipItem it)
        {
            var e = it.Ref as Entry;
            var go = Kit.Child(it.Nothing ? "RF Card NOTHING" : "RF Card " + it.Name, gridContent);
            Color fill = it.Restricted ? Theme.InteractiveDisabled : Theme.Interactive;
            var b = Kit.MakeCard(go, fill);
            var item = it;
            b.onClick.AddListener(() => Pick(item));
            if (!it.Nothing) go.AddComponent<KitRightClick>().action = () => { if (OnSecondary != null) OnSecondary(item); };

            // Picture (the game's 2D weapon image), name, then one line of state: pack / EQUIPPED / why not allowed.
            var pic = Kit.Child("Image", go.transform);
            Kit.Fill(pic, new Vector2(0, 0.34f), new Vector2(1, 1), new Vector2(Tokens.Space.L, 0), new Vector2(-Tokens.Space.L, -30));
            var img = Kit.Img(pic, Theme.White(it.Restricted ? 0.3f : 1f), false); img.preserveAspect = true;
            img.sprite = it.Nothing ? WeaponPicker.NothingSprite : WeaponPicker.SpriteOf(e);
            img.enabled = img.sprite != null;
            var name = Kit.Label(go.transform, it.Name.ToUpperInvariant(), TS.Body - 2, FontStyle.Bold, it.Restricted ? Theme.TextDisabled : Theme.TextPrimary, TextAnchor.MiddleLeft,
                new Vector2(0, 0), new Vector2(1, 0.34f), new Vector2(Tokens.Space.L, Tokens.Space.S), new Vector2(-Tokens.Space.L, 0));
            name.horizontalOverflow = HorizontalWrapMode.Wrap; name.resizeTextForBestFit = true; name.resizeTextMinSize = 12; name.resizeTextMaxSize = TS.Body - 2;
            string state = it.Note ?? (it.Restricted ? it.RestrictReason : it.Equipped ? "EQUIPPED" : it.Nothing ? "Leave empty" : it.Pack);
            Color sc = it.Restricted ? Theme.Warning : it.Equipped ? Theme.Success : Theme.TextSecondary;
            var st = Kit.Label(go.transform, state, TS.SmallStatus - 3, it.Equipped ? FontStyle.Bold : FontStyle.Normal, sc, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(Tokens.Space.M, -28), new Vector2(-72, -Tokens.Space.S));
            st.horizontalOverflow = HorizontalWrapMode.Wrap; st.verticalOverflow = VerticalWrapMode.Truncate;
            if (!it.Nothing && !TeamMode)
            {
                var star = Kit.Label(go.transform, it.Favorite ? "★" : "☆", 22, FontStyle.Normal, it.Favorite ? Theme.Accent : Theme.TextDisabled, TextAnchor.MiddleCenter,
                    new Vector2(1, 1), new Vector2(1, 1), new Vector2(-38, -36), new Vector2(-6, -4));
                star.name = "Star";
            }
            // Equipped (team mode: turned on) = the Selected state (spec 6.1.1), the check left of the star.
            Selection.Mark(go, it.Equipped, fill, Selection.TopRight, new Vector2(TeamMode ? -10 : -44, -10));
            cards[go] = it;
        }

        // ---------- actions ----------
        public void Pick(EquipItem it)
        {
            if (it.Restricted) { Toast.Show(it.RestrictReason); return; }
            OnPick?.Invoke(it);
        }

        public void OpenSearch()
        {
            RenameBox.Show("Search weapons", search, s => { search = s; Rebuild(null); }, 30, s => { search = s; Rebuild(null); });
        }

        public void CyclePack()
        {
            if (packs.Count < 2) return;
            pack = packs[(packs.IndexOf(pack) + 1) % packs.Count];
            Rebuild(null);
        }

        public void CycleSort() { sort = EquipmentQuery.NextSort(sort); Rebuild(Focused()); }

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
            Refresh(it);
        }

        public void CycleTab(int dir)
        {
            if (tabs.Count < 2) return;
            int i = tabs.IndexOf(tab);
            tab = tabs[(i + dir + tabs.Count) % tabs.Count];
            Rebuild(null);
        }

        public bool HasRestricted => EquipmentQuery.RestrictedCount(items) > 0;
        public bool ShowingRestricted => showRestricted;
        public bool HasPacks => packs.Count > 1;
        public EquipSort Sort => sort;

        public void Tick()
        {
            if (refocus && Kit.Top == host) Rebuild(Focused());
            UpdateDetails();
        }

        public EquipItem Focused()
        {
            var f = MenuNav.CurrentFocus;
            if (f == null) return null;
            for (var t = f.transform; t != null; t = t.parent) if (cards.TryGetValue(t.gameObject, out var it)) return it;
            return null;
        }

        // ---------- details pane: the highlighted card, else what's equipped ----------
        void UpdateDetails()
        {
            var it = Focused() ?? equippedItem;
            if (shownAny && it == shown) return;
            shown = it; shownAny = true;
            if (it == null) return;
            var e = it.Ref as Entry;
            var spr = it.Nothing ? WeaponPicker.NothingSprite : WeaponPicker.SpriteOf(e);
            detailImage.sprite = spr; detailImage.enabled = spr != null;
            detailName.text = it.Name.ToUpperInvariant();
            if (it.Nothing)
            {
                detailMeta.text = "Leave this slot empty";
                effectText.text = WeaponPicker.EffectLine(null);
                foreach (var s in stats) s.bar.transform.parent.gameObject.SetActive(false);
                compareText.text = ""; tagsText.text = "";
                return;
            }
            var meta = new List<string> { it.Pack };
            if (DetailNote != null) meta.Add(DetailNote(it));
            if (it.Equipped && !TeamMode) meta.Add("EQUIPPED");
            if (it.Favorite) meta.Add("★ Favorite");
            detailMeta.text = string.Join("  ·  ", meta.ToArray());
            effectText.text = it.Restricted ? it.RestrictReason : TeamMode ? "" : WeaponPicker.EffectLine(e);
            // Bars against the best value in the current list (so they compare what you can choose between).
            var pool = items.Where(i => !i.Nothing).ToList();
            float maxD = pool.Max(i => i.ShotDamage ?? 0f), maxR = pool.Max(i => i.FireRate ?? 0f), maxM = pool.Max(i => (float)(i.Magazine ?? 0)), maxL = pool.Max(i => i.Reload ?? 0f), maxZ = pool.Max(i => i.Zoom ?? 0f);
            SetStat(stats[0], EquipmentQuery.DamageText(it), EquipmentQuery.Bar(it.ShotDamage, maxD));
            SetStat(stats[1], EquipmentQuery.FireRateText(it), EquipmentQuery.Bar(it.FireRate, maxR));
            SetStat(stats[2], EquipmentQuery.MagazineText(it), EquipmentQuery.Bar(it.Magazine, maxM));
            SetStat(stats[3], EquipmentQuery.ReloadText(it), EquipmentQuery.Bar(it.Reload, maxL, true));
            SetStat(stats[4], EquipmentQuery.ZoomText(it), EquipmentQuery.Bar(it.Zoom, maxZ));
            compareText.text = EquipmentQuery.Compare(it, equippedItem);
            tagsText.text = string.Join("  ·  ", it.Tags.Select(x => x.ToUpperInvariant()).ToArray());
        }

        static void SetStat(StatRow s, string value, float bar)
        {
            s.bar.transform.parent.gameObject.SetActive(true);
            s.value.text = value;
            s.value.color = value == EquipmentQuery.NotListed ? Theme.TextDisabled : Theme.TextPrimary;
            s.fill.anchorMax = new Vector2(bar, 1f);
            s.fill.gameObject.SetActive(bar > 0f);
        }
    }

    // The player's equipment browser screen (loadout slot picker). UX-04c: the list browser (EquipmentList).
    // Opened straight from a deploy strip slot (no intermediate editor). A / click / EQUIP equips once and returns
    // to the slot (WeaponPicker.RestoreFocus); B / Esc / Backspace cancel through the game's own cancel.
    internal class EquipmentBrowser : KitScreen
    {
        public static readonly EquipmentBrowser Instance = new EquipmentBrowser();
        public EquipmentList View;
        bool ltWas, rtWas; Button customize; LayoutElement cancelSize, equipSize;

        protected override void Build()
        {
            View = new EquipmentList(this, Body, TabRow);
            View.SubText = SubText;
            View.OnPick = it => WeaponPicker.Confirm(it.Ref as Entry);
            View.OnSecondary = it => { if (it.Ref is Entry e) WeaponPicker.ToggleFavorite(e); };
            var cancel = Kit.Button(ActionRow, "CANCEL", Kit.Style.Secondary, () => WeaponPicker.Cancel(), 200);
            customize = Kit.Button(ActionRow, "CUSTOMIZE", Kit.Style.Secondary, () => WeaponPicker.Customize(View.Current), 200);      // guns with parts only (GunKit)
            customize.gameObject.SetActive(false); cancelSize = cancel.GetComponent<LayoutElement>();
            View.EquipButton = Kit.Button(ActionRow, "EQUIP", Kit.Style.Primary, () => View.Pick(View.Current), 340);
            equipSize = View.EquipButton.GetComponent<LayoutElement>();
        }

        public void Show(string title, string context, List<EquipItem> list, List<string> tagOrder)
        {
            if (!IsOpen) Open();
            TitleText.text = title;
            View.BaseContext = context;
            View.Load(list, tagOrder);
        }

        internal void SetFavorite(Entry e, bool fav) { if (View != null) View.SetFavorite(e, fav); }

        public override bool OnBack() { WeaponPicker.Cancel(); return true; }
        public override bool OnTab(int dir) { View.CycleTag(dir); return true; }
        public override bool OnDirection(Vector2 d) => View.Direction(MenuNav.CurrentFocus, d);

        // Start / Enter: equip the focused item (A and clicks do the same through the row's button).
        // 0.83.10: Start / Enter do what the EQUIP button shows (footer "Enter Equip X"): the focused row, else the row
        // the rail / header would return to; nothing when no eligible result is listed.
        public override bool OnPrimary() { var it = View.Focused() ?? View.Current; if (it != null) View.Pick(it); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            bool rt = pad.RTHeld, press = rt && !rtWas; rtWas = rt;
            if (press && WeaponPicker.CanCustomize(View.Focused())) { WeaponPicker.Customize(View.Focused()); return false; }
            return EquipInput.Handle(View, pad, ref ltWas, true);
        }

        public override void Tick()
        {
            if (Kit.Top == this && !UiInput.Typing && Input.GetKeyDown(KeyCode.Q)) View.CycleSort();
            if (Kit.Top == this && !UiInput.Typing && Input.GetKeyDown(KeyCode.E)) WeaponPicker.Customize(View.Focused());
            View.Tick();
            bool can = WeaponPicker.CanCustomize(View.Current);
            if (customize.gameObject.activeSelf != can)      // three buttons share the room of two
            {
                customize.gameObject.SetActive(can); cancelSize.minWidth = cancelSize.preferredWidth = can ? 150f : 200f; equipSize.minWidth = equipSize.preferredWidth = can ? 300f : 340f;
            }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus) 
        {
            EquipInput.Prompts(View, p, "Equip", true);
            if (WeaponPicker.CanCustomize(View.Focused())) p.Add(new KeyValuePair<string, string>("RT", "Customize"));
        }
    }

    // Shared pad bindings and footer for the two list hosts (player picker, preset slot picker).
    internal static class EquipInput
    {
        public static bool Handle(EquipmentList v, Gamepad pad, ref bool ltWas, bool favorites)
        {
            bool lt = pad.LTHeld;
            if (lt && !ltWas) v.CycleSort();
            ltWas = lt;
            if (pad.Pressed(Btn.X)) v.OpenSearch();
            else if (pad.Pressed(Btn.Y)) v.CyclePack();
            else if (pad.Pressed(Btn.Back)) v.ToggleRestricted();
            else if (favorites && pad.Pressed(Btn.RStick)) { var it = v.Focused(); if (it != null && !it.Nothing && v.OnSecondary != null) v.OnSecondary(it); }
            return false;
        }

        public static void Prompts(EquipmentList v, List<KeyValuePair<string, string>> p, string verb, bool restricted)
        {
            var it = v.Focused();
            string a = v.ALabel(verb);
            if (a != null) p.Add(new KeyValuePair<string, string>("A", a));
            p.Add(new KeyValuePair<string, string>("X", "Search"));
            if (v.HasPacks) p.Add(new KeyValuePair<string, string>("Y", "Source"));
            p.Add(new KeyValuePair<string, string>("LT", "Sort"));
            if (v.HasTags) p.Add(new KeyValuePair<string, string>("LB RB", "Tag"));
            if (it != null && !it.Nothing) p.Add(new KeyValuePair<string, string>("R3", it.Favorite ? "Unfavorite" : "Favorite"));
            if (restricted && v.HasRestricted) p.Add(new KeyValuePair<string, string>("View", v.ShowingRestricted ? "Allowed only" : "Show all"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }
}
