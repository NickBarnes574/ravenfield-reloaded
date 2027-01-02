// How our own vehicles show in lists, on the map and above them: which ones a side gets for a kind, their icon, their picture's name. No Unity in here (tests/VehicleLooksTests.cs).
// The pictures themselves are rendered from our models by tools/pictures (docs/VEHICLES.md): assets/art/vehicles/<id>.png, 768 x 512, on nothing.
namespace RavenfieldController
{
    internal static class VehicleLooks
    {
        static readonly VehicleSpec[] none = new VehicleSpec[0];

        // What a side gets for one of the game's kinds (VehicleSpawnType's names); more than one = any of them; empty = the game's own stays. snow: a map with snowmobiles.
        public static VehicleSpec[] For(string kind, bool yours, bool snow)
        {
            switch (kind)
            {
                case "Tank": return yours ? new[] { VehicleSpec.Abrams } : new[] { VehicleSpec.T72 };
                case "Apc": return yours ? new[] { VehicleSpec.Bradley, VehicleSpec.M113, VehicleSpec.Stryker } : new[] { VehicleSpec.Bmp2, VehicleSpec.Mtlb, VehicleSpec.Btr80 };
                case "JeepMachineGun": return yours ? snow ? new[] { VehicleSpec.Humvee, VehicleSpec.Snocat } : new[] { VehicleSpec.Humvee } : new[] { VehicleSpec.Uaz, VehicleSpec.UralMoto };
                case "Jeep": return yours ? new[] { VehicleSpec.Jeep } : snow ? new[] { VehicleSpec.Ural, VehicleSpec.Vityaz } : new[] { VehicleSpec.Ural };
                case "TransportHelicopter": return yours ? new[] { VehicleSpec.BlackHawk } : new[] { VehicleSpec.Mi17 };
                case "AttackHelicopter": return yours ? new[] { VehicleSpec.Huey, VehicleSpec.Apache, VehicleSpec.Cobra, VehicleSpec.LittleBird } : new[] { VehicleSpec.Mi24 };
                case "Quad": return !snow ? yours ? new[] { VehicleSpec.DirtBike } : none : yours ? new[] { VehicleSpec.Titan } : new[] { VehicleSpec.A1 };
                case "Rhib": return yours ? new[] { VehicleSpec.Socr } : new[] { VehicleSpec.Bl680 };
                default: return none;
            }
        }

        // The game's kind it counts as: the shape on the map.
        public static string Kind(VehicleSpec s)
        {
            switch (s.Id)
            {
                case "abrams": case "t72": return "Tank";
                case "bradley": case "bmp2": case "m113": case "mtlb": case "stryker": case "btr80": case "shilka": case "m163": return "Apc";
                case "humvee": case "uaz": case "jeepgun": case "uralmoto": case "snocat": return "JeepMachineGun";
                case "titan": case "a1": case "dirtbike": return "Quad";
                case "blackhawk": case "mi17": return "TransportHelicopter";
                case "huey": case "apache": case "cobra": case "littlebird": case "mi24": return "AttackHelicopter";
                case "bl680": case "socr": return "Rhib";
                default: return "Jeep";
            }
        }

        // Its icon above it, in the vehicle panel and in the lists (assets/icons/tactical). Finer than the game's kinds: a cannon and missiles are not a troop carrier, a truck is not a jeep.
        public static string Icon(VehicleSpec s)
        {
            switch (s.Id)
            {
                case "bradley": case "bmp2": return "vehicle-ifv";
                case "shilka": case "m163": return "vehicle-light-tank";      // tracks, a turret and guns, nobody in the back
                case "lmtv": case "ural": case "grad": case "vityaz": return "vehicle-transport-truck";
                case "uralmoto": return "vehicle-quad-bike";
            }
            switch (Kind(s))
            {
                case "Tank": return "vehicle-main-battle-tank";
                case "Apc": return "vehicle-apc";
                case "JeepMachineGun": return "vehicle-armed-jeep";
                case "Quad": return "vehicle-quad-bike";
                case "TransportHelicopter": return "vehicle-transport-helicopter";
                case "AttackHelicopter": return "vehicle-attack-helicopter";
                case "Rhib": return "vehicle-patrol-boat";
                default: return "vehicle-jeep";
            }
        }

        // For a list that shows one of the game's vehicles by what comes in its place: short for a card, whole for the details.
        public static string Called(VehicleSpec[] of) { return of.Length == 1 ? of[0].Name : of[0].Name + " + " + (of.Length - 1) + " more"; }
        public static string Listed(VehicleSpec[] of) { string s = of[0].Name; for (int i = 1; i < of.Length; i++) s += (i < of.Length - 1 ? ", " : " or ") + of[i].Name; return s; }

        public static string Picture(VehicleSpec s) { return "art.vehicles." + s.Id + ".png"; }
    }
}
