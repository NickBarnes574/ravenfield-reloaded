// UI Kit 2.0 pure rules (KitModel.cs): corner radii from the one rounded sprite. Run: ./tests/run.sh
using System;
using RavenfieldController;

static class KitTests
{
    static int run, failed;
    static void Near(float want, float got, string what) { run++; if (Math.Abs(want - got) > 0.01f) { failed++; Console.WriteLine("FAIL Kit " + what + ": want " + want + " got " + got); } }

    public static int Run()
    {
        // Token radii: controls 8, panels 12, dialogs 16 (docs/ui-design-tokens.json rev 2.0).
        Near(8f, Tokens.Metrics.SmallRadius, "control radius token");
        Near(12f, Tokens.Metrics.PanelRadius, "panel radius token");
        Near(16f, Tokens.Metrics.ModalRadius, "modal radius token");
        foreach (var r in new[] { Tokens.Metrics.SmallRadius, Tokens.Metrics.PanelRadius, Tokens.Metrics.ModalRadius })
        {
            float m = KitModel.Multiplier(r);
            Near(r, KitModel.DrawnCorner(m, 400f, 60f), "radius " + r + " on a 400x60 row");
            Near(r, KitModel.DrawnCorner(m, 400f, Tokens.Metrics.MinimumControlHeight), "radius " + r + " on a 48 high control");
        }
        Near(1.75f, KitModel.Multiplier(8f), "multiplier for 8");
        Near(14f, KitModel.DrawnCorner(1f, 200f, 200f), "pre-Kit-2.0 sprite radius");
        // A 16 high chip with radius 8: borders 11.43 each do not fit, so the corner shrinks with them.
        Near(8f * 16f / (2f * 20f / 1.75f), KitModel.DrawnCorner(1.75f, 100f, 16f), "squeezed corner");
        Near(1f, KitModel.Multiplier(0f) / 14f, "radius below 1 clamps");
        Console.WriteLine("Kit: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
