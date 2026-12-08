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
        Eq(1, WheelModel.Select(1, 2, false), "disabled hovered keeps choice");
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
        Eq(16f, WheelModel.MarkerSize(MarkerKind.EnemySoldier), "soldier smaller");
        Eq(22f, WheelModel.MarkerSize(MarkerKind.Spot), "spot");
        Eq(MarkerTint.Danger, WheelModel.TintOf(MarkerKind.EnemySoldier), "enemy soldier danger");
        Eq(MarkerTint.Team, WheelModel.TintOf(MarkerKind.FriendlyVehicle), "friendly team color");
        Eq(MarkerTint.Primary, WheelModel.TintOf(MarkerKind.Spot), "spot primary");
        Eq(MarkerKind.EnemyVehicle, WheelModel.KindOf(true, false, true), "enemy vehicle");
        Eq(MarkerKind.FriendlyVehicle, WheelModel.KindOf(true, false, false), "friendly vehicle");
        Eq(MarkerKind.EnemySoldier, WheelModel.KindOf(false, true, true), "soldier");
        Eq(MarkerKind.Spot, WheelModel.KindOf(false, false, false), "spot kind");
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

        Console.WriteLine("Wheel: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
