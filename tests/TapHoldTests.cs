// Tap versus hold and View routing (TapHoldModel.cs, UX-05b).
using System;
using RavenfieldController;

static class TapHoldTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    // The model takes a wall clock; tests step it by dt.
    static float clock;
    static TapHoldEvent U(TapHoldModel m, bool down, float dt, string ctx) { clock += dt; return m.Update(down, clock, ctx); }

    // Press for `frames` frames of `dt` and release; returns the events joined, e.g. "Tap" or "Hold".
    static string Press(TapHoldModel m, int frames, float dt, string ctx = "foot")
    {
        string s = "";
        var e = U(m, true, dt, ctx); if (e != TapHoldEvent.None) s += e + ",";
        for (int i = 0; i < frames; i++) { e = U(m, true, dt, ctx); if (e != TapHoldEvent.None) s += e + ","; }
        e = U(m, false, dt, ctx); if (e != TapHoldEvent.None) s += e + ",";
        return s.TrimEnd(',');
    }

    public static int Run()
    {
        var m = new TapHoldModel(0.4f);
        Eq("Tap", Press(m, 3, 0.05f), "short press = tap on release");
        Eq("Tap", Press(m, 0, 0.016f), "one-frame press = tap");
        Eq("Tap", Press(m, 6, 0.05f), "released at 0.35 s = tap");
        Eq("Hold", Press(m, 7, 0.05f), "released at 0.40 s = hold (one frame late, still one hold)");
        Eq("Hold", Press(m, 8, 0.05f), "exactly 0.40 s = hold");
        Eq("Hold", Press(m, 40, 0.05f), "long press = one hold, no tap on release");
        Eq("Tap|Tap", Press(m, 2, 0.05f) + "|" + Press(m, 2, 0.05f), "repeated presses = one tap each");

        // Hold fires at the threshold while still down, then nothing until release.
        m = new TapHoldModel(0.4f);
        U(m, true, 0.1f, "foot");
        Eq(TapHoldEvent.None, U(m, true, 0.2f, "foot"), "0.2 s: pending");
        Eq(true, m.Pending, "pending flag");
        Eq(0.5, Math.Round(m.Progress, 3), "progress halfway");
        Eq(TapHoldEvent.Hold, U(m, true, 0.2f, "foot"), "0.4 s: hold while down");
        Eq(true, m.Consumed, "consumed after hold");
        Eq(TapHoldEvent.None, U(m, true, 0.5f, "foot"), "still down: nothing");
        Eq(TapHoldEvent.None, U(m, false, 0.1f, "foot"), "release after hold: nothing");
        Eq(false, m.Consumed, "idle after release");

        // Context change cancels and consumes until release.
        m = new TapHoldModel(0.4f);
        U(m, true, 0.016f, "foot");
        U(m, true, 0.1f, "foot");
        Eq(TapHoldEvent.Cancel, U(m, true, 0.1f, "seated"), "got in a vehicle mid-press: cancel");
        Eq(TapHoldEvent.None, U(m, true, 1f, "seated"), "no hold after cancel");
        Eq(TapHoldEvent.None, U(m, false, 0.1f, "seated"), "no tap on release after cancel");
        Eq("Tap", Press(m, 1, 0.05f, "seated"), "next press works");
        U(m, true, 0.016f, "foot");
        Eq(TapHoldEvent.Cancel, U(m, false, 0.016f, "dead"), "died and released in the same frame: cancel, no tap");

        // External cancel (menu opened, focus lost, disconnect).
        m = new TapHoldModel(0.4f);
        U(m, true, 0.016f, "foot");
        Eq(TapHoldEvent.Cancel, m.Cancel(true), "cancel a pending press");
        Eq(TapHoldEvent.None, U(m, true, 1f, "foot"), "held after cancel: no hold");
        Eq(TapHoldEvent.None, U(m, false, 0.1f, "foot"), "released after cancel: no tap");
        Eq(TapHoldEvent.None, m.Cancel(false), "cancel when idle: nothing");

        // A button already down when the model starts watching is not a press.
        m = new TapHoldModel(0.4f);
        m.Cancel(true);
        Eq(TapHoldEvent.None, U(m, true, 1f, "foot"), "held over from a menu: no hold");
        Eq(TapHoldEvent.None, U(m, false, 0.1f, "foot"), "held over from a menu: no tap");
        m = new TapHoldModel(0.4f);
        m.Cancel(false);
        Eq(TapHoldEvent.None, U(m, false, 0.1f, "foot"), "idle up");

        // View routing.
        var f = new ViewFacts { Tactical = true };
        Eq(ViewAction.StartTapHold, ViewRouting.OnPress(f), "alive: tap/hold");
        Eq(ViewAction.OpenTactical, ViewRouting.OnTap(f), "tap = tactical");
        Eq(ViewAction.OpenDeploy, ViewRouting.OnHold(f), "hold = deploy");
        f.Seated = true;
        Eq(ViewAction.StartTapHold, ViewRouting.OnPress(f), "seated: tap/hold");
        Eq("seated", ViewRouting.Context(f), "seated context");
        f.FullMapOpen = true;
        Eq(ViewAction.CloseFullMap, ViewRouting.OnPress(f), "full map: close on press");
        f.WheelOpen = true;
        Eq(ViewAction.Ignore, ViewRouting.OnPress(f), "wheel open: ignored");
        f = new ViewFacts { Dead = true, Tactical = true, FullMapOpen = true };
        Eq(ViewAction.OpenDeploy, ViewRouting.OnPress(f), "dead: deploy at once");
        Eq("dead", ViewRouting.Context(f), "dead context");
        f = new ViewFacts { Tactical = false };
        Eq(ViewAction.ToggleNativeMap, ViewRouting.OnTap(f), "tactical off: tap = game map");
        Eq(ViewAction.OpenDeploy, ViewRouting.OnHold(f), "tactical off: hold = deploy");
        f.LegacyHoldMap = true;
        Eq(ViewAction.LegacyHoldMap, ViewRouting.OnPress(f), "legacy hold map: shown while held");
        Eq(true, ViewRouting.DUpHoldDeploys(true), "legacy: D-pad up hold deploys");
        Eq(false, ViewRouting.DUpHoldDeploys(false), "D2: D-pad up hold removed");
        Eq("hold:View", ViewRouting.DeployPad(false, false), "deploy prompt alive");
        Eq("View", ViewRouting.DeployPad(false, true), "deploy prompt dead");
        Eq("hold:DUp", ViewRouting.DeployPad(true, false), "legacy deploy prompt alive");
        Eq("View", ViewRouting.DeployPad(true, true), "legacy deploy prompt dead");
        Eq("Tactical map (hold: deploy)", ViewRouting.LayoutLabel(true, false), "layout label");
        Eq("Map (hold: deploy)", ViewRouting.LayoutLabel(false, false), "layout label, tactical off");
        Eq("Map (while held)", ViewRouting.LayoutLabel(false, true), "layout label, legacy");
        Eq("Fire mode (Spec Ops, hold: switch soldier)", ViewRouting.DUpOnFootLabel(false), "D-pad up label");

        // The picking stick after a wheel closes.
        var st = new StickLatch();
        Eq(false, st.Step(1f, 0f), "stick: free by default");
        st.Hold(0f, 0f); Eq(false, st.Held, "stick: centered already, nothing to hold");
        st.Hold(0.9f, 0f); Eq(true, st.Step(0.9f, 0f), "stick: ignored while still pushed");
        Eq(true, st.Step(0.4f, 0.2f), "stick: and on its way back"); Eq(false, st.Step(0.05f, 0f), "stick: centered"); Eq(false, st.Step(0.9f, 0f), "stick: works again");
        st.Hold(0.9f, 0f); Eq(false, st.Step(-0.8f, 0.1f), "stick: pushed the other way is a new push");

        Console.WriteLine("TapHold: " + run + " run, " + failed + " failed");
        return failed;
    }
}
