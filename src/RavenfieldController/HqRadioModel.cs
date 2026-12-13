// Arcade HUD revision (Nick 12 Dec 2026): occasional HQ radio outside Spec Ops, on the existing radio device.
// Pure scheduling and wording (tests/HqRadioTests.cs). Events come only from real gameplay: an objective changing
// hands (seen identically by every co-op player, no network), a friendly soldier acquiring an enemy tank or
// aircraft (where that AI runs), and a team's reinforcements running low. Shared lines name an objective as the
// reference, never "your position" or a clock face. No squad chatter (dropped by Nick), no voice.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum HqLevel { Off, Low, Normal }
    internal enum HqKind { Lost, Secured, Neutralized, EnemyArmor, EnemyAir, ReinforcementsLow, EnemyReinforcementsLow }
    internal enum HqSpeaker { Command, Recon }

    internal sealed class HqEvent
    {
        public HqKind Kind;
        public float Time;            // when it happened (seconds, game clock)
        public string Objective;      // display name of the objective it concerns or is measured from
        public int Meters;            // intel: distance from the objective
        public string Direction;      // intel: 8-point direction from the objective ("northeast")
        public string ContactKey;     // intel: the enemy vehicle or soldier, so several reporters make one report
        public string What;           // intel: "armor", "helicopter", "jet"
    }

    internal static class HqRadioModel
    {
        public const float Warmup = 15f;          // no lines in a match's first seconds (initial owners, a guest's first sync)
        public const float StaleAfter = 8f;       // a queued line older than this is dropped, never said late
        public const float BurstWindow = 2f;      // 3+ objective changes this close together = a bulk sync, not news
        public const int BurstCount = 3;
        public const int QueueMax = 3;

        public static float MinGap(HqLevel l) => l == HqLevel.Low ? 45f : 20f;

        public static bool Allowed(HqLevel l, HqKind k)
        {
            if (l == HqLevel.Off) return false;
            if (l == HqLevel.Low) return k == HqKind.Lost || k == HqKind.Secured || k == HqKind.ReinforcementsLow;
            return true;
        }

        // Higher speaks first.
        public static int Priority(HqKind k)
        {
            switch (k)
            {
                case HqKind.Lost: return 6;
                case HqKind.ReinforcementsLow: return 5;
                case HqKind.Secured: return 4;
                case HqKind.EnemyArmor: case HqKind.EnemyAir: return 3;
                case HqKind.Neutralized: return 2;
                default: return 1;
            }
        }

        public static bool IsObjective(HqKind k) => k == HqKind.Lost || k == HqKind.Secured || k == HqKind.Neutralized;

        // Duplicate keys: the same objective news, the same intel class near the same objective, the same contact.
        public static string DedupeKey(HqEvent e)
        {
            if (IsObjective(e.Kind)) return "obj|" + e.Kind + "|" + e.Objective;
            if (e.Kind == HqKind.EnemyArmor || e.Kind == HqKind.EnemyAir) return "intel|" + e.Kind + "|" + e.Objective;
            return "k|" + e.Kind;
        }
        public static float DedupeFor(HqKind k)
        {
            if (IsObjective(k)) return 45f;
            if (k == HqKind.EnemyArmor || k == HqKind.EnemyAir) return 120f;
            return 1e9f;   // reinforcements: once per match
        }
        public const float ContactFor = 180f;

        public static HqSpeaker Speaker(HqKind k) => k == HqKind.EnemyArmor || k == HqKind.EnemyAir ? HqSpeaker.Recon : HqSpeaker.Command;

        // 10 m steps under 100 m, 50 m under 500 m, 100 m beyond (boundaries: 95 -> 100, 475 -> 500, 525 -> 500).
        public static int RoundMeters(float m)
        {
            if (m < 0f) m = 0f;
            int step = m < 95f ? 10 : m < 475f ? 50 : 100;
            return (int)(Math.Round(m / step, MidpointRounding.AwayFromZero) * step);
        }

        static readonly string[] Dirs = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };

        // 8-point direction of a world offset (x east, z north), world +Z = north.
        public static string Direction(float dx, float dz)
        {
            double deg = Math.Atan2(dx, dz) * 180.0 / Math.PI;
            if (deg < 0) deg += 360.0;
            int i = (int)Math.Floor((deg + 22.5) / 45.0) % 8;
            return Dirs[i];
        }

        static readonly string[] SecuredLines =
        {
            "All units, friendly forces have secured {0}.",
            "All units, {0} is ours. Good work.",
            "All units, be advised: we now hold {0}.",
            "Friendly forces have taken {0}. Hold it.",
        };
        static readonly string[] LostLines =
        {
            "All units, be advised: we've lost {0}.",
            "All units, enemy forces have taken {0}.",
            "{0} has fallen to the enemy. Retake it if you can.",
            "All units, {0} is in enemy hands.",
        };
        static readonly string[] NeutralLines =
        {
            "All units, we no longer control {0}.",
            "Heads up, {0} has been neutralized.",
            "All units, {0} is contested ground now.",
        };
        static readonly string[] IntelLines =
        {
            "All units, enemy {0} reported {1}.",
            "All units, be advised: enemy {0} spotted {1}.",
            "Eyes on enemy {0}, {1}.",
        };
        static readonly string[] OurLowLines =
        {
            "All units, our reinforcements are running low. Make every life count.",
            "Be advised, we're running out of reinforcements.",
            "All units, reinforcements are nearly spent. Hold what we have.",
        };
        static readonly string[] EnemyLowLines =
        {
            "All units, enemy reinforcements are running low. Keep up the pressure.",
            "The enemy is almost out of reinforcements. Push them.",
            "Enemy reserves are nearly spent. Keep pushing.",
        };

        // "300 meters northeast of Farm", or "near Farm" when it's right there.
        public static string Where(HqEvent e)
        {
            if (e.Meters < 75 || string.IsNullOrEmpty(e.Direction)) return "near " + e.Objective;
            return e.Meters + " meters " + e.Direction + " of " + e.Objective;
        }

        public static string Line(HqEvent e, Func<int, int> pick)
        {
            switch (e.Kind)
            {
                case HqKind.Secured: return string.Format(One(SecuredLines, pick), e.Objective);
                case HqKind.Lost: return string.Format(One(LostLines, pick), e.Objective);
                case HqKind.Neutralized: return string.Format(One(NeutralLines, pick), e.Objective);
                case HqKind.EnemyArmor: case HqKind.EnemyAir: return string.Format(One(IntelLines, pick), e.What, Where(e));
                case HqKind.ReinforcementsLow: return One(OurLowLines, pick);
                case HqKind.EnemyReinforcementsLow: return One(EnemyLowLines, pick);
            }
            return null;
        }

        static string One(string[] a, Func<int, int> pick) { int i = pick != null ? pick(a.Length) : 0; return a[Math.Max(0, Math.Min(a.Length - 1, i))]; }

        // How long the line stays up: the game's typing plus reading time, 5-9 s.
        public static float HoldSeconds(string text) => Math.Max(5f, Math.Min(9f, 3f + (text ?? "").Length * 0.06f));

        // Reinforcements are low under a quarter of the most the team had this match (Battle tickets).
        public static bool TicketsLow(int now, int most) => most >= 40 && now >= 0 && now * 4 < most;
    }

    // Queue, cooldowns, duplicate suppression, stale drop and match reset.
    internal sealed class HqScheduler
    {
        readonly List<HqEvent> queue = new List<HqEvent>();
        readonly Dictionary<string, float> said = new Dictionary<string, float>();
        readonly List<float> objectiveTimes = new List<float>();
        float matchStart = float.NegativeInfinity, lastSpoke = float.NegativeInfinity, burstUntil = float.NegativeInfinity;
        public string LastReason = "";

        public int Queued => queue.Count;

        public void Reset(float now)
        {
            queue.Clear(); said.Clear(); objectiveTimes.Clear();
            matchStart = now; lastSpoke = float.NegativeInfinity; burstUntil = float.NegativeInfinity;
            LastReason = "reset";
        }

        // Returns true if the event was queued; LastReason says why not.
        public bool Offer(HqEvent e, HqLevel level, float now)
        {
            if (!HqRadioModel.Allowed(level, e.Kind)) { LastReason = "level"; return false; }
            if (now - matchStart < HqRadioModel.Warmup) { LastReason = "warmup"; return false; }
            if (HqRadioModel.IsObjective(e.Kind))
            {
                objectiveTimes.Add(now);
                objectiveTimes.RemoveAll(x => now - x > HqRadioModel.BurstWindow);
                if (objectiveTimes.Count >= HqRadioModel.BurstCount)
                {
                    burstUntil = now + HqRadioModel.BurstWindow;
                    queue.RemoveAll(q => HqRadioModel.IsObjective(q.Kind));
                    LastReason = "burst"; return false;
                }
                if (now < burstUntil) { LastReason = "burst"; return false; }
            }
            string key = HqRadioModel.DedupeKey(e);
            float t;
            if (said.TryGetValue(key, out t) && now - t < HqRadioModel.DedupeFor(e.Kind)) { LastReason = "duplicate"; return false; }
            if (e.ContactKey != null && said.TryGetValue("c|" + e.ContactKey, out t) && now - t < HqRadioModel.ContactFor) { LastReason = "duplicate contact"; return false; }
            foreach (var q in queue)
                if (HqRadioModel.DedupeKey(q) == key || (e.ContactKey != null && q.ContactKey == e.ContactKey)) { LastReason = "already queued"; return false; }
            // An objective that changes again before it is announced: the newest news replaces the old.
            if (HqRadioModel.IsObjective(e.Kind)) queue.RemoveAll(q => HqRadioModel.IsObjective(q.Kind) && q.Objective == e.Objective);
            queue.Add(e);
            if (queue.Count > HqRadioModel.QueueMax)
            {
                HqEvent worst = queue[0];
                foreach (var q in queue) if (HqRadioModel.Priority(q.Kind) < HqRadioModel.Priority(worst.Kind)) worst = q;
                queue.Remove(worst);
            }
            LastReason = "queued"; return true;
        }

        // The line to say now, or null. canSpeak = the radio is free (no scripted line showing).
        public HqEvent Next(HqLevel level, float now, bool canSpeak)
        {
            queue.RemoveAll(q => now - q.Time > HqRadioModel.StaleAfter);
            if (queue.Count == 0 || !canSpeak || level == HqLevel.Off) return null;
            if (now - lastSpoke < HqRadioModel.MinGap(level)) return null;
            HqEvent best = null;
            foreach (var q in queue)
                if (best == null || HqRadioModel.Priority(q.Kind) > HqRadioModel.Priority(best.Kind)) best = q;
            queue.Remove(best);
            lastSpoke = now;
            said[HqRadioModel.DedupeKey(best)] = now;
            if (best.ContactKey != null) said["c|" + best.ContactKey] = now;
            return best;
        }
    }
}
