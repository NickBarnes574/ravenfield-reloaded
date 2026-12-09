// Adapter for SeatCapsModel: reads the local player's seat once per frame (v0.67.0).
using UnityEngine;

namespace RavenfieldController
{
    internal static class SeatCaps
    {
        static int frame = -1;
        static SeatCapsResult cached;
        static readonly SeatCapsFacts facts = new SeatCapsFacts();

        // The current seat's capabilities (all false on foot).
        public static SeatCapsResult Current
        {
            get
            {
                if (frame != Time.frameCount) { frame = Time.frameCount; cached = Read(LocalPlayer.actor); }
                return cached;
            }
        }

        // One weapon, the same rule the model uses (for code that holds a Weapon, e.g. seat.activeWeapon).
        public static bool IsWeapon(Weapon w) => w != null && SeatCapsModel.Offensive(Info(w));

        public static MountedInfo Info(Weapon w)
        {
            var t = w.GetType();
            bool plain = t == typeof(Weapon) || t == typeof(MountedWeapon);
            bool proj = w.configuration != null && w.configuration.projectilePrefab != null;
            return new MountedInfo(w is CarHorn, plain, proj);
        }

        // Mounted weapons of a seat, horns included, as model input.
        public static MountedInfo[] Mounted(Seat seat, out int active)
        {
            active = -1;
            var ws = seat != null ? seat.weapons : null;
            if (ws == null) return new MountedInfo[0];
            var r = new MountedInfo[ws.Length];
            for (int i = 0; i < ws.Length; i++)
            {
                r[i] = ws[i] != null ? Info(ws[i]) : new MountedInfo(false, true, false);   // missing = not a weapon
                if (ws[i] != null && ws[i] == seat.activeWeapon) active = i;
            }
            return r;
        }

        static SeatCapsResult Read(Actor a)
        {
            var f = facts;
            f.Seated = false;
            if (a == null || a.dead || !a.IsSeated() || a.seat == null || a.seat.vehicle == null) return SeatCapsModel.Build(f);
            var seat = a.seat; var v = seat.vehicle;
            f.Seated = true;
            f.Driver = seat.IsDriverSeat();
            f.Plane = v is Airplane || v is Plane;
            f.Helicopter = v is Helicopter;
            f.Turret = v.isTurret;
            f.VehicleHasCountermeasures = v.hasCountermeasures;
            f.PersonalWeaponSeat = seat.CanUsePersonalWeapons();
            f.HasPersonalWeapon = a.activeWeapon != null;
            f.Mounted = Mounted(seat, out f.ActiveMounted);
            return SeatCapsModel.Build(f);
        }
    }
}
