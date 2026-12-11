using System;
using System.Collections.Generic;
using RavenfieldController;

static class CameraTests
{
    static int run, failed;
    static void Near(float want, float got, string what)
    {
        run++;
        if (Math.Abs(want - got) > 0.001f) { failed++; Console.WriteLine("FAIL Camera " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var heli = CameraModel.Defaults(CamClass.Helicopter);
        var car = CameraModel.Defaults(CamClass.Ground);
        Near(0.6f, heli.AimDistance, "heli aim in (Nick's tuning)");
        Near(1.25f, heli.AimHeight, "heli aim up");
        Near(1f, car.AimDistance, "ground aim unchanged by default");
        Near(0f, car.AimHeight, "ground aim height 0");

        // Defaults reproduce the old behavior.
        Near(60f, CameraModel.ThirdFov(car, 60f), "game third-person fov");
        Near(60f * 0.45f, CameraModel.ThirdAimFov(car, CamClass.Ground, 60f, 1f), "ground zoom 0.45");
        Near(60f * 0.8f, CameraModel.ThirdAimFov(heli, CamClass.Helicopter, 60f, 1f), "heli zoom 0.8");
        Near(70f, CameraModel.FirstFov(car, 70f, 30f, 0f), "first person game normal");
        Near(30f, CameraModel.FirstFov(car, 70f, 30f, 1f), "first person game zoom");
        Near(1f, CameraModel.Distance(car, 1f), "distance default");
        Near(0f, CameraModel.Height(car, 1f), "height default");

        // Overrides.
        var p = new CamProfile { FirstFov = 90f, ThirdFov = 80f, AimFov = 40f, ThirdDistance = 1.5f, ThirdHeight = 1f, AimDistance = 0.5f, AimHeight = 2f };
        Near(80f, CameraModel.ThirdFov(p, 60f), "third fov override");
        Near(60f, CameraModel.ThirdAimFov(p, CamClass.Plane, 60f, 0.5f), "third aim halfway 80->40");
        Near(90f, CameraModel.FirstFov(p, 70f, 30f, 0f), "first fov override");
        Near(40f, CameraModel.FirstFov(p, 70f, 30f, 1f), "aim fov override first person");
        Near(1.5f, CameraModel.Distance(p, 0f), "third distance");
        Near(0.75f, CameraModel.Distance(p, 1f), "aim distance = share of third");
        Near(3f, CameraModel.Height(p, 1f), "aim height adds");
        Near(0f, CameraModel.OldFov(false, 95f), "old fov off");
        Near(95f, CameraModel.OldFov(true, 95f), "old fov on");
        Near(0.5f, CameraModel.SmoothStep(0.5f), "smoothstep mid");
        // Adaptive framing (CAM-2): baselines near the authors' own cameras from the 11 Dec report.
        float raptorR = 8.8f, mbtR = 4.8f, atvR = 1.6f, fighterR = 9.5f;
        float dh = CameraModel.BaselineDistance(VehCategory.Helicopter, raptorR, 60f);
        run++; if (dh < 17f || dh > 24f) { failed++; Console.WriteLine("FAIL Camera raptor baseline " + dh + " (native 20.6)"); }
        float dt = CameraModel.BaselineDistance(VehCategory.Armored, mbtR, 60f);
        run++; if (dt < 8.5f || dt > 12f) { failed++; Console.WriteLine("FAIL Camera MBT baseline " + dt + " (native 9.4)"); }
        float dp = CameraModel.BaselineDistance(VehCategory.Plane, fighterR, 60f);
        run++; if (dp < 13f || dp > 18f) { failed++; Console.WriteLine("FAIL Camera fighter baseline " + dp + " (native 15.1)"); }
        float da = CameraModel.BaselineDistance(VehCategory.Light, atvR, 60f);
        run++; if (da < 3.5f || da > 6f) { failed++; Console.WriteLine("FAIL Camera ATV baseline " + da + " (native 5.5)"); }
        // Size scales the distance; a wider FOV brings the camera closer; tiny bodies keep a gap.
        Near(2f, CameraModel.BaselineDistance(VehCategory.Helicopter, 2f * raptorR, 60f) / dh, "twice the size, twice the distance");
        run++; if (!(CameraModel.BaselineDistance(VehCategory.Helicopter, raptorR, 90f) < dh)) { failed++; Console.WriteLine("FAIL Camera wider fov closer"); }
        run++; if (!(CameraModel.BaselineDistance(VehCategory.Light, 0.3f, 60f) >= 0.3f + CameraModel.MinGap)) { failed++; Console.WriteLine("FAIL Camera min gap"); }
        Near(0f, CameraModel.BaselineDistance(VehCategory.Light, 0f, 60f), "no radius -> 0");
        Near(CameraModel.BaselineDistance(VehCategory.Light, 3f, 100f), CameraModel.BaselineDistance(VehCategory.Light, 3f, 170f), "fov clamped");
        // Fallback rule.
        run++; if (!CameraModel.UseAdaptive(CameraFraming.Adaptive, true, 0.6f)) { failed++; Console.WriteLine("FAIL Camera adaptive used"); }
        run++; if (CameraModel.UseAdaptive(CameraFraming.Adaptive, true, 0.4f)) { failed++; Console.WriteLine("FAIL Camera low confidence -> native"); }
        run++; if (CameraModel.UseAdaptive(CameraFraming.Adaptive, false, 1f)) { failed++; Console.WriteLine("FAIL Camera invalid -> native"); }
        run++; if (CameraModel.UseAdaptive(CameraFraming.Native, true, 1f)) { failed++; Console.WriteLine("FAIL Camera native setting"); }
        // Categories.
        run++; if (CameraModel.Categorize("ArcadeCar", false, true) != VehCategory.Armored) { failed++; Console.WriteLine("FAIL Camera workshop MBT (ArcadeCar + turret) = Armored"); }
        run++; if (CameraModel.Categorize("ArcadeCar", false, false) != VehCategory.Light) { failed++; Console.WriteLine("FAIL Camera jeep = Light"); }
        run++; if (CameraModel.Categorize("Vehicle", true, false) != VehCategory.Emplacement) { failed++; Console.WriteLine("FAIL Camera HMG = Emplacement"); }
        run++; if (CameraModel.Categorize("Helicopter", false, true) != VehCategory.Helicopter) { failed++; Console.WriteLine("FAIL Camera gunship = Helicopter"); }
        run++; if (CameraModel.Categorize("Tank", false, false) != VehCategory.Armored) { failed++; Console.WriteLine("FAIL Camera Tank type = Armored"); }

        // Helicopter follow-travel.
        Near(-5f, CameraModel.TravelPitch(-20f, 0f, 0f), "hover: quarter of nose pitch");
        Near(0f, CameraModel.TravelPitch(-20f, 0f, 30f), "fast level flight nose down: level");
        Near(-10f, CameraModel.TravelPitch(-20f, -10f, 15f), "full speed: velocity pitch");
        Near(-2.5f, CameraModel.TravelPitch(-20f, 0f, 9f), "half way");
        Near(-45f, CameraModel.TravelPitch(-80f, -80f, 40f), "clamped dive");
        Console.WriteLine("Camera: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
