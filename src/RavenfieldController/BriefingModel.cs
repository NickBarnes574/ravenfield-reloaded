// Spec Ops deploy briefing (v0.62, backlog D10, boards Briefing 1-3 approved by Nick 2026-12-08).
// Pure text rules so they can be unit tested; Briefing.cs reads the game and draws.
namespace RavenfieldController
{
    internal static class BriefingModel
    {
        public static string Progress(int done, int total) => done + " / " + total;
        public static float ProgressFraction(int done, int total) => total <= 0 ? 0f : (float)done / total;

        public static string SquadTitle(int members) =>
            members <= 0 ? "No squad" : members == 1 ? "1 squad member" : members + " squad members";

        // Callsign card (v0.67.7; one line since 0.85.20.66): "You are Viper-1  ·  6 squad members  ·  Ready".
        public static string CallsignLine(string callsign, int members, int down) =>
            "You are " + RadioScript.Spoken(callsign) + "-1  ·  " + SquadSummary(members, down);

        public static string SquadSummary(int members, int down) =>
            members <= 0 ? SquadLine(members, down) : SquadTitle(members) + "  ·  " + SquadLine(members, down);

        public static string SquadLine(int members, int down) =>
            members <= 0 ? "You insert alone" : down <= 0 ? "Ready" : (members - down) + " ready  ·  " + down + " down";

        // Nearest objective from the insertion point; < 0 = no objective with a position.
        public static string InsertionLine(float nearest) =>
            nearest < 0f ? "At the arrow on the map" : "At the arrow  ·  nearest objective " + ObjectiveModel.DistanceText(nearest);

        // Primary button: INSERT before you are in (dead or not yet spawned); alive it stays RESPAWN.
        public static string DeployLabel(bool alive) => alive ? "RESPAWN" : "INSERT";
    }
}
