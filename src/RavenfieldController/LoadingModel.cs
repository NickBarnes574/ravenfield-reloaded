// Loading curtain and death card rules (v0.59, L01 / L02). Pure: no Unity, tested by tests/LoadingTests.cs.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum CurtainStep { Keep, Fade, Drop }

    // What the loading curtain can see this frame (filled by Loading.cs).
    internal class CurtainFacts
    {
        public bool LoadingScene;      // the game's loading scene (build index 2) is active
        public bool MainMenu;          // back in the main menu
        public bool SawLoading;        // the game's loading scene has been seen since the curtain went up
        public bool Restarting;        // the curtain went up for a restart (the game passes through the menu first)
        public float SinceShown;       // seconds since the curtain went up
        public float SinceLeftLoading; // seconds since the level scene took over; < 0 while still loading
        public bool DeployShown;       // the Reloaded deploy screen (or the game's loadout screen) is up
        public float AliveFor;         // seconds the player has been alive with the HUD on (0 = not alive)
        public bool MenuOpen;          // pause menu or a Reloaded screen opened
    }

    internal static class LoadingModel
    {
        public const float RestartGrace = 10f;   // menu pass-through on a restart
        // TR-1 (v0.70.2): START raises the curtain in the menu, but SceneManager.LoadScene(2) only takes effect next
        // frame, so the menu is still active for a frame or two. Dropping then showed the stock menu frozen while the
        // loading scene loaded (host log: "curtain up / curtain dropped (menu) / curtain up").
        public const float StartGrace = 3f;
        public const float StartTimeout = 15f;   // modes without a deploy screen: give up after this
        public const float AliveSettle = 0.75f;  // alive this long counts (the actor can look alive for a frame at start)
        public const float FadeSeconds = 0.3f;

        // Keep the curtain through the loading scene, the black frames, the game's scoreboard flash and the
        // pre-deploy world; fade once there is something real to look at.
        public static CurtainStep Next(CurtainFacts f)
        {
            if (f.LoadingScene) return CurtainStep.Keep;
            if (f.MainMenu)
            {
                // Back in the menu after a level loaded (match ended or aborted): drop. Not loaded yet: the start or
                // restart is still on its way through the menu scene, so keep it for a grace period.
                if (f.SawLoading && !f.Restarting) return CurtainStep.Drop;
                return f.SinceShown < (f.Restarting ? RestartGrace : StartGrace) ? CurtainStep.Keep : CurtainStep.Drop;
            }
            if (f.SinceLeftLoading < 0f) return f.SinceShown < RestartGrace ? CurtainStep.Keep : CurtainStep.Fade;
            if (f.DeployShown || f.MenuOpen || f.AliveFor >= AliveSettle) return CurtainStep.Fade;
            return f.SinceLeftLoading >= StartTimeout ? CurtainStep.Fade : CurtainStep.Keep;
        }

        // Map picture in the loading panel (Nick 27 Dec: framed, not blown up until it is pixelated). The whole picture shows,
        // at most MaxUpscale times its own size: many Workshop pictures are small and have the title drawn on them.
        // mayCrop (official art and a map's own loading picture): fills the panel when that cuts off little.
        public const float MaxUpscale = 2f, MaxCrop = 0.15f;
        public static void ArtSize(float w, float h, float boxW, float boxH, bool mayCrop, out float outW, out float outH)
        {
            outW = outH = 0f;
            if (w <= 0f || h <= 0f || boxW <= 0f || boxH <= 0f) return;
            float fit = Math.Min(boxW / w, boxH / h), cover = Math.Max(boxW / w, boxH / h);
            float scale = mayCrop && cover <= MaxUpscale && 1f - fit / cover <= MaxCrop ? cover : Math.Min(fit, MaxUpscale);
            outW = w * scale; outH = h * scale;
        }

        // Width of the picture panel between the text column and the page edge: never wider than 16:9 (ultrawide screens).
        public static float PanelWidth(float room, float height) => Math.Max(0f, Math.Min(room, height * 16f / 9f));

        public static int Percent(float p) => (int)Math.Round(Math.Max(0f, Math.Min(1f, p)) * 100f);

        // Stage caption on the shared band (board Startup 6).
        public static string Stage(bool levelLoaded, bool restarting) => levelLoaded ? "PREPARING BATTLEFIELD" : restarting ? "RESTARTING" : "LOADING MAP";

        // The way to the deploy screen, under the bar. Only what the curtain can tell apart: the map file, then the match.
        public const int StepCount = 3;
        public static int Step(bool levelLoaded) => levelLoaded ? 1 : 0;
        public static string StepName(int i, bool restarting) => i == 0 ? (restarting ? "Restart" : "Map") : i == 1 ? "Battlefield" : "Deploy";

        // The game's own status words; empty before it reports any.
        public static string Status(string game, bool levelLoaded)
        {
            if (levelLoaded) return "Starting match";
            return string.IsNullOrEmpty(game) ? "Loading" : game.Trim();
        }

        public static string ModeLine(string mode, bool night)
        {
            string m = (mode ?? "").Trim();
            string t = night ? "Night" : "Day";
            return m.Length > 0 ? m + "  ·  " + t : t;
        }

        // Rows under the armies. Below 0 or "" = the match doesn't say, so no row.
        static readonly string[] Lengths = { "Short", "Normal", "Long", "Very long" };   // the game's gameLength choices
        public static List<KeyValuePair<string, string>> Facts(bool specOps, int length, int bots0, int bots1, float respawn, string source)
        {
            var l = new List<KeyValuePair<string, string>>();
            if (length >= 0 && length < Lengths.Length) Row(l, "Game length", Lengths[length]);
            if (!specOps && bots0 >= 0 && bots1 >= 0) Row(l, "Bots", bots0 == bots1 ? bots0 + " each side" : bots0 + " against " + bots1);   // Spec Ops places its own soldiers
            if (!specOps && respawn >= 0f) Row(l, "Respawn", Math.Round(respawn) + " s");
            if (!string.IsNullOrEmpty(source)) Row(l, "Map from", source);
            return l;
        }

        static void Row(List<KeyValuePair<string, string>> l, string name, string value) { l.Add(new KeyValuePair<string, string>(name, value)); }

        // Under a team's name: the army file it uses, unless there is none or it has the same name.
        public static string ArmyLine(string name, string armyFile)
        {
            string f = (armyFile ?? "").Trim();
            return string.Equals(f, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase) ? "" : f;
        }

        public static string ListLine(string name, int index, int count)
        {
            if (count <= 0) return "";
            string n = (name ?? "").Trim();
            return "Map list" + (n.Length > 0 ? ": " + n : "") + "  ·  map " + (index + 1) + " of " + count;
        }

        // One controller tip per load. Specs are pad-only ("|" with no key), so they are left out on keyboard.
        public static List<KeyValuePair<string, string>> Tips(bool specOps)
        {
            var l = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("hold:LB|", "Squad orders. A ring on the ground shows where they will go."),
                new KeyValuePair<string, string>("View|", "Tactical map: objectives, your squad and orders on the map."),
                new KeyValuePair<string, string>("hold:Y|", "Weapon wheel. Pick with the left stick, release to equip."),
                new KeyValuePair<string, string>("hold:View|", "Deployment and loadout, on foot or in a vehicle."),
                new KeyValuePair<string, string>("hold:DUp|", "In a vehicle: seat wheel."),
            };
            if (specOps) l.Add(new KeyValuePair<string, string>("View|", "In a mission the tactical map opens on your objectives."));
            return l;
        }

        public static int PickTip(int count, int seed) => count <= 0 ? -1 : ((seed % count) + count) % count;
    }

    // What the death card shows (filled by Death.cs from the game's own facts at the moment of death).
    internal class DeathFacts
    {
        public bool HasKiller;
        public string Killer = "", Weapon = "", Vehicle = "";
        public float Distance = -1f;
        public bool SpawnOnMap;      // a friendly spawn is picked on the deploy map
        public string Spawn = "";
        public bool Accepted;        // the player pressed Fire: ready to respawn
        public bool ShowTime;        // the mode shows the respawn time (GameModeBase.ShowRemainingTimeToPlayerSpawn)
        public int Seconds;
        public string TakeoverBy = "";   // Spec Ops: the squadmate you are about to take over ("" = none)
        public string ReviveBy = "";     // Spec Ops: the squadmate who is coming to revive you ("" = nobody)
        public bool CanTakeOver;         // ... and you may take over someone instead
    }

    internal static class DeathModel
    {
        public static string Caption(DeathFacts f) => f.HasKiller ? "Killed by" : "You died";
        public static string Title(DeathFacts f) => f.HasKiller ? f.Killer : "";

        public static string Detail(DeathFacts f)
        {
            if (!f.HasKiller) return "No killer reported";
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(f.Weapon) && f.Weapon != f.Vehicle) parts.Add(f.Weapon);
            if (f.Distance >= 0f) parts.Add(Math.Round(f.Distance) + " m");
            if (!string.IsNullOrEmpty(f.Vehicle)) parts.Add("in " + f.Vehicle);
            return string.Join("  ·  ", parts.ToArray());
        }

        // Countdown panel: caption + value.
        public static void Countdown(DeathFacts f, out string caption, out string value)
        {
            if (f.ReviveBy.Length > 0) { caption = "Help is coming"; value = f.ReviveBy; return; }
            if (f.TakeoverBy.Length > 0) { caption = "Taking command"; value = f.TakeoverBy; return; }
            if (!f.SpawnOnMap) { caption = "No spawn chosen"; value = "Open the deploy screen"; return; }
            caption = "Redeploy at " + f.Spawn;
            if (!f.Accepted) value = "When you are ready";
            else if (f.ShowTime) value = "in " + Math.Max(0, f.Seconds) + " s";
            else value = "Waiting for respawn";
        }

        // Prompts: [spec, label] pairs; spec pad side + the player's key.
        // UX-05b: View opens deployment at once on the death card (the pad side; the keyboard keeps the game's own key).
        public static List<KeyValuePair<string, string>> Prompts(DeathFacts f, string fireKey, string loadoutKey)
        {
            var l = new List<KeyValuePair<string, string>>();
            if (f.SpawnOnMap && !f.Accepted) l.Add(new KeyValuePair<string, string>("RT|" + (fireKey ?? ""), "Redeploy"));
            l.Add(new KeyValuePair<string, string>(ViewRouting.DeployPad(false, true) + "|" + (loadoutKey ?? ""), f.SpawnOnMap ? "Change loadout" : "Deploy screen"));
            return l;
        }
    }
}
