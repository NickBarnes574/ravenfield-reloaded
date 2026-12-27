// Custom artwork file names (CustomImagesCore.cs).
using System;
using System.IO;
using System.Collections.Generic;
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
        Eq(Path.Combine(img, "instant-action.jpeg"), ia[2], "jpeg last");
        var sp = CustomArt.Candidates(root, ArtSlot.Splash);
        Eq("6", sp.Count.ToString(), "splash also checks the old folder");
        Eq(Path.Combine(img, "splash.png"), sp[0], "Images folder wins");
        Eq(Path.Combine(root, "splash.png"), sp[3], "old splash location still works");
        foreach (ArtSlot s in Enum.GetValues(typeof(ArtSlot)))
            Eq("True", CustomArt.Readme.Contains(CustomArt.BaseName(s) + ".png").ToString(), "README names " + s);
        Eq(null, CustomArt.PickSplash(new List<string> { "a.txt", "b.gif" }, 3), "no pictures in Splash/");
        Eq(null, CustomArt.PickSplash(null, 0), "no folder");
        var own = new[] { "c", "a", "b" };
        for (int r = -4; r < 9; r++) foreach (var last in own) Eq("False", (CustomArt.PickNext(own, last, r) == last).ToString(), "never the same twice");
        Eq("a", CustomArt.PickNext(own, "", 0), "first start"); Eq("c", CustomArt.PickNext(own, "gone", 2), "last one no longer exists");
        Eq("only", CustomArt.PickNext(new[] { "only" }, "only", 5), "one picture"); Eq(null, CustomArt.PickNext(new string[0], "a", 1), "no pictures");
        var spl = new List<string> { "c.JPG", "a.png", "readme.txt", "b.jpeg" };
        Eq("a.png", CustomArt.PickSplash(spl, 0), "sorted pick 0");
        Eq("b.jpeg", CustomArt.PickSplash(spl, 1), "sorted pick 1");
        Eq("c.JPG", CustomArt.PickSplash(spl, 5), "wraps, upper-case extension");
        Eq("c.JPG", CustomArt.PickSplash(spl, -1), "negative roll");
        Console.WriteLine("Art: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
