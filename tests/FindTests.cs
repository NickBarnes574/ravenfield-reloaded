// Preset / mutator / skin search rules (FindModel.cs, v0.63.2).
using System;
using System.Linq;
using RavenfieldController;

static class FindTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        Eq(true, FindText.Hit("", "x"), "empty search");
        Eq(true, FindText.Hit(" zomb  pack ", "Zombie Mode", "Zomb Pack"), "words across fields");
        Eq(false, FindText.Hit("zomb tank", "Zombie Mode", "Zomb Pack"), "every word must hit");
        Eq(true, FindText.SourcePasses("", true, ""), "all");
        Eq(false, FindText.SourcePasses("official", false, "X"), "official");
        Eq(true, FindText.SourcePasses("x pack", false, "X Pack"), "one mod");
        Eq(false, FindText.SourcePasses("x pack", true, ""), "official is no mod");
        Eq("mods", FindText.Step(new[] { "", "official", "mods" }, "official", 1), "step");

        var p = new[]
        {
            new PresetRow { Name = "DEFAULT", Builtin = true },
            new PresetRow { Name = "Old War", Saved = new DateTime(2026, 10, 2), Own = true },
            new PresetRow { Name = "Operation Nightfall", Saved = new DateTime(2026, 12, 3), Own = true },
            new PresetRow { Name = "Cold Front Armies", Mod = "Cold Front Pack" },
        };
        Eq("DEFAULT,Operation Nightfall,Old War,Cold Front Armies", string.Join(",", PresetFind.Apply(p, "", true).Select(r => r.Name).ToArray()), "vanilla pinned, newest first, unknown date last");
        Eq("DEFAULT,Cold Front Armies,Old War,Operation Nightfall", string.Join(",", PresetFind.Apply(p, "", false).Select(r => r.Name).ToArray()), "by name");
        Eq("DEFAULT", string.Join(",", PresetFind.Apply(p, "vanilla", true).Select(r => r.Name).ToArray()), "vanilla searchable by its shown name");
        Eq("Cold Front Armies", string.Join(",", PresetFind.Apply(p, "cold", true).Select(r => r.Name).ToArray()), "search mod");
        Eq("Saved 3 Dec 2026  ·  your file", PresetFind.Line(p[2]), "own line");
        Eq("From mod: Cold Front Pack", PresetFind.Line(p[3]), "mod line");
        Eq("Official teams, no mutators  ·  built in", PresetFind.Line(p[0]), "vanilla line");
        Eq("Saved file", PresetFind.Line(new PresetRow { Name = "x" }), "unknown date");
        Eq("My Preset (2)", PresetFind.CleanName("  My Preset: (2) "), "clean name");
        Eq("", PresetFind.CleanName("///"), "nothing usable");

        var m = new[]
        {
            new MutRow { Name = "Zombie Mode", Desc = "Infected squads", Mod = "Zomb Pack", First = true, Order = 2 }, new MutRow { Name = "Ammo Boxes", Desc = "More ammo", Order = 0 },
            new MutRow { Name = "Zombie Waves", Desc = "Endless waves", Mod = "Zomb Pack", Order = 3 }, new MutRow { Name = "Bullet Time", Desc = "Slow motion", Order = 1 },
        };
        Eq("Zombie Mode,Ammo Boxes,Bullet Time,Zombie Waves", Names(MutatorView.List(m, "")), "the ones that are on first");
        Eq("Zombie Mode,Zombie Waves", Names(MutatorView.List(m, "zomb")), "search"); Eq("Zombie Waves", Names(MutatorView.List(m, "endless")), "search description"); Eq("", Names(MutatorView.List(m, "zzqx")), "nothing found");

        var s = new[]
        {
            new SkinRow { Name = "Default", Official = true, Order = 0 },
            new SkinRow { Name = "Arctic Commandos", Mod = "Cold Front Pack", Order = 1 },
            new SkinRow { Name = "Polar Guard", Mod = "Winter Ops", Order = 2 },
        };
        Eq(3, SkinFind.Apply(s, "", 0).Count, "all");
        Eq("Default", string.Join(",", SkinFind.Apply(s, "", 1).Select(r => r.Name).ToArray()), "official chip");
        Eq("Arctic Commandos,Polar Guard", string.Join(",", SkinFind.Apply(s, "", 2).Select(r => r.Name).ToArray()), "mods chip");
        Eq("Polar Guard", string.Join(",", SkinFind.Apply(s, "winter", 0).Select(r => r.Name).ToArray()), "search mod");
        Eq("Official", SkinFind.Line(s[0])); Eq("Winter Ops", SkinFind.Line(s[2]), "skin mod line");
        Eq("SKIN  ·  1 of 3  ·  Search: arctic  ·  Mods", SkinFind.CountLine(1, 3, "arctic", 2), "skin count line");
        Eq("SKIN  ·  3", SkinFind.CountLine(3, 3, "", 0), "skin count plain");

        Console.WriteLine("Find: " + (run - failed) + "/" + run + " passed");
        return failed;
    }

    static void Eq(string want, string got) => Eq(want, got, "skin line");
    static string Names(System.Collections.Generic.List<MutRow> l) => string.Join(",", l.Select(x => x.Name).ToArray());
}
