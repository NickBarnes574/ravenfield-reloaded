// Spec Ops squad specialists, the pure part (Nick, 26 Dec; runtime in SquadRoles.cs, tests in tests/SquadRolesTests.cs).
// The rule: equipment can be picked up, skills can't.
//   - Drone operator, radio operator, anti-tank, mortarman, demolition soldier: the kit lies by the body and anyone in the squad can take it over.
//   - Support soldier (medic and ammo bags), mechanic, machine gunner, marksman: when they die the job is gone for the mission.
//   - The drone operator doubles as marksman: both hang back.
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum SquadJob { AntiTank, Drone, Radio, Support, Engineer, Gunner, Marksman, Mortar, Demolition }
    internal enum SquadBag { Medic, Ammo }          // the support soldier carries both

    internal static class SquadRolesModel
    {
        public const string KOn = "x:so01.roles";
        public const int Count = 9;

        public const float KitDelay = 1.2f;          // the body has mostly come to rest
        public const float PickupRange = 2.5f, PickupHeight = 3f;
        public const float MateWait = 5f;            // a squadmate standing there takes it after this long; you take it at once
        public const float CareRange = 4.5f;         // bags are thrown from here
        public const float FollowRange = 40f, HoldRange = 18f;   // how far the support soldier leaves the squad on their own
        public const float Hurt = 80f;               // the game's own "needs health" line
        public const float RepairBelow = 0.95f, RepairNear = 25f, RepairFromYou = 40f, RepairAsked = 80f, RepairSpeed = 1f;
        public const float RepairAmount = 50f, RepairEvery = 1.5f, RepairPatience = 4f;   // wrench out of reach of the hull: same amount by hand
        public const float CombatRange = 20f;        // in a fight they only go to someone this close
        public const float TossPatience = 6f, TossSettle = 1.5f;   // the game's throw hasn't come: we throw it; then let the throw finish
        public const float ErrandSeconds = 40f, AskedSeconds = 60f, RestSeconds = 12f, HelpedSeconds = 3f;
        public const float BagSeconds = 30f, BagInHand = 1.5f;   // your next bag, as often as the squad throws one; a throw that takes longer got stuck

        // Machine gunner: rounds passing close by keep an enemy's head down for a moment.
        public const int GunMagazine = 75;           // a belt or drum, not a rifle magazine
        public const float PinNear = 4f, PinWindow = 2.5f, PinSeconds = 3f;
        public const int PinRounds = 4;
        public const float PinSwing = 2.5f;          // meters his aim wanders at up to 150 m (more beyond, the game's own scale)
        // Marksman: marks enemies he has watched for a moment.
        public const float SpotRange = 400f, SpotAngle = 60f, SpotLife = 10f, SpotEvery = 0.5f;

        // Equipment lies by the body; a skill dies with its owner.
        public static bool Recoverable(SquadJob j) { return j == SquadJob.Drone || j == SquadJob.Radio || j == SquadJob.AntiTank || j == SquadJob.Mortar || j == SquadJob.Demolition; }

        // The gun for the machine gunner: automatic with a belt or drum, as close to 100 rounds as there is. -1 = none.
        public static int PickGun(IList<bool> auto, IList<int> magazine)
        {
            int best = -1;
            for (int i = 0; i < auto.Count; i++)
                if (auto[i] && magazine[i] >= GunMagazine && (best < 0 || Gap(magazine[i]) < Gap(magazine[best]))) best = i;
            return best;
        }
        static int Gap(int magazine) { return magazine > 100 ? magazine - 100 : 100 - magazine; }

        // One enemy under the machine gun: a few rounds within a short time pin him, every further one keeps him down.
        public class Pin
        {
            float first = -99f, until = -99f; int rounds;
            // True when this round is the one that pins him.
            public bool Round(float now)
            {
                if (now - first > PinWindow) { first = now; rounds = 0; }
                rounds++;
                bool was = Down(now);
                if (was || rounds >= PinRounds) until = now + PinSeconds;
                return !was && Down(now);
            }
            public bool Down(float now) { return now < until; }
        }
        // Behind cover he still comes up now and then: down three seconds out of four.
        public static bool HeadDown(float now, int id) { return (now + (id & 7) * 0.5f) % 4f < 3f; }

        // How long the marksman watches someone before he marks him: longer from far away.
        public static float SpotSeconds(float distance) { return 1.5f + distance / 200f; }

        // Mate index per job (-1 = not in play). The launcher goes with the soldier the game already gave one (launcherAt,
        // -1 = none); the rest go to whoever has the fewest jobs, in order, so six squadmates have one each.
        // The marksman is the drone operator, or has a place of his own in a match without drones. He and the machine gunner
        // both need their own main weapon, so they are never the same soldier.
        public static int[] Assign(int mates, int launcherAt, bool drone, bool radio, bool mortar = false, bool demolition = false)
        {
            var r = new int[Count];
            for (int i = 0; i < Count; i++) r[i] = -1;
            if (mates <= 0) return r;
            var load = new int[mates];
            if (launcherAt >= 0 && launcherAt < mates) { r[(int)SquadJob.AntiTank] = launcherAt; load[launcherAt]++; }
            for (int j = (int)SquadJob.Drone; j < (int)SquadJob.Marksman; j++)
            {
                if (j == (int)SquadJob.Drone && !drone || j == (int)SquadJob.Radio && !radio) continue;
                int best = 0;
                for (int i = 1; i < mates; i++) if (load[i] < load[best]) best = i;
                r[j] = best; load[best]++;
            }
            int gunner = r[(int)SquadJob.Gunner], far = r[(int)SquadJob.Drone];
            if (far < 0 || far == gunner)
            {
                far = -1;
                for (int i = 0; i < mates; i++) if (i != gunner && (far < 0 || load[i] < load[far])) far = i;
            }
            r[(int)SquadJob.Marksman] = far;
            if (mortar)          // the seventh squadmate (MortarModel.SquadSize), or one more job for somebody in a smaller squad
            {
                int tube = 0;
                for (int i = 1; i < mates; i++) if (load[i] < load[tube]) tube = i;
                r[(int)SquadJob.Mortar] = tube; load[tube]++;
            }
            if (demolition)      // only when there is something to blow up: one more job for whoever has the fewest
            {
                int c4 = 0;
                for (int i = 1; i < mates; i++) if (load[i] < load[c4]) c4 = i;
                r[(int)SquadJob.Demolition] = c4;
            }
            return r;
        }

        // The first empty slot in order of preference, -1 = all taken.
        public static int FreeSlot(IList<bool> used, params int[] prefer)
        {
            foreach (int s in prefer) if (s < used.Count && !used[s]) return s;
            return -1;
        }

        // The job shown (gear and squad panel) for someone with several: skills first, they can't be replaced.
        // The drone operator who is also the marksman looks like a drone operator.
        static readonly SquadJob[] shown = { SquadJob.Support, SquadJob.Engineer, SquadJob.Gunner, SquadJob.Drone, SquadJob.Marksman, SquadJob.Mortar, SquadJob.Radio, SquadJob.AntiTank, SquadJob.Demolition };
        public static SquadJob? Shown(ICollection<SquadJob> jobs)
        {
            foreach (var j in shown) if (jobs.Contains(j)) return j;
            return null;
        }

        public static GearRole Gear(SquadJob j)
        {
            switch (j)
            {
                case SquadJob.AntiTank: return GearRole.AntiTank;
                case SquadJob.Drone: return GearRole.DroneOperator;
                case SquadJob.Radio: return GearRole.Radio;
                case SquadJob.Support: return GearRole.Support;
                case SquadJob.Gunner: return GearRole.Gunner;
                case SquadJob.Marksman: return GearRole.Marksman;
                case SquadJob.Mortar: return GearRole.Mortarman;
                case SquadJob.Demolition: return GearRole.Demolition;
                default: return GearRole.Engineer;
            }
        }

        // Lucide Tactical library drawing.
        public static string Icon(SquadJob j)
        {
            switch (j)
            {
                case SquadJob.AntiTank: return "role-anti-armor";
                case SquadJob.Drone: return "map-reconnaissance";
                case SquadJob.Radio: return "role-communications";
                case SquadJob.Support: return "role-medic";
                case SquadJob.Gunner: return "role-heavy-weapons";
                case SquadJob.Marksman: return "role-marksman";
                case SquadJob.Mortar: return "map-fire-support";          // the drawing of a charge belongs to the C4 now
                case SquadJob.Demolition: return "role-demolitions";
                default: return "role-engineer";
            }
        }

        public static string Name(SquadJob j)
        {
            switch (j)
            {
                case SquadJob.AntiTank: return "Anti-tank soldier";
                case SquadJob.Drone: return "Drone operator";
                case SquadJob.Radio: return "Radio operator";
                case SquadJob.Support: return "Support soldier";
                case SquadJob.Gunner: return "Machine gunner";
                case SquadJob.Marksman: return "Marksman";
                case SquadJob.Mortar: return "Mortarman";
                case SquadJob.Demolition: return "Demolition soldier";
                default: return "Mechanic";
            }
        }
        // Short form for the soldier wheel: the drone operator is usually the marksman too.
        public static string Label(ICollection<SquadJob> jobs)
        {
            var j = Shown(jobs);
            if (!j.HasValue) return null;
            return j == SquadJob.Drone && jobs.Contains(SquadJob.Marksman) ? "Marksman + drone" : Name(j.Value);
        }

        public static string KitWord(SquadJob j) { return j == SquadJob.Drone ? "Controller" : j == SquadJob.Radio ? "Radio" : j == SquadJob.Mortar ? "Mortar" : j == SquadJob.Demolition ? "C4" : "Launcher"; }   // on the ring of the command wheel
        public static string Kit(SquadJob j) { return j == SquadJob.Drone ? "drone kit" : j == SquadJob.Radio ? "radio" : j == SquadJob.Mortar ? "mortar" : j == SquadJob.Demolition ? "C4" : "launcher"; }

        // marksman = the drone operator who falls was the marksman too: one message for both.
        public static string Lost(SquadJob j, bool marksman)
        {
            switch (j)
            {
                case SquadJob.Drone: return (marksman ? "Drone operator and marksman" : "Drone operator") + " down: no drones until the kit is picked up";
                case SquadJob.Radio: return "Radio operator down: no drops or support until the radio is picked up";
                case SquadJob.AntiTank: return "Anti-tank soldier down: the launcher is with the body";
                case SquadJob.Mortar: return "Mortarman down: the mortar is with the body";
                case SquadJob.Demolition: return "Demolition soldier down: the C4 is with the body";
                case SquadJob.Support: return "Support soldier down: no more medic or ammo bags this mission";
                case SquadJob.Gunner: return "Machine gunner down: no more covering fire this mission";
                case SquadJob.Marksman: return "Marksman down: nobody marks enemies for you this mission";
                default: return "Mechanic down: no more repairs this mission";
            }
        }

        // As Lost, while he can still be revived (Nick 27 Dec): the job comes back with him.
        public static string Down(SquadJob j, bool marksman)
        {
            switch (j)
            {
                case SquadJob.Drone: return (marksman ? "Drone operator and marksman" : "Drone operator") + " down: revive the soldier or pick up the kit";
                case SquadJob.Radio: return "Radio operator down: revive the soldier or pick up the radio";
                case SquadJob.AntiTank: return "Anti-tank soldier down: revive the soldier or pick up the launcher";
                case SquadJob.Mortar: return "Mortarman down: revive the soldier or pick up the mortar";
                case SquadJob.Demolition: return "Demolition soldier down: revive the soldier or pick up the C4";
                default: return Name(j) + " down: revive the soldier to keep the skill";
            }
        }
        public static string DownRadio(SquadJob j, string name, bool marksman)
        {
            return name + " is down, our " + Name(j).ToLowerInvariant() + (marksman ? " and marksman" : "") + ". There is still a shot to bring them back.";
        }

        public static string LostRadio(SquadJob j, string name, bool marksman)
        {
            return "We lost " + name + ", our " + Name(j).ToLowerInvariant() + (marksman ? " and marksman" : "") + ". " + (Recoverable(j) ? "The " + Kit(j) + " is still with the body." : "Nobody can fill in for that.");
        }

        // By you: what it lets you do. By a squadmate: who has it now.
        public static string Taken(SquadJob j, bool you, string name)
        {
            if (!you) return name + " has the " + Kit(j) + " now";
            return j == SquadJob.Drone ? "You have the drone kit" : j == SquadJob.Radio ? "You have the radio" : j == SquadJob.Mortar ? "You have the mortar" : j == SquadJob.Demolition ? "You have the C4" : "You have the launcher";
        }

        // Why the kit's call-ins are unavailable (null = available). Shown under the wheel item.
        public static string Block(SquadJob j, bool inPlay, bool held, bool holderSeated, bool holderDown)
        {
            if (!inPlay) return null;
            if (!held) return "Pick up the " + Kit(j) + " first";
            if (j != SquadJob.Drone) return null;
            if (holderSeated) return "Your operator is in a vehicle";
            return holderDown ? "Your operator is knocked over" : null;
        }

        // Picking it up: you right away, a squadmate only after standing by for a moment.
        public static bool PicksUp(bool player, float distance, float height, float lying)
        {
            return distance <= PickupRange && height < PickupHeight && height > -PickupHeight && (player || lying >= MateWait);
        }

        // A vehicle worth repairing. driverOther = driven by a bot outside the squad.
        public static bool Repairable(bool dead, bool turret, float health, float max, float speed, bool enemyOwned, bool driverOther)
        {
            return !dead && !turret && !enemyOwned && !driverOther && max > 0f && health < max * RepairBelow && speed < RepairSpeed;
        }

        // How far the support soldier goes for someone in need.
        public static bool InRange(float distance, bool following, bool fighting)
        {
            return distance <= (fighting ? CombatRange : following ? FollowRange : HoldRange);
        }

        // Your own medic or ammo bag: the game gives you one and never another. Seconds until the next, 0 = now.
        public static int BagWait(float lastThrown, float now)
        {
            float left = lastThrown + BagSeconds - now;
            return left <= 0f ? 0 : (int)System.Math.Ceiling(left);
        }

        // A weapon that an ammo bag can help. The game also counts things that never take ammo from one, such as the bags
        // themselves, so their carrier counted as low for the whole mission and kept throwing bags for himself.
        public static bool LowAmmo(int spare, int maxSpare, int perResupply)
        {
            return maxSpare > 0 && perResupply > 0 && spare < maxSpare && spare <= maxSpare / 2;
        }

        // Close enough to work on the vehicle: the hull within reach, or as near as the ground allows (where he was sent,
        // which can be a few meters off next to water, rocks or a wall). 0.85.20.55 only took the first and waited there
        // until the time was up.
        public static bool AtVehicle(float hull, float toSpot)
        {
            return hull <= 2.2f || toSpot <= 1.6f && hull <= 6f;
        }

        // A soldier who leaves on their own business goes back to the squad when things change.
        public static bool Cancel(bool asked, bool newOrder, bool boarding, bool fighting, float age)
        {
            if (boarding || age > (asked ? AskedSeconds : ErrandSeconds)) return true;
            return !asked && (newOrder || fighting);
        }
    }
}
