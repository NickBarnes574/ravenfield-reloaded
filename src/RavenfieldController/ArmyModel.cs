// Army customization rules (v0.64, boards Army 1-4). Pure: TeamEditor turns the game's vehicles into
// these rows. v0.64.0: the VEHICLES tab on the browser layout (slot counts, X search, details lines).
// v0.64.1: MADE FOR THIS SLOT / ALL VEHICLES (any vehicle in any vehicle slot, any turret in any turret slot).
// v0.64.2: TEAM FILES (.rtc): rows, sort, what loads, what was skipped, save names.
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
        public static string CountLine(string slot, bool turret, int on, int shown, int total, string search, bool all = false)
        {
            string noun = turret ? (total == 1 ? "turret" : "turrets") : (total == 1 ? "vehicle" : "vehicles");
            string s = (slot ?? "").ToUpperInvariant() + "  ·  " + on + " on  ·  " + (shown == total ? total + " " + noun : shown + " of " + total + " " + noun);
            if (all) s += "  ·  " + (turret ? "All turrets" : "All vehicles");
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

    public enum VehKind { Ground, Helicopter, Plane, Boat, Turret }

    // v0.64.1 (board Army 2): which vehicles a slot can show, and what putting one in another type's slot means.
    public static class VehicleSlots
    {
        public static readonly string[] Views = { "MADE FOR THIS SLOT", "ALL VEHICLES" };
        public static readonly string[] TurretViews = { "MADE FOR THIS SLOT", "ALL TURRETS" };

        public static string[] ViewsFor(bool turret) => turret ? TurretViews : Views;

        // The game never mixes vehicles and turrets; within each group any type goes in any slot.
        public static bool CanGo(VehKind slot, VehKind madeFor) => (slot == VehKind.Turret) == (madeFor == VehKind.Turret);

        // Card tag: short type names so the pill fits a card at the smallest type size.
        public static string Tag(string madeFor) => "MADE FOR: " + Short(madeFor).ToUpperInvariant();

        public static string Short(string slot)
        {
            switch ((slot ?? "").ToLowerInvariant())
            {
                case "armed light vehicle": return "Armed light";
                case "attack helicopter": return "Attack heli";
                case "transport helicopter": return "Transport heli";
                case "machine gun turret": return "MG turret";
                case "anti-tank turret": return "AT turret";
                case "anti-air turret": return "AA turret";
                default: return slot ?? "";
            }
        }

        public static string A(string noun)
        {
            noun = (noun ?? "").Trim();
            if (noun.Length == 0) return noun;
            return ("aeiouAEIOU".IndexOf(noun[0]) >= 0 ? "an " : "a ") + (noun.Length > 1 && char.IsUpper(noun[1]) ? noun : noun.ToLowerInvariant());
        }

        // Plain words for the details pane. Null when the vehicle is in its own slot.
        public static string Note(string slot, VehKind slotKind, string madeFor, VehKind madeKind)
        {
            if (string.Equals(slot, madeFor, StringComparison.OrdinalIgnoreCase)) return null;
            string s = "Made for " + A(madeFor) + ". It spawns where maps place " + A(slot) + ".";
            if (madeKind == VehKind.Turret) return s + " Only the weapon differs.";
            if (madeKind == slotKind) return s;
            if (madeKind == VehKind.Boat) return s + " A boat placed on land can't move.";
            if (slotKind == VehKind.Boat) return s + " A land vehicle or aircraft placed on water may sink or get stuck.";
            if (madeKind == VehKind.Plane) return s + " A plane may not have room to take off there.";
            if (madeKind == VehKind.Helicopter) return s + " A helicopter there sits on the ground until a pilot takes it.";
            return s + " Maps place these on helipads and runways, so it may have to drive off first.";
        }

        // "Attack helicopter (Common), Tank (Rare)": the other slots this vehicle is already on in.
        public static string AlsoIn(IEnumerable<KeyValuePair<string, int>> slots)
        {
            var l = slots.Select(kv => kv.Key + " (" + (kv.Value == 0 ? "Common" : kv.Value == 1 ? "Uncommon" : "Rare") + ")").ToArray();
            return l.Length == 0 ? "" : string.Join(", ", l);
        }

        // ALL VEHICLES order: the slot's own vehicles first, then the others by slot, each in the game's order.
        public static int SortKey(int madeForSlot, int ownSlot, int order) => (madeForSlot == ownSlot ? 0 : 1 + (madeForSlot < 0 ? 99 : madeForSlot)) * 10000 + order;
    }

    // ---------- team files (.rtc), v0.64.2 board Army 3 ----------
    public class TeamFileRow
    {
        public string Name = "";
        public int Index = -1;          // index in the screen's file list; -1 = the built-in default team
        public bool Builtin;            // "Default Eagle" / "Default Raven"
        public string Mod = "";         // from a mod: its title
        public System.DateTime? Saved;
        public bool Own;                // in the player's own config folder: can be renamed / deleted
    }

    public enum TeamPart { Whole, Skin, Weapons, Vehicles }

    public static class TeamFiles
    {
        public static readonly TeamPart[] Parts = { TeamPart.Whole, TeamPart.Skin, TeamPart.Weapons, TeamPart.Vehicles };

        // The default team stays on top (when it matches); the rest newest first or by name.
        public static List<TeamFileRow> Apply(IEnumerable<TeamFileRow> rows, string search, bool newest)
        {
            var hits = rows.Where(r => FindText.Hit(search, r.Name, r.Mod)).ToList();
            var rest = hits.Where(r => !r.Builtin);
            rest = newest ? rest.OrderByDescending(r => r.Saved ?? System.DateTime.MinValue).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                          : rest.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase);
            return hits.Where(r => r.Builtin).Concat(rest).ToList();
        }

        public static string DefaultName(int team) => team == 0 ? "Default Eagle" : "Default Raven";

        public static string Line(TeamFileRow r)
        {
            if (r.Builtin) return "Official team  ·  built in";
            if (!string.IsNullOrEmpty(r.Mod)) return "From mod: " + r.Mod;
            return (r.Saved.HasValue ? "Saved " + PresetFind.Date(r.Saved.Value) : "Saved file") + (r.Own ? "  ·  your file" : "");
        }

        public static string CountLine(int shown, int total, string search)
        {
            string noun = total == 1 ? " team file" : " team files";
            if (shown == 0 && !FindText.Empty(search)) return "No team files match \"" + search.Trim() + "\"  ·  X: change the search";
            return shown == total ? total + noun : shown + " of " + total + noun + "  ·  Search: " + (search ?? "").Trim();
        }

        public static string PartLabel(TeamPart p) =>
            p == TeamPart.Whole ? "Whole team" : p == TeamPart.Skin ? "Skin only" : p == TeamPart.Weapons ? "Weapons only" : "Vehicles only";

        public static string PartWhat(TeamPart p) =>
            p == TeamPart.Whole ? "Name, color, skin, weapons and vehicles" : p == TeamPart.Skin ? "Keeps the name, color, weapons and vehicles"
            : p == TeamPart.Weapons ? "Replaces the weapons, keeps the rest" : "Replaces the vehicles and turrets, keeps the rest";

        public static string LoadHeading(string file, string team) => "Load " + file + " into " + team;

        // What the file holds, for the side panel. Counts come from the file itself.
        public static string Contents(string teamName, string skin, int weapons, int vehicles, int turrets)
        {
            return "Team name  " + (string.IsNullOrEmpty(teamName) ? "(none)" : teamName) + "\n"
                 + "Skin  " + (string.IsNullOrEmpty(skin) ? "Default" : skin) + "\n"
                 + "Weapons  " + weapons + "\n"
                 + "Vehicles  " + vehicles + (turrets > 0 ? "  ·  Turrets  " + turrets : "");
        }

        // After loading: what the file named but this game doesn't have (a mod that isn't installed).
        public static string Skipped(IList<string> weapons, IList<string> vehicles)
        {
            int n = (weapons == null ? 0 : weapons.Count) + (vehicles == null ? 0 : vehicles.Count);
            if (n == 0) return null;
            var names = (weapons ?? new string[0]).Concat(vehicles ?? new string[0]).Distinct().ToList();
            string list = string.Join(", ", names.Take(6).ToArray()) + (names.Count > 6 ? " and " + (names.Count - 6) + " more" : "");
            return n + (n == 1 ? " item wasn't" : " items weren't") + " found (mod not installed?): " + list;
        }

        // IDENTITY row value: which file the team came from, and whether it changed since.
        public static string Status(string loaded, bool changed)
        {
            if (string.IsNullOrEmpty(loaded)) return changed ? "None  ·  not saved" : "None";
            return loaded + (changed ? "  ·  changed" : "");
        }

        // v0.64.3 (board Army 4): IDENTITY summary of what the team has.
        public static string Summary(string skin, int weapons, int weaponsFromMods, int vehicles, int slotsFilled, int slotsTotal)
        {
            return "Skin  " + (string.IsNullOrEmpty(skin) ? "Default" : skin) + "\n"
                 + "Weapons  " + weapons + " on" + (weaponsFromMods > 0 ? " (" + weaponsFromMods + " from mods)" : "") + "\n"
                 + "Vehicles  " + vehicles + " on in " + slotsFilled + " of " + slotsTotal + " slots";
        }

        // ARMIES team card: the team file it came from, then what it has.
        public static string CardLine(string loaded, bool changed, int weapons, int vehicles)
        {
            string s = weapons + " weapons  ·  " + vehicles + " vehicles and turrets  ·  A to edit";
            return string.IsNullOrEmpty(loaded) ? s : Status(loaded, changed) + "  ·  " + s;
        }

        // Suggested save name: the file it came from, else the team's name in Title case.
        public static string SuggestName(string loaded, string teamName)
        {
            if (!string.IsNullOrEmpty(loaded)) return loaded;
            var t = PresetFind.CleanName(teamName ?? "");
            if (t.Length == 0) return "My team";
            return string.Join(" ", t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(w => w.Length > 1 ? char.ToUpperInvariant(w[0]) + w.Substring(1).ToLowerInvariant() : w.ToUpperInvariant()).ToArray());
        }
    }
}
