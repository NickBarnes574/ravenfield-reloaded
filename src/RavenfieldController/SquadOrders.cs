// The squad's current order, recorded once from the game's own order calls (v0.58). The tactical map, the
// HUD squad panel and the squad wheel all read it here, so an order given anywhere (game keys, the squad
// wheel, the tactical map, the stock strategy map) shows the same everywhere. The game stays authoritative
// for whether the squad is following, moving or holding (IngameUI.GetPlayerOrderState).
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class SquadOrders
    {
        public static OrderKind Kind = OrderKind.None;
        public static Vector3 Target;
        public static string Name = "";
        public static SpawnPoint Point;
        public static Vehicle Vehicle;
        public static float At = -1f;
        public static int Serial;          // bumps on every new order (UI refresh)

        static Squad squad;

        public static void Set(OrderKind k, Vector3 target, string name, SpawnPoint point = null, Vehicle vehicle = null)
        {
            Kind = k; Target = target; Name = name ?? ""; Point = point; Vehicle = vehicle; At = Time.time; Serial++;
        }

        // 0 Follow, 1 Goto, 2 Hold (IngameUI.PlayerOrderState); -1 = no squad.
        public static int GameState()
        {
            var sq = LocalPlayer.controller != null ? LocalPlayer.controller.playerSquad : null;
            if (sq != squad) { squad = sq; Kind = OrderKind.None; Serial++; }   // new squad (respawn, new match)
            if (sq == null) return -1;
            try { return (int)IngameUI.GetPlayerOrderState(sq); } catch { return -1; }
        }

        // Where the order points now (a vehicle or flag moves or stays where it is).
        public static Vector3 Where()
        {
            if (Vehicle != null && !Vehicle.dead) return Vehicle.transform.position;
            if (Point != null) return Point.transform.position;
            return Target;
        }

        public static string FlagName(SpawnPoint sp)
        {
            if (sp == null) return "";
            return WheelModel.FlagName(Screens.LetterOf(sp), sp.shortName);
        }
    }

    [HarmonyPatch]
    internal static class SquadOrderPatches
    {
        [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.SquadOrderGoto))]
        [HarmonyPostfix]
        static void Goto(Vector3 point) => SquadOrders.Set(OrderKind.Move, point, "");

        [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.SquadOrderAttack))]
        [HarmonyPostfix]
        static void Attack(SpawnPoint point) { if (point != null) SquadOrders.Set(OrderKind.Capture, point.transform.position, SquadOrders.FlagName(point), point); }

        [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.SquadOrderDefend))]
        [HarmonyPostfix]
        static void Defend(SpawnPoint point) { if (point != null) SquadOrders.Set(OrderKind.Defend, point.transform.position, SquadOrders.FlagName(point), point); }

        [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.SquadOrderEnterVehicle))]
        [HarmonyPostfix]
        static void Enter(Vehicle vehicle) { if (vehicle != null) SquadOrders.Set(OrderKind.Board, vehicle.transform.position, Tactical.VehicleName(vehicle), null, vehicle); }

        [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.SquadOrderRegroup))]
        [HarmonyPostfix]
        static void Regroup() => SquadOrders.Set(OrderKind.Follow, Vector3.zero, "");
    }
}
