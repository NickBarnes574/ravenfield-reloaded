// Tactical map (v0.58, approved wireframes Tactical 1-12). Replaces the stock strategy map with a Kit screen
// around the game's own minimap (the same image, blips and coordinates the deploy screen shows):
//   left  = Spec Ops objectives or your squad (RB switches when both exist), details below,
//   right = the map with flags, objectives, you, your squad, the squad order, a focus ring and the map cursor.
// Two contexts, picked by the input you touch: LS / D-pad = the list, RS = the map cursor. Hold LB = the order
// wheel (same convention as the gameplay squad wheel: hold, flick RS, release LB). A on the map = Move here.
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
            Internal = true;
            try { StrategyUi.Show(); } finally { Internal = false; }
            TacticalScreen.Instance.Open();
        }

        // View button / M (Plugin.UpdateView). Goes through StrategyUi.Show like the game's own squad map key.
        internal static int OpenedFrame = -1;
        public static void Request()
        {
            if (TacticalScreen.Instance.IsOpen || !CanOpen() || (LoadoutUi.instance != null && LoadoutUi.IsOpen())) return;
            OpenedFrame = Time.frameCount;
            try { Open(); } catch (Exception e) { Plugin.Log.LogWarning("[Tactical] open: " + e); }
        }

        public static void DrawGui() { if (TacticalScreen.Instance.IsOpen) TacticalScreen.Instance.DrawGui(); }

        internal static string VehicleName(Vehicle v)
        {
            if (v == null) return "";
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
            if (Tactical.Internal || !TacticalScreen.Instance.IsOpen) return;
            TacticalScreen.Instance.Close();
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
        int listFocus;                    // remembered list highlight
        V2 cursor = new V2(0.5f, 0.5f);   // map units
        float zoom = 1f, cx = 0.5f, cy = 0.5f;
        int snapped = -1;
        float lbHeld = -1f;
        bool mouseWheel;
        readonly Wheel wheel = new Wheel { Scale = 0.55f, ShowHints = false };

        // ---------- layout ----------
        const float ListW = 500f;          // wireframe 340 of 1280
        const float DetailH = 210f;
        KitList list;
        Text caption, detailCap, detailTitle, detailLine1, detailLine2, progressText;
        GameObject detailPanel, emptyPanel;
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
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0));
            caption = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -32), Vector2.zero);
            list = new KitList(left.transform, "Rows", Tokens.Metrics.CardGap, CreateRow, BindRow);
            Kit.Fill(list.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(0, DetailH + Tokens.Space.M), new Vector2(0, -40));

            emptyPanel = Kit.Child("Empty", left.transform);
            Kit.Fill(emptyPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -190), new Vector2(0, -40));
            Kit.Img(emptyPanel, Theme.Surface, true);
            Kit.Label(emptyPanel.transform, "No squad yet", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(24, 0), new Vector2(-24, -20));
            var et = Kit.Label(emptyPanel.transform, "Aim at a friendly soldier, hold LB and pick Recruit. Squad orders unlock when someone joins.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(24, 20), new Vector2(-24, -60));
            et.horizontalOverflow = HorizontalWrapMode.Wrap;
            emptyPanel.SetActive(false);

            detailPanel = Kit.Child("Details", left.transform);
            Kit.Fill(detailPanel, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, DetailH));
            Kit.Img(detailPanel, Theme.Surface, true);
            float pad = Tokens.Metrics.CardPadding;
            detailCap = Kit.Label(detailPanel.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -44), new Vector2(-pad, -12));
            detailTitle = Kit.Label(detailPanel.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -88), new Vector2(-pad, -48));
            detailTitle.horizontalOverflow = HorizontalWrapMode.Wrap; detailTitle.resizeTextForBestFit = true; detailTitle.resizeTextMinSize = TS.Secondary; detailTitle.resizeTextMaxSize = TS.ItemTitle;
            detailLine1 = Kit.Label(detailPanel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -132), new Vector2(-pad, -96));
            detailLine2 = Kit.Label(detailPanel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -172), new Vector2(-pad, -136));
            detailLine1.supportRichText = detailLine2.supportRichText = true;

            // Map viewport: surface backing, clipped.
            var vp = Kit.Child("Map", Body);
            Kit.Fill(vp, Vector2.zero, Vector2.one, new Vector2(ListW + Tokens.Metrics.ColumnGap, 0), Vector2.zero);
            Kit.Img(vp, Theme.Surface, true).raycastTarget = true;
            vp.AddComponent<RectMask2D>();
            viewport = (RectTransform)vp.transform;
            var box = Kit.Child("Minimap Box", viewport);
            mapBox = (RectTransform)box.transform;
            mapBox.anchorMin = mapBox.anchorMax = mapBox.pivot = new Vector2(0.5f, 0.5f);
            var mk = Kit.Child("Marks", viewport);
            marks = (RectTransform)mk.transform;
            marks.anchorMin = marks.anchorMax = marks.pivot = new Vector2(0.5f, 0.5f); marks.sizeDelta = Vector2.zero;
            BuildMarks();
            progressText = Kit.Label(Header, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperRight, new Vector2(0.6f, 1), new Vector2(1, 1), new Vector2(0, -150), new Vector2(0, -116));
        }

        // ---------- open / close ----------
        Transform savedParent; Vector2 sAMin, sAMax, sOMin, sOMax, sPivot; Vector3 sScale;
        CanvasGroup strategyGroup;
        readonly Dictionary<Image, Color> hiddenButtons = new Dictionary<Image, Color>();

        public override void OnShown()
        {
            specOps = Objectives.Active;
            if (Plugin.Instance.GameMapOpen) Plugin.Instance.ToggleGameMap();   // one map at a time
            tab = specOps ? TacTab.Objectives : TacTab.Squad;
            ctx = TacContext.List; snapped = -1; lbHeld = -1f; wheel.Close(); mouseWheel = false;
            zoom = 1f; cx = cy = 0.5f;
            cursor = Norm(LocalPlayer.actor.Position());
            SubText.text = Screens.PauseInfo();
            BuildTabs();

            // Hide the stock strategy screen's own chrome (it stays "open" for the game: cursor free, IsOpen true).
            // The private canvas may sit on another object than the StrategyUi component; the group must cover it.
            var scv = AccessTools.Field(typeof(StrategyUi), "canvas").GetValue(StrategyUi.instance) as Canvas;
            var sg = scv != null ? scv.gameObject : StrategyUi.instance.gameObject;
            strategyGroup = sg.GetComponent<CanvasGroup>() ?? sg.AddComponent<CanvasGroup>();
            strategyGroup.alpha = 0f; strategyGroup.blocksRaycasts = false; strategyGroup.interactable = false;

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
                if (strategyGroup != null) { strategyGroup.alpha = 1f; strategyGroup.blocksRaycasts = true; strategyGroup.interactable = true; }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Tactical] restore: " + e.Message); }
            Tactical.Internal = true;
            try { if (StrategyUi.instance != null && StrategyUi.IsOpen()) StrategyUi.Hide(); }
            finally { Tactical.Internal = false; }
        }

        void BuildTabs()
        {
            Kit.Clear(TabRow);
            if (!specOps) return;
            Kit.Tab(TabRow, "OBJECTIVES", tab == TacTab.Objectives, () => SetTab(TacTab.Objectives));
            Kit.Tab(TabRow, "SQUAD", tab == TacTab.Squad, () => SetTab(TacTab.Squad));
            Kit.Glyph(TabRow, "RB");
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
                if (pad.Pressed(Btn.B) && !mouseWheel) { wheel.Close(); ctx = backCtx; lbHeld = -1f; }
                return true;
            }
            // View again closes (Nick 2026-12-08); not on the frame the same press opened it.
            if (pad.Pressed(Btn.Back) && Time.frameCount > Tactical.OpenedFrame + 1) { Close(); return true; }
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

            // Hold LB = order wheel (WheelHoldTime, like the gameplay squad wheel); release = order.
            if (pad.Pressed(Btn.LB) && HasSquad && ctx != TacContext.Wheel) lbHeld = 0f;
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
                    if (wheel.IsOpen && !mouseWheel) { wheel.Confirm(); ctx = backCtx; }
                }
            }
            if (wheel.IsOpen && !mouseWheel) { if (wheel.UpdateSelection(pad.RightStick)) Pad(0.15f, 0.05f, 25); return; }

            if (ctx == TacContext.Map)
            {
                cursor = TacticalModel.MoveCursor(cursor, pad.RightStick.x, pad.RightStick.y, dt, Tactical.CursorSpeed, Tactical.Deadzone, zoom);
                if (pad.Pressed(Btn.A)) MoveHere();
            }
            if (pad.Pressed(Btn.Y)) FollowMe();
            if (pad.Pressed(Btn.X)) HoldFire();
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
                var d = new Vector2(mp.x - c.x, mp.y - c.y) / (Wheel.R * wheel.Scale * Screen.height / 1080f);
                wheel.UpdateSelection(d.magnitude > 0.35f ? d.normalized : Vector2.zero);
                if (Input.GetMouseButtonDown(0)) { wheel.Confirm(); ctx = backCtx; mouseWheel = false; }
                else if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape)) { wheel.Close(); ctx = backCtx; mouseWheel = false; }
                return;
            }
            if (!over) { if (moved && ctx == TacContext.Map) { ctx = TacContext.List; snapped = -1; } return; }
            if (moved) { ctx = TacContext.Map; cursor = ScreenToMap(mp); }
            float scroll = Input.mouseScrollDelta.y;
            if (scroll != 0f) Zoom(scroll > 0f ? 1 : -1);
            if (Input.GetMouseButtonDown(0)) { ctx = TacContext.Map; cursor = ScreenToMap(mp); MoveHere(); }
            else if (Input.GetMouseButtonDown(1) && HasSquad) { ctx = TacContext.Map; cursor = ScreenToMap(mp); OpenWheel(true); }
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

        void Read(bool rebuild)
        {
            readAt = Time.unscaledTime + 0.25f;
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
            progressText.text = specOps ? "MISSION PROGRESS  " + ObjectiveModel.ProgressText(Objectives.Tracker.Done, objs.Count) : "";
        }

        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Tactical Row", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 72;
            var b = Kit.MakeCard(go, Theme.Interactive);
            var ic = Kit.Child("Icon", go.transform);
            Kit.Fill(ic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, -12), new Vector2(42, 12));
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
            b.onClick.AddListener(() => { int i = list.IndexOf(go); if (i >= 0) Activate(i); });
            return go;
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
                var fill = (RectTransform)bar.transform.Find("Fill");
                fill.anchorMax = new Vector2(m.Health, 1);
                fill.GetComponent<Image>().color = m.Health < 0.3f ? Theme.Danger : Theme.TextPrimary;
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
                if (!Objectives.Track(o.Key)) Toast.Show(o.Completed ? "Already complete" : o.Failed ? "Failed objectives can't be tracked" : "Can't track that");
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
                detailCap.text = "HIGHLIGHTED OBJECTIVE";
                if (listFocus >= 0 && listFocus < objs.Count)
                {
                    var o = objs[listFocus];
                    var s = Objectives.Tracker.StateOf(o);
                    detailTitle.text = o.Text;
                    string d = ObjectiveModel.DistanceText(o.Distance);
                    detailLine1.text = ObjectiveModel.StateWord(s) + (d.Length > 0 && (s == ObjState.Pending || s == ObjState.Tracked) ? "  ·  " + d : "");
                    detailLine2.text = s == ObjState.Pending ? (HasSquad ? "A tracks it. Hold LB to send your squad there." : "A tracks it.") : s == ObjState.Tracked ? "Tracked: the HUD marker points to it." : "";
                }
                else { detailTitle.text = ""; detailLine1.text = ""; detailLine2.text = ""; }
                return;
            }
            detailCap.text = "SQUAD ORDER";
            int st = SquadOrders.GameState();
            if (!HasSquad) { detailTitle.text = "No squad"; detailLine1.text = ""; detailLine2.text = ""; return; }
            string title = TacticalModel.OrderTitle(SquadOrders.Kind, SquadOrders.Name, st);
            if (TacticalModel.ShowOrderLine(SquadOrders.Kind, st))
                title += "  ·  " + ObjectiveModel.DistanceText(Vector3.Distance(LocalPlayer.actor.Position(), SquadOrders.Where()));
            detailTitle.text = title;
            var sq = LocalPlayer.controller.playerSquad;
            bool hold = sq != null && sq.engagementRule == Squad.EngagementRule.HoldFire;
            detailLine1.text = "Rules of engagement  " + Theme.Rich(Tokens.Colors.TextPrimary) + (hold ? "Hold fire" : "Fire at will") + "</color>";
            var v = sq != null ? sq.squadVehicle : null;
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
                items.Add(new WheelItem(TacticalModel.OrderLabel(o, t.Name), () => Issue(order, tt), "") { Sub = o == TacOrder.Board ? t.Name : "" });
            }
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
            float rad = (Wheel.R * wheel.Scale) * (viewport.lossyScale.x > 0 ? 1080f / Screen.height / viewport.lossyScale.x : 1f);
            var placed = TacticalModel.PlaceWheel(p.x - r.xMin, p.y - r.yMin, rad + WheelPad, r.width, r.height);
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
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            bool squad = HasSquad;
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
                if (squad) { p.Add(new KeyValuePair<string, string>("A", "Move here")); p.Add(new KeyValuePair<string, string>("LB", "Orders (hold)")); }
                p.Add(new KeyValuePair<string, string>("DUp DDown", "List"));
            }
            else
            {
                p.Add(new KeyValuePair<string, string>("DUp DDown", "Select"));
                if (tab == TacTab.Objectives) p.Add(new KeyValuePair<string, string>("A", "Track"));
                else if (members.Count > 0) p.Add(new KeyValuePair<string, string>("A", "Show on map"));
                if (squad) p.Add(new KeyValuePair<string, string>("LB", "Order here (hold)"));
                p.Add(new KeyValuePair<string, string>("RS", "Map cursor"));
            }
            if (squad) { p.Add(new KeyValuePair<string, string>("Y", "Follow me")); p.Add(new KeyValuePair<string, string>("X", HoldingFire ? "Fire at will" : "Hold fire")); }
            p.Add(new KeyValuePair<string, string>("LT RT", "Zoom"));
            p.Add(new KeyValuePair<string, string>("R3", "Center on you"));
            if (specOps) p.Add(new KeyValuePair<string, string>("RB", tab == TacTab.Objectives ? "Squad" : "Objectives"));
            p.Add(new KeyValuePair<string, string>("View", "Close map"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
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
        Text legend;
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
            var lg = Kit.Child("Legend", viewport);
            Kit.Fill(lg, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-560, 12), new Vector2(-12, 44));
            Kit.Img(lg, Theme.Alpha(Theme.Background, 0.85f), true);
            legend = Kit.Label(lg.transform, "", TS.SmallStatus - 2, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-12, 0));
            legend.supportRichText = true;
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
                    fm.Area.color = Theme.Alpha(col, 0.13f); fm.Edge.color = Theme.Alpha(col, 0.45f);
                    ((RectTransform)fm.Area.transform).sizeDelta = ((RectTransform)fm.Edge.transform).sizeDelta = new Vector2(rad * 2, rad * 2);
                    fm.Knob.color = col;
                    string letter = SquadOrders.FlagName(c);
                    if (fm.Letter.text != letter) fm.Letter.text = letter.Length <= 2 ? letter : letter.Substring(0, 1);
                    Put(fm.Area, p, on); Put(fm.Edge, p, on); Put(fm.Knob, p, on);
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
                if (m.A == null || m.A.dead) continue;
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
            Put(you, ToView(mp), true);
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

            string lg = specOps
                ? "◇ Objective   " + Theme.Rich(Tokens.Colors.Accent) + "◆</color> Tracked   " + Theme.Rich(Tokens.Colors.Success) + "✓</color> Done   ▲ You   ● Squad"
                : "▲ You   ● Squad   ◯ Capture area   - - Squad order";
            if (legend.text != lg) legend.text = lg;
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
