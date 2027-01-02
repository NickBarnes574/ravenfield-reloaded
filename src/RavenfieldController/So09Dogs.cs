// SO-09 attack dogs and handlers: runtime (single player, Enhanced Spec Ops only). Rules in So09DogModel.cs, the dog's body and
// movement in So09DogMesh.cs, Nick's request at the top of the model.
//
//   - a dog team is a small native squad (handler + 1 or 2 soldiers) from an unused flag out of sight, plus one or two dogs.
//     Nobody else gives these soldiers orders: Owns(squad) tells SO-07 / SO-10 to leave them alone.
//   - the team walks to where the enemy last saw you. From there the dog looks for a track on the ground: the places your
//     team really walked in the last minutes (So09DogModel.ScentTrail). It never reads where you are now.
//   - when it notices someone it stops, barks (your warning), reports the place (ImAwareness, like an enemy drone does) and
//     attacks. The soldiers get the native search and destroy order.
//   - the game has no animals. The dog walks on the native infantry navmesh (PathfindingManager.RequestPath) and is a native
//     Destructible, so bullets, explosions and hit markers work as on any prop. Knives and kicks reach it through the
//     two small patches below. The game's AI can't aim at an animal: your squad's hits are rolled, as against drones.
//   - handlers on duty (Watch): soldiers the mission already has, one of a foot patrol or of an objective's guards, with a dog.
//     Their squad stays with whoever commands it. The dog growls before it is sure, then the squad is alerted.
// A failure removes the dogs and stops SO-09 for the match; the soldiers go on with native AI.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;
using M = RavenfieldController.So09DogModel;

namespace RavenfieldController
{
    internal static class So09Dogs
    {
        const int Level = 4194305;                 // level geometry + terrain (native exfil mask)
        const int Sight = Level | (1 << 23);       // + smoke

        class Dog
        {
            public GameObject Go; public Transform[] Bones; public Destructible Hull; public float HullSeen; public AudioSource Audio;
            public DogState State = DogState.Heel; public float Since;
            public Actor Lead; public Squad Pack; public int Side = 1;          // its handler, and the squad he belongs to
            public bool Watch; public SpecOpsPatrol Patrol; public float Hunch, NextFollow;    // on duty from the start; Patrol = null for guards
            public bool Led { get { return Lives(Lead) && Lead.controller != null && Lead.controller.GetSquad() == Pack; } }   // the game reuses the dead: the same object can be somebody else
            public Vector3 Pos, Vel, Up = Vector3.up; public float Yaw;
            public List<Vector3> Path; public int At, Ask; public float NextPath; public Vector3 PathTo; public bool Asked;
            public Vector3 Goal; public float Speed;
            public Actor Target; public float BiteAt = -999f, BiteStart = -999f, NextVoice, Reached; public bool Bitten; public Vector3 From;
            public ScentTrail.Mark Mark; public int Step; public float Turn, StepEnd; public bool Waiting; public float WaitFrom, NextLook;
            public DogMove Move; public float Cycle, Blend = 1f;
            public readonly DogPose Now = new DogPose(), Old = new DogPose(), Shown = new DogPose();
            public bool Dead { get { return State == DogState.Dead; } }
        }

        static SpecOpsMode so; static So01Settings set; static System.Random rng;
        static bool active, broken;
        static readonly List<Dog> dogs = new List<Dog>();
        static List<Actor> soldiers = new List<Actor>();
        static Squad squad; static SpawnPoint home;
        static readonly ScentTrail trail = new ScentTrail();
        static So01Ledger ledger;
        static float contact, lastTeam, rolledFor, nextScent, nextTick, nextOrder, nextSquadFire, searchNext;
        static int used, misses, bites, killed, found, searchStep;
        static bool hunting, plain, atHome, said, warned;
        static float huntAt, searchTurn, stuckAt; static Vector3 ordered, stuckPos;
        static int watch, watchMade; static float watchFrom, nextWatch;

        static Actor Handler;                                  // of the tracking team
        static IEnumerable<Dog> Trackers { get { return dogs.Where(d => !d.Watch); } }
        // Everyone who leads a dog (his look: RoleGear).
        public static IEnumerable<Actor> Handlers()
        {
            if (Handler != null) yield return Handler;
            foreach (var d in dogs) if (d.Watch && d.Lead != null && (d.Led || d.Lead.dead)) yield return d.Lead;
        }
        // Squads the search, spread and formation code must not touch.
        public static bool Owns(Squad s) { return s != null && s == squad; }
        // A living team on your trail counts like any alert enemy squad (native stealth rule).
        public static bool Alert { get { return active && !broken && !atHome && soldiers.Any(Lives); } }

        static bool Lives(Actor a) { return a != null && !a.dead; }
        static void Log(string s) { So01Director.Write("[" + So01Director.Now() + "] " + s); }
        static float Ground(Vector3 a, Vector3 b) { return So01Director.Ground(a, b); }

        public static void Reset()
        {
            foreach (var d in dogs) if (d.Go != null) UnityEngine.Object.Destroy(d.Go);
            dogs.Clear(); soldiers = new List<Actor>(); squad = null; home = null; Handler = null; trail.Clear(); ledger = null;
            so = null; set = null; active = broken = false;
            contact = 0f; lastTeam = -9999f; rolledFor = -999f; nextScent = nextTick = nextOrder = nextSquadFire = searchNext = 0f;
            used = misses = bites = killed = found = searchStep = 0; hunting = plain = atHome = said = warned = false;
            stuckAt = 0f; watch = watchMade = 0; watchFrom = -1f; nextWatch = 0f;
        }

        public static void Begin(SpecOpsMode mode, So01Settings s, int seed)
        {
            if (mode == null || s == null || !s.Enhanced || !s.Dogs && !s.DogWatch) return;
            so = mode; set = s; rng = new System.Random(seed ^ 0x909); active = true;
            ledger = new So01Ledger { Budget = M.Teams[s.Density] * M.Soldiers[s.Density] };
            watch = s.DogWatch ? M.WatchDogs(s.Density, So01Director.Bool(mode, "tinyMap"), rng.NextDouble) : 0;
            Log("SO-09 handlers on duty: " + watch + "; tracking teams: " + (s.Dogs ? "up to " + M.Teams[s.Density] + ", " + M.Soldiers[s.Density] + " soldiers and " + M.Dogs[s.Density] + " dog(s) each" : "none, not a main threat of this mission"));
        }

        public static void Update(SpecOpsMode mode)
        {
            if (!active || broken || mode != so) return;
            try
            {
                if (!So01Director.Bool(so, "gameIsRunning")) return;
                float t = Time.time, dt = Time.deltaTime;
                if (dt <= 0f) return;
                if (t >= nextScent) { nextScent = t + 0.5f; Scent(t); }
                if (t >= nextTick) { nextTick = t + 0.5f; if (ImAwareness.SpottedNow) contact += 0.5f; OnDuty(t); Decide(t); Team(t); }
                foreach (var d in dogs) Step(d, t, dt);
                if (t >= nextSquadFire) { nextSquadFire = t + M.SquadTick; SquadFire(); }
                for (int i = dogs.Count - 1; i >= 0; i--)
                    if (dogs[i].Dead && t - dogs[i].Since > 90f) { if (dogs[i].Go != null) UnityEngine.Object.Destroy(dogs[i].Go); dogs.RemoveAt(i); }
            }
            catch (Exception e)
            {
                broken = true;
                foreach (var d in dogs) if (d.Go != null) UnityEngine.Object.Destroy(d.Go);
                dogs.Clear();
                Log("SO-09 FAILED, dogs stopped for this match (their soldiers stay with native AI): " + e);
                Plugin.Log.LogWarning("[SO09] stopped: " + e.Message);
            }
        }

        public static string Summary() { return !active ? "" : "; dog handlers on duty " + watchMade + " of " + watch + ", dog teams " + used + ", found someone " + found + ", bites " + bites + ", dogs killed " + killed + (broken ? ", DOGS STOPPED" : ""); }

        // ---------- the trail your team leaves ----------
        static void Scent(float t)
        {
            if (so.attackerActors == null) return;
            foreach (var a in so.attackerActors)
            {
                if (!Lives(a) || a.IsSeated() || a.parachuteDeployed || a.IsSwimming()) continue;
                var p = a.Position();
                if (!WaterLevel.IsInWater(p + Vector3.up * 0.15f)) trail.Walk(p.x, p.y, p.z, t);
            }
        }

        // ---------- does a team come? ----------
        static void Decide(float t)
        {
            float seen = ImAwareness.LastSeen;
            bool alive = soldiers.Any(Lives) || Trackers.Any(d => !d.Dead);
            if (M.Problem(set.Dogs, set.Density, used, alive, contact, t - seen, t - lastTeam, So01Director.Bool(so, "exfiltrationSpawned"), seen <= rolledFor) != null) return;
            rolledFor = seen;
            float chance = Mathf.Min(1f, M.ChanceNow(set.Density, misses) + So11Threats.DogBonus);
            if (rng.NextDouble() >= chance) { misses++; Log("dog team: not this time (chance " + (chance * 100f).ToString("0") + "%, contact " + contact.ToString("0") + " s)"); return; }
            Create(t);
        }

        static void Create(float t)
        {
            var last = ImAwareness.LastKnown; string why;
            var from = So04Encounters.PickFlag(last, M.SpawnMin, M.SpawnMax, null, out why, true);
            if (from == null) { misses++; Log("skip dog team: " + why); return; }
            var at = So04Encounters.FlagPositions(from, M.Soldiers[set.Density]);
            if (at == null) { misses++; Log("skip dog team: " + from.shortName + " has no spawn position on the infantry navmesh"); return; }
            why = ledger.Admit(at.Count, So01Director.DefendersCounted(so.defendingTeam), So01ProbeModel.CapSingle);
            if (why != null) { misses++; Log("skip dog team: " + why); return; }
            string note;
            soldiers = So04Encounters.Bots(at, true, false, false, out note);
            ledger.Record(soldiers.Count);
            Handler = soldiers[0]; home = from;
            squad = new Squad(soldiers, home, new Order(Order.OrderType.Defend, home, home, enabled: true), null, 0f);
            squad.allowRequestNewOrders = false;
            squad.SetAlert();
            used++; misses = 0; contact = 0f; lastTeam = t; hunting = plain = atHome = said = false; searchStep = 0;
            Send(last); nextOrder = t + 3f; stuckAt = t; stuckPos = at[0];
            for (int i = 0; i < M.Dogs[set.Density]; i++) dogs.Add(Spawn(at[0] + Quaternion.Euler(0f, 140f * i, 0f) * Vector3.right * 1.3f, t, Handler, squad, i % 2 == 0 ? 1 : -1));
            Log("DOG TEAM " + used + " from " + from.shortName + " (" + Ground(from.transform.position, last).ToString("0") + " m from the last known position): " + soldiers.Count + " soldiers, " + M.Dogs[set.Density] + " dog(s), scent marks " + trail.Count);
            So04Encounters.Say("p eyes", "They're bringing a tracking dog. Cross water or take a vehicle to break your trail, and listen for barking.");
        }

        // ---------- the soldiers ----------
        static void Send(Vector3 p)
        {
            var o = new Order(Order.OrderType.Move, null, null, enabled: true);
            o.SetOverrideTargetPosition(p);
            squad.AssignOrder(o); ordered = p;
        }

        static void Hunt(float t)
        {
            hunting = true; huntAt = t; atHome = false;
            var o = new Order(Order.OrderType.Attack, null, null, enabled: true);
            o.targetSquad = so.attackerSquad;
            foreach (var ai in squad.aiMembers) { ai.modifier.canSprint = true; ai.modifier.maxDetectionDistance = SpecOpsMode.ALERT_DETECTION_DISTANCE; ai.DeactivateSlowTargetDetection(); }
            squad.AssignOrder(o); squad.SetAlert();
        }

        static void Team(float t)
        {
            if (squad == null || !soldiers.Any(Lives) || squad.members.Count == 0) return;
            var lead = Trackers.FirstOrDefault(d => !d.Dead);
            if (hunting)
            {
                // The native attack order always knows where you are: once nobody sees you, back to the dog's nose.
                if (t - Mathf.Max(ImAwareness.LastSeen, huntAt) < So07ThreatModel.LoseSight) return;
                if (Trackers.Any(d => d.State == DogState.Alert || d.State == DogState.Attack || d.State == DogState.Bay)) return;
                hunting = false; plain = false; nextOrder = searchNext = 0f;
                Log("dog team lost you" + (lead != null ? ": the dog picks up the trail" : ""));
                stuckAt = t;
                if (lead != null) foreach (var d in Trackers) if (!d.Dead && Lives(Handler)) StartCast(d, t, ImAwareness.LastKnown);
            }
            if (squad.AnyMemberHasSpottedTarget()) { Hunt(t); return; }
            if (lead != null && Lives(Handler) && lead.State != DogState.Guard && !plain)
            {
                // Standing around on the way to you: no way there. In 0.85.20.67 a team sat on a ship at sea for the whole mission.
                if (lead.State != DogState.Heel || Ground(Handler.Position(), stuckPos) > M.StuckMove || Ground(Handler.Position(), ordered) < 25f) { stuckAt = t; stuckPos = Handler.Position(); }
                else if (t - stuckAt > M.StuckSeconds) { GiveUp(t, "the dog team can't get to you from " + home.shortName); return; }
                if (t < nextOrder) return;
                nextOrder = t + 2.5f;
                if (lead.State == DogState.Heel) { if (Ground(ordered, ImAwareness.LastKnown) > ImAwarenessModel.Same) Send(ImAwareness.LastKnown); return; }   // seen somewhere else on the way
                if (Ground(ordered, lead.Pos) > 5f) Send(lead.Pos);
                return;
            }
            // No nose any more: a normal search, then they stay at their flag.
            if (atHome || t < searchNext) return;
            if (!plain) { plain = true; searchStep = 0; searchTurn = (float)(rng.NextDouble() * 6.28); }
            if (searchStep >= So07ThreatModel.SearchSteps)
            {
                atHome = true;
                squad.AssignOrder(new Order(Order.OrderType.Defend, home, home, enabled: true));
                squad.SetNotAlert(limitSpeed: true);
                foreach (var d in Trackers) if (!d.Dead && Lives(Handler)) Set(d, DogState.Heel, t);
                Log("dog team gave up: back to " + home.shortName);
                return;
            }
            searchNext = t + So07ThreatModel.SearchStep;
            Send(So07Threat.SearchPoint(ImAwareness.LastKnown, searchStep++, searchTurn));
        }

        // ---------- one dog ----------
        static void Set(Dog d, DogState s, float t) { if (d.State == s) return; d.State = s; d.Since = t; d.NextPath = 0f; d.Waiting = false; }

        static void StartCast(Dog d, float t, Vector3 around)
        {
            Set(d, DogState.Cast, t);
            d.From = around; d.Step = 0; d.Turn = (float)(rng.NextDouble() * 6.28); d.StepEnd = t + M.CastSeconds * 2f; d.Goal = around; d.Target = null;
            d.Mark = new ScentTrail.Mark { At = -999f };
        }

        static void Step(Dog d, float t, float dt)
        {
            if (d.Go == null) { d.State = DogState.Dead; d.Since = -999f; return; }
            if (!d.Dead) Hull(d, t);
            if (d.Dead) { Animate(d, DogMove.Dead, t, dt); return; }
            bool led = d.Led;
            if (led && d.State == DogState.Guard) Set(d, DogState.Heel, t);        // his friends got him back on his feet
            if (!led && (d.State == DogState.Heel || d.State == DogState.Cast || d.State == DogState.Track)) { Set(d, DogState.Guard, t); d.Goal = d.Lead != null && d.Lead.dead ? d.Lead.Position() : d.Pos; Log("the handler is dead: the dog stays with the body"); }
            var move = DogMove.Stand; float speed = 0f;
            switch (d.State)
            {
                case DogState.Heel:
                    var by = d.Lead.Position() + d.Lead.transform.right * 1.3f * d.Side;
                    float off = Ground(d.Pos, by);
                    d.Goal = by; speed = off > 0.6f ? Mathf.Clamp(off * 1.6f, 0.8f, M.HeelSpeed) : 0f;
                    if (d.Watch ? OnWatch(d, t, dt, ref speed, ref move) : Look(d, t)) return;
                    if (!d.Watch && !atHome && !hunting && !plain && (Ground(d.Pos, ImAwareness.LastKnown) < 25f || Sniffs(d, t) || t - d.Since > 20f && squad.OrderIsDone())) StartCast(d, t, Ground(d.Pos, ImAwareness.LastKnown) < 60f ? ImAwareness.LastKnown : d.Pos);
                    break;
                case DogState.Cast:
                case DogState.Track:
                    if (Look(d, t)) return;
                    Nose(d, t);
                    if (d.State == DogState.Heel) break;
                    if (d.Watch && !So07Threat.IsSearching(d.Patrol)) { Set(d, DogState.Heel, t); break; }      // they see you, or gave up
                    if (d.Watch && t >= d.NextFollow) { d.NextFollow = t + 2.5f; So07Threat.FollowDog(d.Patrol, d.Pos); }
                    float ahead = Ground(d.Pos, d.Lead.Position());
                    bool waits = M.Waits(d.Waiting, ahead);
                    if (waits && !d.Waiting) d.WaitFrom = t;
                    if (waits) { d.StepEnd += dt; if (t - d.WaitFrom > M.WaitMax) { if (d.Watch) Leash(d, t, "the handler can't follow the dog"); else GiveUp(t, "the handler can't follow the dog"); return; } }
                    d.Waiting = waits;
                    speed = d.Waiting ? 0f : d.State == DogState.Track ? M.TrackSpeed : M.WalkSpeed * 1.4f;
                    if (d.Waiting) move = DogMove.Sit;
                    break;
                case DogState.Alert:
                    Face(d, d.Target != null ? d.Target.Position() : d.Goal, dt); move = DogMove.Bark; Voice(d, M.Sound.Bark, t, 0.42f);
                    if (t - d.Since > M.AlertSeconds) { Set(d, DogState.Attack, t); d.Reached = t; d.From = d.Pos; }
                    break;
                case DogState.Attack: speed = Attack(d, t, dt, ref move); break;
                case DogState.Bay: move = Bay(d, t, dt); break;
                case DogState.Guard:
                    float gap = Ground(d.Pos, d.Goal);
                    if (Look(d, t)) return;
                    speed = gap > 2f ? M.TrackSpeed : 0f; if (speed == 0f) move = DogMove.Sit;
                    break;
            }
            Walk(d, speed, t, dt);
            float v = new Vector3(d.Vel.x, 0f, d.Vel.z).magnitude;
            if (v > 0.15f && move != DogMove.Bite) move = (d.State == DogState.Cast || d.State == DogState.Track) && v < 4f ? DogMove.Sniff : DogAnim.Gait(v);
            Animate(d, move, t, dt);
        }

        // No trail: the soldiers search like any other squad, the dog walks beside its handler and still notices people.
        static void GiveUp(float t, string why)
        {
            Log(why + ": the team searches without a trail");
            plain = true; searchStep = 0; searchNext = 0f; searchTurn = (float)(rng.NextDouble() * 6.28);
            foreach (var d in Trackers) if (d.State == DogState.Cast || d.State == DogState.Track) Set(d, DogState.Heel, t);
        }

        // ---------- handlers on duty ----------
        // A soldier the mission already has gets a dog, out of your sight. Patrols first, then an objective's guards, in turn.
        static void OnDuty(float t)
        {
            if (watchFrom < 0f) watchFrom = t;
            if (watchMade >= watch || t < nextWatch) return;
            nextWatch = t + 3f;
            if (t - watchFrom > M.WatchSetup) { Log("handlers on duty: " + watchMade + " of " + watch + ", no more soldiers for the rest"); nextWatch = float.MaxValue; return; }
            if (So01Director.Bool(so, "exfiltrationSpawned")) return;
            var walks = new List<KeyValuePair<Squad, SpecOpsPatrol>>(); var guards = new List<KeyValuePair<Squad, SpecOpsPatrol>>();
            foreach (var p in so.activePatrols) if (p != null && p.squad != null && p.type == PathfindingBox.Type.Infantry && p.squad.squadVehicle == null) walks.Add(new KeyValuePair<Squad, SpecOpsPatrol>(p.squad, p));
            foreach (var c in so.activeScenarios) if (c != null && c.squad != null) guards.Add(new KeyValuePair<Squad, SpecOpsPatrol>(c.squad, null));
            // The other kind only after a minute, when this one has nobody (a map without foot patrols).
            var first = watchMade % 2 == 0 ? walks : guards; var second = first == walks ? guards : walks;
            if (Assign(first, t)) return;
            if (t - watchFrom > 60f) Assign(second, t);
        }

        static bool Assign(List<KeyValuePair<Squad, SpecOpsPatrol>> from, float t)
        {
            foreach (var kv in from.OrderBy(x => rng.Next()).ToList())
            {
                var s = kv.Key;
                if (s.members.Count < 2 || s.isAlert || dogs.Any(d => d.Pack == s)) continue;
                var at = s.Leader().actor.Position();
                if (so.attackerActors.Any(a => Lives(a) && Ground(a.Position(), at) < M.WatchClear) || So04Encounters.Seen(at)) continue;
                // Not the leader (he sets the pace), not the officer, nobody at a gun.
                var who = s.aiMembers.Where(ai => ai != null && Lives(ai.actor) && ai != s.Leader() && !ai.actor.IsSeated() && !ai.actor.fallenOver && !RoleGear.HasRadioPack(ai.actor)).Select(ai => ai.actor).LastOrDefault();
                if (who == null || So04Encounters.Seen(who.Position())) continue;
                var d0 = Spawn(who.Position() + who.transform.right * 1.3f, t, who, s, 1);
                d0.Watch = true; d0.Patrol = kv.Value; dogs.Add(d0); watchMade++;
                Log("HANDLER ON DUTY " + watchMade + ": " + who.name + (kv.Value != null ? " in a foot patrol" : " guards " + (s.order != null && s.order.target != null ? s.order.target.shortName : "an objective")) + ", " + Ground(who.Position(), LocalPlayer.actor != null ? LocalPlayer.actor.Position() : at).ToString("0") + " m from you");
                return true;
            }
            return false;
        }

        // A dog on duty beside its handler. Calm: it needs a moment, stands still and growls, that is your warning. Alert: like
        // every other dog, and it takes up a trail when its patrol searches. True = it found someone.
        static bool OnWatch(Dog d, float t, float dt, ref float speed, ref DogMove move)
        {
            if (!warned && LocalPlayer.actor != null && !LocalPlayer.actor.dead && Ground(d.Pos, LocalPlayer.actor.Position()) < M.WatchHeard)
            {
                warned = true;
                So04Encounters.Say("p eyes", "They have a dog handler near you. Keep well away from the dog, or lie still. It growls before it barks.");
            }
            if (d.Pack.isAlert)
            {
                d.Hunch = 0f;
                if (Look(d, t)) return true;
                ScentTrail.Mark m;
                if (d.Patrol != null && !ImAwareness.SpottedNow && So07Threat.IsSearching(d.Patrol) && trail.Freshest(d.Pos.x, d.Pos.y, d.Pos.z, t, d.Mark.At, out m)) { Nose(d, t); d.NextFollow = 0f; }
                return false;
            }
            if (t >= d.NextLook)
            {
                d.NextLook = t + 0.2f;
                Actor best = null; float bd = M.WatchSight;
                foreach (var a in so.attackerActors)
                {
                    if (!Lives(a)) continue;
                    float dist = Vector3.Distance(d.Pos, a.Position());
                    if (dist < bd && M.WatchNotices(dist, !Physics.Linecast(d.Pos + Vector3.up * 0.7f, a.CenterPosition(), Sight), a.stance == Actor.Stance.Prone)) { best = a; bd = dist; }
                }
                d.Target = best;
                d.Hunch = best != null ? d.Hunch + 0.2f / M.WatchNeed(bd) : Mathf.Max(0f, d.Hunch - 0.1f);
                if (d.Hunch >= 1f) { d.Hunch = 0f; Found(d, best, t); return true; }
            }
            if (d.Hunch > 0.15f && d.Target != null) { speed = 0f; move = DogMove.Stand; Face(d, d.Target.Position(), dt); Voice(d, M.Sound.Growl, t, 1.6f); }
            return false;
        }

        // Back beside its handler.
        static void Leash(Dog d, float t, string why)
        {
            Log(why + ": the patrol searches on without it");
            Set(d, DogState.Heel, t);
        }

        static bool Sniffs(Dog d, float t) { ScentTrail.Mark m; return trail.Freshest(d.Pos.x, d.Pos.y, d.Pos.z, t, -999f, out m); }

        static void Nose(Dog d, float t)
        {
            ScentTrail.Mark m;
            if (trail.Freshest(d.Pos.x, d.Pos.y, d.Pos.z, t, d.Mark.At, out m))
            {
                bool first = d.State != DogState.Track;
                d.Mark = m; d.Goal = new Vector3(m.X, m.Y, m.Z); d.StepEnd = t + M.CastSeconds;
                if (!first) return;
                Set(d, DogState.Track, t);
                Log((d.Watch ? "a patrol's dog" : "the dog") + " found your trail, " + (t - m.At).ToString("0") + " s old");
                if (!said) { said = true; So04Encounters.Say("p eyes", "The dog has your scent. They're following your tracks."); }
                return;
            }
            if (d.State == DogState.Track)
            {
                if (Ground(d.Pos, d.Goal) > 2.5f && t < d.StepEnd) return;
                // Water, a vehicle or an old trail: look around the place where it ends.
                Log("the trail ended " + (t - d.Mark.At).ToString("0") + " s behind you");
                if (d.Watch) { Set(d, DogState.Heel, t); return; }            // the patrol searches around this place
                float at = d.Mark.At; StartCast(d, t, d.Pos); d.Mark = new ScentTrail.Mark { At = at };
            }
            if (!d.Waiting && (Ground(d.Pos, d.Goal) < 3f || t > d.StepEnd))
            {
                if (++d.Step >= M.CastPoints) { GiveUp(t, "the dog finds no trail"); return; }
                d.StepEnd = t + M.CastSeconds; d.Goal = So07Threat.SearchPoint(d.From, d.Step, d.Turn);
            }
        }

        static Actor Nearest(Vector3 from, float range, bool needNotice)
        {
            Actor best = null; float bd = range;
            foreach (var a in so.attackerActors)
            {
                if (!Lives(a)) continue;
                float dist = Vector3.Distance(from, a.Position());
                if (dist >= bd) continue;
                if (needNotice && !M.Notices(dist, dist <= M.SightRange && !Physics.Linecast(from + Vector3.up * 0.7f, a.CenterPosition(), Sight))) continue;
                best = a; bd = dist;
            }
            return best;
        }

        // It sees or smells someone: stop, bark, tell everyone, then attack.
        static bool Look(Dog d, float t)
        {
            if (t < d.NextLook) return false;
            d.NextLook = t + 0.2f;
            var a = Nearest(d.Pos, M.SightRange, true);
            if (a == null) return false;
            Found(d, a, t);
            return true;
        }

        static void Found(Dog d, Actor a, float t)
        {
            found++;
            d.Target = a; d.Vel = Vector3.zero; Set(d, DogState.Alert, t); d.NextVoice = 0f;
            Log("the dog found " + (a == LocalPlayer.actor ? "you" : a.name) + " at " + Vector3.Distance(d.Pos, a.Position()).ToString("0") + " m");
            ImAwareness.DroneSighting(a.Position());
            if (d.Watch)
            {
                // His squad reacts like to any other find: a patrol goes there, guards take their positions.
                if (d.Led && d.Pack.members.Count > 0 && !So07Threat.Investigate(d.Patrol, a.Position()) && !d.Pack.isAlert) d.Pack.SetAlert();
                return;
            }
            if (squad != null && squad.members.Count > 0 && soldiers.Any(Lives)) Hunt(t);
            foreach (var o in Trackers) if (o != d && (o.State == DogState.Heel || o.State == DogState.Cast || o.State == DogState.Track)) { o.Target = a; Set(o, DogState.Alert, t); }
        }

        static float Attack(Dog d, float t, float dt, ref DogMove move)
        {
            if (!Lives(d.Target)) { d.Target = Nearest(d.Pos, 30f, true); if (d.Target == null) { Lost(d, t, "nobody left near it"); return 0f; } d.Reached = t; }
            var p = d.Target.Position();
            float flat = Ground(d.Pos, p), high = Mathf.Abs(p.y - d.Pos.y);
            if (t - d.Reached > M.ChaseMax || Ground(d.Pos, d.From) > M.ChaseLeash) { Lost(d, t, "couldn't catch " + (d.Target == LocalPlayer.actor ? "you" : d.Target.name)); return 0f; }
            float left = d.Path != null && d.Path.Count > 0 && !d.Asked && Ground(d.PathTo, p) < 2f ? Ground(d.Path[d.Path.Count - 1], p) : 0f;
            if (M.OutOfReach(d.Target.IsSeated(), d.Target.IsSwimming(), flat, high, left) && flat < 25f) { Set(d, DogState.Bay, t); return 0f; }
            d.Goal = p;
            Voice(d, M.Sound.Growl, t, 1.5f);
            // A bite: it crouches for a third of a second and then jumps. Get out of its way or shoot.
            if (t - d.BiteStart < M.BiteWind * 2f)
            {
                move = DogMove.Bite; Face(d, p, dt);
                if (!d.Bitten && t - d.BiteStart >= M.BiteWind) { d.Bitten = true; if (flat <= M.BiteReach && high < 1.9f) Bite(d, t); }
                return 0f;
            }
            if (flat <= M.BiteRange && high < 1.9f)
            {
                if (t - d.BiteAt >= M.BiteEvery) { d.BiteAt = d.BiteStart = t; d.Bitten = false; move = DogMove.Bite; }
                Face(d, p, dt); return 0f;
            }
            return M.RunSpeed;
        }

        static void Bite(Dog d, float t)
        {
            var info = new DamageInfo(DamageInfo.DamageSourceType.Melee, d.Led ? d.Lead : null, null);
            info.healthDamage = M.BiteDamage; info.balanceDamage = M.BiteBalance;
            info.point = d.Target.CenterPosition(); info.direction = d.Go.transform.forward; info.impactForce = d.Go.transform.forward * 60f;
            if (!d.Target.Damage(info)) return;
            bites++; d.Reached = t;
            if (d.Target.dead) Log("a dog killed " + (d.Target == LocalPlayer.actor ? "you" : d.Target.name));
        }

        static DogMove Bay(Dog d, float t, float dt)
        {
            if (!Lives(d.Target) || t - d.Reached > M.ChaseMax || Vector3.Distance(d.Pos, d.Target.Position()) > 45f) { Lost(d, t, "can't reach anyone"); return DogMove.Stand; }
            Face(d, d.Target.Position(), dt);
            Voice(d, M.Sound.Bark, t, 0.55f);
            if (t - d.Since > M.BayEvery)
            {
                // Only what it can see or smell: a dog barking at an empty wall tells nobody anything.
                float dist = Vector3.Distance(d.Pos, d.Target.Position());
                if (M.Notices(dist, !Physics.Linecast(d.Pos + Vector3.up * 0.7f, d.Target.CenterPosition(), Sight))) ImAwareness.DroneSighting(d.Target.Position());
                Set(d, DogState.Attack, t);              // try the way again
            }
            return DogMove.Bark;
        }

        static void Lost(Dog d, float t, string why)
        {
            Log("the dog gives up the chase: " + why);
            if (!d.Led) { Set(d, DogState.Guard, t); d.Goal = d.Lead != null && d.Lead.dead ? d.Lead.Position() : d.Pos; }
            else if (d.Watch) Set(d, DogState.Heel, t);
            else StartCast(d, t, d.Pos);
        }

        // ---------- moving ----------
        static void Face(Dog d, Vector3 p, float dt)
        {
            var v = p - d.Pos; if (v.x * v.x + v.z * v.z < 0.01f) return;
            d.Yaw = Mathf.MoveTowardsAngle(d.Yaw, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 420f * dt);
        }

        static void Walk(Dog d, float speed, float t, float dt)
        {
            var want = Vector3.zero;
            if (speed > 0f)
            {
                // A new way when the goal moved, not more often than the pathfinder likes.
                if (t >= d.NextPath && (d.Path == null || Ground(d.PathTo, d.Goal) > 1.2f || d.At >= d.Path.Count && Ground(d.Pos, d.Goal) > 2f)) Ask(d, t);
                while (d.Path != null && d.At < d.Path.Count && Ground(d.Pos, d.Path[d.At]) < 0.45f + speed * 0.05f) d.At++;
                Vector3 next = d.Path != null && d.At < d.Path.Count ? d.Path[d.At] : Ground(d.Pos, d.Goal) < 5f ? d.Goal : d.Pos;
                var v = next - d.Pos; v.y = 0f;
                if (v.magnitude > 0.05f)
                {
                    float yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, off = Mathf.Abs(Mathf.DeltaAngle(d.Yaw, yaw));
                    d.Yaw = Mathf.MoveTowardsAngle(d.Yaw, yaw, (speed > 5f ? 460f : 300f) * dt);
                    want = v.normalized * speed * Mathf.Clamp(1.2f - off / 120f, 0.25f, 1f);
                }
            }
            d.Vel = Vector3.MoveTowards(d.Vel, want, M.Grip * (speed > 0f ? 1f : 2f) * dt);
            var pos = d.Pos + d.Vel * dt;
            // Two dogs don't stand in each other.
            foreach (var o in dogs) if (o != d && !o.Dead) { var a = pos - o.Pos; a.y = 0f; float m = a.magnitude; if (m < 0.8f && m > 0.01f) pos += a / m * (0.8f - m) * Mathf.Min(1f, dt * 6f); }
            RaycastHit h; var up = Vector3.up;
            if (Physics.Raycast(pos + Vector3.up * 1.1f, Vector3.down, out h, 6f, Level, QueryTriggerInteraction.Ignore)) { pos.y = Mathf.MoveTowards(d.Pos.y, h.point.y, 9f * dt); if (Mathf.Abs(pos.y - h.point.y) > 1.2f) pos.y = h.point.y; if (h.normal.y > 0.5f) up = h.normal; }
            d.Pos = pos; d.Up = Vector3.Slerp(d.Up, up, Mathf.Min(1f, dt * 8f));
            var ahead = Vector3.ProjectOnPlane(Quaternion.Euler(0f, d.Yaw, 0f) * Vector3.forward, d.Up);
            d.Go.transform.position = pos;
            if (ahead.sqrMagnitude > 0.001f) d.Go.transform.rotation = Quaternion.LookRotation(ahead, Vector3.Lerp(Vector3.up, d.Up, 0.5f));
        }

        static void Ask(Dog d, float t)
        {
            d.NextPath = t + (d.State == DogState.Attack ? 0.45f : 1f);
            Vector3 a, b;
            if (So01Director.SnapWalkable(d.Pos, out a) < 0f || So01Director.SnapWalkable(d.Goal, out b) < 0f) return;
            int ask = ++d.Ask; var to = d.Goal; d.Asked = true;
            PathfindingManager.RequestPath(a, b, PathfindingBox.Type.Infantry, (path, error) =>
            {
                if (ask != d.Ask) return;
                d.Asked = false; d.PathTo = to;
                if (error || path == null || path.Count == 0) { d.Path = null; return; }
                d.Path = new List<Vector3>(path); d.At = path.Count > 1 ? 1 : 0;
            });
        }

        // ---------- hurt and killed ----------
        static void Hull(Dog d, float t)
        {
            foreach (var v in ActorManager.instance.vehicles)
            {
                if (v == null || v.dead || v.rigidbody == null || (v.transform.position - d.Pos).sqrMagnitude > 100f) continue;
                float hit = M.Rammed(v.rigidbody.velocity.magnitude);
                if (hit <= 0f || !v.GetComponentsInChildren<Collider>().Any(c => c != null && c.enabled && !c.isTrigger && (!(c is MeshCollider) || ((MeshCollider)c).convex) && (c.ClosestPoint(d.Pos + Vector3.up * 0.5f) - d.Pos - Vector3.up * 0.5f).sqrMagnitude < 0.2f)) continue;
                Hurt(d, hit, v.Driver(), DamageInfo.DamageSourceType.VehicleRam);
                break;
            }
            if (d.Hull.health < d.HullSeen - 0.01f)
            {
                d.HullSeen = d.Hull.health;
                var src = d.Hull.lastDamageEvent.sourceActor;
                if (d.Hull.health > 0f)
                {
                    Play(d, M.Sound.Yelp);
                    if (d.State != DogState.Attack && d.State != DogState.Bay && Lives(src) && src.team == so.attackingTeam && Vector3.Distance(src.Position(), d.Pos) < 60f)
                    { d.Target = src; Set(d, DogState.Alert, t); ImAwareness.Glimpse(src.Position()); }
                }
            }
            if (d.Hull.health > 0f && !d.Hull.isDead) return;
            killed++; Play(d, M.Sound.Yelp); Set(d, DogState.Dead, t); d.Vel = Vector3.zero;
            foreach (var c in d.Go.GetComponents<Collider>()) c.enabled = false;
            var by = d.Hull.lastDamageEvent.sourceActor;
            Log("DOG DOWN (by " + (by == null ? "something" : by == LocalPlayer.actor ? "you" : by.name) + ")");
            // The others know roughly where that came from.
            if (Lives(by) && by.team == so.attackingTeam && (d.Pack.aiMembers.Any(ai => ai != null && Lives(ai.actor) && Vector3.Distance(ai.actor.Position(), d.Pos) < 60f))) ImAwareness.Glimpse(by.Position());
        }

        static void Hurt(Dog d, float amount, Actor src, DamageInfo.DamageSourceType type)
        {
            if (d.Dead || d.Hull == null || d.Hull.isDead) return;
            var info = new DamageInfo(type, src, null);
            info.healthDamage = amount; info.point = d.Pos + Vector3.up * 0.5f; info.direction = d.Go.transform.forward;
            d.Hull.Damage(info);
        }

        static readonly Dictionary<AiActorController, float> looking = new Dictionary<AiActorController, float>();
        static void SquadFire()
        {
            float t = Time.time;
            foreach (var k in looking.Where(x => x.Key == null || t >= x.Value).Select(x => x.Key).ToList()) { try { if (k != null) k.CancelOverrideLookTarget(); } catch { } looking.Remove(k); }
            foreach (var d in dogs)
            {
                if (d.Dead) continue;
                bool attacks = d.State == DogState.Alert || d.State == DogState.Attack || d.State == DogState.Bay;
                foreach (var a in so.attackerActors)
                {
                    if (d.Hull.isDead) break;
                    if (!Lives(a) || !a.aiControlled || a.IsSeated() || a.fallenOver) continue;
                    var ai = a.controller as AiActorController;
                    if (ai == null || ai.HasSpottedTarget()) continue;                    // busy with a soldier
                    // Told to hold fire, or not noticed yet: they only defend themselves.
                    if (!attacks && ai.squad != null && (!ai.squad.isAlert || ai.squad.engagementRule != Squad.EngagementRule.FireAtWill)) continue;
                    float dist = Vector3.Distance(a.Position(), d.Pos), p = M.SquadHit(dist, attacks);
                    if (p <= 0f || Physics.Linecast(a.CenterPosition() + Vector3.up * 0.4f, d.Pos + Vector3.up * 0.5f, Sight)) continue;
                    if (!looking.ContainsKey(ai)) { try { ai.SetOverrideLookTarget(d.Go.transform); } catch { } }
                    looking[ai] = t + 1.5f;
                    if (rng.NextDouble() < p * M.SquadTick) Hurt(d, M.SquadDamage, a, DamageInfo.DamageSourceType.Projectile);
                }
            }
        }

        // ---------- the body ----------
        static readonly int[] Paint = { 0xB07E48, 0x7E5630, 0x1E1B19, 0xD2B68A, 0x0C0C0D, 0xB85A5A, 0x120C08, 0x4A4E33, 0x23262A, 0, 0 };   // DogPaint order; fur, not UI: no design tokens
        static Material material; static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        static readonly Dictionary<M.Sound, AudioClip[]> clips = new Dictionary<M.Sound, AudioClip[]>();

        static Vector3 U(V3 v) { return new Vector3(v.X, v.Y, v.Z); }

        static Material Mat()
        {
            if (material != null) return material;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            material = new Material(tmp.GetComponent<Renderer>().sharedMaterial) { name = "Reloaded dog", color = Color.white };
            UnityEngine.Object.Destroy(tmp);
            var tex = new Texture2D(Paint.Length, 1, TextureFormat.RGBA32, false) { name = "Reloaded dog", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < Paint.Length; i++) tex.SetPixel(i, 0, i == (int)DogPaint.TeamBlue ? Theme.TeamEagle : i == (int)DogPaint.TeamRed ? Theme.TeamRaven : Theme.Hex(Paint[i]));
            tex.Apply(false, true);
            material.mainTexture = tex;
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.1f);
            return material;
        }

        static Mesh Body(int team)
        {
            Mesh m;
            if (meshes.TryGetValue(team, out m) && m != null) return m;
            var g = DogMesh.Build(team);
            m = new Mesh { name = "Reloaded dog" };
            m.vertices = g.V.Select(U).ToArray(); m.normals = g.N.Select(U).ToArray();
            m.uv = g.Paint.Select(p => new Vector2(((int)p + 0.5f) / Paint.Length, 0.5f)).ToArray();
            m.boneWeights = Enumerable.Range(0, g.V.Count).Select(i => new BoneWeight { boneIndex0 = g.B0[i], weight0 = g.W0[i], boneIndex1 = g.B1[i], weight1 = 1f - g.W0[i] }).ToArray();
            m.bindposes = DogRig.At.Select(p => Matrix4x4.Translate(-U(p))).ToArray();
            m.triangles = g.T.ToArray();
            m.RecalculateBounds();
            return meshes[team] = m;
        }

        static Dog Spawn(Vector3 at, float t, Actor lead, Squad pack, int side)
        {
            Vector3 q; float gap = So01Director.SnapWalkable(at, out q);
            var d = new Dog { Pos = gap >= 0f && gap < 4f ? q : at, Since = t, HullSeen = M.Health, Yaw = lead.transform.eulerAngles.y, Lead = lead, Pack = pack, Side = side, Mark = new ScentTrail.Mark { At = -999f } };
            var go = d.Go = new GameObject("Reloaded attack dog");
            go.transform.position = d.Pos;
            d.Bones = new Transform[DogRig.Count];
            for (int i = 0; i < DogRig.Count; i++)
            {
                var b = d.Bones[i] = new GameObject("bone " + i).transform; int up = DogRig.Parent[i];
                b.SetParent(up < 0 ? go.transform : d.Bones[up], false);
                b.localPosition = U(up < 0 ? DogRig.At[i] : DogRig.At[i] - DogRig.At[up]);
            }
            var skin = new GameObject("body"); skin.transform.SetParent(go.transform, false);
            var r = skin.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = Body(so.defendingTeam); r.bones = d.Bones; r.rootBone = go.transform; r.sharedMaterial = Mat(); r.quality = SkinQuality.Bone2;
            r.localBounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(2f, 2f, 2.6f));
            // Layer 1 like the drones: bullets hit it, the level masks we walk and look by don't. Soldiers walk through it instead of being pushed around.
            go.layer = 1;
            var c = go.AddComponent<CapsuleCollider>(); c.direction = 2; c.radius = 0.24f; c.height = 1.25f; c.center = new Vector3(0f, 0.62f, 0.05f);
            foreach (var a in ActorManager.instance.actors)
                if (Lives(a)) foreach (var o in a.GetComponentsInChildren<CharacterController>()) Physics.IgnoreCollision(c, o);
            var me = LocalPlayer.controller; if (me != null) foreach (var o in me.GetComponentsInChildren<CharacterController>()) Physics.IgnoreCollision(c, o);
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false; rb.mass = 35f;
            var h = d.Hull = go.AddComponent<Destructible>();
            h.health = M.Health; h.armorDamagedBy = Vehicle.ArmorRating.SmallArms; h.smallArmsMultiplier = h.heavyArmsMultiplier = h.antiTankMultiplier = 1f;
            h.activateOnDeath = new GameObject[0]; h.disableOnDeath = new GameObject[0]; h.showHitIndicator = true; h.onlyTakesDamageFromPlayer = false; h.takeSplashDamage = true;
            var s = d.Audio = go.AddComponent<AudioSource>();
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 7f; s.maxDistance = 220f; s.volume = 0.9f; s.dopplerLevel = 0f; s.playOnAwake = false;
            DogAnim.Pose(DogMove.Stand, 0f, 0f, 0f, d.Now); DogAnim.Pose(DogMove.Stand, 0f, 0f, 0f, d.Shown);
            return d;
        }

        static void Voice(Dog d, M.Sound s, float t, float every)
        {
            if (t < d.NextVoice) return;
            d.NextVoice = t + every * (0.85f + (float)rng.NextDouble() * 0.5f);
            Play(d, s);
        }

        static void Play(Dog d, M.Sound s)
        {
            if (d.Audio == null) return;
            AudioClip[] c;
            if (!clips.TryGetValue(s, out c) || c[0] == null)
            {
                c = new AudioClip[3];
                for (int i = 0; i < c.Length; i++) { var data = M.Voice(s, 11 + i * 7); c[i] = AudioClip.Create("Reloaded dog " + s + " " + i, data.Length, 1, M.Rate, false); c[i].SetData(data, 0); }
                clips[s] = c;
            }
            d.Audio.pitch = 0.95f + (float)rng.NextDouble() * 0.1f;
            d.Audio.PlayOneShot(c[rng.Next(c.Length)], s == M.Sound.Growl ? 0.45f : 1f);
        }

        static void Animate(Dog d, DogMove m, float t, float dt)
        {
            if (m != d.Move) { d.Move = m; DogPose.Blend(d.Shown, d.Shown, 0f, d.Old); d.Blend = 0f; }
            float v = new Vector3(d.Vel.x, 0f, d.Vel.z).magnitude;
            d.Cycle = (d.Cycle + v * dt / DogAnim.Stride(m)) % 1000f;
            float k = m == DogMove.Bite ? (t - d.BiteStart) / (M.BiteWind * 2f) : m == DogMove.Dead ? Mathf.Clamp01((t - d.Since) / 0.45f) : 0f;
            DogAnim.Pose(m, d.Cycle, t, k, d.Now);
            d.Blend = Mathf.Min(1f, d.Blend + dt / (m == DogMove.Bite ? 0.08f : 0.22f));
            DogPose.Blend(d.Old, d.Now, d.Blend, d.Shown);
            for (int i = 0; i < DogRig.Count; i++) d.Bones[i].localRotation = Quaternion.Euler(d.Shown.X[i], d.Shown.Y[i], d.Shown.Z[i] + (i == 0 ? d.Shown.Lean : 0f));
            d.Bones[0].localPosition = U(DogRig.At[0]) + Vector3.up * d.Shown.Height;
        }

        // ---------- knives and kicks (their native ray doesn't see layer 1) ----------
        static void Struck(Actor by, Vector3 eye, Vector3 dir, float range, float damage)
        {
            var best = Nearest(by, eye, dir, range); if (best != null) Hurt(best, damage, by, DamageInfo.DamageSourceType.Melee);
        }
        // The Ka-Bar (Knife.cs).
        internal static bool InReach(Actor by, Vector3 eye, Vector3 dir, float range) { return by != null && so != null && by.team == so.attackingTeam && Nearest(by, eye, dir, range) != null; }
        internal static void Stabbed(Actor by, Vector3 eye, Vector3 dir, float range, float damage) { Struck(by, eye, dir, range, damage); }
        static Dog Nearest(Actor by, Vector3 eye, Vector3 dir, float range)
        {
            if (!active || broken || by == null || dogs.Count == 0) return null;
            Dog best = null; float bd = range + 0.6f;
            foreach (var d in dogs)
            {
                if (d.Dead) continue;
                var v = d.Pos + Vector3.up * 0.55f - eye; float dist = v.magnitude;
                if (dist < bd && Vector3.Angle(v, dir) < 40f && !Physics.Linecast(eye, d.Pos + Vector3.up * 0.55f, Level)) { best = d; bd = dist; }
            }
            return best;
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(MeleeWeapon), "ShootMeleeRay")]
            [HarmonyPostfix]
            static void Knife(MeleeWeapon __instance)
            {
                try { var u = __instance.user; if (u != null && dogs.Count > 0 && u.team == so.attackingTeam) Struck(u, __instance.transform.position, u.controller.FacingDirection(), __instance.range, __instance.damage); } catch { }
            }

            [HarmonyPatch(typeof(FpsActorController), "Kick")]
            [HarmonyPostfix]
            static void Kick(FpsActorController __instance)
            {
                try { if (dogs.Count > 0 && !RavenfieldController.Knife.Busy) Struck(__instance.actor, __instance.fpCamera.transform.position, __instance.fpCamera.transform.forward, 2.4f, 30f); } catch { }
            }
        }
    }
}
