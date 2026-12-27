// Tactical map rules (TacticalModel.cs).
using System;
using System.Collections.Generic;
using RavenfieldController;

static class TacticalTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void Near(float want, float got, string what) => Eq(true, Math.Abs(want - got) < 0.001f, what + " (" + got + ")");

    public static int Run()
    {
        // Context: the input you touch picks it; drift below the wake threshold changes nothing.
        Eq(TacContext.Map, TacticalModel.NextContext(TacContext.List, 0f, false, 0.6f), "RS -> map");
        Eq(TacContext.List, TacticalModel.NextContext(TacContext.Map, 0.6f, false, 0f), "LS -> list");
        Eq(TacContext.List, TacticalModel.NextContext(TacContext.Map, 0f, true, 0f), "D-pad -> list");
        Eq(TacContext.Map, TacticalModel.NextContext(TacContext.Map, 0.2f, false, 0.1f), "drift keeps map");
        Eq(TacContext.List, TacticalModel.NextContext(TacContext.List, 0.1f, false, 0.3f), "RS drift keeps list");
        Eq(TacContext.Wheel, TacticalModel.NextContext(TacContext.Wheel, 1f, true, 1f), "wheel holds until closed");

        // Cursor: deadzone, clamp, slower when zoomed.
        var c = new V2(0.5f, 0.5f);
        Eq(c.ToString(), TacticalModel.MoveCursor(c, 0.1f, 0f, 1f, 0.6f, 0.18f, 1f).ToString(), "inside deadzone no move");
        Near(0.56f, TacticalModel.MoveCursor(c, 1f, 0f, 0.1f, 0.6f, 0.18f, 1f).X, "full right moves speed*dt");
        Near(1f, TacticalModel.MoveCursor(new V2(0.95f, 0.5f), 1f, 0f, 1f, 0.6f, 0.18f, 1f).X, "clamped to map edge");
        float z1 = TacticalModel.MoveCursor(c, 1f, 0f, 0.1f, 0.6f, 0.18f, 1f).X - 0.5f;
        float z2 = TacticalModel.MoveCursor(c, 1f, 0f, 0.1f, 0.6f, 0.18f, 2f).X - 0.5f;
        Near(z1 / 2f, z2, "zoom 2 halves cursor speed");

        // Snapping with hysteresis.
        var ts = new List<V2> { new V2(100, 100), new V2(200, 100) };
        Eq(-1, TacticalModel.Snap(new V2(150, 100), ts, -1, 40, true), "between targets no snap");
        Eq(0, TacticalModel.Snap(new V2(130, 100), ts, -1, 40, true), "inside radius snaps");
        Eq(0, TacticalModel.Snap(new V2(160, 100), ts, 0, 40, true), "held beyond radius (hysteresis)");
        Eq(-1, TacticalModel.Snap(new V2(170, 140), ts, 0, 40, true), "released past radius*1.6");
        Eq(1, TacticalModel.Snap(new V2(190, 100), ts, 0, 40, true), "clearly closer target takes over");
        Eq(-1, TacticalModel.Snap(new V2(100, 100), ts, -1, 40, false), "snapping off");
        Eq(-1, TacticalModel.Snap(new V2(100, 100), new List<V2>(), -1, 40, true), "no targets");

        // View.
        Near(0.5f, TacticalModel.ClampCentre(0.1f, 0.6f), "whole map fits = centred");
        Near(0.25f, TacticalModel.ClampCentre(0.1f, 0.25f), "centre clamped to edge");
        Near(0.5f, TacticalModel.EdgePan(0.5f, 0.5f, 0.25f, 0.05f, 1f, 0.1f), "no pan away from edge");
        Eq(true, TacticalModel.EdgePan(0.5f, 0.75f, 0.25f, 0.05f, 1f, 0.1f) > 0.5f, "pans toward right edge");
        Near(0.75f, TacticalModel.EdgePan(0.75f, 1f, 0.25f, 0.05f, 1f, 0.1f), "pan stops at map edge");
        Near(0.6f, TacticalModel.ZoomAround(0.5f, 0.7f, 1f, 2f), "zoom keeps cursor in place");
        Near(0.4f, TacticalModel.BringIntoView(0.4f, 0.45f, 0.25f, 0.05f), "already visible no pan");
        Near(0.6f, TacticalModel.BringIntoView(0.4f, 0.8f, 0.25f, 0.05f), "pans just enough");
        var w = TacticalModel.PlaceWheel(10, 590, 100, 800, 600);
        Eq("100,500", w.ToString(), "wheel kept inside viewport");
        Eq("400,300", TacticalModel.PlaceWheel(10, 10, 400, 800, 600).ToString(), "oversized wheel centred");

        // Orders: only what the game supports, Move here always last.
        // Who takes orders: the PDA where there is one, else the map.
        Eq(true, TacticalModel.PdaTakesOrders(true, false, false, false), "PDA: the map is for looking");
        Eq(false, TacticalModel.PdaTakesOrders(false, false, false, false), "Battle"); Eq(false, TacticalModel.PdaTakesOrders(true, true, false, false), "in a vehicle");
        Eq(false, TacticalModel.PdaTakesOrders(true, false, true, false), "radio operator down"); Eq(false, TacticalModel.PdaTakesOrders(true, false, false, true), "far from the beacon");
        Eq("Orders: PDA (D-pad right) or squad wheel (hold LB)", TacticalModel.OrdersElsewhere(true, "P", "J"), "pad"); Eq("Orders: PDA (P) or squad wheel (hold J)", TacticalModel.OrdersElsewhere(false, "P", "J"), "keys");
        Eq("Capture,MoveHere", string.Join(",", TacticalModel.OrdersFor(TacTargetKind.EnemyFlag)), "enemy flag");
        Eq("Defend,MoveHere", string.Join(",", TacticalModel.OrdersFor(TacTargetKind.OwnFlag)), "own flag");
        Eq("Board,MoveHere", string.Join(",", TacticalModel.OrdersFor(TacTargetKind.Vehicle)), "vehicle");
        Eq("MoveHere", string.Join(",", TacticalModel.OrdersFor(TacTargetKind.Objective)), "objective");
        Eq("MoveHere", string.Join(",", TacticalModel.OrdersFor(TacTargetKind.Ground)), "ground");
        Eq("Capture C", TacticalModel.OrderLabel(TacOrder.Capture, "C"), "capture label");
        Eq("Flag C", TacticalModel.WheelTitle(TacTargetKind.EnemyFlag, "C"), "flag wheel title");
        Eq("Ground", TacticalModel.WheelTitle(TacTargetKind.Ground, "x"), "ground wheel title");

        // Squad.
        Eq(MemberState.Down, TacticalModel.StateOf(true, true, true, 0), "dead wins");
        Eq(MemberState.InVehicle, TacticalModel.StateOf(false, true, true, 0), "seated");
        Eq(MemberState.InCombat, TacticalModel.StateOf(false, false, true, 1), "has target");
        Eq(MemberState.Moving, TacticalModel.StateOf(false, false, false, 1), "goto = moving");
        Eq(MemberState.Holding, TacticalModel.StateOf(false, false, false, 2), "hold");
        Eq("Follow me", TacticalModel.OrderTitle(OrderKind.Capture, "C", 0), "game follow state wins");
        Eq("Capture C", TacticalModel.OrderTitle(OrderKind.Capture, "C", 1), "capture order");
        Eq("Board vehicle", TacticalModel.OrderTitle(OrderKind.Board, "", 1), "board unnamed");
        Eq(false, TacticalModel.ShowOrderLine(OrderKind.Move, 0), "no line when following");
        Eq(true, TacticalModel.ShowOrderLine(OrderKind.Move, 1), "line while moving");
        Eq("YOUR SQUAD", TacticalModel.SquadCaption(0), "empty squad caption");

        Console.WriteLine("Tactical: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
