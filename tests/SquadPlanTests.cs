using System; using System.Collections.Generic; using System.Linq; using RavenfieldController; using M = RavenfieldController.SquadPlanModel;

static class SquadPlanTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL SquadPlanTests " + what); } }
    static SquadSetup Full() { return M.Starters()[0]; }

    public static int Run()
    {
        // the first squad is the one the missions always had
        var full = Full(); check(full.Count == 7 && M.Kinds.Count(k => k != SquadKind.Rifleman && !full.Has(k)) == 1 && !full.Has(SquadKind.Demolition), "eight specialists, seven places: one stays at home");
        var r = M.Assign(full.Mates, true, true, true); check(r.Count(i => i < 0) == 1 && r[(int)SquadJob.Demolition] < 0, "every job but the C4 has someone");
        check(r[(int)SquadJob.Drone] == r[(int)SquadJob.Marksman], "drone operator is the marksman");
        var old = SquadRolesModel.Assign(7, 4, true, true, true); check(old.Count(i => i < 0) == 1, "as before"); old = SquadRolesModel.Assign(7, 4, true, true, true, true); check(old.All(i => i >= 0), "without a chosen squad somebody takes the C4 too");
        r = M.Assign(full.Mates, false, false, false); check(r[(int)SquadJob.Drone] < 0 && r[(int)SquadJob.Radio] < 0 && r[(int)SquadJob.Mortar] < 0 && r[(int)SquadJob.Marksman] == 1, "no drones, no call-ins, no mortar");
        r = M.Assign(new[] { new SquadSoldier(SquadKind.Rifleman), new SquadSoldier(SquadKind.Support) }, true, true, true); check(r[(int)SquadJob.Support] == 1 && r.Count(i => i >= 0) == 1, "only who came");
        check(M.Starters().Select(s => s.Id).Distinct().Count() == 3 && M.Starters().All(s => s.Name.Length <= M.MaxName), "starters");

        // choosing
        var s1 = Full(); M.Choose(s1, 0, SquadKind.Support); check(s1.Mates[0].Kind == SquadKind.Support && s1.Mates[2].Kind == SquadKind.Gunner && s1.Count == 7, "trade places");
        s1 = M.Starters()[1]; M.Choose(s1, 5, SquadKind.Radio); check(s1.Mates[5].Kind == SquadKind.Radio && s1.Mates[1] == null && s1.Count == 3, "moves to an empty place");
        M.Choose(s1, 1, SquadKind.Rifleman); M.Choose(s1, 3, SquadKind.Rifleman); check(s1.Mates.Count(m => m != null && m.Kind == SquadKind.Rifleman) == 2, "several riflemen");
        M.Choose(s1, 1, null); check(s1.Mates[1] == null, "leave empty"); M.Choose(s1, 9, SquadKind.Radio); M.Choose(s1, -1, null); check(s1.Count == 4, "no such place");
        var keep = Full(); keep.Mates[0].Build = "x"; M.Choose(keep, 0, SquadKind.Gunner); check(keep.Mates[0].Build == "x", "the same soldier keeps his things");

        // the column: no holes, and a hole in an older file is no difference
        var hole = Full(); hole.Mates[1] = null; var tight = M.Gather(hole.Clone()); check(tight.Count == 6 && tight.Mates[6] == null && tight.Mates[1].Kind == SquadKind.Support && tight.Mates[5].Kind == SquadKind.Mortarman, "empty places last"); check(M.Same(hole, tight) && !M.Same(hole, Full()), "holes don't count");
        foreach (var k in M.Kinds) check(M.KindOf(M.Jobs(k)) == k, "from the jobs back to the soldier: " + k); check(M.KindOf(new[] { SquadJob.Marksman }) == SquadKind.Marksman && M.KindOf(new SquadJob[0]) == SquadKind.Rifleman, "the marksman without drones");
        foreach (var k in M.Kinds) check((M.Carries(k) == "None") == (k == SquadKind.Rifleman), "gear of " + k); check(M.Places(0) == "1 of 8" && M.Places(7) == "8 of 8", "size");
        check(M.Starters().Select(M.About).Distinct().Count() == 3 && M.Starters().All(x => M.About(x) != "Saved by you"), "what the starters are for"); hole.Id = "full-squad"; check(M.About(hole) == "Saved by you" && M.About(new SquadSetup { Id = "mine" }) == "Saved by you", "yours");

        // the file
        var a = Full(); a.Name = "Night\traid"; a.Mates[3] = null; a.Mates[0].Items[SquadSoldier.Main] = new PresetItem { Name = "M249=x", Pack = "Some pack", WorkshopId = "123" }; a.Mates[1].Build = "m21:a,b";
        a.Yours = new LoadoutPreset(); a.Yours.Stored[0] = a.Yours.Stored[2] = true; a.Yours.Items[0] = new PresetItem { Name = "PATRIOT", Pack = "Vanilla" }; a.YourGear = "eagle,olive"; a.YourBuilds.Add("m4:x"); a.YourBuilds.Add("m21:y");
        var b = M.Parse(M.Lines(a), "n"); check(M.Lines(b).SequenceEqual(M.Lines(a)), "round trip"); check(M.Same(a, b) && b.Name == "Night raid" && b.Mates[3] == null, "same squad");
        check(b.Mates[0].Items[0].Name == "M249=x" && b.Mates[0].Items[0].WorkshopId == "123" && b.Yours.Stored[2] && b.Yours.Items[2] == null && !b.Yours.Stored[1], "items");
        b.Mates[0].Items[0] = null; check(!M.Same(a, b), "another weapon"); b = a.Clone(); check(M.Same(a, b)); b.Yours.Items[0].Name = "AK"; check(!M.Same(a, b) && a.Yours.Items[0].Name == "PATRIOT", "a clone is its own"); b.Yours = null; check(M.Same(a, b), "says nothing about you");
        // three weapon slots since 0.85.20.340: gear from an older file counts for nothing, a missing weapon on the back is no difference
        b = a.Clone(); b.Mates[0].Items[SquadSoldier.Gear] = new PresetItem { Name = "OLD" }; b.Yours.Stored[3] = true; b.Yours.Items[3] = new PresetItem { Name = "MEDKIT" }; check(M.Same(a, b), "old gear is ignored");
        b = a.Clone(); b.Yours.Stored[Presets.Back] = true; b.Yours.Items[Presets.Back] = new PresetItem { Name = "SNIPER" }; check(M.Same(a, b), "an old squad says nothing about your back"); var b2 = b.Clone(); b2.Yours.Items[Presets.Back] = null; check(!M.Same(b, b2), "a new one does");
        b = a.Clone(); b.Mates[0].Items[SquadSoldier.Back] = new PresetItem { Name = "SHOTGUN", Pack = "Vanilla" }; check(!M.Same(a, b) && M.Parse(M.Lines(b), "n").Mates[0].Items[SquadSoldier.Back].Name == "SHOTGUN", "a soldier's second weapon is saved");
        var odd = M.Parse(new[] { "junk", "=x", "0.soldier=Radio", "8.soldier=Radio", "2.soldier=Wizard", "2.main=x", "3.soldier=99", "1.soldier=radio", "4.soldier=Radio", "4.hat=x", "you.shoes=1", "name=" }, "odd");
        check(odd.Count == 2 && odd.Mates[0].Kind == SquadKind.Radio && odd.Mates[3].Kind == SquadKind.Rifleman && odd.Name == "odd" && odd.Yours == null, "an edited file");

        // names and words
        var all = M.Starters(); check(M.UniqueName("full squad", all) == "full squad 2" && M.UniqueName("Full squad", all, "full-squad") == "Full squad" && M.UniqueName(" ", all) == "My squad", "names");
        check(M.UniqueName(new string('x', 40), new[] { new SquadSetup { Name = new string('x', 24) } }).Length <= M.MaxName, "long names");
        check(M.NewId("Full squad", all.Select(x => x.Id)) == "full-squad-2" && M.NewId("???", new string[0]) == "squad", "ids");
        foreach (var k in M.Kinds) check(M.Name(k).Length > 0 && M.Icon(k).Length > 0 && M.Text(k).Length > 0 && (k == SquadKind.Rifleman) == (M.Without(k).Length == 0), "words for " + k);
        foreach (var k in M.Kinds) check((k == SquadKind.Rifleman) == (M.Weakness(k).Length == 0), "every specialist costs something: " + k);
        check(M.Kinds.Select(M.Icon).Distinct().Count() == M.Kinds.Length, "nobody shares an icon");
        check(M.Name(SquadKind.Marksman) == "Marksman + drone" && M.Size(0) == "Only you" && M.Size(1) == "You and 1 soldier" && M.Size(7) == "You and 7 soldiers", "words");
        check(M.LeftBehind(SquadJob.Radio) == "No radio operator in your squad", "wheel line");
        var some = M.Starters()[0]; check(M.Line(some) == (some.Count == 0 ? "Only you" : some.Name + ", " + (some.Count + 1) + " soldiers") && M.Line(new SquadSetup { Name = "x" }) == "Only you", "the main menu says who comes along");
        Console.WriteLine("SquadPlanTests: " + run + " checks, " + failed + " failed");
        return failed;
    }
    static void check(bool c) { check(c, "clone"); }
}
