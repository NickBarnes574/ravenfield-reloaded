// Co-op player identification on the maps (Nick 11 Dec, proposal https://claude.ai/artifact/P6fmbM8QTmjhTJtkhP3PuA):
// pure rules for the markers Reloaded draws over the game's minimap image (corner map, deploy map, tactical map and
// big map all show that one image). Local player = white arrow, human teammate = team-colored arrow with a white
// outline, AI squad = outlined team dots, vehicles = Reloaded's redrawn icons colored by who is aboard.
// No Unity: tests in tests/MapMarkerTests.cs.
using System;

namespace RavenfieldController
{
    public enum MapStyle { Local, Teammate, Friendly, Enemy, Neutral }
    public enum MapVehicle { Car, Tank, Helicopter, Plane, Boat, Other, Apc, TransportHeli, Bomber, AttackBoat }

    public static class MapMarkerModel
    {
        // UI rotation (degrees, counterclockwise) for something facing world yaw `yaw` on a map whose up is `bearing`.
        public static float Rotation(float yaw, float bearing)
        {
            float r = -(yaw - bearing) % 360f;
            if (r > 180f) r -= 360f;
            if (r <= -180f) r += 360f;
            return r;
        }

        // Compass yaw (degrees, 0 = +z, clockwise) of a direction on the ground plane.
        public static float Yaw(float x, float z) { return (float)(Math.Atan2(x, z) * 180.0 / Math.PI); }

        // UX-04 (Nick 13 Dec: an icon for every kind): the spawner's VehicleSpawnType, when the vehicle came from one,
        // is the precise kind (modded vehicles fill the same slots). null = not from a spawner (class names decide).
        public static MapVehicle? KindOfSpawn(string spawnType)
        {
            switch (spawnType)
            {
                case "Jeep": case "JeepMachineGun": case "Quad": return MapVehicle.Car;
                case "Apc": return MapVehicle.Apc;
                case "Tank": return MapVehicle.Tank;
                case "AttackHelicopter": return MapVehicle.Helicopter;
                case "TransportHelicopter": return MapVehicle.TransportHeli;
                case "AttackPlane": return MapVehicle.Plane;
                case "BomberPlane": return MapVehicle.Bomber;
                case "Rhib": return MapVehicle.Boat;
                case "AttackBoat": return MapVehicle.AttackBoat;
                default: return null;
            }
        }

        // The game's vehicle class name -> our icon. Subclasses are passed by their base names in order (most
        // specific first), so a modded "MyTank : Tank" still reads as a tank.
        public static MapVehicle Kind(params string[] typeNames)
        {
            foreach (var n in typeNames)
            {
                switch (n)
                {
                    case "Tank": return MapVehicle.Tank;
                    case "Helicopter": return MapVehicle.Helicopter;
                    case "Airplane": case "Plane": return MapVehicle.Plane;
                    case "Boat": return MapVehicle.Boat;
                    case "Car": case "ArcadeCar": return MapVehicle.Car;
                }
            }
            return MapVehicle.Other;
        }

        // Who a vehicle icon is colored for: you aboard > a human teammate aboard > its team relative to yours.
        public static MapStyle VehicleStyle(bool localAboard, bool humanAboard, int team, int playerTeam)
        {
            if (localAboard) return MapStyle.Local;
            if (humanAboard) return MapStyle.Teammate;
            if (team < 0) return MapStyle.Neutral;
            return team == playerTeam ? MapStyle.Friendly : MapStyle.Enemy;
        }

        // Humans (you and teammates) get a white outline; AI and empty vehicles a subtle dark one.
        public static bool WhiteOutline(MapStyle s) { return s == MapStyle.Local || s == MapStyle.Teammate; }

        // A human's arrow is replaced by their vehicle's icon while seated (the icon then carries their colors).
        public static bool ShowArrow(bool alive, bool seated) { return alive && !seated; }

        // Marker size on screen (reference px): follows the map's on-screen height (small corner map vs full-screen
        // tactical map), clamped so it never gets tiny or huge.
        public static float Size(float mapHeightPx, float baseSize)
        {
            float s = mapHeightPx * 0.045f;
            return Math.Max(baseSize * 0.6f, Math.Min(baseSize, s));
        }

        public static string Label(string name) { return PlayerTagModel.Clip(name, 14); }
    }
}
