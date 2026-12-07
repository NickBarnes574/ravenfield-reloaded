// Reusable pickers for the rebuilt menus: action menu, game mode browser, map browser and a rename box.
// Each is a KitScreen pushed on the stack; picking calls back and closes, and focus returns to the
// element that opened it.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    // ---------- action menu (View button / right-click) ----------
    internal class ActionMenu : KitScreen
    {
        public static readonly ActionMenu Instance = new ActionMenu();
        protected override bool Modal => true;
        Text title;
        RectTransform list;
        RectTransform panel;

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            panel = (RectTransform)p.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f); panel.pivot = new Vector2(0.5f, 0.5f);
            Kit.Img(p, Kit.CardHi, true);
            var vl = p.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(24, 24, 22, 24); vl.spacing = 10; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false;
            var fit = p.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var tgo = Kit.Child("Title", panel);
            title = Kit.Txt(tgo, "", 22, FontStyle.Bold, Kit.Muted, TextAnchor.MiddleLeft);
            tgo.AddComponent<LayoutElement>().preferredHeight = 40;
            list = (RectTransform)Kit.Child("Items", panel).transform;
            var il = list.gameObject.AddComponent<VerticalLayoutGroup>();
            il.spacing = 8; il.childControlWidth = true; il.childControlHeight = true; il.childForceExpandHeight = false;
        }

        public static void Show(string heading, List<KeyValuePair<string, Action>> items)
        {
            var m = Instance;
            m.Open();
            m.title.text = heading.ToUpperInvariant();
            m.panel.sizeDelta = new Vector2(560, 0);
            Kit.Clear(m.list);
            GameObject first = null;
            foreach (var it in items)
            {
                var act = it.Value;
                var b = Kit.Button(m.list, it.Key, it.Key.StartsWith("Delete") || it.Key.StartsWith("Remove") || it.Key.StartsWith("Quit") ? Kit.Style.Danger : Kit.Style.Secondary,
                    () => { m.Close(); act?.Invoke(); });
                b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                if (first == null) first = b.gameObject;
            }
            if (first != null) MenuNav.RequestFocus(first);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Choose"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }

    // ---------- rename box ----------
    internal class RenameBox : KitScreen
    {
        public static readonly RenameBox Instance = new RenameBox();
        protected override bool Modal => true;
        InputField field;
        Text title;
        Action<string> done;

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            var rt = (RectTransform)p.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(760, 250);
            Kit.Img(p, Kit.CardHi, true);
            title = Kit.Label(p.transform, "", 22, FontStyle.Bold, Kit.Muted, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -60), new Vector2(-28, -24));
            var f = Kit.Child("RF Name Field", p.transform);
            Kit.Fill(f, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -140), new Vector2(-28, -72));
            var img = Kit.Img(f, new Color(1, 1, 1, 0.08f), true); img.raycastTarget = true;
            field = f.AddComponent<InputField>(); field.targetGraphic = img;
            var tx = Kit.Label(f.transform, "", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(18, 0), new Vector2(-18, 0));
            tx.supportRichText = false;
            field.textComponent = tx; field.characterLimit = 40; field.lineType = InputField.LineType.SingleLine;
            field.onEndEdit.AddListener(s => { if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) OnPrimary(); });
            var row = Kit.Child("Buttons", p.transform);
            Kit.Fill(row, new Vector2(0, 0), new Vector2(1, 0), new Vector2(28, 24), new Vector2(-28, 84));
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleRight; hl.spacing = 12; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false;
            Kit.Button(row.transform, "CANCEL", Kit.Style.Secondary, Close, 180);
            Kit.Button(row.transform, "SAVE", Kit.Style.Primary, () => OnPrimary(), 180);
        }

        public static void Show(string heading, string value, Action<string> onDone)
        {
            var b = Instance;
            b.Open();
            b.title.text = heading.ToUpperInvariant();
            b.field.text = value;
            b.done = onDone;
            MenuNav.RequestFocus(b.field.gameObject);
            b.field.ActivateInputField();
        }

        public override bool OnPrimary()
        {
            string s = (field.text ?? "").Trim();
            Close();
            if (s.Length > 0) done?.Invoke(s);
            return true;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Type"));
            p.Add(new KeyValuePair<string, string>("Start", "Save"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }

    // ---------- game mode browser ----------
    internal class ModePicker : KitScreen
    {
        public static readonly ModePicker Instance = new ModePicker();
        RectTransform grid;
        Image detailImage;
        Text detailName, detailMeta, detailSettings;
        readonly Dictionary<GameObject, GameModeInfo> cards = new Dictionary<GameObject, GameModeInfo>();
        GameModeInfo current, shown;
        Action<GameModeInfo> picked;

        protected override void Build()
        {
            TitleText.text = "GAME MODE";
            var left = Kit.Child("Modes", Body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0.5f, 1), Vector2.zero, new Vector2(-16, 0));
            grid = (RectTransform)left.transform;
            var gl = left.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(420, 236); gl.spacing = new Vector2(18, 18); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;

            var right = Kit.Child("Details", Body);
            Kit.Fill(right, new Vector2(0.5f, 0), new Vector2(1, 1), new Vector2(16, 0), Vector2.zero);
            Kit.Img(right, Kit.CardHi, true);
            detailImage = Kit.Picture(right.transform, new Vector2(0, -320), Vector2.zero, new Vector2(0, 1), new Vector2(1, 1));
            detailName = Kit.Label(right.transform, "", 44, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -400), new Vector2(-32, -344));
            detailMeta = Kit.Label(right.transform, "", 18, FontStyle.Bold, Kit.Accent, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -436), new Vector2(-32, -408));
            detailSettings = Kit.Label(right.transform, "", 23, FontStyle.Normal, new Color(0.85f, 0.87f, 0.9f), TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(32, 24), new Vector2(-32, -460));
            detailSettings.lineSpacing = 1.25f; detailSettings.supportRichText = true; detailSettings.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        public static void Show(string context, string currentName, Action<GameModeInfo> onPick)
        {
            var m = Instance;
            m.Open();
            m.SubText.text = context;
            m.current = Lookup.Mode(currentName);
            m.picked = onPick;
            m.Populate();
        }

        void Populate()
        {
            Kit.Clear(grid); cards.Clear(); shown = null;
            GameObject focus = null;
            foreach (var mode in Lookup.Modes())
            {
                var info = mode;
                var go = Kit.Child("RF Mode " + mode.name, grid);
                var b = Kit.MakeCard(go, Kit.Card);
                b.onClick.AddListener(() => { Close(); picked?.Invoke(info); });
                var pic = Kit.Picture(go.transform, new Vector2(6, 60), new Vector2(-6, -6), Vector2.zero, Vector2.one);
                Kit.SetPicture(pic, mode.image);
                if (pic.sprite != null) pic.color = new Color(1, 1, 1, 0.85f);
                Kit.Label(go.transform, mode.name.ToUpperInvariant(), 24, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 8), new Vector2(-20, 56));
                if (mode == current)
                {
                    var tag = Kit.Child("Current", go.transform);
                    Kit.Fill(tag, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-132, -48), new Vector2(-14, -14));
                    Kit.Img(tag, Kit.Accent, true);
                    Kit.Label(tag.transform, "CURRENT", 15, FontStyle.Bold, Kit.Dark, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    focus = go;
                }
                cards[go] = mode;
                if (focus == null) focus = go;
            }
            if (focus != null) MenuNav.RequestFocus(focus);
        }

        public override void Tick()
        {
            var f = MenuNav.CurrentFocus;
            GameModeInfo m = null;
            if (f != null && cards.TryGetValue(f, out var mm)) m = mm;
            if (m == null) m = current ?? cards.Values.FirstOrDefault();
            if (m == shown || m == null) return;
            shown = m;
            Kit.SetPicture(detailImage, m.image);
            detailName.text = m.name.ToUpperInvariant();
            var about = Lookup.ModeAbout(m);
            detailMeta.text = about[0] + (m == current ? "  ·  CURRENT" : "");
            detailSettings.text = about[1] + "\n\n<color=#9aa0aa>WIN BY</color>   " + about[2] + "\n<color=#9aa0aa>RESPAWNS</color>   " + about[3];
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("B", current != null ? "Back (keep " + current.name + ")" : "Back"));
        }
    }

    // ---------- map browser ----------
    internal class MapBrowser : KitScreen
    {
        public static readonly MapBrowser Instance = new MapBrowser();
        static readonly string[] Cats = { "ALL", "★ FAVORITES", "RECENT", "OFFICIAL", "CUSTOM", "SCRIPTED" };
        int cat;
        bool multi;
        RectTransform grid;
        ScrollRect gridScroll;
        Image detailImage;
        Text detailName, detailInfo, countText;
        Button confirm;
        readonly Dictionary<GameObject, MapEntryData> cards = new Dictionary<GameObject, MapEntryData>();
        readonly List<MapEntryData> selected = new List<MapEntryData>();
        readonly Queue<KeyValuePair<Image, MapEntryData>> images = new Queue<KeyValuePair<Image, MapEntryData>>();
        MapEntryData shown;
        Action<List<MapEntryData>> done;
        List<MapEntryData> all;

        protected override void Build()
        {
            var left = Kit.Child("Grid", Body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-620, 0));
            countText = Kit.Label(left.transform, "", 18, FontStyle.Normal, Kit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), new Vector2(0, 0));
            grid = Kit.VScroll(left.transform, "Cards", out gridScroll);
            Kit.Fill(gridScroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));
            Kit.Grid(grid, new Vector2(282, 206), 16);

            var right = Kit.Child("Details", Body);
            Kit.Fill(right, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-590, 0), Vector2.zero);
            Kit.Img(right, Kit.CardHi, true);
            detailImage = Kit.Picture(right.transform, new Vector2(0, -330), Vector2.zero, new Vector2(0, 1), new Vector2(1, 1));
            detailName = Kit.Label(right.transform, "", 40, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -406), new Vector2(-30, -350));
            detailInfo = Kit.Label(right.transform, "", 21, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(30, 24), new Vector2(-30, -424));
            detailInfo.lineSpacing = 1.4f; detailInfo.supportRichText = true;

            confirm = Kit.Button(ActionRow, "ADD MAPS", Kit.Style.Primary, () => OnPrimary(), 260);
        }

        // multiSelect: A toggles maps and Start adds them all; otherwise A picks one map.
        public static void Show(string heading, string context, bool multiSelect, Action<List<MapEntryData>> onDone)
        {
            var b = Instance;
            b.Open();
            b.TitleText.text = heading;
            b.SubText.text = context;
            b.multi = multiSelect; b.done = onDone;
            b.selected.Clear();
            b.all = Lookup.Maps().OrderBy(m => m.IsOfficial() ? 0 : 1).ThenBy(m => Lookup.MapName(m)).ToList();
            b.confirm.gameObject.SetActive(multiSelect);
            b.BuildTabs(); b.Populate();
        }

        void BuildTabs()
        {
            Kit.Clear(TabRow);
            Kit.Glyph(TabRow, "LB");
            for (int i = 0; i < Cats.Length; i++) { int idx = i; Kit.Tab(TabRow, Cats[i], i == cat, () => { cat = idx; BuildTabs(); Populate(); }); }
            Kit.Glyph(TabRow, "RB");
        }

        public override bool OnTab(int dir) { cat = (cat + dir + Cats.Length) % Cats.Length; BuildTabs(); Populate(); return true; }

        IEnumerable<MapEntryData> Visible()
        {
            switch (cat)
            {
                case 1: { var f = MatchScreen.Favorites; return all.Where(m => f.Contains(m.sceneName)); }
                case 2: return MatchScreen.Recent.Select(sc => all.FirstOrDefault(m => string.Equals(m.sceneName, sc, StringComparison.OrdinalIgnoreCase))).Where(m => m != null);
                case 3: return all.Where(m => m.IsOfficial());
                case 4: return all.Where(m => !m.IsOfficial());
                case 5: return all.Where(m => m.metaData.hasBuiltInGameMode);
            }
            return all;
        }

        void Populate()
        {
            Kit.Clear(grid); cards.Clear(); images.Clear(); shown = null;
            var maps = Visible().ToList();
            var favs = MatchScreen.Favorites;
            GameObject first = null;
            foreach (var m in maps)
            {
                var map = m;
                var go = Kit.Child("RF Map " + Lookup.MapName(m), grid);
                var b = Kit.MakeCard(go, Kit.Card);
                b.onClick.AddListener(() => Pick(map));
                go.AddComponent<KitRightClick>().action = () => ToggleFav(map);
                var pic = Kit.Picture(go.transform, new Vector2(6, 50), new Vector2(-6, -6), Vector2.zero, Vector2.one);
                images.Enqueue(new KeyValuePair<Image, MapEntryData>(pic, m));
                var t = Kit.Label(go.transform, Lookup.MapName(m).ToUpperInvariant(), 19, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 48));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = 19;
                var check = Kit.Child("Check", go.transform);
                Kit.Fill(check, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-58, -58), new Vector2(-12, -12));
                Kit.Img(check, Kit.Accent, true);
                Kit.Label(check.transform, "✓", 28, FontStyle.Bold, Kit.Dark, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                check.SetActive(selected.Contains(m));
                var star = Kit.Child("Star", go.transform);
                Kit.Fill(star, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -58), new Vector2(58, -12));
                Kit.Img(star, new Color(0, 0, 0, 0.6f), true);
                Kit.Label(star.transform, "★", 28, FontStyle.Bold, Kit.Accent, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                star.SetActive(favs.Contains(m.sceneName));
                cards[go] = m;
                if (first == null) first = go;
            }
            countText.text = maps.Count == 0 && cat == 1 ? "No favorites yet  ·  press R3 (or right-click) on a map to add it"
                : maps.Count == 0 && cat == 2 ? "Nothing played yet"
                : maps.Count + (maps.Count == 1 ? " map" : " maps") + (multi ? "  ·  A selects several, Start adds them" : "");
            gridScroll.verticalNormalizedPosition = 1f;
            UpdateConfirm();
            if (first != null) MenuNav.RequestFocus(first);
        }

        void Pick(MapEntryData m)
        {
            if (!multi) { Close(); done?.Invoke(new List<MapEntryData> { m }); return; }
            if (selected.Contains(m)) selected.Remove(m); else selected.Add(m);
            foreach (var kv in cards) if (kv.Value == m) kv.Key.transform.Find("Check").gameObject.SetActive(selected.Contains(m));
            UpdateConfirm();
        }

        void UpdateConfirm()
        {
            if (!multi) return;
            confirm.GetComponentInChildren<Text>().text = selected.Count == 0 ? "ADD HIGHLIGHTED MAP" : "ADD " + selected.Count + (selected.Count == 1 ? " MAP" : " MAPS");
        }

        public override bool OnPrimary()
        {
            var list = new List<MapEntryData>(selected);
            if (list.Count == 0)
            {
                var f = MenuNav.CurrentFocus;
                if (f != null && cards.TryGetValue(f, out var m)) list.Add(m);
            }
            if (list.Count == 0) return true;
            Close();
            done?.Invoke(list);
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) PickRandom();
            if (pad.Pressed(Btn.RStick) && focus != null && cards.TryGetValue(focus, out var m)) ToggleFav(m);
            return false;
        }

        void ToggleFav(MapEntryData m)
        {
            MatchScreen.ToggleFavorite(m.sceneName);
            bool on = MatchScreen.Favorites.Contains(m.sceneName);
            foreach (var kv in cards) if (kv.Value == m) kv.Key.transform.Find("Star").gameObject.SetActive(on);
            shown = null;
            Toast.Show(on ? "★ Added to favorites" : "Removed from favorites");
        }

        void PickRandom()
        {
            var maps = Visible().ToList();
            if (maps.Count == 0) return;
            var m = maps[UnityEngine.Random.Range(0, maps.Count)];
            foreach (var kv in cards) if (kv.Value == m) { MenuNav.RequestFocus(kv.Key); Kit.ScrollTo(gridScroll, (RectTransform)kv.Key.transform); }
            if (multi) { if (!selected.Contains(m)) Pick(m); }
            else Pick(m);
            Toast.Show("Random: " + Lookup.MapName(m));
        }

        public override void Tick()
        {
            for (int i = 0; i < 3 && images.Count > 0; i++)
            {
                var kv = images.Dequeue();
                if (kv.Key == null) continue;
                try { Kit.SetPicture(kv.Key, kv.Value.GetOrLoadImage()); } catch { }
            }
            var f = MenuNav.CurrentFocus;
            MapEntryData m = null;
            if (f != null) cards.TryGetValue(f, out m);
            if (m == null || m == shown) return;
            shown = m;
            try { Kit.SetPicture(detailImage, m.GetOrLoadImage()); } catch { Kit.SetPicture(detailImage, null); }
            detailName.text = Lookup.MapName(m).ToUpperInvariant() + (MatchScreen.Favorites.Contains(m.sceneName) ? "  ★" : "");
            detailInfo.text = Lookup.MapInfo(m);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", multi ? "Select" : "Choose"));
            if (multi) p.Add(new KeyValuePair<string, string>("Start", "Add"));
            p.Add(new KeyValuePair<string, string>("X", "Random"));
            p.Add(new KeyValuePair<string, string>("R3", "Favorite"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Category"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
