// SO-07 Enhanced Spec Ops threat: the pure part (no Unity; unit tested in tests/So07ThreatTests.cs).
// Nick 25 Dec 2026 ("I like all of those ideas"): a different enemy each mission, an alert level that rises with noise,
// lost objectives and time, a search of the last known position, an extraction that can move, unreliable intel and an
// enemy officer. The runtime (So07Threat.cs) reads native facts and asks this model; SO-04 (encounters), SO-05 (drones)
// and SO-06 (support flares) keep creating their own enemies and only take limits and weights from here.
// Every number here is PROVISIONAL, like the SO-01 and SO-04 budgets.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum EnemyStyle { Random, Regular, Airborne, Armored, Drones, Ambush }

    // What a style changes. Counts are added to the density tables (never below 0); weights multiply the flare choice.
    internal class So07Style
    {
        public string Label = "", Sub = "";
        public int MineLines, Ambushes, Patrols, Bomb, Fpv, Obs;
        public bool Apc;                                   // native vehicle and boat patrols use an APC / attack boat
        public float Patrol = 1f, Paras = 1f, Vehicle = 1f, Air = 1f;   // support flare weights
    }

    internal class So07IntelPick
    {
        public List<int> Reported = new List<int>();       // flag indexes HQ reports a garrison at
        public int False = -1;                             // the reported flag that is really empty (-1 = none)
        public List<int> Missing = new List<int>();        // real garrisons HQ doesn't know about
    }

    // The alert score, 0 to 100. The floor (time on the map, objectives done) never goes down; the rest fades when quiet.
    internal class So07Alert
    {
        public float Floor, Heat;
        public float LastEvent = -999f;
        public float Score { get { return Math.Min(100f, Floor + Heat); } }
        public int Level { get { return So07ThreatModel.LevelOf(Score); } }

        public void Permanent(float add) { Floor = Math.Min(100f, Floor + add); }
        public void Add(float add, float t) { Heat = Math.Min(100f - Floor, Heat + add); LastEvent = t; }

        // One step. contact = a defender sees the team now, noise = someone on the team fired a loud weapon recently.
        // officer = the enemy officer is alive (the response builds faster).
        public void Tick(float dt, float t, bool contact, bool noise, bool officer)
        {
            if (dt <= 0f) return;
            Permanent(So07ThreatModel.TimeRate * dt);
            float up = (contact ? So07ThreatModel.ContactRate : 0f) + (noise ? So07ThreatModel.NoiseRate : 0f);
            if (up > 0f) Add(up * (officer ? So07ThreatModel.OfficerRate : 1f) * dt, t);
            else if (t - LastEvent > So07ThreatModel.QuietAfter) Heat = Math.Max(0f, Heat - So07ThreatModel.FadeRate * dt);
        }
    }

    internal static class So07ThreatModel
    {
        // ---------- enemy styles ----------
        public static readonly So07Style[] Styles =
        {
            new So07Style { Label = "Random each mission", Sub = "The enemy fights differently every mission, and nobody tells you how" },
            new So07Style { Label = "Regular", Sub = "A bit of everything" },
            new So07Style { Label = "Airborne", Sub = "Paratroopers and aircraft answer most calls. Fewer mines", MineLines = -1, Fpv = -1, Paras = 4f, Air = 2f, Vehicle = 0.4f, Patrol = 0.7f },
            new So07Style { Label = "Armored", Sub = "Vehicle patrols bring armor and most calls bring vehicles. Fewer patrols on foot", Patrols = -1, Apc = true, Paras = 0.4f, Vehicle = 4f, Air = 0.7f, Patrol = 0.7f },
            new So07Style { Label = "Drone-heavy", Sub = "More drones, sooner. No road ambushes", Ambushes = -9, Obs = 1, Bomb = 1, Fpv = 2, Paras = 0.6f, Vehicle = 0.6f },
            new So07Style { Label = "Ambush-heavy", Sub = "More mines and roadside ambushes. Fewer patrols and calls", MineLines = 2, Ambushes = 1, Patrols = -1, Bomb = -1, Paras = 0.7f, Vehicle = 0.7f, Air = 0.5f, Patrol = 1.5f },
        };
        public static So07Style Of(EnemyStyle s) { return Styles[Math.Max(0, Math.Min(Styles.Length - 1, (int)s))]; }

        // Random: any style except Random, not the one from the mission before (last), and no Airborne while the support
        // flares are off (it would look like Regular). A fixed encounter seed ignores last, so it repeats.
        public static EnemyStyle Pick(EnemyStyle set, int seed, bool fixedSeed, EnemyStyle last, bool flares)
        {
            if (set != EnemyStyle.Random) return set;
            var l = new List<EnemyStyle> { EnemyStyle.Regular, EnemyStyle.Airborne, EnemyStyle.Armored, EnemyStyle.Drones, EnemyStyle.Ambush };
            if (!flares) l.Remove(EnemyStyle.Airborne);
            if (!fixedSeed) l.Remove(last);
            return l[new Random(seed ^ 0x707).Next(l.Count)];
        }

        // A table value plus the style's change. A type the density has none of stays off, except on Standard and Heavy
        // where a style may bring it in. Light never gets more than its table.
        public static int Count(int table, int change, int density)
        {
            if (change > 0 && density < 1) change = 0;
            return Math.Max(0, table + change);
        }

        // Weight of a support flare kind ("patrols", "paras", "vehicle", "air") for a style at an alert level.
        // SO-08: an armored enemy moves more by road, an airborne one less.
        public static float ConvoyWeight(EnemyStyle s) { return s == EnemyStyle.Armored ? 1.4f : s == EnemyStyle.Airborne ? 0.5f : 1f; }

        public static float Weight(EnemyStyle s, string kind, int level)
        {
            var st = Of(s);
            float hot = level >= 3 ? 1.5f : level == 2 ? 1.2f : 1f;    // the higher the alert, the more often it is real support
            switch (kind)
            {
                case "patrols": return st.Patrol;
                case "paras": return st.Paras * hot;
                case "vehicle": return st.Vehicle * hot;
                case "air": return st.Air * hot;
                default: return 1f;
            }
        }

        // ---------- rising alert ----------
        public const float TimeRate = 1f / 60f;            // 1 point a minute, just for being there
        public const float ObjectiveDone = 12f;
        public const float ContactRate = 0.25f, NoiseRate = 0.35f, OfficerRate = 1.5f;   // points a second
        public const float Blast = 3f, BlastGap = 5f;      // an explosion your team caused, counted at most every 5 s
        public const float Report = 8f;                    // an enemy call for support went through
        public const float QuietAfter = 45f, FadeRate = 0.15f;
        public static readonly float[] LevelAt = { 0f, 25f, 50f, 75f };
        public static readonly string[] LevelNames = { "Quiet", "Suspicious", "Alarmed", "Full alert" };
        // A level is only given up well below where it started, so it doesn't flicker (and the radio doesn't repeat).
        public const float LevelSlack = 8f;

        public static int LevelOf(float score)
        {
            int l = 0;
            for (int i = 1; i < LevelAt.Length; i++) if (score >= LevelAt[i]) l = i;
            return l;
        }
        public static int NextLevel(int now, float score)
        {
            int l = LevelOf(score);
            if (l >= now) return l;
            return score < LevelAt[now] - LevelSlack ? l : now;
        }

        // Support calls: time between flares and extra calls. The officer speeds them up; without him they are slow.
        public static float Cooldown(int level, int officer)   // officer: 1 alive, 0 there never was one, -1 killed
        {
            float f = level <= 0 ? 1.25f : level == 1 ? 1f : level == 2 ? 0.8f : 0.6f;
            return f * (officer > 0 ? 0.75f : officer < 0 ? 1.75f : 1f);
        }
        public static int ExtraCalls(int level, int density) { return density < 1 ? 0 : level >= 3 ? 2 : level == 2 ? 1 : 0; }

        // SO-04 / SO-05 limits that follow the alert level.
        public static int ExtraHunters(int level, int density) { return density >= 1 && level >= 3 ? 1 : 0; }
        public static float HunterContactScale(int level, int officer) { return (level >= 3 ? 0.5f : level == 2 ? 0.75f : 1f) * (officer < 0 ? 1.5f : 1f); }
        public static float CounterChance(float table, int level) { return Math.Min(1f, table + (level >= 3 ? 0.25f : level == 2 ? 0.1f : 0f)); }
        public static float DroneCooldown(int level, EnemyStyle s) { return (level >= 3 ? 0.6f : level == 2 ? 0.8f : 1f) * (s == EnemyStyle.Drones ? 0.7f : 1f); }
        public const float WatchfulDetection = 1.25f;      // Alarmed: guards who haven't seen you yet look farther

        // ---------- search of the last known position ----------
        public const float LoseSight = 20f;                // nobody has seen you this long: they stop knowing where you are
        public const float SearchStep = 18f;               // time at one search point before the next
        public const int SearchSteps = 6;
        public const float SendRange = 400f, SendGap = 45f, SendAfter = 6f;   // a patrol sent to a sighting

        // Search point i: the last known position first, then a widening spiral around it.
        public static float[] SearchPoint(float[] last, int i, float turn)
        {
            if (i <= 0) return new[] { last[0], last[1], last[2] };
            double a = turn + i * 2.4;                     // golden angle: spreads the points without repeating a side
            float r = 15f + 12f * i;
            return new[] { last[0] + (float)Math.Cos(a) * r, last[1], last[2] + (float)Math.Sin(a) * r };
        }

        // Why no idle patrol is sent to a sighting now (null = send).
        public static string SendProblem(int level, float seenFor, float sinceLast, bool exfilCalled)
        {
            if (level < 1) return "enemy still quiet";
            if (exfilCalled) return "exfil called";
            if (seenFor < SendAfter) return "seen for " + seenFor.ToString("0") + " s";
            if (sinceLast < SendGap) return "sent one " + sinceLast.ToString("0") + " s ago";
            return null;
        }

        // ---------- extraction that can move ----------
        public const float LzHotRadius = 90f;
        public const int LzHotCount = 3;
        public static readonly float[] DivertChance = { 0.4f, 0.65f, 0.8f };
        public const float DivertMinHeli = 130f;           // the helicopter is still this far out
        public const float DivertPlayerNear = 45f;         // you're already on the landing zone: it comes anyway
        public const float NewLzMin = 120f, NewLzPlayerMax = 600f;

        // Why the landing zone stays where it is (null = move it).
        public static string DivertProblem(bool used, bool landing, bool boarded, float heliDist, int hot, float playerDist)
        {
            if (used) return "already moved once";
            if (boarded) return "player aboard";
            if (landing || heliDist < DivertMinHeli) return "helicopter is landing";
            if (hot < LzHotCount) return hot + " enemies near the landing zone";
            if (playerDist < DivertPlayerNear) return "player is on the landing zone";
            return null;
        }

        // Score for a new landing zone; negative = not usable. Close to the player, away from enemies and the old one.
        public static float LzScore(float fromOld, float fromPlayer, int enemiesNear)
        {
            if (fromOld < NewLzMin || fromPlayer > NewLzPlayerMax || enemiesNear >= LzHotCount) return -1f;
            float s = 1000f - fromPlayer - enemiesNear * 150f;
            return s < 0f ? 0f : s;
        }

        // ---------- unreliable intel ----------
        public const float MissChance = 0.35f, FalseChance = 0.6f, StrongholdChance = 0.6f;
        public const int StrongholdBots = 4;
        public const int MaxReported = 4;                  // with a garrison at every flag (IM-02) the radio line would list half the map
        public const float ConfirmRadius = 70f;

        public static So07IntelPick Intel(IList<int> garrisons, IList<int> empty, Random rng)
        {
            var p = new So07IntelPick();
            foreach (var g in garrisons) (rng.NextDouble() < MissChance ? p.Missing : p.Reported).Add(g);
            if (empty.Count > 0 && garrisons.Count > 0 && rng.NextDouble() < FalseChance)
            {
                p.False = empty[rng.Next(empty.Count)];
                p.Reported.Add(p.False);
            }
            while (p.Reported.Count > MaxReported)
            {
                int k = rng.Next(p.Reported.Count);
                if (p.Reported[k] == p.False) continue;
                p.Missing.Add(p.Reported[k]); p.Reported.RemoveAt(k);
            }
            // The order must not give the false one away.
            for (int i = p.Reported.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); int t = p.Reported[i]; p.Reported[i] = p.Reported[j]; p.Reported[j] = t; }
            return p;
        }

        public static string IntelLine(IList<string> names)
        {
            if (names.Count == 0) return "We have nothing solid on enemy outposts. Expect company anywhere.";
            string list = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
            return "Intel puts enemy outposts at " + list + ". It's a few hours old, so don't bet on it.";
        }

        // ---------- radio lines ----------
        public static string LevelLine(int level)
        {
            switch (level)
            {
                case 1: return "They know something's wrong. Patrols are starting to look around.";
                case 2: return "They're on alert now. Expect more support to come their way.";
                case 3: return "Every enemy in the area is looking for you. Finish it and get out.";
                default: return "They're settling down again. Keep it quiet.";
            }
        }
    }
}
