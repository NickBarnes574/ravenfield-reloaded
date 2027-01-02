// Difficulty and support of Reloaded's own missions (menu rebuild step 4, Nick 2 Jan 2027). Both live in MatchSettings.Fields
// under Spec Ops, like every rule of ours. Support is not a rule of its own: picking None, Standard or Full writes the
// fire support, drone and vehicle drop rules, so their own rows always show what is really on. Pure.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal static class MissionSetup
    {
        public const string KLevel = "x:own.level";       // absent = Standard: how our maps played before there was a choice
        public const string KSupport = "x:own.support";   // "1" = support was set once; without it a mission starts with Standard
        public const int Relaxed = 0, Standard = 1, Brutal = 2;
        public static string[] Levels { get { return So01Settings.Densities; } }

        // ---------- difficulty ----------
        public static int Level(IDictionary<string, string> f)
        {
            string v; int i;
            return f != null && f.TryGetValue(KLevel, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? Math.Max(0, Math.Min(2, i)) : Standard;
        }
        public static void SetLevel(IDictionary<string, string> f, int level) { if (level == Standard) f.Remove(KLevel); else f[KLevel] = level.ToString(CultureInfo.InvariantCulture); }
        // The numbers behind it are in the map's plugin (Difficulty.cs there).
        public static string About(int level)
        {
            return level == Relaxed ? "Fewer guards and more time" : level == Brutal ? "Sharper enemies and less time" : "The mission as it was made";
        }

        // ---------- support ----------
        public const int None = 0, Full = 2, Custom = 3;
        public static readonly string[] Supports = { "None", "Standard", "Full", "Custom" };
        public static readonly int[] Drops = { 0, 1, 3 };                          // vehicles on call
        static readonly int[] limits = { 0, FireSettings.DefaultLimit, 2 * FireSettings.DefaultLimit }, charges = { 0, So05Settings.DefaultCharges, 2 * So05Settings.DefaultCharges };
        static int Calls(int level, FireKind k) { return Math.Min(FireSettings.MaxCalls, level * FireSettings.Default(k)); }

        static IEnumerable<string> Keys { get { return FireSettings.Keys.Concat(new[] { So05Settings.KOn, So05Settings.KRecon, So05Settings.KBomb, So05Settings.KFpv, So03DropModel.KOn, So03DropModel.KP1 }); } }
        public static bool Untouched(IDictionary<string, string> f) { return !f.ContainsKey(KSupport) && !Keys.Any(f.ContainsKey); }

        // vehicles = the drop slots for that many vehicles (So03Drops.Usual), "" when the game has none.
        public static void SetSupport(IDictionary<string, string> f, int level, Func<int, string> vehicles)
        {
            foreach (var k in Keys.ToList()) f.Remove(k);
            f[KSupport] = "1";
            if (level <= None || level > Full) return;
            var inv = CultureInfo.InvariantCulture;
            f[FireSettings.KOn] = f[So05Settings.KOn] = f[So03DropModel.KOn] = "1";
            if (level == Full)
            {
                f[FireSettings.KMax] = limits[level].ToString(inv);
                foreach (var k in FireSettings.Kinds) f[FireSettings.Key(k)] = Calls(level, k).ToString(inv);
                f[So05Settings.KRecon] = f[So05Settings.KBomb] = f[So05Settings.KFpv] = charges[level].ToString(inv);
            }
            string v = vehicles != null ? vehicles(Drops[level]) : "";
            if (!string.IsNullOrEmpty(v)) f[So03DropModel.KP1] = v;
        }

        // Which of them the rules add up to. The kind of vehicle doesn't matter, only how many.
        public static int Support(IDictionary<string, string> f)
        {
            if (Untouched(f)) return Standard;
            var fire = FireSettings.From(f); var drones = So05Settings.From(f); var drops = So03Settings.From(f);
            if (!fire.On && !drones.On && !drops.On) return None;
            for (int l = Standard; l <= Full; l++)
            {
                int n = drops.Count(1);
                if (fire.On && drones.On && drops.On && (n == Drops[l] || n == 0) && fire.Limit == limits[l] && FireSettings.Kinds.All(k => fire.Calls[(int)k] == Calls(l, k))
                    && drones.Recon == charges[l] && drones.Bomb == charges[l] && drones.Fpv == charges[l]) return l;
            }
            return Custom;
        }
        // The next choice; from Custom to the nearest end.
        public static int Next(int now, int d) { return now == Custom ? (d > 0 ? None : Full) : (now + d + 3) % 3; }
        public static string SupportAbout(int s) { return s == None ? "Only what your squad carries" : s == Custom ? "Your own mix" : "Strikes, drones and vehicles"; }

        // "6 strikes  ·  6 drones  ·  1 vehicle"
        public static string SupportLine(IDictionary<string, string> f)
        {
            var fire = FireSettings.From(f); var drones = So05Settings.From(f); var drops = So03Settings.From(f);
            var p = new List<string>();
            if (fire.On && fire.Total > 0) p.Add(Count(fire.Total, "strike"));
            if (drones.On && drones.Total > 0) p.Add(Count(drones.Total, "drone"));
            if (drops.On && drops.Count(1) > 0) p.Add(Count(drops.Count(1), "vehicle"));
            return p.Count == 0 ? "None" : string.Join("  ·  ", p.ToArray());
        }
        static string Count(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }

        // ---------- enemy skill ----------
        // The game's soldiers are Normal; those a mission made better on purpose stay as they are.
        public const int SkillNormal = 1;
        public static int Skill(int level, int now) { return now != SkillNormal || level == Standard ? now : level == Relaxed ? 0 : 2; }
    }
}
