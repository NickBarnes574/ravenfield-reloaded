using System;
using RavenfieldController;

// 0.85.20.84: opening a folder in the player's file manager, and reloading the menu music when its folder changes.
static class FolderTests
{
    public static int Run()
    {
        int run = 0, failed = 0;
        Action<object, object, string> eq = (w, g, what) => { run++; if (!Equals(w, g)) { failed++; Console.WriteLine("FAIL Folder " + what + ": want " + w + " got " + g); } };

        eq(false, FolderModel.Script.Contains("\""), "script is safe inside one double-quoted argument");
        eq("explorer.exe", FolderModel.Command(FolderHost.Windows, "C:/a b/Music")[0], "Windows program");
        eq("\"C:\\a b\\Music\"", FolderModel.Command(FolderHost.Windows, "C:/a b/Music/")[1], "Windows path");
        eq("\"/a b/Music\"", FolderModel.Command(FolderHost.Mac, "/a b/Music")[1], "Mac path");
        eq("start.exe", FolderModel.Command(FolderHost.Wine, "/a")[0], "Proton goes through start");
        eq(true, FolderModel.Command(FolderHost.Wine, "/a b")[1].StartsWith("/unix /bin/sh -c \"") && FolderModel.Command(FolderHost.Wine, "/a b")[1].EndsWith("\" sh \"/a b\""), "Proton arguments");
        eq("/bin/sh", FolderModel.Command(FolderHost.Linux, "/a")[0], "Linux program");

        eq(true, MenuMusicModel.IsTrack("a/Song.MP3") && MenuMusicModel.IsTrack("x.ogg") && MenuMusicModel.IsTrack("x.wav"), "music files");
        eq(false, MenuMusicModel.IsTrack("README.txt") || MenuMusicModel.IsTrack("song.ogg.part") || MenuMusicModel.IsTrack(null), "other files");
        eq("Built-in track|1 track|3 tracks", MenuMusicModel.Label(0) + "|" + MenuMusicModel.Label(1) + "|" + MenuMusicModel.Label(3), "row value");

        var watch = new FolderWatch();
        eq(true, watch.Look("a"), "first look loads at once");
        eq(false, watch.Look("a"), "no change");
        eq(false, watch.Look("ab"), "changed: wait, it may still be copying");
        eq(false, watch.Look("abc"), "still copying");
        eq(true, watch.Look("abc"), "held still: load");
        eq(false, watch.Look("abc"), "loaded once");
        eq(false, watch.Look(""), "emptied: wait");
        eq(true, watch.Look(""), "emptied: load (back to the original music)");
        eq(false, watch.Look("x"), "back and forth");
        eq(false, watch.Look(""), "same as loaded again");

        Console.WriteLine("FolderTests: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
