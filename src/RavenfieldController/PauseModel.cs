// The pause menu's match info, as text (Unity-free so tests/run.sh can check it). PauseMenu.cs reads
// the game into a PauseFacts and draws PauseModel.Rows in the side panel.
using System.Collections.Generic;

namespace RavenfieldController
{
    internal class PauseFacts
    {
        public string Map, Mode;
        public float Seconds = -1f;                  // time since the match started; < 0 = unknown
        public string[] Teams = { "Eagle", "Raven" };
        public int[] Flags;                          // capture points owned per team, null = mode has none
        public int Neutral;
        public string[] Score;                       // per-team score text from the mode, null = none
        public string[] Short;                       // per-team score as one number (tickets, points), null = none
        public string ListName;                      // map list running, null = none
        public int ListIndex, ListCount;             // 0-based position, total
        public string NextMap, NextMode;             // null = last map
        public bool Night;
        public string Time;      // "Morning" or "Evening" on our own maps
    }

    internal class PauseContext
    {
        public bool FromDeploy, SpecOps, ListRunning;
        public int ListIndex, ListCount;
    }

    // UX-V01c (agreed with UX-05 14 Dec): an extra pause entry registered by a feature, placed by PauseModel, so UX-05f
    // can move or relabel it without touching the feature. Key = the button's object name.
    internal class PauseExtra
    {
        public string Icon;           // IconId, null = none
        public string Key, Section;   // Section = caption above the group (e.g. "SANDBOX"), null = none
        public int Group = PauseModel.SandboxGroup, Order;
    }

    internal static class PauseModel
    {
        // Sidebar groups, top to bottom. QUIT GAME stays last (UX-05 thread).
        public const int MainGroup = 0, SessionGroup = 1, SandboxGroup = 2, QuitGroup = 3, GroupCount = 4;
        static readonly List<PauseExtra> extras = new List<PauseExtra>();
        public static IList<PauseExtra> Extras => extras;
        public static void RegisterExtra(PauseExtra e)
        {
            if (e == null || string.IsNullOrEmpty(e.Key)) return;
            extras.RemoveAll(x => x.Key == e.Key);
            extras.Add(e);
        }
        public static void ClearExtras() => extras.Clear();   // tests
        static PauseExtra Extra(string key) { foreach (var e in extras) if (e.Key == key) return e; return null; }

        // The entry's picture, in the words of the icon set; null = none (a button another mod added).
        public static string Icon(string key)
        {
            switch (key)
            {
                case "Resume": return IconId.Play;
                case "Controls Button": return IconId.Gamepad2;
                case "Camera Button": return IconId.Camera;
                case "Settings Button": return IconId.Settings;
                case "Objectives Button": return IconId.ListOrdered;
                case "Restart": return IconId.RotateCcw;
                case "Next Map Button": return IconId.ChevronRight;
                case "Menu": return IconId.Flag;
                case "Quit": return IconId.X;
            }
            var x = Extra(key);
            return x != null ? x.Icon : null;
        }

        // Caption shown above a group (the first registered section of that group), null = none.
        public static string Section(int group)
        {
            foreach (var e in extras) if (e.Group == group && !string.IsNullOrEmpty(e.Section)) return e.Section;
            return null;
        }
        public static string Time(float s)
        {
            if (s < 0f) return null;
            int t = (int)s, h = t / 3600, m = t / 60 % 60, sec = t % 60;
            return h > 0 ? h + ":" + m.ToString("00") + ":" + sec.ToString("00") : m + ":" + sec.ToString("00");
        }

        // Label/value rows, in display order; rows with nothing to say are left out.
        public static List<KeyValuePair<string, string>> Rows(PauseFacts f)
        {
            var r = new List<KeyValuePair<string, string>>();
            System.Action<string, string> Add = (k, v) => { if (!string.IsNullOrEmpty(v)) r.Add(new KeyValuePair<string, string>(k, v)); };
            Add("Map", f.Map + (f.Night ? "  (night)" : f.Time != null ? "  (" + f.Time.ToLowerInvariant() + ")" : ""));
            Add("Mode", f.Mode);
            if (f.Score != null && f.Score.Length == 2) Add("Score", f.Teams[0] + " " + f.Score[0] + "   ·   " + f.Teams[1] + " " + f.Score[1]);
            if (f.Flags != null && f.Flags.Length == 2 && f.Flags[0] + f.Flags[1] + f.Neutral > 0)
                Add("Flags", f.Teams[0] + " " + f.Flags[0] + "   ·   " + f.Teams[1] + " " + f.Flags[1] + (f.Neutral > 0 ? "   ·   neutral " + f.Neutral : ""));
            Add("Time", Time(f.Seconds));
            if (f.ListName != null)
            {
                Add("Map list", f.ListName + "  ·  map " + (f.ListIndex + 1) + " of " + f.ListCount);
                Add("Next", f.NextMap == null ? "Last map" : f.NextMap + (string.IsNullOrEmpty(f.NextMode) ? "" : "  ·  " + f.NextMode));
            }
            return r;
        }

        // ---------- context-aware labels and confirmations (v0.61.1, Nick 8 Dec) ----------
        public static string ResumeLabel(PauseContext c) => c.FromDeploy ? "RESUME DEPLOYMENT" : "RESUME GAME";
        public static string RestartLabel(PauseContext c) => c.SpecOps ? "RESTART MISSION" : "RESTART MATCH";
        public static string EndLabel(PauseContext c) => c.ListRunning ? "END MAP LIST" : c.SpecOps ? "END MISSION" : "END MATCH";
        public const string QuitLabel = "QUIT GAME";

        // heading, explanation, confirm label. Cancel is always listed first (the focused, safe choice).
        public static string[] RestartConfirm(PauseContext c)
        {
            string what = c.SpecOps ? "mission" : "match";
            string text = "Progress in this " + what + " is lost. The map, mode, armies and mutators stay the same.";
            if (c.ListRunning) text += " The map list stays on this map.";
            return new[] { "Restart " + what + "?", text, "Restart " + what };
        }

        public static string[] EndConfirm(PauseContext c)
        {
            string what = c.SpecOps ? "mission" : "match";
            if (c.ListRunning)
                return new[] { "End map list?", "Your current " + what + " progress is lost and the map list session ends"
                    + (c.ListCount > 0 ? " at map " + (c.ListIndex + 1) + " of " + c.ListCount : "") + ". Your map lists, match setup and saved presets are kept.", "End map list" };
            return new[] { "End " + what + "?", "Your current " + what + " progress is lost. Your match setup and saved presets are kept.", "End " + what };
        }

        // UX-03e (Nick 12 Dec): skip to the next map of a running map list; END MAP LIST stays for ending the run.
        public const string NextLabel = "NEXT MAP";
        public static string[] NextConfirm(PauseContext c, string nextName)
        {
            string what = c.SpecOps ? "mission" : "match";
            return new[] { "Go to the next map?", "This " + what + " ends without a result and the map list moves on to "
                + (string.IsNullOrEmpty(nextName) ? "the next map" : nextName)
                + (c.ListCount > 0 ? " (map " + (c.ListIndex + 2) + " of " + c.ListCount + ")" : "") + ".", "Next map" };
        }

        public static string[] QuitConfirm(PauseContext c)
            => new[] { "Quit Ravenfield?", "Your current " + (c.SpecOps ? "mission" : "match") + " progress is lost." + (c.ListRunning ? " The map list session ends." : ""), "Quit game" };
    
        // Pause sidebar groups (v0.67.3, board Ref 1): 0 = Resume / Controls / Settings / Objectives,
        // 1 = Restart / End match (and any other game button), 2 = registered extras (SANDBOX, UX-V01c), 3 = Quit. Key = the game button's method
        // (Resume, Restart, Menu, Quit) or our button's name. Lower Order sorts first within a group.
        public static int Group(string key)
        {
            var x = Extra(key);
            if (x != null) return x.Group;
            switch (key)
            {
                case "Resume": case "Controls Button": case "Settings Button": case "Objectives Button": return 0;
                case "Quit": return QuitGroup;
                default: return SessionGroup;
            }
        }
        public static int Order(string key)
        {
            var x = Extra(key);
            if (x != null) return x.Order;
            switch (key)
            {
                case "Resume": return 0;
                case "Controls Button": return 1;
                case "Settings Button": return 2;
                case "Objectives Button": return 3;
                case "Restart": return 0;
                case "Next Map Button": return 1;
                case "Menu": return 2;
                default: return 5;
            }
        }
}
}
