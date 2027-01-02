// Guns of ours with a place of their own in the weapon list, instead of standing in for one of the game's (1 Jan 2027: the game's rifles ran out).
// A GunSpec says so with a Prefab that starts with GunSpec.OwnPrefab. Then this adds an entry to the game's own list of built-in weapons: its name is
// the gun's, and its prefab a switched-off copy of the one whose hands it borrows (Carrier), renamed to the Prefab. From there everything goes the same
// way as for the other guns: GunKit knows it by that name, hands out the Carrier when it is taken, and hangs our model on it. The copy is never used
// itself, except for what the lists read on it.
//   - In the built-in list, so the game numbers, sorts and finds it by itself, and keeps it when the Workshop mods load again.
//   - No army has it and the game's soldiers never pick it (isAvailableByDefault, usableByAi). Yours because of GunSpec.Always.
//   - Hidden whenever our guns are off (the setting, co-op, a model that failed): there is no game gun behind it to fall back on.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class OwnPlaces
    {
        static Transform store; static WeaponCollection ours; static bool failed;
        static readonly HashSet<Entry> made = new HashSet<Entry>();

        static void Add(WeaponManager m)
        {
            if (failed || m == null || m.builtInWeapons == null) return;
            try
            {
                if (ours == null) ours = Make(m.builtInWeapons.Where(c => c != null && c.weapons != null).SelectMany(c => c.weapons).Where(e => e != null && e.prefab != null).ToList());
                if (!m.builtInWeapons.Contains(ours)) m.builtInWeapons.Add(ours);
            }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Guns] no places of our own in the weapon list: " + e); }
        }

        static WeaponCollection Make(List<Entry> game)
        {
            var list = new List<Entry>(); made.Clear();
            foreach (var g in GunSpec.All.Where(x => x.OwnPlace))
            {
                var from = game.FirstOrDefault(e => e.prefab.name == g.Carrier); if (from == null) { Plugin.Log.LogWarning("[Guns] no place for the " + g.Name + ": the game has no " + g.Carrier); continue; }
                var e2 = Copy(from, g.Prefab, g.Name, new[] { g.Tag }); list.Add(e2); made.Add(e2);
            }
            Mine(game, list); Flash(game, list); Hook(game, list);
            var c = ScriptableObject.CreateInstance<WeaponCollection>(); c.name = "Reloaded weapons"; c.hideFlags = HideFlags.DontUnloadUnusedAsset; c.weapons = list.ToArray();
            Plugin.Log.LogInfo("[Guns] places of our own in the weapon list: " + (list.Count > 0 ? string.Join(", ", list.Select(e => e.name).ToArray()) : "none")); return c;
        }

        static Entry Copy(Entry from, string prefab, string name, string[] tags)
        {
            if (store == null) { var s = new GameObject("Reloaded weapon list"); s.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(s); store = s.transform; }      // off, so nothing on the copy ever wakes up
            var copy = UnityEngine.Object.Instantiate(from.prefab, store); copy.name = prefab; var w = copy.GetComponent<Weapon>(); w.displayName = name;
            var e2 = new Entry
            {
                name = name, prefab = copy, slot = from.slot, type = from.type, distance = from.distance, defaultTier = from.defaultTier, sortPriority = from.sortPriority, tags = tags,
                sourceMod = ModInformation.OfficialContent, nameHash = name.GetHashCode(), usableByAi = false, usableByAiAllowOverride = false, isAvailableByDefault = false,
            };
            e2.UpdateUiSpriteFromPrefab(); e2.GenerateMainWeaponRole(); return e2;
        }

        // The Claymore (Gadgets.cs) is no gun with parts: the game's remote charge a second time, under its own name.
        static void Mine(List<Entry> game, List<Entry> list)
        {
            var from = game.FirstOrDefault(e => e.prefab.name == Gadgets.Prefab); if (from == null) { Plugin.Log.LogWarning("[Gadgets] no place for the Claymore: the game has no " + Gadgets.Prefab); return; }
            var e2 = Copy(from, GadgetModel.OwnPrefab, GadgetModel.Claymore, from.tags); e2.type = Entry.LoadoutType.Normal; var c = e2.prefab.GetComponent<Weapon>().configuration; c.ammo = GadgetModel.Rounds; c.spareAmmo = GadgetModel.Spare; list.Add(e2); made.Add(e2);
        }

        // The M84 (Flashbang.cs) the same way, in the hands of the game's smoke grenade. Normal: the game must not take it for a smoke screen.
        static void Flash(List<Entry> game, List<Entry> list)
        {
            var from = game.FirstOrDefault(e => e.prefab.name == FlashModel.Carrier); if (from == null) { Plugin.Log.LogWarning("[Flash] no place for the M84: the game has no " + FlashModel.Carrier); return; }
            var e2 = Copy(from, FlashModel.OwnPrefab, FlashModel.Name, from.tags); e2.type = Entry.LoadoutType.Normal; var c = e2.prefab.GetComponent<Weapon>().configuration; c.ammo = FlashModel.Rounds; c.spareAmmo = FlashModel.Spare; list.Add(e2); made.Add(e2);
        }

        // The grappling hook (Grapnel.cs) the same way, in the same hands.
        static void Hook(List<Entry> game, List<Entry> list)
        {
            var from = game.FirstOrDefault(e => e.prefab.name == RopeModel.Carrier); if (from == null) { Plugin.Log.LogWarning("[Rope] no place for the grappling hook: the game has no " + RopeModel.Carrier); return; }
            var e2 = Copy(from, RopeModel.OwnPrefab, RopeModel.Name, from.tags); e2.type = Entry.LoadoutType.Normal; var c = e2.prefab.GetComponent<Weapon>().configuration; c.ammo = RopeModel.Rounds; c.spareAmmo = RopeModel.Spare; list.Add(e2); made.Add(e2);
        }

        // Not already in Make: that runs while the game starts, and asking whether co-op is on belongs after all plugins are loaded.
        internal static void Hide() { foreach (var e in made) e.hidden = !GunKit.On; }

        // Ours are listed by what they are, not by the gun they stand in for: the PKM lies with the machine guns, though the game's gun under it is a submachine gun.
        // With ours off, the game's own groups are back.
        static readonly Dictionary<Entry, string[]> games = new Dictionary<Entry, string[]>();
        static void Group()
        {
            foreach (var g in GunSpec.All)
            {
                if (g.Tag == null || g.OwnPlace) continue; var e = GunKit.Of(g.Prefab); if (e == null) continue;
                string[] own; if (!games.TryGetValue(e, out own)) { games[e] = own = e.tags; Plugin.Log.LogInfo("[Guns] " + g.Name + ": " + g.Tag + " (the game's " + e.name + ": " + (own != null ? string.Join(", ", own) : "none") + ")"); }
                e.tags = GunKit.EntryOf(g) != null ? new[] { g.Tag } : own;
            }
        }

        public static class Patches
        {
            // Before the game numbers and lists its own weapons, and again before it lists them anew, should it have been first.
            [HarmonyPrefix, HarmonyPatch(typeof(WeaponManager), "Awake")]
            static void First(WeaponManager __instance) { Add(__instance); }
            [HarmonyPrefix, HarmonyPatch(typeof(WeaponManager), "ClearContentModWeapons")]
            static void Anew() { Add(WeaponManager.instance); }

            // Every list and every saved loadout asks one of these.
            [HarmonyPrefix, HarmonyPatch(typeof(WeaponManager), "GetWeaponTagDictionary")]
            static void Listed() { Hide(); Group(); }
            [HarmonyPrefix, HarmonyPatch(typeof(LoadoutUi), "CanUseWeaponEntry")]
            static void Asked(Entry __0) { if (__0 != null && made.Contains(__0)) __0.hidden = !GunKit.On; }
        }
    }
}
