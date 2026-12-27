// The title font (Barlow Condensed SemiBold, approved by Nick 27 Dec 2026): screen and panel titles, tabs, buttons and big
// numbers. Everything else is Roboto. Unity's Text gets no letters from new Font(path), only from a font asset, so the font
// is embedded as a small asset bundle (tools/make_font_bundle.py); if that fails, titles stay bold Roboto as before.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class TitleFont
    {
        static Font font;
        static bool tried;

        public static Font Get
        {
            get
            {
                if (tried) return font;
                tried = true;
                try { font = Load(); } catch (Exception e) { Plugin.Log.LogWarning("[Font] title font: " + e.Message); font = null; }
                Plugin.Log.LogInfo(font != null ? "[Font] title font ready" : "[Font] no title font, titles stay in Roboto");
                return font;
            }
        }

        static Font Load()
        {
            byte[] data;
            using (var s = typeof(TitleFont).Assembly.GetManifestResourceStream("fonts.title-font.bundle"))
            {
                if (s == null) { Plugin.Log.LogWarning("[Font] title font: not in this build"); return null; }
                var ms = new MemoryStream(); s.CopyTo(ms); data = ms.ToArray();
            }
            var bundle = AssetBundle.LoadFromMemory(data);
            if (bundle == null) { Plugin.Log.LogWarning("[Font] title font: the bundle doesn't load"); return null; }
            var f = bundle.LoadAsset<Font>("title-font");
            bundle.Unload(false);
            if (f == null) { Plugin.Log.LogWarning("[Font] title font: no font in the bundle"); return null; }
            var plain = Kit.Font;
            f.material.shader = plain != null && plain.material != null ? plain.material.shader : Shader.Find("GUI/Text Shader");
            CharacterInfo ci;
            f.RequestCharactersInTexture("AM0", Tokens.TypeScale.Display, FontStyle.Normal);
            bool letters = f.GetCharacterInfo('M', out ci, Tokens.TypeScale.Display, FontStyle.Normal) && ci.advance >= 5;
            if (!letters || f.material.mainTexture == null)    // without its letter sheet a text is drawn as white boxes
            {
                Plugin.Log.LogWarning("[Font] title font: " + (letters ? "no letter sheet" : "no letters"));
                return null;
            }
            f.hideFlags = f.material.hideFlags = f.material.mainTexture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return f;
        }

        // The size a text of this token size is drawn at. For code that sets a title's size or best-fit limits itself.
        public static int Size(int token) => Get != null ? TitleModel.Size(token) : token;

        // Makes a text a title. Its current size is the token size it keeps when it has to fall back to Roboto.
        public static void Apply(Text t)
        {
            if (t == null || Get == null || t.GetComponent<KitTitleText>() != null) return;
            t.gameObject.AddComponent<KitTitleText>().Begin(t);
        }
    }

    // Keeps a title in the title font, or in Roboto while its text has letters the title font lacks.
    internal class KitTitleText : MonoBehaviour
    {
        Text t;
        Font plain;
        FontStyle plainStyle;
        int plainSize;
        string seen;
        public bool On { get; private set; }

        public void Begin(Text text)
        {
            t = text; plain = t.font; plainStyle = t.fontStyle; plainSize = t.fontSize;
            seen = t.text;
            Use(TitleModel.Covers(seen));
        }

        public void Use(bool title)
        {
            if (t == null || title == On) return;
            On = title;
            t.font = title ? TitleFont.Get : plain;
            t.fontStyle = title ? FontStyle.Normal : plainStyle;    // the file is the SemiBold weight; bold on top would smear it
            t.fontSize = title ? TitleModel.Size(plainSize) : plainSize;
        }

        void LateUpdate()
        {
            if (t == null || ReferenceEquals(t.text, seen)) return;
            seen = t.text;
            if (GetComponent<KitFitLabel>() == null) Use(TitleModel.Covers(seen));    // KitFitLabel decides for the labels it fits
        }
    }
}
