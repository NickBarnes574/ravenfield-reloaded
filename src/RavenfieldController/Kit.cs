// Reloaded UI kit: shared building blocks for the rebuilt menus (Instant Action hub, Map Lists, pickers).
// - KitScreen: a full-screen (or modal) uGUI screen with the standard header, tab bar, body and footer
//   (context prompts on the left, actions on the right). Screens stack; B / Esc closes the top one and
//   focus returns to whatever opened it.
// - KitList: a scroll list whose rows are kept and re-bound instead of destroyed, so focus and scroll
//   position survive edits.
// - Small helpers for text, images, buttons, cards and grids in one consistent style.
// MenuNav routes controller input to Kit.Top (back, tabs, start, directions, contextual buttons).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal abstract class KitScreen
    {
        public GameObject Root;
        public Canvas Canvas;
        public RectTransform Body, Header;
        public Text TitleText, SubText;
        public RectTransform TabRow, PromptRow, ActionRow;
        internal GameObject returnFocus;
        internal RawImage Blur;      // windows: the blurred picture of what they cover
        string promptSig = "";

        public bool IsOpen => Root != null && Root.activeSelf;
        protected virtual bool Modal => false;
        protected virtual bool CoversFooter => false;   // a popup over a screen with its own prompts (ActionMenu)
        internal bool IsModalScreen => Modal;        // dims what's behind instead of covering it
        protected virtual bool HasFooter => true;

        protected abstract void Build();
        public virtual bool OnBack() { Close(); return true; }
        public virtual bool OnTab(int dir) => false;
        // True when the screen uses the right stick itself (map cursor), so MenuNav must not scroll with it.
        public virtual bool OwnsRightStick => false;
        public virtual bool OnPrimary() => false;

        // UX-01 (Nick 11 Dec): the Menu button (Xbox ≡, PlayStation Options, Enter) runs the screen's main action
        // everywhere. A screen's own OnPrimary wins; otherwise its one visible, enabled primary (Accent) button.
        public void Primary()
        {
            if (OnPrimary()) return;
            var b = SolePrimary();
            if (b != null) b.onClick.Invoke();
        }

        public Button SolePrimary()
        {
            if (Root == null) return null;
            Button found = null;
            foreach (var k in Root.GetComponentsInChildren<KitPrimary>())
            {
                var b = k.GetComponent<Button>();
                if (b == null || !b.isActiveAndEnabled || !b.IsInteractable()) continue;
                if (found != null) return null;   // two primaries: ambiguous, the screen must say (OnPrimary)
                found = b;
            }
            return found;
        }
        public virtual bool OnDirection(Vector2 d) => false;
        // Contextual buttons (X, Y, View, R3...). Return true when A or B were used, so MenuNav skips them.
        public virtual bool OnInput(Gamepad pad, GameObject focus) => false;
        public virtual void Prompts(List<KeyValuePair<string, string>> p, GameObject focus) { }
        public virtual void Tick() { }
        public virtual void OnShown() { }
        public virtual void OnHidden() { }

        public void Open() => Kit.Push(this);
        public void Close() => Kit.Pop(this);

        internal void Create()
        {
            // Page inset = Tokens.Metrics.PageInset (spec 5: 48-56 at 1080p).
            Root = Kit.MakeCanvas("RF " + GetType().Name, 20);
            Canvas = Root.GetComponent<Canvas>();
            Kit.TrackMenuScale(Root.GetComponent<CanvasScaler>());
            var bg = Kit.Child("Backdrop", Root.transform);
            Kit.Fill(bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Img(bg, Modal ? Theme.ModalScrim : Theme.Background, false).raycastTarget = true;
            if (!Modal) KitBackdrop.Page(Root.transform);
            else
            {
                var bl = Kit.Place(Kit.Child("Backdrop Blur", Root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                bl.transform.SetAsFirstSibling();   // under the scrim
                Blur = bl.AddComponent<RawImage>(); Blur.raycastTarget = false; Blur.enabled = false;
            }
            if (!Modal)
            {
                Header = (RectTransform)Kit.Child("Header", Root.transform).transform;
                // The header sits in a worn strip (Nick 27 Dec 2026), whose outer edge lines up with the panels' housings below it.
                float edge = Kit.HeaderEdge;
                var strip = Kit.Place(Kit.Child("Header Strip", Root.transform), new Vector2(0, 1), new Vector2(1, 1), new Vector2(edge, -118), new Vector2(-edge, -24));
                KitHousing.Strip(strip); strip.transform.SetSiblingIndex(Header.GetSiblingIndex());
                Kit.Fill(Header.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(edge + Tokens.Space.L, -118), new Vector2(-edge - Tokens.Space.L, -24));
                TitleText = Kit.Txt(Kit.Place(Kit.Child("Title", Header), new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(0, -58), new Vector2(0, -2)),
                    "", Tokens.TypeScale.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft);
                SubText = Kit.Txt(Kit.Place(Kit.Child("Subtitle", Header), new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(2, -88), new Vector2(0, -60)),
                    "", Tokens.TypeScale.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
                var tabs = Kit.Child("Tabs", Header);
                Kit.Fill(tabs, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-1100, -76), new Vector2(0, -18));
                var hl = tabs.AddComponent<HorizontalLayoutGroup>();
                hl.childAlignment = TextAnchor.MiddleRight; hl.spacing = 6; hl.childControlWidth = true; hl.childControlHeight = true;
                hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
                TabRow = (RectTransform)tabs.transform;
                Body = (RectTransform)Kit.Child("Body", Root.transform).transform;
                Kit.Fill(Body.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Metrics.PageInset, HasFooter ? 132 : 48), new Vector2(-Tokens.Metrics.PageInset, -168));
            }
            else
            {
                Body = (RectTransform)Kit.Child("Body", Root.transform).transform;
                Kit.Fill(Body.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Metrics.PageInset, HasFooter ? 132 : 48), new Vector2(-Tokens.Metrics.PageInset, -48));
            }
            if (HasFooter)
            {
                if (Modal && CoversFooter)
                {
                    // UX-02 (seen in Nick's 0.76.4 screenshots): a popup's prompts sat on top of the dimmed prompts of the
                    // screen under it. The footer band is covered so only the popup's own prompts show.
                    var cover = Kit.Child("Footer Cover", Root.transform);
                    Kit.Fill(cover, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 112));
                    Kit.Img(cover, Theme.Background, false).raycastTarget = false;
                }
                var pr = Kit.Child("Prompts", Root.transform);
                Kit.Fill(pr, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Tokens.Metrics.PageInset, 36), new Vector2(-760, 84));
                var phl = pr.AddComponent<HorizontalLayoutGroup>();
                phl.childAlignment = TextAnchor.MiddleLeft; phl.spacing = 26; phl.childControlWidth = true; phl.childControlHeight = true;
                phl.childForceExpandWidth = false; phl.childForceExpandHeight = false;
                PromptRow = (RectTransform)pr.transform;
                var ar = Kit.Child("Actions", Root.transform);
                Kit.Fill(ar, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-740, 30), new Vector2(-Tokens.Metrics.PageInset, 94));
                var ahl = ar.AddComponent<HorizontalLayoutGroup>();
                ahl.childAlignment = TextAnchor.MiddleRight; ahl.spacing = 14; ahl.childControlWidth = true; ahl.childControlHeight = true;
                ahl.childForceExpandWidth = false; ahl.childForceExpandHeight = true;
                ActionRow = (RectTransform)ar.transform;
            }
            Build();
        }

        // Rebuilds the footer prompts when they change.
        internal void UpdatePrompts()
        {
            if (PromptRow == null) return;
            var raw = new List<KeyValuePair<string, string>>();
            if (MenuNav.Editing)
            {
                // Edit mode on a value row (v0.63.0): only the edit prompts, as in the game's Options screen.
                raw.Add(new KeyValuePair<string, string>("DLR", "Adjust"));
                raw.Add(new KeyValuePair<string, string>("A", "Done"));
            }
            else
            {
                Prompts(raw, MenuNav.CurrentFocus);
                // UX-01: a screen with one primary button and no Menu prompt of its own gets "Menu <its label>".
                if (!raw.Any(k => k.Key == "Start"))
                {
                    var sp = SolePrimary();
                    var st = sp != null ? sp.GetComponentInChildren<Text>() : null;
                    // The whole label, not the one shortened to a button that has no width yet ("D…").
                    var fit = st != null ? st.GetComponent<KitFitLabel>() : null;
                    string name = st == null ? "" : fit != null && !string.IsNullOrEmpty(fit.Full) ? fit.Full : st.text;
                    if (name.Length > 0) raw.Add(new KeyValuePair<string, string>("Start", name.Substring(0, 1) + name.Substring(1).ToLowerInvariant()));
                }
            }
            bool pad = UiInput.UsingPad;
            // Standard order; with mouse and keyboard, only prompts that have a key (the rest are clicked).
            var list = UiRules.Ordered(raw).Where(k => PromptModel.Parts(k.Key, Glyphs.Device) != null).ToList();
            string sig = (pad ? Glyphs.Family : "kb") + "|" + string.Join(";", list.Select(k => k.Key + "=" + k.Value).ToArray());
            if (sig == promptSig) return;
            promptSig = sig;
            Kit.Clear(PromptRow);
            // v0.58.3 (Nick: tactical map footer overlapped): the row takes the whole width when the screen has no
            // footer actions, and prompts that don't fit are left out (from the end, keeping the last one, B)
            // instead of being squeezed into each other by the layout group.
            bool noActions = ActionRow == null || ActionRow.childCount == 0;
            PromptRow.offsetMax = new Vector2(noActions ? -Tokens.Metrics.PageInset : -760f, PromptRow.offsetMax.y);
            var made = new List<GameObject>();
            foreach (var kv in list) made.Add(Kit.Prompt(PromptRow, kv.Key, kv.Value, pad));
            var hl = PromptRow.GetComponent<HorizontalLayoutGroup>();
            float avail = PromptRow.rect.width;
            if (avail <= 0f) return;
            while (made.Count > 2)
            {
                float total = 0f;
                foreach (var g in made) { LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)g.transform); total += LayoutUtility.GetPreferredWidth((RectTransform)g.transform); }
                total += hl.spacing * (made.Count - 1);
                if (total <= avail) break;
                var drop = made[made.Count - 2];
                made.RemoveAt(made.Count - 2);
                drop.SetActive(false); UnityEngine.Object.Destroy(drop);
            }
        }
    }

    internal static class Kit
    {
        // Aliases of the shared Theme. Card is a selectable fill (displayed as is), CardHi a raised panel.
        public static readonly Color Accent = Theme.Accent;
        // UX-01 decision 4 (Nick 11 Dec): the current tab / category is marked neutrally (off-white underline or bar
        // with the full-strength label). Accent means focus or the primary action only.
        public static readonly Color CurrentMark = Theme.Current;
        public static readonly Color Bg = Theme.Background;
        public static readonly Color Card = Theme.Interactive;
        public static readonly Color CardHi = Theme.Surface;
        public static readonly Color CardOn = Theme.InteractiveSelected;   // selected/current card
        public static readonly Color Muted = Theme.TextSecondary;
        public static readonly Color Dim = Theme.TextDim;
        public static readonly Color Dark = Theme.OnAccent;
        public static readonly Color Grab = Theme.Alpha(Theme.Success, 0.55f);

        static readonly List<KitScreen> stack = new List<KitScreen>();
        static Font font;

        public static KitScreen Top { get { for (int i = stack.Count - 1; i >= 0; i--) if (stack[i].IsOpen) return stack[i]; return null; } }
        public static bool AnyOpen => Top != null;
        // Any open full-screen (non-modal) screen, even under a popup: a confirmation over the spawner browser
        // must not bring the pause panel back over the browser (Nick's 0.85.20.2 shots).
        public static bool AnyFullScreenOpen { get { foreach (var s in stack) if (s.IsOpen && !s.IsModalScreen) return true; return false; } }

        public static void Push(KitScreen s)
        {
            if (s.Root == null) s.Create();
            stack.Remove(s);
            s.returnFocus = MenuNav.CurrentFocus;
            stack.Add(s);
            s.Canvas.sortingOrder = 20 + stack.Count * 2;
            // A dialog opened from the pause menu (confirmations) must sort above the pause canvas, or the
            // pause scrim draws over it and takes its clicks and focus (v0.61.5).
            if (s.IsModalScreen && InputScope.Paused)
            {
                var pc = IngameMenuUi.instance.GetComponentInParent<Canvas>();
                if (pc != null) s.Canvas.sortingOrder = Mathf.Max(s.Canvas.sortingOrder, pc.rootCanvas.sortingOrder + 2 + stack.Count * 2);
            }
            s.Root.SetActive(true);
            StartIntro(s, 1);
            s.OnShown();
            s.UpdatePrompts();
        }

        // The frame a screen last closed: the Esc that closed it must not also close the game menu under it.
        public static int LastClosedFrame = -10;
        public static bool JustClosed => Time.frameCount - LastClosedFrame <= 1;

        public static void Pop(KitScreen s)
        {
            int i = stack.IndexOf(s);
            if (i >= 0) LastClosedFrame = Time.frameCount;
            if (i < 0) { if (s.Root != null) s.Root.SetActive(false); return; }
            bool page = false;
            for (int j = i; j < stack.Count; j++) page |= !stack[j].IsModalScreen;
            // Close it and anything opened from it.
            for (int j = stack.Count - 1; j >= i; j--)
            {
                var x = stack[j];
                stack.RemoveAt(j);
                if (x.Root != null) x.Root.SetActive(false);
                x.OnHidden();
            }
            var under = Top;
            if (page && under != null && !under.IsModalScreen && !swapping) StartIntro(under, -1);   // back to the page under it
            if (s.returnFocus != null && s.returnFocus.activeInHierarchy) MenuNav.RequestFocus(s.returnFocus);
        }
        static bool swapping;

        // Replace one screen with another (hub tabs): no focus restore in between, and Back from the new
        // screen returns where the old one would have.
        public static void Swap(KitScreen from, KitScreen to, System.Action show = null)      // show: how it opens, when it needs more than Open
        {
            var back = from.returnFocus;
            from.returnFocus = null;
            int was = TabIndex(from);
            swapping = true;
            try { Pop(from); } finally { swapping = false; }
            if (show != null) show(); else Push(to);
            int side = MotionModel.Side(was, TabIndex(to));
            if (side != 0) StartIntro(to, side);
            to.returnFocus = back;
        }

        // Dev capture tour only: where a screen sits in the stack, and putting it back there afterwards
        // (the tour raises the HOME root for one shot and must not drop it from under Instant Action).
        internal static int StackIndex(KitScreen s) => stack.IndexOf(s);
        internal static int Depth { get { int n = 0; foreach (var s in stack) if (s.IsOpen) n++; return n; } }   // open screens (UX-04 deploy tour)
        internal static void MoveTo(KitScreen s, int index)
        {
            if (!stack.Remove(s)) return;
            stack.Insert(Mathf.Clamp(index, 0, stack.Count), s);
            for (int i = 0; i < stack.Count; i++) if (stack[i].Canvas != null) stack[i].Canvas.sortingOrder = 20 + (i + 1) * 2;
        }

        public static void CloseAll() { while (stack.Count > 0) Pop(stack[0]); }

        // Every frame (from Plugin.Update): screen ticks, keyboard shortcuts, prompts.
        // Game menu pieces with their own sorting canvas (e.g. the main menu's BACK button) would draw over
        // our screens, so they're switched off while one is open.
        static readonly List<Canvas> hiddenOverlays = new List<Canvas>();
        internal static void HideGameOverlays(bool hide)
        {
            if (!hide) { foreach (var c in hiddenOverlays) if (c != null) c.enabled = true; hiddenOverlays.Clear(); return; }
            if (hiddenOverlays.Count > 0 || MainMenu.instance == null) return;
            var root = MainMenu.instance.GetComponent<Canvas>();
            foreach (var c in MainMenu.instance.GetComponentsInChildren<Canvas>(true))
                if (c != root && c.enabled) { c.enabled = false; hiddenOverlays.Add(c); }
        }

        // ---------- motion when a screen opens (Interface.MenuAnimations; spec 9) ----------
        // A page slides in from the side of its tab (or from the right when opened, from the left when gone back to) and
        // fades in; a window grows from slightly smaller over a blurred copy of what it covers. Input works from the first frame.
        internal static bool Animations = true;
        class Intro { public float At; public int Side; }
        static readonly Dictionary<KitScreen, Intro> intros = new Dictionary<KitScreen, Intro>();

        static void StartIntro(KitScreen s, int side)
        {
            if (s.Blur != null) s.Blur.enabled = false;
            if (!Animations) { Pose(s, 1f, 0); intros.Remove(s); return; }
            intros[s] = new Intro { At = Time.unscaledTime, Side = side };
            Pose(s, 0f, side);
            if (s.Blur != null && Plugin.Instance != null) Plugin.Instance.StartCoroutine(KitBackdrop.Window(s, s.Blur));
        }

        // Opaque screens keep their backdrop solid (fading it would show the game's menu behind);
        // only their body fades. Modal popups fade whole, over our own screen.
        static CanvasGroup FadeGroup(KitScreen s)
        {
            var go = s.IsModalScreen || s.Body == null ? s.Root : s.Body.gameObject;
            return go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
        }

        // The screen at e of its entrance (0 start, 1 in place).
        static readonly Dictionary<KitScreen, float> bodyX = new Dictionary<KitScreen, float>();
        static void Pose(KitScreen s, float e, int side)
        {
            FadeGroup(s).alpha = e;
            if (s.Body == null) return;
            if (s.IsModalScreen)
            {
                float z = Mathf.Lerp(Tokens.Motion.WindowScalePercent / 100f, 1f, e);
                s.Body.localScale = new Vector3(z, z, 1f);
                return;
            }
            float home;
            if (!bodyX.TryGetValue(s, out home)) bodyX[s] = home = s.Body.anchoredPosition.x;
            var p = s.Body.anchoredPosition; p.x = home + side * Tokens.Motion.ScreenSlide * (1f - e); s.Body.anchoredPosition = p;
        }

        // While a full-screen cover is up (no input): what opened under it is in place, with its prompts, when the cover fades.
        internal static void TickCovered()
        {
            TickIntros();
            var top = Top;
            HideGameOverlays(top != null || Frontend.CoverOn);
            if (top != null) top.UpdatePrompts();
        }

        static void TickIntros()
        {
            if (intros.Count == 0) return;
            foreach (var kv in intros.ToArray())
            {
                var s = kv.Key;
                float ms = s.IsModalScreen ? Tokens.Motion.TransitionMs : Tokens.Motion.ScreenMs;
                float t = s.Root == null ? 1f : Mathf.Clamp01((Time.unscaledTime - kv.Value.At) * 1000f / ms);
                if (s.Root != null) Pose(s, MotionModel.Ease(t), kv.Value.Side);
                if (t >= 1f) intros.Remove(s);
            }
        }

        // Which tab of a screen's header row is current, -1 when it has none.
        static int TabIndex(KitScreen s)
        {
            if (s.TabRow == null) return -1;
            int n = 0;
            foreach (Transform t in s.TabRow)
            {
                if (!t.gameObject.activeSelf || !t.name.StartsWith("RF Tab ")) continue;
                var u = t.Find("Selection Panel");
                if (u != null && u.GetComponent<Image>().enabled) return n;
                n++;
            }
            return -1;
        }

        public static void Tick()
        {
            TickIntros();
            var top = Top;
            HideGameOverlays(top != null || Frontend.CoverOn);
            if (top == null) return;
            foreach (var s in stack.ToArray()) if (s.IsOpen) { try { s.Tick(); } catch (Exception e) { Plugin.Log.LogWarning("Kit " + s.GetType().Name + ": " + e); } }
            top = Top;
            if (top == null) return;
            if (!UiInput.Typing)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) top.OnBack();
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) top.Primary();
                else if (Input.GetKeyDown(KeyCode.Tab)) top.OnTab(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1);
            }
            top = Top;
            if (top != null) top.UpdatePrompts();
        }

        // ---------- construction helpers ----------
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                foreach (var x in Resources.FindObjectsOfTypeAll<Text>()) if (x != null && x.font != null && x.font.name.Contains("Roboto")) { font = x.font; break; }
                if (font == null) foreach (var x in Resources.FindObjectsOfTypeAll<Text>()) if (x != null && x.font != null) { font = x.font; break; }
                if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return font;
            }
        }

        // Menu UI scale (Interface.MenuScale, v0.55.1): every Kit screen's canvas scaler; 100% = laid out for 1080p.
        static float menuScale = 1f;
        static readonly List<CanvasScaler> menuScalers = new List<CanvasScaler>();
        internal static void TrackMenuScale(CanvasScaler s) { if (s == null) return; menuScalers.Add(s); s.referenceResolution = new Vector2(1920, 1080) / menuScale; }
        public static void SetMenuScale(int percent)
        {
            menuScale = Mathf.Clamp(percent, 50, 200) / 100f;
            menuScalers.RemoveAll(x => x == null);
            foreach (var s in menuScalers) s.referenceResolution = new Vector2(1920, 1080) / menuScale;
        }

        public static GameObject MakeCanvas(string name, int sort)
        {
            var root = new GameObject(name, typeof(RectTransform));
            UnityEngine.Object.DontDestroyOnLoad(root);
            var cv = root.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = sort;
            var sc = root.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            return root;
        }

        public static GameObject Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }
        public static void Fill(GameObject go, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f); rt.offsetMin = offMin; rt.offsetMax = offMax;
        }
        public static GameObject Place(GameObject go, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax) { Fill(go, aMin, aMax, offMin, offMax); return go; }
        public static Image Img(GameObject go, Color c, bool rounded)
        {
            var i = go.AddComponent<Image>();
            // UI Kit 2.0 radii: a Surface fill is a panel (12), anything else rounded is a control (8). Dialogs ask for Modal.
            if (rounded) Round(i, c == Theme.Surface ? Radius.Panel : Radius.Control);
            i.color = c; i.raycastTarget = false;
            return i;
        }

        // ---------- corner radii (UI Kit 2.0: controls 8, panels 12, dialogs 16) ----------
        public enum Radius { Control, Panel, Modal }
        public static float RadiusOf(Radius r) => r == Radius.Panel ? Tokens.Metrics.PanelRadius : r == Radius.Modal ? Tokens.Metrics.ModalRadius : Tokens.Metrics.SmallRadius;
        public static Image Round(Image img, Radius r) => Round(img, RadiusOf(r));
        // Any corner radius from the one generated rf_round sprite (Skin.RoundCorner px corners): the pixels-per-unit
        // multiplier scales its 9-slice corners, so no texture per radius.
        public static Image Round(Image img, float radius)
        {
            if (img == null) return null;
            img.sprite = Skin.Round(); img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = KitModel.Multiplier(radius);
            KitDepth.On(img, radius, true);
            return img;
        }
        // The corner radius an rf_round image draws with, in canvas units at its current size (0 if not rounded).
        // A rect smaller than its two 9-slice borders squeezes them, and the corners with them.
        public static float CornerOf(Image img)
        {
            if (img == null || img.sprite == null || img.sprite.name != "rf_round") return 0f;
            var r = img.rectTransform.rect;
            return KitModel.DrawnCorner(img.pixelsPerUnitMultiplier, r.width, r.height);
        }
        public static Text Txt(GameObject go, string s, int size, FontStyle style, Color c, TextAnchor a)
        {
            var t = go.AddComponent<Text>();
            t.font = Font; t.text = s; t.fontSize = size; t.fontStyle = style; t.color = c; t.alignment = a;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            if (style == FontStyle.Bold && size >= TS.Heading) TitleFont.Apply(t);   // titles and big numbers (spec 4)
            return t;
        }
        public static Text Label(Transform parent, string s, int size, FontStyle style, Color c, TextAnchor a, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
            => Txt(Place(Child("Text", parent), aMin, aMax, offMin, offMax), s, size, style, c, a);
        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) { var c = t.GetChild(i).gameObject; c.SetActive(false); UnityEngine.Object.Destroy(c); }
        }

        static ColorBlock Colors(Selectable b)
        {
            var g = b.targetGraphic;
            return Theme.Block(b.colors, g != null && Theme.IsBright(g.color));
        }

        // UI Kit 2.0 button styles: Primary (Accent), Secondary (neutral fill), Outline (page fill + Track outline),
        // Danger (neutral fill, Danger label), Ghost (no fill). Disabled is a state of any of them (SetEnabled).
        public enum Style { Primary, Secondary, Danger, Ghost, Outline }

        static Color FillOf(Style style) => style == Style.Primary ? Theme.Accent : style == Style.Ghost ? Theme.Clear : style == Style.Outline ? Theme.Background : Theme.InteractiveSelected;   // spec 6.1: secondary/danger on InteractiveSelected
        static Color LabelOf(Style style) => style == Style.Primary ? Theme.OnAccent : style == Style.Danger ? Theme.Danger : Theme.TextPrimary;

        // A footer/action button. Returns the Button; its label is the child Text. Height: at least
        // minimumControlHeight (48, Kit 2.0); footer action rows stretch it to their own height. icon: an IconId.
        // Widest a label can stretch a button (logical px): about 22 Body characters. A layout value, not a token,
        // because it only bounds preferred width; the button still fills any width its row assigns.
        public const float MaxButtonWidth = 420f;

        // hug (UX-03c, Nick 12 Dec): the shared centered icon-and-label variant. The icon sits just left of the label
        // and the pair is centered as one group, for wide buttons whose edge icon looked detached from its words.
        public static Button Button(Transform parent, string label, Style style, Action click, float minWidth = 220f, string icon = null, bool hug = false)
        {
            var go = Child("RF " + label, parent);
            var le = go.AddComponent<LayoutElement>(); le.minHeight = Tokens.Metrics.MinimumControlHeight;
            var img = Img(go, FillOf(style), true); img.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = img; b.colors = Colors(b);
            if (click != null) b.onClick.AddListener(() => click());
            if (style == Style.Primary) go.AddComponent<KitPrimary>();   // UX-01: the Menu button can find it
            if (style == Style.Outline) OutlineRing(go);
            float lead = 0f;
            if (icon != null && Icons.Place(go.transform, icon, new Vector2(0, 0.5f), new Vector2(Tokens.Space.L, 0), Tokens.Metrics.IconSize * 0.75f, LabelOf(style)) != null)
            {
                lead = Tokens.Metrics.IconSize * 0.75f + Tokens.Space.S;
                ((RectTransform)go.transform.Find("RF Icon " + icon)).pivot = new Vector2(0, 0.5f);
            }
            var t = Label(go.transform, label, Tokens.TypeScale.Body, FontStyle.Bold, LabelOf(style), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.XL + lead, 0), new Vector2(-Tokens.Space.XL, 0));
            TitleFont.Apply(t);
            // UX-03a: a label never leaves its button. Preferred width is capped (MaxButtonWidth) so one long label
            // cannot crowd its row; inside the button the text wraps to two lines, then ends in an ellipsis
            // (KitFitLabel). The full label stays on the object for focus details and the UI dump.
            le.preferredWidth = Mathf.Clamp(t.preferredWidth + 56 + lead, minWidth, Mathf.Max(minWidth, MaxButtonWidth));
            // A squeezed row may wrap a label between words, never inside one: the minimum fits the longest word
            // (0.77.4.5, "START" broke as "STAR/T" in a narrow icon button). Still capped by MaxButtonWidth.
            le.minWidth = Mathf.Max(Tokens.Metrics.MinimumControlHeight * 2, Mathf.Min(LongestWordWidth(t) + 56 + lead, MaxButtonWidth));
            KitFitLabel.Attach(t);
            if (hug && lead > 0f)
            {
                var h = go.AddComponent<KitIconHug>();
                h.Label = t; h.Icon = (RectTransform)go.transform.Find("RF Icon " + icon);
                // The label gets the whole inner width again; KitIconHug shifts the pair to the center.
                t.rectTransform.offsetMin = new Vector2(Tokens.Space.XL + lead, 0); t.rectTransform.offsetMax = new Vector2(-Tokens.Space.XL, 0);
            }
            return b;
        }

        // Width of the label's widest single word at its own font settings (used for a button's minimum width).
        static float LongestWordWidth(Text t)
        {
            string full = t.text; float w = 0f;
            foreach (var word in full.Split(' ')) { if (word.Length == 0) continue; t.text = word; w = Mathf.Max(w, t.preferredWidth); }
            t.text = full;
            return w;
        }

        // The Outline style's ring: Track color, hugging the button's own corners from inside.
        static void OutlineRing(GameObject go)
        {
            var o = Child("RF Outline", go.transform);
            Fill(o, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            o.AddComponent<LayoutElement>().ignoreLayout = true;
            var oi = o.AddComponent<Image>(); oi.sprite = RingSprite(1.5f, RadiusOf(Radius.Control)); oi.type = Image.Type.Sliced; oi.color = Theme.Track; oi.raycastTarget = false;
        }

        // Disabled state (any style): not focusable, InteractiveDisabled fill via the tint, TextDisabled label.
        public static void SetEnabled(Button b, bool on, Style style)
        {
            if (b == null) return;
            b.interactable = on;
            var t = b.transform.Find("Text") != null ? b.transform.Find("Text").GetComponent<Text>() : null;
            if (t != null) t.color = on ? LabelOf(style) : Theme.TextDisabled;
            foreach (Transform c in b.transform) if (c.name.StartsWith("RF Icon ")) { var ic = c.GetComponent<Image>(); if (ic != null) ic.color = on ? LabelOf(style) : Theme.TextDisabled; }
        }

        // Switches a footer button between Primary and Secondary (e.g. START MATCH once a queue exists).
        public static void Restyle(Button b, Style style)
        {
            if (b == null) return;
            var img = b.targetGraphic as Image;
            if (img != null) img.color = FillOf(style);
            b.colors = Colors(b);
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = LabelOf(style);
        }

        // A selectable card/row background (button with no built-in label).
        public static Button MakeCard(GameObject go, Color c)
        {
            var img = Img(go, c, true); img.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = img; b.colors = Colors(b);
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            return b;
        }

        // A header tab. selected draws the current-tab underline (Kit.CurrentMark, neutral since UX-01) (named like the game's so shared tab logic can read it).
        public static void Tab(RectTransform row, string label, bool selected, Action click)
        {
            var go = Child("RF Tab " + label, row);
            var le = go.AddComponent<LayoutElement>();
            // UI Kit 2.0: the current tab has no fill; the off-white underline and the bright label mark it (current != focus).
            var img = Img(go, Theme.Clear, true); img.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = img; b.colors = Colors(b);
            if (click != null) b.onClick.AddListener(() => click());
            var t = Label(go.transform, label, TS.ItemTitle, FontStyle.Bold, selected ? Theme.TextPrimary : Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(-20, 0));
            TitleFont.Apply(t);
            le.preferredWidth = t.preferredWidth + 48;
            var u = Child("Selection Panel", go.transform);
            Fill(u, new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 0), new Vector2(-16, 4));
            Img(u, CurrentMark, false).enabled = selected;
        }

        // A button prompt with no label (e.g. LB / RB beside a tab row). Redraws itself on device change.
        public static void Glyph(RectTransform row, string key) => PromptView.Make(row, key, null);

        // A footer prompt: glyphs or keycaps, then the label. See PromptModel for the key syntax.
        public static GameObject Prompt(RectTransform row, string keys, string label, bool pad) => PromptView.Make(row, keys, label).gameObject;

        // Where the header strip starts, left and right (also used by the deploy screen, which is on the game's canvas).
        public static float HeaderEdge => Tokens.Metrics.PageInset - HudFrameModel.Left(HousingKind.Frame) + HudFrameModel.Left(HousingKind.Strip);

        static Sprite outline;
        // A rounded 3 px ring (9-sliced): the focus outline drawn as uGUI, for static previews (gallery).
        public static Sprite OutlineSprite()
        {
            if (outline == null) outline = Ring(16f, Tokens.Metrics.FocusOutline);
            return outline;
        }
        // A w px ring whose outer edge matches a control card (corner radius SmallRadius): drawn over the card's own
        // rect it hugs the card from inside. RingSprite(w, r) for another radius; RingFor(card, w) matches a card.
        public static Sprite RingSprite(float w) => RingSprite(w, Tokens.Metrics.SmallRadius);
        static readonly Dictionary<long, Sprite> radiusRings = new Dictionary<long, Sprite>();
        public static Sprite RingSprite(float w, float r)
        {
            r = Mathf.Clamp(Mathf.Round(r), 1f, 18f);
            long k = (long)Mathf.Round(w * 100f) * 1000 + (long)r;
            if (!radiusRings.TryGetValue(k, out var s) || s == null) radiusRings[k] = s = Ring(r, w);
            return s;
        }
        public static Sprite RingFor(GameObject card, float w)
        {
            float r = card != null ? CornerOf(card.GetComponent<Image>()) : 0f;
            return RingSprite(w, r > 0f ? r : Tokens.Metrics.SmallRadius);
        }
        // A filled dot, or a ring of w px when w > 0 (seat dots, v0.67.1).
        static readonly Dictionary<float, Sprite> dots = new Dictionary<float, Sprite>();
        public static Sprite DotSprite(float w = 0f)
        {
            if (!dots.TryGetValue(w, out var s) || s == null) dots[w] = s = Ring(32f, w > 0f ? w * 4f : 64f);   // 64 px texture drawn at ~16 px: ring width x4
            return s;
        }
        static Sprite Ring(float r, float w)
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy); // distance past the inner corner circle
                    float edge = r - d;                    // >0 inside the rounded rect
                    float a = Mathf.Clamp01(edge + 0.5f) * Mathf.Clamp01(w - edge + 0.5f);
                    // straight edges
                    if (dx == 0f && dy == 0f) { float e2 = Mathf.Min(Mathf.Min(x + 0.5f, n - x - 0.5f), Mathf.Min(y + 0.5f, n - y - 0.5f)); a = Mathf.Clamp01(w - e2 + 0.5f); }
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return UnityEngine.Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(20, 20, 20, 20));
        }


        static readonly Dictionary<Texture2D, Sprite> sprites = new Dictionary<Texture2D, Sprite>();
        public static Sprite Sprite(Texture2D t)
        {
            if (t == null) return null;
            if (!sprites.TryGetValue(t, out var s) || s == null) sprites[t] = s = UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
            return s;
        }

        // A vertical scroll area. Returns its content (top-anchored, grows downward).
        public static RectTransform VScroll(Transform parent, string name, out ScrollRect sr)
        {
            var panel = Child(name, parent);
            var vp = Child("Viewport", panel.transform);
            Fill(vp, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vp.AddComponent<RectMask2D>().padding = new Vector4(-Tokens.Space.M, 0f, -Tokens.Space.M, 0f);   // room for the rows' shadows at the sides
            Img(vp, Theme.RaycastOnly, false).raycastTarget = true;
            var content = Child("Content", vp.transform);
            var rt = (RectTransform)content.transform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr = panel.AddComponent<ScrollRect>();
            sr.viewport = (RectTransform)vp.transform; sr.content = rt; sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f;
            panel.AddComponent<KitScrollCue>().Scroll = sr;   // UX-03a: shows that a clipped list continues
            return rt;
        }

        public static VerticalLayoutGroup VLayout(RectTransform content, float spacing, int pad = 4)
        {
            var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = spacing; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
            vl.padding = new RectOffset(pad, pad, pad, pad);
            return vl;
        }

        public static GridLayoutGroup Grid(RectTransform content, Vector2 cell, float spacing)
        {
            var gl = content.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = cell; gl.spacing = new Vector2(spacing, spacing); gl.padding = new RectOffset(4, 4, 4, 4);
            return gl;
        }

        // A map preview image area that fills its parent, cropping to keep the aspect.
        public static Image Picture(Transform parent, Vector2 offMin, Vector2 offMax, Vector2 aMin, Vector2 aMax)
        {
            var box = Child("Picture", parent);
            Fill(box, aMin, aMax, offMin, offMax);
            box.AddComponent<RectMask2D>();
            Img(box, Theme.Thumbnail, false);
            var pic = Child("Pic", box.transform);
            Fill(pic, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = pic.AddComponent<Image>(); img.color = Theme.Clear; img.raycastTarget = false;
            var fit = pic.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            return img;
        }
        public static void SetPicture(Image img, Sprite s)
        {
            if (img == null) return;
            img.sprite = s; img.color = s != null ? Theme.White() : Theme.Clear;
            var fit = img.GetComponent<AspectRatioFitter>();
            if (fit != null && s != null && s.rect.height > 0) fit.aspectRatio = s.rect.width / s.rect.height;
        }

        // A soft blurred copy for backdrops: halve the picture down to 32 px (each bilinear blit averages four texels) and back
        // up to 128 px; shown stretched, that is a blur. GPU blits only. The caller releases it.
        public static RenderTexture Blur(Texture src, string name)
        {
            int w = Mathf.Max(1, src.width), h = Mathf.Max(1, src.height);
            Texture cur = src; RenderTexture tmp = null;
            while (w > 32 || h > 32) { w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2); cur = BlurStep(cur, ref tmp, w, h); }
            while (w < 128 && h < 128) { w *= 2; h *= 2; cur = BlurStep(cur, ref tmp, w, h); }
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = name };
            rt.Create();
            Graphics.Blit(cur, rt);
            if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
            return rt;
        }
        static Texture BlurStep(Texture cur, ref RenderTexture tmp, int w, int h)
        {
            var next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            next.filterMode = FilterMode.Bilinear;
            Graphics.Blit(cur, next);
            if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
            tmp = next;
            return next;
        }

        // Large map pictures (Match, map details): Workshop art is often square or tall with the map's title drawn on it, and
        // cropping it to a wide box cut through the title. Such art is shown whole over a dimmed copy that fills the box.
        public static void ShowWhole(Image img)
        {
            if (img != null && img.GetComponent<KitWholePicture>() == null) img.gameObject.AddComponent<KitWholePicture>();
        }

        // For a picture made to be cut (our own maps' covers): fills its frame, keeps its upper edge, where the aircraft are.
        public static void FillFrame(Image img, bool on)
        {
            var w = img != null ? img.GetComponent<KitWholePicture>() : null; if (w == null) return;
            w.Fills = on; img.rectTransform.pivot = new Vector2(0.5f, on ? 1f : 0.5f);
        }

        // Scrolls a list so the child is visible (also used after re-binding rows).
        public static void ScrollTo(ScrollRect sr, RectTransform child)
        {
            if (sr == null || child == null) return;
            Canvas.ForceUpdateCanvases();
            var content = sr.content; var vp = sr.viewport;
            float ch = content.rect.height, vh = vp.rect.height;
            if (ch <= vh) return;
            float top = -child.anchoredPosition.y - child.rect.height * (1 - child.pivot.y);
            float bottom = top + child.rect.height;
            float cur = content.anchoredPosition.y;
            if (top < cur) cur = top - 8;
            else if (bottom > cur + vh) cur = bottom - vh + 8;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(cur, 0, ch - vh));
        }
    }

    // Right-click on any element (mouse equivalent of the View/action button).
    internal class KitRightClick : MonoBehaviour, IPointerClickHandler
    {
        public Action action;
        public void OnPointerClick(PointerEventData d) { if (d.button == PointerEventData.InputButton.Right && action != null) action(); }
    }

    // A list whose rows persist: SetCount adds/hides rows and re-binds data, so the focused row object
    // (and the scroll position) survive value changes, reorders and removals.
    internal class KitList
    {
        public readonly ScrollRect Scroll;
        public readonly RectTransform Content;
        readonly Func<RectTransform, GameObject> create;
        readonly Action<GameObject, int> bind;
        readonly List<GameObject> rows = new List<GameObject>();
        public int Count { get; private set; }
        public GameObject Trailer;   // optional row kept after the data rows ("+ Add maps")
        public GameObject Leader;    // optional row kept before them ("+ New map list")

        public KitList(Transform parent, string name, float spacing, Func<RectTransform, GameObject> create, Action<GameObject, int> bind)
        {
            Content = Kit.VScroll(parent, name, out Scroll);
            Kit.VLayout(Content, spacing);
            this.create = create; this.bind = bind;
        }
        public RectTransform Rect => (RectTransform)Scroll.transform;

        public void SetCount(int n)
        {
            while (rows.Count < n) { var r = create(Content); KitDepth.AsRow(r); rows.Add(r); }
            Count = n;
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = i < n;
                if (rows[i].activeSelf != on) rows[i].SetActive(on);
                if (on) bind(rows[i], i);
            }
            int at = 0;
            if (Leader != null) Leader.transform.SetSiblingIndex(at++);
            foreach (var r in rows) r.transform.SetSiblingIndex(at++);
            if (Trailer != null) Trailer.transform.SetAsLastSibling();
        }
        public void Refresh() => SetCount(Count);
        public GameObject Row(int i) => i >= 0 && i < Count ? rows[i] : null;
        public int IndexOf(GameObject go)
        {
            for (var t = go != null ? go.transform : null; t != null; t = t.parent)
            {
                int i = rows.IndexOf(t.gameObject);
                if (i >= 0) return i < Count ? i : -1;
            }
            return -1;
        }
        public void Focus(int i)
        {
            var r = Row(i);
            if (r == null) return;
            MenuNav.RequestFocus(r);
            Kit.ScrollTo(Scroll, (RectTransform)r.transform);
        }
    }

    // Scroll affordance for every Kit scroll area: a slim Track-colored indicator at the right edge, only while
    // the content is taller than the viewport, sized and placed by the scroll position. Display only (no
    // raycast), so input and focus are unchanged.
    internal class KitScrollCue : MonoBehaviour
    {
        public ScrollRect Scroll;
        RectTransform bar;
        Image img;
        float lastPos = -1f, lastRatio = -1f;

        void LateUpdate()
        {
            if (Scroll == null || Scroll.content == null || Scroll.viewport == null) return;
            float ch = Scroll.content.rect.height, vh = Scroll.viewport.rect.height;
            bool show = ch > vh + 1f && vh > 1f;
            if (bar == null)
            {
                if (!show) return;
                var go = Kit.Child("RF Scroll cue", transform);
                go.AddComponent<LayoutElement>().ignoreLayout = true;
                bar = (RectTransform)go.transform;
                bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(1, 1);
                img = go.AddComponent<Image>(); img.sprite = Skin.Pill(); img.type = Image.Type.Sliced; img.raycastTarget = false;
                img.pixelsPerUnitMultiplier = KitModel.PillMultiplier(Width);
                img.color = Theme.Track;
            }
            if (bar.gameObject.activeSelf != show) bar.gameObject.SetActive(show);
            if (!show) return;
            float ratio = Mathf.Clamp(vh / ch, 0.08f, 1f);
            float pos = Mathf.Clamp01(1f - Scroll.verticalNormalizedPosition);
            if (Mathf.Approximately(ratio, lastRatio) && Mathf.Approximately(pos, lastPos)) return;
            lastRatio = ratio; lastPos = pos;
            float h = vh * ratio;
            bar.sizeDelta = new Vector2(Width, h);
            // Sits just outside the panel's right edge (XS gap) so it never covers a row or button (0.77.4.5).
            bar.anchoredPosition = new Vector2(Tokens.Space.XS + Width, -(vh - h) * pos);
        }
        // Thin enough to sit in the row's own corner rounding; a layout value of this cue only.
        const float Width = 4f;
    }

    // UX-03c centered icon-and-label button: keeps the icon one Space.S gap left of the label's visible text and
    // centers icon + text as one group inside the button. Re-placed only when the text or the size changes.
    internal class KitIconHug : MonoBehaviour
    {
        public Text Label;
        public RectTransform Icon;
        float lastW = -1f;
        string lastText;

        void LateUpdate()
        {
            if (Label == null || Icon == null) return;
            var lr = Label.rectTransform;
            float bw = ((RectTransform)transform).rect.width;
            // Measure the full label (KitFitLabel may show a shortened one), so fitting and centering never chase each other.
            var fit = Label.GetComponent<KitFitLabel>();
            string full = fit != null && fit.Full != null ? fit.Full : Label.text;
            if (full == lastText && Mathf.Approximately(bw, lastW)) return;
            lastText = full; lastW = bw;
            float iconW = Icon.rect.width, gap = Tokens.Space.S;
            float pref = Label.cachedTextGeneratorForLayout.GetPreferredWidth(full, Label.GetGenerationSettings(Vector2.zero)) / Mathf.Max(0.01f, Label.pixelsPerUnit);
            float textW = Mathf.Min(pref, Mathf.Max(0f, bw - 2f * Tokens.Space.XL - iconW - gap));
            float group = iconW + gap + textW;
            // Label: a rect exactly the text's width, right part of the centered group; icon: left part.
            lr.anchorMin = new Vector2(0.5f, 0f); lr.anchorMax = new Vector2(0.5f, 1f); lr.pivot = new Vector2(0.5f, 0.5f);
            lr.sizeDelta = new Vector2(textW + 2f, 0f);   // +2: a measured width can round down and wrap the last letter
            lr.anchoredPosition = new Vector2(-group / 2f + iconW + gap + textW / 2f, 0f);
            Icon.anchorMin = Icon.anchorMax = new Vector2(0.5f, 0.5f); Icon.pivot = new Vector2(0f, 0.5f);
            Icon.anchoredPosition = new Vector2(-group / 2f, 0f);
        }
    }

    // Keeps a Text inside its rect: wraps to as many lines as fit, then shortens the last with "…".
    // Re-fits when the rect or the text changes (cheap: compares width and text first). Full holds the
    // untruncated label; set it through SetText so a later change is fitted too.
    internal class KitFitLabel : MonoBehaviour
    {
        public string Full;
        Text t;
        float fittedW = -1f, fittedH = -1f;
        string fittedFor;
        FontStyle fittedStyle;

        public static KitFitLabel Attach(Text t)
        {
            var f = t.GetComponent<KitFitLabel>() ?? t.gameObject.AddComponent<KitFitLabel>();
            f.t = t; f.Full = t.text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = false;
            return f;
        }

        public static void SetText(Text t, string s)
        {
            var f = t != null ? t.GetComponent<KitFitLabel>() : null;
            if (f != null && f.Full == s && (t.text == s || t.text == f.fittedText)) return;   // unchanged: keep the fitted text
            if (f != null) { f.Full = s; f.fittedFor = null; }
            if (t != null) t.text = s;
        }

        void LateUpdate()
        {
            if (t == null) t = GetComponent<Text>();
            if (t == null) return;
            if (t.text != Full && t.text != fittedText) { Full = t.text; fittedFor = null; }   // someone set .text directly
            var r = t.rectTransform.rect;
            if (fittedFor == Full && Mathf.Approximately(r.width, fittedW) && Mathf.Approximately(r.height, fittedH) && fittedStyle == t.fontStyle) return;
            fittedFor = Full; fittedW = r.width; fittedH = r.height; fittedStyle = t.fontStyle;
            if (r.width <= 1f || r.height <= 1f) return;
            t.text = Full;
            if (FitsFont()) { fittedText = Full; fittedStyle = t.fontStyle; return; }
            fittedStyle = t.fontStyle;
            int lo = 0, hi = Full.Length;   // longest prefix that fits with the ellipsis
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (Fits(Full.Substring(0, mid).TrimEnd() + "…")) lo = mid; else hi = mid - 1; }
            fittedText = Full.Substring(0, Mathf.Max(1, lo)).TrimEnd() + "…";
            t.text = fittedText;
        }
        string fittedText;

        // Titles: the title font first; plain Roboto when only that fits (its lines are lower, so two may fit where the title
        // font has room for one); the title font again when neither does.
        bool FitsFont()
        {
            var title = t.GetComponent<KitTitleText>();
            if (title == null) return Fits(Full);
            bool can = TitleModel.Covers(Full);
            title.Use(can); LetOneLineOut();
            if (Fits(Full)) return true;
            if (!can) return false;
            title.Use(false); LetOneLineOut();
            if (Fits(Full)) return true;
            title.Use(true); LetOneLineOut();
            return false;
        }

        // A single line slightly taller than its box is drawn, not dropped.
        float lineH;
        void LetOneLineOut()
        {
            lineH = t.cachedTextGeneratorForLayout.GetPreferredHeight("A", t.GetGenerationSettings(new Vector2(1000f, 0f))) / Mathf.Max(0.01f, t.pixelsPerUnit) + 1f;
            t.verticalOverflow = t.rectTransform.rect.height < lineH ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;
        }

        bool Fits(string s)
        {
            var size = t.rectTransform.rect.size;
            if (lineH > size.y) size.y = lineH;
            var settings = t.GetGenerationSettings(size);
            if (lineH > 0f) settings.verticalOverflow = VerticalWrapMode.Truncate;   // count what the box holds, also when a line may stick out
            var gen = t.cachedTextGeneratorForLayout;
            gen.Populate(s, settings);
            return gen.characterCountVisible >= s.Length;
        }
    }

    // See Kit.ShowWhole. Art at least as wide as its box keeps the normal cover crop.
    internal class KitWholePicture : MonoBehaviour
    {
        const float Dim = 0.35f;   // the filling copy: a backdrop, not a second picture
        Image img, back;
        AspectRatioFitter fit;
        internal bool Fills;       // our own maps' covers: no strips at the sides, the ground below is cut instead (see Kit.FillFrame)

        void LateUpdate()
        {
            if (img == null)
            {
                img = GetComponent<Image>(); fit = GetComponent<AspectRatioFitter>();
                if (img == null || fit == null) { enabled = false; return; }
            }
            var box = ((RectTransform)transform.parent).rect;
            bool whole = !Fills && img.sprite != null && box.height > 1f && fit.aspectRatio < box.width / box.height * 0.85f;
            var mode = whole ? AspectRatioFitter.AspectMode.FitInParent : AspectRatioFitter.AspectMode.EnvelopeParent;
            if (fit.aspectMode != mode) fit.aspectMode = mode;
            if (whole && back == null)
            {
                var go = Kit.Child("Backdrop", transform.parent);
                go.transform.SetSiblingIndex(transform.GetSiblingIndex());
                Kit.Fill(go, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                back = go.AddComponent<Image>(); back.raycastTarget = false; back.color = Theme.White(Dim);
                go.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            if (back == null) return;
            if (back.gameObject.activeSelf != whole) back.gameObject.SetActive(whole);
            if (whole && back.sprite != img.sprite) { back.sprite = img.sprite; back.GetComponent<AspectRatioFitter>().aspectRatio = fit.aspectRatio; }
        }
    }

    // Marks a primary (Accent) Kit button so KitScreen.Primary can run it from the Menu button.
    internal class KitPrimary : MonoBehaviour { }
}
