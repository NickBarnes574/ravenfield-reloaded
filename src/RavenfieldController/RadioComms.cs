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
        const float SideW = 300f, CenterW = 760f;       // 1080p units: side = vertical card (~16%), center ~40%
        const float SidePortrait = 112f, CenterPortrait = 96f;
        const float Gap = Tokens.Space.M;               // under the objective panel
        const float CenterBottom = 150f;                // above the bottom-center loading/intro text
        static ConfigEntry<bool> enabled, script;
        static RadioRole role;
        static RawImage ours;
        static CanvasGroup actorGroup;
        static readonly FieldInfo visibleField = AccessTools.Field(typeof(IngameDialog), "isVisible");

        static IngameDialog bound;
        static GameObject canvas, panel, portraitBox;
        static RectTransform panelRt, boxRt;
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
        public static void OnPrint(string actorPose, ref string text, ref string overrideName)
        {
            role = RadioRole.None;
            if ((script == null || script.Value) && GameModeBase.activeGameMode is SpecOpsMode)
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
            if (d == null || !on) { if (bound != null) Unbind(); return; }
            if (bound != d) { if (bound != null) Unbind(); BindTo(d); }
            if (bound == null) return;

            bool visible = d.dialogContainer != null && d.dialogContainer.activeSelf && (visibleField == null || (bool)visibleField.GetValue(d));
            if (visible != lastVisible)
            {
                lastVisible = visible;
                Plugin.Log.LogInfo("[Radio] " + (visible ? "line shown: \"" + Short(fullText) + "\"" : "hidden"));
            }
            // Never deactivate the panel: the game's portrait lives in it and needs its Awake/Update (v0.67.5.2 bug:
            // an inactive parent left SpriteDialogActor uninitialized, Hide() threw and no line ever printed).
            group.alpha = visible ? 1f : 0f;
            if (!visible) { if (vanilla != null) vanilla.alpha = 0f; return; }

            bool center = CenterVariant();
            Layout(d, center);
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

        // Intro, ending and black-screen transitions: the game's full-screen fade is up, or there is no player yet.
        static bool CenterVariant()
        {
            var fx = EffectUi.instance;
            if (fx != null && fx.fadeImage != null && fx.fadeImage.enabled && fx.fadeImage.canvasRenderer.GetAlpha() > 0.5f) return true;
            if (GameManager.gameOver) return true;
            var a = LocalPlayer.actor;
            return a == null;   // before the player spawns (intro)
        }

        static void Layout(IngameDialog d, bool center)
        {
            float pad = Tokens.Metrics.CardPadding;
            float w = center ? CenterW : SideW, pw = center ? CenterPortrait : SidePortrait;
            var tex = PortraitTex();
            if (ours.texture != tex) ours.texture = tex;
            ours.enabled = tex != null;
            if (actorGroup != null) actorGroup.alpha = tex != null ? 0f : 1f;   // ours covers the game's animated one
            bool hasPortrait = tex != null || (d.actor != null && d.actor.GetComponent<Image>() != null && d.actor.GetComponent<Image>().enabled);
            boxGroup.alpha = hasPortrait ? 1f : 0f;   // no portrait: text takes the space (generic icon pending Nick's asset)
            boxRt.sizeDelta = new Vector2(pw, pw);
            // Side = vertical card: portrait on top, name and line below it. Center = portrait left, text right.
            bool vertical = !center;
            float tx = vertical ? pad : pad + (hasPortrait ? pw + Tokens.Space.M : 0f);
            float top = vertical && hasPortrait ? pad + pw + Tokens.Space.S : pad;

            // Height for the whole line (not the typed part), so the panel doesn't grow while it types.
            measure.text = string.IsNullOrEmpty(fullText) ? d.text.text : fullText;
            var tg = measure.cachedTextGeneratorForLayout;
            var gs = measure.GetGenerationSettings(new Vector2(w - tx - pad, 0f));
            float th = tg.GetPreferredHeight(measure.text, gs) / measure.pixelsPerUnit;
            float nameH = 22f;
            float h = vertical ? top + nameH + th + pad : Mathf.Max(pad * 2 + nameH + th, hasPortrait ? pw + pad * 2 : 0f);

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
            panelRt.sizeDelta = new Vector2(w, h);
            boxRt.anchoredPosition = new Vector2(pad, -pad);
            var nrt = d.title.rectTransform; nrt.anchorMin = new Vector2(0f, 1f); nrt.offsetMin = new Vector2(tx, -top - nameH); nrt.offsetMax = new Vector2(-pad, -top);
            var trt = d.text.rectTransform; trt.offsetMin = new Vector2(tx, pad); trt.offsetMax = new Vector2(-pad, -top - nameH);
            backing.color = Hud.PanelBacking;
            // The game sets its own font size once at Start (DialogPlayerBase.SetFontSize); ours wins.
            if (d.text.fontSize != TS.Body) d.text.fontSize = TS.Body;
            if (d.title.fontSize != TS.SectionLabel) d.title.fontSize = TS.SectionLabel;
            lastCenter = center;
        }

        static void BindTo(IngameDialog d)
        {
            if (d.dialogContainer == null || d.title == null || d.text == null) return;
            if (canvas == null)
            {
                canvas = Kit.MakeCanvas("RF Radio", 6);   // just above the HUD (5), under every Kit screen (20+)
                Object.Destroy(canvas.GetComponent<GraphicRaycaster>());
                panel = Kit.Child("RF Radio Panel", canvas.transform);
                panelRt = (RectTransform)panel.transform;
                backing = Kit.Img(panel, Hud.PanelBacking, true);
                backing.raycastTarget = false;
                group = panel.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
                portraitBox = Kit.Child("Portrait", panel.transform);
                boxRt = (RectTransform)portraitBox.transform;
                boxRt.anchorMin = boxRt.anchorMax = boxRt.pivot = new Vector2(0f, 1f);
                var mgo = Kit.Child("Measure", panel.transform);
                measure = Kit.Txt(mgo, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft);
                measure.horizontalOverflow = HorizontalWrapMode.Wrap; measure.enabled = false;
                group.alpha = 0f;
                boxGroup = portraitBox.AddComponent<CanvasGroup>(); boxGroup.blocksRaycasts = false; boxGroup.interactable = false;
                var og = Kit.Child("RF Portrait", portraitBox.transform);
                var ort = (RectTransform)og.transform; ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one; ort.offsetMin = ort.offsetMax = Vector2.zero;
                ours = og.AddComponent<RawImage>(); ours.raycastTarget = false; ours.enabled = false;
            }
            bound = d; loggedLayout = false;
            Plugin.Log.LogInfo("[Radio] bound to the game's dialog (" + d.dialogContainer.name + ")");
            vanilla = d.dialogContainer.GetComponent<CanvasGroup>() ?? d.dialogContainer.AddComponent<CanvasGroup>();

            // Name and text: our type scale, left aligned, wrapping.
            Move(d.title.rectTransform, panel.transform, d.title);
            d.title.fontSize = TS.SectionLabel; d.title.fontStyle = FontStyle.Bold; d.title.color = Theme.TextSecondary;
            d.title.alignment = TextAnchor.UpperLeft; d.title.resizeTextForBestFit = false;
            SetStretch(d.title.rectTransform);
            Move(d.text.rectTransform, panel.transform, d.text);
            d.text.fontSize = TS.Body; d.text.color = Theme.TextPrimary; d.text.resizeTextForBestFit = false;
            d.text.alignment = TextAnchor.UpperLeft; d.text.horizontalOverflow = HorizontalWrapMode.Wrap; d.text.verticalOverflow = VerticalWrapMode.Overflow;
            SetStretch(d.text.rectTransform);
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
                if (t != null) { t.fontSize = m.FontSize; t.resizeTextForBestFit = m.BestFit; t.alignment = m.Align; t.horizontalOverflow = m.HWrap; t.verticalOverflow = m.VWrap; t.color = m.Color; }
                var fit = m.Rt.GetComponent<AspectRatioFitter>(); if (fit != null) fit.enabled = true;
            }
            moved.Clear();
            if (actorGroup != null) actorGroup.alpha = 1f;
            actorGroup = null;
            if (ours != null) ours.enabled = false;
            if (vanilla != null) vanilla.alpha = 1f;
            vanilla = null; bound = null;
            if (group != null) group.alpha = 0f;
        }
    }

    [HarmonyPatch(typeof(IngameDialog), nameof(IngameDialog.PrintActorText))]
    internal static class RadioPrintPatch
    {
        static void Prefix(string actorPose, ref string text, ref string overrideName) { RadioComms.OnPrint(actorPose, ref text, ref overrideName); }
    }
}
