// Builds the weapon / seat / squad wheels from the game's live state.
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Wheels
    {
        public static bool CanOpen()
        {
            var actor = LocalPlayer.actor;
            if (actor == null || actor.dead || LocalPlayer.controller == null) return false;
            if (LoadoutUi.IsOpen() || StrategyUi.IsOpen() || IngameMenuUi.IsOpen() || Options.IsOpen()) return false;
            return true;
        }

        static string Clean(string name) => string.IsNullOrEmpty(name) ? "" : name.Replace("(Clone)", "").Trim();

        static string WeaponName(Weapon w)
        {
            if (w == null) return "";
            if (!string.IsNullOrEmpty(w.displayName)) return w.displayName;
            return Clean(w.gameObject.name);
        }

        public static void BuildWeaponWheel(Wheel wheel)
        {
            var actor = LocalPlayer.actor;
            var items = new List<WheelItem>();
            if (actor.IsSeated() && actor.seat.vehicle != null)
            {
                var seats = actor.seat.vehicle.seats;
                for (int i = 0; i < seats.Count; i++)
                {
                    int idx = i;
                    var seat = seats[i];
                    string label = Clean(seat.gameObject.name);
                    if (string.IsNullOrEmpty(label)) label = "Seat " + (i + 1);
                    string detail = seat == actor.seat ? "You are here" : seat.IsOccupied() ? "Swap with occupant" : "Move to seat " + (i + 1);
                    items.Add(new WheelItem(label, () => actor.SwitchSeat(idx, true), detail));
                }
                wheel.Open("SEATS", items);
                return;
            }
            for (int i = 0; i < actor.weapons.Length; i++)
            {
                var w = actor.weapons[i];
                if (w == null) continue;
                int slot = i;
                string detail = w == actor.activeWeapon ? "Equipped: switch fire mode" : i == ExtraSlots.GrenadeSlot ? "Grenade slot" : i == ExtraSlots.BinocularSlot ? "Binoculars slot" : "Slot " + (i + 1);
                items.Add(new WheelItem(WeaponName(w), () => actor.SwitchWeapon(slot), detail));
            }
            wheel.Open("WEAPONS", items);
        }

        public static void BuildSquadWheel(Wheel wheel)
        {
            var ctrl = LocalPlayer.controller;
            var actor = LocalPlayer.actor;
            var squad = ctrl.playerSquad;
            bool hasSquad = squad != null && squad.members.Count > 1;
            var items = new List<WheelItem>();

            items.Add(new WheelItem("Go here", () => Call(ctrl, "IssueSquadRaycastOrder"), "Move to where you're aiming") { Enabled = hasSquad });
            items.Add(new WheelItem("Follow me", () => ctrl.SquadOrderRegroup(), "Regroup on you") { Enabled = hasSquad });
            items.Add(new WheelItem("Recruit", () =>
            {
                if ((bool)Call(ctrl, "CallToSquad")) Call(ctrl, "PlayCallAnimation");
            }, "Add the soldier you're aiming at"));

            if (squad != null)
            {
                bool holding = squad.engagementRule == Squad.EngagementRule.HoldFire;
                items.Add(new WheelItem(holding ? "Fire at will" : "Hold fire",
                    () => squad.engagementRule = holding ? Squad.EngagementRule.FireAtWill : Squad.EngagementRule.HoldFire,
                    holding ? "Squad is holding fire" : "Squad stops shooting") { Enabled = hasSquad });
            }

            if (actor.IsSeated() && actor.seat.vehicle != null)
            {
                var v = actor.seat.vehicle;
                items.Add(new WheelItem("Get in", () => ctrl.SquadOrderEnterVehicle(v), "Squad boards your vehicle") { Enabled = hasSquad });
            }
            else if (squad != null && squad.squadVehicle != null)
            {
                var v = squad.squadVehicle;
                items.Add(new WheelItem("Get out", () => ctrl.SquadOrderExitVehicle(v), "Squad leaves its vehicle") { Enabled = hasSquad });
            }

            items.Add(new WheelItem("Squad map", () => StrategyUi.Show(), "Open the strategy map"));
            wheel.Open("SQUAD", items);
        }

        static object Call(object target, string method) => AccessTools.Method(target.GetType(), method).Invoke(target, null);
    }
}
