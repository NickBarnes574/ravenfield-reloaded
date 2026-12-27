// The title font (Barlow Condensed SemiBold, approved by Nick 27 Dec 2026): screen and panel titles, tabs, buttons and big
// numbers. Everything else is Roboto. The font file is embedded and written to BepInEx/cache, because Unity loads a font
// only from disk; if that fails, titles stay bold Roboto as before.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class TitleFont
    {
        const string File = "BarlowCondensed-SemiBold.ttf";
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
            string dir = Path.Combine(BepInEx.Paths.CachePath, "RavenfieldReloaded"), path = Path.Combine(dir, File);
            byte[] data;
            using (var s = typeof(TitleFont).Assembly.GetManifestResourceStream("fonts." + File))
            {
                if (s == null) return null;
                var ms = new MemoryStream(); s.CopyTo(ms); data = ms.ToArray();
            }
            var have = new FileInfo(path);
            if (!have.Exists || have.Length != data.Length) { Directory.CreateDirectory(dir); System.IO.File.WriteAllBytes(path, data); }
            var f = new Font(path);
            // A font that did not load still gives a Font object; its letters then have no width.
            CharacterInfo ci;
            f.RequestCharactersInTexture("AM0", Tokens.TypeScale.Display, FontStyle.Normal);
            if (!f.GetCharacterInfo('M', out ci, Tokens.TypeScale.Display, FontStyle.Normal) || ci.advance < 5) { UnityEngine.Object.Destroy(f); return null; }
            UnityEngine.Object.DontDestroyOnLoad(f);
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
