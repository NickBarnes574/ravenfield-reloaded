// Custom artwork file names (CustomImagesCore.cs).
using System;
using System.IO;
using RavenfieldController;

static class ArtTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        string root = Path.Combine("R", "Reloaded"), img = Path.Combine(root, "Images");
        var ia = CustomArt.Candidates(root, ArtSlot.InstantAction);
        Eq("3", ia.Count.ToString(), "card has png/jpg/jpeg");
        Eq(Path.Combine(img, "instant-action.png"), ia[0], "png first");
        Eq(Path.Combine(img, "map-lists.jpg"), CustomArt.Candidates(root, ArtSlot.MapLists)[1], "map lists jpg");
        Eq(Path.Combine(img, "campaign.jpeg"), CustomArt.Candidates(root, ArtSlot.Campaign)[2], "campaign jpeg");
        var sp = CustomArt.Candidates(root, ArtSlot.Splash);
        Eq("6", sp.Count.ToString(), "splash also checks the old folder");
        Eq(Path.Combine(img, "splash.png"), sp[0], "Images folder wins");
        Eq(Path.Combine(root, "splash.png"), sp[3], "old splash location still works");
        foreach (ArtSlot s in Enum.GetValues(typeof(ArtSlot)))
            Eq("True", CustomArt.Readme.Contains(CustomArt.BaseName(s) + ".png").ToString(), "README names " + s);
        Console.WriteLine("Art: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
