// UX-05b (0.85.0): tap versus hold on one button, and the View button routing built on it. Pure (no Unity), tested in
// tests/TapHoldTests.cs. The gameplay side (Plugin.UpdateView) feeds it the button level, the frame time and a context
// string; it never executes both a tap and a hold for one press.
//
// One press goes Idle -> Pending -> (Tap on release before HoldTime | Hold once at HoldTime | Cancel on a context change,
// focus loss or disconnect). After Hold or Cancel the press is consumed: nothing more happens until the button is released.
// A button that is already down when the model starts watching (held over from a menu, a refocus, a screen change) is
// not a press: only a new down edge starts one.
namespace RavenfieldController
{
    internal enum TapHoldEvent { None, Tap, Hold, Cancel }

    // A stick that just picked something on a wheel (Nick 27 Dec 2026): it reads as centered until it really was there, or until
    // it is pushed clearly another way, so closing the wheel never turns the camera or walks off with the last push.
    internal sealed class StickLatch
    {
        public const float Centre = 0.15f, Push = 0.5f;
        float x, y;
        public bool Held { get; private set; }

        public void Hold(float nowX, float nowY) { x = nowX; y = nowY; Held = Length(x, y) >= Centre; }

        // Every frame with the stick as it is; true = read it as centered.
        public bool Step(float nowX, float nowY)
        {
            if (!Held) return false;
            float now = Length(nowX, nowY);
            if (now < Centre || now >= Push && nowX * x + nowY * y < 0f) Held = false;
            return Held;
        }

        static float Length(float a, float b) => (float)System.Math.Sqrt(a * a + b * b);
    }

    internal sealed class TapHoldModel
    {
        enum State { Idle, Pending, Consumed }

        public readonly float HoldTime;
        const float Epsilon = 0.0001f;   // float clock rounding (0.1 ms)
        State state = State.Idle;
        bool wasDown;
        float heldFor, downAt;
        string context;

        public TapHoldModel(float holdTime) { HoldTime = holdTime; }

        public bool Pending => state == State.Pending;
        public bool Consumed => state == State.Consumed;
        public float HeldFor => state == State.Pending ? heldFor : 0f;
        // 0..1 while a press is pending (for a transient hold indicator).
        public float Progress => state == State.Pending && HoldTime > 0f ? System.Math.Min(1f, heldFor / HoldTime) : 0f;
        public string Context => context;
        public float LastHeld { get; private set; }   // how long the last resolved press was held (trace)

        // down = the button's level this frame; now = a wall clock in seconds (Time.realtimeSinceStartup: 0.85.0.2 measures
        // the hold from the press time, because summed frame deltas ran about half of real time on the Proton laptop);
        // ctx = where the press is (see ViewRouting.Context).
        public TapHoldEvent Update(bool down, float now, string ctx)
        {
            bool edge = down && !wasDown;
            wasDown = down;
            switch (state)
            {
                case State.Idle:
                    if (!edge) return TapHoldEvent.None;
                    state = State.Pending; heldFor = 0f; downAt = now; context = ctx;
                    return TapHoldEvent.None;
                case State.Pending:
                    if (ctx != context) { state = down ? State.Consumed : State.Idle; return TapHoldEvent.Cancel; }
                    heldFor = now - downAt;
                    if (!down) { state = State.Idle; LastHeld = heldFor; return heldFor < HoldTime - Epsilon ? TapHoldEvent.Tap : TapHoldEvent.Hold; }
                    if (heldFor >= HoldTime - Epsilon) { state = State.Consumed; LastHeld = heldFor; return TapHoldEvent.Hold; }
                    return TapHoldEvent.None;
                default:   // Consumed: wait for the release
                    if (!down) state = State.Idle;
                    return TapHoldEvent.None;
            }
        }

        // Something else used this press (a screen closed on it, a menu opened, focus was lost): drop it without a tap or
        // hold. Returns Cancel if a press was pending. down = whether the button is still down (unknown: pass true).
        public TapHoldEvent Cancel(bool down)
        {
            bool was = state == State.Pending;
            state = down ? State.Consumed : State.Idle;
            if (down) wasDown = true;
            return was ? TapHoldEvent.Cancel : TapHoldEvent.None;
        }
    }

    // What the View button does in gameplay (UX-05 D1-D3, D6). Menus keep their own View meanings (deploy: presets,
    // pause: Settings, Kit screens: More) and never reach this.
    internal enum ViewAction { None, StartTapHold, OpenTactical, ToggleNativeMap, CloseFullMap, OpenDeploy, LegacyHoldMap, Ignore }

    internal struct ViewFacts
    {
        public bool Dead;           // dead or not spawned in a match: the death card
        public bool Seated;
        public bool Tactical;       // [Controls] TacticalMap on
        public bool LegacyHoldMap;  // TacticalMap off and [Controls] MapButton = Hold: the map shows while View is held
        public bool FullMapOpen;    // the game's big map opened from the squad wheel (or toggled with View)
        public bool WheelOpen;
    }

    internal static class ViewRouting
    {
        // D6 (Nick 13 Dec): 0.40 s to start with. Wheels keep their 0.22 s (D10).
        public const float HoldSeconds = 0.40f;
        // The transient hold indicator appears only after this much of a pending press (a tap never shows it).
        public const float IndicatorAfter = 0.12f;

        public static string Context(ViewFacts f) => f.Dead ? "dead" : f.Seated ? "seated" : "foot";

        // On the down edge.
        public static ViewAction OnPress(ViewFacts f)
        {
            if (f.WheelOpen) return ViewAction.Ignore;
            if (f.Dead) return ViewAction.OpenDeploy;          // death card: at once, no hold
            if (f.FullMapOpen) return ViewAction.CloseFullMap;  // closes on press; the press is consumed
            if (f.LegacyHoldMap) return ViewAction.LegacyHoldMap;
            return ViewAction.StartTapHold;
        }

        public static ViewAction OnTap(ViewFacts f) => f.Tactical ? ViewAction.OpenTactical : ViewAction.ToggleNativeMap;
        public static ViewAction OnHold(ViewFacts f) => ViewAction.OpenDeploy;

        // D2: on foot D-pad up is fire mode on press. Only the legacy hold-map mode keeps hold D-pad up for the deploy
        // screen, because there View hold already means "show the map" (D3, explicit reconciliation).
        public static bool DUpHoldDeploys(bool legacyHoldMap) => legacyHoldMap;

        // Pad side of the deploy / loadout prompt (death card, the game's own "Change Loadout" prompt).
        public static string DeployPad(bool legacyHoldMap, bool dead) => legacyHoldMap ? (dead ? "View" : "hold:DUp") : dead ? "View" : "hold:View";

        // Controller layout row for View, on foot and in vehicles.
        public static string LayoutLabel(bool tactical, bool legacyHoldMap)
        {
            if (tactical) return "Tactical map (hold: deploy)";
            return legacyHoldMap ? "Map (while held)" : "Map (hold: deploy)";
        }

        public static string DUpOnFootLabel(bool legacyHoldMap) => legacyHoldMap ? "Fire mode (hold: deploy)" : "Fire mode (Spec Ops, hold: switch soldier)";
    }
}
