using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class PresetTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }

    static PresetWeapon W(string name, SlotKind kind, string pack = "Vanilla", string ws = "", bool allowed = true)
        => new PresetWeapon { Name = name, Kind = kind, Pack = pack, WorkshopId = ws, Allowed = allowed, NotAllowedReason = allowed ? "" : "Not allowed for RAVEN", Ref = name + "#" + ws };

    static LoadoutPreset P(string name, params string[] slots)
    {
        var p = new LoadoutPreset { Id = name.ToLowerInvariant(), Name = name };
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;          // not stored
            p.Stored[i] = true;
            p.Items[i] = slots[i] == "-" ? null : new PresetItem { Name = slots[i], Pack = "Vanilla" };
        }
        return p;
    }

    public static int Run()
    {
        var ak = W("AK-5C", SlotKind.Primary);
        var pistol = W("Pistol", SlotKind.Secondary);
        var medkit = W("Medkit", SlotKind.Gear);
        var ammo = W("Ammo Bag", SlotKind.Gear);
        var rpg = W("RPG", SlotKind.LargeGear);
        var frag = W("Frag", SlotKind.Gear); frag.Grenade = true;
        var binos = W("Binoculars", SlotKind.Gear); binos.Binoculars = true;
        var modGun = W("SIG-AR", SlotKind.Primary, "Modern Arms", "123");
        var banned = W("Kv-SMG", SlotKind.Primary, allowed: false);
        var all = new List<PresetWeapon> { ak, pistol, medkit, ammo, rpg, frag, binos, modGun, banned };
        Func<PresetItem, PresetWeapon> find = it => all.FirstOrDefault(w => w.Name == it.Name && w.WorkshopId == it.WorkshopId);
        Func<PresetWeapon, string> refOf = w => (string)w.Ref;
        Func<string, SlotKind?> kindOf = r => r == null ? (SlotKind?)null : all.First(w => (string)w.Ref == r).Kind;

        // ---- army keys ----
        Eq("file:marines", Presets.ArmyKey("Marines", "USMC", "EAGLE", 0), "team file wins");
        Eq("name:usmc", Presets.ArmyKey("", "USMC", "EAGLE", 0), "custom team name");
        Eq("side:1", Presets.ArmyKey(null, "RAVEN", "RAVEN", 1), "default team = side");
        Eq("side:0", Presets.ArmyKey("", "eagle", "EAGLE", 0), "default name, any case");
        Eq("USMC (Marines)", Presets.ArmyLabel("Marines", "usmc"), "label with file");
        Eq("EAGLE", Presets.ArmyLabel("", "Eagle"), "label without file");

        // ---- check ----
        var current = new object[] { refOf(ak), refOf(pistol), refOf(medkit), refOf(ammo), null, refOf(frag), refOf(binos) };
        var same = P("Same", "AK-5C", "Pistol", "Medkit", "Ammo Bag", "-", "Frag", "Binoculars");
        var c = Presets.Check(same, find, current, true, true);
        Eq(true, c.InUse, "identical preset is in use");
        Eq(PresetSlotState.Equipped, c.Slots[4].State, "saved nothing over nothing = equipped");

        var mixed = P("Mixed", "SIG-AR", "Pistol", "Ghost Gun", "RPG", "-", null, "Binoculars");
        mixed.Items[0].WorkshopId = "123"; mixed.Items[0].Pack = "Modern Arms";
        mixed.Items[2].Pack = "Old Pack"; mixed.Items[2].WorkshopId = "999";
        c = Presets.Check(mixed, find, current, true, true);
        Eq(PresetSlotState.Ok, c.Slots[0].State, "mod weapon matched by name + workshop id");
        Eq(PresetSlotState.Equipped, c.Slots[1].State, "already equipped");
        Eq(PresetSlotState.Missing, c.Slots[2].State, "missing weapon");
        Eq("Not installed (Old Pack, Workshop 999)", c.Slots[2].Reason, "missing reason names the pack");
        Eq(PresetSlotState.Ok, c.Slots[3].State, "large gear");
        Eq(PresetSlotState.Equipped, c.Slots[4].State, "nothing over nothing");
        Eq(PresetSlotState.Empty, Presets.Check(mixed, find, new object[] { null, null, null, null, refOf(frag) }, true, true).Slots[4].State, "empty slot that holds something now");
        Eq(PresetSlotState.NotSaved, c.Slots[5].State, "grenade not saved");
        Eq(1, c.UnavailableCount, "one unavailable");
        Eq(false, c.Compatible, "not compatible");
        Eq(false, c.InUse, "not in use");

        // Same name, different source: never substituted.
        var other = P("Other", "SIG-AR");
        c = Presets.Check(other, find, current, true, true);
        Eq(PresetSlotState.Missing, c.Slots[0].State, "same name from another pack is not a match");

        var restricted = P("Restricted", "Kv-SMG", null, "RPG");
        c = Presets.Check(restricted, find, current, true, true);
        Eq(PresetSlotState.Restricted, c.Slots[0].State, "team rules");
        Eq("Not allowed for RAVEN", c.Slots[0].Reason, "restricted reason");
        Eq(PresetSlotState.Restricted, c.Slots[2].State, "large gear can't sit in gear 3");

        var wrongSlot = P("Wrong", "Pistol", null, null, null, null, "Medkit");
        c = Presets.Check(wrongSlot, find, current, true, true);
        Eq(PresetSlotState.Restricted, c.Slots[0].State, "secondary in primary slot");
        Eq(PresetSlotState.Restricted, c.Slots[5].State, "non-grenade in grenade slot");
        c = Presets.Check(wrongSlot, find, current, false, true);
        Eq(PresetSlotState.NotSaved, c.Slots[5].State, "grenade slot switched off");

        // ---- plan ----
        var cur = new Loadout<string> { Primary = refOf(ak), Secondary = refOf(pistol), Gear1 = refOf(medkit), Gear2 = refOf(ammo), Gear3 = refOf(frag) };
        var kept = new List<int>();
        c = Presets.Check(mixed, find, current, true, true);
        var plan = Presets.Plan(cur, c, refOf, kindOf, kept);
        Eq("SIG-AR#123", plan.Primary, "plan primary");
        Eq("Medkit#", plan.Gear1, "missing gear 3 keeps current");
        Eq("RPG#", plan.Gear2, "large gear");
        Eq(null, plan.Gear3, "large gear empties gear 5");
        Eq("2", string.Join(",", kept.Select(k => k.ToString()).ToArray()), "kept slots");
        Eq("AK-5C#", cur.Primary, "plan doesn't touch the current loadout");

        // Gear 4 unavailable (kept large) while gear 5 is set: gear 5 can't fit, reported as kept.
        var curLarge = new Loadout<string> { Primary = refOf(ak), Gear2 = refOf(rpg) };
        var p2 = P("P2", null, null, null, "Missing Thing", "Ammo Bag");
        kept.Clear();
        plan = Presets.Plan(curLarge, Presets.Check(p2, find, new object[7], true, true), refOf, kindOf, kept);
        Eq("RPG#", plan.Gear2, "kept large gear");
        Eq(null, plan.Gear3, "gear 5 cleared next to large gear");
        Eq("3,4", string.Join(",", kept.Select(k => k.ToString()).ToArray()), "both reported");

        // Preset untouched by checking and planning.
        Eq("Ghost Gun", mixed.Items[2].Name, "saved preset unchanged");
        Eq("999", mixed.Items[2].WorkshopId, "saved workshop id unchanged");

        var lines = Presets.UnavailableLines(mixed, Presets.Check(mixed, find, current, true, true), i => "MEDKIT");
        Eq(1, lines.Count, "one confirm line");
        Eq("GEAR 3: Ghost Gun  -  Not installed (Old Pack, Workshop 999). Keeps MEDKIT.", lines[0], "confirm line");

        // ---- filters ----
        var a = P("Bravo"); a.ArmyKey = "side:0"; a.ArmyLabel = "EAGLE";
        var b = P("alpha", null, null, "Ammo Bag");
        var d = P("Charlie", "Kv-SMG"); d.ArmyKey = "side:1";
        var presets = new List<LoadoutPreset> { a, b, d };
        Func<LoadoutPreset, PresetCheck> chk = p => Presets.Check(p, find, current, true, true);
        Eq("alpha,Bravo,Charlie", Names(Presets.Filter(presets, PresetFilter.All, "side:0", chk, null)), "all, by name");
        Eq("Charlie,alpha,Bravo", Names(Presets.Filter(presets, PresetFilter.All, "side:0", chk, "charlie")), "default first");
        Eq("Bravo", Names(Presets.Filter(presets, PresetFilter.ThisArmy, "side:0", chk, null)), "this army");
        Eq("alpha,Bravo", Names(Presets.ForDeploy(presets, "side:0", null)), "deploy column: global + this army");
        string sn, ss;
        Presets.SelectorText(2, 1, "Eagle loadout 2", out sn, out ss);
        Eq("EAGLE LOADOUT 2|2 / 2  ·  ACTIVE", sn + "|" + ss, "selector: active preset");
        Presets.SelectorText(3, -1, null, out sn, out ss);
        Eq("Custom loadout|3 presets  ·  not saved", sn + "|" + ss, "selector: no match");
        Presets.SelectorText(0, -1, null, out sn, out ss);
        Eq("No presets yet", sn, "selector: none");
        Eq(0, Presets.StepIndex(3, 2, 1), "RB wraps last -> first");
        Eq(2, Presets.StepIndex(3, 0, -1), "LB wraps first -> last");
        Eq(1, Presets.StepIndex(3, 0, 1), "RB next");
        Eq(0, Presets.StepIndex(3, -1, 1), "RB from custom -> first");
        Eq(2, Presets.StepIndex(3, -1, -1), "LB from custom -> last");
        Eq(-1, Presets.StepIndex(0, -1, 1), "no presets");
        Eq(0, Presets.StepIndex(1, 0, 1), "one preset stays");
        Eq("Charlie,alpha", Names(Presets.ForDeploy(presets, "side:1", "charlie")), "deploy column: other army, default first");
        Eq("alpha", Names(Presets.ForDeploy(presets, "", null)), "deploy column: no army key -> global only");
        Eq("alpha,Bravo", Names(Presets.Filter(presets, PresetFilter.Compatible, "side:0", chk, null)), "compatible");
        Eq("All armies  ·  Compatible", Presets.Summary(b, chk(b), false), "summary global");
        Eq("EAGLE  ·  Default  ·  In use", Presets.Summary(a, chk(a), true), "summary default, nothing stored = in use");

        // ---- names, ids, duplicate ----
        Eq("Alpha 2", Presets.UniqueName("Alpha", presets), "unique name");
        Eq("Bravo", Presets.UniqueName("Bravo", presets, "bravo"), "own name allowed when renaming");
        Eq("assault-kit", Presets.NewId("Assault  Kit!", new string[0]), "id slug");
        Eq("assault-kit-2", Presets.NewId("Assault Kit", new[] { "assault-kit" }), "id unique");
        Eq("loadout", Presets.NewId("!!!", new string[0]), "id fallback");
        var dup = Presets.Duplicate(mixed, presets);
        Eq("Mixed copy", dup.Name, "duplicate name");
        dup.Items[0].Name = "Changed";
        Eq("SIG-AR", mixed.Items[0].Name, "duplicate is a deep copy");

        // ---- file round trip ----
        mixed.ArmyKey = "file:marines"; mixed.ArmyLabel = "USMC (Marines)";
        var back = Presets.Parse(Presets.Lines(mixed), "mixed");
        Eq(string.Join("\n", Presets.Lines(mixed).ToArray()), string.Join("\n", Presets.Lines(back).ToArray()), "round trip");
        Eq(false, back.Stored[5], "unsaved slot stays unsaved");
        Eq(true, back.Stored[4] && back.Items[4] == null, "nothing stays nothing");
        Eq("123", back.Items[0].WorkshopId, "workshop id kept");
        Eq("file:marines", back.ArmyKey, "association kept");
        var junk = Presets.Parse(new[] { "garbage", "slot.unknown=X", "pack.primary=Orphan", "name=" + new string('x', 50) }, "j");
        Eq(32, junk.Name.Length, "long name cut");
        Eq(false, junk.Stored.Any(s => s), "junk lines ignored");

        // ---- cosmetic icon (deployment refinement): optional line, backward compatible ----
        Eq(false, Presets.Lines(mixed).Any(l => l.StartsWith("icon=")), "no icon = no icon line (old format unchanged)");
        Eq("", back.Icon, "old file has no icon");
        Eq("loadout.custom", TacticalIcons.Loadout(back.Icon), "no icon shows Custom");
        mixed.Icon = "loadout.recon";
        var withIcon = Presets.Parse(Presets.Lines(mixed), "mixed");
        Eq("loadout.recon", withIcon.Icon, "icon round trip");
        Eq("123", withIcon.Items[0].WorkshopId, "icon keeps the other fields");
        Eq("file:marines", withIcon.ArmyKey, "icon keeps team scope");
        Eq("loadout.recon", Presets.Duplicate(mixed, presets).Icon, "duplicate keeps the icon");
        Eq("loadout.recon", mixed.Clone().Icon, "clone keeps the icon");
        var odd = Presets.Parse(new[] { "name=Odd", "icon=loadout.laser_shark" }, "odd");
        Eq("loadout.laser_shark", odd.Icon, "unknown icon kept as written (not overwritten)");
        Eq("loadout.custom", TacticalIcons.Loadout(odd.Icon), "unknown icon shows Custom");
        Eq("icon=loadout.laser_shark", Presets.Lines(odd).FirstOrDefault(l => l.StartsWith("icon=")), "unknown icon written back unchanged");
        mixed.Icon = "";

        var mem = new PresetMemory();
        mem.Defaults["file:a|b"] = "kit"; mem.LastUsed["side:0"] = "kit"; mem.LastUsed["side:1"] = "other";
        var mem2 = PresetMemory.Parse(mem.Lines());
        Eq("kit", mem2.DefaultFor("file:a|b"), "army key with a bar");
        Eq("other", mem2.LastFor("side:1"), "last used");
        mem2.Forget("kit");
        Eq(null, mem2.DefaultFor("file:a|b"), "forget default");
        Eq(null, mem2.LastFor("side:0"), "forget last");
        Eq("other", mem2.LastFor("side:1"), "others stay");

        // ---- editing ----
        var ed = mixed.Clone();
        Presets.SetSlot(ed, 4, new PresetItem { Name = "Ammo Bag", Pack = "Vanilla" }, false);
        Eq("Ammo Bag", ed.Items[4].Name, "set gear 5");
        Presets.SetSlot(ed, 3, new PresetItem { Name = "RPG", Pack = "Vanilla" }, true);
        Eq(true, ed.Stored[4] && ed.Items[4] == null, "large gear empties gear 5");
        Presets.SetSlot(ed, 5, null, false);
        Eq(true, ed.Stored[5] && ed.Items[5] == null, "set nothing stores the slot");
        Eq(false, Presets.SameContent(ed, mixed), "edited differs");
        Eq(true, Presets.SameContent(mixed.Clone(), mixed), "clone same");
        Eq("SIG-AR", mixed.Items[0].Name, "editing a clone leaves the preset");
        Eq(false, Presets.EditorAccepts(4, ammo, true), "no gear 5 next to large gear");
        Eq(false, Presets.EditorAccepts(4, rpg, false), "no large gear in gear 5");
        Eq(true, Presets.EditorAccepts(3, rpg, false), "large gear in gear 4");
        Eq(false, Presets.EditorAccepts(2, rpg, false), "no large gear in gear 3");
        Eq(true, Presets.EditorAccepts(5, frag, false), "grenade slot takes grenades");

        Console.WriteLine("Presets: " + (run - failed) + "/" + run + " passed");
        return failed;
    }

    static string Names(IEnumerable<LoadoutPreset> l) => string.Join(",", l.Select(p => p.Name).ToArray());
}
