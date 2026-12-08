// Settings > ABOUT and the problem report (v0.66.0, board Safe 1; SDL bar, board Safe 5). Pure: Diagnostics.cs
// reads the facts from the game, BepInEx and SDL; this decides the words.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RavenfieldController
{
    public class AboutFacts
    {
        public string Version = "", Os = "", BepInEx = "", SdlVersion = "", SdlError = "", SdlFrom = "";
        public string PadName = "", PadType = "", LogPath = "", PlayerLog = "", ConfigPath = "";
        public int GameBuild = -1;
        public bool GameBeta, SdlOk, PadConnected;
        public int ModsOn = -1, ContentFiles = -1;
        public float LoadSeconds = -1f;
        public List<string> Mods = new List<string>();
        public List<string> Problems = new List<string>();
    }

    public static class AboutModel
    {
        public const int MaxProblems = 20;

        public static string GameLine(AboutFacts f) => f.GameBuild >= 0 ? "Build " + f.GameBuild + (f.GameBeta ? "  ·  beta branch" : "") : "Unknown";

        public static string SystemLine(AboutFacts f)
            => (string.IsNullOrEmpty(f.Os) ? "Unknown system" : f.Os) + (string.IsNullOrEmpty(f.BepInEx) ? "" : "  ·  BepInEx " + f.BepInEx);

        public static string SdlLine(AboutFacts f) => f.SdlOk ? "SDL " + f.SdlVersion + "  ·  working" : "Not working";

        public static string PadsLine(AboutFacts f)
        {
            if (!f.SdlOk) return "Can't be read without SDL2";
            if (!f.PadConnected) return "None connected";
            return (string.IsNullOrEmpty(f.PadName) ? "Controller" : f.PadName) + "  ·  in use";
        }

        public static string ModsLine(AboutFacts f)
        {
            if (f.ModsOn < 0) return "Not loaded yet";
            string s = f.ModsOn + (f.ContentFiles >= 0 ? "  ·  " + f.ContentFiles + (f.ContentFiles == 1 ? " file" : " files") : "");
            if (f.LoadSeconds >= 0f) s += "  ·  loaded in " + Seconds(f.LoadSeconds);
            return s;
        }

        public static string Seconds(float s) => s.ToString("0.0", CultureInfo.InvariantCulture) + " s";

        public static string SdlHelp(AboutFacts f)
            => f.SdlOk ? "Reloaded reads your controller through SDL2" + (string.IsNullOrEmpty(f.SdlFrom) ? "." : ", loaded from " + f.SdlFrom + ".")
                       : "Without SDL2, controllers can't be read; mouse and keyboard still work. Reinstalling the zip for your system puts it back." + (string.IsNullOrEmpty(f.SdlError) ? "" : "\n\n" + f.SdlError);

        // Keeps the last MaxProblems warnings and errors, one line each.
        public static void AddProblem(List<string> list, string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            line = line.Replace("\r", " ").Replace("\n", " ").Trim();
            if (line.Length > 300) line = line.Substring(0, 300) + "...";
            list.Add(line);
            while (list.Count > MaxProblems) list.RemoveAt(0);
        }

        // Plain text for whoever is helping: everything the ABOUT page shows, the mods that are on and the
        // last warnings and errors. No personal data beyond what's on the page (paths include the user folder).
        public static string Report(AboutFacts f, DateTime when)
        {
            var b = new StringBuilder();
            b.AppendLine("Ravenfield: Reloaded problem report  ·  " + when.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            b.AppendLine("Reloaded: " + f.Version);
            b.AppendLine("Game: " + GameLine(f));
            b.AppendLine("System: " + SystemLine(f));
            b.AppendLine("Controller support: " + SdlLine(f) + (f.SdlOk ? "" : "  (" + f.SdlError + ")"));
            b.AppendLine("Controller: " + PadsLine(f) + (f.PadConnected && f.PadType.Length > 0 ? "  [" + f.PadType + "]" : ""));
            b.AppendLine("Mods on: " + ModsLine(f));
            foreach (var m in f.Mods) b.AppendLine("  - " + m);
            b.AppendLine("Log: " + f.LogPath);
            if (f.PlayerLog.Length > 0) b.AppendLine("Game log: " + f.PlayerLog);
            b.AppendLine("Recent warnings and errors (" + f.Problems.Count + "):");
            if (f.Problems.Count == 0) b.AppendLine("  none");
            foreach (var p in f.Problems) b.AppendLine("  " + p);
            return b.ToString();
        }

        // Home bar (board Safe 5): only when SDL didn't load, until dismissed for this session.
        public static bool ShowSdlBar(bool sdlOk, bool dismissed) => !sdlOk && !dismissed;
        public const string SdlBarTitle = "Controller support is off";
        public const string SdlBarText = "SDL2 wasn't found, so pads can't be read. Mouse and keyboard still work. Reinstalling the zip for your system fixes it.";
    }
}
