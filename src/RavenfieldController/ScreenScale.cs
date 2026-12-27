// Makes one of the game's own canvases scale with the screen height like every Kit screen (1920 x 1080 reference,
// match height), and puts the game's scaler back. 1080p is unchanged. Used by the deploy screen (0.82.9) and the
// pause menu (0.85.20.66).
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class ScreenScale
    {
        readonly string tag, what;
        CanvasScaler scaler;
        CanvasScaler.ScaleMode mode; CanvasScaler.ScreenMatchMode matchMode; Vector2 reference; float match, factor; bool added;

        public ScreenScale(string tag, string what) { this.tag = tag; this.what = what; }

        public void Apply(Canvas cv)
        {
            if (cv == null) return;
            Restore();
            var sc = cv.GetComponent<CanvasScaler>();
            added = sc == null;
            if (sc == null) { sc = cv.gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; sc.scaleFactor = 1f; }
            scaler = sc;
            mode = sc.uiScaleMode; matchMode = sc.screenMatchMode; reference = sc.referenceResolution; match = sc.matchWidthOrHeight; factor = sc.scaleFactor;
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; sc.matchWidthOrHeight = 1f;
            Plugin.Log.LogInfo("[" + tag + "] " + what + " scaler " + mode + " ref " + reference + " match " + match + " factor " + factor + (added ? " (none: added)" : "") + " -> scale with screen height");
        }

        public void Restore()
        {
            if (scaler != null)
            {
                if (added) Object.Destroy(scaler);
                else { scaler.uiScaleMode = mode; scaler.screenMatchMode = matchMode; scaler.referenceResolution = reference; scaler.matchWidthOrHeight = match; scaler.scaleFactor = factor; }
            }
            scaler = null;
        }
    }
}
