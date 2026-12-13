// UX-04 0.82.5 (Nick's hybrid deployment concept, 13 Dec): the LOADOUT PRESET selector at the left of the loadout
// strip: [LB] preset name, "2 / 2" [RB]. LB / RB (keyboard Z / C, or a click on the arrows) switch to the
// previous / next preset this army can use (Presets.ForDeploy) and apply it at once (PresetsScreen.QuickApply: the
// same confirm as the manager when items are unavailable). A / click on the card opens the full manager (save,
// edit, rename, delete, army default), as View / M does. Replaces 0.82.3's PRESETS column.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Tac = RavenfieldController.Theme.Tactical;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        static GameObject presetCard;
        static Text presetName, presetSub;
        static Image presetIcon;
        static string presetIconId;
        static List<LoadoutPreset> presetList = new List<LoadoutPreset>();
        static int presetActive = -1;   // index in presetList of the equipped preset, -1 = none matches
        static float presetsReadAt;

        const float PresetBlockW = 400f, PresetArrowW = 44f, PresetArrowH = 30f;   // selector width in the strip, LB / RB corner glyph boxes
        const float PresetIconSize = 64f, PresetIconGap = 14f;
        static float presetNameW = -1f;

        // parent = the strip panel; top = distance of the card row from the panel top (under the caption).
        static void BuildPresetSelector(Transform parent, Font font, float top, float height)
        {
            var block = Make("RF Preset Selector", parent);
            Stretch((RectTransform)block.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(PanelPad, -top - height), new Vector2(PanelPad + PresetBlockW, -top));
            // 0.82.14 (Nick): one card fills the block; LB / RB sit in its top corners, icon + name centred, "1 / 2" centred
            // at the bottom.
            presetCard = Make("RF Preset Card", block.transform);
            Stretch((RectTransform)presetCard.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.MakeCard(presetCard, Tac.Card).onClick.AddListener(() => PresetsScreen.Show());
            Kit.Round(presetCard.GetComponent<Image>(), Kit.Radius.Control);
            // Deployment refinement: the preset's cosmetic icon (TacticalIcons, Custom when none) left of its name.
            presetIcon = Icons.Place(presetCard.transform, TacticalIcons.CustomLoadout, new Vector2(0.5f, 0.5f), new Vector2(0, 6), PresetIconSize, Tac.Text);
            presetIconId = TacticalIcons.CustomLoadout;
            var n = Make("Name", presetCard.transform, false);
            var nrt = (RectTransform)n.transform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f); nrt.pivot = new Vector2(0, 0.5f);
            nrt.sizeDelta = new Vector2(100, 44); nrt.anchoredPosition = new Vector2(0, 6);
            presetName = AddText(n, font, "", TS.ItemTitle + 6, FontStyle.Bold, Tac.Text, TextAnchor.MiddleLeft);
            KitFitLabel.Attach(presetName);
            var s = Make("Sub", presetCard.transform, false);
            Stretch((RectTransform)s.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 8), new Vector2(-10, 32));
            presetSub = AddText(s, font, "", TS.SectionLabel - 1, FontStyle.Bold, Tac.TextSecondary, TextAnchor.MiddleCenter);
            Arrow(presetCard.transform, "LB|Z", -1, 0f);
            Arrow(presetCard.transform, "RB|C", 1, 1f);
            presetNameW = -1f;
            presetsReadAt = 0f;
        }

        // An LB / RB box at the selector's left (x = 0) or right (x = 1) end: the glyph (a keycap with the keyboard),
        // clickable. Not a focus stop: LB / RB act from anywhere on the screen.
        static void Arrow(Transform parent, string spec, int dir, float x)
        {
            var go = Make("RF Preset " + (dir < 0 ? "Prev" : "Next"), parent);
            var art = (RectTransform)go.transform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(x, 1);
            art.anchoredPosition = new Vector2(x == 0f ? 8f : -8f, -8f); art.sizeDelta = new Vector2(PresetArrowW, PresetArrowH);
            var b = Kit.MakeCard(go, Color.clear);   // glyph only; the clear fill keeps the click target (technically necessary)
            b.onClick.AddListener(() => PresetStep(dir));
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            go.AddComponent<NoNavRing>();
            go.AddComponent<NoNavStop>();
            var pv = PromptView.Make((RectTransform)go.transform, spec, null);
            var prt = (RectTransform)pv.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f); prt.anchoredPosition = Vector2.zero;
            var fit = pv.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        // Twice a second: the presets this army can use, which one is equipped, the card's two lines.
        static void PresetSelectorTick()
        {
            if (presetCard == null || Time.unscaledTime < presetsReadAt) return;
            presetsReadAt = Time.unscaledTime + 0.5f;
            PresetStore.EnsureLoaded();
            PresetStore.Army(out string army, out _);
            presetList = Presets.ForDeploy(PresetStore.All, army, PresetStore.Memory.DefaultFor(army));
            presetActive = -1;
            for (int i = 0; i < presetList.Count; i++) if (PresetStore.Check(presetList[i]).InUse) { presetActive = i; break; }
            string name, sub;
            Presets.SelectorText(presetList.Count, presetActive, presetActive >= 0 ? presetList[presetActive].Name : null, out name, out sub);
            if (presetName.text != name) KitFitLabel.SetText(presetName, name);
            string icon = TacticalIcons.Loadout(presetActive >= 0 ? presetList[presetActive].Icon : null);
            if (presetIcon != null && icon != presetIconId) { presetIconId = icon; var sp = Icons.Get(icon); if (sp != null) presetIcon.sprite = sp; }
            if (presetSub.text != sub) presetSub.text = sub;
            PresetCenterTick();
            var sc = Tac.TextSecondary;   // 0.82.13: same color as the slot captions
            if (presetSub.color != sc) presetSub.color = sc;
        }

        // LB / RB: the previous / next preset, applied now. From a loadout that matches none: RB the first, LB the last.
        internal static bool PresetStep(int dir)
        {
            if (!deployBuilt || presetCard == null || !LoadoutUi.IsOpen() || Kit.AnyOpen) return false;
            presetsReadAt = 0f; PresetSelectorTick();
            int next = Presets.StepIndex(presetList.Count, presetActive, dir);
            if (next < 0) { Toast.Show("NO PRESETS YET  ·  SAVE ONE WITH " + (UiInput.UsingPad ? "VIEW" : "M")); return true; }
            PresetStore.Catalog(true);
            PresetsScreen.QuickApply(presetList[next], () => presetsReadAt = 0f);
            return true;
        }

        // Icon + name as one centred group; the name never runs under the corner glyphs.
        static void PresetCenterTick()
        {
            if (presetName == null || presetCard == null) return;
            float cardW = ((RectTransform)presetCard.transform).rect.width;
            if (cardW <= 1f) return;
            float maxName = Mathf.Max(60f, cardW - 2f * (PresetArrowW + 12f) - PresetIconSize - PresetIconGap);
            float w = Mathf.Min(maxName, Mathf.Ceil(presetName.preferredWidth) + 4f);
            if (Mathf.Abs(w - presetNameW) < 0.5f) return;
            presetNameW = w;
            float total = PresetIconSize + PresetIconGap + w, left = -total / 2f;
            if (presetIcon != null) presetIcon.rectTransform.anchoredPosition = new Vector2(left + PresetIconSize / 2f, 6);
            var nrt = presetName.rectTransform;
            nrt.sizeDelta = new Vector2(w, nrt.sizeDelta.y);
            nrt.anchoredPosition = new Vector2(left + PresetIconSize + PresetIconGap, 6);
        }

        static void PresetSelectorReset()
        {
            presetCard = null; presetName = presetSub = null; presetIcon = null; presetIconId = null; presetList = new List<LoadoutPreset>(); presetActive = -1;
        }
    }

    // A clickable item MenuNav never moves the highlight to (deploy LB / RB preset arrows).
    public class NoNavStop : MonoBehaviour { }
}
