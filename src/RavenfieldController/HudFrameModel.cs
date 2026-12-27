// The HUD panels' worn housings (Nick 27 Dec 2026, "Rugged housings"), as numbers: how a panel of any size is cut out of the drawn
// housing, and what each part of the HUD is that sits in one. Sizes match tools/gen_hud.py. Unity-free (tests/HudFrameTests.cs).
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // Housing = title band, rubber corners. Strip = low, wide panel with a screw in each end cap (compass, flight readouts).
    // Frame = the housing without its band, for menu panels that have their own heading and for pictures.
    internal enum HousingKind { Housing, Strip, Frame }

    // One piece of the frame: where it goes in the panel (origin bottom left) and what it shows of the picture (0..1, bottom up).
    internal struct FramePiece { public float X0, Y0, X1, Y1, U0, V0, U1, V1; }

    internal static class HudFrameModel
    {
        public const float ArtScale = 1.5f, Screw = 14f, Lead = 53f, LampW = 20f, LampH = 8f;   // Lead = where a housing's title starts
        // The housing round the glass.
        public static float Left(HousingKind k) => k == HousingKind.Strip ? 30f : 13f;
        public static float Top(HousingKind k) => k == HousingKind.Housing ? 25f : k == HousingKind.Strip ? 7f : 13f;
        public static float Bottom(HousingKind k) => k == HousingKind.Strip ? 7f : 13f;
        public static float Width(HousingKind k, float content) => content + 2f * Left(k);
        public static float Height(HousingKind k, float content) => content + Top(k) + Bottom(k);
        // The drawn picture, in canvas units.
        public static float ArtW(HousingKind k) => k == HousingKind.Strip ? 1100f : 560f;
        public static float ArtH(HousingKind k) => k == HousingKind.Strip ? 240f : 560f;

        // The right and lower Cap units come from the picture's right and lower edges, everything else from its upper left, so
        // corners, screws and scratches keep their size. The seams lie where the rubber corners end.
        const float Cap = 46f;
        public static void Cut(HousingKind k, float w, float h, List<FramePiece> into)
        {
            into.Clear();
            if (w <= 0f || h <= 0f) return;
            float cx = Math.Min(Cap, w / 2f), cy = Math.Min(Cap, h / 2f), aw = ArtW(k), ah = ArtH(k);
            if (w > aw || h > ah) { Ring(w, h, cx, cy, aw, ah, into); return; }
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

        // A panel larger than the picture (menus): four corners, and between them the picture's edges over and over, every other
        // one mirrored so the joints match. Its middle is only glass, so nothing is drawn there.
        static void Ring(float w, float h, float cx, float cy, float aw, float ah, List<FramePiece> into)
        {
            for (int side = 0; side < 2; side++)
            {
                float y0 = side == 0 ? 0f : h - cy, v0 = side == 0 ? 0f : 1f - cy / ah;      // lower, upper edge
                into.Add(new FramePiece { X0 = 0f, X1 = cx, Y0 = y0, Y1 = y0 + cy, U0 = 0f, U1 = cx / aw, V0 = v0, V1 = v0 + cy / ah });
                into.Add(new FramePiece { X0 = w - cx, X1 = w, Y0 = y0, Y1 = y0 + cy, U0 = 1f - cx / aw, U1 = 1f, V0 = v0, V1 = v0 + cy / ah });
                float run = aw - 2f * cx, at = cx; bool flip = false;
                for (; at < w - cx - 0.01f; at += run, flip = !flip)
                {
                    float len = Math.Min(run, w - cx - at), a = flip ? 1f - cx / aw : cx / aw, b = flip ? a - len / aw : a + len / aw;
                    into.Add(new FramePiece { X0 = at, X1 = at + len, Y0 = y0, Y1 = y0 + cy, U0 = a, U1 = b, V0 = v0, V1 = v0 + cy / ah });
                }
                float x0 = side == 0 ? 0f : w - cx, u0 = side == 0 ? 0f : 1f - cx / aw;      // left, right edge
                run = ah - 2f * cy; at = cy; flip = false;
                for (; at < h - cy - 0.01f; at += run, flip = !flip)
                {
                    float len = Math.Min(run, h - cy - at), a = flip ? 1f - cy / ah : cy / ah, b = flip ? a - len / ah : a + len / ah;
                    into.Add(new FramePiece { X0 = x0, X1 = x0 + cx, Y0 = at, Y1 = at + len, U0 = u0, U1 = u0 + cx / aw, V0 = a, V1 = b });
                }
            }
        }

        // A part that leaves the housing while it is quiet (a = QuietPanel's opacity): first its contents fade, then the
        // housing closes; coming back it opens first.
        public static float PartAlpha(float a) => Clamp01(2f * a - 1f);
        public static float PartRoom(float a) { float t = Clamp01(2f * a); return t * t * (3f - 2f * t); }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
