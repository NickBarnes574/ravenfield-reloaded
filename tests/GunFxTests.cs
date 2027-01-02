// Gun gas, flames and tracers (GunFxModel.cs).
using System;
using System.Linq;
using RavenfieldController;

static class GunFxTests
{
    static int run, failed;
    static void True(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL GunFxTests " + what); } }
    static GasSim Puff(GunFlash k, float share) { var q = new GasSim(400, 3); GunFxModel.Gas(q, k, new V3(0, 0, 0), new V3(0, 0, 1), new V3(0, 1, 0), share); return q; }

    public static int Run()
    {
        foreach (GunFlash k in Enum.GetValues(typeof(GunFlash)))
        {
            for (int v = 0; v < GunFxModel.Variants; v++)
            {
                var m = GunFxModel.Flash(k, v);
                True(m.Faces > 0 && m.V.Count == m.Faces * 3 && m.Tone.Count == m.Faces, k + " flame whole");
                True(m.V.All(p => p.Z > -.12f * m.Reach), k + " flame points ahead");
            }
            var q = Puff(k, 1f); int n = q.Count; True(n > 0 && n < 60, k + " some gas");
            var o = new float[5]; float solid = 0f, z = 0f;
            for (int i = 0; i < q.Count; i++) { GasSim.LookAt(ref q.P[i], o); solid = Math.Max(solid, o[4]); }
            True(solid <= .56f, k + " see-through");
            for (int i = 0; i < 10; i++) q.Step(.01f);
            for (int i = 0; i < q.Count; i++) { z += q.P[i].At.Z; GasSim.LookAt(ref q.P[i], o); if (q.P[i].Age > .08f) True(o[3] == 0f, k + " no longer glows"); }
            True(z > 0f, k + " gas goes ahead");
            for (int i = 0; i < 250; i++) q.Step(.01f);
            True(q.Count == 0, k + " gas gone after 2.6 s");
            True(Puff(k, .3f).Count < n && Puff(k, .3f).Count >= 2, k + " less from afar");
            float c = GunFxModel.Chance(k, .1f); True(c > 0f && c <= 1f, k + " chance");
        }
        True(GunFxModel.Chance(GunFlash.Silenced, .1f) < .1f && GunFxModel.Chance(GunFlash.Silenced, 5f) > .3f, "a silencer shows its first shot at most");
        True(GunFxModel.Chance(GunFlash.Rifle, .1f) < .5f, "most rifle shots show no flame");
        True(Enumerable.Range(0, 30).Count(i => GunFxModel.IsTracer(GunFlash.Rifle, i)) == 10 && !GunFxModel.IsTracer(GunFlash.Shotgun, 2), "every third round");
        Func<bool, bool, bool, float, float, float, int, bool, bool, int, GunFlash> K = GunFxModel.KindOf;
        True(K(true, false, false, 0, 300, 70, 1, true, false, 30) == GunFlash.Silenced, "silenced");
        True(K(false, false, false, 0, 300, 40, 1, true, false, 30) == GunFlash.Rifle, "rifle");
        True(K(false, false, false, 0, 300, 40, 1, true, false, 100) == GunFlash.MachineGun, "machine gun");
        True(K(false, false, false, 0, 300, 40, 1, false, true, 12) == GunFlash.Pistol, "pistol");
        True(K(false, false, false, 0, 600, 120, 1, false, false, 5) == GunFlash.Sniper, "sniper");
        True(K(false, false, false, 0, 200, 20, 8, false, false, 6) == GunFlash.Shotgun, "shotgun");
        True(K(false, false, false, 6, 70, 50, 1, false, false, 1) == GunFlash.Launcher, "grenade launcher");
        True(K(false, false, true, 6, 70, 50, 1, false, false, 1) == GunFlash.Rocket, "rocket");
        True(K(false, true, false, 8, 400, 500, 1, false, false, 1) == GunFlash.Cannon, "tank cannon");
        True(K(false, true, false, 2, 400, 90, 1, true, false, 200) == GunFlash.Heavy, "autocannon");
        True(GunFxModel.Wide(true, 0f) < .05f && GunFxModel.Wide(true, 60f) > .2f && GunFxModel.Wide(true, 900f) <= .56f && GunFxModel.Wide(false, 30f) > .04f, "tracer stays visible");
        True(GunFxModel.LineLife(GunFlash.Cannon, 400f) > GunFxModel.LineLife(GunFlash.Heavy, 970f) && GunFxModel.LineLife(GunFlash.Heavy, 970f) > 0f, "a tank's shell leaves the longest line");
        True(GunFxModel.LineLife(GunFlash.Heavy, 185f) > 0f && GunFxModel.LineLife(GunFlash.Launcher, 76f) == 0f && GunFxModel.LineLife(GunFlash.Rocket, 400f) == 0f, "a line for mounted launchers' grenades, none for carried ones and rockets");
        True(GunFxModel.LineThick(GunFlash.Cannon, 0f, 1f) <= .5f && GunFxModel.LineThick(GunFlash.Cannon, 1f, 1f) == 0f && GunFxModel.LineThick(GunFlash.Cannon, 2f, 1f) == 0f, "the line is see-through and fades away");
        True(GunFxModel.LineWide(1000f, 1.1f) < .6f && GunFxModel.LineWide(3f, 0f) <= .021f, "the line stays thin");
        True(GunFxModel.Long(true, 300f, 1f) == 1f && GunFxModel.Long(true, 300f, 50f) <= 5.41f, "tracer length");
        True(K(false, false, false, 2, 400, 60, 1, true, false, 100) == GunFlash.Heavy, "a machine gun with explosive rounds");
        foreach (GunFlash k in Enum.GetValues(typeof(GunFlash)))
        {
            float s, t, l; GunFxModel.InView(k, true, true, true, out s, out t, out l); True(s <= .35f && t <= .3f && l <= .4f, k + " leaves the scope clear");
            GunFxModel.InView(k, true, false, false, out s, out t, out l); True((k == GunFlash.Cannon || k == GunFlash.Heavy) == t < 1f, k + " from the hip");
        }
        float two = GunFxModel.Heat(GunFxModel.Heat(0f, 9f, GunFlash.Rifle), .3f, GunFlash.Rifle), burst = 0f; for (int i = 0; i < 25; i++) burst = GunFxModel.Heat(burst, .1f, GunFlash.Rifle);
        True(two < .2f && burst > .85f && GunFxModel.Cool(burst, 5f) < .1f, "a barrel gets hot in a long burst only");
        True(GunFxModel.Stretch(20f) > 3f && GunFxModel.Stretch(0f) == 1f, "fast gas is drawn out");
        Console.WriteLine("GunFxTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
