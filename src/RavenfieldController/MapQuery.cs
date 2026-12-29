// Map discovery rules (v0.63.1, boards Discover 1-4): search, sort and filters for the map library and the
// map browser. Pure: MapGrid turns each MapEntryData into a MapFacts; nothing here touches Unity or the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    public class MapFacts
    {
        public string Id = "", Name = "", Mod = "";      // Mod: the mod's title ("" for official maps)
        public bool Official, Scripted, Ground, Air, Naval;
        public bool Own => !Official && Mod == MapQuery.OwnSource;   // made for Ravenfield: Reloaded, plays Spec Ops only
        public int Bots;                                  // suggested bots; 0 = the map doesn't say
        public string Biome = "", Terrain = "";           // "" = Unknown in the map's metadata
        public int Order;                                 // today's order (official first, then name)
        public int RecentRank = -1;                       // 0 = most recent; -1 = not played lately
    }

    public enum MapSort { Default, Name, Recent, MostBots, FewestBots, Mod }

    public class MapFilter
    {
        public MapSort Sort = MapSort.Default;
        public string Source = "";      // "" all, "official", "mods", or a mod title
        public string Vehicles = "";    // "" any, "ground", "air", "naval", "none"
        public string Biome = "";       // "" any, else a biome name
        public string Terrain = "";     // "" any, else a terrain name
        public string Size = "";        // "" any, "small", "medium", "large"
        public string Mode = "";        // "" any, "scripted", "standard"

        public MapFilter Clone() => (MapFilter)MemberwiseClone();
        public int Count => new[] { Source, Vehicles, Biome, Terrain, Size, Mode }.Count(s => s.Length > 0);
        public bool IsDefault => Count == 0 && Sort == MapSort.Default;

        // Saved in the config as key=value pairs ("sort=Name;biome=Snow"). Unknown keys are ignored.
        public string Write()
        {
            var parts = new List<string>();
            if (Sort != MapSort.Default) parts.Add("sort=" + Sort);
            Action<string, string> add = (k, v) => { if (v.Length > 0) parts.Add(k + "=" + v.Replace(";", "").Replace("=", "")); };
            add("source", Source); add("vehicles", Vehicles); add("biome", Biome); add("terrain", Terrain); add("size", Size); add("mode", Mode);
            return string.Join(";", parts.ToArray());
        }

        public static MapFilter Read(string s)
        {
            var f = new MapFilter();
            if (string.IsNullOrEmpty(s)) return f;
            foreach (var part in s.Split(';'))
            {
                int i = part.IndexOf('=');
                if (i <= 0) continue;
                string k = part.Substring(0, i).Trim(), v = part.Substring(i + 1).Trim();
                switch (k)
                {
                    case "sort": MapSort ms; if (Enum.TryParse(v, out ms)) f.Sort = ms; break;
                    case "source": f.Source = v; break;
                    case "vehicles": f.Vehicles = v; break;
                    case "biome": f.Biome = v; break;
                    case "terrain": f.Terrain = v; break;
                    case "size": f.Size = v; break;
                    case "mode": f.Mode = v; break;
                }
            }
            return f;
        }
    }

    public static class MapQuery
    {
        public static readonly string[] Biomes = { "Grass", "Desert", "Jungle", "Snow", "Gloom" };
        public static readonly string[] Terrains = { "Plains", "Forest", "Mountains", "Coastline", "Island", "Ocean" };
        public static readonly string[] VehicleChoices = { "", "ground", "air", "naval", "none" };
        public static readonly string[] SizeChoices = { "", "small", "medium", "large" };
        public static readonly string[] ModeChoices = { "", "scripted", "standard" };
        public const int SmallMax = 20, MediumMax = 40;   // Nick 8 Dec: small up to 20 bots, medium 21-40, large 41+

        // The game's enum names ("Unknown" = not set) to a display word ("" when unknown).
        public static string Nice(string e)
        {
            if (string.IsNullOrEmpty(e) || e == "Unknown") return "";
            return e.Substring(0, 1).ToUpperInvariant() + e.Substring(1).ToLowerInvariant();
        }

        public static string SizeOf(int bots) => bots <= 0 ? "" : bots <= SmallMax ? "small" : bots <= MediumMax ? "medium" : "large";

        // Case-insensitive, anywhere: name, mod title, biome and terrain words.
        public static bool Matches(MapFacts m, string search)
        {
            if (string.IsNullOrEmpty(search) || search.Trim().Length == 0) return true;
            foreach (var w in search.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                bool hit = Has(m.Name, w) || Has(m.Mod, w) || Has(m.Biome, w) || Has(m.Terrain, w);
                if (!hit) return false;
            }
            return true;
        }
        static bool Has(string s, string w) => !string.IsNullOrEmpty(s) && s.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0;

        // Unknown metadata only passes "any": a filter never guesses.
        public static bool Passes(MapFacts m, MapFilter f)
        {
            if (f.Source == "official" && !m.Official) return false;
            if (f.Source == "mods" && (m.Official || m.Own)) return false;
            if (f.Source.Length > 0 && f.Source != "official" && f.Source != "mods" && !string.Equals(m.Mod, f.Source, StringComparison.OrdinalIgnoreCase)) return false;
            switch (f.Vehicles)
            {
                case "ground": if (!m.Ground) return false; break;
                case "air": if (!m.Air) return false; break;
                case "naval": if (!m.Naval) return false; break;
                case "none": if (m.Ground || m.Air || m.Naval) return false; break;
            }
            if (f.Biome.Length > 0 && !string.Equals(m.Biome, f.Biome, StringComparison.OrdinalIgnoreCase)) return false;
            if (f.Terrain.Length > 0 && !string.Equals(m.Terrain, f.Terrain, StringComparison.OrdinalIgnoreCase)) return false;
            if (f.Size.Length > 0 && SizeOf(m.Bots) != f.Size) return false;
            if (f.Mode == "scripted" && !m.Scripted) return false;
            if (f.Mode == "standard" && m.Scripted) return false;
            return true;
        }

        // Stable sorts; maps that don't say (0 bots, never played) go last.
        public static List<MapFacts> Apply(IEnumerable<MapFacts> maps, string search, MapFilter f)
        {
            var hits = maps.Where(m => Passes(m, f) && Matches(m, search)).ToList();
            IOrderedEnumerable<MapFacts> o;
            switch (f.Sort)
            {
                case MapSort.Name: o = hits.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase); break;
                case MapSort.Recent: o = hits.OrderBy(m => m.RecentRank < 0 ? int.MaxValue : m.RecentRank); break;
                case MapSort.MostBots: o = hits.OrderBy(m => m.Bots <= 0 ? 1 : 0).ThenByDescending(m => m.Bots); break;
                case MapSort.FewestBots: o = hits.OrderBy(m => m.Bots <= 0 ? 1 : 0).ThenBy(m => m.Bots); break;
                case MapSort.Mod: o = hits.OrderBy(m => m.Official ? 0 : 1).ThenBy(m => m.Mod, StringComparer.OrdinalIgnoreCase); break;
                default: o = hits.OrderBy(m => m.Order); break;
            }
            return o.ThenBy(m => m.Order).ToList();
        }

        public static string SortName(MapSort s)
        {
            switch (s)
            {
                case MapSort.Name: return "Name A–Z";
                case MapSort.Recent: return "Recently played";
                case MapSort.MostBots: return "Most bots";
                case MapSort.FewestBots: return "Fewest bots";
                case MapSort.Mod: return "Mod";
            }
            return "Official first";
        }

        public static string SourceName(string s) => s == "" ? "All" : s == "official" ? "Official" : s == "mods" ? "Any mod" : s;
        public static string VehiclesName(string s) => s == "" ? "Any" : s == "ground" ? "Ground" : s == "air" ? "Air" : s == "naval" ? "Naval" : "No vehicles";
        public static string SizeName(string s) => s == "" ? "Any" : s == "small" ? "Small (up to " + SmallMax + " bots)" : s == "medium" ? "Medium (" + (SmallMax + 1) + "–" + MediumMax + ")" : "Large (" + (MediumMax + 1) + "+)";
        public static string ModeName(string s) => s == "" ? "Any" : s == "scripted" ? "Map's own (scripted)" : "Standard";
        public static string AnyOr(string s) => s == "" ? "Any" : s;

        // Steps a value through its choices (wraps both ways).
        public static string Step(string[] choices, string cur, int dir)
        {
            int i = Array.IndexOf(choices, cur);
            if (i < 0) i = 0;
            return choices[((i + dir) % choices.Length + choices.Length) % choices.Length];
        }

        public static string[] SourceChoices(IEnumerable<string> modTitles)
        {
            var l = new List<string> { "", "official", "mods" };
            l.AddRange(modTitles.Where(t => !string.IsNullOrEmpty(t)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t, StringComparer.OrdinalIgnoreCase));
            return l.ToArray();
        }

        // "Search: isl  ·  Biome: Snow  ·  Vehicles: Air" (empty when nothing is on).
        public static string ActiveLine(string search, MapFilter f)
        {
            var p = new List<string>();
            if (!string.IsNullOrEmpty(search) && search.Trim().Length > 0) p.Add("Search: " + search.Trim());
            if (f.Source.Length > 0) p.Add("Source: " + SourceName(f.Source));
            if (f.Vehicles.Length > 0) p.Add("Vehicles: " + VehiclesName(f.Vehicles));
            if (f.Biome.Length > 0) p.Add("Biome: " + f.Biome);
            if (f.Terrain.Length > 0) p.Add("Terrain: " + f.Terrain);
            if (f.Size.Length > 0) p.Add("Size: " + SizeName(f.Size));
            if (f.Mode.Length > 0) p.Add("Game mode: " + ModeName(f.Mode));
            return string.Join("  ·  ", p.ToArray());
        }

        public static string CountLine(int shown, int total) => shown == total ? total + (total == 1 ? " map" : " maps") : shown + " of " + total + " maps";

        // Card line: "Snow · Mountains · 32 bots"; unknown parts are left out.
        public static string MetaLine(MapFacts m)
        {
            var p = new List<string>();
            if (m.Biome.Length > 0) p.Add(m.Biome);
            if (m.Terrain.Length > 0) p.Add(m.Terrain);
            if (m.Bots > 0) p.Add(m.Bots + " bots");
            return string.Join(" · ", p.ToArray());
        }

        // UX-03c: vehicles in words ("Ground and air vehicles"); "" when the map's metadata lists none.
        public static string VehicleWords(MapFacts m)
        {
            var p = new List<string>();
            if (m.Ground) p.Add("ground");
            if (m.Air) p.Add("air");
            if (m.Naval) p.Add("sea");
            if (p.Count == 0) return "";
            string j = p.Count == 1 ? p[0] : string.Join(", ", p.Take(p.Count - 1).ToArray()) + " and " + p[p.Count - 1];
            return char.ToUpperInvariant(j[0]) + j.Substring(1) + " vehicles";
        }

        // Workshop maps are often named after their file ("wooded_hills", "Spencer mill's"). Use the Workshop title when it is
        // the same name written properly; otherwise underscores become spaces and all-lowercase names get capitals.
        public static string PrettyName(string name, string modTitle)
        {
            name = (name ?? "").Trim(); modTitle = (modTitle ?? "").Trim();
            if (name.Length == 0) return name;
            if (modTitle.Length > 0 && Letters(name) == Letters(modTitle) && Letters(name).Length > 0 && modTitle.IndexOf('_') < 0
                && (name.IndexOf('_') >= 0 || Capitals(modTitle) >= Capitals(name))) return modTitle;
            string s = name.IndexOf(' ') < 0 ? name.Replace('_', ' ').Trim() : name;
            if (s != s.ToLowerInvariant()) return s;
            var c = s.ToCharArray();
            for (int i = 0; i < c.Length; i++) if (i == 0 || c[i - 1] == ' ' || c[i - 1] == '-' || c[i - 1] == '(') c[i] = char.ToUpperInvariant(c[i]);
            return new string(c);
        }
        static string Letters(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        static int Capitals(string s) => s.Count(char.IsUpper);

        // Where a map comes from; a mod named like its only map would just repeat the title above it.
        public const string OwnSource = "Ravenfield: Reloaded";
        public static string SourceWord(MapFacts m) => m.Official ? "Official" : m.Mod.Length == 0 ? "Custom" : Letters(m.Mod) == Letters(m.Name) ? "Workshop map" : m.Mod;

        // UX-03c battlefield line under the map name: real metadata only, unknown parts left out.
        // "Official · Desert · 60 suggested bots · Ground and air vehicles"; scripted maps say so.
        public static string BattlefieldLine(MapFacts m)
        {
            var p = new List<string> { SourceWord(m) };
            if (m.Biome.Length > 0) p.Add(m.Biome);
            if (m.Bots > 0) p.Add(m.Bots + " suggested bots");
            string v = VehicleWords(m);
            if (v.Length > 0) p.Add(v);
            if (m.Scripted) p.Add("plays its own mode"); else if (m.Own) p.Add("Spec Ops only");
            return string.Join(" · ", p.ToArray());
        }

        // UX-03c map browser details: label/value rows from the map's own metadata, unknown rows left out.
        public static List<KeyValuePair<string, string>> DetailRows(MapFacts m)
        {
            var r = new List<KeyValuePair<string, string>>();
            Fact(r, "Source", SourceWord(m));
            if (m.Biome.Length > 0) Fact(r, "Biome", m.Biome);
            if (m.Terrain.Length > 0) Fact(r, "Terrain", m.Terrain);
            if (m.Bots > 0) Fact(r, "Suggested bots", m.Bots.ToString());
            string v = VehicleWords(m);
            if (v.Length > 0) Fact(r, "Vehicles", v.Replace(" vehicles", ""));
            Fact(r, "Game modes", m.Scripted ? "Map's own (scripted)" : m.Own ? "Spec Ops" : "Any");
            return r;
        }
        static void Fact(List<KeyValuePair<string, string>> r, string label, string value) { r.Add(new KeyValuePair<string, string>(label, value)); }

        public static string Tags(MapFacts m)
        {
            var p = new List<string>();
            if (m.Ground) p.Add("GND");
            if (m.Air) p.Add("AIR");
            if (m.Naval) p.Add("SEA");
            return string.Join("  ", p.ToArray());
        }

        // Placeholder initials: first letters of the first two words ("Glacier Base" -> "GB").
        public static string Initials(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            var w = name.Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
            string s = "";
            foreach (var x in w.Take(2)) s += char.ToUpperInvariant(x[0]);
            return s.Length > 0 ? s : "?";
        }

        // Empty state: what hides the maps and how to undo it.
        public static string EmptyTitle(string search, MapFilter f) => f.Count > 0 ? "No maps match these filters" : !string.IsNullOrEmpty(search) && search.Trim().Length > 0 ? "No maps match \"" + search.Trim() + "\"" : "No maps here";
    }
}
