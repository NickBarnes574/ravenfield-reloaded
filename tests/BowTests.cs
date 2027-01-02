using System;
using System.IO;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.BowModel;
using L = RavenfieldController.BowLoad;

static class BowTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL BowTests " + what); } }
    static float Far(V3 a, V3 b) { return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z)); }
    static bool Is(V3 v, float x, float y, float z) { return Far(v, new V3(x, y, z)) < 1e-4f; }

    public static int Run(string src)
    {
        var g = GunSpec.XBOW; var plain = new GunBuild(g); var shared = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/attachments.bin"))); var own = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/xbow.bin"))); var m4 = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/m4.bin")));
        // The model.
        check(own.Colors.SequenceEqual(shared.Colors) && !own.Pieces.Keys.Any(x => shared.Pieces.ContainsKey(x) || x != "body" && x != "grip" && x != "handle" && m4.Pieces.ContainsKey(x)), "its file has the shared colors and no shared piece");
        check(new[] { "limb_l", "limb_r", "cord", "cable", GunBuild.Limbs, GunBuild.String, "bolt_xbroad", "bolt_xlight", "mag_xbroad", "mag_xlight" }.Concat(Enumerable.Range(1, M.Quiver).Select(i => GunBuild.Spare + i)).All(own.Pieces.ContainsKey) && g.Parts(GunSlot.Magazine).All(p => { var k = new GunBuild(g); k.Fit(GunSlot.Magazine, p.Id); return own.Pieces.ContainsKey(k.Flight); }), "what moves and what flies is in it");
        Func<string, int, float> low = (n, k) => { var p = own.Pieces[n].Pos; return Enumerable.Range(0, p.Length / 3).Min(i => p[i * 3 + k]); }, high = (n, k) => { var p = own.Pieces[n].Pos; return Enumerable.Range(0, p.Length / 3).Max(i => p[i * 3 + k]); };
        check(Math.Abs(high("bolt_xbroad", 2)) < 0.001f && Math.Abs(high("bolt_xlight", 2)) < 0.02f && Math.Abs(low("mag_xbroad", 2) - M.Cocked) < 0.001f && Math.Abs(high("mag_xbroad", 2) - plain.Reach) < 0.001f, "a flying bolt has its point at zero, a loaded one its nock in the string and its point where shots leave");
        check(Math.Abs(low("cord", 2)) < 0.001f && Math.Abs(high("cord", 2) - 1f) < 0.001f && Math.Abs(high("cable", 2) - 1f) < 0.001f, "the strings are one metre long, to be stretched");
        check(Math.Abs(low(GunBuild.Limbs, 0) + high(GunBuild.Limbs, 0)) < 0.002f && high("limb_r", 0) > 0.15f && low("limb_l", 0) < -0.15f, "two limbs, left and right");

        // Which parts it takes.
        check(new[] { "xbowscope", "holo", "reddot", "micro" }.All(x => plain.Copy().Fit(GunSlot.Sight, x)) && !new[] { "irons", "carry", "combat", "mk5", "m24irons", "holomag", "scope" }.Any(x => plain.Copy().Fit(GunSlot.Sight, x)) && !GunSpec.M4.Parts(GunSlot.Sight).Any(p => p.Id == "xbowscope"), "sights");
        check(g.Parts(GunSlot.Under).Select(p => p.Id).SequenceEqual(new[] { "none", "vgrip", "agrip" }) && g.Parts(GunSlot.Side).Select(p => p.Id).SequenceEqual(new[] { "none", "light" }) && g.Slots().SequenceEqual(new[] { GunSlot.Sight, GunSlot.Under, GunSlot.Side, GunSlot.Magazine, GunSlot.Stock, GunSlot.Paint }) && g.SlotName(GunSlot.Magazine) == "Bolts" && g.Tag == "MARKSMAN" && g.OwnPlace, "grips and the light, no laser in the string's way");
        check(plain.Pieces(false).Count(p => p.Name.StartsWith(GunBuild.Spare)) == 3 && !GunSpec.All.Where(x => x != g).Any(x => x.Bow > 0f || new GunBuild(x).Pieces(false).Any(p => p.Name == GunBuild.Limbs)), "only the crossbow has limbs");
        check(g.Ready.All(kv => GunBuild.Parse(kv.Value).ToString() == kv.Value && GunBuild.GunOf(kv.Value) == g) && Math.Abs(plain.Line - 0.067f) < 1e-5f && Math.Abs(g.SeatZ - 0.0753f - g.BoreAtAim) < 2e-4f, "its builds, and the eye's height");

        // One hit kills: 100 health.
        var light = GunBuild.Parse("xbow:xbowscope,xbowmuzzle,xbow,none,none,xlight,light,black,own");
        check(plain.Direct * g.Shots.At(500f) >= 100f && plain.Direct * 0.5f * g.Shots.At(60f) >= 100f && light.Direct * g.Shots.At(100f) >= 100f && light.Direct * g.Shots.At(105f) < 100f && plain.Stats().Quiet && g.Silent && g.Shots.Rounds == 1, "one hit, as far as its text says");
        check(light.Stats().Speed > 1f && light.Stats().Spare > 0 && light.Stats().Reload < 1f && GunSpec.M4.Shots.Damage == new GunBuild().Direct, "light bolts fly faster and there are more of them");
        // The fall: nothing at 30 m, and the scope's lines one below the other, inside its thin line.
        Func<float, float> drop = m => ScopeModel.PgoDrop(g.Shots.Speed, g.Bow, m); float mil = ScopeModel.Mil(60f / 3f);
        check(g.Zero == 30f && GunSpec.RPG7.Zero == 200f && GunSpec.M4.Zero == 0f && Math.Abs(drop(30f)) < 1e-4f && drop(50f) > 5f && drop(50f) < 9f && drop(70f) > drop(50f) && drop(90f) < 24f && drop(50f) * mil > 0.03f && drop(90f) * mil < 0.55f, "the sights: " + drop(50f) + ", " + drop(70f) + ", " + drop(90f) + " mils, " + drop(90f) * mil);

        // The strings: cocked they meet the still piece; a bent limb brings its wheel back and in.
        V3 a, b, c, d; M.String(1, 1f, M.Cocked, false, out a, out b); M.String(1, 0f, M.AtRest, false, out c, out d); check(a.Z < c.Z && a.X < c.X && Is(b, 0.0036f, 0f, -0.072f) && Is(d, 0.0036f, 0f, 0.168f), "the limb comes back with the string");
        V3 e, f; M.String(-1, 1f, M.Cocked, false, out e, out f); check(Math.Abs(e.X + a.X) < 1e-6f && e.Z == a.Z && f.X == -b.X, "both sides alike");
        check(Math.Abs(high("string", 0) - a.X) < 0.004f && Math.Abs(low("string", 2) - M.Cocked) < 0.004f, "the moving string starts where the still one is");
        float bent, mid; M.Shot(0f, out bent, out mid); check(bent == 1f && mid == M.Cocked, "the shot starts cocked"); M.Shot(M.Snap, out bent, out mid); check(bent == 0f && Math.Abs(mid - M.AtRest) < 1e-5f, "and is over at once"); M.Shot(100f, out bent, out mid); check(bent == 0f && mid == M.AtRest, "then still");
        for (int i = 0; i < 100; i++) { M.Shot(i * 0.005f, out bent, out mid); if (mid < M.Cocked - 1e-4f || mid > M.AtRest + 0.013f) check(false, "the string stays in front of the lock: " + mid); }

        // Cocking and loading.
        check(L.Drawn(0f) == 0f && Math.Abs(L.Drawn(0.75f) - 0.24f) < 1e-4f && Math.Abs(L.Drawn(1.3f)) < 1e-4f && L.String(0f) == M.AtRest && L.String(1.3f) == M.Cocked && L.Bent(0.5f) == 0f && L.Bent(1.3f) == 1f, "the slide goes to the string and brings it back");
        check(!L.Seen(1.6f) && L.Seen(1.8f) && !L.Ready(2.4f) && L.Ready(2.6f) && Is(L.Bolt(2.6f), 0f, 0f, 0f) && L.Bolt(1.72f).Y < -0.3f && L.Bolt(2.2f).Z > 0.1f, "the bolt comes up, lies down ahead of the lock and goes back");
        check(L.Up(0f) == 0f && L.Right(0f) == 0f && L.Left(0f) == 0f && L.Up(L.Seconds) == 0f && L.Right(L.Seconds) == 0f && L.Left(L.Seconds) == 0f && L.Seconds == g.Shots.Reload, "it starts and ends as the gun is held");
        for (int i = 0; i <= 320; i++)
        {
            float t = i * 0.01f; if (t > 0.38f && t < 1.25f && L.Right(t) < 0.999f) check(false, "the slide moves only in the hand: " + t); if (L.Left(t) > 0f && L.Right(t) > 0.5f) check(false, "never both hands off: " + t);
            if (L.Seen(t) && t < 2.5f && L.Left(t) < 0.999f) check(false, "the bolt moves only in the hand: " + t); if (L.Bent(t) < 1f && L.Seen(t)) check(false, "no bolt before it is cocked: " + t); if (L.String(t) < L.Slide(t) - 0.001f) check(false, "the slide pulls the string, it doesn't pass it: " + t);
        }

        // What becomes of a bolt, and who notices it.
        check(M.Ends(true, true) == M.End.InBody && M.Ends(false, true) == M.End.Breaks && M.Ends(false, false) == M.End.Stays, "it stays in men and walls, and breaks on steel");
        check(M.TakesBack(1f, false, false, 3, 12) && !M.TakesBack(3f, false, false, 3, 12) && !M.TakesBack(1f, true, false, 3, 12) && !M.TakesBack(1f, false, true, 3, 12) && !M.TakesBack(1f, false, false, 12, 12), "you take it back from near, on foot, as long as the quiver has room");
        check(M.Notices(0.5f) && !M.Notices(3f), "a bolt that passes three metres away warns nobody");

        // The sounds: as long as what they go with, not too loud, silent at the end.
        foreach (var s in new[] { M.Twang(), M.Cocking() }) check(s.All(x => x >= -1f && x <= 1f) && s.Max() > 0.2f && Math.Abs(s[s.Length - 1]) < 0.01f, "sound " + s.Length + ", loudest " + s.Max());
        check(Math.Abs(M.Cocking().Length / (float)M.Rate - L.Seconds) < 0.01f && M.Twang().Length < M.Rate / 2 && CaseModel.For(g.Id) == null, "sounds as long as the reload and a short shot, and no empty case");
        Console.WriteLine("BowTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
