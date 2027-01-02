// Rebuilt game screens (Interface.RebuiltScreens): the pause menu becomes a full-height side panel
// with a title, match info and large icon buttons; the loadout/deploy screen gets slot captions,
// a title and an accent DEPLOY button; Options gets a dark backdrop in game. The game's own
// buttons are kept and only moved/restyled, so every click still runs the game's code (and mouse,
// keyboard and the controller menu navigation all keep working). Turning it off restores the layout.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        // ---------- saved state ----------
        class RtState { public RectTransform rt; public Vector2 aMin, aMax, pivot, pos, size; }
        class TextState { public Text t; public TextAnchor align; public int size; public FontStyle style; public Color color; public Vector2 offMin, offMax; public bool enabled, bestFit; }
        class GfxState { public Graphic g; public Color color; public bool enabled; }
        class SelState { public Selectable s; public ColorBlock colors; }
        static readonly Dictionary<int, RtState> rts = new Dictionary<int, RtState>();
        static readonly Dictionary<int, TextState> texts = new Dictionary<int, TextState>();
        static readonly Dictionary<int, GfxState> gfx = new Dictionary<int, GfxState>();
        static readonly Dictionary<int, SelState> sels = new Dictionary<int, SelState>();
        class BehState { public Behaviour b; public bool enabled; }
        class FitState { public AspectRatioFitter f; public AspectRatioFitter.AspectMode mode; public float ratio; }
        static readonly Dictionary<int, BehState> behs = new Dictionary<int, BehState>();
        static readonly Dictionary<int, FitState> fits = new Dictionary<int, FitState>();
        static readonly List<Transform> scaled = new List<Transform>();
        static void SaveBeh(Behaviour b) { int id = b.GetInstanceID(); if (!behs.ContainsKey(id)) behs[id] = new BehState { b = b, enabled = b.enabled }; }
        static void SaveFit(AspectRatioFitter f) { int id = f.GetInstanceID(); if (!fits.ContainsKey(id)) fits[id] = new FitState { f = f, mode = f.aspectMode, ratio = f.aspectRatio }; }
        static readonly List<GameObject> created = new List<GameObject>();
        static readonly List<Component> added = new List<Component>();
        static VerticalLayoutGroup vlg; static bool vlgCW, vlgCH, vlgFW, vlgFH; static float vlgSpacing; static RectOffset vlgPad;

        class ParentState { public Transform t, parent; public int index; }
        static readonly List<ParentState> parents = new List<ParentState>();
        static void SaveParent(Transform t) { foreach (var p in parents) if (p.t == t) return; parents.Add(new ParentState { t = t, parent = t.parent, index = t.GetSiblingIndex() }); }

        static void SaveRt(RectTransform rt) { int id = rt.GetInstanceID(); if (!rts.ContainsKey(id)) rts[id] = new RtState { rt = rt, aMin = rt.anchorMin, aMax = rt.anchorMax, pivot = rt.pivot, pos = rt.anchoredPosition, size = rt.sizeDelta }; }
        static void SaveText(Text t) { int id = t.GetInstanceID(); if (!texts.ContainsKey(id)) texts[id] = new TextState { t = t, align = t.alignment, size = t.fontSize, style = t.fontStyle, color = t.color, offMin = t.rectTransform.offsetMin, offMax = t.rectTransform.offsetMax, enabled = t.enabled, bestFit = t.resizeTextForBestFit }; }
        static void SaveGfx(Graphic g) { int id = g.GetInstanceID(); if (!gfx.ContainsKey(id)) gfx[id] = new GfxState { g = g, color = g.color, enabled = g.enabled }; }
        static void SaveSel(Selectable s) { int id = s.GetInstanceID(); if (!sels.ContainsKey(id)) sels[id] = new SelState { s = s, colors = s.colors }; }

        public static void RestoreAll()
        {
            foreach (var go in created) if (go != null) Object.Destroy(go);
            foreach (var c in added) if (c != null) Object.Destroy(c);
            for (int i = parents.Count - 1; i >= 0; i--) { var ps = parents[i]; if (ps.t != null && ps.parent != null) { ps.t.SetParent(ps.parent, false); ps.t.SetSiblingIndex(ps.index); } }
            parents.Clear();
            foreach (var st in texts.Values) if (st.t != null) { st.t.alignment = st.align; st.t.fontSize = st.size; st.t.fontStyle = st.style; st.t.color = st.color; st.t.rectTransform.offsetMin = st.offMin; st.t.rectTransform.offsetMax = st.offMax; st.t.enabled = st.enabled; st.t.resizeTextForBestFit = st.bestFit; }
            foreach (var st in rts.Values) if (st.rt != null) { st.rt.anchorMin = st.aMin; st.rt.anchorMax = st.aMax; st.rt.pivot = st.pivot; st.rt.anchoredPosition = st.pos; st.rt.sizeDelta = st.size; }
            foreach (var st in gfx.Values) if (st.g != null) { st.g.color = st.color; st.g.enabled = st.enabled; }
            foreach (var st in sels.Values) if (st.s != null) st.s.colors = st.colors;
            foreach (var st in behs.Values) if (st.b != null) st.b.enabled = st.enabled;
            foreach (var st in fits.Values) if (st.f != null) { st.f.aspectMode = st.mode; st.f.aspectRatio = st.ratio; }
            foreach (var t in scaled) if (t != null) t.localScale = Vector3.one;
            behs.Clear(); fits.Clear(); scaled.Clear(); DeployReset(); pauseScale.Restore();
            if (vlg != null) { vlg.childControlWidth = vlgCW; vlg.childControlHeight = vlgCH; vlg.childForceExpandWidth = vlgFW; vlg.childForceExpandHeight = vlgFH; vlg.spacing = vlgSpacing; vlg.padding = vlgPad; }
            created.Clear(); added.Clear(); texts.Clear(); rts.Clear(); gfx.Clear(); sels.Clear();
            vlg = null; pauseRoot = null; pauseGroup = null; pauseSub = null; pauseHousing = null; loadoutCanvas = null; optionsBg = null;
            layoutTicks = 0;
        }

        // ---------- helpers ----------
        static GameObject Make(string name, Transform parent, bool track = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            if (track) created.Add(go);
            return go;
        }

        static RectTransform Place(GameObject go, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        static Image AddImage(GameObject go, Color c, bool rounded)
        {
            var img = go.AddComponent<Image>();
            if (rounded) { Kit.Round(img, Kit.Radius.Control); }
            else img.sprite = Flat();   // named sprite: Skin rounds plain sprite-less panels (the pause scrim got round screen corners)
            img.color = c; img.raycastTarget = false;
            return img;
        }

        static Text AddText(GameObject go, Font font, string s, int size, FontStyle style, Color c, TextAnchor align)
        {
            var t = go.AddComponent<Text>();
            t.font = font; t.text = s; t.fontSize = size; t.fontStyle = style; t.color = c; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (style == FontStyle.Bold && size >= TS.Heading) TitleFont.Apply(t);
            return t;
        }

        static Font FontOf(Component root)
        {
            var t = root.GetComponentInChildren<Text>(true);
            return t != null && t.font != null ? t.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        // ---------- per frame ----------
        public static void Tick()
        {
            if (!Skin.RebuiltScreens) return;
            try { Pause(); } catch (System.Exception e) { Fail("pause", e); }
            try { Loadout(); } catch (System.Exception e) { Fail("loadout", e); }
            try { OptionsBackdrop(); } catch (System.Exception e) { Fail("options", e); }
        }

        static readonly HashSet<string> failed = new HashSet<string>();
        static void Fail(string what, System.Exception e)
        {
            if (failed.Add(what)) Plugin.Log.LogWarning("Rebuilt " + what + " screen error: " + e);
        }

        // ---------- pause ----------
        static GameObject pauseRoot;
        // The rebuilt pause panel (with its own prompt footer) is on screen: MenuNav draws no second hint bar (UX-01).
        public static bool PauseFooterShown => pauseRoot != null && pauseRoot.activeInHierarchy;
        // The dark scrim over the game while paused; Pause > CAMERA clears it so the live view is true (CAM-5).
        public static Image PauseScrimImage;
        public static void ShowPauseScrim(bool on) { if (PauseScrimImage != null) PauseScrimImage.color = on ? Theme.PauseScrim : Theme.Clear; }
        internal static RectTransform PauseSidePanel;   // the CONTROLS reference sits right of it (v0.67.4)
        static HudHousing pauseHousing;
        static CanvasGroup pauseGroup;
        static Text pauseSub;
        static int layoutTicks;
        static float pauseIdleAt; static bool pauseWasOpen;
        const float PanelW = 400f, LabelX = 62f;   // the glass: fits the longest label at TS.ItemTitle beside its icon (icons again since 0.85.20.78)
        const float GroupGap = Tokens.Space.XL;   // v0.67.3 board Ref 1: gap between button groups
        static GameObject[] pauseGaps, pauseCaptions;
        static Text[] pauseCaptionText;
        const float CaptionH = 26f;   // one TS.SectionLabel line, as the other section captions (THIS MATCH)
        // UX-V01c: "SANDBOX  ·  <why it is off>" (null note = just the section name).
        internal static void SetPauseSectionNote(int group, string note)
        {
            if (pauseCaptionText == null || group < 0 || group >= pauseCaptionText.Length || pauseCaptionText[group] == null) return;
            var sec = PauseModel.Section(group) ?? "";
            if (pauseCaptionText[group].text != sec) pauseCaptionText[group].text = sec;
            // The reason is a normal sentence beside the caption, cut with an ellipsis inside the sidebar (it ran out of it in capitals).
            var t = pauseCaptionNote[group];
            if (t == null) return;
            t.rectTransform.offsetMin = new Vector2(Tokens.Space.XL + pauseCaptionText[group].preferredWidth + Tokens.Space.M, 0);
            KitFitLabel.SetText(t, note ?? "");
        }
        static Text[] pauseCaptionNote;
        static readonly ScreenScale pauseScale = new ScreenScale("Pause", "pause canvas");
        const float BtnH = Tokens.Metrics.SettingsRowHeight, BtnGap = 0f;   // rows on the housing's glass, a hairline between them
        const float PauseEdge = 41f, PauseHead = 134f, PauseFooterH = 68f, BtnMinH = 48f;   // the housing's distance from the screen's upper edge, title block, prompt row, the kit's minimum control height
        const float PauseTop = PauseEdge + 25f + PauseHead;   // where the list starts (25 = the housing's title band)
        static float pauseBtnH;
        const float PauseInset = Tokens.Metrics.PageInset;

        // An entry's hairline and icon. Also for entries cloned from a styled one, which bring a copy of its icon.
        static void PauseRow(Transform entry)
        {
            var b = entry.GetComponent<Button>();
            if (b == null) return;
            if (entry.Find("RF Hairline") == null)
            {
                var hair = Make("RF Hairline", entry);
                Place(hair, Vector2.zero, new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(-12, 1));
                AddImage(hair, Theme.Divider, false);
            }
            var t = entry.Find("RF Icon");
            if (t == null)
            {
                var ig = Make("RF Icon", entry);
                t = Place(ig, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(Tokens.Space.XL, 0), new Vector2(24, 24));
                ig.AddComponent<Image>().raycastTarget = false;
            }
            var img = t.GetComponent<Image>();
            string id = PauseModel.Icon(PauseLabels.Key(b));
            var pic = id != null ? Icons.Get(id) : null;
            if (img.sprite != pic) img.sprite = pic;
            img.enabled = pic != null;
            // Bright on the highlighted entry, dimmed on one that can't be used now.
            img.color = !b.interactable ? Theme.TextDisabled : MenuNav.CurrentFocus == entry.gameObject ? Theme.TextPrimary : Theme.TextSecondary;
        }

        static void Pause()
        {
            var ui = IngameMenuUi.instance;
            // Built while still hidden, so the pause menu never shows in the old layout first.
            if (ui == null || ui.canvas == null || ui.pauseMenuContainer == null) return;
            var container = ui.pauseMenuContainer.transform as RectTransform;
            var font = FontOf(container);

            if (pauseRoot == null)
            {
                // The game draws this canvas at a constant pixel size: at 1280x720 the menu came out 1.5 times too large and its
                // buttons covered the footer prompts. Scale it with the screen height like every other Reloaded screen.
                pauseScale.Apply(ui.canvas);
                // Backdrop + side panel behind the buttons.
                pauseRoot = Make("RF Pause", ui.canvas.transform);
                pauseRoot.transform.SetAsFirstSibling();
                Place(pauseRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                pauseGroup = pauseRoot.AddComponent<CanvasGroup>();
                pauseGroup.blocksRaycasts = false; pauseGroup.interactable = false;
                PauseScrimImage = AddImage(pauseRoot, Theme.PauseScrim, false); PauseScrimImage.raycastTarget = true;   // the screen behind gets no hover or clicks (v0.61.1)

                var housing = HudHousing.Make("Side Panel", pauseRoot.transform, HousingKind.Housing, new Vector2(0, 1), new Vector2(PauseInset - HudFrameModel.Left(HousingKind.Housing), -PauseEdge),
                    Theme.Alpha(Theme.Background, Tokens.Opacity.MenuGlass), "RELOADED " + Plugin.Version);
                pauseHousing = housing; PauseSidePanel = housing.Rt;
                var side = housing.Face.gameObject;

                var title = Make("Title", side.transform, false);
                Place(title, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Tokens.Space.XL, -18), new Vector2(PanelW - 2 * Tokens.Space.XL, 60));
                AddText(title, font, "PAUSED", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft);
                // No accent bar under titles (design system: no decorative accents).
                var sub = Make("Subtitle", side.transform, false);
                Place(sub, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Tokens.Space.XL, -84), new Vector2(PanelW - 2 * Tokens.Space.XL, 30));
                pauseSub = AddText(sub, font, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
                KitFitLabel.Attach(pauseSub);   // long Workshop map names stay inside the panel

                var prompts = Make("Footer Prompts", side.transform, false);
                Place(prompts, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(Tokens.Space.L, 18), new Vector2(PanelW - 2 * Tokens.Space.L, 30));
                var pl = prompts.AddComponent<HorizontalLayoutGroup>(); pl.spacing = Tokens.Space.L; pl.childAlignment = TextAnchor.MiddleLeft;
                pl.childControlWidth = pl.childControlHeight = true; pl.childForceExpandWidth = pl.childForceExpandHeight = false;
                Kit.Prompt((RectTransform)prompts.transform, "A|Enter", "Select", false);
                Kit.Prompt((RectTransform)prompts.transform, "B|Esc", "Resume", false);
                Kit.Prompt((RectTransform)prompts.transform, "View|None", "Settings", false);
                Hud.PausePanels.Build(pauseRoot.transform, PauseInset - HudFrameModel.Left(HousingKind.Housing) + HudFrameModel.Width(HousingKind.Housing, PanelW) + Tokens.Space.L, PauseEdge);

                // The game's own container: moved into the panel, buttons enlarged with icons.
                SaveRt(container);
                var cimg = container.GetComponent<Image>();
                if (cimg != null) { SaveGfx(cimg); cimg.color = Theme.Clear; }
                vlg = container.GetComponent<VerticalLayoutGroup>();
                if (vlg != null)
                {
                    vlgCW = vlg.childControlWidth; vlgCH = vlg.childControlHeight; vlgFW = vlg.childForceExpandWidth; vlgFH = vlg.childForceExpandHeight;
                    vlgSpacing = vlg.spacing; vlgPad = vlg.padding;
                    vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
                    vlg.spacing = BtnGap; vlg.padding = new RectOffset(0, 0, 0, 0);
                }
                foreach (Transform child in container)
                {
                    var btn = child.GetComponent<Button>();
                    if (btn == null) continue;
                    var le = child.gameObject.AddComponent<LayoutElement>();
                    le.minHeight = le.preferredHeight = BtnH;
                    added.Add(le);
                    SaveSel(btn);
                    var cb = btn.colors;
                    cb.normalColor = Theme.Clear;      // rows on the glass, like every list in the menus
                    cb.highlightedColor = Theme.InteractiveSelected;
                    cb.selectedColor = cb.highlightedColor;
                    cb.pressedColor = Theme.Thumbnail;
                    cb.disabledColor = Theme.Clear;    // its label and icon are dimmed below
                    cb.colorMultiplier = 1f;
                    btn.colors = cb;
                    if (btn.targetGraphic is Image bi) { SaveGfx(bi); bi.color = Color.white; }
                    var label = child.GetComponentInChildren<Text>(true);
                    if (label != null)
                    {
                        SaveText(label);
                        if (label.text.Trim().ToUpperInvariant() == "SHUTDOWN") label.text = "QUIT GAME";
                        label.alignment = TextAnchor.MiddleLeft;
                        label.resizeTextForBestFit = false;
                        label.fontSize = TS.ItemTitle;
                        label.rectTransform.offsetMin = new Vector2(LabelX, label.rectTransform.offsetMin.y);
                        label.rectTransform.offsetMax = new Vector2(-16, label.rectTransform.offsetMax.y);
                    }
                }
                pauseGaps = new GameObject[PauseModel.GroupCount - 1];
                for (int g = 0; g < pauseGaps.Length; g++)
                {
                    pauseGaps[g] = Make("RF Group Gap " + (g + 1), container, false);
                    var gle = pauseGaps[g].AddComponent<LayoutElement>(); gle.minHeight = gle.preferredHeight = GroupGap - BtnGap;
                    added.Add(gle);
                }
                // UX-V01c: a caption above a group that has a registered section (SANDBOX); its note says why it is off.
                pauseCaptions = new GameObject[PauseModel.GroupCount]; pauseCaptionText = new Text[PauseModel.GroupCount]; pauseCaptionNote = new Text[PauseModel.GroupCount];
                for (int g = 0; g < PauseModel.GroupCount; g++)
                {
                    var sec = PauseModel.Section(g);
                    if (sec == null) continue;
                    pauseCaptions[g] = Make("RF Section " + sec, container);   // tracked: RestoreAll removes it with its text
                    var cle = pauseCaptions[g].AddComponent<LayoutElement>(); cle.minHeight = cle.preferredHeight = CaptionH;
                    added.Add(cle);
                    var cl = Make("Label", pauseCaptions[g].transform, false);
                    Place(cl, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2 * Tokens.Space.XL, 0));
                    pauseCaptionText[g] = AddText(cl, font, sec, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft);
                    var cn = Make("Note", pauseCaptions[g].transform, false);
                    var crt = (RectTransform)cn.transform; crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = Vector2.zero; crt.offsetMax = new Vector2(-Tokens.Space.XL, 0);
                    pauseCaptionNote[g] = AddText(cn, font, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerRight);
                    KitFitLabel.Attach(pauseCaptionNote[g]);
                }
                layoutTicks = 0; pauseBtnH = -1f;   // apply the height once after a rebuild
            }

            // PERF-2 (LightMenuScans): while the pause menu is closed, keep its layout fresh 4 times a second
            // instead of every frame; it runs every frame again from the frame it opens (and once as it closes).
            bool pauseOpen = IngameMenuUi.IsOpen();
            if (PerfFixes.LightMenus && !pauseOpen && !pauseWasOpen && layoutTicks > 30 && Time.unscaledTime < pauseIdleAt) return;
            pauseIdleAt = Time.unscaledTime + 0.25f;
            pauseWasOpen = pauseOpen;

            // Layout every frame (the game re-enables things, the mod button is added later).
            int n = PauseOrder.Apply(container, pauseGaps, pauseCaptions);
            container.anchorMin = container.anchorMax = new Vector2(0, 1);
            container.pivot = new Vector2(0, 1);
            container.anchoredPosition = new Vector2(PauseInset, -PauseTop);
            foreach (Transform child in container) PauseRow(child);
            int gaps = 0; if (pauseGaps != null) foreach (var gp in pauseGaps) if (gp != null && gp.activeSelf) gaps++;
            int caps = 0; if (pauseCaptions != null) foreach (var cp in pauseCaptions) if (cp != null && cp.activeSelf) caps++;
            // The list ends above the footer: with many entries the buttons get shorter, never below the minimum control height.
            float rest = Mathf.Max(0, n + gaps + caps - 1) * BtnGap + gaps * (GroupGap - BtnGap) + caps * CaptionH;
            float room = ((RectTransform)ui.canvas.transform).rect.height - PauseTop - PauseFooterH - HudFrameModel.Bottom(HousingKind.Housing) - PauseEdge;
            float bh = n > 0 ? Mathf.Clamp(Mathf.Floor((room - rest) / n), BtnMinH, BtnH) : BtnH;
            if (!Mathf.Approximately(bh, pauseBtnH))
            {
                pauseBtnH = bh;
                foreach (Transform child in container)
                {
                    // Every entry, also the ones we cloned from another button (their copied height isn't in `added`).
                    if (child.GetComponent<Button>() == null) continue;
                    foreach (var ble in child.GetComponents<LayoutElement>()) ble.minHeight = ble.preferredHeight = bh;
                }
            }
            container.sizeDelta = new Vector2(PanelW, n * bh + rest);
            pauseHousing.Size(PanelW, PauseHead + n * bh + rest + PauseFooterH);
            // A button added after the rebuild (mod settings) gets the same treatment on the next rebuild.
            if (layoutTicks++ == 30 && NeedsRestyle(container)) { RestoreAll(); return; }

            PauseLabels.Tick(container);
            if (pauseSub != null && pauseSub.text.Length == 0) pauseSub.text = MatchInfo();

            // Hide behind Options / Mod Settings so they don't show through.
            // Any full-screen Reloaded screen opened from pause (Settings, Objectives) covers it; modal ones
            // (confirmations) dim it instead. The pause canvas sorts above Kit screens, so it must hide.
            bool covered = (Options.instance != null && Options.IsOpen()) || SettingsTab.StandaloneOpen || Kit.AnyFullScreenOpen;
            pauseGroup.alpha = covered ? 0f : 1f;
            Hud.PausePanels.Tick(IngameMenuUi.IsOpen() && !Kit.AnyOpen && !covered);   // CONTROLS and CAMERA open beside the menu
            pauseGroup.blocksRaycasts = IngameMenuUi.IsOpen() && !covered;
            var cg = container.GetComponent<CanvasGroup>();
            if (cg == null) { cg = container.gameObject.AddComponent<CanvasGroup>(); added.Add(cg); }
            cg.alpha = covered ? 0f : 1f;
            cg.interactable = cg.blocksRaycasts = !covered;
        }

        internal static string PauseInfo() => MatchInfo();

        static bool NeedsRestyle(Transform container)
        {
            foreach (Transform child in container)
                if (child.GetComponent<Button>() != null && child.GetComponent<LayoutElement>() == null) return true;
            return false;
        }

        static string IconFor(string name, string label)
        {
            string s = (name + " " + label).ToLowerInvariant();
            if (s.Contains("resume")) return "resume";
            if (s.Contains("restart")) return "restart";
            if (s.Contains("objective")) return "flag";
            if (s.Contains("mod settings")) return "mod";
            if (s.Contains("settings")) return "options";
            if (s.Contains("option")) return "options";
            if (s.Contains("editor")) return "editor";
            if (s.Contains("surrender")) return "flag";
            if (s.Contains("shutdown") || s.Contains("quit button") || s.Contains("quit game")) return "quit";
            if (s.Contains("menu")) return "menu";
            return "resume";
        }

        static string MatchInfo()
        {
            try
            {
                var p = GameManager.GameParameters();
                string mode = p != null && p.gameMode != null ? p.gameMode.name : "";
                string map = GameManager.instance != null && GameManager.instance.lastMapEntry != null
                    ? Lookup.MapName(GameManager.instance.lastMapEntry) : "";
                string pl = MapLists.Running ? "  ·  " + MapLists.Status() : "";
                if (mode.Length > 0 && map.Length > 0) return mode + "  ·  " + map + pl;
                return mode + map + pl;
            }
            catch { return ""; }
        }

        // ---------- loadout / deploy ----------
        static Canvas loadoutCanvas;
        static float loadoutIdleAt; static bool loadoutWasOpen;
        static readonly string[][] Slots =
        {
            new[] { "Primary Button", "PRIMARY" }, new[] { "Secondary Button", "SECONDARY" },
            new[] { "Gear 1 Button", "GEAR" }, new[] { "Gear 2 Button", "GEAR" }, new[] { "Gear 3 Button", "GEAR" },
            new[] { "Large Gear 1 Button", "LARGE GEAR" }, new[] { "Large Gear 2 Button", "LARGE GEAR" }, new[] { "Large Gear 3 Button", "LARGE GEAR" },
        };

        static void Loadout()
        {
            if (LoadoutUi.instance == null) return;
            var cv = LoadoutUi.instance.GetComponent<Canvas>();
            if (cv == null) return;
            if (loadoutCanvas == cv)
            {
                // PERF-2 (LightMenuScans): while the deploy screen is closed (in play), tick it 4 times a second;
                // every frame again from the frame it opens, and once as it closes.
                bool open = LoadoutUi.IsOpen();
                if (PerfFixes.LightMenus && !open && !loadoutWasOpen && Time.unscaledTime < loadoutIdleAt) return;
                loadoutIdleAt = Time.unscaledTime + 0.25f;
                loadoutWasOpen = open;
                UpdateDeployGlyph(); UpdateHeader(); DeployTick(); return;
            }
            loadoutWasOpen = true;   // a new map: tick the first frames whatever the state
            // A new loadout canvas = a new map. The deploy state still points at the last map's (destroyed) objects:
            // start clean, or the Spec Ops briefing keeps ticking dead rows (bug: battle map -> Spec Ops in a map list).
            DeployReset();
            loadoutCanvas = cv;
            header.Clear();
            var font = FontOf(cv);

            // Title, top left.
            var title = Make("RF Loadout Title", cv.transform);
            Place(title, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(64, -48), new Vector2(700, 64));
            header.Add(title);
            loadoutTitle = AddText(title, font, "LOADOUT", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft);
            var bar = Make("RF Loadout Accent", cv.transform);
            Place(bar, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(66, -118), new Vector2(64, 5));
            header.Add(bar);
            AddImage(bar, Skin.Accent, true);
            var sub = Make("RF Loadout Sub", cv.transform);
            Place(sub, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(64, -134), new Vector2(900, 30));
            header.Add(sub);
            loadoutSub = AddText(sub, font, "Pick your weapons, choose a spawn point on the map, then deploy.", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);

            // Slot captions in place of the dim slot numbers.
            foreach (var slot in Slots)
            {
                var t = FindDeep(cv.transform, slot[0]);
                if (t == null) continue;
                var num = t.Find("Number")?.GetComponent<Text>();
                string key = num != null ? num.text : "";
                if (num != null) { SaveText(num); num.enabled = false; }
                var cap = Make("RF Caption", t);
                Place(cap, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -12), new Vector2(260, 24));
                AddText(cap, font, slot[1] + (key.Length > 0 ? "   " + key : ""), TS.SectionLabel, FontStyle.Bold, Skin.Accent, TextAnchor.UpperLeft);
                var name = t.Find("Text")?.GetComponent<Text>();
                if (name != null) { SaveText(name); name.fontStyle = FontStyle.Bold; }
            }

            // Accent DEPLOY button with dark text.
            var deploy = FindDeep(cv.transform, "Deploy Button");
            if (deploy != null && deploy.GetComponent<Button>() is Button db)
            {
                SaveSel(db);
                var cb = db.colors;
                cb.normalColor = Skin.Accent;
                cb.highlightedColor = Skin.Accent;   // bright fill keeps its color; focus is the primary ring (spec 6.1.2)
                cb.selectedColor = cb.highlightedColor;
                cb.pressedColor = Color.Lerp(Skin.Accent, Color.black, 0.25f);
                cb.colorMultiplier = 1f;
                db.colors = cb;
                if (db.targetGraphic is Image di) { SaveGfx(di); di.color = Color.white; }
                var lbl = deploy.GetComponentInChildren<Text>(true);
                if (lbl != null) { SaveText(lbl); lbl.color = Theme.OnAccent; lbl.fontStyle = FontStyle.Bold; }
                var g = Make("RF Start Glyph", deploy);
                Place(g, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(38, 38));
                var raw = g.AddComponent<RawImage>(); raw.raycastTarget = false;
                deployGlyph = raw;
                UpdateDeployGlyph();
            }
            if (deployLayout == null || deployLayout.Value) DeployBuild(cv, font);
        }

        // The header belongs to the loadout screen only: hide it while a weapon picker covers it.
        static readonly List<GameObject> header = new List<GameObject>();
        static float pickerCheckAt; static bool pickerOpen;
        static WeaponSelectionUi[] pickers;
        internal static bool DeployPickerOpen => pickerOpen;
        static void UpdateHeader()
        {
            if (Time.unscaledTime >= pickerCheckAt)
            {
                pickerCheckAt = Time.unscaledTime + 0.2f;
                pickerOpen = false;
                // PERF-2 (LightMenuScans): searching every object in a match scene costs 5-10 ms (R3: most of the
                // hidden deploy screen's cost). Closed deploy screen = no picker; open = the loadout's three pickers
                // (the only ones the game makes; Reloaded's extra slots reuse the gear picker).
                if (PerfFixes.LightMenus)
                {
                    if (!LoadoutUi.IsOpen()) { foreach (var go in header) if (go != null && !go.activeSelf) go.SetActive(true); return; }
                    var lo = LoadoutUi.instance;
                    if (pickers == null) pickers = new WeaponSelectionUi[3];
                    pickers[0] = lo.primaryWeaponSelection; pickers[1] = lo.secondaryWeaponSelection; pickers[2] = lo.gearWeaponSelection;
                }
                foreach (var w in PerfFixes.LightMenus ? pickers : Object.FindObjectsOfType<WeaponSelectionUi>())
                {
                    if (w == null) continue;
                    var c = w.GetComponent<Canvas>();
                    if (c != null && c.enabled && w.gameObject.activeInHierarchy) { pickerOpen = true; break; }
                }
            }
            foreach (var go in header) if (go != null && go.activeSelf == pickerOpen) go.SetActive(!pickerOpen);
        }

        static Text loadoutTitle, loadoutSub;
        static RawImage deployGlyph;
        static void UpdateDeployGlyph()
        {
            if (deployGlyph == null) return;
            var t = Glyphs.Device != PromptDevice.Keyboard ? Glyphs.Get(deployBuilt && !Ready ? "A" : "Start") : null;   // 0.82.5: A deploys from the spawn list (0.82.22: follows the tour's forced family)
            deployGlyph.texture = t;
            deployGlyph.enabled = t != null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        // ---------- options ----------
        static RawImage optionsBg;
        static void OptionsBackdrop()
        {
            if (Options.instance == null) return;
            bool inGame = IngameMenuUi.instance != null && IngameMenuUi.IsOpen();
            if (optionsBg == null)
            {
                var bg = Options.instance.transform.Find("Background");
                optionsBg = bg != null ? bg.GetComponent<RawImage>() : null;
                if (optionsBg == null) return;
                SaveGfx(optionsBg);
            }
            var orig = gfx[optionsBg.GetInstanceID()].color;
            optionsBg.color = inGame ? Theme.Background : orig;
        }
    }
}
