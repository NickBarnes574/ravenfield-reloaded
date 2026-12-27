// The worn housings round the HUD panels (HudFrameModel.cs) and the drawn pictures they are cut from.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RavenfieldController;

static class HudFrameTests
{
    static int run, failed;
    static void Ok(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }
    static bool Near(float a, float b) => Math.Abs(a - b) < 0.01f;

    public static int Run()
    {
        var p = new List<FramePiece>();
        // Every panel the HUD makes: the mission list (1 to 8 rows and its two extra lines), radio, squad, weapon, strips.
        var sizes = new List<KeyValuePair<HousingKind, float[]>>();
        Action<HousingKind, float, float> add = (k, w, h) => sizes.Add(new KeyValuePair<HousingKind, float[]>(k, new[] { HudFrameModel.Width(k, w), HudFrameModel.Height(k, h) }));
        for (int i = 1; i <= 8; i++) add(HousingKind.Housing, 390, i * 46);
        add(HousingKind.Housing, 390, 8 * 46 + 60); add(HousingKind.Housing, 520, 250); add(HousingKind.Housing, 390, 3 * 46 + 62); add(HousingKind.Housing, 310, 160);
        add(HousingKind.Strip, 200, 36); add(HousingKind.Strip, ClusterModel.CompassFloorW - 60, 40); add(HousingKind.Strip, ClusterModel.MaxW - 60, 200);
        foreach (var s in sizes)
        {
            float w = s.Value[0], h = s.Value[1]; string what = s.Key + " " + w + "x" + h;
            HudFrameModel.Cut(s.Key, w, h, p);
            Ok(p.Count == 4, what + ": four pieces");
            Ok(Near(p.Sum(x => (x.X1 - x.X0) * (x.Y1 - x.Y0)), w * h), what + ": covers the panel once");
            Ok(p.All(x => Near((x.U1 - x.U0) * HudFrameModel.ArtW(s.Key), x.X1 - x.X0) && Near((x.V1 - x.V0) * HudFrameModel.ArtH(s.Key), x.Y1 - x.Y0)), what + ": never stretched");
            Ok(p.Any(x => x.X0 == 0 && x.Y1 == h && x.U0 == 0 && x.V1 == 1) && p.Any(x => x.X1 == w && x.Y0 == 0 && x.U1 == 1 && x.V0 == 0), what + ": corners from the picture's corners");
        }
        // Menu panels are larger than the picture: corners and repeated edges, only glass in the middle.
        foreach (var s in new[] { new[] { 600f, 780f }, new[] { 1842f, 108f }, new[] { 300f, 800f }, new[] { 1240f, 900f }, new[] { 561f, 40f } })
            foreach (HousingKind k in Enum.GetValues(typeof(HousingKind)))
            {
                float w = s[0], h = s[1]; string what = "menu " + k + " " + w + "x" + h;
                HudFrameModel.Cut(k, w, h, p);
                Ok(p.All(x => x.X0 >= -0.01f && x.Y0 >= -0.01f && x.X1 <= w + 0.01f && x.Y1 <= h + 0.01f), what + ": inside the panel");
                Ok(p.All(x => Near(Math.Abs(x.U1 - x.U0) * HudFrameModel.ArtW(k), x.X1 - x.X0) && Near(Math.Abs(x.V1 - x.V0) * HudFrameModel.ArtH(k), x.Y1 - x.Y0)), what + ": never stretched");
                Ok(p.All(x => Math.Min(x.U0, x.U1) >= -0.001f && Math.Max(x.U0, x.U1) <= 1.001f && Math.Min(x.V0, x.V1) >= -0.001f && Math.Max(x.V0, x.V1) <= 1.001f), what + ": inside the picture");
                foreach (var at in new[] { new[] { 5f, h / 2 }, new[] { w - 5f, h / 2 }, new[] { w / 2, 5f }, new[] { w / 2, h - 5f }, new[] { 1f, 1f }, new[] { w - 1f, h - 1f } })
                    Ok(p.Count(x => x.X0 <= at[0] && at[0] <= x.X1 && x.Y0 <= at[1] && at[1] <= x.Y1) >= 1, what + ": metal at " + at[0] + "," + at[1]);
            }
        HudFrameModel.Cut(HousingKind.Housing, 0, 50, p);
        Ok(p.Count == 0, "nothing to draw at no size");

        // The squad part leaves in two steps: contents first, then the room.
        Ok(HudFrameModel.PartAlpha(1f) == 1f && HudFrameModel.PartRoom(1f) == 1f, "there");
        Ok(HudFrameModel.PartAlpha(0.5f) == 0f && HudFrameModel.PartRoom(0.5f) == 1f, "empty before it closes");
        Ok(HudFrameModel.PartRoom(0f) == 0f, "closed");

        // The pictures are the size the model says (tools/gen_hud.py).
        foreach (HousingKind k in Enum.GetValues(typeof(HousingKind)))
        {
            var d = File.ReadAllBytes("assets/art/" + (k == HousingKind.Housing ? "hud-housing.png" : k == HousingKind.Strip ? "hud-strip.png" : "hud-frame.png"));
            int pw = d[16] << 24 | d[17] << 16 | d[18] << 8 | d[19], ph = d[20] << 24 | d[21] << 16 | d[22] << 8 | d[23];
            Ok(pw == HudFrameModel.ArtW(k) * HudFrameModel.ArtScale && ph == HudFrameModel.ArtH(k) * HudFrameModel.ArtScale, k + " picture is " + pw + "x" + ph);
        }
        // The compass readout.
        Ok(CompassModel.Readout(322f) == "NW 322°" && CompassModel.Readout(338f) == "N 338°" && CompassModel.Readout(359.8f) == "N 000°" && CompassModel.Readout(180f) == "S 180°", "compass readout");
        Console.WriteLine("HudFrame: " + (run - failed) + "/" + run);
        return failed;
    }
}
