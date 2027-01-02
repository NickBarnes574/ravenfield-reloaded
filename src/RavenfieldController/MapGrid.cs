// Reusable map grid + details pane (v0.32): the map browser picker and the frontend's map library both
// use it. Categories, favorite stars, check marks, lazy thumbnails (a few per frame) and the details pane.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class MapGrid
    {
        public static readonly string[] Cats = { "ALL", "★ FAVORITES", "RECENT", "RELOADED", "OFFICIAL", "CUSTOM", "SCRIPTED" };
        public int Cat;
        public RectTransform Grid;
        public ScrollRect Scroll;
        public Text Count;
        public Action<MapEntryData> OnClick;
        public Action Changed;   // search / sort / filters changed: the owner repopulates
        public readonly Dictionary<GameObject, MapEntryData> Cards = new Dictionary<GameObject, MapEntryData>();
        readonly Queue<KeyValuePair<GameObject, MapEntryData>> images = new Queue<KeyValuePair<GameObject, MapEntryData>>();
        List<MapEntryData> all = new List<MapEntryData>();
        readonly Dictionary<MapEntryData, MapFacts> facts = new Dictionary<MapEntryData, MapFacts>();
        Text searchLabel, filterLabel, emptyTitle;
        GameObject emptyPanel;
        RectTransform emptyPrompts;
        int inCategory;
        public int InCategoryCount => inCategory;

        // v0.63.1 (boards Discover 1-4): one search and one sort & filter, shared by the library and the map
        // browser. Sort and filters are saved; the search starts empty each time a map screen opens.
        public static string Search = "";
        static ConfigEntry<string> savedFilter;
        static MapFilter filter;
        public static MapFilter Filter { get { if (filter == null) filter = MapFilter.Read(savedFilter != null ? savedFilter.Value : ""); return filter; } }
        public static void Bind(ConfigFile c) { savedFilter = c.Bind("Game", "MapFilters", "", "Map library / map browser sort and filters (Y in either screen)."); }
        public static void SaveFilter() { if (savedFilter != null) savedFilter.Value = Filter.Write(); }

        // Fills parent: the toolbar (search, sort & filter), a count line, then the scrolling grid.
        public MapGrid(Transform parent, Vector2 cell, float topInset = 0f)
        {
            var bar = Kit.Child("Toolbar", parent);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48 - topInset), new Vector2(0, -topInset));
            var hl = bar.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true; hl.childAlignment = TextAnchor.MiddleLeft;
            searchLabel = ToolControl((RectTransform)bar.transform, "RF Map Search", "X", 340, () => OpenSearch());
            filterLabel = ToolControl((RectTransform)bar.transform, "RF Map Filters", "Y", 440, () => OpenFilters());
            Count = Kit.Label(parent, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -88 - topInset), new Vector2(0, -56 - topInset));
            Count.supportRichText = true; Count.horizontalOverflow = HorizontalWrapMode.Overflow;
            Grid = Kit.VScroll(parent, "Cards", out Scroll);
            Kit.Fill(Scroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -96 - topInset));
            var gl = Kit.Grid(Grid, cell, Tokens.Metrics.CardGap);
            var flex = Grid.gameObject.AddComponent<FlexGrid>(); flex.minCell = cell; flex.grid = gl;

            // Empty state (spec: say what happened and offer the way back): what hides the maps + the buttons.
            emptyPanel = Kit.Child("Empty", parent);
            Kit.Fill(emptyPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -96 - topInset - 150), new Vector2(0, -96 - topInset));
            Kit.Img(emptyPanel, Theme.Surface, true).raycastTarget = false;
            emptyTitle = Kit.Label(emptyPanel.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -66), new Vector2(-26, -18));
            var pr = Kit.Child("Prompts", emptyPanel.transform);
            Kit.Fill(pr, new Vector2(0, 0), new Vector2(1, 0), new Vector2(26, 20), new Vector2(-26, 70));
            var phl = pr.AddComponent<HorizontalLayoutGroup>(); phl.spacing = 26; phl.childControlWidth = true; phl.childControlHeight = true; phl.childForceExpandWidth = false; phl.childForceExpandHeight = false; phl.childAlignment = TextAnchor.MiddleLeft;
            emptyPrompts = (RectTransform)pr.transform;
            emptyPanel.SetActive(false);
        }

        internal static Text ToolControl(RectTransform row, string name, string glyph, float width, Action click)
        {
            var go = Kit.Child(name, row);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = width; le.minWidth = width;
            var b = Kit.MakeCard(go, Theme.Interactive);
            b.onClick.AddListener(() => click());
            var g = Kit.Child("Glyph", go.transform);
            Kit.Fill(g, new Vector2(0, 0), new Vector2(0, 1), new Vector2(Tokens.Space.M, 6), new Vector2(Tokens.Space.M + 44, -6));
            var gh = g.AddComponent<HorizontalLayoutGroup>(); gh.childControlWidth = true; gh.childControlHeight = true; gh.childAlignment = TextAnchor.MiddleLeft;
            Kit.Glyph((RectTransform)g.transform, glyph);
            var t = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M + 54, 0), new Vector2(-Tokens.Space.M, 0));
            t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        internal static string Dim(string s) => Theme.Rich(Tokens.Colors.TextSecondary) + s + "</color>";

        public void Load()
        {
            all = Lookup.Maps().OrderBy(m => OwnMaps.Is(m) ? 0 : m.IsOfficial() ? 1 : 2).ThenBy(m => Lookup.MapName(m)).ToList();
            facts.Clear();
            var recent = MatchScreen.Recent;
            for (int i = 0; i < all.Count; i++) facts[all[i]] = FactsFor(all[i], i, recent);
        }

        // A map's facts from its own metadata (also used by the F9 gallery's browser template, read-only).
        public static MapFacts FactsFor(MapEntryData m, int order, List<string> recent)
        {
            var md = m.metaData;
            int rr = recent != null ? recent.FindIndex(sc => string.Equals(sc, m.sceneName, StringComparison.OrdinalIgnoreCase)) : -1;
            return new MapFacts
            {
                Id = m.sceneName, Name = Lookup.MapName(m), Official = m.IsOfficial(), Mod = m.IsOfficial() ? "" : (m.GetModTitle() ?? ""),
                Scripted = md.hasBuiltInGameMode, Ground = md.hasGroundVehicles, Air = md.hasAirVehicles, Naval = md.hasNavalVehicles,
                Bots = md.suggestedBots, Biome = MapQuery.Nice(md.mapBiome.ToString()), Terrain = MapQuery.Nice(md.mapTerrain.ToString()),
                Order = order, RecentRank = rr,
            };
        }

        public MapFacts FactsOf(MapEntryData m) { MapFacts f; return m != null && facts.TryGetValue(m, out f) ? f : null; }
        public IEnumerable<string> ModTitles() => facts.Values.Where(f => !f.Official && !f.Own).Select(f => f.Mod);

        IEnumerable<MapEntryData> InCategory()
        {
            switch (Cat)
            {
                case 1: { var f = MatchScreen.Favorites; return all.Where(m => f.Contains(m.sceneName)); }
                case 2: return MatchScreen.Recent.Select(sc => all.FirstOrDefault(m => string.Equals(m.sceneName, sc, StringComparison.OrdinalIgnoreCase))).Where(m => m != null);
                case 3: return all.Where(m => OwnMaps.Is(m));
                case 4: return all.Where(m => m.IsOfficial());
                case 5: return all.Where(m => !m.IsOfficial() && !OwnMaps.Is(m));
                case 6: return all.Where(m => m.metaData.hasBuiltInGameMode);
            }
            return all;
        }

        // The category, then search, sort and filters. RECENT keeps its own order unless a sort is picked.
        public IEnumerable<MapEntryData> Visible()
        {
            var cat = InCategory().ToList();
            inCategory = cat.Count;
            var byFacts = cat.Where(m => facts.ContainsKey(m)).ToDictionary(m => facts[m], m => m);
            var shown = MapQuery.Apply(byFacts.Keys, Search, Filter).Select(f => byFacts[f]);
            if (Cat == 2 && Filter.Sort == MapSort.Default) { var keep = new HashSet<MapEntryData>(shown); return cat.Where(keep.Contains); }
            return shown;
        }

        public void CycleCat(int dir) { Cat = (Cat + dir + Cats.Length) % Cats.Length; }

        // The category chips (clickable); LB/RB or LT/RT glyphs around them, as the owner decides.
        public void BuildChips(RectTransform row, string leftGlyph, string rightGlyph, Action changed)
        {
            Kit.Clear(row);
            if (leftGlyph != null) Kit.Glyph(row, leftGlyph);
            for (int i = 0; i < Cats.Length; i++) { int idx = i; Kit.Tab(row, Cats[i], i == Cat, () => { Cat = idx; changed(); }); }
            if (rightGlyph != null) Kit.Glyph(row, rightGlyph);
        }

        // Rebuilds the cards; returns the first one (or null). checkedFn marks multi-selected maps.
        public GameObject Populate(Func<MapEntryData, bool> checkedFn)
        {
            Kit.Clear(Grid); Cards.Clear(); images.Clear();
            var favs = MatchScreen.Favorites;
            GameObject first = null;
            foreach (var m in Visible())
            {
                var map = m;
                var mf = FactsOf(m);
                var go = Kit.Child("RF Map " + Lookup.MapName(m), Grid);
                var b = Kit.MakeCard(go, Theme.Interactive);
                b.onClick.AddListener(() => { if (OnClick != null) OnClick(map); });
                go.AddComponent<KitRightClick>().action = () => ToggleFav(map);
                var pic = Kit.Picture(go.transform, new Vector2(6, 64), new Vector2(-6, -6), Vector2.zero, Vector2.one);
                Fallback(pic.transform.parent, Lookup.MapName(m), TS.Heading);
                images.Enqueue(new KeyValuePair<GameObject, MapEntryData>(go, m));
                var t = Kit.Label(go.transform, Lookup.MapName(m), TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 30), new Vector2(-14, 62));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = TS.SmallStatus; t.resizeTextMaxSize = TS.ItemTitle;   // spec 4: nothing critical under 16
                // One metadata line from the map's own metadata (unknown parts left out) and the vehicle tags.
                // UX-03c (spec 5): art and name first; one short metadata line, no abbreviations (vehicles are in the details).
                string meta = mf != null ? MapQuery.MetaLine(mf) : "";
                var ml = Kit.Label(go.transform, meta, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 32));
                ml.supportRichText = true; ml.horizontalOverflow = HorizontalWrapMode.Overflow;
                Selection.Mark(go, checkedFn != null && checkedFn(m), Theme.Interactive);   // picked maps: confirmed selection
                var star = Kit.Child("Star", go.transform);
                Kit.Fill(star, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -58), new Vector2(58, -12));
                Kit.Img(star, Theme.HudBacking, true);
                Kit.Label(star.transform, "★", TS.Heading, FontStyle.Bold, Kit.Accent, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                star.SetActive(favs.Contains(m.sceneName));
                Cards[go] = m;
                if (first == null) first = go;
            }
            Scroll.verticalNormalizedPosition = 1f;
            UpdateToolbar();
            return first;
        }

        // The placeholder under a picture: initials + "No preview" (shown when there is no picture at all),
        // and a "Mod icon" caption (shown when the game fell back to the mod's icon). Hidden until known.
        internal static void Fallback(Transform box, string name, int size)
        {
            var fb = Kit.Child("Fallback", box);
            Kit.Fill(fb, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Img(fb, Theme.Surface, false).raycastTarget = false;
            Kit.Label(fb.transform, MapQuery.Initials(name), size, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0, 14), Vector2.zero);
            Kit.Label(fb.transform, "No preview", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerCenter, Vector2.zero, new Vector2(1, 0), new Vector2(0, 6), new Vector2(0, 30));
            fb.SetActive(false);
            var cap = Kit.Child("ModIcon", box);
            Kit.Fill(cap, Vector2.zero, new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 26));
            Kit.Img(cap, Theme.HudBacking, false).raycastTarget = false;
            Kit.Label(cap.transform, "Mod icon", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(8, 0), Vector2.zero);
            cap.SetActive(false);
        }

        // Picture + which fallback shows: the map's preview, else the mod's icon (the game does that), else none.
        internal static void ShowPicture(Image pic, MapEntryData m)
        {
            Sprite s = null;
            try { s = m.GetOrLoadImage(); } catch { }
            Kit.SetPicture(pic, s); Kit.FillFrame(pic, OwnMaps.Is(m));
            bool own = false;
            try { own = m.IsOfficial() || OwnMaps.Is(m) || System.IO.File.Exists(m.sceneName + ".png"); } catch { }
            var box = pic.transform.parent;
            var fb = box.Find("Fallback"); if (fb != null) fb.gameObject.SetActive(s == null);
            var cap = box.Find("ModIcon"); if (cap != null) cap.gameObject.SetActive(s != null && !own);
        }

        void UpdateToolbar()
        {
            searchLabel.text = Search.Length == 0 ? Dim("Search maps") : "Search: " + Search;
            int n = Filter.Count;
            filterLabel.text = Dim("Sort") + "  <b>" + MapQuery.SortName(Filter.Sort) + "</b>  " + Dim("·  Filters") + (n > 0 ? "  <b>" + n + "</b>" : "");
            int shown = Cards.Count;
            emptyPanel.SetActive(shown == 0);
            if (shown == 0)
            {
                bool narrowed = Filter.Count > 0 || Search.Trim().Length > 0;
                emptyTitle.text = narrowed ? MapQuery.EmptyTitle(Search, Filter) : EmptyText();
                Kit.Clear(emptyPrompts);
                bool pad = UiInput.UsingPad;
                if (Filter.Count > 0) { Kit.Prompt(emptyPrompts, "Y", "Change filters", pad); Kit.Prompt(emptyPrompts, "View", "Clear all", pad); }
                if (Search.Trim().Length > 0) Kit.Prompt(emptyPrompts, "X", "Edit search", pad);
                emptyPrompts.gameObject.SetActive(narrowed);
            }
        }

        // The count line: "6 of 118 maps  ·  Biome: Snow  ·  Vehicles: Air" (+ the owner's note).
        public string CountText(string note = null)
        {
            int n = Cards.Count;
            if (n == 0) return "";
            string active = MapQuery.ActiveLine(Search, Filter);
            return MapQuery.CountLine(n, inCategory) + (active.Length > 0 ? "  ·  " + Theme.Rich(Tokens.Colors.TextPrimary) + active + "</color>" : "") + (string.IsNullOrEmpty(note) ? "" : "  ·  " + note);
        }

        public string EmptyText()
        {
            return Cat == 1 ? "No favorites yet  ·  press R3 (or right-click) on a map to add it" : Cat == 2 ? "Nothing played yet" : "No maps here";
        }

        public bool Narrowed => Filter.Count > 0 || Search.Trim().Length > 0;

        public void OpenSearch()
        {
            RenameBox.Show("Search maps", Search, s => { Search = (s ?? "").Trim(); Fire(); }, 30, s => { Search = s ?? ""; Fire(); });
        }

        public void OpenFilters()
        {
            FilterPanel.Show(FilterDefs, () => { SaveFilter(); Fire(); }, ClearAll, () => MapQuery.CountLine(Cards.Count, Math.Max(Cards.Count, inCategory)), "Maps whose metadata doesn't say stay under Any.");
        }

        static SettingDef Header(string t) => new SettingDef { Label = t, Header = true };

        List<SettingDef> FilterDefs()
        {
            var f = Filter;
            var sorts = (MapSort[])Enum.GetValues(typeof(MapSort));
            var sources = MapQuery.SourceChoices(ModTitles());
            var biomes = new[] { "" }.Concat(MapQuery.Biomes).ToArray();
            var terrains = new[] { "" }.Concat(MapQuery.Terrains).ToArray();
            return new List<SettingDef>
            {
                Header("SORT"),
                new SettingDef { Label = "Sort by", Value = () => MapQuery.SortName(f.Sort), Change = x => { int i = Array.IndexOf(sorts, f.Sort); f.Sort = sorts[((i + x) % sorts.Length + sorts.Length) % sorts.Length]; }, Reset = () => f.Sort = MapSort.Default, IsOverridden = () => f.Sort != MapSort.Default },
                Header("FILTERS"),
                new SettingDef { Label = "Source", Value = () => MapQuery.SourceName(f.Source), Change = x => f.Source = MapQuery.Step(sources, f.Source, x), Reset = () => f.Source = "", IsOverridden = () => f.Source != "" },
                new SettingDef { Label = "Vehicles", Value = () => MapQuery.VehiclesName(f.Vehicles), Change = x => f.Vehicles = MapQuery.Step(MapQuery.VehicleChoices, f.Vehicles, x), Reset = () => f.Vehicles = "", IsOverridden = () => f.Vehicles != "" },
                new SettingDef { Label = "Biome", Value = () => MapQuery.AnyOr(f.Biome), Change = x => f.Biome = MapQuery.Step(biomes, f.Biome, x), Reset = () => f.Biome = "", IsOverridden = () => f.Biome != "" },
                new SettingDef { Label = "Terrain", Value = () => MapQuery.AnyOr(f.Terrain), Change = x => f.Terrain = MapQuery.Step(terrains, f.Terrain, x), Reset = () => f.Terrain = "", IsOverridden = () => f.Terrain != "" },
                new SettingDef { Label = "Size", Value = () => MapQuery.SizeName(f.Size), Change = x => f.Size = MapQuery.Step(MapQuery.SizeChoices, f.Size, x), Reset = () => f.Size = "", IsOverridden = () => f.Size != "" },
                new SettingDef { Label = "Game mode", Value = () => MapQuery.ModeName(f.Mode), Change = x => f.Mode = MapQuery.Step(MapQuery.ModeChoices, f.Mode, x), Reset = () => f.Mode = "", IsOverridden = () => f.Mode != "" },
            };
        }

        public void ClearAll()
        {
            Search = ""; filter = new MapFilter(); SaveFilter();
            Toast.Show("Search and filters cleared");
            Fire();
        }

        internal void Fire() { Changed?.Invoke(); }

        public MapEntryData At(GameObject focus) { MapEntryData m = null; if (focus != null) Cards.TryGetValue(focus, out m); return m; }

        public GameObject Find(MapEntryData m) { foreach (var kv in Cards) if (kv.Value == m) return kv.Key; return null; }

        public void SetChecked(MapEntryData m, bool on) { var go = Find(m); if (go != null) Selection.Mark(go, on, Theme.Interactive); }

        public bool ToggleFav(MapEntryData m)
        {
            MatchScreen.ToggleFavorite(m.sceneName);
            bool on = MatchScreen.Favorites.Contains(m.sceneName);
            var go = Find(m);
            if (go != null) go.transform.Find("Star").gameObject.SetActive(on);
            Toast.Show(on ? "★ Added to favorites" : "Removed from favorites");
            return on;
        }

        public MapEntryData Random()
        {
            var maps = Cards.Values.ToList();
            if (maps.Count == 0) return null;
            var m = maps[UnityEngine.Random.Range(0, maps.Count)];
            var go = Find(m);
            if (go != null) { MenuNav.RequestFocus(go); Kit.ScrollTo(Scroll, (RectTransform)go.transform); }
            return m;
        }

        public void TickImages()
        {
            for (int i = 0; i < 3 && images.Count > 0; i++)
            {
                var kv = images.Dequeue();
                if (kv.Key == null) continue;
                var pic = kv.Key.transform.Find("Picture/Pic");
                if (pic != null) ShowPicture(pic.GetComponent<Image>(), kv.Value);
            }
        }
    }

    // SORT & FILTER (v0.63.1, board Discover 3; shared by maps and mutators since v0.63.2): a side panel over the
    // screen with settings rows. What behind updates live. X resets a row, View clears everything, Y / B close.
    internal class FilterPanel : KitScreen
    {
        public static readonly FilterPanel Instance = new FilterPanel();
        protected override bool Modal => true;
        Func<List<SettingDef>> defs;
        Action changed, clearAll;
        Func<string> countText;
        SettingsPanel panel;
        Text count, note;
        const float PanelW = 640f;   // board Discover 3: 330 px at 1280 -> ~500 at 1920, widened for the value column

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            Kit.Fill(p, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-PanelW, 0), Vector2.zero);
            KitHousing.Round(p);
            Kit.Label(p.transform, "SORT & FILTER", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -62), new Vector2(-24, -18));
            count = Kit.Label(p.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -62), new Vector2(-24, -18));
            var rows = Kit.Child("Rows", p.transform);
            Kit.Fill(rows, Vector2.zero, Vector2.one, new Vector2(12, 60), new Vector2(-12, -70));
            panel = new SettingsPanel(rows.transform);
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            panel.Changed = () => { changed?.Invoke(); UpdateCount(); };
            note = Kit.Label(p.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 16), new Vector2(-24, 50));
        }

        // defs: the rows (built fresh after Clear all); changed: save + rebuild what's behind; count: "6 of 118 maps".
        public static void Show(Func<List<SettingDef>> defs, Action changed, Action clearAll, Func<string> count, string note = null)
        {
            var s = Instance;
            s.defs = defs; s.changed = changed; s.clearAll = clearAll; s.countText = count;
            s.Open();
            s.note.text = note ?? "";
            s.panel.Set(defs());
            s.panel.Rows.Focus(1);
            s.UpdateCount();
        }

        void UpdateCount() { count.text = countText != null ? countText() : ""; }

        public override bool OnDirection(Vector2 d) => panel.Direction(MenuNav.CurrentFocus, d);
        public override bool OnPrimary() { Close(); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.Y)) { Close(); return true; }
            if (pad.Pressed(Btn.X) && panel.DefOf(focus) != null) { panel.Reset(focus); return true; }
            if (pad.Pressed(Btn.Back)) { clearAll?.Invoke(); panel.Set(defs()); panel.Refresh(); UpdateCount(); return true; }
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            SettingsPanel.AddPrompt(p, panel.DefOf(focus));
            p.Add(new KeyValuePair<string, string>("X", "Reset row"));
            p.Add(new KeyValuePair<string, string>("View", "Clear all"));
            p.Add(new KeyValuePair<string, string>("B", "Done"));
        }
    }

    // Grid cells grow to fill the row (spec 8.1: no large gaps; columns adapt to the width). Cells keep the
    // aspect of minCell, and as many columns fit as allow at least minCell's width.
    internal class FlexGrid : MonoBehaviour
    {
        public Vector2 minCell;
        public GridLayoutGroup grid;
        float lastW = -1f;

        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            var vp = rt.parent as RectTransform;
            float w = vp != null ? vp.rect.width : rt.rect.width;
            if (grid == null || w <= 0f || Mathf.Abs(w - lastW) < 0.5f) return;
            lastW = w;
            float gap = grid.spacing.x, inner = w - grid.padding.left - grid.padding.right;
            int cols = Mathf.Max(1, Mathf.FloorToInt((inner + gap) / (minCell.x + gap)));
            float cw = Mathf.Floor((inner - gap * (cols - 1)) / cols);
            grid.cellSize = new Vector2(cw, Mathf.Round(cw * minCell.y / minCell.x));
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = cols;
        }
    }

    // The details pane next to a map grid: picture, name (with star), info lines.
    // Map browser details (UX-03c, visual 09): art, name, source, label/value facts, and a note on what A does
    // to this map (focused only / current selection / marked). Facts come from the map's own metadata.
    internal class MapDetails
    {
        readonly Image pic;
        readonly Text name, source;
        readonly KitFacts facts;
        readonly GameObject note;
        public MapEntryData Shown;
        string shownNote;

        public MapDetails(GameObject panel, float picHeight, float bottomInset)
        {
            KitHousing.Round(panel);
            float pad = Tokens.Space.XL;
            pic = Kit.Picture(panel.transform, new Vector2(pad, -pad - picHeight), new Vector2(-pad, -pad), new Vector2(0, 1), new Vector2(1, 1));
            Kit.ShowWhole(pic);
            Kit.Round(pic.transform.parent.GetComponent<Image>(), Kit.Radius.Control);
            MapGrid.Fallback(pic.transform.parent, "", TS.Display);
            float y = -pad - picHeight - Tokens.Space.L;
            name = Kit.Label(panel.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, y - 44), new Vector2(-pad, y));
            KitFitLabel.Attach(name);
            source = Kit.Label(panel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, y - 74), new Vector2(-pad, y - 48));
            KitFitLabel.Attach(source);
            var fw = Kit.Child("Facts", panel.transform);
            Kit.Fill(fw, new Vector2(0, 0), new Vector2(1, 1), new Vector2(pad, bottomInset + 48), new Vector2(-pad, y - 90));
            facts = KitControls.FactRows(fw.transform);
            var fr = facts.Root;
            fr.anchorMin = new Vector2(0, 1); fr.anchorMax = new Vector2(1, 1); fr.pivot = new Vector2(0.5f, 1); fr.anchoredPosition = Vector2.zero;
            fr.sizeDelta = new Vector2(0, fr.sizeDelta.y);   // Kit.Child starts at 100 x 100: without this the rows were 100 px wider than the mask and both ends were clipped (0.79.0 shots)
            fr.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fw.AddComponent<RectMask2D>();   // a short panel (1280x800) clips the last rows instead of overlapping the note
            var nw = Kit.Child("Note", panel.transform);
            Kit.Fill(nw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, bottomInset), new Vector2(-pad, bottomInset + 32));
            note = KitControls.Status(nw.transform, StatusKind.Info, "");
            Kit.Fill(note, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public void Show(MapEntryData m, MapFacts f, string noteText, StatusKind noteKind, bool force = false)
        {
            if (m == null) return;
            if (m != Shown || force)
            {
                Shown = m;
                var initials = pic.transform.parent.Find("Fallback");
                if (initials != null) initials.GetComponentInChildren<Text>().text = MapQuery.Initials(Lookup.MapName(m));
                MapGrid.ShowPicture(pic, m);
                KitFitLabel.SetText(name, Lookup.MapName(m) + (MatchScreen.Favorites.Contains(m.sceneName) ? "  ★" : ""));
                KitFitLabel.SetText(source, f == null ? "" : (f.Own ? "Reloaded battlefield" : f.Official ? "Official battlefield" : "Custom battlefield") + (f.Scripted ? "  ·  plays its own mode" : ""));
                facts.Set(f != null ? MapQuery.DetailRows(f) : null);
            }
            string key = noteKind + noteText;
            if (key != shownNote) { shownNote = key; KitControls.SetStatus(note, noteKind, noteText); }
        }
    }
}
