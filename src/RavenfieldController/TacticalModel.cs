// Pure rules for the tactical map (v0.58, wireframes Tactical 1-12). No Unity types: tests/TacticalTests.cs.
// Map coordinates are the minimap's normalized coordinates (0..1, y up), as MinimapCamera uses them.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum TacContext { List, Map, Wheel }
    internal enum TacTab { Objectives, Squad }
    internal enum TacTargetKind { Ground, EnemyFlag, OwnFlag, Vehicle, Objective }
    internal enum TacOrder { MoveHere, Capture, Defend, Board }
    internal enum MemberState { Following, Moving, Holding, InCombat, InVehicle, Down }
    internal enum OrderKind { None, Follow, Move, Capture, Defend, Board }

    internal struct V2
    {
        public float X, Y;
        public V2(float x, float y) { X = x; Y = y; }
        public static V2 operator +(V2 a, V2 b) => new V2(a.X + b.X, a.Y + b.Y);
        public static V2 operator -(V2 a, V2 b) => new V2(a.X - b.X, a.Y - b.Y);
        public static V2 operator *(V2 a, float k) => new V2(a.X * k, a.Y * k);
        public float Length => (float)Math.Sqrt(X * X + Y * Y);
        public override string ToString() => X.ToString("0.###") + "," + Y.ToString("0.###");
    }

    internal static class TacticalModel
    {
        // ---- interaction context (Nick 2026-12-08: the input you touch picks the context) ----
        public const float StickWake = 0.35f;        // stick deflection that counts as "touched" (drift stays below)

        // ls / rs = stick magnitudes, dpad = any D-pad press. The wheel context only ends when the wheel closes.
        public static TacContext NextContext(TacContext cur, float ls, bool dpad, float rs)
        {
            if (cur == TacContext.Wheel) return cur;
            if (rs >= StickWake && rs >= ls) return TacContext.Map;
            if (ls >= StickWake || dpad) return TacContext.List;
            return cur;
        }

        // ---- cursor ----
        // Moves the cursor (map units) with a radial deadzone and a squared response. speed = map widths per
        // second at full deflection and zoom 1; zoomed in, the cursor slows by the zoom so it covers the same pixels.
        public static V2 MoveCursor(V2 cursor, float sx, float sy, float dt, float speed, float deadzone, float zoom)
        {
            float m = (float)Math.Sqrt(sx * sx + sy * sy);
            if (m <= deadzone || m <= 0f) return cursor;
            float k = Math.Min(1f, (m - deadzone) / (1f - deadzone));
            float v = k * k * speed * dt / Math.Max(1f, zoom);
            var c = new V2(cursor.X + sx / m * v, cursor.Y + sy / m * v);
            return new V2(Clamp01(c.X), Clamp01(c.Y));
        }

        // Snapping with hysteresis: a new target within `radius` (screen pixels) takes the snap; the current one
        // is kept until the cursor is more than radius * Release away. Nearest wins; ties keep the earlier index.
        public const float Release = 1.6f;
        public static int Snap(V2 cursorPx, IList<V2> targetsPx, int current, float radius, bool enabled)
        {
            if (!enabled || targetsPx == null || targetsPx.Count == 0) return -1;
            if (current >= 0 && current < targetsPx.Count && (targetsPx[current] - cursorPx).Length <= radius * Release)
            {
                // Still held; only a clearly closer target (inside the snap radius) takes over.
                int better = Nearest(cursorPx, targetsPx, radius);
                if (better >= 0 && better != current && (targetsPx[better] - cursorPx).Length < (targetsPx[current] - cursorPx).Length * 0.5f) return better;
                return current;
            }
            return Nearest(cursorPx, targetsPx, radius);
        }

        static int Nearest(V2 p, IList<V2> ts, float radius)
        {
            int best = -1; float bd = radius;
            for (int i = 0; i < ts.Count; i++) { float d = (ts[i] - p).Length; if (d <= bd && (best < 0 || d < bd)) { bd = d; best = i; } }
            return best;
        }

        // ---- view (zoom + pan) ----
        // The map is a square of side `side` pixels at zoom 1, shown in a viewport w x h. Visible half extents
        // in map units: (w/2)/(side*z), (h/2)/(side*z). The centre is clamped so the map edge doesn't come into view
        // (or held at 0.5 when the whole axis fits).
        public static float ClampCentre(float c, float halfVisible)
        {
            if (halfVisible >= 0.5f) return 0.5f;
            return Math.Max(halfVisible, Math.Min(1f - halfVisible, c));
        }

        // Edge panning: when the cursor is within `margin` (map units) of the visible edge, the centre moves
        // toward it at up to `speed` map units per second (faster the closer to the edge).
        public static float EdgePan(float centre, float cursor, float halfVisible, float margin, float speed, float dt)
        {
            if (halfVisible >= 0.5f || margin <= 0f) return centre;
            float lo = centre - halfVisible + margin, hi = centre + halfVisible - margin;
            if (cursor < lo) centre -= Math.Min(1f, (lo - cursor) / margin) * speed * dt;
            else if (cursor > hi) centre += Math.Min(1f, (cursor - hi) / margin) * speed * dt;
            return ClampCentre(centre, halfVisible);
        }

        // Zoom around a point: keeps `anchor` at the same place on screen when the zoom changes from z0 to z1.
        public static float ZoomAround(float centre, float anchor, float z0, float z1) => anchor - (anchor - centre) * z0 / z1;

        // Pan only as far as needed to bring p into view with a margin (list context: no reset of zoom or position).
        public static float BringIntoView(float centre, float p, float halfVisible, float margin)
        {
            if (halfVisible >= 0.5f) return 0.5f;
            float inner = Math.Max(0f, halfVisible - margin);
            if (p < centre - inner) centre = p + inner;
            else if (p > centre + inner) centre = p - inner;
            return ClampCentre(centre, halfVisible);
        }

        // Keeps a wheel of radius r around (x, y) fully inside a w x h box (pixels, any origin at 0).
        public static V2 PlaceWheel(float x, float y, float r, float w, float h)
        {
            float px = w < 2 * r ? w / 2 : Math.Max(r, Math.Min(w - r, x));
            float py = h < 2 * r ? h / 2 : Math.Max(r, Math.Min(h - r, y));
            return new V2(px, py);
        }

        // ---- orders ----
        // The PDA is where orders are planned (Nick, 27 Dec), so the map is only for looking while there is one to use. The map
        // keeps its orders where a far place could not be ordered otherwise: no PDA in this mode, nobody to run it, you sit in
        // a vehicle, or you are out of the beacon's reach. A beacon that is not set up yet is no reason: setting it up is quick.
        public static bool PdaTakesOrders(bool offered, bool seated, bool operatorDown, bool outOfReach) { return offered && !seated && !operatorDown && !outOfReach; }

        public static string OrdersElsewhere(bool pad, string pdaKey, string wheelKey)
        {
            return "Orders: PDA (" + (pad ? "D-pad right" : pdaKey) + ") or squad wheel (hold " + (pad ? "LB" : wheelKey) + ")";
        }

        // Only what the game supports for this target (StrategyUi: Goto, Attack/Defend a point, Enter vehicle).
        public static List<TacOrder> OrdersFor(TacTargetKind k)
        {
            var l = new List<TacOrder>();
            switch (k)
            {
                case TacTargetKind.EnemyFlag: l.Add(TacOrder.Capture); break;
                case TacTargetKind.OwnFlag: l.Add(TacOrder.Defend); break;
                case TacTargetKind.Vehicle: l.Add(TacOrder.Board); break;
            }
            l.Add(TacOrder.MoveHere);
            return l;
        }

        public static string OrderLabel(TacOrder o, string name)
        {
            switch (o)
            {
                case TacOrder.Capture: return "Capture " + name;
                case TacOrder.Defend: return "Defend " + name;
                case TacOrder.Board: return "Board";
                default: return "Move here";
            }
        }

        // On the ring of the order wheel (icons, one word).
        public static string OrderWord(TacOrder o) => o == TacOrder.Capture ? "Capture" : o == TacOrder.Defend ? "Defend" : o == TacOrder.Board ? "Board" : "Go";

        public static string WheelTitle(TacTargetKind k, string name)
        {
            switch (k)
            {
                case TacTargetKind.EnemyFlag: case TacTargetKind.OwnFlag: return "Flag " + name;
                case TacTargetKind.Vehicle: case TacTargetKind.Objective: return name;
                default: return "Ground";
            }
        }

        // ---- squad ----
        // orderState: the game's IngameUI.PlayerOrderState (0 Follow, 1 Goto, 2 Hold).
        public static MemberState StateOf(bool dead, bool seated, bool hasTarget, int orderState)
        {
            if (dead) return MemberState.Down;
            if (seated) return MemberState.InVehicle;
            if (hasTarget) return MemberState.InCombat;
            return orderState == 0 ? MemberState.Following : orderState == 1 ? MemberState.Moving : MemberState.Holding;
        }

        public static string StateText(MemberState s)
        {
            switch (s)
            {
                case MemberState.Following: return "following";
                case MemberState.Moving: return "moving";
                case MemberState.Holding: return "holding";
                case MemberState.InCombat: return "in combat";
                case MemberState.InVehicle: return "in vehicle";
                default: return "down";
            }
        }

        // The squad order panel line. orderState as above: the game's own state wins for Follow and Hold.
        public static string OrderTitle(OrderKind k, string name, int orderState)
        {
            if (orderState == 0) return "Follow me";
            switch (k)
            {
                case OrderKind.Capture: return "Capture " + name;
                case OrderKind.Defend: return "Defend " + name;
                case OrderKind.Board: return string.IsNullOrEmpty(name) ? "Board vehicle" : "Board " + name;
                case OrderKind.Move: return orderState == 2 ? "Hold at destination" : "Move";
                default: return orderState == 2 ? "Holding" : "Move";
            }
        }

        // Draw the dashed order line only for an order with a destination that is still being carried out.
        public static bool ShowOrderLine(OrderKind k, int orderState) => orderState != 0 && k != OrderKind.None && k != OrderKind.Follow;

        public static string SquadCaption(int others) => others > 0 ? "YOUR SQUAD  ·  " + others : "YOUR SQUAD";

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
