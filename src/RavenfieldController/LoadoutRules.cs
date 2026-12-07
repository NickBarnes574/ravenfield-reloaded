// Pure loadout rules, no Unity: what the game's LoadoutUi.WeaponSelected does to the five slots when
// you pick a weapon for one of them. Mirrors the game (EA40) exactly so the weapon picker can say what
// a pick will change (large gear takes gear slots 2+3 and may move a small item to gear 1) and the
// diagnostics can check that the game did what we expected. Generic over the entry type so tests run
// with plain strings. Covered by tests/LoadoutRulesTests.cs.
using System;

namespace RavenfieldController
{
    internal enum SlotKind { Primary, Secondary, Gear, LargeGear }

    internal sealed class Loadout<T> where T : class
    {
        public T Primary, Secondary, Gear1, Gear2, Gear3;

        public Loadout<T> Clone() => (Loadout<T>)MemberwiseClone();

        // UI slot index (0 primary, 1 secondary, 2-4 gear 1-3), as LoadoutUi.targetSlot uses it.
        public T Get(int slot)
        {
            switch (slot)
            {
                case 0: return Primary;
                case 1: return Secondary;
                case 2: return Gear1;
                case 3: return Gear2;
                default: return Gear3;
            }
        }

        public bool SameAs(Loadout<T> o) =>
            o != null && Primary == o.Primary && Secondary == o.Secondary && Gear1 == o.Gear1 && Gear2 == o.Gear2 && Gear3 == o.Gear3;

        public string Describe(Func<T, string> name) =>
            "1=" + name(Primary) + " 2=" + name(Secondary) + " 3=" + name(Gear1) + " 4=" + name(Gear2) + " 5=" + name(Gear3);
    }

    internal static class LoadoutRules
    {
        public const int Primary = 0, Secondary = 1, Gear1 = 2, Gear2 = 3, Gear3 = 4;

        // The game's IsLargeEntry: large gear, and (oddly) primary-slot weapons.
        public static bool IsLarge(SlotKind? k) => k == SlotKind.LargeGear || k == SlotKind.Primary;

        // Slot shown to the player (the game numbers them 1-5).
        public static string SlotLabel(int slot)
        {
            switch (slot)
            {
                case Primary: return "PRIMARY";
                case Secondary: return "SECONDARY";
                case Gear1: return "GEAR 3";
                case Gear2: return "GEAR 4";
                case Gear3: return "GEAR 5";
                default: return "SLOT " + (slot + 1);
            }
        }

        // Which kinds of weapon the game's picker for that slot lists (gear pickers list large gear too).
        public static bool Eligible(int slot, SlotKind kind)
        {
            if (slot == Primary) return kind == SlotKind.Primary;
            if (slot == Secondary) return kind == SlotKind.Secondary;
            if (slot >= Gear1 && slot <= Gear3) return kind == SlotKind.Gear || kind == SlotKind.LargeGear;
            return false;
        }

        // Applies a pick exactly like LoadoutUi.WeaponSelected. Returns the slot the game saves the pick
        // under (large gear picked from gear 1 or 3 is stored as gear 2). targetSlot -1 changes nothing.
        public static int Apply<T>(Loadout<T> l, int targetSlot, T entry, Func<T, SlotKind?> kindOf) where T : class
        {
            if (targetSlot == -1) return -1;
            Func<T, bool> large = e => e != null && IsLarge(kindOf(e));
            int slot = targetSlot;
            switch (targetSlot)
            {
                case Primary: l.Primary = entry; break;
                case Secondary: l.Secondary = entry; break;
                case Gear1:
                    if (large(entry))
                    {
                        if (l.Gear2 != null && !large(l.Gear2)) l.Gear1 = l.Gear2;
                        else if (l.Gear3 != null && !large(l.Gear3)) l.Gear1 = l.Gear3;
                        else l.Gear1 = null;
                        slot = Gear2;
                        l.Gear2 = entry;
                        l.Gear3 = null;
                    }
                    else l.Gear1 = entry;
                    break;
                case Gear2:
                    if (large(entry)) l.Gear3 = null;
                    l.Gear2 = entry;
                    break;
                case Gear3:
                    if (large(entry)) { l.Gear3 = null; l.Gear2 = entry; slot = Gear2; }
                    else l.Gear3 = entry;
                    break;
            }
            return slot;
        }

        // One line for the picker: what else a pick changes, or "" when it only fills the target slot.
        public static string Effect<T>(Loadout<T> before, int targetSlot, T entry, Func<T, SlotKind?> kindOf, Func<T, string> name) where T : class
        {
            if (before == null || targetSlot < Gear1) return "";
            var after = before.Clone();
            int landing = Apply(after, targetSlot, entry, kindOf);
            var parts = new System.Collections.Generic.List<string>();
            if (entry != null && IsLarge(kindOf(entry))) parts.Add("Large: takes gear slots 4 + 5");
            for (int s = Gear1; s <= Gear3; s++)
            {
                T was = before.Get(s);
                if (was == null || was == entry) continue;
                int now = IndexOf(after, was);
                if (now == s) continue;
                if (now == -1)
                {
                    if (s == targetSlot && landing == targetSlot) continue; // plain replacement
                    parts.Add("removes " + name(was));
                }
                else parts.Add("moves " + name(was) + " to " + SlotLabel(now));
            }
            return string.Join(", ", parts.ToArray());
        }

        static int IndexOf<T>(Loadout<T> l, T e) where T : class
        {
            for (int s = Gear1; s <= Gear3; s++) if (l.Get(s) == e) return s;
            return -1;
        }
    }
}
