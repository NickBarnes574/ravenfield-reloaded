// Lucide Tactical 2.0 (Nick's icon library, 15 Dec 2026): which library drawing each Reloaded use shows, Unity-free so
// tests/run.sh checks it (tests/TacticalArtTests.cs). The art is rendered by tools/gen_tactical.py from
// assets/tactical/SVG into assets/icons/tactical/ and loaded through Icons ("tactical.<library name>"); world markers
// and reticles draw the matching "tactical.backing.<name>" first, dark at 55 % (library rule).
// Stable Reloaded ids (presets store "icon=loadout.recon") never change: they resolve to library art here.
using System.Collections.Generic;

namespace RavenfieldController
{
    // What a vehicle seat's active weapon fires, for its reticle (library: guns, unguided rockets, guided missiles, bombs).
    internal enum VehicleWeaponKind { Gun, Rocket, Missile, Bomb }

    // What Reticles reads from the game about a seat weapon (adapter in Reticles.Facts).
    internal sealed class WeaponArtFacts
    {
        public string[] ProjectileTypes = new string[0];   // the projectile component's class and its bases, most derived first
        public bool HasTracker;          // Weapon.targetTracker (lock-on)
        public bool BombCamera;          // a BombCamera in the vehicle points at this weapon
        public bool Aircraft;            // fired from a plane or helicopter
        public float Speed = 300f;       // projectile configuration speed
        public float Gravity = 1f;       // projectile gravity multiplier
        public bool InheritVelocity;     // projectile keeps the vehicle's speed (dropped ordnance)
    }

    internal static class TacticalArt
    {
        public const string Prefix = "tactical.";

        // Preset (loadout.*) and vehicle category (vehicle.*) ids -> library drawings. Library gaps: no "custom" role
        // (Lucide star from the interface set), no "crew" role (main battle tank icon), no "other vehicle" (unknown contact).
        static readonly Dictionary<string, string> alias = new Dictionary<string, string>
        {
            { "loadout.assault", "role-assault" },
            { "loadout.recon", "map-reconnaissance" },
            { "loadout.medic", "role-medic" },
            { "loadout.support", "role-support" },
            { "loadout.engineer", "role-engineer" },
            { "loadout.anti_tank", "role-anti-armor" },
            { "loadout.demolition", "role-demolitions" },
            { "loadout.heavy", "role-heavy-weapons" },
            { "loadout.special_ops", "role-special-operations" },
            { "loadout.squad_leader", "role-squad-leader" },
            { "loadout.pilot", "role-pilot" },
            { "loadout.crewman", "vehicle-main-battle-tank" },
            { "loadout.scout", "role-scout" },
            { "loadout.marksman", "role-marksman" },
            { "loadout.infantry", "map-infantry" },
            { "vehicle.transport", "vehicle-jeep" },
            { "vehicle.apc_ifv", "vehicle-apc" },
            { "vehicle.tank", "vehicle-main-battle-tank" },
            { "vehicle.attack_plane", "vehicle-fighter" },
            { "vehicle.transport_heli", "vehicle-transport-helicopter" },
            { "vehicle.attack_heli", "vehicle-attack-helicopter" },
            { "vehicle.boat", "vehicle-patrol-boat" },
            { TacticalIcons.OtherVehicle, "map-unknown-contact" },
        };

        // Interface (Lucide) ids used for registry ids the library doesn't cover.
        static readonly Dictionary<string, string> lucide = new Dictionary<string, string> { { TacticalIcons.CustomLoadout, IconId.Star } };

        // The Icons id to load for a registry id: library art, a Lucide fallback, or the id itself (everything else).
        public static string Resolve(string id)
        {
            if (string.IsNullOrEmpty(id)) return id;
            string s;
            if (alias.TryGetValue(id, out s)) return Prefix + s;
            if (lucide.TryGetValue(id, out s)) return s;
            return id;
        }

        public static IEnumerable<string> LibraryNames => alias.Values;

        // Tier 2 silhouette (128 x 64, rendered 256 x 128) for a vehicle category: the vehicle browser's picture when a
        // vehicle has no rendered art. Null where the library has none (Other).
        public static string Large(string category)
        {
            string s;
            if (category == null || !category.StartsWith("vehicle.") || !alias.TryGetValue(category, out s) || !s.StartsWith("vehicle-")) return null;
            return Prefix + s + "-large";
        }

        // The dark backing drawn under a library icon over the world (null for non-library ids).
        public static string Backing(string art) =>
            art != null && art.StartsWith(Prefix) && !art.StartsWith(Prefix + "backing.") ? Prefix + "backing." + art.Substring(Prefix.Length) : null;

        public static string Art(string libraryName) => Prefix + libraryName;

        // ---------- world markers ----------
        public const string Objective = "map-objective-primary";
        public const string Waypoint = "map-waypoint", Enemy = "map-enemy-unit", Friendly = "map-friendly-unit";

        // Aircraft / binocular markers (Markers.cs): your spot = waypoint pin, anything enemy = enemy unit (diamond),
        // a friendly vehicle = friendly unit (rectangle). NATO frames, as the library draws them.
        public static string MarkerArt(MarkerKind k)
        {
            switch (k)
            {
                case MarkerKind.EnemyVehicle: case MarkerKind.EnemySoldier: return Enemy;
                case MarkerKind.FriendlyVehicle: return Friendly;
                default: return Waypoint;
            }
        }

        // ---------- squad orders (wheels) ----------
        public const string Move = "command-move", Follow = "command-follow", Capture = "command-capture", Defend = "command-defend",
            Board = "command-board-vehicle", Exit = "command-exit-vehicle", Attack = "command-attack", Hold = "command-hold-position",
            Recruit = "map-reinforcements";

        public static string OrderArt(TacOrder o)
        {
            switch (o)
            {
                case TacOrder.Capture: return Capture;
                case TacOrder.Defend: return Defend;
                case TacOrder.Board: return Board;
                default: return Move;
            }
        }

        // ---------- vehicle reticles ----------

        public static VehicleWeaponKind Classify(WeaponArtFacts f)
        {
            if (f == null) return VehicleWeaponKind.Gun;
            var t = f.ProjectileTypes ?? new string[0];
            if (f.HasTracker || Has(t, "TargetSeekingMissile") || Has(t, "WireGuidedMissile")) return VehicleWeaponKind.Missile;
            if (Has(t, "Rocket")) return VehicleWeaponKind.Rocket;
            // Dropped ordnance: a bomb sight on the vehicle, or a slow, falling round that keeps the aircraft's speed.
            if (f.BombCamera || (f.Aircraft && f.InheritVelocity && f.Gravity > 0f && f.Speed < 60f)) return VehicleWeaponKind.Bomb;
            return VehicleWeaponKind.Gun;
        }

        static bool Has(string[] t, string n) { foreach (var x in t) if (x == n) return true; return false; }

        // Library reticle per weapon kind: zoomed is a different drawing, not a scaled copy.
        public static string ReticleArt(VehicleWeaponKind k, bool zoomed)
        {
            string n = k == VehicleWeaponKind.Rocket ? "rocket" : k == VehicleWeaponKind.Missile ? "missile" : k == VehicleWeaponKind.Bomb ? "bomb" : "gun";
            return "reticle-" + n + (zoomed ? "-zoom" : "");
        }

        public const string LockAcquiring = "reticle-lock-acquiring", LockLocked = "reticle-lock-locked";

        // Third-person weapon reticle: always while zoomed (LT); unzoomed only when the player keeps it on
        // ([Reticles] ThirdPersonUnzoomed, Nick 15 Dec).
        public static bool ShowWeaponReticle(bool zoomed, bool unzoomedOn) => zoomed || unzoomedOn;

        // The zoom blend (CamAim.T, 0..1) counts as zoomed past halfway, so the drawing swaps once mid-transition.
        public static bool Zoomed(float aimT) => aimT >= 0.5f;

        // Pixel size of a 128 px library reticle: 1:1 at 1080p and size 1, whole pixels so its centre stays sharp.
        public static float ReticlePixels(float screenHeight, float size)
        {
            float px = 128f * (screenHeight / 1080f) * size;
            px = (float)System.Math.Round(px / 2f) * 2f;   // even: the aim point stays on a pixel boundary
            return px < 32f ? 32f : px;
        }
    }

    // Bomb fall (Nick 15 Dec: the bomb reticle sits where the bomb lands). The game moves a projectile by
    // velocity += gravity * multiplier * dt; position += velocity * dt (Projectile.Update), starting at the muzzle with
    // muzzle.forward * speed plus the aircraft's velocity (inheritVelocity). BombSight steps this curve and raycasts each
    // step against the level; FlatLandTime is the game's own BombCamera closed form (flat ground), used as a check.
    internal static class BombFall
    {
        public const float Step = 0.1f, MaxTime = 30f;

        // Position after t seconds (y up, gravity gy negative), exact for constant gravity.
        public static void At(float px, float py, float pz, float vx, float vy, float vz, float gy, float t, out float x, out float y, out float z)
        {
            x = px + vx * t; y = py + vy * t + 0.5f * gy * t * t; z = pz + vz * t;
        }

        // Seconds until the round has fallen `height` metres below its start (gy < 0), as BombCamera computes it;
        // -1 when it never gets there.
        public static float FlatLandTime(float vy, float gy, float height)
        {
            if (gy >= 0f) return -1f;
            float a = vy / gy, d = a * a - 2f * height / gy;
            if (d < 0f) return -1f;
            float t = -a + (float)System.Math.Sqrt(d);
            return t >= 0f ? t : -1f;
        }

        // Where a segment from y0 to y1 crosses the water level (0..1 along it), or -1.
        public static float WaterCross(float y0, float y1, float water)
        {
            if (y0 < water || y1 >= water || y0 == y1) return -1f;
            return (y0 - water) / (y0 - y1);
        }

        // Camera turn toward the bomb point while zoomed: 0 unzoomed, eased to 1 at full zoom (same easing as the
        // camera's zoom distance, CameraModel.SmoothStep).
        public static float CameraBlend(float aimT)
        {
            float t = aimT < 0f ? 0f : aimT > 1f ? 1f : aimT;
            return t * t * (3f - 2f * t);
        }
    }
}
