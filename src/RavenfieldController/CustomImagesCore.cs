// Pure part of the user's own artwork: which file names are looked for in BepInEx/Reloaded/Images.
using System.Collections.Generic;
using System.IO;

namespace RavenfieldController
{
    internal enum ArtSlot { Splash, InstantAction, MapLists, Campaign }

    internal static class CustomArt
    {
        public static readonly string[] Extensions = { ".png", ".jpg", ".jpeg" };

        public static string BaseName(ArtSlot s)
        {
            switch (s)
            {
                case ArtSlot.Splash: return "splash";
                case ArtSlot.InstantAction: return "instant-action";
                case ArtSlot.MapLists: return "map-lists";
                default: return "campaign";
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

        public const string Readme =
            "Put your own pictures here to replace the built-in ones (PNG or JPG):\r\n\r\n" +
            "  splash.png          startup splash screen\r\n" +
            "  instant-action.png  PLAY tab, Instant Action card\r\n" +
            "  map-lists.png       PLAY tab, Map Lists card\r\n" +
            "  campaign.png        PLAY tab, Campaign card\r\n\r\n" +
            "Use exactly these names (.jpg or .jpeg also work). Pictures are cropped to fill, so a\r\n" +
            "wide 16:9 image works best for the splash and a tall one for the cards (about 3:4).\r\n" +
            "Changes show the next time the PLAY tab opens; the splash shows at the next start.\r\n" +
            "Delete a file to get the default back.\r\n";
    }
}
