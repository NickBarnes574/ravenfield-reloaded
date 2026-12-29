// Map discovery rules (MapQuery.cs, v0.63.1).
using System;
using System.Linq;
using RavenfieldController;

static class MapQueryTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static MapFacts M(string name, int order, string biome = "", string terrain = "", int bots = 0, bool official = true, string mod = "", bool g = false, bool a = false, bool n = false, bool scripted = false, int recent = -1)
        => new MapFacts { Id = name, Name = name, Order = order, Biome = biome, Terrain = terrain, Bots = bots, Official = official, Mod = mod, Ground = g, Air = a, Naval = n, Scripted = scripted, RecentRank = recent };

    public static int Run()
    {
        var maps = new[]
        {
            M("Island", 0, "Grass", "Island", 40, g: true, a: true, n: true, recent: 1),
            M("Frozen Pass", 1, "Snow", "Mountains", 32, g: true, a: true, recent: 0),
            M("Citadel", 2, "Desert", "", 0, g: true),
            M("Glacier Base", 3, "Snow", "Plains", 48, false, "Cold Front Pack", g: true, a: true),
            M("Polar Station", 4, "Snow", "Plains", 16, false, "Cold Front Pack", a: true, scripted: true),
            M("Arena", 5, "", "", 12, false, "Tiny Maps"),
        };
        var f = new MapFilter();
        Eq(6, MapQuery.Apply(maps, "", f).Count, "no filter keeps all");
        Eq("Island,Frozen Pass,Citadel,Glacier Base,Polar Station,Arena", Names(MapQuery.Apply(maps, null, f)), "default order");
        Eq("Island", Names(MapQuery.Apply(maps, "isl", f)), "search name");
        Eq("Frozen Pass,Glacier Base,Polar Station", Names(MapQuery.Apply(maps, "snow", f)), "search biome word");
        Eq("Glacier Base,Polar Station", Names(MapQuery.Apply(maps, "cold", f)), "search mod");
        Eq("Glacier Base", Names(MapQuery.Apply(maps, "snow base", f)), "all words must match");
        Eq("Island", Names(MapQuery.Apply(maps, "  ISLAND ", f)), "case and spaces");

        f.Biome = "Snow"; f.Vehicles = "air";
        Eq("Frozen Pass,Glacier Base,Polar Station", Names(MapQuery.Apply(maps, "", f)), "biome + air");
        Eq(2, f.Count, "filter count");
        Eq("Vehicles: Air  ·  Biome: Snow", MapQuery.ActiveLine("", f), "active line");
        f = new MapFilter { Vehicles = "none" };
        Eq("Arena", Names(MapQuery.Apply(maps, "", f)), "no vehicles");
        f = new MapFilter { Biome = "Desert" };
        Eq("Citadel", Names(MapQuery.Apply(maps, "", f)), "biome desert");
        f = new MapFilter { Terrain = "Plains" };
        Eq("Glacier Base,Polar Station", Names(MapQuery.Apply(maps, "", f)), "terrain; unknown terrain excluded");
        f = new MapFilter { Size = "small" };
        Eq("Polar Station,Arena", Names(MapQuery.Apply(maps, "", f)), "small; 0 bots never matches a size");
        f = new MapFilter { Size = "large" };
        Eq("Glacier Base", Names(MapQuery.Apply(maps, "", f)), "large");
        f = new MapFilter { Size = "medium" };
        Eq("Island,Frozen Pass", Names(MapQuery.Apply(maps, "", f)), "medium includes 40");
        f = new MapFilter { Source = "official" };
        Eq("Island,Frozen Pass,Citadel", Names(MapQuery.Apply(maps, "", f)), "official");
        f = new MapFilter { Source = "mods" };
        Eq(3, MapQuery.Apply(maps, "", f).Count, "any mod");
        f = new MapFilter { Source = "tiny maps" };
        Eq("Arena", Names(MapQuery.Apply(maps, "", f)), "one mod, case-insensitive");
        f = new MapFilter { Mode = "scripted" };
        Eq("Polar Station", Names(MapQuery.Apply(maps, "", f)), "scripted");
        f = new MapFilter { Mode = "standard" };
        Eq(5, MapQuery.Apply(maps, "", f).Count, "standard");

        f = new MapFilter { Sort = MapSort.Name };
        Eq("Arena,Citadel,Frozen Pass,Glacier Base,Island,Polar Station", Names(MapQuery.Apply(maps, "", f)), "sort name");
        f.Sort = MapSort.Recent;
        Eq("Frozen Pass,Island,Citadel,Glacier Base,Polar Station,Arena", Names(MapQuery.Apply(maps, "", f)), "sort recent, rest in default order");
        f.Sort = MapSort.MostBots;
        Eq("Glacier Base,Island,Frozen Pass,Polar Station,Arena,Citadel", Names(MapQuery.Apply(maps, "", f)), "most bots, unknown last");
        f.Sort = MapSort.FewestBots;
        Eq("Arena,Polar Station,Frozen Pass,Island,Glacier Base,Citadel", Names(MapQuery.Apply(maps, "", f)), "fewest bots, unknown last");
        f.Sort = MapSort.Mod;
        Eq("Island,Frozen Pass,Citadel,Glacier Base,Polar Station,Arena", Names(MapQuery.Apply(maps, "", f)), "mod sort");

        var w = new MapFilter { Sort = MapSort.MostBots, Biome = "Snow", Source = "Cold Front Pack", Size = "large" };
        var r = MapFilter.Read(w.Write());
        Eq(w.Write(), r.Write(), "round trip");
        Eq(MapSort.MostBots, r.Sort, "sort read");
        Eq("Cold Front Pack", r.Source, "mod source read");
        Eq(true, MapFilter.Read("").IsDefault, "empty is default");
        Eq(true, MapFilter.Read("junk;sort=Nope;x=1").IsDefault, "junk ignored");
        Eq("", new MapFilter().Write(), "default writes nothing");

        Eq("Snow · Mountains · 32 bots", MapQuery.MetaLine(maps[1]), "meta line");
        Eq("Desert", MapQuery.MetaLine(maps[2]), "meta line skips unknown");
        Eq("12 bots", MapQuery.MetaLine(maps[5]), "only bots");
        Eq("GND  AIR  SEA", MapQuery.Tags(maps[0]), "tags");
        Eq("", MapQuery.Tags(maps[5]), "no tags");
        Eq("GB", MapQuery.Initials("Glacier Base"), "initials");
        Eq("I", MapQuery.Initials("island"), "one word");
        Eq("?", MapQuery.Initials(""), "empty name");
        Eq("Snow", MapQuery.Nice("SNOW"), "nice");
        Eq("", MapQuery.Nice("Unknown"), "unknown");
        Eq("small", MapQuery.SizeOf(20), "20 small"); Eq("medium", MapQuery.SizeOf(21), "21 medium"); Eq("large", MapQuery.SizeOf(41), "41 large"); Eq("", MapQuery.SizeOf(0), "0 unknown");
        Eq("6 of 118 maps", MapQuery.CountLine(6, 118), "count line"); Eq("118 maps", MapQuery.CountLine(118, 118), "all"); Eq("1 map", MapQuery.CountLine(1, 1), "one");
        Eq("air", MapQuery.Step(MapQuery.VehicleChoices, "ground", 1), "step"); Eq("none", MapQuery.Step(MapQuery.VehicleChoices, "", -1), "step wraps");
        Eq("", MapQuery.Step(MapQuery.VehicleChoices, "bogus", 0), "bogus -> any");
        Eq("official,mods,A,b", string.Join(",", MapQuery.SourceChoices(new[] { "b", "A", "", "a" }).Skip(1).ToArray()), "source choices sorted, unique");
        Eq("No maps match these filters", MapQuery.EmptyTitle("x", new MapFilter { Biome = "Snow" }), "empty: filters");
        Eq("No maps match \"pass\"", MapQuery.EmptyTitle(" pass ", new MapFilter()), "empty: search");
        Eq("No maps here", MapQuery.EmptyTitle("", new MapFilter()), "empty: plain");
        Eq("Search: isl", MapQuery.ActiveLine(" isl ", new MapFilter()), "active search");
        Eq("", MapQuery.ActiveLine("", new MapFilter { Sort = MapSort.Name }), "sort is not a filter");

        var bf = new MapFacts { Official = true, Biome = "Desert", Bots = 60, Ground = true, Air = true };
        Eq("Official · Desert · 60 suggested bots · Ground and air vehicles", MapQuery.BattlefieldLine(bf), "battlefield line from metadata");
        Eq("Custom", MapQuery.BattlefieldLine(new MapFacts()), "unknown metadata left out");
        Eq("Ground, air and sea vehicles", MapQuery.VehicleWords(new MapFacts { Ground = true, Air = true, Naval = true }), "three vehicle kinds");
        Eq("My Mod · plays its own mode", MapQuery.BattlefieldLine(new MapFacts { Mod = "My Mod", Scripted = true }), "custom scripted map");
        var own = new MapFacts { Name = "Mountain Base", Mod = MapQuery.OwnSource, Ground = true, Air = true };
        Eq("Ravenfield: Reloaded · Ground and air vehicles · Spec Ops only", MapQuery.BattlefieldLine(own), "own map says what it is made for");
        Eq("Spec Ops", MapQuery.DetailRows(own).Last().Value, "own map's game mode");
        Eq("0", MapQuery.Apply(new[] { own }, "", new MapFilter { Source = "mods" }).Count().ToString(), "an own map is not a mod");
        Eq("Any", MapQuery.DetailRows(new MapFacts { Mod = "Other" }).Last().Value, "a mod map plays any mode");
        Eq("Workshop map", MapQuery.BattlefieldLine(new MapFacts { Name = "Wooded Hills", Mod = "Wooded Hills" }), "mod named like its map isn't repeated");
        Eq("Wooded Hills", MapQuery.PrettyName("wooded_hills", "Wooded Hills"), "Workshop title for a file name");
        Eq("Spencer Mill's", MapQuery.PrettyName("Spencer mill's", "Spencer Mill's"), "better capitals");
        Eq("Old Town", MapQuery.PrettyName("old_town", "Map Pack 3"), "file name cleaned up");
        Eq("Bob's Farm", MapQuery.PrettyName("bob's farm", ""), "no capital after an apostrophe");
        Eq("Dustbowl", MapQuery.PrettyName("Dustbowl", "dustbowl"), "worse title ignored");
        Eq("RAVEN base", MapQuery.PrettyName("RAVEN base", "Other"), "own capitals kept");
        var dr = MapQuery.DetailRows(bf);
        Eq("Source=Official|Biome=Desert|Suggested bots=60|Vehicles=Ground and air|Game modes=Any", string.Join("|", dr.Select(k => k.Key + "=" + k.Value).ToArray()), "detail rows, unknown terrain left out");
        Console.WriteLine("MapQuery: " + (run - failed) + "/" + run + " passed");
        return failed;
    }

    static string Names(System.Collections.Generic.List<MapFacts> l) => string.Join(",", l.Select(m => m.Name).ToArray());
}
