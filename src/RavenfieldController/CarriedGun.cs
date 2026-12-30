// A weapon with its ammo, to give it back or to somebody else: soldiers trading places (SquadSwitch), kits on the ground (SquadRoles).
using System.Linq;

namespace RavenfieldController
{
    internal class CarriedGun
    {
        public WeaponManager.WeaponEntry Entry; int[] ammo, spare;      // the weapon itself first, then e.g. its grenade launcher; null = full

        public static CarriedGun Of(Weapon w)
        {
            if (w == null || w.weaponEntry == null) return null;
            var parts = w.GetComponentsInChildren<Weapon>(true);
            return new CarriedGun { Entry = w.weaponEntry, ammo = parts.Select(p => p.ammo).ToArray(), spare = parts.Select(p => p.spareAmmo).ToArray() };
        }

        public void Fill(Weapon w)
        {
            if (w == null || ammo == null) return;
            var parts = w.GetComponentsInChildren<Weapon>(true);
            for (int k = 0; k < parts.Length && k < ammo.Length; k++) { parts[k].ammo = ammo[k]; parts[k].spareAmmo = spare[k]; }
            w.OnAmmoChanged();
        }

        // In place of what is in that slot. In the hand at once when that slot was.
        public Weapon Give(Actor a, int slot) { var w = a.EquipNewWeaponEntry(Entry, slot, false); Fill(w); return w; }
        public string Rounds { get { return ammo == null || ammo.Length == 0 ? "full" : ammo[0] + "+" + spare[0]; } }
    }
}
