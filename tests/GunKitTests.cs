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
        check(r.Fit(GunSlot.Under, "m26") && r[GunSlot.Barrel] == "short" && r.Second == GunSecond.Shotgun && r.Launcher && r.SecondText.Contains("M26"), "gun kit: a rail takes a second weapon on every barrel");
        check(r.Also(GunSlot.Barrel, "long") == "" && !r.Fit(GunSlot.Barrel, "nope"), "gun kit: nothing has to make room, unknown parts are refused");
        check(GunBuild.Parse("holo,hider,carbine,launcher,none,30,light,black").Second == GunSecond.Grenades, "gun kit: a launcher saved before there were two is the M203");

        // Rails: another gun takes the same attachments, and only what it has a mount for.
        var other = new GunSpec { Id = "test", Model = "m4", Mounts = new[] { GunSpec.Rail, GunSpec.M4Barrel, GunSpec.Stanag, GunSpec.BufferTube }, Plain = GunSpec.M4.Plain, Top = 0.05f, SightAt = 0.02f, SecondEnd = 0.2f, FrontIron = new string[0],
            Rails = GunSpec.M4.Rails.ToDictionary(k => k.Key, k => new GunRails { UnderOut = 0.04f, SideOut = 0.03f, End = 0.25f }) };
        check(other.Parts(GunSlot.Under).Count == GunSpec.M4.Parts(GunSlot.Under).Count && other.Parts(GunSlot.Muzzle).Count == 0 && !other.Slots().Contains(GunSlot.Muzzle) && GunSpec.M4.Slots().Count == 9, "rails: a gun offers what its mounts take");
        var on = GunBuild.Parse("reddot,silencer,carbine,vgrip,both", other); var places = on.Pieces(false);
        check(on[GunSlot.Muzzle] == "hider" && Math.Abs(on.Line - 0.086f) < 1e-5f, "rails: no thread, no silencer; the sight sits on that gun's rail");
        var grip = places.First(k => k.Name == "under_vgrip"); var lamps = places.Where(k => k.Name.StartsWith("side_")).ToList();
        check(Math.Abs(grip.Y + 0.04f) < 1e-6f && Math.Abs(grip.Z - 0.16f) < 1e-6f && lamps.Count == 2 && lamps[0].X < 0f && lamps[1].X > 0f, "rails: the grip hangs on its rail, laser left and light right");
        check(GunBuild.Parse("reddot,hider,long").Line > 0.069f && GunSpec.M4.Plain == new GunBuild().ToString(), "rails: the M4 as before");
        // Loading: closed at rest, open all the way, and the magazine leaves its well straight down.
        check(SecondMotion.Swing(0f) == 0f && Math.Abs(SecondMotion.Swing(0.1211f) - SecondMotion.SwingAngle) < 0.01f, "loading: the M320 swings open and shuts");
        var m0 = SecondMotion.Magazine(0.01f, 0.11f, 0f); var m1 = SecondMotion.Magazine(0.04f, 0.05f, 0.3f);
        check(m0.All(v => v == 0f) && Math.Abs(m1[0] - 0.04f) < 1e-5f && m1[1] == -0.3f, "loading: the M26's magazine");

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
        var f = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m4.bin"))); var shared = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/attachments.bin")));
        check(f.Colors.SequenceEqual(shared.Colors) && !f.Pieces.Keys.Any(shared.Pieces.ContainsKey), "gun kit: both model files share their colors and no piece");
        foreach (var kv in shared.Pieces) f.Pieces[kv.Key] = kv.Value;
        foreach (var b in GunKitModel.For(GunSlot.Barrel)) foreach (var u in GunKitModel.For(GunSlot.Under)) foreach (var d in GunKitModel.For(GunSlot.Side)) foreach (var o in GunKitModel.For(GunSlot.Sight))
        {
            var k = new GunBuild(); k.Fit(GunSlot.Sight, o.Id); k.Fit(GunSlot.Side, d.Id); k.Fit(GunSlot.Under, u.Id); k.Fit(GunSlot.Barrel, b.Id);
            foreach (var p in k.Pieces(true).Concat(k.Pieces(false)).Select(q => q.Name).Concat(k.Launcher ? new[] { k.SecondPlace("moving_").Name } : new string[0])) if (!f.Pieces.ContainsKey(p)) check(false, "gun kit: piece " + p + " is missing");
        }
        foreach (var p in GunKitModel.For(GunSlot.Muzzle)) check(f.Pieces.ContainsKey("muzzle_" + p.Id), "gun kit: muzzle " + p.Id);
        foreach (var p in GunKitModel.For(GunSlot.Magazine)) check(f.Pieces.ContainsKey("mag_" + p.Id), "gun kit: magazine " + p.Id);
        foreach (var p in GunKitModel.For(GunSlot.Stock)) check(f.Pieces.ContainsKey("stock_" + p.Id), "gun kit: stock " + p.Id);
        check(f.Pieces.ContainsKey("handle") && f.Colors.ContainsKey("metal"), "gun kit: moving parts and colors");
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
