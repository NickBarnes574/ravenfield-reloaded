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
        Console.WriteLine("Camera: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
