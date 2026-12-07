// TEMPORARY loadout diagnostics (consolidation milestone, v0.36): logs every step of the weapon
// selection lifecycle to BepInEx/LogOutput.log with the prefix [Loadout], and checks that the game did
// what the picker said it would (the loadout after a pick, and the weapons you actually spawn with).
// Mismatches are logged as warnings starting with "[Loadout] MISMATCH". Turn off with
// Debug.LoadoutDiagnostics; to be removed once the weapon picker is verified in game.
using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class LoadoutDiag
    {
        static ConfigEntry<bool> on;
        public static bool On => on != null && on.Value;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Debug", "LoadoutDiagnostics", true, "Temporary: log the weapon selection lifecycle ([Loadout] lines in BepInEx/LogOutput.log) and warn when the spawned weapons don't match the loadout.");
        }

        public static void Log(string s) { if (On) Plugin.Log.LogInfo("[Loadout] " + s); }
        public static void Mismatch(string s) { if (On) Plugin.Log.LogWarning("[Loadout] MISMATCH " + s); }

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

        public static Loadout<Entry> Current() => LoadoutUi.instance != null ? Snapshot(LoadoutUi.instance.loadout) : null;

        public static string Describe(Loadout<Entry> l) => l == null ? "(no loadout)" : l.Describe(Name);

        // After the player spawns: do the weapons in hand match the loadout the game spawned from, and the one on screen?
        public static void CheckSpawn(Actor a, WeaponManager.LoadoutSet spawnedFrom)
        {
            if (!On || a == null || a.aiControlled) return;
            try
            {
                var from = Snapshot(spawnedFrom);
                var shown = Current();
                var parts = new System.Text.StringBuilder();
                for (int i = 0; i < a.weapons.Length; i++)
                {
                    var w = a.weapons[i];
                    parts.Append(i + 1).Append('=').Append(w != null && w.weaponEntry != null ? w.weaponEntry.name : w != null ? "?" + w.name : "NOTHING").Append(' ');
                }
                Log("spawned with " + parts.ToString().Trim() + "  (loadout " + Describe(from) + ")");
                if (from != null)
                    for (int i = 0; i < 5 && i < a.weapons.Length; i++)
                    {
                        var want = from.Get(i);
                        var got = a.weapons[i] != null ? a.weapons[i].weaponEntry : null;
                        if (want != got && !(want != null && want.prefab == null && got == null))
                            Mismatch("slot " + (i + 1) + ": loadout has " + Name(want) + ", spawned " + Name(got));
                    }
                if (from != null && shown != null && !from.SameAs(shown))
                    Mismatch("spawned from " + Describe(from) + " but the loadout screen shows " + Describe(shown));
                ExtraSlots.CheckSpawn(a);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Loadout] check failed: " + e.Message); }
        }
    }
}
