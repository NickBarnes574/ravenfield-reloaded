// Small mistakes of the game itself, put right where they would spoil a match.
using HarmonyLib;

namespace RavenfieldController
{
    internal static class GameFixes
    {
        internal static class Patches
        {
            // VehicleDestructibleHitbox has an Awake of its own, so Destructible's never runs for it and its onDeath stays null. The moment
            // such a vehicle part breaks, the game throws at the end of Die, and the rest of that shot's hit is lost (seen twice, 31 Dec 2026).
            [HarmonyPatch(typeof(Destructible), "Die")]
            [HarmonyPrefix]
            static void Prepare(Destructible __instance)
            {
                if (__instance.onDeath == null) __instance.onDeath = RavenscriptManager.events.CreateEvent<DamageInfo>();
            }
        }
    }
}
