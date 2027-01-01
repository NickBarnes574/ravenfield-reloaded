// Smooth edges (Nick, 1 Jan 2027: "the graphics look really jagged"): MSAA, which the game itself doesn't offer. Its own "Anti-aliasing"
// option is a filter over the finished picture (FXAA/SMAA, off by default) and can run on top of this.
//   - The game draws forward and its cameras allow MSAA, but every quality level has it at 0. Only the camera for the finished picture
//     (PostProcessingManager) refuses it; the cameras before it share its picture, so it must agree with them.
//   - Changing the quality level puts Unity's value back, so Tick sets it again when it differs.
using System;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    public enum EdgeSmoothingLevel { Off, X2, X4, X8 }

    internal static class EdgeSmoothing
    {
        static ConfigEntry<EdgeSmoothingLevel> level;
        static bool failed, changed, finalWas; static Camera final;
        static int told = -1;

        public static void Bind(ConfigFile c)
        {
            level = c.Bind("Interface", "EdgeSmoothing", EdgeSmoothingLevel.X4, "Smooths the stair steps on the edges of everything in the world (MSAA). Higher is smoother and costs more performance. Works best with Resolution at your screen's own size.");
        }

        public static int Samples(EdgeSmoothingLevel l) { return l == EdgeSmoothingLevel.X8 ? 8 : l == EdgeSmoothingLevel.X4 ? 4 : l == EdgeSmoothingLevel.X2 ? 2 : 0; }

        public static void Tick()
        {
            if (failed || level == null) return;
            try
            {
                int want = Samples(level.Value);
                if (want == 0 && !changed) return;      // never touched: the game stays as it is
                if (QualitySettings.antiAliasing != want) QualitySettings.antiAliasing = want;
                if (final == null && PostProcessingManager.instance != null)
                {
                    final = PostProcessingManager.instance.GetComponent<Camera>();
                    if (final != null) finalWas = final.allowMSAA;
                }
                if (final != null) { bool on = want > 0 || finalWas; if (final.allowMSAA != on) final.allowMSAA = on; }
                changed = want > 0;
                if (told != want) { told = want; Plugin.Log.LogInfo("[Edges] smoothing " + want + "x, screen " + Screen.width + "x" + Screen.height + ", " + SystemInfo.graphicsDeviceType); }
            }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Edges] smoothing stopped: " + e); }
        }
    }
}
