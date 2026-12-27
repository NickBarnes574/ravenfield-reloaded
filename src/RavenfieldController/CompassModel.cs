// Arcade HUD revision (Nick 12 Dec 2026, Reloaded_Arcade_HUD_Revision option A): pure model of the integrated
// top-center cluster. Compass: world +Z = north, clockwise 000-359 (same as the vehicle HEADING readout and the
// tactical map's north arrow), following the active camera's yaw. Cluster: one surface holding the compass and,
// in capture modes, the score/objective row; it grows for many objectives, then tightens spacing, then wraps into
// balanced rows. Unity-free (tests/CompassTests.cs).
using System;

namespace RavenfieldController
{
    internal enum CompassMark { None, Minor, Major, Cardinal }

    internal static class CompassModel
    {
        public const float Span = 150f;            // degrees visible across the tape (board: 150°, whatever the width)

        // 0..360, never 360.
        public static float Wrap(float deg)
        {
            float d = deg % 360f;
            if (d < 0f) d += 360f;
            return d >= 360f ? 0f : d;
        }

        // Signed degrees from heading to bearing, -180..180 (handles 359 -> 000).
        public static float Delta(float bearing, float heading)
        {
            float d = Wrap(bearing - heading);
            return d > 180f ? d - 360f : d;
        }

        // Heading (degrees) of a camera from its forward and up vectors. Looking almost straight down or up the
        // forward vector has no useful ground direction, so the camera's up vector (down) or its reverse (up) is
        // used instead; with neither usable, returns fallback (the last stable heading).
        public static float Heading(float fx, float fy, float fz, float ux, float uy, float uz, float fallback)
        {
            float h2 = fx * fx + fz * fz;
            if (h2 > 0.04f) return Wrap((float)(Math.Atan2(fx, fz) * 180.0 / Math.PI));   // |horizontal| > 0.2
            float sx = fy < 0f ? ux : -ux, sz = fy < 0f ? uz : -uz;
            if (sx * sx + sz * sz > 0.04f) return Wrap((float)(Math.Atan2(sx, sz) * 180.0 / Math.PI));
            return Wrap(fallback);
        }

        // Kind of mark at a whole-degree bearing (multiples of 5 only).
        public static CompassMark Mark(int bearing)
        {
            int b = ((bearing % 360) + 360) % 360;
            if (b % 45 == 0) return CompassMark.Cardinal;
            if (b % 15 == 0) return CompassMark.Major;
            if (b % 5 == 0) return CompassMark.Minor;
            return CompassMark.None;
        }

        static readonly string[] Points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        // Tape label: N NE E ... every 45°, the number at the other 15° marks, null elsewhere.
        public static string Label(int bearing)
        {
            int b = ((bearing % 360) + 360) % 360;
            if (b % 45 == 0) return Points[b / 45];
            if (b % 15 == 0) return b.ToString();
            return null;
        }

        // The nearest of the eight points: "NW".
        public static string Point(float heading) => Points[(int)Math.Floor(Wrap(heading) / 45f + 0.5f) % 8];
        // The readout in the middle of the strip.
        public static string Readout(float heading) => Point(heading) + " " + HeadingText(heading);

        // Numeric readout under no other label: "030°".
        public static string HeadingText(float heading)
        {
            int h = (int)Math.Round(Wrap(heading));
            if (h >= 360) h = 0;
            return h.ToString("000") + "°";
        }

        // X offset (tape units) of a bearing, or null when it is outside the visible span.
        public static float? Offset(float bearing, float heading, float tapeWidth)
        {
            float d = Delta(bearing, heading);
            if (Math.Abs(d) > Span / 2f) return null;
            return d / Span * tapeWidth;
        }

        // The readout takes the middle of the strip: ticks and labels stop this far (tape units) from the center.
        public const float TickClear = 64f, LabelClear = 82f;
    }

    // Which parts of the cluster show (design spec section 3).
    internal struct ClusterParts
    {
        public bool Compass, Row;
        public bool Divider => Compass && Row;
        public bool Any => Compass || Row;
    }

    // How the objective row fits: panel width, badge size, gap, rows and badges per row.
    internal struct ClusterPlan
    {
        public float Width, Badge, Gap;
        public int Rows;
        public int[] PerRow;
        public bool Compressed;
        public float RowWidth;      // widest badge row
    }

    internal static class ClusterModel
    {
        // Logical units on the 1080-high HUD canvas. Heights inside the housing (HudFrameModel, strip), Border = the
        // housing above and below, Pad = its end cap and the glass's own margin.
        public const float CompassMinW = 780f, CompassH = 40f, Border = 7f, Pad = 38f, RowH = 50f, RowGapY = 6f, DividerH = 1f;
        public const float Badge = 42f, Gap = 8f, BadgeTight = 34f, GapTight = 4f;   // ring included (dot 36 + 6)
        public const float MaxW = 1080f, MaxShare = 0.58f;                           // width cap: min(1080, 58% of the safe area)

        public static ClusterParts Parts(bool compassOn, bool objectivesOn, bool rowApplies, bool alive)
        {
            return new ClusterParts { Compass = compassOn && alive, Row = objectivesOn && rowApplies };
        }

        public static float Cap(float safeWidth) => Math.Min(MaxW, MaxShare * safeWidth);

        // Compass-only width (Spec Ops): the cluster stays centered, so it shrinks to clear a top-left panel
        // (sideLimit = width that fits between that panel and its mirror; <= 0 means no panel). Never below
        // CompassFloorW, where the 150 degree tape still reads (0.81.0.91: 1280x800 overlapped the mission panel).
        public const float CompassFloorW = 420f;
        // Horizontal offset (cluster units) that keeps a compass of halfWidth clear of a panel whose right edge,
        // gap included, sits at panelRight from the screen center (negative = left of center). 0 = stays centered.
        // Only bites when the floor width still doesn't fit (large HUD scale on narrow screens).
        public static float CompassShift(float panelRight, float halfWidth) => Math.Max(0f, panelRight + halfWidth);

        public static float CompassOnlyWidth(float safeWidth, float sideLimit)
        {
            float w = Math.Min(CompassMinW, Cap(safeWidth));
            if (sideLimit > 0f) w = Math.Min(w, sideLimit);
            return Math.Max(CompassFloorW, w);
        }

        // sides = width of everything left and right of the badges together (scores, reserves, gaps).
        public static ClusterPlan Plan(int flags, float sides, bool compass, float safeWidth)
        {
            var p = new ClusterPlan { Badge = Badge, Gap = Gap, Rows = 1, PerRow = new[] { Math.Max(flags, 0) } };
            float cap = Cap(safeWidth);
            float min = compass ? CompassMinW : 0f;
            if (flags <= 0)
            {
                p.RowWidth = 0f;
                p.Width = Math.Min(cap, Math.Max(min, sides + 2f * Pad));
                if (!compass && sides <= 0f) p.Width = 0f;
                return p;
            }
            float need = BadgesW(flags, Badge, Gap) + sides + 2f * Pad;
            if (need <= cap) { p.RowWidth = BadgesW(flags, Badge, Gap); p.Width = Math.Max(min, need); return p; }
            // Tighter spacing and slightly smaller badges.
            p.Badge = BadgeTight; p.Gap = GapTight; p.Compressed = true;
            need = BadgesW(flags, BadgeTight, GapTight) + sides + 2f * Pad;
            if (need <= cap) { p.RowWidth = BadgesW(flags, BadgeTight, GapTight); p.Width = Math.Max(min, need); return p; }
            // Balanced ordered rows inside the same surface (never drop or merge objectives).
            float room = cap - sides - 2f * Pad;
            int fit = Math.Max(1, (int)Math.Floor((room + GapTight) / (BadgeTight + GapTight)));
            int rows = (flags + fit - 1) / fit;
            p.Rows = rows;
            p.PerRow = Balanced(flags, rows);
            p.RowWidth = BadgesW(p.PerRow[0], BadgeTight, GapTight);
            p.Width = Math.Max(min, Math.Min(cap, p.RowWidth + sides + 2f * Pad));
            return p;
        }

        public static float BadgesW(int n, float badge, float gap) => n <= 0 ? 0f : n * badge + (n - 1) * gap;

        // n split into rows as evenly as possible, earlier rows never shorter (24 in 2 -> 12 12, 25 in 2 -> 13 12).
        public static int[] Balanced(int n, int rows)
        {
            rows = Math.Max(1, rows);
            var r = new int[rows];
            for (int i = 0; i < rows; i++) r[i] = n / rows + (i < n % rows ? 1 : 0);
            return r;
        }

        // Height of the row section for a plan.
        public static float RowSectionH(ClusterPlan p) => p.Rows <= 1 ? RowH : p.Rows * (p.Badge + RowGapY) - RowGapY + (RowH - p.Badge);

        public static float Height(ClusterParts parts, ClusterPlan p)
        {
            if (!parts.Any) return 0f;
            float h = 2f * Border;
            if (parts.Compass) h += CompassH;
            if (parts.Row) h += RowSectionH(p) + (parts.Compass ? DividerH : 0f);
            return h;
        }
    }
}
