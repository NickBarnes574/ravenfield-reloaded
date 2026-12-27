// Spec Ops mission panel (v0.55.5): the mission's objectives top left (expanded list or one-line minimal
// chip), objective notifications top center, and a tracked objective (Accent). Holding View (pad, a tap
// still opens the map) or Tab (keyboard, the game's scoreboard key) shows the whole list; the tracked
// objective is chosen on the pause menu's OBJECTIVES page (v0.55.6, ObjectivesScreen below). Rules (tracking, notes, what shows when) are in ObjectiveModel.cs; this file reads the
// game's ObjectiveUi list and draws. It lives inside the Reloaded HUD canvas (safe area, HUD scale and the
// "Objectives and score" element's size and opacity) and follows the HUD's show rules.
//
// The game's own objective list (ObjectiveUi, shown while the scoreboard key is held) stays hidden while
// this panel runs, except while the map is open, where it still draws its lines to the map (ObjectiveMapPatch)
// and this panel steps aside. World markers come in v0.57, the map list in v0.58. Icons are drawn
// placeholders (diamonds) until the final art exists.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Objectives
    {
        // ---------- settings ----------
        static ConfigEntry<MissionPreset> preset;
        static ConfigEntry<ObjPanelMode> panelMode;
        static ConfigEntry<bool> notes, autoTrack;
        static ConfigEntry<MissionMarkers> marker;
        static bool applying;

        public static void Bind(ConfigFile c)
        {
            preset = c.Bind("Hud", "MissionPreset", MissionPreset.Standard, "Spec Ops objectives. Immersive: nothing on screen until you hold Tab (keyboard) or open the tactical map (View). Standard: one line, expanding for a few seconds when something changes. Assisted: the full list always. Custom: your own choice below.");
            panelMode = c.Bind("Hud", "MissionPanel", ObjPanelMode.Dynamic, "Spec Ops objective panel. Hidden: only while View / Tab is held. Minimal: the tracked objective in one line. Expanded: the whole list. Dynamic: one line, the whole list for 5 seconds after a change.");
            notes = c.Bind("Hud", "MissionNotifications", true, "Spec Ops: show a notification when an objective is completed, failed or added.");
            autoTrack = c.Bind("Hud", "MissionAutoTrack", true, "Spec Ops: when the tracked objective is done, track the nearest one left.");
            marker = c.Bind("Hud", "MissionMarkers", MissionMarkers.All, "Spec Ops world markers. Tracked: an orange objective marker with the distance on the tracked objective, and an arrow at the screen edge when it is off screen. All: also a small off-white objective marker on the other objectives left, while View is held. Off: none.");
            marker.SettingChanged += PartChanged;
            preset.SettingChanged += PresetChanged;
            panelMode.SettingChanged += PartChanged; notes.SettingChanged += PartChanged; autoTrack.SettingChanged += PartChanged;
        }

        static void PresetChanged(object s, EventArgs e)
        {
            if (applying || preset.Value == MissionPreset.Custom) return;
            applying = true;
            panelMode.Value = ObjectiveModel.ModeOf(preset.Value);
            notes.Value = ObjectiveModel.NotesOf(preset.Value);
            autoTrack.Value = ObjectiveModel.AutoTrackOf(preset.Value);
            marker.Value = ObjectiveModel.MarkerOf(preset.Value);
            applying = false;
        }

        static void PartChanged(object s, EventArgs e)
        {
            if (applying) return;
            applying = true;
            preset.Value = ObjectiveModel.Detect(preset.Value, panelMode.Value, notes.Value, autoTrack.Value, marker.Value);
            applying = false;
        }

        // ---------- state ----------
        static readonly ObjectiveTracker tracker = new ObjectiveTracker();
        public static bool PanelHeld;           // set by Plugin from the View button (pad)
        static ObjectiveUi seenUi;
        static float readIn, readDt;

        // A Spec Ops mission with objectives is running and the Reloaded HUD owns them (Plugin splits View then).
        public static bool Active => Hud.Enabled && seenUi != null && tracker.Items.Count > 0;
        internal static bool Held => PanelHeld || KeyHeld();

        static bool KeyHeld()
        {
            try { return SteelInput.GetButton(SteelInput.KeyBinds.Scoreboard); } catch { return false; }
        }

        internal static ObjectiveTracker Tracker => tracker;
        // Pause menu > OBJECTIVES.
        public static bool Track(int key) { bool ok = tracker.Track(key); dirty = true; return ok; }
        // A on an objective anywhere (pause page, briefing, tactical map): current <-> untracked.
        public static bool Toggle(int key) { bool ok = tracker.Toggle(key); dirty = true; return ok; }

        public static void MissionEnd(int winner)
        {
            int team = -1;
            try { team = GameManager.PlayerTeam(); } catch { }
            tracker.MissionEnd(winner == team);
        }

        // ---------- game adapter ----------
        static readonly FieldInfo entriesField = AccessTools.Field(typeof(ObjectiveUi), "entries");
        static readonly List<ObjFact> facts = new List<ObjFact>();
        static readonly List<ObjFact> pool = new List<ObjFact>();
        static readonly HashSet<int> seen = new HashSet<int>();
        static readonly Dictionary<int, ObjectiveEntry> entryOf = new Dictionary<int, ObjectiveEntry>();
        static readonly Dictionary<int, int> keyOf = new Dictionary<int, int>();   // instance id -> key, per level

        static void Read(List<ObjFact> into)
        {
            into.Clear(); seen.Clear(); entryOf.Clear();
            var ui = ObjectiveUi.instance;
            if (ui == null || entriesField == null) return;
            var list = entriesField.GetValue(ui) as IList;
            if (list == null) return;
            var a = LocalPlayer.actor;
            bool alive = a != null && !a.dead;
            foreach (var o in list)
            {
                var e = o as ObjectiveEntry;
                if (e == null) continue;                          // removed objectives are destroyed but stay in the list
                // Keys must be >= 0 (the tracker's "none" is -1), and runtime objects have negative instance ids:
                // number each entry in the order it first appears (v0.55.9: the marker never showed).
                int id = e.GetInstanceID(), key;
                if (!keyOf.TryGetValue(id, out key)) { key = keyOf.Count; keyOf[id] = key; }
                if (!seen.Add(key)) continue;                     // targeted CreateObjective adds the entry twice
                if (!e.gameObject.activeInHierarchy) continue;
                if (pool.Count <= into.Count) pool.Add(new ObjFact());
                var f = pool[into.Count];
                f.Key = key; f.Text = e.text != null ? e.text.text : "";
                f.Completed = e.isCompleted; f.Failed = e.isFailed; f.HasTarget = e.hasWorldTarget;
                f.Distance = e.hasWorldTarget && alive ? Vector3.Distance(a.Position(), e.GetTargetWorldPosition()) : -1f;
                into.Add(f);
                entryOf[key] = e;
            }
        }

        // ---------- per frame (from Hud.Tick) ----------
        static bool dirty = true;
        // Developer capture fixture (HudShots): a long tracked-objective name and/or the expanded list, never saved.
        // The Dynamic list's 5 seconds, counted only while no radio line takes the space under it (0.85.20.66).
        static float listFor, lastSince = float.MaxValue;
        static string fixtureName; static bool fixtureExpanded;
        internal static void SetFixture(string name, bool expanded) { fixtureName = name; fixtureExpanded = expanded; dirty = true; }

        public static void Tick(bool hudShown, bool mapOpen)
        {
            var ui = ObjectiveUi.instance;
            if (ui != seenUi) { seenUi = ui; tracker.Reset(); keyOf.Clear(); dirty = true; }   // new level
            if (ui == null || !Hud.Enabled) { Show(PanelView.None, false); return; }
            tracker.AutoTrackNext = autoTrack == null || autoTrack.Value;

            float dt = Time.unscaledDeltaTime;
            readDt += dt; readIn -= dt;
            if (readIn <= 0f)
            {
                readIn = 0.1f;                                    // 10 Hz: distances and states, no per-frame garbage
                Read(facts);
                tracker.Update(facts, readDt);
                readDt = 0f;
                dirty = true;                                     // distances move: redraw at the read rate (Text skips equal strings)
            }
            markerMode = !hudShown || mapOpen ? MissionMarkers.Off : marker != null ? marker.Value : MissionMarkers.All;
            if (!hudShown || root == null) { Show(PanelView.None, false); return; }

            bool held = Held;
            // While a radio line shows on the left, the list waits: one line now, its 5 seconds after the message.
            bool radio = RadioComms.SideShowing;
            if (tracker.SinceChange < lastSince) listFor = 0f; else if (!radio) listFor += dt;
            lastSince = tracker.SinceChange;
            var view = mapOpen ? PanelView.None : ObjectiveModel.View(panelMode != null ? panelMode.Value : ObjPanelMode.Dynamic, held, radio ? float.MaxValue : listFor, tracker.Items.Count > 0);
            maxRows = radio ? RadioRows : MaxRows;
            if (fixtureExpanded && !mapOpen) view = PanelView.Expanded;
            bool note2 = tracker.Current != null && (notes == null || notes.Value || IsMissionNote(tracker.Current));
            Show(view, note2);
            // The one-line panel of the Dynamic mode goes away when it is quiet; a mode picked on purpose stays.
            if (tracker.SinceChange < quietSince) quietLine.Wake();
            quietSince = tracker.SinceChange;
            bool dynamic = panelMode == null || panelMode.Value == ObjPanelMode.Dynamic;
            minimalGroup.alpha = quietLine.Step(dt, Hud.QuietOn && dynamic, view != PanelView.Minimal || note2 || Hud.QuietAsked);
            if (dirty) { dirty = false; Refresh(view, held); }
            TickFlash();
        }

        static readonly QuietPanel quietLine = new QuietPanel();
        static float quietSince = float.MaxValue; static CanvasGroup minimalGroup;

        static bool IsMissionNote(ObjNote n) => n.Kind == NoteKind.MissionComplete || n.Kind == NoteKind.MissionFailed;

        // ---------- drawing ----------
        const float PanelW = 480f;          // wireframe: 360 of 1280 = 540; narrower so long names wrap less often over the map edge
        const float RowH = 36f, RowTwoH = 54f, HeaderH = 44f, FooterH = 40f, MinimalH = 64f;
        const float Diamond = 18f;
        const float NoteW = 560f, NoteH = 72f, NoteNextH = 24f;
        const int MaxRows = 8, RadioRows = 4;   // rows on screen; fewer while the radio card needs the space below
        static int maxRows = MaxRows;
        const float DistW = 64f, StateW = 92f;  // right-hand columns: distance, then CURRENT / COMPLETE / FAILED
        const float Inset = Tokens.Space.XXL;   // same margin as the rest of the HUD

        static GameObject root, panel, minimal, note;
        static Text progress, minName, minLine, noteCaption, noteTitle, noteNext;
        static Image minDiamond;
        static GameObject footer;
        static Row[] rows;
        static GameObject moreRow; static Text moreText;
        static Sprite solid, outline;

        class Row { public int Key = -1; public Image Flash; public GameObject Go; public LayoutElement Le; public Image Icon; public Text Name, Detail, Dist, State; }

        // The row of an objective that was just completed: green for a moment, once (spec 9).
        const float FlashAlpha = 0.35f;
        static readonly HashSet<int> completed = new HashSet<int>();
        static int flashKey = -1; static float flashAt = -10f; static bool flashOn;
        static void TickFlash()
        {
            if (rows == null || rows[0].Go == null) return;
            var items = tracker.Items;
            if (items.Count == 0) { completed.Clear(); flashAt = -10f; }
            int before = completed.Count, news = -1;
            foreach (var o in items) if (o.Completed && completed.Add(o.Key)) news = o.Key;
            // One at a time: several at once (the list appearing with finished ones in it) is not news.
            if (news >= 0 && completed.Count == before + 1 && seenOpen && Kit.Animations) { flashKey = news; flashAt = Time.unscaledTime; }
            seenOpen = items.Count > completed.Count || seenOpen && items.Count > 0;
            float a = FlashAlpha * MotionModel.Fade(Time.unscaledTime - flashAt, Tokens.Motion.ValueMs);
            if (a <= 0f && !flashOn) return;
            flashOn = a > 0f;
            foreach (var r in rows) r.Flash.color = Theme.Alpha(Theme.Success, r.Key == flashKey ? a : 0f);
        }
        static bool seenOpen;

        // Screen-space rect (pixels, bottom-left origin) of whichever objective panel is showing, for the radio
        // comms panel that sits under it (v0.67.5). False when none shows.
        static readonly Vector3[] corners = new Vector3[4];
        public static bool PanelScreenRect(out Rect r)
        {
            r = default(Rect);
            GameObject p = panel != null && panel.activeInHierarchy ? panel : minimal != null && minimal.activeInHierarchy ? minimal : null;
            if (p == null) return false;
            ((RectTransform)p.transform).GetWorldCorners(corners);
            r = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            return true;
        }

        // Called by Hud.Build: our panels sit in the HUD's safe-area box.
        public static void Build(Transform safe, Func<GameObject, Image> backing)
        {
            root = Kit.Child("RF Hud Mission", safe);
            smalls.Clear();
            Kit.Fill(root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            float pad = Tokens.Metrics.CardPadding;
            if (solid == null) { solid = ObjArt(true); outline = ObjArt(false); }

            // Expanded list, top left.
            panel = Kit.Child("RF Hud Mission List", root.transform);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0, 1); prt.anchoredPosition = new Vector2(Inset, -Inset); prt.sizeDelta = new Vector2(PanelW, 0);
            backing(panel);
            var vl = panel.AddComponent<VerticalLayoutGroup>(); vl.childAlignment = TextAnchor.UpperLeft;
            vl.padding = new RectOffset((int)pad, (int)pad, 0, (int)Tokens.Space.S);
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var head = Kit.Child("Header", panel.transform);
            head.AddComponent<LayoutElement>().preferredHeight = HeaderH;
            Kit.Label(head.transform, "MISSION OBJECTIVES", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            progress = Kit.Label(head.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rows = new Row[MaxRows];
            for (int i = 0; i < MaxRows; i++)
            {
                var r = new Row { Go = Kit.Child("Objective " + (i + 1), panel.transform) };
                r.Le = r.Go.AddComponent<LayoutElement>(); r.Le.preferredHeight = RowH;
                // Behind the row's text, a little wider than it: lights up once when the objective is completed.
                var fl = Kit.Child("Flash", r.Go.transform);
                Kit.Fill(fl, Vector2.zero, Vector2.one, new Vector2(-Tokens.Space.S, 0f), new Vector2(Tokens.Space.S, 0f));
                r.Flash = Kit.Img(fl, Theme.Clear, true);
                // Title line (RowH high, at the top) and an optional detail line under it. Names end in an ellipsis; they never wrap.
                var ic = Kit.Child("Icon", r.Go.transform);
                Kit.Fill(ic, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -RowH / 2 - Diamond / 2), new Vector2(Diamond, -RowH / 2 + Diamond / 2));
                r.Icon = ic.AddComponent<Image>(); r.Icon.raycastTarget = false;
                Vector2 tl = new Vector2(0, 1), tr = new Vector2(1, 1);
                float x = Diamond + Tokens.Space.M;
                r.Name = Kit.Label(r.Go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, tl, tr, new Vector2(x, -RowH), Vector2.zero);
                KitFitLabel.Attach(r.Name);
                r.Detail = Kit.Label(r.Go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, tl, tr, new Vector2(x, -RowTwoH), new Vector2(0, -RowH + 4));
                KitFitLabel.Attach(r.Detail);
                r.Dist = Kit.Label(r.Go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, tr, tr, new Vector2(-DistW, -RowH), Vector2.zero);
                r.State = Kit.Label(r.Go.transform, "", TS.SectionLabel - 2, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, tr, tr, new Vector2(-StateW, -RowH), Vector2.zero);
                r.Go.SetActive(false);
                rows[i] = r;
            }
            moreRow = Kit.Child("More", panel.transform);
            moreRow.AddComponent<LayoutElement>().preferredHeight = RowH;
            moreText = Kit.Label(moreRow.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Diamond + Tokens.Space.M, 0), Vector2.zero);
            moreRow.SetActive(false);
            // While held: where the tracked objective is changed (Nick 2026-12-08: no D-pad while holding View).
            footer = Kit.Child("Footer", panel.transform);
            footer.AddComponent<LayoutElement>().preferredHeight = FooterH;
            Kit.Label(footer.transform, "Track another in the pause menu  ·  OBJECTIVES", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            footer.SetActive(false);
            panel.SetActive(false);

            // Minimal: the tracked objective in one line, same place and width.
            minimal = Kit.Child("RF Hud Mission Minimal", root.transform);
            var mrt = (RectTransform)minimal.transform;
            mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(0, 1); mrt.anchoredPosition = new Vector2(Inset, -Inset); mrt.sizeDelta = new Vector2(PanelW, MinimalH);
            backing(minimal);
            minimalGroup = minimal.AddComponent<CanvasGroup>(); minimalGroup.blocksRaycasts = false; minimalGroup.interactable = false;
            var md = Kit.Child("Icon", minimal.transform);
            Kit.Fill(md, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(pad, -Diamond / 2), new Vector2(pad + Diamond, Diamond / 2));
            minDiamond = md.AddComponent<Image>(); minDiamond.raycastTarget = false; minDiamond.sprite = solid;
            float tx = pad + Diamond + Tokens.Space.M;
            minName = Kit.Label(minimal.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(tx, 0), new Vector2(-pad, -Tokens.Space.XS));
            minLine = Kit.Label(minimal.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(tx, Tokens.Space.XS), new Vector2(-pad, -2));
            KitFitLabel.Attach(minName); KitFitLabel.Attach(minLine);
            minimal.SetActive(false);

            // Notifications, top center.
            note = Kit.Child("RF Hud Mission Note", root.transform);
            var nrt = (RectTransform)note.transform;
            nrt.anchorMin = nrt.anchorMax = nrt.pivot = new Vector2(0.5f, 1); nrt.anchoredPosition = new Vector2(0, -Tokens.Space.L); nrt.sizeDelta = new Vector2(NoteW, NoteH);
            backing(note);
            noteCaption = Kit.Label(note.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.Success, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -30), new Vector2(-pad, -8));
            noteTitle = Kit.Label(note.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -62), new Vector2(-pad, -30));
            noteNext = Kit.Label(note.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -62 - NoteNextH), new Vector2(-pad, -62));
            KitFitLabel.Attach(noteTitle); KitFitLabel.Attach(noteNext);
            note.SetActive(false);

            // World marker (v0.55.8, Nick 2026-12-08): orange diamond + distance on the tracked objective,
            // an orange chevron at the screen edge pointing to it when it is off screen.
            worldMarker = Kit.Child("RF Hud Mission Marker", root.transform);
            var wrt = (RectTransform)worldMarker.transform;
            wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 0.5f); wrt.sizeDelta = new Vector2(MarkerSize, MarkerSize);
            // v0.65.2 (Nick): solid Accent diamond on the same dark diamond backing as the untracked markers.
            if (smallBack == null) smallBack = ObjBacking();
            var wback = Kit.Child("Backing", worldMarker.transform);
            var wbrt = (RectTransform)wback.transform;
            wbrt.anchorMin = Vector2.zero; wbrt.anchorMax = Vector2.one; wbrt.offsetMin = new Vector2(-BackingPad, -BackingPad); wbrt.offsetMax = new Vector2(BackingPad, BackingPad);
            var wbimg = wback.AddComponent<Image>(); wbimg.sprite = smallBack; wbimg.color = Theme.Shadow(BackingAlpha); wbimg.raycastTarget = false;
            var wfg = Kit.Child("Diamond", worldMarker.transform);
            var wfrt = (RectTransform)wfg.transform; wfrt.anchorMin = Vector2.zero; wfrt.anchorMax = Vector2.one; wfrt.offsetMin = new Vector2(BackingInset, BackingInset); wfrt.offsetMax = new Vector2(-BackingInset, -BackingInset);
            markerDiamond = wfg.AddComponent<Image>(); markerDiamond.sprite = solid; markerDiamond.color = Theme.Accent; markerDiamond.raycastTarget = false;
            markerDist = Kit.Label(worldMarker.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-80, -26), new Vector2(80, -4));
            var sh = markerDist.gameObject.AddComponent<Shadow>(); sh.effectColor = Theme.Shadow(0.8f); sh.effectDistance = new Vector2(1, -1);   // readable over bright sky and snow
            worldMarker.SetActive(false);
            edgeArrow = Kit.Child("RF Hud Mission Arrow", root.transform);
            var art = (RectTransform)edgeArrow.transform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0.5f); art.sizeDelta = new Vector2(ArrowSize, ArrowSize);
            var ai = edgeArrow.AddComponent<Image>(); ai.sprite = Kit.Sprite(MakeChevron()); ai.color = Theme.Accent; ai.raycastTarget = false;
            arrowDist = Kit.Label(root.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-80, -12), new Vector2(80, 12));
            var sh2 = arrowDist.gameObject.AddComponent<Shadow>(); sh2.effectColor = Theme.Shadow(0.8f); sh2.effectDistance = new Vector2(1, -1);
            edgeArrow.SetActive(false); arrowDist.gameObject.SetActive(false);
            dirty = true;
        }

        // ---------- world marker (every frame, after the cameras moved) ----------
        const float MarkerSize = 30f, ArrowSize = 36f;   // 0.85.20.12: 30 (was 26) for the library icon's 2-unit margin
        const float EdgeInset = 90f;        // chevron distance from the screen edge (clear of the HUD's 32 px panels' corners)
        static GameObject worldMarker, edgeArrow;
        static Image markerDiamond;
        static Text markerDist, arrowDist;
        static MissionMarkers markerMode;

        public static void LateTick()
        {
            if (root == null) return;
            bool on = false, edge = false;
            ObjectiveEntry e = null;
            var a = LocalPlayer.actor;
            if (WheelModel.ShowTracked(markerMode) && root.activeInHierarchy && a != null && !a.dead && tracker.TrackedKey >= 0
                && entryOf.TryGetValue(tracker.TrackedKey, out e) && e != null && e.hasWorldTarget && LocalPlayer.controller != null)
            {
                var cam = LocalPlayer.controller.GetActiveCamera();
                var cv = root.GetComponentInParent<Canvas>();
                var canvasRt = cv != null ? (RectTransform)cv.rootCanvas.transform : (RectTransform)root.transform;
                if (cam != null)
                {
                    Vector3 target = e.GetTargetWorldPosition();
                    var sp = VehicleMotion.WorldToScreen(cam, target);
                    bool behind = sp.z < 0f;
                    // Screen pixels -> this box's units (the canvas scales with the screen).
                    var full = canvasRt.rect.size;
                    var size = ((RectTransform)root.transform).rect.size;   // the safe-area box, centered on the screen
                    float kx = full.x / Screen.width, ky = full.y / Screen.height;
                    float x = (sp.x - Screen.width * 0.5f) * kx, y = (sp.y - Screen.height * 0.5f) * ky;
                    string d = ObjectiveModel.DistanceText(Vector3.Distance(a.Position(), target));
                    float hw = size.x * 0.5f - EdgeInset, hh = size.y * 0.5f - EdgeInset;
                    if (ObjectiveModel.OnScreen(x, y, behind, size.x * 0.5f - MarkerSize, size.y * 0.5f - MarkerSize))
                    {
                        on = true;
                        ((RectTransform)worldMarker.transform).anchoredPosition = new Vector2(x, y);
                        if (markerDist.text != d) markerDist.text = d;
                    }
                    else
                    {
                        edge = true;
                        float ex, ey;
                        ObjectiveModel.EdgePoint(x, y, behind, hw, hh, out ex, out ey);   // flips points behind the camera
                        var rt = (RectTransform)edgeArrow.transform;
                        rt.anchoredPosition = new Vector2(ex, ey);
                        rt.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(ey, ex) * Mathf.Rad2Deg - 90f);   // chevron art points up
                        // Distance just inside the chevron, toward the screen center.
                        float len = Mathf.Sqrt(ex * ex + ey * ey);
                        float back = ArrowSize * 0.5f + 16f;
                        ((RectTransform)arrowDist.transform).anchoredPosition = len > 0f ? new Vector2(ex - ex / len * back, ey - ey / len * back) : Vector2.zero;
                        if (arrowDist.text != d) arrowDist.text = d;
                    }
                }
            }
            if (worldMarker.activeSelf != on) worldMarker.SetActive(on);
            if (edgeArrow.activeSelf != edge) { edgeArrow.SetActive(edge); arrowDist.gameObject.SetActive(edge); }
            Untracked(a);
        }

        // ---------- untracked objectives (v0.57, wireframe Markers 2) ----------
        // A small TextPrimary outline diamond on every other pending objective with a world target, on screen only
        // (no chevrons: only the tracked one points the way). The name and distance show while it is near the crosshair.
        // v0.58.2 (Nick: the 16 px grey diamond was nearly invisible on rock): 22 px off-white outline on a dark backing.
        const float SmallMarker = 26f;   // 0.85.20.12: 26 (was 22), library icon margin
        // Dark diamond behind a marker so it reads on rock and snow: 4 px wider all round, 55 % shadow (no token
        // for marker backings; same values as v0.58.2). The current marker's solid fill sits 2 px inside its box
        // so the dark rim shows around it like the untracked outline.
        const float BackingPad = 0f, BackingAlpha = 0.55f, BackingInset = 0f;   // 0.85.20.12: the library backing carries its own margin
        static Sprite smallBack;
        class Small { public GameObject Go; public Text Label; }
        static readonly List<Small> smalls = new List<Small>();

        static void Untracked(Actor a)
        {
            int used = 0;
            // v0.58.4 (Nick 2026-12-08): only while View is held (the objectives look).
            // v0.65.2 (Nick): the distance shows under each one again, to help decide whether to switch.
            if (WheelModel.ShowUntracked(markerMode) && Held && root.activeInHierarchy && a != null && !a.dead && LocalPlayer.controller != null)
            {
                var cam = LocalPlayer.controller.GetActiveCamera();
                var cv = root.GetComponentInParent<Canvas>();
                var canvasRt = cv != null ? (RectTransform)cv.rootCanvas.transform : (RectTransform)root.transform;
                if (cam != null)
                {
                    var full = canvasRt.rect.size;
                    var size = ((RectTransform)root.transform).rect.size;
                    float kx = full.x / Screen.width, ky = full.y / Screen.height;
                    foreach (var f in tracker.Items)
                    {
                        if (f.Key == tracker.TrackedKey || f.Completed || f.Failed || !f.HasTarget) continue;
                        ObjectiveEntry e;
                        if (!entryOf.TryGetValue(f.Key, out e) || e == null) continue;
                        Vector3 target = e.GetTargetWorldPosition();
                        var sp = VehicleMotion.WorldToScreen(cam, target);
                        float x = (sp.x - Screen.width * 0.5f) * kx, y = (sp.y - Screen.height * 0.5f) * ky;
                        if (!ObjectiveModel.OnScreen(x, y, sp.z < 0f, size.x * 0.5f - SmallMarker, size.y * 0.5f - SmallMarker)) continue;
                        if (smalls.Count <= used) smalls.Add(NewSmall());
                        var m = smalls[used++];
                        ((RectTransform)m.Go.transform).anchoredPosition = new Vector2(x, y);
                        string t = ObjectiveModel.DistanceText(Vector3.Distance(a.Position(), target));
                        if (m.Label.text != t) m.Label.text = t;
                        if (!m.Go.activeSelf) m.Go.SetActive(true);
                    }
                }
            }
            for (int i = used; i < smalls.Count; i++) if (smalls[i].Go.activeSelf) smalls[i].Go.SetActive(false);
        }

        static Small NewSmall()
        {
            var go = Kit.Child("RF Hud Mission Marker (other)", root.transform);
            go.transform.SetSiblingIndex(worldMarker.transform.GetSiblingIndex());   // under the tracked marker
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(SmallMarker, SmallMarker);
            if (smallBack == null) smallBack = ObjBacking();
            var back = Kit.Child("Backing", go.transform);
            var brt = (RectTransform)back.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = new Vector2(-BackingPad, -BackingPad); brt.offsetMax = new Vector2(BackingPad, BackingPad);
            var bimg = back.AddComponent<Image>(); bimg.sprite = smallBack; bimg.color = Theme.Shadow(BackingAlpha); bimg.raycastTarget = false;
            var fg = Kit.Child("Diamond", go.transform);
            var frt = (RectTransform)fg.transform; frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            var img = fg.AddComponent<Image>(); img.sprite = outline; img.color = Theme.TextPrimary; img.raycastTarget = false;
            var label = Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-160, -24), new Vector2(160, -2));
            var sh = label.gameObject.AddComponent<Shadow>(); sh.effectColor = Theme.Shadow(0.8f); sh.effectDistance = new Vector2(1, -1);
            go.SetActive(false);
            return new Small { Go = go, Label = label };
        }

        // Placeholder chevron (until the final art): a ^ pointing up, anti-aliased.
        static Texture2D MakeChevron()
        {
            const int N = 64; const float half = 5f;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            // Two strokes from the bottom corners (8,14) and (56,14) up to the tip (32,50).
            Vector2 tip = new Vector2(32, 50), l = new Vector2(8, 18), r = new Vector2(56, 18);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(SegDist(p, l, tip), SegDist(p, r, tip));
                    float al = Mathf.Clamp01(half - d + 0.5f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(al * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        // From Hud.ApplyLayout: the "Objectives and score" element's opacity and size.
        static float elemAlpha = 1f, elemScale = 1f; static bool elemShown = true;
        // Arcade HUD revision: notifications sit under the top cluster (compass in Spec Ops), y from the safe-area top.
        public static void SetNoteTop(float y)
        {
            if (note == null) return;
            var rt = (RectTransform)note.transform;
            if (!Mathf.Approximately(rt.anchoredPosition.y, -y)) rt.anchoredPosition = new Vector2(0, -y);
        }

        public static void ApplyLayout(bool shown, float alpha, float scale)
        {
            elemShown = shown; elemAlpha = alpha; elemScale = scale;
            if (root == null) return;
            foreach (var go in new[] { panel, minimal, note, worldMarker }) go.transform.localScale = new Vector3(scale, scale, 1f);
            appliedHeld = null;
        }

        static bool? appliedHeld;
        static void Show(PanelView view, bool showNote)
        {
            if (root == null) return;
            bool held = Held;
            // Hiding the element in HUD settings hides the panel and notes; holding View / Tab still shows the list.
            if (appliedHeld != held)
            {
                appliedHeld = held;
                var cg = root.GetComponent<CanvasGroup>();
                if (cg == null) cg = root.AddComponent<CanvasGroup>();
                cg.blocksRaycasts = false; cg.interactable = false;
                cg.alpha = elemShown ? elemAlpha : held ? 1f : 0f;
            }
            Set(panel, view == PanelView.Expanded);
            Set(minimal, view == PanelView.Minimal);
            Set(note, showNote);
        }

        static void Set(GameObject go, bool on) { if (go != null && go.activeSelf != on) { go.SetActive(on); dirty = true; } }

        // One objective icon everywhere (Nick 2026-12-08): pending = hollow off-white diamond, tracked = solid
        // Accent diamond, complete = green check, failed = red cross. HUD panel, pause page and tactical map.
        static Sprite iconSolid, iconOutline, iconCross;
        internal static void SetIcon(Image img, ObjState s)
        {
            if (iconSolid == null) { iconSolid = ObjArt(true); iconOutline = ObjArt(false); iconCross = Kit.Sprite(MakeCross()); }
            switch (s)
            {
                case ObjState.Tracked: img.sprite = iconSolid; img.color = Theme.Accent; break;
                case ObjState.Complete: img.sprite = Skin.Check(); img.color = Theme.Success; break;
                case ObjState.Failed: img.sprite = iconCross; img.color = Theme.Danger; break;
                default: img.sprite = iconOutline; img.color = Theme.TextPrimary; break;
            }
        }

        static Texture2D MakeCross()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x + 0.5f - 32f, v = y + 0.5f - 32f;
                    float d = Mathf.Min(Mathf.Abs(u - v), Mathf.Abs(u + v)) * 0.7071f;     // distance to either diagonal
                    float a = Mathf.Clamp01(4.5f - d) * Mathf.Clamp01(20f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) + 0.5f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        internal static bool TargetOf(int key, out Vector3 pos)
        {
            pos = Vector3.zero;
            ObjectiveEntry e;
            if (!entryOf.TryGetValue(key, out e) || e == null || !e.hasWorldTarget) return false;
            pos = e.GetTargetWorldPosition();
            return true;
        }

        internal static Color StateColor(ObjState s)
            => s == ObjState.Tracked ? Theme.Accent : s == ObjState.Complete ? Theme.Success : s == ObjState.Failed ? Theme.Danger : Theme.TextSecondary;

        static void Refresh(PanelView view, bool held)
        {
            if (root == null) return;
            var items = tracker.Items;
            progress.text = ObjectiveModel.ProgressText(tracker.Done, items.Count);
            var show = ObjectiveModel.Fit(items, Mathf.Min(maxRows, rows.Length), tracker.TrackedKey);
            string title, detail;
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                bool on = i < show.Count;
                if (r.Go.activeSelf != on) r.Go.SetActive(on);
                if (!on) continue;
                var o = items[show[i]];
                var s = tracker.StateOf(o);
                bool open = s == ObjState.Pending || s == ObjState.Tracked;
                r.Key = o.Key;
                SetIcon(r.Icon, s);
                ObjectiveModel.Parts(fixtureName != null && i == 0 ? fixtureName : o.Text, out title, out detail);
                if (!open) detail = "";   // done: one line is enough
                string dist = open ? ObjectiveModel.DistanceText(o.Distance) : "";
                // The hollow marker already says "not the current one": only the other states get a word here.
                string state = s == ObjState.Pending ? "" : ObjectiveModel.StateWord(s);
                r.Name.fontStyle = s == ObjState.Tracked ? FontStyle.Bold : FontStyle.Normal;
                r.Name.color = open ? Theme.TextPrimary : Theme.TextSecondary;
                float right = (dist.Length > 0 ? DistW : 0f) + (state.Length > 0 ? StateW : 0f);
                r.Name.rectTransform.offsetMax = new Vector2(-right, 0);
                KitFitLabel.SetText(r.Name, title);
                KitFitLabel.SetText(r.Detail, detail);
                if (r.Detail.gameObject.activeSelf != detail.Length > 0) r.Detail.gameObject.SetActive(detail.Length > 0);
                r.Le.preferredHeight = detail.Length > 0 ? RowTwoH : RowH;
                r.Dist.text = dist;
                r.State.text = state; r.State.color = StateColor(s);
                float sx = dist.Length > 0 ? DistW : 0f;
                r.State.rectTransform.offsetMin = new Vector2(-StateW - sx, -RowH); r.State.rectTransform.offsetMax = new Vector2(-sx, 0);
            }
            int more = items.Count - show.Count;
            if (moreRow.activeSelf != more > 0) moreRow.SetActive(more > 0);
            if (more > 0) moreText.text = "+" + more + " more";
            if (footer.activeSelf != held) footer.SetActive(held);

            var t = tracker.Tracked;
            string prog = ObjectiveModel.ProgressText(tracker.Done, items.Count);
            if (t != null)
            {
                SetIcon(minDiamond, ObjState.Tracked);
                ObjectiveModel.Parts(fixtureName ?? t.Text, out title, out detail);
                KitFitLabel.SetText(minName, title);
                KitFitLabel.SetText(minLine, ObjectiveModel.Line(ObjectiveModel.DistanceText(t.Distance), detail, prog));
            }
            else
            {
                bool all = items.Count > 0 && tracker.Done == items.Count;
                SetIcon(minDiamond, all ? ObjState.Complete : ObjState.Pending);
                KitFitLabel.SetText(minName, all ? "All objectives complete" : "No objective tracked");
                KitFitLabel.SetText(minLine, prog);
            }

            var n = tracker.Current;
            if (n != null)
            {
                bool good = n.Kind == NoteKind.Complete || n.Kind == NoteKind.MissionComplete;
                bool bad = n.Kind == NoteKind.Failed || n.Kind == NoteKind.MissionFailed;
                noteCaption.text = ObjectiveModel.Caption(n.Kind);
                noteCaption.color = good ? Theme.Success : bad ? Theme.Danger : Theme.TextSecondary;
                ObjectiveModel.Parts(n.Title, out title, out detail);
                KitFitLabel.SetText(noteTitle, title.Length > 0 ? title : prog);
                string second = n.Kind == NoteKind.New ? detail : "", nextDetail;
                if (n.Next != null) { ObjectiveModel.Parts(n.Next, out second, out nextDetail); second = "Next: " + second; }
                KitFitLabel.SetText(noteNext, second);
                ((RectTransform)note.transform).sizeDelta = new Vector2(NoteW, NoteH + (second.Length > 0 ? NoteNextH : 0f));
            }
        }

        // Lucide Tactical 2.0 (Nick 15 Dec): the library's primary objective (ring + centre dot) replaces the placeholder
        // diamond everywhere; tracked vs pending is the tint (Accent vs TextPrimary) plus CURRENT where text is shown.
        // The diamond stays as the fallback if the art were missing.
        internal static Sprite ObjArt(bool filled) { var sp = Icons.Get(TacticalArt.Art(TacticalArt.Objective)); return sp != null ? sp : Kit.Sprite(MakeDiamond(filled)); }
        // The library backing (the icon grown 7 px of 128) on the same box as the icon; the old diamond backing was
        // drawn 4 px wider (BackingPad) because the diamond had none of its own.
        static Sprite ObjBacking() { var sp = Icons.Get(TacticalArt.Backing(TacticalArt.Art(TacticalArt.Objective))); return sp != null ? sp : Kit.Sprite(MakeDiamond(true)); }

        // Placeholder icon: a diamond, solid or 3 px outline, anti-aliased (fallback; Markers.cs uses its chevron).
        internal static Texture2D DiamondTex(bool filled) => MakeDiamond(filled);
        internal static Texture2D ChevronTex() => MakeChevron();
        static Texture2D MakeDiamond(bool filled)
        {
            const int N = 64; const float c = 31.5f, r = 30f, line = 7f;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Abs(x - c) + Mathf.Abs(y - c);          // L1 distance: a diamond
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    if (!filled) a *= Mathf.Clamp01(d - (r - line) + 0.5f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }
    }

    // Pause menu > OBJECTIVES (v0.55.6, Spec Ops only): every objective, A makes the highlighted one current or untracks it.
    // Tracked = the HUD's language (orange diamond + CURRENT, an approved Accent use), not the green
    // selection mark, so it reads the same here and on the HUD.
    internal class ObjectivesScreen : KitScreen
    {
        public static readonly ObjectivesScreen Instance = new ObjectivesScreen();
        KitList rows;
        Text count;
        readonly List<ObjFact> items = new List<ObjFact>();
        float refreshAt;
        static Sprite solid, outline;

        public static void Show() { if (!Instance.IsOpen) Instance.Open(); }

        protected override void Build()
        {
            TitleText.text = "OBJECTIVES";
            if (solid == null) { solid = Objectives.ObjArt(true); outline = Objectives.ObjArt(false); }
            var col = Kit.Child("List", Body);
            Kit.Fill(col, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(1000, 0));   // one readable column (no wider list token)
            count = Kit.Label(col.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            rows = new KitList(col.transform, "Rows", Tokens.Metrics.CardGap, CreateRow, BindRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));
        }

        public override void OnShown()
        {
            SubText.text = "Paused  ·  " + Screens.PauseInfo();
            Kit.Clear(TabRow);
            Reload();
            int t = items.FindIndex(o => o.Key == Objectives.Tracker.TrackedKey);
            rows.Focus(t >= 0 ? t : 0);
        }

        void Reload()
        {
            var tr = Objectives.Tracker;
            items.Clear(); items.AddRange(tr.Items);
            count.text = "MISSION OBJECTIVES  ·  " + ObjectiveModel.ProgressText(tr.Done, items.Count);
            rows.SetCount(items.Count);
        }

        public override void Tick()
        {
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + 0.5f;
            if (items.Count != Objectives.Tracker.Items.Count) Reload(); else rows.Refresh();
        }

        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Objective", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 76;
            var b = Kit.MakeCard(go, Theme.Interactive);
            var ic = Kit.Child("Icon", go.transform);
            Kit.Fill(ic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, -11), new Vector2(46, 11));
            ic.AddComponent<Image>().raycastTarget = false;
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(64, 0), new Vector2(-170, -6)).name = "Name";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(64, 6), new Vector2(-170, -2)).name = "Sub";
            Kit.Label(go.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-160, 0), new Vector2(-24, 0)).name = "State";
            b.onClick.AddListener(() => { int i = rows.IndexOf(go); if (i >= 0) TrackAt(i); });
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var tr = Objectives.Tracker;
            var o = i < tr.Items.Count ? tr.Items[i] : items[i];
            var s = tr.StateOf(o);
            bool open = s == ObjState.Pending || s == ObjState.Tracked;
            var ic = go.transform.Find("Icon").GetComponent<Image>();
            Objectives.SetIcon(ic, s);
            var name = go.transform.Find("Name").GetComponent<Text>();
            string title, detail;
            ObjectiveModel.Parts(o.Text, out title, out detail);
            name.text = title; name.color = open ? Theme.TextPrimary : Theme.TextSecondary;
            string d = open ? ObjectiveModel.DistanceText(o.Distance) : "";
            go.transform.Find("Sub").GetComponent<Text>().text = open ? ObjectiveModel.Line(d.Length > 0 ? d + " away" : "No location", detail) : ObjectiveModel.Line(o.Failed ? "Failed" : "Done", detail);
            var st = go.transform.Find("State").GetComponent<Text>();
            st.text = ObjectiveModel.StateWord(s); st.color = Objectives.StateColor(s);
        }

        void TrackAt(int i)
        {
            var tr = Objectives.Tracker;
            if (i >= tr.Items.Count) return;
            var o = tr.Items[i];
            if (!Objectives.Toggle(o.Key)) { Toast.Show(o.Completed ? "Already complete" : "Failed objectives can't be tracked"); return; }
            rows.Refresh();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            int i = rows.IndexOf(focus);
            var tr = Objectives.Tracker;
            string a = i >= 0 && i < tr.Items.Count ? ObjectiveModel.TrackPrompt(tr.StateOf(tr.Items[i])) : "";
            if (a.Length > 0) p.Add(new KeyValuePair<string, string>("A", a));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }

    // Mission complete / failed note when the match ends.
    [HarmonyPatch(typeof(VictoryUi), "EndGame", new[] { typeof(int), typeof(bool) })]
    internal static class MissionEndPatch
    {
        static void Postfix(int winner)
        {
            try { Objectives.MissionEnd(winner); } catch (Exception e) { Plugin.Log.LogWarning("Mission end: " + e.Message); }
        }
    }
}
