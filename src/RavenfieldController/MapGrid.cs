// Reusable map grid + details pane (v0.32): the map browser picker and the frontend's map library both
// use it. Categories, favorite stars, check marks, lazy thumbnails (a few per frame) and the details pane.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class MapGrid
    {
        public static readonly string[] Cats = { "ALL", "★ FAVORITES", "RECENT", "OFFICIAL", "CUSTOM", "SCRIPTED" };
        public int Cat;
        public RectTransform Grid;
        public ScrollRect Scroll;
        public Text Count;
        public Action<MapEntryData> OnClick;
        public readonly Dictionary<GameObject, MapEntryData> Cards = new Dictionary<GameObject, MapEntryData>();
        readonly Queue<KeyValuePair<Image, MapEntryData>> images = new Queue<KeyValuePair<Image, MapEntryData>>();
        List<MapEntryData> all = new List<MapEntryData>();

        // Fills parent: a count line on top and the scrolling grid under it.
        public MapGrid(Transform parent, Vector2 cell, float topInset = 0f)
        {
            Count = Kit.Label(parent, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30 - topInset), new Vector2(0, -topInset));
            Grid = Kit.VScroll(parent, "Cards", out Scroll);
            Kit.Fill(Scroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40 - topInset));
            var gl = Kit.Grid(Grid, cell, Tokens.Metrics.CardGap);
            var flex = Grid.gameObject.AddComponent<FlexGrid>(); flex.minCell = cell; flex.grid = gl;
        }

        public void Load() { all = Lookup.Maps().OrderBy(m => m.IsOfficial() ? 0 : 1).ThenBy(m => Lookup.MapName(m)).ToList(); }

        public IEnumerable<MapEntryData> Visible()
        {
            switch (Cat)
            {
                case 1: { var f = MatchScreen.Favorites; return all.Where(m => f.Contains(m.sceneName)); }
                case 2: return MatchScreen.Recent.Select(sc => all.FirstOrDefault(m => string.Equals(m.sceneName, sc, StringComparison.OrdinalIgnoreCase))).Where(m => m != null);
                case 3: return all.Where(m => m.IsOfficial());
                case 4: return all.Where(m => !m.IsOfficial());
                case 5: return all.Where(m => m.metaData.hasBuiltInGameMode);
            }
            return all;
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
                var go = Kit.Child("RF Map " + Lookup.MapName(m), Grid);
                var b = Kit.MakeCard(go, Theme.Interactive);
                b.onClick.AddListener(() => { if (OnClick != null) OnClick(map); });
                go.AddComponent<KitRightClick>().action = () => ToggleFav(map);
                var pic = Kit.Picture(go.transform, new Vector2(6, 50), new Vector2(-6, -6), Vector2.zero, Vector2.one);
                images.Enqueue(new KeyValuePair<Image, MapEntryData>(pic, m));
                var t = Kit.Label(go.transform, Lookup.MapName(m).ToUpperInvariant(), TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 48));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = TS.SmallStatus; t.resizeTextMaxSize = TS.Body;   // spec 4: nothing critical under 16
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
            return first;
        }

        public string EmptyText()
        {
            return Cat == 1 ? "No favorites yet  ·  press R3 (or right-click) on a map to add it" : Cat == 2 ? "Nothing played yet" : "No maps here";
        }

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
            var maps = Visible().ToList();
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
                try { Kit.SetPicture(kv.Key, kv.Value.GetOrLoadImage()); } catch { }
            }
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
    internal class MapDetails
    {
        readonly Image pic;
        readonly Text name, info;
        public MapEntryData Shown;

        public MapDetails(GameObject panel, float picHeight, float bottomInset)
        {
            Kit.Img(panel, Theme.Surface, true);
            pic = Kit.Picture(panel.transform, new Vector2(0, -picHeight), Vector2.zero, new Vector2(0, 1), new Vector2(1, 1));
            name = Kit.Label(panel.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -picHeight - 70), new Vector2(-26, -picHeight - 18));
            name.resizeTextForBestFit = true; name.resizeTextMinSize = TS.ItemTitle; name.resizeTextMaxSize = TS.Heading;
            info = Kit.Label(panel.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, bottomInset), new Vector2(-26, -picHeight - 84));
            info.lineSpacing = 1.35f; info.supportRichText = true;
        }

        public void Show(MapEntryData m, bool force = false)
        {
            if (m == null || (m == Shown && !force)) return;
            Shown = m;
            try { Kit.SetPicture(pic, m.GetOrLoadImage()); } catch { Kit.SetPicture(pic, null); }
            name.text = Lookup.MapName(m).ToUpperInvariant() + (MatchScreen.Favorites.Contains(m.sceneName) ? "  ★" : "");
            info.text = Lookup.MapInfo(m);
        }
    }
}
