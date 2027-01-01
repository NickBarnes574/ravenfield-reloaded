// Infantry HUD (v0.54) as data: what the panels show, from plain facts read off the game (Hud.cs).
// Unity-free so tests/run.sh checks the formatting rules (infinite ammo, low health, slot strip).
using System.Collections.Generic;

namespace RavenfieldController
{
    internal class HudFacts
    {
        public bool InMatch;                // a match is running and the player's HUD is on (alive or dead)
        public bool Alive;                  // alive and the game's HUD allowed (on foot or seated)
        public bool OnFoot;                 // alive, not seated, HUD allowed by the game
        public bool Seated;                 // alive in a vehicle seat, HUD allowed by the game (v0.56)
        public bool SeatWeapon;             // seated with a weapon to show (mounted, or your own as a passenger)
        public readonly VehicleFacts Veh = new VehicleFacts();
        public float Health, MaxHealth = 100f;
        public string Weapon = "";
        public int Mag, MagSize, Spare;     // ammo < 0 = infinite (the game's convention)
        public bool InfiniteSpare;          // configuration.spareAmmo == -2
        public bool Auto;
        public int Burst;                   // rounds a pull, 0 = as long as you hold the trigger
        public bool Silenced;               // the shot stays quiet: the game's own silenced guns or a silencer (Silencers)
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
        public bool SquadOnShot;         // they hold their fire until you shoot
        public string SquadPosts;        // soldiers with a place of their own (SquadTactics.PanelState), null = none
        public float[] SquadHealth = new float[HudModel.MaxSquadShown], SquadMax = new float[HudModel.MaxSquadShown];
        public bool[] SquadDead = new bool[HudModel.MaxSquadShown];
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
        // Digits the count needs over a whole magazine.
        public static int MagDigits(HudFacts f) => System.Math.Max(f.Mag, f.MagSize).ToString().Length;
        public static string SpareText(HudFacts f) => f.InfiniteSpare || f.Spare < 0 ? "/ ∞" : "/ " + f.Spare;
        // The bar under the count: how full the magazine is, full while it never runs out.
        public static float MagFraction(HudFacts f) => f.Mag < 0 ? 1f : f.Mag == 0 ? 0f : f.MagSize > 0 ? Clamp01((float)f.Mag / f.MagSize) : 1f;
        public static bool MagEmpty(HudFacts f) => f.Mag == 0;
        // Under a quarter of a real magazine (single-shot launchers never count as low).
        public static bool MagLow(HudFacts f) => f.MagSize > 1 && f.Mag >= 0 && f.Mag * 4 < f.MagSize;

        // Second line: the sight mode when the weapon has several, else Auto / Semi for magazines.
        public static string ModeText(HudFacts f)
        {
            string mode = FireMode(f);
            return !f.Silenced ? mode : mode.Length > 0 ? "Silenced  ·  " + mode : "Silenced";
        }

        static string FireMode(HudFacts f)
        {
            // Some weapons name their only sight mode after themselves (RK-5C): that says nothing.
            if (!string.IsNullOrEmpty(f.Sight) && !string.Equals(f.Sight.Trim(), (f.Weapon ?? "").Trim(), System.StringComparison.OrdinalIgnoreCase)) return f.Sight.Trim();
            if (f.MagSize > 1) return !f.Auto ? "Semi" : f.Burst > 0 ? "Burst" : "Auto";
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

        // In the weapon panel, beside its picture: "×2".
        public static string GrenadeShort(HudFacts f) => string.IsNullOrEmpty(f.Grenade) ? null : "×" + Count(f.GrenadeCount);
        // Width of one slot in a row of n when w units are free: never wider than a comfortable cell.
        public static float SlotWidth(int n, float w) => n <= 0 ? 0f : System.Math.Min(62f, (float)System.Math.Floor(w / n));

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

        // Title of the bottom left housing: the squad (and how many more than fit), else what is left in it.
        public static string LeftTitle(HudFacts f, bool squad)
        {
            string more = SquadExtra(f);
            return squad ? "SQUAD" + (more != null ? "  " + more : "") + (f.SquadOnShot ? "  ·  ON YOUR SHOT" : "") : f.Seated ? "VEHICLE" : "SOLDIER";
        }
        // One word or two under a squadmate's name: what matters most about him.
        public static string MemberStatus(float health, bool dead, bool aboard, PostKind? post, bool inPlace, int order)
        {
            if (dead) return "Down";
            if (MemberCritical(health, false)) return "Wounded";
            if (post.HasValue)
            {
                if (!inPlace) return "On the way";
                switch (post.Value)
                {
                    case PostKind.Overwatch: return "Overwatch";
                    case PostKind.Surround: return "In the ring";
                    case PostKind.Suppress: return "Suppressing";
                    case PostKind.Cover: return "Covering";
                    default: return "In position";
                }
            }
            if (aboard) return "On board";
            return order == 0 ? "Following" : order == 1 ? "Moving" : "Holding";
        }
        public static int SquadShown(HudFacts f) => f.SquadCount < MaxSquadShown ? (f.SquadCount < 0 ? 0 : f.SquadCount) : MaxSquadShown;
        public const int SquadPerRow = 3;   // name, state and health bar each
        public static int SquadRows(HudFacts f) => (SquadShown(f) + SquadPerRow - 1) / SquadPerRow;
        public static float MemberFraction(float health, float max, bool dead) => dead ? 0f : Clamp01(health / (max > 0f ? max : 100f));
        public static bool MemberCritical(float health, bool dead) => !dead && health < LowHealth;
        public static string SquadExtra(HudFacts f) => f.SquadCount > MaxSquadShown ? "+" + (f.SquadCount - MaxSquadShown) : null;

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
    // Objectives bar (v0.54.3, top center) and capture progress, as facts read off the game (Hud.ReadBar).
    internal class BarFacts
    {
        public const int MaxFlags = 32;   // Arcade HUD revision: large Workshop maps (the cluster wraps rows)
        public bool Bar;                                 // the mode's score is ours to show (Battle, Point Match)
        public int PlayerTeam;
        public int[] Score = { -1, -1 };                 // tickets or points per team, -1 = none
        public int[] Reserve = { -1, -1 };               // Battle: armies (battalions) left, -1 = none
        public int MaxReserve = 3;
        public int Flags;                                // capture points, in letter order
        public string[] Letter = new string[MaxFlags];
        public int[] Owner = new int[MaxFlags];
        public bool[] Contested = new bool[MaxFlags];
        public int Here = -1;                            // index of the flag the player stands in, -1 = none
        // The point the player stands in (CapturePoint fields).
        public bool InPoint, CanCapture = true, PointContested;
        public string PointLetter, PointName;
        public int PointOwner = -1, Pending = -1, Dominant = -1;
        public float Control;
    }

    internal enum CaptureState { None, Idle, Capturing, Neutralizing, Holding, Contested, Losing, Locked }

    internal static class BarModel
    {
        // What the player's presence in a point is doing, from the player's side (CapturePoint.UpdateOwner rules).
        public static CaptureState Capture(BarFacts f)
        {
            if (!f.InPoint) return CaptureState.None;
            if (!f.CanCapture) return CaptureState.Locked;
            int p = f.PlayerTeam;
            if (f.Dominant == p)
            {
                if (f.Pending != p) return CaptureState.Neutralizing;
                return f.PointOwner == p && f.Control >= 1f ? CaptureState.Holding : CaptureState.Capturing;
            }
            if (f.Dominant < 0)
            {
                if (f.PointContested) return CaptureState.Contested;
                return f.PointOwner == p ? CaptureState.Holding : CaptureState.Idle;
            }
            return CaptureState.Losing;
        }

        // "CAPTURING C  ·  Farm"; the name alone when the point has no letter.
        public static string CaptureLabel(BarFacts f)
        {
            var st = Capture(f);
            if (st == CaptureState.None) return null;
            string verb = st == CaptureState.Capturing ? "CAPTURING" : st == CaptureState.Neutralizing ? "NEUTRALIZING"
                : st == CaptureState.Holding ? "HOLDING" : st == CaptureState.Contested ? "CONTESTED"
                : st == CaptureState.Losing ? "LOSING" : st == CaptureState.Locked ? "LOCKED" : null;
            string id = string.IsNullOrEmpty(f.PointLetter) ? "" : f.PointLetter;
            string name = SpawnModel.TitleCase(f.PointName ?? "");
            string head = verb == null ? id : (id.Length > 0 ? verb + " " + id : verb);
            if (name.Length == 0) return head;
            return head.Length == 0 ? name : head + "  ·  " + name;
        }

        // Warning tone for the states that need the player's attention (spec: static Warning for contested).
        public static bool CaptureWarn(BarFacts f)
        {
            var st = Capture(f);
            return st == CaptureState.Contested || st == CaptureState.Losing;
        }

        public static float CaptureFraction(BarFacts f) => f.Control < 0f ? 0f : f.Control > 1f ? 1f : f.Control;

        public static string ScoreText(BarFacts f, int team) => f.Score[team] < 0 ? "" : f.Score[team].ToString();

        // Battle armies left as pips, filled ones on the outside of the bar: left "●●○", right "○●●".
        public static string ReserveText(BarFacts f, int team)
        {
            int n = f.Reserve[team];
            if (n < 0 || f.MaxReserve <= 0) return "";
            if (n > f.MaxReserve) n = f.MaxReserve;
            string on = new string('●', n), off = new string('○', f.MaxReserve - n);
            return team == 0 ? on + off : off + on;
        }

        // The bar is worth showing: a score or at least one flag.
        public static bool BarShown(BarFacts f) => f.Bar && (f.Flags > 0 || f.Score[0] >= 0 || f.Score[1] >= 0);
    }
    // The game's own action prompts (KeyboardGlyphGenerator: Change Fire Mode, Plant Timed Explosive,
    // Respawn, Change Loadout, map-editor triggers...) as one of our prompt specs (PromptModel).
    internal enum GamePromptKind { Single, Axis, Combination, Compound }

    internal static class GamePrompt
    {
        internal static bool LegacyHoldMap;   // set by Plugin: TacticalMap off + MapButton Hold (ViewRouting)

        // Pad button for a game bind under the mod's fixed on-foot layout (Layouts.For(OnFoot)); null = not on the pad.
        public static string PadFor(string bind)
        {
            switch (bind)
            {
                case "Use": return "hold:X";
                case "Fire": return "RT";
                case "Aim": return "LT";
                case "Reload": return "X";
                case "FireMode": return "DUp";
                case "OpenLoadout": return ViewRouting.DeployPad(LegacyHoldMap, false);   // UX-05b: hold View (legacy hold-map mode: hold D-pad up)
                case "Kick": return "R3";
                case "Jump": return "A";
                case "Crouch": return "B";
                case "Prone": return "hold:B";
                case "Sprint": return "L3";
                case "NextWeapon": return "Y";
                case "AimX": case "AimY": return "RS";
                case "Horizontal": case "Vertical": return "LS";
                case "Map": return "View";
                case "Call": return "LB";
            }
            return null;
        }

        static string Bare(string pad) => pad != null && pad.StartsWith("hold:") ? pad.Substring(5) : pad;

        // "padSpec|KeyCode": the pad side from the layout, the keyboard side from the player's own binding
        // (first bind only for two-bind prompts; the label says what they do).
        public static string Spec(GamePromptKind kind, string bind1, string bind2, string key1)
        {
            string p1 = PadFor(bind1), p2 = PadFor(bind2), pad;
            switch (kind)
            {
                case GamePromptKind.Combination: pad = p1 != null && p2 != null ? Bare(p1) + "+" + Bare(p2) : ""; break;
                case GamePromptKind.Compound: pad = p1 != null && p2 != null ? Bare(p1) + " " + Bare(p2) : p1 ?? p2 ?? ""; break;
                default: pad = p1 ?? ""; break;
            }
            return pad + "|" + (string.IsNullOrEmpty(key1) ? "None" : key1);
        }
    }
    // What the Use button would do right now, for actions the game does without a prompt of its own
    // (FpsActorController.UseButtonHeld: the seat under the 3 m use ray, else the nearest ladder; on a ladder, get off).
    internal class InteractFacts
    {
        public bool OnLadder, NearLadder;
        public bool LookSeat, Driver, Gunner, Locked, TakenByFriend, TakenByEnemy;
        public string Vehicle;
    }

    internal static class InteractModel
    {
        // null = nothing to prompt (the game's own prompts come first anyway).
        public static string Label(InteractFacts f)
        {
            if (f.OnLadder) return "Get off ladder";
            if (f.LookSeat)
            {
                if (f.Locked || f.TakenByEnemy) return null;
                string v = string.IsNullOrEmpty(f.Vehicle) ? "vehicle" : HudModel.Short(f.Vehicle, 22);
                string what = f.Driver ? "Drive " + v : f.Gunner ? "Gunner seat  ·  " + v : "Passenger seat  ·  " + v;
                return f.TakenByFriend ? what + "  (take over)" : what;
            }
            return f.NearLadder ? "Climb ladder" : null;
        }
    }
    // HUD layout settings (v0.55): presets, per-element show / opacity / scale, global scale, safe area.
    public enum HudPreset { Minimal, Standard, Detailed, Custom }
    // A HUD panel that goes away while it has nothing new to say (Spec Ops, Nick 27 Dec 2026): there for StaySeconds after the
    // last news, then fades out; back at once with the next.
    internal class QuietPanel
    {
        public const float StaySeconds = 8f, OutSeconds = 0.8f, InSeconds = 0.15f;
        float since;
        public float Alpha { get; private set; }
        public QuietPanel() { Alpha = 1f; }

        public void Wake() { since = 0f; }

        // needed = must stay up now (held button, somebody badly hurt). Returns the opacity.
        public float Step(float dt, bool on, bool needed)
        {
            if (!on || needed) since = 0f; else since += dt;
            bool show = since < StaySeconds;
            float d = dt / (show ? InSeconds : OutSeconds);
            Alpha = show ? System.Math.Min(1f, Alpha + d) : System.Math.Max(0f, Alpha - d);
            return Alpha;
        }
    }

    // What counts as news on the squad panel: another order or number of soldiers, one hurt, down or back up. Healing isn't.
    internal class SquadNews
    {
        int count = -1, order; string posts;
        readonly float[] health = new float[HudModel.MaxSquadShown]; readonly bool[] dead = new bool[HudModel.MaxSquadShown];

        public bool Changed(HudFacts f, out bool critical)
        {
            bool news = f.SquadCount != count || f.SquadOrder != order || f.SquadPosts != posts;
            count = f.SquadCount; order = f.SquadOrder; posts = f.SquadPosts; critical = false;
            for (int i = 0; i < HudModel.SquadShown(f); i++)
            {
                if (f.SquadDead[i] != dead[i] || !f.SquadDead[i] && f.SquadHealth[i] < health[i] - 0.5f) news = true;
                health[i] = f.SquadHealth[i]; dead[i] = f.SquadDead[i];
                critical |= HudModel.MemberCritical(f.SquadHealth[i], f.SquadDead[i]);
            }
            return news;
        }
    }

    internal enum HudElement { Health, Weapon, Objectives, Squad, Extras, Prompts, Hitmarker, Compass }

    internal static class HudLayout
    {
        public const int Count = 8;
        public static readonly string[] Keys = { "Health", "Weapon", "Objectives", "Squad", "Extras", "Prompts", "Hitmarker", "Compass" };
        public static readonly string[] Names = { "Health", "Ammunition and weapon", "Objectives and score", "Squad status", "Grenade and binoculars", "Control prompts", "Hitmarker", "Compass" };

        // Minimal = ammo (plus prompts and hitmarker, which only show when needed). Standard = everything we draw
        // today. Detailed = Standard (UX-02: no longer offered; a stored Detailed becomes Standard at startup).
        public static bool Shows(HudPreset p, HudElement e)
        {
            if (p == HudPreset.Minimal) return e == HudElement.Weapon || e == HudElement.Prompts || e == HudElement.Hitmarker;
            return true;
        }

        public static bool Matches(HudPreset p, bool[] show, int[] opacity, int[] scale)
        {
            if (p == HudPreset.Custom) return false;
            for (int i = 0; i < Count; i++)
                if (show[i] != Shows(p, (HudElement)i) || opacity[i] != 100 || scale[i] != 100) return false;
            return true;
        }

        // After an element was edited: keep the chosen preset if it still describes the HUD, else the first that does, else Custom.
        public static HudPreset Detect(HudPreset current, bool[] show, int[] opacity, int[] scale)
        {
            if (Matches(current, show, opacity, scale)) return current;
            foreach (HudPreset p in new[] { HudPreset.Standard, HudPreset.Minimal, HudPreset.Detailed })
                if (Matches(p, show, opacity, scale)) return p;
            return HudPreset.Custom;
        }

        public static float Fraction(int percent) => percent < 0 ? 0f : percent / 100f;
        public static float Scale(int element, int global) => Fraction(element) * Fraction(global);
        // Safe area: percent of each screen side, on top of the HUD's own margin.
        public static float SafeInset(int percent, float side) => side * (percent < 0 ? 0 : percent > 10 ? 10 : percent) / 100f;
    }
}
