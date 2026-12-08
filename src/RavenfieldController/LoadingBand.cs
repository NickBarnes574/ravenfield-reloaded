// The shared loading band (v0.62.7, boards Startup 2 and Startup 6): stage caption, status line, percent, a thin
// Accent bar and a facts line, at the bottom of the screen, plus the version line bottom right. The startup /
// content reload screen and the match loading curtain both draw it, so every load in Reloaded looks the same.
// Presentation only: each owner feeds it real numbers.
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class LoadingBand
    {
        public readonly Text Caption, Status, Percent, Facts;
        public readonly RectTransform FactsRow;   // left of the facts line: owners may put a prompt here (tips)
        readonly RectTransform fill;

        // Heights above the bottom edge (1080 reference), shared so the context blocks above line up.
        public const float Top = 202f;          // top of the caption: owners place their own content above this

        public LoadingBand(Transform root)
        {
            const float Inset = Tokens.Metrics.PageInset;
            Facts = Kit.Label(root, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft,
                Vector2.zero, new Vector2(1, 0), new Vector2(Inset, 94), new Vector2(-760, 122));
            var row = Kit.Child("Facts Row", root);
            FactsRow = (RectTransform)row.transform;
            Kit.Fill(row, Vector2.zero, new Vector2(1, 0), new Vector2(Inset, 88), new Vector2(-760, 124));
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var track = Kit.Place(Kit.Child("Track", root), Vector2.zero, new Vector2(1, 0), new Vector2(Inset, 132), new Vector2(-Inset, 136));
            Kit.Img(track, Theme.Thumbnail, false);
            var f = Kit.Place(Kit.Child("Fill", track.transform), Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            Kit.Img(f, Theme.Accent, false);   // Accent progress bar: Nick's startup spec (#FFAA2F thin bar), board Startup 6 for matches
            fill = (RectTransform)f.transform;
            Status = Kit.Label(root, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft,
                Vector2.zero, new Vector2(1, 0), new Vector2(Inset, 146), new Vector2(-260, 172));
            Caption = Kit.Label(root, "", TS.SectionLabel, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft,
                Vector2.zero, new Vector2(1, 0), new Vector2(Inset, 178), new Vector2(-260, 202));
            Percent = Kit.Label(root, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerRight,
                new Vector2(1, 0), new Vector2(1, 0), new Vector2(-250, 144), new Vector2(-Inset, 190));
            int build = 0; bool beta = false;
            try { build = GameManager.instance.buildNumber; beta = GameManager.instance.isBeta; } catch { }
            Kit.Label(root, StartupModel.VersionLine(build, beta, Plugin.Version), TS.SectionLabel, FontStyle.Bold, Theme.Disabled, TextAnchor.MiddleRight,
                new Vector2(1, 0), new Vector2(1, 0), new Vector2(-760, 40), new Vector2(-Inset, 80)).raycastTarget = false;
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
