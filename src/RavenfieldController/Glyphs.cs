// Button prompt graphics (Xbox or PlayStation, by the connected controller) and controller line art,
// embedded in the DLL. Button art: "UI Elements" by Arks @ScissorMarks (arks.itch.io).
// Controller line art: Gamepad Line Art Pack (CC0).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Glyphs
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static MethodInfo loadImage;
        static bool lookedUp;

        static string Type => Plugin.Pad != null ? Plugin.Pad.TypeName ?? "" : "";
        public static bool PlayStation => Type.StartsWith("PS");
        // Prompt art family: the device prompts show (a forced gallery preview included); keyboard keeps the pad's art
        // for the few pad pictures still drawn then (controller layout).
        public static string Family => Device == PromptDevice.PlayStation ? "ps" : Device == PromptDevice.Xbox ? "xbox" : PlayStation ? "ps" : "xbox";
        // What prompts show right now: keyboard keycaps after mouse/keyboard input, else the pad's family.
        // Gallery preview override (null = follow the real device).
        public static PromptDevice? ForceDevice;
        public static PromptDevice Device => ForceDevice ?? AutoDevice;
        static PromptDevice AutoDevice => !UiInput.UsingPad ? PromptDevice.Keyboard : PlayStation ? PromptDevice.PlayStation : PromptDevice.Xbox;
        public static string PadName => Type == "PS5" ? "ps5" : PlayStation ? "ps4" : "xbox";

        public static Texture2D FromBytes(byte[] data)
        {
            try
            {
                if (!lookedUp)
                {
                    lookedUp = true;
                    var ic = System.Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                    loadImage = ic?.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });
                }
                if (loadImage == null) return null;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                return (bool)loadImage.Invoke(null, new object[] { t, data }) ? t : null;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Image load failed: " + e.Message); return null; }
        }

        static Texture2D Load(string res)
        {
            if (cache.TryGetValue(res, out var t)) return t;
            t = null;
            try
            {
                if (!lookedUp)
                {
                    lookedUp = true;
                    var ic = System.Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                    loadImage = ic?.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });
                }
                using (var s = typeof(Glyphs).Assembly.GetManifestResourceStream(res))
                {
                    if (s != null && loadImage != null)
                    {
                        var ms = new MemoryStream();
                        s.CopyTo(ms);
                        t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                        loadImage.Invoke(null, new object[] { t, ms.ToArray() });
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Glyph load failed (" + res + "): " + e.Message); t = null; }
            cache[res] = t;
            return t;
        }

        // key: A B X Y LB RB LT RT LS RS L3 R3 View Start DUp DDown DLeft DRight DLR DAll
        public static Texture2D Get(string key) => Load("glyphs." + Family + "." + key + ".png");
        public static Texture2D Resource(string name) => Load(name);
        // Not kept: the caller destroys it.
        public static Texture2D Once(string name) { var t = Load(name); cache.Remove(name); return t; }
        public static Texture2D PadArt() => Load("pads." + PadName + ".png");

        // Draws the glyph fitted in r. Returns false (draws nothing) if the art is missing.
        public static bool Draw(Rect r, string key, float alpha = 1f)
        {
            var t = Get(key);
            if (t == null) return false;
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true, 0, Theme.White(alpha), 0, 0);
            return true;
        }

        // Width a glyph takes at the given height (keeps the art's shape, e.g. wide bumpers).
        public static float Width(string key, float h)
        {
            var t = Get(key);
            return t == null ? h : h * t.width / Mathf.Max(1f, t.height);
        }

        // Image-space anchor points (pixels in the full line-art image) for each control.
        public static Dictionary<string, Vector2> Anchors()
        {
            switch (PadName)
            {
                case "ps5": return new Dictionary<string, Vector2> {
                    ["LT"] = new Vector2(150, 44), ["LB"] = new Vector2(205, 30), ["View"] = new Vector2(288, 95), ["LS"] = new Vector2(352, 318),
                    ["L3"] = new Vector2(352, 372), ["DUp"] = new Vector2(207, 132), ["DLR"] = new Vector2(152, 185), ["DDown"] = new Vector2(207, 238),
                    ["RT"] = new Vector2(874, 44), ["RB"] = new Vector2(815, 30), ["Start"] = new Vector2(737, 95), ["Y"] = new Vector2(816, 125),
                    ["X"] = new Vector2(760, 185), ["B"] = new Vector2(877, 185), ["A"] = new Vector2(816, 245), ["RS"] = new Vector2(668, 318),
                    ["R3"] = new Vector2(668, 372) };
                case "ps4": return new Dictionary<string, Vector2> {
                    ["LT"] = new Vector2(160, 38), ["LB"] = new Vector2(210, 25), ["View"] = new Vector2(311, 92), ["LS"] = new Vector2(357, 315),
                    ["L3"] = new Vector2(357, 368), ["DUp"] = new Vector2(198, 138), ["DLR"] = new Vector2(146, 190), ["DDown"] = new Vector2(198, 240),
                    ["RT"] = new Vector2(864, 38), ["RB"] = new Vector2(812, 25), ["Start"] = new Vector2(716, 92), ["Y"] = new Vector2(823, 122),
                    ["X"] = new Vector2(757, 188), ["B"] = new Vector2(889, 188), ["A"] = new Vector2(823, 254), ["RS"] = new Vector2(667, 315),
                    ["R3"] = new Vector2(667, 368) };
                default: return new Dictionary<string, Vector2> {
                    ["LT"] = new Vector2(185, 70), ["LB"] = new Vector2(255, 38), ["View"] = new Vector2(449, 213), ["LS"] = new Vector2(243, 210),
                    ["L3"] = new Vector2(243, 266), ["DUp"] = new Vector2(373, 316), ["DLR"] = new Vector2(316, 370), ["DDown"] = new Vector2(373, 426),
                    ["RT"] = new Vector2(839, 70), ["RB"] = new Vector2(765, 38), ["Start"] = new Vector2(576, 213), ["Y"] = new Vector2(771, 153),
                    ["X"] = new Vector2(704, 221), ["B"] = new Vector2(839, 221), ["A"] = new Vector2(771, 287), ["RS"] = new Vector2(643, 370),
                    ["R3"] = new Vector2(643, 428) };
            }
        }
    }
}
