// Spec Ops callsign (v0.67.7, Nick 2026-12-09; board Briefing 4): the name your team goes by on the radio.
// Set on the deploy screen (YOUR SQUAD card, A = on-screen keyboard). Empty = the game's own name (TALON, or the
// team name). The game names the attackers "<name>-<n>" in SpecOpsMode.SpawnAttackers (you are -1); we rename them
// after it, so the kill feed, scoreboard, squad HUD and radio (GetTalonName) agree. Radio text: RadioScript.
using BepInEx.Configuration;
using HarmonyLib;

namespace RavenfieldController
{
    internal static class Callsign
    {
        static ConfigEntry<string> cfg;

        public static void Bind(ConfigFile c)
        {
            cfg = c.Bind("Game", "SpecOpsCallsign", "", "Spec Ops callsign (set on the deploy screen): what the radio calls your team, and your squad's names (CALLSIGN-1..4). Empty = the game's own name.");
        }

        // What the player set ("" = none).
        public static string Value => RadioScript.Clean(cfg != null ? cfg.Value : "");

        // The name in use for a mission: ours, else the game's (SpecOpsMode.SpawnAttackers format).
        public static string Effective(SpecOpsMode so)
        {
            if (Value != "") return Value;
            if (so == null) return "TALON";
            if (so.isTalonTeam) return "TALON";
            var gi = GameManager.instance != null ? GameManager.instance.gameInfo : null;
            string team = gi != null && gi.team != null && so.attackingTeam >= 0 && so.attackingTeam < gi.team.Length ? gi.team[so.attackingTeam].teamName : null;
            return string.IsNullOrEmpty(team) ? "TALON" : team;
        }

        public static void Set(string raw)
        {
            if (cfg == null) return;
            string v = RadioScript.Clean(raw);
            if (cfg.Value == v) return;
            cfg.Value = v;
            Plugin.Log.LogInfo("[Callsign] set to '" + v + "'");
            Apply(GameModeBase.activeGameMode as SpecOpsMode);
        }

        public static void Edit() { RenameBox.Show("CALLSIGN", Value, Set, RadioScript.CallsignMax); }

        // Renames the attackers (only once the game has spawned them: their names start as bot names).
        public static void Apply(SpecOpsMode so)
        {
            if (so == null || so.attackerActors == null || spawnedIn != so) return;
            string cs = Effective(so);
            for (int i = 0; i < so.attackerActors.Length; i++)
                if (so.attackerActors[i] != null) so.attackerActors[i].name = RadioScript.ActorName(cs, i);
        }

        static SpecOpsMode spawnedIn;
        internal static void OnSpawned(SpecOpsMode so) { spawnedIn = so; if (Value != "") Apply(so); }

        [HarmonyPatch(typeof(SpecOpsMode), "SpawnAttackers")]
        internal static class SpawnPatch
        {
            static void Postfix(SpecOpsMode __instance) { OnSpawned(__instance); }
        }
    }
}
