// Spec Ops squad specialists, the pure part (Nick, 26 Dec; runtime in SquadRoles.cs, tests in tests/SquadRolesTests.cs).
// The rule: equipment can be picked up, skills can't.
//   - Drone operator, radio operator, anti-tank: the kit lies by the body and anyone in the squad can take it over.
//   - Medic, ammo carrier, mechanic: when they die the job is gone for the mission.
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum SquadJob { AntiTank, Drone, Radio, Medic, Ammo, Engineer }

    internal static class SquadRolesModel
    {
        public const string KOn = "x:so01.roles";
        public const int Count = 6;

        public const float KitDelay = 1.2f;          // the body has mostly come to rest
        public const float PickupRange = 2.5f, PickupHeight = 3f;
        public const float MateWait = 5f;            // a squadmate standing there takes it after this long; you take it at once
        public const float CareRange = 4.5f;         // bags are thrown from here
        public const float FollowRange = 40f, HoldRange = 18f;   // how far a medic or ammo carrier leaves the squad on their own
        public const float Hurt = 80f;               // the game's own "needs health" line
        public const float RepairBelow = 0.95f, RepairNear = 25f, RepairFromYou = 40f, RepairAsked = 80f, RepairSpeed = 1f;
        public const float RepairAmount = 50f, RepairEvery = 1.5f, RepairPatience = 4f;   // wrench out of reach of the hull: same amount by hand
        public const float CombatRange = 20f;        // in a fight they only go to someone this close
        public const float TossPatience = 6f, TossSettle = 1.5f;   // the game's throw hasn't come: we throw it; then let the throw finish
        public const float ErrandSeconds = 40f, AskedSeconds = 60f, RestSeconds = 12f;

        // Equipment lies by the body; a skill dies with its owner.
        public static bool Recoverable(SquadJob j) { return j == SquadJob.Drone || j == SquadJob.Radio || j == SquadJob.AntiTank; }

        // Mate index per job (-1 = not in play). The launcher goes with the soldier the game already gave one (launcherAt,
        // -1 = none); the rest go to whoever has the fewest jobs, in order, so six squadmates have one each.
        public static int[] Assign(int mates, int launcherAt, bool drone, bool radio)
        {
            var r = new int[Count];
            for (int i = 0; i < Count; i++) r[i] = -1;
            if (mates <= 0) return r;
            var load = new int[mates];
            if (launcherAt >= 0 && launcherAt < mates) { r[(int)SquadJob.AntiTank] = launcherAt; load[launcherAt]++; }
            for (int j = (int)SquadJob.Drone; j < Count; j++)
            {
                if (j == (int)SquadJob.Drone && !drone || j == (int)SquadJob.Radio && !radio) continue;
                int best = 0;
                for (int i = 1; i < mates; i++) if (load[i] < load[best]) best = i;
                r[j] = best; load[best]++;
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
        static readonly SquadJob[] shown = { SquadJob.Medic, SquadJob.Engineer, SquadJob.Ammo, SquadJob.Drone, SquadJob.Radio, SquadJob.AntiTank };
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
                case SquadJob.Medic: return GearRole.Medic;
                case SquadJob.Ammo: return GearRole.Ammo;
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
                case SquadJob.Medic: return "role-medic";
                case SquadJob.Ammo: return "map-supply-point";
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
                case SquadJob.Medic: return "Medic";
                case SquadJob.Ammo: return "Ammo carrier";
                default: return "Mechanic";
            }
        }

        public static string Kit(SquadJob j) { return j == SquadJob.Drone ? "drone kit" : j == SquadJob.Radio ? "radio" : "launcher"; }

        public static string Lost(SquadJob j)
        {
            switch (j)
            {
                case SquadJob.Drone: return "Drone operator down: no drones until the kit is picked up";
                case SquadJob.Radio: return "Radio operator down: no drops or support until the radio is picked up";
                case SquadJob.AntiTank: return "Anti-tank soldier down: the launcher is with the body";
                case SquadJob.Medic: return "Medic down: no more medic bags this mission";
                case SquadJob.Ammo: return "Ammo carrier down: no more ammo bags this mission";
                default: return "Mechanic down: no more repairs this mission";
            }
        }

        public static string LostRadio(SquadJob j, string name)
        {
            return "We lost " + name + ", our " + Name(j).ToLowerInvariant() + ". " + (Recoverable(j) ? "The " + Kit(j) + " is still with the body." : "Nobody can fill in for that.");
        }

        // By you: what it lets you do. By a squadmate: who has it now.
        public static string Taken(SquadJob j, bool you, string name)
        {
            if (!you) return name + " has the " + Kit(j) + " now";
            return j == SquadJob.Drone ? "You have the drone kit" : j == SquadJob.Radio ? "You have the radio" : "You have the launcher";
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

        // How far a medic or ammo carrier goes for someone in need.
        public static bool InRange(float distance, bool following, bool fighting)
        {
            return distance <= (fighting ? CombatRange : following ? FollowRange : HoldRange);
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
