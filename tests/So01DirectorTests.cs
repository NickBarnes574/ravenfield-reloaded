// SO-01b director (So01DirectorModel.cs): settings, composition preference + fallbacks, flag choice, budgets,
// ledger (cumulative + living), clamped navmesh gap, marksman labels, perf summary.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RavenfieldController;

class FakeExfil { public bool AllAttackersPickedUp() { return false; } public static bool Other() { return false; } }

static class So01DirectorTests
{
    // ExfilHelicopter.Update tail on EA41, with RavenM's label wrongly on the call (index 9 after playerIsInside).
    static List<CodeInstruction> ExfilTail(bool ravenmLabel, out Label lbl)
    {
        var call = typeof(FakeExfil).GetMethod("AllAttackersPickedUp");
        lbl = default(Label);
        var c = new List<CodeInstruction>
        {
            new CodeInstruction(OpCodes.Ldfld, null), new CodeInstruction(OpCodes.Brfalse_S, null),
            new CodeInstruction(OpCodes.Ldsfld, null), new CodeInstruction(OpCodes.Ldc_I4_0), new CodeInstruction(OpCodes.Stfld, null),
            new CodeInstruction(OpCodes.Ldsfld, null), new CodeInstruction(OpCodes.Ldc_I4_1), new CodeInstruction(OpCodes.Stfld, null),
            new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, call), new CodeInstruction(OpCodes.Brfalse_S, null), new CodeInstruction(OpCodes.Ret),
        };
        if (ravenmLabel) { lbl = (Label)Activator.CreateInstance(typeof(Label), BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { 7 }, null); c[9].labels.Add(lbl); c[1].operand = lbl; }
        return c;
    }

    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static So01Flag Ok(int i, float distScenario, int turrets = 0)
    {
        return new So01Flag { Index = i, Name = "F" + i, ContainerPoints = 4, NavmeshGap = 0.5f, LandToScenario = true, DistInsertion = 400, DistScenario = distScenario, TurretsActive = turrets, Turrets = turrets };
    }
    static So01Loop Inf(int pts = 6) { return new So01Loop { Type = "Infantry", Points = pts, Length = 800, StartDistInsertion = 500 }; }
    static So01Settings On(int density = 0) { return new So01Settings { Enhanced = true, Density = density }; }
    static string Kinds(So01Plan p) { return string.Join(",", p.Encounters.Select(e => e.Kind).ToArray()); }

    public static int Run()
    {
        run = failed = 0;
        var mission = new So01Mission { NativeDefendersAlive = 20 };
        var flags = new List<So01Flag> { Ok(0, 200), Ok(1, 300), Ok(2, 250) };
        var loops = new List<So01Loop> { Inf() };

        // Settings: defaults and round trip from the match settings fields.
        var d = So01Settings.From(new Dictionary<string, string>());
        Eq("Native", d.ToString(), "default mission is Native");
        Eq("0", d.Density.ToString(), "default density Light");
        var f = So01Settings.From(new Dictionary<string, string> { { So01Settings.KMission, "1" }, { So01Settings.KDensity, "9" }, { So01Settings.KPatrols, "0" }, { So01Settings.KSeed, "42" } });
        Eq("True|2|False|True|42", f.Enhanced + "|" + f.Density + "|" + f.Patrols + "|" + f.Garrisons + "|" + f.Seed, "fields parse, density clamped");

        // Native mission and co-op never plan anything.
        var pn = So01DirectorModel.Plan(new So01Settings(), mission, flags, loops, 1);
        Eq("True|Mission is Native", pn.Native + "|" + pn.NativeReason, "native plans nothing");
        var pc = So01DirectorModel.Plan(On(), new So01Mission { Coop = true }, flags, loops, 1);
        Eq("True", (pc.Native && pc.NativeReason.Contains("co-op")).ToString(), "co-op stays native");

        // Light = 1 patrol, and a garrison post at every eligible flag (IM-02).
        var pl = So01DirectorModel.Plan(On(), mission, flags, loops, 7);
        Eq("patrol|3", Kinds(pl) + "|" + pl.Posts.Count, "Light: 1 patrol, a post at every flag");
        Eq("4|4", pl.Bots + "|" + pl.Budget, "Light patrol budget");
        Eq("10,13,20", string.Join(",", new[] { 0, 1, 2 }.Select(x => So01DirectorModel.Budget(x).ToString()).ToArray()), "extra enemies alive at once by density");
        Eq("observer,rifleman,marksman", string.Join(",", pl.Posts[0].Roles.ToArray()), "garrison roles");

        // Only garrisons supported -> more garrisons within budget; only patrols -> more patrols; neither -> native.
        var pg = So01DirectorModel.Plan(On(), mission, flags, new List<So01Loop>(), 7);
        Eq("|3|False", Kinds(pg) + "|" + pg.Posts.Count + "|" + pg.Native, "posts without any patrol loop");
        Eq("True", (pg.Bots <= pg.Budget).ToString(), "garrison fill within budget");
        var pp = So01DirectorModel.Plan(On(), mission, new List<So01Flag>(), loops, 7);
        Eq("patrol,patrol", Kinds(pp), "patrols fill when no flag");
        var none = So01DirectorModel.Plan(On(), mission, new List<So01Flag>(), new List<So01Loop>(), 7);
        Eq("True|no supported encounter on this map", none.Native + "|" + none.NativeReason, "nothing supported -> native with reason");
        Eq("True", none.Notes.Any(n => n.StartsWith("garrisons: no eligible flag")).ToString(), "skip note for garrisons");
        Eq("True", none.Notes.Any(n => n.StartsWith("patrols: no usable")).ToString(), "skip note for patrols");

        // Toggles.
        var noG = On(); noG.Garrisons = false;
        Eq("patrol,patrol|0", Kinds(So01DirectorModel.Plan(noG, mission, flags, loops, 7)) + "|" + So01DirectorModel.Plan(noG, mission, flags, loops, 7).Posts.Count, "garrisons off");
        var allOff = On(); allOff.Garrisons = false; allOff.Patrols = false;
        Eq("every encounter type is off in Advanced", So01DirectorModel.Plan(allOff, mission, flags, loops, 7).NativeReason, "all off");
        var noRoles = On(); noRoles.Marksmen = false; noRoles.Observers = false;
        Eq("rifleman,rifleman,rifleman", string.Join(",", So01DirectorModel.Plan(noRoles, mission, flags, loops, 7).Posts[0].Roles.ToArray()), "roles off");

        // Any near flag can come first, with or without turrets; a far one only when no near flag is left.
        var tflags = new List<So01Flag> { Ok(0, 100), Ok(1, 500, 2), Ok(2, 120), Ok(3, 900, 4) };
        var first = new HashSet<int>();
        for (int seed = 1; seed < 60; seed++) first.Add(So01DirectorModel.Plan(On(), mission, tflags, loops, seed).Posts[0].Flag);
        Eq("0,1,2", string.Join(",", first.OrderBy(x => x).Select(x => x.ToString()).ToArray()), "garrison flags vary, far flag not first");
        Eq("3", So01DirectorModel.Plan(On(), mission, new List<So01Flag> { Ok(3, 900) }, loops, 5).Posts[0].Flag.ToString(), "far flag used when it is the only one");

        // Same seed, same plan; garrison targets are always distinct.
        Eq(string.Join(";", So01DirectorModel.Plan(On(2), mission, flags, loops, 99).Encounters.Select(e => e.ToString()).ToArray()),
           string.Join(";", So01DirectorModel.Plan(On(2), mission, flags, loops, 99).Encounters.Select(e => e.ToString()).ToArray()), "seeded plan is repeatable");
        var heavy = So01DirectorModel.Plan(On(2), mission, flags, loops, 3);
        var gt = heavy.Posts.Select(e => e.Flag).ToList();
        Eq(gt.Count.ToString(), gt.Distinct().Count().ToString(), "one garrison per flag");
        Eq("True", (heavy.Bots <= 20 && heavy.Encounters.Count(e => e.Kind == "patrol") <= 3).ToString(), "Heavy within budget and patrol max");

        // Live cap shrinks the plan; tiny map = 1 garrison.
        var full = So01DirectorModel.Plan(On(), new So01Mission { NativeDefendersAlive = 52 }, flags, loops, 7);
        Eq("4|patrol", full.Room + "|" + Kinds(full), "only 4 room under the 56 cap");
        var longMission = So01DirectorModel.Plan(On(), new So01Mission { NativeDefendersAlive = 37 }, flags, loops, 7);
        Eq("False|4", longMission.Native + "|" + longMission.Room, "long mission (37 native defenders) still gets the Light patrol");
        var capped = So01DirectorModel.Plan(On(), new So01Mission { NativeDefendersAlive = 55 }, new List<So01Flag>(), loops, 7);
        Eq("True", (capped.Native && capped.NativeReason.StartsWith("no budget")).ToString(), "no room -> native, reason");
        var tiny = So01DirectorModel.Plan(On(2), new So01Mission { TinyMap = true }, flags, new List<So01Loop>(), 7);
        Eq("1", tiny.Posts.Count.ToString(), "tiny map: one garrison");

        // Loops near insertion or too short are skipped with a reason.
        var near = new So01Loop { Type = "Infantry", Points = 5, StartDistInsertion = 90 };
        Eq("loop start within 150 m of insertion", So01DirectorModel.LoopProblem(near), "loop start near insertion");
        Eq("", Kinds(So01DirectorModel.Plan(On(), mission, flags, new List<So01Loop> { near, Inf(1) }, 7)), "bad loops -> garrisons only");

        // Ledger: cumulative and living limits, defender cap, disable after failure.
        var l = new So01Ledger { Budget = 8 };
        Eq("null", l.Admit(3, 20, 40) ?? "null", "first garrison admitted");
        l.Record(3);
        Eq("null", l.Admit(4, 23, 40) ?? "null", "patrol admitted");
        l.Record(4);
        Eq("True", (l.Admit(3, 27, 40) ?? "").StartsWith("cumulative").ToString(), "cumulative limit");
        l.Living = 0;   // everyone died: cumulative still blocks (no silent refill)
        Eq("True", (l.Admit(3, 20, 40) ?? "").StartsWith("cumulative").ToString(), "dead encounter actors still count as created");
        var l2 = new So01Ledger { Budget = 8, Created = 0, Living = 6 };
        Eq("True", (l2.Admit(3, 20, 40) ?? "").StartsWith("living").ToString(), "living limit");
        Eq("True", (new So01Ledger { Budget = 8 }.Admit(3, 38, 40) ?? "").StartsWith("defender cap").ToString(), "defender cap");
        var l3 = new So01Ledger { Budget = 8 }; l3.Disable("garrison F1: NullReferenceException");
        Eq("True", (l3.Admit(3, 0, 40) ?? "").StartsWith("generation disabled").ToString(), "disabled after failure");

        // Clamped gap: a point above the middle of a big triangle is ~0 away even though its centre is far.
        float[] A = { 0, 0, 0 }, B = { 40, 0, 0 }, C = { 0, 0, 40 };
        var onTri = new float[] { 30, 0.4f, 5 };
        var cl = So01DirectorModel.ClosestOnTriangle(onTri, A, B, C);
        Eq("0.4", So01DirectorModel.WorstGap(new[] { onTri }, new[] { cl }).ToString("0.0"), "clamped gap above the triangle");
        float cx = 40f / 3, cz = 40f / 3;   // SO-01a measured to the centroid instead
        float centroidGap = (float)Math.Sqrt((30 - cx) * (30 - cx) + 0.16 + (5 - cz) * (5 - cz));
        Eq("True", (centroidGap > So01ProbeModel.NavmeshTolerance).ToString(), "centroid distance would wrongly reject it");
        var outside = new float[] { 50, 0, -5 };
        Eq("11.2", So01DirectorModel.WorstGap(new[] { outside }, new[] { So01DirectorModel.ClosestOnTriangle(outside, A, B, C) }).ToString("0.0"), "outside the triangle: distance to the corner");
        var edge = new float[] { 20, 0, -2 };
        Eq("2.0", So01DirectorModel.WorstGap(new[] { edge }, new[] { So01DirectorModel.ClosestOnTriangle(edge, A, B, C) }).ToString("0.0"), "beside an edge");
        Eq("-1", So01DirectorModel.WorstGap(new[] { onTri }, new float[][] { null }).ToString(), "no node -> unknown");
        Eq("2.0", So01DirectorModel.WorstGap(new[] { onTri, edge }, new[] { cl, So01DirectorModel.ClosestOnTriangle(edge, A, B, C) }).ToString("0.0"), "worst of several positions");

        // Marksman labels follow the real weapon.
        Eq("marksman", So01DirectorModel.MarksmanLabel(true, true), "sniper weapon");
        Eq("long-range rifleman", So01DirectorModel.MarksmanLabel(true, false), "far, not sniper");
        Eq("True", So01DirectorModel.MarksmanLabel(false, false).StartsWith("rifleman").ToString(), "degraded");

        // Perf: 99 frames of 10 ms + 1 of 50 ms.
        var frames = Enumerable.Repeat(10f, 99).Concat(new[] { 50f }).ToList();
        var w = So01DirectorModel.Perf(frames);
        Eq("96.2|50|50|20.0", w.AvgFps.ToString("0.0") + "|" + w.WorstMs + "|" + w.P99Ms + "|" + w.OnePctLowFps.ToString("0.0"), "perf window");
        Eq("0", So01DirectorModel.Perf(new List<float>()).Frames.ToString(), "empty window");

        // Attack helicopter: opt-in, Standard/Heavy, reserved first, skip reasons, roam list, crew seats.
        var heli = On(1); heli.AttackHeli = true;
        var hm = new So01Mission { NativeDefendersAlive = 20, ArmyAttackHelis = 2 };
        var hp = So01DirectorModel.Plan(heli, hm, flags, loops, 7);
        Eq("heli,patrol", Kinds(hp), "Standard + heli: heli reserved first, then the patrol");
        Eq("True", (hp.Bots <= hp.Budget).ToString(), "heli plan within budget");
        Eq("False", So01DirectorModel.Plan(On(1), hm, flags, loops, 7).Encounters.Any(e => e.Kind == "heli").ToString(), "toggle off by default");
        Eq("1,2,0,1", string.Join(",", new[] { new So01Settings().AirReconIndex, So01Settings.NextAirRecon(1, 1), So01Settings.NextAirRecon(2, 1), So01Settings.NextAirRecon(2, -1) }.Select(x => x.ToString()).ToArray()), "aerial recon row: drones by default, three choices");
        Eq("3,0,2", new So01Settings { AttackHeli = true, DroneObs = false }.AirReconIndex + "," + So01Settings.NextAirRecon(3, 1) + "," + So01Settings.NextAirRecon(3, -1), "aerial recon row: an old helicopter-only setup");
        var hl = On(0); hl.AttackHeli = true;
        var hlp = So01DirectorModel.Plan(hl, hm, flags, loops, 7);
        Eq("False|True", hlp.Encounters.Any(e => e.Kind == "heli") + "|" + hlp.Notes.Contains("attack helicopter: not on Relaxed"), "Light: no heli, reason");
        Eq("the defending army has no attack helicopter", So01DirectorModel.HeliProblem(heli, new So01Mission(), flags), "no attack heli in the army");
        Eq("tiny map", So01DirectorModel.HeliProblem(heli, new So01Mission { TinyMap = true, ArmyAttackHelis = 1 }, flags), "tiny map");
        var nearFlags = new List<So01Flag> { Ok(0, 100) }; nearFlags[0].DistInsertion = 300;
        Eq("True", So01DirectorModel.HeliProblem(heli, hm, nearFlags).StartsWith("no flag 400").ToString(), "no flag far from insertion");
        var rf = new List<So01Flag> { Ok(0, 1), Ok(1, 1), Ok(2, 1) }; rf[1].DistInsertion = 399; rf[2].Active = false;
        Eq("0", string.Join(",", So01DirectorModel.RoamFlags(rf).Select(i => i.ToString()).ToArray()), "roam list: far, active flags only");
        Eq("0,2,3", string.Join(",", So01DirectorModel.HeliCrew(new[] { false, false, true, true, true }).Select(i => i.ToString()).ToArray()), "crew: pilot + 2 weapon seats");
        Eq("0", string.Join(",", So01DirectorModel.HeliCrew(new[] { false, false, false }).Select(i => i.ToString()).ToArray()), "crew: pilot only when no weapon seats");
        Eq("0", So01DirectorModel.HeliCrew(new bool[0]).Count.ToString(), "crew: no seats");
        var tight = So01DirectorModel.Plan(heli, new So01Mission { NativeDefendersAlive = 54, ArmyAttackHelis = 1 }, flags, loops, 7);
        Eq("True", tight.Notes.Any(n => n.StartsWith("attack helicopter: budget")).ToString(), "heli skipped when the cap leaves no room");
        Eq("True", So01Settings.From(new Dictionary<string, string> { { So01Settings.KHeli, "1" } }).AttackHeli.ToString(), "heli setting parses");

        // Exfil IL repair: RavenM's label moves from the call to the ldarg.0 before it; nothing else changes.
        Label lb;
        var bad = ExfilTail(true, out lb);
        Eq("1", ExfilIlRepair.Repair(bad, "AllAttackersPickedUp").ToString(), "one label moved");
        Eq("1|0", bad[8].labels.Count + "|" + bad[9].labels.Count, "label now on ldarg.0");
        Eq("True", (bad[1].operand is Label && (Label)bad[1].operand == bad[8].labels[0]).ToString(), "branch target is the ldarg.0");
        var vanilla = ExfilTail(false, out lb);
        Eq("0", ExfilIlRepair.Repair(vanilla, "AllAttackersPickedUp").ToString(), "vanilla IL untouched");
        var odd = ExfilTail(true, out lb); odd[8] = new CodeInstruction(OpCodes.Nop);
        Eq("0|1", ExfilIlRepair.Repair(odd, "AllAttackersPickedUp") + "|" + odd[9].labels.Count, "unexpected shape left alone");
        var st = ExfilTail(true, out lb); st[9].operand = typeof(FakeExfil).GetMethod("Other");
        Eq("0", ExfilIlRepair.Repair(st, "Other").ToString(), "static calls are never touched");

        Console.WriteLine("So01Director: " + (run - failed) + "/" + run + " passed");
        return failed + So02SideTests.Run() + So03DropTests.Run() + So04EncounterTests.Run() + So05DroneTests.Run() + So06SupportTests.Run() + So07ThreatTests.Run() + SquadTakeoverTests.Run() + ImGarrisonTests.Run() + ImAwarenessTests.Run() + ImInsertionTests.Run() + So08ConvoyTests.Run() + ImProbeTests.Run() + RoleGearTests.Run() + SquadRolesTests.Run() + SquadSwitchTests.Run() + SquadTacticsTests.Run() + SilencerTests.Run() + PdaTests.Run() + So09DogTests.Run() + AiTacticsTests.Run() + ReviveTests.Run() + SquadVehiclesTests.Run() + So11ThreatTests.Run() + HintTests.Run() + NoticeTests.Run() + ShareTests.Run() + UiSoundTests.Run() + SideOpsTests.Run() + JammerTests.Run() + SquadStealthTests.Run() + SightTests.Run();   // SO-02a side objectives, SO-03 vehicle drops (chained: tests/Main.cs stays untouched)
    }
}
