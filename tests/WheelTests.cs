// Wheel and marker rules (WheelModel.cs).
using System;
using RavenfieldController;

static class WheelTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        Eq(-1, WheelModel.IndexAt(0.1f, 0.2f, 6), "centre = no choice");
        Eq(0, WheelModel.IndexAt(0f, 1f, 6), "up = first");
        Eq(1, WheelModel.IndexAt(0.87f, 0.5f, 6), "60 degrees = second of six");
        Eq(3, WheelModel.IndexAt(0f, -1f, 6), "down = fourth of six");
        Eq(0, WheelModel.IndexAt(-0.1f, 1f, 6), "just left of up wraps to first");
        Eq(3, WheelModel.IndexAt(-1f, 0f, 4), "left = fourth of four");
        Eq(-1, WheelModel.IndexAt(1f, 0f, 0), "empty wheel");
        Eq(true, WheelModel.PickWithLeftStick("Y"), "Y wheel = left stick");
        Eq(false, WheelModel.PickWithLeftStick("LB"), "LB wheel = right stick");
        Eq(false, WheelModel.PickWithLeftStick("DUp"), "seat wheel = right stick");
        Eq(2, WheelModel.Select(1, 2, true), "enabled hovered");
        Eq(-1, WheelModel.Select(1, 2, false), "UX-05c: disabled hovered invalidates the choice");

        // Sub-wheels (Nick, 26 Dec).
        var nav = new WheelNav(); nav.Reset();
        Eq(true, nav.Arm(1f, false, 0.5f), "a fresh wheel picks at once");
        Eq(WheelRelease.Run, nav.Release(true, false), "release on an item runs it");
        Eq(WheelRelease.Cancel, nav.Release(false, false), "release at the centre cancels");
        Eq(false, nav.Wait(3, 0.2f), "not yet"); Eq(false, nav.Wait(4, 0.2f), "another item starts over");
        Eq(false, nav.Wait(-1, 1f), "an item without a sub-wheel never opens"); Eq(false, nav.Wait(3, 0.2f), "starts over after it");
        Eq(true, nav.Wait(3, 0.2f), "pointing long enough opens it");
        nav.Enter();
        Eq(1, nav.Depth, "one down"); Eq(false, nav.Arm(1f, false, 0.5f), "the stick is still out there: no pick");
        Eq(WheelRelease.Stay, nav.Release(false, false), "let go before the stick came back: stays open"); Eq(true, nav.Latched, "without the button");
        Eq(true, nav.Arm(0.1f, false, 0.5f), "centre"); Eq(true, nav.Arm(1f, false, 0.5f), "and out again picks");
        Eq(WheelRelease.Run, nav.Release(true, false), "second press chooses"); Eq(WheelRelease.Cancel, nav.Release(false, false), "second press at the centre cancels");
        Eq(false, nav.Forgotten(0f, 0.5f, 5f), "left alone a while"); Eq(false, nav.Forgotten(1f, 0.5f, 5f), "used: starts over");
        Eq(false, nav.Forgotten(0f, 0.5f, 5f), "again"); Eq(true, nav.Forgotten(0f, 0.5f, 5f), "forgotten: closes");
        Eq(true, nav.Back(), "back up"); Eq(false, nav.Back(), "already at the top");
        nav.Reset(); Eq(WheelRelease.Enter, nav.Release(true, true), "a quick flick at a sub-wheel opens it"); Eq(true, nav.Latched, "and leaves it open");
        nav.Reset(); Eq(false, nav.Latched, "a new wheel starts held"); Eq(false, nav.Forgotten(0f, 0.5f, 60f), "a held wheel never closes by itself");
        Eq(false, nav.Arm(1f, true, 0.5f), "left stick wheel waits for the centre");
        Eq("Capture|Go", WheelModel.GoWord(SquadAim.EnemyFlag) + "|" + WheelModel.GoWord(SquadAim.Nothing), "one word orders");

        // UX-05c hysteresis: six items, 60 degree steps, edges at 30 degrees.
        Func<double, float> sx = d => (float)Math.Sin(d * Math.PI / 180.0), sy = d => (float)Math.Cos(d * Math.PI / 180.0);
        Eq(1, WheelModel.IndexAt(sx(32), sy(32), 6, 0.5f, -1), "no previous: plain index past the edge");
        Eq(0, WheelModel.IndexAt(sx(32), sy(32), 6, 0.5f, 0), "2 degrees past the edge: previous holds");
        Eq(0, WheelModel.IndexAt(sx(37), sy(37), 6, 0.5f, 0), "7 degrees past: still held");
        Eq(1, WheelModel.IndexAt(sx(39), sy(39), 6, 0.5f, 0), "9 degrees past: neighbour");
        Eq(5, WheelModel.IndexAt(sx(-39), sy(-39), 6, 0.5f, 0), "wraps the other way");
        Eq(0, WheelModel.IndexAt(sx(-35), sy(-35), 6, 0.5f, 0), "wrap side held");
        Eq(-1, WheelModel.IndexAt(0.1f, 0.1f, 6, 0.5f, 0), "centre clears even with a previous item");
        Eq(3, WheelModel.IndexAt(0f, -1f, 6, 0.5f, 0), "a flick across lands on the new item");
        Eq(-1, WheelModel.IndexAt(0f, 0.6f, 6, 0.7f, -1), "bigger dead zone");
        Eq(0.3f, WheelModel.ClampDeadzone(0.1f), "dead zone lower bound");
        Eq(0.8f, WheelModel.ClampDeadzone(2f), "dead zone upper bound");
        Eq(0.5f, WheelModel.ClampDeadzone(float.NaN), "dead zone NaN");

        // Seat roles.
        var R = new[] { WheelModel.SeatRole.Passenger, WheelModel.SeatRole.Driver, WheelModel.SeatRole.Gunner, WheelModel.SeatRole.Passenger, WheelModel.SeatRole.Gunner, WheelModel.SeatRole.Passenger };
        Eq("1,2,4,0,3,5", string.Join(",", WheelModel.SeatOrder(R)), "driver first, then gunners, then passengers");
        Eq("Passenger 1|Driver|Gunner 1|Passenger 2|Gunner 2|Passenger 3", string.Join("|", WheelModel.SeatLabels(R, false)), "role labels numbered when repeated");
        Eq("Pilot|Gunner", string.Join("|", WheelModel.SeatLabels(new[] { WheelModel.SeatRole.Driver, WheelModel.SeatRole.Gunner }, true)), "aircraft: pilot, single gunner unnumbered");
        Eq("Passenger", string.Join("|", WheelModel.SeatLabels(new[] { WheelModel.SeatRole.Passenger }, false)), "single passenger");
        Eq("steering-wheel", WheelModel.SeatIcon(WheelModel.SeatRole.Driver, false), "driver icon");
        Eq("plane", WheelModel.SeatIcon(WheelModel.SeatRole.Driver, true), "pilot icon");
        Eq("SPEC HK417", WheelModel.WheelLabel("SPEC_HK417"), "underscores to spaces");
        Eq("A very long weapo\u2026", WheelModel.WheelLabel("A very long weapon name here"), "bounded label");
        Eq(-1, WheelModel.Select(1, -1, true), "centre clears");

        Eq("Capture B", WheelModel.GoLabel(SquadAim.EnemyFlag, "B"), "capture label");
        Eq("Defend A", WheelModel.GoLabel(SquadAim.OwnFlag, "A"), "defend label");
        Eq("Board UAZ", WheelModel.GoLabel(SquadAim.Vehicle, "UAZ"), "board label");
        Eq("Go here", WheelModel.GoLabel(SquadAim.Ground, "x"), "go label");
        Eq("Go here", WheelModel.GoLabel(SquadAim.Nothing, ""), "nothing label");
        Eq(false, WheelModel.GoEnabled(SquadAim.Nothing, true), "nothing aimed = disabled");
        Eq(false, WheelModel.GoEnabled(SquadAim.Ground, false), "no squad = disabled");
        Eq(true, WheelModel.GoEnabled(SquadAim.EnemyFlag, true), "flag with squad");
        Eq("Send the squad to capture B", WheelModel.GoDetail(SquadAim.EnemyFlag, "B"), "capture detail");
        Eq(true, WheelModel.OnFlag(3f, 4f, 5f), "on the capture edge");
        Eq(false, WheelModel.OnFlag(20f, 20f, 25f), "outside capture range");
        Eq("C", WheelModel.FlagName("C", "Bunker"), "letter preferred");
        Eq("Bunker", WheelModel.FlagName(null, "Bunker"), "short name fallback");
        Eq("Squad  ·  3", WheelModel.SquadTitle(3), "squad title");
        Eq("Squad", WheelModel.SquadTitle(0), "alone");
        Eq("30 / 120", WheelModel.AmmoLine(30, 120), "ammo");
        Eq("1", WheelModel.AmmoLine(1, -1), "no spare");
        Eq("", WheelModel.AmmoLine(-1, 5), "no ammo count");

        Eq(28f, WheelModel.MarkerSize(MarkerKind.EnemyVehicle), "vehicle larger");
        Eq(18f, WheelModel.MarkerSize(MarkerKind.EnemySoldier), "soldier smaller");
        Eq(22f, WheelModel.MarkerSize(MarkerKind.Spot), "spot");
        Eq(MarkerTint.Danger, WheelModel.TintOf(MarkerKind.EnemySoldier), "enemy soldier danger");
        Eq(MarkerTint.Team, WheelModel.TintOf(MarkerKind.FriendlyVehicle), "friendly team color");
        Eq(MarkerTint.Primary, WheelModel.TintOf(MarkerKind.Spot), "spot primary");
        Eq(MarkerKind.EnemyVehicle, WheelModel.KindOf(true, false, true), "enemy vehicle");
        Eq(MarkerKind.FriendlyVehicle, WheelModel.KindOf(true, false, false), "friendly vehicle");
        Eq(MarkerKind.EnemySoldier, WheelModel.KindOf(false, true, true), "soldier");
        Eq(MarkerKind.Spot, WheelModel.KindOf(false, false, false), "spot kind");
        Eq(EnemyAlert.Unaware, WheelModel.AlertOf(false, false, false, 99f), "calm guard");
        Eq(EnemyAlert.Wary, WheelModel.AlertOf(false, true, false, 99f), "noticing something");
        Eq(EnemyAlert.Wary, WheelModel.AlertOf(true, false, false, 99f), "on alert, no target");
        Eq(EnemyAlert.Fighting, WheelModel.AlertOf(true, false, true, 0f), "has a target");
        Eq(EnemyAlert.Fighting, WheelModel.AlertOf(true, false, false, 1f), "red holds between targets");
        Eq(EnemyAlert.Wary, WheelModel.AlertOf(true, false, false, 2f), "then amber");
        Eq(EnemyAlert.Unaware, WheelModel.AlertOf(false, false, false, 1f), "stood down: white at once");
        Eq("T-92  ·  1.2 km", WheelModel.MarkerLabel("T-92", 1234f, true), "vehicle label");
        Eq("320 m", WheelModel.MarkerLabel(null, 320.4f, true), "distance only");
        Eq("1", WheelModel.MarkerLabel("1", 320f, false), "name only");
        Eq(1f, WheelModel.LifeAlpha(0f, 999f), "forever");
        Eq(0.5f, WheelModel.LifeAlpha(10f, 8.5f), "fading");
        Eq(0f, WheelModel.LifeAlpha(10f, 11f), "gone");

        Eq(false, WheelModel.ShowTracked(MissionMarkers.Off), "off");
        Eq(true, WheelModel.ShowTracked(MissionMarkers.Tracked), "tracked shows tracked");
        Eq(false, WheelModel.ShowUntracked(MissionMarkers.Tracked), "tracked hides others");
        Eq(true, WheelModel.ShowUntracked(MissionMarkers.All), "all");
        Eq(true, WheelModel.UntrackedLabel(5f), "near crosshair labelled");
        Eq(false, WheelModel.UntrackedLabel(20f), "far from crosshair unlabelled");
        Eq(MissionMarkers.Off, ObjectiveModel.MarkerOf(MissionPreset.Immersive), "immersive no markers");
        Eq(MissionMarkers.All, ObjectiveModel.MarkerOf(MissionPreset.Standard), "standard all markers");

        // UX-05c 0.85.1.1: label width per slot (thin ring: side slots narrow, top wide)
        float top = WheelModel.LabelWidth(260f, 156f, 7, 0, 24f, 6f, 1.2f);
        float side = WheelModel.LabelWidth(260f, 156f, 4, 1, 24f, 6f, 1.2f);
        Eq(true, side > 80f && side < 104f, "side slot ~ band width (" + side + ")");
        Eq(true, top > side, "top slot wider than side");
        Eq(0f, WheelModel.LabelWidth(100f, 99f, 6, 0, 24f, 6f, 1.2f), "too thin: nothing fits");
        float l2 = WheelModel.LabelWidth(260f, 156f, 7, 2, 24f, 6f, 1.2f), r2 = WheelModel.LabelWidth(260f, 156f, 7, 5, 24f, 6f, 1.2f);
        Eq(true, Math.Abs(l2 - r2) < 1f, "mirror slots same width");
        var sp = WheelModel.SplitLabel("Squad leader kit");
        Eq("Squad", sp[0], "split line 1"); Eq("leader kit", sp[1], "split line 2");
        sp = WheelModel.SplitLabel("Tactical map");
        Eq("Tactical", sp[0], "split 2 words"); Eq("map", sp[1], "split 2 words b");
        Eq(true, WheelModel.SplitLabel("Passenger") == null, "one word: no split");

        Eq(0f, WheelModel.KeyAlpha(0f, 0f, 0f), "black keyed out");
        Eq(1f, WheelModel.KeyAlpha(0.5f, 0.5f, 0.5f), "grey gun opaque");
        Eq(true, WheelModel.KeyAlpha(0.07f, 0.02f, 0.02f) > 0f && WheelModel.KeyAlpha(0.07f, 0.02f, 0.02f) < 1f, "soft edge");

        Console.WriteLine("Wheel: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
