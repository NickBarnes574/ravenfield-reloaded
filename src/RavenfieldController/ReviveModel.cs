// Spec Ops revive (Nick 27 Dec): the pure rules, runtime in Revive.cs, tests in tests/ReviveTests.cs.
//   - Everybody carries one shot. Reviving a soldier uses that soldier's own shot, so each one can be revived once.
//   - The revived soldier gets up with 30% health. The body has to be there still.
//   - You hold the Use button. Squadmates come on their own. Soldiers outside your squad, on both sides, do it now and
//     then, and drag the wounded soldier behind cover first when the place is under fire.
using System;

namespace RavenfieldController
{
    internal static class ReviveModel
    {
        public const string KOn = "x:so01.revive";   // Spec Ops match rule, default On ("0" = off)
        public const float HealthShare = 0.3f;
        public const float HoldSeconds = 2f;          // you
        public const float AiSeconds = 3.5f;          // everybody else: time to stop them
        public const float Reach = 2.2f, ReachHeight = 1.8f;   // you, from feet to body
        public const float AiReach = 1.5f;
        public const float LieSeconds = 0.3f;         // then the game's own getting up, about 2 s

        // Squadmates.
        public const float SquadDelay = 2f, FollowRange = 40f, HoldRange = 18f, FightRange = 20f, AskedRange = 90f;
        public const int SquadJobs = 2;
        // You are down.
        public const float YouRange = 30f, YouSeconds = 20f;
        public const int YouTries = 2;

        // Soldiers outside your squad.
        public const float Chance = 0.6f, MinDelay = 4f, MaxDelay = 12f, MaxAge = 90f, OtherRange = 35f, OtherHeight = 6f;
        public const int OtherJobs = 2;               // at a time, per side
        public const float TooClose = 25f;            // not with an enemy this near in sight
        public const float TurnBack = 8f;             // under fire with further than this to go: not worth it
        public const float RetryAfter = 12f, GoSeconds = 25f, RestSeconds = 5f;
        public const float DragSpeed = 0.5f, DragSeconds = 20f, DragMin = 3f, DragMax = 18f;

        public static float Health(float max) { return Math.Max(1f, max * HealthShare); }

        // How far a squadmate goes on his own.
        public static bool SquadGoes(float distance, bool following, bool fighting)
        {
            return distance <= (fighting ? FightRange : following ? FollowRange : HoldRange);
        }

        // Someone outside your squad: does he go now? knows = he is alert (an unaware guard doesn't notice a quiet kill here).
        // enemy = distance to the enemy he sees, negative = none.
        public static bool OtherGoes(float distance, float height, bool knows, bool underFire, float enemy)
        {
            return knows && !underFire && distance <= OtherRange && Math.Abs(height) <= OtherHeight && (enemy < 0f || enemy > TooClose);
        }

        public static bool TurnsBack(bool underFire, float toGo) { return underFire && toGo > TurnBack; }

        // A place to drag to: near enough to be worth it, and out of the enemy's sight.
        public static bool SafeSpot(float distance, bool hidden) { return hidden && distance >= DragMin && distance <= DragMax; }

        // You are down: wait for a squadmate, or take over right away. mate = distance to the nearest who can come, negative = none.
        public static bool WaitsForYou(bool shot, bool water, float mate, int tries, float sinceDeath)
        {
            return shot && !water && mate >= 0f && mate <= YouRange && tries < YouTries && sinceDeath < YouSeconds;
        }

        // ---------- words ----------
        public static string Prompt(string name) { return "Revive " + name; }
        public static string Down(string name, bool shot)
        {
            return shot ? name + " is down: get to the body to revive" : name + " is down, and the revive shot is used up";
        }
        public static string Back(string name, string by, bool you, bool byYou)
        {
            return you ? by + " got you back up" : byYou ? "You revived " + name : by + " revived " + name;
        }
    }
}
