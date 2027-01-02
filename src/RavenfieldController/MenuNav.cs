// Controller navigation for Ravenfield's mouse-driven menus (uGUI).
// When the cursor is free, the d-pad / left stick moves a highlight between visible clickable
// elements by screen position, A clicks, B goes back, right stick scrolls, and sliders adjust
// with left/right.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RavenfieldController
{
    public class MenuNav
    {
        public static GameObject CurrentFocus { get; private set; }
        // Unscaled time of the last deliberate pad, keyboard or mouse-button press seen while menus own input (0.81.3).
        public static float LastUserInputAt { get; private set; }
        static GameObject pendingFocus; static float pendingUntil;
        public static void RequestFocus(GameObject go) { pendingFocus = go; pendingUntil = Time.unscaledTime + 1.5f; }

        // UX-01 navigation regions (NavRegion): the region holding the focus, and a move into another region
        // that lands on its remembered item, else its top-left usable one.
        static readonly Dictionary<NavRegion, GameObject> regionFocus = new Dictionary<NavRegion, GameObject>();
        static NavRegion pendingRegion;
        public static NavRegion RegionOf(GameObject go) => NavRegion.Of(go);
        public static NavRegion CurrentRegion => RegionOf(CurrentFocus);
        public static void FocusRegion(NavRegion r)
        {
            if (r == null) return;
            GameObject last;
            if (regionFocus.TryGetValue(r, out last) && last != null && last.activeInHierarchy && r.Holds(last)
                && (last.GetComponent<Selectable>() == null || last.GetComponent<Selectable>().IsInteractable())) { RequestFocus(last); return; }
            pendingRegion = r;
        }
        public static void ForgetRegion(NavRegion r) { if (r != null) regionFocus.Remove(r); }
        // UX-04: the remembered item in r if it is still usable, else fallback (a screen's documented default), else
        // the region's first item.
        public static void FocusRegionOr(NavRegion r, GameObject fallback)
        {
            if (r == null) return;
            GameObject last;
            if (regionFocus.TryGetValue(r, out last) && last != null && last.activeInHierarchy && r.Holds(last)
                && (last.GetComponent<Selectable>() == null || last.GetComponent<Selectable>().IsInteractable())) { RequestFocus(last); return; }
            if (fallback != null) { RequestFocus(fallback); return; }
            pendingRegion = r;
        }

        // Set by screens with a second input context (tactical map): the list focus ring is drawn muted.
        public static bool Dimmed;
        public static bool MenuMode => Cursor.visible || Cursor.lockState != CursorLockMode.Locked;

        GameObject focus;
        Vector3 lastMouse;
        int tabIndex;
        int tabCount = -1;
        float numericHeldTime;
        // A on a number box, slider or Reloaded value row (v0.63.0) enters edit mode; left/right then change it.
        static bool editing;

        public bool IsEditing => editing;
        public static bool Editing => editing;
        Vector2 heldDir;
        float repeatAt;
        float validateAt;
        readonly List<RaycastResult> hits = new List<RaycastResult>();
        static Texture2D white;

        public void Update(Gamepad pad, float dt)
        {
            lastMouseInit();
            if (!MenuMode || EventSystem.current == null) { SetFocus(null); return; }
            UxJourney.Tick(pad, focus);
            if ((pad != null && pad.AnyPressed) || Input.anyKeyDown) LastUserInputAt = Time.unscaledTime;
            WheelScroll();

            if (MainMenuPage(out var menu, out int page) && page == 0)
            {
                if (pad.Pressed(Btn.A) || pad.Pressed(Btn.Start)) menu.OpenPageIndex(1);
                return;
            }

            // The owner of input changed (a modal opened or closed): remember where the old one was, give the new one
            // back its own last focus, and let no button act this frame, so one press never reaches two layers.
            var scope = ModalRoot();
            if (scope != lastScope)
            {
                if (focus != null) scopeFocus[ScopeKey(lastScope)] = focus;
                lastScope = modal = scope;
                GameObject back;
                if (pendingFocus == null && scopeFocus.TryGetValue(ScopeKey(scope), out back) && back != null && IsUsable(back)) SetFocus(back);
                else if (!IsUsable(focus)) SetFocus(pendingFocus == null ? PickDefault() : null);
                validateAt = Time.unscaledTime + 0.25f;
                return;
            }

            // A requested focus wins (and suppresses the fallback pick while its layout settles).
            if (pendingFocus != null)
            {
                if (Time.unscaledTime > pendingUntil || !pendingFocus) pendingFocus = null;
                else if (IsUsable(pendingFocus)) { SetFocus(pendingFocus); ScrollIntoView(pendingFocus); pendingFocus = null; }
            }
            if (pendingRegion != null)
            {
                var r = pendingRegion; pendingRegion = null;
                var first = r ? FirstIn(r) : null;
                if (first != null) { SetFocus(first); ScrollIntoView(first); }
            }
            if (Time.unscaledTime >= validateAt || focus == null)
            {
                validateAt = Time.unscaledTime + 0.25f;
                modal = ModalRoot();
                if (!IsUsable(focus) && pendingFocus == null) SetFocus(PickDefault());
            }
            if (Time.unscaledTime >= hintAt && !Kit.AnyOpen)   // our own screens handle tabs and Start themselves
            {
                hintAt = Time.unscaledTime + 0.5f;
                try
                {
                    var p = FindPrimary();
                    primaryLabel = p != null ? Title(LabelOf(p).Trim()) : null;
                    var tr = TabRow();
                    hasTabs = (Options.instance != null && Options.IsOpen()) || (MainMenuPage(out _, out int pg) && pg == 3) || tr.Count >= 2;
                    tabScroll = tr.Count >= 2 ? tr[0].GetComponentInParent<ScrollRect>() : null;
                    if (tabScroll != null && !tabScroll.horizontal) tabScroll = null;
                }
                catch { primaryLabel = null; hasTabs = false; }
            }

            // Direction with key-repeat.
            Vector2 dir = Vector2.zero;
            if (pad.Held(Btn.DUp)) dir = Vector2.up;
            else if (pad.Held(Btn.DDown)) dir = Vector2.down;
            else if (pad.Held(Btn.DLeft)) dir = Vector2.left;
            else if (pad.Held(Btn.DRight)) dir = Vector2.right;
            else if (pad.LeftStick.magnitude > 0.5f)
                dir = Mathf.Abs(pad.LeftStick.x) > Mathf.Abs(pad.LeftStick.y)
                    ? new Vector2(Mathf.Sign(pad.LeftStick.x), 0f) : new Vector2(0f, Mathf.Sign(pad.LeftStick.y));

            bool fire = false;
            if (dir == Vector2.zero) heldDir = Vector2.zero;
            else if (dir != heldDir) { heldDir = dir; fire = true; repeatAt = Time.unscaledTime + 0.4f; }
            else if (Time.unscaledTime >= repeatAt) { fire = true; repeatAt = Time.unscaledTime + 0.11f; }

            FollowMouse();

            bool valueField = focus != null && (IsNumericField(focus) || IsSlider(focus) || IsValueRow(focus));
            if (!valueField) editing = false;

            if (editing)
            {
                if (dir.x != 0f) numericHeldTime += dt; else numericHeldTime = 0f;
                if (fire && dir.x != 0f)
                {
                    UiSounds.Play(UiSound.Adjust);
                    if (IsSlider(focus)) AdjustSlider(focus, (int)dir.x);
                    else if (focus.GetComponent<KitValueRow>() is KitValueRow vr) vr.Step((int)dir.x);
                    else AdjustNumber(focus, (int)dir.x);
                }
                if (fire && dir.y != 0f) { editing = false; Move(dir); }
                if (pad.Pressed(Btn.A) || pad.Pressed(Btn.B)) { editing = false; UiSounds.Play(pad.Pressed(Btn.A) ? UiSound.Select : UiSound.Back); }
                return;
            }

            // UX-01 direct rows: left/right change the value and never move the highlight.
            var direct = focus != null ? focus.GetComponent<KitValueRow>() : null;
            if (direct != null && !direct.IsDirect) direct = null;
            if (fire && dir.x != 0f && direct != null && direct.Input(dir.x > 0f ? RowInput.Right : RowInput.Left)) { fire = false; UiSounds.Play(UiSound.Adjust); }
            if (fire && Kit.AnyOpen && Kit.Top.OnDirection(dir)) { fire = false; UiSounds.Play(UiSound.Move); }
            if (fire) Move(dir);

            bool deployHere = Screens.DeployActive && InputScope.DeployOwnsInput && !Kit.AnyOpen && !(IngameMenuUi.instance != null && IngameMenuUi.IsOpen());
            // 0.82.5: on deploy LB/RB switch loadout presets (Battle Plan is gone; the generic tab finder picked the
            // spawn rows in 0.82.2).
            // Before a mission: SQUAD and MAP are two tabs (GetReady.cs).
            if (deployHere && (pad.Pressed(Btn.LB) || pad.Pressed(Btn.RB)) && Screens.ReadySquad()) { UiSounds.Play(UiSound.Page); return; }
            if (pad.Pressed(Btn.LB) && !(deployHere && Screens.PresetStep(-1))) SwitchTab(-1);
            if (pad.Pressed(Btn.RB) && !(deployHere && Screens.PresetStep(1))) SwitchTab(1);
            if (pad.Pressed(Btn.LB) || pad.Pressed(Btn.RB)) UiSounds.Play(UiSound.Page);
            else if (pad.Pressed(Btn.Start)) UiSounds.Play(UiSound.Primary);
            else if (deployHere && (pad.Pressed(Btn.Back) || pad.Pressed(Btn.Y) || pad.Pressed(Btn.X))) UiSounds.Play(UiSound.Select);
            if (pad.Pressed(Btn.Start) && Kit.AnyOpen) Kit.Top.Primary();
            else if (pad.Pressed(Btn.Start) && deployHere && Screens.DeployStart(true)) { }   // UX-04 D4: one-press deploy
            else if (pad.Pressed(Btn.Start) && !(IngameMenuUi.instance != null && IngameMenuUi.IsOpen())) JumpToPrimary();

            if (deployHere)
            {
                // View: loadout presets (v0.50). Not while paused (View opens Settings there).
                if (pad.Pressed(Btn.Back) && Screens.LoadoutStrip) { PresetsScreen.Show(); return; }
                // UX-04 D1: LT/RT (Q/E) cycle Spawn list / Loadout / Map; Y goes straight to the loadout strip.
                // Not on the Battle Plan tab (its own controls).
                if (!Screens.BattlePlanTab)
                {
                    int rs = 0;   // 0.82.6: LT / RT zoom the map on deploy (Screens.ZoomTick); Y / B move between list and loadout
                    if (rs != 0) Screens.DeployRegionStep(rs);
                    else if (pad.Pressed(Btn.Y)) { if (WeaponPicker.On) { LoadoutScreen.Enter(); return; } Screens.DeployFocusRegion(DeployRegion.Loadout); }   // 29 Dec: straight to the loadout screen
                    // 0.82.5 (Nick's concept): X cycles the spawn point; B in the loadout strip goes back to the list.
                    else if (pad.Pressed(Btn.X) && Screens.DeployCycleSpawn(1)) { return; }
                    else if (pad.Pressed(Btn.B) && Screens.LoadoutRegionActive) { UiSounds.Play(UiSound.Back); Screens.DeployFocusRegion(DeployRegion.List); return; }
                }
            }

            bool consumed = Kit.AnyOpen && Kit.Top.OnInput(pad, focus);
            if (consumed && pad.AnyPressed) UiSounds.Play(pad.LTPressed || pad.RTPressed ? UiSound.Page : pad.Pressed(Btn.B) ? UiSound.Back : UiSound.Select);
            if (!consumed && pad.Pressed(Btn.A) && focus != null)
            {
                UiSounds.Play(UiSound.Select);
                if (direct != null) direct.Input(RowInput.A);
                else if (valueField) editing = true;
                else if (!IsTextField(focus)) Click(focus);
                else if (focus.GetComponent<InputField>() is InputField inf) inf.ActivateInputField();
            }
            if (!consumed && pad.Pressed(Btn.B)) { UiSounds.Play(UiSound.Back); Back(); }

            if (Kit.AnyOpen && Kit.Top.OwnsRightStick) return;
            if (deployHere) return;   // UX-04 0.82.5: the right stick zooms the deploy map (ZoomTick)
            // Right stick scrolls whatever list the highlight is in (or under the screen centre).
            if (Mathf.Abs(pad.RightStick.y) > 0.05f && Mathf.Abs(pad.RightStick.y) >= Mathf.Abs(pad.RightStick.x)) Scroll(pad.RightStick.y * 1500f * dt);
            else if (Mathf.Abs(pad.RightStick.x) > 0.2f) ScrollSideways(pad.RightStick.x * 1800f * dt);
        }

        void Move(Vector2 dir)
        {
            if (focus == null) { SetFocus(PickDefault()); return; }

            Rect from = ScreenRect(focus);
            GameObject best = null;
            float bestScore = float.MaxValue;
            var region = RegionOf(focus);   // UX-01: a declared region keeps the D-pad and stick inside it
            foreach (var go in Candidates())
            {
                if (go == focus) continue;
                if (region != null && RegionOf(go) != region) continue;
                Rect r = ScreenRect(go);
                Vector2 v = r.center - from.center;
                float along = Vector2.Dot(v, dir);
                if (along <= 1f) continue;
                float across = Mathf.Abs(Vector2.Dot(v, new Vector2(-dir.y, dir.x)));
                // Prefer items roughly in line; edges overlap counts as in line.
                bool overlaps = dir.x != 0f
                    ? r.yMax > from.yMin && r.yMin < from.yMax
                    : r.xMax > from.xMin && r.xMin < from.xMax;
                // Items in the same row/column always win over diagonal ones.
                float score = overlaps ? along : 100000f + along + across * 3f;
                if (score < bestScore) { bestScore = score; best = go; }
            }
            if (best != null)
            {
                UiSounds.Play(UiSound.Move);
                SetFocus(best);
                ScrollIntoView(best);
            }
        }

        // Only the topmost interface owns navigation (v0.61.1): an open dropdown list, the Options screen, then
        // InputScope (a modal Reloaded screen, else the pause menu). Everything else is out of reach.
        static readonly System.Reflection.FieldInfo dropdownList = AccessTools.Field(typeof(Dropdown), "m_Dropdown");
        Transform ModalRoot()
        {
            foreach (var s in Selectable.allSelectablesArray)
            {
                if (s is TMP_Dropdown td && td.IsExpanded) { var l = td.transform.root.GetComponentsInChildren<Transform>().FirstOrDefaultNamed("Dropdown List"); if (l != null) return l; }
                if (s is Dropdown d && d.isActiveAndEnabled)
                {
                    // PERF-2 (LightMenuScans): the dropdown keeps its open list in m_Dropdown; read that instead of
                    // walking the whole canvas every frame for any visible dropdown.
                    if (PerfFixes.LightMenus && dropdownList != null)
                    {
                        var go = dropdownList.GetValue(d) as GameObject;
                        if (go != null && go.activeInHierarchy && go.name == "Dropdown List") return go.transform;
                        continue;
                    }
                    var l = d.transform.root.GetComponentsInChildren<Transform>().FirstOrDefaultNamed("Dropdown List"); if (l != null) return l;
                }
            }
            if (Options.instance != null && Options.IsOpen()) return Options.instance.transform;
            return InputScope.Root();
        }

        // Gathered at most once a frame: with big lists (map grids, weapon pickers) a full pass costs a
        // raycast per item and showed up as a stutter every half second.
        readonly List<GameObject> candidates = new List<GameObject>();
        readonly HashSet<GameObject> candidateSeen = new HashSet<GameObject>();
        int candidatesFrame = -1;

        List<GameObject> Candidates()
        {
            if (candidatesFrame == Time.frameCount) return candidates;
            candidatesFrame = Time.frameCount;
            candidates.Clear(); candidateSeen.Clear(); scrollVisible.Clear();
            modal = ModalRoot();
            foreach (var s in Selectable.allSelectablesArray)
                if (s != null && candidateSeen.Add(s.gameObject) && IsUsable(s.gameObject)) candidates.Add(s.gameObject);
            foreach (var p in UnityEngine.Object.FindObjectsOfType<PickerEntryObject>())
                if (p != null && candidateSeen.Add(p.gameObject) && IsUsable(p.gameObject)) candidates.Add(p.gameObject);
            foreach (var t in UnityEngine.Object.FindObjectsOfType<EventTrigger>())
                if (t != null && candidateSeen.Add(t.gameObject) && IsUsable(t.gameObject)) candidates.Add(t.gameObject);
            return candidates;
        }

        // Per-frame answer to "is this scroll list's viewport visible and on top?".
        readonly Dictionary<ScrollRect, bool> scrollVisible = new Dictionary<ScrollRect, bool>();
        int scrollVisibleFrame = -1;

        GameObject FirstIn(NavRegion r)
        {
            GameObject best = null;
            float bestScore = float.MaxValue;
            foreach (var go in Candidates())
            {
                if (!r.Holds(go)) continue;
                Rect rr = ScreenRect(go);
                float score = (Screen.height - rr.yMax) * 4f + rr.xMin;
                if (score < bestScore) { bestScore = score; best = go; }
            }
            return best;
        }

        GameObject PickDefault()
        {
            GameObject best = null;
            float bestScore = float.MaxValue;
            foreach (var go in Candidates())
            {
                Rect r = ScreenRect(go);
                // Top-most, then left-most.
                float score = (Screen.height - r.yMax) * 4f + r.xMin;
                if (score < bestScore) { bestScore = score; best = go; }
            }
            return best;
        }

        Transform modal, lastScope;
        readonly Dictionary<int, GameObject> scopeFocus = new Dictionary<int, GameObject>();
        static int ScopeKey(Transform t) => t == null ? 0 : t.GetInstanceID();

        bool IsUsable(GameObject go)
        {
            if (go == null || !go.activeInHierarchy) return false;
            if (modal != null && !go.transform.IsChildOf(modal)) return false;
            var sel = go.GetComponent<Selectable>();
            if (sel != null && (!sel.IsInteractable() || !sel.isActiveAndEnabled)) return false;
            if (sel is Scrollbar) return false;
            if (go.GetComponent<NoNavStop>() != null) return false;   // UX-04: click-only items (deploy preset arrows)
            foreach (var g in go.GetComponentsInParent<CanvasGroup>())
            {
                if (g.alpha < 0.05f || !g.interactable || !g.blocksRaycasts) return false;
                if (g.ignoreParentGroups) break;
            }
            if (go.GetComponent<RectTransform>() == null) return false;
            Rect r = ScreenRect(go);
            if (r.width < 2f || r.height < 2f) return false;

            // Inside a scroll list: judge visibility by the list's viewport so off-screen rows stay reachable.
            var scroll = go.GetComponentInParent<ScrollRect>();
            if (scroll != null && scroll.viewport != null)
            {
                if (scrollVisibleFrame != Time.frameCount) { scrollVisibleFrame = Time.frameCount; scrollVisible.Clear(); }
                if (scrollVisible.TryGetValue(scroll, out bool vis)) return vis;
                Rect vp = ScreenRect(scroll.viewport.gameObject);
                vis = OnScreen(vp) && TopHitIsUnder(vp.center, scroll.gameObject);
                scrollVisible[scroll] = vis;
                return vis;
            }
            var link = go.GetComponent<NavRegionLink>();
            if (link != null && link.BehindContent) return OnScreen(r) && TopHitIsUnder(new Vector2(r.xMin + 3f, r.center.y), go);
            return OnScreen(r) && TopHitIsUnder(r.center, go);
        }

        static bool OnScreen(Rect r) => r.xMax > 0 && r.yMax > 0 && r.xMin < Screen.width && r.yMin < Screen.height;

        bool TopHitIsUnder(Vector2 point, GameObject root)
        {
            var ped = new PointerEventData(EventSystem.current) { position = point };
            hits.Clear();
            EventSystem.current.RaycastAll(ped, hits);
            if (hits.Count == 0) return false;
            var top = hits[0].gameObject.transform;
            return top == root.transform || top.IsChildOf(root.transform);
        }

        // The focused object's visible shape: the screen rect of its card image and that card's corner
        // radius in screen pixels, so the focus ring fits it. Falls back to the object's own rect, square.
        static Rect FocusRect(GameObject go, out float radius) { Image card; return FocusRect(go, out radius, out card); }
        static Rect FocusRect(GameObject go, out float radius, out Image card)
        {
            radius = 0f; card = null;
            var sel = go.GetComponent<Selectable>();
            Image img = sel != null ? sel.targetGraphic as Image : null;
            if (!Shows(img)) img = go.GetComponent<Image>();
            if (!Shows(img))
            {
                // Invisible hit area (map markers): use the largest visible rounded child, e.g. the marker disc.
                img = null; float best = 0f;
                foreach (var ci in go.GetComponentsInChildren<Image>())
                {
                    if (!Shows(ci) || ci.sprite == null || (ci.sprite.name != "rf_round" && ci.sprite.name != "rf_knob")) continue;
                    var cr = ci.rectTransform.rect; float a = cr.width * cr.height;
                    if (a > best) { best = a; img = ci; }
                }
            }
            if (img == null) return ScreenRect(go);
            card = img;
            Rect r = ScreenRect(img.gameObject);
            var framed = go.GetComponent<HousingCard>();
            if (framed != null)
            {
                r = ScreenRect(framed.Metal);
                radius = Kit.CornerOf(framed.Metal.GetComponent<Image>()) * r.width / Mathf.Max(1f, ((RectTransform)framed.Metal.transform).rect.width);
                return r;
            }
            if (img.sprite != null)
            {
                float local = img.rectTransform.rect.width;
                float toScreen = local > 0f ? r.width / local : 1f;
                string n = img.sprite.name;
                if (n == "rf_knob") radius = float.MaxValue;   // a disc
                else
                {
                    // rf_round: Kit.CornerOf knows the radius it draws with (UI Kit 2.0 radii set its pixels-per-unit multiplier).
                    if (n == "rf_round") radius = Kit.CornerOf(img) * toScreen;
                    else radius = (img.type == Image.Type.Sliced ? img.sprite.border.x : 0f) / Mathf.Max(0.01f, img.pixelsPerUnit * img.pixelsPerUnitMultiplier) * toScreen;
                }
            }
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) / 2f);
            return r;
        }
        // A primary button: its card renders in the Accent color (image color times the Selectable tint).
        static bool IsPrimaryCard(Image card)
        {
            if (card == null) return false;
            Color c = card.color * card.canvasRenderer.GetColor();
            return Near(c, Theme.Accent);
        }
        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.06f && Mathf.Abs(a.g - b.g) < 0.06f && Mathf.Abs(a.b - b.b) < 0.06f && a.a > 0.5f;
        static bool Shows(Image i) => i != null && i.enabled && i.color.a > 0.05f && i.gameObject.activeInHierarchy;

        static Rect ScreenRect(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) return new Rect();
            var canvas = go.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var c in corners)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, c);
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        PointerEventData Ped(GameObject go)
        {
            var ped = new PointerEventData(EventSystem.current)
            {
                position = ScreenRect(go).center,
                button = PointerEventData.InputButton.Left,
                clickCount = 1,
                eligibleForClick = true,
                pointerEnter = go,
            };
            ped.pointerCurrentRaycast = new RaycastResult { gameObject = go };
            return ped;
        }

        void SetFocus(GameObject go)
        {
            if (go == focus) return;
            CurrentFocus = go;
            var rg = RegionOf(go);
            if (rg != null) regionFocus[rg] = go;
            if (focus != null) ExecuteEvents.ExecuteHierarchy(focus, Ped(focus), ExecuteEvents.pointerExitHandler);
            focus = go;
            if (focus != null)
            {
                ExecuteEvents.ExecuteHierarchy(focus, Ped(focus), ExecuteEvents.pointerEnterHandler);
                if (focus.GetComponent<Selectable>() != null && !(focus.GetComponent<InputField>() || focus.GetComponent<TMP_InputField>()))
                    EventSystem.current.SetSelectedGameObject(focus);
            }
        }

        void Click(GameObject go)
        {
            var ped = Ped(go);
            var down = ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerDownHandler);
            ped.pointerPress = down ?? go;
            ped.rawPointerPress = go;
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerUpHandler);
            var clicked = ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerClickHandler);
            if (clicked == null) ExecuteEvents.ExecuteHierarchy(go, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            validateAt = 0f; // menus often change after a click
        }

        void Back()
        {
            // Close an open dropdown first.
            foreach (var s in Selectable.allSelectablesArray)
            {
                if (s is Dropdown d && d.isActiveAndEnabled && d.transform.Find("Dropdown List") != null) { d.Hide(); return; }
                if (s is TMP_Dropdown td && td.isActiveAndEnabled && td.IsExpanded) { td.Hide(); return; }
            }
            if (Kit.AnyOpen) { Kit.Top.OnBack(); return; }
            if (LoadoutUi.instance != null && LoadoutUi.IsOpen())
                foreach (var w in new[] { LoadoutUi.instance.primaryWeaponSelection, LoadoutUi.instance.secondaryWeaponSelection, LoadoutUi.instance.gearWeaponSelection })
                    if (w != null && w.gameObject.activeInHierarchy) { LoadoutUi.instance.CancelWeaponSelection(); return; }
            if (Options.IsOpen()) { Options.SaveAndClose(); return; }
            if (StrategyUi.instance != null && StrategyUi.IsOpen()) { StrategyUi.Hide(); return; }
            if (IngameMenuUi.IsOpen()) { IngameMenuUi.Hide(); return; }
            if (LoadoutUi.IsOpen() && LocalPlayer.actor != null && !LocalPlayer.actor.dead) { LoadoutUi.Hide(); return; }
            // Not deployed yet, or waiting to respawn: B opens the pause menu (never skips deploying).
            if (LoadoutUi.IsOpen()) { IngameMenuUi.Show(); return; }
            if (MainMenuPage(out var menu, out int page) && page != 0 && page != 5) { menu.GoBack(); return; }

            // Fallback: click a visible Back / Close / Cancel button.
            foreach (var go in Candidates())
            {
                string n = go.name.ToLowerInvariant();
                string label = "";
                var tmp = go.GetComponentInChildren<TMP_Text>();
                if (tmp != null) label = tmp.text.ToLowerInvariant();
                var txt = go.GetComponentInChildren<Text>();
                if (txt != null) label += " " + txt.text.ToLowerInvariant();
                if (Matches(n) || Matches(label)) { Click(go); return; }
            }
        }

        static bool Matches(string s) => s.Contains("back") || s.Contains("close") || s.Contains("cancel") || s.Contains("return");

        void Scroll(float amount)
        {
            ScrollRect sr = focus != null ? focus.GetComponentInParent<ScrollRect>() : null;
            if (sr == null)
            {
                var ped = new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width / 2f, Screen.height / 2f) };
                hits.Clear();
                EventSystem.current.RaycastAll(ped, hits);
                if (hits.Count > 0) sr = hits[0].gameObject.GetComponentInParent<ScrollRect>();
            }
            if (sr == null || sr.content == null || !sr.vertical) return;
            var vpRect = (sr.viewport != null ? sr.viewport : (RectTransform)sr.transform).rect;
            float overflow = sr.content.rect.height - vpRect.height;
            if (overflow <= 1f) return; // nothing to scroll
            sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition + amount / overflow);
            sr.velocity = Vector2.zero;
        }

        void ScrollIntoView(GameObject go)
        {
            var sr = go.GetComponentInParent<ScrollRect>();
            if (sr == null || sr.viewport == null || sr.content == null) return;
            Rect vp = ScreenRect(sr.viewport.gameObject), r = ScreenRect(go);
            var canvas = go.GetComponentInParent<Canvas>();
            float scale = canvas != null ? Mathf.Max(0.01f, canvas.rootCanvas.scaleFactor) : 1f;
            var vpRect = sr.viewport.rect;
            if (sr.vertical)
            {
                float shift = 0f;
                if (r.yMax > vp.yMax) shift = r.yMax - vp.yMax + 8f;
                else if (r.yMin < vp.yMin) shift = r.yMin - vp.yMin - 8f;
                float overflow = sr.content.rect.height - vpRect.height;
                if (shift != 0f && overflow > 1f)
                    sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition + (shift / scale) / overflow);
            }
            if (sr.horizontal)
            {
                float shift = 0f;
                if (r.xMax > vp.xMax) shift = r.xMax - vp.xMax + 24f;
                else if (r.xMin < vp.xMin) shift = r.xMin - vp.xMin - 24f;
                float overflow = sr.content.rect.width - vpRect.width;
                if (shift != 0f && overflow > 1f)
                    sr.horizontalNormalizedPosition = Mathf.Clamp01(sr.horizontalNormalizedPosition + (shift / scale) / overflow);
            }
            sr.velocity = Vector2.zero;
        }

        bool mouseInit;
        void lastMouseInit() { if (!mouseInit) { lastMouse = Input.mousePosition; mouseInit = true; } }

        // Reloaded settings rows that show ‹ value › (v0.63.0, Nick: left/right must never change a value by accident).
        static bool IsValueRow(GameObject go) => go.GetComponent<KitValueRow>() is KitValueRow vr && vr.Editable != null && vr.Editable();
        static bool IsSlider(GameObject go) => go.GetComponent<Slider>() is Slider sl && sl.interactable;

        void AdjustSlider(GameObject go, int dir)
        {
            var slider = go.GetComponent<Slider>();
            float step = slider.wholeNumbers ? 1f : (slider.maxValue - slider.minValue) * 0.05f;
            if (slider.direction == Slider.Direction.RightToLeft || slider.direction == Slider.Direction.TopToBottom) dir = -dir;
            slider.value = Mathf.Clamp(slider.value + dir * step, slider.minValue, slider.maxValue);
        }

        static readonly string[] PrimaryLabels = { "play", "deploy", "continue", "next", "start", "apply", "confirm", "done", "ok" };

        // Start: jump to the screen's main action button; press again to activate it.
        float hintAt; string primaryLabel; bool hasTabs;
        static string Title(string t) => t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t.Substring(1).ToLowerInvariant();

        void JumpToPrimary()
        {
            var best = FindPrimary();
            if (best == null) return;
            if (best == focus) Click(best);
            else { SetFocus(best); ScrollIntoView(best); }
        }

        GameObject FindPrimary()
        {
            GameObject best = null;
            int bestRank = int.MaxValue;
            foreach (var go in Candidates())
            {
                string label = LabelOf(go).Trim().ToLowerInvariant();
                for (int i = 0; i < PrimaryLabels.Length && i < bestRank; i++)
                    if (label == PrimaryLabels[i] || label.StartsWith(PrimaryLabels[i] + " ")) { best = go; bestRank = i; break; }
            }
            return best;
        }

        static string LabelOf(GameObject go)
        {
            var tmp = go.GetComponentInChildren<TMP_Text>();
            if (tmp != null) return tmp.text;
            var txt = go.GetComponentInChildren<Text>();
            return txt != null ? txt.text : go.name;
        }

        static bool IsTextField(GameObject go) => go.GetComponent<InputField>() != null || go.GetComponent<TMP_InputField>() != null;

        static bool IsNumericField(GameObject go)
        {
            var f = go.GetComponent<InputField>();
            if (f != null) return float.TryParse(f.text, out _) || f.contentType == InputField.ContentType.IntegerNumber || f.contentType == InputField.ContentType.DecimalNumber;
            var t = go.GetComponent<TMP_InputField>();
            if (t != null) return float.TryParse(t.text, out _) || t.contentType == TMP_InputField.ContentType.IntegerNumber || t.contentType == TMP_InputField.ContentType.DecimalNumber;
            return false;
        }

        // Left/right on a number box changes it; holding speeds up.
        void AdjustNumber(GameObject go, int dir)
        {
            int step = numericHeldTime > 2f ? 10 : numericHeldTime > 1f ? 5 : 1;
            var f = go.GetComponent<InputField>();
            if (f != null)
            {
                float.TryParse(f.text, out float v);
                f.text = Format(v + dir * step, f.text);
                f.onEndEdit.Invoke(f.text);
                return;
            }
            var t = go.GetComponent<TMP_InputField>();
            if (t != null)
            {
                float.TryParse(t.text, out float v);
                t.text = Format(v + dir * step, t.text);
                t.onEndEdit.Invoke(t.text);
            }
        }

        static string Format(float v, string old)
        {
            v = Mathf.Max(0f, v);
            return old.Contains(".") ? v.ToString("0.##") : Mathf.RoundToInt(v).ToString();
        }

        // LB/RB: switch tabs. Uses the Options screen's own tabs, otherwise a row of buttons near the top.
        void SwitchTab(int dir)
        {
            if (Kit.AnyOpen) { Kit.Top.OnTab(dir); validateAt = 0f; return; }
            if (Options.instance != null && Options.IsOpen())
            {
                var canvases = (Canvas[])AccessTools.Field(typeof(Options), "tabCanvases").GetValue(Options.instance);
                int cur = Array.FindIndex(canvases, c => c != null && ((Behaviour)c).enabled);
                int next = Mathf.Clamp(cur + dir, 0, canvases.Length - 1);
                if (next != cur) { Options.instance.OpenTab(next); validateAt = 0f; SetFocus(null); }
                return;
            }
            if (MainMenuPage(out _, out int page) && page == 3 && InstantActionConfigMenu.instance != null)
            {
                if (dir > 0) InstantActionConfigMenu.instance.DisplayAdvConfig();
                else InstantActionConfigMenu.instance.DisplayMainConfig();
                validateAt = 0f; SetFocus(null);
                return;
            }
            var row = TabRow();
            if (row.Count < 2) return;
            // The current tab comes from the tabs themselves (underline / bright label / toggle state),
            // not from where the highlight is, so repeated presses keep cycling.
            int curTab = ActiveTab(row);
            if (curTab < 0) curTab = row.IndexOf(focus);
            if (curTab < 0 && row.Count == tabCount) curTab = tabIndex;
            if (curTab < 0) curTab = 0;
            int nextTab = (curTab + dir + row.Count) % row.Count;
            tabCount = row.Count; tabIndex = nextTab;
            Click(row[nextTab]);
            ScrollIntoView(row[nextTab]);
            if (focus != null && row.Contains(focus)) SetFocus(row[nextTab]);
            validateAt = 0f;
        }

        // Which tab in a row is selected, judged by its look. -1 when it can't be told apart.
        static int ActiveTab(List<GameObject> row)
        {
            int toggled = -1, toggles = 0;
            for (int i = 0; i < row.Count; i++)
                if (row[i].GetComponent<Toggle>() is Toggle t && t.isOn) { toggled = i; toggles++; }
            if (toggles == 1) return toggled;

            int marked = -1, marks = 0;
            for (int i = 0; i < row.Count; i++)
            {
                var m = row[i].transform.Find("Selection Panel");
                if (m == null) continue;
                var g = m.GetComponent<Graphic>();
                if (m.gameObject.activeInHierarchy && g != null && g.enabled && g.color.a > 0.1f) { marked = i; marks++; }
            }
            if (marks == 1) return marked;

            // Brightest label, if clearly brighter than every other tab's.
            float best = -1f, second = -1f; int bi = -1;
            for (int i = 0; i < row.Count; i++)
            {
                float lum = LabelBrightness(row[i]);
                if (lum > best) { second = best; best = lum; bi = i; }
                else if (lum > second) second = lum;
            }
            return best - second > 0.15f ? bi : -1;
        }

        static float LabelBrightness(GameObject go)
        {
            Color c;
            var tmp = go.GetComponentInChildren<TMP_Text>();
            if (tmp != null) c = tmp.color;
            else { var t = go.GetComponentInChildren<Text>(); if (t == null) return 0f; c = t.color; }
            return (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) * c.a;
        }

        // Right stick sideways: scroll the horizontal list the highlight is in, else the tab strip.
        // Mouse wheel: scroll the list under the pointer (Unity's own wheel scrolling moves 1 pixel per notch here).
        void WheelScroll()
        {
            Vector2 d = Input.mouseScrollDelta;
            if (d == Vector2.zero) return;
            var ped = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
            hits.Clear();
            EventSystem.current.RaycastAll(ped, hits);
            if (hits.Count == 0) return;
            for (var t = hits[0].gameObject.transform; t != null; t = t.parent)
            {
                var sr = t.GetComponent<ScrollRect>();
                if (sr == null || sr.content == null || !sr.isActiveAndEnabled) continue;
                sr.scrollSensitivity = 0f; // ours only, so it never scrolls twice
                var vp = (sr.viewport != null ? sr.viewport : (RectTransform)sr.transform).rect;
                float ov = sr.content.rect.height - vp.height, oh = sr.content.rect.width - vp.width;
                if (sr.vertical && ov > 1f && d.y != 0f)
                {
                    sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition + d.y * 120f / ov);
                    sr.velocity = Vector2.zero; return;
                }
                if (sr.horizontal && oh > 1f)
                {
                    float amt = (d.x != 0f ? d.x : -d.y) * 120f;
                    sr.horizontalNormalizedPosition = Mathf.Clamp01(sr.horizontalNormalizedPosition + amt / oh);
                    sr.velocity = Vector2.zero; return;
                }
            }
        }

        void ScrollSideways(float amount)
        {
            ScrollRect sr = focus != null ? focus.GetComponentInParent<ScrollRect>() : null;
            if (sr == null || !sr.horizontal) sr = tabScroll;
            if (sr == null || sr.content == null || !sr.horizontal) return;
            var vpRect = (sr.viewport != null ? sr.viewport : (RectTransform)sr.transform).rect;
            float overflow = sr.content.rect.width - vpRect.width;
            if (overflow <= 1f) return;
            sr.horizontalNormalizedPosition = Mathf.Clamp01(sr.horizontalNormalizedPosition + amount / overflow);
            sr.velocity = Vector2.zero;
        }

        ScrollRect tabScroll;

        List<GameObject> TabRow()
        {
            var tops = new List<KeyValuePair<GameObject, Rect>>();
            foreach (var go in Candidates())
            {
                Rect r = ScreenRect(go);
                if (r.center.y > Screen.height * 0.72f && r.height < Screen.height * 0.12f && go.GetComponent<Selectable>() is Selectable s && (s is Button || s is Toggle))
                    tops.Add(new KeyValuePair<GameObject, Rect>(go, r));
            }
            // Largest group sharing a row.
            List<GameObject> best = new List<GameObject>();
            foreach (var a in tops)
            {
                var group = tops.Where(b => Mathf.Abs(b.Value.center.y - a.Value.center.y) < 15f).OrderBy(b => b.Value.center.x).Select(b => b.Key).ToList();
                if (group.Count > best.Count) best = group;
            }
            return best;
        }

        // Moving or clicking the real mouse moves the highlight to what's under it.
        void FollowMouse()
        {
            var m = Input.mousePosition;
            bool moved = (m - lastMouse).sqrMagnitude > 9f || Input.GetMouseButtonDown(0);
            lastMouse = m;
            if (!moved) return;
            var ped = new PointerEventData(EventSystem.current) { position = m };
            hits.Clear();
            EventSystem.current.RaycastAll(ped, hits);
            foreach (var h in hits)
            {
                for (var t = h.gameObject.transform; t != null; t = t.parent)
                {
                    var go = t.gameObject;
                    if (go.GetComponent<Selectable>() != null || go.GetComponent<PickerEntryObject>() != null || go.GetComponent<EventTrigger>() != null)
                    {
                        if (go.GetComponent<Scrollbar>() != null) break;
                        // 0.78.7: only what the stick could also reach (interactable, inside the open modal, visible).
                        // A hovered disabled button (Start Rotation) used to take the ring and then lose it to the
                        // 0.25 s validation, and anything outside a modal must never own focus.
                        if (!IsUsable(go)) return;
                        if (Input.GetMouseButtonDown(0)) UiSounds.Play(UiSound.Select);
                        else if (go != focus) UiSounds.Play(UiSound.Move);
                        focus = go; // the real mouse already sends hover events
                        // 0.78.6: screens read CurrentFocus for the hovered item too (the Rotation details followed
                        // only stick/keys and showed MATCH 01 under a ring on 02, 1280x800 capture).
                        CurrentFocus = go;
                        var rg = RegionOf(go);
                        if (rg != null) regionFocus[rg] = go;
                        return;
                    }
                }
                return;
            }
        }

        static readonly System.Reflection.FieldInfo pageField = AccessTools.Field(typeof(MainMenu), "page");
        static MainMenu menuCache; static float menuSearchAt;
        static bool MainMenuPage(out MainMenu menu, out int page)
        {
            // PERF-2 (LightMenuScans): keep the menu found last time, and look again at most twice a second
            // while there is none (in a match), instead of searching every object every frame.
            if (PerfFixes.LightMenus)
            {
                // In a match there is no main menu: don't search at all (R4: 6 ms twice a second on the deploy screen).
                bool inMatch = GameManager.instance != null && GameManager.instance.ingame;
                if (menuCache == null && !inMatch && Time.unscaledTime >= menuSearchAt)
                {
                    menuSearchAt = Time.unscaledTime + 0.5f;
                    menuCache = UnityEngine.Object.FindObjectOfType<MainMenu>();
                }
                menu = menuCache != null && menuCache.gameObject.activeInHierarchy ? menuCache : null;
            }
            else menu = UnityEngine.Object.FindObjectOfType<MainMenu>();
            page = -1;
            if (menu == null) return false;
            page = (int)pageField.GetValue(menu);
            return true;
        }

        public void Draw()
        {
            if (!MenuMode) return;
            if (KitBackdrop.CaptureFrame == Time.frameCount) return;   // a window is taking its picture of the screen
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            // The ring follows what the player can actually see: nothing over the startup/content-reload overlay
            // or splash, and nothing on a button whose screen is closing, hidden or fading out (the 0.25 s
            // re-validation in Update is too slow for that, and Update doesn't run under the overlay at all).
            float vis = focus != null && !Startup.Showing && !Reloaded.SplashShowing ? Visibility(focus) : 0f;
            // UX-04 D2: deploy map markers draw their own white focus ring (NoNavRing).
            if (vis > 0.05f && focus.GetComponent<NoNavRing>() == null) Ring(focus, vis, editing, Dimmed, true);
            // UX-03a gallery: static focus examples drawn by this same ring code (FocusPreview), never a lookalike.
            for (int i = FocusPreview.All.Count - 1; i >= 0; i--)
            {
                var fp = FocusPreview.All[i];
                if (fp == null) { FocusPreview.All.RemoveAt(i); continue; }
                var top = Kit.Top;   // only on the screen that owns input (a dialog over the gallery hides them)
                if (top == null || top.Root == null || !fp.transform.IsChildOf(top.Root.transform)) continue;
                float pv = Visibility(fp.gameObject, true);
                if (pv > 0.05f && fp.gameObject != focus) Ring(fp.gameObject, pv, false, false);
            }
            DrawHintBar();
        }

        // The outline slides from the last item to the new one (120 ms). It starts where it was last drawn, so moving on before
        // it arrives does not make it jump, and it follows an item that is itself moving. On another screen it starts in place.
        static GameObject slideTo; static KitScreen slideOn;
        static Rect slideAt; static Vector4 slideOff; static float slideStart = -10f, slideSeen = -10f;
        static Rect Slide(GameObject target, Rect r)
        {
            if (Event.current.type != EventType.Repaint) return r;
            float now = Time.unscaledTime;
            if (target != slideTo)
            {
                bool from = Kit.Animations && slideTo != null && slideTo.activeInHierarchy && slideOn == Kit.Top && now - slideSeen < 0.1f;
                slideOff = from ? new Vector4(slideAt.xMin - r.xMin, slideAt.yMin - r.yMin, slideAt.xMax - r.xMax, slideAt.yMax - r.yMax) : Vector4.zero;
                slideStart = now; slideTo = target; slideOn = Kit.Top;
            }
            var o = slideOff * (1f - MotionModel.Ease((now - slideStart) * 1000f / Tokens.Motion.FocusMs));
            slideAt = Rect.MinMaxRect(r.xMin + o.x, r.yMin + o.y, r.xMax + o.z, r.yMax + o.w);
            slideSeen = now;
            return slideAt;
        }

        // The focus ring around target as the player sees it (also drawn for FocusPreview examples).
        static void Ring(GameObject target, float vis, bool editingNow, bool dimmed, bool slides = false)
        {
            // Hug the visible card: the ring sits right outside its edge, concentric with its corners.
            Image card;
            Rect r = FocusRect(target, out float cardRad, out card);
            bool primary = !editingNow && !dimmed && IsPrimaryCard(card);
            if (slides) r = Slide(target, r);
            // Primary (Accent-filled) buttons: charcoal gap + off-white outer ring; the gap is part of w.
            float w = primary ? Tokens.Metrics.PrimaryFocusGap + Tokens.Metrics.PrimaryFocusOutline : Tokens.Metrics.FocusOutline;
            // IMGUI's y axis is top-down.
            var g = new Rect(r.xMin - w, Screen.height - r.yMax - w, r.width + 2 * w, r.height + 2 * w);
            // UX-01: green means confirmed selection only. The edit mode that remains (screens not migrated yet, the
            // game's own sliders) keeps the Accent ring, drawn twice as thick, and the footer says Adjust / Done.
            // UX-04 (Nick 13 Dec, deploy screen only): items marked WhiteNavRing take a white outline instead of the
            // Accent ring (documented deviation from Kit 2.0; extends the D2 white map ring).
            Color c = dimmed && !editingNow ? Theme.TextDisabled : !editingNow && target.GetComponent<WhiteNavRing>() != null ? Theme.PrimaryFocusOutline : Theme.Accent;
            if (editingNow) { w *= 2f; g = new Rect(r.xMin - w, Screen.height - r.yMax - w, r.width + 2 * w, r.height + 2 * w); }
            float rad = cardRad > 0f ? cardRad + w : 0f;
            // Inside a scrolling list, clip to its viewport so a half-scrolled item's outline doesn't
            // draw over the header or footer.
            Rect clip = new Rect(0, 0, Screen.width, Screen.height);
            for (var t = target.transform.parent; t != null; t = t.parent)
            {
                if (t.GetComponent<RectMask2D>() == null && t.GetComponent<Mask>() == null) continue;
                Rect m = ScreenRect(t.gameObject);
                var gm = new Rect(m.xMin - w, Screen.height - m.yMax - w, m.width + 2 * w, m.height + 2 * w);
                clip = Rect.MinMaxRect(Mathf.Max(clip.xMin, gm.xMin), Mathf.Max(clip.yMin, gm.yMin), Mathf.Min(clip.xMax, gm.xMax), Mathf.Min(clip.yMax, gm.yMax));
            }
            if (clip.width > 0 && clip.height > 0)
            {
                GUI.BeginClip(clip);
                g.position -= clip.position;
                // Outline only (design system: focus = the component's InteractiveSelected fill + accent
                // outline). A tinted fill over the card read as brown.
                // A faint glow outside it, the outline's own color (27 Dec): wider, weaker rings, inside the clip like the outline.
                if (!primary && c == Theme.Accent)
                    for (int i = 3; i >= 1; i--)
                    {
                        float o = 2f * i;
                        GUI.DrawTexture(new Rect(g.x - o, g.y - o, g.width + 2f * o, g.height + 2f * o), white, ScaleMode.StretchToFill, true, 0, Fade(c, vis * Tokens.Depth.FocusGlow), o, rad > 0f ? rad + o : 0f);
                    }
                if (primary)
                {
                    GUI.DrawTexture(g, white, ScaleMode.StretchToFill, true, 0, Fade(Theme.PrimaryFocusGap, vis), w, rad);
                    GUI.DrawTexture(g, white, ScaleMode.StretchToFill, true, 0, Fade(Theme.PrimaryFocusOutline, vis), Tokens.Metrics.PrimaryFocusOutline, rad);
                }
                else GUI.DrawTexture(g, white, ScaleMode.StretchToFill, true, 0, Fade(c, vis), Tokens.Metrics.FocusOutline, rad);
                GUI.EndClip();
            }
        }

        static Color Fade(Color c, float a) { c.a *= a; return c; }

        // How visible the focused object is right now: 0 if it is gone, inactive or under a non-interactable
        // group (a screen being closed), else the product of its CanvasGroup alphas (a screen fading out).
        static float Visibility(GameObject go) => Visibility(go, false);
        static float Visibility(GameObject go, bool preview)
        {
            if (go == null || !go.activeInHierarchy) return 0f;
            var sel = go.GetComponent<Selectable>();
            if (!preview && sel != null && !sel.isActiveAndEnabled) return 0f;
            float a = 1f;
            foreach (var g in go.GetComponentsInParent<CanvasGroup>())
            {
                if (!g.interactable || !g.blocksRaycasts) return 0f;
                a *= g.alpha;
                if (g.ignoreParentGroups) break;
            }
            foreach (var c in go.GetComponentsInParent<Canvas>())
                if (!c.enabled) return 0f;
            return a;
        }

        // Controller prompts along the bottom of every game menu.
        void DrawHintBar()
        {
            // 0.82.3: the deploy screen shows its prompts with the keyboard too (Nick: only Enter showed); elsewhere pad only.
            bool deployKeys = Screens.DeployActive && !(IngameMenuUi.instance != null && IngameMenuUi.IsOpen());
            if ((focus == null && !deployKeys) || Kit.AnyOpen || Reloaded.SplashShowing || (!UiInput.UsingPad && !deployKeys) || !Skin.Enabled || !Skin.ShowMenuHints) return;
            if (MainMenuPage(out _, out int page) && page == 0) return;
            var items = new List<KeyValuePair<string, string>>();
            bool paused = IngameMenuUi.instance != null && IngameMenuUi.IsOpen();
            bool options = Options.instance != null && Options.IsOpen();
            if (paused && !options && Screens.PauseFooterShown) return;   // UX-01: the pause panel's own footer owns the prompts
            if (editing)
            {
                items.Add(new KeyValuePair<string, string>("DLR", "Adjust"));
                items.Add(new KeyValuePair<string, string>("A", "Done"));
            }
            else
            {
                // (The equipment browser is a Kit screen with its own footer.)
                items.Add(new KeyValuePair<string, string>("A", "Select"));
                items.Add(new KeyValuePair<string, string>("B", paused && !options ? "Resume" : "Back"));
                if (Screens.DeployActive && !paused)
                {
                    // Deploy footer (UX-04 visual 01): one prompt bar, left-aligned; Start is on the deploy button itself.
                    items[0] = new KeyValuePair<string, string>("A", Screens.DeployAVerb());
                    if (Screens.BriefRowFocused) items[0] = new KeyValuePair<string, string>("A", "Track");   // Spec Ops briefing (v0.62.0)
                    if (Screens.CallsignFocused) items[0] = new KeyValuePair<string, string>("A", "Edit callsign");   // v0.67.7
                    if (Screens.InfilFocused) items[0] = new KeyValuePair<string, string>("A", "Choose");
                    // 0.82.5 (Nick's concept): D-pad select spawn, X cycle, Y edit loadout, RS zoom, View presets, B back.
                    if (Screens.LoadoutRegionActive)
                    {
                        items.Add(new KeyValuePair<string, string>("LB RB|", "Switch preset"));
                        items.Add(new KeyValuePair<string, string>("Start", "Deploy"));
                        items[1] = new KeyValuePair<string, string>("B", "Spawn points");
                    }
                    else
                    {
                        // A deploys from the list (the deploy button shows it); only the briefing rows keep an A prompt.
                        if (!Screens.BriefRowFocused && !Screens.CallsignFocused && !Screens.InfilFocused) items.RemoveAt(0);
                        if (!Screens.SpecOpsDeploy) { items.Insert(0, new KeyValuePair<string, string>("DAll|", "Select spawn")); items.Add(new KeyValuePair<string, string>("X|Tab", "Cycle spawn")); }
                        if (Screens.Ready) { items.Add(new KeyValuePair<string, string>("LB RB", "Squad or map")); items[items.FindIndex(x => x.Key == "B")] = new KeyValuePair<string, string>("B", "Menu"); }
                        else items.Add(new KeyValuePair<string, string>("Y|F", Screens.LoadoutStrip ? "Edit loadout" : "Change loadout"));
                    }
                    items.Add(new KeyValuePair<string, string>("RS", "Zoom map"));
                    // 0.82.19: on the preset card A already says Manage presets; no second prompt for it.
                    if (Screens.LoadoutStrip && !Screens.PresetCardFocused) items.Add(new KeyValuePair<string, string>("View", "Manage presets"));
                    int bi = items.FindIndex(x => x.Key == "B");   // B last, as on the concept
                    if (bi >= 0) { var b = items[bi]; items.RemoveAt(bi); items.Add(b); }
                    ImguiKit.HintBar(items, Screens.FooterLeft, 48f);
                    return;
                }
                if (hasTabs) items.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
                if (!paused && primaryLabel != null) items.Add(new KeyValuePair<string, string>("Start", primaryLabel));
                if (paused && !options) items.Add(new KeyValuePair<string, string>("View", "Settings"));
                items.Add(new KeyValuePair<string, string>("RS", "Scroll"));
            }
            ImguiKit.HintBar(items);
        }
    }

    // UX-04 D2: an item that draws its own focus look (deploy map markers: white ring); MenuNav draws no ring on it.
    public class NoNavRing : MonoBehaviour { }
    // Deploy screen items: MenuNav draws their focus outline white (Nick 13 Dec).
    public class WhiteNavRing : MonoBehaviour { }

    internal static class TransformExt
    {
        public static Transform FirstOrDefaultNamed(this Transform[] list, string name)
        {
            foreach (var t in list) if (t.name == name && t.gameObject.activeInHierarchy) return t;
            return null;
        }
    }
}
