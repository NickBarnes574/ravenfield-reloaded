// Our mounted guns: every one of them has all its pieces in the right places, its reload runs through, and who goes to a gun.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RavenfieldController;

static class MountTests
{
    static int failed, n;
    static void T(bool ok, string what) { n++; if (!ok) { failed++; Console.WriteLine("FAIL mounts: " + what); } }
    static bool Near(float a, float b, float by) { return Math.Abs(a - b) <= by; }

    public static int Run(string src)
    {
        failed = n = 0;
        foreach (var m in MountSpec.All) T((CaseModel.For(m.Id) == null) == (m.Rocket != null || m.Tube != null), m.Id + " has empty cases of its own");
        foreach (var m in MountSpec.All) if (m.Flak != null) Flak(m, Path.Combine(src, "../../assets/weapons/" + m.Model + ".bin")); else if (m.Tube == null) Gun(m, Path.Combine(src, "../../assets/weapons/" + m.Model + ".bin")); else Launcher(m, Path.Combine(src, "../../assets/weapons/" + m.Model + ".bin"));
        TubeReloads(); FlakReloads(); Places(); Reloads(); Crews(); Launchers(src);
        Console.WriteLine("mounts: " + (n - failed) + "/" + n); return failed;
    }

    // min, max along one axis
    static float[] Span(GunPiece p, int axis) { float a = 9f, b = -9f; for (int i = 0; i < p.Count; i++) { float v = p.Pos[i * 3 + axis]; a = Math.Min(a, v); b = Math.Max(b, v); } return new[] { a, b }; }

    static void Gun(MountSpec m, string path)
    {
        var f = GunModelFile.Read(File.ReadAllBytes(path)); var need = new List<string> { "gun", "cradle", "barrel", "cover", "handle", "can", "head", "far" }; if (!m.Carried) need.AddRange(new[] { "stand", "far_stand" }); for (int i = 0; i < m.BeltSteps; i++) need.Add("belt" + i);
        foreach (var x in need) T(f.Pieces.ContainsKey(x), m.Id + " has " + x); if (failed > 0) return;
        T(f.Rgb.Count <= 28, m.Id + " colors fit the paint picture");
        T(Near(Span(f.Pieces["barrel"], 2)[1], m.Muzzle, .01f), m.Id + " fires from the end of its barrel");
        T(Near(Span(f.Pieces["far"], 2)[1], m.Muzzle, .02f), m.Id + " as long from far away");
        if (!m.Carried) T(Near(Span(f.Pieces["stand"], 1)[0], -m.Bore - 1.1556f, .01f), m.Id + " stands on the ground");
        T(m.Stock || Near(Span(f.Pieces["gun"], 0)[1], m.GripX + (m.Flat ? .045f : .018f), .01f), m.Id + " grips where the hands go");
        T(m.Stock ? Near(m.EyeZ, Span(f.Pieces["gun"], 2)[0] + .11f, .05f) : Span(f.Pieces["gun"], 2)[0] > m.EyeZ + .05f, m.Id + " eye behind the gun");
        T(Near(Span(f.Pieces["cover"], 2)[1], 0f, .03f) && Span(f.Pieces["cover"], 2)[0] < -.2f, m.Id + " cover hinged in front");
        T(Near(m.HingeZ + Span(f.Pieces["cover"], 2)[0], m.HingeZ + m.LatchZ, .04f), m.Id + " hand at the cover's latch"); float behind = Span(f.Pieces["can"], 2)[0] - m.BoxZ; T(behind > .04f && behind < .1f, m.Id + " hand behind the can");
        T(m.Carried && m.Side == MountSide.Theirs ? Span(f.Pieces["belt0"], 0)[0] > 0f && Span(f.Pieces["can"], 1)[1] < -.04f && Span(f.Pieces["belt0"], 1)[0] < Span(f.Pieces["can"], 1)[1] + .01f : m.Mirror ? Span(f.Pieces["belt0"], 0)[1] > .1f && Span(f.Pieces["can"], 0)[0] > 0f && m.LatchX > 0f && m.KnobX <= 0f : Span(f.Pieces["belt0"], 0)[0] < -.1f, m.Id + " fed from its side");
        Faces(m, f);
        int near = need.Where(x => !x.StartsWith("far") && (!x.StartsWith("belt") || x == "belt0")).Sum(x => f.Pieces[x].Tris.Length / 3); T(near < 18000, m.Id + " near triangles " + near);
        T((f.Pieces["far"].Tris.Length + (m.Carried ? 0 : f.Pieces["far_stand"].Tris.Length)) / 3 < 600, m.Id + " cheap from far away");
        // a belt never overheats it, and the next one starts cool
        T(m.HeatShot * m.Shots.Rounds < 1f, m.Id + " fires a whole belt"); T(m.HeatLost * m.Shots.Reload >= 1f, m.Id + " cool again after the reload");
        T(m.Shots.Hits(100f, 300f) >= 1f && m.Shots.Hard == !m.Carried, m.Id + " harms vehicles, a rifle's round only thin ones");
    }

    static void Faces(MountSpec m, GunModelFile f)
    {
        // no triangle faces the wrong way
        int wrong = 0, all = 0;
        foreach (var p in f.Pieces.Values) for (int t = 0; t < p.Tris.Length; t += 3)
        {
            int a = p.Tris[t] * 3, b = p.Tris[t + 1] * 3, c = p.Tris[t + 2] * 3; var v = p.Pos; float ux = v[b] - v[a], uy = v[b + 1] - v[a + 1], uz = v[b + 2] - v[a + 2], wx = v[c] - v[a], wy = v[c + 1] - v[a + 1], wz = v[c + 2] - v[a + 2];
            float dot = (uy * wz - uz * wy) * p.Normal[a] + (uz * wx - ux * wz) * p.Normal[a + 1] + (ux * wy - uy * wx) * p.Normal[a + 2]; all++; if (dot < 0f) wrong++;
        }
        T(wrong < all / 200, m.Id + ": " + wrong + " of " + all + " triangles inside out");
    }

    static void Launcher(MountSpec m, string path)
    {
        var f = GunModelFile.Read(File.ReadAllBytes(path)); var b = m.Tube; var need = new[] { "gun", "can", "load", "cover", "missile", "head", "stand", "far", "far_stand" };
        foreach (var x in need) T(f.Pieces.ContainsKey(x), m.Id + " has " + x); if (failed > 0) return; T(f.Rgb.Count <= 28, m.Id + " colors fit the paint picture");
        float front = Math.Max(Span(f.Pieces["gun"], 2)[1], Span(f.Pieces["can"], 2)[1]); T(Near(front, m.Muzzle, .01f), m.Id + " fires from the end of its tube " + front); T(Near(Span(f.Pieces["far"], 2)[1], m.Muzzle, .02f) && Near(Span(f.Pieces["far"], 2)[0], b.Back, .02f), m.Id + " as long from far away");
        T(Near(Span(f.Pieces["can"], 2)[0], b.Back, .01f), m.Id + " rear end"); T(Near(Span(f.Pieces["stand"], 1)[0], -m.Bore - b.Axis, .01f) && Near(Span(f.Pieces["far_stand"], 1)[0], -m.Bore - b.Axis, .03f), m.Id + " stands on the ground");
        T(b.EyeZ > Span(f.Pieces["gun"], 2)[1] - .2f || b.EyeZ > .6f, m.Id + " nothing in front of the sight"); T(Math.Abs(b.SeatX) > b.Wide + .2f, m.Id + " his head beside the tube"); T(b.SeatZ < m.GripZ - .4f, m.Id + " he stands behind the knobs");
        T(Math.Abs(b.HoldX) <= b.Wide && b.HoldZ > b.Back && b.HoldZ < m.GripZ, m.Id + " hand on the container"); T(Math.Sign(b.SeatX) == -b.Loader, m.Id + " loads with the hand beside the tube");
        T(b.Slide > 0f && b.Drop < m.Bore + b.Axis - b.Wide, m.Id + " the container does not go into the ground"); T(Math.Abs(Span(f.Pieces["missile"], 2)[1]) < .8f, m.Id + " missile about its middle");
        Faces(m, f); int near = need.Where(x => !x.StartsWith("far") && x != "missile").Sum(x => f.Pieces[x].Tris.Length / 3); T(near < 18000, m.Id + " near triangles " + near); T((f.Pieces["far"].Tris.Length + f.Pieces["far_stand"].Tris.Length) / 3 < 800, m.Id + " cheap from far away");
        T(m.Shots.Hits(4000f, 300f) == 2f && m.Shots.Hits(1000f, 300f) == 1f, m.Id + " two hits for a tank, one for a jeep"); T(m.Shots.Rounds == 1, m.Id + " one missile at a time");
    }

    static void TubeReloads()
    {
        var r = new TubeReload(); var a = r.At(0f); var z = r.At(1f); T(a.Can && !a.Load && a.Away == 0f && a.Clamp == 0f && a.Hand == 0f, "launcher starts empty"); T(z.Can && z.Load && z.Away == 0f && z.Clamp == 0f && z.Hand == 0f, "launcher ends loaded"); T(!r.At(.44f).Can, "a moment without a container");
        var was = a;
        for (int i = 1; i <= 400; i++)
        {
            var p = r.At(i / 400f); T(Math.Abs(p.Clamp - was.Clamp) < .06f && Math.Abs(p.Hand - was.Hand) < .06f, "launcher smooth at " + i); if (p.Can && was.Can) T(Math.Abs(p.Away - was.Away) < .03f, "container smooth at " + i); else T(!p.Can || p.Away > .95f, "changes out of the way");
            if (p.Away > 0f && p.Can) T(p.Clamp > .9f, "only under an open clamp at " + i); if (p.Hand > .05f) T(p.Away < .75f, "in reach at " + i); if (p.Load != was.Load) T(!was.Can, "the full one is another one"); was = p;
        }
        T(TubeReload.Rest(true).Load && !TubeReload.Rest(false).Load && TubeReload.Out(1f) == 1f && TubeReload.Off(.5f) == 0f, "first straight out");
    }

    static void Flak(MountSpec m, string path)
    {
        var f = GunModelFile.Read(File.ReadAllBytes(path)); var b = m.Flak; var need = new List<string> { "stand", "head", "gun", "barrel", "sight", "far", "far_head", "far_stand" }; if (b.Barrels > 1) need.Add("barrel2"); if (b.Boxes) { need.Add("can"); need.Add("can2"); } if (b.Wheels) { need.Add("wheel_turn"); need.Add("wheel_tip"); }
        foreach (var x in need) T(f.Pieces.ContainsKey(x), m.Id + " has " + x); if (failed > 0) return; T(f.Pieces.Count == need.Count, m.Id + " uses every piece"); T(f.Rgb.Count <= 28, m.Id + " colors fit the paint picture");
        var barrel = f.Pieces["barrel"]; T(Near(Span(barrel, 2)[1], m.Muzzle, .01f) && Near(Span(f.Pieces["far"], 2)[1], m.Muzzle, .02f), m.Id + " fires from the end of its barrels"); T(Near(Span(barrel, 0)[0], -Span(barrel, 0)[1], .01f), m.Id + " barrel about its bore");
        T(Near(Span(f.Pieces["stand"], 1)[0], 0f, .02f) && Near(Span(f.Pieces["far_stand"], 1)[0], 0f, .02f), m.Id + " stands on the ground");
        // tipped as far down as it goes, the muzzle stays clear of the ground, and up, the breech does
        double up = m.Up * Math.PI / 180.0, down = m.Down * Math.PI / 180.0; T(b.Axis - Math.Sin(down) * m.Muzzle > .3, m.Id + " muzzle over the ground"); T(b.Axis + Math.Sin(up) * Span(f.Pieces["gun"], 2)[0] > .2, m.Id + " breech over the ground");
        T(b.Spin > 0f == (b.Barrels == 1) && (b.Barrels == 1 ? b.Apart == 0f : b.Apart > .05f), m.Id + " barrels beside each other or turning");
        // the eye over the seat, where the game's sitting soldier has it, and the hands in his reach (shoulders .5 over the seat)
        T(Near(b.SightX, b.SeatX, .01f) && Near(m.SightY + b.EyeY, b.SeatY + .95f, .12f) && Near(b.SightZ + m.EyeZ, b.SeatZ, .1f), m.Id + " eye where his head is");
        if (b.Wheels) { T(Span(f.Pieces["wheel_turn"], 1)[1] > MountFlak.KnobR && Near(Span(f.Pieces["wheel_turn"], 2)[0], MountFlak.KnobZ, .04f), m.Id + " knob"); T(Reach(b, b.TurnX, b.TurnY, b.TurnZ) < .62f && Reach(b, b.TipX, b.TipY, b.TipZ) < .62f, m.Id + " wheels in reach"); T(b.TipX < b.SeatX && b.TurnX > b.SeatX, m.Id + " a wheel for each hand"); }
        else T(Reach(b, m.GripX, m.GripY, m.GripZ) < .7f, m.Id + " grips in reach");
        if (b.Boxes) { var c = f.Pieces["can"]; T(Near((Span(c, 0)[0] + Span(c, 0)[1]) / 2f, b.BoxX, .01f) && Near((Span(c, 1)[0] + Span(c, 1)[1]) / 2f, b.BoxY, .01f) && Near((Span(c, 2)[0] + Span(c, 2)[1]) / 2f, b.BoxZ, .01f), m.Id + " middle of the box"); T(Near(Span(c, 0)[0], -Span(f.Pieces["can2"], 0)[1], .01f), m.Id + " a box on each side"); T(b.Axis + Span(c, 1)[0] - b.BoxDrop > .4f, m.Id + " box over its wheels"); }
        // the largest two guns: a little more than the others near by
        Faces(m, f); int near = need.Where(x => !x.StartsWith("far")).Sum(x => f.Pieces[x].Tris.Length / 3); T(near < 21000, m.Id + " near triangles " + near); T(need.Where(x => x.StartsWith("far")).Sum(x => f.Pieces[x].Tris.Length / 3) < 800, m.Id + " cheap from far away");
        T(m.Shots.Hard && m.Shots.Auto && b.Blast > 0f && b.BlastRange <= b.Fuse && b.Ends / m.Shots.Speed < 1.5f && b.Ends >= m.Shots.Reach, m.Id + " bursts in time");
        float second = b.Blast * m.Shots.Rpm / 60f; T(second > 250f && second < 400f, m.Id + " as strong as the other: " + second); T(b.Blast * b.Soldiers < 20f, m.Id + " no gun against people");
        T(BlastModel.For(FxRecipes.WeaponKind("ProximityFuzeProjectile", "Mounted Weapon", b.BlastRange), false, b.Blast, b.BlastRange, true, 60f / m.Shots.Rpm).Any == false, m.Id + " keeps its own blast");
    }
    static float Reach(MountFlak b, float x, float y, float z) { float side = (x > b.SeatX ? .2f : -.2f), dx = x - b.SeatX - side, dy = y - b.SeatY - .5f, dz = z - MountSpec.WristBack + MountFlak.KnobZ - b.SeatZ; return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz); }

    static void FlakReloads()
    {
        var a = FlakReload.At(0f); var z = FlakReload.At(1f); T(a.Box && a.Away == 0f && a.Hand == 0f && z.Box && z.Away == 0f && z.Hand == 0f, "boxes start and end in their places"); T(!FlakReload.At(.45f).Box, "a moment without boxes"); T(FlakReload.Off(.4f) == 0f && FlakReload.Out(1f) == 1f, "aside before down"); var was = a;
        for (int i = 1; i <= 400; i++)
        {
            var p = FlakReload.At(i / 400f); T(Math.Abs(p.Hand - was.Hand) < .06f, "left hand smooth at " + i); if (p.Box && was.Box) T(Math.Abs(p.Away - was.Away) < .03f, "boxes smooth at " + i); else T(!p.Box || p.Away > .95f, "boxes change out of the way"); if (p.Hand > .05f) T(p.Away < .9f, "boxes in reach at " + i); was = p;
        }
    }

    static void Places()
    {
        T(MountSpec.For(MountSlot.MachineGun, MountSide.Ours) == MountSpec.M2, "your side has the M2"); T(MountSpec.For(MountSlot.MachineGun, MountSide.Theirs) == MountSpec.Dshk, "the enemy has the DShK"); T(MountSpec.For(MountSlot.AntiTank, MountSide.Ours) == MountSpec.Tow && MountSpec.For(MountSlot.AntiTank, MountSide.Theirs) == MountSpec.Kornet, "TOW against Kornet");
        var theirs = new MountSpec { Id = "x", Slot = MountSlot.MachineGun, Side = MountSide.Theirs }; var both = new[] { MountSpec.M2, theirs };
        T(MountSpec.For(new[] { MountSpec.M2 }, MountSlot.MachineGun, MountSide.Theirs) == MountSpec.M2, "the enemy borrows it until he has his own");
        T(MountSpec.For(both, MountSlot.MachineGun, MountSide.Theirs) == theirs && MountSpec.For(both, MountSlot.MachineGun, MountSide.Ours) == MountSpec.M2, "each side its own");
        T(MountSpec.For(MountSlot.AntiAir, MountSide.Ours) == MountSpec.M167 && MountSpec.For(MountSlot.AntiAir, MountSide.Theirs) == MountSpec.Zu23 && MountSpec.M167.Id == "m167", "Vulcan against ZU-23-2, by the name the map asks for");
        T(MountSpec.For(new[] { MountSpec.M2 }, MountSlot.AntiAir, MountSide.Ours) == null, "no gun of ours: the game's");
        T(MountSpec.All.Select(x => x.Id).Distinct().Count() == MountSpec.All.Length && MountSpec.All.Select(x => x.Name).Distinct().Count() == MountSpec.All.Length, "names of their own");
    }

    static void Reloads()
    {
        var r = new MountReload(); var a = r.At(0f, false); var z = r.At(1f, false);
        T(a.Cover == 0f && a.Can && !a.Belt && a.Left == 0f && a.Right == 0f, "starts as it stands"); T(z.Cover == 0f && z.Can && z.Belt && z.Left == 0f && z.Right == 0f && z.Handle == 0f && z.CanDown == 0f, "ends ready to fire");
        T(r.At(.1f, true).Belt && !r.At(.3f, true).Belt, "the old belt goes with its can"); T(!r.At(.38f, true).Can, "a moment without a can");
        var was = a;
        for (int i = 1; i <= 400; i++)
        {
            var p = r.At(i / 400f, false);
            T(Math.Abs(p.Cover - was.Cover) < .06f && Math.Abs(p.Handle - was.Handle) < .13f && Math.Abs(p.Right - was.Right) < .1f, "smooth at " + i);
            if (p.Can && was.Can) T(Math.Abs(p.CanDown - was.CanDown) < .03f, "can smooth at " + i);
            if (p.LeftAt != was.LeftAt) T(p.Left < .05f && was.Left < .05f, "the left hand changes its aim at the grip"); else T(Math.Abs(p.Left - was.Left) < .12f, "left hand smooth at " + i);
            if (p.Belt != was.Belt) T(p.Cover > .9f, "the belt changes under an open cover");
            if (p.Handle > 0f) T(p.Right > .9f, "drawn by the hand");
            was = p;
        }
        T(!MountReload.Rest(0).Belt && MountReload.Rest(5).Belt && MountReload.Rest(-1).Belt, "empty shows no belt");
    }

    static void Launchers(string src)
    {
        foreach (var m in MountSpec.All)
        {
            if (m.Rocket == null) { T(m.RocketFrom == null && m.Fires == "", m.Id + " fires bullets"); continue; }
            var f = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + m.Model + ".bin"))); T(f.Pieces.ContainsKey("round"), m.Id + " has a round to fly"); T(!string.IsNullOrEmpty(m.RocketFrom), m.Id + " takes the round from one of the game's launchers");
            T(m.Rocket.Blast > 0f && m.Rocket.BlastRange > 0f && m.Rocket.End > m.Rocket.Kill, m.Id + " bursts"); T(Near(m.Rocket.Direct, m.Shots.Damage, .1f), m.Id + " one number for a direct hit");
        }
        var g = MountSpec.Mk19; T(Array.IndexOf(MountSpec.All, MountSpec.M2) < Array.IndexOf(MountSpec.All, g), "the M2 stays your side's first");
        T(FxRecipes.WeaponKind("ExplodingProjectile", "Reloaded " + g.Name + " " + g.Fires, g.Rocket.BlastRange) == BlastKind.Frag, "bursts like a grenade"); T(ShotPathModel.KindOf("ExplodingProjectile", "Reloaded " + g.Name + " " + g.Fires, g.Rocket.BlastRange, g.Shots.Speed) == SwayKind.None, "a grenade flies straight on its arc");
        // The lines of its sight (mk19.py, ladder) are drawn for 200 m level with the post and 600 m 10.8 mm lower, 290 mm from the eye.
        Func<float, float> low = d => (float)Math.Tan((GunRocket.Rise(g.Shots.Speed, 9.81f, d) - GunRocket.Rise(g.Shots.Speed, 9.81f, g.Rocket.Zero)) * Math.PI / 180.0) * 290f; T(Near(low(200f), 0f, .01f) && Near(low(600f), 10.9f, .2f), "sight lines fit the round: " + low(600f));
        // The enemy's AGS-17: the same, its marks are 192 mm from the eye (ags17.py, ladder). Weaker than the Mk 19 in every way that counts, and the DShK stays his first.
        var a = MountSpec.Ags17; T(Array.IndexOf(MountSpec.All, MountSpec.Dshk) < Array.IndexOf(MountSpec.All, MountSpec.Pkb) && MountSpec.Pkb.Side == MountSide.Theirs && MountSpec.All.Where(x => x.Carried).SequenceEqual(new[] { MountSpec.Pkb, MountSpec.Pku, MountSpec.M240b }) && MountSpec.For(MountSlot.MachineGun, MountSide.Ours) == MountSpec.M2, "the PKB, the PKM and the M240B never stand on the ground"); T(Array.IndexOf(MountSpec.All, MountSpec.Dshk) < Array.IndexOf(MountSpec.All, a) && a.Side == MountSide.Theirs, "the DShK stays the enemy's first");
        T(FxRecipes.WeaponKind("ExplodingProjectile", "Reloaded " + a.Name + " " + a.Fires, a.Rocket.BlastRange) == BlastKind.Frag && ShotPathModel.KindOf("ExplodingProjectile", "Reloaded " + a.Name + " " + a.Fires, a.Rocket.BlastRange, a.Shots.Speed) == SwayKind.None, "its grenades too");
        float drop = (float)Math.Tan((GunRocket.Rise(a.Shots.Speed, 9.81f, 600f) - GunRocket.Rise(a.Shots.Speed, 9.81f, a.Rocket.Zero)) * Math.PI / 180.0) * 192f; T(Near(drop, 11.1f, .1f), "its marks fit the round: " + drop);
        T(a.Rocket.Blast < g.Rocket.Blast && a.Rocket.Kill < g.Rocket.Kill && a.Shots.Rounds < g.Shots.Rounds, "the Mk 19 is the stronger one");
        T(!a.Armed(5f) && a.Armed(20f) && a.Arms > a.Rocket.End * 1.5f && a.Arms < MountCrew.Closest && g.Armed(0f), "its crew is out of reach of its own first grenade");
        var ap = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + a.Model + ".bin"))).Pieces; T(Near(Span(ap["round"], 0)[1], .015f, .001f) && ap.ContainsKey("empty"), "30 mm");
        // the whole case of an empty one is there, and a round fits the barrel
        var p = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + g.Model + ".bin"))).Pieces; T(Near(Span(p["round"], 0)[1], .02f, .002f) && p.ContainsKey("empty"), "40 mm");
    }

    static void Crews()
    {
        T(MountCrew.Useful(100f, 30f) && !MountCrew.Useful(100f, 120f) && !MountCrew.Useful(900f, 0f) && !MountCrew.Useful(5f, 0f), "only somebody it can turn to");
        T(MountCrew.Pick(new[] { 20f, 8f, 12f }, new[] { true, false, true }) == 2, "the nearest alert one"); T(MountCrew.Pick(new[] { 40f }, new[] { true }) == -1, "not from far away"); T(MountCrew.Pick(new[] { 40f }, new[] { true }, MountCrew.Reach(MountSpec.All.First(m => m.Flak != null))) == 0 && MountCrew.Reach(MountSpec.All.First(m => m.Flak == null)) == MountCrew.Near, "further to an anti-air gun"); T(MountCrew.Pick(new float[0], new bool[0]) == -1, "nobody there");
        T(MountCrew.Stays(5f) && !MountCrew.Stays(30f), "leaves when it is quiet");
        var tow = MountSpec.Tow; T(MountCrew.Useful(tow, 300f, 170f, true) && !MountCrew.Useful(tow, 300f, 0f, false) && !MountCrew.Useful(tow, 10f, 0f, true) && !MountCrew.Useful(tow, 900f, 0f, true), "a missile only for what drives, all round");
        T(MountCrew.Useful(MountSpec.M2, 100f, 30f, false) && MountCrew.Useful(null, 100f, 30f, false) && !MountCrew.Useful(MountSpec.M2, 100f, 120f, true), "guns as before");
        foreach (var aa in new[] { MountSpec.Zu23, MountSpec.M167 }) T(MountCrew.Useful(aa, 600f, 170f, false, true) && MountCrew.Useful(aa, 300f, 170f, true) && !MountCrew.Useful(aa, 600f, 0f, true) && !MountCrew.Useful(aa, 100f, 0f, false) && !MountCrew.Useful(aa, 5f, 0f, false, true) && !MountCrew.Useful(aa, 900f, 0f, false, true), aa.Id + " for aircraft and who drives, all round");
        T(!MountCrew.Useful(MountSpec.Kornet, 300f, 0f, false, true), "no missile for an aircraft");
        T(MountCrew.Useful(MountSpec.Kornet, 390f, 170f, true) && !MountCrew.Useful(MountSpec.Kornet, 420f, 0f, true) && MountCrew.Useful(tow, 420f, 0f, true) && MountSpec.Kornet.Shots.Reach == MountCrew.TubeTheirs, "the enemy's launcher from nearer");
        T(MountSpec.All.Where(m => !m.Carried).All(m => MountCrew.Arc < m.Aside), "sent only where the gun reaches");
    }
}
