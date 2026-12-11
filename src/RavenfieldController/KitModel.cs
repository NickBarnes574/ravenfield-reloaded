// UI Kit 2.0 (UX-03a) rules that are pure math/data, so tests/run.sh can check them without Unity:
// corner radii drawn from the one generated rounded sprite. Kit.cs applies them to uGUI Images.
using System;

namespace RavenfieldController
{
    internal static class KitModel
    {
        // rf_round geometry in sprite pixels (Skin.Round): 14 px corners inside a 20 px 9-slice border.
        public const float SpriteCorner = 14f, SpriteBorder = 20f;

        // Image.pixelsPerUnitMultiplier that makes rf_round draw corners of `radius` canvas units.
        public static float Multiplier(float radius) => SpriteCorner / Math.Max(1f, radius);

        // The corner radius actually drawn on a w x h rect: when the rect is smaller than its two borders, uGUI
        // squeezes the borders (and the corners in them) to fit.
        public static float DrawnCorner(float multiplier, float w, float h)
        {
            float m = Math.Max(0.01f, multiplier);
            float border = SpriteBorder / m, corner = SpriteCorner / m;
            float fit = Math.Min(w, h);
            return fit > 0f && fit < 2f * border ? corner * fit / (2f * border) : corner;
        }
    }
}
