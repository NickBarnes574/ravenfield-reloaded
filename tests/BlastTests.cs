// Blast reach of rockets, missiles, shells and bombs (BlastModel.cs). Run: ./tests/run.sh
using System;
using RavenfieldController;
using M = RavenfieldController.BlastModel;

static class BlastTests
{
    static int run, failed;
    static void Ok(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL blast " + what); } }

    // The same way Blasts.cs asks: projectile class, weapon name, the game's damage and range, speed, automatic, cooldown.
    static BlastReach R(string type, string weapon, float damage, float range, float speed, bool auto = false, float cooldown = 2f)
    {
        return M.For(FxRecipes.WeaponKind(type, weapon, range), ShotPathModel.KindOf(type, weapon, range, speed) != SwayKind.None, damage, range, auto, cooldown);
    }

    public static int Run()
    {
        // The game's own numbers, read on Nick's laptop (FS-01 probe, 14 Dec 2026)
        var pods = R("Rocket", "Rocket Pods", 110, 8, 300, true, .1f); var law = R("Rocket", "DAGGER", 300, 7, 190); var heli = R("TargetSeekingMissile", "Missile", 150, 5, 230);
        var tow = R("WireGuidedMissile", "TOW", 300, 7, 250); var tank = R("ExplodingProjectile", "Tower", 300, 6, 400); var bomb = R("ExplodingProjectile", "Bomb Weapon", 1000, 17, 4, true, .1f);
        foreach (var r in new[] { pods, law, heli, tow, tank, bomb }) Ok(r.Any && M.Damage(r, 2f) >= 100f && M.Damage(r, 3.9f) >= 100f, "one round kills at 2 and 3.9 m");
        Ok(M.Damage(pods, 6.5f) >= 50f && M.Damage(pods, 6.5f) < 100f, "two rockets kill at 6.5 m");
        Ok(pods.Kill < tank.Kill && tank.Kill < heli.Kill && heli.Kill == tow.Kill && heli.Kill < bomb.Kill, "rocket < shell < missile < bomb");
        Ok(R("Rocket", "120mm Cannon", 300, 7, 300).Kill == tank.Kill, "a tank shell made as a rocket is a shell");

        // Left as they are
        Ok(!R("ExplodingProjectile", "Autocannon", 150, 4, 450, true, .2f).Any && !R("ExplodingProjectile", "AA-AA", 70, 10, 1100, true, .1f).Any, "autocannon and flak");
        Ok(!R("ExplodingProjectile", "SLAM-R", 200, 3.5f, 400).Any && !R("RemoteDetonatedProjectile", "C4", 2000, 20, 6).Any, "anti-materiel rifle and C4");
        Ok(!R("Rocket", "Smoke rocket", 0, 0, 100).Any && !R("Rocket", "Flare rocket", 1, 10, 100).Any, "harmless rounds");

        Ok(M.Light(true, true, false) && M.Light(false, true, true) && !M.Light(false, true, false) && !M.Light(false, false, true), "quad and jeep are light; closed armor and tanks are not");

        // The shape
        Ok(M.Damage(pods, 4f) == 100f && M.Damage(pods, 9f) == 0f && M.Damage(pods, 50f) == 0f && M.Damage(pods, 0f) == M.Most, "kill edge, end, center");
        float last = 1e9f; for (float d = 0; d < 25; d += .25f) { float x = M.Damage(bomb, d); Ok(x <= last && x >= 0f, "never rises with distance"); last = x; }
        Ok(M.Share(pods, 0f) == 1f && M.Share(pods, 4f) == 1f && M.Share(pods, 9f) == 0f && M.Damage(new BlastReach(), 0f) == 0f, "share");
        Console.WriteLine("Blast: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
