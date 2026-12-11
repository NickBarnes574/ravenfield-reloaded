// Modern menu skin: restyles the game's own uGUI menus (main menu, instant action, options,
// loadout, deploy, pause...) in the Mod Settings look: rounded dark cards, orange accents,
// slim sliders, round knobs and check boxes. Only looks change; every button still runs the
// game's own code, so all features and other mods keep working. Turn off with Interface.ModernMenus
// (the original look comes back straight away).
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class Skin
    {
        static ConfigEntry<bool> on, hints, rebuilt;
        public static bool Enabled => on != null && on.Value;
        public static bool ShowMenuHints => hints == null || hints.Value;
        public static bool RebuiltScreens => Enabled && (rebuilt == null || rebuilt.Value);

        // Palette (matches the Mod Settings panel).
        public static readonly Color Accent = Theme.Accent;
        public static readonly Color Panel = Theme.Background;
        public static readonly Color Card = Theme.Interactive;
        public static readonly Color CardHover = Theme.InteractiveHi;
        public static readonly Color Track = Theme.Interactive;
        public static readonly Color On = Theme.Success;

        // HUD and effect canvases are left alone; everything else is a menu.
        static readonly HashSet<string> Skip = new HashSet<string>
        {
            "New Ingame UI", "Damage UI", "Detection UI", "Kill Indicator UI", "Effect UI", "Cinematic UI Canvas",
            "Ravenfield Console", "Key Binding Glyph Canvas", "Ingame Dialog UI", "Icon UI Canvas",
        };

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Interface", "ModernMenus", true, "Restyle the game's menus (main menu, instant action, options, loadout, deploy, pause) in the same modern look as this panel. Off restores the original look.");
            on.SettingChanged += (s, e) => { if (!on.Value) { RestoreAll(); Screens.RestoreAll(); } else nextScan = 0f; };
            hints = c.Bind("Interface", "MenuButtonPrompts", true, "Show controller button prompts along the bottom of the game's menus.");
            rebuilt = c.Bind("Interface", "RebuiltScreens", true, "Use the redesigned pause menu, loadout and deploy screens (needs Modern Menus). Off keeps the game's layout with the modern look.");
            rebuilt.SettingChanged += (s, e) => { if (!rebuilt.Value) Screens.RestoreAll(); };
            Screens.BindDeploy(c);
        }

        // ---------- generated sprites ----------
        static Sprite round, knob, check;
        // rf_round geometry in sprite pixels (100 px per unit = canvas units at multiplier 1). Kit.Round scales it per radius.
        public const float RoundCorner = KitModel.SpriteCorner, RoundBorder = KitModel.SpriteBorder;
        public static Sprite Round()
        {
            if (round != null) return round;
            const int n = 64; const float r = RoundCorner;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
                }
            t.Apply();
            round = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(RoundBorder, RoundBorder, RoundBorder, RoundBorder));
            round.name = "rf_round";
            return round;
        }
        // A stadium (pill) shape at any size: a disc whose 9-slice border is its radius, so stretching it only
        // lengthens the straight middle. Switch tracks, slider tracks and fills (UI Kit 2.0).
        static Sprite pill;
        public static Sprite Pill()
        {
            if (pill != null) return pill;
            const int n = 64; const float r = n / 2f;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                    t.SetPixel(x, y, Theme.White(Mathf.Clamp01(r - d + 0.5f)));
                }
            t.Apply();
            pill = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(KitModel.PillBorder, KitModel.PillBorder, KitModel.PillBorder, KitModel.PillBorder));   // r - 1
            pill.name = "rf_pill";
            return pill;
        }
        public static Sprite Knob()
        {
            if (knob != null) return knob;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float c = (n - 1) / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(28f - d + 0.5f);
                    float shade = d > 22f ? 0.82f : 1f; // faint ring for depth
                    t.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            t.Apply();
            knob = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            knob.name = "rf_knob";
            return knob;
        }
        public static Sprite Check()
        {
            if (check != null) return check;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Vector2 a = new Vector2(16, 33), b = new Vector2(27, 21), cc = new Vector2(49, 44);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x, y);
                    float d = Mathf.Min(Seg(p, a, b), Seg(p, b, cc));
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(4.5f - d)));
                }
            t.Apply();
            check = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            check.name = "rf_check";
            return check;
        }
        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float h = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - a - ab * h).magnitude;
        }

        // ---------- originals (to restore) ----------
        class ImgState { public Image img; public Sprite sprite; public Image.Type type; public Color color; public bool raycast; }
        class SelState { public Selectable sel; public ColorBlock colors; }
        class RawState { public RawImage raw; public Color color; }
        static readonly Dictionary<int, ImgState> imgs = new Dictionary<int, ImgState>();
        static readonly Dictionary<int, SelState> sels = new Dictionary<int, SelState>();
        static readonly Dictionary<int, RawState> raws = new Dictionary<int, RawState>();
        static readonly HashSet<int> done = new HashSet<int>();

        static void SaveImg(Image i) { if (!imgs.ContainsKey(i.GetInstanceID())) imgs[i.GetInstanceID()] = new ImgState { img = i, sprite = i.sprite, type = i.type, color = i.color }; }
        static void SaveSel(Selectable s) { if (!sels.ContainsKey(s.GetInstanceID())) sels[s.GetInstanceID()] = new SelState { sel = s, colors = s.colors }; }

        static void RestoreAll()
        {
            foreach (var st in imgs.Values) if (st.img != null) { st.img.sprite = st.sprite; st.img.type = st.type; st.img.color = st.color; }
            foreach (var st in sels.Values) if (st.sel != null) st.sel.colors = st.colors;
            foreach (var st in raws.Values) if (st.raw != null) st.raw.color = st.color;
            imgs.Clear(); sels.Clear(); raws.Clear(); done.Clear();
        }

        // ---------- scanning ----------
        static float nextScan;
        static int lastScene;
        static readonly List<Selectable> selBuf = new List<Selectable>();
        static readonly List<Image> imgBuf = new List<Image>();
        static readonly List<RawImage> rawBuf = new List<RawImage>();
        public static void Tick()
        {
            if (!Enabled) return;
            // A new scene restyles straight away; otherwise menus are rescanned often (screens appear as you
            // navigate) and gameplay rarely (its menus were styled while hidden, at load or on the deploy screen).
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            bool newScene = scene != lastScene;
            if (newScene) { lastScene = scene; nextScan = 0f; queue.Clear(); }
            // PERF-2 (LightMenuScans): after the first pass of a scene, restyle one canvas per frame instead of every
            // canvas in one frame (a 5-10 ms spike every 0.4 s in menus). A new scene still restyles at once.
            if (PerfFixes.LightMenus && !newScene && queue.Count > 0)
            {
                var next = queue.Dequeue();
                try { if (next != null) StyleCanvas(next); }
                catch (System.Exception e) { Plugin.Log.LogWarning("Menu skin: " + e.Message); }
                return;
            }
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + (MenuNav.MenuMode ? 0.4f : 3f);
            try
            {
                // Every menu canvas in the scene, hidden ones included, so screens are restyled before they first appear.
                foreach (var cv in Resources.FindObjectsOfTypeAll<Canvas>())
                {
                    if (cv == null || !cv.gameObject.scene.IsValid() || !IsRoot(cv)) continue;
                    if (cv.renderMode == RenderMode.WorldSpace || Skip.Contains(cv.name) || cv.name.StartsWith("RF ")) continue;
                    // The top score bar shares the generic name "Canvas" with overlays: skip unnamed canvases
                    // that hold no buttons.
                    if (cv.name == "Canvas" && cv.GetComponentInChildren<Selectable>(true) == null) continue;
                    if (PerfFixes.LightMenus && !newScene) queue.Enqueue(cv);
                    else StyleCanvas(cv);
                }
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Menu skin: " + e.Message); nextScan = Time.unscaledTime + 5f; }
        }

        static readonly Queue<Canvas> queue = new Queue<Canvas>();
        static void StyleCanvas(Canvas cv)
        {
            // Reused lists: fresh arrays every scan fed the garbage collector.
            cv.GetComponentsInChildren(true, selBuf); foreach (var sel in selBuf) Style(sel);
            cv.GetComponentsInChildren(true, imgBuf); foreach (var img in imgBuf) StylePanel(img);
            cv.GetComponentsInChildren(true, rawBuf); foreach (var raw in rawBuf) StyleRaw(raw);
        }

        static bool IsRoot(Canvas cv)
        {
            for (var t = cv.transform.parent; t != null; t = t.parent) if (t.GetComponent<Canvas>() != null) return false;
            return true;
        }

        static bool Stock(Sprite s) => s == null || s.name == "UISprite" || s.name == "Background" || s.name == "InputFieldBackground";
        static bool Dark(Color c) => c.r < 0.2f && c.g < 0.2f && c.b < 0.2f;

        static void Style(Selectable sel)
        {
            int id = sel.GetInstanceID();
            if (done.Contains(id)) return;
            done.Add(id);

            if (sel is Slider sl) { StyleSlider(sl); return; }
            if (sel is Scrollbar sb) { StyleScrollbar(sb); return; }
            if (sel is Toggle tg && tg.graphic != null && tg.targetGraphic is Image tbg && tbg.rectTransform.rect.width <= 48f)
            {
                // A check box: rounded square with a green tick.
                SaveImg(tbg); tbg.sprite = Round(); tbg.type = Image.Type.Sliced; tbg.color = Track;
                if (tg.graphic is Image mark) { SaveImg(mark); mark.sprite = Check(); mark.color = On; }
                return;
            }

            var img = sel.targetGraphic as Image;
            if (img == null || !Stock(img.sprite) || img.GetComponent<Mask>() != null) return;
            SaveImg(img); SaveSel(sel);
            img.sprite = Round(); img.type = Image.Type.Sliced;
            bool glass = img.color.a < 0.5f;
            if (sel.transition == Selectable.Transition.ColorTint && Dark(img.color))
            {
                // Real colours in the colour block so hover and press show.
                var cb = sel.colors;
                Color baseCol = glass ? Theme.White(0.07f) : Card;   // glass: buttons over game art stay see-through
                cb.normalColor = baseCol;
                cb.highlightedColor = glass ? Theme.White(0.16f) : CardHover;
                cb.selectedColor = cb.highlightedColor;
                cb.pressedColor = glass ? Theme.White(0.24f) : Theme.Thumbnail;   // no orange fills (design system)
                cb.disabledColor = Theme.Alpha(baseCol, baseCol.a * 0.4f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0.08f;
                sel.colors = cb;
                img.color = Color.white;
            }
            else if (Dark(img.color)) img.color = glass ? Theme.White(0.07f) : Card;   // glass: buttons over game art stay see-through
            else if (Yellowish(img.color))
            {
                // The game's yellow call-to-action buttons become the theme accent.
                img.color = Accent;
                if (sel.transition == Selectable.Transition.ColorTint) sel.colors = Theme.Block(sel.colors, true);
            }
        }

        static bool Yellowish(Color c) { return c.a > 0.5f && c.r > 0.75f && c.g > 0.6f && c.b < 0.45f && Mathf.Abs(c.r - Accent.r) + Mathf.Abs(c.g - Accent.g) > 0.06f; }

        static void StyleSlider(Slider sl)
        {
            if (sl.fillRect != null)
            {
                var fill = sl.fillRect.GetComponent<Image>();
                if (fill != null) { SaveImg(fill); fill.sprite = Round(); fill.type = Image.Type.Sliced; fill.color = Accent; }
                // The track is the slider's "Background" image.
                var bg = sl.transform.Find("Background")?.GetComponent<Image>();
                if (bg != null) { SaveImg(bg); bg.sprite = Round(); bg.type = Image.Type.Sliced; bg.color = Track; }
            }
            if (sl.handleRect != null)
            {
                var h = sl.handleRect.GetComponent<Image>();
                if (h != null) { SaveImg(h); h.sprite = Knob(); h.type = Image.Type.Simple; h.color = Color.white; }
            }
        }

        static void StyleScrollbar(Scrollbar sb)
        {
            var track = sb.GetComponent<Image>();
            if (track != null && Stock(track.sprite)) { SaveImg(track); track.sprite = Round(); track.type = Image.Type.Sliced; track.color = Theme.Interactive; }
            if (sb.handleRect != null)
            {
                var h = sb.handleRect.GetComponent<Image>();
                if (h != null && Stock(h.sprite))
                {
                    SaveImg(h); SaveSel(sb);
                    h.sprite = Round(); h.type = Image.Type.Sliced; h.color = Color.white;
                    var cb = sb.colors;
                    cb.normalColor = Theme.TextSecondary; cb.highlightedColor = Theme.TextPrimary;
                    cb.selectedColor = cb.highlightedColor; cb.pressedColor = Accent; cb.colorMultiplier = 1f;
                    sb.colors = cb;
                }
            }
        }

        // Plain backgrounds (panels, dropdown lists, containers).
        static void StylePanel(Image img)
        {
            int id = img.GetInstanceID();
            if (done.Contains(id)) return;
            var r = img.rectTransform.rect;
            // Hidden panels may not have their real size yet: decide once they've been laid out.
            if (!img.gameObject.activeInHierarchy && (r.width < 120f || r.height < 60f)) return;
            done.Add(id);
            if (imgs.ContainsKey(id) || !Stock(img.sprite) || img.GetComponent<Mask>() != null || img.GetComponent<Selectable>() != null) return;
            if (r.width < 120f || r.height < 60f || !Dark(img.color)) return;
            SaveImg(img);
            img.sprite = Round(); img.type = Image.Type.Sliced;
            img.color = Theme.Alpha(Panel, img.color.a < 0.5f ? img.color.a : Mathf.Max(img.color.a, 0.92f));
        }

        // Underlines that mark the selected tab: the neutral current-tab mark (UX-01; was the accent colour).
        static void StyleRaw(RawImage raw)
        {
            int id = raw.GetInstanceID();
            if (done.Contains(id)) return;
            done.Add(id);
            if (raw.name != "Selection Panel") return;
            raws[id] = new RawState { raw = raw, color = raw.color };
            raw.color = Theme.Alpha(Kit.CurrentMark, raw.color.a);
        }
    }
}
