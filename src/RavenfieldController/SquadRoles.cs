// Spec Ops squad specialists, the running part (Nick, 26 Dec; rules in SquadRolesModel.cs). Single player, Native and Enhanced.
//   - Jobs are handed out when the game spawns the squad. The launcher stays with the soldier the game gives one; the support
//     soldier gets the game's own Medic Bag and Ammo Bag, the mechanic its Wrench, the machine gunner a belt-fed gun and the
//     marksman a long-range rifle, both from your army's weapons where it has one.
//   - Bags are thrown by the game's own AI (Actor.hasMedipack / hasAmmoBox). It ignores distance, so the flag is only up
//     while the carrier is close to someone in need, and the carrier walks over first.
//   - Repairs are the game's own wrench swing: AiActorController.IsRepairing answers yes for our mechanic at the vehicle.
//   - Walking over uses the movement override the game has for scripts; it is always handed back.
//   - The drone kit, radio and launcher lie next to the body until someone takes them. So05Drones, So03Drops and
//     So02Rewards ask Block() before they offer anything.
//   - Rounds from the machine gunner that pass close to an enemy pin him: he takes cover, stays low and shoots worse.
//   - The marksman marks enemies he can see from far away, like the recon drone does.
// A runtime exception stops the roles for this match and unblocks everything (logged).
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.SquadRolesModel;
using EntryType = WeaponManager.WeaponEntry.LoadoutType;

namespace RavenfieldController
{
    internal static class SquadRoles
    {
        const int Level = 4194305;        // level geometry + terrain (native exfil mask)
        const int VehicleLayer = 1 << 12;
        const int Sight = Level | 1 << 23;   // + smoke

        class Kit { public SquadJob Job; public Actor Body; public Vector3 Pos; public float Since; public GameObject Go; public ObjectiveEntry Line; public bool Told; }
        class Launcher { public WeaponManager.WeaponEntry Entry; public int Ammo, Spare; }
        class Fallen { public SquadJob Job; public Actor Body; public float At; }

        enum Task { Care, Repair, Fetch, Blast }
        class Errand
        {
            public Task Task; public SquadJob Job; public SquadBag Bag; public AiActorController Ai; public Vector3 Goal; public bool Asked, InPlace, Reboard;
            public Vehicle Vehicle; public Actor Patient; public Kit Kit; public Demolition.Target Target; public float Since, NextGoto, NextHand, GainAt, Health; public int Serial;
        }

        static SpecOpsMode match;
        static bool active, broken;
        static readonly bool[] inPlay = new bool[M.Count];
        static readonly Actor[] holders = new Actor[M.Count];
        static readonly Actor[] fell = new Actor[M.Count];       // whose job it was, until somebody has it again (Revive)
        static readonly List<Kit> kits = new List<Kit>();
        static readonly List<Fallen> falling = new List<Fallen>();
        static readonly List<Errand> errands = new List<Errand>();
        static readonly Dictionary<Actor, float> rest = new Dictionary<Actor, float>();
        static readonly HashSet<AiActorController> repairing = new HashSet<AiActorController>();
        class Toss { public AiActorController Ai; public Weapon Bag; public string Who; public float Since, ThrownAt = -1f; }
        static readonly Toss[] tosses = new Toss[2];            // a bag about to be thrown, per bag
        static readonly HashSet<AiActorController> calm = new HashSet<AiActorController>();   // throwing: the enemy waits a moment
        static readonly string[] idle = new string[2];          // last logged reason for not going
        static Launcher launcher; static int launcherSlot = -1;   // where whoever picked it up put it, -1 = in place of something else
        static AiActorController waiting;                       // the operator, standing still while the drone is up
        static float next; static int heldSerial;
        static readonly Dictionary<AiActorController, M.Pin> pins = new Dictionary<AiActorController, M.Pin>();
        static readonly Dictionary<Actor, float> watched = new Dictionary<Actor, float>();   // the marksman: seconds in view
        static float nextSpot; static int pinned, spotted;
        static Weapon emptyInHand; static float pulled;         // your own bags: told you to wait, last pull seen to
        static readonly System.Reflection.MethodInfo takeCover = AccessTools.Method(typeof(AiActorController), "FindTemporaryCoverTowardsDirection");
        static readonly System.Reflection.FieldInfo lastFired = AccessTools.Field(typeof(Weapon), "lastFiredTimestamp");
        static readonly System.Reflection.MethodInfo primary = AccessTools.Method(typeof(AiActorController), "SwitchToPrimaryWeapon");

        static bool Coop { get { return CoopBridge.Present && CoopBridge.Active; } }
        static bool On { get { return active && !broken && ReferenceEquals(match, GameModeBase.activeGameMode); } }

        static void Log(string s)
        {
            Plugin.Log.LogInfo("[Roles] " + s);
            So01Director.Write("[" + So01Director.Now() + "] squad: " + s);
        }

        // ================================================================ what others ask
        // Whoever has the job now: alive, or null (fallen, or the job isn't in play).
        public static Actor Holder(SquadJob j)
        {
            if (!On) return null;
            var a = holders[(int)j];
            return a != null && !a.dead ? a : null;
        }

        // Why the job's call-ins can't be used right now, null = go ahead.
        public static string Block(SquadJob j)
        {
            if (SquadPlan.LeftBehind(j)) return SquadPlanModel.LeftBehind(j);      // you didn't bring one
            if (!On) return null;
            var a = Holder(j);
            bool ai = a != null && a.aiControlled;
            return M.Block(j, inPlay[(int)j], a != null, ai && a.IsSeated(), ai && (a.fallenOver || a.IsSwimming() || a.IsOnLadder()));
        }

        internal static bool Active { get { return On; } }
        // SquadTactics: he stands still for the drone / he is away on a job of his own.
        internal static bool StandsStill(AiActorController ai) { return ai != null && waiting == ai; }
        internal static bool Busy(AiActorController ai) { return StandsStill(ai) || errands.Any(e => e.Ai == ai) || Minefields.Busy(ai) || Revive.Busy(ai); }
        internal static void StopErrands(Actor a, string why) { foreach (var e in errands.Where(x => x.Ai.actor == a).ToList()) End(e, why); Minefields.Stop(a); Revive.Stop(a, why); }
        // "Mechanic", or null for a plain soldier. You count too.
        internal static string JobName(Actor a) { return On && a != null ? M.Label(JobsOf(a)) : null; }

        static List<SquadJob> JobsOf(Actor a)
        {
            var mine = new List<SquadJob>();
            for (int i = 0; i < M.Count; i++) if (holders[i] == a) mine.Add((SquadJob)i);
            return mine;
        }
        static SquadJob? ShownJob(Actor a) { return M.Shown(JobsOf(a)); }

        // Squad panel: the specialist's icon id, null for everyone else.
        public static string IconOf(Actor a)
        {
            if (!On || a == null || a.dead) return null;
            var j = ShownJob(a);
            return j.HasValue ? TacticalArt.Art(M.Icon(j.Value)) : null;
        }

        // Role gear: what each squadmate wears.
        public static void Gear(Dictionary<Actor, GearRole> jobs)
        {
            if (!On) return;
            foreach (var a in holders)
                if (a != null && !a.dead && a.aiControlled) 
                {
                    var mine = JobsOf(a);
                    if (SquadMortar.Placed) mine.Remove(SquadJob.Mortar);      // it stands on the ground, not on his back
                    var j = M.Shown(mine); if (j.HasValue) jobs[a] = M.Gear(j.Value);
                }
        }

        // ================================================================ handing out the jobs
        static void Reset()
        {
            foreach (var k in kits) if (k.Go != null) UnityEngine.Object.Destroy(k.Go);
            kits.Clear(); falling.Clear(); errands.Clear(); rest.Clear(); repairing.Clear();
            if (active) Plugin.Log.LogInfo("[Roles] this match: enemies pinned " + pinned + " times, marked by the marksman " + spotted + " times");
            for (int i = 0; i < M.Count; i++) { holders[i] = fell[i] = null; inPlay[i] = false; }
            for (int i = 0; i < 2; i++) { tosses[i] = null; idle[i] = null; }
            pins.Clear(); watched.Clear(); pinned = spotted = 0; nextSpot = 0f; emptyInHand = null; pulled = 0f;
            calm.Clear(); launcher = null; launcherSlot = -1; waiting = null; match = null; active = broken = false;
        }

        static void Assign(SpecOpsMode so)
        {
            Reset();
            if (so == null || Coop || GameManager.IsSpectating() || !So01Director.RolesOn || so.attackerActors == null) return;
            var mates = so.attackerActors.Where(a => a != null && a.aiControlled && !a.dead).ToList();
            if (mates.Count == 0) { Plugin.Log.LogInfo("[Roles] no squadmates: no specialists"); return; }
            match = so; active = true;
            bool c4 = So05Drones.JammersOn || So01Director.RadarPossible;      // something to blow up
            bool drones = So05Drones.Configured, radio = So03Drops.Configured || So01Director.SupportPossible || FireSupport.Configured || Pda.Configured; plan = SquadPlan.Came(so);
            if (plan != null && plan.Count != mates.Count) { Plugin.Log.LogWarning("[Roles] " + plan.Count + " soldiers chosen, " + mates.Count + " came"); plan = null; }
            var r = plan != null ? SquadPlanModel.Assign(plan, drones, radio, SquadMortar.Configured, c4) : M.Assign(mates.Count, mates.FindIndex(a => LauncherSlot(a) >= 0), drones, radio, SquadMortar.Configured, c4); if (r[(int)SquadJob.Demolition] >= 0) Demolition.Fill();
            int tank = r[(int)SquadJob.AntiTank]; if (tank >= 0 && LauncherSlot(mates[tank]) < 0) r[(int)SquadJob.AntiTank] = -1;      // this army has no launcher
            for (int i = 0; i < M.Count; i++) if (r[i] >= 0) { holders[i] = mates[r[i]]; inPlay[i] = true; }
            foreach (var a in mates) { a.hasMedipack = false; a.hasAmmoBox = false; }   // only the specialists throw bags
            bool medic = GiveTool(SquadJob.Support, EntryType.ResupplyHealth), ammo = GiveTool(SquadJob.Support, EntryType.ResupplyAmmo);
            if (!medic && !ammo) Without(SquadJob.Support);
            if (!GiveTool(SquadJob.Engineer, EntryType.Repair)) Without(SquadJob.Engineer);
            if (!HasOwn(r[(int)SquadJob.Gunner])) GiveGun(so.attackingTeam);
            if (!HasOwn(r[(int)SquadJob.Marksman])) GiveRifle(so.attackingTeam);
            RecordLauncher();
            Log("specialists: " + string.Join(", ", Enumerable.Range(0, M.Count).Where(i => inPlay[i]).Select(i => (SquadJob)i + " = " + holders[i].name).ToArray()) + " (" + mates.Count + " squadmates)");
        }

        // The soldiers you chose (SquadPlan), null = the game's own squad. One you gave a main weapon keeps it.
        static List<SquadSoldier> plan;
        static bool HasOwn(int i) { return plan != null && i >= 0 && SquadPlan.Main(plan[i]) != null; }

        static WeaponManager.WeaponEntry FindTool(EntryType type)
        {
            return WeaponManager.instance.allWeapons.Where(e => e != null && e.prefab != null && e.type == type && !e.hidden)
                .OrderByDescending(e => e.sourceMod == null || e.sourceMod.isOfficialContent).ThenByDescending(e => e.usableByAi).FirstOrDefault();
        }

        static List<bool> Used(Actor a) { return Enumerable.Range(0, 5).Select(i => a.weapons[i] != null).ToList(); }

        static void Without(SquadJob job) { inPlay[(int)job] = false; holders[(int)job] = null; }

        // The gunner: a machine gun from your army's weapons, else any installed one, else he keeps his own weapon.
        static void GiveGun(int team)
        {
            var a = holders[(int)SquadJob.Gunner];
            if (a == null) return;
            var entry = ArmyGun(team); string from = entry != null ? "the army" : "all installed weapons"; if (entry == null) entry = BestGun(team);
            if (entry == null) { Plugin.Log.LogInfo("[Roles] no machine gun installed: " + a.name + " keeps his weapon"); return; }
            Rearm(a, entry, from);
        }
        static WeaponManager.WeaponEntry ArmyGun(int team) { return Gun(Primaries(GameManager.instance.gameInfo.team[team].availableWeapons.All())); }
        internal static WeaponManager.WeaponEntry BestGun(int team) { return ArmyGun(team) ?? Gun(Primaries(WeaponManager.instance.allWeapons)); }
        static WeaponManager.WeaponEntry Gun(List<WeaponManager.WeaponEntry> all)
        {
            var guns = all.Select(w => w.prefab.GetComponent<Weapon>()).ToList();
            int i = M.PickGun(guns.Select(g => g != null && g.configuration.auto).ToList(), guns.Select(g => g != null ? g.configuration.ammo : 0).ToList());
            return i >= 0 ? all[i] : null;
        }
        static List<WeaponManager.WeaponEntry> Primaries(IEnumerable<WeaponManager.WeaponEntry> all)
        {
            return all.Where(w => w != null && w.prefab != null && w.usableByAi && !w.hidden && w.slot == WeaponManager.WeaponSlot.Primary && w.type != EntryType.AntiArmor).ToList();
        }

        // The marksman: a sniper or other long-range rifle that takes a silencer (Silencers), if there is one.
        static void GiveRifle(int team)
        {
            var a = holders[(int)SquadJob.Marksman];
            if (a == null) return;
            var pool = So01Director.FarPrimaries(team).Where(w => w.prefab != null).ToList();
            if (pool.Count == 0) { Plugin.Log.LogInfo("[Roles] no long-range rifle in this army: " + a.name + " keeps his weapon"); return; }
            var quiet = pool.Where(w => Silencers.CanBeSilent(w.prefab.GetComponent<Weapon>())).ToList();
            if (quiet.Count > 0) pool = quiet;
            Rearm(a, pool[UnityEngine.Random.Range(0, pool.Count)], "the army");
        }

        static void Rearm(Actor a, WeaponManager.WeaponEntry entry, string from)
        {
            if (a.weapons[0] != null && a.weapons[0].weaponEntry == entry) { Plugin.Log.LogInfo("[Roles] " + a.name + " already has " + entry.name); return; }
            var w = a.EquipNewWeaponEntry(entry, 0, false);
            Plugin.Log.LogInfo("[Roles] " + a.name + " gets " + entry.name + " from " + from + (w != null ? " (" + w.ammo + "+" + w.spareAmmo + (w.configuration.loud ? ")" : ", quiet)") : " FAILED"));
        }

        // False = this game has no such item.
        static bool GiveTool(SquadJob job, EntryType type)
        {
            var a = holders[(int)job];
            if (a == null) return true;
            if (ToolSlot(a, type) < 0)
            {
                var entry = FindTool(type);
                if (entry == null) { Plugin.Log.LogWarning("[Roles] no " + type + " item in this game for the " + M.Name(job).ToLowerInvariant()); return false; }
                int slot = M.FreeSlot(Used(a), 4, 3, 2);
                if (slot < 0) slot = SpareGear(a, 2, 4, 3);
                var w = a.EquipNewWeaponEntry(entry, slot, false);
                Plugin.Log.LogInfo("[Roles] " + a.name + " gets " + entry.name + " in slot " + slot + (w != null ? " (" + w.ammo + "+" + w.spareAmmo + ")" : " FAILED"));
            }
            a.hasMedipack = false; a.hasAmmoBox = false;            // the errands raise these when it's time to throw
            return true;
        }

        static int ToolSlot(Actor a, EntryType type)
        {
            for (int i = 0; i < 5 && i < a.weapons.Length; i++) if (a.weapons[i] != null && a.weapons[i].weaponEntry != null && a.weapons[i].weaponEntry.type == type) return i;
            return -1;
        }
        static int LauncherSlot(Actor a) { return ToolSlot(a, EntryType.AntiArmor); }

        static void RecordLauncher()
        {
            var a = Holder(SquadJob.AntiTank);
            int s = a != null ? LauncherSlot(a) : -1;
            if (s < 0) return;
            if (launcher == null) launcher = new Launcher();
            launcher.Entry = a.weapons[s].weaponEntry; launcher.Ammo = a.weapons[s].ammo; launcher.Spare = a.weapons[s].spareAmmo;
        }

        // Two soldiers trade places (squad takeover, squad switch): each one's jobs go to the other, errands stop. Weapons are
        // the caller's business. Call it before the next Tick sees either of them dead, or that one's kits drop.
        public static void Swap(Actor a, Actor b)
        {
            if (a != null && b != null) { Minefields.Stop(a); Minefields.Stop(b); }
            if (!On || a == null || b == null || a == b) return;
            foreach (var e in errands.Where(x => x.Ai.actor == a || x.Ai.actor == b).ToList()) End(e, "changed places");
            if (waiting != null && (waiting.actor == a || waiting.actor == b)) { var w = waiting; waiting = null; if (!w.actor.dead) Release(w, null); }
            for (int i = 0; i < M.Count; i++)
                if (holders[i] == a) holders[i] = b; else if (holders[i] == b) holders[i] = a;
            So05Drones.OwnerMoved(a, b);
        }

        // From SquadTakeover: the soldier you take over stays alive as you, so the jobs come along.
        public static void OnTakeover(Actor taken, Actor player)
        {
            if (!On) return;
            for (int i = 0; i < M.Count; i++) if (holders[i] == player) { holders[i] = null; fell[i] = player; }   // yours fell with you (Losses has seen to the kits)
            // The body where you fell is the other Actor from now on (Revive.AfterTakeover).
            for (int i = 0; i < M.Count; i++) if (fell[i] == player) fell[i] = taken;
            foreach (var k in kits) if (k.Body == player) k.Body = taken;
            foreach (var f in falling) if (f.Body == player) f.Body = taken;
            Swap(taken, player);
            var got = Enumerable.Range(0, M.Count).Where(i => holders[i] == player).Select(i => M.Name((SquadJob)i).ToLowerInvariant()).ToArray();
            if (got.Length == 0) return;
            Log("you took over the " + string.Join(" and ", got));
            Toast.Show("You are the " + string.Join(" and ", got) + " now", 4f);
        }

        // ---------- revived (Revive.cs) ----------
        // His equipment lies next to him, so there is a line for it already.
        internal static bool CarriesKit(Actor a)
        {
            if (!On) return false;
            for (int i = 0; i < M.Count; i++) if (M.Recoverable((SquadJob)i) && !Standing((SquadJob)i) && (holders[i] == a || fell[i] == a && holders[i] == null)) return true;
            return false;
        }

        // About to be revived: whoever picked up his equipment hands it back. Walking up to a body is enough to pick it up, so
        // otherwise helping him would cost him his job. Not a launcher that replaced something, or a drone in the air.
        // False = the launcher stays with who has it.
        internal static bool HandBack(Actor a)
        {
            bool launcherBack = true;
            for (int i = 0; On && i < M.Count; i++)
            {
                var h = holders[i];
                if (fell[i] != a || h == null || h == a) continue;
                var job = (SquadJob)i;
                bool keep = job == SquadJob.Drone && So05Drones.Owner == h;
                if (job == SquadJob.AntiTank)
                {
                    int s = LauncherSlot(h);
                    keep = s < 0 || s != launcherSlot;
                    if (!keep)
                    {
                        RecordLauncher();
                        bool inHand = h.activeWeapon == h.weapons[s];
                        if (inHand) h.HolsterActiveWeapon();
                        h.DropWeapon(s); h.weapons[s] = null;
                        if (inHand) h.SwitchToFirstAvailableWeapon();
                    }
                    launcherBack = !keep;
                }
                if (keep) continue;
                holders[i] = null;
                Log((h == LocalPlayer.actor ? "you hand" : h.name + " hands") + " the " + M.Kit(job) + " back to " + a.name);
            }
            return launcherBack;
        }

        // Back on his feet: he does his job again, unless somebody has taken his equipment.
        internal static void OnRevived(Actor a)
        {
            if (!On || a == null) return;
            var got = new List<SquadJob>();
            for (int i = 0; i < M.Count; i++)
            {
                if (holders[i] == a) { got.Add((SquadJob)i); continue; }      // so quick that nobody noticed
                if (fell[i] != a) continue;
                fell[i] = null;
                if (holders[i] != null) continue;
                holders[i] = a; got.Add((SquadJob)i);
                falling.RemoveAll(f => (int)f.Job == i);
                foreach (var k in kits.Where(x => (int)x.Job == i).ToList())
                {
                    kits.Remove(k);
                    if (k.Go != null) UnityEngine.Object.Destroy(k.Go);
                    if (k.Line != null) k.Line.Remove();
                    foreach (var e in errands.Where(x => x.Kit == k).ToList()) End(e, "he has it back");
                }
            }
            int own = got.Contains(SquadJob.AntiTank) && launcher != null ? LauncherSlot(a) : -1;
            if (own >= 0) { a.weapons[own].ammo = launcher.Ammo; a.weapons[own].spareAmmo = launcher.Spare; }
            if (got.Count > 0) Log(a.name + " is back as " + M.Label(got));
        }

        // ================================================================ every frame (Plugin.Update)
        public static void Tick()
        {
            if (!active) return;
            if (!ReferenceEquals(match, GameModeBase.activeGameMode) || !GameManager.instance.ingame) { Reset(); return; }
            if (broken || GameManager.gameOver) return;
            try
            {
                HoldOperator();
                if (Time.time < next) return;
                next = Time.time + 0.2f;
                RecordLauncher();
                Losses();
                Kits();
                YourBags();
                if (ImInsertion.Riding) return;
                foreach (var e in errands.ToList()) Step(e);
                Care(SquadBag.Medic); Care(SquadBag.Ammo);
                Spot();
                LookForRepairs();
            }
            catch (Exception e)
            {
                broken = true;
                Plugin.Log.LogWarning("[Roles] stopped for this match: " + e);
                foreach (var x in errands.ToList()) { try { x.Ai.ReleaseDefaultMovementOverride(); } catch { } }
                if (waiting != null) { try { waiting.ReleaseDefaultMovementOverride(); } catch { } }
                errands.Clear(); repairing.Clear(); calm.Clear(); pins.Clear(); waiting = null;
            }
        }

        // ---------- the mortar is set up: it stays where it is, whoever falls ----------
        static bool Standing(SquadJob j) { return j == SquadJob.Mortar && SquadMortar.Placed; }
        // Packed up: the mortarman takes it when he is near, else you do.
        internal static Actor MortarTo(float reach)
        {
            var me = LocalPlayer.actor; var a = Holder(SquadJob.Mortar);
            if (a == null || Vector3.Distance(a.Position(), me.Position()) > reach) a = me;
            if (On) { holders[(int)SquadJob.Mortar] = a; inPlay[(int)SquadJob.Mortar] = true; }
            return a;
        }

        // ---------- someone falls ----------
        static void Losses()
        {
            Actor drone = holders[(int)SquadJob.Drone], far = holders[(int)SquadJob.Marksman];
            bool both = !ReferenceEquals(drone, null) && ReferenceEquals(drone, far);
            for (int i = 0; i < M.Count; i++)
            {
                var a = holders[i];
                if (!inPlay[i] || ReferenceEquals(a, null) || (a != null && !a.dead)) continue;
                var job = (SquadJob)i;
                holders[i] = null; fell[i] = a;
                bool back = Revive.Possible(a);                       // the job is only lost when he can't be revived
                Log(M.Name(job) + " down" + (a != null ? " (" + a.name + ")" : ""));
                bool you = a == LocalPlayer.actor;
                if (!you && !(both && job == SquadJob.Marksman))      // the drone operator's message covers it
                {
                    bool two = both && job == SquadJob.Drone;
                    bool stands = Standing(job);
                    Toast.Show(stands ? "Mortarman down: the mortar stays where it is, you can still use it" : back ? M.Down(job, two) : M.Lost(job, two), 4.5f);
                    if (a != null && !stands) So05Drones.Say("p eyes", back ? M.DownRadio(job, a.name, two) : M.LostRadio(job, a.name, two));
                }
                if (M.Recoverable(job) && !Standing(job) && a != null && (job != SquadJob.AntiTank || launcher != null)) falling.Add(new Fallen { Job = job, Body = a, At = Time.time });
            }
        }

        static void Kits()
        {
            foreach (var f in falling.ToList())
            {
                if (Time.time - f.At < M.KitDelay) continue;
                falling.Remove(f);
                if (f.Body == null) continue;
                Drop(f.Job, f.Body);
            }
            var me = LocalPlayer.actor;
            foreach (var k in kits.ToList())
            {
                float lying = Time.time - k.Since;
                if (me != null && !me.dead && !me.IsSeated() && M.PicksUp(true, Flat(me.Position(), k.Pos), me.Position().y - k.Pos.y, lying))
                {
                    if (k.Job != SquadJob.AntiTank || LauncherSpace(me) >= 0) { Take(k, me, -1); continue; }
                    if (!k.Told) { k.Told = true; Toast.Show("No room for the launcher: hold LB, More, Swap", 3.5f); }
                }
                else k.Told = false;
                var fetching = errands.FirstOrDefault(e => e.Kit == k);
                var mate = Mates().Where(a => !a.IsSeated() && M.PicksUp(false, Flat(a.Position(), k.Pos), a.Position().y - k.Pos.y, fetching != null && fetching.Ai.actor == a ? M.MateWait : lying))
                    .OrderBy(a => Flat(a.Position(), k.Pos)).FirstOrDefault();
                if (mate != null) Take(k, mate, -1);
            }
        }

        static void Drop(SquadJob job, Actor body)
        {
            var p = body.Position();
            float yaw = UnityEngine.Random.Range(0f, 360f), turn = (kits.Count * 120f + yaw) * Mathf.Deg2Rad;
            var at = p + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * 0.8f;
            if (Physics.Linecast(p + Vector3.up * 0.7f, at + Vector3.up * 0.7f, Level)) at = p;     // not into a wall
            RaycastHit h;
            if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out h, 200f, Level, QueryTriggerInteraction.Ignore)) at = h.point;
            if (WaterLevel.IsInWater(at)) at.y = WaterLevel.GetHeight();
            RoleGear.TakeOff(body);
            var k = new Kit { Job = job, Body = body, Pos = at, Since = Time.time, Go = RoleGear.Kit(job, at, yaw) };
            k.Line = ObjectiveUi.CreateObjective("Recover the " + M.Kit(job), at + Vector3.up * 0.5f);
            kits.Add(k);
            Log(M.Kit(job) + " on the ground at " + at.ToString("F0") + (job == SquadJob.AntiTank ? " with " + (launcher.Ammo + launcher.Spare) + " rounds" : ""));
        }

        static int LauncherSpace(Actor a) { return a.aiControlled ? AiLauncherSlot(a) : M.FreeSlot(Used(a), 4, 3, 2); }
        // A squadmate gives up small gear for it, never a specialist's own tool.
        static int AiLauncherSlot(Actor a)
        {
            int s = M.FreeSlot(Used(a), 3, 4, 2);
            if (s >= 0) return s;
            return SpareGear(a, 3, 2, 4);
        }
        // Small gear he can do without, else the sidearm.
        static int SpareGear(Actor a, params int[] prefer)
        {
            foreach (int i in prefer)
            {
                var e = a.weapons[i].weaponEntry;
                if (e == null || e.type != EntryType.Repair && e.type != EntryType.ResupplyAmmo && e.type != EntryType.ResupplyHealth && e.type != EntryType.AntiArmor) return i;
            }
            return 1;
        }

        static void Take(Kit k, Actor a, int slot)
        {
            if (!kits.Remove(k)) return;
            if (k.Job == SquadJob.AntiTank)
            {
                if (slot < 0) slot = LauncherSpace(a);
                launcherSlot = a.weapons[slot] == null ? slot : -1;
                var w = a.EquipNewWeaponEntry(launcher.Entry, slot, false);
                if (w != null) { w.ammo = launcher.Ammo; w.spareAmmo = launcher.Spare; }
            }
            holders[(int)k.Job] = a;
            Revive.KitTaken(k.Body);
            if (k.Go != null) UnityEngine.Object.Destroy(k.Go);
            if (k.Line != null) k.Line.SetCompleted();
            foreach (var e in errands.Where(x => x.Kit == k).ToList()) End(e, "picked up");
            bool you = a == LocalPlayer.actor;
            Toast.Show(M.Taken(k.Job, you, a.name), 3.5f);
            Log(M.Kit(k.Job) + " picked up by " + (you ? "you" : a.name) + (k.Job == SquadJob.AntiTank ? " (slot " + slot + ")" : ""));
        }

        // ---------- the drone operator stands still while the drone is up ----------
        static void HoldOperator()
        {
            var owner = So05Drones.Owner;
            var ai = owner != null && !owner.dead && owner.aiControlled ? owner.controller as AiActorController : null;
            if (waiting != null && waiting != ai)
            {
                var w = waiting; waiting = null;
                if (w != null && w.actor != null && !w.actor.dead) Release(w, null);
            }
            if (ai == null) return;
            if (waiting == ai && Leaving(heldSerial)) { So05Drones.BringDown("your operator has to come along"); return; }
            if (waiting == ai) return;
            foreach (var e in errands.Where(x => x.Ai == ai).ToList()) End(e, "drone up");
            waiting = ai; heldSerial = SquadOrders.Serial;
            ai.OverrideDefaultMovement();
            ai.CancelPath(true);
        }

        // Everybody is needed on board: an order to get in given since then (serial), or you sitting in an aircraft (extraction).
        // The Board order stays the current one long after everybody is in, so only a newer one counts.
        static bool Leaving(int serial)
        {
            if (SquadOrders.GameState() >= 0 && SquadOrders.Kind == OrderKind.Board && SquadOrders.Serial != serial) return true;
            return InAircraft(null);
        }
        static bool InAircraft(Vehicle except)
        {
            var me = LocalPlayer.actor;
            if (me == null || me.dead || !me.IsSeated()) return false;
            var v = me.seat.vehicle;
            return v != except && (v is Helicopter || v is Airplane);
        }
        // Not the moment to start something: the squad is getting in.
        static bool Boarding() { return SquadOrders.Kind == OrderKind.Board && Time.time - SquadOrders.At < 30f || InAircraft(null); }

        // ================================================================ errands
        static IEnumerable<Actor> Mates()
        {
            var sq = LocalPlayer.squad;
            if (sq == null) yield break;
            foreach (var c in sq.aiMembers) if (c != null && c.actor != null && !c.actor.dead) yield return c.actor;
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        static bool Free(Actor a)
        {
            var ai = a != null ? a.controller as AiActorController : null;
            return ai != null && !a.dead && !a.fallenOver && !a.IsSwimming() && !a.IsOnLadder() && !a.parachuteDeployed && a.HasUnholsteredWeapon()
                && !ai.isDefaultMovementOverridden && !ai.IsEnteringVehicle() && errands.All(e => e.Ai != ai) && LocalPlayer.squad != null && ai.squad == LocalPlayer.squad;
        }
        static bool Fighting(AiActorController ai) { return ai.HasSpottedTarget() || ai.IsTakingFire(); }
        static bool Rested(Actor a) { float t; return !rest.TryGetValue(a, out t) || Time.time >= t; }

        static Errand Start(Task task, SquadJob job, Actor a, Vector3 goal, bool asked)
        {
            var ai = (AiActorController)a.controller;
            var e = new Errand { Task = task, Job = job, Ai = ai, Goal = goal, Asked = asked, Since = Time.time, Serial = SquadOrders.Serial };
            ai.OverrideDefaultMovement();
            ai.LeaveCover();                                  // a cover spot he was heading for would keep him from throwing
            errands.Add(e);
            return e;
        }

        internal static void Release(AiActorController ai, Vehicle reboard)
        {
            ai.ReleaseDefaultMovementOverride();
            ai.CancelPath();
            if (ai.actor.IsSeated()) return;
            if (reboard != null && !reboard.dead) { ai.GotoAndEnterVehicle(reboard); return; }
            int state = SquadOrders.GameState();
            // Back to the vehicle he was told to take: SquadVehicles remembers it and sends him within a second.
            if (state > 0 && SquadOrders.Kind != OrderKind.Board && SquadOrders.Kind != OrderKind.None && SquadOrders.Kind != OrderKind.Follow) ai.Goto(SquadOrders.Where());
        }

        static void End(Errand e, string why, float pause = M.RestSeconds)
        {
            if (!errands.Remove(e)) return;
            var ai = e.Ai;
            repairing.Remove(ai);
            if (ai == null || ai.actor == null || ai.actor.dead) return;
            var a = ai.actor;
            rest[a] = Time.time + pause;
            if (e.Task == Task.Repair && a.HasUnholsteredWeapon() && a.activeWeapon.CanRepair()) primary.Invoke(ai, null);
            Release(ai, e.Reboard && !e.Vehicle.dead ? e.Vehicle : null);
            Plugin.Log.LogInfo("[Roles] " + a.name + " " + e.Task + " over: " + why);
        }

        static void Step(Errand e)
        {
            var ai = e.Ai;
            var a = ai != null ? ai.actor : null;
            if (a == null || a.dead) { End(e, "down"); return; }
            float age = Time.time - e.Since - (e.Task == Task.Blast ? DemolitionModel.SendSeconds - M.AskedSeconds : 0f);     // a longer way to go
            if (M.Cancel(e.Asked, SquadOrders.Serial != e.Serial,
                SquadOrders.Kind == OrderKind.Board && SquadOrders.Serial != e.Serial || InAircraft(e.Vehicle),
                e.Task != Task.Care && (e.InPlace ? ai.IsTakingFire() : Fighting(ai)), age))
            {
                if (e.Asked && age > M.AskedSeconds) Toast.Show(a.name + (e.Task == Task.Fetch ? " can't get to the " + M.Kit(e.Job) : e.Task == Task.Blast ? " can't get to the " + e.Target.Name : " can't get to the vehicle"), 3f);
                End(e, "called off after " + age.ToString("0") + " s, " + Flat(a.Position(), e.Goal).ToString("0.0") + " m from where he was going" + (e.Vehicle != null ? ", hull " + Hull(a, e.Vehicle).ToString("0.0") + " m" : "")
                    + (Fighting(ai) ? ", enemy in sight or under fire" : "") + (SquadOrders.Serial != e.Serial ? ", new order" : "") + (e.InPlace ? ", was working" : ""));
                return;
            }
            if (e.Task == Task.Blast) { BlastStep(e); return; }
            float reach = e.Task == Task.Repair ? 0.8f : 1.5f;
            switch (e.Task)
            {
                case Task.Care:
                    if (e.Patient == null || e.Patient.dead || e.Patient.IsSeated() || !Needs(e.Bag, e.Patient)) { End(e, "helped", M.HelpedSeconds); return; }
                    e.Goal = e.Patient.Position(); reach = M.CareRange * 0.7f;
                    break;
                case Task.Repair:
                    if (!RepairStep(e)) return;
                    break;
                case Task.Fetch:
                    if (!kits.Contains(e.Kit)) { End(e, "gone"); return; }
                    break;
            }
            if (e.InPlace) return;
            if (Flat(a.Position(), e.Goal) <= reach) { if (ai.HasPath()) ai.CancelPath(true); return; }
            if (Time.time >= e.NextGoto) { e.NextGoto = Time.time + 1.5f; ai.Goto(e.Goal, true); }
        }

        // ---------- support soldier: both bags, one at a time ----------
        static bool Needs(SquadBag bag, Actor a) { return bag == SquadBag.Medic ? a.health < M.Hurt : LowAmmo(a); }
        static bool LowAmmo(Actor a)
        {
            for (int i = 0; i < 5 && i < a.weapons.Length; i++)
            {
                var w = a.weapons[i];
                if (w != null && M.LowAmmo(w.spareAmmo, w.configuration.spareAmmo, w.configuration.resupplyNumber)) return true;
            }
            return false;
        }

        // Your own bags, from your loadout or as the support soldier: a new one 30 s after the last, like the squad's.
        static void YourBags()
        {
            var me = LocalPlayer.actor;
            if (me == null || me.dead) { emptyInHand = null; return; }
            Weapon empty = null;
            foreach (var w in me.weapons)
            {
                var e = w != null ? w.weaponEntry : null;
                if (e == null || e.type != EntryType.ResupplyAmmo && e.type != EntryType.ResupplyHealth || w.configuration.ammo < 1) continue;
                float thrown = (float)lastFired.GetValue(w);
                string bag = e.type == EntryType.ResupplyAmmo ? "ammo bag" : "medic bag";
                bool held = me.activeWeapon == w && w.unholstered;
                if (w.ammo > 0)
                {
                    // The bag leaves the hand on a cue in the throwing animation. If that never comes, let go of it here.
                    // Only the game's own bags: a mod's may do something else on the trigger.
                    var t = w as ThrowableWeapon;
                    if (t == null || !held || w.configuration.ammo > 1 || e.sourceMod != null && !e.sourceMod.isOfficialContent) continue;
                    float ago = Time.time - thrown;
                    if (thrown <= pulled || ago < M.BagInHand || ago > M.BagInHand + 2f) continue;
                    pulled = thrown;
                    t.SpawnThrowable();
                    Log("your " + bag + " got stuck in the hand: thrown now");
                    continue;
                }
                if (w.HasSpareAmmo()) continue;
                int wait = M.BagWait(thrown, Time.time);
                if (wait > 0)
                {
                    if (held && Time.time - thrown > M.BagInHand) { empty = w; if (emptyInHand != w) Toast.Show("Next " + bag + " in " + wait + " s", 2.5f); }
                    continue;
                }
                w.ammo = w.configuration.ammo;
                w.OnAmmoChanged();
                if (held) w.Unholster();                      // back in your hands, as the game does after a resupply
                pulled = Mathf.Max(pulled, thrown);
                Toast.Show(char.ToUpperInvariant(bag[0]) + bag.Substring(1) + " ready", 2f);
                Log("you have a new " + bag);
            }
            emptyInHand = empty;
        }

        static void Care(SquadBag job)
        {
            var a = Holder(SquadJob.Support);
            if (a == null || !a.aiControlled) { if (tosses[(int)job] != null) { calm.Remove(tosses[(int)job].Ai); tosses[(int)job] = null; } return; }
            var ai = (AiActorController)a.controller;
            var sq = ai.squad;
            int slot = ToolSlot(a, job == SquadBag.Medic ? EntryType.ResupplyHealth : EntryType.ResupplyAmmo);
            bool cooling = sq == null || (job == SquadBag.Medic ? sq.MedipackCoolingDown() : sq.ResupplyCoolingDown());
            // The other bag is on its way: finish that first.
            var other = job == SquadBag.Medic ? SquadBag.Ammo : SquadBag.Medic;
            bool busy = tosses[(int)other] != null || errands.Any(e => e.Ai == ai && e.Task == Task.Care && e.Bag == other);
            Actor patient = null; float best = float.MaxValue;
            if (!cooling && !busy && slot >= 0 && !a.IsSeated() && sq == LocalPlayer.squad)
            {
                var me = LocalPlayer.actor;
                foreach (var c in Mates().Concat(new[] { me }))
                {
                    if (c == null || c.dead || c.IsSeated() || !Needs(job, c)) continue;
                    float d = Vector3.Distance(c.Position(), a.Position());
                    if (d < best) { best = d; patient = c; }
                }
            }
            bool near = patient != null && best <= M.CareRange;
            if (near && a.weapons[slot].ammo < a.weapons[slot].configuration.ammo)
                a.weapons[slot].ammo = a.weapons[slot].configuration.ammo;   // the squad's bags don't run out: the game's own 30 s between throws is the limit
            if (near && job == SquadBag.Ammo) patient.needsResupply = true;      // the game's throw goes by its own flag, which only looks at the weapon in hand
            Throw(job, a, ai, slot, near ? patient : null, cooling);
            if (job == SquadBag.Medic) { a.hasMedipack = near; if (near) a.medipackSlot = slot; }
            else { a.hasAmmoBox = near; if (near) a.ammoBoxSlot = slot; }

            var mine = errands.FirstOrDefault(e => e.Ai == ai && e.Task == Task.Care && e.Bag == job);
            if (mine != null) { if (cooling) End(mine, "bag thrown", M.HelpedSeconds); return; }
            if (near || patient == null) { if (patient == null) idle[(int)job] = null; return; }
            bool fighting = Fighting(ai);
            string why = !Free(a) ? "busy" : !Rested(a) ? "just back" : Boarding() ? "the squad is getting in"
                : !M.InRange(best, SquadOrders.GameState() == 0, fighting) ? (fighting ? "too far in a fight" : "too far") : null;
            if (why != null)
            {
                if (idle[(int)job] != why) Plugin.Log.LogInfo("[Roles] " + a.name + " doesn't go to " + patient.name + " (" + best.ToString("0") + " m): " + why);
                idle[(int)job] = why;
                return;
            }
            idle[(int)job] = null;
            var go = Start(Task.Care, SquadJob.Support, a, patient.Position(), false);
            go.Patient = patient; go.Bag = job;
            Plugin.Log.LogInfo("[Roles] " + a.name + " brings " + Bag(job) + " to " + patient.name + " (" + best.ToString("0") + " m" + (fighting ? ", in a fight)" : ")"));
        }

        static string Bag(SquadBag job) { return job == SquadBag.Medic ? "a medic bag" : "an ammo bag"; }

        // The throw itself is the game's. We keep it from being blocked, and throw the bag ourselves when it doesn't come:
        // the game starts its 30 s pause on the trigger pull, even if the bag was still being drawn and never left the hand.
        static void Throw(SquadBag job, Actor a, AiActorController ai, int slot, Actor patient, bool cooling)
        {
            var t = tosses[(int)job];
            if (t != null && t.Ai != ai) { calm.Remove(t.Ai); t = tosses[(int)job] = null; }
            if (t == null)
            {
                if (patient == null || a.fallenOver || a.IsSwimming() || a.IsOnLadder() || !a.HasUnholsteredWeapon() || !Rested(a) && Fighting(ai)) return;
                t = tosses[(int)job] = new Toss { Ai = ai, Bag = a.weapons[slot], Who = patient.name, Since = Time.time };
                calm.Add(ai);
                if (!errands.Any(e => e.Ai == ai)) ai.LeaveCover();
                Plugin.Log.LogInfo("[Roles] " + a.name + " gets out " + Bag(job) + " for " + t.Who);
            }
            bool thrown = t.Bag != null && (float)lastFired.GetValue(t.Bag) > t.Since;
            bool gaveUp = Time.time - t.Since > M.TossPatience;
            if (cooling && t.ThrownAt < 0f) t.ThrownAt = Time.time;
            bool settled = t.ThrownAt >= 0f && Time.time - t.ThrownAt > M.TossSettle;
            if (!thrown && t.Bag != null && (settled || gaveUp && patient != null) && !a.fallenOver)
            {
                if (a.activeWeapon != t.Bag && gaveUp && Time.time - t.Since < M.TossPatience + 1.5f) { a.SwitchWeapon(t.Bag.slot); return; }
                if (a.activeWeapon == t.Bag)
                {
                    if (t.Bag.ammo < 1) t.Bag.ammo = 1;
                    t.Bag.Fire(ai.FacingDirection(), false, true);
                    if (!cooling) { if (job == SquadBag.Medic) ai.squad.OnMedipackThrown(); else ai.squad.OnResupplyThrown(); }
                    t.ThrownAt = Time.time;
                    Plugin.Log.LogInfo("[Roles] " + a.name + " throws it by hand");
                    return;
                }
            }
            if (!settled && !(gaveUp && patient == null) && !(patient == null && !cooling) && Time.time - t.Since < M.TossPatience + 4f) return;
            Plugin.Log.LogInfo("[Roles] " + a.name + (thrown ? " threw " : " didn't throw ") + Bag(job) + " for " + t.Who);
            tosses[(int)job] = null; calm.Remove(ai);
            if (!thrown) rest[a] = Time.time + M.RestSeconds;
            if (a.activeWeapon == t.Bag) primary.Invoke(ai, null);
        }

        // ---------- marksman ----------
        // You mark by aiming when you are him yourself.
        static void Spot()
        {
            if (Time.time < nextSpot) return;
            nextSpot = Time.time + M.SpotEvery;
            var a = Holder(SquadJob.Marksman);
            if (a == null || !a.aiControlled || a.IsSeated() || a.fallenOver || a.IsSwimming()) { watched.Clear(); return; }
            var eye = a.CenterPosition() + Vector3.up * 0.4f; var facing = a.controller.FacingDirection();
            var keep = new HashSet<Actor>();
            foreach (var x in ActorManager.instance.actors)
            {
                if (x == null || x.dead || x.team < 0 || x.team == a.team) continue;
                var to = x.CenterPosition() - eye; float d = to.magnitude;
                if (d > M.SpotRange || Vector3.Angle(facing, to) > M.SpotAngle || Physics.Linecast(eye, x.CenterPosition(), Sight)) continue;
                float s; bool before = watched.TryGetValue(x, out s); s += M.SpotEvery; watched[x] = s; keep.Add(x);
                float need = M.SpotSeconds(d);
                if (s < need) continue;
                if (before && s - M.SpotEvery < need) { if (spotted++ == 0) Log("marksman " + a.name + " marks the first enemy, " + d.ToString("0") + " m away"); }
                var v = x.IsSeated() ? x.seat.vehicle : null;
                Markers.TagTimed(v == null ? x : null, v, M.SpotLife, So05DroneModel.TagCap);
            }
            foreach (var k in watched.Keys.Where(k => !keep.Contains(k)).ToList()) watched.Remove(k);
        }

        // ---------- machine gunner ----------
        // Every round he fires (or you, when you are him): who does it pass close to? Same path the game uses for its own
        // "taking fire", which only makes them look that way.
        static void Round(Projectile p)
        {
            var a = Holder(SquadJob.Gunner);
            if (a == null || p.killCredit != a || a.IsSeated() || a.weapons[0] == null || p.sourceWeapon != a.weapons[0]) return;
            var from = p.transform.position; var dir = p.velocity.normalized;
            if (dir == Vector3.zero) return;
            RaycastHit h;
            float reach = Physics.Raycast(from, dir, out h, 800f, Level, QueryTriggerInteraction.Ignore) ? h.distance + 3f : 800f;
            foreach (var x in ActorManager.instance.actors)
            {
                if (x == null || x.dead || !x.aiControlled || x.team < 0 || x.team == a.team || x.IsSeated() && x.seat.enclosed) continue;
                var to = x.CenterPosition() - from; float along = Vector3.Dot(to, dir);
                if (along < 0f || along > reach || (to - dir * along).sqrMagnitude > M.PinNear * M.PinNear) continue;
                var ai = x.controller as AiActorController;
                if (ai == null) continue;
                M.Pin pin;
                if (!pins.TryGetValue(ai, out pin)) pins[ai] = pin = new M.Pin();
                if (!pin.Round(Time.time)) continue;
                if (pinned++ == 0) Log("machine gunner pins the first enemy, " + along.ToString("0") + " m away");
                if (!x.IsSeated() && !ai.isDefaultMovementOverridden && !ai.HasCover()) takeCover.Invoke(ai, new object[] { -dir });
            }
        }

        // An enemy with his head down because of the machine gunner.
        internal static bool Pinned(AiActorController ai)
        {
            M.Pin p;
            return pins.Count > 0 && ai != null && pins.TryGetValue(ai, out p) && p.Down(Time.time);
        }

        // ---------- mechanic ----------
        static float Speed(Vehicle v) { return v.rigidbody != null ? v.rigidbody.velocity.magnitude : 0f; }

        static bool Worth(Vehicle v, bool stopped)
        {
            if (v == null || v.dead || !v.gameObject.activeInHierarchy) return false;
            var me = LocalPlayer.actor;
            var d = v.HasDriver() ? v.Driver() : null;
            bool other = d != null && d.aiControlled && (LocalPlayer.squad == null || !LocalPlayer.squad.members.Contains(d.controller));
            return M.Repairable(v.dead, v.isTurret, v.health, v.maxHealth, stopped ? Speed(v) : 0f, v.ownerTeam >= 0 && v.ownerTeam != me.team, other);
        }

        static void LookForRepairs()
        {
            var a = Holder(SquadJob.Engineer);
            var me = LocalPlayer.actor;
            if (a == null || !a.aiControlled || me == null || me.dead || a.IsSeated() || !Free(a) || !Rested(a) || Fighting((AiActorController)a.controller) || Boarding()) return;
            Vehicle best = null; float bd = M.RepairNear;
            foreach (var v in ActorManager.instance.vehicles)
            {
                if (v == null) continue;
                float d = Vector3.Distance(v.transform.position, a.Position());
                if (d < bd && Vector3.Distance(v.transform.position, me.Position()) < M.RepairFromYou && Worth(v, true)) { bd = d; best = v; }
            }
            if (best != null) StartRepair(a, best, false);
        }

        static void StartRepair(Actor a, Vehicle v, bool asked)
        {
            bool reboard = a.IsSeated();
            Vector3 stand;
            var ai = (AiActorController)a.controller;
            if (reboard) { reboard = a.seat.vehicle == v; ai.LeaveVehicle(true); }
            Stand(a, v, out stand);
            var e = Start(Task.Repair, SquadJob.Engineer, a, stand, asked);
            e.Vehicle = v; e.Reboard = reboard; e.Health = v.health; e.GainAt = Time.time;
            Log(a.name + " goes to repair " + v.name + " (" + (100f * v.health / v.maxHealth).ToString("0") + "%)" + (asked ? ", asked" : ""));
        }

        // Next to the hull on his side.
        static void Stand(Actor a, Vehicle v, out Vector3 stand)
        {
            var from = a.Position() + Vector3.up; var to = v.transform.position; to.y = Mathf.Max(to.y + 0.6f, from.y - 1f);
            var dir = to - from; float len = dir.magnitude;
            stand = to - (len > 0.1f ? dir / len : Vector3.forward) * (v.avoidanceRadius + 0.5f);
            foreach (var h in Physics.RaycastAll(from, dir, len, VehicleLayer, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                if (h.collider.GetComponentInParent<Vehicle>() == v) { stand = h.point - dir / len * 0.9f; break; }
            stand.y = a.Position().y;
            Vector3 snapped;
            if (So01Director.SnapWalkable(stand, out snapped) < 2f) stand = snapped;
        }

        // False = the errand ended.
        static bool RepairStep(Errand e)
        {
            var a = e.Ai.actor; var v = e.Vehicle;
            if (v == null || v.dead) { End(e, "vehicle lost"); return false; }
            if (v.health >= v.maxHealth - 0.5f) { End(e, "repaired"); if (e.Asked || e.InPlace) Toast.Show(a.name + " repaired the vehicle", 2.5f); return false; }
            if (Speed(v) > 3f) { End(e, "it drove off"); return false; }
            float hull = Hull(a, v);
            if (!e.InPlace)
            {
                if (a.IsSeated() || !M.AtVehicle(hull, Flat(a.Position(), e.Goal))) return true;
                e.InPlace = true; e.GainAt = Time.time; e.Health = v.health; e.Since = Time.time;   // arrived: a fresh clock for the work itself
                e.Ai.CancelPath(true);
                repairing.Add(e.Ai);
                Plugin.Log.LogInfo("[Roles] " + a.name + " at the vehicle, hull " + hull.ToString("0.0") + " m");
                return true;
            }
            if (hull > 7f) { e.InPlace = false; repairing.Remove(e.Ai); return true; }
            // The clock runs only while nothing gets better.
            if (v.health > e.Health + 0.5f) { e.GainAt = Time.time; e.Since = Time.time; }
            else if (Time.time - e.GainAt > M.RepairPatience && Time.time >= e.NextHand)
            {
                e.NextHand = Time.time + M.RepairEvery;
                v.Repair(M.RepairAmount);
                e.Since = Time.time;
            }
            e.Health = v.health;
            return true;
        }

        static float Hull(Actor a, Vehicle v)
        {
            var from = a.Position() + Vector3.up * 0.8f; var dir = v.transform.position + Vector3.up * 0.4f - from; dir.y *= 0.3f;
            foreach (var h in Physics.RaycastAll(from, dir, dir.magnitude, VehicleLayer, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                if (h.collider.GetComponentInParent<Vehicle>() == v) return h.distance;
            return Flat(a.Position(), v.transform.position) - v.avoidanceRadius * 0.6f;
        }

        // ---------- demolition soldier: walk there, plant, get clear ----------
        internal static bool Blasting(Actor a) { return errands.Any(e => e.Ai.actor == a && e.Task == Task.Blast); }

        internal static void SendToBlast(Demolition.Target t)
        {
            var a = Holder(SquadJob.Demolition);
            if (a == null || !a.aiControlled || !t.Open) return;
            SquadTactics.Recall(a);                           // a post would hold him there
            foreach (var x in errands.Where(x => x.Ai.actor == a).ToList()) End(x, "C4 asked");
            if (a.IsSeated() || !Free(a)) { Toast.Show("The demolition soldier can't do that right now"); return; }
            var near = RadarSabotage.Near(t.Go, a.Position() + Vector3.up); var side = a.Position() - near; side.y = 0f;
            Vector3 stand = near + (side.sqrMagnitude > 0.01f ? side.normalized : Vector3.forward) * 0.9f, on;
            stand.y = t.Go.transform.position.y; if (So01Director.SnapWalkable(stand, out on) >= 0f && Flat(on, stand) < 2f) stand = on;
            Start(Task.Blast, SquadJob.Demolition, a, stand, true).Target = t;
            Toast.Show(a.name + " takes C4 to the " + t.Name); Log(a.name + " sent to blow up the " + t.Name + ", " + Flat(a.Position(), stand).ToString("0") + " m");
        }

        // GainAt = when he started planting, NextHand = when the charge was on (0 = not yet).
        static void BlastStep(Errand e)
        {
            var a = e.Ai.actor; float t = Time.time;
            if (e.NextHand > 0f)                              // it is on: away from there, then back to the squad
            {
                if (e.Target.Go == null || Flat(a.Position(), e.Target.Go.transform.position) > DemolitionModel.Clear || t - e.NextHand > JammerModel.FuseSeconds) { End(e, "planted, clear"); return; }
            }
            else
            {
                if (!e.Target.Open) { End(e, "nothing left to blow up"); return; }
                bool there = Flat(a.Position(), RadarSabotage.Near(e.Target.Go, a.Position() + Vector3.up)) <= DemolitionModel.WorkReach;
                if (e.InPlace && !there) e.InPlace = false;
                if (there)
                {
                    if (!e.InPlace) { e.InPlace = true; e.GainAt = t; e.Ai.CancelPath(true); }
                    if (t - e.GainAt < DemolitionModel.WorkSeconds) return;
                    if (Demolition.Left <= 0) { End(e, "no C4 left"); return; }
                    e.Target.Plant(a); e.NextHand = t; e.InPlace = false; e.NextGoto = 0f;
                    var away = LocalPlayer.actor.Position() - e.Target.Go.transform.position; away.y = 0f; Vector3 on, goal = e.Target.Go.transform.position + (away.sqrMagnitude > 1f ? away.normalized : Vector3.forward) * (DemolitionModel.Clear + 6f);
                    e.Goal = So01Director.SnapWalkable(goal, out on) >= 0f ? on : goal;
                }
            }
            if (t >= e.NextGoto) { e.NextGoto = t + 1.5f; e.Ai.Goto(e.Goal, true); }
        }

        // ================================================================ squad wheel
        public static void AddItems(List<WheelItem> items)
        {
            if (!On || ImInsertion.Riding) return;
            var me = LocalPlayer.actor;
            if (me == null || me.dead) return;
            foreach (var k in kits.ToList())
            {
                var kit = k;
                string icon = TacticalArt.Art(M.Icon(k.Job));
                float d = Flat(me.Position(), k.Pos);
                if (k.Job == SquadJob.AntiTank && !me.IsSeated() && d <= M.PickupRange && LauncherSpace(me) < 0)
                {
                    int slot = me.activeWeaponSlot >= 2 && me.activeWeaponSlot <= 4 ? me.activeWeaponSlot : 3;
                    var old = me.weapons[slot] != null && me.weapons[slot].weaponEntry != null ? me.weapons[slot].weaponEntry.name : "";
                    items.Add(new WheelItem("Swap", () => Take(kit, me, slot), "Swaps it for your " + old) { Name = "Take launcher", Icon = icon });
                    continue;
                }
                bool going = errands.Any(e => e.Kit == kit);
                var mate = Mates().Where(Free).OrderBy(a => Flat(a.Position(), kit.Pos)).FirstOrDefault(a => !a.IsSeated());
                items.Add(new WheelItem(M.KitWord(k.Job), () => { if (mate != null && !mate.dead && kits.Contains(kit) && Free(mate)) Fetch(kit, mate); }, "Sends " + (mate != null ? mate.name : "a squadmate") + " to get it, or walk over it yourself")
                { Sub = going ? "on the way" : mate != null ? "sends " + mate.name : "walk over it", Enabled = !going && mate != null, Icon = icon, Name = "Recover " + M.Kit(k.Job) });
            }
            RepairItem(items, me);
        }

        static void Fetch(Kit kit, Actor mate)
        {
            Start(Task.Fetch, kit.Job, mate, kit.Pos, true).Kit = kit;
            Toast.Show(mate.name + " is getting the " + M.Kit(kit.Job));
            Log(mate.name + " sent for the " + M.Kit(kit.Job));
        }

        static void RepairItem(List<WheelItem> items, Actor me)
        {
            var a = Holder(SquadJob.Engineer);
            if (a == null || !a.aiControlled) return;
            Vehicle v = me.IsSeated() && Worth(me.seat.vehicle, false) ? me.seat.vehicle : null;
            if (v == null)
                v = ActorManager.instance.vehicles.Where(x => x != null && Vector3.Distance(x.transform.position, me.Position()) < M.RepairFromYou && Worth(x, false))
                    .OrderBy(x => Vector3.Distance(x.transform.position, me.Position())).FirstOrDefault();
            if (v == null) return;
            bool busy = errands.Any(e => e.Ai.actor == a && e.Task == Task.Repair);
            string why = busy ? "on it" : waiting != null && waiting.actor == a ? "busy with the drone" : Speed(v) > M.RepairSpeed ? "stop the vehicle first"
                : Vector3.Distance(a.Position(), v.transform.position) > M.RepairAsked ? "the mechanic is too far away" : null;
            items.Add(new WheelItem("Repair", () =>
            {
                if (a.dead || v == null || v.dead) return;
                SquadTactics.Recall(a);                           // a post would hold him there
                foreach (var e in errands.Where(x => x.Ai.actor == a).ToList()) End(e, "repair asked");
                if (!a.IsSeated() && !Free(a)) { Toast.Show("The mechanic can't do that right now"); return; }
                StartRepair(a, v, true);
                Toast.Show(a.name + " is on the repair");
            }, "Your mechanic repairs it, " + (100f * v.health / v.maxHealth).ToString("0") + "% left")
            { Sub = why ?? "", Name = "Repair vehicle", Enabled = why == null, Icon = TacticalArt.Art(M.Icon(SquadJob.Engineer)) });
        }

        // ================================================================ hooks
        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(SpecOpsMode), "SpawnAttackers")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Low)]                   // after the callsigns
            static void Spawned(SpecOpsMode __instance)
            {
                try { Assign(__instance); }
                catch (Exception e) { Reset(); Plugin.Log.LogWarning("[Roles] no specialists this match: " + e); }
            }

            // The game only repairs on its own Repair order (the whole squad): ours is one soldier.
            [HarmonyPatch(typeof(AiActorController), "IsRepairing")]
            [HarmonyPostfix]
            static void Repairing(AiActorController __instance, ref bool __result)
            {
                if (repairing.Count == 0 || __result || !repairing.Contains(__instance)) return;
                var e = errands.FirstOrDefault(x => x.Ai == __instance);
                if (e == null || e.Vehicle == null || !__instance.actor.HasUnholsteredWeapon()) return;
                __instance.targetRepairVehicle = e.Vehicle;
                __result = true;
            }

            [HarmonyPatch(typeof(ActorManager), "RegisterProjectile")]
            [HarmonyPostfix]
            static void Fired(Projectile p)
            {
                if (!On || p == null) return;
                try { Round(p); }
                catch (Exception e) { broken = true; Plugin.Log.LogWarning("[Roles] stopped for this match (machine gunner): " + e); }
            }

            // Pinned: the aim wanders, and he stays low.
            [HarmonyPatch(typeof(AiActorController), "GetSwingMagnitude")]
            [HarmonyPostfix]
            static void Swing(AiActorController __instance, ref float __result) { if (Pinned(__instance)) __result += M.PinSwing; }

            [HarmonyPatch(typeof(AiActorController), "GetWantsToCrouch")]
            [HarmonyPostfix]
            static void Low(AiActorController __instance, ref bool __result)
            {
                if (!__result && Pinned(__instance)) __result = !__instance.InCover() || M.HeadDown(Time.time, __instance.GetInstanceID());
            }

            // The game never throws a bag with an enemy in sight, which in a fight is always. Ours looks away for the throw.
            [HarmonyPatch(typeof(AiActorController), "HasSpottedTarget")]
            [HarmonyPostfix]
            static void Spotted(AiActorController __instance, ref bool __result)
            {
                if (__result && calm.Count > 0 && calm.Contains(__instance)) __result = false;
            }
        }
    }
}
