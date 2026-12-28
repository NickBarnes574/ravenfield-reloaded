// Pure parts of opening a folder in the player's file manager and of watching the menu music folder.
using System;
using System.IO;
using System.Linq;

namespace RavenfieldController
{
    internal enum FolderHost { Windows, Wine, Mac, Linux }

    internal static class FolderModel
    {
        // Asks the desktop's own file manager over D-Bus (works from inside Steam's container, where the
        // launcher programs are often missing), then xdg-open. readlink turns Proton's "s:" drive link into
        // the real path. No double quotes in here: the whole script is one double-quoted argument, on
        // Windows (Wine) and in Mono's own parser. $q is a single quote for gdbus. IFS= and set -f keep paths with spaces in one piece.
        internal const string Script =
            "set -f; IFS=; unset LD_PRELOAD LD_LIBRARY_PATH; d=$(readlink -f -- $1); " +
            "u=file://$(printf %s $d | sed 's/%/%25/g; s/ /%20/g; s/#/%23/g; s/?/%3F/g; s/,/%2C/g'); q=$(printf %b '\\047'); " +
            "dbus-send --session --print-reply --reply-timeout=5000 --dest=org.freedesktop.FileManager1 /org/freedesktop/FileManager1 org.freedesktop.FileManager1.ShowFolders array:string:$u string: || " +
            "gdbus call --session --timeout 5 --dest org.freedesktop.FileManager1 --object-path /org/freedesktop/FileManager1 --method org.freedesktop.FileManager1.ShowFolders [$q$u$q] $q$q || " +
            "xdg-open $d";

        // Program and arguments. For Wine and Linux the path is the Unix one.
        public static string[] Command(FolderHost host, string path)
        {
            switch (host)
            {
                case FolderHost.Windows: return new[] { "explorer.exe", "\"" + path.Replace('/', '\\').TrimEnd('\\') + "\"" };
                case FolderHost.Mac: return new[] { "/usr/bin/open", "\"" + path + "\"" };
                case FolderHost.Wine: return new[] { "start.exe", "/unix /bin/sh -c \"" + Script + "\" sh \"" + path + "\"" };
                default: return new[] { "/bin/sh", "-c \"" + Script + "\" sh \"" + path + "\"" };
            }
        }
    }

    internal static class MenuMusicModel
    {
        static readonly string[] Types = { ".ogg", ".wav", ".mp3" };

        public static bool IsTrack(string file) => Types.Contains(Path.GetExtension(file ?? "").ToLowerInvariant());

        public static string Label(int tracks) => tracks <= 0 ? "Built-in track" : tracks == 1 ? "1 track" : tracks + " tracks";
    }

    // Says when the music folder has to be loaded again: its files changed and then held still for one more
    // look, so a file that is still being copied isn't read half done. The first look loads at once.
    internal sealed class FolderWatch
    {
        string last, loaded;

        public bool Look(string signature)
        {
            bool first = last == null, still = last == signature;
            last = signature;
            if (signature == loaded || !(first || still)) return false;
            loaded = signature;
            return true;
        }
    }
}
