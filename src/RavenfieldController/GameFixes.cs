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
}
