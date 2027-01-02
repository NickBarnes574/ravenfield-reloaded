// The two marks of a turret you turn by looking (Nick 2 Jan 2027: "the War Thunder type reticles where one follows the turret"),
// as numbers: where you look = four lines and a dot in the middle of the screen; where the gun points = a ring that swims after it
// and closes once the gun is there. Same strokes as the crosshair on foot (CrosshairModel). Unity-free (tests/TurretSightTests.cs);
// drawing and the game's side: TurretSight.cs. Pixels at 1080p.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal static class TurretSightModel
    {
        public const float Ring = 24f, Ticks = 32f, TickLength = 10f;      // the ring's line; where the four lines begin: the ring fits between them with air on both sides
        public const float Pointer = 58f, PointerSize = 9f;                // the small arrow while the gun is out of the picture, clear of the lines and far inside the spotting arrows (186)
        public const float RangeAt = 50f;                                  // the distance stands under the lower line
        public const float OpenHalf = 29f, ClosedHalf = 45f;               // degrees: half of each quarter of the ring, as the shotgun's ring on foot; 45 = one whole ring
        public const float Near = 5f, Far = 9f, Same = 1.5f, CloseIn = 0.07f, Dim = 0.35f;
        // Same: closer than this the ring sits exactly round the dot, no half pixel beside it.
        public const int GapSteps = 6, LoadSteps = 48;                     // pictures of the ring: closing, and filling while it loads

        // Is the gun where you look? A little slack once it is there, so that the ring does not flicker over bumps.
        public static bool Laid(bool was, float apart) { return apart <= (was ? Far : Near); }
        public static float Close(float at, bool laid, float dt) { return CrosshairModel.Ease(at, laid ? 1f : 0f, dt, CloseIn); }

        public static int GapStep(float closed) { return (int)Math.Round(Math.Max(0f, Math.Min(1f, closed)) * GapSteps); }
        public static int LoadStep(float progress) { return Math.Min(LoadSteps - 1, (int)(Math.Max(0f, progress) * LoadSteps)); }

        // How far along the barrel its mark is drawn: the first thing it would hit, but never beyond the distance you look at. Else it
        // would sit beside your mark against the sky, because the camera looks from above the gun.
        public static float Reach(float hit, float look) { return Math.Min(hit, Math.Max(1f, look)); }

        // Is the gun's mark out of the picture? Then the arrow shows which way it points. x right, y up, z ahead: the barrel's direction
        // as the camera sees it. Degrees clockwise from the right-hand side; behind you only left or right counts.
        public static bool Outside(float sx, float sy, float ahead, float w, float h, float margin) { return ahead <= 0f || sx < margin || sy < margin || sx > w - margin || sy > h - margin; }
        public static float PointerAngle(float x, float y, float z)
        {
            if (z <= 0f) return x >= 0f ? 0f : 180f;
            return (float)(Math.Atan2(-y, x) * 180.0 / Math.PI);
        }

        // Four lines round the middle, scale = screen pixels per 1080p pixel.
        public static void AimBoxes(float scale, List<CrosshairBox> into)
        {
            into.Clear(); float t = CrosshairModel.Thick(CrosshairModel.Line, scale), h = t / 2f, g = h + (float)Math.Round(Ticks * scale), l = Math.Max(2f, (float)Math.Round(TickLength * scale));
            into.Add(new CrosshairBox { X = g, Y = -h, W = l, H = t }); into.Add(new CrosshairBox { X = -g - l, Y = -h, W = l, H = t });
            into.Add(new CrosshairBox { X = -h, Y = g, W = t, H = l }); into.Add(new CrosshairBox { X = -h, Y = -g - l, W = t, H = l });
        }

        // How much of the pixel at x, y (y down, from the middle) the ring covers, 0..1. r = its line, t = its thickness, edge = the dark rim's extra.
        // Four quarters that lie between the lines, `half` degrees to both sides of each diagonal.
        public static float Quarters(float x, float y, float r, float t, float edge, float half)
        {
            float on = Band(x, y, r, t + 2f * edge); if (on <= 0f || half >= ClosedHalf) return on;
            double a = Math.Atan2(Math.Abs(y), Math.Abs(x)) * 180.0 / Math.PI; float past = (float)((Math.Abs(a - 45.0) - half) * Math.PI / 180.0) * r - edge;
            return Math.Min(on, Part(past));
        }

        // The loaded part: clockwise from the top. progress 0..1.
        public static float Loaded(float x, float y, float r, float t, float progress)
        {
            float on = Band(x, y, r, t); if (on <= 0f || progress >= 1f) return on; if (progress <= 0f) return 0f;
            double a = Math.Atan2(x, -y); if (a < 0) a += 2 * Math.PI;
            float end = (float)(a - progress * 2 * Math.PI) * r, start = (float)(2 * Math.PI - a) * r;      // pixels past its end; just left of the top counts as before its start
            return Math.Min(on, Math.Max(Part(end), start < 0.5f ? 0.5f - start : 0f));
        }

        // An arrowhead pointing right, its tip at x = size / 2.
        public static float Arrow(float x, float y, float size, float t, float edge)
        {
            float bx = -size * 0.72f, by = size * 0.72f, px = x - size / 2f, py = Math.Abs(y);      // both arms are the same above and below
            float k = Math.Max(0f, Math.Min(1f, (px * bx + py * by) / (bx * bx + by * by))), dx = px - bx * k, dy = py - by * k;
            return Part((float)Math.Sqrt(dx * dx + dy * dy) - t / 2f - edge);
        }

        static float Band(float x, float y, float r, float t) { return Part(Math.Abs((float)Math.Sqrt(x * x + y * y) - r) - t / 2f); }
        static float Part(float outside) { return Math.Max(0f, Math.Min(1f, 0.5f - outside)); }
    }
}
