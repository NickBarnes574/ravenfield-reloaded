// On our own maps the enemy carries our AK instead of the game's rifles (Nick, 1 Jan 2027: "an AK for the enemy, so they stop carrying
// the game's own rifles"). A mix of the AK-74M, the wooden one and the AKS-74U; who gets one and which: EnemyGunModel in GunKitModel.cs.
// Snipers, machine gunners and rocket soldiers keep theirs. Called from GunKit's patches on Actor.SpawnWeapon. Single player.
using System;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class EnemyGuns
    {
        static int given; static object match;

        static bool Enemy(Actor a) { int mine = GameManager.PlayerTeam(); return a != null && a.aiControlled && mine >= 0 && mine <= 1 && a.team == 1 - mine; }
        // An enemy on one of our maps, with our guns on.
        public static bool Carries(Actor a) { return GunKit.On && Enemy(a) && GameManager.instance != null && OwnMaps.Is(GameManager.instance.lastMapEntry); }
        // His weapon is one of the rifles that give way.
        public static bool Takes(Actor a, Entry e)
        {
            if (e == null || e.prefab == null || !Carries(a) || GunKit.EntryOf(GunSpec.AK) == null) return false;
            var w = e.prefab.GetComponent<Weapon>(); if (w == null || w.configuration == null) return false; var c = w.configuration;
            return EnemyGunModel.Ordinary(e.slot == WeaponManager.WeaponSlot.Primary, e.type == Entry.LoadoutType.Normal, e.distance == Entry.Distance.Far || e.mainRole == Weapon.WeaponRole.Sniper, c.auto, c.projectilesPerShot, c.ammo, c.loud);
        }
        public static void Give(Actor a, Weapon w)
        {
            if (!ReferenceEquals(match, GameModeBase.activeGameMode)) { match = GameModeBase.activeGameMode; given = 0; }
            try { var b = EnemyGunModel.Pick(given); GunKit.DressEnemy(w, b); if (given++ < 10) Plugin.Log.LogInfo("[Guns] enemy " + a.name + ": " + b); }
            catch (Exception e) { Plugin.Log.LogWarning("[Guns] enemy " + a.name + " keeps the game's own look: " + e); }
        }
    }
}
