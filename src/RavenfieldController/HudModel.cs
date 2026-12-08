// Infantry HUD (v0.54) as data: what the panels show, from plain facts read off the game (Hud.cs).
// Unity-free so tests/run.sh checks the formatting rules (infinite ammo, low health, slot strip).
using System.Collections.Generic;

namespace RavenfieldController
{
    internal class HudFacts
    {
        public bool OnFoot;                 // alive, not seated, HUD allowed by the game
        public float Health, MaxHealth = 100f;
        public string Weapon = "";
        public int Mag, MagSize, Spare;     // ammo < 0 = infinite (the game's convention)
        public bool InfiniteSpare;          // configuration.spareAmmo == -2
        public bool Auto;
        public string Sight;                // alternative sight mode name, null when the weapon has none
        public bool Reloading;
        public float ReloadProgress;        // 0..1, only meaningful while Reloading
        public string[] Slots = new string[5];
        public int ActiveSlot = -1;
        public string Grenade;              // null = no grenade slot or nothing in it
        public int GrenadeCount;            // < 0 = infinite
        public string Binoculars;           // null = no binoculars slot or nothing in it
        public bool MapOpen;                // the game's map slides over the right half
        // Squad (AI members only, like the game). Order: 0 follow, 1 go to, 2 hold (IngameUI.PlayerOrderState).
        public int SquadCount, SquadOrder;
        public float[] SquadHealth = new float[HudModel.MaxSquadShown];
    }

    internal static class HudModel
    {
        public const float LowHealth = 30f;   // the game's own threshold (IngameUI.PollPlayerHealth)
        public const int MaxSquadShown = 8;   // the game's own panel count (IngameUI.MAX_SQUADMEMBER_PANELS)

        // The game shows at least 1 while alive.
        public static string HealthText(float health) => (health < 1f ? 1 : (int)health).ToString();
        public static float HealthFraction(HudFacts f) => f.MaxHealth > 0f ? Clamp01(f.Health / f.MaxHealth) : 0f;
        public static bool HealthLow(HudFacts f) => f.Health < LowHealth;

        public static string Count(int n) => n < 0 ? "∞" : n.ToString();
        public static string MagText(HudFacts f) => Count(f.Mag);
        public static string SpareText(HudFacts f) => f.InfiniteSpare || f.Spare < 0 ? "/ ∞" : "/ " + f.Spare;
        public static bool MagEmpty(HudFacts f) => f.Mag == 0;
        // Under a quarter of a real magazine (single-shot launchers never count as low).
        public static bool MagLow(HudFacts f) => f.MagSize > 1 && f.Mag >= 0 && f.Mag * 4 < f.MagSize;

        // Right-hand caption: the sight mode when the weapon has several, else AUTO / SEMI for magazines.
        public static string ModeText(HudFacts f)
        {
            if (!string.IsNullOrEmpty(f.Sight)) return f.Sight.ToUpperInvariant();
            if (f.MagSize > 1) return f.Auto ? "AUTO" : "SEMI";
            return "";
        }

        // Slot strip: "1 Rifle", empty slots left out. Index = slot number - 1.
        public static List<KeyValuePair<int, string>> SlotStrip(HudFacts f)
        {
            var r = new List<KeyValuePair<int, string>>();
            for (int i = 0; i < f.Slots.Length; i++)
                if (!string.IsNullOrEmpty(f.Slots[i])) r.Add(new KeyValuePair<int, string>(i, (i + 1) + " " + Short(f.Slots[i], 14)));
            return r;
        }

        public static string GrenadeText(HudFacts f)
        {
            if (string.IsNullOrEmpty(f.Grenade)) return null;
            return Short(f.Grenade, 16) + "  ×" + Count(f.GrenadeCount);
        }

        public static string BinocularsText(HudFacts f) => string.IsNullOrEmpty(f.Binoculars) ? null : Short(f.Binoculars, 16);

        // Cuts long modded names with an ellipsis (the full name is in the weapon picker).
        public static string Short(string s, int max)
        {
            if (s == null) return "";
            s = s.Trim();
            return s.Length <= max ? s : s.Substring(0, max - 1).TrimEnd() + "…";
        }

        public static string SquadTitle(HudFacts f)
        {
            string o = f.SquadOrder == 0 ? "FOLLOW" : f.SquadOrder == 1 ? "GO TO" : "HOLD";
            return "SQUAD  ·  " + o;
        }
        public static int SquadShown(HudFacts f) => f.SquadCount < MaxSquadShown ? (f.SquadCount < 0 ? 0 : f.SquadCount) : MaxSquadShown;
        public static string SquadExtra(HudFacts f) => f.SquadCount > MaxSquadShown ? "+" + (f.SquadCount - MaxSquadShown) : null;

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
