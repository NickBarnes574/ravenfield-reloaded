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
        foreach (var m in MountSpec.All) Gun(m, Path.Combine(src, "../../assets/weapons/" + m.Model));
        Places(); Reloads(); Crews(); Launchers(src);
        Console.WriteLine("mounts: " + (n - failed) + "/" + n); return failed;
    }

    // min, max along one axis
    static float[] Span(GunPiece p, int axis) { float a = 9f, b = -9f; for (int i = 0; i < p.Count; i++) { float v = p.Pos[i * 3 + axis]; a = Math.Min(a, v); b = Math.Max(b, v); } return new[] { a, b }; }

    static void Gun(MountSpec m, string path)
    {
        var f = GunModelFile.Read(File.ReadAllBytes(path)); var need = new List<string> { "gun", "cradle", "barrel", "cover", "handle", "can", "head", "stand", "far", "far_stand" }; for (int i = 0; i < m.BeltSteps; i++) need.Add("belt" + i);
        foreach (var x in need) T(f.Pieces.ContainsKey(x), m.Id + " has " + x); if (failed > 0) return;
        T(f.Rgb.Count <= 28, m.Id + " colors fit the paint picture");
        T(Near(Span(f.Pieces["barrel"], 2)[1], m.Muzzle, .01f), m.Id + " fires from the end of its barrel");
        T(Near(Span(f.Pieces["far"], 2)[1], m.Muzzle, .02f), m.Id + " as long from far away");
        T(Near(Span(f.Pieces["stand"], 1)[0], -m.Bore - 1.1556f, .01f), m.Id + " stands on the ground");
        T(Near(Span(f.Pieces["gun"], 0)[1], m.GripX + .018f, .01f), m.Id + " grips where the hands go");
        T(Span(f.Pieces["gun"], 2)[0] > m.EyeZ + .05f, m.Id + " eye behind the gun");
        T(Near(Span(f.Pieces["cover"], 2)[1], 0f, .03f) && Span(f.Pieces["cover"], 2)[0] < -.2f, m.Id + " cover hinged in front");
        T(Near(m.HingeZ + Span(f.Pieces["cover"], 2)[0], m.HingeZ + m.LatchZ, .04f), m.Id + " hand at the cover's latch"); float behind = Span(f.Pieces["can"], 2)[0] - m.BoxZ; T(behind > .04f && behind < .1f, m.Id + " hand behind the can");
        T(Span(f.Pieces["belt0"], 0)[0] < -.1f, m.Id + " fed from the left");
        // no triangle faces the wrong way
        int wrong = 0, all = 0;
        foreach (var p in f.Pieces.Values) for (int t = 0; t < p.Tris.Length; t += 3)
        {
            int a = p.Tris[t] * 3, b = p.Tris[t + 1] * 3, c = p.Tris[t + 2] * 3; var v = p.Pos; float ux = v[b] - v[a], uy = v[b + 1] - v[a + 1], uz = v[b + 2] - v[a + 2], wx = v[c] - v[a], wy = v[c + 1] - v[a + 1], wz = v[c + 2] - v[a + 2];
            float dot = (uy * wz - uz * wy) * p.Normal[a] + (uz * wx - ux * wz) * p.Normal[a + 1] + (ux * wy - uy * wx) * p.Normal[a + 2]; all++; if (dot < 0f) wrong++;
        }
        T(wrong < all / 200, m.Id + ": " + wrong + " of " + all + " triangles inside out");
        int near = need.Where(x => !x.StartsWith("far") && (!x.StartsWith("belt") || x == "belt0")).Sum(x => f.Pieces[x].Tris.Length / 3); T(near < 18000, m.Id + " near triangles " + near);
        T((f.Pieces["far"].Tris.Length + f.Pieces["far_stand"].Tris.Length) / 3 < 600, m.Id + " cheap from far away");
        // a belt never overheats it, and the next one starts cool
        T(m.HeatShot * m.Shots.Rounds < 1f, m.Id + " fires a whole belt"); T(m.HeatLost * m.Shots.Reload >= 1f, m.Id + " cool again after the reload");
        T(m.Shots.Hits(100f, 300f) >= 1f && m.Shots.Hard, m.Id + " harms vehicles");
    }

    static void Places()
    {
        T(MountSpec.For(MountSlot.MachineGun, MountSide.Ours) == MountSpec.M2, "your side has the M2"); T(MountSpec.For(MountSlot.MachineGun, MountSide.Theirs) == MountSpec.Dshk, "the enemy has the DShK");
        var theirs = new MountSpec { Id = "x", Slot = MountSlot.MachineGun, Side = MountSide.Theirs }; var both = new[] { MountSpec.M2, theirs };
        T(MountSpec.For(new[] { MountSpec.M2 }, MountSlot.MachineGun, MountSide.Theirs) == MountSpec.M2, "the enemy borrows it until he has his own");
        T(MountSpec.For(both, MountSlot.MachineGun, MountSide.Theirs) == theirs && MountSpec.For(both, MountSlot.MachineGun, MountSide.Ours) == MountSpec.M2, "each side its own");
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
            var f = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + m.Model))); T(f.Pieces.ContainsKey("round"), m.Id + " has a round to fly"); T(!string.IsNullOrEmpty(m.RocketFrom), m.Id + " takes the round from one of the game's launchers");
            T(m.Rocket.Blast > 0f && m.Rocket.BlastRange > 0f && m.Rocket.End > m.Rocket.Kill, m.Id + " bursts"); T(Near(m.Rocket.Direct, m.Shots.Damage, .1f), m.Id + " one number for a direct hit");
        }
        var g = MountSpec.Mk19; T(Array.IndexOf(MountSpec.All, MountSpec.M2) < Array.IndexOf(MountSpec.All, g), "the M2 stays your side's first");
        T(FxRecipes.WeaponKind("ExplodingProjectile", "Reloaded " + g.Name + " " + g.Fires, g.Rocket.BlastRange) == BlastKind.Frag, "bursts like a grenade"); T(ShotPathModel.KindOf("ExplodingProjectile", "Reloaded " + g.Name + " " + g.Fires, g.Rocket.BlastRange, g.Shots.Speed) == SwayKind.None, "a grenade flies straight on its arc");
        // The lines of its sight (mk19.py, ladder) are drawn for 200 m level with the post and 600 m 10.8 mm lower, 290 mm from the eye.
        Func<float, float> low = d => (float)Math.Tan((GunRocket.Rise(g.Shots.Speed, 9.81f, d) - GunRocket.Rise(g.Shots.Speed, 9.81f, g.Rocket.Zero)) * Math.PI / 180.0) * 290f; T(Near(low(200f), 0f, .01f) && Near(low(600f), 10.9f, .2f), "sight lines fit the round: " + low(600f));
        // the whole case of an empty one is there, and a round fits the barrel
        var p = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + g.Model))).Pieces; T(Near(Span(p["round"], 0)[1], .02f, .002f) && p.ContainsKey("empty"), "40 mm");
    }

    static void Crews()
    {
        T(MountCrew.Useful(100f, 30f) && !MountCrew.Useful(100f, 120f) && !MountCrew.Useful(900f, 0f) && !MountCrew.Useful(5f, 0f), "only somebody it can turn to");
        T(MountCrew.Pick(new[] { 20f, 8f, 12f }, new[] { true, false, true }) == 2, "the nearest alert one"); T(MountCrew.Pick(new[] { 40f }, new[] { true }) == -1, "not from far away"); T(MountCrew.Pick(new float[0], new bool[0]) == -1, "nobody there");
        T(MountCrew.Stays(5f) && !MountCrew.Stays(30f), "leaves when it is quiet");
        T(MountSpec.All.All(m => MountCrew.Arc < m.Aside), "sent only where the gun reaches");
    }
}
