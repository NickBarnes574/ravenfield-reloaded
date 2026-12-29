using System;
using System.IO;
using System.Linq;
using System.Text;
using RavenfieldController;

static class GunKitTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL GunKitTests " + what); } }

    public static int Run(string src)
    {
        var plain = new GunBuild(); var s = plain.Stats();
        check(s.Recoil == 1f && s.Hip == 1f && s.Aim == 1f && s.Reload == 1f && s.Raise == 0f && s.Rounds == 0 && !s.Quiet && s.Zoom[0] == 2f, "gun kit: the plain build is the game's own rifle");
        check(GunBuild.Parse("").ToString() == plain.ToString() && GunBuild.Parse("x,y,,zz,1,2,3,4,5").ToString() == plain.ToString(), "gun kit: unknown parts fall back to the plain ones");
        var r = GunBuild.Parse("holo,silencer,short,vgrip,laser,p30,wide,olive");
        check(GunBuild.Parse(r.ToString()).ToString() == r.ToString() && r[GunSlot.Muzzle] == "silencer" && r[GunSlot.Paint] == "olive", "gun kit: a build survives saving");
        s = r.Stats();
        check(s.Quiet && Math.Abs(s.Recoil - 0.85f * 0.85f) < 1e-4f && Math.Abs(s.Raise + 0.05f) < 1e-4f, "gun kit: parts add up");
        check(r.Fit(GunSlot.Under, "launcher") && r[GunSlot.Barrel] == "carbine", "gun kit: the launcher brings the standard barrel");
        check(r.Also(GunSlot.Barrel, "long") == "Takes the grenade launcher off" && r.Launcher, "gun kit: asking changes nothing");
        r.Fit(GunSlot.Barrel, "long");
        check(!r.Launcher && !r.Fit(GunSlot.Barrel, "nope"), "gun kit: a long barrel takes the launcher off, unknown parts are refused");
        check(GunBuild.Parse("holo,hider,long,launcher,none,30,light,black").Launcher, "gun kit: a saved launcher wins over the barrel");
        foreach (GunSlot g in Enum.GetValues(typeof(GunSlot)))
            check(GunKitModel.For(g).Select(p => p.Id).Distinct().Count() == GunKitModel.For(g).Count && GunKitModel.For(g).Count > 1, "gun kit: " + g + " has parts of its own");
        check(GunKitModel.Fov(2f) == 30f && GunKitModel.ZoomText(new[] { 1.5f, 3f, 6f }) == "1.5× to 6.0×", "gun kit: zoom");
        check(Enumerable.Range(0, 400).Select(i => GunKitModel.Camo(i % 20 * 0.03f, i / 20 * 0.03f)).Distinct().Count() == 3, "gun kit: camouflage uses three colors");

        check(plain[GunSlot.MagazineColor] == "own" && GunBuild.Parse("holo,hider,carbine,none,none,p30,light,tan,olive")[GunSlot.MagazineColor] == "olive" && GunBuild.Parse("holo,hider,carbine,none,none,p30,light,tan")[GunSlot.MagazineColor] == "own", "gun kit: magazine color, and builds saved before it existed");

        // Saved builds: written and read back, bad lines skipped, free names.
        var kept = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, string>>(GunKitModel.Ready);
        var back = GunKitModel.ReadSaved("no tab\n\tno name\n" + GunKitModel.WriteSaved(kept));
        check(back.Count == kept.Count && back.Select(k => k.Key + k.Value).SequenceEqual(kept.Select(k => k.Key + k.Value)), "gun kit: saved builds come back as written, ready builds are valid");
        check(GunKitModel.FreeName(back) == "Build 1" && GunKitModel.FreeName(GunKitModel.ReadSaved("Build 1\tholo\nBuild 2\tx")) == "Build 3", "gun kit: free names");
        check(GunKitModel.Describe(new GunBuild()) == "The standard parts" && GunKitModel.Describe(GunBuild.Parse("reddot,silencer")) == "M68 CCO red dot, Silencer", "gun kit: a build in words");

        // Every piece a build can ask for is in the model file.
        var f = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m4.bin")));
        foreach (var b in GunKitModel.For(GunSlot.Barrel)) foreach (var u in GunKitModel.For(GunSlot.Under)) foreach (var d in GunKitModel.For(GunSlot.Side)) foreach (var o in GunKitModel.For(GunSlot.Sight))
        {
            var k = new GunBuild(); k.Fit(GunSlot.Sight, o.Id); k.Fit(GunSlot.Side, d.Id); k.Fit(GunSlot.Under, u.Id); k.Fit(GunSlot.Barrel, b.Id);
            foreach (var p in k.Pieces(true).Concat(k.Pieces(false))) if (!f.Pieces.ContainsKey(p)) check(false, "gun kit: piece " + p + " is missing");
        }
        foreach (var p in GunKitModel.For(GunSlot.Muzzle)) check(f.Pieces.ContainsKey("muzzle_" + p.Id), "gun kit: muzzle " + p.Id);
        foreach (var p in GunKitModel.For(GunSlot.Magazine)) check(f.Pieces.ContainsKey("mag_" + p.Id), "gun kit: magazine " + p.Id);
        foreach (var p in GunKitModel.For(GunSlot.Stock)) check(f.Pieces.ContainsKey("stock_" + p.Id), "gun kit: stock " + p.Id);
        check(f.Pieces.ContainsKey("handle") && f.Pieces.ContainsKey("launcher_tube") && f.Colors.ContainsKey("metal"), "gun kit: moving parts and colors");
        check(f.Pieces.Values.All(p => p.Tris.All(i => i < p.Count) && p.Pos.All(v => Math.Abs(v) < 0.6f)), "gun kit: sound meshes");
        // Every triangle faces the way its normal points: the other way round the game draws only the far inside walls (0.85.20.115).
        foreach (var kv in f.Pieces)
        {
            var p = kv.Value; int wrong = 0;
            for (int i = 0; i < p.Tris.Length; i += 3)
            {
                int a = p.Tris[i] * 3, b = p.Tris[i + 1] * 3, c = p.Tris[i + 2] * 3;
                float ux = p.Pos[b] - p.Pos[a], uy = p.Pos[b + 1] - p.Pos[a + 1], uz = p.Pos[b + 2] - p.Pos[a + 2], vx = p.Pos[c] - p.Pos[a], vy = p.Pos[c + 1] - p.Pos[a + 1], vz = p.Pos[c + 2] - p.Pos[a + 2];
                if ((uy * vz - uz * vy) * p.Normal[a] + (uz * vx - ux * vz) * p.Normal[a + 1] + (ux * vy - uy * vx) * p.Normal[a + 2] < 0f) wrong++;
            }
            check(wrong == 0, "gun kit: " + kv.Key + " has " + wrong + " triangles inside out");
        }

        // One button: auto, semi, launcher, auto.
        check(FireModeModel.Next(-1, 1, true, true) == FireModeModel.Step.Semi && FireModeModel.Next(-1, 1, true, false) == FireModeModel.Step.NextWeapon && FireModeModel.Next(0, 1, true, false) == FireModeModel.Step.NextWeapon, "fire mode: a gun with a launcher");
        check(FireModeModel.Next(-1, 0, true, false) == FireModeModel.Step.Auto && FireModeModel.Next(-1, 0, false, false) == FireModeModel.Step.None && FireModeModel.Next(-1, 1, false, false) == FireModeModel.Step.NextWeapon, "fire mode: plain guns");
        Console.WriteLine("GunKitTests: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
