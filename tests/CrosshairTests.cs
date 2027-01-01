// The on-foot crosshair (CrosshairModel.cs): shape per weapon, opening, fading, strokes that match on both sides.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using K = RavenfieldController.CrosshairKind;
using M = RavenfieldController.CrosshairModel;

static class CrosshairTests
{
    static int run, failed;
    static void Eq(object want, object got, string what) { run++; if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL CrosshairTests " + what + ": want [" + want + "] got [" + got + "]"); } }
    static void True(bool b, string what) { Eq(true, b, what); }
    static void Near(float want, float got, float by, string what) { True(Math.Abs(want - got) <= by, what + ": want " + want + " got " + got); }

    public static int Run()
    {
        Eq(K.Rifle, M.KindOf(true, GunFlash.Rifle, true, false, 0f, false), "assault rifle"); Eq(K.Rifle, M.KindOf(true, GunFlash.Rifle, false, true, 0f, false), "semi-auto rifle"); Eq(K.Small, M.KindOf(true, GunFlash.Rifle, true, true, 0f, false), "SMG");
        Eq(K.Small, M.KindOf(true, GunFlash.Pistol, false, false, 0f, false), "pistol"); Eq(K.MachineGun, M.KindOf(true, GunFlash.MachineGun, true, false, 0f, false), "machine gun"); Eq(K.Shotgun, M.KindOf(true, GunFlash.Shotgun, false, true, 0f, false), "shotgun");
        Eq(K.Launcher, M.KindOf(true, GunFlash.Rocket, false, false, 0f, false), "rocket"); Eq(K.Launcher, M.KindOf(true, GunFlash.Launcher, false, false, 0f, false), "grenade launcher"); Eq(K.Dot, M.KindOf(true, GunFlash.Sniper, false, false, 0f, true), "sniper");
        Eq(K.Dot, M.KindOf(false, GunFlash.Pistol, false, false, 0f, false), "knife");

        Eq(K.Rifle, M.KindOf(true, GunFlash.Sniper, false, false, 0f, false), "Garand: no scope"); Eq(K.Launcher, M.KindOf(true, GunFlash.Sniper, false, false, 4f, true), "Carl Gustav: a warhead");

        // The M4: about one pixel for the first shot, 19 at its widest from the hip; zoomed in the same spread is wider.
        Near(0.9f, M.SpreadPixels(0.001f, 60f), 0.1f, "M4 first shot"); Near(18.7f, M.SpreadPixels(0.02f, 60f), 0.1f, "M4 trigger held"); True(M.SpreadPixels(0.02f, 30f) > 37f, "zoomed");
        Near(0f, M.OpenFor(0f, 0f, 0f, true), 0f, "standing"); Near(M.WalkOpen, M.OpenFor(0f, 0f, 5f, true), 0.01f, "walking"); Near(M.AirOpen, M.OpenFor(0f, 0f, 0f, false), 0.01f, "jumping"); Eq(M.MostOpen, M.OpenFor(500f, 500f, 5f, true), "never wider");

        // Opens faster than it closes, and the same at 30 and 120 frames.
        True(M.Open(0f, 10f, 0.03f) > 10f - M.Open(10f, 0f, 0.03f), "opens fast"); float a = 0f, b = 0f; for (int i = 0; i < 3; i++) a = M.Open(a, 10f, 1f / 30f); for (int i = 0; i < 12; i++) b = M.Open(b, 10f, 1f / 120f); Near(a, b, 0.001f, "frame rate");
        Eq(0f, M.Show(0.5f, false, 1f), "gone"); Eq(1f, M.Show(0.5f, true, 1f), "back");
        float x = 300f, y = 400f; M.Keep(ref x, ref y); Near(M.MostOff, (float)Math.Sqrt(x * x + y * y), 0.01f, "stays near the middle"); x = 3f; y = 4f; M.Keep(ref x, ref y); Eq(3f, x, "left alone near the middle");

        // Nick 31 Dec: a shot while the gun still comes up must not become its rest.
        True(!M.Calm(0.1f, 5f), "firing"); True(!M.Calm(9f, 0.3f), "just stopped sprinting"); True(!M.Calm(0.1f, 0.3f), "both"); True(M.Calm(9f, 1f), "calm");
        True(M.Still(0f, 0f, 0.016f), "lies still"); True(!M.Still(0f, 30f / 935f * 0.016f, 0.016f), "turns 30 px a second, as at the end of drawing the M4"); True(!M.Still(0.002f, 0f, 0.016f), "carried");
        True(M.Widest(M.MostOff, 1f) > 50f, "the M4 can open fully looking steeply down"); True(M.Widest(0f, 2f) * 2f + 64f <= M.Room, "twice the size stays inside too");
        var l = new List<CrosshairBox>();
        foreach (K k in Enum.GetValues(typeof(K))) foreach (float s in new[] { 0.667f, 1f, 1.333f, 2f }) foreach (float off in new[] { 0f, 59f, 90f }) foreach (float open in new[] { 0f, 7.3f, M.Widest(off, 1f) })
        {
            M.Boxes(k, open, s, l); string n = k + " x" + s + " open " + open; int t = M.Thick(M.Line, s);
            Eq(k == K.Launcher ? 8 : k == K.Dot || k == K.Shotgun ? 0 : 4, l.Count, n + ": strokes");
            foreach (var q in l) True(l.Any(o => Math.Abs(o.X + o.W + q.X) < 0.01f && Math.Abs(o.Y - q.Y) < 0.01f && o.W == q.W && o.H == q.H), n + ": left = right");
            True(l.All(q => { float half = (t & 1) * 0.5f; return Math.Abs(q.X + half - Math.Round(q.X + half)) < 0.01 && Math.Abs(q.Y + half - Math.Round(q.Y + half)) < 0.01; }), n + ": whole pixels");
            for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) True(l[i].X + l[i].W <= l[j].X + 0.01f || l[j].X + l[j].W <= l[i].X + 0.01f || l[i].Y + l[i].H <= l[j].Y + 0.01f || l[j].Y + l[j].H <= l[i].Y + 0.01f, n + ": no overlap (would show through)");
            float far = l.Count == 0 ? M.RingRadius(open, s) + t : l.Max(q => Math.Max(Math.Max(-q.X, q.X + q.W), Math.Max(-q.Y, q.Y + q.H)));
            True(off + far / s <= M.Room + 2f, n + ": inside the spotting indicators, " + far / s);
        }
        Console.WriteLine("CrosshairTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
