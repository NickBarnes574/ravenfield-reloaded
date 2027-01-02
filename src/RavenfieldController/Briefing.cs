// Spec Ops deploy briefing (v0.62.0, backlog D10; boards Briefing 1-3 revised from Nick's mockup 2026-12-08).
// Part of the deploy screen (Screens). Only in Spec Ops: the right column shows MISSION OBJECTIVES (the shared
// objective tracker: A tracks), the insertion point and your squad; the score pill becomes MISSION PROGRESS;
// the map hides the flags (Spec Ops never deploys at them) and shows the objectives; the button reads INSERT.
// Reads only the game's own state: ObjectiveUi entries (via Objectives), SpecOpsMode.attackerSpawnPosition and
// attackerActors. Other modes are untouched apart from the LOADOUT PRESETS button under the loadout column.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Tac = RavenfieldController.Theme.Tactical;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        class BriefRow { public Button Btn; public Image Icon; public Text Name, State, Status; public int Key = -1; }

        static GameObject briefRoot, briefIns, briefSquad, progGo, presetsBtn;
        static RawImage presetsGlyph, callsignGlyph;
        static Text briefInsLine, squadTitle, progValue, callsignLine;
        static RectTransform progFill;
        static ScrollRect briefScroll;
        static readonly List<BriefRow> briefRows = new List<BriefRow>();
        static readonly List<Image> briefMarks = new List<Image>();
        static Image briefRing;
        static float briefReadAt;
        static bool briefShown;
        static SpecOpsMode spawnedIn;   // the mission in which the player has been alive (for "down" squad members)

        internal static bool SpecOpsDeploy => deployBuilt && GameModeBase.activeGameMode is SpecOpsMode;

        // 0.85.20.66: the panel is shorter since the loadout strip moved under it (0.82), so the fixed rows were squeezed
        // and their two lines overlapped. Every row is a title over one status line; the list scrolls past what fits.
        const float BriefRowH = 58f, BriefInsH = 56f, BriefSquadH = 88f;
        const int MaxBriefRows = 16;

        // LOADOUT PRESETS: a full-width card at the bottom of the loadout column (Nick 2026-12-08), all modes.
        // UX-04 B2: PRESETS sits at the right end of the YOUR LOADOUT caption row (visual 01), all modes.
        static void BuildPresetsButton(Transform parent, Font font)
        {
            presetsBtn = Make("RF Loadout Presets", parent);
            Kit.MakeCard(presetsBtn, Tac.Card).onClick.AddListener(() => PresetsScreen.Show());
            var g = Make("Glyph", presetsBtn.transform, false);
            Place(g, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(24, 24));
            presetsGlyph = g.AddComponent<RawImage>(); presetsGlyph.raycastTarget = false;
            var lt = Make("Label", presetsBtn.transform, false);
            Stretch((RectTransform)lt.transform, Vector2.zero, Vector2.one, new Vector2(40, 0), new Vector2(-12, 0));
            AddText(lt, font, "PRESETS", TS.SectionLabel, FontStyle.Bold, Tac.Text, TextAnchor.MiddleLeft);
        }

        static void PlacePresetsButton(float l, float g)
        {
            if (presetsBtn == null) return;
            Place(presetsBtn, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-PanelPad, -4), new Vector2(150, 30));
        }

        static void BuildBriefing(Font font)
        {
            if (listPanel == null) return;
            briefRoot = Make("Brief", listPanel.transform, false);
            var vl = briefRoot.AddComponent<VerticalLayoutGroup>();
            vl.spacing = Tokens.Metrics.CardGap; vl.padding = new RectOffset(2, 2, 2, 2);
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            briefRoot.AddComponent<LayoutElement>().flexibleHeight = 1f;

            BuildInfil(font);
            var box = Make("List", briefRoot.transform, false);
            var ble = box.AddComponent<LayoutElement>(); ble.minHeight = BriefRowH; ble.preferredHeight = 0f; ble.flexibleHeight = 1f;
            box.AddComponent<RectMask2D>();
            var bi0 = box.AddComponent<Image>(); bi0.sprite = Flat(); bi0.color = Theme.RaycastOnly;   // catches the scroll wheel
            var content = Make("Content", box.transform, false);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1);
            crt.anchoredPosition = Vector2.zero; crt.sizeDelta = Vector2.zero;
            var cl = content.AddComponent<VerticalLayoutGroup>();
            cl.spacing = SpawnRowGap; cl.padding = new RectOffset(4, 4, 4, 4);   // room for the focus ring, as in the spawn list
            cl.childControlWidth = cl.childControlHeight = true; cl.childForceExpandWidth = true; cl.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            briefScroll = box.AddComponent<ScrollRect>();
            briefScroll.viewport = (RectTransform)box.transform; briefScroll.content = crt; briefScroll.horizontal = false; briefScroll.vertical = true;
            briefScroll.movementType = ScrollRect.MovementType.Clamped; briefScroll.scrollSensitivity = BriefRowH; briefScroll.inertia = false;
            briefRoot.AddComponent<KitScrollCue>().Scroll = briefScroll;   // shows that the list goes on
            for (int i = 0; i < MaxBriefRows; i++) briefRows.Add(MakeBriefRow(i, font, content.transform));

            briefIns = Make("Insertion", briefRoot.transform, false);
            FixedHeight(briefIns, BriefInsH);
            InfoLine(briefIns.transform, font, "Caption", 6, 20, TS.SectionLabel - 2, FontStyle.Bold, Tac.TextSecondary).text = "INSERTION POINT";
            briefInsLine = InfoLine(briefIns.transform, font, "Line", 28, 22, TS.SmallStatus, FontStyle.Normal, Tac.Text);
            KitFitLabel.Attach(briefInsLine);

            // v0.67.7 (board Briefing 4): the squad card is the CALLSIGN card; A / click opens the on-screen keyboard.
            briefSquad = Make("Squad", briefRoot.transform, false);
            FixedHeight(briefSquad, BriefSquadH);
            Kit.MakeCard(briefSquad, Tac.Card).onClick.AddListener(() => Callsign.Edit());
            InfoLine(briefSquad.transform, font, "Caption", 8, 18, TS.SectionLabel - 2, FontStyle.Bold, Tac.TextSecondary).text = "CALLSIGN";
            var eg = Make("Edit Glyph", briefSquad.transform, false);
            Place(eg, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-62, -20), new Vector2(26, 26));
            callsignGlyph = eg.AddComponent<RawImage>(); callsignGlyph.raycastTarget = false;
            var et = Make("Edit", briefSquad.transform, false);
            Place(et, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-16, -20), new Vector2(44, 22));
            AddText(et, font, "Edit", TS.SmallStatus, FontStyle.Normal, Tac.Text, TextAnchor.MiddleRight);
            squadTitle = InfoLine(briefSquad.transform, font, "Title", 28, 28, TS.ItemTitle, FontStyle.Bold, Tac.Text);
            callsignLine = InfoLine(briefSquad.transform, font, "Names", 58, 22, TS.SmallStatus, FontStyle.Normal, Tac.TextSecondary);
            KitFitLabel.Attach(callsignLine);

            // Score pill: MISSION PROGRESS + bar in place of the team names and flag dots.
            if (pill != null)
            {
                progGo = Make("RF Progress", pill.transform, false);
                progGo.transform.SetAsFirstSibling();
                // The pill has no layout group since 0.82.5: place the block itself (it stayed 100 px wide, so the caption and
                // the count overlapped). Caption and count, bar under them, the time below (BriefTick moves it).
                Place(progGo, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(340, 36));
                var cap = Make("Caption", progGo.transform, false);
                Stretch((RectTransform)cap.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -22), Vector2.zero);
                AddText(cap, font, "MISSION PROGRESS", TS.SectionLabel - 2, FontStyle.Bold, Tac.TextSecondary, TextAnchor.MiddleLeft);
                var val = Make("Value", progGo.transform, false);
                Stretch((RectTransform)val.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -22), Vector2.zero);
                progValue = AddText(val, font, "", TS.Body, FontStyle.Bold, Tac.Text, TextAnchor.MiddleRight);
                var bar = Make("Bar", progGo.transform, false);
                Stretch((RectTransform)bar.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 4), new Vector2(0, 10));
                var bi = bar.AddComponent<Image>(); bi.sprite = Flat(); bi.color = Tac.Thumb; bi.raycastTarget = false;
                var fill = Make("Fill", bar.transform, false);
                progFill = (RectTransform)fill.transform;
                Stretch(progFill, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
                var fi = fill.AddComponent<Image>(); fi.sprite = Flat(); fi.color = Theme.Success; fi.raycastTarget = false;
                progGo.SetActive(false);
            }
            briefRoot.SetActive(false);
        }

        static void FixedHeight(GameObject go, float h)
        {
            var le = go.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = h; le.flexibleHeight = 0f;
        }

        static Text InfoLine(Transform parent, Font font, string name, float top, float h, int size, FontStyle style, Color c)
        {
            var g = Make(name, parent, false);
            Stretch((RectTransform)g.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -(top + h)), new Vector2(-18, -top));
            return AddText(g, font, "", size, style, c, TextAnchor.MiddleLeft);
        }

        static BriefRow MakeBriefRow(int i, Font font, Transform parent)
        {
            var r = new BriefRow();
            var go = Make("Objective " + i, parent, false);
            FixedHeight(go, BriefRowH);
            r.Btn = Kit.MakeCard(go, Tac.Card);
            r.Btn.onClick.AddListener(() => { if (r.Key >= 0) Objectives.Toggle(r.Key); });
            var ic = Make("Icon", go.transform, false);
            Place(ic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24, 0), new Vector2(22, 22));
            r.Icon = ic.AddComponent<Image>(); r.Icon.raycastTarget = false;
            var nm = Make("Name", go.transform, false);
            Stretch((RectTransform)nm.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(BriefTextX, -32), new Vector2(-12, -6));
            r.Name = AddText(nm, font, "", TS.Secondary, FontStyle.Bold, Tac.Text, TextAnchor.MiddleLeft);
            KitFitLabel.Attach(r.Name);   // one line, then an ellipsis: never a word on its own
            // Second line: the state word in its color, then distance and details.
            var tg = Make("State", go.transform, false);
            Stretch((RectTransform)tg.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(BriefTextX, 5), new Vector2(BriefTextX + 90, 29));
            r.State = AddText(tg, font, "", TS.SmallStatus, FontStyle.Bold, Tac.TextSecondary, TextAnchor.MiddleLeft);
            var st = Make("Status", go.transform, false);
            Stretch((RectTransform)st.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(BriefTextX, 5), new Vector2(-12, 29));
            r.Status = AddText(st, font, "", TS.SmallStatus, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleLeft);
            KitFitLabel.Attach(r.Status);
            go.SetActive(false);
            return r;
        }

        const float BriefTextX = 44f;

        // Per frame from DeployTick. show = the map column is up (not under the weapon picker).
        static void BriefTick(bool show)
        {
            if (presetsBtn != null)
            {
                if (presetsBtn.activeSelf != !pickerOpen) presetsBtn.SetActive(!pickerOpen);
                bool pad = UiInput.UsingPad;
                var tex = pad ? Glyphs.Get("View") : null;
                if (presetsGlyph.texture != tex) presetsGlyph.texture = tex;
                presetsGlyph.enabled = tex != null;
            }
            bool spec = SpecOpsDeploy;
            if (briefRoot == null) return;
            if (spec != briefShown)
            {
                briefShown = spec;
                briefRoot.SetActive(spec);
                if (listBox != null) listBox.gameObject.SetActive(!spec);
                if (selPanel != null) selPanel.SetActive(!spec);
                SetText(mapCap, spec ? "AREA OF OPERATIONS" : "BATTLEFIELD");
                SetText(spawnCap, spec ? "MISSION OBJECTIVES" : "SPAWN POINTS");
                if (spawnCount != null) spawnCount.gameObject.SetActive(!spec);
                var legend = mapOverlay != null ? mapOverlay.transform.Find("RF Map Legend") : null;
                if (legend != null) legend.gameObject.SetActive(!spec);
                if (pillLeft != null) pillLeft.gameObject.SetActive(!spec);
                if (pillRight != null) pillRight.gameObject.SetActive(!spec);
                if (pillDots != null) pillDots.gameObject.SetActive(!spec);
                if (progGo != null) progGo.SetActive(spec);
                if (pillTime != null) Stretch(pillTime.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(spec ? -100 : -46, spec ? -4 : 0), new Vector2(spec ? 100 : 46, spec ? -40 : -16));
                briefReadAt = 0f;
            }
            if (!spec) { HideBriefMarks(); return; }
            InfilTick();
            var so = GameModeBase.activeGameMode as SpecOpsMode;
            var me = LocalPlayer.actor;
            if (me != null && !me.dead) spawnedIn = so;
            BriefMarks(show);
            if (Time.unscaledTime < briefReadAt) return;
            briefReadAt = Time.unscaledTime + 0.2f;

            // Objectives, in the tracker's order (the game's order); the tracker is updated by Hud.Tick.
            var tr = Objectives.Tracker;
            Vector3 ins = so != null ? so.attackerSpawnPosition : Vector3.zero;
            float nearest = -1f;
            int n = Mathf.Min(tr.Items.Count, MaxBriefRows);
            for (int i = 0; i < briefRows.Count; i++)
            {
                var r = briefRows[i];
                if (r.Btn == null) continue;   // destroyed with an earlier map: never let one dead row stop the briefing
                bool on = i < n;
                if (r.Btn.gameObject.activeSelf != on) r.Btn.gameObject.SetActive(on);
                if (!on) { r.Key = -1; continue; }
                var o = tr.Items[i];
                var s = tr.StateOf(o);
                r.Key = o.Key;
                string name, status;
                ObjectiveModel.Parts(o.Text, out name, out status);
                KitFitLabel.SetText(r.Name, name);
                r.Name.color = o.Completed || o.Failed ? Tac.TextSecondary : Tac.Text;
                Objectives.SetIcon(r.Icon, s);
                Vector3 pos;
                float d = -1f;
                if (so != null && !o.Completed && !o.Failed && Objectives.TargetOf(o.Key, out pos))
                {
                    d = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(ins.x, ins.z));
                    if (nearest < 0f || d < nearest) nearest = d;
                }
                bool open = s == ObjState.Pending || s == ObjState.Tracked;
                string word = s == ObjState.Pending ? "" : ObjectiveModel.StateWord(s);
                if (r.State.text != word)
                {
                    r.State.text = word; r.State.color = Objectives.StateColor(s);
                    var srt = r.Status.rectTransform;
                    srt.offsetMin = new Vector2(BriefTextX + (word.Length > 0 ? r.State.preferredWidth + 8 : 0), srt.offsetMin.y);
                }
                string line = ObjectiveModel.Line(open ? d >= 0f ? ObjectiveModel.DistanceText(d) : status.Length > 0 ? "" : "No location" : "", status);
                KitFitLabel.SetText(r.Status, word.Length > 0 && line.Length > 0 ? "·  " + line : line);
            }
            if (briefInsLine != null) KitFitLabel.SetText(briefInsLine, BriefingModel.InsertionLine(nearest));

            // Squad: the mode's attacker squad minus you. "Down" only once the mission is under way.
            int members = 0, down = 0;
            if (so != null && so.attackerActors != null)
                foreach (var a in so.attackerActors)
                {
                    if (a == null || a == me) continue;
                    bool isDown = spawnedIn == so && a.dead;
                    members++; if (isDown) down++;
                }
            if (SquadPlan.Can) { members = SquadStore.Now.Count; down = 0; }      // before the start: the squad you chose, the game holds room for all
            string cs = Callsign.Effective(so);
            squadTitle.text = cs;
            KitFitLabel.SetText(callsignLine, BriefingModel.CallsignLine(cs, members, down));
            var etex = UiInput.UsingPad ? Glyphs.Get("A") : null;
            if (callsignGlyph.texture != etex) callsignGlyph.texture = etex;
            callsignGlyph.enabled = etex != null;

            if (progValue != null)
            {
                progValue.text = BriefingModel.Progress(tr.Done, tr.Items.Count);
                progFill.anchorMax = new Vector2(BriefingModel.ProgressFraction(tr.Done, tr.Items.Count), 1f);
            }
        }

        static void SetText(RectTransform cap, string s)
        {
            var t = cap != null ? cap.GetComponent<Text>() : null;
            if (t != null && t.text != s) t.text = s;
        }

        // Objective icons on the minimap (same icons as the HUD and tactical map) and a ring on the focused one.
        static void BriefMarks(bool show)
        {
            var mm = MinimapUi.instance;
            var map = mm != null && mm.minimap != null ? mm.minimap.rectTransform : null;
            var tr = Objectives.Tracker;
            int used = 0;
            BriefRow focused = null;
            var f = MenuNav.CurrentFocus;
            foreach (var r in briefRows) if (r.Btn != null && f == r.Btn.gameObject) focused = r;
            if (map != null && show)
            {
                float m = 1f / Mathf.Max(1f, zoomCur);
                foreach (var o in tr.Items)
                {
                    Vector3 pos;
                    if (!Objectives.TargetOf(o.Key, out pos)) continue;
                    if (used >= briefMarks.Count)
                    {
                        var go = Make("RF Objective Mark", map, true);
                        var img = go.AddComponent<Image>(); img.raycastTarget = false;
                        briefMarks.Add(img);
                    }
                    var mk = briefMarks[used++];
                    var rt = mk.rectTransform;
                    if (rt.parent != map) rt.SetParent(map, false);
                    Vector2 nrm = MinimapCamera.WorldToNormalizedPosition(pos);
                    rt.anchorMin = rt.anchorMax = nrm; rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(26, 26); rt.anchoredPosition = Vector2.zero;
                    rt.localScale = new Vector3(m, m, 1f);
                    Objectives.SetIcon(mk, tr.StateOf(o));
                    if (!mk.gameObject.activeSelf) mk.gameObject.SetActive(true);
                    if (focused != null && focused.Key == o.Key)
                    {
                        if (briefRing == null)
                        {
                            var rg = Make("RF Objective Focus", map, true);
                            briefRing = rg.AddComponent<Image>(); briefRing.sprite = Kit.RingSprite(2f); briefRing.type = Image.Type.Sliced;
                            briefRing.color = Tac.Text; briefRing.raycastTarget = false;
                        }
                        var rr = briefRing.rectTransform;
                        if (rr.parent != map) rr.SetParent(map, false);
                        rr.anchorMin = rr.anchorMax = nrm; rr.pivot = new Vector2(0.5f, 0.5f);
                        rr.sizeDelta = new Vector2(44, 44); rr.anchoredPosition = Vector2.zero; rr.localScale = new Vector3(m, m, 1f);
                        rr.SetAsLastSibling();
                    }
                }
            }
            for (int i = used; i < briefMarks.Count; i++) if (briefMarks[i] != null && briefMarks[i].gameObject.activeSelf) briefMarks[i].gameObject.SetActive(false);
            if (briefRing != null)
            {
                bool ringOn = map != null && show && focused != null && focused.Key >= 0 && used > 0 && Objectives.TargetOf(focused.Key, out _);
                if (briefRing.gameObject.activeSelf != ringOn) briefRing.gameObject.SetActive(ringOn);
            }
        }

        static void HideBriefMarks()
        {
            foreach (var mk in briefMarks) if (mk != null && mk.gameObject.activeSelf) mk.gameObject.SetActive(false);
            if (briefRing != null && briefRing.gameObject.activeSelf) briefRing.gameObject.SetActive(false);
        }

        internal static bool BriefRowFocused
        {
            get
            {
                var f = MenuNav.CurrentFocus;
                if (f == null || !briefShown) return false;
                foreach (var r in briefRows) if (r.Btn != null && r.Btn.gameObject == f) return true;
                return false;
            }
        }

        internal static bool CallsignFocused => briefShown && briefSquad != null && MenuNav.CurrentFocus == briefSquad;

        // Y on the pad (Screens.DeploySpawnFocus): the tracked objective, else the first one.
        static GameObject BriefFocus()
        {
            var way = InfilFocus(); if (way != null) return way;
            var tr = Objectives.Tracker;
            foreach (var r in briefRows) if (r.Key >= 0 && r.Key == tr.TrackedKey && r.Btn.gameObject.activeInHierarchy) return r.Btn.gameObject;
            foreach (var r in briefRows) if (r.Key >= 0 && r.Btn.gameObject.activeInHierarchy) return r.Btn.gameObject;
            return null;
        }

        static void BriefReset()
        {
            briefRoot = briefIns = briefSquad = progGo = presetsBtn = null;
            presetsGlyph = callsignGlyph = null; briefInsLine = squadTitle = progValue = callsignLine = null; progFill = null; briefScroll = null;
            briefRows.Clear();
            foreach (var mk in briefMarks) if (mk != null) Object.Destroy(mk.gameObject);
            briefMarks.Clear();
            if (briefRing != null) Object.Destroy(briefRing.gameObject);
            briefRing = null; briefShown = false; briefReadAt = 0f;
        }
    }
}
