// SO-09 attack dogs and handlers: the rules (pure, tests/So09DogTests.cs). Runtime in So09Dogs.cs, the dog itself in So09DogMesh.cs.
//
// Nick 27 Dec 2026: "Introduce dog handlers and attack dogs that try to sniff out the other team when searching. They should
// spawn periodically but not every time. Maybe there's a threshold or trigger that determines when they would spawn."
// The trigger: the enemy has had your team in sight for a while, then lost it for a while. Each time that happens the enemy
// may send for a dog team; a no makes the next yes likelier. The dog never knows where you are: it follows the ground your
// team really walked on in the last minutes. Water and vehicles leave no scent.
// Nick 27 Dec, later: "I haven't seen any dogs either. It would be cool to maybe have dog handlers spawn regularly as well".
// So most missions also start with handlers on duty: a soldier of a foot patrol or an objective's guards has a dog with him.
// No extra soldiers, and no main threat (SO-11): these dogs notice less, warn you first, and only track when their patrol searches.
// Every number is PROVISIONAL until it has been played.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // Where the team walked. One list for the whole team.
    internal class ScentTrail
    {
        public struct Mark { public float X, Y, Z, At; }
        readonly List<Mark> marks = new List<Mark>();
        public int Count { get { return marks.Count; } }
        public void Clear() { marks.Clear(); }

        static float Flat(Mark m, float x, float z) { float dx = m.X - x, dz = m.Z - z; return (float)Math.Sqrt(dx * dx + dz * dz); }

        // Someone of the team stands here. A place walked over again only gets fresher.
        public void Walk(float x, float y, float z, float t)
        {
            marks.RemoveAll(m => t - m.At > So09DogModel.ScentLife);
            for (int i = marks.Count - 1; i >= 0; i--)
                if (Flat(marks[i], x, z) < So09DogModel.ScentStep && Math.Abs(marks[i].Y - y) < 3f) { var m = marks[i]; m.At = t; marks[i] = m; return; }
            marks.Add(new Mark { X = x, Y = y, Z = z, At = t });
        }

        // The freshest scent within reach of the nose, newer than what the dog already followed.
        public bool Freshest(float x, float y, float z, float t, float newerThan, out Mark best)
        {
            best = new Mark { At = newerThan }; bool any = false;
            foreach (var m in marks)
                if (m.At > best.At && t - m.At <= So09DogModel.ScentLife && Flat(m, x, z) <= So09DogModel.Nose && Math.Abs(m.Y - y) < 6f) { best = m; any = true; }
            return any;
        }
    }

    internal enum DogState { Heel, Cast, Track, Alert, Attack, Bay, Guard, Dead }

    internal static class So09DogModel
    {
        public static readonly int[] Teams = { 1, 1, 2 };         // most dog teams in one mission: Light, Standard, Heavy
        public static readonly int[] Dogs = { 1, 1, 2 };
        public static readonly int[] Soldiers = { 2, 3, 3 };      // with the handler
        public static readonly float[] Chance = { 0.35f, 0.5f, 0.6f };
        public const float ChanceMore = 0.2f;                     // added after every time they didn't come
        public const float ContactNeeded = 12f;                   // seconds in the enemy's sight, all together, since the mission start or the last dog team
        public const float LostMin = 35f, LostMax = 240f;         // how long they must have lost you; later it's too old
        public const float TeamGap = 360f;
        public const float SpawnMin = 90f, SpawnMax = 500f;       // from the last known position

        // ---------- handlers on duty from the start ----------
        // One roll for each dog, by difficulty. The first goes to a foot patrol, the second to an objective's guards, and so on.
        static readonly float[][] Watch = { new[] { 0.8f }, new[] { 0.95f, 0.6f }, new[] { 1f, 0.85f, 0.5f } };
        public static int WatchDogs(int density, bool tiny, Func<double> roll)
        {
            int n = 0;
            foreach (var chance in Watch[density]) if (roll() < chance) n++;
            return tiny ? Math.Min(n, 1) : n;
        }
        public const float WatchClear = 60f, WatchSetup = 240f;   // never appears this close to you; seconds to find soldiers for all of them
        public const float WatchSight = 20f, WatchSense = 5f;     // a calm dog notices less than one that is hunting; half as far when you lie down
        public const float WatchHeard = 130f;                     // HQ warns you once
        // Seconds a calm dog needs until it is sure. It stands still and growls all that time.
        public static float WatchNeed(float dist) { return 1.2f + 2.8f * Math.Max(0f, Math.Min(1f, (dist - WatchSense) / (WatchSight - WatchSense))); }
        public static bool WatchNotices(float dist, bool clear, bool prone) { float k = prone ? 0.5f : 1f; return dist <= WatchSense * k || clear && dist <= WatchSight * k; }

        // A team that hasn't moved for this long on the way to you can't get there.
        public const float StuckSeconds = 45f, StuckMove = 6f;

        // Why no dog team comes now (null = roll for it).
        public static string Problem(bool on, int density, int used, bool alive, float contact, float unseen, float sinceLast, bool exfil, bool rolled)
        {
            if (!on) return "off";
            if (used >= Teams[density]) return "all used";
            if (alive) return "one is out";
            if (exfil) return "extraction";
            if (contact < ContactNeeded) return "not enough contact";
            if (unseen < LostMin) return "they still know where you are";
            if (unseen > LostMax) return "lost too long ago";
            if (sinceLast < TeamGap) return "too soon";
            return rolled ? "decided already" : null;
        }
        public static float ChanceNow(int density, int misses) { return Math.Min(1f, Chance[density] + ChanceMore * misses); }

        // ---------- the nose ----------
        public const float ScentLife = 300f, ScentStep = 4f, Nose = 14f;
        public const int CastPoints = 9;                          // places to try before they give up
        public const float CastSeconds = 14f;                     // at most this long on the way to one of them

        // ---------- noticing someone ----------
        public const float SightRange = 32f, SenseRange = 8f;     // with a clear line; through bushes and walls
        public static bool Notices(float dist, bool clear) { return dist <= SenseRange || clear && dist <= SightRange; }
        public const float AlertSeconds = 1.6f;                   // it stops and barks before it runs: your warning

        // ---------- moving ----------
        public const float WalkSpeed = 1.5f, TrackSpeed = 3.4f, HeelSpeed = 6f, RunSpeed = 8.5f, Grip = 14f;
        public const float LeadMax = 16f, LeadGo = 9f, WaitMax = 25f;            // it waits for the handler when it is this far ahead, and goes on again at LeadGo
        public static bool Waits(bool waiting, float ahead) { return ahead > (waiting ? LeadGo : LeadMax); }

        // ---------- biting ----------
        public const float BiteRange = 1.7f, BiteReach = 2.3f, BiteWind = 0.35f, BiteEvery = 1.5f;
        public const float BiteDamage = 22f, BiteBalance = 35f;   // about five bites; a dog alone doesn't throw you over at once
        public const float ChaseMax = 25f, ChaseLeash = 90f;      // seconds without reaching you, metres from where it started
        // Seated, on a roof, in deep water: it can't get there. It stands and barks instead.
        public static bool OutOfReach(bool seated, bool swimming, float flat, float height, float pathEndToTarget)
        {
            return seated || swimming || flat < 4f && height > 1.9f || pathEndToTarget > 4f;
        }
        public const float BayEvery = 5f;                         // a barking dog tells the others where you are this often

        // ---------- being shot ----------
        public const float Health = 70f;
        public const float SquadRange = 40f, SquadDamage = 24f, SquadTick = 0.5f;
        // Your squad has no native way to aim at an animal, so hits are rolled, like against drones. Chance a second.
        public static float SquadHit(float dist, bool attacking)
        {
            if (dist > SquadRange) return 0f;
            return (attacking ? 0.42f : 0.28f) * (1f - 0.75f * dist / SquadRange);
        }
        public static float Rammed(float speed) { return speed < 3f ? 0f : speed * 12f; }

        // ---------- sounds, generated ----------
        public const int Rate = 22050;
        public enum Sound { Bark, Growl, Yelp }
        // Buzzing voice through two mouth resonances, some breath on top.
        public static float[] Voice(Sound s, int seed)
        {
            float len = s == Sound.Bark ? 0.26f : s == Sound.Growl ? 1.4f : 0.34f;
            var d = new float[(int)(Rate * len)]; var rng = new Random(seed);
            float phase = 0f, a1 = 0f, a2 = 0f, b1 = 0f, b2 = 0f, peak = 0f, vary = 0.92f + (float)rng.NextDouble() * 0.16f;
            for (int i = 0; i < d.Length; i++)
            {
                float k = i / (float)d.Length, t = i / (float)Rate, pitch, env, breath, f1, f2;
                switch (s)
                {
                    case Sound.Bark: pitch = (300f + 210f * (float)Math.Sin(Math.PI * Math.Min(1f, k * 1.7f)) - 120f * k) * vary; env = Math.Min(1f, k * 28f) * (float)Math.Pow(1f - k, 1.7); breath = 0.45f; f1 = 720f + 420f * (float)Math.Sin(Math.PI * k); f2 = 1750f; break;
                    case Sound.Growl: pitch = (62f + 7f * (float)Math.Sin(t * 9f)) * vary; env = Math.Min(1f, k * 6f) * Math.Min(1f, (1f - k) * 5f) * (0.75f + 0.25f * (float)Math.Sin(t * 150f)); breath = 0.35f; f1 = 420f; f2 = 1100f; break;
                    default: pitch = (1150f - 620f * k) * vary; env = Math.Min(1f, k * 30f) * (1f - k); breath = 0.08f; f1 = 1300f; f2 = 2500f; break;
                }
                phase += pitch / Rate; phase -= (float)Math.Floor(phase);
                float x = phase * 2f - 1f + ((float)rng.NextDouble() * 2f - 1f) * breath;
                float y = Resonate(x, f1, 5f, ref a1, ref a2) + 0.55f * Resonate(x, f2, 6f, ref b1, ref b2) + 0.12f * x;
                d[i] = y * env; peak = Math.Max(peak, Math.Abs(d[i]));
            }
            for (int i = 0; i < d.Length; i++) d[i] *= 0.9f / Math.Max(peak, 1e-6f);
            return d;
        }
        // One band of a state variable filter.
        static float Resonate(float x, float hz, float q, ref float low, ref float band)
        {
            float f = 2f * (float)Math.Sin(Math.PI * hz / Rate);
            low += f * band; float high = x - low - band / q; band += f * high;
            return band / q;
        }
    }
}
