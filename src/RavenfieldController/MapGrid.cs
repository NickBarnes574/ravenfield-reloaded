// Reusable map grid + details pane (v0.32): the map browser picker and the frontend's map library both
// use it. Categories, favorite stars, check marks, lazy thumbnails (a few per frame) and the details pane.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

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
            Count = Kit.Label(parent, "", 18, FontStyle.Normal, Kit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30 - topInset), new Vector2(0, -topInset));
            Grid = Kit.VScroll(parent, "Cards", out Scroll);
            Kit.Fill(Scroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40 - topInset));
            Kit.Grid(Grid, cell, 16);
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
                var b = Kit.MakeCard(go, Kit.Card);
                b.onClick.AddListener(() => { if (OnClick != null) OnClick(map); });
                go.AddComponent<KitRightClick>().action = () => ToggleFav(map);
                var pic = Kit.Picture(go.transform, new Vector2(6, 50), new Vector2(-6, -6), Vector2.zero, Vector2.one);
                images.Enqueue(new KeyValuePair<Image, MapEntryData>(pic, m));
                var t = Kit.Label(go.transform, Lookup.MapName(m).ToUpperInvariant(), 19, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 48));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = 19;
                var check = Kit.Child("Check", go.transform);
                Kit.Fill(check, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-58, -58), new Vector2(-12, -12));
                Kit.Img(check, Kit.Accent, true);
                Kit.Label(check.transform, "✓", 28, FontStyle.Bold, Kit.Dark, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                check.SetActive(checkedFn != null && checkedFn(m));
                var star = Kit.Child("Star", go.transform);
                Kit.Fill(star, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -58), new Vector2(58, -12));
                Kit.Img(star, new Color(0, 0, 0, 0.6f), true);
                Kit.Label(star.transform, "★", 28, FontStyle.Bold, Kit.Accent, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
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

        public void SetChecked(MapEntryData m, bool on) { var go = Find(m); if (go != null) go.transform.Find("Check").gameObject.SetActive(on); }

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

    // The details pane next to a map grid: picture, name (with star), info lines.
    internal class MapDetails
    {
        readonly Image pic;
        readonly Text name, info;
        public MapEntryData Shown;

        public MapDetails(GameObject panel, float picHeight, float bottomInset)
        {
            Kit.Img(panel, Kit.CardHi, true);
            pic = Kit.Picture(panel.transform, new Vector2(0, -picHeight), Vector2.zero, new Vector2(0, 1), new Vector2(1, 1));
            name = Kit.Label(panel.transform, "", 36, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -picHeight - 70), new Vector2(-26, -picHeight - 18));
            name.resizeTextForBestFit = true; name.resizeTextMinSize = 20; name.resizeTextMaxSize = 36;
            info = Kit.Label(panel.transform, "", 20, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, bottomInset), new Vector2(-26, -picHeight - 84));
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
