// IM-03 regional awareness: runtime (single player, Enhanced only). Rules in ImAwarenessModel.cs.
//
// One look over the defenders every half second replaces the three trackers SO-04, SO-05 and SO-06 each ran. It makes
// contacts from what soldiers really see (native AiActorController.HasSpottedTarget), enemy observation drones and your
// loud shots (native Actor.IsHighlighted). Nothing here reads your position except those three, and a shot only gives an
// area. A contact is reported to squads within 250 m after 5 to 10 s, one step far:
//   - foot patrols go and search there (So07Threat.Investigate),
//   - unaware garrisons and objective guards get suspicious for 45 s: they see farther and two of them walk toward it.
//     The squad stays unalert, so stealth victory is not touched.
// An alerted garrison that loses you looks around its own flag after 20 s and stands down after 120 s.
using System;
using System.Collections.Generic;
using System.Linq;
using Ravenfield.SpecOps;
using UnityEngine;
using M = RavenfieldController.ImAwarenessModel;

namespace RavenfieldController
{
    internal static class ImAwareness
    {
        class Know { public Vector3 Pos; public float At = -999f; public bool Own; }
        class Suspicion { public float Until; public float NextWalk; public Vector3 Spot; public List<AiActorController> Boosted = new List<AiActorController>(); }

        static readonly ImContacts contacts = new ImContacts();
        static readonly Dictionary<Squad, Know> know = new Dictionary<Squad, Know>();
        static readonly Dictionary<Squad, Suspicion> suspicious = new Dictionary<Squad, Suspicion>();
        static readonly HashSet<Squad> seeing = new HashSet<Squad>();
        static SpecOpsMode so;
        static System.Random rng;
        static bool broken;
        static float nextTick;
        static int reports, reached, stoodDown;
        static bool airSaid;

        public static void Reset()
        {
            contacts.Clear(); know.Clear(); suspicious.Clear(); seeing.Clear();
            so = null; broken = false; nextTick = 0f; airSaid = false; reports = reached = stoodDown = 0;
            SpottedNow = HasLastKnown = false; LastSeen = -999f; LastKnown = Heading = Vector3.zero;
        }

        public static void Begin(SpecOpsMode mode, int seed) { so = mode; rng = new System.Random(seed ^ 0x1303); }

        // ---------- what everyone else reads ----------
        public static bool SpottedNow { get; private set; }            // some defender has your team in sight right now
        public static bool HasLastKnown { get; private set; }
        public static Vector3 LastKnown { get; private set; }          // the contact the response forces go for
        public static float LastSeen { get; private set; }             // when it was last confirmed (-999 = never)
        public static Vector3 Heading { get; private set; }            // which way you were moving when you were last seen (zero = you stood)
        public static HashSet<Squad> Seeing { get { return seeing; } } // squads with your team in sight right now

        // What one squad knows: its own sighting, or a report that reached it.
        public static bool Knows(Squad s, out Vector3 pos, out float at)
        {
            Know k;
            if (s != null && know.TryGetValue(s, out k)) { pos = k.Pos; at = k.At; return true; }
            pos = Vector3.zero; at = -999f; return false;
        }

        static float[] F(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static Vector3 V(float[] f) { return new Vector3(f[0], f[1], f[2]); }
        static void Log(string s) { So01Director.Write("[" + So01Director.Now() + "] " + s); }

        // ---------- twice a second, before SO-04 to SO-07 ----------
        public static void Update()
        {
            if (so == null || broken || Time.time < nextTick) return;
            nextTick = Time.time + M.Tick;
            try
            {
                if (!So01Director.Bool(so, "gameIsRunning")) return;
                float t = Time.time;
                Scan(t);
                Noise(t);
                contacts.Step(t, () => M.DelayMin + (float)rng.NextDouble() * (M.DelayMax - M.DelayMin));
                foreach (var r in contacts.Due(t)) Deliver(r, t);
                Publish(t);
                Suspicions(t);
                foreach (var s in know.Keys.Where(s => s.members.Count == 0).ToList()) know.Remove(s);
            }
            catch (Exception e)
            {
                broken = true; SpottedNow = false; seeing.Clear();
                Log("IM-03 FAILED, awareness stopped for this match (native reactions go on): " + e);
                Plugin.Log.LogWarning("[IM03] stopped: " + e.Message);
            }
        }

        static void Learn(Squad s, Vector3 pos, float at, bool own)
        {
            Know k;
            if (!know.TryGetValue(s, out k)) know[s] = k = new Know();
            if (at < k.At) return;
            k.Pos = pos; k.At = at; k.Own = own;
        }

        static void Scan(float t)
        {
            seeing.Clear(); SpottedNow = false;
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.dead || a.team != so.defendingTeam || !a.aiControlled) continue;
                var ai = a.controller as AiActorController;
                if (ai == null || ai.target == null || ai.target.team != so.attackingTeam || !ai.HasSpottedTarget()) continue;
                var at = ai.ExtrapolateLastSeenTargetPosition(0f);
                SpottedNow = true;
                var v = ai.target.Velocity(); v.y = 0f; Heading = v.magnitude > 1.5f ? v.normalized : Vector3.zero;
                bool air = a.IsSeated() && a.seat.vehicle != null && a.seat.vehicle.IsAircraft();
                contacts.Sense(F(at), t, air ? "helicopter" : "sight");
                if (air && !airSaid) { airSaid = true; So04Encounters.Say("p eyes", "That helicopter has seen you. Get out of its sight and move."); }
                if (ai.squad == null) continue;
                seeing.Add(ai.squad);
                Learn(ai.squad, at, t, true);
            }
        }

        static void Noise(float t)
        {
            if (so.attackerActors == null) return;
            foreach (var a in so.attackerActors)
            {
                if (a == null || a.dead || !a.IsHighlighted()) continue;
                contacts.Sense(F(Blur(a.Position())), t, "noise");
            }
        }

        // SO-05: an enemy observation drone has watched you long enough.
        public static void DroneSighting(Vector3 at)
        {
            if (so == null || broken) return;
            contacts.Sense(F(at), Time.time, "drone");
            Publish(Time.time);
        }

        // SO-05: the drone saw something for a second. Only a rough place.
        public static void Glimpse(Vector3 at)
        {
            if (so == null || broken) return;
            contacts.Sense(F(Blur(at)), Time.time, "noise");
        }

        static Vector3 Blur(Vector3 p)
        {
            float ang = (float)(rng.NextDouble() * Math.PI * 2), r = (float)rng.NextDouble() * M.NoiseBlur;
            return p + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
        }

        static void Publish(float t)
        {
            var c = contacts.Primary(t);
            if (c == null) return;                       // the old place stays readable; LastSeen tells how old it is
            HasLastKnown = true; LastKnown = V(c.Pos); LastSeen = Mathf.Max(LastSeen, c.SeenAt);
        }

        // ---------- reports ----------
        static void Deliver(ImReport r, float t)
        {
            reports++;
            var at = V(r.Pos);
            bool search = So07Threat.Searching && !So01Director.Bool(so, "exfiltrationSpawned");
            var who = new List<string>();
            foreach (var s in ActorManager.GetSquadsOnTeam(so.defendingTeam).ToList())
            {
                if (s == null || s.members.Count == 0 || s.squadVehicle != null || s.Leader() == null) continue;
                float d = So01Director.Ground(s.Leader().actor.Position(), at);
                if (d > M.Reach) continue;
                Know k; know.TryGetValue(s, out k);
                var patrol = so.activePatrols != null ? so.activePatrols.FirstOrDefault(p => p != null && p.squad == s) : null;
                bool guards = s.order != null && s.order.type == Order.OrderType.PatrolBase;
                string what = M.Reaction(d, s.isAlert, k != null && k.Own && t - k.At < M.GuardLose, r.Confirmed, patrol != null, guards, search);
                if (r.Confirmed) Learn(s, at, r.SeenAt, false);
                if (what == "search" && So07Threat.Investigate(patrol, at)) who.Add("patrol " + d.ToString("0") + " m searches");
                else if (what == "suspicious") { Suspect(s, at, t); who.Add((s.order.source != null ? s.order.source.shortName : "guards") + " " + d.ToString("0") + " m suspicious"); }
            }
            // IM-04: seen from the air with nobody around: the nearest free foot patrol is sent.
            if (r.Air && r.Confirmed && search && who.Count == 0)
                foreach (var p in so.activePatrols.Where(p => p != null && p.squad != null && p.squad.members.Count > 0 && p.squad.squadVehicle == null && !p.squad.isAlert)
                    .OrderBy(p => So01Director.Ground(p.squad.Leader().actor.Position(), at)).ToList())
                {
                    float d = So01Director.Ground(p.squad.Leader().actor.Position(), at);
                    if (d > M.AirReach) break;
                    if (!So07Threat.Investigate(p, at)) continue;
                    Learn(p.squad, at, r.SeenAt, false);
                    who.Add("patrol " + d.ToString("0") + " m sent by the " + r.Contact.Source);
                    break;
                }
            reached += who.Count;
            Log((r.Confirmed ? r.Contact.ToString() : "contact " + r.Contact.Id + " (only heard or glimpsed)") + " reported: " + (who.Count == 0 ? "nobody new within " + M.Reach + " m" : string.Join(", ", who.ToArray())));
        }

        // IM-02: soldiers who appear at a flag near a live contact have heard about it.
        public static void Arrived(Squad s, Vector3 flag)
        {
            if (so == null || broken) return;
            var c = contacts.Near(F(flag), M.Reach, Time.time, M.LifeConfirmed);
            if (c != null) Suspect(s, V(c.Pos), Time.time);
        }

        // SO-10: a squad saw one of its men go down. They know the body, not you: nearby squads hear about it like about a
        // shot, and guards at a flag send two men to look (patrols search by themselves, send = false).
        public static void ManDown(Squad s, Vector3 body, Vector3 spot, bool send)
        {
            if (so == null || broken || s.members.Count == 0) return;
            float t = Time.time;
            contacts.Sense(F(body), t, "noise");
            Know k;
            if (!know.TryGetValue(s, out k) || t - k.At > M.GuardLose) Learn(s, spot, t, false);
            var g = s.order != null && s.order.type == Order.OrderType.Defend ? s.order.target : null;
            if (!send || g == null || s.AnyMemberHasSpottedTarget() || s.IsTakingFire()) return;
            Send(s, spot, ai => V(M.Leash(F(g.transform.position), F(spot))));
        }

        public static bool IsSuspicious(Squad s) { return s != null && suspicious.ContainsKey(s); }     // tag color (Markers)

        // ---------- suspicious guards ----------
        static void Suspect(Squad s, Vector3 at, float t)
        {
            Suspicion x;
            if (!suspicious.TryGetValue(s, out x))
            {
                suspicious[s] = x = new Suspicion { NextWalk = t };
                foreach (var ai in s.aiMembers) { ai.modifier.maxDetectionDistance *= M.SuspectSight; x.Boosted.Add(ai); }
            }
            x.Until = t + M.SuspectSeconds; x.Spot = at;      // NextWalk stays: no second order for news about the same thing
        }

        static void Suspicions(float t)
        {
            foreach (var kv in suspicious.ToList())
            {
                var s = kv.Key; var x = kv.Value;
                if (s.members.Count == 0) { suspicious.Remove(s); continue; }
                if (s.isAlert || t >= x.Until)
                {
                    // An alert sets its own detection distance; only a calm squad gets the normal one back.
                    if (!s.isAlert) foreach (var ai in x.Boosted) if (ai != null && ai.squad == s) ai.modifier.maxDetectionDistance /= M.SuspectSight;
                    suspicious.Remove(s);
                    continue;
                }
                if (t < x.NextWalk) continue;
                x.NextWalk = t + 15f;                    // the native patrol order takes over again when they arrive
                var home = s.order != null && s.order.target != null ? s.order.target.transform.position : s.Leader().actor.Position();
                Send(s, x.Spot, ai => V(M.Leash(F(home), M.LookFrom(F(ai.actor.Position()), F(x.Spot)))));
            }
        }

        // Two men walk; gunners, observers at a gun and anyone the game moves itself stay.
        static int Send(Squad s, Vector3 toward, Func<AiActorController, Vector3> where)
        {
            int n = 0;
            foreach (var ai in s.aiMembers.Where(ai => ai != null && ai.actor != null && !ai.actor.dead && !ai.actor.IsSeated() && !ai.isDefaultMovementOverridden && !ai.IsEnteringVehicle())
                .OrderBy(ai => So01Director.Ground(ai.actor.Position(), toward)).Take(M.SuspectPair).ToList())
            {
                Vector3 q;
                float gap = So01Director.SnapWalkable(where(ai), out q);
                if (gap < 0f || gap > 15f) continue;
                if (ai.HasCover()) ai.LeaveCover();
                ai.CancelPath();
                if (ai.Goto(q)) n++;
            }
            return n;
        }

        // ---------- alerted garrisons (every frame from So01Director, cheap until something is due) ----------
        public static void Garrison(So01Director.Garrison g)
        {
            if (so == null || broken || !So07Threat.Searching || !g.Alerted || Time.time < g.NextLook) return;
            float t = Time.time;
            g.NextLook = t + 1f;
            Vector3 pos; float at;
            bool known = Knows(g.Squad, out pos, out at);
            if (g.Squad.aiMembers.Any(ai => ai != null && ai.actor != null && !ai.actor.dead && ai.IsTakingFire())) g.FightAt = t;
            string what = M.Guard(t - Mathf.Max(at, Mathf.Max(g.AlertAt, g.FightAt)), false);
            if (what == "fight") { g.LookStep = -1; return; }
            if (what == "search")
            {
                if (!known) return;                      // alerted by a shot nobody could place: they hold the flag
                if (g.LookStep < 0) { g.LookStep = 0; g.LookTurn = (float)(rng.NextDouble() * 6.28); Log("garrison " + g.Name + " lost you: two men look around the flag"); }
                g.NextLook = t + So07ThreatModel.SearchStep;
                int step = g.LookStep++;
                Send(g.Squad, pos, ai => V(M.Leash(F(g.Spawn.transform.position), F(So07Threat.SearchPoint(pos, step, g.LookTurn)))));
                return;
            }
            if (So01Director.Bool(so, "exfiltrationSpawned")) return;     // nobody relaxes during the extraction
            So01Director.Calm(g);
            stoodDown++;
            Log("garrison " + g.Name + " stood down after " + M.GuardCalm + " s without contact");
        }

        public static string Summary()
        {
            return so == null ? "" : "; contacts reported " + reports + ", squads reached " + reached + ", garrisons stood down " + stoodDown + (broken ? ", AWARENESS STOPPED" : "");
        }
    }
}
