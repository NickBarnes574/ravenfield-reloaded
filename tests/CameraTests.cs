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
        var heli = CameraModel.Defaults(VehCategory.Helicopter);
        var car = CameraModel.Defaults(VehCategory.Light);
        Near(0.6f, heli.AimDistance, "heli aim in (Nick's tuning)");
        Near(1.25f, heli.AimHeight, "heli aim up");
        Near(1f, car.AimDistance, "ground aim unchanged by default");
        Near(0f, car.AimHeight, "ground aim height 0");
        float a = 16f / 9f;

        // Defaults reproduce the old behavior.
        Near(60f, CameraModel.ThirdFov(car, 60f, a), "game third-person fov");
        Near(60f * 0.45f, CameraModel.ThirdAimFov(car, 60f, a, 1f), "ground zoom 0.45");
        Near(60f * 0.8f, CameraModel.ThirdAimFov(heli, 60f, a, 1f), "heli zoom 0.8");
        Near(70f, CameraModel.FirstFov(car, 70f, 30f, a, 0f), "first person native normal");
        Near(30f, CameraModel.FirstFov(car, 70f, 30f, a, 1f), "first person native zoom");
        Near(1f, CameraModel.Distance(car, 1f), "distance default");
        Near(0f, CameraModel.Height(car, 1f), "height default");
        Near(0f, CameraModel.Angle(car, 1f), "aim angle default 0 (no change)");
        Near(0f, CameraModel.Angle(heli, 1f), "heli aim angle default 0");
        var tilt = new CamProfile { AimAngle = 12f };
        Near(0f, CameraModel.Angle(tilt, 0f), "aim angle only while aiming");
        Near(6f, CameraModel.Angle(tilt, 0.5f), "aim angle blends with LT");
        Near(12f, CameraModel.Angle(tilt, 1f), "aim angle full");
        Near(CameraModel.AimAngleMax, CameraModel.Angle(new CamProfile { AimAngle = 90f }, 1f), "aim angle capped");
        Near(CameraModel.AimAngleMin, CameraModel.Angle(new CamProfile { AimAngle = -90f }, 1f), "aim angle floor");

        // Horizontal / vertical FOV.
        Near(90f, CameraModel.HFromV(CameraModel.VFromH(90f, a), a), "h-v round trip");
        Near(58.7155f, CameraModel.VFromH(90f, a), "90 h at 16:9");
        Near(60f, CameraModel.HFromV(60f, 1f), "square aspect equal");

        // Overrides.
        var p = new CamProfile { FirstFovDelta = 10f, ThirdFov = 90f, AimZoom = 0.5f, ThirdDistance = 1.5f, ThirdHeight = 1f, AimDistance = 0.5f, AimHeight = 2f };
        Near(CameraModel.VFromH(90f, a), CameraModel.ThirdFov(p, 60f, a), "third fov override is horizontal");
        Near(CameraModel.VFromH(90f, a) * 0.75f, CameraModel.ThirdAimFov(p, 60f, a, 0.5f), "third aim halfway to 50%");
        float n = CameraModel.FirstFov(p, 60f, 20f, a, 0f);
        Near(CameraModel.HFromV(60f, a) + 10f, CameraModel.HFromV(n, a), "first person +10 horizontal");
        Near(20f / 60f, CameraModel.FirstFov(p, 60f, 20f, a, 1f) / n, "sight zoom ratio kept");
        var wide = new CamProfile { FirstFovDelta = 30f };
        run++; if (CameraModel.HFromV(CameraModel.FirstFov(wide, 140f, 140f, 1f, 0f), 1f) > 150.01f) { failed++; Console.WriteLine("FAIL Camera first fov capped"); }
        Near(1.5f, CameraModel.Distance(p, 0f), "third distance");
        Near(0.75f, CameraModel.Distance(p, 1f), "aim distance = share of third");
        Near(3f, CameraModel.Height(p, 1f), "aim height adds");
        Near(0.6f, CameraModel.LagScale(CameraLag.Tight), "lag tight");
        Near(1f, CameraModel.LagScale(CameraLag.Normal), "lag normal");

        // CAM-6 transitions.
        Near(0f, CameraModel.BlendWeight(0f), "blend starts at old view");
        Near(1f, CameraModel.BlendWeight(CameraModel.BlendTime), "blend ends at new view");
        Near(0.875f, CameraModel.BlendWeight(CameraModel.BlendTime / 2f), "ease-out halfway");
        run++; if (!CameraModel.ShouldBlend(true, true, 5f, 0.02f) || CameraModel.ShouldBlend(true, true, 500f, 0.02f) || CameraModel.ShouldBlend(true, false, 5f, 0.02f) || CameraModel.ShouldBlend(true, true, 5f, 2f) || CameraModel.ShouldBlend(false, true, 5f, 0.02f)) { failed++; Console.WriteLine("FAIL Camera blend rules"); }
        // CAM-3 migration from the 4 classes.
        var m = CameraModel.FromOld(VehCategory.Helicopter, 71f, 90f, 0f, 0.9f, 0f, 0.6f, 3f);
        Near(0f, m.FirstFovDelta, "old first-person fov -> Native");
        Near(121f, m.ThirdFov, "old vertical 90 -> horizontal 121 (same look at 16:9)");
        Near(0.8f, m.AimZoom, "no old aim fov -> heli default zoom");
        Near(0.9f, m.ThirdDistance, "distance carried");
        Near(3f, m.AimHeight, "aim height carried");
        var m2 = CameraModel.FromOld(VehCategory.Armored, 0f, 80f, 40f, 1f, 0f, 1f, 0f);
        Near(0.5f, m2.AimZoom, "old aim/third fov -> zoom share");
        Near(0f, CameraModel.FromOld(VehCategory.Light, 0f, 0f, 0f, 1f, 0f, 1f, 0f).ThirdFov, "game fov stays game");
        run++; if (CameraModel.OldClassOf(VehCategory.Emplacement) != CamClass.Ground || CameraModel.OldClassOf(VehCategory.Boat) != CamClass.Boat) { failed++; Console.WriteLine("FAIL Camera old class map"); }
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
