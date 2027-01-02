// On our own maps the enemy carries our guns instead of the game's rifles (Nick, 1 Jan 2027: "an AK for the enemy, so they stop carrying
// the game's own rifles"; his marksmen the Dragunov, Nick the same day). A mix of the AK-74M, the wooden one and the AKS-74U, and of three
// Dragunovs, and the Makarov as his second gun, the Skorpion for those with a machine pistol; machine gunners and one rifleman in ten carry the PKM, those with a silenced automatic the AS Val, those with a shotgun and another rifleman in ten the Saiga-12; who gets one and which: EnemyGunModel in GunKitModel.cs. Rocket soldiers keep theirs, but for one Igla (Stinger.cs) and one Shmel (EnemyShmel.cs) in eight.
// Called from GunKit's patches on Actor.SpawnWeapon. Single player.
using System;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class EnemyGuns
    {
        static int given, marksmen, gunners, sidearms, quiets, close, kept, launchers; static object match;

        public static bool Enemy(Actor a) { int mine = GameManager.PlayerTeam(); return a != null && a.aiControlled && mine >= 0 && mine <= 1 && a.team == 1 - mine; }
        // An enemy on one of our maps, with our guns on.
        public static bool Carries(Actor a) { return GunKit.On && Enemy(a) && GameManager.instance != null && OwnMaps.Is(GameManager.instance.lastMapEntry); }
        static void Fresh() { if (!ReferenceEquals(match, GameModeBase.activeGameMode)) { match = GameModeBase.activeGameMode; given = marksmen = gunners = sidearms = quiets = close = kept = launchers = 0; } }
        // No army brings an anti-air launcher, so some of the enemy's launchers on our maps become the game's HYDRA, which looks like our Igla (Stinger.cs). null = he keeps his.
        public static Entry AntiAir(Actor a, Entry e)
        {
            if (e == null || e.type != Entry.LoadoutType.AntiArmor || Stinger.Is(e) || !Carries(a)) return null;
            Fresh(); if (!EnemyGunModel.AntiAir(launchers++)) return null;
            var hydra = Stinger.Entry; if (hydra != null) Plugin.Log.LogInfo("[Guns] enemy " + a.name + ": Igla for the " + e.name); return hydra;
        }
        // Which of our guns he gets for it; null = he keeps his.
        public static GunSpec For(Actor a, Entry e)
        {
            if (e == null || e.prefab == null || !Carries(a) ) return null;
            var w = e.prefab.GetComponent<Weapon>(); if (w == null || w.configuration == null) return null; var c = w.configuration;
            if (e.type == Entry.LoadoutType.AntiArmor && !Stinger.Is(e)) { Fresh(); if (EnemyGunModel.Wrecker(launchers) && GunKit.EntryOf(GunSpec.SHMEL) != null) { launchers++; return GunSpec.SHMEL; } }      // counted with the Igla's (AntiAir)
            bool primary = e.slot == WeaponManager.WeaponSlot.Primary, normal = e.type == Entry.LoadoutType.Normal, far = e.distance == Entry.Distance.Far || e.mainRole == Weapon.WeaponRole.Sniper;
            bool blast = c.projectilePrefab == null || c.projectilePrefab.GetComponent<ExplodingProjectile>() != null;
            if (GunKit.EntryOf(GunSpec.AK) != null && EnemyGunModel.Ordinary(primary, normal, far, c.auto, c.projectilesPerShot, c.ammo, c.loud, blast)) return EnemyGunModel.Close(given + gunners + close) && GunKit.EntryOf(GunSpec.SAIGA) != null ? GunSpec.SAIGA : EnemyGunModel.Belt(given + gunners + close) && GunKit.EntryOf(GunSpec.PKM) != null ? GunSpec.PKM : GunSpec.AK;
            if (GunKit.EntryOf(GunSpec.AK) != null && GunKit.EntryOf(GunSpec.PKM) != null && EnemyGunModel.Gunner(primary, normal, c.auto, c.projectilesPerShot, c.ammo, c.loud)) return GunSpec.PKM;
            if (GunKit.EntryOf(GunSpec.AK) != null && GunKit.EntryOf(GunSpec.SAIGA) != null && EnemyGunModel.Shotgun(primary, normal, c.projectilesPerShot, c.ammo, c.loud, blast)) return GunSpec.SAIGA;
            if (GunKit.EntryOf(GunSpec.AK) != null && GunKit.EntryOf(GunSpec.VAL) != null && EnemyGunModel.Quiet(primary, normal || e.type == Entry.LoadoutType.Stealth, far, c.auto, c.projectilesPerShot, c.ammo, c.loud, blast)) return GunSpec.VAL;
            if (GunKit.EntryOf(GunSpec.PM) != null && EnemyGunModel.Sidearm(e.slot == WeaponManager.WeaponSlot.Secondary, normal, c.auto, c.projectilesPerShot, c.ammo, c.loud, blast)) return GunSpec.PM;
            if (GunKit.EntryOf(GunSpec.Skorpion) != null && EnemyGunModel.MachinePistol(e.slot == WeaponManager.WeaponSlot.Secondary, normal, c.auto, c.projectilesPerShot, c.ammo, c.loud, blast)) return GunSpec.Skorpion;
            if (GunKit.EntryOf(GunSpec.AK) != null && GunKit.EntryOf(GunSpec.SVD) != null && EnemyGunModel.Marksman(primary, normal, far, c.projectilesPerShot, c.ammo, c.loud, blast)) return GunSpec.SVD;
            if (primary && kept++ < 10) Plugin.Log.LogInfo("[Guns] enemy " + a.name + " keeps the game's " + e.name + ": " + e.type + ", " + e.distance + ", " + e.mainRole + (c.auto ? ", auto" : "") + (c.loud ? "" : ", silenced") + (blast ? ", explodes" : "") + ", " + c.ammo + " rounds");
            return null;
        }
        // An enemy with our Dragunov: the game itself doesn't count it as a sniper's rifle, so he would see less far than before (Sight).
        public static bool Marksman(Actor a, Weapon w) { var e = w != null ? w.weaponEntry : null; return e != null && ReferenceEquals(e, GunKit.EntryOf(GunSpec.SVD)) && Carries(a); }
        // had: the game's gun he would have carried.
        public static void Give(Actor a, Weapon w, GunSpec gun, Entry had)
        {
            Fresh();
            bool far = gun == GunSpec.SVD, belt = gun == GunSpec.PKM, hush = gun == GunSpec.VAL, shells = gun == GunSpec.SAIGA;
            try
            {
                if (gun == GunSpec.SHMEL) { GunKit.DressEnemy(w, GunBuild.Parse(EnemyGunModel.WreckerBuild)); w.weaponEntry = GunKit.EntryOf(gun); EnemyShmel.Add(w, a); Plugin.Log.LogInfo("[Guns] enemy " + a.name + ": Shmel for the " + had.name); return; }
                if (gun == GunSpec.PM || gun == GunSpec.Skorpion) { var p = gun == GunSpec.PM ? EnemyGunModel.PickSidearm(sidearms) : EnemyGunModel.PickMachinePistol(sidearms); GunKit.DressEnemy(w, p); if (sidearms++ < 10) Plugin.Log.LogInfo("[Guns] enemy " + a.name + ": " + p + " for the " + had.name); return; }
                var b = far ? EnemyGunModel.PickMarksman(marksmen) : belt ? EnemyGunModel.PickGunner(gunners) : hush ? EnemyGunModel.PickQuiet(quiets) : shells ? EnemyGunModel.PickShotgun(close) : EnemyGunModel.Pick(given); GunKit.DressEnemy(w, b); if (far || belt || hush || shells) Uses(w, gun, had);
                if ((far ? marksmen++ : belt ? gunners++ : hush ? quiets++ : shells ? close++ : given++) < 10) Plugin.Log.LogInfo("[Guns] enemy " + a.name + ": " + b + (far || belt || hush || shells ? " for the " + had.name + ", fires from " + w.configuration.effectiveRange.ToString("0") + " m, a shot every " + w.configuration.cooldown.ToString("0.00") + " s" : ""));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Guns] enemy " + a.name + " keeps the game's own look: " + e); }
        }
        // It sits on the AK's prefab, whose settings tell the game's soldiers to fight close up. So how he uses it comes from the gun he had, and what it
        // is good against from the gun ours stands in for (he may have had one against vehicles). The PKM's is the GREASER, which tells nothing about it: there his own, and with the AS Val and the Saiga-12 too.
        static void Uses(Weapon w, GunSpec gun, Entry had)
        {
            var c = w.configuration; var his = had.prefab.GetComponent<Weapon>().configuration; bool far = gun == GunSpec.SVD; var real = far ? GunKit.EntryOf(gun).prefab.GetComponent<Weapon>().configuration : his;
            w.weaponEntry = GunKit.EntryOf(gun);
            c.effectiveRange = EnemyGunModel.Range(gun.Shots.Reach, his.effectiveRange); c.cooldown = far ? EnemyGunModel.Pause(c.cooldown, his.cooldown) : gun == GunSpec.SAIGA ? EnemyGunModel.Slower(c.cooldown, his.cooldown) : EnemyGunModel.Pace(c.cooldown, his.cooldown);
            c.aiAllowedAimSpread = his.aiAllowedAimSpread; c.aiAimSwing = his.aiAimSwing; c.haltStrategy = his.haltStrategy;
            c.diffInfantry = his.diffInfantry; c.diffInfantryGroup = his.diffInfantryGroup; c.diffGroundVehicles = his.diffGroundVehicles; c.diffAir = his.diffAir; c.diffAirFastMover = his.diffAirFastMover;
            c.effInfantry = real.effInfantry; c.effInfantryGroup = real.effInfantryGroup; c.effUnarmored = real.effUnarmored; c.effArmored = real.effArmored; c.effAir = real.effAir; c.effAirFastMover = real.effAirFastMover;
        }
    }
}
