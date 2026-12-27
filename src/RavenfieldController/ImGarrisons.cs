// IM-02 garrisons on approach + calm gunners: runtime (single player, Enhanced only). Rules in ImGarrisonModel.cs.
//
// So01Director plans a post for every eligible flag at the mission start (a So01Director.Garrison without soldiers).
// Here a post is filled once a living squad member or your drone comes within 400 m: every position at least 150 m
// away and out of sight, one soldier per frame, through the same native recipe as before (So01Director.Guard). Posts
// near your insertion are filled before you take control. An unharmed, unaware post is taken away again beyond 550 m
// and its soldier objects are reused. A post that was wiped out stays empty.
//
// Calm gunners (IM-01 P1): an unaware soldier on the native PatrolBase order keeps asking for a walking route while he
// sits at a mounted gun. The game takes the gun for a stuck car and orders him out after about 19 s. The native movement
// override (AiActorController.OverrideDefaultMovement) stops exactly those route requests and AI exits. It is lifted when
// he leaves the gun for any other reason (killed, thrown off, gun destroyed).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ravenfield.SpecOps;
using UnityEngine;
using M = RavenfieldController.ImGarrisonModel;

namespace RavenfieldController
{
    internal static class ImGarrisons
    {
        const int SightMask = 1;            // level geometry only: your own vehicle or a bush that blocks the AI must not count as cover from your view

        static readonly HashSet<Actor> posted = new HashSet<Actor>();          // soldiers of posts (not in the patrol ledger)
        static readonly List<Actor> spare = new List<Actor>();                 // withdrawn soldiers, ready to be used again
        static readonly HashSet<AiActorController> held = new HashSet<AiActorController>();   // gunners under the movement override
        static readonly List<Vector3> eyes = new List<Vector3>();              // your squad's eyes, the camera and your drone
        static SpecOpsMode so;
        static int density, cap;
        static bool running;
        static float nextTick, nextGuns;
        static IEnumerator filling;
        static So01Director.Garrison fillingPost;
        static List<Actor> fresh = new List<Actor>();
        static int filled, withdrawn, reached, reachedOccupied, gunsPlanned, gunsManned;

        public static void Reset()
        {
            posted.Clear(); spare.Clear(); held.Clear(); eyes.Clear(); fresh.Clear();
            so = null; filling = null; fillingPost = null; running = false; nextTick = nextGuns = 0f;
            filled = withdrawn = reached = reachedOccupied = gunsPlanned = gunsManned = 0;
        }

        public static void Begin(SpecOpsMode mode, int dens, int defenderCap) { so = mode; density = dens; cap = defenderCap; }

        static void Write(string s) { So01Director.Write(s); }
        static string Stamp { get { return "[" + So01Director.Now() + "] "; } }
        static string N(float f) { return f.ToString("0", System.Globalization.CultureInfo.InvariantCulture); }

        public static bool IsPosted(Actor a) { return posted.Contains(a); }
        static int PostedAlive() { int n = 0; foreach (var a in posted) if (a != null && !a.dead) n++; return n; }

        // ---------- every frame, from So01Director.UpdateGarrisons ----------
        public static void Update()
        {
            if (so == null) return;
            if (filling != null)
            {
                if (!filling.MoveNext()) { filling = null; fillingPost = null; }
                return;
            }
            if (Time.time >= nextGuns) { nextGuns = Time.time + 0.5f; HoldGunners(); }
            if (Time.time < nextTick) return;
            nextTick = Time.time + 0.5f;
            running = So01Director.Bool(so, "gameIsRunning");
            Look();
            if (eyes.Count == 0) return;                 // everyone down: leave the map as it is
            So01Director.Garrison next = null; float best = float.MaxValue;
            foreach (var g in So01Director.garrisons)
            {
                if (g.Post == null || g.Cleared) continue;
                float d = Near(g.Spawn.transform.position);
                if (running && !g.Reached && d < M.ReachRange) Reach(g, d);
                if (g.Squad != null)
                {
                    if (g.Alive) TryWithdraw(g, d);
                    else { g.Cleared = true; Write(Stamp + "post " + g.Name + " wiped out: it stays empty"); }
                    continue;
                }
                if (d < best && Time.time >= g.NextTry && Allowed(g, d)) { best = d; next = g; }
            }
            if (next == null || So01Director.Stopped) return;
            string why;
            int n = M.Fit(next.Post.Bots, PostedAlive(), density, So01Director.DefendersCounted(so.defendingTeam), cap, out why);
            if (n == 0) { Hold(next, why); return; }
            fillingPost = next; fresh = new List<Actor>();
            filling = Fill(next, n);
        }

        // Partly created soldiers after an error (the director stops all generation and removes them).
        public static List<Actor> Unfinished() { return fillingPost != null && fillingPost.Squad == null ? fresh : new List<Actor>(); }

        static bool Allowed(So01Director.Garrison g, float d)
        {
            var why = M.FillProblem(d, d <= M.SpawnRange && d >= M.SpawnClear ? NativeNear(g.Spawn.transform.position) : 0, cap - So01Director.DefendersCounted(so.defendingTeam), g.Post.Bots, So08Convoy.Coming);
            if (why == null) return true;
            if (why != "far") Hold(g, why);
            return false;
        }

        // Try again in 2 s; each new reason is logged once.
        static void Hold(So01Director.Garrison g, string why)
        {
            g.NextTry = Time.time + 2f;
            string kind = why.Split('(')[0];
            if (g.HeldWhy == kind) return;
            g.HeldWhy = kind;
            Write(Stamp + "post " + g.Name + " not filled yet: " + why);
        }

        static int NativeNear(Vector3 flag)
        {
            int n = 0;
            foreach (var a in ActorManager.instance.actors)
                if (a != null && !a.dead && a.team == so.defendingTeam && !a.IsSeated() && !posted.Contains(a) && So01Director.Ground(a.Position(), flag) <= M.NativeNear) n++;
            return n;
        }

        // ---------- distance and sight ----------
        static void Look()
        {
            eyes.Clear();
            if (!running) { eyes.Add(so.attackerSpawnPosition); return; }     // not deployed yet: only the distance counts
            if (so.attackerActors == null) return;
            foreach (var a in so.attackerActors) if (a != null && !a.dead) eyes.Add(a.CenterPosition() + Vector3.up * 0.5f);
            if (eyes.Count == 0) return;
            var drone = So05Drones.PlayerDrone; if (drone != null) eyes.Add(drone.position);
            var cam = Camera.main; if (cam != null) eyes.Add(cam.transform.position);
        }

        static float Near(Vector3 p)
        {
            float d = float.MaxValue;
            foreach (var e in eyes) d = Mathf.Min(d, So01Director.Ground(e, p));
            return d;
        }

        // Head or feet visible from any eye.
        static bool Seen(Vector3 p)
        {
            if (!running) return false;
            foreach (var e in eyes)
                if (!Physics.Linecast(e, p + Vector3.up * 1.7f, SightMask) || !Physics.Linecast(e, p + Vector3.up * 0.4f, SightMask)) return true;
            return false;
        }

        static bool Place(SpawnPoint sp, out Vector3 at)
        {
            at = Vector3.zero; bool some = false;
            for (int i = 0; i < 8; i++)
            {
                var p = sp.RandomPatrolPosition();
                if (So01Director.Ground(p, so.attackerSpawnPosition) < So01ProbeModel.InsertionClear || Near(p) < M.SpawnClear || Seen(p)) continue;
                at = p; some = true;
                float gap = So01Director.GapAt(p);
                if (gap >= 0f && gap <= So01ProbeModel.NavmeshTolerance) return true;
            }
            return some;
        }

        // ---------- filling ----------
        static IEnumerator Fill(So01Director.Garrison g, int n)
        {
            var spots = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                Look();
                Vector3 p;
                if (Place(g.Spawn, out p)) spots.Add(p);
                yield return null;
            }
            int least = Math.Min(2, g.Post.Bots);
            if (spots.Count < least) { Hold(g, "no hidden position at the flag"); yield break; }
            var far = So01Director.FarPrimaries(so.defendingTeam);
            foreach (var p in spots)
            {
                if (So01Director.DefendersCounted(so.defendingTeam) >= cap) break;   // someone else used the room meanwhile
                Look();
                if (Near(p) < M.SpawnClear || Seen(p)) continue;                  // you moved in the last few frames
                string role = g.Post.Roles[fresh.Count];
                Actor a = null;
                // Only our own withdrawn soldiers are reused. The native pool also hands out dead objective guards.
                if (role != "marksman") { a = spare.LastOrDefault(x => x != null && x.dead); if (a != null) spare.Remove(a); }
                if (a == null) a = ActorManager.instance.CreateAIActor(so.defendingTeam);
                fresh.Add(a);
                So01Director.Guard(a, role, p, far, g);
                yield return null;
            }
            if (fresh.Count == 0) { Hold(g, "no hidden position at the flag"); yield break; }
            g.Squad = So01Director.Post(fresh, g.Spawn);
            g.Actors = fresh;
            g.Gunners.Clear(); g.GunTries.Clear();
            foreach (var a in fresh) { posted.Add(a); So01Director.Own(a); }
            filled++; g.Fills++; g.HeldWhy = null; g.FarSince = -1f;
            for (int i = 0; i < fresh.Count; i++) if (g.Post.Roles[i] == "gunner") g.Gunners.Add(fresh[i]);
            ImAwareness.Arrived(g.Squad, g.Spawn.transform.position);
            Look();
            int seated = 0; foreach (var a in g.Gunners) if (Man(g, a)) seated++;
            Write(Stamp + "post " + g.Name + " filled" + (g.Fills > 1 ? " again" : "") + ": " + fresh.Count + " of " + g.Post.Bots + " (" + g.Post.Size + "), " + N(Near(g.Spawn.transform.position)) + " m from you"
                + ", gunners " + seated + " of " + g.Post.Gunners + " seated" + (g.Marksman != null ? ", " + g.MarksmanRole : "")
                + ", under a roof " + fresh.Count(a => Physics.Raycast(a.Position() + Vector3.up, Vector3.up, 12f, 2232321))
                + ". Posts alive " + PostedAlive() + ", defenders alive " + So01Director.DefendersAlive(so.defendingTeam));
        }

        // ---------- guns ----------
        // Seats a gunner directly when neither he nor the gun can be seen, otherwise he walks. True = seated now.
        static bool Man(So01Director.Garrison g, Actor a)
        {
            var ai = a.controller as AiActorController;
            var guns = new List<Vehicle>(); var types = new List<int>(); var dist = new List<float>();
            foreach (var ts in g.Spawn.turretSpawners)
            {
                if (ts == null) continue;
                var v = ts.GetActiveTurret();
                if (v == null || v.dead || v.seats.Count == 0 || v.seats[0] == null || v.seats[0].IsOccupied() || v.AllSeatsReserved() || guns.Contains(v)) continue;
                guns.Add(v); types.Add((int)ts.typeToSpawn); dist.Add(Vector3.Distance(v.transform.position, a.Position()));
            }
            int tries; g.GunTries.TryGetValue(a, out tries); g.GunTries[a] = tries + 1; g.NextCalmGun = Time.time + M.GunRetrySeconds;
            foreach (int i in M.GunOrder(types, dist))
            {
                var v = guns[i];
                bool hidden = Near(v.transform.position) >= M.SpawnClear && !Seen(v.transform.position) && !Seen(a.Position());
                if (!hidden && dist[i] > M.GunWalk) continue;
                ai.GotoAndEnterVehicle(v);                      // reserves the seat, also for the direct way
                if (!hidden) return false;
                if (a.EnterSeat(v.seats[0], kickOutOccupant: false)) { HoldAt(ai); return true; }
                ai.LeaveVehicle();                              // gives the reservation back
            }
            return false;
        }

        static bool AtGun(Actor a) { return a != null && !a.dead && a.IsSeated() && a.seat.vehicle != null && a.seat.vehicle.isTurret; }

        static void HoldAt(AiActorController ai)
        {
            ai.OverrideDefaultMovement();
            ai.CancelPath(isMovementOverride: true);
            held.Add(ai);
        }

        static void Release(AiActorController ai)
        {
            held.Remove(ai);
            if (ai == null) return;
            ai.ReleaseDefaultMovementOverride();
            ai.LeaveVehicle();                                  // clears the gun as his target and its seat reservation
        }

        // SO-10: somebody is behind him and the gun can't turn there. He gets up, and nobody is sent back to it for a while.
        internal static void StepDown(AiActorController ai)
        {
            Release(ai);
            foreach (var g in So01Director.garrisons)
                if (g.Actors.Contains(ai.actor)) { g.NextGunCheck = Time.time + 25f; g.NextCalmGun = Time.time + 25f; }
        }

        // Twice a second: hold everyone who sits at a gun, release everyone who no longer does, and send calm gunners again.
        static void HoldGunners()
        {
            foreach (var ai in held.ToList())
            {
                if (ai == null) { held.Remove(ai); continue; }
                if (!AtGun(ai.actor)) Release(ai);
                else if (ai.HasPath()) ai.CancelPath(isMovementOverride: true);     // a route that was still being computed
            }
            foreach (var g in So01Director.garrisons)
            {
                if (g.Squad == null) continue;
                foreach (var a in g.Actors)
                {
                    if (!AtGun(a)) continue;
                    var ai = a.controller as AiActorController;
                    if (!held.Contains(ai)) HoldAt(ai);
                }
                if (g.Alerted || g.Squad.isAlert || g.Post == null || Time.time < g.NextCalmGun) continue;
                foreach (var a in g.Gunners)
                {
                    if (a == null || a.dead || a.IsSeated()) continue;
                    ((AiActorController)a.controller).LeaveVehicle();                // he didn't make it: give the seat back
                    int tries; g.GunTries.TryGetValue(a, out tries);
                    if (tries < M.GunTries && eyes.Count > 0) Man(g, a);
                }
            }
        }

        // ---------- taking a post away ----------
        static void TryWithdraw(So01Director.Garrison g, float d)
        {
            bool hurt = g.Actors.Any(a => a == null || a.dead || a.health < a.maxHealth);
            bool far = d >= M.WithdrawRange && !g.Keep && !g.Alerted && !hurt;       // cheap checks first
            if (far) foreach (var a in g.Actors) d = Mathf.Min(d, Near(a.Position()));
            var why = M.WithdrawProblem(g.Keep, g.Alerted || g.Squad.isAlert, hurt, d, far && g.Actors.Any(a => Seen(a.Position())));
            if (why != null) { g.FarSince = -1f; return; }
            if (g.FarSince < 0f) g.FarSince = Time.time;
            if (Time.time - g.FarSince < M.WithdrawSeconds) return;
            foreach (var a in g.Actors)
            {
                var ai = a.controller as AiActorController;
                if (held.Contains(ai)) Release(ai); else ai.LeaveVehicle();
                a.KillSilently();
                posted.Remove(a);
                if (a != g.Marksman) spare.Add(a);
            }
            int n = g.Actors.Count;
            g.Squad = null; g.Actors = new List<Actor>(); g.Observer = g.Marksman = g.Gunner = null; g.MarksmanRole = "";
            g.Gunners.Clear(); g.GunTries.Clear(); g.FarSince = -1f; g.NextTry = Time.time + 2f;
            So07Threat.Forget(g);
            withdrawn++;
            Write(Stamp + "post " + g.Name + " taken away (" + n + " soldiers, " + N(d) + " m from you, unaware and out of sight). Posts alive " + PostedAlive());
        }

        // ---------- what the test run reads ----------
        static void Reach(So01Director.Garrison g, float d)
        {
            g.Reached = true; reached++;
            int there = g.Actors.Count(a => a != null && !a.dead), guns = g.Actors.Count(AtGun);
            if (g.Squad != null)
            {
                reachedOccupied++;
                if (!g.Alerted) { gunsPlanned += g.Post.Gunners; gunsManned += Math.Min(guns, g.Post.Gunners); }
            }
            Write(Stamp + "REACHED " + g.Name + " (" + N(d) + " m): " + (g.Squad == null ? "empty, " + (g.HeldWhy ?? "no try yet") : there + " of " + g.Post.Bots + " alive, gunners " + guns + " of " + g.Post.Gunners + (g.Alerted ? ", already alerted" : ", unaware")));
        }

        public static string Summary()
        {
            if (so == null) return "";
            return "; posts filled " + filled + ", taken away " + withdrawn + ", flags reached " + reached + " (occupied " + reachedOccupied + "), calm gunners when reached " + gunsManned + " of " + gunsPlanned;
        }
    }
}
