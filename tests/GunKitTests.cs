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

        // Parts make room by themselves (Nick, 30 Dec 2026: the M203's sight ran through the PEQ-15).
        Func<string, GunBuild> of = x => GunBuild.Parse(x); Func<GunBuild, string, float[]> at = (b, n) => { var p = b.Pieces(false).First(q => q.Name == n); return new[] { p.X, p.Z }; };
        var alone = of("holo,hider,carbine,none,both,30,light,black"); check(alone.LaserLeft && !alone.LightLeft && at(alone, "side_laser")[0] < 0f && at(alone, "side_light")[0] > 0f, "sides: with room the laser is on the left");
        foreach (var under in new[] { "launcher", "m320" })
        {
            var full = of("holo,hider,carbine," + under + ",both,30,light,black"); check(!full.LaserLeft && full.LightLeft && at(full, "side_light")[1] - 0.069f > 0.095f && at(full, "side_light")[1] < 0.178f, "sides: with the " + under + " the laser goes right, the light in front of the sight, still on the rail");
            check(!of("holo,hider,short," + under + ",laser,30,light,black").LaserLeft && !of("holo,hider,short," + under + ",light,30,light,black").LightLeft && of("holo,hider,long," + under + ",both,30,light,black").LaserLeft, "sides: one part takes the free side, a long rail has room for all");
        }
        check(of("holo,hider,carbine,m26,laser,30,light,black").LaserLeft && of("holo,hider,carbine,none,laser,30,light,black").Also(GunSlot.Under, "launcher").Contains("right") && of("holo,hider,carbine,none,laser,30,light,black").Also(GunSlot.Under, "vgrip") == "", "sides: the shotgun has no sight of its own, and the screen says what moves");
        var chosen = of("holo,hider,carbine,none,laser,30,light,black,own,right"); check(!chosen.LaserLeft && chosen.ToString().EndsWith(",right") && GunBuild.Parse(chosen.ToString()).ToString() == chosen.ToString() && !alone.ToString().EndsWith("auto"), "sides: your own choice is kept");
        check(!of("holo,hider,carbine,launcher,laser,30,light,black,own,left").LaserLeft && of("holo,hider,carbine,launcher,laser,30,light,black").Also(GunSlot.Sides, "left").Length > 0, "sides: a side without room is not taken");

        // Rails: another gun takes the same attachments, and only what it has a mount for.
        var other = new GunSpec { Id = "test", Model = "m4", Mounts = new[] { GunSpec.Rail, GunSpec.M4Barrel, GunSpec.Stanag, GunSpec.BufferTube }, Plain = GunSpec.M4.Plain, Top = 0.05f, SightAt = 0.02f, SecondEnd = 0.2f, FrontIron = new string[0],
            Rails = GunSpec.M4.Rails.ToDictionary(k => k.Key, k => new GunRails { UnderOut = 0.04f, SideOut = 0.03f, End = 0.25f }) };
        check(other.Parts(GunSlot.Under).Count == GunSpec.M4.Parts(GunSlot.Under).Count && other.Parts(GunSlot.Muzzle).Count == 0 && !other.Slots().Contains(GunSlot.Muzzle) && GunSpec.M4.Slots().Count == 10, "rails: a gun offers what its mounts take");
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
        var m21 = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m21.bin")));
        check(m21.Colors.SequenceEqual(shared.Colors) && !m21.Pieces.Keys.Any(shared.Pieces.ContainsKey), "gun kit: the M21's file has the same colors and none of the shared pieces");
        var m249 = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m249.bin")));
        check(m249.Colors.SequenceEqual(shared.Colors) && !m249.Pieces.Keys.Any(shared.Pieces.ContainsKey), "gun kit: the M249's file has the same colors and none of the shared pieces");
        var m17 = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m17.bin")));
        check(m17.Colors.SequenceEqual(shared.Colors) && !m17.Pieces.Keys.Any(shared.Pieces.ContainsKey), "gun kit: the M17's file has the same colors and none of the shared pieces");
        var ak = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/ak.bin")));
        check(ak.Colors.SequenceEqual(shared.Colors) && !ak.Pieces.Keys.Any(shared.Pieces.ContainsKey) && shared.Colors.Count * 2 * 9 <= 512, "gun kit: the AK's file has the same colors and none of the shared pieces, and the colors fit the paint picture");
        var m107 = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m107.bin")));
        check(m107.Colors.SequenceEqual(shared.Colors) && !m107.Pieces.Keys.Any(shared.Pieces.ContainsKey), "gun kit: the M107's file has the same colors and none of the shared pieces");
        var mp5 = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/mp5.bin")));
        check(mp5.Colors.SequenceEqual(shared.Colors) && !mp5.Pieces.Keys.Any(shared.Pieces.ContainsKey), "gun kit: the MP5's file has the same colors and none of the shared pieces");
        var sting = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/skorpion.bin")));
        check(sting.Colors.SequenceEqual(shared.Colors) && !sting.Pieces.Keys.Any(shared.Pieces.ContainsKey), "gun kit: the Skorpion's file has the same colors and none of the shared pieces");
        var moss = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m590.bin")));
        check(moss.Colors.SequenceEqual(shared.Colors) && !moss.Pieces.Keys.Any(shared.Pieces.ContainsKey) && moss.Pieces.ContainsKey("shell") && shared.Colors.Count * 2 * 9 <= 512, "gun kit: the Mossberg's file has the same colors, none of the shared pieces, and the round for the hand");
        var tube = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/at4.bin")));
        check(!tube.Pieces.Keys.Any(shared.Pieces.ContainsKey) && tube.Colors.Count * 2 * 9 <= 512 && tube.Pieces.ContainsKey(new GunBuild(GunSpec.AT4).Flight) && GunSpec.All.Where(g => g.OwnColors).SequenceEqual(new[] { GunSpec.AT4, GunSpec.RPG7 }), "gun kit: the AT4's file has a list of colors of its own that fits the paint picture, none of the shared pieces, and the rocket in flight");
        var rpgFile = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/rpg7.bin")));
        check(!rpgFile.Pieces.Keys.Any(shared.Pieces.ContainsKey) && rpgFile.Colors.Count * 2 * 9 <= 512 && GunSpec.RPG7.Parts(GunSlot.Magazine).All(p => rpgFile.Pieces.ContainsKey("rocket_" + p.Id)), "gun kit: the RPG's file has its own colors, none of the shared pieces, and every rocket in flight");
        var gpmg = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m240.bin")));
        check(gpmg.Colors.SequenceEqual(shared.Colors) && !gpmg.Pieces.Keys.Any(shared.Pieces.ContainsKey), "gun kit: the M240B's file has the same colors and none of the shared pieces");
        foreach (var p in GunSpec.RPG7.Parts(GunSlot.Magazine))
        {
            var ahead = new GunBuild(GunSpec.RPG7); ahead.Fit(GunSlot.Magazine, p.Id); var q = rpgFile.Pieces["mag_" + p.Id].Pos; var fly = rpgFile.Pieces["rocket_" + p.Id].Pos; float most = -9f, a = 9f, b = -9f;
            for (int i = 2; i < q.Length; i += 3) most = Math.Max(most, q[i]); for (int i = 2; i < fly.Length; i += 3) { a = Math.Min(a, fly[i]); b = Math.Max(b, fly[i]); }
            check(Math.Abs(most - ahead.Front) < 0.002f && Math.Abs(a + b) < 0.002f, "gun kit: how far the " + p.Name + " sticks out, and its middle in flight");
        }
        foreach (var g in GunSpec.All)
        {
            var own = (g == GunSpec.M240 ? gpmg : g == GunSpec.RPG7 ? rpgFile : g == GunSpec.AT4 ? tube : g == GunSpec.M590 ? moss : g == GunSpec.Skorpion ? sting : g == GunSpec.MP5 ? mp5 : g == GunSpec.M107 ? m107 : g == GunSpec.AK ? ak : g == GunSpec.M17 ? m17 : g == GunSpec.M249 ? m249 : g == GunSpec.M21 ? m21 : f).Pieces; Func<string, bool> has = n => own.ContainsKey(n) || shared.Pieces.ContainsKey(n);
            foreach (var b in g.Parts(GunSlot.Barrel)) foreach (var u in g.Parts(GunSlot.Under)) foreach (var d in g.Parts(GunSlot.Side)) foreach (var o in g.Parts(GunSlot.Sight)) foreach (var t in g.Parts(GunSlot.Stock))
            {
                var k = new GunBuild(g); check(k.Fit(GunSlot.Sight, o.Id) && k.Fit(GunSlot.Side, d.Id) && k.Fit(GunSlot.Under, u.Id) && k.Fit(GunSlot.Barrel, b.Id) && k.Fit(GunSlot.Stock, t.Id), "gun kit: its own parts fit " + g.Name);
                foreach (var p in k.Pieces(true).Concat(k.Pieces(false)).Select(q => q.Name).Concat(k.Launcher ? new[] { k.SecondPlace("moving_").Name } : new string[0])) if (!has(p)) check(false, "gun kit: piece " + p + " is missing on the " + g.Name);
            }
            foreach (var p in g.Parts(GunSlot.Muzzle)) check(has("muzzle_" + p.Id), "gun kit: muzzle " + p.Id);
            foreach (var p in g.Parts(GunSlot.Magazine)) check(has("mag_" + p.Id), "gun kit: magazine " + p.Id);
            check(has("handle") && g.Parts(GunSlot.Sight).All(o => { var k = new GunBuild(g); k.Fit(GunSlot.Sight, o.Id); return has(k.Handle); }) && (g.QuietMuzzle == null ? g.Rocket != null : has("muzzle_" + g.QuietMuzzle) && GunKitModel.Find(GunSlot.Muzzle, g.QuietMuzzle).Quiet) && g.Painted.All((g == GunSpec.RPG7 ? rpgFile : g.OwnColors ? tube : shared).Colors.ContainsKey), "gun kit: moving parts, silencer and paint of the " + g.Name);
            check(new GunBuild(g).ToString() == GunBuild.Parse(g.Plain, g).ToString() && new GunBuild(g).ToString().EndsWith(g.Plain), "gun kit: every plain part fits the " + g.Name);
            foreach (var r0 in GunKitModel.ReadyFor(g)) check(GunBuild.Parse(r0.Value).ToString() == r0.Value && GunBuild.GunOf(r0.Value) == g, "gun kit: ready build " + r0.Key + " of the " + g.Name);
        }
        // The M21: the same attachments, builds of its own.
        var sniper = new GunBuild(GunSpec.M21);
        check(new[] { "holo", "reddot", "combat", "scope", "art" }.All(x => GunBuild.Parse("", GunSpec.M21).Fit(GunSlot.Sight, x)) && !sniper.Fit(GunSlot.Sight, "carry") && !sniper.Fit(GunSlot.Magazine, "30") && !new GunBuild().Fit(GunSlot.Stock, "walnut") && new GunBuild().Fit(GunSlot.Sight, "art"), "M21: takes what rails carry, not the M4's own parts, and the other way round");
        check(sniper.Gun.Parts(GunSlot.Under).Count == GunSpec.M4.Parts(GunSlot.Under).Count && sniper.Gun.Parts(GunSlot.Side).Count == GunSpec.M4.Parts(GunSlot.Side).Count, "M21: everything under the barrel and on the side fits both");
        var nam = GunBuild.Parse("m21:art,m14silencer"); check(nam.Gun == GunSpec.M21 && nam.Stats().Quiet && nam.Stats().Rounds == 20 && GunBuild.Parse(nam.ToString()).ToString() == nam.ToString() && GunBuild.Parse(nam.ToString(), GunSpec.M4).ToString() == GunSpec.M4.Plain, "M21: a saved build knows its gun");
        check(!sniper.Pieces(false).Any(k => k.Name == "rails") && GunBuild.Parse("m21:holo,m14hider,m21,vgrip").Pieces(false).Any(k => k.Name == "rails") && !GunBuild.Parse("m21:m14irons").Pieces(false).Any(k => k.Name == "top_rail" || k.Name.StartsWith("sight_")), "M21: rails only with something on them");
        // The M249: its own sights, guard and bipod; no launchers, no sniper scopes.
        var saw = new GunBuild(GunSpec.M249); Func<GunBuild, bool, string, bool> shows = (b, prone, n) => b.Pieces(prone).Any(k => k.Name == n);
        check(new[] { "holo", "reddot", "micro", "holomag", "specter", "combat", "scope" }.All(x => saw.Copy().Fit(GunSlot.Sight, x)) && !new[] { "art", "m3a", "mk5", "atacr", "irons", "m14irons" }.Any(x => saw.Copy().Fit(GunSlot.Sight, x)) && !new GunBuild().Fit(GunSlot.Sight, "m249irons"), "M249: which sights it takes");
        check(saw.Gun.Parts(GunSlot.Under).Select(p => p.Id).SequenceEqual(new[] { "none", "vgrip", "agrip" }) && saw.Gun.Parts(GunSlot.Muzzle).Count == 3 && saw.Gun.Parts(GunSlot.Side).Count == 4, "M249: grips below, no launcher and no second bipod");
        var dressed = GunBuild.Parse("m249:holo,hider,m249,vgrip,laser");
        check(shows(saw, false, "guard") && !shows(saw, false, "rails") && !shows(dressed, false, "guard") && shows(dressed, false, "rails") && shows(saw, false, "rear_up") && !shows(saw, false, "rear_down") && shows(dressed, false, "rear_down") && !shows(dressed, false, "rear_up"), "M249: the guard with rails takes the place of the plain one, the rear sight folds down");
        check(shows(saw, true, "legs") && !shows(saw, true, "legsup") && shows(dressed, false, "legsup") && !shows(dressed, false, "legs") && saw.Folding(false) == "legsup" && new GunBuild().Folding(true) == null && GunBuild.Parse("holo,hider,carbine,bipod").Folding(false) == "under_bipodup", "M249: its bipod is always there and folds out lying down");
        check(Math.Abs(dressed.Pieces(false).First(k => k.Name == "under_vgrip").Z - 0.092f) < 1e-5f && Math.Abs(saw.Line - 0.063f) < 1e-5f, "M249: the grip on its short rail, the eye behind the ring");
        check(saw.Stats().Rounds == 200 && GunBuild.Parse("m249:m249irons,hider,m249short,none,none,pouch").Stats().Rounds == 100 && GunSpec.M249.Shots.Hits(100f, 200f) == 3f && GunSpec.M249.Shots.Prone < 1f && GunSpec.All.Where(g => g.Heavy).SequenceEqual(new[] { GunSpec.M249, GunSpec.M240 }), "M249: belts, hits to kill");
        // The M240B: heavier than the M249, its own muzzles and scopes, the heat picture, the left hand far forward.
        var general = new GunBuild(GunSpec.M240); var seer = GunBuild.Parse("m240:pas13,m240silencer,m240short,vgrip,both,soft100,m240slide,night,gun");
        check(general.Gun.Parts(GunSlot.Sight)[0].Id == "m240irons" && new[] { "mgo", "pas13", "holo", "reddot", "micro", "holomag", "specter", "combat", "scope" }.All(x => general.Copy().Fit(GunSlot.Sight, x)) && !new[] { "art", "m3a", "mk5", "atacr", "m249irons" }.Any(x => general.Copy().Fit(GunSlot.Sight, x)) && !new GunBuild().Fit(GunSlot.Sight, "pas13"), "M240B: which sights it takes");
        check(general.Gun.Parts(GunSlot.Under).Select(p => p.Id).SequenceEqual(new[] { "none", "vgrip", "agrip" }) && general.Gun.Parts(GunSlot.Muzzle).All(p => p.Mount == GunSpec.M240Parts) && !general.Copy().Fit(GunSlot.Muzzle, "silencer") && general.Gun.Parts(GunSlot.Magazine).Select(p => p.Rounds).SequenceEqual(new[] { 100, 50, 200 }), "M240B: grips below, 7.62 muzzles, three belts");
        check(GunSpec.M240.Shots.Hits(100f, 300f) == 2f && GunSpec.M240.Shots.Hits(100f, 900f) == 3f && GunSpec.M240.Shots.Rpm < GunSpec.M249.Shots.Rpm && GunSpec.M240.Shots.Raise > GunSpec.M249.Shots.Raise, "M240B: hits harder, slower to raise");
        check(seer.Stats().Quiet && seer.Stats().Zoom.SequenceEqual(new[] { 3.3f, 10f }) && GunKitModel.Parts.Where(p => p.Heat).Select(p => p.Id).SequenceEqual(new[] { "pas13" }) && seer.RestZ > 0f && general.RestZ == 0f && shows(seer, false, "rear_down") && shows(general, false, "rear_up") && shows(general, true, "legs") && shows(general, false, "legsup"), "M240B: the heat sight, its own rear sight and bipod");
        check(Math.Abs(general.Line - 0.064f) < 1e-5f && Math.Abs(general.Reach - 0.653f) < 1e-5f && Math.Abs(seer.Rear - 0.534f) < 1e-5f && Math.Abs(seer.Pieces(false).First(k => k.Name == "under_vgrip").Z - 0.160f) < 1e-5f && general.LeftBack == seer.LeftBack && general.LeftBack < -0.1f, "M240B: the eye behind the ring, lengths, a grip where the left hand is");
        check(GunSpec.All.Where(g => g.SoundFrom != null).All(g => GunSpec.All.Any(o => o.Prefab == g.SoundFrom)) && GunSpec.All.Select(g => g.Prefab).Distinct().Count() == GunSpec.All.Length && GunSpec.All.Select(g => g.Setting).Distinct().Count() == GunSpec.All.Length, "every gun stands in for another one of the game's");
        // The M17: pistol parts only, and rifles take none of them. Its red dot rides on the slide, the light hangs below.
        var hand = new GunBuild(GunSpec.M17); var armed = GunBuild.Parse("m17:pistoldot,pistolsilencer,m17,none,pistollaser,m17long");
        check(new[] { GunSlot.Sight, GunSlot.Muzzle, GunSlot.Side, GunSlot.Magazine, GunSlot.Stock }.All(x => hand.Gun.Parts(x).Count == (x == GunSlot.Side ? 3 : 2)) && hand.Gun.Slots().Count == 7 && hand.Gun.Parts(GunSlot.Paint).Count == GunSpec.M21.Parts(GunSlot.Paint).Count, "M17: two sights, two muzzles, light and laser, two magazines, two frames, paints");
        check(GunSpec.All.Where(g => g != GunSpec.M17).All(g => !new[] { GunSpec.PistolRail, GunSpec.PistolSlide, GunSpec.PistolThread }.Any(m => g.Mounts.Contains(m))) && !hand.Copy().Fit(GunSlot.Sight, "holo") && !hand.Copy().Fit(GunSlot.Side, "laser") && !new GunBuild().Fit(GunSlot.Side, "pistollight") && !new GunBuild().Fit(GunSlot.Muzzle, "pistolsilencer"), "M17: pistols and rifles don't share parts");
        check(!hand.HasLight && !hand.HasLaser && armed.HasLight && armed.HasLaser && GunBuild.Parse("m17:m17irons,m17muzzle,m17,none,pistollight").HasLight && !GunBuild.Parse("m17:m17irons,m17muzzle,m17,none,pistollight").HasLaser && alone.HasLaser && alone.HasLight, "M17: light and laser are known as such");
        var below = armed.Pieces(false).First(k => k.Name == "side_pistollaser"); var eye = armed.Pieces(false).First(k => k.Name == "sight_pistoldot");
        check(below.X == 0f && Math.Abs(below.Y + 0.0347f) < 1e-6f && Math.Abs(below.Z + 0.042f) < 1e-6f && eye.Rides && Math.Abs(eye.Y - 0.0064f) < 1e-6f && armed.Pieces(false).Count(k => k.Rides) == 1 && !dressed.Pieces(false).Any(k => k.Rides), "M17: the light on the rail below, the red dot on the slide");
        check(hand.Handle == "handle" && armed.Handle == "handle_optic" && saw.Handle == "handle" && dressed.Handle == "handle" && Math.Abs(hand.Line - 0.015f) < 1e-5f && Math.Abs(armed.Line - 0.0236f) < 1e-5f, "M17: the cover plate goes for the red dot, the eye behind either sight");
        check(armed.Stats().Quiet && armed.Stats().Rounds == 21 && hand.Stats().Rounds == 17 && GunSpec.M17.Shots.Hits(100f, 20f) == 4f && GunSpec.M17.Shots.Hits(100f, 100f) == 8f && GunSpec.M17.SlotName(GunSlot.Stock) == "Frame" && GunSpec.M4.SlotName(GunSlot.Stock) == "Stock", "M17: silencer, rounds, hits to kill, its frame");
        // The AK: each barrel brings its own guard, its own parts come first, rail parts fit too, no launchers.
        var rifle = new GunBuild(GunSpec.AK); var wood = GunBuild.Parse("ak:akirons,akbrake,akwood,none,none,akrust,akwood"); var small = GunBuild.Parse("ak:kobra,pbs4,aksu,akgrip,akboth,ak30,akfold"); var railed = GunBuild.Parse("ak:holo,aksilencer,ak,vgrip,both,ak30,akfold");
        check(shows(rifle, false, "barrel_ak") && shows(rifle, false, "guard_ak") && shows(wood, false, "barrel_ak") && shows(wood, false, "guard_akwood") && shows(wood, false, "stock_akwood") && shows(small, false, "barrel_aksu") && shows(small, false, "rails_aksu") && !shows(small, false, "guard_aksu"), "AK: barrel and guard go together");
        check(shows(small, false, "rear_aksudown") && shows(small, false, "side_aklaser") && shows(small, false, "side_aklight") && !shows(small, false, "side_laser") && !shows(small, false, "top_rail") && shows(railed, false, "top_rail") && shows(railed, false, "side_laser") && shows(railed, false, "under_vgrip") && !shows(rifle, false, "top_rail"), "AK: its own parts need no rail on top, the others bring one");
        foreach (GunSlot sl in Enum.GetValues(typeof(GunSlot))) { var l = GunSpec.AK.Parts(sl).Select(p => p.Mount == GunSpec.Rail).ToList(); check(l.SequenceEqual(l.OrderBy(v => v)), "AK: its own parts come first: " + sl); }
        check(new[] { "kobra", "kashtan", "pso" }.SequenceEqual(GunSpec.AK.Parts(GunSlot.Sight).Skip(1).Take(3).Select(p => p.Id)) && new[] { "holo", "reddot", "micro", "combat" }.All(x => rifle.Copy().Fit(GunSlot.Sight, x)) && !GunSpec.AK.Parts(GunSlot.Under).Any(p => p.Second != GunSecond.None) && !new GunBuild().Fit(GunSlot.Sight, "kobra") && !new GunBuild(GunSpec.M21).Fit(GunSlot.Muzzle, "pbs4"), "AK: Russian and rail sights, no launcher, and no other gun takes its parts");
        check(Math.Abs(GunBuild.Parse("ak:kobra").Line - 0.080f) < 1e-5f && Math.Abs(GunBuild.Parse("ak:pso").Line - 0.086f) < 1e-5f && Math.Abs(rifle.Line - 0.049f) < 1e-5f && small.Stats().Quiet && small.Stats().Speed < 1f && GunSpec.AK.Shots.Hits(100f, 100f) == 3f, "AK: the eye's height and the numbers");
        // The M107: what its rail carries on top, nothing below or beside; one hit is enough far away; its bipod is its own.
        var fifty = new GunBuild(GunSpec.M107); var quiet = GunBuild.Parse("m107:combat,m107silencer,m107short,vgrip,laser,m107five,m107leg");
        check(fifty.Gun.Slots().SequenceEqual(new[] { GunSlot.Sight, GunSlot.Muzzle, GunSlot.Barrel, GunSlot.Magazine, GunSlot.Stock, GunSlot.Paint, GunSlot.MagazineColor }) && new[] { "holo", "micro", "scope", "art", "m3a", "mk5", "atacr" }.All(x => fifty.Copy().Fit(GunSlot.Sight, x)) && !new[] { "kobra", "m249irons", "irons" }.Any(x => fifty.Copy().Fit(GunSlot.Sight, x)) && !GunSpec.All.Where(g => g != GunSpec.M107).Any(g => new GunBuild(g).Fit(GunSlot.Muzzle, "m107brake")), "M107: which parts it takes");
        check(quiet[GunSlot.Under] == "none" && quiet[GunSlot.Side] == "none" && !quiet.HasLaser && quiet.Stats().Quiet && quiet.Stats().Rounds == 5 && quiet.Stats().Speed < 1f && quiet.Stats().Prone < 1f && Math.Abs(quiet.Reach - 0.860f) < 1e-5f && Math.Abs(fifty.Reach - 0.860f) < 1e-5f, "M107: silencer, short barrel, rounds, length");
        check(shows(fifty, true, "legs") && shows(fifty, false, "legsup") && shows(fifty, false, "rear_down") && shows(GunBuild.Parse("m107:m107irons"), false, "rear_up") && !shows(GunBuild.Parse("m107:m107irons"), false, "rear_down") && Math.Abs(GunBuild.Parse("m107:m107irons").Line - 0.074f) < 1e-5f && Math.Abs(fifty.Pieces(false).First(k => k.Name == "sight_mk5").Z + 0.058f) < 1e-5f, "M107: bipod, folding sights, the scope's place");
        check(GunSpec.M107.Shots.Hits(100f, 1500f) == 1f && GunSpec.M107.Shots.Hits(100f, 1800f) == 2f && GunSpec.M107.Shots.Hits(1000f, 300f) == 7f && GunSpec.M107.Shots.Hard && GunSpec.All.Count(g => g.Shots.Hard) == 1, "M107: one hit for a soldier, seven for a jeep");
        // The MP5: its own parts first, each barrel with its handguard, parts that can't sit together, and where the left hand goes.
        var sub = new GunBuild(GunSpec.MP5); var sd = of("mp5:mp5irons,mp5muzzle,mp5sd"); var k5 = of("mp5:mp5irons,mp5muzzle,mp5k,none,none,mp5short,mp5cap"); var lamp = of("mp5:mp5dot,mp5silencer,mp5,none,mp5light,mp5dual,mp5in");
        check(GunSpec.MP5.Parts(GunSlot.Sight)[0].Id == "mp5irons" && new[] { "holo", "reddot", "combat", "specter" }.All(x => sub.Copy().Fit(GunSlot.Sight, x)) && !new[] { "mk5", "scope", "kobra", "irons" }.Any(x => sub.Copy().Fit(GunSlot.Sight, x)) && !sub.Copy().Fit(GunSlot.Muzzle, "silencer") && GunSpec.MP5.Parts(GunSlot.Under).Count == 3, "MP5: which parts it takes");
        check(shows(sub, false, "guard_mp5") && shows(of("mp5:mp5irons,mp5muzzle,mp5slim"), false, "barrel_mp5") && shows(sd, false, "guard_mp5sd") && shows(k5, false, "guard_mp5k") && shows(of("mp5:holo,mp5muzzle,mp5k,vgrip"), false, "rails_mp5k") && shows(of("mp5:holo"), false, "top_rail") && !shows(lamp, false, "top_rail"), "MP5: barrel and handguard go together, its own sights need no rail");
        check(shows(lamp, false, "guard_mp5light") && !shows(lamp, false, "guard_mp5") && !shows(lamp, false, "rails_mp5") && !lamp.Pieces(false).Any(x => x.Name.StartsWith("side_")) && lamp.HasLight && !lamp.OnSides && alone.OnSides && lamp.Stats().EverySecondReload, "MP5: the handguard with the light");
        var swap = sd.Copy(); check(sd.Stats().Quiet && sd.Also(GunSlot.Muzzle, "mp5silencer") == "Also changes: barrel" && swap.Fit(GunSlot.Muzzle, "mp5silencer") && swap[GunSlot.Barrel] == "mp5" && swap.Fit(GunSlot.Barrel, "mp5sd") && swap[GunSlot.Muzzle] == "mp5muzzle", "MP5: one silencer, not two");
        swap = lamp.Copy(); check(swap.Fit(GunSlot.Under, "vgrip") && swap[GunSlot.Side] == "none" && swap.Fit(GunSlot.Side, "mp5light") && swap[GunSlot.Under] == "none" && swap.Fit(GunSlot.Barrel, "mp5k") && swap[GunSlot.Side] == "none" && swap.Fit(GunSlot.Side, "both") && swap.Fit(GunSlot.Under, "vgrip") && swap[GunSlot.Side] == "both", "MP5: the light's handguard has no rails and fits the long barrels");
        check(sub.LeftUp == 0f && sub.LeftBack == 0f && k5.LeftBack == 0.072f && k5.LeftUp == -0.025f && of("mp5:holo,mp5muzzle,mp5k,none,laser").LeftUp == 0f && lamp.LeftUp == -0.016f && GunSpec.All.Where(g => g != GunSpec.MP5 && g != GunSpec.RPG7 && g != GunSpec.M240).All(g => new GunBuild(g).LeftUp == g.LeftUp && new GunBuild(g).LeftBack == 0f) && fifty.LeftUp == 0.032f, "MP5: where the left hand goes, and nowhere else on the other guns");
        var hung = of("mp5:holo,mp5muzzle,mp5k,vgrip,both"); check(at(hung, "under_vgrip")[1] > 0.03f && at(hung, "under_vgrip")[1] < 0.06f && at(hung, "side_laser")[1] < 0.068f && at(hung, "side_light")[1] < 0.068f, "MP5: parts sit on the K's short rails");
        check(Math.Abs(sub.Line - 0.053f) < 1e-5f && Math.Abs(lamp.Line - 0.071f) < 1e-5f && Math.Abs(of("mp5:mp5scope").Line - 0.068f) < 1e-5f && Math.Abs(lamp.Reach - 0.394f) < 1e-5f && sub.Stats().Rounds == 30 && k5.Stats().Rounds == 15 && GunSpec.MP5.Shots.Hits(100f, 50f) == 4f && GunSpec.MP5.Shots.Hits(100f, 100f) == 5f && GunSpec.MP5.Shots.Hits(100f, 200f) == 8f, "MP5: the eye's height, length, rounds and hits to kill");
        // The Skorpion: a sidearm in size, its light hangs in one piece, and the left hand follows the magazine only on it.
        var tiny = new GunBuild(GunSpec.Skorpion); var loud = of("skorpion:micro,sksilencer,skorpion,none,sklaser,sk30,skout"); var pocket = of("skorpion:skirons,skmuzzle,skorpion,none,none,sk10,sknone");
        check(GunSpec.Skorpion.Slots().SequenceEqual(new[] { GunSlot.Sight, GunSlot.Muzzle, GunSlot.Side, GunSlot.Magazine, GunSlot.Stock, GunSlot.Paint, GunSlot.MagazineColor }) && GunSpec.Skorpion.Parts(GunSlot.Sight)[0].Id == "skirons" && new[] { "holo", "reddot", "micro" }.All(x => tiny.Copy().Fit(GunSlot.Sight, x)) && !new[] { "holomag", "scope", "mk5", "mp5dot", "kobra", "irons", "pistoldot" }.Any(x => tiny.Copy().Fit(GunSlot.Sight, x)) && !GunSpec.All.Where(g => g != GunSpec.Skorpion).Any(g => new GunBuild(g).Fit(GunSlot.Muzzle, "sksilencer")), "Skorpion: which parts it takes");
        check(shows(tiny, false, "rear_up") && !shows(tiny, false, "top_rail") && shows(loud, false, "rear_down") && shows(loud, false, "top_rail") && shows(loud, false, "side_sklaser") && loud.Pieces(false).Count(x => x.Name.StartsWith("side_")) == 1 && loud.HasLight && loud.HasLaser && !loud.OnSides && shows(loud, false, "stock_skout") && shows(loud, false, "grip"), "Skorpion: folded rear sight under a rail, the light in one piece");
        check(Math.Abs(tiny.Line - 0.026f) < 1e-5f && Math.Abs(loud.Line - 0.077f) < 1e-5f && tiny.Reach == 0f && Math.Abs(loud.Reach - 0.175f) < 1e-5f && tiny.Rear == 0.270f && loud.Rear == 0.517f && of("m21:art").Rear == 0.532f && Math.Abs(-0.101f + GunSpec.Skorpion.SeatZ - GunSpec.Skorpion.BoreAtAim) < 2e-4f, "Skorpion: the eye's height, length with the stock out, seat and aim on the AUTOMATICO's hands");      // -0.101: its body under the eye when aiming
        check(tiny.Stats().Rounds == 20 && pocket.Stats().Rounds == 10 && loud.Stats().Rounds == 30 && loud.Stats().Quiet && GunSpec.Skorpion.Shots.Hits(100f, 25f) == 5f && GunSpec.Skorpion.Shots.Hits(100f, 120f) == 9f && GunSpec.All.Where(g => g.LoadFront != 0f).SequenceEqual(new[] { GunSpec.Skorpion }) && loud.LeftUp == 0f && loud.Part(GunSlot.Stock).HandTilt == 8f && tiny.Part(GunSlot.Stock).HandTilt == 0f && GunSpec.All.All(g => g.Parts(GunSlot.Stock).All(x => x.HandTilt == 0f || g.FingerBack != 0f)), "Skorpion: rounds, silencer, hits to kill, the hand that loads");
        // The AT4: a launcher with parts. Red dots on a rail beside the tube, nothing else; its rocket, its sights' distance, and the tube that is thrown away.
        var at4 = new GunBuild(GunSpec.AT4); var dot = of("at4:reddot,at4muzzle,at4,none,none,at4round,at4stock,tan");
        check(GunSpec.AT4.Slots().SequenceEqual(new[] { GunSlot.Sight, GunSlot.Paint }) && GunSpec.AT4.Parts(GunSlot.Sight).Select(x => x.Id).SequenceEqual(new[] { "at4irons", "holo", "reddot", "micro" }) && !new GunBuild().Fit(GunSlot.Sight, "at4irons") && at4.Flight == "rocket_at4round" && GunSpec.All.Where(g => g.Rocket == null).All(g => new GunBuild(g).Flight == null), "AT4: sights and paint to choose, a rocket of its own");
        check(shows(at4, false, "rear_up") && !shows(at4, false, "top_rail") && shows(dot, false, "rear_down") && shows(dot, false, "top_rail") && !shows(dot, false, "rear_up") && Math.Abs(dot.Pieces(false).First(x => x.Name == "sight_reddot").X + 0.037f) < 1e-6f && Math.Abs(dot.Pieces(false).First(x => x.Name == "sight_reddot").Z + 0.286f) < 1e-5f && GunSpec.All.Where(g => g.Rocket == null).All(g => g.SightX == 0f && g.BodyScale == 1f && g.BoreAside == 0f && g.RightUp == 0f && g.AimFront == 0f && g.LeftAside == 0f && g.Outside == null), "AT4: the red dot sits on its rail beside the tube, the iron sights folded; nothing changed on the others");
        check(Math.Abs(at4.Line - 0.094f) < 1e-5f && at4.Reach == 0f && at4.Rear == 1.020f && GunSpec.AT4.Shots.Hits(4000f, 400f) == 2f && GunSpec.AT4.Shots.Hits(1900f, 400f) == 1f, "AT4: the eye's height, length, two for a tank and one for an APC");
        float rise = GunRocket.Rise(290f, 9.81f, 200f); double rad = rise * Math.PI / 180.0, time = 200.0 / (290.0 * Math.Cos(rad));
        check(rise > 0.6f && rise < 0.8f && Math.Abs(290.0 * Math.Sin(rad) * time - 0.5 * 9.81 * time * time) < 0.01 && GunRocket.Rise(0f, 9.81f, 200f) == 0f && GunRocket.Rise(10f, 9.81f, 9999f) == 45f, "AT4: the rocket is back on the line of sight at the distance its sights are set for");
        check(TubeSwap.Away(0f) == 0f && TubeSwap.Away(TubeSwap.Lower) == 0f && TubeSwap.Away(TubeSwap.Gone - 0.001f) > 0.98f && TubeSwap.Away(TubeSwap.Gone) == 0f && !TubeSwap.NextUp(0.5f) && TubeSwap.NextUp(TubeSwap.Gone) && TubeSwap.Ready <= GunSpec.AT4.Shots.Reload, "AT4: the empty tube leaves the view, the next one is up before the reload ends");
        // The RPG-7: its own scope beside the tube, irons over it, four rockets, and our own reload from the front.
        var rpg = new GunBuild(GunSpec.RPG7); var hunter = of("rpg7:reddot,rpgmuzzle,rpg7,none,none,pg7vr,rpgsling,own"); var open = of("rpg7:rpgirons,rpgmuzzle,rpg7,none,none,og7,rpgsling,own"); var big = of("rpg7:pgo,rpgmuzzle,rpg7,none,none,tbg7,rpgsling,own");
        check(GunSpec.RPG7.Slots().SequenceEqual(new[] { GunSlot.Sight, GunSlot.Magazine, GunSlot.Paint }) && GunSpec.RPG7.Parts(GunSlot.Sight).Select(x => x.Id).SequenceEqual(new[] { "pgo", "rpgirons", "holo", "reddot", "micro" }) && GunSpec.RPG7.SlotName(GunSlot.Magazine) == "Rocket" && !at4.Copy().Fit(GunSlot.Magazine, "pg7") && open.Flight == "rocket_og7", "RPG: sights, rockets and paint to choose");
        check(rpg.SightX == -0.047f && open.SightX == 0f && hunter.SightX == -0.047f && at4.SightX == -0.037f && Math.Abs(rpg.Line - 0.104f) < 1e-5f && Math.Abs(open.Line - 0.086f) < 1e-5f && shows(open, false, "rear_up") && shows(rpg, false, "rear_down") && !shows(rpg, false, "top_rail") && shows(hunter, false, "top_rail") && Math.Abs(rpg.Pieces(false).First(x => x.Name == "sight_pgo").Z + 0.341f) < 1e-5f, "RPG: the line of sight of each sight, the irons lying down under the others");
        check(rpg.Direct == 1500f && Math.Ceiling(4000f / rpg.Direct) == 3 && Math.Ceiling(1900f / rpg.Direct) == 2 && Math.Ceiling(4000f / hunter.Direct) == 2 && hunter.Direct > 2100f && at4.Direct == 2000f && open.Rocket.Kill > BlastModel.RocketKill && big.Rocket.Kill > open.Rocket.Kill && rpg.Rocket.Kill == 0f && open.Stats().Spare == 2 && hunter.Stats().Spare == -1 && Math.Abs(hunter.Stats().Reload - 1.2f) < 1e-5f && GunSpec.All.Where(g => g.Front).SequenceEqual(new[] { GunSpec.RPG7 }), "RPG: what each rocket does, how many you carry");
        check(FrontLoad.Gun(0f).Length < 1e-6f && FrontLoad.Gun(1f).Length < 1e-6f && Math.Abs(FrontLoad.Way(0f).Z - 1f) < 1e-6f && Math.Abs(FrontLoad.Way(1f).Z - 1f) < 1e-6f && FrontLoad.OnRocket(0f) == 0f && FrontLoad.OnRocket(1f) == 0f && FrontLoad.OnRocket(0.5f) == 1f && FrontLoad.Reaching(0f) == 0f && FrontLoad.Reaching(1f) == 0f, "RPG: the reload begins and ends where the hands rest");
        float gone = FrontLoad.Ahead(0f); bool inward = true; for (float u = 0f; u <= 1f; u += 0.01f) { float x = FrontLoad.Ahead(u); inward &= x <= gone + 1e-6f && x >= -1e-6f; gone = x; }
        check(inward && FrontLoad.Ahead(0f) > 0.54f && FrontLoad.Ahead(FrontLoad.In2) < 1e-6f && FrontLoad.In(FrontLoad.In2) && !FrontLoad.Seen(0.05f) && FrontLoad.Below(FrontLoad.There).Length < 1e-6f && FrontLoad.Below(FrontLoad.Away).Length > 0.4f && FrontLoad.Back > FrontLoad.In2, "RPG: the rocket starts clear of the muzzle and only goes in");
        check(ScopeModel.PgoDrop(220f, 200f, 200f) == 0f && ScopeModel.PgoDrop(220f, 200f, 300f) > 9f && ScopeModel.PgoDrop(220f, 200f, 300f) < 12f && ScopeModel.PgoDrop(220f, 200f, 500f) < 35f && ScopeModel.Marks("pgo", GunKitModel.Fov(2.7f)).Points.Count > 100, "RPG: the scope's marks lie where the rocket falls");
        // The Mossberg: a pump gun. Its forend and what hangs on it ride, the bayonet only fits the long barrel, and the tube has no magazine to change.
        var pump = new GunBuild(GunSpec.M590); var trench = of("m590:m590ghost,m590muzzle,m590,m590bayonet,none,m590six,m590shells"); var rails = of("m590:holo,m590silencer,m590stub,none,both,m590six,m590carbine"); var torch = of("m590:micro,m590breacher,m590wood,none,m590laser");
        check(GunSpec.M590.Slots().SequenceEqual(new[] { GunSlot.Sight, GunSlot.Muzzle, GunSlot.Barrel, GunSlot.Under, GunSlot.Side, GunSlot.Magazine, GunSlot.Stock, GunSlot.Paint, GunSlot.Sides }) && GunSpec.M590.Parts(GunSlot.Sight).Select(x => x.Id).SequenceEqual(new[] { "m590ghost", "holo", "reddot", "micro", "specter" }) && GunSpec.M590.SlotName(GunSlot.Magazine) == "Spare shells" && GunSpec.M4.SlotName(GunSlot.Magazine) == "Magazine" && !GunSpec.All.Where(g => g != GunSpec.M590).Any(g => new GunBuild(g).Fit(GunSlot.Muzzle, "m590breacher")), "Mossberg: which parts it takes");
        check(pump.Pieces(false).Where(x => x.Rides).Select(x => x.Name).SequenceEqual(new[] { "pump_m590" }) && torch.Pieces(false).Where(x => x.Rides).Select(x => x.Name).SequenceEqual(new[] { "pump_laser" }) && rails.Pieces(false).Where(x => x.Rides).Select(x => x.Name).OrderBy(x => x).SequenceEqual(new[] { "rails_m590", "side_laser", "side_light" }) && GunSpec.All.Where(g => g != GunSpec.M590 && !g.Pistol).All(g => !GunKitModel.ReadyFor(g).Any(k => GunBuild.Parse(k.Value).Pieces(false).Any(x => x.Rides))), "Mossberg: the forend and what hangs on it ride, on no other gun");
        check(shows(trench, false, "under_m590bayonet") && shows(trench, false, "pump_m590") && !shows(trench, false, "rails_m590") && shows(pump, false, "rear_ghost") && !shows(rails, false, "rear_ghost") && shows(rails, false, "top_rail") && !shows(pump, false, "top_rail") && shows(of("m590:m590ghost,m590muzzle,m590wood"), false, "pump_wood") && shows(torch, false, "barrel_m590bare"), "Mossberg: the bayonet needs no rail, a sight brings one, wood in place of plastic");
        var cut = trench.Copy(); check(cut.Fit(GunSlot.Barrel, "m590stub") && cut[GunSlot.Under] == "none" && cut.Fit(GunSlot.Under, "m590bayonet") && cut[GunSlot.Barrel] == "m590" && cut.Fit(GunSlot.Muzzle, "m590silencer") && cut[GunSlot.Under] == "none", "Mossberg: the bayonet only on the long barrel, not beside the silencer");
        check(pump.Stats().Rounds == 9 && rails.Stats().Rounds == 6 && pump.Stats().Spare == 0 && trench.Stats().Spare == 10 && new GunBuild().Stats().Spare == 0 && rails.Stats().Quiet && GunSpec.M590.Shots.Pellets == 9 && GunSpec.M590.Shots.Hits(100f, 15f) == 4f && GunSpec.M590.Shots.Hits(100f, 70f) == 16f && GunSpec.All.Where(g => g != GunSpec.M590).All(g => g.Shots.Pellets == 1 && g.Shots.Each == 0f && !g.Pump), "Mossberg: rounds, spare shells, pellets to kill");
        check(Math.Abs(pump.Line - 0.028f) < 1e-5f && Math.Abs(pump.Reach - 0.505f) < 1e-5f && Math.Abs(rails.Reach - 0.601f) < 1e-5f && rails.LeftBack == 0.040f && pump.LeftBack == 0f && torch.LeftBack == 0f && trench.LeftBack == 0f && of("m590:m590ghost,m590muzzle,m590,none,none,m590none,m590pistol").Rear == 0.254f && Math.Abs(-0.066f + GunSpec.M590.SeatZ - GunSpec.M590.BoreAtAim) < 2e-4f && Math.Abs(0.019f - GunSpec.M590.SeatZ - GunSpec.M590.PortUp) < 2e-4f, "Mossberg: the eye's height, length, the left hand on rails, seat, aim and port on the 76 EAGLE's hands");      // -0.066: its body under the eye when aiming; 0.019: where a round goes in
        foreach (var g in GunSpec.All) check(Math.Abs(g.SeatZ - 0.0753f - g.BoreAtAim) < 2e-4f || g.Carrier != "AR-15", "seat and aim belong together on the PATRIOT's hands: " + g.Name);
        check(rifle.RestZ == 0f && rifle.RestY == 0f && GunBuild.Parse("ak:pso").RestZ > 0.04f && GunBuild.Parse("ak:pso").RestY < 0f && GunBuild.Parse("ak:kashtan").RestZ == 0f && new GunBuild(GunSpec.M107).RestZ == GunSpec.M107.RestZ, "AK: with the long PSO-1 the gun is held further away, others stay");
        // The enemy's: only ordinary rifles give way, and every build has all its pieces near, in the middle and far away.
        check(EnemyGunModel.Ordinary(true, true, false, true, 1, 30, true) && !EnemyGunModel.Ordinary(false, true, false, true, 1, 30, true) && !EnemyGunModel.Ordinary(true, false, false, true, 1, 30, true) && !EnemyGunModel.Ordinary(true, true, true, true, 1, 30, true) && !EnemyGunModel.Ordinary(true, true, false, false, 1, 20, true) && !EnemyGunModel.Ordinary(true, true, false, true, 8, 20, true) && !EnemyGunModel.Ordinary(true, true, false, true, 1, 100, true) && !EnemyGunModel.Ordinary(true, true, false, true, 1, 30, false), "enemy guns: only an ordinary rifle gives way");
        foreach (var x in EnemyGunModel.Mix)
        {
            var b = GunBuild.Parse(x); check(b.ToString() == x && b.Gun == GunSpec.AK, "enemy guns: a build as written: " + x); var size = new int[3];
            for (int lv = 0; lv < EnemyGunModel.Levels; lv++) foreach (var p in EnemyGunModel.Pieces(b, lv)) { var file = ak.Pieces.ContainsKey(p.Name) ? ak : shared; if (!file.Pieces.ContainsKey(p.Name)) check(false, "enemy guns: piece " + p.Name); else size[lv] += file.Pieces[p.Name].Tris.Length / 3; }
            check(size[0] < 10000 && size[1] < 3000 && size[2] < 400, "enemy guns: light enough far away: " + string.Join(", ", size));
        }
        check(EnemyGunModel.Pick(0).ToString() == EnemyGunModel.Mix[0] && EnemyGunModel.Pick(-1) != null && Enumerable.Range(0, 10).Select(i => EnemyGunModel.Pick(i).ToString()).Distinct().Count() == 5, "enemy guns: a mix");
        var both = GunKitModel.ReadSaved("a\tholo\nb\tm21:art\n"); check(GunKitModel.SavedFor(GunSpec.M21, both).Single().Key == "b" && GunKitModel.SavedFor(GunSpec.M4, both).Single().Key == "a", "saved builds: each gun shows its own");
        foreach (var kv in m21.Pieces) f.Pieces["m21 " + kv.Key] = kv.Value; foreach (var kv in m249.Pieces) f.Pieces["m249 " + kv.Key] = kv.Value; foreach (var kv in m17.Pieces) f.Pieces["m17 " + kv.Key] = kv.Value; foreach (var kv in ak.Pieces) f.Pieces["ak " + kv.Key] = kv.Value; foreach (var kv in m107.Pieces) f.Pieces["m107 " + kv.Key] = kv.Value; foreach (var kv in mp5.Pieces) f.Pieces["mp5 " + kv.Key] = kv.Value; foreach (var kv in sting.Pieces) f.Pieces["skorpion " + kv.Key] = kv.Value; foreach (var kv in gpmg.Pieces) f.Pieces["m240 " + kv.Key] = kv.Value; foreach (var kv in moss.Pieces) f.Pieces["m590 " + kv.Key] = kv.Value; foreach (var kv in shared.Pieces) f.Pieces[kv.Key] = kv.Value;
        check(f.Pieces.ContainsKey("handle") && f.Colors.ContainsKey("metal"), "gun kit: moving parts and colors");
        check(f.Pieces.Values.All(p => p.Tris.All(i => i < p.Count) && p.Pos.All(v => Math.Abs(v) < 0.8f)), "gun kit: sound meshes");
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

        // Every gun has numbers of its own, and they mean what we say: soldiers have 100 health.
        foreach (var g in GunSpec.All)
        {
            var o = g.Shots; check(o != null && o.Damage > 0f && o.Balance > 0f && o.Speed > (g.Rocket != null ? 150f : 300f) && o.Rpm > 0f && o.Rounds > 0 && o.Spare > 0 && o.Reload > 0f && o.Raise > 0f && o.Calm > 0f, "own numbers: " + g.Name);
            if (g.Rocket != null) check(o.At(0f) == 1f && o.At(o.Reach) == 1f && o.At(5000f) == 1f && g.Rocket.Blast > 0f && g.Rocket.BlastRange > 0f && g.Rocket.Zero > 0f, "own numbers: a rocket hits as hard far away: " + g.Name);
            else check(o.Full < o.Far && o.Least > 0f && o.Least < 1f && o.At(0f) == 1f && o.At(o.Full) == 1f && o.At(o.Far) == o.Least && o.At(o.Far * 2f) == o.Least && o.MaxAim < o.MaxHip, "own numbers: falling with distance: " + g.Name);
            check(o.Rounds == new GunBuild(g).Stats().Rounds || new GunBuild(g).Stats().Rounds == 0, "own numbers: the plain magazine: " + g.Name);
        }
        check(GunSpec.M4.Shots.Hits(100f, 100f) == 3f && GunSpec.M4.Shots.Hits(100f, 300f) == 4f && GunSpec.M21.Shots.Hits(100f, 300f) == 2f && GunSpec.M21.Shots.Hits(100f, 500f) == 2f && GunSpec.M21.Shots.Hits(100f, 900f) == 3f, "own numbers: hits to kill");
        check(GunBuild.Parse("holo,hider,short").Stats().Speed < 1f && GunBuild.Parse("holo,hider,long").Stats().Speed > 1f, "a short barrel's bullets are slower");

        // One button: auto, semi, launcher, auto.
        check(FireModeModel.Next(-1, 1, true, true, true) == FireModeModel.Step.Semi && FireModeModel.Next(-1, 1, true, false, true) == FireModeModel.Step.Auto && FireModeModel.Next(0, 1, true, false, true) == FireModeModel.Step.NextWeapon && FireModeModel.Next(-1, 1, false, false, true) == FireModeModel.Step.None, "fire mode: a tap leaves the launcher alone, and brings the gun back");
        check(FireModeModel.Next(-1, 0, true, false, false) == FireModeModel.Step.Auto && FireModeModel.Next(-1, 0, false, false, false) == FireModeModel.Step.None && FireModeModel.Next(-1, 1, false, false, false) == FireModeModel.Step.NextWeapon, "fire mode: plain guns");
        check(FireModeModel.Second(-1, 1, 0.2f, true) && !FireModeModel.Second(-1, 1, 0.6f, true) && !FireModeModel.Second(-1, 0, 0.2f, true) && !FireModeModel.Second(-1, 1, 0.2f, false) && !FireModeModel.Second(0, 1, 0.2f, true), "fire mode: two quick taps from the gun take the launcher");
        Console.WriteLine("GunKitTests: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
