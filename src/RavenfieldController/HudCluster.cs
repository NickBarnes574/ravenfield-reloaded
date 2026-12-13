// Arcade HUD revision (Nick 12 Dec 2026, option A "Integrated Cluster", Reloaded_Arcade_HUD_Revision): the compass
// and the objectives bar are one top-center surface. Upper part: compass tape (world +Z north, clockwise, the active
// camera's yaw, 150° span), numeric heading over a fixed Accent caret, cardinal/intercardinal labels every 45°,
// numbers every 15°, minor ticks every 5°. Lower part, only where the mode has them (Battle, Point Match): the
// existing score / armies / lettered objective row, under a thin divider. Many objectives: the panel grows, then
// spacing tightens, then the badges wrap into balanced rows (ClusterModel). Spec Ops and other modes: compass only,
// no divider or empty space. Capture progress, Spec Ops notifications and vehicle warnings sit under whatever the
// cluster occupies (TopStackBottom). Facts and plans are pure (CompassModel.cs); this file is the uGUI view.
//
// Settings: the compass is a HUD element ("Compass": show / opacity / size, presets, safe area) next to "Objectives
// and score". Deviation (documented): one surface has one size, so the cluster takes the Compass size while the
// compass shows and the Objectives size otherwise; each part keeps its own opacity.
using System;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Hud
    {
        static GameObject cluster, compassPart, rowPart;
        static RectTransform clusterRt, compassRt, rowRt, tapeRt, flagsRt;
        static Image dividerImg;
        static Text headingText;
        static readonly Image[] tickImgs = new Image[72];        // one per 5°
        static readonly Text[] tapeLabels = new Text[24];        // one per 15°
        static float heading, lastStableHeading;
        static string shownHeadingText;
        static ClusterParts shownParts;
        static int planFlags = -1, planDigits = -1; static float planSides = -1f, planSafeW = -1f, planSide = -1f; static bool planCompass;
        static ClusterPlan plan;
        static float clusterScale = 1f, clusterH;
        static bool clusterVisible;
        static float scoreSlotW;

        // Distance from the top of the safe area to the bottom of the cluster (canvas units, scaled), 0 when hidden.
        public static float TopStackBottom => clusterVisible ? TopInset + clusterH * clusterScale : 0f;
        const float TopInset = Tokens.Space.L;
        // Developer capture fixture: synthetic objectives for the layout boards (Debug.HudFixtureFlags, never saved).
        internal static int FixtureFlags;
        internal static float CompassHeading => heading;   // for the HudShots heading cross-check

        static void BuildCluster(Transform t)
        {
            cluster = Kit.Child("RF Hud Cluster", t);
            clusterRt = (RectTransform)cluster.transform;
            clusterRt.anchorMin = clusterRt.anchorMax = clusterRt.pivot = new Vector2(0.5f, 1);
            clusterRt.anchoredPosition = new Vector2(0, -TopInset);
            clusterRt.sizeDelta = new Vector2(ClusterModel.CompassMinW, ClusterModel.CompassH);
            var back = Kit.Img(cluster, Backing, true);
            Kit.Round(back, Kit.Radius.Panel);
            backings.Add(back);

            // ---- compass ----
            compassPart = Kit.Child("Compass", cluster.transform);
            compassRt = (RectTransform)compassPart.transform;
            compassRt.anchorMin = new Vector2(0, 1); compassRt.anchorMax = new Vector2(1, 1); compassRt.pivot = new Vector2(0.5f, 1);
            compassRt.anchoredPosition = Vector2.zero; compassRt.sizeDelta = new Vector2(0, ClusterModel.CompassH);
            compassPart.AddComponent<CanvasGroup>().blocksRaycasts = false;
            headingText = Kit.Label(compassPart.transform, "000°", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-60, -30), new Vector2(60, -4));
            var caret = Kit.Child("Caret", compassPart.transform);
            var crt = (RectTransform)caret.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 1); crt.anchoredPosition = new Vector2(0, -31); crt.sizeDelta = new Vector2(14, 9);
            var ci = caret.AddComponent<Image>(); ci.sprite = Kit.Sprite(Triangle()); ci.color = Theme.Accent; ci.raycastTarget = false;

            var tape = Kit.Child("Tape", compassPart.transform);
            tapeRt = (RectTransform)tape.transform;
            tapeRt.anchorMin = new Vector2(0, 1); tapeRt.anchorMax = new Vector2(1, 1); tapeRt.pivot = new Vector2(0.5f, 1);
            tapeRt.offsetMin = new Vector2(ClusterModel.Pad, -ClusterModel.CompassH + 6); tapeRt.offsetMax = new Vector2(-ClusterModel.Pad, -40);
            tape.AddComponent<RectMask2D>();
            for (int i = 0; i < tickImgs.Length; i++)
            {
                int b = i * 5;
                var mk = CompassModel.Mark(b);
                var go = Kit.Child("Tick " + b, tape.transform);
                var rt = (RectTransform)go.transform;
                float h = mk == CompassMark.Cardinal ? 16f : mk == CompassMark.Major ? 13f : 7f;   // 1080p units: tick lengths of the board
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.pivot = new Vector2(0.5f, 0);
                rt.sizeDelta = new Vector2(mk == CompassMark.Minor ? 1.5f : 2.5f, h);
                var img = go.AddComponent<Image>(); img.raycastTarget = false;
                img.color = mk == CompassMark.Minor ? Theme.TextSecondary : Theme.TextPrimary;
                tickImgs[i] = img;
            }
            for (int i = 0; i < tapeLabels.Length; i++)
            {
                int b = i * 15;
                bool card = b % 45 == 0;
                var go = Kit.Child("Label " + b, tape.transform);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.pivot = new Vector2(0.5f, 1);
                rt.sizeDelta = new Vector2(56, 24);
                var tx = Kit.Txt(go, CompassModel.Label(b), card ? TS.Body : TS.SmallStatus, card ? FontStyle.Bold : FontStyle.Normal,
                    card ? Theme.TextPrimary : Theme.TextSecondary, TextAnchor.MiddleCenter);
                tx.raycastTarget = false;
                tapeLabels[i] = tx;
            }
            // Fixed Accent heading tick in the tape's tick row.
            var ct = Kit.Child("Center", tape.transform);
            var ctr = (RectTransform)ct.transform;
            ctr.anchorMin = ctr.anchorMax = new Vector2(0.5f, 0); ctr.pivot = new Vector2(0.5f, 0); ctr.sizeDelta = new Vector2(2.5f, 18f);
            var cimg = ct.AddComponent<Image>(); cimg.color = Theme.Accent; cimg.raycastTarget = false;

            // ---- divider ----
            var dv = Kit.Child("Divider", cluster.transform);
            var drt = (RectTransform)dv.transform;
            drt.anchorMin = new Vector2(0, 1); drt.anchorMax = new Vector2(1, 1); drt.pivot = new Vector2(0.5f, 1);
            drt.offsetMin = new Vector2(ClusterModel.Pad, -ClusterModel.CompassH - ClusterModel.DividerH); drt.offsetMax = new Vector2(-ClusterModel.Pad, -ClusterModel.CompassH);
            dividerImg = dv.AddComponent<Image>(); dividerImg.color = Theme.Divider; dividerImg.raycastTarget = false;

            // ---- objective row (the existing bar's contents) ----
            rowPart = Kit.Child("Objectives", cluster.transform);
            rowRt = (RectTransform)rowPart.transform;
            rowRt.anchorMin = new Vector2(0, 0); rowRt.anchorMax = new Vector2(1, 0); rowRt.pivot = new Vector2(0.5f, 0);
            rowRt.anchoredPosition = Vector2.zero; rowRt.sizeDelta = new Vector2(0, ClusterModel.RowH);
            rowPart.AddComponent<CanvasGroup>().blocksRaycasts = false;
            scoreL = RowText("Score L", TS.Heading, FontStyle.Bold, Screens.TeamColorOf(0), TextAnchor.MiddleRight);
            reserveL = RowText("Armies L", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight);
            reserveR = RowText("Armies R", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            scoreR = RowText("Score R", TS.Heading, FontStyle.Bold, Screens.TeamColorOf(1), TextAnchor.MiddleLeft);
            var fl = Kit.Child("Flags", rowPart.transform);
            flagsRt = (RectTransform)fl.transform;
            flagsRt.anchorMin = flagsRt.anchorMax = flagsRt.pivot = new Vector2(0.5f, 0.5f);
            flagsRt.anchoredPosition = Vector2.zero; flagsRt.sizeDelta = Vector2.zero;
            dotRow = flagsRt;
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i] = MakeDot(flagsRt);
                var rt = (RectTransform)dots[i].Go.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            }
            scoreDigits = 0; FitScores(3);
            barPanel = cluster;   // the old bar's references (map rule, fades) now mean the cluster
            cluster.SetActive(false);
        }

        static Text RowText(string name, int size, FontStyle style, Color c, TextAnchor a)
        {
            var go = Kit.Child(name, rowPart.transform);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            var tx = Kit.Txt(go, "", size, style, c, a);
            tx.raycastTarget = false; tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            return tx;
        }

        static Texture2D triangle;
        // Downward caret mask (white, anti-aliased edges): a texture mask, tinted Accent by the Image.
        static Texture2D Triangle()
        {
            if (triangle != null) return triangle;
            const int W = 28, H = 18;
            triangle = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fy = (y + 0.5f) / H;                 // 0 bottom (the point) .. 1 top
                    float half = fy * W / 2f;
                    float d = half - Mathf.Abs(x + 0.5f - W / 2f);
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(d + 0.5f) * 255f));
                }
            triangle.SetPixels32(px); triangle.Apply();
            return triangle;
        }

        // Every frame while the HUD shows.
        static void RefreshCluster(BarFacts b, HudFacts f)
        {
            bool compassOn = Shown(HudElement.Compass), objectivesOn = Shown(HudElement.Objectives);
            var parts = ClusterModel.Parts(compassOn, objectivesOn, BarModel.BarShown(b), f.Alive);
            bool show = parts.Any && !f.MapOpen;
            if (show != clusterVisible) { clusterVisible = show; cluster.SetActive(show); shownBarOn = show; }
            if (!show) { PlaceBelowCluster(); return; }

            bool partsChanged = parts.Compass != shownParts.Compass || parts.Row != shownParts.Row;
            if (partsChanged)
            {
                shownParts = parts;
                compassPart.SetActive(parts.Compass);
                rowPart.SetActive(parts.Row);
                dividerImg.gameObject.SetActive(parts.Divider);
                planFlags = -1;
            }
            if (parts.Row) RefreshRowValues(b);
            LayoutCluster(b, parts);
            if (parts.Compass) RefreshCompass();
            PlaceBelowCluster();
        }

        static void RefreshRowValues(BarFacts b)
        {
            if (GameModeBase.activeGameMode != fitFor) { fitFor = GameModeBase.activeGameMode; scoreDigits = 0; FitScores(3); }
            FitScores(Math.Max(Digits(Math.Max(b.Score[0], 0)), Digits(Math.Max(b.Score[1], 0))));
            if (b.Score[0] != shownScoreL) { shownScoreL = b.Score[0]; scoreL.text = BarModel.ScoreText(b, 0); scoreL.gameObject.SetActive(b.Score[0] >= 0); planFlags = -1; }
            if (b.Score[1] != shownScoreR) { shownScoreR = b.Score[1]; scoreR.text = BarModel.ScoreText(b, 1); scoreR.gameObject.SetActive(b.Score[1] >= 0); planFlags = -1; }
            if (b.Reserve[0] != shownResL) { shownResL = b.Reserve[0]; reserveL.text = BarModel.ReserveText(b, 0); reserveL.gameObject.SetActive(b.Reserve[0] >= 0); planFlags = -1; }
            if (b.Reserve[1] != shownResR) { shownResR = b.Reserve[1]; reserveR.text = BarModel.ReserveText(b, 1); reserveR.gameObject.SetActive(b.Reserve[1] >= 0); planFlags = -1; }
            if (b.Flags != shownFlags) { shownFlags = b.Flags; for (int i = 0; i < dots.Length; i++) dots[i].Go.SetActive(i < b.Flags); planFlags = -1; }
            for (int i = 0; i < b.Flags && i < dots.Length; i++)
            {
                var d = dots[i];
                if (!ReferenceEquals(d.L, b.Letter[i])) { d.L = b.Letter[i]; d.Letter.text = b.Letter[i] ?? ""; }
                if (d.Owner != b.Owner[i]) { d.Owner = b.Owner[i]; d.Fill.color = Screens.TeamColorOf(b.Owner[i]); }
                int ring = i == b.Here ? 1 : b.Contested[i] ? 2 : 0;
                if (ring != d.Ring_)
                {
                    d.Ring_ = ring; d.Ring.enabled = ring != 0;
                    d.Ring.color = ring == 1 ? Theme.TextPrimary : Theme.Warning;
                }
            }
        }

        // Cluster width (cluster units) that stays clear of the Spec Ops mission panel at the top left, mirrored
        // so the cluster remains centered. 0 when no panel shows. sidePanelRight = the panel's right edge plus a gap,
        // from the screen center in cluster units (for CompassShift).
        static float sidePanelRight;
        static float SideLimit()
        {
            Rect r;
            sidePanelRight = float.NegativeInfinity;
            if (clusterRt == null || !Objectives.PanelScreenRect(out r)) return 0f;
            float scale = clusterRt.lossyScale.x;
            if (scale <= 0f) return 0f;
            sidePanelRight = (r.xMax - Screen.width / 2f) / scale + Tokens.Space.M;
            return Mathf.Max(1f, -2f * sidePanelRight);
        }

        static float TextW(Text t) => t != null && t.gameObject.activeSelf && !string.IsNullOrEmpty(t.text) ? Mathf.Ceil(t.preferredWidth) + 2f : 0f;

        static void LayoutCluster(BarFacts b, ClusterParts parts)
        {
            float safeW = safe != null ? safe.rect.width / Mathf.Max(0.01f, clusterScale) : 1920f;
            float gap = Tokens.Space.M;
            float resLW = TextW(reserveL), resRW = TextW(reserveR);
            float scoreW = scoreSlotW;
            float sides = 0f;
            if (parts.Row)
            {
                sides = 2f * scoreW + resLW + resRW + 2f * gap + (resLW > 0 ? gap : 0f) + (resRW > 0 ? gap : 0f);
                if (b.Flags == 0) sides -= gap;
            }
            int flags = parts.Row ? b.Flags : 0;
            float side = !parts.Row && parts.Compass ? SideLimit() : 0f;
            // Centered unless even the floor width would sit under the mission panel; then it moves right of it.
            float shift = side > 0f ? ClusterModel.CompassShift(sidePanelRight, ClusterModel.CompassOnlyWidth(safeW, side) / 2f) : 0f;
            if (Mathf.Abs(clusterRt.anchoredPosition.x - shift * clusterScale) > 0.5f) clusterRt.anchoredPosition = new Vector2(shift * clusterScale, -TopInset);
            if (flags == planFlags && Mathf.Approximately(sides, planSides) && Mathf.Approximately(safeW, planSafeW) && Mathf.Abs(side - planSide) < 1f && parts.Compass == planCompass && scoreDigits == planDigits) return;
            planFlags = flags; planSides = sides; planSafeW = safeW; planSide = side; planCompass = parts.Compass; planDigits = scoreDigits;
            plan = ClusterModel.Plan(flags, sides, parts.Compass, safeW);
            if (!parts.Row && parts.Compass) plan.Width = ClusterModel.CompassOnlyWidth(safeW, side);
            clusterH = ClusterModel.Height(parts, plan);
            clusterRt.sizeDelta = new Vector2(plan.Width, clusterH);
            if (!parts.Row) return;

            float rowH = ClusterModel.RowSectionH(plan);
            rowRt.sizeDelta = new Vector2(0, rowH);
            float half = plan.RowWidth / 2f;
            float x = -half - (flags > 0 ? gap : 0f);
            Place(reserveL, x, resLW, true); if (resLW > 0) x -= resLW + gap;
            Place(scoreL, x, scoreW, true);
            x = half + (flags > 0 ? gap : 0f);
            Place(reserveR, x, resRW, false); if (resRW > 0) x += resRW + gap;
            Place(scoreR, x, scoreW, false);

            // Badges: balanced rows, centered, in objective order.
            int idx = 0;
            float top = (plan.Rows - 1) * (plan.Badge + ClusterModel.RowGapY) / 2f;
            for (int r = 0; r < plan.Rows; r++)
            {
                int n = plan.PerRow[r];
                float w = ClusterModel.BadgesW(n, plan.Badge, plan.Gap);
                for (int i = 0; i < n && idx < dots.Length; i++, idx++)
                {
                    var rt = (RectTransform)dots[idx].Go.transform;
                    rt.sizeDelta = new Vector2(plan.Badge, plan.Badge);
                    rt.anchoredPosition = new Vector2(-w / 2f + plan.Badge / 2f + i * (plan.Badge + plan.Gap), top - r * (plan.Badge + ClusterModel.RowGapY));
                    dots[idx].Letter.fontSize = plan.Compressed ? TS.SectionLabel : TS.Secondary;
                }
            }
        }

        // Right-aligned (left side) or left-aligned (right side) text whose inner edge sits at x.
        static void Place(Text t, float x, float w, bool leftSide)
        {
            if (t == null) return;
            var rt = (RectTransform)t.transform;
            rt.sizeDelta = new Vector2(Mathf.Max(w, 1f), ClusterModel.RowH);
            rt.anchoredPosition = new Vector2(leftSide ? x - w / 2f : x + w / 2f, 0f);
        }

        // The active camera's yaw (the same matrix the game's minimap arrow uses), world +Z north.
        static void RefreshCompass()
        {
            Vector3 fw = Vector3.forward, up = Vector3.up;
            bool got = false;
            try
            {
                var pc = LocalPlayer.controller;
                if (pc != null)
                {
                    var m = pc.activeCameraLocalToWorldMatrix;
                    fw = m.MultiplyVector(Vector3.forward); up = m.MultiplyVector(Vector3.up); got = true;
                }
            }
            catch { }
            if (!got) { var cam = Camera.main; if (cam != null) { fw = cam.transform.forward; up = cam.transform.up; } }
            heading = CompassModel.Heading(fw.x, fw.y, fw.z, up.x, up.y, up.z, lastStableHeading);
            lastStableHeading = heading;

            string ht = CompassModel.HeadingText(heading);
            if (!ReferenceEquals(ht, shownHeadingText) && ht != shownHeadingText) { shownHeadingText = ht; headingText.text = ht; }
            float w = tapeRt.rect.width;
            for (int i = 0; i < tickImgs.Length; i++)
            {
                var off = CompassModel.Offset(i * 5, heading, w);
                var go = tickImgs[i].gameObject;
                if (off.HasValue) { if (!go.activeSelf) go.SetActive(true); ((RectTransform)go.transform).anchoredPosition = new Vector2(off.Value, 0f); }
                else if (go.activeSelf) go.SetActive(false);
            }
            for (int i = 0; i < tapeLabels.Length; i++)
            {
                float bearing = i * 15;
                var off = CompassModel.Offset(bearing, heading, w);
                bool on = off.HasValue && !CompassModel.LabelHidden(bearing, heading) && Mathf.Abs(off.Value) < w / 2f - 14f;
                var go = tapeLabels[i].gameObject;
                if (on) { if (!go.activeSelf) go.SetActive(true); ((RectTransform)go.transform).anchoredPosition = new Vector2(off.Value, 0f); }
                else if (go.activeSelf) go.SetActive(false);
            }
        }

        // Capture progress, Spec Ops notifications and vehicle warnings stack under the cluster.
        static void PlaceBelowCluster()
        {
            float top = clusterVisible ? TopStackBottom + Tokens.Metrics.CardGap : TopInset;
            if (capturePanel != null) ((RectTransform)capturePanel.transform).anchoredPosition = new Vector2(0, -top);
            Objectives.SetNoteTop(top);
            BelowCapture = top + (shownCaptureOn ? CaptureH * ElementScale(HudElement.Objectives) + Tokens.Metrics.CardGap : 0f);
        }

        // Where the next top-center item (vehicle warning) goes: under the cluster and the capture panel.
        public static float BelowCapture { get; private set; } = 96f;

        // Applies the per-part opacity and the shared size (see header).
        static void ApplyClusterLayout()
        {
            if (cluster == null) return;
            bool compassOn = Shown(HudElement.Compass);
            clusterScale = compassOn ? ElementScale(HudElement.Compass) : ElementScale(HudElement.Objectives);
            cluster.transform.localScale = new Vector3(clusterScale, clusterScale, 1f);
            compassPart.GetComponent<CanvasGroup>().alpha = ElementAlpha(HudElement.Compass);
            rowPart.GetComponent<CanvasGroup>().alpha = ElementAlpha(HudElement.Objectives);
            var cg = cluster.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = 1f;
            planFlags = -1;
        }
    }
}
