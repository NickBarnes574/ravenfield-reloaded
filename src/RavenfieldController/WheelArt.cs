// UX-05c 0.85.1.3 (Nick 14 Dec "the black boxes should be fixed"): the game's 2D weapon pictures carry an opaque
// black background, which drew as black boxes on the wheel (worst on the orange chosen slot). This keys that
// background out once per picture: a GPU copy (works for non-readable textures), near-black pixels made
// transparent by WheelModel.KeyAlpha, cached by sprite. Only the wheel uses it; the equipment list keeps the art as is.
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal static class WheelArt
    {
        const int MaxWidth = 256, MaxCached = 64;
        static readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();

        // The keyed picture (whole texture = the sprite's rect), or null if it can't be made (caller draws the sprite).
        public static Texture2D Keyed(Sprite sp)
        {
            if (sp == null || sp.texture == null) return null;
            int id = sp.GetInstanceID();
            Texture2D t;
            if (cache.TryGetValue(id, out t)) return t;
            if (cache.Count >= MaxCached) { foreach (var v in cache.Values) if (v != null) Object.Destroy(v); cache.Clear(); }
            t = Make(sp);
            cache[id] = t;
            return t;
        }

        static Texture2D Make(Sprite sp)
        {
            RenderTexture rt = null;
            var prev = RenderTexture.active;
            try
            {
                var src = sp.texture; var tr = sp.textureRect;
                int w = Mathf.Max(1, Mathf.Min(MaxWidth, Mathf.RoundToInt(tr.width)));
                int h = Mathf.Max(1, Mathf.RoundToInt(tr.height * w / Mathf.Max(1f, tr.width)));
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                // Copy just the sprite's rect (atlas-safe): scale + offset in UV space.
                var scale = new Vector2(tr.width / src.width, tr.height / src.height);
                var offset = new Vector2(tr.x / src.width, tr.y / src.height);
                Graphics.Blit(src, rt, scale, offset);
                RenderTexture.active = rt;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                var px = t.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    float a = WheelModel.KeyAlpha(c.r / 255f, c.g / 255f, c.b / 255f) * (c.a / 255f);
                    px[i] = new Color32(c.r, c.g, c.b, (byte)(a * 255f));
                }
                // 0.85.1.5: crop to the picture (the game's art has wide empty margins, so guns drew tiny).
                int x0 = w, y0 = h, x1 = -1, y1 = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (px[y * w + x].a > 25) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                if (x1 < 0) { t.SetPixels32(px); t.Apply(false, true); return t; }
                x0 = Mathf.Max(0, x0 - 2); y0 = Mathf.Max(0, y0 - 2); x1 = Mathf.Min(w - 1, x1 + 2); y1 = Mathf.Min(h - 1, y1 + 2);
                int cw = x1 - x0 + 1, ch = y1 - y0 + 1;
                var crop = new Color32[cw * ch];
                for (int y = 0; y < ch; y++) System.Array.Copy(px, (y0 + y) * w + x0, crop, y * cw, cw);
                Object.Destroy(t);
                var c2 = new Texture2D(cw, ch, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                c2.SetPixels32(crop); c2.Apply(false, true);
                return c2;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Wheel] art key failed: " + e.Message); return null; }
            finally { RenderTexture.active = prev; if (rt != null) RenderTexture.ReleaseTemporary(rt); }
        }
    }
}
