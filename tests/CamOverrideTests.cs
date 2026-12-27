using System;
using System.Collections.Generic;
using RavenfieldController;

static class CamOverrideTests
{
    static int run, failed;
    static void Near(float want, float got, string what) { run++; if (Math.Abs(want - got) > 0.001f) { failed++; Console.WriteLine("FAIL CamOverride " + what + ": want " + want + " got " + got); } }
    static void Eq(object want, object got, string what) { run++; if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL CamOverride " + what + ": want [" + want + "] got [" + got + "]"); } }

    static CamOverride Single(CamField f, float v) { var x = new CamOverride(); x.Set(f, v); return x; }

    public static int Run()
    {
        run = failed = 0;
        var type = CameraModel.Defaults(VehCategory.Helicopter);
        var o = new CamOverride();
        Eq(false, o.Any, "new override empty");
        Near(1f, CamOverrideModel.Apply(type, o).ThirdDistance, "empty override keeps type");
        o.Set(CamField.Distance, 1.1f); o.Set(CamField.Side, 0.6f);
        var p = CamOverrideModel.Apply(type, o);
        Near(1.1f, p.ThirdDistance, "override distance");
        Near(0.6f, p.Side, "override side");
        Near(0.6f, p.AimDistance, "unset field keeps type (heli aim 60%)");
        o.Set(CamField.AimAngle, 10f);
        Near(10f, CamOverrideModel.Apply(type, o).AimAngle, "override aim angle");
        Near(11f, CamOverrideModel.Stepped(CamField.AimAngle, 10f, 1, 90f), "aim angle +1 degree");
        Near(30f, CamOverrideModel.Stepped(CamField.AimAngle, 30f, 1, 90f), "aim angle max");
        Eq("aim angle 10° higher", CamOverrideModel.Describe(Single(CamField.AimAngle, 10f), (f, v) => ModSettings.FormatFloat(CamOverrideModel.FormatKeys[(int)f], v)), "aim angle summary");
        o.Clear(CamField.AimAngle);
        o.Clear(CamField.Side);
        Near(0f, CamOverrideModel.Apply(type, o).Side, "cleared field back to type");

        // Steps.
        Near(1.05f, CamOverrideModel.Stepped(CamField.Distance, 1f, 1, 90f), "distance +5%");
        Near(0.3f, CamOverrideModel.Stepped(CamField.Distance, 0.3f, -1, 90f), "distance min");
        Near(91f, CamOverrideModel.Stepped(CamField.ThirdFov, 0f, 1, 90f), "fov from game starts at game+1");
        Near(0f, CamOverrideModel.Stepped(CamField.ThirdFov, 0f, -1, 90f), "fov stays game going down");
        Near(0f, CamOverrideModel.Stepped(CamField.ThirdFov, 30f, -1, 90f), "fov below 30 back to game");
        Near(-0.1f, CamOverrideModel.Stepped(CamField.Side, 0f, -1, 90f), "side left");

        // File round trip.
        var all = new Dictionary<string, CamOverride>();
        all["vanilla/RAPTOR"] = o;
        var q = new CamOverride(); q.Set(CamField.Height, -0.5f); all["123456/My \"Heli\""] = q;
        all["empty/x"] = new CamOverride();
        string text = CamOverrideModel.Write(all);
        var back = CamOverrideModel.Parse(text);
        Eq(2, back.Count, "empty overrides not written");
        Near(1.1f, back["vanilla/RAPTOR"].Get(CamField.Distance), "distance round trip");
        Eq(false, back["vanilla/RAPTOR"].Has(CamField.Side), "cleared field not written");
        Near(-0.5f, back["123456/My \"Heli\""].Get(CamField.Height), "quoted key round trip");
        var odd = CamOverrideModel.Parse("{ \"a/b\": { \"distance\": 9, \"bogus\": 2, \"height\": 0.5 }, \"c/d\": { \"side\": ");
        Near(3f, odd["a/b"].Get(CamField.Distance), "out of range clamped");
        Near(0.5f, odd["a/b"].Get(CamField.Height), "unknown field skipped");
        Eq(false, odd.ContainsKey("c/d"), "broken tail ignored");
        Eq(0, CamOverrideModel.Parse("not json").Count, "garbage -> empty");
        Eq(0, CamOverrideModel.Parse("").Count, "empty file");
        Eq("distance 110%", CamOverrideModel.Describe(back["vanilla/RAPTOR"], (f, v) => (v * 100f).ToString("0") + "%"), "describe");

        Console.WriteLine("CamOverride: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
