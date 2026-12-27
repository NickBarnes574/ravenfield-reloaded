// IM-02 garrisons on approach: the pure part (no Unity; unit tested in tests/ImGarrisonTests.cs).
// Every eligible flag gets a planned post at the mission start. Its soldiers appear when you come near, out of sight,
// and an unharmed, unaware post is taken away again when you are far away, so the soldiers follow you around the map
// instead of all living at once. A wiped-out post never comes back.
// Numbers are PROVISIONAL (Nick, 14 Dec: "Treat all proposed population limits as provisional").
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal class ImPost
    {
        public int Flag = -1;                 // index in ActorManager.spawnPoints
        public string Name = "";
        public string Size = "";              // outpost / garrison / strongpoint
        public int Gunners;                   // soldiers on a mounted gun before any alert
        public List<string> Roles = new List<string>();   // observer / rifleman / gunner / marksman; the first one leads
        public int Bots { get { return Roles.Count; } }
        public override string ToString() { return Size + " @ " + Name + ", " + Bots + " bots (" + string.Join(", ", Roles.ToArray()) + ")"; }
    }

    internal static class ImGarrisonModel
    {
        public const float SpawnRange = 400f;       // soldiers appear once you are this close (audit: "about 350")
        public const float SpawnClear = 150f;       // never closer to you than this
        // Nick's 0.85.20.43 run: three garrisons filled the whole limit at the start, so the convoy, the patrol, hunters and most
        // flares never came. A garrison farther than SureRange now leaves this much room; a closer one always comes.
        public const float SureRange = 250f;
        public const int KeepFree = 8;
        // 0.85.20.48: on a crowded map two close posts took the last places before the convoy could start. Until it has, posts
        // farther than NearRange leave it room for the cargo vehicle and one escort.
        public const float NearRange = 180f;
        public const int ConvoyFree = 4;
        public const float WithdrawRange = 550f;    // well beyond SpawnRange, so a post doesn't flicker at the edge
        public const float WithdrawSeconds = 10f;   // all withdraw conditions must hold this long
        public const float ReachRange = 150f;       // "you reached this flag": the result is logged here
        public const float GunWalk = 60f;           // a gunner walks to his gun when it is in your view (IM-01: 70 m took over 45 s)
        public const float GunWalkSeconds = 45f;
        public const float GunRetrySeconds = 30f;
        public const int GunTries = 3;
        public const float NativeNear = 60f;        // an enemy squad this close already holds the flag
        public const int NativeSquad = 2;
        public const int StrongpointGuns = 3;       // active mounted guns that make a flag a strongpoint
        public static readonly int[] Living = { 6, 9, 12 };          // post soldiers alive at once, by density
        public static readonly int[] MaxStrongpoints = { 0, 1, 2 };

        static int D(int density) { return Math.Max(0, Math.Min(2, density)); }

        // Every eligible flag, in the order given (the director's seeded order, far flags last).
        public static List<ImPost> Posts(IList<So01Flag> ordered, int density, bool tiny, bool observers, bool marksmen)
        {
            var r = new List<ImPost>();
            int strong = 0;
            foreach (var f in ordered)
            {
                if (tiny && r.Count >= 1) break;       // tiny maps keep their single garrison
                bool sp = f.TurretsActive >= StrongpointGuns && strong < MaxStrongpoints[D(density)] && !So01ProbeModel.Far(f);
                bool small = !sp && f.TurretsActive == 0 && So01ProbeModel.Far(f);
                if (sp) strong++;
                int bots = sp ? 5 : small ? 2 : D(density) == 2 ? 4 : 3;
                var p = new ImPost { Flag = f.Index, Name = f.Name, Size = sp ? "strongpoint" : small ? "outpost" : "garrison", Gunners = Math.Min(f.TurretsActive, sp ? 2 : 1) };
                p.Roles.Add(observers ? "observer" : "rifleman");
                for (int i = 0; i < p.Gunners && p.Roles.Count < bots; i++) p.Roles.Add("gunner");
                while (p.Roles.Count < bots) p.Roles.Add("rifleman");
                if (marksmen && bots >= 3 && p.Roles[bots - 1] == "rifleman") p.Roles[bots - 1] = "marksman";
                r.Add(p);
            }
            return r;
        }

        // How many of a post's soldiers fit now: all, or a smaller group of at least 2. 0 = wait, with the reason.
        public static int Fit(int bots, int postsAlive, int density, int defendersAlive, int cap, out string why)
        {
            int living = Living[D(density)] - postsAlive, room = cap - defendersAlive;
            why = null;
            int n = Math.Min(bots, Math.Min(living, room));
            if (n >= Math.Min(2, bots) && n > 0) return n;
            why = room < living ? "defender cap (" + defendersAlive + " of " + cap + " alive)" : "post limit (" + postsAlive + " of " + Living[D(density)] + " alive)";
            return 0;
        }

        // Should a planned post fill now? null = yes. "far" is not a reason worth logging.
        public static string FillProblem(float distance, int nativeNear, int room = 99, int bots = 0, bool convoyComing = false)
        {
            if (distance > SpawnRange) return "far";
            if (distance < SpawnClear) return "you were already within " + SpawnClear + " m";
            if (nativeNear >= NativeSquad) return "an enemy squad is already there";
            if (distance > SureRange && room - bots < KeepFree) return "waits until you are within " + SureRange + " m, to leave room for patrols and support";
            if (convoyComing && distance > NearRange && room - bots < ConvoyFree) return "waits until you are within " + NearRange + " m, to leave room for the convoy";
            return null;
        }

        // Taking a post away: only when nobody could notice and nothing happened to it. null = allowed.
        public static string WithdrawProblem(bool keep, bool alerted, bool hurt, float distance, bool seen)
        {
            if (keep) return "fixed post";
            if (alerted) return "alerted";
            if (hurt) return "someone was hurt";
            if (distance < WithdrawRange) return "you are near";
            if (seen) return "in view";
            return null;
        }

        // Which mounted gun first: machine guns, then anti-tank, then anti-air (game order 0, 1, 2), then the nearest.
        public static List<int> GunOrder(IList<int> types, IList<float> distances)
        {
            return Enumerable.Range(0, types.Count).OrderBy(i => types[i]).ThenBy(i => distances[i]).ToList();
        }
    }
}
