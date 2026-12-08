// Army customization rules (v0.64, boards Army 1-4). Pure: TeamEditor turns the game's vehicles into
// these rows. v0.64.0: the VEHICLES tab on the browser layout (slot counts, X search, details lines).
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    public class VehRow
    {
        public string Name = "", Mod = "";
        public bool Official = true, On;
        public int Tier;     // 0 common, 1 uncommon, 2 rare (the game's RarityTier order)
        public int Order;    // the game's order: official default first, then unlocks, then mods
    }

    public static class VehicleFind
    {
        public static readonly string[] Tiers = { "COMMON", "UNCOMMON", "RARE" };

        // Search hits the name and the mod's title; the game's order is kept.
        public static List<VehRow> Apply(IEnumerable<VehRow> rows, string search) =>
            rows.Where(r => FindText.Hit(search, r.Name, r.Mod)).OrderBy(r => r.Order).ToList();

        public static string Source(VehRow r) => r.Official ? "Official" : (string.IsNullOrEmpty(r.Mod) ? "Mod" : r.Mod);

        // Slot list: how many are on. An empty slot says what that means.
        public static string SlotCount(int on) => on <= 0 ? "0 on  ·  none spawn" : on + " on";

        // "TANK  ·  3 on  ·  5 vehicles", "TANK  ·  3 on  ·  2 of 5 vehicles  ·  Search: abr".
        public static string CountLine(string slot, bool turret, int on, int shown, int total, string search)
        {
            string noun = turret ? (total == 1 ? "turret" : "turrets") : (total == 1 ? "vehicle" : "vehicles");
            string s = (slot ?? "").ToUpperInvariant() + "  ·  " + on + " on  ·  " + (shown == total ? total + " " + noun : shown + " of " + total + " " + noun);
            return FindText.Empty(search) ? s : s + "  ·  Search: " + search.Trim();
        }

        public static string Pill(bool on, int tier) => on ? Tiers[Clamp(tier)] : "OFF";

        public static string Spawns(bool on, int tier, string team)
        {
            if (!on) return "Off  ·  won't spawn for " + team;
            int t = Clamp(tier);
            return (t == 0 ? "Common" : t == 1 ? "Uncommon" : "Rare") + "  ·  " + (t == 0 ? "spawns normally" : t == 1 ? "spawns less often" : "spawns rarely");
        }

        // A / R3 on an off vehicle turns it on as common; R3 on an on vehicle steps common > uncommon > rare > common.
        public static int NextTier(bool on, int tier) => on ? (Clamp(tier) + 1) % 3 : 0;

        public static string EmptyTitle(string search, string slot) => "No vehicles in " + slot + " match \"" + (search ?? "").Trim() + "\"";
        public const string EmptyHint = "X changes the search. Other slots keep it while it is set.";

        // View menu: with a search the bulk actions only touch what is shown, and say so.
        public static string BulkOn(string slot, int shown, bool searching) => searching ? "Turn on the " + shown + " shown" : "Turn on everything in " + slot;
        public static string BulkOff(string slot, int shown, bool searching) => searching ? "Turn off the " + shown + " shown" : "Turn off everything in " + slot;

        static int Clamp(int t) => t < 0 ? 0 : t > 2 ? 2 : t;
    }
}
