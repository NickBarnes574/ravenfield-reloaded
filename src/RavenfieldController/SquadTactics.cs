// Spec Ops orders for single soldiers (Nick 26 Dec): put one squadmate somewhere and he stays, overwatch, surround a place,
// silenced weapons only. Single player, Native and Enhanced. Rules and words in SquadTacticsModel.cs.
//   - Points only, no aim: the soldier orders wheel here and the PDA view (Pda.cs) call the same functions.
//   - A posted soldier is moved with the game's own movement override (as SquadRoles and SquadSwitch do), so following,
//     strafing and running for cover are off for him. He keeps shooting by the game's own rules (only at alerted enemies).
//   - Whole-squad orders stay the game's. Follow me and Get in call everybody back; Go here moves the others.
//   - A drone in the air, an errand or a soldier switch comes first; the post waits until that is over.
//   - Silenced only works on what a weapon is worth to the AI: a loud one counts as useless, so it picks a silenced one,
//     and doesn't pick a fight at all without one.
// A runtime exception releases everybody and stops this for the match (logged).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.SquadTacticsModel;
using EntryType = WeaponManager.WeaponEntry.LoadoutType;

namespace RavenfieldController
{
    internal static class SquadTactics
    {
        const int Level = 4194305;        // level geometry + terrain (as SquadRoles)

        // A soldier with a place of his own. Public part for whoever draws it; the rest is the way there.
        internal class Post
        {
            public Actor Actor; public PostKind Kind; public Vector3 At, Facing; public bool InPlace;
            public Vector3 Watch;                                  // overwatch: what he covers
            internal AiActorController Ai; internal CoverPoint Cover; internal readonly Queue<Vector3> Via = new Queue<Vector3>();
            internal float NextGoto, Best, BestAt, NextLook, NextReport;
        }

        static SpecOpsMode match;
        static bool broken, silenced;
        static readonly List<Post> posts = new List<Post>();
        static float next, nextRefit, nextCall, nextFireHint; static int serial; static bool ringTold;

        static ConfigEntry<KeyCode> key;
        public static KeyCode Key { get { return key != null ? key.Value : KeyCode.None; } }

        static readonly MethodInfo sprint = AccessTools.Method(typeof(AiActorController), "StartSprint");
        static readonly MethodInfo primary = AccessTools.Method(typeof(AiActorController), "SwitchToPrimaryWeapon");
        static readonly MethodInfo effective = AccessTools.Method(typeof(AiActorController), "SwitchToEffectiveWeapon");

        public static void Bind(ConfigFile c)
        {
            key = c.Bind("Keyboard", "SoldierOrdersKey", KeyCode.J, "Keyboard, Spec Ops: hold to open the soldier orders wheel (place one squadmate, overwatch, surround, silenced only), point with the mouse, release to choose.");
        }

        static void Log(string s)
        {
            Plugin.Log.LogInfo("[Orders] " + s);
            So01Director.Write("[" + So01Director.Now() + "] orders: " + s);
        }

        // ================================================================ what the wheel and the PDA use
        // Single player Spec Ops, you are alive and somebody is with you.
        public static bool Available
        {
            get
            {
                var so = GameModeBase.activeGameMode as SpecOpsMode; var me = LocalPlayer.actor;
                if (so == null || me == null || me.dead || LocalPlayer.controller == null || GameManager.gameOver || GameManager.IsSpectating() || ImInsertion.Riding) return false;
                if (broken && ReferenceEquals(so, match) || CoopBridge.Present && CoopBridge.Active) return false;
                return Mates().Any();
            }
        }

        public static IEnumerable<Post> Posts { get { return Live ? posts : Enumerable.Empty<Post>(); } }
        static bool Live { get { return !broken && match != null && ReferenceEquals(match, GameModeBase.activeGameMode); } }

        public static List<Actor> Mates()
        {
            var l = new List<Actor>();
            var sq = LocalPlayer.squad;
            if (sq != null) foreach (var c in sq.aiMembers) if (c != null && c.actor != null && !c.actor.dead) l.Add(c.actor);
            return l;
        }

        public static Post PostOf(Actor a)
        {
            if (Live) foreach (var p in posts) if (p.Actor == a) return p;
            return null;
        }

        // Why he can't be sent anywhere right now, null = he can.
        public static string Why(Actor a)
        {
            var ai = a != null ? a.controller as AiActorController : null;
            if (ai == null || a.dead) return "down";
            if (SquadRoles.StandsStill(ai)) return "busy with the drone";
            if (a.fallenOver) return "knocked over";
            if (a.parachuteDeployed) return "still in the air";
            if (a.IsSeated())
            {
                var v = a.seat.vehicle;
                if (v != null && v.rigidbody != null && v.rigidbody.velocity.magnitude > 2f) return "in a moving vehicle";
                if ((v is Helicopter || v is Airplane) && !Physics.Raycast(v.transform.position, Vector3.down, 6f, Level)) return "in the air";
            }
            return null;
        }

        // Go there and hold, looking along facing. False = he can't, or nobody can stand there.
        public static bool Place(Actor a, Vector3 at, Vector3 facing)
        {
            Vector3 spot;
            if (!Ready() || Why(a) != null || !Standable(at, 6f, out spot)) return false;
            var p = Send(a, PostKind.Hold, spot, facing, M.HoldCover, null);
            Log(a.name + " holds at " + spot.ToString("F0") + ", " + Flat(a.Position(), spot).ToString("0") + " m away" + (p.Cover != null ? ", in cover" : ""));
            return true;
        }

        // Cover watch from at. a = null: the best shot goes. at = zero: he finds a good spot by himself.
        public static bool Overwatch(Actor a, Vector3 at, Vector3 watch)
        {
            if (!Ready()) return false;
            if (a == null) a = BestShooter(watch);
            if (a == null || Why(a) != null) return false;
            Vector3 spot;
            if (at == Vector3.zero) { if (!FindSpot(a, watch, out spot)) return false; }
            else if (!Standable(at, 6f, out spot)) return false;
            var p = Send(a, PostKind.Overwatch, spot, watch - spot, M.HoldCover, null);
            p.Watch = watch;
            Log(a.name + " on overwatch at " + spot.ToString("F0") + " (" + Reach(a).ToString("0") + " m reach), covers " + watch.ToString("F0") + ", " + Flat(spot, watch).ToString("0") + " m, " + (spot.y - watch.y).ToString("0") + " m above it");
            return true;
        }

        // Everybody who can goes to a ring around center and faces it; you keep your own side. radius <= 0 = the usual size.
        public static bool Surround(Vector3 center, float radius)
        {
            if (!Ready()) return false;
            radius = M.Radius(radius);
            var who = Mates().Where(a => Why(a) == null).ToList();
            if (who.Count < 2) return false;
            var ring = M.Ring(who.Select(a => Bearing(center, a.Position())).ToList(), Bearing(center, LocalPlayer.actor.Position()));
            int sent = 0;
            foreach (var s in ring)
            {
                var a = who[s.Mate];
                Vector3 spot = Vector3.zero; bool ok = false;
                foreach (float k in new[] { 1f, 1.25f, 0.8f, 1.5f })
                    if (ok = Standable(On(center, s.Bearing, radius * k), 8f, out spot) && Flat(spot, center) > radius * 0.5f) break;
                if (!ok) { Log(a.name + " has nowhere to stand at " + s.Bearing.ToString("0") + " deg"); continue; }
                var via = new List<Vector3>();
                foreach (float b in s.Via)
                {
                    Vector3 v;
                    if (Standable(On(center, b, radius * M.WideArc), 8f, out v) && Flat(v, center) > radius) via.Add(v);
                }
                Send(a, PostKind.Surround, spot, center - spot, M.RingCover, via);
                sent++;
            }
            ringTold = false;
            Log("surround " + center.ToString("F0") + ", radius " + radius.ToString("0") + " m, " + sent + " of " + who.Count + " sent");
            return sent > 0;
        }

        // Back to the squad: following you, or to the squad's own order. null = everybody.
        public static void Recall(Actor a)
        {
            foreach (var p in posts.ToList()) if (a == null || p.Actor == a) Release(p, "recalled");
        }

        // Silenced weapons only, for your squad. Fits suppressors where the weapon takes one.
        public static bool SilencedOnly
        {
            get { return silenced && Live; }
            set
            {
                if (value == SilencedOnly || value && !Ready()) return;
                silenced = value;
                foreach (var a in Mates())
                {
                    if (value && !HasQuiet(a)) TryFit(a);
                    var ai = (AiActorController)a.controller;
                    if (!a.IsSeated() && a.HasUnholsteredWeapon() && !ai.HasSpottedTarget()) primary.Invoke(ai, null);
                }
                Log(value ? "silenced weapons only: " + QuietCount() + " of " + Mates().Count + " have one" : "weapons free");
            }
        }
        public static int QuietCount() { return Mates().Count(HasQuiet); }

        // ================================================================ who and where
        static bool Ready()
        {
            if (!Available) return false;
            var so = GameModeBase.activeGameMode as SpecOpsMode;
            if (!ReferenceEquals(so, match)) { Clear(); match = so; serial = SquadOrders.Serial; }
            return true;
        }

        static void Clear() { posts.Clear(); match = null; broken = silenced = false; nextCall = nextFireHint = 0f; }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
        static float Bearing(Vector3 from, Vector3 to) { return Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg; }
        static Vector3 On(Vector3 c, float bearing, float r)
        {
            float a = bearing * Mathf.Deg2Rad;
            var p = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
            // The ground there may be a hill or a hollow away from the centre's height.
            RaycastHit h;
            return Physics.Raycast(new Vector3(p.x, c.y + 60f, p.z), Vector3.down, out h, 160f, Level, QueryTriggerInteraction.Ignore) ? h.point : p;
        }

        // The walkable point nearest to p, no further off than gap.
        static bool Standable(Vector3 p, float gap, out Vector3 spot)
        {
            float d = So01Director.SnapWalkable(p, out spot);
            if (d < 0f) spot = p;                                 // unknown: the path search has the last word
            return d <= gap && !WaterLevel.IsInWater(spot + Vector3.up * 0.8f);
        }

        // How far his guns reach; with silenced only, those that may fire.
        static float Reach(Actor a)
        {
            float r = 0f;
            for (int i = 0; i < 5 && i < a.weapons.Length; i++)
            {
                var w = a.weapons[i];
                if (w != null && Gun(w) && (!SilencedOnly || Quiet(w))) r = Mathf.Max(r, w.configuration.effectiveRange);
            }
            return r;
        }

        public static Actor BestShooter(Vector3 watch)
        {
            return Mates().Where(a => Why(a) == null && Reach(a) > 0f)
                .OrderByDescending(a => M.Shooter(Reach(a), Mathf.Min(Flat(a.Position(), watch), 200f), PostOf(a) != null, SquadRoles.JobName(a) != null)).FirstOrDefault();
        }

        // A place with a view of the target: high, near where he is, in cover if there is some.
        static bool FindSpot(Actor a, Vector3 watch, out Vector3 spot)
        {
            spot = Vector3.zero;
            float best = float.NegativeInfinity, range = Reach(a);
            var from = a.Position();
            var eye = watch + Vector3.up * 1.2f;
            foreach (float r in new[] { 0f, 10f, 20f, 35f, 50f, 70f })
                for (int i = 0; i < (r == 0f ? 1 : 12); i++)
                {
                    var p = r == 0f ? from : On(from, i * 30f + r, r);
                    float quick = M.Spot(p.y - watch.y, r, Flat(p, watch), range, true);
                    if (quick <= best) continue;                  // can't win, skip the costly part
                    Vector3 q;
                    if (!Standable(p, 3f, out q) || Physics.Linecast(q + Vector3.up * 1.3f, eye, Level)) continue;
                    float score = M.Spot(q.y - watch.y, r, Flat(q, watch), range, CoverNear(q, watch - q, M.HoldCover) != null);
                    if (score > best) { best = score; spot = q; }
                }
            return !float.IsNegativeInfinity(best);
        }

        static CoverPoint CoverNear(Vector3 p, Vector3 facing, float within)
        {
            var c = CoverManager.instance != null && facing.sqrMagnitude > 0.01f ? CoverManager.instance.GetCoverPositionAgainstDirection(p, facing) : null;
            return c != null && Vector3.Distance(c.position, p) <= within ? c : null;
        }

        // ================================================================ sending him
        static Post Send(Actor a, PostKind kind, Vector3 at, Vector3 facing, float cover, List<Vector3> via)
        {
            var ai = (AiActorController)a.controller;
            posts.RemoveAll(x => x.Actor == a);
            SquadRoles.StopErrands(a, "new order");
            SquadSwitch.DropHold(ai);
            if (a.IsSeated() || ai.IsEnteringVehicle()) ai.LeaveVehicle(true);
            ai.LeaveCover();
            ai.OverrideDefaultMovement();
            ai.CancelPath(true);
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = a.transform.forward;
            var p = new Post { Actor = a, Ai = ai, Kind = kind, At = at, Facing = facing.normalized, Best = float.MaxValue, BestAt = Time.time };
            p.Cover = CoverNear(at, p.Facing, cover);
            if (p.Cover != null) p.At = p.Cover.position;
            if (via != null) foreach (var v in via) p.Via.Enqueue(v);
            posts.Add(p);
            a.EmoteHail();
            next = 0f;
            return p;
        }

        static void Release(Post p, string why)
        {
            posts.Remove(p);
            var a = p.Actor;
            if (a == null || a.dead || p.Ai == null) return;
            p.Ai.LeaveCover();
            if (!SquadRoles.Busy(p.Ai)) SquadRoles.Release(p.Ai, null);      // following you again, or to the squad's order
            Plugin.Log.LogInfo("[Orders] " + a.name + " leaves his post: " + why);
        }

        // SquadSwitch takes him over: his place is yours now.
        internal static void Forget(Actor a)
        {
            var p = PostOf(a);
            if (p == null) return;
            posts.Remove(p);
            if (!SquadRoles.Busy(p.Ai)) p.Ai.ReleaseDefaultMovementOverride();
        }

        // ================================================================ every frame (Plugin.Update)
        public static void Tick()
        {
            if (match == null || broken) return;
            if (!ReferenceEquals(match, GameModeBase.activeGameMode) || !GameManager.instance.ingame) { Clear(); return; }
            if (Time.time < next || GameManager.gameOver) return;
            next = Time.time + 0.25f;
            try
            {
                SquadOrder();
                foreach (var p in posts.ToList()) Step(p);
                RingReady();
                if (silenced) KeepQuiet();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Orders] off for this match: " + e);
                foreach (var p in posts) { try { p.Ai.ReleaseDefaultMovementOverride(); } catch { } }
                posts.Clear(); silenced = false; broken = true;
            }
        }

        static void SquadOrder()
        {
            var me = LocalPlayer.actor;
            if (posts.Count > 0 && me != null && !me.dead && me.IsSeated() && (me.seat.vehicle is Helicopter || me.seat.vehicle is Airplane))
            { Recall(null); Toast.Show("Squad: everybody back to you", 2.5f); }
            if (serial == SquadOrders.Serial) return;
            serial = SquadOrders.Serial;
            if (!M.CallsBack(SquadOrders.Kind, posts.Count, Mates().Count)) return;
            foreach (var p in posts.ToList())
            {
                Release(p, "squad order " + SquadOrders.Kind);
                var v = SquadOrders.Vehicle;
                if (SquadOrders.Kind == OrderKind.Board && v != null && !v.dead && !p.Ai.IsEnteringVehicle() && !p.Actor.dead) p.Ai.GotoAndEnterVehicle(v);
            }
        }

        static void Step(Post p)
        {
            var a = p.Actor; var ai = p.Ai;
            if (a == null || a.dead || ai == null || !a.aiControlled) { posts.Remove(p); return; }
            if (ai.squad == null || ai.squad != LocalPlayer.squad)
            {
                if (LocalPlayer.actor != null && !LocalPlayer.actor.dead) { posts.Remove(p); ai.ReleaseDefaultMovementOverride(); }
                return;                                           // between two soldiers (takeover): the squad comes back in a moment
            }
            if (SquadRoles.Busy(ai) || a.IsSeated() || a.fallenOver || a.IsOnLadder()) { p.InPlace = false; p.BestAt = Time.time; return; }
            if (!ai.isDefaultMovementOverridden) ai.OverrideDefaultMovement();     // an errand or a drone flight ended

            while (p.Via.Count > 0 && Flat(a.Position(), p.Via.Peek()) < M.LegArrive) { p.Via.Dequeue(); p.Best = float.MaxValue; p.NextGoto = 0f; }
            bool last = p.Via.Count == 0;
            var goal = last ? p.At : p.Via.Peek();
            float d = Flat(a.Position(), goal);

            if (p.InPlace)
            {
                if (d < M.Displaced) { InPlace(p); return; }
                p.InPlace = false; p.Best = float.MaxValue;
            }
            if (d < p.Best - 0.5f) { p.Best = d; p.BestAt = Time.time; }
            if (last && p.Cover != null && !ai.HasCover())
            {
                if (d < 20f) { if (!ai.EnterCover(p.Cover)) p.Cover = null; }      // claims it; somebody else was there first = stay in the open
            }
            if (last && d <= M.Arrive)
            {
                if (p.Cover == null) ai.CancelPath(true); else if (ai.HasPath()) return;   // in cover the game finishes the path itself
                if (p.Cover != null && !ai.InCover()) { ai.GotoDirect(p.At, true); return; }
                Arrived(p, null);
                return;
            }
            if (Time.time - p.BestAt > M.StuckSeconds && !ai.HasSpottedTarget() && !ai.IsTakingFire())
            {
                if (!last) { p.Via.Clear(); p.Best = float.MaxValue; p.BestAt = Time.time; return; }
                ai.LeaveCover(); p.Cover = null; ai.CancelPath(true);
                p.At = a.Position();
                if (d > M.StuckAccept) Toast.Show(a.name + " can't get closer, he holds where he is", 3f);
                Arrived(p, d.ToString("0") + " m short");
                return;
            }
            if (Time.time < p.NextGoto) return;
            p.NextGoto = Time.time + M.GotoEvery;
            if (p.Cover != null && last && ai.HasCover()) ai.GotoExactDestination(goal, true); else ai.Goto(goal, true);
            if (d > 25f && LocalPlayer.controller != null && !LocalPlayer.controller.Crouch() && !ai.HasSpottedTarget()) sprint.Invoke(ai, null);
        }

        static void Arrived(Post p, string note)
        {
            p.InPlace = true; p.NextLook = 0f;
            Plugin.Log.LogInfo("[Orders] " + p.Actor.name + " in place (" + p.Kind + (p.Cover != null ? ", cover" : "") + (note != null ? ", " + note : "") + ")");
        }

        static void InPlace(Post p)
        {
            var ai = p.Ai;
            if (Time.time >= p.NextLook && !ai.HasSpottedTarget() && !ai.IsTakingFire() && !ai.RecentlyFired(1f))
            {
                // Eyes on his side; overwatch sweeps a little around what he covers.
                var dir = p.Kind == PostKind.Overwatch ? p.Watch + Vector3.up - p.Actor.CenterPosition() : p.Facing;
                float swing = p.Kind == PostKind.Overwatch ? 12f : 25f;
                ai.LookAt(p.Actor.Position() + Quaternion.Euler(0f, UnityEngine.Random.Range(-swing, swing), 0f) * dir * 10f);
                ai.DisableAutoLookAround(1.2f);
                p.NextLook = Time.time + 1f;
            }
            if (p.Kind == PostKind.Overwatch && Time.time >= p.NextReport) { p.NextReport = Time.time + M.ReportEvery; Report(p); }
        }

        // Overwatch marks the enemies he sees around what he covers.
        static void Report(Post p)
        {
            var from = p.Actor.CenterPosition() + Vector3.up * 0.4f;
            var dir = p.Watch - from; dir.y = 0f;
            Actor nearest = null; float nd = float.MaxValue; int seen = 0;
            foreach (var e in ActorManager.instance.actors)
            {
                if (e == null || e.dead || e.team == p.Actor.team || e.team < 0) continue;
                var to = e.CenterPosition() - from; float d = to.magnitude; to.y = 0f;
                if (d > M.ReportRange || Vector3.Angle(dir, to) > M.ReportArc || !ActorManager.CanSeeRayTest(p.Actor, e, from, e.CenterPosition())) continue;
                Markers.TagTimed(e, null, M.ReportSeconds, 12);
                seen++;
                if (d < nd) { nd = d; nearest = e; }
            }
            if (nearest == null || Time.time < nextCall) return;
            nextCall = Time.time + M.CallEvery;
            Toast.Show(p.Actor.name + ": " + (seen == 1 ? "enemy" : seen + " enemies") + " in sight, " + nd.ToString("0") + " m from me", 3f);
        }

        static void RingReady()
        {
            if (ringTold) return;
            var ring = posts.Where(x => x.Kind == PostKind.Surround).ToList();
            if (ring.Count == 0 || ring.Any(x => !x.InPlace)) return;
            ringTold = true;
            Toast.Show("Squad: in position", 3f);
            Log("ring closed, " + ring.Count + " in place");
        }

        // ================================================================ silenced weapons only
        static bool Gun(Weapon w)
        {
            var e = w.weaponEntry;
            return e == null || (e.type == EntryType.Normal || e.type == EntryType.Stealth) && !w.IsMeleeWeapon() && e.slot != WeaponManager.WeaponSlot.Gear && e.slot != WeaponManager.WeaponSlot.LargeGear;
        }
        static bool Silent(Weapon w) { return !w.configuration.loud && Gun(w); }
        static void TryFit(Actor a) { }

        // May be used under the order: silenced guns, blades, and bags, tools and smoke.
        static bool Quiet(Weapon w)
        {
            if (w == null || w.IsMeleeWeapon()) return true;
            var e = w.weaponEntry;
            if (e != null && (e.type == EntryType.Repair || e.type == EntryType.ResupplyAmmo || e.type == EntryType.ResupplyHealth || e.type == EntryType.SmokeScreen)) return true;
            return Silent(w);
        }
        static int QuietSlot(Actor a)
        {
            for (int i = 0; i < 5 && i < a.weapons.Length; i++) if (a.weapons[i] != null && Gun(a.weapons[i]) && Silent(a.weapons[i]) && a.weapons[i].HasAnyAmmo()) return i;
            return -1;
        }
        static bool HasQuiet(Actor a) { return QuietSlot(a) >= 0; }

        static bool Under(AiActorController ai) { return silenced && ai.squad != null && ai.squad == LocalPlayer.squad && Live; }

        static void KeepQuiet()
        {
            bool refit = Time.time >= nextRefit;
            if (refit) nextRefit = Time.time + 3f;
            bool fire = false;
            foreach (var a in Mates())
            {
                var ai = (AiActorController)a.controller;
                fire |= ai.IsTakingFire();
                if (refit && !HasQuiet(a)) TryFit(a);             // new weapons after a soldier switch
                if (!a.IsSeated() && a.HasUnholsteredWeapon() && ai.HasSpottedTarget() && !Quiet(a.activeWeapon) && HasQuiet(a)) effective.Invoke(ai, new object[] { ai.target });
            }
            if (fire && Time.time >= nextFireHint) { nextFireHint = Time.time + 45f; Toast.Show("Squad under fire with silenced weapons only", 3f); }
        }

        // ================================================================ the wheel (second page of the squad wheel, or its own key)
        internal static bool Showing;                             // posts are marked in the world while it is open (Markers)

        public static void BuildWheel(Wheel wheel, string button, int page, Vector3 at, SpawnPoint flag, bool ground, Action back)
        {
            var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller;
            var mates = Mates();
            var items = new List<WheelItem>();
            string nowhere = ground ? null : "aim at the ground";
            var shooter = ground ? BestShooter(at) : null;
            items.Add(new WheelItem("Overwatch", () =>
            {
                var a = BestShooter(at);
                bool ok = a != null && Overwatch(a, Vector3.zero, at);
                if (ok) Point(ctrl);
                Toast.Show(ok ? a.name + ": going on overwatch" : "No spot nearby with a view of that", 2.5f);
            }, "Your best shot finds a spot with a view of where you aim, and marks who he sees")
            { Sub = nowhere ?? (shooter != null ? shooter.name : "nobody free"), Enabled = shooter != null, Icon = TacticalArt.Art("role-sniper") });

            int can = mates.Count(a => Why(a) == null);
            var centre = flag != null ? flag.transform.position : at;
            float radius = flag != null ? M.Radius(flag.GetCaptureRange() + 10f) : M.DefaultRadius;
            items.Add(new WheelItem("Surround", () =>
            {
                bool ok = Surround(centre, radius);
                if (ok) Point(ctrl);
                Toast.Show(ok ? "Squad: surround" + (flag != null ? " " + SquadOrders.FlagName(flag) : " that spot") : "The squad can't get around that", 2.5f);
            }, "The squad spreads out " + radius.ToString("0") + " m around " + (flag != null ? "the objective" : "where you aim") + " and holds. You keep this side")
            { Sub = nowhere ?? (can < 2 ? "needs two soldiers" : can + " soldiers"), Enabled = ground && can >= 2, Icon = TacticalArt.Art("map-danger-zone") });

            bool quiet = SilencedOnly; int have = QuietCount();
            items.Add(new WheelItem(quiet ? "Weapons free" : "Silenced only", () =>
            {
                SilencedOnly = !quiet;
                Toast.Show(quiet ? "Squad: weapons free" : M.QuietToast(QuietCount(), Mates().Count), 3f);
            }, quiet ? "The squad may use every weapon again" : "The squad fires only silenced weapons. Whoever has none holds fire")
            { Sub = M.QuietSub(quiet, have, mates.Count), Icon = TacticalArt.Art(quiet ? TacticalArt.Attack : TacticalArt.Hold) });

            items.Add(new WheelItem("Everyone back", () => { Recall(null); Toast.Show("Squad: back together"); }, "Everybody leaves his post and rejoins the squad")
            { Sub = posts.Count == 0 ? "nobody is posted" : posts.Count + " posted", Enabled = posts.Count > 0, Icon = TacticalArt.Art(TacticalArt.Follow) });

            int per = button.Length > 0 ? M.MaxListed : mates.Count, pages = button.Length > 0 ? M.Pages(mates.Count) : 1;
            foreach (var x in mates.Skip(page * per).Take(per))
            {
                var a = x; var p = PostOf(a);
                string why = Why(a), job = SquadRoles.JobName(a);
                bool rejoin = p != null && (!ground || Flat(at, p.At) < M.RejoinRange);
                items.Add(new WheelItem(rejoin ? "Rejoin" : a.name, () =>
                {
                    if (rejoin) { Recall(a); Toast.Show(a.name + ": back with the squad"); return; }
                    var f = at - me.Position(); f.y = 0f;
                    bool ok = Place(a, at, f.magnitude > 2f ? f : ctrl.FacingDirection());
                    if (ok) Point(ctrl);
                    Toast.Show(a.name + (ok ? ": on my way" : ": can't stand there"));
                }, rejoin ? a.name + " leaves his post" : a.name + (job != null ? ", " + job.ToLowerInvariant() : "") + ": go where you aim and hold")
                {
                    Sub = why ?? (rejoin ? a.name : p == null && nowhere != null ? nowhere : M.State(p != null ? (PostKind?)p.Kind : null, p != null && p.InPlace, Flat(a.Position(), me.Position()))),
                    Enabled = why == null && (ground || rejoin), Current = p != null && !rejoin, Icon = SquadRoles.IconOf(a) ?? TacticalArt.Art("map-infantry"),
                });
            }
            wheel.Style(310f, 0.5f, true);                        // the soldier wheel's ring: names with a small line
            wheel.Open(pages > 1 ? "Soldier orders " + (page + 1) + " of " + pages : "Soldier orders", items, button);
            Markers.Preview(centre, flag != null ? SquadOrders.FlagName(flag) : "Here", ground);
            Showing = true;
            wheel.OnClose = () => { Showing = false; Markers.ClearPreview(); };
            if (button.Length > 0)
            {
                if (page + 1 < pages) { wheel.Page = () => BuildWheel(wheel, button, page + 1, at, flag, ground, back); wheel.PageName = "More soldiers"; }
                else if (back != null) { wheel.Page = back; wheel.PageName = "Squad"; }
            }
        }

        static readonly MethodInfo point = AccessTools.Method(typeof(FpsActorController), "PlayDirectAnimation");
        static void Point(FpsActorController c) { Markers.PreviewOrdered(); point.Invoke(c, null); }

        // Squad panel title, null = nothing special going on.
        public static string PanelState() { return Live && posts.Count > 0 ? M.PanelState(posts.Count, posts.Count(p => p.InPlace), Mates().Count) : null; }

        // ================================================================ hooks
        [HarmonyPatch]
        internal static class Patches
        {
            static bool Posted(AiActorController ai)
            {
                if (posts.Count == 0) return false;
                foreach (var p in posts) if (p.Ai == ai) return Live;
                return false;
            }

            // Not with the leader: his stance, his pace and his sprint are his own.
            [HarmonyPatch(typeof(AiActorController), "IsFollowing")]
            [HarmonyPostfix]
            static void Following(AiActorController __instance, ref bool __result) { if (__result && Posted(__instance)) __result = false; }

            // No strafing and no running for other cover: he was told where to be.
            [HarmonyPatch(typeof(AiActorController), "AllowCombatOverrideMovement")]
            [HarmonyPostfix]
            static void Moves(AiActorController __instance, ref bool __result) { if (__result && Posted(__instance)) __result = false; }

            // The game hides squadmates near you from enemies who haven't noticed anything. The same goes for a posted one,
            // however far away, until an enemy comes close. Without it an order to surround would always give you away.
            [HarmonyPatch(typeof(Squad), "UpdateFollowers")]
            [HarmonyPostfix]
            static void Hidden(Squad __instance)
            {
                if (posts.Count == 0 || !__instance.followersInvisibleToUnalertedSquads || !Live) return;
                foreach (var p in posts)
                    if (p.Ai != null && p.Ai.squad == __instance && p.Actor != null && !p.Actor.IsSeated())
                        p.Actor.isInvisibleFollower = !M.Seen(p.Actor.closestEnemyDistance);
            }

            [HarmonyPatch(typeof(AiActorController), "GetWeaponEffectivenessAgainstTarget")]
            [HarmonyPostfix]
            static void Worth(AiActorController __instance, Weapon weapon, ref AiActorController.EvaluatedWeaponEffectiveness __result)
            {
                if (silenced && __result != AiActorController.EvaluatedWeaponEffectiveness.No && Under(__instance) && !Quiet(weapon)) __result = AiActorController.EvaluatedWeaponEffectiveness.No;
            }

            // The loud one still in his hands doesn't go off either.
            [HarmonyPatch(typeof(AiActorController), "WantsToFire")]
            [HarmonyPostfix]
            static void Fire(AiActorController __instance, ref bool __result)
            {
                if (__result && silenced && Under(__instance) && !Quiet(__instance.actor.activeWeapon)) __result = false;
            }

            // Between fights he carries the silenced one.
            [HarmonyPatch(typeof(AiActorController), "SwitchToPrimaryWeapon")]
            [HarmonyPrefix]
            static bool Carry(AiActorController __instance)
            {
                if (!silenced || !Under(__instance)) return true;
                int s = QuietSlot(__instance.actor);
                if (s < 0) return true;
                if (__instance.actor.weapons[s] != __instance.actor.activeWeapon) __instance.actor.SwitchWeapon(s);
                return false;
            }
        }
    }
}
