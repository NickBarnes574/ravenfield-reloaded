// SO-02b/c call-in rewards for optional side objectives (Nick 16 Dec, plan docs/so-01/SO-01_REWARDS_PLAN.md, D3-D6).
// Rules are in So02RewardModel (So02SideModel.cs, tested). Single player only (side objectives never start in co-op).
//
//   - Earned: Steal a vehicle -> Paratroopers; Intel grab -> Close air support (Vehicle drop when the player's army has
//     no attack helicopter); Heavy, every side objective done -> a bonus Vehicle drop. Each is used once.
//   - Used from the squad wheel (hold LB: aimed with the crosshair or binoculars, the wheel's own locked aim point) or
//     the tactical map wheel (the map point). Vehicle drop is placed next to the player by the UX-V01c spawner.
//   - Paratroopers (D3, D4): ParaBots native attacker bots created ParaHeight above the snapped landing point, native
//     DeployParachute, native AI chute steering toward their Move order; they attack the drop point, then follow the
//     player with native Move orders (their own Squad, never the player squad, so extraction never waits for them).
//   - Close air support: the player's army's attack helicopter (native slot roll), crewed like the native helicopter
//     patrol recipe, native Attack order on the nearest flag to the mark (else Move to the mark), leaves after
//     CasSeconds and is removed once far away.
//   - D5: a combat call-in alerts enemy squads near the point (native Squad.SetAlert) and stealth victory is off for
//     the rest of the mission (So01Director stealth postfix).
// Safeguards: validate, then revalidate right before creating; on failure everything created is removed and the reward
// stays unused; a runtime exception stops reward updates for the match.
using System;
using System.Collections.Generic;
using System.Linq;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So02Rewards
    {
        public static bool CombatUsed;
        static readonly List<string> ready = new List<string>();
        static SpecOpsMode so;
        static bool broken, bonusGiven;
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        class Drop
        {
            public Squad Squad; public List<Actor> Actors; public Vector3 Point; public string Where = "";
            public float LandedAt = -1f, LastMove = -999f; public bool Following;
        }
        static readonly List<Drop> drops = new List<Drop>();

        class Air
        {
            public Squad Squad; public Vehicle Vehicle; public List<Actor> Crew; public float Until; public bool Leaving; public float LeftAt;
            public Vector3 Mark; public float Called, NextLog; public bool OnStation;
        }
        static readonly List<Air> air = new List<Air>();

        static void Log(string s) { So01Director.Write("[" + DateTime.Now.ToString("HH:mm:ss", Inv) + "] " + s); }
        static float Ground(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        public static void Reset() { CombatUsed = false; ready.Clear(); drops.Clear(); air.Clear(); so = null; broken = false; bonusGiven = false; }
        public static void Bind(SpecOpsMode mode) { so = mode; }
        public static bool Any { get { return ready.Count > 0 && so != null && !broken; } }
        public static bool AnyAimed { get { return Any && ready.Any(So02RewardModel.Aimed); } }

        // Nick 16 Dec: call-ins are marked with the binoculars, not the squad wheel. Binoculars up + hold LB opens this
        // wheel instead of the squad wheel; the point is where the binoculars look (locked when it opens).
        public static void BuildCallInWheel(Wheel wheel, string button)
        {
            ControlHints.Used(Hint.Support);
            Vector3 at; bool hasAt = BinocularPoint(out at);
            var items = new List<WheelItem>();
            AddItems(items, hasAt, at, "binoculars");
            FireSupport.AddItems(items, hasAt, at, true);
            var drones = new List<WheelItem>();
            So05Drones.AddItems(drones, hasAt, at);   // SO-05: a drone flies to the marked point
            if (items.Count == 0) items = drones; else if (drones.Count > 0) items.Add(Wheels.Drones(drones));
            if (hasAt) Markers.Preview(at, "Call-in", true);
            wheel.OnClose = Markers.ClearPreview;
            if (SquadTactics.Available) Wheels.AddTactics(wheel, items, at, null, hasAt);
            wheel.StyleIcons();
            wheel.Open("Call in", items, button);
        }

        static bool BinocularPoint(out Vector3 at)
        {
            at = Vector3.zero;
            var cam = GameManager.GetMainCamera();
            if (cam == null) return false;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit water, ground;
            bool w = WaterLevel.Raycast(ray, out water);
            bool g = Physics.Raycast(ray, out ground, 3000f, 1);
            if (w && (!g || water.distance < ground.distance)) { ground = water; g = true; }
            if (g) at = ground.point;
            return g;
        }

        internal static bool ArmyHasAttackHeli()
        {
            try { return GameManager.instance.gameInfo.team[so.attackingTeam].vehicleSlot[VehicleSpawner.VehicleSpawnType.AttackHelicopter].All().Any(v => v != null && v.prefab != null && v.prefab.GetComponent<Helicopter>() != null); }
            catch { return false; }
        }

        // From So02Side when an objective completes.
        public static void Grant(string kind, int planned, int done)
        {
            if (so == null) return;
            var got = So02RewardModel.Earned(kind, ArmyHasAttackHeli());
            if (!bonusGiven && So02RewardModel.AllDoneBonus(planned, done)) { got.Add(So02RewardModel.Paras); bonusGiven = true; }
            foreach (var r in got) ready.Add(r);
            if (got.Count > 0)
            {
                string names = string.Join(" + ", got.Select(So02RewardModel.Label).ToArray());
                Toast.Show("Reward ready: " + names + "  (raise binoculars, then hold LB)", 4.5f);
                Log("reward earned: " + names + " (" + kind + "); ready " + string.Join(", ", ready.ToArray()));
            }
        }

        // Wheel entries for every reward ready. hasAt/at = the aimed point (squad wheel: camera ray; map: map point).
        public static void AddItems(List<WheelItem> items, bool hasAt, Vector3 at, string from)
        {
            if (!Any) return;
            foreach (var r in ready.Where(So02RewardModel.Aimed).Distinct().ToList())
            {
                string reward = r;
                int count = ready.Count(x => x == r);
                string why = Check(reward, hasAt, at);
                items.Add(new WheelItem(So02RewardModel.Word(reward), () => Use(reward, hasAt, at, from), So02RewardModel.Detail(reward))
                {
                    Sub = why ?? (from == "map" ? "at the map point" : from == "PDA" ? "at the crosshair" : "where you look"),
                    Enabled = why == null, Name = So02RewardModel.Label(reward), Badge = count > 1 ? count.ToString() : "", Icon = TacticalArt.Art(So02RewardModel.Art(reward)),
                });
            }
        }

        static string Check(string r, bool hasAt, Vector3 at)
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead) return "Deploy first";
            string radio = SquadRoles.Block(SquadJob.Radio);   // no radio, no support (Nick, 26 Dec)
            if (radio != null) return radio;
            if (r == So02RewardModel.Paras) { Vector3 q; return ParaCheck(hasAt, at, out q); }
            if (r == So02RewardModel.Cas) return hasAt ? (ArmyHasAttackHeli() ? null : "Your army has no attack helicopter") : "Aim at the ground";
            return "Unknown reward";
        }

        static string ParaCheck(bool hasAt, Vector3 at, out Vector3 q)
        {
            q = at;
            if (!hasAt) return So02RewardModel.ParaProblem(false, 0f, false, 0f);
            float gap = So01Director.SnapWalkable(at, out q);
            bool water = false;
            try { water = WaterLevel.IsInWater(q + Vector3.up * 0.3f); } catch { }
            float roof = 0f;
            RaycastHit hit;
            if (Physics.Raycast(new Ray(q + Vector3.up * So02RewardModel.ParaHeight, Vector3.down), out hit, So02RewardModel.ParaHeight + 2f, 2232321)) roof = hit.point.y - q.y;
            return So02RewardModel.ParaProblem(true, gap, water, roof);
        }

        static void Use(string r, bool hasAt, Vector3 at, string from)
        {
            if (!ready.Contains(r)) return;
            string why = Check(r, hasAt, at);       // revalidate right before creating
            if (why != null) { Toast.Show(So02RewardModel.Label(r) + ": " + why); Log("reward refused " + r + ": " + why); return; }
            try
            {
                if (r == So02RewardModel.Paras) why = DropParas(at);
                else if (r == So02RewardModel.Cas) why = CallCas(at);
            }
            catch (Exception e) { why = "failed (see log)"; Log("reward " + r + " FAILED: " + e); Plugin.Log.LogWarning("[SO02] reward " + r + " failed: " + e); }
            if (why != null) { Toast.Show(So02RewardModel.Label(r) + ": " + why); return; }
            ready.Remove(r);
            // Signal smoke over the mark (27 Dec): green = paratroopers, purple = air support.
            if (hasAt) { try { SignalSmoke.Spawn(at, r == So02RewardModel.Paras ? SignalKind.Paras : SignalKind.Air, r == So02RewardModel.Paras ? SignalSmokeModel.ParasSeconds : SignalSmokeModel.AirSeconds); } catch { } }
            if (So02RewardModel.Combat(r)) { CombatUsed = true; AlertNear(at); }
            Toast.Show(So02RewardModel.Label(r) + " on the way", 2.5f);
            Log("reward used: " + r + " from the " + from + "; ready " + (ready.Count == 0 ? "none" : string.Join(", ", ready.ToArray())));
        }

        // FireSupport: the same rule for artillery and strikes. Native missions have no stealth reward and alert by themselves.
        internal static void WentLoud(Vector3 at) { if (so == null) return; CombatUsed = true; AlertNear(at); }

        // D5: enemy squads with a living member near the call-in are alerted the native way.
        static void AlertNear(Vector3 at)
        {
            int n = 0;
            foreach (var sq in ActorManager.GetSquadsOnTeam(so.defendingTeam).ToList())
            {
                if (sq == null || sq.isAlert || sq.members.Count == 0) continue;
                if (sq.members.Any(m => m != null && m.actor != null && !m.actor.dead && Ground(m.actor.Position(), at) <= So02RewardModel.AlertRadius)) { sq.SetAlert(); n++; }
            }
            Log("  " + n + " enemy squad(s) within " + So02RewardModel.AlertRadius.ToString("0", Inv) + " m alerted; stealth victory off for this mission");
        }

        // ---------- paratroopers ----------
        static string DropParas(Vector3 at)
        {
            Vector3 q;
            string why = ParaCheck(true, at, out q);
            if (why != null) return why;
            int att = so.attackingTeam;
            var created = new List<Actor>();
            try
            {
                for (int i = 0; i < So02RewardModel.ParaBots; i++)
                {
                    var off = new Vector3(Mathf.Cos(i * 1.57f), 0f, Mathf.Sin(i * 1.57f)) * 5f;
                    var a = ActorManager.instance.CreateAIActor(att);
                    created.Add(a);
                    a.SpawnAt(q + off + Vector3.up * So02RewardModel.ParaHeight, Quaternion.identity);
                    a.DeployParachute();
                    var ai = a.controller as AiActorController;
                    if (ai != null) { ai.parachuteLandPosition = q + off; ai.hasParachuteLandPosition = true; }
                }
                var move = new Order(Order.OrderType.Move, null, null, enabled: true);
                move.SetOverrideTargetPosition(q);
                float nd; var sq = new Squad(created, Nearest(q, out nd), move, null, 0f);   // a squad remembers a spawn point; the nearest flag
                sq.allowRequestNewOrders = false;
                drops.Add(new Drop { Squad = sq, Actors = created, Point = q, Where = Where(q) });
            }
            catch
            {
                foreach (var a in created) { try { if (a != null && !a.dead) a.KillSilently(); } catch { } }
                throw;
            }
            Log("paratroopers: " + created.Count + " dropping at " + Where(q) + " (" + Ground(q, LocalPlayer.actor.Position()).ToString("0", Inv) + " m from you)");
            return null;
        }

        internal static SpawnPoint Nearest(Vector3 p, out float bd)
        {
            SpawnPoint best = null; bd = 1e9f;
            foreach (var sp in ActorManager.instance.spawnPoints) { if (sp == null) continue; float d = Ground(sp.transform.position, p); if (d < bd) { bd = d; best = sp; } }
            return best;
        }

        static string Where(Vector3 p)
        {
            float bd; var best = Nearest(p, out bd);
            return best != null ? (bd < 60f ? best.shortName : bd.ToString("0", Inv) + " m from " + best.shortName) : p.ToString("F0");
        }

        static void UpdateDrops()
        {
            var me = LocalPlayer.actor;
            foreach (var d in drops)
            {
                d.Actors.RemoveAll(a => a == null || a.dead);
                if (d.Actors.Count == 0 || d.Squad == null) continue;
                bool landed = d.Actors.All(a => !a.parachuteDeployed);
                if (landed && d.LandedAt < 0f) { d.LandedAt = Time.time; Log("paratroopers landed at " + d.Where + " (" + d.Actors.Count + " alive)"); }
                if (!d.Following)
                {
                    int near = 0;
                    if (landed) foreach (var a in ActorManager.AliveActorsOnTeam(so.defendingTeam)) if (Ground(a.Position(), d.Point) <= So02RewardModel.ClearRadius) near++;
                    if (So02RewardModel.FollowNow(landed, landed ? Time.time - d.LandedAt : 0f, near))
                    {
                        d.Following = true;
                        Log("paratroopers at " + d.Where + ": " + (near == 0 ? "area clear" : "time up") + ", following you (" + d.Actors.Count + " alive)");
                    }
                }
                if (d.Following && me != null && !me.dead)
                {
                    var lead = d.Actors[0];
                    if (So02RewardModel.NeedsFollowMove(Ground(lead.Position(), me.Position()), Time.time - d.LastMove))
                    {
                        var o = new Order(Order.OrderType.Move, null, null, enabled: true);
                        o.SetOverrideTargetPosition(me.Position());
                        d.Squad.AssignOrder(o);
                        d.LastMove = Time.time;
                    }
                }
            }
        }

        // ---------- close air support ----------
        static string CallCas(Vector3 at)
        {
            int att = so.attackingTeam;
            VehicleInfo info = null;
            info = GameManager.instance.gameInfo.team[att].vehicleSlot[VehicleSpawner.VehicleSpawnType.AttackHelicopter].RollVehicle(RarityTier.Common, RarityTier.Common, RarityTier.Rare, rollHigherTiers: true);
            if (info != null && info.prefab != null) info = new VehicleInfo(OwnVehicles.Ours(info.prefab, att), info.sourceMod);      // our own helicopter instead of the game's
            var heli = info != null && info.prefab != null ? info.prefab.GetComponent<Helicopter>() : null;
            if (heli == null) return "Your army has no attack helicopter";
            if (heli.seats == null || heli.seats.Count == 0 || heli.seats.Any(x => x == null)) return "That helicopter has a missing seat";
            var crewSeats = So01DirectorModel.HeliCrew(heli.seats.Select(x => x.HasAnyMountedWeapons()).ToList());

            SpawnPoint flag = null; float fd = So02RewardModel.CasFlagRadius;
            foreach (var sp in ActorManager.instance.spawnPoints) { if (sp == null || !sp.isActiveAndEnabled) continue; float d = Ground(sp.transform.position, at); if (d < fd) { fd = d; flag = sp; } }

            var dir = (at - LocalPlayer.actor.Position()).ToGround();
            dir = dir.sqrMagnitude < 1f ? Vector3.forward : -dir.normalized;       // come in from behind the player
            var pos = at + dir * So02RewardModel.CasSpawnDistance;
            pos.y = ExfilHelicopter.CalculateFlightAltitudeLimit(pos, at) + 80f;
            var rot = Quaternion.LookRotation(-dir);
            Vehicle v = null; var crew = new List<Actor>();
            try
            {
                v = UnityEngine.Object.Instantiate(info.prefab, pos, rot).GetComponent<Vehicle>();
                foreach (int si in crewSeats)
                {
                    var a = ActorManager.instance.CreateAIActor(att);
                    crew.Add(a);
                    a.SpawnAt(pos, rot);
                    if (!a.EnterSeat(v.seats[si], kickOutOccupant: false)) throw new Exception("crew could not take seat " + si);
                    var ai = a.controller as AiActorController;
                    ai.targetFlightHeight = 60f;
                }
                Order o;
                if (flag != null) o = new Order(Order.OrderType.Attack, flag, flag, enabled: true);
                else { o = new Order(Order.OrderType.Move, null, null, enabled: true); o.SetOverrideTargetPosition(at); }
                float nd; var sq = new Squad(crew, flag ?? Nearest(at, out nd), o, v, 0f);
                sq.allowRequestNewOrders = false;
                air.Add(new Air { Squad = sq, Vehicle = v, Crew = crew, Mark = at, Called = Time.time, Until = float.MaxValue });
            }
            catch
            {
                foreach (var a in crew) { try { if (a != null && !a.dead) a.KillSilently(); } catch { } }
                try { if (v != null) UnityEngine.Object.Destroy(v.gameObject); } catch { }
                throw;
            }
            Log("close air support: " + info.prefab.name + ", crew " + crew.Count + ", " + (flag != null ? "attacking " + flag.shortName + " (" + fd.ToString("0", Inv) + " m from the mark)" : "flying to the mark") + ", " + So02RewardModel.CasSeconds.ToString("0", Inv) + " s");
            return null;
        }

        static void UpdateAir()
        {
            for (int i = air.Count - 1; i >= 0; i--)
            {
                var h = air[i];
                if (h.Vehicle == null || h.Vehicle.dead) { Log("close air support helicopter lost"); air.RemoveAt(i); continue; }
                // On station once close to the mark (or after the longest transit): the 120 s start then.
                float toMark = Ground(h.Vehicle.transform.position, h.Mark);
                if (!h.OnStation && (toMark <= So02RewardModel.CasOnStation || Time.time - h.Called > So02RewardModel.CasMaxTransit))
                {
                    h.OnStation = true; h.Until = Time.time + So02RewardModel.CasSeconds;
                    Toast.Show("Close air support on station", 3f);
                    Log("close air support on station after " + (Time.time - h.Called).ToString("0", Inv) + " s, " + toMark.ToString("0", Inv) + " m from the mark, altitude " + h.Vehicle.transform.position.y.ToString("0", Inv));
                }
                if (Time.time >= h.NextLog)
                {
                    h.NextLog = Time.time + 10f;
                    var pilotAi = h.Crew.Count > 0 && h.Crew[0] != null ? h.Crew[0].controller as AiActorController : null;
                    Log("  CAS " + (h.Leaving ? "leaving" : h.OnStation ? "on station" : "inbound") + ": " + toMark.ToString("0", Inv) + " m from the mark, " + Ground(h.Vehicle.transform.position, LocalPlayer.actor != null ? LocalPlayer.actor.Position() : h.Mark).ToString("0", Inv) + " m from you, altitude " + h.Vehicle.transform.position.y.ToString("0", Inv)
                        + ", crew alive " + h.Crew.Count(c => c != null && !c.dead) + ", seated " + h.Crew.Count(c => c != null && !c.dead && c.IsSeated()) + (pilotAi != null && pilotAi.HasTarget() ? ", has a target" : ""));
                }
                if (!h.Leaving && Time.time >= h.Until)
                {
                    h.Leaving = true; h.LeftAt = Time.time;
                    foreach (var ai in h.Squad.aiMembers) ai.modifier.maxDetectionDistance = -100000f;
                    var away = new Order(Order.OrderType.Move, null, null, enabled: true);
                    var d = (h.Vehicle.transform.position - LocalPlayer.actor.Position()).ToGround();
                    if (d.sqrMagnitude < 1f) d = Vector3.forward;
                    away.SetOverrideTargetPosition(h.Vehicle.transform.position + d.normalized * 3000f);
                    h.Squad.AssignOrder(away);
                    Log("close air support leaves");
                }
                if (h.Leaving && (Time.time - h.LeftAt > 90f || Ground(h.Vehicle.transform.position, LocalPlayer.actor.Position()) > 2500f))
                {
                    // Gone over the horizon: remove crew and helicopter (ours, never entered by the player).
                    foreach (var a in h.Crew) { try { if (a != null && !a.dead) a.KillSilently(); } catch { } }
                    try { UnityEngine.Object.Destroy(h.Vehicle.gameObject); } catch { }
                    Log("close air support removed after leaving");
                    air.RemoveAt(i);
                }
            }
        }

        // Every frame from So01Director.Run.
        public static void Update(SpecOpsMode mode)
        {
            if (broken || so == null || (drops.Count == 0 && air.Count == 0)) return;
            try { UpdateDrops(); UpdateAir(); }
            catch (Exception e) { broken = true; Log("reward update failed, stopped for this match: " + e); Plugin.Log.LogWarning("[SO02] reward update failed: " + e.Message); }
        }
    }
}
