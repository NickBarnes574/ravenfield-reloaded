// Search / sort / filter rules for game configuration presets, mutators and team skins (v0.63.2, boards
// Find 1-3). Pure: the screens turn the game's objects into these rows. Same conventions as MapQuery.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    public static class FindText
    {
        // Every word must be found (case-insensitive, anywhere) in one of the fields.
        public static bool Hit(string search, params string[] fields)
        {
            if (string.IsNullOrEmpty(search) || search.Trim().Length == 0) return true;
            foreach (var w in search.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                bool any = false;
                foreach (var f in fields) if (!string.IsNullOrEmpty(f) && f.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) { any = true; break; }
                if (!any) return false;
            }
            return true;
        }

        public static bool Empty(string s) => string.IsNullOrEmpty(s) || s.Trim().Length == 0;

        public static string Step(string[] choices, string cur, int dir)
        {
            int i = Array.IndexOf(choices, cur);
            if (i < 0) i = 0;
            return choices[((i + dir) % choices.Length + choices.Length) % choices.Length];
        }

        public static string[] WithMods(IEnumerable<string> modTitles)
        {
            var l = new List<string> { "", "official", "mods" };
            l.AddRange(modTitles.Where(t => !string.IsNullOrEmpty(t)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t, StringComparer.OrdinalIgnoreCase));
            return l.ToArray();
        }

        public static bool SourcePasses(string source, bool official, string mod)
        {
            if (source == "official") return official;
            if (source == "mods") return !official;
            if (!string.IsNullOrEmpty(source)) return !official && string.Equals(mod, source, StringComparison.OrdinalIgnoreCase);
            return true;
        }
    }

    // ---------- game configuration presets (.rgc files) ----------
    public class PresetRow
    {
        public string Name = "";
        public int Option;              // index in the game's preset list (0 = Vanilla / DEFAULT)
        public bool Builtin;            // Vanilla
        public string Mod = "";         // from a mod: its title
        public System.DateTime? Saved;         // file time; null when unknown
        public bool Own;                // in the player's own config folder: can be renamed / deleted
    }

    public static class PresetFind
    {
        // Vanilla stays on top (when it matches); the rest newest first or by name.
        public static List<PresetRow> Apply(IEnumerable<PresetRow> rows, string search, bool newest)
        {
            var hits = rows.Where(r => FindText.Hit(search, r.Builtin ? "Vanilla" : r.Name, r.Mod)).ToList();
            var top = hits.Where(r => r.Builtin);
            var rest = hits.Where(r => !r.Builtin);
            rest = newest ? rest.OrderByDescending(r => r.Saved ?? System.DateTime.MinValue).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                          : rest.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase);
            return top.Concat(rest).ToList();
        }

        public static string Line(PresetRow r)
        {
            if (r.Builtin) return "Official teams, no mutators  ·  built in";
            if (!string.IsNullOrEmpty(r.Mod)) return "From mod: " + r.Mod;
            return (r.Saved.HasValue ? "Saved " + Date(r.Saved.Value) : "Saved file") + (r.Own ? "  ·  your file" : "");
        }

        public static string Date(System.DateTime d) => d.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        public static string Stamp(System.DateTime d) => d.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
        public static string SortName(bool newest) => newest ? "Newest first" : "Name A–Z";

        // A new file name: letters, digits, spaces and - _ ( ) only; "" when nothing usable is left.
        public static string CleanName(string s)
        {
            if (s == null) return "";
            var chars = s.Trim().Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '(' || c == ')').ToArray();
            return new string(chars).Trim();
        }
    }

    // ---------- mutators ----------
    public enum MutSort { Default, Name, OnFirst }

    public class MutRow
    {
        public string Name = "", Desc = "", Mod = "";
        public bool Official, On, HasSettings;
        public int Order;
    }

    public class MutFilter
    {
        public MutSort Sort = MutSort.Default;
        public string Source = "";    // "", "official", "mods", a mod title
        public string State = "";     // "", "on", "off"
        public string Settings = "";  // "", "yes"
        public int Count => new[] { Source, State, Settings }.Count(s => s.Length > 0);

        public string Write()
        {
            var p = new List<string>();
            if (Sort != MutSort.Default) p.Add("sort=" + Sort);
            if (Source.Length > 0) p.Add("source=" + Source.Replace(";", "").Replace("=", ""));
            if (State.Length > 0) p.Add("state=" + State);
            if (Settings.Length > 0) p.Add("settings=" + Settings);
            return string.Join(";", p.ToArray());
        }

        public static MutFilter Read(string s)
        {
            var f = new MutFilter();
            if (string.IsNullOrEmpty(s)) return f;
            foreach (var part in s.Split(';'))
            {
                int i = part.IndexOf('=');
                if (i <= 0) continue;
                string k = part.Substring(0, i).Trim(), v = part.Substring(i + 1).Trim();
                if (k == "sort") { MutSort ms; if (Enum.TryParse(v, out ms)) f.Sort = ms; }
                else if (k == "source") f.Source = v;
                else if (k == "state" && (v == "on" || v == "off")) f.State = v;
                else if (k == "settings" && v == "yes") f.Settings = v;
            }
            return f;
        }
    }

    public static class MutFind
    {
        public static readonly string[] States = { "", "on", "off" };
        public static readonly string[] SettingsChoices = { "", "yes" };

        public static List<MutRow> Apply(IEnumerable<MutRow> rows, string search, MutFilter f)
        {
            var hits = rows.Where(r => FindText.Hit(search, r.Name, r.Desc, r.Mod)
                && FindText.SourcePasses(f.Source, r.Official, r.Mod)
                && (f.State != "on" || r.On) && (f.State != "off" || !r.On)
                && (f.Settings != "yes" || r.HasSettings)).ToList();
            IOrderedEnumerable<MutRow> o;
            switch (f.Sort)
            {
                case MutSort.Name: o = hits.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase); break;
                case MutSort.OnFirst: o = hits.OrderBy(r => r.On ? 0 : 1); break;
                default: o = hits.OrderBy(r => r.Order); break;
            }
            return o.ThenBy(r => r.Order).ToList();
        }

        public static string SortName(MutSort s) => s == MutSort.Name ? "Name A–Z" : s == MutSort.OnFirst ? "On first" : "Official first";
        public static string SourceName(string s) => s == "" ? "All" : s == "official" ? "Official" : s == "mods" ? "Any mod" : s;
        public static string StateName(string s) => s == "" ? "Any" : s == "on" ? "On" : "Off";
        public static string SettingsName(string s) => s == "" ? "Any" : "Has settings";

        public static string ActiveLine(string search, MutFilter f)
        {
            var p = new List<string>();
            if (!FindText.Empty(search)) p.Add("Search: " + search.Trim());
            if (f.Source.Length > 0) p.Add("Source: " + SourceName(f.Source));
            if (f.State.Length > 0) p.Add("State: " + StateName(f.State));
            if (f.Settings.Length > 0) p.Add("Has settings");
            return string.Join("  ·  ", p.ToArray());
        }

        // "MUTATORS  ·  3 of 37  ·  Search: zomb  ·  1 on" (on = all active, shown or not).
        public static string CountLine(int shown, int total, int on, string active)
        {
            string s = "MUTATORS  ·  " + (shown == total ? total.ToString() : shown + " of " + total);
            if (!string.IsNullOrEmpty(active)) s += "  ·  " + active;
            return s + "  ·  " + (on == 0 ? "none on" : on + " on");
        }
    }

    // ---------- team skins ----------
    public class SkinRow
    {
        public string Name = "", Mod = "";
        public bool Official;
        public int Order;
    }

    public static class SkinFind
    {
        public static readonly string[] Chips = { "ALL", "OFFICIAL", "MODS" };

        public static List<SkinRow> Apply(IEnumerable<SkinRow> rows, string search, int chip)
        {
            return rows.Where(r => (chip != 1 || r.Official) && (chip != 2 || !r.Official) && FindText.Hit(search, r.Name, r.Mod))
                       .OrderBy(r => r.Order).ToList();
        }

        public static string Line(SkinRow r) => r.Official ? "Official" : (string.IsNullOrEmpty(r.Mod) ? "Mod" : r.Mod);

        public static string CountLine(int shown, int total, string search, int chip)
        {
            string s = "SKIN  ·  " + (shown == total ? total.ToString() : shown + " of " + total);
            var p = new List<string>();
            if (!FindText.Empty(search)) p.Add("Search: " + search.Trim());
            if (chip > 0) p.Add(chip == 1 ? "Official" : "Mods");
            return p.Count > 0 ? s + "  ·  " + string.Join("  ·  ", p.ToArray()) : s;
        }
    }
}
