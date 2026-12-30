// Spec Ops: handing out the roles again during a mission (Nick, 30 Dec 2026: "just have a menu where you could assign roles to your
// soldiers ... as they get killed, they disappear from the menu, and their role becomes free"). The part of SquadRoles behind that menu:
//   - Team(), Roles(), FreeRoles(): what the menu shows. WhyNot(): null, or why this soldier can't have that role now.
//   - Assign(): the change begins. It takes M.ChangeSeconds, the soldier stands still for it, and the old role is free at once.
//   - Nothing is refilled: launcher, bags and guns come with the rounds that were left (loads); drones, charges, mortar rounds and
//     call-ins are counted elsewhere for the whole mission.
// Nobody walks to a body and nothing lies on the ground. Rules and texts: SquadRolesModel.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using M = RavenfieldController.SquadRolesModel;
using EntryType = WeaponManager.WeaponEntry.LoadoutType;

namespace RavenfieldController
{
    internal static partial class SquadRoles
    {
        class Change { public Actor A; public SquadJob Job; public float Since; }
        class Stowed { public Actor A; public SquadJob Job; public int Slot; public CarriedGun Gun; }

        static bool switching, paired;                           // the match setting; the marksman and the drone operator are one soldier
        static readonly List<Change> changes = new List<Change>();
        static readonly List<CarriedGun>[] loads = new List<CarriedGun>[M.Count];      // what belongs to the role: launcher, bags, wrench, machine gun, rifle
        static readonly WeaponManager.WeaponEntry[] gunOf = new WeaponManager.WeaponEntry[M.Count]; static readonly int[] gunAt = new int[M.Count];
        static readonly Actor[] his = new Actor[M.Count];        // whose body has the weapons of the role, until he stands again
        static readonly List<Stowed> stowed = new List<Stowed>();      // what made room for them, back when the role is given up

        static bool IsGun(SquadJob j) { return j == SquadJob.Gunner || j == SquadJob.Marksman; }
        static bool HasGoods(SquadJob j) { return IsGun(j) || j == SquadJob.AntiTank || j == SquadJob.Support || j == SquadJob.Engineer; }
        // The marksman's rifle goes with the drone kit.
        static bool Second(SquadJob j) { return paired && j == SquadJob.Marksman; }

        static void ResetRoles()
        {
            changes.Clear(); stowed.Clear(); switching = paired = false; LeaderGlass.Reset();
            for (int i = 0; i < M.Count; i++) { loads[i] = null; gunOf[i] = null; gunAt[i] = 0; his[i] = null; }
        }

        // The roles are handed out: from here on we know what belongs to whom.
        static void StartRoles()
        {
            switching = So01Director.RoleSwitchOn;
            var d = holders[(int)SquadJob.Drone]; paired = d != null && d == holders[(int)SquadJob.Marksman];
            foreach (var j in new[] { SquadJob.Gunner, SquadJob.Marksman }) { var a = holders[(int)j]; if (a != null && a.weapons[0] != null) { gunOf[(int)j] = a.weapons[0].weaponEntry; gunAt[(int)j] = 0; } }
            Record();
        }

        // ================================================================ for the menu
        // Whoever is alive, you first.
        internal static List<Actor> Team()
        {
            var l = new List<Actor>(); if (!On) return l;
            var me = LocalPlayer.actor; if (me != null && !me.dead) l.Add(me);
            l.AddRange(Mates()); return l;
        }
        internal static bool CanSwitch { get { return On && switching; } }
        internal static List<SquadJob> RolesOf(Actor a) { return On && a != null ? JobsOf(a) : new List<SquadJob>(); }
        // The roles of this mission, held or not. The marksman who flies the drones is one entry (Drone).
        internal static List<SquadJob> Roles() { return On ? Enumerable.Range(0, M.Count).Select(i => (SquadJob)i).Where(j => inPlay[(int)j] && !Second(j)).ToList() : new List<SquadJob>(); }
        internal static List<SquadJob> FreeRoles() { return Roles().Where(j => Holder(j) == null && Taker(j) == null && !Standing(j)).ToList(); }
        internal static bool Pair(SquadJob j) { return paired && j == SquadJob.Drone; }      // for M.Label: "Marksman + drone"

        // 0 to 1 while a soldier changes, with the role; -1 = isn't changing.
        internal static float Changing(Actor a, out SquadJob to)
        {
            var c = On ? changes.FirstOrDefault(x => x.A == a) : null; to = c != null ? c.Job : SquadJob.AntiTank;
            return c != null ? Mathf.Clamp01((Time.time - c.Since) / M.ChangeSeconds) : -1f;
        }
        static Actor Taker(SquadJob j) { var c = changes.FirstOrDefault(x => x.Job == j); return c != null && c.A != null && !c.A.dead ? c.A : null; }

        // Null = go ahead. No role (null) = a plain rifleman.
        internal static string WhyNot(Actor a, SquadJob? to)
        {
            if (!On || a == null || a.dead) return "Not possible now";
            var ai = a.controller as AiActorController; var held = to.HasValue ? Holder(to.Value) : null; var taker = to.HasValue ? Taker(to.Value) : null;
            return M.WhyNot(switching, changes.Any(c => c.A == a), to.HasValue ? held == a : JobsOf(a).Count == 0,
                !to.HasValue || inPlay[(int)to.Value] && (!HasGoods(to.Value) || loads[(int)to.Value] != null), held != null ? held.name : null, taker != null ? taker.name : null,
                to.HasValue && Standing(to.Value), So05Drones.Owner == a || ai != null && StandsStill(ai), a.IsSeated() || ai != null && ai.IsEnteringVehicle(),
                a.fallenOver || a.IsSwimming() || a.IsOnLadder() || a.parachuteDeployed || ImInsertion.Riding);
        }

        internal static bool Assign(Actor a, SquadJob? to)
        {
            if (On) Losses();                                    // somebody who fell this very moment
            string why = WhyNot(a, to);
            if (why != null) { Toast.Show(why, 2.5f); return false; }
            bool you = a == LocalPlayer.actor; var ai = a.controller as AiActorController;
            if (!you && ai != null)
            {
                if (SquadTactics.PostOf(a) != null) SquadTactics.Recall(a);      // a post would send him off
                StopErrands(a, "changes roles");
                if (SquadSwitch.Holds(ai)) { SquadSwitch.DropHold(ai); Release(ai, null); }
            }
            string was = M.Label(JobsOf(a)); Leave(a);
            if (!to.HasValue) { Toast.Show(M.Plain(you, a.name), 2.5f); Log((you ? "you are" : a.name + " is") + " a rifleman now, was " + was); return true; }
            changes.Add(new Change { A = a, Job = to.Value, Since = Time.time });
            if (!you && ai != null) Start(Task.Change, to.Value, a, a.Position(), true).InPlace = true;
            Toast.Show(M.Begins(to.Value, you, a.name), 3f);
            Log((you ? "you change" : a.name + " changes") + " from " + (was ?? "no role") + " to " + M.Name(to.Value));
            return true;
        }

        static void Changes()
        {
            foreach (var c in changes.ToList())
            {
                if (c.A == null || c.A.dead) { changes.Remove(c); Log("the change to " + M.Name(c.Job) + " is off: the soldier fell"); continue; }
                if (Time.time - c.Since < M.ChangeSeconds || c.A.fallenOver) continue;
                changes.Remove(c); int i = (int)c.Job; bool you = c.A == LocalPlayer.actor;
                foreach (var e in errands.Where(x => x.Ai.actor == c.A && x.Task == Task.Change).ToList()) End(e, "changed", 0f);
                if (Holder(c.Job) != null) continue;
                var body = his[i]; if (body != null && body.dead && body != c.A) RoleGear.TakeOff(body);      // his radio is on somebody else's back now
                holders[i] = c.A; fell[i] = null; Equip(c.Job, c.A);
                if (Pair(c.Job)) { int far = (int)SquadJob.Marksman; holders[far] = c.A; fell[far] = null; Equip(SquadJob.Marksman, c.A); }
                Toast.Show(M.Taken(c.Job, you, c.A.name), 3.5f); Log((you ? "you are" : c.A.name + " is") + " the " + M.Name(c.Job) + " now");
            }
            LeaderGlass.Tick();
        }

        // Gives up everything he does. The mortar stays where it stands.
        static void Leave(Actor a) { foreach (var j in JobsOf(a)) { Strip(j, a); holders[(int)j] = null; fell[(int)j] = null; } }

        // ================================================================ what belongs to a job
        static List<int> JobSlots(SquadJob j, Actor a)
        {
            var l = new List<int>();
            for (int i = 0; i < 5 && i < a.weapons.Length; i++)
            {
                var e = a.weapons[i] != null ? a.weapons[i].weaponEntry : null; if (e == null) continue;
                if (IsGun(j) ? i == gunAt[(int)j] && e == gunOf[(int)j] : j == SquadJob.AntiTank ? e.type == EntryType.AntiArmor
                    : j == SquadJob.Support ? e.type == EntryType.ResupplyHealth || e.type == EntryType.ResupplyAmmo : j == SquadJob.Engineer && e.type == EntryType.Repair) l.Add(i);
            }
            return l;
        }

        // Five times a second, so the ammo is right when he falls.
        static void Record() { for (int i = 0; i < M.Count; i++) Record((SquadJob)i); }
        static void Record(SquadJob j)
        {
            var a = HasGoods(j) ? Holder(j) : null; if (a == null) return;
            if (IsGun(j) && !a.IsSeated()) ToFront(j, a);
            var l = JobSlots(j, a).Select(s => CarriedGun.Of(a.weapons[s])).Where(g => g != null).ToList(); if (l.Count > 0) loads[(int)j] = l;
        }

        // You had the gun on your back and somebody else is that soldier now (squad switch): squadmates fight with what is in the first slot.
        static void ToFront(SquadJob j, Actor a)
        {
            int back = ExtraSlots.BackSlot; var w = a.weapons[back]; if (!a.aiControlled || gunAt[(int)j] != back || w == null || w.weaponEntry != gunOf[(int)j]) return;
            CarriedGun gun = CarriedGun.Of(w), main = CarriedGun.Of(a.weapons[0]); var s = stowed.LastOrDefault(x => x.A == a && x.Slot == back);
            Remove(a, back); gun.Give(a, 0); gunAt[(int)j] = 0;
            if (s == null) stowed.Add(s = new Stowed { A = a, Job = j }); else if (s.Gun != null) s.Gun.Give(a, back);
            s.Slot = 0; s.Gun = main; a.SwitchToFirstAvailableWeapon();
        }

        static void Remove(Actor a, int slot)
        {
            if (a.activeWeapon == a.weapons[slot]) a.HolsterActiveWeapon();
            a.DropWeapon(slot); a.weapons[slot] = null;
        }

        // The weapon for whoever has none left.
        internal static WeaponManager.WeaponEntry PlainGun(Actor a)
        {
            var own = !a.aiControlled && LoadoutUi.instance != null && LoadoutUi.instance.loadout != null ? LoadoutUi.instance.loadout.primary : null;
            return own ?? SquadPlan.Main(new SquadSoldier(SquadKind.Rifleman));
        }

        // Takes the role's things off him and gives back what had made room for them.
        static void Strip(SquadJob j, Actor a)
        {
            Record(j); bool inHand = false;
            foreach (int s in JobSlots(j, a)) { inHand |= a.activeWeapon == a.weapons[s]; Remove(a, s); }
            if (j == SquadJob.Support) { a.hasMedipack = false; a.hasAmmoBox = false; } else if (j == SquadJob.Engineer) a.hasRepairTool = false;
            foreach (var s in stowed.Where(x => x.A == a && x.Job == j).ToList()) { stowed.Remove(s); if (s.Gun != null && a.weapons[s.Slot] == null) s.Gun.Give(a, s.Slot); }
            if (IsGun(j) && a.weapons[0] == null) { var e = PlainGun(a); if (e != null) a.EquipNewWeaponEntry(e, 0, false); }
            if (inHand && a.activeWeapon == null && !a.IsSeated()) a.SwitchToFirstAvailableWeapon();
        }

        // Squadmates fight with the gun of the job; yours goes on your back, so you keep your own primary.
        static void Equip(SquadJob j, Actor a)
        {
            if (loads[(int)j] != null)
                foreach (var g in loads[(int)j])
                {
                    if (!IsGun(j) && ToolSlot(a, g.Entry.type) >= 0) continue;
                    int slot = IsGun(j) ? a.aiControlled ? 0 : ExtraSlots.BackSlot : M.FreeSlot(Used(a), 3, 4, 2); if (slot < 0) slot = SpareGear(a, 4, 3, 2);
                    if (IsGun(j)) gunAt[(int)j] = slot;
                    if (a.weapons[slot] != null) stowed.Add(new Stowed { A = a, Job = j, Slot = slot, Gun = CarriedGun.Of(a.weapons[slot]) });
                    var w = g.Give(a, slot); Log(a.name + ": " + g.Entry.name + " in slot " + slot + (w != null ? ", " + g.Rounds : " FAILED"));
                }
            if (a.aiControlled) { a.hasMedipack = false; a.hasAmmoBox = false; }       // the errands raise these when it's time to throw
        }

        // Another weapon for your back, chosen while you are out there.
        internal static void ChangeBack(Actor a, WeaponManager.WeaponEntry e)
        {
            var s = stowed.LastOrDefault(x => x.A == a && x.Slot == ExtraSlots.BackSlot);
            if (s != null) { s.Gun = e != null ? new CarriedGun { Entry = e } : null; return; }
            if (On && Enumerable.Range(0, M.Count).Any(i => holders[i] == a && IsGun((SquadJob)i) && gunAt[i] == ExtraSlots.BackSlot)) { if (e != null) stowed.Add(new Stowed { A = a, Job = holders[(int)SquadJob.Gunner] == a ? SquadJob.Gunner : SquadJob.Marksman, Slot = ExtraSlots.BackSlot, Gun = new CarriedGun { Entry = e } }); return; }
            if (e != null) a.EquipNewWeaponEntry(e, ExtraSlots.BackSlot, false);
            else if (a.weapons[ExtraSlots.BackSlot] != null) { bool inHand = a.activeWeapon == a.weapons[ExtraSlots.BackSlot]; Remove(a, ExtraSlots.BackSlot); if (inHand) a.SwitchToFirstAvailableWeapon(); }
        }

        // ================================================================ command wheel: the free roles, each with whoever has least to give up
        public static void AddItems(List<WheelItem> items)
        {
            if (!On || ImInsertion.Riding) return;
            var me = LocalPlayer.actor;
            if (me == null || me.dead) return;
            if (switching)
                foreach (var x in FreeRoles())
                {
                    var j = x; var l = Mates().Where(m => WhyNot(m, j) == null).ToList(); int i = M.Best(l.Select(m => M.Worth(JobsOf(m))).ToList());
                    var a = i >= 0 ? l[i] : null; string was = a != null ? M.Label(JobsOf(a)) : null;
                    items.Add(new WheelItem(M.Short(j), () => Assign(a, j), a != null ? M.Offer(a.name, j, was) : "Nobody can take this role right now")
                    { Sub = a == null ? "nobody is free" : a.name + (was != null ? ", now " + was.ToLowerInvariant() : ""), Enabled = a != null, Icon = TacticalArt.Art(M.Icon(j)), Name = "New " + M.Name(j).ToLowerInvariant() });
                }
            RepairItem(items, me);
        }
    }
}
