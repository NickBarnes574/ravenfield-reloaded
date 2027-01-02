// Tactical map (v0.58, approved wireframes Tactical 1-12). Replaces the stock strategy map with a Kit screen
// around the game's own minimap (the same image, blips and coordinates the deploy screen shows):
//   left  = Spec Ops objectives or your squad (RB switches when both exist), details below,
//   right = the map with flags, objectives, you, your squad, the squad order, a focus ring and the map cursor.
// Two contexts, picked by the input you touch: LS / D-pad = the list, RS = the map cursor. Hold LB = the order
// wheel (same convention as the gameplay squad wheel: hold, flick RS, release LB). A on the map = Move here.
// Nick, 27 Dec 05:32 UTC: "the wheel for quick orders, the PDA for planning, the map only for looking". The map takes orders
// only where the PDA can't (other modes, no radio operator, sitting in a vehicle, out of the beacon's reach): takesOrders.
// Orders are the game's own (FpsActorController.SquadOrderGoto/Attack/Defend/EnterVehicle/Regroup) and are
// recorded once in SquadOrders. The game stays authoritative; nothing hidden by the stock map is shown.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Tactical
    {
        static ConfigEntry<bool> enabled, snapping;
        static ConfigEntry<float> cursorSpeed, deadzone, snapDistance;
        internal static bool Internal;      // our own StrategyUi.Show/Hide calls pass the patches

        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Controls", "TacticalMap", true, "Replace the game's squad (strategy) map with the Reloaded tactical map: objectives, squad, a map cursor and an order wheel.");
            cursorSpeed = c.Bind("Controls", "TacticalCursorSpeed", 0.6f, new ConfigDescription("Tactical map: how fast the right stick moves the map cursor (map widths per second at full tilt).", new AcceptableValueRange<float>(0.2f, 1.5f)));
            deadzone = c.Bind("Controls", "TacticalCursorDeadzone", 0.18f, new ConfigDescription("Tactical map: right stick deadzone for the cursor, so stick drift doesn't move it.", new AcceptableValueRange<float>(0.05f, 0.4f)));
            snapping = c.Bind("Controls", "TacticalSnapping", true, "Tactical map: the cursor snaps to flags, objectives and vehicles near it.");
            snapDistance = c.Bind("Controls", "TacticalSnapDistance", 40f, new ConfigDescription("Tactical map: how close (pixels at 1080p) the cursor must come before it snaps.", new AcceptableValueRange<float>(16f, 90f)));
        }

        public static bool Enabled => enabled == null || enabled.Value;
        public static float CursorSpeed => cursorSpeed != null ? cursorSpeed.Value : 0.6f;
        public static float Deadzone => deadzone != null ? deadzone.Value : 0.18f;
        public static bool Snapping => snapping == null || snapping.Value;
        public static float SnapDistance => snapDistance != null ? snapDistance.Value : 40f;

        public static bool CanOpen()
        {
            var a = LocalPlayer.actor;
            return Enabled && a != null && !a.dead && StrategyUi.instance != null && MinimapUi.instance != null && MinimapUi.instance.minimap != null
                && LocalPlayer.controller != null && !GameManager.gameOver && !(IngameMenuUi.instance != null && IngameMenuUi.IsOpen());
        }

        public static void Open()
        {
            if (TacticalScreen.Instance.IsOpen) return;
            TakeCursor();
            TacticalScreen.Instance.Open();
        }

        // Our windows in a match (this map, VehiclesScreen, RolesScreen) need a free cursor and no aiming. The game gives that while its
        // strategy screen is open, so that one is opened with its own picture hidden.
        static CanvasGroup stock;
        internal static void TakeCursor()
        {
            Internal = true;
            try { StrategyUi.Show(); } finally { Internal = false; }
            // The private canvas may sit on another object than the StrategyUi component; the group must cover it.
            var cv = AccessTools.Field(typeof(StrategyUi), "canvas").GetValue(StrategyUi.instance) as Canvas;
            var go = cv != null ? cv.gameObject : StrategyUi.instance.gameObject;
            stock = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
            stock.alpha = 0f; stock.blocksRaycasts = false; stock.interactable = false;
        }
        internal static void GiveCursorBack()
        {
            if (stock != null) { stock.alpha = 1f; stock.blocksRaycasts = true; stock.interactable = true; }
            Internal = true;
            try { if (StrategyUi.instance != null && StrategyUi.IsOpen()) StrategyUi.Hide(); } finally { Internal = false; }
        }

        // View button / M (Plugin.UpdateView). Goes through StrategyUi.Show like the game's own squad map key.
        internal static int OpenedFrame = -1;
        public static void Request()
        {
            if (TacticalScreen.Instance.IsOpen || !CanOpen() || (LoadoutUi.instance != null && LoadoutUi.IsOpen())) return;
            OpenedFrame = Time.frameCount;
            GameplayTrace.Note("tactical", "open");
            try { Open(); } catch (Exception e) { Plugin.Log.LogWarning("[Tactical] open: " + e); }
        }

        public static void DrawGui() { if (TacticalScreen.Instance.IsOpen) TacticalScreen.Instance.DrawGui(); }

        internal static string VehicleName(Vehicle v)
        {
            if (v == null) return "";
            var own = OwnVehicles.SpecOf(v); if (own != null) return own.Name;      // its object is called "Reloaded ..."
            string n = v.gameObject.name.Replace("(Clone)", "").Trim();
            return n.Length > 18 ? n.Substring(0, 18) : n;
        }

        internal static Color TeamColor(int team) => team == 0 ? Theme.TeamEagle : team == 1 ? Theme.TeamRaven : Theme.TeamNeutral;
    }

    // The game's squad map key (and anything else that opens StrategyUi) opens ours instead.
    [HarmonyPatch]
    internal static class TacticalPatches
    {
        [HarmonyPatch(typeof(StrategyUi), nameof(StrategyUi.Show))]
        [HarmonyPrefix]
        static bool Show()
        {
            if (Tactical.Internal || !Tactical.CanOpen()) return true;
            try { Tactical.Open(); return false; }
            catch (Exception e) { Plugin.Log.LogWarning("[Tactical] open: " + e); return true; }
        }

        [HarmonyPatch(typeof(StrategyUi), nameof(StrategyUi.Hide))]
        [HarmonyPostfix]
        static void Hide()
        {
            if (Tactical.Internal) return;
            if (TacticalScreen.Instance.IsOpen) TacticalScreen.Instance.Close();
            if (VehiclesScreen.Instance.IsOpen) VehiclesScreen.Instance.Close();
            if (RolesScreen.Instance.IsOpen) RolesScreen.Instance.Close();
        }
    }

    internal class TacticalScreen : KitScreen
    {
        public static readonly TacticalScreen Instance = new TacticalScreen();
        public override bool OwnsRightStick => true;

        // ---------- state (kept independent, wireframe note 7) ----------
        TacTab tab = TacTab.Squad;
        TacContext ctx = TacContext.List;
        bool specOps;
        bool takesOrders = true;          // decided when the map opens (Pda.TakesOrders)
        int listFocus;                    // remembered list highlight
        V2 cursor = new V2(0.5f, 0.5f);   // map units
        float zoom = 1f, cx = 0.5f, cy = 0.5f;
        int snapped = -1;
        float lbHeld = -1f;
        bool mouseWheel;
        readonly Wheel wheel = new Wheel { Outer = 190f, InnerRatio = 0.5f, ShowHints = false };   // board Tactical R3; 0.85.1.2 (Nick 14 Dec): was 105 px, labels unreadable

        // ---------- layout ----------
        const float ListW = 500f;          // wireframe 340 of 1280
        const float DetailH = 128f;        // v0.58.3: compact, right under the list (board Tactical R1)
        const float LegendH = 34f, MapPad = 12f;   // legend row above the frame; frame padding (12 px at 1080p)
        KitList list;
        Text caption, detailTitle, detailLine1, detailLine2;
        RectTransform frame, legendRow, leftCol;
        GameObject detailPanel, emptyPanel, coopPanel;
        RectTransform squadArea;
        readonly List<CoopRow> coopRows = new List<CoopRow>();
        class CoopRow { public GameObject Go; public Image Arrow, Edge, Bar; public Text Name, Sub, Hp; }
        RectTransform viewport, mapBox, marks;

        // ---------- data ----------
        class Member { public Actor A; public string Name, Weapon, State; public float Health; }
        readonly List<Member> members = new List<Member>();
        readonly List<ObjFact> objs = new List<ObjFact>();
        float readAt;

        protected override bool HasFooter => true;

        protected override void Build()
        {
            TitleText.text = "TACTICAL MAP";
            var left = Kit.Child("Left", Body);
            leftCol = (RectTransform)left.transform;
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0));
            // Co-op (Nick 11 Dec): CO-OP PLAYERS sits above the squad; the squad area moves down by its height.
            coopPanel = Kit.Child("Co-op Players", left.transform);
            Kit.Fill(coopPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -1), Vector2.zero);
            coopPanel.SetActive(false);
            var sqa = Kit.Child("Squad Area", left.transform);
            squadArea = (RectTransform)sqa.transform;
            Kit.Fill(sqa, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            caption = Kit.Label(sqa.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -32), Vector2.zero);
            list = new KitList(sqa.transform, "Rows", Tokens.Metrics.CardGap, CreateRow, BindRow);
            Kit.Fill(list.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(0, DetailH + Tokens.Space.M + HudFrameModel.Top(HousingKind.Frame)), new Vector2(0, -40));

            emptyPanel = Kit.Child("Empty", sqa.transform);
            Kit.Fill(emptyPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -190), new Vector2(0, -40));
            Kit.Img(emptyPanel, Theme.Surface, true); KitHousing.Round(emptyPanel);
            Kit.Label(emptyPanel.transform, "No squad yet", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(24, 0), new Vector2(-24, -20));
            var et = Kit.Label(emptyPanel.transform, "Aim at a friendly soldier, hold LB and pick Recruit. Squad orders unlock when someone joins.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(24, 20), new Vector2(-24, -60));
            et.horizontalOverflow = HorizontalWrapMode.Wrap;
            emptyPanel.SetActive(false);

            detailPanel = Kit.Child("Details", left.transform);
            Kit.Fill(detailPanel, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, DetailH));
            KitHousing.Round(detailPanel);
            float pad = Tokens.Metrics.CardPadding;
            detailTitle = Kit.Label(detailPanel.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -50), new Vector2(-pad, -12));
            detailTitle.horizontalOverflow = HorizontalWrapMode.Wrap; detailTitle.resizeTextForBestFit = true; detailTitle.resizeTextMinSize = TS.Secondary; detailTitle.resizeTextMaxSize = TS.ItemTitle;
            detailLine1 = Kit.Label(detailPanel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -86), new Vector2(-pad, -54));
            detailLine2 = Kit.Label(detailPanel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -118), new Vector2(-pad, -86));
            detailLine1.supportRichText = detailLine2.supportRichText = true;

            // Map frame (v0.58.3, board Tactical R1): sized to the square game minimap in Layout, uniform padding,
            // the clipped viewport inside it and the legend row right above it.
            var fr = Kit.Child("Map Frame", Body);
            frame = (RectTransform)fr.transform;
            frame.anchorMin = frame.anchorMax = new Vector2(0, 1); frame.pivot = new Vector2(0.5f, 1);
            Kit.Img(fr, Theme.Surface, true); KitHousing.Round(fr);
            var vp = Kit.Child("Map", frame);
            Kit.Fill(vp, Vector2.zero, Vector2.one, new Vector2(MapPad, MapPad), new Vector2(-MapPad, -MapPad));
            Kit.Img(vp, Theme.Background, false).raycastTarget = true;
            vp.AddComponent<RectMask2D>();
            viewport = (RectTransform)vp.transform;
            var box = Kit.Child("Minimap Box", viewport);
            mapBox = (RectTransform)box.transform;
            mapBox.anchorMin = mapBox.anchorMax = mapBox.pivot = new Vector2(0.5f, 0.5f);
            var mk = Kit.Child("Marks", viewport);
            marks = (RectTransform)mk.transform;
            marks.anchorMin = marks.anchorMax = marks.pivot = new Vector2(0.5f, 0.5f); marks.sizeDelta = Vector2.zero;
            BuildMarks();
            var lr = Kit.Child("Legend", frame);
            legendRow = (RectTransform)lr.transform;
            legendRow.anchorMin = legendRow.anchorMax = new Vector2(0, 1); legendRow.pivot = new Vector2(0, 0);
            legendRow.anchoredPosition = new Vector2(4, 8); legendRow.sizeDelta = new Vector2(900, 22);
            var lhl = lr.AddComponent<HorizontalLayoutGroup>();
            lhl.spacing = Tokens.Space.M; lhl.childAlignment = TextAnchor.MiddleLeft;
            lhl.childControlWidth = lhl.childControlHeight = true; lhl.childForceExpandWidth = lhl.childForceExpandHeight = false;
        }

        // ---------- open / close ----------
        Transform savedParent; Vector2 sAMin, sAMax, sOMin, sOMax, sPivot; Vector3 sScale;
        readonly Dictionary<Image, Color> hiddenButtons = new Dictionary<Image, Color>();

        public override void OnShown()
        {
            specOps = Objectives.Active;
            takesOrders = !Pda.TakesOrders;
            if (Plugin.Instance.GameMapOpen) Plugin.Instance.ToggleGameMap();   // one map at a time
            tab = specOps ? TacTab.Objectives : TacTab.Squad;
            ctx = TacContext.List; snapped = -1; lbHeld = -1f; wheel.Close(); mouseWheel = false;
            zoom = 1f; cx = cy = 0.5f;
            cursor = Norm(LocalPlayer.actor.Position());
            SubText.text = Screens.PauseInfo();
            BuildTabs();

            // Borrow the minimap image (with its blips and flag buttons) into our viewport.
            var map = MinimapUi.instance.minimap.rectTransform;
            savedParent = map.parent; sAMin = map.anchorMin; sAMax = map.anchorMax; sOMin = map.offsetMin; sOMax = map.offsetMax; sPivot = map.pivot; sScale = map.localScale;
            map.SetParent(mapBox, false);
            map.anchorMin = Vector2.zero; map.anchorMax = Vector2.one; map.pivot = new Vector2(0.5f, 0.5f); map.offsetMin = map.offsetMax = Vector2.zero; map.localScale = Vector3.one;
            hiddenButtons.Clear();
            foreach (var kv in MinimapUi.instance.minimapSpawnPointButton)
                if (kv.Value != null && kv.Value.image != null) { hiddenButtons[kv.Value.image] = kv.Value.image.color; kv.Value.image.color = Theme.Clear; kv.Value.image.raycastTarget = false; }

            Read(true);
            int t = specOps ? objs.FindIndex(o => o.Key == Objectives.Tracker.TrackedKey) : 0;
            listFocus = Math.Max(0, t);
            list.Focus(listFocus);
            MenuNav.Dimmed = false;
        }

        public override void OnHidden()
        {
            wheel.Close();
            MenuNav.Dimmed = false;
            try
            {
                foreach (var kv in hiddenButtons) if (kv.Key != null) { kv.Key.color = kv.Value; kv.Key.raycastTarget = true; }
                hiddenButtons.Clear();
                var mm = MinimapUi.instance;
                if (mm != null && mm.minimap != null)
                {
                    var map = mm.minimap.rectTransform;
                    map.SetParent(savedParent != null ? savedParent : mm.strategyParent, false);
                    map.anchorMin = sAMin; map.anchorMax = sAMax; map.pivot = sPivot; map.offsetMin = sOMin; map.offsetMax = sOMax; map.localScale = sScale;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Tactical] restore: " + e.Message); }
            Tactical.GiveCursorBack();
        }

        void BuildTabs()
        {
            Kit.Clear(TabRow);
            if (!specOps) return;
            Kit.Tab(TabRow, "OBJECTIVES", tab == TacTab.Objectives, () => SetTab(TacTab.Objectives));
            Kit.Tab(TabRow, "SQUAD", tab == TacTab.Squad, () => SetTab(TacTab.Squad));
            Kit.Glyph(TabRow, "RB");
        }

        // UX-05a gameplay tour: map cursor context, the order wheel (closed by the tour, never confirmed), objectives tab.
        internal void TourState(string s)
        {
            if (!IsOpen) { Plugin.Log.LogWarning("[GameplayTour] tactical map not open for " + s); return; }
            if (s == "map") { if (wheel.IsOpen) wheel.Close(); ctx = TacContext.Map; }
            else if (s == "wheel" && takesOrders) { ctx = TacContext.Map; OpenWheel(false); }
            else if (s == "objectives") { if (wheel.IsOpen) { wheel.Close(); ctx = TacContext.List; } if (specOps) SetTab(TacTab.Objectives); }
        }

        void SetTab(TacTab t)
        {
            if (tab == t) return;
            tab = t; BuildTabs(); listFocus = 0;
            Read(true);
            if (ctx == TacContext.List) list.Focus(0);
        }

        public override bool OnTab(int dir)
        {
            // RB cycles the two tabs (Nick 2026-12-08); LB is the order wheel (read in Tick).
            if (dir > 0 && specOps && ctx != TacContext.Wheel) SetTab(tab == TacTab.Objectives ? TacTab.Squad : TacTab.Objectives);
            return true;
        }

        public override bool OnBack()
        {
            if (wheel.IsOpen) { wheel.Close(); ctx = TacContext.Map; return true; }
            Close(); return true;
        }

        // MenuNav runs after Tick: keep A (Move here, already handled in Tick) away from the list row while the
        // map cursor is active, and route everything to the wheel while it is open (B cancels it).
        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (ctx == TacContext.Wheel)
            {
                if (pad.Pressed(Btn.A) && !mouseWheel) { wheel.Press(); if (!wheel.IsOpen) { ctx = backCtx; lbHeld = -1f; } }
                else if (pad.Pressed(Btn.B) && !mouseWheel && !wheel.Back()) { wheel.Close(); ctx = backCtx; lbHeld = -1f; }
                return true;
            }
            // View again closes (Nick 2026-12-08); not on the frame the same press opened it.
            if (pad.Pressed(Btn.Back) && Time.frameCount > Tactical.OpenedFrame + 1) { pad.Consume(Btn.Back); GameplayTrace.Note("view", "tactical close (press consumed)"); Close(); return true; }
            return ctx == TacContext.Map && pad.Pressed(Btn.A);
        }

        public override bool OnDirection(Vector2 d)
        {
            if (ctx == TacContext.Wheel) return true;
            if (ctx == TacContext.Map)
            {
                ctx = TacContext.List; MenuNav.Dimmed = false; snapped = -1;
                list.Focus(Mathf.Clamp(listFocus, 0, Math.Max(0, list.Count - 1)));
                return true;   // this press only comes back to the list
            }
            return false;
        }

        // ---------- per frame ----------
        public override void Tick()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || GameManager.gameOver || MinimapUi.instance == null || MinimapUi.instance.minimap == null
                || MinimapUi.instance.minimap.rectTransform.parent != mapBox) { Close(); return; }
            float dt = Time.unscaledDeltaTime;
            if (Time.unscaledTime >= readAt) Read(false);

            int fi = list.IndexOf(MenuNav.CurrentFocus);
            if (fi >= 0 && ctx == TacContext.List) listFocus = fi;

            var pad = Plugin.Pad;
            if (pad != null && pad.Connected) PadInput(pad, dt);
            MouseInput(dt);
            Layout(dt);
            Place();
            UpdateDetails();
            MenuNav.Dimmed = ctx != TacContext.List;
        }

        bool prevLT, prevRT;
        void PadInput(Gamepad pad, float dt)
        {
            bool dpad = pad.Held(Btn.DUp) || pad.Held(Btn.DDown) || pad.Held(Btn.DLeft) || pad.Held(Btn.DRight);
            var next = TacticalModel.NextContext(ctx, pad.LeftStick.magnitude, dpad, pad.RightStick.magnitude);
            if (next == TacContext.Map && ctx == TacContext.List) { ctx = TacContext.Map; mouseWheel = false; }

            if (!takesOrders && (pad.Pressed(Btn.LB) || pad.Pressed(Btn.X) || pad.Pressed(Btn.Y) || ctx == TacContext.Map && pad.Pressed(Btn.A))) SayWhere();
            // Hold LB = order wheel (WheelHoldTime, like the gameplay squad wheel); release = order.
            if (pad.Pressed(Btn.LB) && CanCall && ctx != TacContext.Wheel) lbHeld = 0f;
            if (lbHeld >= 0f)
            {
                if (pad.Held(Btn.LB))
                {
                    lbHeld += dt;
                    if (!wheel.IsOpen && lbHeld >= Plugin.Instance.WheelHold) OpenWheel(false);
                }
                else
                {
                    lbHeld = -1f;
                    if (wheel.IsOpen && !mouseWheel) { wheel.Confirm(); if (!wheel.IsOpen) ctx = backCtx; }   // still open = a sub-wheel
                }
            }
            if (wheel.IsOpen && !mouseWheel) { if (wheel.UpdateSelection(pad.RightStick)) Pad(0.15f, 0.05f, 25); return; }

            if (ctx == TacContext.Map)
            {
                cursor = TacticalModel.MoveCursor(cursor, pad.RightStick.x, pad.RightStick.y, dt, Tactical.CursorSpeed, Tactical.Deadzone, zoom);
                if (takesOrders && pad.Pressed(Btn.A)) MoveHere();
            }
            if (takesOrders && pad.Pressed(Btn.Y)) FollowMe();
            if (takesOrders && pad.Pressed(Btn.X)) HoldFire();
            if (pad.Pressed(Btn.RStick)) CentreOnPlayer();
            bool lt = pad.LTHeld, rt = pad.RTHeld;
            if (rt && !prevRT) Zoom(1);
            if (lt && !prevLT) Zoom(-1);
            prevLT = lt; prevRT = rt;
        }

        static void Pad(float lo, float hi, uint ms) => Plugin.Rumble(lo, hi, ms);

        Vector3 lastMouse;
        void MouseInput(float dt)
        {
            var mp = Input.mousePosition;
            bool moved = (mp - lastMouse).sqrMagnitude > 4f;
            lastMouse = mp;
            bool over = RectTransformUtility.RectangleContainsScreenPoint(viewport, mp, null);
            if (wheel.IsOpen && mouseWheel)
            {
                var c = WheelScreenCentre();
                var d = new Vector2(mp.x - c.x, mp.y - c.y) / (wheel.Outer * Screen.height / 1080f);
                wheel.UpdateSelection(d.magnitude > 0.35f ? d.normalized : Vector2.zero);
                if (Input.GetMouseButtonDown(0)) { if (!wheel.Enter()) { wheel.Confirm(); ctx = backCtx; mouseWheel = false; } }
                else if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape)) { if (!wheel.Back()) { wheel.Close(); ctx = backCtx; mouseWheel = false; } }
                return;
            }
            if (!over) { if (moved && ctx == TacContext.Map) { ctx = TacContext.List; snapped = -1; } return; }
            if (moved) { ctx = TacContext.Map; cursor = ScreenToMap(mp); }
            float scroll = Input.mouseScrollDelta.y;
            if (scroll != 0f) Zoom(scroll > 0f ? 1 : -1);
            if (!takesOrders) { if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) SayWhere(); }
            else if (Input.GetMouseButtonDown(0)) { ctx = TacContext.Map; cursor = ScreenToMap(mp); MoveHere(); }
            else if (Input.GetMouseButtonDown(1) && CanCall) { ctx = TacContext.Map; cursor = ScreenToMap(mp); OpenWheel(true); }
        }

        // ---------- view ----------
        float Side => Mathf.Min(viewport.rect.width, viewport.rect.height);
        float HalfX => viewport.rect.width * 0.5f / (Side * zoom);
        float HalfY => viewport.rect.height * 0.5f / (Side * zoom);

        void Zoom(int dir)
        {
            float z1 = SpawnModel.ZoomStep(zoom, dir);
            if (z1 == zoom) return;
            V2 anchor = ctx == TacContext.Map ? cursor : FocusPoint(out _);
            cx = TacticalModel.ZoomAround(cx, anchor.X, zoom, z1);
            cy = TacticalModel.ZoomAround(cy, anchor.Y, zoom, z1);
            zoom = z1;
        }

        void CentreOnPlayer()
        {
            var p = Norm(LocalPlayer.actor.Position());
            cx = p.X; cy = p.Y;
            if (ctx == TacContext.Map) cursor = p;
        }

        void Layout(float dt)
        {
            // Frame = the square map + MapPad on every side, as big as the area right of the list allows (under
            // the legend row), centred there like the deploy map (board Tactical R1).
            var body = Body.rect;
            float areaX = ListW + Tokens.Metrics.ColumnGap, areaW = body.width - areaX, areaH = body.height - LegendH;
            float fs = Mathf.Max(200f, Mathf.Min(areaW, areaH));
            frame.sizeDelta = new Vector2(fs, fs);
            frame.anchoredPosition = new Vector2(areaX + areaW / 2f, -LegendH);
            // Left column: the list only as tall as its rows (scrolls past that), the details right below it.
            float coopH = -squadArea.offsetMax.y;   // CO-OP PLAYERS above (0 in solo)
            float leftH = leftCol.rect.height - coopH, rowH = 72f + Tokens.Metrics.CardGap;
            int rows = tab == TacTab.Objectives ? objs.Count : members.Count;
            float listH = Mathf.Max(0f, Mathf.Min(rows * rowH, leftH - 40f - DetailH - Tokens.Space.M));
            var lrt = list.Rect;
            lrt.anchorMin = new Vector2(0, 1); lrt.anchorMax = new Vector2(1, 1);
            lrt.offsetMin = new Vector2(0, -40f - listH); lrt.offsetMax = new Vector2(0, -40f);
            var drt = (RectTransform)detailPanel.transform;
            drt.anchorMin = new Vector2(0, 1); drt.anchorMax = new Vector2(1, 1);
            float dTop = -coopH - 40f - listH - (rows > 0 ? Tokens.Space.M : 0f);
            drt.offsetMin = new Vector2(0, dTop - DetailH); drt.offsetMax = new Vector2(0, dTop);
            bool showDetail = !(tab == TacTab.Squad && members.Count == 0);
            if (detailPanel.activeSelf != showDetail) detailPanel.SetActive(showDetail);

            float side = Side * zoom;
            if (ctx == TacContext.Map)
            {
                cx = TacticalModel.EdgePan(cx, cursor.X, HalfX, 0.12f / zoom, 0.8f / zoom, dt);
                cy = TacticalModel.EdgePan(cy, cursor.Y, HalfY, 0.12f / zoom, 0.8f / zoom, dt);
            }
            else if (ctx == TacContext.List)
            {
                bool has; var f = FocusPoint(out has);
                if (has) { cx = TacticalModel.BringIntoView(cx, f.X, HalfX, 0.08f / zoom); cy = TacticalModel.BringIntoView(cy, f.Y, HalfY, 0.08f / zoom); }
            }
            cx = TacticalModel.ClampCentre(cx, HalfX); cy = TacticalModel.ClampCentre(cy, HalfY);
            mapBox.sizeDelta = new Vector2(side, side);
            mapBox.anchoredPosition = new Vector2((0.5f - cx) * side, (0.5f - cy) * side);
        }

        // Map units -> position in the viewport (centred), and back.
        Vector2 ToView(V2 p) { float s = Side * zoom; return new Vector2((p.X - cx) * s, (p.Y - cy) * s); }
        V2 ScreenToMap(Vector3 screen)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screen, null, out local);
            var c = viewport.rect.center;
            float s = Side * zoom;
            return new V2(Mathf.Clamp01(cx + (local.x - c.x) / s), Mathf.Clamp01(cy + (local.y - c.y) / s));
        }

        static V2 Norm(Vector3 world) { var v = MinimapCamera.WorldToNormalizedPosition(world); return new V2(v.x, v.y); }

        static bool WorldAt(V2 p, out Vector3 world)
        {
            world = Vector3.zero;
            var cam = MinimapCamera.instance != null ? MinimapCamera.instance.camera : null;
            if (cam == null) return false;
            RaycastHit hit;
            if (!Physics.Raycast(cam.ViewportPointToRay(new Vector3(p.X, p.Y, 0f)), out hit, 9999999f, 1)) return false;
            world = hit.point;
            return true;
        }

        // ---------- data ----------
        bool HasSquad
        {
            get { var sq = LocalPlayer.controller != null ? LocalPlayer.controller.playerSquad : null; return sq != null && sq.members.Count > 1; }
        }

        // ---------- CO-OP PLAYERS (Nick 11 Dec): humans only, you first; never in solo ----------
        const float CoopRowH = 60f, CoopHead = 36f;
        void ReadCoop()
        {
            var me = LocalPlayer.actor;
            var people = new List<Actor>();
            if (CoopBridge.Active && me != null)
            {
                people.Add(me);
                foreach (var a in CoopBridge.HumanActors) if (a != null && a != me) people.Add(a);
            }
            bool on = people.Count > 0;
            if (coopPanel.activeSelf != on) coopPanel.SetActive(on);
            float h = on ? CoopHead + people.Count * (CoopRowH + Tokens.Metrics.CardGap) + Tokens.Space.M : 0f;
            ((RectTransform)coopPanel.transform).offsetMin = new Vector2(0, -h);
            squadArea.offsetMax = new Vector2(0, -h);
            if (!on) return;
            if (coopRows.Count == 0)
                Kit.Label(coopPanel.transform, "CO-OP PLAYERS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -32), Vector2.zero);
            for (int i = 0; i < people.Count; i++)
            {
                if (coopRows.Count <= i) coopRows.Add(CoopRowAt(i));
                var r = coopRows[i]; var a = people[i];
                if (!r.Go.activeSelf) r.Go.SetActive(true);
                bool you = a == me;
                r.Name.text = MapMarkerModel.Label(you ? (string.IsNullOrEmpty(CoopBridge.LocalName) ? a.name : CoopBridge.LocalName) : a.name);
                string status = a.dead ? "Dead" : a.IsSeated() && a.seat != null ? "In " + Tactical.VehicleName(a.seat.vehicle) : "On foot";
                r.Sub.text = (you ? "YOU" : "TEAMMATE") + "  ·  " + status;
                float max = a.maxHealth > 0f ? a.maxHealth : 100f;
                float hp = a.dead ? 0f : Mathf.Clamp(a.health, 0f, max);
                r.Hp.text = Mathf.CeilToInt(hp).ToString();
                ((RectTransform)r.Bar.transform).anchorMax = new Vector2(hp / max, 1f);
                r.Bar.color = hp / max < 0.3f ? Theme.Danger : Theme.TextPrimary;
                r.Arrow.color = you ? Theme.TextPrimary : Tactical.TeamColor(a.team);
                r.Edge.color = you ? Theme.Alpha(Theme.Background, 0.8f) : Theme.TextPrimary;
                r.Go.GetComponent<CanvasGroup>().alpha = a.dead ? 0.5f : 1f;
            }
            for (int i = people.Count; i < coopRows.Count; i++) if (coopRows[i].Go.activeSelf) coopRows[i].Go.SetActive(false);
        }

        CoopRow CoopRowAt(int i)
        {
            var r = new CoopRow();
            r.Go = Kit.Child("Player " + i, coopPanel.transform);
            float top = -CoopHead - i * (CoopRowH + Tokens.Metrics.CardGap);
            Kit.Fill(r.Go, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, top - CoopRowH), new Vector2(0, top));
            Kit.Img(r.Go, Theme.Surface, true);   // information, not a button
            r.Go.AddComponent<CanvasGroup>();
            var ic = Kit.Child("Icon", r.Go.transform);
            Kit.Fill(ic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, -15), new Vector2(46, 15));
            r.Edge = ic.AddComponent<Image>(); r.Edge.sprite = MapMarkers.ArrowEdgeSprite; r.Edge.raycastTarget = false;
            var f = Kit.Child("Fill", ic.transform); Kit.Fill(f, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            r.Arrow = f.AddComponent<Image>(); r.Arrow.sprite = MapMarkers.ArrowSprite; r.Arrow.raycastTarget = false;
            r.Name = Kit.Label(r.Go.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(60, 0), new Vector2(-110, -6));
            r.Sub = Kit.Label(r.Go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(60, 4), new Vector2(-110, -2));
            r.Hp = Kit.Label(r.Go.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerRight, new Vector2(1, 0.5f), new Vector2(1, 1), new Vector2(-96, 0), new Vector2(-16, -6));
            var track = Kit.Child("Track", r.Go.transform);
            Kit.Fill(track, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-96, -12), new Vector2(-16, -8));
            Kit.Img(track, Theme.Thumbnail, false);
            var bar = Kit.Child("Bar", track.transform);
            Kit.Fill(bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            r.Bar = Kit.Img(bar, Theme.TextPrimary, false);
            return r;
        }

        void Read(bool rebuild)
        {
            readAt = Time.unscaledTime + 0.25f;
            try { ReadCoop(); } catch (Exception e) { Plugin.Log.LogWarning("[Tactical] co-op players: " + e.Message); }
            int before = tab == TacTab.Objectives ? objs.Count : members.Count;
            objs.Clear();
            if (specOps) objs.AddRange(Objectives.Tracker.Items);
            members.Clear();
            var sq = LocalPlayer.controller.playerSquad;
            int st = SquadOrders.GameState();
            if (sq != null)
                foreach (var m in sq.members)
                {
                    if (m == null || m.actor == null || m.actor == LocalPlayer.actor) continue;
                    var ma = m.actor;
                    var ai = m as AiActorController;
                    var s = TacticalModel.StateOf(ma.dead, ma.IsSeated(), ai != null && ai.target != null, st);
                    members.Add(new Member
                    {
                        A = ma, Name = ma.name, State = TacticalModel.StateText(s),
                        Weapon = ma.activeWeapon != null ? (string.IsNullOrEmpty(ma.activeWeapon.displayName) ? ma.activeWeapon.gameObject.name.Replace("(Clone)", "").Trim() : ma.activeWeapon.displayName) : "",
                        Health = ma.maxHealth > 0f ? Mathf.Clamp01(ma.health / ma.maxHealth) : 0f,
                    });
                }
            int n = tab == TacTab.Objectives ? objs.Count : members.Count;
            bool empty = tab == TacTab.Squad && members.Count == 0;
            if (emptyPanel.activeSelf != empty) emptyPanel.SetActive(empty);
            if (rebuild || n != before) list.SetCount(n); else list.Refresh();
            caption.text = tab == TacTab.Objectives ? "MISSION OBJECTIVES  ·  " + ObjectiveModel.ProgressText(Objectives.Tracker.Done, objs.Count) : TacticalModel.SquadCaption(members.Count);
        }

        GameObject CreateRow(RectTransform parent) { return MakeRow(parent, 24f, go => { int i = list.IndexOf(go); if (i >= 0) Activate(i); }); }

        // Icon, name, a line below, a word and a bar on the right. Also the rows of the Vehicles window (VehiclesScreen).
        internal static GameObject MakeRow(RectTransform parent, float iconSize, Action<GameObject> click)
        {
            var go = Kit.Child("RF Tactical Row", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 72;
            var b = Kit.MakeCard(go, Theme.Interactive);
            var ic = Kit.Child("Icon", go.transform);
            Kit.Fill(ic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(30 - iconSize / 2f, -iconSize / 2f), new Vector2(30 + iconSize / 2f, iconSize / 2f));
            ic.AddComponent<Image>().raycastTarget = false;
            var name = Kit.Label(go.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(56, 0), new Vector2(-110, -6));
            name.name = "Name"; name.horizontalOverflow = HorizontalWrapMode.Wrap; name.resizeTextForBestFit = true; name.resizeTextMinSize = TS.Secondary; name.resizeTextMaxSize = TS.Body;
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(56, 4), new Vector2(-110, -2)).name = "Sub";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0.45f), new Vector2(1, 1), new Vector2(-150, 0), new Vector2(-16, -6)).name = "Right";
            var bar = Kit.Child("Bar", go.transform);
            Kit.Fill(bar, new Vector2(1, 0), new Vector2(1, 0.45f), new Vector2(-110, 14), new Vector2(-16, -12));
            Kit.Img(bar, Theme.Thumbnail, true);
            var fill = Kit.Child("Fill", bar.transform);
            Kit.Fill(fill, Vector2.zero, new Vector2(1, 1), Vector2.zero, Vector2.zero);
            Kit.Img(fill, Theme.TextPrimary, true);
            b.onClick.AddListener(() => click(go));
            return go;
        }

        internal static void FillRow(GameObject go, string icon, string name, bool usable, string sub, string right, float health)
        {
            var img = go.transform.Find("Icon").GetComponent<Image>();
            img.sprite = Icons.Get(icon); img.enabled = img.sprite != null; img.preserveAspect = true; img.color = usable ? Theme.TextPrimary : Theme.TextDisabled;
            var n = go.transform.Find("Name").GetComponent<Text>(); n.text = name; n.color = usable ? Theme.TextPrimary : Theme.TextDisabled;
            var s = go.transform.Find("Sub").GetComponent<Text>(); s.text = sub; s.color = Theme.TextSecondary;
            go.transform.Find("Right").GetComponent<Text>().text = right;
            FillBar(go.transform.Find("Bar"), health);
        }
        static void FillBar(Transform bar, float health)
        {
            var fill = (RectTransform)bar.Find("Fill");
            fill.anchorMax = new Vector2(health, 1);
            fill.GetComponent<Image>().color = health < 0.3f ? Theme.Danger : Theme.TextPrimary;
        }

        void BindRow(GameObject go, int i)
        {
            var icon = go.transform.Find("Icon").GetComponent<Image>();
            var name = go.transform.Find("Name").GetComponent<Text>();
            var sub = go.transform.Find("Sub").GetComponent<Text>();
            var right = go.transform.Find("Right").GetComponent<Text>();
            var bar = go.transform.Find("Bar").gameObject;
            if (tab == TacTab.Objectives)
            {
                if (i >= objs.Count) return;
                var o = objs[i];
                var s = Objectives.Tracker.StateOf(o);
                icon.enabled = true; Objectives.SetIcon(icon, s);
                bool open = s == ObjState.Pending || s == ObjState.Tracked;
                name.text = o.Text; name.color = open ? Theme.TextPrimary : Theme.TextSecondary;
                sub.text = ObjectiveModel.StateWord(s); sub.color = Objectives.StateColor(s);
                sub.fontStyle = s == ObjState.Pending ? FontStyle.Normal : FontStyle.Bold;
                right.text = open ? ObjectiveModel.DistanceText(o.Distance) : "";
                bar.SetActive(false);
            }
            else
            {
                if (i >= members.Count) return;
                var m = members[i];
                icon.enabled = false;
                name.text = m.Name; name.color = Theme.TextPrimary;
                sub.text = m.Weapon; sub.color = Theme.TextSecondary; sub.fontStyle = FontStyle.Normal;
                right.text = m.State;
                bar.SetActive(true);
                FillBar(bar.transform, m.Health);
            }
        }

        // A on a row: track the objective (Spec Ops) or show the member on the map.
        void Activate(int i)
        {
            ctx = TacContext.List; listFocus = i;
            if (tab == TacTab.Objectives)
            {
                if (i >= objs.Count) return;
                var o = objs[i];
                if (!Objectives.Toggle(o.Key)) Toast.Show(o.Completed ? "Already complete" : o.Failed ? "Failed objectives can't be tracked" : "Can't track that");
                list.Refresh();
            }
            else if (i < members.Count && members[i].A != null)
            {
                var p = Norm(members[i].A.Position());
                cx = p.X; cy = p.Y;
            }
        }

        // The highlighted list entry's map position.
        V2 FocusPoint(out bool has)
        {
            has = false;
            int i = listFocus;
            if (tab == TacTab.Objectives && i >= 0 && i < objs.Count)
            {
                Vector3 w;
                if (Objectives.TargetOf(objs[i].Key, out w)) { has = true; return Norm(w); }
            }
            else if (tab == TacTab.Squad && i >= 0 && i < members.Count && members[i].A != null) { has = true; return Norm(members[i].A.Position()); }
            return new V2(cx, cy);
        }

        void UpdateDetails()
        {
            if (tab == TacTab.Objectives)
            {
                if (listFocus >= 0 && listFocus < objs.Count)
                {
                    var o = objs[listFocus];
                    var s = Objectives.Tracker.StateOf(o);
                    detailTitle.text = o.Text;
                    string d = ObjectiveModel.DistanceText(o.Distance);
                    bool open = s == ObjState.Pending || s == ObjState.Tracked;
                    string word = s == ObjState.Pending ? ObjectiveModel.StateWord(s) : Theme.Rich(s == ObjState.Tracked ? Tokens.Colors.Accent : s == ObjState.Complete ? Tokens.Colors.Success : Tokens.Colors.Danger) + ObjectiveModel.StateWord(s) + "</color>";
                    detailLine1.text = word + (d.Length > 0 && open ? "  ·  " + Theme.Rich(Tokens.Colors.TextPrimary) + d + "</color>" : "");
                    // Progress only where the game's own text carries a count ("Destroy Ammo Crates 1/3").
                    var pm = System.Text.RegularExpressions.Regex.Match(o.Text ?? "", @"(\d+)\s*/\s*(\d+)");
                    detailLine2.text = pm.Success ? "Progress  " + Theme.Rich(Tokens.Colors.TextPrimary) + pm.Groups[1].Value + " of " + pm.Groups[2].Value + "</color>" : "";
                }
                else { detailTitle.text = ""; detailLine1.text = ""; detailLine2.text = ""; }
                return;
            }
            int st = SquadOrders.GameState();
            if (!HasSquad) { detailTitle.text = "No squad"; detailLine1.text = ""; detailLine2.text = ""; return; }
            string title = TacticalModel.OrderTitle(SquadOrders.Kind, SquadOrders.Name, st);
            if (TacticalModel.ShowOrderLine(SquadOrders.Kind, st))
                title += "  ·  " + ObjectiveModel.DistanceText(Vector3.Distance(LocalPlayer.actor.Position(), SquadOrders.Where()));
            detailTitle.text = title;
            var sq = LocalPlayer.controller.playerSquad;
            bool hold = sq != null && sq.engagementRule == Squad.EngagementRule.HoldFire;
            detailLine1.text = "Rules of engagement  " + Theme.Rich(Tokens.Colors.TextPrimary) + (hold ? "Hold fire" : "Fire at will") + "</color>";
            var v = sq != null ? SquadVehicles.Theirs : null;     // the game leaves Squad.squadVehicle empty for your squad
            detailLine2.text = "Squad vehicle  " + Theme.Rich(Tokens.Colors.TextPrimary) + (v != null ? Tactical.VehicleName(v) : "none") + "</color>";
        }

        // ---------- orders ----------
        struct Target { public TacTargetKind Kind; public V2 At; public string Name; public CapturePoint Flag; public Vehicle Vehicle; public int ObjKey; }
        readonly List<Target> targets = new List<Target>();
        readonly List<V2> targetPx = new List<V2>();
        TacContext backCtx = TacContext.Map;

        void CollectTargets()
        {
            targets.Clear();
            var me = LocalPlayer.actor;
            var am = ActorManager.instance;
            if (am != null && am.spawnPoints != null)
                foreach (var sp in am.spawnPoints)
                {
                    var c = sp as CapturePoint;
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    targets.Add(new Target { Kind = c.owner == me.team ? TacTargetKind.OwnFlag : TacTargetKind.EnemyFlag, At = Norm(c.transform.position), Name = SquadOrders.FlagName(c), Flag = c, ObjKey = -1 });
                }
            if (specOps)
                foreach (var o in objs)
                {
                    var s = Objectives.Tracker.StateOf(o);
                    Vector3 w;
                    if ((s == ObjState.Pending || s == ObjState.Tracked) && Objectives.TargetOf(o.Key, out w))
                        targets.Add(new Target { Kind = TacTargetKind.Objective, At = Norm(w), Name = o.Text, ObjKey = o.Key });
                }
            if (am != null && am.vehicles != null)
                foreach (var v in am.vehicles)
                    if (Boardable(v, me)) targets.Add(new Target { Kind = TacTargetKind.Vehicle, At = Norm(v.transform.position), Name = Tactical.VehicleName(v), Vehicle = v, ObjKey = -1 });
        }

        // Vehicles the squad can be sent into and the stock map shows: ours, or empty ones at our spawns.
        static bool Boardable(Vehicle v, Actor me)
        {
            if (v == null || v.dead || v.isTurret) return false;
            if (me.IsSeated() && me.seat.vehicle == v) return false;
            bool ours = v.ownerTeam == me.team;
            bool emptyAtOurs = v.ownerTeam < 0 && (v.spawner == null || v.spawner.spawnPoint == null || v.spawner.spawnPoint.owner == me.team);
            if (!ours && !emptyAtOurs) return false;
            foreach (var s in v.seats) if (s != null && !s.IsOccupied()) return true;
            return false;
        }

        Target CurrentTarget()
        {
            if (ctx == TacContext.List)
            {
                if (tab == TacTab.Objectives && listFocus >= 0 && listFocus < objs.Count)
                {
                    Vector3 w;
                    if (Objectives.TargetOf(objs[listFocus].Key, out w)) return new Target { Kind = TacTargetKind.Objective, At = Norm(w), Name = objs[listFocus].Text, ObjKey = objs[listFocus].Key };
                }
                if (tab == TacTab.Squad && listFocus >= 0 && listFocus < members.Count && members[listFocus].A != null)
                    return new Target { Kind = TacTargetKind.Ground, At = Norm(members[listFocus].A.Position()), Name = "", ObjKey = -1 };
            }
            if (snapped >= 0 && snapped < targets.Count) return targets[snapped];
            return new Target { Kind = TacTargetKind.Ground, At = cursor, Name = "", ObjKey = -1 };
        }

        void OpenWheel(bool mouse)
        {
            var t = CurrentTarget();
            var items = new List<WheelItem>();
            foreach (var o in TacticalModel.OrdersFor(t.Kind))
            {
                var order = o; var tt = t;
                items.Add(new WheelItem(TacticalModel.OrderWord(o), () => Issue(order, tt), o == TacOrder.Board ? t.Name : "") { Name = TacticalModel.OrderLabel(o, t.Name), Icon = TacticalArt.Art(TacticalArt.OrderArt(o)) });
            }
            // SO-02b/c (Nick 16 Dec, D3): side objective rewards at the map point.
            Vector3 rw;
            bool rok = t.Kind == TacTargetKind.Objective && Objectives.TargetOf(t.ObjKey, out rw) || WorldAt(t.At, out rw);
            So02Rewards.AddItems(items, rok, rw, "map");
            So05Drones.AddItems(items, rok, rw);   // SO-05: launch a drone to the map point
            wheel.StyleIcons(200f);
            wheel.Open(TacticalModel.WheelTitle(t.Kind, t.Name), items, "LB");
            wheel.LeftStick = false;
            backCtx = ctx == TacContext.Wheel ? backCtx : ctx;
            ctx = TacContext.Wheel; mouseWheel = mouse;
            wheelAt = t.At;
        }

        V2 wheelAt;
        const float WheelPad = 12f;
        Vector2 WheelScreenCentre()
        {
            // Around the target, pushed inside the map viewport.
            var r = viewport.rect;
            var p = ToView(wheelAt);
            float rad = wheel.Outer * (viewport.lossyScale.x > 0 ? 1080f / Screen.height / viewport.lossyScale.x : 1f);
            // + the title plate under the ring (0.85.1.2), so neither leaves the map.
            float plate = 66f * rad / Mathf.Max(1f, wheel.Outer);
            var placed = TacticalModel.PlaceWheel(p.x - r.xMin, p.y - r.yMin, rad + WheelPad + plate, r.width, r.height);
            var world = viewport.TransformPoint(new Vector3(r.xMin + placed.X, r.yMin + placed.Y, 0f));
            return RectTransformUtility.WorldToScreenPoint(null, world);
        }

        public void DrawGui()
        {
            if (!wheel.IsOpen) return;
            var s = WheelScreenCentre();
            float k = 1080f / Screen.height;
            wheel.At = new Vector2(s.x * k, (Screen.height - s.y) * k);
            wheel.Draw();
        }

        void Issue(TacOrder o, Target t)
        {
            var ctrl = LocalPlayer.controller;
            if (ctrl == null || LocalPlayer.actor == null || LocalPlayer.actor.dead || !HasSquad) return;
            switch (o)
            {
                case TacOrder.Capture:
                    if (t.Flag == null || !t.Flag.gameObject.activeInHierarchy) { Toast.Show("That flag is gone"); return; }
                    ctrl.SquadOrderAttack(t.Flag); break;
                case TacOrder.Defend:
                    if (t.Flag == null || !t.Flag.gameObject.activeInHierarchy) { Toast.Show("That flag is gone"); return; }
                    if (t.Flag.owner != LocalPlayer.actor.team) { ctrl.SquadOrderAttack(t.Flag); break; }   // it changed hands meanwhile
                    ctrl.SquadOrderDefend(t.Flag); break;
                case TacOrder.Board:
                    if (!Boardable(t.Vehicle, LocalPlayer.actor)) { Toast.Show("That vehicle is no longer available"); return; }
                    ctrl.SquadOrderEnterVehicle(t.Vehicle); break;
                default:
                    Vector3 w;
                    bool ok = t.Kind == TacTargetKind.Objective && Objectives.TargetOf(t.ObjKey, out w) || WorldAt(t.At, out w);
                    if (!ok) { Toast.Show("Can't send the squad there"); return; }
                    ctrl.SquadOrderGoto(w); break;
            }
            Pad(0.15f, 0.3f, 60);
            Toast.Show("Squad: " + TacticalModel.OrderTitle(SquadOrders.Kind, SquadOrders.Name, 1));
        }

        bool CanCall { get { return takesOrders && (HasSquad || So02Rewards.Any || So05Drones.Any); } }

        static void SayWhere() { Toast.Show(TacticalModel.OrdersElsewhere(UiInput.UsingPad, Pda.Key.ToString(), SquadTactics.WheelKey.ToString()), 3f); }

        void MoveHere()
        {
            if (!HasSquad) return;
            var t = CurrentTarget();
            Issue(TacOrder.MoveHere, t);
        }

        void FollowMe()
        {
            if (!HasSquad) return;
            LocalPlayer.controller.SquadOrderRegroup();
            Toast.Show("Squad: Follow me");
        }

        void HoldFire()
        {
            var sq = LocalPlayer.controller.playerSquad;
            if (sq == null || !HasSquad) return;
            bool holding = sq.engagementRule == Squad.EngagementRule.HoldFire;
            sq.engagementRule = holding ? Squad.EngagementRule.FireAtWill : Squad.EngagementRule.HoldFire;
            Toast.Show(holding ? "Squad: Fire at will" : "Squad: Hold fire");
        }

        // ---------- prompts ----------
        // Footer per context (v0.58.3, boards Tactical R1-R3): only what the current input does. View and B both
        // close, shown once as B Close; zoom and center only in the map context.
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            bool squad = HasSquad && takesOrders;
            if (ctx == TacContext.Wheel)
            {
                p.Add(new KeyValuePair<string, string>("RS", "Pick"));
                p.Add(new KeyValuePair<string, string>("LB", "Release to order"));
                p.Add(new KeyValuePair<string, string>("B", "Cancel"));
                return;
            }
            if (ctx == TacContext.Map)
            {
                p.Add(new KeyValuePair<string, string>("RS", "Cursor"));
                if (squad) { p.Add(new KeyValuePair<string, string>("A", "Move here")); p.Add(new KeyValuePair<string, string>("LB", "Orders")); }
                p.Add(new KeyValuePair<string, string>("LT RT", "Zoom"));
                p.Add(new KeyValuePair<string, string>("R3", "Center on you"));
            }
            else
            {
                p.Add(new KeyValuePair<string, string>("DUp DDown", "Select"));
                if (tab == TacTab.Objectives)
                {
                    string a = listFocus >= 0 && listFocus < objs.Count ? ObjectiveModel.TrackPrompt(Objectives.Tracker.StateOf(objs[listFocus])) : "";
                    if (a.Length > 0) p.Add(new KeyValuePair<string, string>("A", a));
                }
                else if (members.Count > 0) p.Add(new KeyValuePair<string, string>("A", "Show on map"));
                if (squad) p.Add(new KeyValuePair<string, string>("LB", "Order here"));
                p.Add(new KeyValuePair<string, string>("RS", "Map cursor"));
                if (squad) { p.Add(new KeyValuePair<string, string>("Y", "Follow me")); p.Add(new KeyValuePair<string, string>("X", HoldingFire ? "Fire at will" : "Hold fire")); }
                if (specOps) p.Add(new KeyValuePair<string, string>("RB", tab == TacTab.Objectives ? "Squad" : "Objectives"));
            }
            p.Add(new KeyValuePair<string, string>("B", "Close"));
        }

        bool HoldingFire { get { var sq = LocalPlayer.controller != null ? LocalPlayer.controller.playerSquad : null; return sq != null && sq.engagementRule == Squad.EngagementRule.HoldFire; } }

        // ---------- map marks ----------
        static Sprite ringSprite, dashedSprite, bracketSprite, arrowSprite, crossSprite;
        class FlagMark { public Image Area, Edge, Knob; public Text Letter; }
        readonly Dictionary<CapturePoint, FlagMark> flagMarks = new Dictionary<CapturePoint, FlagMark>();
        readonly List<Image> objMarks = new List<Image>();
        readonly List<Image> squadDots = new List<Image>();
        readonly List<Image> dashes = new List<Image>();
        Image you, north, orderRing, focusRing, cursorImg, cursorCross;
        GameObject chip; Text chipText;
        string legendSig = "";
        readonly List<Vector2> objPts = new List<Vector2>();

        // Legend row above the frame: only what this tab shows, with the real marker sprites (board Tactical R1).
        void UpdateLegend()
        {
            bool objTab = specOps && tab == TacTab.Objectives, squad = HasSquad, wheelOpen = ctx == TacContext.Wheel;
            string sig = (objTab ? "o" : "s") + (squad ? "q" : "") + (wheelOpen ? "w" : "") + (CoopBridge.Active ? "c" : "") + (MapMarkers.Enabled ? "m" : "");
            if (sig == legendSig) return;
            legendSig = sig;
            Kit.Clear(legendRow);
            if (wheelOpen) return;
            if (objTab)
            {
                LegendItem(img => Objectives.SetIcon(img, ObjState.Pending), "Untracked");
                LegendItem(img => Objectives.SetIcon(img, ObjState.Tracked), "Current");
                LegendItem(img => Objectives.SetIcon(img, ObjState.Complete), "Complete");
            }
            if (MapMarkers.Enabled)
            {
                LegendItem(img => { img.sprite = MapMarkers.ArrowSprite; img.color = Theme.TextPrimary; }, "You");
                if (CoopBridge.Active) LegendItem(img => { img.sprite = MapMarkers.ArrowSprite; img.color = Tactical.TeamColor(LocalPlayer.actor.team); }, "Teammate");
                if (squad) LegendItem(img => { img.sprite = MapMarkers.DotSprite; img.color = Tactical.TeamColor(LocalPlayer.actor.team); }, "Squad");
            }
            else
            {
                LegendItem(img => { img.sprite = arrowSprite; img.color = Theme.TextPrimary; }, "You");
                if (squad) LegendItem(img => { img.sprite = Skin.Knob(); img.color = Tactical.TeamColor(LocalPlayer.actor.team); }, "Squad");
            }
            if (!objTab)
            {
                LegendItem(img => { img.sprite = ringSprite; img.color = Theme.TextSecondary; }, "Capture area");
                if (squad) LegendItem(img => { img.sprite = null; img.color = Theme.TextPrimary; }, "Squad order", 16f, 3f);
            }
        }

        void LegendItem(Action<Image> icon, string text, float w = 14f, float h = 14f)
        {
            var go = Kit.Child("Legend " + text, legendRow);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var ig = Kit.Child("Icon", go.transform);
            var le = ig.AddComponent<LayoutElement>(); le.preferredWidth = w; le.preferredHeight = h;
            var img = ig.AddComponent<Image>(); img.raycastTarget = false; img.preserveAspect = true;
            icon(img);
            var t = Kit.Txt(Kit.Child("Text", go.transform), text, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            var tle = t.gameObject.AddComponent<LayoutElement>(); tle.preferredWidth = t.preferredWidth + 2; tle.preferredHeight = 22;
        }
        int lastChildren = -1;

        void BuildMarks()
        {
            if (ringSprite == null)
            {
                ringSprite = Kit.Sprite(Tex.Ring(128, 3f, false));
                dashedSprite = Kit.Sprite(Tex.Ring(128, 3f, true));
                bracketSprite = Kit.Sprite(Tex.Brackets(96));
                arrowSprite = Kit.Sprite(Tex.Arrow(64));
                crossSprite = Kit.Sprite(Tex.Plus(32));
            }
            orderRing = Mark("Order", ringSprite, Theme.TextPrimary, 26);
            focusRing = Mark("Focus", dashedSprite, Theme.TextPrimary, 60);
            you = Mark("You", arrowSprite, Theme.TextPrimary, 26);
            cursorImg = Mark("Cursor", bracketSprite, Theme.Accent, 40);
            cursorCross = Mark("Cursor Cross", crossSprite, Theme.Accent, 16);
            chip = Kit.Child("Chip", marks);
            var crt = (RectTransform)chip.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f); crt.pivot = new Vector2(0, 0.5f); crt.sizeDelta = new Vector2(320, 34);
            Kit.Img(chip, Theme.Alpha(Theme.Background, 0.92f), true);
            chipText = Kit.Label(chip.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-12, 0));
            chipText.supportRichText = true;
            chip.SetActive(false);
            var nGo = Kit.Child("North", viewport);
            Kit.Fill(nGo, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -58), new Vector2(40, -14));
            north = nGo.AddComponent<Image>(); north.sprite = arrowSprite; north.color = Theme.TextPrimary; north.raycastTarget = false; north.preserveAspect = true;
            Kit.Label(nGo.transform, "N", TS.SmallStatus - 2, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(-10, -20), new Vector2(10, 0));
        }

        Image Mark(string name, Sprite s, Color c, float size)
        {
            var go = Kit.Child(name, marks);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(size, size);
            var img = go.AddComponent<Image>(); img.sprite = s; img.color = c; img.raycastTarget = false;
            return img;
        }

        static void Put(Graphic g, Vector2 at, bool on)
        {
            if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on);
            if (on) ((RectTransform)g.transform).anchoredPosition = at;
        }

        void Place()
        {
            var me = LocalPlayer.actor;
            float s = Side * zoom;
            CollectTargets();

            // Objective positions first: on the OBJECTIVES tab the flags step back (v0.58.3, Nick): fainter areas,
            // small dimmed knobs, and a knob under an objective diamond is hidden so the diamond wins.
            bool objTab = specOps && tab == TacTab.Objectives;
            objPts.Clear();
            if (specOps)
                foreach (var o in objs) { Vector3 ow; if (Objectives.TargetOf(o.Key, out ow)) objPts.Add(ToView(Norm(ow))); }

            // Flags: capture area (real capture range, faint owner fill + thin edge), then the lettered marker.
            var am = ActorManager.instance;
            if (am != null && am.spawnPoints != null)
                foreach (var sp in am.spawnPoints)
                {
                    var c = sp as CapturePoint;
                    if (c == null) continue;
                    FlagMark fm;
                    if (!flagMarks.TryGetValue(c, out fm) || fm.Knob == null)
                    {
                        fm = new FlagMark { Area = Mark("Area", Skin.Knob(), Theme.Clear, 10), Edge = Mark("Area Edge", ringSprite, Theme.Clear, 10), Knob = Mark("Flag", Skin.Knob(), Theme.TeamNeutral, Tokens.Metrics.MapMarkerDiameter * 0.8f) };
                        fm.Letter = Kit.Label(fm.Knob.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.OnMarker, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                        fm.Area.transform.SetAsFirstSibling(); fm.Edge.transform.SetSiblingIndex(1);
                        flagMarks[c] = fm;
                    }
                    bool on = c.gameObject.activeInHierarchy;
                    var p = ToView(Norm(c.transform.position));
                    var edgeW = Norm(c.transform.position + new Vector3(c.captureRange, 0f, 0f));
                    float rad = Mathf.Max(8f, Mathf.Abs(edgeW.X - Norm(c.transform.position).X) * s);
                    var col = Tactical.TeamColor(c.owner);
                    fm.Area.color = Theme.Alpha(col, objTab ? 0.07f : 0.13f); fm.Edge.color = Theme.Alpha(col, objTab ? 0.25f : 0.45f);
                    ((RectTransform)fm.Area.transform).sizeDelta = ((RectTransform)fm.Edge.transform).sizeDelta = new Vector2(rad * 2, rad * 2);
                    fm.Knob.color = objTab ? Theme.Alpha(col, 0.45f) : col;
                    fm.Letter.color = objTab ? Theme.Alpha(Theme.OnMarker, 0.6f) : Theme.OnMarker;
                    fm.Knob.transform.localScale = Vector3.one * (objTab ? 0.65f : 1f);
                    bool covered = false;
                    if (objTab) foreach (var op in objPts) if ((op - p).sqrMagnitude < 24f * 24f) { covered = true; break; }
                    string letter = SquadOrders.FlagName(c);
                    if (fm.Letter.text != letter) fm.Letter.text = letter.Length <= 2 ? letter : letter.Substring(0, 1);
                    Put(fm.Area, p, on); Put(fm.Edge, p, on); Put(fm.Knob, p, on && !covered);
                }

            // Spec Ops objectives (same icons as the HUD and pause page).
            int oi = 0;
            if (specOps)
                foreach (var o in objs)
                {
                    Vector3 w;
                    if (!Objectives.TargetOf(o.Key, out w)) continue;
                    if (objMarks.Count <= oi) objMarks.Add(Mark("Objective", null, Theme.TextPrimary, 26));
                    var img = objMarks[oi++];
                    Objectives.SetIcon(img, Objectives.Tracker.StateOf(o));
                    Put(img, ToView(Norm(w)), true);
                }
            for (int i = oi; i < objMarks.Count; i++) Put(objMarks[i], Vector2.zero, false);

            // Squad members.
            int di = 0;
            foreach (var m in members)
            {
                if (m.A == null || m.A.dead || MapMarkers.Enabled) continue;   // MapMarkers draws the squad on the map itself
                if (squadDots.Count <= di) squadDots.Add(Mark("Squad", Skin.Knob(), Theme.TeamEagle, 14));
                var d = squadDots[di++];
                d.color = Tactical.TeamColor(me.team);
                Put(d, ToView(Norm(m.A.Position())), true);
            }
            for (int i = di; i < squadDots.Count; i++) Put(squadDots[i], Vector2.zero, false);

            // You: arrow along your view; north: the map's +Z.
            var mp = Norm(me.Position());
            var cam = LocalPlayer.controller.GetActiveCamera();
            Vector3 fwd = cam != null ? cam.transform.forward : me.transform.forward; fwd.y = 0f;
            var fp = Norm(me.Position() + fwd.normalized * 20f);
            Put(you, ToView(mp), !MapMarkers.Enabled);   // MapMarkers draws you (same arrow on every map)
            you.transform.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(fp.Y - mp.Y, fp.X - mp.X) * Mathf.Rad2Deg - 90f);
            var np = Norm(me.Position() + Vector3.forward * 50f);
            north.transform.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(np.Y - mp.Y, np.X - mp.X) * Mathf.Rad2Deg - 90f);

            // Squad order: dashed line from you to the destination (destination only, not a route).
            int st = SquadOrders.GameState();
            int used = 0;
            bool line = HasSquad && TacticalModel.ShowOrderLine(SquadOrders.Kind, st);
            if (line)
            {
                var a = ToView(mp); var b = ToView(Norm(SquadOrders.Where()));
                var dv = b - a; float len = dv.magnitude;
                const float dash = 10f, gap = 8f;
                if (len > 1f)
                {
                    var dir = dv / len; float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    for (float t = 14f; t < len - 14f && used < 120; t += dash + gap)
                    {
                        if (dashes.Count <= used) { var di2 = Mark("Dash", null, Theme.Alpha(Theme.TextPrimary, 0.8f), 1); ((RectTransform)di2.transform).sizeDelta = new Vector2(dash, 2.5f); di2.transform.SetSiblingIndex(0); dashes.Add(di2); }
                        var dimg = dashes[used++];
                        Put(dimg, a + dir * (t + dash / 2f), true);
                        dimg.transform.localEulerAngles = new Vector3(0, 0, ang);
                    }
                }
                Put(orderRing, b, true);
            }
            else Put(orderRing, Vector2.zero, false);
            for (int i = used; i < dashes.Count; i++) Put(dashes[i], Vector2.zero, false);

            // Focus ring (list context), cursor + snap (map context).
            bool hasFocus; var fpnt = FocusPoint(out hasFocus);
            Put(focusRing, ToView(fpnt), ctx == TacContext.List && hasFocus);
            bool map = ctx == TacContext.Map || (ctx == TacContext.Wheel && backCtx == TacContext.Map);
            if (ctx == TacContext.Map)
            {
                targetPx.Clear();
                foreach (var t in targets) { var v = ToView(t.At); targetPx.Add(new V2(v.x, v.y)); }
                var cp = ToView(cursor);
                // Canvas units are 1080p pixels (Kit CanvasScaler), the unit the snap setting is given in.
                snapped = TacticalModel.Snap(new V2(cp.x, cp.y), targetPx, snapped, Tactical.SnapDistance, Tactical.Snapping);
            }
            if (map)
            {
                bool snap = snapped >= 0 && snapped < targets.Count;
                var at = snap ? ToView(targets[snapped].At) : ToView(cursor);
                Put(cursorImg, at, true);
                ((RectTransform)cursorImg.transform).sizeDelta = snap ? new Vector2(54, 54) : new Vector2(40, 40);
                Put(cursorCross, ToView(cursor), !snap);
                if (snap)
                {
                    var t = targets[snapped];
                    string sub = t.Kind == TacTargetKind.EnemyFlag ? (t.Flag != null && t.Flag.owner < 0 ? "neutral" : "enemy") : t.Kind == TacTargetKind.OwnFlag ? "ours" : t.Kind == TacTargetKind.Vehicle ? "vehicle" : "objective";
                    Vector3 w; string dist = "";
                    if (t.Flag != null) dist = ObjectiveModel.DistanceText(Vector3.Distance(me.Position(), t.Flag.transform.position));
                    else if (t.Vehicle != null) dist = ObjectiveModel.DistanceText(Vector3.Distance(me.Position(), t.Vehicle.transform.position));
                    else if (Objectives.TargetOf(t.ObjKey, out w)) dist = ObjectiveModel.DistanceText(Vector3.Distance(me.Position(), w));
                    string title = t.Kind == TacTargetKind.EnemyFlag || t.Kind == TacTargetKind.OwnFlag ? "Flag " + t.Name : t.Name;
                    string txt = title + "  " + Theme.Rich(Tokens.Colors.TextSecondary) + sub + (dist.Length > 0 ? "  ·  " + dist : "") + "</color>";
                    if (chipText.text != txt) { chipText.text = txt; ((RectTransform)chip.transform).sizeDelta = new Vector2(chipText.preferredWidth + 28, 34); }
                    if (!chip.activeSelf) chip.SetActive(true);
                    ((RectTransform)chip.transform).anchoredPosition = at + new Vector2(36, 0);
                }
                else if (chip.activeSelf) chip.SetActive(false);
            }
            else { Put(cursorImg, Vector2.zero, false); Put(cursorCross, Vector2.zero, false); if (chip.activeSelf) chip.SetActive(false); }

            // Marks made on the fly (flags, objectives, squad, dashes) must not cover the focus ring and cursor.
            if (marks.childCount != lastChildren)
            {
                focusRing.transform.SetAsLastSibling(); cursorImg.transform.SetAsLastSibling(); cursorCross.transform.SetAsLastSibling(); chip.transform.SetAsLastSibling();
                lastChildren = marks.childCount;
            }

            UpdateLegend();

        }
    }

    // Generated map textures (white, tinted by the Image colour). Anti-aliased.
    internal static class Tex
    {
        static Texture2D New(int n) => new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        public static Texture2D Ring(int n, float width, bool dashed)
        {
            var t = New(n); var px = new Color32[n * n]; float h = n / 2f, r = h - width / 2f - 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - h, dy = y + 0.5f - h;
                    float a = Mathf.Clamp01(width / 2f - Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - r) + 0.5f);
                    if (dashed) { float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 180f; if (((int)(ang / 12f)) % 2 == 1) a = 0f; }
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply(); return t;
        }

        // Four corner brackets (the map cursor), with a dark under-stroke so it reads on any terrain.
        public static Texture2D Brackets(int n)
        {
            var t = New(n); var px = new Color32[n * n];
            float w = 5f, len = n * 0.3f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = Mathf.Min(x, n - 1 - x), fy = Mathf.Min(y, n - 1 - y);
                    bool inCorner = (fx < len && fy < len);
                    float d = inCorner ? Mathf.Min(fx, fy) : 99f;
                    float core = Mathf.Clamp01(w - d - 1f), outer = Mathf.Clamp01(w + 2f - d);
                    byte v = (byte)(core > 0.5f ? 255 : 30);
                    px[y * n + x] = new Color32(v, v, v, (byte)(Mathf.Max(core, outer * 0.6f) * 255));
                }
            t.SetPixels32(px); t.Apply(); return t;
        }

        public static Texture2D Arrow(int n)
        {
            var t = New(n); var px = new Color32[n * n];
            Vector2 tip = new Vector2(n / 2f, n - 4), l = new Vector2(8, 6), r = new Vector2(n - 8, 6), notch = new Vector2(n / 2f, n * 0.3f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    bool inside = In(p, tip, l, notch) || In(p, tip, notch, r);
                    float a = inside ? 1f : 0f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply(); return t;
        }

        static bool In(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        public static Texture2D Plus(int n)
        {
            var t = New(n); var px = new Color32[n * n]; float h = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - h), dy = Mathf.Abs(y + 0.5f - h);
                    float a = Mathf.Max(Mathf.Clamp01(1.8f - dx + 0.5f), Mathf.Clamp01(1.8f - dy + 0.5f));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply(); return t;
        }
    }
}
