using System;
using System.IO;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.JavelinModel;

static class JavelinTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL JavelinTests " + what); } }

    public static int Run(string src)
    {
        // Against the game's own vehicles: tank 4000, attack helicopter 2100, APC 1900.
        check(M.DamageTop >= 4000f && M.DamageDirect < 4000f && M.DamageDirect >= 1900f && M.DamageDirect * 2f >= 4000f, "damage: a tank takes one from above or two straight on, an APC one");
        check(M.GoesOver(true, 150f) && M.GoesOver(true, 900f) && !M.GoesOver(true, 149f) && !M.GoesOver(false, 900f), "way: over the top from 150 m on");

        // The views: starts at WIDE, DAY below it, NARROW above.
        var z = new ScopeZoom(M.Zoom, true); z.Step(1); for (int i = 0; i < 200; i++) z.Tick(0.016f);
        check(M.View(z.To, false) == SightWord.Wide && M.Heat(z.To), "views: wide at the start"); check(M.View(z.To, true) == SightWord.Seek, "views: the missile looks at a target");
        check(z.Step(1) && M.View(z.To, false) == SightWord.Narrow && M.Heat(z.To) && !z.Step(1), "views: narrow is the end");
        check(z.Step(-1) && M.View(z.To, false) == SightWord.Wide && z.Step(-1) && M.View(z.To, false) == SightWord.Day && M.View(z.To, true) == SightWord.Day && !M.Heat(z.To) && !z.Step(-1), "views: day is the other end");

        foreach (float x in M.Zoom)
        {
            float fov = GunKitModel.Fov(x); check(M.Cone(fov, false) < M.Cone(fov, true), "lock: once found it is kept a little further out, " + x);
            check(M.Cone(fov, true) < fov * 0.5f * M.HalfHigh / 1f * 1.3f && M.Cone(fov, true) <= 10f, "lock: what it holds is in the window, " + x);
        }
        check(M.State(true, true, false) == "LOCKED" && M.State(true, false, true) == "LOCKING" && M.State(false, false, true) == "NO LOCK" && M.State(false, false, false) == "", "words: the lock");
        check(M.Distance(-1f, true, false) == "--- m" && M.Distance(412.4f, true, true) == "412 m" && M.Distance(80f, true, true).Contains("TOO CLOSE") && M.Distance(80f, false, true) == "80 m" && M.Distance(80f, true, false) == "80 m", "words: the distance");
        check(M.Warmth(false, false) > M.Warmth(true, false) && M.Warmth(true, true) > M.Warmth(false, false) && M.Body > M.Warmth(false, false), "heat: a parked one is dark, a running one brighter, soldiers and fire brightest");
        check(M.Warmth(true, false) > M.World, "heat: a parked tank is brighter than white sand in the sun");

        // Held: no jump on the way to the eye.
        check(M.Hang(0f).SequenceEqual(M.Low) && Near(M.Hang(1f), M.Eye) && Near(M.Hang(5f), M.Eye), "held: low and at the eye");
        for (int i = 0; i < 100; i++) { var a = M.Hang(i / 100f); var b = M.Hang((i + 1) / 100f); for (int c = 0; c < 3; c++) if (Math.Abs(a[c] - b[c]) > 0.007f) check(false, "held: a jump at " + i); }
        check(Math.Abs(M.HandTurn.Sum(v => v * v) - 1f) < 0.001f, "held: the hand's turn is one");

        // Its screen: everything inside the window, and no word on another.
        var words = (SightWord[])Enum.GetValues(typeof(SightWord)); var text = new[] { "WIDE", "NARROW", "SEEK", "DAY", "MISSILE", "READY", "TOP", "DIRECT", "LOCKING", "1234 m, TOO CLOSE FOR TOP" }; var boxes = new float[words.Length][];
        for (int i = 0; i < words.Length; i++)
        {
            var t = M.Place(words[i]); float wide = text[i].Length * t.Size * 0.62f, x0 = t.Side < 0 ? t.X : t.Side > 0 ? t.X - wide : t.X - wide / 2f; boxes[i] = new[] { x0, t.Y - t.Size * 0.4f, x0 + wide, t.Y + t.Size * 0.4f };
            check(x0 > -M.HalfWide + 0.03f && x0 + wide < M.HalfWide - 0.03f && boxes[i][1] > -M.HalfHigh && boxes[i][3] < M.HalfHigh, "screen: " + text[i] + " in the window");
            for (int k = 0; k < i; k++) { var a = boxes[i]; var b = boxes[k]; check(a[2] <= b[0] || b[2] <= a[0] || a[3] <= b[1] || b[3] <= a[1], "screen: " + text[i] + " on " + text[k]); }
        }
        foreach (var p in new[] { M.Marks(0.003f), M.Shadow(), M.Housing() }) check(p.Triangles.Count > 0 && p.Triangles.All(t => t < p.Points.Count) && p.Points.All(v => v.A >= 0f && v.A <= 1f), "screen: a sane picture");
        check(M.Marks(0.003f).Points.All(v => Math.Abs(v.X) < M.HalfWide && Math.Abs(v.Y) < M.HalfHigh && (Math.Abs(v.X) > 0.2f || Math.Abs(v.Y) > 0.2f)), "screen: the cross is open in the middle");
        // The housing leaves the window free and covers a screen of 32:9.
        check(M.Housing().Points.All(v => Math.Abs(v.X) > M.HalfWide - M.Corner || Math.Abs(v.Y) > M.HalfHigh - M.Corner), "screen: the window is free"); check(M.Housing().Points.Max(v => v.X) > 1f / ScopeModel.LensHeight * 32f / 9f, "screen: the housing reaches the edge");

        check(new[] { SightWord.Wide, SightWord.Narrow, SightWord.Seek, SightWord.Day }.All(w => boxes[(int)w][1] > M.BoxTop) && boxes.Where((b, i) => i > 3).All(b => b[3] < M.BoxBottom), "box: no word in its reach");
        var dark = new ScopePicture { Soft = 0.003f }; M.Plates(dark, 0.3f, 0.9f); check(dark.Points.All(v => Math.Abs(v.X) < M.HalfWide && Math.Abs(v.Y) < M.HalfHigh) && Enumerable.Range(0, 8).All(i => dark.Points.Min(v => v.X) < boxes[i][0]), "screen: dark behind the words");

        // The lock box.
        foreach (var x in new[] { -3f, -1.3f, 0f, 0.7f, 1.4f }) foreach (var h in new[] { 0.001f, 0.2f, 5f }) for (int i = 0; i <= 10; i++)
        {
            var b = M.Around(x, x / 2f, h, h / 2f, i / 10f); check(b[0] < b[2] && b[1] < b[3] && b[0] >= -M.HalfWide && b[2] <= M.HalfWide && b[1] >= M.BoxBottom && b[3] <= M.BoxTop, "box: in the window and between the words, " + x + " " + h + " " + i);
            var p = new ScopePicture { Soft = 0.003f }; M.Box(p, b, i == 10); check(p.Triangles.Count > 0 && p.Triangles.All(t => t < p.Points.Count), "box: drawn");
        }
        var far = M.Around(0f, 0f, 0.2f, 0.1f, 0f); var near = M.Around(0f, 0f, 0.2f, 0.1f, 1f); check(far[2] > near[2] && near[2] > 0.2f && near[2] < 0.26f, "box: closes in and ends right around the target");

        // The model, in metres, its front at z = 0: about as large as the real thing, every face turned outwards, colors of its own that fit one strip.
        var g = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "..", "..", "assets", "weapons", "javelin.bin"))); int wrong = 0, all = 0; check(g.Rgb.Count <= 25, "model: colors, " + g.Rgb.Count);
        foreach (var name in new[] { "launcher", "nose", "missile" })
        {
            var m = g.Pieces[name]; all += m.Tris.Length / 3; check(m.Color.All(c => c < g.Rgb.Count * 2), "model: colors of " + name);
            for (int i = 0; i < m.Tris.Length; i += 3)
            {
                Func<int, int, float> at = (k, c) => m.Pos[m.Tris[i + k] * 3 + c]; var e = new float[3]; var f = new float[3]; for (int c = 0; c < 3; c++) { e[c] = at(1, c) - at(0, c); f[c] = at(2, c) - at(0, c); }
                float dot = 0f; for (int c = 0; c < 3; c++) dot += (e[(c + 1) % 3] * f[(c + 2) % 3] - e[(c + 2) % 3] * f[(c + 1) % 3]) * m.Normal[m.Tris[i] * 3 + c]; if (dot < 0f) wrong++;
            }
        }
        var l = g.Pieces["launcher"]; float length = Enumerable.Range(0, l.Count).Max(i => l.Pos[i * 3 + 2]) - Enumerable.Range(0, l.Count).Min(i => l.Pos[i * 3 + 2]);
        check(wrong == 0, "model: " + wrong + " faces turned inside out"); check(length > 1f && length < 1.35f && all < 9000, "model: " + length + " m, " + all + " triangles");
        foreach (var grip in new[] { M.RightHand, M.LeftHand }) check(Enumerable.Range(0, l.Count).Any(i => Math.Abs(l.Pos[i * 3] - grip[0]) < 0.12f && Math.Abs(l.Pos[i * 3 + 1] - grip[1]) < 0.12f && Math.Abs(l.Pos[i * 3 + 2] - grip[2]) < 0.12f), "model: something to hold at the hands");

        var dir = Environment.GetEnvironmentVariable("SCOPES_OUT");
        if (!string.IsNullOrEmpty(dir)) { Save(Path.Combine(dir, "jshadow.tri"), M.Shadow()); Save(Path.Combine(dir, "jhousing.tri"), M.Housing()); Save(Path.Combine(dir, "jmarks.tri"), M.Marks(0.0024f)); var p = new ScopePicture { Soft = 0.0024f }; M.Plates(p, 0.33f, 0.17f); M.Way(p, true, 0.17f); M.Box(p, M.Around(0.02f, 0.1f, 0.6f, 0.6f, 1f), false); Save(Path.Combine(dir, "jbox.tri"), p); }
        // The Stinger: a skin for the HYDRA. One piece with its own colors that fit the paint picture, its front end at zero, something to hold at both hands.
        var st = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + StingerModel.File + ".bin"))); var sp = st.Pieces[StingerModel.Piece]; var zs = Enumerable.Range(0, sp.Count).Select(i => sp.Pos[i * 3 + 2]).ToArray();
        check(st.Pieces.Count == 1 && st.Colors.Count * 2 * 9 <= 512 && Math.Abs(zs.Max()) < 0.01f && Math.Abs(zs.Min() + 1.52f) < 0.01f && sp.Tris.Length / 3 < 9000, "Stinger: one piece, 1.52 m long");
        foreach (var grip in new[] { StingerModel.RightHand, StingerModel.LeftHand }) check(Enumerable.Range(0, sp.Count).Any(i => Math.Abs(sp.Pos[i * 3] - grip[0]) < 0.06f && Math.Abs(sp.Pos[i * 3 + 1] - grip[1]) < 0.06f && Math.Abs(sp.Pos[i * 3 + 2] - grip[2]) < 0.08f), "Stinger: something to hold at the hands");
        foreach (var q in new[] { StingerModel.RightTurn, StingerModel.LeftTurn }) check(Math.Abs(q.Sum(x => x * x) - 1f) < 1e-3f, "Stinger: a turn of a hand");
        // The Igla: the same for the enemy's soldiers.
        var ig = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + IglaModel.File + ".bin"))); var ip = ig.Pieces[IglaModel.Piece]; zs = Enumerable.Range(0, ip.Count).Select(i => ip.Pos[i * 3 + 2]).ToArray();
        check(ig.Pieces.Count == 1 && ig.Colors.Count * 2 * 9 <= 512 && Math.Abs(zs.Max()) < 0.01f && Math.Abs(zs.Min() + 1.70f) < 0.01f && ip.Tris.Length / 3 < 9000, "Igla: one piece, 1.70 m long");
        check(Enumerable.Range(0, 31).Count(EnemyGunModel.AntiAir) == 4 && EnemyGunModel.AntiAir(2), "Igla: four of 31 launchers, the first one early");
        // When he uses it: every reason in its order, and only with all of them gone does he take it up or fire.
        var good = new IglaUse.Facts { Any = true, Noticed = true, Target = true, May = true, Sees = true, Up = true, Loaded = true, Locked = true, Meters = 144f, Since = 99f }; var no = new Func<Func<IglaUse.Facts, IglaUse.Facts>, string>(c => IglaUse.Why(c(good)));
        check(IglaUse.Why(good) == IglaUse.Free && no(x => { x.Any = false; x.Noticed = false; return x; }) == IglaUse.Gone && no(x => { x.Noticed = x.Target = false; return x; }) == IglaUse.Calm && no(x => { x.Target = x.Sees = false; return x; }) == IglaUse.Other
            && no(x => { x.Meters = 501f; return x; }) == IglaUse.Far && no(x => { x.Danger = true; return x; }) == IglaUse.Close && no(x => { x.May = false; return x; }) == IglaUse.Hold && no(x => { x.Sees = x.Up = false; return x; }) == IglaUse.Blind
            && no(x => { x.Up = x.Locked = false; return x; }) == IglaUse.Down && no(x => { x.Loaded = x.Locked = false; return x; }) == IglaUse.Loading && no(x => { x.Flares = true; x.Locked = false; return x; }) == IglaUse.Flares && no(x => { x.Locked = false; return x; }) == IglaUse.Locking
            && no(x => { x.Flying = true; return x; }) == IglaUse.Flying && no(x => { x.Since = 3f; return x; }) == IglaUse.Waiting && no(x => { x.Running = true; return x; }) == IglaUse.Running, "Igla: why he doesn't fire, in order");
        var rifle = good; rifle.Up = rifle.Loaded = rifle.Locked = false; var blind = rifle; blind.Sees = false; var out_ = rifle; out_.Meters = 501f; var calm = rifle; calm.Noticed = false;
        check(IglaUse.Takes(rifle) && !IglaUse.Takes(good) && !IglaUse.Takes(blind) && !IglaUse.Takes(out_) && !IglaUse.Takes(calm), "Igla: taken up for an aircraft in view within 500 m");
        check(IglaUse.Fires(true, 500f, 15f) && !IglaUse.Fires(true, 501f, 99f) && !IglaUse.Fires(true, 100f, 14f) && IglaUse.Fires(false, 550f, 15f), "Igla: one shot in fifteen seconds, aircraft up to 500 m");
        check(!IglaUse.Spent(-1, 7) && !IglaUse.Spent(7, 7) && IglaUse.Spent(7, 8) && IglaUse.Left(800f, 0f) == 800f && IglaUse.Left(800f, 800f) == 400f && IglaUse.Left(800f, 1200f) == 0f && 2f * IglaUse.Most < 2500f, "Igla: one hit a shot counts, and two never bring a Black Hawk down");
        check(IglaUse.Keeps(true, true, 500f) && !IglaUse.Keeps(false, true, 100f) && !IglaUse.Keeps(true, false, 100f) && !IglaUse.Keeps(true, true, 501f) && IglaUse.Sight > IglaUse.Reach, "Igla: an aircraft in reach isn't forgotten, unless he is calm or has no missile");

        Console.WriteLine("JavelinTests: " + run + " checks, " + failed + " failed"); return failed;
    }
    static bool Near(float[] a, float[] b) { return a.Zip(b, (x, y) => Math.Abs(x - y)).Max() < 0.0001f; }

    static void Save(string path, ScopePicture p)
    {
        using (var w = new BinaryWriter(File.Create(path))) { w.Write(p.Points.Count); w.Write(p.Triangles.Count); foreach (var v in p.Points) { w.Write(v.X); w.Write(v.Y); w.Write(v.R); w.Write(v.G); w.Write(v.B); w.Write(v.A); } foreach (int t in p.Triangles) w.Write(t); }
    }
}
