// SO-02a optional side objectives: runtime (single player only). Rules and texts are in So02SideModel.cs (tested).
// Started by So01Director.Generate when Mission = Enhanced, the "Side objectives" Advanced toggle is On and density is
// Standard (1) or Heavy (2). Logs go to the same BepInEx/so01/enhanced-*.txt file.
//
// Native pieces only:
//   - objective lines + world markers: ObjectiveUi.CreateObjective (the game's own list; Reloaded's mission panel,
//     markers and tracking read it). NEVER added to SpecOpsMode.activeObjectives, so the mission ending, stealth
//     victory and extraction never wait for them.
//   - Steal a vehicle: a defender land vehicle at the site's own VehicleSpawner (an unused native one, or the
//     spawner's native SpawnVehicle with the prefab rolled for the defenders, after the native SpawnIsBlocked check).
//     Done when the player sits in it within RendezvousRadius of the rendezvous flag. Reward: keep it.
//   - Intel grab: a point at one of the flag's authored spawn positions. Done after IntelSeconds on foot in range.
//     Reward (SO-02a interim): every living defender Highlight()ed (native spotting: minimap) for ReconSeconds.
// Safeguards: validate then create; a failed creation removes what it created and skips that objective only; a
// runtime exception stops side objective updates for the match (objectives stay as they are).
using System;
using System.Collections.Generic;
using System.Linq;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So02Side
    {
        class Live
        {
            public So02Objective Plan;
            public ObjectiveEntry Entry;
            public Vehicle Vehicle; public bool WeSpawned; public string VehicleName = "";
            public Vector3 Point; public string PointName = "";
            public float Progress; public bool Done, Failed; public bool Inside;
            public string Last = "";
        }

        static readonly List<Live> live = new List<Live>();
        static bool broken;
        static Action<string> log = s => { };
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        public static void Reset() { live.Clear(); broken = false; }
        public static bool Running { get { return live.Count > 0 && !broken; } }
        // SO-04: where the steal-objective vehicles start (no mines are laid near them).
        public static List<Vector3> StealStarts() { return live.Where(l => l.Plan.Kind == "steal" && l.Vehicle != null).Select(l => l.Vehicle.transform.position).ToList(); }

        // The vehicle you have to steal: the squad doesn't drive off with it by itself.
        public static bool Wanted(Vehicle v) { foreach (var l in live) if (l.Plan.Kind == "steal" && l.Vehicle == v) return true; return false; }

        static float Ground(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }
        static string Now() { return DateTime.Now.ToString("HH:mm:ss", Inv); }

        // Land prefab the spawner would give the defenders (rolled once; reused at creation so the facts match).
        static readonly Dictionary<VehicleSpawner, GameObject> rolled = new Dictionary<VehicleSpawner, GameObject>();
        static GameObject LandPrefab(VehicleSpawner vs, int def)
        {
            GameObject p;
            if (rolled.TryGetValue(vs, out p)) return p;
            p = null;
            try
            {
                var g = vs.GetPrefab(def);
                var v = g != null ? g.GetComponent<Vehicle>() : null;
                if (v != null && !v.IsAircraft() && !v.IsWatercraft()) p = g;
            }
            catch { p = null; }
            rolled[vs] = p;
            return p;
        }

        public static void Begin(SpecOpsMode so, So01Settings s, List<So01Flag> flags, So01Plan enc, int seed, bool tiny, bool coop, Action<string> write)
        {
            Reset(); rolled.Clear();
            log = write ?? (x => { });
            So02Rewards.Bind(so);
            if (s == null || !s.SideObjectives) return;
            try
            {
                int def = so.defendingTeam;
                var spawns = ActorManager.instance.spawnPoints;
                var guarded = new HashSet<int>(enc != null ? enc.Encounters.Where(e => e.Kind == "garrison").Select(e => e.Target) : Enumerable.Empty<int>());
                var sites = new List<So02Site>();
                foreach (var f in flags)
                {
                    if (f.Index < 0 || f.Index >= spawns.Length || spawns[f.Index] == null) continue;
                    var sp = spawns[f.Index];
                    var site = new So02Site { Flag = f, Guarded = guarded.Contains(f.Index) };
                    if (So02SideModel.SiteProblem(f) == null)
                    {
                        foreach (var vs in sp.vehicleSpawners) if (vs != null && LandPrefab(vs, def) != null) site.LandVehicles++;
                        if (site.LandVehicles > 0)
                            foreach (var o in flags)
                            {
                                if (o.Index == f.Index || o.Index < 0 || o.Index >= spawns.Length || spawns[o.Index] == null || !o.Active) continue;
                                bool land = false;
                                try { land = SpawnPointNeighborManager.HasLandConnection(sp, spawns[o.Index]); } catch { }
                                site.Rendezvous.Add(new So02Rendezvous { Flag = o.Index, Name = o.Name, Dist = Ground(sp.transform.position, spawns[o.Index].transform.position), Land = land, IsScenario = o.IsScenario });
                            }
                    }
                    sites.Add(site);
                }
                var plan = So02SideModel.Plan(s, tiny, coop, sites, seed);
                log("Side objectives (SO-02a): " + plan.Objectives.Count + " planned, sites " + sites.Count(x => So02SideModel.SiteProblem(x.Flag) == null) + " eligible, "
                    + sites.Count(x => So02SideModel.SiteProblem(x.Flag) == null && So02SideModel.StealProblem(x) == null) + " with a stealable vehicle");
                foreach (var n in plan.Notes) log("  side skip: " + n);
                foreach (var o in plan.Objectives)
                {
                    log("  side plan: " + o);
                    try
                    {
                        var l = o.Kind == "steal" ? CreateSteal(so, spawns[o.Flag], spawns[o.Rendezvous], o) : CreateIntel(spawns[o.Flag], o, seed);
                        if (l != null) { live.Add(l); log("  side created: " + l.Last + (l.Vehicle != null ? (l.WeSpawned ? " (spawned at the flag's spawner)" : " (the flag's own vehicle)") : "")); }
                    }
                    catch (Exception e) { log("  side FAILED " + o + ": " + e.Message + " (skipped, nothing left behind)"); Plugin.Log.LogWarning("[SO02] side objective failed: " + e); }
                }
            }
            catch (Exception e) { log("Side objectives failed to plan (none created): " + e.Message); Plugin.Log.LogWarning("[SO02] side plan failed: " + e); }
        }

        static Live CreateSteal(SpecOpsMode so, SpawnPoint sp, SpawnPoint rv, So02Objective o)
        {
            int def = so.defendingTeam;
            // High-value spawners first (native DestroyScenario.IsHighValueType), then the rest; an unused native vehicle
            // is taken as is, otherwise the spawner spawns one if its spot is clear.
            var cands = sp.vehicleSpawners.Where(vs => vs != null && LandPrefab(vs, def) != null)
                .OrderBy(vs => DestroyScenario.IsHighValueType(vs.typeToSpawn) ? 0 : 1).ToList();
            Vehicle v = null; bool spawned = false; string why = "no land vehicle spawner";
            foreach (var vs in cands)
            {
                var ex = vs.lastSpawnedVehicle;
                if (ex != null && !ex.dead && !vs.lastSpawnedVehicleHasBeenUsed && !ex.isLocked && !ex.burning) { v = ex; break; }
                var prefab = LandPrefab(vs, def);
                var pv = prefab.GetComponent<Vehicle>();
                if (vs.SpawnIsBlocked(pv)) { why = "spawner blocked"; continue; }
                v = vs.SpawnVehicle(prefab);
                if (v != null) { spawned = true; break; }
                why = "spawn returned nothing";
            }
            if (v == null) { log("  side skip " + o + ": " + why); return null; }
            var l = new Live { Plan = o, Vehicle = v, WeSpawned = spawned, VehicleName = So02SideModel.CleanName(v.name), Point = rv.transform.position, PointName = rv.shortName };
            try
            {
                bool done;
                l.Last = So02SideModel.StealState(false, false, -1f, l.VehicleName, l.PointName, out done);
                l.Entry = ObjectiveUi.CreateObjective(l.Last, v.transform);
            }
            catch
            {
                if (spawned) { try { UnityEngine.Object.Destroy(v.gameObject); } catch { } }
                throw;
            }
            return l;
        }

        static Live CreateIntel(SpawnPoint sp, So02Objective o, int seed)
        {
            // An authored spawn position of the flag (walkable by design), seeded; the flag itself when there are none.
            Vector3 p = sp.transform.position;
            var c = sp.spawnpointContainer;
            if (c != null && c.childCount > 0) p = c.GetChild(new System.Random(seed ^ o.Flag).Next(c.childCount)).position;
            RaycastHit hit;
            if (Physics.Raycast(new Ray(p + Vector3.up * 3f, Vector3.down), out hit, 10f, 2232321)) p = hit.point;   // native ground mask (SabotageScenario)
            var l = new Live { Plan = o, Point = p, PointName = sp.shortName };
            l.Last = So02SideModel.IntelText(l.PointName, 0f);
            l.Entry = ObjectiveUi.CreateObjective(l.Last, p);
            return l;
        }

        // Every frame from So01Director.Run while the match runs.
        public static void Update(SpecOpsMode so)
        {
            if (broken || live.Count == 0) return;
            try
            {
                var a = LocalPlayer.actor;
                bool alive = a != null && !a.dead;
                foreach (var l in live)
                {
                    if (l.Done || l.Failed || l.Entry == null) continue;
                    if (l.Plan.Kind == "steal") Steal(l, a, alive);
                    else Intel(l, a, alive, so);
                }
            }
            catch (Exception e) { broken = true; log("[" + Now() + "] side objective update failed, stopped for this match: " + e); Plugin.Log.LogWarning("[SO02] update failed: " + e.Message); }
        }

        static void SetText(Live l, string t) { if (t != l.Last) { l.Last = t; l.Entry.SetText(t); } }

        static void Steal(Live l, Actor a, bool alive)
        {
            var v = l.Vehicle;
            bool dead = v == null || v.dead;
            bool inside = !dead && alive && a.IsSeatedInVehicle(v);
            float d = dead ? -1f : Ground(v.transform.position, l.Point);
            bool done;
            string t = So02SideModel.StealState(dead, inside, d, l.VehicleName, l.PointName, out done);
            if (dead) { l.Failed = true; SetText(l, t); l.Entry.SetFailed(); log("[" + Now() + "] side failed: " + l.VehicleName + " destroyed"); return; }
            if (inside != l.Inside)
            {
                l.Inside = inside;
                if (inside) l.Entry.SetWorldTarget(l.Point); else l.Entry.SetWorldTarget(v.transform);
                if (inside) log("[" + Now() + "] side: player in the " + l.VehicleName + ", " + d.ToString("0", Inv) + " m from " + l.PointName);
            }
            SetText(l, t);
            if (done)
            {
                l.Done = true; l.Entry.SetCompleted();
                log("[" + Now() + "] side COMPLETED: " + l.VehicleName + " stolen to " + l.PointName + " (reward: keep the vehicle)");
                So02Rewards.Grant("steal", live.Count, live.Count(x => x.Done));
            }
        }

        static void Intel(Live l, Actor a, bool alive, SpecOpsMode so)
        {
            bool inRange = false;
            if (alive)
            {
                var pos = a.Position();
                inRange = So02SideModel.InIntelRange(Ground(pos, l.Point), pos.y - l.Point.y, !a.IsSeated(), true);
            }
            l.Progress = So02SideModel.IntelTick(l.Progress, inRange, Time.deltaTime);
            SetText(l, So02SideModel.IntelText(l.PointName, l.Progress));
            if (l.Progress >= So02SideModel.IntelSeconds)
            {
                l.Done = true; l.Entry.SetCompleted();
                int n = 0;
                foreach (var x in ActorManager.instance.actors)
                    if (x != null && !x.dead && x.team == so.defendingTeam) { x.Highlight(So02SideModel.ReconSeconds); n++; }
                log("[" + Now() + "] side COMPLETED: intel at " + l.PointName + " (reward: " + n + " enemies revealed for " + So02SideModel.ReconSeconds.ToString("0", Inv) + " s)");
                So02Rewards.Grant("intel", live.Count, live.Count(x => x.Done));
            }
        }

        public static string Summary()
        {
            if (live.Count == 0) return "";
            return "; side objectives " + live.Count + " (done " + live.Count(l => l.Done) + ", failed " + live.Count(l => l.Failed) + (broken ? ", STOPPED after an error" : "") + ")";
        }
    }
}
