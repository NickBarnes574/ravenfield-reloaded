// Spec Ops squad specialists, the pure part (Nick, 26 Dec; runtime in SquadRoles.cs, tests in tests/SquadRolesTests.cs).
// The rule since 30 Dec (Nick: "basically anyone can switch roles if someone dies"; it was "equipment can be picked up, skills can't"):
//   - A fallen soldier's role is free, and anyone alive can get it from a menu, wherever they are. Medic and mechanic too.
//   - It has a price: the change takes a few seconds, the soldier's old role is free from then on, and nothing is refilled.
//   - Every role exists once, only the ones you brought, and a soldier has one. The marksman flies the drones: that is one role.
//   - "Allow role switching" off: a role is only back when its soldier is revived.
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum SquadJob { AntiTank, Drone, Radio, Support, Engineer, Gunner, Marksman, Mortar, Demolition }
    internal enum SquadBag { Medic, Ammo }          // the support soldier carries both

    internal static class SquadRolesModel
    {
        public const string KOn = "x:so01.roles", KSwitch = "x:so01.roleswitch";
        public const int Count = 9;

        public const float ChangeSeconds = 5f;       // a role change, standing still
        public const float GlassReach = 12f;         // the radio operator hands you the binoculars from here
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

        // What the squad misses most, 0 = a plain soldier. The command wheel suggests whoever has least to give up.
        public static float Worth(ICollection<SquadJob> jobs) { float w = 0f; foreach (var j in jobs) w = System.Math.Max(w, Worth(j)); return w; }
        public static float Worth(SquadJob j)
        {
            switch (j)
            {
                case SquadJob.Radio: return 80f;
                case SquadJob.Support: return 60f;
                case SquadJob.Drone: return 50f;
                case SquadJob.AntiTank: return 45f;
                case SquadJob.Gunner: return 40f;
                case SquadJob.Marksman: return 40f;
                case SquadJob.Mortar: return 35f;
                default: return 30f;
            }
        }
        // Index of whoever gives up least, -1 = nobody.
        public static int Best(IList<float> worth)
        {
            int best = -1;
            for (int i = 0; i < worth.Count; i++) if (best < 0 || worth[i] < worth[best]) best = i;
            return best;
        }

        // Why this soldier can't have the role now, null = go ahead. has = already the one; heldBy, takenBy = the one who has it or is changing to it.
        public static string WhyNot(bool switching, bool changing, bool has, bool brought, string heldBy, string takenBy, bool standing, bool drone, bool seated, bool awkward)
        {
            if (!switching) return "Role switching is off in this match";
            if (changing) return "Already changing roles";
            if (has) return "Already has this role";
            if (!brought) return "Nobody brought this along";
            if (heldBy != null) return heldBy + " has this role";
            if (takenBy != null) return takenBy + " is taking this role";
            if (standing) return "The mortar is set up, anyone can use it";
            if (drone) return "Bring the drone back first";
            if (seated) return "Has to get out of the vehicle first";
            return awkward ? "Not possible right now" : null;
        }

        // What a change costs, under the list of roles. was = the jobs given up. pair = the drone operator is the marksman too.
        public static string Price(string name, bool you, ICollection<SquadJob> was, bool gives)
        {
            string time = gives ? "The change takes " + ChangeSeconds.ToString("0") + " seconds and refills nothing." : "This happens at once.", old = Label(was); if (old == null) return time;
            var l = new List<string>(); foreach (var j in was) l.Add(Missing(j)); return (you ? "You stop" : name + " stops") + " being the " + old.ToLowerInvariant() + ": " + string.Join(", ", l.ToArray()) + ". " + time;
        }
        public static string Free(int roles) { return roles == 0 ? "every role is taken" : roles == 1 ? "1 role is free" : roles + " roles are free"; }
        public static string Fallen(int soldiers) { return soldiers == 0 ? "" : (soldiers == 1 ? "1 soldier is down.\nThat role is free." : soldiers + " soldiers are down.\nTheir roles are free."); }

        static string Lower(SquadJob j) { return Name(j).ToLowerInvariant(); }
        public static string Begins(SquadJob j, bool you, string name) { return (you ? "You are" : name + " is") + " changing to " + Lower(j) + ", " + ChangeSeconds.ToString("0") + " seconds"; }
        public static string Taken(SquadJob j, bool you, string name) { return (you ? "You are" : name + " is") + " the " + Lower(j) + " now"; }
        public static string Plain(bool you, string name) { return (you ? "You are" : name + " is") + " a rifleman now"; }

        // The gun for the machine gunner: automatic with a belt or drum, as close to 100 rounds as there is. -1 = none.
        // A magazine of -1 never runs out (the game's own HMG, the only machine gun without mods): last choice, after any real belt.
        public static int PickGun(IList<bool> auto, IList<int> magazine)
        {
            int best = -1;
            for (int i = 0; i < auto.Count; i++)
                if (auto[i] && (magazine[i] >= GunMagazine || magazine[i] == -1) && (best < 0 || Gap(magazine[i]) < Gap(magazine[best]))) best = i;
            return best;
        }
        static int Gap(int magazine) { return magazine == -1 ? int.MaxValue : magazine > 100 ? magazine - 100 : 100 - magazine; }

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

        // The job shown (gear and squad panel) for someone with several.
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

        static string Who(SquadJob j, bool marksman) { return j == SquadJob.Drone && marksman ? "Drone operator and marksman" : Name(j); }
        static string Missing(SquadJob j)
        {
            switch (j)
            {
                case SquadJob.Drone: return "no drones";
                case SquadJob.Radio: return "no drops or support";
                case SquadJob.Support: return "no medic or ammo bags";
                case SquadJob.Engineer: return "no repairs";
                case SquadJob.Gunner: return "no covering fire";
                case SquadJob.Marksman: return "nobody marks enemies for you";
                case SquadJob.Mortar: return "no mortar";
                case SquadJob.Demolition: return "no C4";
                default: return "no launcher";
            }
        }

        // marksman = the drone operator who falls was the marksman too: one message for both. switching = someone else may take the job.
        public static string Lost(SquadJob j, bool marksman, bool switching)
        {
            return Who(j, marksman) + " down: " + Missing(j) + (switching ? " until somebody takes this role" : " this mission");
        }

        // As Lost, while he can still be revived (Nick 27 Dec): the job comes back with him.
        public static string Down(SquadJob j, bool marksman, bool switching)
        {
            return Who(j, marksman) + " down: revive the soldier" + (switching ? " or give the role to somebody else" : " to get the job done again");
        }
        public static string DownRadio(SquadJob j, string name, bool marksman)
        {
            return name + " is down, our " + Name(j).ToLowerInvariant() + (marksman ? " and marksman" : "") + ". There is still a shot to bring them back.";
        }

        public static string LostRadio(SquadJob j, string name, bool marksman, bool switching)
        {
            return "We lost " + name + ", our " + Name(j).ToLowerInvariant() + (marksman ? " and marksman" : "") + ". " + (switching ? "Somebody has to take over." : "Nobody can fill in for that.");
        }

        // Why the role's call-ins are unavailable (null = available). Shown under the wheel item.
        public static string Block(SquadJob j, bool inPlay, bool held, bool holderSeated, bool holderDown, bool switching)
        {
            if (!inPlay) return null;
            if (!held) return switching ? "Nobody is the " + Lower(j) + " now" : Name(j) + " is down";
            if (j != SquadJob.Drone) return null;
            if (holderSeated) return "Your operator is in a vehicle";
            return holderDown ? "Your operator is knocked over" : null;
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
