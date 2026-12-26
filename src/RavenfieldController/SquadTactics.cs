// Spec Ops orders (Nick 26 Dec): put one squadmate somewhere and he stays, overwatch, surround a place, silenced weapons
// only, fire on my shot, suppress a spot, fall back, split in two. Single player, Native and Enhanced. Rules and words in SquadTacticsModel.cs.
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
            internal int Slot; internal float FireFrom = -1f; internal bool Firing, Stay;   // suppressing; Stay = he had a post before
        }

        static SpecOpsMode match;
        static bool broken, silenced;
        static readonly List<Post> posts = new List<Post>();
        static float next, nextRefit, nextCall, nextFireHint; static int serial; static bool ringTold;
        // On my shot: waiting, then a few seconds in which everybody may fire at the enemy he picked.
        static bool waiting; static float volleyUntil, nextMarks; static readonly Dictionary<AiActorController, Actor> marks = new Dictionary<AiActorController, Actor>();
        // Split in two: who moves up later, and where to.
        static readonly Dictionary<Actor, Vector3> second = new Dictionary<Actor, Vector3>(); static Vector3 ahead; static float splitAt;
        static readonly FieldInfo instantReload = AccessTools.Field(typeof(AiActorController), "allowInstantReloadAction");

        static ConfigEntry<KeyCode> key, single;
        public static KeyCode SingleKey { get { return single != null ? single.Value : KeyCode.None; } }
        public static KeyCode Key { get { return key != null ? key.Value : KeyCode.None; } }

        static readonly MethodInfo sprint = AccessTools.Method(typeof(AiActorController), "StartSprint");
        static readonly MethodInfo primary = AccessTools.Method(typeof(AiActorController), "SwitchToPrimaryWeapon");
        static readonly MethodInfo effective = AccessTools.Method(typeof(AiActorController), "SwitchToEffectiveWeapon");

        public static void Bind(ConfigFile c)
        {
            key = c.Bind("Keyboard", "SquadTacticsKey", KeyCode.J, "Keyboard, Spec Ops: hold to open the squad tactics wheel (on my shot, silenced only, overwatch, suppress, surround, split, fall back), point with the mouse, release to choose.");
            single = c.Bind("Keyboard", "SendSoldierKey", KeyCode.K, "Keyboard, Spec Ops: hold to open the wheel that sends one squadmate where you aim, point with the mouse, release to choose.");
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

        // Everybody runs to point without stopping to fight, then holds there facing where they came from.
        public static bool FallBack(Vector3 point)
        {
            if (!Ready()) return false;
            var who = Mates().Where(a => Why(a) == null && !a.IsSeated()).ToList();
            if (who.Count == 0) return false;
            var mid = Vector3.zero; foreach (var a in who) mid += a.Position() / who.Count;
            int sent = Line(who, point, mid - point, PostKind.FallBack);
            if (sent > 0) waiting = false;
            Log("fall back to " + point.ToString("F0") + ", " + sent + " of " + who.Count + " sent");
            return sent > 0;
        }

        // One half covers from where it is while the other moves to point; then the first half moves up next to them.
        public static bool Split(Vector3 point)
        {
            if (!Ready()) return false;
            var who = Mates().Where(a => Why(a) == null && !a.IsSeated()).ToList();
            if (who.Count < 2) return false;
            var cover = M.Covers(who.Select(a => a == Heavy() || a == SquadRoles.Holder(SquadJob.Marksman)).ToList());
            var mid = Vector3.zero; foreach (var a in who) mid += a.Position() / who.Count;
            var dir = point - mid;
            var places = new Dictionary<Actor, Vector3>();
            var order = who.Where((a, i) => !cover[i]).Concat(who.Where((a, i) => cover[i])).ToList();
            for (int i = 0; i < order.Count; i++) { Vector3 v; if (Beside(point, dir, i, out v)) places[order[i]] = v; }
            var first = order.Where((a, i) => !cover[who.IndexOf(a)] && places.ContainsKey(a)).ToList();
            if (first.Count == 0) return false;
            foreach (var a in who.Where((a, i) => cover[i])) Send(a, PostKind.Cover, a.Position(), point - a.Position(), M.SplitCover, null);
            foreach (var a in first) Send(a, PostKind.Bound, places[a], dir, M.HoldCover, null);
            second.Clear();
            foreach (var a in who.Where((a, i) => cover[i])) if (places.ContainsKey(a)) second[a] = places[a];
            ahead = dir; splitAt = Time.time;
            Log("split: " + string.Join(", ", first.Select(a => a.name).ToArray()) + " move to " + point.ToString("F0") + ", " + string.Join(", ", second.Keys.Select(a => a.name).ToArray()) + " cover");
            return true;
        }

        // The gunner keeps firing at point for a while.
        public static bool Suppress(Vector3 point)
        {
            if (!Ready()) return false;
            var a = Heavy();
            if (a == null || Why(a) != null) return false;
            Vector3 spot = Vector3.zero;
            var here = a.Position();
            bool ok = !a.IsSeated() && Flat(here, point) > 8f && Flat(here, point) < Reach(a) * 1.5f && Sees(here, point) && Standable(here, 3f, out spot);
            if (!ok && !FindSpot(a, point, out spot)) return false;
            var old = PostOf(a);
            var p = Send(a, PostKind.Suppress, spot, point - spot, 0f, null);
            p.Watch = point; p.Slot = HeavySlot(a); p.Stay = old != null && old.Kind != PostKind.Suppress;
            Log(a.name + " suppresses " + point.ToString("F0") + " with " + a.weapons[p.Slot].name + ", " + Flat(spot, point).ToString("0") + " m" + (ok ? "" : ", moves " + Flat(here, spot).ToString("0") + " m first"));
            return true;
        }

        // Nobody fires until you do; meanwhile everybody picks an enemy of his own.
        public static bool OnMyShot
        {
            get { return waiting && Live; }
            set
            {
                if (value == OnMyShot || value && !Ready()) return;
                waiting = value; volleyUntil = 0f; nextMarks = 0f; marks.Clear();
                Log(value ? "on my shot: waiting" : "on my shot: called off");
            }
        }
        public static int MarkedCount { get { return marks.Count(m => m.Value != null && !m.Value.dead && m.Key != null && m.Key.actor != null && !m.Key.actor.dead); } }

        // Back to the squad: following you, or to the squad's own order. null = everybody.
        public static void Recall(Actor a)
        {
            if (a == null) second.Clear(); else second.Remove(a);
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

        static void Clear() { posts.Clear(); second.Clear(); marks.Clear(); match = null; broken = silenced = waiting = false; nextCall = nextFireHint = volleyUntil = 0f; }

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
                .OrderByDescending(a => M.Shooter(Reach(a), Mathf.Min(Flat(a.Position(), watch), 200f), PostOf(a) != null, SquadRoles.JobName(a) != null) + (a == SquadRoles.Holder(SquadJob.Marksman) ? M.MarksmanFirst : 0f)).FirstOrDefault();
        }

        // A place with a view of the target: high, near where he is, in cover if there is some.
        static bool FindSpot(Actor a, Vector3 watch, out Vector3 spot)
        {
            spot = Vector3.zero;
            float best = float.NegativeInfinity, range = Reach(a);
            var from = a.Position();
            foreach (float r in new[] { 0f, 10f, 20f, 35f, 50f, 70f })
                for (int i = 0; i < (r == 0f ? 1 : 12); i++)
                {
                    var p = r == 0f ? from : On(from, i * 30f + r, r);
                    float quick = M.Spot(p.y - watch.y, r, Flat(p, watch), range, true);
                    if (quick <= best) continue;                  // can't win, skip the costly part
                    Vector3 q;
                    if (!Standable(p, 3f, out q) || !Sees(q, watch)) continue;
                    float score = M.Spot(q.y - watch.y, r, Flat(q, watch), range, CoverNear(q, watch - q, M.HoldCover) != null);
                    if (score > best) { best = score; spot = q; }
                }
            return !float.IsNegativeInfinity(best);
        }

        // Eyes at p to just short of the target: that may be a wall itself.
        static bool Sees(Vector3 p, Vector3 target)
        {
            var from = p + Vector3.up * 1.3f; var to = target + Vector3.up * 1.2f;
            return !Physics.Linecast(from, to - (to - from).normalized * 1.5f, Level) || !Physics.Linecast(from, target - (target - from).normalized * 0.8f, Level);
        }

        // The machine gun: the squad's gunner, else the automatic weapon with the biggest magazine.
        static int HeavySlot(Actor a)
        {
            int best = -1, size = 0;
            for (int i = 0; i < 5 && i < a.weapons.Length; i++)
            {
                var w = a.weapons[i];
                if (w == null || !Gun(w) || !w.configuration.auto || !w.HasAnyAmmo() || SilencedOnly && !Quiet(w)) continue;
                if (w.configuration.ammo > size) { size = w.configuration.ammo; best = i; }
            }
            return best;
        }
        public static Actor Heavy()
        {
            var g = SquadRoles.Holder(SquadJob.Gunner);           // his rounds pin the enemy down (SquadRoles)
            return Mates().Where(a => HeavySlot(a) >= 0 && Why(a) == null).OrderByDescending(a => a == g).ThenByDescending(a => a.weapons[HeavySlot(a)].configuration.ammo).FirstOrDefault();
        }

        // Next to each other at point, across the way they are looking.
        static bool Beside(Vector3 point, Vector3 facing, int i, out Vector3 spot)
        {
            facing.y = 0f;
            var side = Vector3.Cross(Vector3.up, facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward);
            var p = point + side * M.Side(i);
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out h, 12f, Level, QueryTriggerInteraction.Ignore)) p = h.point;
            return Standable(p, 5f, out spot) || Standable(point, 6f, out spot);
        }

        static int Line(List<Actor> who, Vector3 point, Vector3 facing, PostKind kind)
        {
            int sent = 0;
            for (int i = 0; i < who.Count; i++)
            {
                Vector3 v;
                if (!Beside(point, facing, i, out v)) continue;
                Send(who[i], kind, v, facing, M.HoldCover, null);
                sent++;
            }
            return sent;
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
            second.Remove(a);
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
            second.Remove(a);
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
                SecondHalf();
                Shot();
                if (silenced) KeepQuiet();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Orders] off for this match: " + e);
                foreach (var p in posts) { try { p.Ai.ReleaseDefaultMovementOverride(); } catch { } }
                posts.Clear(); second.Clear(); marks.Clear(); silenced = waiting = false; volleyUntil = 0f; broken = true;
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
            second.Clear();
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
            p.Firing = false;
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
            if (last && d <= M.Arrive && Mathf.Abs(a.Position().y - goal.y) < 2.5f)      // not on the floor below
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
            if (p.Kind == PostKind.FallBack && d > 5f) sprint.Invoke(ai, null);
            else if (d > 25f && LocalPlayer.controller != null && !LocalPlayer.controller.Crouch() && !ai.HasSpottedTarget()) sprint.Invoke(ai, null);
        }

        static void Arrived(Post p, string note)
        {
            p.InPlace = true; p.NextLook = 0f;
            Plugin.Log.LogInfo("[Orders] " + p.Actor.name + " in place (" + p.Kind + (p.Cover != null ? ", cover" : "") + (note != null ? ", " + note : "") + ")");
        }

        static void InPlace(Post p)
        {
            var ai = p.Ai;
            if (p.Kind == PostKind.Suppress) { Fire(p); return; }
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

        // Bursts at the spot, walking a little around it. The game draws, reloads and spends his ammo as in any fight.
        static void Fire(Post p)
        {
            var a = p.Actor; var ai = p.Ai;
            var w = a.weapons[p.Slot];
            if (p.FireFrom < 0f) p.FireFrom = Time.time + 0.6f;
            bool over = Time.time - p.FireFrom > M.SuppressSeconds, dry = w == null || w.ammo <= 0 && w.spareAmmo <= 0 && !w.HasInfiniteSpareAmmo();
            if (over || dry || SilencedOnly && !Quiet(w))
            {
                Toast.Show(a.name + (dry ? ": out of ammo" : ": done suppressing"), 2.5f);
                Log(a.name + " done suppressing" + (dry ? ", out of ammo" : ""));
                if (p.Stay) p.Kind = PostKind.Hold; else Release(p, "done");
                return;
            }
            if (ai.HasSpottedTarget()) return;                    // somebody is right on him: that comes first
            if (a.activeWeapon != w) { a.SwitchWeapon(p.Slot); return; }
            var reload = (TimedAction)instantReload.GetValue(ai); reload.Start(); instantReload.SetValue(ai, reload);     // no free magazines while he fires
            var muzzle = a.WeaponMuzzlePosition();
            var at = p.Watch + Vector3.up * 0.8f + UnityEngine.Random.insideUnitSphere * M.SuppressSpread;
            var line = at - muzzle;
            ai.LookAt(a.Position() + line + w.GetLead(muzzle, at, Vector3.zero));
            ai.DisableAutoLookAround(0.8f);
            p.Firing = !w.reloading && M.Burst(Time.time - p.FireFrom) && Vector3.Angle(ai.FacingDirection(), line) < 6f && Clear(a, muzzle, line);
        }

        // Nobody of ours in the line of fire.
        static bool Clear(Actor a, Vector3 from, Vector3 line)
        {
            float len = line.magnitude; var dir = line / Mathf.Max(len, 0.01f);
            foreach (var x in ActorManager.AliveActorsOnTeam(a.team))
            {
                if (x == a) continue;
                var to = x.CenterPosition() - from; float t = Vector3.Dot(to, dir);
                if (t > 0f && t < len + 5f && (to - dir * t).magnitude < 1.5f + t * 0.03f) return false;
            }
            return true;
        }

        static void SecondHalf()
        {
            if (second.Count == 0) return;
            if (posts.Any(x => x.Kind == PostKind.Bound && !x.InPlace) && Time.time - splitAt < M.SplitPatience) return;
            var go = second.Where(x => x.Key != null && !x.Key.dead && Why(x.Key) == null).ToList();
            second.Clear();
            foreach (var x in go) Send(x.Key, PostKind.Bound, x.Value, ahead, M.HoldCover, null);
            if (go.Count == 0) return;
            Toast.Show("Squad: second half moving up", 2.5f);
            Log("second half moves up: " + go.Count);
        }

        // ================================================================ on my shot
        static void Shot()
        {
            if (volleyUntil > 0f && Time.time > volleyUntil) { volleyUntil = 0f; marks.Clear(); }
            if (!waiting) return;
            var mates = Mates();
            var hit = mates.FirstOrDefault(a => ((AiActorController)a.controller).IsTakingFire());
            if (hit != null) { Open("they fired at " + hit.name); return; }
            if (Time.time < nextMarks) return;
            nextMarks = Time.time + 0.75f;
            var enemies = ActorManager.instance.actors.Where(e => e != null && !e.dead && e.team >= 0 && e.team != LocalPlayer.actor.team && e.gameObject.activeInHierarchy).ToList();
            var ais = mates.Select(a => (AiActorController)a.controller).ToList();
            var d = ais.Select(ai =>
            {
                Actor mine; marks.TryGetValue(ai, out mine);
                return enemies.Select(e =>
                {
                    float m = Vector3.Distance(ai.actor.Position(), e.Position());
                    if (m > M.MarkRange || !ActorManager.ActorsCanSeeEachOther(ai.actor, e) && !ActorManager.CanSeeRayTest(ai.actor, e, ai.actor.CenterPosition(), e.CenterPosition()) || !ai.HasEffectiveWeaponAgainst(e)) return float.PositiveInfinity;
                    return e == mine ? m * 0.5f : m;              // keep the one he has been aiming at
                }).ToArray();
            }).ToArray();
            var pick = M.Marks(d);
            marks.Clear();
            for (int i = 0; i < ais.Count; i++) if (pick[i] >= 0) { marks[ais[i]] = enemies[pick[i]]; Markers.TagTimed(enemies[pick[i]], null, 2f, 12); }
        }

        // Weapons go. why = null: you fired.
        static void Open(string why)
        {
            if (!waiting) return;
            waiting = false; volleyUntil = Time.time + M.VolleySeconds;
            var sq = LocalPlayer.squad;
            if (sq != null && sq.engagementRule == Squad.EngagementRule.HoldFire) sq.engagementRule = Squad.EngagementRule.FireAtWill;
            if (why != null) Toast.Show("Squad: they saw us, firing", 2.5f);
            Log("on my shot: " + (why ?? "you fired") + ", " + MarkedCount + " with a target");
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
        static bool Silent(Weapon w) { return Silencers.IsSilenced(w) && Gun(w); }
        static void TryFit(Actor a) { Silencers.TryFit(a); }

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

        // Orders for the whole squad or whoever suits them best.
        public static void BuildWheel(Wheel wheel, string button, Vector3 at, SpawnPoint flag, bool ground, Action back)
        {
            var ctrl = LocalPlayer.controller;
            var mates = Mates();
            var items = new List<WheelItem>();
            string nowhere = ground ? null : "aim at the ground";
            int can = mates.Count(a => Why(a) == null), foot = mates.Count(a => Why(a) == null && !a.IsSeated());

            bool wait = OnMyShot;
            items.Add(new WheelItem(wait ? "Call it off" : "On my shot", () => { OnMyShot = !wait; Toast.Show(wait ? "Squad: as you were" : "Squad: waiting for your shot", 3f); },
                wait ? "The squad fires by the usual rules again" : "Everybody picks an enemy and fires when you do, or when they shoot first")
            { Sub = wait ? MarkedCount + " of " + mates.Count + " have a target" : "hold fire until then", Icon = TacticalArt.Art(wait ? TacticalArt.Hold : TacticalArt.Attack) });

            bool quiet = SilencedOnly; int have = QuietCount();
            items.Add(new WheelItem(quiet ? "Weapons free" : "Silenced only", () =>
            {
                SilencedOnly = !quiet;
                Toast.Show(quiet ? "Squad: weapons free" : M.QuietToast(QuietCount(), Mates().Count), 3f);
            }, quiet ? "The squad may use every weapon again" : "The squad fires only silenced weapons. Whoever has none holds fire")
            { Sub = M.QuietSub(quiet, have, mates.Count), Icon = TacticalArt.Art("role-special-operations") });

            var shooter = ground ? BestShooter(at) : null;
            items.Add(new WheelItem("Overwatch", () =>
            {
                var a = BestShooter(at);
                bool ok = a != null && Overwatch(a, Vector3.zero, at);
                if (ok) Point(ctrl);
                Toast.Show(ok ? a.name + ": going on overwatch" : "No spot nearby with a view of that", 2.5f);
            }, "Your best shot finds a spot with a view of where you aim, and marks who he sees")
            { Sub = nowhere ?? (shooter != null ? shooter.name : "nobody free"), Enabled = shooter != null, Icon = TacticalArt.Art("role-sniper") });

            var gunner = ground ? Heavy() : null;
            items.Add(new WheelItem("Suppress", () =>
            {
                var a = Heavy();
                bool ok = Suppress(at);
                if (ok) Point(ctrl);
                Toast.Show(ok ? a.name + ": suppressing" : "No line of fire to that", 2.5f);
            }, "Your gunner keeps firing at where you aim for " + M.SuppressSeconds.ToString("0") + " seconds")
            { Sub = nowhere ?? (gunner != null ? gunner.name : SilencedOnly ? "silenced only is on" : "nobody with an automatic"), Enabled = gunner != null, Icon = TacticalArt.Art("role-heavy-weapons") });

            var centre = flag != null ? flag.transform.position : at;
            float radius = flag != null ? M.Radius(flag.GetCaptureRange() + 10f) : M.DefaultRadius;
            items.Add(new WheelItem("Surround", () =>
            {
                bool ok = Surround(centre, radius);
                if (ok) Point(ctrl);
                Toast.Show(ok ? "Squad: surround" + (flag != null ? " " + SquadOrders.FlagName(flag) : " that spot") : "The squad can't get around that", 2.5f);
            }, "The squad spreads out " + radius.ToString("0") + " m around " + (flag != null ? "the objective" : "where you aim") + ". You keep this side")
            { Sub = nowhere ?? (can < 2 ? "needs two soldiers" : can + " soldiers"), Enabled = ground && can >= 2, Icon = TacticalArt.Art("map-danger-zone") });

            items.Add(new WheelItem("Split in two", () =>
            {
                bool ok = Split(at);
                if (ok) Point(ctrl);
                Toast.Show(ok ? "Squad: half moves, half covers" : "The squad can't get there", 2.5f);
            }, "One half covers while the other moves where you aim, then they follow")
            { Sub = nowhere ?? (foot < 2 ? "needs two on foot" : "cover and move"), Enabled = ground && foot >= 2, Icon = TacticalArt.Art(TacticalArt.Move) });

            items.Add(new WheelItem("Fall back", () =>
            {
                bool ok = FallBack(at);
                if (ok) Point(ctrl);
                Toast.Show(ok ? "Squad: falling back" : "The squad can't get there", 2.5f);
            }, "Everybody runs where you aim without stopping to fight, and holds there")
            { Sub = nowhere ?? (foot == 0 ? "nobody on foot" : "break contact"), Enabled = ground && foot > 0, Icon = TacticalArt.Art("command-rally-point") });

            items.Add(Back());
            wheel.Style(310f, 0.5f, true);                        // the soldier wheel's ring: names with a small line
            wheel.Open("Squad tactics", items, button);
            Shown(wheel, centre, flag, ground);
            if (back != null) { wheel.Page = () => BuildSoldiers(wheel, button, 0, at, flag, ground, back); wheel.PageName = "Single soldiers"; }
        }

        static WheelItem Back()
        {
            return new WheelItem("Everyone back", () => { Recall(null); Toast.Show("Squad: back together"); }, "Everybody leaves his post and rejoins the squad")
            { Sub = posts.Count == 0 ? "nobody is posted" : posts.Count + " posted", Enabled = posts.Count > 0, Icon = TacticalArt.Art(TacticalArt.Follow) };
        }

        static void Shown(Wheel wheel, Vector3 centre, SpawnPoint flag, bool ground)
        {
            Markers.Preview(centre, flag != null ? SquadOrders.FlagName(flag) : "Here", ground);
            Showing = true;
            wheel.OnClose = () => { Showing = false; Markers.ClearPreview(); };
        }

        // One squadmate at a time: pick him and he goes where you aim.
        public static void BuildSoldiers(Wheel wheel, string button, int page, Vector3 at, SpawnPoint flag, bool ground, Action back)
        {
            var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller;
            var mates = Mates();
            var items = new List<WheelItem>();
            int pages = back != null ? M.Pages(mates.Count) : 1, per = back != null ? M.MaxListed : Mathf.Max(1, mates.Count);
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
                    Sub = why ?? (rejoin ? a.name : p == null && !ground ? "aim at the ground" : M.State(p != null ? (PostKind?)p.Kind : null, p != null && p.InPlace, Flat(a.Position(), me.Position()))),
                    Enabled = why == null && (ground || rejoin), Current = p != null && !rejoin, Icon = SquadRoles.IconOf(a) ?? TacticalArt.Art("map-infantry"),
                });
            }
            items.Add(Back());
            wheel.Style(310f, 0.5f, true);
            wheel.Open(pages > 1 ? "Send one soldier " + (page + 1) + " of " + pages : "Send one soldier", items, button);
            Shown(wheel, at, null, ground);
            if (back == null) return;
            if (page + 1 < pages) { wheel.Page = () => BuildSoldiers(wheel, button, page + 1, at, flag, ground, back); wheel.PageName = "More soldiers"; }
            else { wheel.Page = back; wheel.PageName = "Squad orders"; }
        }

        static readonly MethodInfo point = AccessTools.Method(typeof(FpsActorController), "PlayDirectAnimation");
        static void Point(FpsActorController c) { Markers.PreviewOrdered(); point.Invoke(c, null); }

        // Squad panel title, null = nothing special going on.
        public static string PanelState() { return OnMyShot ? "ON YOUR SHOT" : Live && posts.Count > 0 ? M.PanelState(posts.Count, posts.Count(p => p.InPlace), Mates().Count) : null; }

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

            // On my shot: nobody fires while waiting; then everybody may fire at the enemy he picked, alerted or not.
            [HarmonyPatch(typeof(Squad), "MayEngageTarget")]
            [HarmonyPostfix]
            static void May(Squad __instance, Actor actor, ref bool __result)
            {
                if (!waiting && volleyUntil <= 0f || __instance != LocalPlayer.squad || !Live) return;
                if (waiting) __result = false;
                else if (!__result) foreach (var m in marks) if (m.Value == actor) { __result = true; break; }
            }

            [HarmonyPatch(typeof(ActorManager), "GetNextTargetOfActor")]
            [HarmonyPostfix]
            static void Next(Actor actor, ref Actor __result)
            {
                if (posts.Count == 0 && marks.Count == 0 || actor == null || !actor.aiControlled || !Live) return;
                var ai = actor.controller as AiActorController;
                Actor mine;
                if (ai != null && marks.TryGetValue(ai, out mine) && mine != null && !mine.dead) { __result = mine; return; }
                if (__result == null) return;
                foreach (var p in posts)
                    if (p.Ai == ai)
                    {
                        // Running for it, or busy keeping heads down: only somebody right in front of him counts.
                        if (p.Kind == PostKind.FallBack && !p.InPlace || p.Kind == PostKind.Suppress && actor.closestEnemyDistance > M.SuppressClose) __result = null;
                        return;
                    }
            }

            [HarmonyPatch(typeof(FpsActorController), "OnWeaponShoot")]
            [HarmonyPostfix]
            static void YouFired()
            {
                if (!waiting || !Live) return;
                var w = LocalPlayer.actor.activeWeapon; var e = w != null ? w.weaponEntry : null;
                if (e != null && (e.type == EntryType.Repair || e.type == EntryType.ResupplyAmmo || e.type == EntryType.ResupplyHealth || e.type == EntryType.SmokeScreen)) return;
                Open(null);                                   // bags, tools and smoke are no signal
            }

            [HarmonyPatch(typeof(FpsActorController), "ReceivedDamage")]
            [HarmonyPostfix]
            static void YouHit(float damage) { if (waiting && damage > 0f && Live) Open("you were hit"); }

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
                if (__result || posts.Count == 0) return;
                foreach (var p in posts)
                    if (p.Firing && p.Ai == __instance) { __result = Live && !__instance.actor.dead && __instance.actor.activeWeapon == __instance.actor.weapons[p.Slot] && !__instance.IsSprinting(); return; }
            }

            // Between fights he carries the silenced one.
            [HarmonyPatch(typeof(AiActorController), "SwitchToPrimaryWeapon")]
            [HarmonyPrefix]
            static bool Carry(AiActorController __instance)
            {
                foreach (var p in posts) if (p.Ai == __instance && p.Kind == PostKind.Suppress && p.InPlace && Live) return false;
                if (!silenced || !Under(__instance)) return true;
                int s = QuietSlot(__instance.actor);
                if (s < 0) return true;
                if (__instance.actor.weapons[s] != __instance.actor.activeWeapon) __instance.actor.SwitchWeapon(s);
                return false;
            }
        }
    }
}
