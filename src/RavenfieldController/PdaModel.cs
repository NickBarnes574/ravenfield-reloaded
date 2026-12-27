// The PDA command view (Nick, 26 Dec 14:45 UTC), the pure part: view movement, who is selected, routes, two-point orders.
// Runtime in Pda.cs, tests in tests/PdaTests.cs. World distances are meters.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // An order that needs a second point: pick it on the wheel, move the view, A confirms, B cancels.
    internal enum PdaTwoStep { None, Place, Overwatch, Surround, Smoke }

    internal static class PdaModel
    {
        public const string KOn = "x:so09.pda";      // Spec Ops match rule, default On ("0" = off)

        // ---------- raising it: third person over the shoulder, then into the screen ----------
        public const float RaiseSeconds = 0.35f, DollySeconds = 0.55f;
        public const float OpenSeconds = RaiseSeconds + DollySeconds;
        public static float Dolly(float t)
        {
            float k = Clamp((t - RaiseSeconds) / DollySeconds, 0f, 1f);
            return k * k * (3f - 2f * k);
        }

        // ---------- the view: Half = meters from the middle to the top edge of the screen ----------
        public const float HalfMin = 18f, HalfStart = 60f, HalfMaxLimit = 550f;
        public const float ZoomPerSecond = 1.6f;     // e-folds per second at full trigger
        public const float PanPerSecond = 1.15f;     // screen half heights per second at full stick
        // Scan lines: every period (whole pixels, about 4 at 1080p) has a dark half. Light enough to read text through.
        public const int ScanTexels = 8;
        public const float ScanAlpha = 0.28f, BandAlpha = 0.05f, BandHeight = 0.18f, BandSeconds = 7f;
        public static int ScanPeriod(int screenHeight) { int p = (int)System.Math.Round(screenHeight / 270.0 / 2.0) * 2; return p < 2 ? 2 : p; }
        // Top of the rolling band as a part of the screen height: starts above the top edge, ends below the bottom.
        public static float BandTop(float time) { float t = time / BandSeconds; t -= (float)System.Math.Floor(t); return t * (1f + BandHeight) - BandHeight; }

        public const float Fov = 30f;                // narrow: buildings lean very little

        public static float HalfMax(float mapHalf) { return Clamp(mapHalf, 80f, HalfMaxLimit); }
        // dir > 0 zooms in.
        public static float Zoom(float half, float dir, float dt, float max) { return Clamp(half * (float)Math.Exp(-dir * ZoomPerSecond * dt), HalfMin, max); }
        public static float ZoomStep(float half, float steps, float max) { return Clamp(half * (float)Math.Pow(0.85, steps), HalfMin, max); }
        public static float Height(float half) { return half / (float)Math.Tan(Fov * 0.5 * Math.PI / 180.0); }

        // Meters to move this frame; squared response like the tactical map's cursor.
        public static V2 Pan(float sx, float sy, float dt, float half, float deadzone)
        {
            float m = (float)Math.Sqrt(sx * sx + sy * sy);
            if (m <= deadzone || m <= 0f) return new V2(0f, 0f);
            float k = Math.Min(1f, (m - deadzone) / (1f - deadzone)), v = k * k * PanPerSecond * half * dt;
            return new V2(sx / m * v, sy / m * v);
        }

        // ---------- who the next order is for: 0 = whole squad, 1..n = that soldier ----------
        public static int Cycle(int now, int dir, int soldiers) { int n = soldiers + 1; return ((now + dir) % n + n) % n; }

        // ---------- two-step orders ----------
        public const float DragMin = 4f;             // shorter than this = a tap: he picks his own facing
        public const float StillMin = 0f;
        // Not moved = the usual size (SquadTactics' own limits).
        public static float SurroundRadius(float dragged) { return SquadTacticsModel.Radius(dragged < DragMin ? 0f : dragged); }

        public static string StepHint(PdaTwoStep s)
        {
            switch (s)
            {
                case PdaTwoStep.Place: return "Release where they should look";
                case PdaTwoStep.Overwatch: return "Move to what they should watch";
                case PdaTwoStep.Surround: return "Move out to set how wide";
                case PdaTwoStep.Smoke: return "Move to the end of the smoke line";
                default: return "";
            }
        }
        public static string StepConfirm(PdaTwoStep s)
        {
            return s == PdaTwoStep.Overwatch ? "Watch this" : s == PdaTwoStep.Surround ? "Surround" : "Fire smoke";
        }

        // ---------- routes ----------
        public const int MaxPoints = 6;
        public const float ArriveSoldier = 5f, ArriveSquad = 10f, GiveUpSeconds = 120f;
        // Next leg when they are there, or when they evidently can't get there.
        public static bool NextLeg(bool squad, float distance, float legSeconds) { return distance <= (squad ? ArriveSquad : ArriveSoldier) || legSeconds >= GiveUpSeconds; }

        // ---------- opening and closing ----------
        // Null = it opens. Shown when it doesn't.
        public static string Block(bool on, bool coop, bool alive, bool seated, bool awkward, string radio)
        {
            if (!on) return "Off in the match settings";
            if (coop) return "Single player only for now";
            if (!alive) return "Deploy first";
            if (seated) return "On foot only";
            if (awkward) return "Get on your feet first";
            return radio;
        }

        // ---------- what the picture shows ----------
        public const float KnownSeconds = 6f;        // an enemy your side has lost sight of fades from the picture after this long

        static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
    }

    // The casing around the live view (Nick, 27 Dec 16:44 UTC), in reference pixels (1080 high). The same numbers as tools/gen_pda.py,
    // which draws the picture (1920 x 1080). Drawn in PdaFrame.cs.
    internal static class PdaFrameModel
    {
        public const float Side = 44f, Top = 36f, Bottom = 62f, OuterRadius = 46f;
        public const float Cap = 320f;               // left and right part that is never stretched; the middle takes the rest
        public const float Status = 30f;             // the line along the top of the screen; with it the crosshair is in the middle of what is left
        public const float LightRight = 236f, LightTop = 13f, LightWidth = 30f, LightHeight = 10f;
        public const float StripInset = 196f, StripMiddle = 31f;       // the strip with the button labels, its middle above the lower edge

        // How much of the screen the map gets.
        public static float MapShare(float w, float h) { return (w - 2f * Side) * (h - Top - Bottom) / (w * h); }

        // ---------- the screen comes on while he raises it ----------
        public const float DarkSeconds = 0.22f, OnSeconds = 0.72f;
        public static float Open(float t) { float k = Clamp01((t - DarkSeconds) / 0.16f); return k * k * (3f - 2f * k); }
        // 0 = dark, 1 = full: comes up with one flicker.
        public static float Backlight(float t)
        {
            float k = Clamp01((t - DarkSeconds) / (OnSeconds - DarkSeconds));
            return k > 0.38f && k < 0.52f ? k * 0.45f : (float)Math.Sqrt(k);
        }

        // ---------- the light on the glass: alpha at x, y (0..1 from the top left) ----------
        public const float GlareMax = 0.10f;
        public static float Glare(float x, float y)
        {
            float d = x + y * 0.42f;                 // the bands lean
            float a = Band(d, 0.30f, 0.13f) + 0.6f * Band(d, 0.52f, 0.045f) + 0.35f * Band(d, 1.16f, 0.09f);
            return GlareMax * Math.Min(1f, a) * (1f - 0.75f * Clamp01(y));
        }
        static float Band(float d, float at, float half) { float k = Clamp01(1f - Math.Abs(d - at) / half); return k * k * (3f - 2f * k); }

        // ---------- the status line ----------
        // 1..4 bars: how far inside the beacon's range you stand.
        public static int Bars(float away, float range) { return range <= 0f ? 1 : Math.Max(1, Math.Min(4, 4 - (int)(away / range * 4f))); }
        public const float ScaleMaxPx = 170f;
        // A round distance (1, 2 or 5 times ten) that is at most ScaleMaxPx long. half = meters from the middle to the top edge.
        public static float ScaleMeters(float half)
        {
            float max = ScaleMaxPx * half * 2f / Tokens.ReferenceHeight, ten = (float)Math.Pow(10, Math.Floor(Math.Log10(max)));
            return max >= 5f * ten ? 5f * ten : max >= 2f * ten ? 2f * ten : ten;
        }
        static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }
    }
}
