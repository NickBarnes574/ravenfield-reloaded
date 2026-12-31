// Small fixes for bugs in the game's own code (EA41).
using HarmonyLib;

namespace RavenfieldController
{
    // A soldier who is still noticing an enemy keeps noticing for 0.25 s after he last saw him. If the enemy goes down in
    // that time, the target is already gone when OnDetectedEnemy asks for a better weapon, and the game throws a
    // NullReferenceException: in GetWeaponEffectivenessAgainstTarget with a weapon in hand, in SwitchToEffectiveWeapon
    // without one (passengers). Without a target there is nothing to switch for. Both go through this check first.
    [HarmonyPatch(typeof(AiActorController), "ShouldSwitchWeaponForTarget")]
    internal static class NoTargetWeaponSwitchPatch
    {
        static bool Prefix(AiActorController __instance, ref bool __result)
        {
            if (__instance.target != null) return true;
            __result = false;
            return false;
        }
    }

    // VehicleDestructibleHitbox has an Awake of its own, so Destructible's never runs for it and its onDeath stays null. The moment
    // such a vehicle part breaks, the game throws at the end of Die, and the rest of that shot's hit is lost (seen twice, 31 Dec 2026).
    [HarmonyPatch(typeof(Destructible), "Die")]
    internal static class VehiclePartEventPatch
    {
        static void Prefix(Destructible __instance)
        {
            if (__instance.onDeath == null) __instance.onDeath = Lua.RavenscriptManager.events.CreateEvent<DamageInfo>();
        }
    }
}
