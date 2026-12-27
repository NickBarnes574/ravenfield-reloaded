// The HUD panels' worn housings (Nick 27 Dec 2026, "Rugged housings"), as numbers: how a panel of any size is cut out of the drawn
// housing, and what each part of the HUD is that sits in one. Sizes match tools/gen_hud.py. Unity-free (tests/HudFrameTests.cs).
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // Housing = title band, rubber corners. Strip = low, wide panel with a screw in each end cap (compass, flight readouts).
    internal enum HousingKind { Housing, Strip }

    // One piece of the frame: where it goes in the panel (origin bottom left) and what it shows of the picture (0..1, bottom up).
    internal struct FramePiece { public float X0, Y0, X1, Y1, U0, V0, U1, V1; }

    internal static class HudFrameModel
    {
        public const float ArtScale = 1.5f, Screw = 14f, Lead = 53f, LampW = 20f, LampH = 8f;   // Lead = where a housing's title starts
        // The housing round the glass.
        public static float Left(HousingKind k) => k == HousingKind.Housing ? 13f : 30f;
        public static float Top(HousingKind k) => k == HousingKind.Housing ? 25f : 7f;
        public static float Bottom(HousingKind k) => k == HousingKind.Housing ? 13f : 7f;
        public static float Width(HousingKind k, float content) => content + 2f * Left(k);
        public static float Height(HousingKind k, float content) => content + Top(k) + Bottom(k);
        // The drawn picture, in canvas units. No panel may be larger, or its middle would be stretched.
        public static float ArtW(HousingKind k) => k == HousingKind.Housing ? 560f : 1100f;
        public static float ArtH(HousingKind k) => k == HousingKind.Housing ? 560f : 240f;

        // The right and lower Cap units come from the picture's right and lower edges, everything else from its upper left, so
        // corners, screws and scratches keep their size. The seams lie where the rubber corners end.
        const float Cap = 46f;
        public static void Cut(HousingKind k, float w, float h, List<FramePiece> into)
        {
            into.Clear();
            if (w <= 0f || h <= 0f) return;
            float cx = Math.Min(Cap, w / 2f), cy = Math.Min(Cap, h / 2f), aw = ArtW(k), ah = ArtH(k);
            float srcW = Math.Min(w - cx, aw - cx), srcH = Math.Min(h - cy, ah - cy);
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 2; col++)
                    into.Add(new FramePiece
                    {
                        X0 = col == 0 ? 0f : w - cx, X1 = col == 0 ? w - cx : w,
                        Y0 = row == 0 ? cy : 0f, Y1 = row == 0 ? h : cy,
                        U0 = col == 0 ? 0f : 1f - cx / aw, U1 = col == 0 ? srcW / aw : 1f,
                        V0 = row == 0 ? 1f - srcH / ah : 0f, V1 = row == 0 ? 1f : cy / ah
                    });
        }

        // A part that leaves the housing while it is quiet (a = QuietPanel's opacity): first its contents fade, then the
        // housing closes; coming back it opens first.
        public static float PartAlpha(float a) => Clamp01(2f * a - 1f);
        public static float PartRoom(float a) { float t = Clamp01(2f * a); return t * t * (3f - 2f * t); }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
