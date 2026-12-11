using System;
using System.Collections.Generic;
using RavenfieldController;

static class VehicleFrameTests
{
    static int run, failed;
    static void Check(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL VehicleFrame " + what); } }
    static void Near(float want, float got, string what, float tol = 0.01f)
    {
        run++;
        if (Math.Abs(want - got) > tol) { failed++; Console.WriteLine("FAIL VehicleFrame " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static FramePart C(float cx, float cy, float cz, float sx, float sy, float sz) => new FramePart(FramePartKind.Collider, new Box3(cx, cy, cz, sx, sy, sz));
    static FramePart M(float cx, float cy, float cz, float sx, float sy, float sz) => new FramePart(FramePartKind.Mesh, new Box3(cx, cy, cz, sx, sy, sz));

    public static int Run()
    {
        // Helicopter: fuselage + tail boom colliders, meshes agree, rotor mesh excluded.
        var heli = new List<FramePart> {
            C(0, 1.5f, 0, 2.5f, 2.5f, 6f), C(0, 1.8f, -6f, 0.6f, 0.8f, 6f),
            M(0, 1.5f, 0, 2.6f, 2.6f, 6.2f), M(0, 1.8f, -6f, 0.7f, 1f, 6.2f),
        };
        var rotor = M(0, 3.2f, 0, 14f, 0.2f, 14f); rotor.Rotor = true; heli.Add(rotor);
        var r = VehicleFrameModel.Measure(heli);
        Check(r.Valid, "heli valid");
        Near(1f, r.Confidence, "heli confidence (agree)");
        Near(2.5f, r.Body.Sx, "rotor not counted in width");
        Near(12f, r.Body.Sz, "fuselage + tail length");
        Check(r.Skipped == 1, "rotor skipped");

        // Antenna sticking far out (small volume) is dropped; a small part inside the body is kept.
        var tank = new List<FramePart> { C(0, 1, 0, 3.5f, 2f, 7f), C(0, 2.3f, 0.5f, 2.5f, 0.8f, 3f), C(1.2f, 4.5f, -3f, 0.05f, 3f, 0.05f), C(0.5f, 1, 1, 0.2f, 0.2f, 0.2f) };
        r = VehicleFrameModel.Measure(tank);
        Check(r.Valid, "tank valid");
        Near(2.7f, r.Body.MaxY, "antenna dropped (roof = turret top)");
        Check(r.Dropped == 1, "one part dropped");
        Near(0.75f, r.Confidence, "colliders only");

        // Huge helper collider vs real meshes: the smaller (meshes) wins with lower confidence.
        var odd = new List<FramePart> { C(0, 1, 0, 60f, 20f, 60f), M(0, 1, 0, 3f, 2f, 5f) };
        r = VehicleFrameModel.Measure(odd);
        Check(r.Valid && r.Source == "meshes", "oversized collider loses to meshes");
        Near(0.6f, r.Confidence, "disagree -> 0.6");
        Check(r.Notes.Count > 0, "disagreement noted");

        // Wing colliders wider than the fuselage meshes (bomber in the 11 Dec report): colliders still win.
        r = VehicleFrameModel.Measure(new List<FramePart> { C(0, 1, 0, 16.7f, 4.2f, 17.9f), M(0, 1, 0, 6.6f, 5.6f, 18.7f) });
        Check(r.Source == "colliders", "wing colliders beat narrower meshes");
        // Oversized effect mesh (MG vehicles): colliders win.
        r = VehicleFrameModel.Measure(new List<FramePart> { C(0, 1, 0, 2.6f, 2.5f, 5.4f), M(0, 1, 0, 33.7f, 12f, 35.5f) });
        Check(r.Source == "colliders", "huge effect mesh loses");

        // Triggers, HUD, effects, disabled never count; nothing left = invalid.
        var junk = new List<FramePart>();
        var t = C(0, 0, 0, 5, 5, 5); t.Trigger = true; junk.Add(t);
        var h = M(0, 0, 0, 1, 1, 1); h.Hud = true; junk.Add(h);
        var e = M(0, 0, 0, 30, 30, 30); e.Effect = true; junk.Add(e);
        var d = C(0, 0, 0, 4, 4, 4); d.Disabled = true; junk.Add(d);
        r = VehicleFrameModel.Measure(junk);
        Check(!r.Valid, "nothing measurable -> invalid");
        Check(r.Skipped == 4, "all skipped");

        // Unbelievable sizes are rejected.
        r = VehicleFrameModel.Measure(new List<FramePart> { C(0, 0, 0, 500f, 2f, 500f) });
        Check(!r.Valid, "500 m vehicle rejected");
        r = VehicleFrameModel.Measure(new List<FramePart> { C(0, 0, 0, 0.1f, 0.1f, 0.1f) });
        Check(!r.Valid, "10 cm vehicle rejected");

        // Footprint radius matches the old extents.xz magnitude for an axis-aligned body.
        r = VehicleFrameModel.Measure(new List<FramePart> { C(0, 1, 0, 6f, 2f, 8f) });
        Near(5f, r.FootprintRadius, "footprint radius 3-4-5");

        // Keys.
        Check(VehicleFrameModel.Key("", "Attack Heli(Clone)") == "vanilla/Attack Heli", "vanilla key");
        Check(VehicleFrameModel.Key("123456", "Chinook") == "123456/Chinook", "workshop key");

        // Shared aim blend and clearance easing (CameraModel, CAM-1).
        Near(0.1f, CameraModel.AimStep(0f, true, false, 0.02f), "aim step 5/s");
        Near(0.044f, CameraModel.AimStep(0f, true, true, 0.02f), "heli aim step 2.2/s");
        Near(1f, CameraModel.AimStep(0.95f, true, false, 0.02f), "aim step clamps");
        Near(0f, CameraModel.AimStep(0.05f, false, false, 0.02f), "aim release");
        Near(2f, CameraModel.EaseClear(8f, 2f, 0.016f), "blocked: pull in at once");
        float a = CameraModel.EaseClear(2f, 8f, 0.016f);
        Check(a > 2f && a < 3f, "clear: ease out, no pop");
        float b30 = 2f, b144 = 2f;
        for (int i = 0; i < 15; i++) b30 = CameraModel.EaseClear(b30, 8f, 1f / 30f);
        for (int i = 0; i < 72; i++) b144 = CameraModel.EaseClear(b144, 8f, 1f / 144f);
        Near(b30, b144, "ease out same at 30 and 144 fps", 0.02f);
        Near(5f, CameraModel.EaseClear(5f, 8f, 0f), "paused: stays");

        Console.WriteLine("VehicleFrame: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
