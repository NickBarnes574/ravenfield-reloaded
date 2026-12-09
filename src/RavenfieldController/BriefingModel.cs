// Spec Ops deploy briefing (v0.62, backlog D10, boards Briefing 1-3 approved by Nick 2026-12-08).
// Pure text rules so they can be unit tested; Briefing.cs reads the game and draws.
using System.Text.RegularExpressions;

namespace RavenfieldController
{
    internal static class BriefingModel
    {
        static readonly Regex Count = new Regex(@"\s*\(?(\d+)\s*/\s*(\d+)\)?\s*$");

        // "Destroy Ammo Crates 0/3" -> name "Destroy Ammo Crates", status "0 / 3 destroyed".
        // Without a count: Current / Untracked / Completed / Failed (v0.65.2, Nick's words; was Pending).
        public static void Split(string text, bool completed, bool failed, out string name, out string status, bool current = false)
        {
            name = (text ?? "").Trim();
            var m = Count.Match(name);
            if (completed) status = "Completed";
            else if (failed) status = "Failed";
            else if (m.Success) status = m.Groups[1].Value + " / " + m.Groups[2].Value + " " + Verb(name);
            else status = current ? "Current" : "Untracked";
            if (m.Success && m.Index > 0) name = name.Substring(0, m.Index).Trim();
        }

        static string Verb(string text)
        {
            switch (ObjectiveModel.TypeOf(text))
            {
                case ObjType.Destroy: return "destroyed";
                case ObjType.Eliminate: return "neutralized";
                case ObjType.Secure: return "cleared";
                default: return "done";
            }
        }

        public static string Progress(int done, int total) => done + " / " + total;
        public static float ProgressFraction(int done, int total) => total <= 0 ? 0f : (float)done / total;

        public static string SquadTitle(int members) =>
            members <= 0 ? "No squad" : members == 1 ? "1 squad member" : members + " squad members";

        // Callsign card (v0.67.7): "You are Viper-1  ·  squad Viper-2, 3, 4".
        public static string CallsignLine(string callsign, int members)
        {
            string cs = RadioScript.Spoken(callsign);
            string s = "You are " + cs + "-1";
            if (members <= 0) return s;
            s += "  ·  squad " + cs + "-2";
            for (int i = 3; i <= members + 1; i++) s += ", " + i;
            return s;
        }

        public static string SquadSummary(int members, int down) =>
            members <= 0 ? SquadLine(members, down) : SquadTitle(members) + "  ·  " + SquadLine(members, down);

        public static string SquadLine(int members, int down) =>
            members <= 0 ? "You insert alone" : down <= 0 ? "Ready" : (members - down) + " ready  ·  " + down + " down";

        // Nearest objective from the insertion point; < 0 = no objective with a position.
        public static string InsertionLine(float nearest) =>
            nearest < 0f ? "Your squad inserts at the arrow on the map"
                         : "Your squad inserts at the arrow  ·  nearest objective " + ObjectiveModel.DistanceText(nearest);

        // Primary button: INSERT before you are in (dead or not yet spawned); alive it stays RESPAWN.
        public static string DeployLabel(bool alive) => alive ? "RESPAWN" : "INSERT";
    }
}
