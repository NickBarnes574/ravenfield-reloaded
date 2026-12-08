// MODS section rules (ModsModel.cs, v0.65).
using System;
using System.Linq;
using RavenfieldController;

static class ModsTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var rows = new[]
        {
            new ModRow { Name = "Cold Front Pack", Desc = "Winter maps", Workshop = true, On = true, Loaded = true, Maps = 4, Weapons = 18, Skins = 3, GameContent = true, Added = new DateTime(2026, 11, 12), Order = 0 },
            new ModRow { Name = "WW2 Pack", Workshop = true, On = false, Maps = 6, GameContent = true, Added = new DateTime(2026, 12, 1), Order = 1 },
            new ModRow { Name = "Island Hopper", Workshop = false, On = true, Loaded = true, Maps = 1, Order = 2 },
            new ModRow { Name = "Old Rifles", Workshop = true, On = true, Error = true, Order = 3 },
        };
        Eq("Cold Front Pack,Island Hopper,Old Rifles,WW2 Pack", string.Join(",", ModFind.Apply(rows, "", 0, new ModFilter()).Select(r => r.Name).ToArray()), "name order");
        Eq("WW2 Pack,Cold Front Pack,Island Hopper,Old Rifles", string.Join(",", ModFind.Apply(rows, "", 0, new ModFilter { Sort = ModSort.Newest }).Select(r => r.Name).ToArray()), "newest, unknown last");
        Eq("Cold Front Pack,Island Hopper,Old Rifles,WW2 Pack", string.Join(",", ModFind.Apply(rows, "", 0, new ModFilter { Sort = ModSort.OnFirst }).Select(r => r.Name).ToArray()), "on first");
        Eq("Cold Front Pack,Island Hopper", string.Join(",", ModFind.Apply(rows, "", 1, new ModFilter()).Select(r => r.Name).ToArray()), "ON chip leaves out problems");
        Eq("WW2 Pack", string.Join(",", ModFind.Apply(rows, "", 2, new ModFilter()).Select(r => r.Name).ToArray()), "OFF chip");
        Eq("Old Rifles", string.Join(",", ModFind.Apply(rows, "", 3, new ModFilter()).Select(r => r.Name).ToArray()), "PROBLEMS chip");
        Eq("Island Hopper", string.Join(",", ModFind.Apply(rows, "", 0, new ModFilter { Source = "local" }).Select(r => r.Name).ToArray()), "local only");
        Eq("Cold Front Pack", string.Join(",", ModFind.Apply(rows, "", 0, new ModFilter { Adds = "skins" }).Select(r => r.Name).ToArray()), "adds skins");
        Eq("Cold Front Pack", string.Join(",", ModFind.Apply(rows, "winter", 0, new ModFilter()).Select(r => r.Name).ToArray()), "search description");

        Eq("Workshop  ·  4 maps, 18 weapons, 3 skins", ModFind.Line(rows[0]), "line loaded");
        Eq("Workshop  ·  6 maps  ·  more after it's loaded", ModFind.Line(rows[1]), "line off with game content");
        Eq("Local mod  ·  1 map", ModFind.Line(rows[2]), "line local, singular");
        Eq("Workshop  ·  couldn't be loaded", ModFind.Line(rows[3]), "line problem");
        Eq("Workshop  ·  adds game content, shown after it's loaded", ModFind.Line(new ModRow { Workshop = true, GameContent = true }), "line nothing known yet");
        Eq("ON", ModFind.State(rows[0]), "state on");
        Eq("OFF", ModFind.State(rows[1]), "state off");
        Eq("PROBLEM", ModFind.State(rows[3]), "state problem");
        Eq("DOWNLOADING", ModFind.State(new ModRow { Downloading = true, Error = true }), "downloading wins");
        Eq("On  ·  loaded", ModFind.Status(rows[0]), "status");
        Eq("On  ·  not loaded yet", ModFind.Status(new ModRow { On = true, GameContent = true }), "status not loaded");
        Eq("Off", ModFind.Status(rows[1]), "status off");
        Eq("Turn off", ModFind.Action(rows[0]), "action off");
        Eq("Turn on", ModFind.Action(rows[1]), "action on");

        Eq("4 mods  ·  2 on  ·  1 off  ·  1 problem", ModFind.CountLine(4, rows, ""), "count");
        Eq("1 of 4 mods  ·  2 on  ·  1 off  ·  1 problem  ·  Search: ww", ModFind.CountLine(1, rows, ModFind.ActiveLine("ww", 0, new ModFilter())), "count narrowed");
        Eq("Search: a  ·  Showing: off  ·  Source: Workshop  ·  Adds: maps", ModFind.ActiveLine(" a", 2, new ModFilter { Source = "workshop", Adds = "maps" }), "active line");
        Eq("Name A–Z", ModFind.SortName(ModSort.Name), "sort name");

        var f = new ModFilter { Sort = ModSort.Newest, Source = "local", Adds = "maps" };
        var back = ModFilter.Read(f.Write());
        Eq("Newest/local/maps", back.Sort + "/" + back.Source + "/" + back.Adds, "filter round trip");
        Eq(2, back.Count, "filter count");
        Eq("", ModFilter.Read("source=bogus;adds=x").Source + ModFilter.Read("adds=x").Adds, "bad values ignored");
        Eq("", new ModFilter().Write(), "default writes nothing");
        Eq("No mods installed", ModFind.EmptyTitle(new ModRow[0]), "empty none installed");
        Eq("No mods match", ModFind.EmptyTitle(rows), "empty no match");

        Console.WriteLine("ModsTests: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
