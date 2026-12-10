// Startup and custom content loading screen rules (v0.61, boards Startup 1-5, plan https://claude.ai/artifact/H68Fxz93NFTiG6Ljb2cgQd).
// Pure: no Unity. Every number comes from the game's own loader (file sizes done / total, its workers' states);
// nothing is estimated or smoothed.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum StartupStage { Idle, Loading, Preparing, Problems, Done, GiveUp }

    internal class StartupFacts
    {
        public bool Enabled = true;
        public bool MenuUp;          // the game's main menu scene exists
        public bool ContentDone;     // ModManager.contentHasFinishedLoading
        public bool ProblemsPending; // the game opened its error or version dialog
        public bool ProblemsAcked;   // the player pressed Continue on ours
        public bool HomeOpen;        // our frontend has a screen up
        public bool FrontendOn = true;
        public float SinceProgress;  // seconds since any loader moved
        public float SinceContentDone = -1f;
        public bool Reload;          // a reload from the Mods page (v0.62.2), not the launch: no Home to wait for
    }

    internal class StartupProblem
    {
        public bool Error;
        public string Mod = "", Text = "";
    }

    internal static class StartupModel
    {
        public const float StallSeconds = 45f;   // no loader moved for this long: give the screen back to the game
        public const float PrepareSeconds = 10f; // content done but Home never came: stop waiting
        public const float FadeSeconds = 0.3f;
        public const float ReloadSettle = 0.3f;   // the game opens its problem dialogs just after content is done

        public static StartupStage Next(StartupFacts f)
        {
            if (!f.Enabled) return StartupStage.GiveUp;
            // v0.68.8 (co-op Gate B): a match can start right after a content reload (RavenM guest joining a running
            // match); the menu is gone before the settle time, so finish the overlay instead of covering the match.
            if (!f.MenuUp) return f.Reload && f.ContentDone ? StartupStage.Done : StartupStage.Idle;
            if (!f.ContentDone) return f.SinceProgress > StallSeconds ? StartupStage.GiveUp : StartupStage.Loading;
            if (f.ProblemsPending && !f.ProblemsAcked) return StartupStage.Problems;
            if (f.Reload) return f.SinceContentDone >= ReloadSettle ? StartupStage.Done : StartupStage.Preparing;
            if (f.HomeOpen || !f.FrontendOn) return StartupStage.Done;
            if (f.SinceContentDone > PrepareSeconds) return StartupStage.Done;
            return StartupStage.Preparing;
        }

        public static string Caption(StartupStage s) => Caption(s, false);
        public static string Caption(StartupStage s, bool reload)
        {
            switch (s)
            {
                case StartupStage.Loading: return reload ? "RELOADING CUSTOM CONTENT" : "LOADING CUSTOM CONTENT";
                case StartupStage.Preparing: return "PREPARING INTERFACE";
                case StartupStage.Problems: return "CUSTOM CONTENT LOADED";
                default: return "";
            }
        }

        // Whole percent from the game's byte counts; -1 = nothing measurable (no files, or not started).
        public static int Percent(long done, long total)
        {
            if (total <= 0 || done < 0) return -1;
            if (done >= total) return 100;
            return (int)(done * 100L / total);
        }

        public static string Size(long bytes)
        {
            double gb = bytes / 1e9;
            if (gb >= 1) return gb.ToString("0.0") + " GB";
            return Math.Round(bytes / 1e6).ToString("0") + " MB";
        }

        // "31 of 48 files  ·  2.1 of 3.3 GB" (the two sizes share the larger one's unit).
        public static string FactsLine(int filesDone, int filesTotal, long bytesDone, long bytesTotal)
        {
            if (filesTotal <= 0) return "";
            string files = filesDone + " of " + filesTotal + (filesTotal == 1 ? " file" : " files");
            if (bytesTotal <= 0) return files;
            string size;
            if (bytesTotal >= 1e9) size = (bytesDone / 1e9).ToString("0.0") + " of " + (bytesTotal / 1e9).ToString("0.0") + " GB";
            else size = Math.Round(bytesDone / 1e6).ToString("0") + " of " + Math.Round(bytesTotal / 1e6).ToString("0") + " MB";
            return files + "  ·  " + size;
        }

        // The game's LoadModWorker.State names, in words.
        public static string Friendly(string raw)
        {
            switch (raw)
            {
                case "Idle": return "Idle";
                case "AwaitDisk": return "Waiting for disk";
                case "ReadDisk": return "Reading from disk";
                case "AwaitLoadContent": return "Waiting to load";
                case "LoadContent": return "Loading assets";
                case "Failed": return "Failed";
                case "Success": return "Done";
                default: return raw ?? "";
            }
        }

        // Details panel (board Startup 3): "31 done  ·  13 waiting  ·  0 problems".
        public static string DetailCounts(int filesDone, int filesTotal, int problems)
        {
            int waiting = System.Math.Max(0, filesTotal - filesDone);
            return filesDone + " done  ·  " + waiting + " waiting  ·  " + problems + (problems == 1 ? " problem" : " problems");
        }

        // The raw state names, for troubleshooting (also in the BepInEx log).
        public static string RawLine(IList<string> states) => states == null || states.Count == 0 ? "" : "Raw state: " + string.Join(" / ", states);

        public static bool Busy(string raw) => raw == "ReadDisk" || raw == "LoadContent" || raw == "AwaitLoadContent" || raw == "AwaitDisk";

        // One line: what the most advanced busy loader is doing, and how many run at once.
        // states/mods are parallel lists, one per game loader.
        public static string Status(IList<string> states, IList<string> mods)
        {
            int busy = 0, pick = -1, rank = -1;
            for (int i = 0; i < states.Count; i++)
            {
                if (!Busy(states[i])) continue;
                busy++;
                int r = states[i] == "LoadContent" ? 3 : states[i] == "ReadDisk" ? 2 : states[i] == "AwaitLoadContent" ? 1 : 0;
                if (r > rank) { rank = r; pick = i; }
            }
            if (pick < 0) return "Starting";
            string mod = i2s(mods, pick);
            string what;
            switch (states[pick])
            {
                case "LoadContent": what = "Loading " + mod; break;
                case "ReadDisk": what = "Reading " + mod; break;
                case "AwaitLoadContent": what = "Preparing " + mod; break;
                default: what = "Waiting for disk"; break;
            }
            return busy > 1 ? what + "  ·  " + busy + " of " + states.Count + " loading at once" : what;
        }

        static string i2s(IList<string> l, int i) => i < l.Count && !string.IsNullOrEmpty(l[i]) ? l[i] : "content";

        // A mod's display name: its title, else the game's own description of it.
        public static string ModName(string title, string described)
        {
            if (!string.IsNullOrEmpty(title)) return title;
            return described ?? "";
        }

        // The game's error lines: "- <mod as the game prints it>: <message>", or a bare message.
        // knownMods: pairs of (how the game prints the mod, our display name).
        public static StartupProblem Parse(string line, IList<KeyValuePair<string, string>> knownMods)
        {
            var p = new StartupProblem();
            string s = (line ?? "").Trim();
            if (s.StartsWith("- ")) s = s.Substring(2);
            string best = null, name = null;
            if (knownMods != null)
                foreach (var m in knownMods)
                    if (!string.IsNullOrEmpty(m.Key) && s.StartsWith(m.Key + ":") && (best == null || m.Key.Length > best.Length)) { best = m.Key; name = m.Value; }
            if (best != null) { p.Mod = string.IsNullOrEmpty(name) ? best : name; s = s.Substring(best.Length + 1).Trim(); }
            else if (s.StartsWith("You are loading a lot of heavy mods")) p.Mod = "Memory";
            else { int c = s.IndexOf(": "); if (c > 0 && c < 80) { p.Mod = s.Substring(0, c); s = s.Substring(c + 2).Trim(); } else p.Mod = "Custom content"; }
            p.Text = s;
            // Danger = the item was skipped; everything else the game reports is advice (the item still loaded).
            p.Error = s.IndexOf("Could not load", StringComparison.Ordinal) >= 0 || s.IndexOf("Did not load", StringComparison.Ordinal) >= 0;
            return p;
        }

        public static StartupProblem VersionWarning() => new StartupProblem
        {
            Error = false, Mod = "Game version",
            Text = "Some of your mods were made for a newer Ravenfield build and may not work until the game updates."
        };

        public static string ProblemsTitle(int count) => count == 1 ? "LOADED WITH 1 PROBLEM" : "LOADED WITH " + count + " PROBLEMS";

        public static string ProblemsSummary(int errors, int warnings)
        {
            var parts = new List<string>();
            if (errors > 0) parts.Add(errors == 1 ? "1 item skipped" : errors + " items skipped");
            if (warnings > 0) parts.Add(warnings == 1 ? "1 warning" : warnings + " warnings");
            parts.Add("the rest of your content loaded");
            return string.Join("  ·  ", parts.ToArray());
        }

        public static string ProblemsStatus(int errors) => errors > 0 ? "Some items could not be loaded. Everything else is ready." : "Everything loaded, with notes from the game.";

        // Bottom-right version line, same place as Home's.
        public static string VersionLine(int build, bool beta, string mod)
            => "RAVENFIELD EA" + build + (beta ? " BETA" : "") + "  ·  RELOADED v" + mod;
    }
}
