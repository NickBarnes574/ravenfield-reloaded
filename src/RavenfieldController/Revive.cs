// Spec Ops revive, the running part (Nick 27 Dec; rules in ReviveModel.cs). Single player, Native and Enhanced.
//   - In this game a soldier who dies stays an Actor with dead = true and a limp body, and Spec Ops never respawns him. So a
//     revive is the game's own SpawnAt on the spot, with the weapons and ammo he had when he fell, and then the game's own
//     getting up from the pose he was lying in.
//   - "Down" is the game's "dead", so everything that counts dead soldiers (objectives, patrols, score) works as before. An
//     objective that is complete stays complete. A revived soldier joins his old squad if it still exists, else the squad of
//     whoever revived him. The mission's officers can't be revived.
//   - Whoever goes to help is moved with the game's movement override. A soldier who already has it belongs to other code
//     and is left alone; it is released only by whoever set it.
//   - You go down: SquadTakeover asks HoldsDefeat() first. When a squadmate can reach you, the takeover waits.
// A runtime exception stops reviving for this match (logged); the game goes on as without it.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;
using M = RavenfieldController.ReviveModel;

namespace RavenfieldController
{
    internal static class Revive
    {
        const int Level = 4194305;        // level geometry + terrain
        const int Ground = 2232321;       // the game's own standing ground mask

        class Gun { public WeaponManager.WeaponEntry Entry; public int[] Ammo, Spare; }

        // Someone lying there.
        internal class Body
        {
            public Actor A; public Squad Squad; public bool Ours, Hero, Officer, Resupply; public float At;
            public Vector3 Threat; public bool HasThreat;
            public ObjectiveEntry Line;
            public bool Rolled, Will; public float ReadyAt;
            public int Tries; public bool GivenUp;                // you
            internal object[] Guns;
        }

        enum Phase { Go, Drag, Shot }
        class Job
        {
            public AiActorController Ai; public Body Body; public Phase Phase; public bool Ours, Asked, Dragged;
            public float Since, PhaseAt, NextGoto, Speed; public int Serial; public Vector3 Safe; public Rigidbody Grip;
        }

        static SpecOpsMode match;
        static bool broken, reviving, told;
        static readonly List<Body> bodies = new List<Body>();
        static readonly HashSet<Actor> spent = new HashSet<Actor>();    // their shot is used
        static readonly List<Job> jobs = new List<Job>();
        static readonly Dictionary<Actor, float> rest = new Dictionary<Actor, float>();
        static float nextScan, held; static Body aimed; static bool letGo;
        static int byYou, bySquad, byOthers, drags;

        static readonly System.Reflection.FieldInfo ragdollBones = AccessTools.Field(typeof(ActiveRaggy), "ragdollTransforms");
        static readonly System.Reflection.FieldInfo hoverSeat = AccessTools.Field(typeof(FpsActorController), "useRayHoverSeat");

        static bool Coop { get { return CoopBridge.Present && CoopBridge.Active; } }
        static SpecOpsMode Mode { get { return GameModeBase.activeGameMode as SpecOpsMode; } }
        internal static bool On
        {
            get { return match != null && !broken && ReferenceEquals(match, Mode) && !GameManager.gameOver && !Coop && !GameManager.IsSpectating() && So01Director.ReviveOn; }
        }

        static void Log(string s)
        {
            Plugin.Log.LogInfo("[Revive] " + s);
            So01Director.Write("[" + So01Director.Now() + "] revive: " + s);
        }

        static void Fail(string where, Exception e)
        {
            broken = true;
            Plugin.Log.LogWarning("[Revive] off for this match (" + where + "): " + e);
            foreach (var j in jobs.ToList()) { try { End(j, "off"); } catch { } }
            jobs.Clear(); held = 0f; aimed = null;
            foreach (var b in bodies) DropLine(b);
        }

        static void Reset(SpecOpsMode so)
        {
            if (byYou + bySquad + byOthers + drags > 0) Plugin.Log.LogInfo("[Revive] last match: by you " + byYou + ", by your squad " + bySquad + ", by others " + byOthers + ", dragged to safety " + drags);
            match = so; broken = reviving = told = letGo = false;
            bodies.Clear(); spent.Clear(); jobs.Clear(); rest.Clear();
            nextScan = held = 0f; aimed = null; byYou = bySquad = byOthers = drags = 0;
        }

        // ================================================================ what others ask
        static Body Of(Actor a) { return bodies.FirstOrDefault(b => b.A == a); }
        internal static bool HasShot(Actor a) { return !spent.Contains(a); }
        // Down, with the shot unused.
        internal static bool Possible(Actor a) { return On && a != null && a.dead && HasShot(a) && Of(a) != null; }
        // On the way to someone, or helping.
        internal static bool Busy(AiActorController ai) { return ai != null && jobs.Any(j => j.Ai == ai); }
        internal static void Stop(Actor a, string why) { foreach (var j in jobs.Where(x => x.Ai.actor == a).ToList()) End(j, why); }
        // Who is coming for you, "" = nobody.
        internal static string Helper
        {
            get
            {
                var j = jobs.Count == 0 || !On ? null : jobs.FirstOrDefault(x => x.Body.A == LocalPlayer.actor);
                return j != null && j.Ai != null ? j.Ai.actor.name : "";
            }
        }
        // Two living soldiers trade bodies (SquadSwitch): the shot belongs to the soldier, not to the Actor.
        internal static void Swap(Actor a, Actor b)
        {
            Stop(a, "changed places"); Stop(b, "changed places");
            SetSpent(a, b, spent.Contains(a), spent.Contains(b));
        }
        static void SetSpent(Actor a, Actor b, bool wasA, bool wasB)
        {
            if (wasA) spent.Add(b); else spent.Remove(b);
            if (wasB) spent.Add(a); else spent.Remove(a);
        }

        // ================================================================ someone falls
        static void Dying(Actor a, DamageInfo info, bool silent)
        {
            if (a == null || a.dead || !On || a.team < 0) return;
            foreach (var j in jobs.Where(x => x.Ai.actor == a).ToList()) End(j, "down");      // while his speed is still his
            var old = Of(a);
            if (old != null) Forget(old);
            if (silent) return;                                       // removed by the game or by us: no body
            bool ours = match.attackerActors != null && Array.IndexOf(match.attackerActors, a) >= 0;
            var b = new Body { A = a, Squad = a.controller.GetSquad(), Ours = ours, Hero = a.hasHeroArmor, Resupply = a.needsResupply, At = Time.time, Officer = IsOfficer(a), Guns = Carried(a) };
            if (info.sourceActor != null && info.sourceActor != a) { b.Threat = info.sourceActor.CenterPosition(); b.HasThreat = true; }
            bodies.Add(b);
            if (!ours || !a.aiControlled) return;
            bool shot = HasShot(a);
            string job = SquadRoles.JobName(a);
            if (job == null) Toast.Show(M.Down(a.name, shot), 4f);    // specialists have their own message (SquadRoles)
            // A drone kit, radio or launcher gets its own line at the same place.
            if (shot) b.Line = ObjectiveUi.CreateObjective(M.Prompt(a.name), a.CenterPosition());
        }

        static bool IsOfficer(Actor a)
        {
            if (So07Threat.IsOfficer(a)) return true;
            if (match.activeScenarios != null)
                foreach (var s in match.activeScenarios)
                    if (s is Ravenfield.SpecOps.AssassinateScenario && So01Director.Field(s, "targetActor") as Actor == a) return true;
            return false;
        }

        static object[] Carried(Actor a)
        {
            var g = new object[a.weapons.Length];                     // yours is longer: grenades and binoculars (ExtraSlots)
            for (int i = 0; i < g.Length; i++)
            {
                var w = a.weapons[i];
                if (w == null || w.weaponEntry == null) continue;
                var parts = w.GetComponentsInChildren<Weapon>(true);  // the weapon first, then e.g. its grenade launcher
                g[i] = new Gun { Entry = w.weaponEntry, Ammo = parts.Select(p => p.ammo).ToArray(), Spare = parts.Select(p => p.spareAmmo).ToArray() };
            }
            return g;
        }

        static void DropLine(Body b) { if (b.Line != null) b.Line.Remove(); b.Line = null; }
        static void Forget(Body b)
        {
            foreach (var j in jobs.Where(x => x.Body == b).ToList()) End(j, "the body is gone");
            DropLine(b); bodies.Remove(b);
            if (aimed == b) { aimed = null; held = 0f; }
        }

        // The game or a script uses this soldier again (a withdrawn guard, for example): somebody new, with a shot.
        static void Spawning(Actor a)
        {
            if (reviving || a == null) return;
            spent.Remove(a);
            var b = Of(a);
            if (b != null) Forget(b);
        }

        // ================================================================ back on the feet
        static bool Do(Body b, Actor by)
        {
            var a = b.A;
            if (a == null || !a.dead || by == null || by.dead || !HasShot(a)) { Forget(b); return false; }
            Pose pose = null;
            try { pose = Pose.Of(a); } catch (Exception e) { Plugin.Log.LogWarning("[Revive] pose: " + e.Message); }
            var face = a.ragdoll.PlanarForward();
            var at = Feet(a, by);
            foreach (var j in jobs.Where(x => x.Body == b).ToList()) End(j, "done");

            var gone = SquadRoles.Gone(a);                            // what somebody else carries now
            var set = new WeaponManager.LoadoutSet();
            for (int i = 0; i < 5; i++)
            {
                var g = b.Guns[i] as Gun;
                if (g == null || gone.Contains(g.Entry)) continue;
                if (i == 0) set.primary = g.Entry; else if (i == 1) set.secondary = g.Entry; else if (i == 2) set.gear1 = g.Entry; else if (i == 3) set.gear2 = g.Entry; else set.gear3 = g.Entry;
            }
            if (set.primary == null && gone.Count > 0) set.primary = SquadRoles.PlainGun(a);
            var followers = a.aiControlled ? null : SquadTakeover.Followers(match, a);
            reviving = true;
            try { a.SpawnAt(at, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : by.transform.forward), set); }
            finally { reviving = false; }
            if (a.dead) throw new InvalidOperationException("SpawnAt left " + a.name + " dead");

            spent.Add(a);
            DropLine(b); bodies.Remove(b);
            if (aimed == b) { aimed = null; held = 0f; }
            for (int i = 0; i < a.weapons.Length && i < b.Guns.Length; i++)
            {
                var g = b.Guns[i] as Gun; var w = a.weapons[i];
                if (g == null || w == null || w.weaponEntry != g.Entry) continue;
                var parts = w.GetComponentsInChildren<Weapon>(true);
                for (int k = 0; k < parts.Length && k < g.Ammo.Length; k++) { parts[k].ammo = g.Ammo[k]; parts[k].spareAmmo = g.Spare[k]; }
                w.OnAmmoChanged();
            }
            a.health = M.Health(a.maxHealth);
            a.hasHeroArmor = b.Hero; a.needsResupply = b.Resupply;

            if (a.aiControlled) Join((AiActorController)a.controller, b, by);
            else SquadTakeover.Reform(match, followers);
            if (b.Ours && SquadRoles.Active) { a.hasMedipack = false; a.hasAmmoBox = false; }     // SquadRoles raises these when it's time to throw
            SquadRoles.OnRevived(a);
            GetUp(a, pose);

            var me = LocalPlayer.actor;
            if (by == me) byYou++; else if (b.Ours) bySquad++; else byOthers++;
            if (b.Ours || by == me) Toast.Show(M.Back(a.name, by.name, a == me, by == me), 3f);
            else if (!told && a.team != me.team && !me.dead && Vector3.Distance(a.Position(), me.Position()) < 120f)
            {
                told = true;
                So05Drones.Say("p eyes", "They are getting their wounded back on their feet. Each of them carries one shot, so nobody gets up twice.");
            }
            Log(by.name + " revived " + a.name + " (team " + a.team + "), " + (Time.time - b.At).ToString("0") + " s after the fall, health " + a.health.ToString("0") + "/" + a.maxHealth.ToString("0"));
            return true;
        }

        static void Join(AiActorController ai, Body b, Actor by)
        {
            ai.ReleaseDefaultMovementOverride();                      // left over from what he was doing when he fell
            if (PilotRescue.Revived(ai)) return;                      // a squad of his own
            var with = by.controller as AiActorController;
            var squad = b.Ours ? LocalPlayer.squad : b.Squad != null && !b.Squad.disbanded && b.Squad.members.Count > 0 ? b.Squad : by.controller.GetSquad();
            if (squad != null && ai.squad != squad) ai.ChangeToSquad(squad);
            if (b.Ours) { ai.SetNotAlert(false); return; }
            // He has missed what happened while he was down: he knows and sees what the one next to him does.
            if (with != null)
            {
                ai.modifier.maxDetectionDistance = with.modifier.maxDetectionDistance;
                ai.modifier.canSprint = with.modifier.canSprint;
            }
            if (squad == null || squad.isAlert || with != null && with.IsAlert()) ai.SetAlert();
        }

        static Vector3 Feet(Actor a, Actor by)
        {
            RaycastHit h;
            return Physics.Raycast(a.CenterPosition() + Vector3.up * 0.7f, Vector3.down, out h, 3f, Ground, QueryTriggerInteraction.Ignore) ? h.point : by.Position();
        }

        // The pose of a body, to put it back after the game has stood the soldier up.
        internal class Pose
        {
            Vector3[] at; Quaternion[] turn;
            static List<Transform> Bones(Actor a) { return (List<Transform>)ragdollBones.GetValue(a.ragdoll); }
            public static Pose Of(Actor a)
            {
                if (a.ragdoll.state != ActiveRaggy.State.Ragdoll) return null;
                var l = Bones(a);
                return new Pose { at = l.Select(t => t.position).ToArray(), turn = l.Select(t => t.rotation).ToArray() };
            }
            public void Put(Actor a)
            {
                var l = Bones(a);
                for (int i = 0; i < l.Count && i < at.Length; i++) { l[i].position = at[i]; l[i].rotation = turn[i]; }   // parents come first
                foreach (var r in a.ragdoll.rigidbodies) { r.velocity = Vector3.zero; r.angularVelocity = Vector3.zero; }
                Physics.SyncTransforms();
            }
        }

        // The game's own knocked over and getting up, from where he was lying. Without it he just stands there.
        static void GetUp(Actor a, Pose pose)
        {
            if (pose == null) return;
            try
            {
                a.FallOver();
                pose.Put(a);
                a.fallAction.StartLifetime(M.LieSeconds);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Revive] getting up: " + e.Message);
                if (a.fallenOver) a.InstantGetUp();
            }
        }

        // ================================================================ the takeover leaves your old soldier's body
        // The game's takeover hides the soldier you take over and moves your Actor away from where you fell. So the soldier you
        // were is laid out there in the other Actor, and can be revived like anybody else.
        internal class Left { public Body Body; public Pose Pose; public bool SpentYou, SpentHim; public ActorSkin Skin; }

        internal static Left BeforeTakeover(Actor player, Actor taken)
        {
            if (!On) return null;
            Stop(taken, "you take him over");
            var b = Of(player);
            var l = new Left { SpentYou = spent.Contains(player), SpentHim = spent.Contains(taken), Skin = player.overrideActorSkin };
            if (b == null) return l;
            foreach (var j in jobs.Where(x => x.Body == b).ToList()) End(j, "takeover");
            l.Body = b; l.Pose = Pose.Of(player);
            bodies.Remove(b);
            return l;
        }

        internal static void AfterTakeover(Actor player, Actor taken, Left l)
        {
            if (l == null) return;
            SetSpent(player, taken, l.SpentYou, l.SpentHim);
            if (l.Body == null || l.Pose == null || !taken.dead) return;
            if (l.Skin != null) taken.SetModelSkin(l.Skin); else taken.ResetModelSkin();
            var r = taken.ragdoll;
            if (r.state != ActiveRaggy.State.Animate) r.InstantAnimate();
            RoleGear.TakeOff(taken);                                  // yours were your own things
            r.SetDrive(50f, 1f); r.SetControl(false);                 // limp, as the game does when someone dies
            r.Ragdoll(Vector3.zero);
            l.Pose.Put(taken);
            var b = l.Body;
            b.A = taken; b.GivenUp = false; b.Tries = 0;
            for (int i = 5; i < b.Guns.Length; i++) b.Guns[i] = null; // grenades and binoculars stay with you
            bodies.Add(b);
            if (HasShot(taken)) b.Line = ObjectiveUi.CreateObjective(M.Prompt(taken.name), Center(taken));
        }

        // His body is put out of sight (OwnHelis.cs). false = not one of your squad's: you may want to get him up.
        internal static bool Away(Actor a)
        {
            var b = Of(a); if (b == null || !On) return true; if (b.Ours) return false; Forget(b); return true;
        }

        static Vector3 Center(Actor a) { return a.ragdoll.IsRagdoll() ? a.ragdoll.Position() : a.CenterPosition(); }

        // ================================================================ you are down
        // From SquadTakeover, every frame while you are dead: true = no defeat and no takeover yet, a squadmate is coming.
        internal static bool HoldsDefeat(Actor player)
        {
            if (!On || SquadTakeover.Running) return false;
            try
            {
                var b = Of(player);
                if (b == null || b.GivenUp) return false;
                var j = jobs.FirstOrDefault(x => x.Body == b);
                float since = Time.time - b.At;
                if (j != null)
                {
                    if (since > 1f && SquadTakeover.CanTakeOver(match) && SteelInput.GetButtonDown(KB.Use)) { GiveUp(b, "you take over instead"); return false; }
                    if (since < M.YouSeconds || j.Phase == Phase.Shot && since < M.YouSeconds + M.AiSeconds) return true;
                    GiveUp(b, "took too long");
                    return false;
                }
                float d; var mate = Nearest(b, M.YouRange, true, out d);
                if (!M.WaitsForYou(HasShot(player), Wet(player), mate != null ? d : -1f, b.Tries, since)) { GiveUp(b, "nobody can come"); return false; }
                b.Tries++;
                SquadTactics.Forget(mate);                             // his post can wait
                SquadRoles.StopErrands(mate, "you are down");
                SquadSwitch.DropHold((AiActorController)mate.controller);
                Begin(b, (AiActorController)mate.controller, true, true);
                Log(mate.name + " comes to revive you, " + d.ToString("0") + " m");
                return true;
            }
            catch (Exception e) { Fail("you are down", e); return false; }
        }

        static void GiveUp(Body b, string why)
        {
            b.GivenUp = true;
            foreach (var j in jobs.Where(x => x.Body == b).ToList()) End(j, why);
            Plugin.Log.LogInfo("[Revive] not waiting for a revive: " + why);
        }

        // ================================================================ you revive someone
        // The body you would revive now, for the prompt and for the hold.
        static Body Aim()
        {
            var me = LocalPlayer.actor; var c = LocalPlayer.controller;
            if (bodies.Count == 0 || me == null || me.dead || c == null || me.IsSeated() || !c.inputEnabled || !Wheels.CanOpen() || Plugin.WheelOpen || Kit.AnyOpen || MenuNav.MenuMode || SquadSwitch.Awkward(me)) return null;
            if (hoverSeat.GetValue(c) as Seat != null || KeyboardGlyphGenerator.instance != null && !KeyboardGlyphGenerator.IsHidden()) return null;      // getting in, or the game's own prompt
            var cam = c.fpCamera.transform;
            Body best = null; float bd = float.MaxValue;
            foreach (var b in bodies)
            {
                if (b.A == null || b.A.team != me.team || !HasShot(b.A)) continue;
                var p = Center(b.A); var feet = me.Position();
                float d = Flat(p, feet);
                if (d > M.Reach || Mathf.Abs(p.y - feet.y) > M.ReachHeight || d > 0.8f && Vector3.Angle(cam.forward, p - cam.position) > 60f) continue;
                if (d < bd && !Physics.Linecast(cam.position, p + Vector3.up * 0.3f, Level)) { bd = d; best = b; }
            }
            return best;
        }

        // The control prompt's words, null = nobody to revive here.
        internal static string Prompt { get { return On && aimed != null && aimed.A != null ? M.Prompt(aimed.A.name) : null; } }

        internal static bool Holding { get { return On && held > 0f && aimed != null; } }
        // A squadmate is down, can be revived, and nobody is on the way yet.
        internal static bool SomeoneWaits { get { return On && bodies.Any(b => b.Ours && b.A != null && b.A.aiControlled && HasShot(b.A) && jobs.All(j => j.Body != b)); } }

        static void Hold()
        {
            bool down = SteelInput.GetButton(KB.Use);
            var b = Aim();
            if (!down) letGo = true;
            if (b != aimed) { if (aimed != null && held > 0f) letGo = false; aimed = b; held = 0f; }
            if (b == null || !down || !letGo) { held = 0f; if (b == null && down) letGo = false; return; }
            held += Time.deltaTime;
            if (held < M.HoldSeconds) return;
            held = 0f; letGo = false;
            if (Do(b, LocalPlayer.actor)) { Plugin.Rumble(0.25f, 0.1f, 60); ControlHints.Used(Hint.Revive); }
        }

        internal static void DrawGui()
        {
            if (!On || held <= 0f || aimed == null || aimed.A == null) return;
            ImguiKit.HoldHint(GamePrompt.Spec(GamePromptKind.Single, "Use", null, Hud.KeyFor(KB.Use)), "Reviving " + aimed.A.name, held / M.HoldSeconds);
        }

        // ================================================================ squad wheel
        internal static void AddItems(List<WheelItem> items)
        {
            if (!On || ImInsertion.Riding) return;
            foreach (var x in bodies.Where(x => x.Ours && x.A != null && x.A.aiControlled && HasShot(x.A)).ToList())
            {
                var b = x;
                var on = jobs.FirstOrDefault(j => j.Body == b);
                float d; var mate = on == null ? Nearest(b, M.AskedRange, false, out d) : null;
                items.Add(new WheelItem("Revive", () =>
                {
                    float dd; var who = Nearest(b, M.AskedRange, false, out dd);
                    if (who == null || !bodies.Contains(b) || !HasShot(b.A) || jobs.Any(j => j.Body == b)) return;
                    Begin(b, (AiActorController)who.controller, true, true);
                    Toast.Show(who.name + " goes to " + b.A.name, 2.5f);
                }, "Sends the nearest squadmate to " + b.A.name + ", or do it yourself")
                { Name = "Revive " + b.A.name, Sub = on != null ? on.Ai.actor.name + " is on the way" : mate != null ? "sends " + mate.name : "nobody is free", Enabled = mate != null, Icon = TacticalArt.Art(SquadRolesModel.Icon(SquadJob.Support)) });
            }
        }

        // ================================================================ every frame (Plugin.Update)
        public static void Tick()
        {
            if (match == null) return;
            if (!ReferenceEquals(match, Mode) || !GameManager.instance.ingame) { Reset(null); return; }
            if (!On || GameManager.IsPaused()) { held = 0f; return; }
            try
            {
                Hold();
                foreach (var j in jobs.ToList()) if (jobs.Contains(j)) Step(j);
                if (Time.time < nextScan) return;
                nextScan = Time.time + 0.5f;
                bodies.RemoveAll(b => b.A == null);
                if (ImInsertion.Riding) return;
                foreach (var b in bodies.ToList())
                {
                    if (b.A == LocalPlayer.actor || !HasShot(b.A) || b.Officer || jobs.Any(j => j.Body == b) || Wet(b.A)) continue;
                    if (b.Ours) Squad(b); else Others(b);
                }
            }
            catch (Exception e) { Fail("tick", e); }
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
        static bool Wet(Actor a) { return WaterLevel.IsInWater(Center(a)); }
        static bool Rested(Actor a) { float t; return !rest.TryGetValue(a, out t) || Time.time >= t; }
        static bool Able(Actor a, AiActorController ai)
        {
            return ai != null && !a.dead && !a.IsSeated() && !SquadSwitch.Awkward(a) && !ai.IsEnteringVehicle() && !ai.IsFollowingScriptedPath() && jobs.All(j => j.Ai != ai);
        }

        // ---------- your squad ----------
        // forYou: even someone on a post or on an errand comes.
        static Actor Nearest(Body b, float range, bool forYou, out float best)
        {
            Actor who = null; best = range;
            foreach (var a in match.attackerActors)
            {
                if (a == null || !a.aiControlled || a == b.A) continue;
                var ai = a.controller as AiActorController;
                if (!Able(a, ai) || ai.isDefaultMovementOverridden && !(forYou && (SquadTactics.PostOf(a) != null || SquadRoles.Busy(ai) && !SquadRoles.StandsStill(ai) || SquadSwitch.Holds(ai)))) continue;
                float d = Vector3.Distance(a.Position(), Center(b.A));
                if (d <= best) { best = d; who = a; }
            }
            return who;
        }

        static void Squad(Body b)
        {
            var me = LocalPlayer.actor;
            if (me == null || me.dead || Time.time - b.At < M.SquadDelay || Time.time < b.ReadyAt || Leaving(-1) || jobs.Count(j => j.Ours) >= M.SquadJobs) return;
            float d; var a = Nearest(b, M.FollowRange, false, out d);
            if (a == null || !Rested(a)) return;
            var ai = (AiActorController)a.controller;
            if (!M.SquadGoes(d, SquadOrders.GameState() == 0, ai.HasSpottedTarget() || ai.IsTakingFire())) return;
            Begin(b, ai, true, false);
        }

        // The squad is getting in, or you are flying off: not the moment. serial = the order when he set out, -1 = now.
        static bool Leaving(int serial)
        {
            if (SquadOrders.Kind == OrderKind.Board && (serial >= 0 ? SquadOrders.Serial != serial : Time.time - SquadOrders.At < 30f)) return true;
            var me = LocalPlayer.actor;
            return me != null && !me.dead && me.IsSeated() && (me.seat.vehicle is Helicopter || me.seat.vehicle is Airplane);
        }

        // ---------- everybody else ----------
        static void Others(Body b)
        {
            if (!b.Rolled) { b.Rolled = true; b.Will = UnityEngine.Random.value < M.Chance; b.ReadyAt = b.At + UnityEngine.Random.Range(M.MinDelay, M.MaxDelay); }
            if (!b.Will || Time.time < b.ReadyAt || Time.time - b.At > M.MaxAge || jobs.Count(j => !j.Ours && j.Body.A.team == b.A.team) >= M.OtherJobs) return;
            var at = Center(b.A);
            AiActorController who = null; float best = float.MaxValue;
            foreach (var a in ActorManager.AliveActorsOnTeam(b.A.team))
            {
                if (a == null || !a.aiControlled || !a.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(a.Position(), at);
                if (d >= best || d > M.OtherRange) continue;
                var ai = a.controller as AiActorController;
                if (!Able(a, ai) || ai.isDefaultMovementOverridden && !AiTactics.Holds(ai) || ai.squad == null || ai.squad == LocalPlayer.squad || Array.IndexOf(match.attackerActors, a) >= 0 || !Rested(a) || HasPost(a)) continue;
                var enemy = ai.HasSpottedTarget() ? ai.target : null;
                if (!M.OtherGoes(d, a.Position().y - at.y, a.team == match.attackingTeam || ai.IsAlert(), ai.IsTakingFire(), enemy != null ? Vector3.Distance(enemy.Position(), a.Position()) : -1f)) continue;
                best = d; who = ai;
            }
            if (who != null) Begin(b, who, false, false);
        }

        // Marksmen, observers and drone operators stay where they are.
        static bool HasPost(Actor a)
        {
            return So01Director.garrisons.Any(g => g.Marksman == a || g.Observer == a || g.Gunner == a) || So05Drones.OperatorActors().Contains(a);
        }

        // ================================================================ on the way
        static void Begin(Body b, AiActorController ai, bool ours, bool asked)
        {
            AiTactics.Lend(ai);                                       // he was holding a position: ours now
            ai.LeaveCover();
            ai.OverrideDefaultMovement();
            ai.CancelPath(true);
            jobs.Add(new Job { Ai = ai, Body = b, Ours = ours, Asked = asked, Since = Time.time, PhaseAt = Time.time, Serial = SquadOrders.Serial });
            Log(ai.actor.name + " (team " + ai.actor.team + ") goes to " + b.A.name + ", " + Vector3.Distance(ai.actor.Position(), Center(b.A)).ToString("0") + " m");
        }

        static void End(Job j, string why)
        {
            if (!jobs.Remove(j)) return;
            StopDrag(j);
            j.Body.ReadyAt = Mathf.Max(j.Body.ReadyAt, Time.time + (j.Ours ? M.RestSeconds : M.RetryAfter));
            var ai = j.Ai;
            if (ai == null || ai.actor == null) return;
            rest[ai.actor] = Time.time + M.RestSeconds;
            if (why != "done") Plugin.Log.LogInfo("[Revive] " + ai.actor.name + " stops: " + why);
            if (ai.actor.dead) { ai.ReleaseDefaultMovementOverride(); return; }
            if (j.Ours) SquadRoles.Release(ai, null);                 // back to following you, or to the squad's order
            else { ai.ReleaseDefaultMovementOverride(); ai.CancelPath(); }
        }

        static void Next(Job j, Phase p) { j.Phase = p; j.PhaseAt = Time.time; j.NextGoto = 0f; }

        static void Step(Job j)
        {
            var ai = j.Ai; var a = ai != null ? ai.actor : null; var b = j.Body;
            if (a == null || a.dead) { End(j, "down"); return; }
            if (b.A == null || !b.A.dead) { End(j, "not needed anymore"); return; }
            if (a.IsSeated() || SquadSwitch.Awkward(a)) { End(j, "can't go on"); return; }
            if (j.Ours && b.A != LocalPlayer.actor && Leaving(j.Serial)) { End(j, "the squad is leaving"); return; }
            if (!ai.isDefaultMovementOverridden) ai.OverrideDefaultMovement();
            var at = Center(b.A); var me = a.Position();
            float d = Flat(me, at), inPhase = Time.time - j.PhaseAt;
            bool near = d <= M.AiReach && Mathf.Abs(me.y - at.y) < 2f;
            switch (j.Phase)
            {
                case Phase.Go:
                    if (near) { Arrive(j, at); return; }
                    if (inPhase > (j.Asked ? M.GoSeconds * 2f : M.GoSeconds)) { End(j, "can't get there"); return; }
                    if (!j.Ours && M.TurnsBack(ai.IsTakingFire(), d)) { End(j, "under fire"); return; }
                    Walk(j, at);
                    return;
                case Phase.Drag:
                    if (d > 3f) { StopDrag(j); Next(j, Phase.Go); return; }       // lost his grip
                    if (Flat(me, j.Safe) < 1.2f || inPhase > M.DragSeconds) { StopDrag(j); Shot(j); return; }
                    Walk(j, j.Safe);
                    return;
                default:
                    if (d > M.AiReach + 1f) { Next(j, Phase.Go); return; }
                    ai.LookAt(at);
                    if (inPhase >= M.AiSeconds) Do(b, a);
                    return;
            }
        }

        static void Walk(Job j, Vector3 to)
        {
            if (Time.time < j.NextGoto) return;
            j.NextGoto = Time.time + 1.5f;
            j.Ai.Goto(to, true);
        }

        static void Shot(Job j) { j.Ai.CancelPath(true); Next(j, Phase.Shot); }

        // ---------- dragging ----------
        static void Arrive(Job j, Vector3 at)
        {
            Vector3 threat, safe;
            if (!j.Ours && !j.Dragged && Exposed(j, at, out threat) && Shelter(j.Ai.actor, at, threat, out safe))
            {
                j.Dragged = true; j.Safe = safe;
                j.Speed = j.Ai.actor.speedMultiplier;
                j.Ai.actor.speedMultiplier = j.Speed * M.DragSpeed;
                j.Grip = Grip(j.Body.A);
                j.Ai.CancelPath(true);
                Next(j, Phase.Drag);
                drags++;
                Log(j.Ai.actor.name + " drags " + j.Body.A.name + " to safety, " + Flat(at, safe).ToString("0") + " m");
                return;
            }
            Shot(j);
        }

        static void StopDrag(Job j)
        {
            if (j.Grip == null) return;
            j.Grip = null;
            if (j.Ai != null && j.Ai.actor != null) j.Ai.actor.speedMultiplier = j.Speed;
        }

        // By the shoulders: the part of the body next to the head.
        static Rigidbody Grip(Actor a)
        {
            var head = a.headRigidbody;
            return a.ragdoll.rigidbodies.Where(r => r != null && r != head).OrderBy(r => (r.worldCenterOfMass - head.worldCenterOfMass).sqrMagnitude).FirstOrDefault() ?? a.hipRigidbody;
        }

        // Under fire, or an enemy who could shoot at this spot. threat = where from.
        static bool Exposed(Job j, Vector3 at, out Vector3 threat)
        {
            var ai = j.Ai; float best = 150f; bool seen = false;
            threat = j.Body.Threat;
            foreach (var x in ActorManager.AliveActorsOnTeam(1 - ai.actor.team))
            {
                if (x == null) continue;
                var eye = x.CenterPosition(); float d = Vector3.Distance(eye, at);
                if (d < best && !Physics.Linecast(eye + Vector3.up * 0.4f, at + Vector3.up * 0.6f, Level)) { best = d; threat = eye; seen = true; }
            }
            return seen || j.Body.HasThreat && (ai.IsTakingFire() || ai.squad != null && ai.squad.IsTakingFire());
        }

        static bool Shelter(Actor a, Vector3 at, Vector3 threat, out Vector3 safe)
        {
            safe = at;
            var dir = threat - at; dir.y = 0f;
            if (dir.sqrMagnitude < 1f) return false;
            dir.Normalize();
            var c = CoverManager.instance != null ? CoverManager.instance.GetCoverPositionAgainstDirection(at, dir) : null;
            if (c != null && Mathf.Abs(c.transform.position.y - at.y) < 3f && M.SafeSpot(Flat(c.transform.position, at), true)) { safe = c.transform.position; return true; }
            for (int i = 0; i < 6; i++)
            {
                int side = (i % 3) - 1;                               // away from the enemy, then a bit to either side
                Vector3 p, q = at + Quaternion.Euler(0f, side * 50f, 0f) * -dir * (i < 3 ? 7f : 13f);
                float off = So01Director.SnapWalkable(q, out p);
                if (off < 0f || off > 3f || Mathf.Abs(p.y - at.y) > 3f) continue;
                if (M.SafeSpot(Flat(p, at), Physics.Linecast(threat + Vector3.up * 0.4f, p + Vector3.up * 0.8f, Level))) { safe = p; return true; }
            }
            return false;
        }

        // Every physics step (Plugin.FixedUpdate): the body follows the hands of whoever drags it.
        internal static void Pull()
        {
            if (jobs.Count == 0 || !On) return;
            foreach (var j in jobs)
            {
                if (j.Phase != Phase.Drag || j.Grip == null || j.Ai == null || j.Ai.actor == null || j.Ai.actor.dead) continue;
                var hands = j.Ai.actor.Position() + Vector3.up * 0.5f;
                var back = j.Grip.position - hands; back.y = 0f;
                var to = hands + (back.sqrMagnitude > 0.01f ? back.normalized : -j.Ai.actor.transform.forward) * 0.6f - j.Grip.position;
                j.Grip.WakeUp();
                j.Grip.velocity = Vector3.ClampMagnitude(to * 8f, 5f);
            }
        }

        // ================================================================ hooks
        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(SpecOpsMode), "SpawnAttackers")]
            [HarmonyPrefix]
            static void Begins(SpecOpsMode __instance) { Reset(__instance); }

            [HarmonyPatch(typeof(Actor), "Die")]
            [HarmonyPrefix]
            static void Falls(Actor __instance, DamageInfo info, bool isSilentKill)
            {
                try { Dying(__instance, info, isSilentKill); } catch (Exception e) { Fail("death", e); }
            }

            [HarmonyPatch(typeof(Actor), nameof(Actor.SpawnAt))]
            [HarmonyPrefix]
            static void Spawns(Actor __instance)
            {
                if (match != null) try { Spawning(__instance); } catch (Exception e) { Fail("spawn", e); }
            }

            // Use is held for the revive: not for a ladder that happens to be near.
            [HarmonyPatch(typeof(FpsActorController), "UseButtonHeld")]
            [HarmonyPrefix]
            static bool Use() { return !(On && aimed != null); }

            // No halting to shoot and no dashing for cover on the way: the errand decides where he goes.
            [HarmonyPatch(typeof(AiActorController), "AllowCombatOverrideMovement")]
            [HarmonyPostfix]
            static void Combat(AiActorController __instance, ref bool __result) { if (__result && jobs.Count > 0 && Busy(__instance)) __result = false; }

            // Down on one knee while helping, and bent over while dragging.
            [HarmonyPatch(typeof(AiActorController), "GetWantsToCrouch")]
            [HarmonyPostfix]
            static void Low(AiActorController __instance, ref bool __result)
            {
                if (__result || jobs.Count == 0) return;
                foreach (var j in jobs) if (j.Ai == __instance) { __result = j.Phase != Phase.Go; return; }
            }
        }
    }
}
