// Tests for co-op map markers and vehicle icons (MapMarkerModel.cs). Run: ./tests/run.sh
using System;
using RavenfieldController;

static class MapMarkerTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL MapMarker " + what + ": want " + want + ", got " + got); }
    }
    static void Near(float want, float got, string what) { Eq(true, Math.Abs(want - got) < 0.01f, what + " (" + got + ")"); }

    public static int Run()
    {
        Near(0f, MapMarkerModel.Rotation(0f, 0f), "north on north-up map: up");
        Near(-90f, MapMarkerModel.Rotation(90f, 0f), "east: points right (clockwise = negative z)");
        Near(90f, MapMarkerModel.Rotation(-90f, 0f), "west: points left");
        Near(0f, MapMarkerModel.Rotation(45f, 45f), "facing the map's up: up");
        Near(180f, MapMarkerModel.Rotation(180f, 0f), "south: down");
        Near(-90f, MapMarkerModel.Rotation(10f, 280f), "wraps around 360");
        Near(0f, MapMarkerModel.Yaw(0f, 1f), "yaw +z = 0");
        Near(90f, MapMarkerModel.Yaw(1f, 0f), "yaw +x = 90");

        Eq(MapVehicle.Tank, MapMarkerModel.Kind("MyModTank", "Tank", "Car", "Vehicle"), "modded tank via base");
        Eq(MapVehicle.Car, MapMarkerModel.Kind("ArcadeCar", "Vehicle"), "arcade car");
        Eq(MapVehicle.Helicopter, MapMarkerModel.Kind("Helicopter", "Vehicle"), "heli");
        Eq(MapVehicle.Plane, MapMarkerModel.Kind("Airplane", "Vehicle"), "airplane");
        Eq(MapVehicle.Plane, MapMarkerModel.Kind("Plane", "Vehicle"), "plane");
        Eq(MapVehicle.Boat, MapMarkerModel.Kind("Boat", "Vehicle"), "boat");
        Eq(MapVehicle.Other, MapMarkerModel.Kind("AnimationDrivenVehicle", "Vehicle"), "other");
        Eq(MapVehicle.Apc, MapMarkerModel.KindOfSpawn("Apc").Value, "spawn APC");
        Eq(MapVehicle.TransportHeli, MapMarkerModel.KindOfSpawn("TransportHelicopter").Value, "spawn transport heli");
        Eq(MapVehicle.Bomber, MapMarkerModel.KindOfSpawn("BomberPlane").Value, "spawn bomber");
        Eq(MapVehicle.AttackBoat, MapMarkerModel.KindOfSpawn("AttackBoat").Value, "spawn attack boat");
        Eq(MapVehicle.Car, MapMarkerModel.KindOfSpawn("Quad").Value, "spawn quad = light vehicle");
        Eq(false, MapMarkerModel.KindOfSpawn("HoverTank").HasValue, "unknown spawn type -> class names");
        Eq(false, MapMarkerModel.KindOfSpawn(null).HasValue, "not from a spawner");

        Eq(MapStyle.Local, MapMarkerModel.VehicleStyle(true, true, 0, 0), "you aboard wins");
        Eq(MapStyle.Teammate, MapMarkerModel.VehicleStyle(false, true, 0, 0), "teammate aboard");
        Eq(MapStyle.Friendly, MapMarkerModel.VehicleStyle(false, false, 0, 0), "friendly AI/empty");
        Eq(MapStyle.Enemy, MapMarkerModel.VehicleStyle(false, false, 1, 0), "enemy");
        Eq(MapStyle.Neutral, MapMarkerModel.VehicleStyle(false, false, -1, 0), "neutral");
        Eq(true, MapMarkerModel.WhiteOutline(MapStyle.Teammate), "teammate white outline");
        Eq(false, MapMarkerModel.WhiteOutline(MapStyle.Enemy), "AI no white outline");

        Eq(true, MapMarkerModel.ShowArrow(true, false), "alive on foot: arrow");
        Eq(false, MapMarkerModel.ShowArrow(true, true), "seated: vehicle icon instead");
        Eq(false, MapMarkerModel.ShowArrow(false, false), "dead: none");

        Near(24f, MapMarkerModel.Size(1000f, 24f), "big map: full size");
        Near(14.4f, MapMarkerModel.Size(100f, 24f), "tiny map: 60% floor");
        Near(18f, MapMarkerModel.Size(400f, 24f), "corner map: in between");

        Eq("twolf_linz9", MapMarkerModel.Label("twolf_linz9"), "label short");
        Eq("JakefromState…", MapMarkerModel.Label("JakefromStateBarnes"), "label clipped at 14");

        Console.WriteLine("MapMarker: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
