// Pure part of the user's own artwork: which file names are looked for in BepInEx/Reloaded/Images.
using System.Collections.Generic;
using System.IO;

namespace RavenfieldController
{
    internal enum ArtSlot { Splash, InstantAction, ServiceRecord, MapLists }

    internal static class CustomArt
    {
        public static readonly string[] Extensions = { ".png", ".jpg", ".jpeg" };

        public static string BaseName(ArtSlot s)
        {
            switch (s)
            {
                case ArtSlot.Splash: return "splash";
                case ArtSlot.InstantAction: return "instant-action";
                case ArtSlot.ServiceRecord: return "service-record";
                default: return "map-lists";
            }
        }

        // Files to try, in order. The splash also accepts the pre-v0.52.1 location (Reloaded/splash.png).
        public static List<string> Candidates(string reloadedFolder, ArtSlot s)
        {
            var r = new List<string>();
            string images = Path.Combine(reloadedFolder, "Images");
            foreach (var e in Extensions) r.Add(Path.Combine(images, BaseName(s) + e));
            if (s == ArtSlot.Splash)
                foreach (var e in Extensions) r.Add(Path.Combine(reloadedFolder, "splash" + e));
            return r;
        }

        // Optional BepInEx/Reloaded/Images/Splash/ folder (Nick 2026-12-08): one picture picked at random per launch.
        // Returns null when the folder has no pictures (then splash.png, then the built-in art). roll = any int.
        public static string PickSplash(IList<string> files, int roll)
        {
            var ok = new List<string>();
            if (files != null)
                foreach (var f in files)
                {
                    string ext = (Path.GetExtension(f) ?? "").ToLowerInvariant();
                    if (System.Array.IndexOf(Extensions, ext) >= 0) ok.Add(f);
                }
            if (ok.Count == 0) return null;
            ok.Sort(System.StringComparer.OrdinalIgnoreCase);
            int i = roll % ok.Count; if (i < 0) i += ok.Count;
            return ok[i];
        }

        // One of our own pictures, never the one shown last time (Nick 27 Dec: "so that it's not always the same"). roll = any int.
        public static string PickNext(IEnumerable<string> names, string last, int roll)
        {
            var l = new List<string>(names);
            l.Sort(System.StringComparer.Ordinal);
            if (l.Count > 1) l.Remove(last);
            if (l.Count == 0) return null;
            int i = roll % l.Count; if (i < 0) i += l.Count;
            return l[i];
        }

        // The pictures that follow it while content loads: every other one once, in random order, and it last. Then again from the start.
        public static List<string> After(IEnumerable<string> names, string first, System.Random r)
        {
            var l = new List<string>(names);
            l.Sort(System.StringComparer.Ordinal);
            l.Remove(first);
            for (int i = l.Count - 1; i > 0; i--) { int k = r.Next(i + 1); var t = l[i]; l[i] = l[k]; l[k] = t; }
            if (l.Count > 0 && first != null) l.Add(first);
            return l;
        }

        // An empty file is no picture: the built-in one shows (the same as deleting it).
        public const int SmallestPicture = 64;

        public const string Readme =
            "Put your own pictures here to replace the built-in ones (PNG or JPG):\r\n\r\n" +
            "  splash.png          startup splash screen\r\n" +
            "  Splash/             optional folder: one of its pictures is picked at random each launch\r\n" +
            "  instant-action.png  PLAY tab, Instant Action card\r\n" +
            "  service-record.png  PLAY tab, Service Record card\r\n" +
            "  map-lists.png       PLAY tab, Map Lists card\r\n\r\n" +
            "Use exactly these names (.jpg or .jpeg also work). Pictures are cropped to fill, so a\r\n" +
            "wide 16:9 image works best for the splash and a tall one for the cards (about 3:4).\r\n" +
            "Changes show the next time the PLAY tab opens; the splash shows at the next start.\r\n" +
            "Delete a file to get the default back. The splash and the loading screen then change every start.\r\n";
    }
}
