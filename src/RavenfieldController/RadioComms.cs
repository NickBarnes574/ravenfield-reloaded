// Spec Ops radio comms (v0.67.5, boards Radio 1 / Radio 2 approved by Nick 2026-12-09).
// Every mission line (Spec Ops and Ravenscript missions) is printed by the game's IngameDialog: speaker name,
// a typewriter text with blips, an animated portrait (SpriteDialogActor: base image + mouth/eyes overlays) and
// a grain effect, with its own timing and hide coroutines. We restyle it IN PLACE: the game's own name, text,
// portrait and grain objects are moved into our panel and the game's frame is faded out. Timing, typing,
// audio and script callbacks stay the game's, and vanilla and ours can never show at the same time.
// Layout: gameplay = left edge under the objective panel; intro / ending / black screen = bottom center.
// v0.67.7 (board Radio 3 / Radio 4): the gameplay card is vertical (portrait on top, name, then the line), portraits
// are larger, and in Spec Ops the speakers use Nick's portraits, new names and the rewritten script (RadioScript).
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class RadioComms
    {
        const int BaseSort = 6;                         // just above the HUD (5), under every Kit screen (20+)
        const float Gap = Tokens.Space.M;               // under the objective panel
        const float CenterBottom = 150f;                // above the bottom-center loading/intro text
        static ConfigEntry<bool> enabled, script;
        static RadioRole role;
        static RawImage ours;
        static CanvasGroup actorGroup;
        static readonly FieldInfo visibleField = AccessTools.Field(typeof(IngameDialog), "isVisible");

        static IngameDialog bound;
        static GameObject canvas, panel, portraitBox;
        static RectTransform panelRt, boxRt, header, screen, window, footer;
        static Text roleText, nameText;
        static string speaker = "";
        // A line is up in the side position (under the objective panel): the objective list keeps short meanwhile.
        public static bool SideShowing => lastVisible && !lastCenter && !ReferenceEquals(bound, null);
        public static bool Showing => lastVisible && !ReferenceEquals(bound, null);   // a line is up, wherever it is
        static readonly List<RectTransform> wave = new List<RectTransform>();
        static Image backing;
        static CanvasGroup vanilla, group, boxGroup;
        static Text measure;
        static string fullText = "";
        static bool lastCenter, lastVisible, loggedLayout;
        static string Short(string t) { t = t ?? ""; return t.Length > 40 ? t.Substring(0, 40) + "…" : t; }

        // What we moved, to put back when the setting is turned off.
        class Moved { public RectTransform Rt; public Transform Parent; public int Sibling; public Vector2 AMin, AMax, OMin, OMax, Pivot; public int FontSize; public bool BestFit; public TextAnchor Align; public HorizontalWrapMode HWrap; public VerticalWrapMode VWrap; public Color Color; }
        static readonly List<Moved> moved = new List<Moved>();

        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Hud", "RadioComms", true, "Spec Ops radio lines in the Reloaded style: under the objectives during play, bottom center in intros and endings. Off = the game's own dialog box.");
            script = c.Bind("Hud", "RadioScript", true, "Spec Ops radio: Reloaded speakers, portraits and lines (uses your callsign). Off = the game's own names, faces and lines.");
        }

        // Harmony prefix (IngameDialog.PrintActorText): the whole line, so the panel can size for it before it types out.
        // In Spec Ops it also swaps the words and the speaker name (the game still decides when each line plays).
        public static bool ScriptOn => script == null || script.Value;

        public static void OnPrint(string actorPose, ref string text, ref string overrideName)
        {
            role = RadioRole.None;
            // Co-op relay marker from the host (squad radioman): always written out, even with the script off.
            if (RadioScript.IsRelay(text))
            {
                role = RadioScript.RoleOf(actorPose, overrideName);
                string was = text;
                text = RadioScript.Relay(text, overrideName, n => Random.Range(0, n));
                Plugin.Log.LogInfo("[Radio] relay: \"" + Short(was) + "\" -> \"" + Short(text) + "\"");
            }
            else if (RadioScript.IsAck(text))
            {
                role = RadioScript.RoleOf(actorPose, overrideName);
                text = RadioScript.Ack(text, n => Random.Range(0, n));
            }
            else if (HqRadio.Speaking)
            {
                // Arcade HUD revision: our HQ line outside Spec Ops (already worded and named): portrait + role only.
                role = RadioScript.RoleOf(actorPose, overrideName);
            }
            else if ((script == null || script.Value) && GameModeBase.activeGameMode is SpecOpsMode)
            {
                role = RadioScript.RoleOf(actorPose, overrideName);
                string cs = Callsign.Value;
                string was = text;
                text = RadioScript.Rewrite(text, cs, n => Random.Range(0, n));
                string nm = RadioScript.NameOf(role, overrideName, cs);
                if (nm != null) overrideName = nm;
                if (was != text) Plugin.Log.LogInfo("[Radio] script: \"" + Short(was) + "\" -> \"" + Short(text) + "\"");
            }
            fullText = text ?? "";
            speaker = overrideName ?? "";
        }

        // Our portrait for the current speaker (Nick's art), or null = the game's animated one.
        static Texture2D PortraitTex()
        {
            if (enabled != null && !enabled.Value) return null;
            string res = RadioScript.Portrait(role);
            return res != null ? Glyphs.Resource(res) : null;
        }

        public static void LateTick()
        {
            var d = IngameDialog.instance;
            bool on = enabled == null || enabled.Value;
            // v0.67.8.1: a restart destroys the level's dialog; Unity's "== null" is then true, so test the reference
            // (the old name/text/grain were left on our card and drew over the new ones).
            bool had = !ReferenceEquals(bound, null);
            if (d == null || !on) { if (had) Unbind(); return; }
            if (!ReferenceEquals(bound, d)) { if (had) Unbind(); BindTo(d); }
            if (bound == null) return;

            bool visible = d.dialogContainer != null && d.dialogContainer.activeSelf && (visibleField == null || (bool)visibleField.GetValue(d));
            if (visible != lastVisible)
            {
                lastVisible = visible;
                Plugin.Log.LogInfo("[Radio] " + (visible ? "line shown: \"" + Short(fullText) + "\"" : "hidden"));
            }
            // Never deactivate the panel: the game's portrait lives in it and needs its Awake/Update (v0.67.5.2 bug:
            // an inactive parent left SpriteDialogActor uninitialized, Hide() threw and no line ever printed).
            // v0.67.9.2 (Nick): slide + fade in and out instead of popping. Hidden, the card keeps its last line and
            // position while it fades away.
            float dur = (visible ? InMs : OutMs) / 1000f;
            shown = Mathf.MoveTowards(shown, visible ? 1f : 0f, Time.unscaledDeltaTime / dur);
            if (!visible)
            {
                if (vanilla != null) vanilla.alpha = 0f;
                Animate();
                return;
            }

            bool center = CenterVariant();
            Layout(d, center);
            basePos = panelRt.anchoredPosition;
            slideDir = center ? new Vector2(0f, -1f) : new Vector2(-1f, 0f);
            Animate();
            SortAboveEffects(center);
            if (vanilla != null) vanilla.alpha = 0f;   // the game's frame never shows (only once ours laid out)
            if (!loggedLayout)
            {
                loggedLayout = true;
                var cv = canvas.GetComponent<Canvas>();
                Plugin.Log.LogInfo("[Radio] panel " + (center ? "center" : "side") + " at " + panelRt.anchoredPosition + " size " + panelRt.sizeDelta
                    + " canvas " + (cv != null && cv.isActiveAndEnabled) + " scale " + (cv != null ? cv.scaleFactor : 0f) + " active " + panel.activeInHierarchy + " alpha " + group.alpha
                    + " text '" + Short(d.text.text) + "' on " + (d.text.canvas != null ? d.text.canvas.name : "no canvas"));
            }
        }

        // Motion: in = two transition steps (spec Motion.TransitionMs 140), out = one and a half; slide 24 px from the
        // left edge in play, from below at bottom center; ease-out cubic in, ease-in out.
        const float InMs = Tokens.Motion.TransitionMs * 2f, OutMs = Tokens.Motion.TransitionMs * 1.5f, Slide = 24f;
        static float shown;
        static Vector2 basePos, slideDir = new Vector2(-1f, 0f);

        static void Animate()
        {
            float e = lastVisible ? 1f - Mathf.Pow(1f - shown, 3f) : shown * shown * shown;
            group.alpha = e;
            panelRt.anchoredPosition = basePos + slideDir * (Slide * (1f - e));
            float sc = Mathf.Lerp(0.97f, 1f, e);
            panelRt.localScale = new Vector3(sc, sc, 1f);
        }

        // In intros, endings and death the game's fades and eyelids (EffectUi canvas) cover the screen; the line must
        // stay readable, so the card draws just above them then. In play it stays under every Kit screen.
        static void SortAboveEffects(bool center)
        {
            var cv = canvas.GetComponent<Canvas>();
            if (cv == null) return;
            int order = BaseSort;
            if (center)
            {
                var fx = EffectUi.instance;
                if (fx != null)
                {
                    order = Mathf.Max(order, SortOf(fx.fadeImage != null ? fx.fadeImage.canvas : null) + 1);
                    order = Mathf.Max(order, SortOf(fx.eyeLidParent != null ? fx.eyeLidParent.GetComponentInParent<Canvas>() : null) + 1);
                }
            }
            order = Mathf.Min(order, 32767);   // Unity's sorting order limit
            if (cv.sortingOrder != order) { cv.sortingOrder = order; Plugin.Log.LogInfo("[Radio] sort order " + order); }
        }

        static int SortOf(Canvas c) { return c != null && c.rootCanvas != null ? c.rootCanvas.sortingOrder : int.MinValue + 1; }

        // Intro, ending and black-screen transitions: the game's full-screen fade is up, or there is no player yet.
        static bool CenterVariant()
        {
            var fx = EffectUi.instance;
            if (fx != null && fx.fadeImage != null && fx.fadeImage.enabled && fx.fadeImage.canvasRenderer.GetAlpha() > 0.5f) return true;
            if (GameManager.gameOver) return true;
            var a = LocalPlayer.actor;
            return a == null || a.dead;   // before the player spawns (intro), or dead (the death eyelids close)
        }

        // v0.67.8 (Nick's mock 2026-12-09): a field radio. Header FIELD COMMS / LIVE + signal, the portrait on a framed
        // screen, speaker name + role, the line in an inset text window, footer waveform / ENCRYPTED CHANNEL / lock.
        // Sizes are 1080p units of the device itself (no token covers a device mock-up; spacing uses tokens).
        const float DevW = 320f, Bezel = 6f, ScreenH = 176f, NameH = 30f, HeaderH = 20f, FooterH = 18f, MinTextLines = 3f;

        static void Layout(IngameDialog d, bool center)
        {
            float pad = Tokens.Space.L, inner = Bezel + pad;
            var tex = PortraitTex();
            if (ours.texture != tex) ours.texture = tex;
            ours.enabled = tex != null;
            if (actorGroup != null) actorGroup.alpha = tex != null ? 0f : 1f;   // ours covers the game's animated one
            if (roleText.text != RadioScript.RoleLabel(role)) roleText.text = RadioScript.RoleLabel(role);

            float sw = DevW - inner * 2f;
            // Square portraits fill the 16:10 screen: crop to the middle band (faces sit in the upper middle).
            float vis = Mathf.Clamp01(ScreenH / sw);
            ours.uvRect = new Rect(0f, Mathf.Clamp01(0.58f - vis / 2f), 1f, vis);

            // Text window sized for the whole line (not the typed part), at least 3 lines, so the device doesn't
            // grow while it types.
            float tp = Tokens.Space.M;
            measure.text = string.IsNullOrEmpty(fullText) ? d.text.text : fullText;
            var tg = measure.cachedTextGeneratorForLayout;
            var gs = measure.GetGenerationSettings(new Vector2(sw - tp * 2f, 0f));
            float th = tg.GetPreferredHeight(measure.text, gs) / measure.pixelsPerUnit;
            float lineH = measure.font != null ? measure.fontSize * 1.25f : 25f;
            float tw = Mathf.Max(th, lineH * MinTextLines) + tp * 2f;

            float y = inner;
            Put(header, inner, y, sw, HeaderH); y += HeaderH + Tokens.Space.M;
            Put(screen, inner, y, sw, ScreenH); y += ScreenH + Tokens.Space.M;
            // 0.85.20.66: our own name label. The game's one came out empty in Nick's 1280x720 screenshots (most likely its
            // cut-off: it drops a line that doesn't fit the row, and the row is only 20 pixels there); it stays the source of the name and is not drawn.
            string nm = !string.IsNullOrEmpty(d.title.text) ? d.title.text : speaker;
            if (nameText.text != nm) nameText.text = nm;
            if (d.title.enabled) d.title.enabled = false;
            Put(nameText.rectTransform, inner, y, sw * 0.62f, NameH);
            Put((RectTransform)roleText.transform, inner + sw * 0.62f, y, sw * 0.38f, NameH); y += NameH + Tokens.Space.S;
            Put(window, inner, y, sw, tw);
            var trt = d.text.rectTransform; Put(trt, inner + tp, y + tp, sw - tp * 2f, tw - tp * 2f); y += tw + Tokens.Space.M;
            Put(footer, inner, y, sw, FooterH); y += FooterH + pad + Bezel;

            var cv = canvas.GetComponent<Canvas>();
            float scale = cv != null && cv.scaleFactor > 0f ? cv.scaleFactor : 1f;
            if (center)
            {
                panelRt.anchorMin = panelRt.anchorMax = panelRt.pivot = new Vector2(0.5f, 0f);
                panelRt.anchoredPosition = new Vector2(0f, CenterBottom);
            }
            else
            {
                panelRt.anchorMin = panelRt.anchorMax = panelRt.pivot = new Vector2(0f, 1f);
                Rect r;
                if (Objectives.PanelScreenRect(out r))
                    panelRt.anchoredPosition = new Vector2(r.xMin / scale, -(Screen.height - r.yMin) / scale - Gap);
                else
                    panelRt.anchoredPosition = new Vector2(Tokens.Space.XXL, -Tokens.Space.XXL);
            }
            panelRt.sizeDelta = new Vector2(DevW, y);
            // The game sets its own font size once at Start (DialogPlayerBase.SetFontSize); ours wins.
            if (d.text.fontSize != TS.Body) d.text.fontSize = TS.Body;

            // Waveform moves while the line is typing (the game's blips play then).
            bool talking = d.text.text.Length > 0 && d.text.text.Length < measure.text.Length;
            for (int i = 0; i < wave.Count; i++)
            {
                float h = talking ? 4f + 12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * (9f + i * 3.7f) + i)) : 4f;
                wave[i].sizeDelta = new Vector2(3f, h);
            }
            lastCenter = center;
        }

        // Top-left placement inside the device (1080p units).
        static void Put(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }

        static RectTransform Box(string name, Transform parent, Color c, bool rounded)
        {
            var go = Kit.Child(name, parent);
            if (c.a > 0f) Kit.Img(go, c, rounded);
            return (RectTransform)go.transform;
        }

        static Image Bar(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var go = Kit.Child("Bar", parent);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return Kit.Img(go, c, false);
        }

        static Text Caption(Transform parent, string s, Color c, TextAnchor a, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = Kit.Child("Caption", parent);
            Kit.Fill(go, aMin, aMax, oMin, oMax);
            return Kit.Txt(go, s, TS.SectionLabel - 2, FontStyle.Bold, c, a);
        }

        static void BuildDevice()
        {
            // Body: Interactive bezel with a Divider ring, Surface face inset by the bezel.
            backing = Kit.Img(panel, Theme.Interactive, true);
            var ring = Kit.Child("Bezel Ring", panel.transform); Kit.Fill(ring, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var ri = ring.AddComponent<Image>(); ri.sprite = Kit.RingSprite(2f); ri.type = Image.Type.Sliced; ri.color = Theme.Divider; ri.raycastTarget = false;
            var face = Kit.Child("Face", panel.transform); Kit.Fill(face, Vector2.zero, Vector2.one, new Vector2(Bezel, Bezel), new Vector2(-Bezel, -Bezel));
            Kit.Img(face, Theme.Surface, true);

            header = Box("Header", panel.transform, Theme.Clear, false);
            Caption(header, "FIELD COMMS", Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Caption(header, "LIVE", Theme.Success, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30f, 0f));
            var dot = Bar(header, new Vector2(1f, 0.5f), new Vector2(-72f, 0f), new Vector2(8f, 8f), Theme.Success); dot.sprite = Kit.DotSprite();
            for (int i = 0; i < 4; i++) Bar(header, new Vector2(1f, 0f), new Vector2(-(3 - i) * 6f, 3f), new Vector2(3f, 4f + i * 3f), Theme.Success);

            // Screen: dark glass, portrait, grain, corner brackets.
            screen = Box("Screen", panel.transform, Theme.Background, false);
            portraitBox = Kit.Child("Portrait", screen);
            boxRt = (RectTransform)portraitBox.transform;
            Kit.Fill(portraitBox, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            boxGroup = portraitBox.AddComponent<CanvasGroup>(); boxGroup.blocksRaycasts = false; boxGroup.interactable = false;
            var og = Kit.Child("RF Portrait", portraitBox.transform);
            Kit.Fill(og, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            ours = og.AddComponent<RawImage>(); ours.raycastTarget = false; ours.enabled = false;
            var brackets = Kit.Child("Brackets", screen); Kit.Fill(brackets, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Color bc = Theme.Alpha(Theme.TextPrimary, 0.55f);
            const float L = 16f, T = 2f, In = 8f;
            for (int cx = 0; cx < 2; cx++)
                for (int cy = 0; cy < 2; cy++)
                {
                    var an = new Vector2(cx, cy);
                    float sx = cx == 0 ? In : -In, sy = cy == 0 ? In : -In;
                    Bar(brackets.transform, an, new Vector2(sx, sy), new Vector2(L, T), bc);
                    Bar(brackets.transform, an, new Vector2(sx, sy), new Vector2(T, L), bc);
                }

            var rgo = Kit.Child("Role", panel.transform);
            roleText = Kit.Txt(rgo, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight);

            nameText = Kit.Txt(Kit.Child("Speaker", panel.transform), "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);

            window = Box("Text Window", panel.transform, Theme.Background, true);
            var wr = Kit.Child("Ring", window); Kit.Fill(wr, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var wri = wr.AddComponent<Image>(); wri.sprite = Kit.RingSprite(1.5f); wri.type = Image.Type.Sliced; wri.color = Theme.Divider; wri.raycastTarget = false;

            footer = Box("Footer", panel.transform, Theme.Clear, false);
            wave.Clear();
            for (int i = 0; i < 5; i++) wave.Add(Bar(footer, new Vector2(0f, 0.5f), new Vector2(i * 5f, 0f), new Vector2(3f, 4f), Theme.TextDisabled).rectTransform);
            foreach (var w in wave) w.pivot = new Vector2(0f, 0.5f);
            Caption(footer, "ENCRYPTED CHANNEL", Theme.TextDisabled, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).fontStyle = FontStyle.Normal;
            // Lock: a ring shackle over a small body.
            var sh = Bar(footer, new Vector2(1f, 0.5f), new Vector2(-2f, 3f), new Vector2(8f, 8f), Theme.TextDisabled); sh.sprite = Kit.DotSprite(1.5f);
            Bar(footer, new Vector2(1f, 0.5f), new Vector2(0f, -4f), new Vector2(12f, 9f), Theme.TextDisabled);
        }

        static void BindTo(IngameDialog d)
        {
            if (d.dialogContainer == null || d.title == null || d.text == null) return;
            if (canvas == null)
            {
                canvas = Kit.MakeCanvas("RF Radio", BaseSort);   // just above the HUD (5), under every Kit screen (20+)
                Object.Destroy(canvas.GetComponent<GraphicRaycaster>());
                panel = Kit.Child("RF Radio Panel", canvas.transform);
                panelRt = (RectTransform)panel.transform;
                group = panel.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
                BuildDevice();
                var mgo = Kit.Child("Measure", panel.transform);
                measure = Kit.Txt(mgo, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft);
                measure.horizontalOverflow = HorizontalWrapMode.Wrap; measure.enabled = false;
                group.alpha = 0f;
            }
            bound = d; loggedLayout = false;
            Plugin.Log.LogInfo("[Radio] bound to the game's dialog (" + d.dialogContainer.name + ")");
            vanilla = d.dialogContainer.GetComponent<CanvasGroup>() ?? d.dialogContainer.AddComponent<CanvasGroup>();

            // Name and text: our type scale, left aligned, wrapping.
            Move(d.title.rectTransform, panel.transform, d.title);
            Move(d.text.rectTransform, panel.transform, d.text);
            d.text.fontSize = TS.Body; d.text.color = Theme.TextPrimary; d.text.resizeTextForBestFit = false;
            d.text.alignment = TextAnchor.UpperLeft; d.text.horizontalOverflow = HorizontalWrapMode.Wrap; d.text.verticalOverflow = VerticalWrapMode.Overflow;
            d.text.rectTransform.SetAsLastSibling();
            measure.font = d.text.font;

            // Portrait (animated overlays are its children) and grain on top of it.
            if (d.actor != null)
            {
                var art = (RectTransform)d.actor.transform;
                Move(art, portraitBox.transform, null);
                var fit = d.actor.GetComponent<AspectRatioFitter>(); if (fit != null) fit.enabled = false;
                var img = d.actor.GetComponent<Image>(); if (img != null) img.preserveAspect = true;
                art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one; art.pivot = new Vector2(0.5f, 0.5f); art.offsetMin = art.offsetMax = Vector2.zero;
                art.SetAsFirstSibling();   // under our portrait
                actorGroup = d.actor.GetComponent<CanvasGroup>() ?? d.actor.gameObject.AddComponent<CanvasGroup>();
            }
            if (d.grain != null)
            {
                var grt = d.grain.rectTransform;
                Move(grt, portraitBox.transform, null);
                grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = grt.offsetMax = Vector2.zero;
                grt.SetAsLastSibling();
            }
        }

        static void SetStretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0f, 1f); }

        static void Move(RectTransform rt, Transform to, Text t)
        {
            var m = new Moved { Rt = rt, Parent = rt.parent, Sibling = rt.GetSiblingIndex(), AMin = rt.anchorMin, AMax = rt.anchorMax, OMin = rt.offsetMin, OMax = rt.offsetMax, Pivot = rt.pivot };
            if (t != null) { m.FontSize = t.fontSize; m.BestFit = t.resizeTextForBestFit; m.Align = t.alignment; m.HWrap = t.horizontalOverflow; m.VWrap = t.verticalOverflow; m.Color = t.color; }
            moved.Add(m);
            rt.SetParent(to, false);
        }

        static void Unbind()
        {
            for (int i = moved.Count - 1; i >= 0; i--)
            {
                var m = moved[i];
                if (m.Rt == null) continue;
                if (m.Parent == null) { Object.Destroy(m.Rt.gameObject); continue; }   // its level is gone: don't keep it on our canvas
                m.Rt.SetParent(m.Parent, false); m.Rt.SetSiblingIndex(m.Sibling);
                m.Rt.anchorMin = m.AMin; m.Rt.anchorMax = m.AMax; m.Rt.pivot = m.Pivot; m.Rt.offsetMin = m.OMin; m.Rt.offsetMax = m.OMax;
                var t = m.Rt.GetComponent<Text>();
                if (t != null) { t.fontSize = m.FontSize; t.resizeTextForBestFit = m.BestFit; t.alignment = m.Align; t.horizontalOverflow = m.HWrap; t.verticalOverflow = m.VWrap; t.color = m.Color; t.enabled = true; }
                var fit = m.Rt.GetComponent<AspectRatioFitter>(); if (fit != null) fit.enabled = true;
            }
            moved.Clear();
            if (actorGroup != null) actorGroup.alpha = 1f;
            actorGroup = null;
            if (ours != null) ours.enabled = false;
            if (vanilla != null) vanilla.alpha = 1f;
            vanilla = null; bound = null;
            if (group != null) group.alpha = 0f;
            shown = 0f;
        }
    }

    [HarmonyPatch(typeof(IngameDialog), nameof(IngameDialog.PrintActorText))]
    internal static class RadioPrintPatch
    {
        // v0.71.3: co-op host lines meant only for the other player are skipped by RavenM's earlier prefix; leave those alone.
        static void Prefix(string actorPose, ref string text, ref string overrideName, bool __runOriginal) { if (__runOriginal) RadioComms.OnPrint(actorPose, ref text, ref overrideName); }
    }
}
