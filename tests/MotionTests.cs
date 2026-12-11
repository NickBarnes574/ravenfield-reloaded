using System;
using RavenfieldController;

// First-person vehicle motion + first-person aim zoom (Nick 11 Dec).
static class MotionTests
{
    static int run, failed;
    static void Ok(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL Motion " + what); } }
    static void Near(float want, float got, float tol, string what) { run++; if (Math.Abs(want - got) > tol) { failed++; Console.WriteLine("FAIL Motion " + what + ": want " + want + " got " + got); } }

    // Feeds a constant acceleration for `secs` at 50 Hz physics and 60 fps rendering; returns the last pose.
    static MotionPose Hold(VehicleMotionModel m, VehCategory c, float ax, float ay, float az, float turn, float speed, float secs, float strength = 1f, float aim = 0f)
    {
        var pose = new MotionPose();
        float phys = 0f;
        for (float t = 0f; t < secs; t += 1f / 60f)
        {
            phys += 1f / 60f;
            while (phys >= 0.02f) { m.Sample(ax, ay, az, turn, speed, 0.02f); phys -= 0.02f; }
            pose = m.Step(c, strength, aim, 1f / 60f);
        }
        return pose;
    }

    public static int Run()
    {
        run = failed = 0;
        // Strengths and defaults.
        Near(0f, CameraModel.MotionStrength(CamMotion.Off), 0.001f, "Off = 0");
        Near(1f, CameraModel.MotionStrength(CamMotion.Medium), 0.001f, "Medium = 1");
        Ok(CameraModel.MotionStrength(CamMotion.High) > 1f && CameraModel.MotionStrength(CamMotion.Low) < 1f, "Low < Medium < High");
        Ok(CameraModel.Defaults(VehCategory.Light).Motion == CamMotion.Medium, "light default Medium");
        Ok(CameraModel.Defaults(VehCategory.Emplacement).Motion == CamMotion.Off, "emplacement default Off");
        Near(1f, CameraModel.Defaults(VehCategory.Plane).FirstAimZoom, 0.001f, "first aim zoom default Native");

        // At rest nothing moves (no idle shake for light vehicles).
        var m = new VehicleMotionModel();
        var p = Hold(m, VehCategory.Light, 0f, 0f, 0f, 0f, 0f, 2f);
        Ok(p.Magnitude < 0.0001f, "light at rest is still");

        // Braking: head pitches down and forward. Accelerating: up and back.
        m.Reset(); p = Hold(m, VehCategory.Light, 0f, 0f, -8f, 0f, 10f, 1.5f);
        Ok(p.Pitch > 0.3f, "braking pitches down (" + p.Pitch + ")");
        Ok(p.Z > 0.01f, "braking moves forward (" + p.Z + ")");
        m.Reset(); p = Hold(m, VehCategory.Light, 0f, 0f, 6f, 0f, 10f, 1.5f);
        Ok(p.Pitch < -0.2f && p.Z < 0f, "accelerating pitches up and back");

        // Bump / landing: pushed up hard -> view dips (capped); free fall -> view floats up (capped).
        m.Reset(); p = Hold(m, VehCategory.Light, 0f, 40f, 0f, 0f, 0f, 1f);
        Ok(p.Y < -0.05f && p.Y >= -VehicleMotionModel.MaxDown - 0.02f, "landing dips, capped (" + p.Y + ")");
        m.Reset(); p = Hold(m, VehCategory.Light, 0f, -9.8f, 0f, 0f, 0f, 1f);
        Ok(p.Y > 0.03f && p.Y <= VehicleMotionModel.MaxUp + 0.02f, "free fall floats up, capped (" + p.Y + ")");

        // Cornering right (acceleration to the right): lean and slide outward (left).
        m.Reset(); p = Hold(m, VehCategory.Light, 8f, 0f, 0f, 0f, 15f, 1.5f);
        Ok(p.Roll > 0.3f && p.X < 0f, "right turn leans left");

        // Aircraft G: a 5 g pull compresses the view down, capped.
        m.Reset(); p = Hold(m, VehCategory.Plane, 0f, 49f, 0f, 0f, 120f, 2f);
        Ok(p.Y < -0.1f, "plane 5 g compresses (" + p.Y + ")");
        Ok(Math.Abs(p.Pitch) <= VehicleMotionModel.MaxAngle + 1.3f, "angles capped");

        // Helicopter yaw: the view lags behind the turn; idle rotor vibration is present.
        m.Reset(); p = Hold(m, VehCategory.Helicopter, 0f, 0f, 0f, 1f, 0f, 2f);
        Ok(p.Yaw < -0.5f, "heli turning right lags left (" + p.Yaw + ")");
        m.Reset();
        float maxIdle = 0f;
        for (int i = 0; i < 120; i++) { m.Sample(0f, 0f, 0f, 0f, 0f, 0.02f); maxIdle = Math.Max(maxIdle, Math.Abs(m.Step(VehCategory.Helicopter, 1f, 0f, 1f / 60f).Pitch)); }
        Ok(maxIdle > 0.01f && maxIdle < 0.2f, "heli idle vibration small (" + maxIdle + ")");

        // Rough ground: alternating jolts shake more than smooth ground.
        m.Reset();
        float rough = 0f;
        for (int i = 0; i < 180; i++) { m.Sample(0f, (i % 4 < 2) ? 15f : -15f, 0f, 0f, 15f, 0.02f); rough = Math.Max(rough, Math.Abs(m.Step(VehCategory.Light, 1f, 0f, 1f / 60f).Yaw)); }
        var smooth = new VehicleMotionModel();
        float calm = 0f;
        for (int i = 0; i < 180; i++) { smooth.Sample(0f, 0f, 0f, 0f, 15f, 0.02f); calm = Math.Max(calm, Math.Abs(smooth.Step(VehCategory.Light, 1f, 0f, 1f / 60f).Yaw)); }
        Ok(rough > calm * 2f, "rough ground shakes more (" + rough + " vs " + calm + ")");

        // Strength and LT.
        m.Reset(); var med = Hold(m, VehCategory.Light, 0f, 0f, -8f, 0f, 0f, 1.5f, 1f);
        m.Reset(); var off = Hold(m, VehCategory.Light, 0f, 0f, -8f, 0f, 0f, 1.5f, 0f);
        m.Reset(); var high = Hold(m, VehCategory.Light, 0f, 0f, -8f, 0f, 0f, 1.5f, 1.7f);
        m.Reset(); var aimed = Hold(m, VehCategory.Light, 0f, 0f, -8f, 0f, 0f, 1.5f, 1f, 1f);
        Ok(off.Magnitude < 0.00001f, "Off never moves");
        Ok(high.Pitch > med.Pitch * 1.5f, "High moves more");
        Near(med.Pitch * VehicleMotionModel.AimKeep, aimed.Pitch, 0.01f, "full LT keeps 20%");

        // Teleports are ignored; Reset clears.
        Ok(!m.Sample(0f, 5000f, 0f, 0f, 0f, 0.02f), "teleport sample ignored");
        m.Reset(); Ok(!m.Primed, "reset unprimes");

        // Pause (dt 0) freezes the springs.
        m.Reset(); var a = Hold(m, VehCategory.Light, 0f, 0f, -8f, 0f, 0f, 0.3f);
        var b = m.Step(VehCategory.Light, 1f, 0f, 0f);
        Near(a.Pitch, b.Pitch, 0.001f, "dt 0 holds the pose");

        // First-person aim zoom: Native leaves the seat's zoom, 2x doubles the extra magnification, 0.5 halves it.
        var cp = CameraModel.Defaults(VehCategory.Armored);
        Ok(CameraModel.FirstIsNative(cp), "defaults are native in first person");
        Near(30f, CameraModel.FirstFov(cp, 60f, 30f, 16f / 9f, 1f), 0.01f, "native zoom");
        cp.FirstAimZoom = 2f;
        Ok(!CameraModel.FirstIsNative(cp), "2x not native");
        float tn = (float)Math.Tan(30 * Math.PI / 180), tz = (float)Math.Tan(15 * Math.PI / 180);
        float m1 = tn / tz, want2 = (float)(2 * Math.Atan(tn / (1 + (m1 - 1) * 2)) * 180 / Math.PI);
        Near(want2, CameraModel.FirstFov(cp, 60f, 30f, 16f / 9f, 1f), 0.01f, "2x zoom");
        Near(60f, CameraModel.FirstFov(cp, 60f, 30f, 16f / 9f, 0f), 0.01f, "unzoomed view unchanged");
        cp.FirstAimZoom = 0.5f;
        float z05 = CameraModel.FirstFov(cp, 60f, 30f, 16f / 9f, 1f);
        Ok(z05 > 30f && z05 < 60f, "half zoom between (" + z05 + ")");
        Near(60f, CameraModel.FirstFov(cp, 60f, 60f, 16f / 9f, 1f), 0.01f, "seat with no zoom stays");
        cp.FirstAimZoom = 1f; cp.FirstFovDelta = 10f;
        Ok(!CameraModel.FirstIsNative(cp), "fov offset not native");

        // Screen views (tank / APC / turret cameras): a flat picture shift, the operator's own head (no seat camera) moves.
        Ok(VehicleMotionModel.IsScreenView(VehCategory.Armored, true), "tank seat camera is a screen");
        Ok(VehicleMotionModel.IsScreenView(VehCategory.Emplacement, true), "turret camera is a screen");
        Ok(!VehicleMotionModel.IsScreenView(VehCategory.Armored, false), "own head inside an APC is not a screen");
        Ok(!VehicleMotionModel.IsScreenView(VehCategory.Light, true), "jeep camera is a head");
        float shx, shy;
        VehicleMotionModel.ScreenShift(new MotionPose { Y = -0.1f }, out shx, out shy);
        Ok(shy > 0.01f && Math.Abs(shx) < 0.0001f, "head drops -> picture jumps up (" + shy + ")");
        VehicleMotionModel.ScreenShift(new MotionPose { Y = -5f, X = 5f }, out shx, out shy);
        Near(VehicleMotionModel.MaxScreenShift, shy, 0.0001f, "screen shift capped");
        Near(-VehicleMotionModel.MaxScreenShift, shx, 0.0001f, "screen shift capped sideways");

        // Third person: lighter, jolts only.
        Ok(CameraModel.Defaults(VehCategory.Armored).ThirdMotion == CamMotion.Low, "third person default Low");
        Ok(CameraModel.Defaults(VehCategory.Emplacement).ThirdMotion == CamMotion.Off, "emplacement third person Off");
        var t3 = new VehicleMotionModel();
        MotionPose q = new MotionPose();
        for (int i = 0; i < 120; i++) { t3.Sample(0f, 0f, 0f, 0f, 0f, 0.02f); q = t3.StepThird(VehCategory.Light, 0.5f, 0f, 1f / 60f); }
        Ok(q.Magnitude < 0.0001f, "third person still at rest");
        t3.Reset();
        for (int i = 0; i < 30; i++) { t3.Sample(0f, 40f, 0f, 0f, 0f, 0.02f); q = t3.StepThird(VehCategory.Light, 0.5f, 0f, 1f / 60f); }
        Ok(q.Y < -0.1f && q.Y >= -VehicleMotionModel.MaxDown3, "third person landing thump (" + q.Y + ")");
        t3.Reset();
        for (int i = 0; i < 90; i++) { t3.Sample(0f, 0f, 6f, 0f, 10f, 0.02f); q = t3.StepThird(VehCategory.Armored, 0.5f, 0f, 1f / 60f); }
        Ok(q.Z < -0.05f, "third person pushed back on acceleration (" + q.Z + ")");
        Ok(Math.Abs(q.Roll) < 0.01f && Math.Abs(q.Pitch) < 0.01f, "third person no lean or pitch on smooth acceleration");
        t3.Reset();
        for (int i = 0; i < 90; i++) { t3.Sample(0f, 0f, 6f, 0f, 10f, 0.02f); q = t3.StepThird(VehCategory.Armored, 0.5f, 1f, 1f / 60f); }
        Ok(q.Z > -0.05f, "LT eases third person");
        float hp3 = 0f; t3.Reset();
        for (int i = 0; i < 180; i++) { t3.Sample(0f, (i % 4 < 2) ? 15f : -15f, 0f, 0f, 15f, 0.02f); hp3 = Math.Max(hp3, Math.Abs(t3.StepThird(VehCategory.Light, 0.5f, 0f, 1f / 60f).Pitch)); }
        Ok(hp3 > 0.1f && hp3 <= VehicleMotionModel.MaxShake3, "third person rough-ground shake (" + hp3 + ")");

        Console.WriteLine("Motion: " + (run - failed) + "/" + run);
        return failed;
    }
}
