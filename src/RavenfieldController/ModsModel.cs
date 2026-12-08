// MODS section rules (v0.65, boards Mods 1-4). Pure: ModsView turns the game's ModInformation into ModRow.
// v0.65.0: rows, search, sort & filter, ALL / ON / OFF / PROBLEMS chips, the lines on rows and in the details.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    public class ModRow
    {
        public string Name = "", Desc = "";
        public bool Workshop, On, Loaded, Error, Downloading;
        public int Maps, Weapons, Vehicles, Skins, Mutators, Campaigns;
        public bool GameContent;         // has weapons / vehicles / skins / mutators (needs a content reload)
        public System.DateTime? Added;
        public int Order;
        public string Key = "";          // the game's save key for on/off (v0.65.3 changes waiting for a reload)
    }

    public enum ModSort { Name, Newest, OnFirst }

    public class ModFilter
    {
        public ModSort Sort = ModSort.Name;
        public string Source = "";    // "", "workshop", "local"
        public string Adds = "";      // "", "maps", "weapons", "vehicles", "skins", "mutators", "campaigns"
        public int Count => (Source.Length > 0 ? 1 : 0) + (Adds.Length > 0 ? 1 : 0);

        public string Write()
        {
            var p = new List<string>();
            if (Sort != ModSort.Name) p.Add("sort=" + Sort);
            if (Source.Length > 0) p.Add("source=" + Source);
            if (Adds.Length > 0) p.Add("adds=" + Adds);
            return string.Join(";", p.ToArray());
        }

        public static ModFilter Read(string s)
        {
            var f = new ModFilter();
            if (string.IsNullOrEmpty(s)) return f;
            foreach (var part in s.Split(';'))
            {
                int i = part.IndexOf('=');
                if (i <= 0) continue;
                string k = part.Substring(0, i).Trim(), v = part.Substring(i + 1).Trim();
                if (k == "sort") { ModSort ms; if (Enum.TryParse(v, out ms)) f.Sort = ms; }
                else if (k == "source" && Array.IndexOf(ModFind.Sources, v) > 0) f.Source = v;
                else if (k == "adds" && Array.IndexOf(ModFind.AddsChoices, v) > 0) f.Adds = v;
            }
            return f;
        }
    }

    public static class ModFind
    {
        public static readonly string[] Chips = { "ALL", "ON", "OFF", "PROBLEMS" };
        public static readonly string[] Sources = { "", "workshop", "local" };
        public static readonly string[] AddsChoices = { "", "maps", "weapons", "vehicles", "skins", "mutators", "campaigns" };

        public static bool Problem(ModRow r) => r.Error;

        public static List<ModRow> Apply(IEnumerable<ModRow> rows, string search, int chip, ModFilter f)
        {
            var hits = rows.Where(r => FindText.Hit(search, r.Name, r.Desc)
                && (chip != 1 || (r.On && !Problem(r))) && (chip != 2 || !r.On) && (chip != 3 || Problem(r))
                && (f.Source != "workshop" || r.Workshop) && (f.Source != "local" || !r.Workshop)
                && Adds(r, f.Adds)).ToList();
            IOrderedEnumerable<ModRow> o;
            switch (f.Sort)
            {
                case ModSort.Newest: o = hits.OrderByDescending(r => r.Added ?? System.DateTime.MinValue); break;
                case ModSort.OnFirst: o = hits.OrderBy(r => r.On ? 0 : 1); break;
                default: o = hits.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase); break;
            }
            return o.ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Order).ToList();
        }

        static bool Adds(ModRow r, string a)
        {
            switch (a)
            {
                case "maps": return r.Maps > 0;
                case "weapons": return r.Weapons > 0;
                case "vehicles": return r.Vehicles > 0;
                case "skins": return r.Skins > 0;
                case "mutators": return r.Mutators > 0;
                case "campaigns": return r.Campaigns > 0;
                default: return true;
            }
        }

        public static string State(ModRow r) => r.Downloading ? "DOWNLOADING" : r.Error ? "PROBLEM" : r.On ? "ON" : "OFF";

        static string N(int n, string one, string many) => n + " " + (n == 1 ? one : many);

        // "4 maps, 18 weapons, 3 skins". Only what the game knows: maps from the mod's files; the rest once loaded.
        public static string Contents(ModRow r)
        {
            var p = new List<string>();
            if (r.Maps > 0) p.Add(N(r.Maps, "map", "maps"));
            if (r.Weapons > 0) p.Add(N(r.Weapons, "weapon", "weapons"));
            if (r.Vehicles > 0) p.Add(N(r.Vehicles, "vehicle", "vehicles"));
            if (r.Skins > 0) p.Add(N(r.Skins, "skin", "skins"));
            if (r.Mutators > 0) p.Add(N(r.Mutators, "mutator", "mutators"));
            if (r.Campaigns > 0) p.Add(N(r.Campaigns, "campaign", "campaigns"));
            return string.Join(", ", p.ToArray());
        }

        public static string Source(ModRow r) => r.Workshop ? "Workshop" : "Local mod";

        public static string Line(ModRow r)
        {
            if (r.Downloading) return Source(r) + "  ·  downloading";
            if (r.Error) return Source(r) + "  ·  couldn't be loaded";
            string c = Contents(r);
            if (r.GameContent && !r.Loaded) c = c.Length > 0 ? c + "  ·  more after it's loaded" : "adds game content, shown after it's loaded";
            return c.Length > 0 ? Source(r) + "  ·  " + c : Source(r);
        }

        public static string Status(ModRow r)
        {
            if (r.Downloading) return "Downloading from the Workshop";
            if (r.Error) return "Problem  ·  the game couldn't load it";
            if (!r.On) return "Off";
            return r.Loaded || !r.GameContent ? "On  ·  loaded" : "On  ·  not loaded yet";
        }

        public static string Date(System.DateTime d) => d.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        // "24 mods  ·  21 on  ·  2 off  ·  1 problem", with "6 of 24 mods" and what narrows it when filtered.
        public static string CountLine(int shown, IList<ModRow> all, string active)
        {
            int on = all.Count(r => r.On && !Problem(r)), off = all.Count(r => !r.On), bad = all.Count(Problem);
            string s = (shown == all.Count ? N(all.Count, "mod", "mods") : shown + " of " + N(all.Count, "mod", "mods"))
                + "  ·  " + on + " on  ·  " + off + " off" + (bad > 0 ? "  ·  " + N(bad, "problem", "problems") : "");
            return string.IsNullOrEmpty(active) ? s : s + "  ·  " + active;
        }

        public static string SortName(ModSort s) => s == ModSort.Newest ? "Newest first" : s == ModSort.OnFirst ? "On first" : "Name A–Z";
        public static string SourceName(string s) => s == "workshop" ? "Workshop" : s == "local" ? "Local mods" : "All";
        public static string AddsName(string a) => a == "" ? "Anything" : char.ToUpperInvariant(a[0]) + a.Substring(1);

        public static string ActiveLine(string search, int chip, ModFilter f)
        {
            var p = new List<string>();
            if (!FindText.Empty(search)) p.Add("Search: " + search.Trim());
            if (chip > 0) p.Add("Showing: " + Chips[chip].ToLowerInvariant());
            if (f.Source.Length > 0) p.Add("Source: " + SourceName(f.Source));
            if (f.Adds.Length > 0) p.Add("Adds: " + AddsName(f.Adds).ToLowerInvariant());
            return string.Join("  ·  ", p.ToArray());
        }

        public static string EmptyTitle(IList<ModRow> all) => all.Count == 0 ? "No mods installed" : "No mods match";
        public static string EmptyHint(IList<ModRow> all) => all.Count == 0
            ? "Subscribe to mods on the Steam Workshop (WORKSHOP in this list), then restart the game."
            : "X changes the search, Y the filters, LT / RT what is shown. View clears them all.";

        // What A does on a row.
        public static string Action(ModRow r) => r.Downloading ? "Wait" : r.On ? "Turn off" : "Turn on";
    }
}

namespace RavenfieldController
{
    // v0.65.3 (board Mods 2): mods turned on or off since content last loaded. Only mods with game content
    // (weapons, vehicles, skins, mutators) count: maps-only mods apply straight away. Turning a mod back undoes
    // its change. Kept across screens until content reloads (StartupPatches -> Clear).
    public class ModChanges
    {
        readonly HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
        public bool Asked;            // "Reload now?" was answered for this set of changes

        public int Count => keys.Count;
        public bool Has(string key) => key != null && keys.Contains(key);

        public void Toggle(string key, bool gameContent)
        {
            if (key == null || !gameContent) return;
            if (!keys.Remove(key)) keys.Add(key);
            Asked = false;
        }

        public void Clear() { keys.Clear(); Asked = false; }

        // Leaving MODS asks once per set of changes; Later keeps them waiting (the game's behavior today).
        public bool ShouldAsk => keys.Count > 0 && !Asked;

        public static string BarTitle(int n) => n == 1 ? "1 change needs a content reload" : n + " changes need a content reload";
        public const string BarHint = "Weapons, vehicles and skins change after reloading. Maps update straight away.";
        public const string AskTitle = "Reload content now?";
        public static string AskText(int n)
            => n == 1 ? "You turned 1 mod on or off. Until content reloads, its weapons, vehicles and skins stay as they were."
                      : "You turned " + n + " mods on or off. Until content reloads, their weapons, vehicles and skins stay as they were.";
        public const string ReloadNow = "Reload now  ·  shows the loading screen, about as long as at startup";
        public const string Later = "Later  ·  changes apply next time content reloads or the game starts";
        public const string RowTag = "• changed";

        // Details "Status" for a mod waiting on a reload.
        public static string Status(ModRow r, bool changed)
        {
            if (!changed || r.Downloading || r.Error) return ModFind.Status(r);
            return r.On ? "On  ·  loads when content reloads" : "Off  ·  still loaded until content reloads";
        }
    }
}
