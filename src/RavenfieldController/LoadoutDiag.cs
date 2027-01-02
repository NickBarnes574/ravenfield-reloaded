// Loadout checks (added in v0.36 while fixing the weapon picker, verified in game since):
// - Mismatch: a warning "[Loadout] MISMATCH ..." in BepInEx/LogOutput.log when the game didn't do what the
//   picker predicted, or you spawn with weapons the deploy screen didn't show. Always on; silent unless
//   something is wrong, so a regression shows up in any log.
// - Log: the step-by-step lifecycle trace. Only in debug builds (DEBUG_BUILD=1 ./build.sh defines
//   LOADOUT_DEBUG); in release builds the calls and their arguments are compiled out.
// Also the shared helpers the picker uses to read the game's loadout (TargetSlot, Current, KindOf).
using System;
using System.Reflection;
using HarmonyLib;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class LoadoutDiag
    {
        [System.Diagnostics.Conditional("LOADOUT_DEBUG")]
        public static void Log(string s) => Plugin.Log.LogInfo("[Loadout] " + s);
        public static void Mismatch(string s) => Plugin.Log.LogWarning("[Loadout] MISMATCH " + s);

        public static string Name(Entry e) => e == null ? "NOTHING" : e.name;
        public static SlotKind? KindOf(Entry e) => e == null ? (SlotKind?)null : (SlotKind)(int)e.slot;

        static readonly FieldInfo targetSlotField = AccessTools.Field(typeof(LoadoutUi), "targetSlot");
        public static int TargetSlot()
        {
            try { return LoadoutUi.instance != null && targetSlotField != null ? (int)targetSlotField.GetValue(LoadoutUi.instance) : -1; }
            catch { return -1; }
        }

        public static Loadout<Entry> Snapshot(WeaponManager.LoadoutSet s)
        {
            if (s == null) return null;
            return new Loadout<Entry> { Primary = s.primary, Secondary = s.secondary, Gear1 = s.gear1, Gear2 = s.gear2, Gear3 = s.gear3 };
        }

        public static Loadout<Entry> Current() => LoadoutUi.instance != null ? Snapshot(LoadoutUi.instance.loadout) : Armory.Carried;

        public static string Describe(Loadout<Entry> l) => l == null ? "(no loadout)" : l.Describe(Name);

        static string Spawned(Actor a)
        {
            var parts = new System.Text.StringBuilder();
            for (int i = 0; i < a.weapons.Length; i++)
            {
                var w = a.weapons[i];
                parts.Append(i + 1).Append('=').Append(w != null && w.weaponEntry != null ? w.weaponEntry.name : w != null ? "?" + w.name : "NOTHING").Append(' ');
            }
            return parts.ToString().Trim();
        }

        // After the player spawns: do the weapons in hand match the loadout the game spawned from, and the one on screen?
        public static void CheckSpawn(Actor a, WeaponManager.LoadoutSet spawnedFrom)
        {
            if (a == null || a.aiControlled) return;
            try
            {
                var from = Snapshot(spawnedFrom);
                var shown = Current();
                Log("spawned with " + Spawned(a) + "  (loadout " + Describe(from) + ")");
                if (from != null)
                    for (int i = 0; i < 5 && i < a.weapons.Length; i++)
                    {
                        var want = from.Get(i);
                        var got = a.weapons[i] != null ? a.weapons[i].weaponEntry : null;
                        if (want != got && !(want != null && want.prefab == null && got == null))
                            Mismatch("slot " + (i + 1) + ": loadout has " + Name(want) + ", spawned " + Name(got));
                    }
                if (from != null && shown != null && !ExtraSlots.Three && !from.SameAs(shown))      // Spec Ops: without the gear, see ExtraSlots.ForSpecOps
                    Mismatch("spawned from " + Describe(from) + " but the loadout screen shows " + Describe(shown));
                ExtraSlots.CheckSpawn(a);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Loadout] check failed: " + e.Message); }
        }
    }
}
