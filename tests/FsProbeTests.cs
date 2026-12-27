// FS-01a fire support probe rules (FsProbeModel.cs): tiers, vanilla-only picks, truthful reasons, sky and designation verdicts.
using System;
using System.Collections.Generic;
using RavenfieldController;

static class FsProbeTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static FsProjectile Shell(string name, float range, float dmg = 400f, bool vanilla = true, bool audio = true)
    {
        return new FsProjectile { Prefab = name, Vanilla = vanilla, Kind = FsKind.Exploding, Damage = dmg, Range = range, Speed = 200f, Lifetime = 5f, Audio = audio, ImpactFx = true };
    }

    public static int Run()
    {
        run = failed = 0;
        // Tiers.
        Eq("Light", FsProbeModel.Classify(Shell("a", 4f)).ToString(), "small blast = Light");
        Eq("Heavy", FsProbeModel.Classify(Shell("b", 8f)).ToString(), "shell = Heavy");
        Eq("VeryHeavy", FsProbeModel.Classify(Shell("c", 15f)).ToString(), "bomb = VeryHeavy");
        Eq("None", FsProbeModel.Classify(Shell("d", 8f, 20f)).ToString(), "weak pop is no tier");
        Eq("None", FsProbeModel.Classify(new FsProjectile { Kind = FsKind.Other, Damage = 70 }).ToString(), "bullets are no tier");
        Eq("None", FsProbeModel.Classify(new FsProjectile { Kind = FsKind.Grenade, Damage = 300, Range = 8 }).ToString(), "frag grenades are not shells");
        Eq("Smoke", FsProbeModel.Classify(new FsProjectile { Kind = FsKind.Grenade, SmokeWeapon = true }).ToString(), "smoke weapon = Smoke");
        Eq("None", FsProbeModel.Classify(null).ToString(), "null");

        // Picks: vanilla only, never a Workshop substitute.
        var all = new List<FsProjectile> { Shell("ws-shell", 9f, 900f, vanilla: false), Shell("tank", 8f), Shell("rocket", 5f) };
        var art = FsProbeModel.Pick(all, FsSupport.Artillery);
        Eq("tank", art.Choice == null ? "-" : art.Choice.Prefab, "artillery picks the vanilla shell over a stronger Workshop one");
        Eq("vanilla Heavy", art.Reason, "artillery reason");
        var pre = FsProbeModel.Pick(all, FsSupport.PrecisionStrike);
        Eq("tank", pre.Choice == null ? "-" : pre.Choice.Prefab, "precision falls back to Heavy without a vanilla bomb");
        Eq("vanilla Heavy (fallback tier)", pre.Reason, "fallback is labelled");
        var onlyWs = new List<FsProjectile> { Shell("ws-bomb", 20f, 900f, vanilla: false) };
        var p2 = FsProbeModel.Pick(onlyWs, FsSupport.PrecisionStrike);
        Eq("-", p2.Choice == null ? "-" : p2.Choice.Prefab, "Workshop bomb is not used");
        Eq("no vanilla VeryHeavy/Heavy round (1 Workshop rounds not used)", p2.Reason, "truthful reason names Workshop rounds");
        Eq("no Heavy/Light round loaded", FsProbeModel.Pick(new List<FsProjectile>(), FsSupport.Artillery).Reason, "nothing loaded");

        // Ranking: audio + effect first, then flight length.
        var quiet = Shell("quiet", 8f, 600f, audio: false);
        var loud = Shell("loud", 8f, 300f);
        Eq("loud", FsProbeModel.Best(new[] { quiet, loud }, FsTier.Heavy).Prefab, "a round with sound beats a stronger silent one");
        var shortLife = Shell("short", 8f); shortLife.Lifetime = 0.2f;
        Eq("False", FsProbeModel.LongEnough(shortLife).ToString(), "short lifetime flagged");
        Eq("loud", FsProbeModel.Best(new[] { shortLife, loud }, FsTier.Heavy).Prefab, "long enough beats short at equal fx");

        // Smoke needs a verified occluder.
        var smokeNo = new FsProjectile { Prefab = "smk", Vanilla = true, Kind = FsKind.Grenade, SmokeWeapon = true, Occluders = 0 };
        Eq("-", FsProbeModel.Pick(new[] { smokeNo }, FsSupport.Smoke).Choice == null ? "-" : "x", "smoke without occluder not picked");
        Eq("vanilla smoke round has no AI vision occluder (layer 23) in its prefab", FsProbeModel.Pick(new[] { smokeNo }, FsSupport.Smoke).Reason, "smoke reason");
        var smokeYes = new FsProjectile { Prefab = "smk2", Vanilla = true, Kind = FsKind.Grenade, SmokeWeapon = true, Occluders = 1 };
        Eq("smk2", FsProbeModel.Pick(new[] { smokeNo, smokeYes }, FsSupport.Smoke).Choice.Prefab, "smoke with occluder picked");

        // Sky.
        Eq("Clear", FsProbeModel.Sky(300f, false).ToString(), "ray reaches the point");
        Eq("Clear", FsProbeModel.Sky(298.5f, false).ToString(), "within slack");
        Eq("Blocked", FsProbeModel.Sky(250f, false).ToString(), "roof 50 m up");
        Eq("Blocked", FsProbeModel.Sky(300f, true).ToString(), "one-sided ceiling seen only from below");
        Eq("NoGround", FsProbeModel.Sky(float.NaN, false).ToString(), "nothing hit");
        Eq("NoGround", FsProbeModel.Sky(320f, false).ToString(), "went past the point");
        Eq("50", FsProbeModel.BlockerHeight(250f).ToString(), "blocker height");

        // Designation.
        Eq("refuse: nothing under the aim", FsProbeModel.Designation(false, 0, FsSky.Clear, 0), "no hit");
        Eq("refuse: too close (12 m)", FsProbeModel.Designation(true, 12f, FsSky.Clear, 0), "min range");
        Eq("refuse: out of range (950 m)", FsProbeModel.Designation(true, 950f, FsSky.Clear, 0), "max range");
        Eq("refuse: no clear sky", FsProbeModel.Designation(true, 200f, FsSky.Blocked, 0), "sky");
        Eq("ok, danger close (2 friendly)", FsProbeModel.Designation(true, 200f, FsSky.Clear, 2), "danger close is a warning");
        Eq("ok", FsProbeModel.Designation(true, 200f, FsSky.Clear, 0), "ok");

        Console.WriteLine("FsProbeTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
