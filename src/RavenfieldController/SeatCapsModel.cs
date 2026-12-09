// What the player's current seat can do, as one shared answer (v0.67.0). Unity-free so tests/run.sh checks it.
// The HUD, reticle, ammo, prompts, hints, weapon strip, countermeasures, aircraft chips and the chase camera all
// read this instead of asking "does the seat have a weapon?" themselves.
//
// Root cause it fixes: the game builds car horns as a weapon class (CarHorn : MountedWeapon) and lists the horn in
// the seat's weapons, often as the active one. "Any mounted weapon" / "active weapon != null" therefore treated a
// horn as a gun (reticle, "1 / ∞", weapon hints, no right-stick orbit in cars).
namespace RavenfieldController
{
    // One mounted weapon, as the adapter (SeatCaps.Read) sees it.
    internal struct MountedInfo
    {
        public bool Horn;           // the game's CarHorn type (its own rule: Seat.HasActiveWeaponNonHorn)
        public bool PlainType;      // exactly Weapon / MountedWeapon, no subclass with its own Shoot
        public bool HasProjectile;  // configuration.projectilePrefab is set
        public MountedInfo(bool horn, bool plainType, bool hasProjectile) { Horn = horn; PlainType = plainType; HasProjectile = hasProjectile; }
    }

    internal sealed class SeatCapsFacts
    {
        public bool Seated, Driver, Plane, Helicopter, Turret;
        public bool VehicleHasCountermeasures;
        public bool PersonalWeaponSeat, HasPersonalWeapon;   // seat type FreelookArmed, and you hold a gun
        public MountedInfo[] Mounted = new MountedInfo[0];
        public int ActiveMounted = -1;                       // index into Mounted, -1 = none
    }

    internal struct SeatCapsResult
    {
        public bool Seated, Driver, Aircraft, Plane, Helicopter;
        public int OffensiveCount;      // mounted weapons that are real weapons
        public bool ActiveOffensive;    // the seat's active mounted weapon is a real weapon
        public bool HasHorn;
        public bool PersonalWeapon;     // you fire your own gun from this seat
        public bool Countermeasures;    // flares/smoke, driver only (like the game's own HUD)

        public bool HasWeapon => ActiveOffensive || PersonalWeapon;   // weapon panel, fire/reload/zoom-to-aim prompts
        public bool MountedReticle => ActiveOffensive;                // third-person gun reticle (own guns use the on-foot crosshair)
        public bool CanSelectWeapon => OffensiveCount >= 2;           // weapon strip, "Next weapon"
        public bool HornOnly => HasHorn && OffensiveCount == 0 && !PersonalWeapon;
    }

    internal static class SeatCapsModel
    {
        // A mounted weapon counts as a weapon unless it is a horn. Workshop fallback without names: a plain
        // base-class weapon with no projectile can't hurt anything (a modded horn or sound emitter).
        public static bool Offensive(MountedInfo m) => !m.Horn && !(m.PlainType && !m.HasProjectile);

        public static SeatCapsResult Build(SeatCapsFacts f)
        {
            var r = new SeatCapsResult();
            if (f == null || !f.Seated) return r;
            r.Seated = true;
            r.Driver = f.Driver;
            r.Plane = f.Plane; r.Helicopter = f.Helicopter; r.Aircraft = f.Plane || f.Helicopter;
            var m = f.Mounted ?? new MountedInfo[0];
            for (int i = 0; i < m.Length; i++)
            {
                if (Offensive(m[i])) r.OffensiveCount++;
                if (m[i].Horn) r.HasHorn = true;
            }
            r.ActiveOffensive = f.ActiveMounted >= 0 && f.ActiveMounted < m.Length && Offensive(m[f.ActiveMounted]);
            // The game's rule: your own gun only in a FreelookArmed seat, and only when the seat has no real mounted gun.
            r.PersonalWeapon = f.PersonalWeaponSeat && f.HasPersonalWeapon && r.OffensiveCount == 0;
            r.Countermeasures = f.VehicleHasCountermeasures && f.Driver;
            return r;
        }

        // Ammo is decided apart from the reticle: an infinite magazine with infinite reserve has nothing to count.
        public static bool ShowAmmo(int magSize, bool infiniteSpare) => !(magSize < 0 && infiniteSpare);

        // Indices of the offensive weapons, in seat order (the weapon strip; horns never appear in it).
        public static int[] OffensiveSlots(MountedInfo[] m)
        {
            if (m == null) return new int[0];
            int n = 0;
            for (int i = 0; i < m.Length; i++) if (Offensive(m[i])) n++;
            var r = new int[n]; n = 0;
            for (int i = 0; i < m.Length; i++) if (Offensive(m[i])) r[n++] = i;
            return r;
        }
    }
}
