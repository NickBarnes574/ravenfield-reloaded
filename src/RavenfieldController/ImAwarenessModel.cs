// IM-03 regional awareness: the pure part (no Unity; unit tested in tests/ImAwarenessTests.cs).
// A contact is a place where the enemy saw or heard your team. It is made only by someone who really sensed you, it
// moves while they keep sensing you, and it expires. A report tells squads near the contact, after a delay, once: a squad
// that was only told about you never passes it on.
// Numbers are PROVISIONAL (Nick, 14 Dec: "Treat all proposed population limits as provisional").
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal class ImContact
    {
        public int Id;
        public float[] Pos;
        public float FirstAt, SeenAt;
        public string Source = "";            // sight / drone / helicopter / noise
        public bool Confirmed;                // noise alone isn't
        public float[] SentPos; public float SentAt = -999f; public bool SentConfirmed;
        public override string ToString() { return "contact " + Id + " (" + Source + ")"; }
    }

    internal class ImReport { public ImContact Contact; public float[] Pos; public float SeenAt, At; public bool Confirmed, Air; }

    internal class ImContacts
    {
        public readonly List<ImContact> All = new List<ImContact>();
        public readonly List<ImReport> Pending = new List<ImReport>();
        int next = 1;
        ImContact primary;

        public void Clear() { All.Clear(); Pending.Clear(); next = 1; primary = null; }

        // A sighting or a sound. The nearest live contact within 40 m is the same one: it moves there. A sound never
        // moves a confirmed contact, because nobody knows where exactly it came from.
        public ImContact Sense(float[] pos, float t, string source)
        {
            bool confirmed = source != "noise";
            ImContact c = null; float best = ImAwarenessModel.Same;
            foreach (var x in All) { float d = ImAwarenessModel.Ground(x.Pos, pos); if (d <= best) { best = d; c = x; } }
            if (c == null)
            {
                c = new ImContact { Id = next++, Pos = pos, FirstAt = t, SeenAt = t, Source = source, Confirmed = confirmed };
                All.Add(c);
                return c;
            }
            if (c.Confirmed && !confirmed) return c;
            if (confirmed) { c.Confirmed = true; c.Source = source; }
            c.Pos = pos; c.SeenAt = t;
            return c;
        }

        // Drops old contacts and queues the reports that are due. delay = seconds until it reaches anyone.
        public void Step(float t, Func<float> delay)
        {
            All.RemoveAll(c => t - c.SeenAt > ImAwarenessModel.Life(c.Confirmed));
            foreach (var c in All)
            {
                if (!ImAwarenessModel.ReportDue(c, t)) continue;
                c.SentAt = t; c.SentPos = c.Pos; c.SentConfirmed = c.Confirmed;
                Pending.Add(new ImReport { Contact = c, Pos = c.Pos, SeenAt = c.SeenAt, At = t + delay(), Confirmed = c.Confirmed, Air = c.Source == "drone" || c.Source == "helicopter" });
            }
        }

        public List<ImReport> Due(float t)
        {
            Pending.RemoveAll(p => !p.Confirmed && p.Contact.Confirmed);      // seen meanwhile: the vague report is old news
            var r = Pending.Where(p => t >= p.At).ToList();
            Pending.RemoveAll(p => t >= p.At);
            return r;
        }

        // The contact the response forces go for. It stays the same while it is fresh, so a spread-out team doesn't make
        // them turn around every second.
        public ImContact Primary(float t)
        {
            if (primary != null && All.Contains(primary) && t - primary.SeenAt < 2f) return primary;
            primary = All.Where(c => c.Confirmed).OrderByDescending(c => c.SeenAt).ThenBy(c => c.Id).FirstOrDefault();
            return primary;
        }

        public ImContact Near(float[] pos, float range, float t, float maxAge)
        {
            return All.Where(c => c.Confirmed && t - c.SeenAt <= maxAge && ImAwarenessModel.Ground(c.Pos, pos) <= range).OrderByDescending(c => c.SeenAt).FirstOrDefault();
        }
    }

    internal static class ImAwarenessModel
    {
        public const float Tick = 0.5f;
        public const float Same = 40f;                 // a sighting this close to a contact is the same contact
        public const float Gap = 15f;                  // at least this long between two reports of one contact
        public const float Reach = 250f;               // a report reaches squads this close to the contact
        public const float AirReach = 500f;            // IM-04: when nobody is closer, a drone or helicopter report sends one patrol from this far
        public const float DelayMin = 5f, DelayMax = 10f;
        public const float LifeConfirmed = 120f, LifeNoise = 45f;
        public const float NoiseBlur = 20f;            // a shot is heard, not located: up to this far off. At most half of Same, or one shooter makes two contacts
        public const float SuspectSeconds = 45f;
        public const int SuspectPair = 2;
        public const float SuspectWalk = 40f;          // the pair looks this far from where they stand
        public const float SuspectSight = 1.5f;        // a warned squad sees farther
        public const float GuardLose = 20f;            // no sight for this long: a garrison starts to look around
        public const float GuardCalm = 120f;           // and after this long it stands down
        public const float GuardRange = 100f;          // a garrison never searches farther from its flag
        public const float DroneSight = 120f;          // attack drones have to find you themselves (camera range)
        public const float DroneSearch = 12f;          // seconds an attack drone looks around before it gives up

        public static float Ground(float[] a, float[] b) { float x = a[0] - b[0], z = a[2] - b[2]; return (float)Math.Sqrt(x * x + z * z); }
        public static float Life(bool confirmed) { return confirmed ? LifeConfirmed : LifeNoise; }

        // First time, after a real move, or when a sound turns into a sighting. Never twice within 15 s.
        public static bool ReportDue(ImContact c, float t)
        {
            if (t - c.SeenAt > 2f) return false;                       // nobody senses him now: nothing new to say
            if (c.SentPos == null) return true;
            if (c.Confirmed && !c.SentConfirmed) return true;
            return t - c.SentAt >= Gap && Ground(c.Pos, c.SentPos) > Same;
        }

        // What a report does to one squad: null = nothing.
        public static string Reaction(float distance, bool alert, bool ownSighting, bool confirmed, bool footPatrol, bool guards, bool search)
        {
            if (distance > Reach || ownSighting || alert) return null;
            if (footPatrol) return confirmed && search ? "search" : null;
            return guards ? "suspicious" : null;
        }

        // A garrison that has been alerted: fight, look around its flag, or stand down.
        public static string Guard(float unseen, bool underFire)
        {
            if (underFire || unseen < GuardLose) return "fight";
            return unseen < GuardCalm ? "search" : "calm";
        }

        // Point the pair walks to: toward the contact, at most SuspectWalk away.
        public static float[] LookFrom(float[] from, float[] to)
        {
            float d = Ground(from, to);
            if (d <= SuspectWalk) return to;
            float k = SuspectWalk / d;
            return new[] { from[0] + (to[0] - from[0]) * k, from[1], from[2] + (to[2] - from[2]) * k };
        }

        // Keeps a garrison's search point near its flag.
        public static float[] Leash(float[] flag, float[] p)
        {
            float d = Ground(flag, p);
            if (d <= GuardRange) return p;
            float k = GuardRange / d;
            return new[] { flag[0] + (p[0] - flag[0]) * k, flag[1], flag[2] + (p[2] - flag[2]) * k };
        }
    }
}
