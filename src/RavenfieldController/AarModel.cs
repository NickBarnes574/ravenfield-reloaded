// After Action Report rules (v0.60, L03; boards AAR 1-4). Pure: no Unity, tested by tests/AarTests.cs.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum AarOutcome { Victory, Defeat, Draw, MissionComplete, MissionFailed }
    internal enum AarAction { Retry, ChangeMap, EditSettings, EndGame, NextMap, PauseCountdown, EndList, ListSummary, ReplayList, EditList, EndSession }

    internal class AarObjective
    {
        public string Text = "";
        public bool Done, Failed;
        public string Progress = "";   // "2 / 3" from the objective text, or ""
    }

    internal class AarSquadMember
    {
        public string Name = "";
        public int Kills = -1, Deaths = -1;   // < 0 = the game has no scoreboard entry for them
    }

    internal enum AarTab { Results, Personal, Squad }

    internal class AarStat
    {
        public string Value, Label, Sub;
        public AarStat(string v, string l, string s = null) { Value = v; Label = l; Sub = s; }
    }

    // Everything the report shows, copied when the match ends (the scene and its objects go away later).
    internal class MatchRecord
    {
        public int Winner = -1, PlayerTeam;
        public bool SpecOps;
        public string Mode = "", Map = "";
        public string[] TeamName = { "Eagle", "Raven" };
        public float Seconds = -1f;                    // match time, < 0 = unknown
        public bool HasTracker;                        // GameResultsTracker read
        public int Kills, Deaths, Streak, Vehicles;
        public int LongRange, Close, FriendlyFire, Ground, Air, Naval;   // GameResultsTracker (AAR 8)
        public List<AarSquadMember> Squad = new List<AarSquadMember>();  // the player's squad at the end, without the player
        public bool HasScore;                          // Battle tickets / Point Match points
        public int[] Score = { -1, -1 };
        public string ScoreUnit = "";
        public List<KeyValuePair<string, int>> Flags = new List<KeyValuePair<string, int>>();   // letter, owner (-1 neutral)
        public List<AarObjective> Objectives = new List<AarObjective>();
    }

    internal static class AarModel
    {
        public const float OpenDelay = 10f;    // the victory camera plays first (decision 1: ~6 s; Nick asked for longer in v0.60.3)
        public const float FadeIn = 0.8f;      // the report fades in over the camera instead of cutting in
        public const float EarliestPress = 1f; // a button opens it sooner, but not from a press that was already in flight

        // Whether the report takes over the end of this match (else the game's own flow runs). Map list matches
        // are handled too since v0.62.3 (boards AAR 5-7).
        public static bool Handles(bool enabled, bool gameOver, bool campaign, bool spectating)
            => enabled && gameOver && !campaign && !spectating;

        public static float Alpha(float sinceOpen) => sinceOpen <= 0f ? 0f : sinceOpen >= FadeIn ? 1f : sinceOpen / FadeIn;
        public static bool ShouldOpen(float sinceEnd, bool pressed) => sinceEnd >= OpenDelay || (pressed && sinceEnd >= EarliestPress);

        public static AarOutcome Outcome(MatchRecord r)
        {
            bool won = r.Winner == r.PlayerTeam, lost = (r.Winner == 0 || r.Winner == 1) && !won;
            if (r.SpecOps) return won ? AarOutcome.MissionComplete : AarOutcome.MissionFailed;
            return won ? AarOutcome.Victory : lost ? AarOutcome.Defeat : AarOutcome.Draw;
        }

        public static bool Good(AarOutcome o) => o == AarOutcome.Victory || o == AarOutcome.MissionComplete;
        public static bool Bad(AarOutcome o) => o == AarOutcome.Defeat || o == AarOutcome.MissionFailed;

        // The same in a sentence ("Mission complete"), for the menus.
        public static string Phrase(AarOutcome o) { string w = Word(o); return w.Substring(0, 1) + w.Substring(1).ToLowerInvariant(); }

        public static string Word(AarOutcome o)
        {
            switch (o)
            {
                case AarOutcome.Victory: return "VICTORY";
                case AarOutcome.Defeat: return "DEFEAT";
                case AarOutcome.MissionComplete: return "MISSION COMPLETE";
                case AarOutcome.MissionFailed: return "MISSION FAILED";
            }
            return "DRAW";
        }

        public static string Line(MatchRecord r)
        {
            if (r.SpecOps)
            {
                int done = 0; foreach (var o in r.Objectives) if (o.Done) done++;
                return r.Objectives.Count > 0 ? done + " of " + r.Objectives.Count + " objectives" : "";
            }
            if (r.Winner == 0 || r.Winner == 1) return TitleCase(r.TeamName[r.Winner]) + " wins the battle";
            return "No winner";
        }

        public static string Header(MatchRecord r)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(r.Mode)) parts.Add(r.Mode);
            if (!string.IsNullOrEmpty(r.Map)) parts.Add(r.Map);
            if (r.Seconds >= 60f) parts.Add(Minutes(r.Seconds));
            return string.Join("  ·  ", parts.ToArray());
        }

        public static string Minutes(float s) => s >= 3600f ? (int)(s / 3600f) + " h " + ((int)(s / 60f) % 60).ToString("00") : Math.Max(1, (int)Math.Round(s / 60f)) + " min";
        public static string Clock(float s)
        {
            int t = Math.Max(0, (int)s);
            return t >= 3600 ? (t / 3600) + ":" + (t / 60 % 60).ToString("00") + ":" + (t % 60).ToString("00") : (t / 60) + ":" + (t % 60).ToString("00");
        }

        // Tiles: only values the game reported (decision: no placeholders). Spec Ops leads with time and objectives.
        public static List<KeyValuePair<string, string>> Tiles(MatchRecord r)
        {
            var l = new List<KeyValuePair<string, string>>();
            if (r.SpecOps && r.Seconds >= 0f) l.Add(new KeyValuePair<string, string>(Clock(r.Seconds), "Time"));
            if (r.HasTracker)
            {
                l.Add(new KeyValuePair<string, string>(r.Kills.ToString(), "Kills"));
                l.Add(new KeyValuePair<string, string>(r.Deaths.ToString(), "Deaths"));
                if (!r.SpecOps) l.Add(new KeyValuePair<string, string>(r.Vehicles.ToString(), "Vehicles destroyed"));
                if (!r.SpecOps) l.Add(new KeyValuePair<string, string>(r.Streak.ToString(), "Longest streak"));
            }
            if (r.SpecOps && r.Objectives.Count > 0)
            {
                int done = 0; foreach (var o in r.Objectives) if (o.Done) done++;
                l.Add(new KeyValuePair<string, string>(done + " / " + r.Objectives.Count, "Objectives"));
            }
            return l;
        }

        // Actions in order; the first is focused. v0.60.0 ships Retry and End game (Change map / Edit in v0.60.2).
        public static List<AarAction> Actions(MatchRecord r, bool changeMap, bool editSettings)
        {
            var o = Outcome(r);
            var l = new List<AarAction> { AarAction.Retry };
            if (Bad(o)) { if (editSettings) l.Add(AarAction.EditSettings); if (changeMap) l.Add(AarAction.ChangeMap); }
            else { if (changeMap) l.Add(AarAction.ChangeMap); if (editSettings) l.Add(AarAction.EditSettings); }
            l.Add(AarAction.EndGame);
            return l;
        }

        public static string Label(AarAction a, MatchRecord r)
        {
            var o = Outcome(r);
            switch (a)
            {
                case AarAction.Retry: return o == AarOutcome.MissionFailed ? "Retry mission" : Bad(o) ? "Retry" : "Play again";
                case AarAction.ChangeMap: return "Change map";
                case AarAction.EditSettings: return "Edit match settings";
            }
            return "End game";
        }

        public static string Detail(AarAction a, MatchRecord r)
        {
            switch (a)
            {
                case AarAction.Retry: return r.SpecOps ? "Same map and settings. The mission may differ" : "Same map, mode, armies and mutators";
                case AarAction.ChangeMap: return "Pick another map, keep everything else";
                case AarAction.EditSettings: return "Back to the match setup with these settings";
            }
            return "Return to the menu";
        }

        // Names of icons in the kit (not every screen's font has the signs this used to be); two letters are shown as text.
        public static string Icon(AarAction a)
        {
            switch (a)
            {
                case AarAction.Retry: return "rotate-ccw";
                case AarAction.ChangeMap: return "map";
                case AarAction.EditSettings: return "settings";
            }
            return "x";
        }

        // ---------- detailed tabs (AAR 8): only where the game has real data ----------
        public static List<AarTab> Tabs(MatchRecord r)
        {
            var l = new List<AarTab>();
            if (!r.HasTracker && r.Squad.Count == 0) return l;   // nothing beyond the results: no tab row
            l.Add(AarTab.Results);
            if (r.HasTracker) l.Add(AarTab.Personal);
            if (r.Squad.Count > 0) l.Add(AarTab.Squad);
            return l;
        }

        public static string TabName(AarTab t) => t == AarTab.Personal ? "PERSONAL" : t == AarTab.Squad ? "SQUAD" : "RESULTS";

        public static string Ratio(int kills, int deaths) => (deaths > 0 ? (double)kills / deaths : kills).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        public static List<AarStat> Personal(MatchRecord r)
        {
            var l = new List<AarStat>();
            if (!r.HasTracker) return l;
            l.Add(new AarStat(r.Kills.ToString(), "Kills"));
            l.Add(new AarStat(r.Deaths.ToString(), "Deaths"));
            l.Add(new AarStat(Ratio(r.Kills, r.Deaths), "Kills per death"));
            l.Add(new AarStat(r.Streak.ToString(), "Longest streak"));
            l.Add(new AarStat(r.LongRange.ToString(), "Long-range kills", "100 m or more"));
            l.Add(new AarStat(r.Close.ToString(), "Close-combat kills", "3 m or less"));
            l.Add(new AarStat((r.Ground + r.Air + r.Naval).ToString(), "Vehicles destroyed", r.Ground + " ground  ·  " + r.Air + " air  ·  " + r.Naval + " naval"));
            if (r.Flags.Count > 0)
            {
                int held = 0; foreach (var f in r.Flags) if (f.Value == r.PlayerTeam) held++;
                l.Add(new AarStat(held + " of " + r.Flags.Count, "Flags held at the end"));
            }
            l.Add(new AarStat(r.FriendlyFire.ToString(), "Friendly fire kills"));
            return l;
        }

        public static string SquadLine(AarSquadMember m) => m.Kills < 0 ? "" : m.Kills + " K  ·  " + Math.Max(0, m.Deaths) + " D";

        // "Destroy ammo crates (2/3)" style progress, as the tactical map reads it.
        public static string Progress(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int close = text.LastIndexOf(')'), open = text.LastIndexOf('(');
            if (open < 0 || close < open) return "";
            var inner = text.Substring(open + 1, close - open - 1).Replace(" ", "");
            int slash = inner.IndexOf('/');
            int a, b;
            if (slash > 0 && int.TryParse(inner.Substring(0, slash), out a) && int.TryParse(inner.Substring(slash + 1), out b)) return a + " / " + b;
            return "";
        }

        public static string StripProgress(string text)
        {
            if (Progress(text).Length == 0) return text ?? "";
            return text.Substring(0, text.LastIndexOf('(')).TrimEnd();
        }

        static string TitleCase(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return s;
            return char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
        }
    }

    // One transition per match: the first confirmed action wins (v0.60.1 adds the countdown as a second source).
    internal class TransitionLock
    {
        bool fired;
        public bool Fired => fired;
        public bool TryFire() { if (fired) return false; fired = true; return true; }
        public void Reset() { fired = false; }
    }
}
