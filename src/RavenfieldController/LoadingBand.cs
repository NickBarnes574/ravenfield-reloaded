// The shared loading band (v0.62.7, in a worn strip since 0.85.20.80): stage caption, status line, percent, an Accent bar
// and a facts line, at the bottom of the screen, plus the version line under it. The startup / content reload screen and
// the match loading curtain both draw it, so every load in Reloaded looks the same.
// Presentation only: each owner feeds it real numbers.
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class LoadingBand
    {
        public readonly Text Caption, Status, Percent, Facts;
        public readonly RectTransform FactsRow;    // same place as the facts line, for an owner that shows steps instead
        public readonly RectTransform PromptRow;   // right end of the facts line
        readonly RectTransform fill;

        // Heights above the bottom edge (1080 reference). Owners place their own panels from Above up.
        const float Bottom = 88f, H = 122f;
        public const float Top = Bottom + H, Above = Top + Tokens.Metrics.ColumnGap;
        const float BarH = 6f, FactsH = 28f;

        // Where a strip's rect starts, so its outer edge lines up with the housings above it (as the page header does).
        public static float Edge => Tokens.Metrics.PageInset - HudFrameModel.Left(HousingKind.Frame) + HudFrameModel.Left(HousingKind.Strip);

        public LoadingBand(Transform root)
        {
            const float Pad = Tokens.Space.L;
            var panel = Kit.Place(Kit.Child("Loading Band", root), Vector2.zero, new Vector2(1, 0), new Vector2(Edge, Bottom), new Vector2(-Edge, Top));
            KitHousing.Strip(panel);
            var p = panel.transform;
            Vector2 tl = new Vector2(0, 1), tr = Vector2.one, br = new Vector2(1, 0);
            Caption = Kit.Label(p, "", TS.SectionLabel, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, tl, tr, new Vector2(Pad, -36), new Vector2(-260, -12));
            Status = Kit.Label(p, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, tl, tr, new Vector2(Pad, -62), new Vector2(-260, -36));
            Percent = Kit.Label(p, "", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, tr, tr, new Vector2(-250, -66), new Vector2(-Pad, -8));
            var track = Kit.Place(Kit.Child("Track", p), tl, tr, new Vector2(Pad, -72 - BarH), new Vector2(-Pad, -72));
            Kit.Img(track, Theme.Thumbnail, false);
            var f = Kit.Place(Kit.Child("Fill", track.transform), Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            Kit.Img(f, Theme.Accent, false);   // Accent progress bar: Nick's startup spec (#FFAA2F thin bar), board Startup 6 for matches
            fill = (RectTransform)f.transform;
            Facts = Kit.Label(p, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, br, new Vector2(Pad, 8), new Vector2(-420, 8 + FactsH));
            FactsRow = Row("Facts Row", p, TextAnchor.MiddleLeft, Vector2.zero, br, new Vector2(Pad, 8), new Vector2(-420, 8 + FactsH));
            PromptRow = Row("Prompt Row", p, TextAnchor.MiddleRight, br, br, new Vector2(-410, 8), new Vector2(-Pad, 8 + FactsH));
            int build = 0; bool beta = false;
            try { build = GameManager.instance.buildNumber; beta = GameManager.instance.isBeta; } catch { }
            Kit.Label(root, StartupModel.VersionLine(build, beta, Plugin.Version), TS.SectionLabel, FontStyle.Bold, Theme.Disabled, TextAnchor.MiddleRight,
                br, br, new Vector2(-760, 28), new Vector2(-Tokens.Metrics.PageInset, 68)).raycastTarget = false;
        }

        static RectTransform Row(string name, Transform p, TextAnchor side, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var row = Kit.Place(Kit.Child(name, p), aMin, aMax, offMin, offMax);
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childAlignment = side;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            return (RectTransform)row.transform;
        }

        // frac in 0..1; below 0 = unknown: one short segment that moves whenever a frame arrives (no spinner).
        public void SetBar(float frac, float now)
        {
            if (frac >= 0f) { fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f); return; }
            float x = Mathf.Repeat(now * 0.35f, 1.18f) - 0.18f;
            fill.anchorMin = new Vector2(Mathf.Clamp01(x), 0f); fill.anchorMax = new Vector2(Mathf.Clamp01(x + 0.18f), 1f);
        }
    }
}
