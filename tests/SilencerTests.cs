using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.SilencerModel;

static class SilencerTests
{
    static int run, failed;
    static void Eq(object want, object got, string name)
    {
        run++;
        if (Equals(want, got)) return;
        failed++;
        Console.WriteLine("FAIL Silencer " + name + ": want " + want + ", got " + got);
    }
    static bool Near(float a, float b) { return Math.Abs(a - b) < 0.0015f; }
    static GunFacts Gun(string name) { return new GunFacts { Name = name, Bullet = true, HandGun = true }; }

    // A round barrel along z, from z0 to z1.
    static void Tube(List<V3> l, float x, float y, float r, float z0, float z1)
    {
        for (int i = 0; i < 8; i++)
        {
            double a = Math.PI * i / 4;
            foreach (float z in new[] { z0, z1 }) l.Add(new V3(x + r * (float)Math.Cos(a), y + r * (float)Math.Sin(a), z));
        }
    }

    public static int Run()
    {
        // Which guns.
        Eq(SilencerFit.Yes, M.Fit(Gun("RK-44")), "a rifle takes one");
        var g = Gun("PATRIOT TAC"); g.Loud = false; Eq(SilencerFit.Quiet, M.Fit(g), "the game's silenced guns are silent already");
        g = Gun("EAGLE"); g.Pellets = 8; Eq(SilencerFit.No, M.Fit(g), "shotgun"); g.Made = true; Eq(SilencerFit.Yes, M.Fit(g), "our own shotgun has one made for it");
        g = Gun("Hydra"); g.Bullet = false; Eq(SilencerFit.No, M.Fit(g), "launcher");
        g = Gun("Smoke"); g.Bullet = false; g.Loud = false; Eq(SilencerFit.No, M.Fit(g), "a grenade is not a silenced gun");
        g = Gun("Mounted"); g.HandGun = false; Eq(SilencerFit.No, M.Fit(g), "mounted gun");
        g = Gun("Double"); g.Muzzles = 2; Eq(SilencerFit.No, M.Fit(g), "two barrels");
        g = Gun("AT rifle"); g.AntiTank = true; Eq(SilencerFit.No, M.Fit(g), "anti-tank");
        Eq(SilencerFit.No, M.Fit(Gun("Colt .357 Magnum")), "revolver");
        Eq(SilencerFit.No, M.Fit(null), "nothing in hand");
        Eq(true, M.DrawnWithOne("M4A1 Suppressed"), "no second silencer on top");
        Eq(false, M.DrawnWithOne("M4A1"), "plain gun");

        // The price.
        Eq(1f, M.DamageAt(0f), "full damage close by"); Eq(1f, M.DamageAt(40f), "up to 40 m");
        Eq(true, Near(0.9f, M.DamageAt(60f)), "half the loss at 60 m"); Eq(0.8f, M.DamageAt(500f), "a fifth less far away");

        // The switch.
        Eq("Squad: silencers on", M.Told(true, false, 0), "on"); Eq("Squad: silencers off", M.Told(false, false, 3), "off");
        Eq("Squad: silencers on. One soldier's gun doesn't take one", M.Told(true, false, 1), "one without"); Eq("Squad: silencers on. 2 soldiers' guns don't take one", M.Told(true, false, 2), "two without");
        Eq("Silencer on", M.Told(true, true, 0), "nobody with you");

        // Barrel ends: stock (at the muzzle point), Workshop (muzzle point floats far ahead), a laser sight below, off-axis third-person model.
        var p = new List<V3>(); Tube(p, 0, 0, 0.01f, -0.4f, 0.03f);
        var tip = M.FindTip(p); Eq(true, Near(0.03f, tip.At.Z) && Near(0.01f, tip.Radius) && Near(0f, tip.At.X), "stock barrel");
        p.Clear(); Tube(p, 0.004f, -0.006f, 0.011f, -1.3f, -0.88f); Tube(p, 0f, -0.12f, 0.02f, -1f, -0.6f);
        tip = M.FindTip(p); Eq(true, Near(-0.88f, tip.At.Z) && Near(0.004f, tip.At.X) && Near(-0.006f, tip.At.Y), "Workshop barrel 88 cm behind its muzzle point, not the laser below");
        p.Clear(); Tube(p, 0.12f, 0.05f, 0.01f, -0.5f, -0.1f);
        tip = M.FindTip(p); Eq(true, Near(-0.1f, tip.At.Z) && Near(0.12f, tip.At.X) && Near(0.05f, tip.At.Y), "barrel beside the line");
        p = new List<V3> { new V3(-0.013f, -0.03f, 0f), new V3(0.013f, -0.03f, 0f), new V3(-0.013f, 0.01f, 0f), new V3(0.013f, 0.01f, 0f) };
        tip = M.FindTip(p); Eq(true, Near(0f, tip.At.Y) && Near(0f, tip.At.Z), "a pistol's square slide: on the bullet's line");
        Eq(-1, M.FindTip(new List<V3>()).From, "no mesh"); Eq(-1, M.FindTip(new List<V3> { new V3(0, 0, 2f) }).From, "something far ahead isn't the barrel");
        V3 t3;
        Eq(true, M.BoxTip(new V3(-0.03f, -0.1f, -0.5f), new V3(0.03f, 0.05f, -0.02f), out t3) && Near(-0.02f, t3.Z), "box of an unreadable mesh");
        Eq(false, M.BoxTip(new V3(-0.03f, -0.2f, -0.5f), new V3(0.03f, -0.05f, -0.02f), out t3), "a magazine's box is no barrel");

        // The mesh: closed, right side out, over the barrel's end, in line with it.
        foreach (bool pistol in new[] { true, false })
        {
            var v = new List<V3>(); var t = new List<int>();
            M.Build(new BarrelTip { At = new V3(0.01f, 0.02f, -0.5f), Radius = 0.01f }, pistol, v, t);
            float len = pistol ? M.ShortLength : M.LongLength;
            Eq(true, Near(-0.515f, v.Min(q => q.Z)) && Near(-0.515f + len, v.Max(q => q.Z)), "length");
            Eq(true, Near(0.01f, (v.Min(q => q.X) + v.Max(q => q.X)) / 2f), "in line");
            double vol = 0; var c = new V3(0.01f, 0.02f, -0.5f);
            for (int i = 0; i < t.Count; i += 3) vol += V3.Dot(v[t[i]] - c, V3.Cross(v[t[i + 1]] - c, v[t[i + 2]] - c)) / 6.0;
            double r = M.RadiusFor(0.01f), full = Math.PI * r * r * len;
            Eq(true, vol > full * 0.8 && vol < full, "right side out");
        }
        Eq(true, M.RadiusFor(0.05f) < 0.025f && M.RadiusFor(0f) > 0.015f, "never a drainpipe, never a needle");

        // What the player reads.
        Eq("Silenced  ·  Auto", HudModel.ModeText(new HudFacts { MagSize = 30, Auto = true, Silenced = true }), "HUD");
        Eq("Auto", HudModel.ModeText(new HudFacts { MagSize = 30, Auto = true }), "HUD without");
        Eq("Loud, takes a silencer", EquipmentQuery.Facts(new EquipItem { Name = "x", Sound = M.EquipmentLine(SilencerFit.Yes, true) }).Single(f => f.Key == "Sound").Value, "equipment list");
        Eq(null, M.EquipmentLine(SilencerFit.No, false), "nothing for a bandage");

        Console.WriteLine("Silencer: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
