// SO-10 soldier tactics: runtime (single player, Mission = Enhanced). Rules in AiTacticsModel.cs.
//   - a comrade goes down: a defender who saw it (or stood next to him) raises the alarm after a short reaction time. His
//     squad looks around the body and a little toward where the shot seemed to come from. Unseen kills stay unseen.
//   - gunners: the game never alerts a gunner whose gun can't turn toward what he noticed (GetTargetSight only gives a target the
//     weapon can aim at), and squadmates near you are invisible to unaware soldiers. So a whole squad could run behind him.
//     He now hears steps, looks round, raises the alarm, and leaves the gun when it can't point there.
//   - cover and retreat: squads on foot that aren't yours, on both sides, hold under fire, fall back when they are beaten,
//     and attack again. A soldier caught in the open runs for cover, a wounded one gets out of the fire.
//   - searches: a line that sweeps the ground, or everyone in his own sector (called by SO-04, SO-06 and SO-07).
//   - squads on foot walk staggered or in a wedge.
// Movement goes through the native override (OverrideDefaultMovement), for a limited time. A soldier somebody else has
// overridden (gunners, revive, dogs) is never touched. A failure gives everyone back and stops this for the match.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;
using M = RavenfieldController.AiTacticsModel;

namespace RavenfieldController
{
    internal static class AiTactics
    {
        const int SightMask = 8388609;                    // the game's own sight test (ActorManager.CanSeeRayTest)

        class Taken { public float Until; }
        class Fight { public int Start, Alive; public float Nerve, Since = -999f, LossAt = -999f, BackAt = -999f, FormationAt; public AiMode Mode; public bool Wedge; public int Formed; }
        class Fallen { public AiActorController Witness; public Squad Squad; public Vector3 Body, Spot; public float At; public int Stage; }
        class Ear { public float Level, LeaveAt = -1f; public bool Looking; }
        class Party { public Order Order; public bool Line; public Vector3 Heading, Center; public float LegAt;
            public Dictionary<AiActorController, Vector3> Goals = new Dictionary<AiActorController, Vector3>(); public Dictionary<AiActorController, bool> Sprint = new Dictionary<AiActorController, bool>(); }

        static readonly Dictionary<AiActorController, Taken> taken = new Dictionary<AiActorController, Taken>();
        static readonly Dictionary<AiActorController, float> movedAt = new Dictionary<AiActorController, float>();
        static readonly Dictionary<Squad, Fight> fights = new Dictionary<Squad, Fight>();
        static readonly Dictionary<Squad, Party> parties = new Dictionary<Squad, Party>();
        static readonly Dictionary<Squad, float> mourned = new Dictionary<Squad, float>();
        static readonly Dictionary<Squad, Vector3> suspected = new Dictionary<Squad, Vector3>();   // which way the shot came from, as they think
        static readonly Dictionary<AiActorController, Ear> ears = new Dictionary<AiActorController, Ear>();
        static readonly List<Fallen> fallen = new List<Fallen>();
        static readonly MethodInfo issue = AccessTools.Method(typeof(Squad), "IssueMovement");
        static SpecOpsMode so;
        static System.Random rng = new System.Random();
        static bool broken, saidDown;
        static float nextTick, nextEar;
        static int searches;                              // places looked at this tick
        static int alarms, holds, backs, covers, sweeps, spreads, heard, left;

        static bool Live { get { return so != null && !broken; } }

        public static void Reset()
        {
            taken.Clear(); movedAt.Clear(); fights.Clear(); parties.Clear(); mourned.Clear(); suspected.Clear(); ears.Clear(); fallen.Clear();
            so = null; broken = saidDown = false; nextTick = nextEar = 0f;
            alarms = holds = backs = covers = sweeps = spreads = heard = left = 0;
        }

        public static void Begin(SpecOpsMode mode, So01Settings s, int seed)
        {
            if (!s.Tactics) return;
            so = mode; rng = new System.Random(seed ^ 0x1010);
        }

        static void Log(string s) { So01Director.Write("[" + So01Director.Now() + "] " + s); }
        static float Rand(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        static bool Theirs(Squad s) { return So09Dogs.Owns(s) || PilotRescue.Owns(s); }     // dog handlers, a rescued pilot
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        static Vector3 Turn(Vector3 v, float degrees) { return Quaternion.Euler(0f, degrees, 0f) * v; }

        // ---------- every frame from So01Director.Run ----------
        public static void Update()
        {
            if (!Live) return;
            try
            {
                if (!So01Director.Bool(so, "gameIsRunning")) return;
                float t = Time.time;
                if (t >= nextEar) { nextEar = t + M.EarTick; Gunners(t); }
                if (t < nextTick) return;
                nextTick = t + 0.5f; searches = 0;
                Witnesses(t);
                Expire(t);
                Parties(t);
                for (int team = 0; team < 2; team++)
                    foreach (var s in ActorManager.GetSquadsOnTeam(team).ToList())
                        if (Mine(s)) { Formation(s, t); Combat(s, t); }
                        else if (Holding(s)) { fights[s].Mode = AiMode.Push; foreach (var ai in s.aiMembers.Where(ai => taken.ContainsKey(ai)).ToList()) Release(ai); }   // boarded something, or joined you
                foreach (var s in fights.Keys.Where(s => s.members.Count == 0).ToList()) { fights.Remove(s); mourned.Remove(s); suspected.Remove(s); }
            }
            catch (Exception e) { Stop(e); }
        }

        static void Stop(Exception e)
        {
            broken = true;
            foreach (var ai in taken.Keys.ToList()) try { Release(ai); } catch { }
            foreach (var s in parties.Keys.ToList()) try { End(s); } catch { }
            foreach (var kv in ears) try { if (kv.Value.Looking && kv.Key != null) kv.Key.CancelOverrideLookTarget(); } catch { }
            taken.Clear(); parties.Clear();
            Log("SO-10 FAILED, soldier tactics stopped for this match (native behavior goes on): " + e);
            Plugin.Log.LogWarning("[SO10] stopped: " + e.Message);
        }

        // A squad on foot that belongs to nobody else: never yours, never a crew.
        static bool Mine(Squad s)
        {
            return s != null && s.aiMembers.Count > 0 && s.Leader() != null && s != so.attackerSquad && !s.HasPlayerLeader() && s.squadVehicle == null && s.order != null
                && !s.aiMembers[0].modifier.dieOnMovementFail && !Theirs(s);
        }

        static bool Free(AiActorController ai)
        {
            var a = ai != null ? ai.actor : null;
            return a != null && !a.dead && !a.IsSeated() && !a.fallenOver && !a.parachuteDeployed && !a.IsSwimming() && !a.IsOnLadder() && !ai.IsEnteringVehicle()
                && !ai.isDefaultMovementOverridden && !ai.IsFollowingScriptedPath();
        }

        // ---------- borrowing a soldier's legs ----------
        static void Take(AiActorController ai, float until)
        {
            ai.OverrideDefaultMovement();
            taken[ai] = new Taken { Until = until };
        }

        static void Release(AiActorController ai)
        {
            taken.Remove(ai);
            if (ai == null || ai.actor == null) return;
            ai.ReleaseDefaultMovementOverride();
            if (ai.HasCover() && (!ai.InCover() || ai.squad == null || ai.squad.order == null || ai.squad.order.type != Order.OrderType.Defend)) ai.LeaveCover();
        }

        // For Revive: a soldier who only holds a position because of us may go and help a comrade.
        internal static bool Holds(AiActorController ai) { return ai != null && taken.ContainsKey(ai); }
        internal static void Lend(AiActorController ai) { if (Holds(ai)) Release(ai); }

        static void Expire(float t)
        {
            foreach (var kv in taken.ToList())
                if (kv.Key == null || kv.Key.actor == null || kv.Key.actor.dead || kv.Key.actor.IsSeated() || t >= kv.Value.Until) Release(kv.Key);
        }

        static bool Holding(Squad s) { Fight f; return fights.TryGetValue(s, out f) && f.Mode != AiMode.Push; }

        // Runs to a cover point of the map, or out of the enemy's sight behind whatever is there. False = nothing close.
        static bool ToCover(AiActorController ai, Vector3 threat, bool back, float until)
        {
            var from = ai.actor.Position();
            movedAt[ai] = Time.time;
            if (!back)
            {
                if (ai.InCover() && ai.HasCover()) { Take(ai, until); return true; }
                var c = CoverManager.instance.GetCoverPositionAgainstDirection(from, threat - from);
                if (c != null)
                {
                    ai.LeaveCover(); ai.CancelPath();
                    if (ai.EnterCover(c)) { covers++; Take(ai, until); return true; }
                }
            }
            if (searches >= 3) return false;
            searches++;
            var away = Flat(from - threat); away = away.sqrMagnitude < 0.01f ? Vector3.forward : away.normalized;
            var eye = threat + Vector3.up * 1.6f;
            Vector3 best = Vector3.zero; bool some = false, hidden = false;
            foreach (var o in M.Spots(back))
            {
                Vector3 q;
                float gap = So01Director.SnapWalkable(from + Turn(away, o[0]) * o[1], out q);
                if (gap < 0f || gap > 4f + o[1] * 0.4f || So01Director.Ground(q, from) < 2f) continue;
                if (Physics.Linecast(eye, q + Vector3.up * 1.1f, SightMask)) { best = q; hidden = true; break; }
                if (!some) { best = q; some = true; }
            }
            if (!hidden && !(back && some)) return false;       // nothing to hide behind: he crouches and fires (native)
            ai.LeaveCover(); ai.CancelPath();
            if (!ai.Goto(best)) return false;
            covers++;
            Take(ai, until);
            return true;
        }

        // Where the fire comes from, as far as this soldier knows.
        static bool Threat(AiActorController ai, out Vector3 p)
        {
            if (ai.HasSpottedTarget()) { p = ai.ExtrapolateLastSeenTargetPosition(0f); return true; }
            p = ai.actor.Position();
            if (!ai.IsTakingFire() || ai.takingFireDirection.sqrMagnitude < 0.0001f) return false;
            p += ai.takingFireDirection.normalized * 60f;
            return true;
        }

        // ---------- attack, hold, fall back ----------
        static Fight Of(Squad s)
        {
            Fight f;
            if (!fights.TryGetValue(s, out f)) fights[s] = f = new Fight { Start = s.members.Count, Alive = s.members.Count, Nerve = Rand(0.75f, 1.3f), Wedge = rng.NextDouble() < 0.5 };
            return f;
        }

        static void Combat(Squad s, float t)
        {
            var f = Of(s);
            int alive = s.members.Count;
            if (alive < f.Alive) f.LossAt = t;
            f.Alive = alive; f.Start = Math.Max(f.Start, alive);
            if (!s.isAlert) { if (f.Mode != AiMode.Push) Resume(s, f, t, false); return; }
            var type = s.order.type;
            bool moving = type == Order.OrderType.Attack || type == Order.OrderType.Move;
            if (moving && (s.IsInCombat() || s.AnyMemberHasSpottedTarget()))
            {
                var known = new HashSet<Actor>(); float hp = 0f; bool fire = false;
                foreach (var ai in s.aiMembers)
                {
                    if (ai.HasSpottedTarget()) known.Add(ai.target);
                    hp += ai.actor.health / Mathf.Max(1f, ai.actor.maxHealth);
                    fire |= ai.IsTakingFire();
                }
                int friends = 0; var at = s.Leader().actor.Position();
                foreach (var a in ActorManager.AliveActorsInRange(at, 50f)) if (a != null && a.team == s.team && a.controller.GetSquad() != s) friends++;
                float ratio = M.Ratio(alive, friends, hp / alive, known.Count, f.Nerve);
                var next = M.Decide(f.Mode, t - f.Since, alive, f.Start, fire, t - f.LossAt, ratio, t - f.BackAt);
                if (next != f.Mode)
                {
                    if (next == AiMode.Push) Resume(s, f, t, true);
                    else
                    {
                        f.Mode = next; f.Since = t;
                        if (next == AiMode.Back) { f.BackAt = t; backs++; foreach (var ai in s.aiMembers) if (taken.ContainsKey(ai)) Release(ai); } else holds++;
                        Log("squad " + s.number + (s.team == so.defendingTeam ? "" : " (friendly)") + (next == AiMode.Back ? " falls back: " : " takes cover: ") + alive + " of " + f.Start + " left, sees " + known.Count + ", strength " + ratio.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                    }
                }
                if (f.Mode != AiMode.Push)
                {
                    // Everyone who isn't placed yet, two a tick, so they don't all jump up in the same frame.
                    int n = 0; bool back = f.Mode == AiMode.Back;
                    float until = f.Since + (back ? M.BackTime : M.HoldWeak) + 1f;
                    foreach (var ai in s.aiMembers.ToList())
                    {
                        float m; Vector3 p;
                        if (n >= 2 || !Free(ai) || (movedAt.TryGetValue(ai, out m) && m >= f.Since) || !SquadThreat(s, ai, out p)) continue;
                        n++;
                        if (!ToCover(ai, p, back, until)) { ai.CancelPath(); Take(ai, Mathf.Min(until, t + 5f)); }   // stays low where he is
                    }
                    return;
                }
            }
            else if (f.Mode != AiMode.Push) Resume(s, f, t, false);
            // Single soldiers, also at a flag they defend.
            if (moving || type == Order.OrderType.Defend)
                foreach (var ai in s.aiMembers.ToList())
                {
                    if (!ai.IsTakingFire() || !Free(ai)) continue;
                    float m; if (!movedAt.TryGetValue(ai, out m)) m = -999f;
                    string what = M.Soldier(ai.actor.health / Mathf.Max(1f, ai.actor.maxHealth), true, ai.InCover() || ai.IsMovingToCover(), t - m, rng.NextDouble());
                    Vector3 p;
                    if (what == null) { if (t - m >= M.MoveAgain) movedAt[ai] = t - M.MoveAgain + 2f; continue; }   // decided to stay: asks himself again in 2 s
                    if (Threat(ai, out p)) ToCover(ai, p, what == "back", t + (what == "back" ? M.HurtSeconds : M.CoverSeconds));
                }
        }

        static bool SquadThreat(Squad s, AiActorController ai, out Vector3 p)
        {
            if (Threat(ai, out p)) return true;
            foreach (var x in s.aiMembers) if (x != ai && Threat(x, out p)) return true;
            return false;
        }

        // Back to the order. In a fight half of them stay a little longer and cover the others.
        static void Resume(Squad s, Fight f, float t, bool cover)
        {
            f.Mode = AiMode.Push; f.Since = t;
            var men = s.aiMembers.Where(ai => taken.ContainsKey(ai)).ToList();
            foreach (var ai in men) Release(ai);
            var type = s.order.type;
            if (type != Order.OrderType.Attack && type != Order.OrderType.Move) return;
            issue.Invoke(s, null);
            if (!cover || s.members.Count < 4) return;
            foreach (var ai in men.Where(ai => ai != s.Leader() && Free(ai)).Take(s.members.Count / 2)) { ai.CancelPath(); Take(ai, t + M.RearSeconds); }
        }

        // ---------- formations ----------
        static void Formation(Squad s, float t)
        {
            var f = Of(s);
            if (t < f.FormationAt || s.members.Count < 2) return;
            f.FormationAt = t + 5f;
            bool tight = CoverManager.instance.IsInCqcCell(s.Leader().actor.Position());
            int want = tight ? 1 : f.Wedge ? 2 : 3;
            if (want == f.Formed) return;
            f.Formed = want;
            int n = Math.Max(3, s.members.Count - 1);
            var shape = want == 1 ? M.Narrow(n) : want == 2 ? M.Wedge(n) : M.Staggered(n);
            s.SetCustomFormation(shape.Select(p => new Vector2(p[0], p[1])).ToArray());
            s.SetFormationSize(1f, 1f);                  // the shape is in meters
        }

        // ---------- searching ----------
        // One search step for a squad on foot. False = not ours to do, the caller sends the squad to one point as before.
        public static bool SearchStep(Squad s, Vector3 around, int step)
        {
            if (!Live || !Mine(s)) return false;
            try
            {
                Party p;
                float t = Time.time;
                bool fresh = !parties.TryGetValue(s, out p);
                if (fresh || step <= 0)
                {
                    if (fresh) parties[s] = p = new Party();
                    p.Line = M.UseLine(s.members.Count, CoverManager.instance.IsInCqcCell(around), rng.NextDouble());
                    // The way you were going when they last saw you, or where the shot seemed to come from. Otherwise a guess.
                    Vector3 h;
                    if (suspected.TryGetValue(s, out h)) suspected.Remove(s);
                    else h = ImAwareness.Heading != Vector3.zero && So01Director.Ground(ImAwareness.LastKnown, around) < ImAwarenessModel.Same ? ImAwareness.Heading : Turn(Vector3.forward, Rand(0f, 360f));
                    p.Heading = Flat(h).normalized;
                    p.Center = s.Leader().actor.Position();
                    if (p.Line) sweeps++; else spreads++;
                    Log("squad " + s.number + (p.Line ? " searches in a line" : " spreads out to search") + ", " + s.members.Count + " men");
                }
                var men = s.aiMembers.ToList(); int n = men.Count;
                var right = Vector3.Cross(Vector3.up, p.Heading);
                p.Goals.Clear();
                if (p.Line)
                {
                    var c = M.LineCenter(step, n * M.LineGap);
                    var to = Walkable(around + p.Heading * c[0] + right * c[1], around, 40f);
                    var way = Flat(to - p.Center); way = way.magnitude < 5f ? p.Heading : way.normalized;
                    var across = Vector3.Cross(Vector3.up, way);
                    men = men.OrderBy(ai => Vector3.Dot(ai.actor.Position() - to, across)).ToList();      // nobody has to cross over
                    for (int i = 0; i < n; i++) p.Goals[men[i]] = Walkable(to + across * M.LineOffset(i, n), to, 15f);
                    p.Center = to;
                }
                else
                    for (int i = 0; i < n; i++)
                    {
                        var o = M.Spread(i, n, step);
                        p.Goals[men[i]] = Walkable(around + Turn(p.Heading, o[0]) * o[1], around, 15f);
                    }
                // They run to the place, then walk and look.
                foreach (var ai in men) { if (!p.Sprint.ContainsKey(ai)) p.Sprint[ai] = ai.modifier.canSprint; if (step > 0) ai.modifier.canSprint = false; }
                var lead = s.Leader() as AiActorController; Vector3 g;
                if (lead == null || !p.Goals.TryGetValue(lead, out g)) g = around;
                var order = new Order(Order.OrderType.Move, null, null, enabled: true);
                order.SetOverrideTargetPosition(g);
                p.Order = order; p.LegAt = t;
                s.AssignOrder(order);
                s.Ungroup();                              // everyone walks his own way
                foreach (var ai in men) if (ai != lead) Walk(ai, p.Goals[ai]);
                return true;
            }
            catch (Exception e) { Stop(e); return false; }
        }

        static Vector3 Walkable(Vector3 p, Vector3 otherwise, float gap)
        {
            Vector3 q;
            float g = So01Director.SnapWalkable(p, out q);
            return g >= 0f && g < gap ? q : otherwise;
        }

        static void Walk(AiActorController ai, Vector3 to)
        {
            if (!Free(ai) || ai.IsTakingFire()) return;
            ai.LeaveCover(); ai.CancelPath(); ai.Goto(to);
        }

        static void Parties(float t)
        {
            foreach (var kv in parties.ToList())
            {
                var s = kv.Key; var p = kv.Value;
                if (s.members.Count == 0 || s.order != p.Order || s.AnyMemberHasSpottedTarget()) { End(s); continue; }
                if (t - p.LegAt < 1.5f) continue;
                foreach (var ai in s.aiMembers)              // a route that was refused or lost
                {
                    Vector3 g;
                    if (ai != s.Leader() && p.Goals.TryGetValue(ai, out g) && !ai.HasPath() && So01Director.Ground(ai.actor.Position(), g) > 5f && t - p.LegAt < 14f) { if (Free(ai) && !ai.IsTakingFire()) ai.Goto(g); }
                }
            }
        }

        static void End(Squad s)
        {
            Party p;
            if (!parties.TryGetValue(s, out p)) return;
            parties.Remove(s);
            if (s.members.Count == 0) return;
            s.Regroup();
            if (s.isAlert) foreach (var kv in p.Sprint) if (kv.Key != null && kv.Key.squad == s) kv.Key.modifier.canSprint = kv.Value;
        }

        // ---------- a comrade goes down ----------
        static void Down(Actor a, Actor killer)
        {
            if (a.team != so.defendingTeam || !So01Director.Bool(so, "gameIsRunning")) return;
            bool night = GameManager.GameParameters().nightMode;
            var body = a.CenterPosition();
            float t = Time.time;
            Vector3 dir = killer != null && killer.team != a.team ? Flat(killer.Position() - body) : Vector3.zero;
            if (dir.sqrMagnitude > 1f) dir = Turn(dir.normalized, Rand(-M.LookError, M.LookError)); else dir = Vector3.zero;
            var told = new HashSet<Squad>();
            foreach (var w in ActorManager.AliveActorsInRange(body, night ? M.WitnessNight : M.WitnessDay))
            {
                if (w == null || w == a || w.team != a.team || !w.aiControlled || w.fallenOver || (w.IsSeated() && w.seat.vehicle != null && w.seat.vehicle.IsAircraft())) continue;
                var ai = w.controller as AiActorController;
                if (ai == null || ai.squad == null || Theirs(ai.squad) || told.Contains(ai.squad)) continue;
                float last; if (mourned.TryGetValue(ai.squad, out last) && t - last < 20f) continue;
                var eye = w.CenterPosition() + Vector3.up * 0.5f; var to = body - eye;
                if (!M.Witness(to.magnitude, Vector3.Dot(to.normalized, ai.FacingDirection()), !Physics.Linecast(eye, body + Vector3.up * 0.3f, SightMask), night, Knife.Quietly(a))) continue;
                told.Add(ai.squad);
                fallen.Add(new Fallen { Witness = ai, Squad = ai.squad, Body = body, Spot = body + dir * M.LookToward, At = t + Rand(M.ReactMin, M.ReactMax) });
                if (dir != Vector3.zero) suspected[ai.squad] = dir;
            }
        }

        static void Witnesses(float t)
        {
            for (int i = fallen.Count - 1; i >= 0; i--)
            {
                var f = fallen[i];
                if (t < f.At) continue;
                if (f.Squad.members.Count == 0) { fallen.RemoveAt(i); continue; }
                if (f.Stage == 0)
                {
                    if (f.Witness == null || f.Witness.actor == null || f.Witness.actor.dead) { fallen.RemoveAt(i); continue; }   // he told nobody
                    if (Flashbang.Dazed(f.Witness.actor)) { f.At = t + 0.5f; continue; }                                            // not before he is himself again
                    mourned[f.Squad] = t;
                    bool knew = f.Squad.isAlert;
                    if (!knew) { alarms++; f.Witness.SetAlert(); Log("squad " + f.Squad.number + " saw a man go down and raises the alarm"); }
                    if (!f.Witness.HasSpottedTarget()) { f.Witness.LookAt(f.Spot); f.Witness.DisableAutoLookAround(1.5f); }
                    if (!knew && !saidDown) { saidDown = true; So04Encounters.Say("p eyes", "Someone saw him go down. They're coming to look."); }
                    f.Stage = 1; f.At = t + 3f;               // the game spreads the alarm inside the squad and gives its own orders first
                    continue;
                }
                fallen.RemoveAt(i);
                Vector3 q;
                var spot = So01Director.SnapWalkable(f.Spot, out q) >= 0f && So01Director.Ground(q, f.Spot) < 15f ? q : f.Body;
                bool patrol = false;
                if (!f.Squad.AnyMemberHasSpottedTarget())
                {
                    var p = so.activePatrols != null ? so.activePatrols.FirstOrDefault(x => x != null && x.squad == f.Squad) : null;
                    patrol = p != null && p.squad.squadVehicle == null && So07Threat.Investigate(p, spot);
                }
                ImAwareness.ManDown(f.Squad, f.Body, spot, !patrol);
            }
        }

        // ---------- gunners ----------
        static void Gunners(float t)
        {
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.dead || a.team != so.defendingTeam || !a.aiControlled || !a.IsSeated() || a.seat.vehicle == null || !a.seat.vehicle.isTurret || Flashbang.Dazed(a)) continue;      // deaf for now
                var ai = a.controller as AiActorController;
                if (ai == null) continue;
                Actor who = null; float near = 999f, sum = 0f; bool sure = false;
                foreach (var e in ActorManager.instance.actors)
                {
                    if (e == null || e.dead || e.team != so.attackingTeam || e.isIgnored || e.IsSeated()) continue;
                    float d = Vector3.Distance(e.Position(), a.Position());
                    if (d > 18f) continue;
                    float loud = M.Loudness(e.Velocity().magnitude, e.stance == Actor.Stance.Crouch, e.stance == Actor.Stance.Prone, !e.controller.OnGround());
                    if (d >= loud) continue;
                    bool clear = !Physics.Linecast(a.CenterPosition() + Vector3.up * 0.5f, e.CenterPosition(), SightMask);
                    float h = M.Heard(d, loud, clear);
                    if (h <= 0f) continue;
                    sum += h; sure |= clear;
                    if (d < near) { near = d; who = e; }
                }
                Ear x;
                if (!ears.TryGetValue(ai, out x)) { if (sum <= 0f) continue; ears[ai] = x = new Ear(); }
                x.Level = M.Ear(x.Level, sum);
                if (x.Looking && (ai.HasSpottedTarget() || ai.IsAlert() || x.Level < 0.3f)) { ai.CancelOverrideLookTarget(); x.Looking = false; }
                if (who == null) { if (x.Level <= 0f && !x.Looking) ears.Remove(ai); continue; }
                if (x.Level < M.EarLook) continue;
                if (!ai.IsAlert() && !x.Looking) { x.Looking = true; ai.SetOverrideLookTarget(who.transform); }
                if (x.Level < M.EarAlert || !sure) continue;
                if (!ai.IsAlert())
                {
                    heard++;
                    if (x.Looking) { ai.CancelOverrideLookTarget(); x.Looking = false; }
                    ai.SetAlert();
                    Log("a gunner heard somebody " + near.ToString("0") + " m away and raises the alarm");
                }
                Weapon gun = a.seat.activeWeapon != null ? a.seat.activeWeapon : a.activeWeapon;
                bool aims = gun == null || gun.CanAimAt(who.Position());
                if (aims || (ai.HasSpottedTarget() && near > 12f)) { x.LeaveAt = -1f; if (!ai.HasSpottedTarget()) { ai.LookAt(who.CenterPosition()); ai.DisableAutoLookAround(1f); } continue; }
                if (x.LeaveAt < 0f) { x.LeaveAt = t + Rand(0.5f, 1.2f); continue; }
                if (t < x.LeaveAt) continue;
                left++;
                ears.Remove(ai);
                ImGarrisons.StepDown(ai);
                ai.LookAt(who.CenterPosition()); ai.DisableAutoLookAround(1.5f);
                Log("a gunner left his gun: it can't point at the man " + near.ToString("0") + " m away");
            }
            foreach (var ai in ears.Keys.Where(ai => ai == null || ai.actor == null || ai.actor.dead || !ai.actor.IsSeated()).ToList())
            {
                if (ears[ai].Looking && ai != null) ai.CancelOverrideLookTarget();
                ears.Remove(ai);
            }
        }

        public static string Summary()
        {
            return so == null ? "" : "; tactics: alarms for a fallen man " + alarms + ", gunners who heard you " + heard + " (left the gun " + left + "), squads held " + holds + ", fell back " + backs + ", runs to cover " + covers
                + ", searches in a line " + sweeps + ", spread out " + spreads + (broken ? ", TACTICS STOPPED" : "");
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(Actor), "Die")]
            [HarmonyPostfix]
            static void After(Actor __instance, DamageInfo info, bool isSilentKill)
            {
                if (!Live || isSilentKill || !__instance.dead) return;
                try { Down(__instance, info.isSplashDamage || info.type == DamageInfo.DamageSourceType.Explosion ? null : info.sourceActor); } catch (Exception e) { Stop(e); }
            }

            // A squad that holds or falls back stays there: the game would call everyone out of cover every few seconds.
            [HarmonyPatch(typeof(Squad), "IssueMovePathSegment")]
            [HarmonyPrefix]
            static bool Stay(Squad __instance) { return !Live || !Holding(__instance); }

            // No strafing out in the open and no other cover while he is on his way.
            [HarmonyPatch(typeof(AiActorController), "AllowCombatOverrideMovement")]
            [HarmonyPostfix]
            static void Moves(AiActorController __instance, ref bool __result) { if (__result && taken.Count > 0 && taken.ContainsKey(__instance)) __result = false; }
        }
    }
}
