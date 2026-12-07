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
    }

    internal static class PauseModel
    {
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
            Add("Map", f.Map + (f.Night ? "  (night)" : ""));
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
    }
}
