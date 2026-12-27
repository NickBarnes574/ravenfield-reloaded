// General interface icons (UI Kit 2.0, UX-03a): Lucide outline icons pinned in assets/icons/icons.json, rendered
// once at build time to white 128 px PNGs (tools/gen_icons.py) and embedded as icons.<id>.png. Loaded on first use
// through the same embedded-texture loader and cache as the controller glyphs (Glyphs.Resource: mipmapped,
// trilinear, so one source size serves 16-64 px icons), and tinted with Theme colors. Controller button glyphs stay
// in Glyphs; these are never used for buttons. An unknown id gives null and callers show their text instead.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class Icons
    {
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly HashSet<string> missing = new HashSet<string>();

        public static Sprite Get(string id)
        {
            id = TacticalArt.Resolve(id);   // stable Reloaded ids (loadout.*, vehicle.*) -> Lucide Tactical 2.0 art
            if (string.IsNullOrEmpty(id) || missing.Contains(id)) return null;
            Sprite s;
            if (sprites.TryGetValue(id, out s) && s != null) return s;
            var t = Glyphs.Resource("icons." + id + ".png");
            if (t == null) { missing.Add(id); Plugin.Log.LogWarning("[Icons] no icon '" + id + "' (text fallback)"); return null; }
            s = Kit.Sprite(t);
            s.name = "rf_icon_" + id;
            sprites[id] = s;
            return s;
        }

        public static bool Has(string id) => Get(id) != null;

        // The texture behind an icon, for IMGUI overlays (reticles, world markers). Null when there is no art.
        public static Texture2D Tex(string id)
        {
            var s = Get(id);
            return s != null ? s.texture : null;
        }

        // A size x size icon under parent, tinted. With no art for the id, a Text with fallback (or nothing) instead;
        // either way the returned object has a LayoutElement sized for rows.
        public static GameObject Make(Transform parent, string id, float size, Color tint, string fallback = null)
        {
            var go = Kit.Child("RF Icon " + id, parent);
            var le = go.AddComponent<LayoutElement>();
            var sp = Get(id);
            if (sp != null)
            {
                var img = go.AddComponent<Image>();
                img.sprite = sp; img.color = tint; img.raycastTarget = false; img.preserveAspect = true;
                le.preferredWidth = le.minWidth = size; le.preferredHeight = le.minHeight = size;
                ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
            }
            else if (!string.IsNullOrEmpty(fallback))
            {
                var t = Kit.Txt(go, fallback, Tokens.TypeScale.Secondary, FontStyle.Bold, tint, TextAnchor.MiddleCenter);
                le.preferredWidth = t.preferredWidth; le.preferredHeight = size;
            }
            else go.SetActive(false);
            return go;
        }

        // Places an icon at a fixed spot (anchors/offsets as Kit.Fill) for hand-laid rows.
        public static Image Place(Transform parent, string id, Vector2 anchor, Vector2 pos, float size, Color tint)
        {
            var sp = Get(id);
            if (sp == null) return null;
            var go = Kit.Child("RF Icon " + id, parent);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(size, size);
            var img = go.AddComponent<Image>();
            img.sprite = sp; img.color = tint; img.raycastTarget = false; img.preserveAspect = true;
            return img;
        }
    }
}
