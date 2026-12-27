// What is behind the menus (approved by Nick 27 Dec 2026): full-screen pages show a very dark, blurred picture of the chosen
// map with darker edges; windows blur what they cover. Each blur is made once, never per frame (Kit.Blur).
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class KitBackdrop
    {
        static Texture source;
        static RenderTexture blurred;
        static Texture2D edges;

        // The chosen map's picture. Null keeps the last one.
        public static void Show(Sprite art)
        {
            if (art == null || art.texture == null || art.texture == source) return;
            source = art.texture;
            Make();
        }

        static void Make()
        {
            Release(ref blurred);
            try { blurred = Kit.Blur(source, "rf page backdrop"); } catch (Exception e) { Plugin.Log.LogWarning("[Backdrop] " + e.Message); blurred = null; }
        }

        // The current picture; made again if the graphics device dropped it (switching to full screen can).
        internal static RenderTexture Current { get { if (blurred != null && !blurred.IsCreated()) { if (source != null) Make(); else Release(ref blurred); } return blurred; } }

        static void Release(ref RenderTexture rt) { if (rt == null) return; rt.Release(); UnityEngine.Object.Destroy(rt); rt = null; }

        // Behind a full-screen page, over its solid Background fill.
        public static void Page(Transform root)
        {
            var go = Kit.Place(Kit.Child("Backdrop Picture", root), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var raw = go.AddComponent<RawImage>(); raw.raycastTarget = false; raw.color = Theme.White(Tokens.Depth.BackdropPicture); raw.enabled = false;
            go.AddComponent<KitPagePicture>().Raw = raw;
            var ed = Kit.Place(Kit.Child("Backdrop Edges", root), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var ei = ed.AddComponent<RawImage>(); ei.texture = Edges(); ei.raycastTarget = false; ei.color = Theme.Shadow(Tokens.Depth.BackdropEdge);
        }

        static Texture2D Edges()
        {
            if (edges != null) return edges;
            const int n = 64;
            edges = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    edges.SetPixel(x, y, Theme.White(DepthModel.Smooth((Mathf.Sqrt(dx * dx + dy * dy) - 0.45f) / 0.97f)));    // clear middle, full in the corners
                }
            edges.Apply();
            return edges;
        }

        // ---------- windows ----------
        // The frame being captured: the focus outline and prompts (IMGUI) stay out of it.
        public static int CaptureFrame = -1;
        static bool lookedUp;
        static System.Reflection.MethodInfo capture;

        // The window is still invisible (alpha 0) on the frame it opens, so the end of that frame shows what it will cover.
        public static IEnumerator Window(KitScreen s, RawImage into)
        {
            CaptureFrame = Time.frameCount;
            yield return new WaitForEndOfFrame();
            if (!s.IsOpen || into == null) yield break;
            RenderTexture full = null;
            try
            {
                if (!lookedUp)
                {
                    lookedUp = true;    // the module is not among the build references (as in ReviewShots)
                    capture = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule")?.GetMethod("CaptureScreenshotIntoRenderTexture", new[] { typeof(RenderTexture) });
                    Plugin.Log.LogInfo(capture != null ? "[Backdrop] window blur ready" : "[Backdrop] no screen capture: windows only dim what is behind");
                }
                if (capture == null) yield break;
                full = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                capture.Invoke(null, new object[] { full });
                var old = into.texture as RenderTexture;
                into.texture = Kit.Blur(full, "rf window backdrop");
                Release(ref old);
                into.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);    // Direct3D and Metal hand it over upside down
                into.enabled = true;
            }
            catch (Exception e) { capture = null; Plugin.Log.LogWarning("[Backdrop] window blur off: " + e.Message); }
            finally { if (full != null) RenderTexture.ReleaseTemporary(full); }
        }
    }

    // Shows the shared picture filling the page, cropped to keep its shape.
    internal class KitPagePicture : MonoBehaviour
    {
        public RawImage Raw;
        float shape;

        void LateUpdate()
        {
            var t = KitBackdrop.Current;
            if (Raw.texture != t) { Raw.texture = t; Raw.enabled = t != null; shape = 0f; }
            if (t == null) return;
            var r = Raw.rectTransform.rect;
            if (r.height < 1f || Mathf.Approximately(shape, r.width / r.height)) return;
            shape = r.width / r.height;
            float art = (float)t.width / t.height, w = Mathf.Min(1f, shape / art), h = Mathf.Min(1f, art / shape);
            Raw.uvRect = new Rect((1f - w) / 2f, (1f - h) / 2f, w, h);
        }
    }
}
