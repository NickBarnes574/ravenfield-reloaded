// Spec Ops squad switch (Nick 26 Dec): trade places with a living squadmate, e.g. take the machine gun before a hard fight.
// Single player, Native and Enhanced; both soldiers on foot. Rules in SquadSwitchModel.cs.
// The game's own takeover (ActorManager.PlayerTakeOverBot, see SquadTakeover) kills both bodies and respawns the player.
// Here nobody dies: the two Actors trade position, stance, weapons with ammo, health, skin, name and squad job. So you stay
// the squad's leader, the mission keeps its squad, and nothing counts as a loss. Your old soldier is the AI's Actor in your
// old place: he takes cover, holds for a moment, then follows you or the squad's order again.
// Kept with you in every body: the grenade and binocular slots (ExtraSlots), they are the player's own.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.SquadSwitchModel;

namespace RavenfieldController
{
    internal static class SquadSwitch
    {
        const int Ground = 2232321;       // the game's own standing ground mask (Actor, SpecOpsMode.SpawnAttackers)
        const int Carried = 5;            // the game's weapon slots; the ones after it are ExtraSlots

        static ConfigEntry<KeyCode> key;
        public static KeyCode Key { get { return key != null ? key.Value : KeyCode.None; } }

        static SpecOpsMode match;         // the mission the state below belongs to
        static bool gliding, broken;
        static float hitAt, switchedAt;
        static AiActorController holding; static float heldSince; static int heldSerial;

        static readonly MethodInfo spawnWeapon = AccessTools.Method(typeof(Actor), "SpawnWeapon");
        static readonly MethodInfo climbing = AccessTools.Method(typeof(Actor), "IsClimbingObstacle");
        static readonly MethodInfo resetPosition = AccessTools.Method(typeof(FpsActorController), "ResetActorPosition");
        static readonly FieldInfo fallStart = AccessTools.Field(typeof(Actor), "fallStartHeight");
        static readonly FieldInfo highlighted = AccessTools.Field(typeof(Actor), "highlightAction");
        static readonly FieldInfo highPriority = AccessTools.Field(typeof(Actor), "isHighPriotityTargetAction");
        static readonly FieldInfo goggles = AccessTools.Field(typeof(FpsActorController), "goggles");
        static readonly FieldInfo cachedNode = AccessTools.Field(typeof(AiActorController), "cachedTargetNode");
        static readonly FieldInfo lookRotation = AccessTools.Field(typeof(AiActorController), "lookRotation");
        static readonly FieldInfo walkerField = AccessTools.Field(typeof(FpsActorController), "characterController");
        static readonly FieldInfo seeker = AccessTools.Field(typeof(AiActorController), "seeker");

        public static void Bind(ConfigFile c)
        {
            key = c.Bind("Keyboard", "SwitchSoldierKey", KeyCode.H, "Keyboard, Spec Ops: hold to open the soldier wheel, point with the mouse, release to switch to that squadmate.");
        }

        static SpecOpsMode Mode { get { return GameModeBase.activeGameMode as SpecOpsMode; } }

        // The camera is on its way to the other soldier.
        public static bool Gliding { get { return gliding && match != null && ReferenceEquals(match, Mode); } }

        // The wheel has something to offer: a living squadmate in a single player Spec Ops mission.
        public static bool Available
        {
            get
            {
                var so = Mode; var me = LocalPlayer.actor;
                if (broken && ReferenceEquals(so, match)) return false;
                if (so == null || so.attackerActors == null || me == null || me.dead || GameManager.gameOver || GameManager.IsSpectating()) return false;
                if (CoopBridge.Present && CoopBridge.Active || !So01Director.SwitchOn) return false;
                foreach (var a in so.attackerActors) if (a != null && a.aiControlled && !a.dead) return true;
                return false;
            }
        }

        static void Begin(SpecOpsMode so)
        {
            if (ReferenceEquals(so, match)) return;
            match = so; gliding = broken = false; holding = null; hitAt = switchedAt = -999f;
        }

        internal static bool Awkward(Actor a)
        {
            return a.fallenOver || a.IsSwimming() || a.IsOnLadder() || a.parachuteDeployed || (bool)climbing.Invoke(a, null);
        }

        static SwitchFacts Facts(Actor a)
        {
            var me = LocalPlayer.actor; var c = LocalPlayer.controller; var ai = a.controller as AiActorController;
            return new SwitchFacts
            {
                Busy = gliding || SquadTakeover.Running || ImInsertion.Riding || So05Drones.Piloting || Pda.Showing || c.inPhotoMode || !c.inputEnabled,
                YouSeated = me.IsSeated(), YouAwkward = !me.IsSeated() && (Awkward(me) || !c.OnGround()),
                SinceHit = Time.time - hitAt, SinceSwitch = Time.time - switchedAt,
                Down = a.dead, Seated = a.IsSeated(), Boarding = ai != null && ai.IsEnteringVehicle(),
                Awkward = !a.dead && (Awkward(a) || ai == null || ai.IsFollowingScriptedPath()),
            };
        }

        // ================================================================ the wheel
        static string Gun(Actor a) { var w = a.weapons[0] != null ? a.weapons[0] : a.activeWeapon; return w == null ? "" : string.IsNullOrEmpty(w.displayName) ? (w.weaponEntry != null ? w.weaponEntry.name : "") : w.displayName; }

        // Everybody in roster order, you included, so a soldier keeps his place on the ring whoever you are playing.
        public static void BuildWheel(Wheel wheel, string button)
        {
            var so = Mode;
            if (so == null) return;
            Begin(so);
            var items = new List<WheelItem>();
            foreach (int slot in Enumerable.Range(0, so.attackerActors.Length).OrderBy(i => SquadTakeover.Number(so, i)))
            {
                var a = so.attackerActors[slot];
                if (a == null) continue;
                bool me = a == LocalPlayer.actor;
                string gun = a.dead ? "" : WheelModel.WheelLabel(Gun(a)), job = a.dead ? null : SquadRoles.JobName(a);
                string why = me ? "this is you" : M.Block(Facts(a));
                Sprite art = null;
                try { if (!a.dead && a.weapons[0] != null && a.weapons[0].weaponEntry != null) art = WeaponPicker.SpriteOf(a.weapons[0].weaponEntry); } catch { }
                items.Add(new WheelItem(job ?? (gun.Length > 0 ? gun : a.name), () => Start(a), a.name + (gun.Length > 0 ? "  ·  " + gun : ""))
                {
                    Sub = why != null ? a.name + "  ·  " + why : a.name + "  ·  " + M.Health(a.health, a.maxHealth),
                    Current = me, Enabled = why == null, Art = art,
                });
            }
            wheel.Style(310f, 0.5f, true);     // the weapon wheel's ring: same content (picture, name, small line)
            wheel.Open("Switch soldier", items, button);
        }

        // ================================================================ the switch
        static void Start(Actor to)
        {
            var so = Mode;
            if (so == null || to == null || !Available) return;
            Begin(so);
            string why = M.Block(Facts(to));      // things may have changed while the wheel was open
            if (why != null) { Toast.Show(to.name + ": " + why, 2f); return; }
            gliding = true; ControlHints.Used(Hint.Switch);
            so.StartCoroutine(Glide(so, to));
        }

        static IEnumerator Glide(SpecOpsMode so, Actor to)
        {
            var me = LocalPlayer.actor; var c = LocalPlayer.controller;
            bool meSafe = me.isInvulnerable, toSafe = to.isInvulnerable;
            var from = c.fpCamera.transform.position; var rot = c.fpCamera.transform.rotation;
            float distance = Vector3.Distance(from, to.CenterPosition()), seconds = M.GlideSeconds(distance), arc = M.Arc(distance);
            if (Physics.Raycast(from, Vector3.up, arc + 1f, Ground) || Physics.Raycast(to.CenterPosition(), Vector3.up, arc + 1f, Ground)) arc = 0f;   // under a roof
            me.isInvulnerable = to.isInvulnerable = true;      // nobody is steering either of them
            c.DisableInput();
            me.ResetWeaponInputs();
            FpsActorController.TakeThirdPersonCameraControl();
            c.ThirdPersonCamera();
            var cam = c.tpCamera.transform;
            string stop = null;
            float t = 0f;
            while (true)
            {
                var head = to.transform.position + Vector3.up * (to.stance == Actor.Stance.Prone ? 0.45f : to.stance == Actor.Stance.Crouch ? 0.95f : 1.53f);   // FpsActorController's eye heights
                float s = M.Ease(t);
                cam.position = Vector3.Lerp(from, head, s) + Vector3.up * M.Lift(s, arc);
                cam.rotation = Quaternion.Slerp(rot, Quaternion.LookRotation(Facing(to)), s);
                if (t >= 1f) break;
                yield return null;
                if (so == null || !ReferenceEquals(so, Mode)) yield break;           // the match is gone, and everything with it
                if (GameManager.gameOver) stop = "match over";
                else if (me.dead) stop = "you were killed";
                else if (to.dead) stop = to.name + " was killed";
                else if (to.IsSeated() || Awkward(to) || me.IsSeated() || Awkward(me)) stop = to.name + " can't be reached";
                if (stop != null) break;
                t += Time.deltaTime / seconds;
            }
            if (stop == null) stop = Trade(so, me, to);
            // Whatever happened: camera, input and protection go back.
            me.isInvulnerable = meSafe; to.isInvulnerable = toSafe;
            FpsActorController.ReleaseThirdPersonCameraControl();
            if (!me.dead && !GameManager.gameOver) { c.FirstPersonCamera(); c.EnableInput(); }
            gliding = false;
            if (stop != null)
            {
                Log("switch to " + to.name + " stopped: " + stop);
                if (!me.dead && !GameManager.gameOver) Toast.Show("Switch cancelled", 2f);
            }
        }

        static Vector3 Facing(Actor a)
        {
            var f = a.controller.FacingDirection(); f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : a.transform.forward;
        }

        static void Log(string s)
        {
            Plugin.Log.LogInfo("[Switch] " + s);
            So01Director.Write("[" + So01Director.Now() + "] squad switch: " + s);
        }

        // ================================================================ trading places
        class Gun1 { public WeaponManager.WeaponEntry Entry; public int[] Ammo, Spare; }
        class Body
        {
            public Vector3 Pos, Facing; public Actor.Stance Stance; public Gun1[] Guns; public int Slot;
            public float Health, MaxHealth; public bool Resupply, Hero; public ActorSkin Skin; public string Name; public object Seen, Priority;
        }

        static Body Read(Actor a)
        {
            var b = new Body
            {
                Pos = Feet(a), Facing = Facing(a), Stance = a.stance, Slot = a.activeWeaponSlot, Guns = new Gun1[Carried],
                Health = a.health, MaxHealth = a.maxHealth, Resupply = a.needsResupply, Hero = a.hasHeroArmor, Skin = a.overrideActorSkin, Name = a.name,
                Seen = highlighted.GetValue(a), Priority = highPriority.GetValue(a),
            };
            for (int i = 0; i < Carried; i++)
            {
                var w = a.weapons[i];
                if (w == null || w.weaponEntry == null) continue;
                var parts = w.GetComponentsInChildren<Weapon>(true);     // the weapon itself first, then e.g. its grenade launcher
                b.Guns[i] = new Gun1 { Entry = w.weaponEntry, Ammo = parts.Select(p => p.ammo).ToArray(), Spare = parts.Select(p => p.spareAmmo).ToArray() };
            }
            return b;
        }

        static Vector3 Feet(Actor a)
        {
            RaycastHit h;
            var p = a.Position();
            return Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out h, 2f, Ground, QueryTriggerInteraction.Ignore) ? h.point : p;
        }

        // Null = done. Anything that throws half way stops the feature for this match; you are alive and in control either way.
        static string Trade(SpecOpsMode so, Actor me, Actor to)
        {
            var c = LocalPlayer.controller; var ai = (AiActorController)to.controller;
            try
            {
                if (holding == ai) EndHold("you took him over");
                bool nightVision = NightVision.isEnabled;
                var mine = Read(me); var his = Read(to);

                // Jobs first: it ends his errands while he is still where they left him, and hands the movement back.
                SquadTactics.Forget(to);                          // his post is where you stand now
                SquadRoles.Swap(me, to);
                Revive.Swap(me, to);
                Clear(ai, to);

                Wear(me, his); Wear(to, mine);
                Place(to, mine); Place(me, his);
                lookRotation.SetValue(ai, Quaternion.LookRotation(mine.Facing));
                resetPosition.Invoke(c, null);
                c.fpParent.fpCameraRoot.localEulerAngles = Vector3.zero;

                Arm(me, his); Arm(to, mine);
                if (SquadRoles.Active) { to.hasMedipack = false; to.hasAmmoBox = false; }      // SquadRoles raises these when it's time to throw
                goggles.SetValue(c, me.weapons.OfType<NightVision>().FirstOrDefault());
                if (nightVision && !NightVision.isEnabled) GameManager.EnableNightVision();

                me.name = his.Name; to.name = mine.Name;
                SquadTakeover.TradeNumbers(so, Array.IndexOf(so.attackerActors, to));
                Retarget(me, to);
                IngameUI.OnPlayerTookOverBot();                  // the game's weapon panel
                switchedAt = Time.time;
                StartHold(ai, mine);

                string job = SquadRoles.JobName(me);
                Toast.Show("You are " + me.name + (job != null ? ", " + job.ToLowerInvariant() : ""), 2.5f);
                Log("you are now " + me.name + " (" + (job ?? "rifleman") + ", " + Gun(me) + ", " + M.Health(me.health, me.maxHealth) + "), " + Vector3.Distance(mine.Pos, his.Pos).ToString("0")
                    + " m away; " + to.name + " stays behind with " + Gun(to));
                return null;
            }
            catch (Exception e)
            {
                broken = true;
                Plugin.Log.LogWarning("[Switch] off for this match: " + e);
                try { ai.ReleaseDefaultMovementOverride(); } catch { }
                return "error";
            }
        }

        // Nothing of what he was doing over there may go on over here.
        static void Clear(AiActorController ai, Actor a)
        {
            ai.LeaveCover();
            if (ai.IsEnteringVehicle()) ai.LeaveVehicle(true);    // an ended errand may have sent him back to the squad's vehicle
            ai.CancelPath(true);
            // A path still being worked out would start from the old place.
            var s = seeker.GetValue(ai);
            var cancel = s != null ? AccessTools.Method(s.GetType(), "CancelCurrentPathRequest") : null;
            if (cancel != null) cancel.Invoke(s, cancel.GetParameters().Select(p => p.DefaultValue).ToArray());
            // Near this node the game walks followers in a straight line, without a path.
            cachedNode.SetValue(ai, null);
            ai.target = null;
            ai.isCompletingPlayerMoveOrder = false;
            a.ResetWeaponInputs();
        }

        static void Place(Actor a, Body b)
        {
            // Yours moves with the character controller off: switched on, it keeps its own position and pulls you back (as ImInsertion.Put).
            var walker = a.aiControlled ? null : (CharacterController)walkerField.GetValue(LocalPlayer.controller);
            bool on = walker != null && walker.enabled;
            if (on) walker.enabled = false;
            a.SetPositionAndRotation(b.Pos, Quaternion.LookRotation(b.Facing));
            if (!a.aiControlled) LocalPlayer.controller.transform.position = b.Pos + Vector3.up * 0.05f;   // the game drops you in from half your height
            if (on) { Physics.SyncTransforms(); walker.enabled = true; }
            a.ResetCachedVelocity();
            fallStart.SetValue(a, b.Pos.y);                      // or the height between the two counts as a fall
            a.ForceStance(b.Stance);
        }

        static void Wear(Actor a, Body b)
        {
            a.health = M.Carry(b.Health, b.MaxHealth, a.maxHealth);
            a.needsResupply = b.Resupply; a.hasHeroArmor = b.Hero;
            highlighted.SetValue(a, b.Seen); highPriority.SetValue(a, b.Priority);
            if (a.overrideActorSkin == b.Skin) return;
            if (b.Skin != null) { a.SetModelSkin(b.Skin); return; }
            a.ResetModelSkin();
            var team = ActorManager.instance.actorSkin[a.team];
            if (!a.aiControlled && team != null) a.controller.OnActorSkinChange(team);        // your arms and legs
        }

        static void Arm(Actor a, Body b)
        {
            a.HolsterActiveWeapon();
            for (int i = 0; i < Carried; i++) { a.DropWeapon(i); a.weapons[i] = null; }
            a.hasAmmoBox = a.hasMedipack = a.hasRepairTool = a.hasSmokeScreen = false;         // as SpawnLoadoutWeapons; SpawnWeapon sets them
            for (int i = 0; i < Carried; i++)
            {
                var g = b.Guns[i];
                if (g == null) continue;
                var w = (Weapon)spawnWeapon.Invoke(a, new object[] { g.Entry, i });
                if (w == null) continue;
                var parts = w.GetComponentsInChildren<Weapon>(true);
                for (int k = 0; k < parts.Length && k < g.Ammo.Length; k++) { parts[k].ammo = g.Ammo[k]; parts[k].spareAmmo = g.Spare[k]; }
            }
            int slot = Usable(a, b.Slot) ? b.Slot : Enumerable.Range(0, Carried).Where(i => Usable(a, i)).DefaultIfEmpty(-1).First();
            if (slot >= 0) a.SwitchWeapon(slot);
            foreach (var w in a.weapons) if (w != null) w.OnAmmoChanged();
        }
        static bool Usable(Actor a, int slot) { return slot >= 0 && slot < Carried && a.weapons[slot] != null && !a.weapons[slot].IsToggleable(); }

        // Enemies shoot at an Actor. Whoever was shooting at the soldier over there goes on shooting at that soldier, not at
        // you in your new place.
        static void Retarget(Actor a, Actor b)
        {
            int n = 0;
            foreach (var x in ActorManager.instance.actors)
            {
                var ai = x != null && !x.dead && x.team != a.team ? x.controller as AiActorController : null;
                if (ai == null) continue;
                if (ai.target == a) { ai.target = b; n++; } else if (ai.target == b) { ai.target = a; n++; }
            }
            foreach (var squads in ActorManager.instance.squadsOnTeam)
                foreach (var s in squads)
                    if (s.attackTarget == a) s.attackTarget = b; else if (s.attackTarget == b) s.attackTarget = a;
            if (n > 0) Plugin.Log.LogInfo("[Switch] " + n + " enemies keep their target");
        }

        // ================================================================ the soldier you leave behind
        static void StartHold(AiActorController ai, Body place)
        {
            var cm = CoverManager.instance;
            CoverPoint cover = null;
            if (cm != null)
            {
                cover = Near(cm.GetCoverPositionAgainstDirection(place.Pos, place.Facing), place.Pos) ?? Near(cm.ClosestVacant(place.Pos), place.Pos);
                if (cover != null) ai.EnterCover(cover);
            }
            if (So05Drones.Owner == ai.actor) return;            // he stands still for the drone already (SquadRoles)
            ai.OverrideDefaultMovement();                        // no following or strafing; the way to his cover is already under way
            holding = ai; heldSince = Time.time; heldSerial = SquadOrders.Serial;
            Plugin.Log.LogInfo("[Switch] " + ai.actor.name + (cover != null ? " takes cover " + Vector3.Distance(cover.transform.position, place.Pos).ToString("0") + " m away" : " holds where he is, no cover near"));
        }

        static CoverPoint Near(CoverPoint c, Vector3 p) { return c != null && Vector3.Distance(c.transform.position, p) <= M.CoverRange ? c : null; }

        // SquadTactics sends him somewhere: it holds his movement from here on.
        internal static bool Holds(AiActorController ai) { return ai != null && holding == ai; }
        internal static void DropHold(AiActorController ai) { if (holding == ai) holding = null; }

        static void EndHold(string why)
        {
            var ai = holding; holding = null;
            if (ai == null || ai.actor == null || ai.actor.dead) return;
            var me = LocalPlayer.actor;
            SquadRoles.Release(ai, me != null && !me.dead && me.IsSeated() ? me.seat.vehicle : null);     // back to following, or to the squad's order
            Plugin.Log.LogInfo("[Switch] " + ai.actor.name + " rejoins: " + why);
        }

        // Every frame (Plugin.Update).
        public static void Tick()
        {
            if (match == null) return;
            if (!ReferenceEquals(match, Mode)) { match = null; gliding = false; holding = null; return; }
            if (holding == null) return;
            if (holding.actor == null || holding.actor.dead) { holding = null; return; }
            var me = LocalPlayer.actor;
            bool order = SquadOrders.Serial != heldSerial, seated = me != null && !me.dead && me.IsSeated();
            if (M.HoldOver(Time.time - heldSince, order, seated)) EndHold(seated ? "you got in" : order ? "new order" : "time is up");
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(FpsActorController), "ReceivedDamage")]
            [HarmonyPostfix]
            static void Hit(float damage)
            {
                var so = Mode;
                if (so == null || damage <= 0f) return;
                Begin(so);
                hitAt = Time.time;
            }

            // Keyboard: the mouse points on the wheel instead of turning your head.
            [HarmonyPatch(typeof(FpsActorController), "IsMouseLookEnabled")]
            [HarmonyPostfix]
            static void Look(ref bool __result) { if (Plugin.SoldierKeyWheel) __result = false; }
        }
    }
}
