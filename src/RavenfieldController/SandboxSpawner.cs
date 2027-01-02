// UX-V01c single-player vehicle spawner: game adapter (reads the player and the map, probes physics) and the
// lifecycle ledger. Rules live in VehicleSpawnModel (pure, tested). Nothing here touches armies, pools, input,
// radials or seats. Creation is the native path: Object.Instantiate(prefab) (= VehicleSpawner.SpawnVehicleAt); the
// vehicle registers itself in Vehicle.Start. Reloaded never removes a vehicle: abandonment decay, destruction and the
// 24 s wreck cleanup are the game's own.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    // Where one vehicle would go (or why it can't).
    internal class SpawnPlan
    {
        public GameObject Prefab;
        public SpawnKind Kind;
        public bool Ok;
        public string Reason = "";          // when !Ok
        public Vector3 Position; public Quaternion Rotation;
        public float Distance; public string Where = "";
        public SpotCandidate Spot;          // nearby spawns: the candidate used
        public VehicleSpawner Site;         // aircraft / boats: the map spawner used
        public Vector3 HalfExtents;         // footprint (x, height/2, z) used by the probes
        public float GroundY;               // nearby spawns: highest ground under the footprint
    }

    internal static class SandboxSpawner
    {
        const int GroundMask = 1;           // game GROUND_LAYER_MASK (terrain and static level geometry)
        const int ActorVehicleMask = 5376;  // game SPAWN_BLOCK_MASK (soldiers and vehicles), as VehicleSpawner.SpawnIsBlocked

        class Tracked { public Vehicle V; public bool Entered; public string Name; public float At; }
        static readonly List<Tracked> ledger = new List<Tracked>();
        static bool spawning;
        public static int Spawned, Refused;   // this match, for the log / review

        // ---------- eligibility ----------
        public static SpawnContext Context()
        {
            var c = new SpawnContext();
            try
            {
                bool noGameplay;
                c.InMatch = GameManager.instance != null && GameManager.IsIngame(out noGameplay) && !noGameplay && LocalPlayer.actor != null;
                c.Coop = CoopBridge.Active;
                var mode = GameModeBase.activeGameMode;
                c.Battle = mode is BattleMode;
                c.SpecOps = mode is SpecOpsMode;
                var p = GameManager.GameParameters();
                c.ModeName = p != null && p.gameMode != null ? p.gameMode.name : "";
                var a = LocalPlayer.actor;
                c.Alive = a != null && !a.dead;
                c.OnFoot = c.Alive && !a.IsSeated();
            }
            catch (Exception e) { Plugin.Log.LogDebug("[Spawner] context: " + e.Message); }
            return c;
        }

        public static string Unavailable() => TourReason ?? VehicleSpawnModel.Unavailable(Context());

        internal static string TourReason;   // capture tour fixture only (display): shows an unavailable state

        static HashSet<GameObject> turretOnly;   // per scene (Reset clears it): content only reloads in the menu

        public static SpawnKind Kind(GameObject prefab)
        {
            var v = prefab != null ? prefab.GetComponent<Vehicle>() : null;
            if (v == null) return SpawnKind.Turret;   // not a vehicle at all: treated as unsupported
            // Many turret prefabs leave Vehicle.isTurret off (the 0.85.20.2 probe planned "AA" as a ground vehicle);
            // the catalog's turret slot is the same rule the browser shows.
            if (turretOnly == null)
            {
                turretOnly = new HashSet<GameObject>();
                foreach (var x in VehicleCatalog.All()) if (x.MadeFor != null && x.MadeFor.Turret) turretOnly.Add(x.Info.prefab);
            }
            if (turretOnly.Contains(prefab)) return SpawnKind.Turret;
            return VehicleSpawnModel.KindOf(v.isTurret, v is Helicopter, v is Airplane, v.IsWatercraft(), v.IsAmphibious());
        }

        // ---------- lifecycle ----------
        public static void Counts(out int unused, out int total)
        {
            Refresh();
            VehicleSpawnModel.Count(ledger.Select(t => new KeyValuePair<bool, bool>(t.V != null && !t.V.dead, t.Entered)), out unused, out total);
        }

        public static string LimitsLine() { Counts(out var u, out var t); return VehicleSpawnModel.LimitsLine(u, t); }

        // Every frame in a match (cheap: at most a handful of vehicles): remember who has ever been entered,
        // forget vehicles the game has removed. Never removes anything itself.
        public static void Tick()
        {
            if (ledger.Count == 0) return;
            Refresh();
        }

        static void Refresh()
        {
            for (int i = ledger.Count - 1; i >= 0; i--)
            {
                var t = ledger[i];
                if (t.V == null) { Plugin.Log.LogInfo("[Spawner] " + t.Name + " removed by the game (" + (Time.time - t.At).ToString("0") + " s after spawn)"); ledger.RemoveAt(i); continue; }
                if (!t.Entered && (t.V.CountOccupants() > 0 || t.V.claimedByPlayer)) { t.Entered = true; Plugin.Log.LogInfo("[Spawner] " + t.Name + " entered"); }
            }
        }

        // Explicit dev limit test only (VehicleAudit.LimitTest): counts a test vehicle as "entered" so the 10-total
        // cap can be reached without getting into ten vehicles by hand. The vehicle itself is a normal spawn.
        internal static void MarkEnteredForTest(Vehicle v) { foreach (var t in ledger) if (t.V == v) t.Entered = true; }

        // Match end / scene change: the scene unload removes the vehicles; the ledger starts empty.
        public static void Reset(string why)
        {
            if (ledger.Count > 0 || Spawned > 0 || Refused > 0)
                Plugin.Log.LogInfo("[Spawner] reset (" + why + "): " + ledger.Count + " tracked, " + Spawned + " spawned, " + Refused + " refused this match");
            ledger.Clear(); Spawned = 0; Refused = 0; spawning = false; turretOnly = null;
        }

        // ---------- placement ----------
        public static SpawnPlan Plan(GameObject prefab)
        {
            prefab = OwnVehicles.Ours(prefab);
            var plan = new SpawnPlan { Prefab = prefab, Kind = Kind(prefab) };
            try
            {
                var why = Unavailable() ?? VehicleSpawnModel.KindUnsupported(plan.Kind);
                if (why != null) { plan.Reason = why; return plan; }
                var v = prefab.GetComponent<Vehicle>();
                plan.HalfExtents = Footprint(prefab, v);
                if (VehicleSpawnModel.UsesSites(plan.Kind)) PlanSite(plan, v);
                else PlanNearby(plan, v);
            }
            catch (Exception e) { plan.Ok = false; plan.Reason = "Placement failed (see log)"; Plugin.Log.LogWarning("[Spawner] plan " + (prefab != null ? prefab.name : "?") + ": " + e); }
            return plan;
        }

        static Vector3 Eye() => LocalPlayer.actor.Position() + Vector3.up * 1.6f;

        static Vector3 Facing()
        {
            Vector3 f = Vector3.zero;
            try { if (LocalPlayer.controller != null) f = LocalPlayer.controller.FacingDirection(); } catch { }
            if (f.sqrMagnitude < 0.01f) f = LocalPlayer.actor.transform.forward;
            f.y = 0f;
            return f.sqrMagnitude < 0.0001f ? Vector3.forward : f.normalized;
        }

        // Footprint half extents (x = half width, y = half height, z = half length), from the prefab's own avoidance
        // size (what the game's spawners use) and its visible meshes, whichever is larger (capped: some mods carry
        // oversized helper meshes).
        static Vector3 Footprint(GameObject prefab, Vehicle v)
        {
            float hx = Mathf.Max(0.5f, v.avoidanceSize.x * 0.5f), hz = Mathf.Max(0.5f, v.avoidanceSize.y * 0.5f), hy = 1.5f;
            if (MeshBounds(prefab, out var b))
            {
                hx = Mathf.Max(hx, Mathf.Min(b.extents.x, 40f));
                hz = Mathf.Max(hz, Mathf.Min(b.extents.z, 40f));
                hy = Mathf.Clamp(b.extents.y, 1f, 15f);
            }
            return new Vector3(hx, hy, hz);
        }

        static bool ActiveChain(Transform t, Transform root)
        {
            for (var x = t; x != null; x = x.parent) { if (!x.gameObject.activeSelf) return false; if (x == root) break; }
            return true;
        }

        // Bounds of the prefab's enabled, active meshes in the prefab root's space (prefab assets have no world bounds).
        static bool MeshBounds(GameObject prefab, out Bounds b)
        {
            b = new Bounds(); bool any = false;
            var root = prefab.transform; var toRoot = root.worldToLocalMatrix;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || r == null || !r.enabled || !ActiveChain(mf.transform, root)) continue;
                Add(ref b, ref any, toRoot * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds);
            }
            foreach (var sr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (sr.sharedMesh == null || !sr.enabled || !ActiveChain(sr.transform, root)) continue;
                Add(ref b, ref any, toRoot * sr.transform.localToWorldMatrix, sr.sharedMesh.bounds);
            }
            return any;
        }

        static void Add(ref Bounds b, ref bool any, Matrix4x4 m, Bounds local)
        {
            for (int i = 0; i < 8; i++)
            {
                var c = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var w = m.MultiplyPoint3x4(c);
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
            }
        }

        static void PlanNearby(SpawnPlan plan, Vehicle v)
        {
            var me = LocalPlayer.actor.Position(); var f = Facing();
            float radius = Mathf.Max(v.CalculateAvoidanceRadius(), new Vector2(plan.HalfExtents.x, plan.HalfExtents.z).magnitude);
            var reasons = new List<string>();
            foreach (var cand in VehicleSpawnModel.Candidates(radius))
            {
                var dir = Quaternion.AngleAxis(cand.AngleDeg, Vector3.up) * f;
                var at = me + dir * cand.Distance;
                var rot = Quaternion.LookRotation(f, Vector3.up);   // faces the way the player faces
                var probe = Probe(plan.Kind, at, rot, plan.HalfExtents, v.CalculateAvoidanceRadius(), out float groundY);
                var verdict = VehicleSpawnModel.Judge(plan.Kind, v.IsAmphibious(), probe);
                if (verdict != null) { reasons.Add(verdict); continue; }
                plan.Ok = true; plan.Spot = cand; plan.Rotation = rot; plan.GroundY = groundY;
                plan.Position = new Vector3(at.x, groundY + 0.3f, at.z);
                plan.Distance = Vector3.Distance(me, plan.Position);
                plan.Where = VehicleSpawnModel.NearbyWhere(cand.AngleDeg, plan.Distance);
                return;
            }
            plan.Reason = VehicleSpawnModel.NoSpotReason(plan.Kind, reasons);
        }

        // Measures one spot: ground under the footprint centre and corners, slope, water, solid geometry inside the
        // footprint box above the ground, soldiers / vehicles in the native avoidance radius, open sky, line of sight.
        static SpotProbe Probe(SpawnKind kind, Vector3 at, Quaternion rot, Vector3 half, float avoidRadius, out float groundY)
        {
            var p = new SpotProbe(); groundY = at.y;
            var right = rot * Vector3.right; var fwd = rot * Vector3.forward;
            var pts = new[] { at, at + right * half.x + fwd * half.z, at - right * half.x + fwd * half.z, at + right * half.x - fwd * half.z, at - right * half.x - fwd * half.z };
            var h = new float[5]; Vector3 centreNormal = Vector3.up;
            for (int i = 0; i < pts.Length; i++)
            {
                if (!Physics.Raycast(pts[i] + Vector3.up * 80f, Vector3.down, out var hit, 200f, GroundMask, QueryTriggerInteraction.Ignore)) { p.Ground = false; return p; }
                h[i] = hit.point.y; if (i == 0) centreNormal = hit.normal;
            }
            groundY = h.Max();
            float front = (h[1] + h[2]) * 0.5f, back = (h[3] + h[4]) * 0.5f, rgt = (h[1] + h[3]) * 0.5f, lft = (h[2] + h[4]) * 0.5f;
            float sz = Mathf.Rad2Deg * Mathf.Atan2(Mathf.Abs(front - back), 2f * half.z), sx = Mathf.Rad2Deg * Mathf.Atan2(Mathf.Abs(rgt - lft), 2f * half.x);
            p.SlopeDeg = Mathf.Max(sz, sx, Vector3.Angle(centreNormal, Vector3.up));
            var ground = new Vector3(at.x, h[0], at.z);
            float depth = 0f;
            try { if (WaterLevel.IsInWater(ground + Vector3.up * 0.05f, out depth)) p.WaterDepth = Mathf.Max(0.05f, depth); } catch { }
            float height = Mathf.Max(half.y * 2f, kind == SpawnKind.Helicopter ? 4f : 2.5f);
            var boxCentre = new Vector3(at.x, groundY + 0.35f + height * 0.5f, at.z);
            p.GeometryClear = !Physics.CheckBox(boxCentre, new Vector3(half.x, height * 0.5f, half.z), rot, GroundMask, QueryTriggerInteraction.Ignore);
            p.ActorsClear = !Physics.CheckSphere(ground + Vector3.up * 1f, Mathf.Max(avoidRadius, new Vector2(half.x, half.z).magnitude), ActorVehicleMask, QueryTriggerInteraction.Ignore);
            if (kind == SpawnKind.Helicopter)
                p.SkyClear = !Physics.Raycast(new Vector3(at.x, groundY + height + 0.5f, at.z), Vector3.up, 40f, GroundMask, QueryTriggerInteraction.Ignore);
            var target = ground + Vector3.up * 1.5f;
            p.InSight = !Physics.Linecast(Eye(), target, GroundMask, QueryTriggerInteraction.Ignore);
            return p;
        }

        // ---------- SO-03 vehicle drops ----------
        public static float FootprintRadius(GameObject prefab)
        {
            var v = prefab != null ? prefab.GetComponent<Vehicle>() : null;
            if (v == null) return 3f;
            var h = Footprint(prefab, v);
            return Mathf.Max(v.CalculateAvoidanceRadius(), new Vector2(h.x, h.z).magnitude);
        }

        // A landing spot for a dropped vehicle at (or near) a marked point: the same footprint checks as the spawner,
        // no line-of-sight rule, and open sky up to skyHeight (parachutes and landing helicopters come from above).
        // The spawner's context and limits don't apply (drops have their own rules in So03Drops).
        public static SpawnPlan PlanDrop(GameObject prefab, Vector3 point, Vector3 facing, IList<float[]> offsets, float skyHeight)
        {
            prefab = OwnVehicles.Ours(prefab);
            var plan = new SpawnPlan { Prefab = prefab, Kind = Kind(prefab) };
            try
            {
                var v = prefab.GetComponent<Vehicle>();
                if (v == null) { plan.Reason = "Not a vehicle"; return plan; }
                plan.HalfExtents = Footprint(prefab, v);
                facing.y = 0f; if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
                var rot = Quaternion.LookRotation(facing.normalized, Vector3.up);
                var kind = plan.Kind == SpawnKind.Helicopter ? SpawnKind.Helicopter : SpawnKind.Ground;
                var reasons = new List<string>();
                foreach (var o in offsets)
                {
                    var at = new Vector3(point.x + o[0], point.y + 2f, point.z + o[1]);
                    var probe = Probe(kind, at, rot, plan.HalfExtents, v.CalculateAvoidanceRadius(), out float groundY);
                    probe.InSight = true;
                    probe.SkyClear = probe.Ground && !Physics.SphereCast(new Vector3(at.x, groundY + plan.HalfExtents.y * 2f + 1f, at.z), Mathf.Min(3f, Mathf.Max(plan.HalfExtents.x, plan.HalfExtents.z)), Vector3.up, out _, skyHeight, GroundMask, QueryTriggerInteraction.Ignore);
                    var verdict = VehicleSpawnModel.Judge(SpawnKind.Helicopter, false, probe) == "sky" ? "sky" : VehicleSpawnModel.Judge(kind, v.IsAmphibious(), probe);
                    if (verdict != null) { reasons.Add(verdict); continue; }
                    plan.Ok = true; plan.Rotation = rot; plan.GroundY = groundY;
                    plan.Position = new Vector3(at.x, groundY + 0.3f, at.z);
                    plan.Where = "";
                    return plan;
                }
                plan.Reason = "No room there: " + VehicleSpawnModel.Word(VehicleSpawnModel.NoSpotReason(kind, reasons) ?? "");
                var key = reasons.GroupBy(r => r).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
                plan.Reason = "No room for it there: " + VehicleSpawnModel.Word(key);
            }
            catch (Exception e) { plan.Ok = false; plan.Reason = "Placement failed (see log)"; Plugin.Log.LogWarning("[SO03] plan drop " + (prefab != null ? prefab.name : "?") + ": " + e); }
            return plan;
        }

        // SpecOpsMode.InitiaizeSpawnPoints gives every spawn point to the defenders and switches off every spawner that
        // isn't a transport, so in Spec Ops neither the owner nor the enabled flag says whether a site can be used.
        static bool AnySite => GameModeBase.activeGameMode is SpecOpsMode;

        // Aircraft and boats: only at the map's own spawners of that kind whose spawn point the player's team holds
        // (Spec Ops: whoever holds it).
        static void PlanSite(SpawnPlan plan, Vehicle v)
        {
            int team = LocalPlayer.actor.team; bool any = AnySite; var me = LocalPlayer.actor.Position();
            var all = UnityEngine.Object.FindObjectsOfType<VehicleSpawner>();
            var sites = new List<VehicleSpawner>(); var probes = new List<SiteProbe>();
            foreach (var s in all)
            {
                if (s == null || !(any ? s.gameObject.activeInHierarchy : s.isActiveAndEnabled)) continue;
                bool fits = plan.Kind == SpawnKind.Plane
                    ? s.typeToSpawn == VehicleSpawner.VehicleSpawnType.AttackPlane || s.typeToSpawn == VehicleSpawner.VehicleSpawnType.BomberPlane
                    : VehicleSpawner.TypeIsWatercraft(s.typeToSpawn);
                if (!fits) continue;
                sites.Add(s);
                probes.Add(new SiteProbe
                {
                    Friendly = s.spawnPoint != null && s.spawnPoint.owner == team,
                    Blocked = Physics.CheckSphere(s.transform.position, v.CalculateAvoidanceRadius(), ActorVehicleMask, QueryTriggerInteraction.Ignore),
                    Distance = Vector3.Distance(me, s.transform.position),
                    Name = s.spawnPoint != null ? SquadOrders.FlagName(s.spawnPoint) : "",
                });
            }
            int i = VehicleSpawnModel.PickSite(plan.Kind, probes, any, out var why);
            if (i < 0) { plan.Reason = why; return; }
            var site = sites[i];
            plan.Ok = true; plan.Site = site;
            plan.Rotation = site.transform.rotation;
            plan.Position = site.transform.position + site.transform.localToWorldMatrix.MultiplyVector(v.spawnPositionOffset);   // as VehicleSpawner.SpawnVehicle
            plan.Distance = probes[i].Distance;
            plan.Where = VehicleSpawnModel.SiteWhere(plan.Kind, probes[i].Name, plan.Distance, probes[i].Friendly);
        }

        // Re-measures the planned spot right before creating anything. null = still good.
        static string Revalidate(SpawnPlan plan)
        {
            var why = Unavailable() ?? VehicleSpawnModel.KindUnsupported(plan.Kind);
            if (why != null) return why;
            Counts(out var u, out var t);
            why = VehicleSpawnModel.LimitReason(u, t);
            if (why != null) return why;
            var v = plan.Prefab.GetComponent<Vehicle>();
            if (plan.Site != null)
            {
                if (!AnySite && (plan.Site.spawnPoint == null || plan.Site.spawnPoint.owner != LocalPlayer.actor.team)) return "That spawn is no longer your team's";
                if (Physics.CheckSphere(plan.Site.transform.position, v.CalculateAvoidanceRadius(), ActorVehicleMask, QueryTriggerInteraction.Ignore)) return "That spawn is occupied right now";
                return null;
            }
            var at = new Vector3(plan.Position.x, plan.GroundY, plan.Position.z);
            var probe = Probe(plan.Kind, at, plan.Rotation, plan.HalfExtents, v.CalculateAvoidanceRadius(), out _);
            var verdict = VehicleSpawnModel.Judge(plan.Kind, v.IsAmphibious(), probe);
            return verdict == null ? null : "That spot is no longer clear: " + VehicleSpawnModel.Word(verdict);
        }

        // ---------- creating ----------
        // One confirmed action = at most one vehicle. Returns the vehicle, or null with the reason (nothing created).
        public static Vehicle Spawn(SpawnPlan plan, out string reason)
        {
            reason = null;
            if (spawning) { reason = "Already spawning"; return null; }
            if (plan == null || plan.Prefab == null || !plan.Ok) { reason = plan != null && plan.Reason.Length > 0 ? plan.Reason : "Nothing to spawn"; Refused++; return null; }
            spawning = true;
            GameObject go = null;
            try
            {
                reason = Revalidate(plan);
                if (reason != null) { Refused++; Plugin.Log.LogInfo("[Spawner] refused " + plan.Prefab.name + ": " + reason); return null; }
                go = UnityEngine.Object.Instantiate(plan.Prefab, plan.Position, plan.Rotation);
                var v = go.GetComponent<Vehicle>();
                if (v == null) { UnityEngine.Object.Destroy(go); reason = "Not a vehicle"; Refused++; return null; }
                if (plan.Site == null) SettleOnGround(go, plan.GroundY);
                ledger.Add(new Tracked { V = v, Name = plan.Prefab.name, At = Time.time });
                Spawned++;
                Counts(out var u, out var t);
                Plugin.Log.LogInfo("[Spawner] ok " + plan.Prefab.name + " (" + plan.Kind + ") " + plan.Where + " at " + go.transform.position.ToString("F1")
                    + (plan.Site != null ? " site " + plan.Site.name : "") + "; unused " + u + "/" + VehicleSpawnModel.MaxUnused + ", total " + t + "/" + VehicleSpawnModel.MaxTotal);
                return v;
            }
            catch (Exception e)
            {
                reason = "Spawning failed (see log)"; Refused++;
                Plugin.Log.LogWarning("[Spawner] spawn " + plan.Prefab.name + ": " + e);
                return go != null ? go.GetComponent<Vehicle>() : null;   // created but a later step failed: it stays (never removed)
            }
            finally { spawning = false; }
        }

        // Prefab pivots differ (bottom, centre); put the lowest solid collider 0.15 m above the ground so it settles
        // without being pushed out of the terrain.
        static void SettleOnGround(GameObject go, float groundY)
        {
            Physics.SyncTransforms();
            bool any = false; Bounds b = new Bounds();
            foreach (var c in go.GetComponentsInChildren<Collider>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            if (!any) return;
            float dy = groundY + 0.15f - b.min.y;
            if (Mathf.Abs(dy) > 0.01f && Mathf.Abs(dy) < 30f) go.transform.position += Vector3.up * dy;
        }

        // ---------- developer probe (no vehicle is created) ----------
        public static string ProbeReport()
        {
            var sb = new System.Text.StringBuilder();
            var c = Context();
            sb.AppendLine("UX-V01c spawn probe, Reloaded " + Plugin.Version + ", " + DateTime.Now.ToString("u"));
            sb.AppendLine("context: in match " + c.InMatch + ", co-op " + c.Coop + ", battle " + c.Battle + ", spec ops " + c.SpecOps + " (" + c.ModeName + "), alive " + c.Alive + ", on foot " + c.OnFoot + " -> " + (VehicleSpawnModel.Unavailable(c) ?? "available"));
            sb.AppendLine("limits: " + LimitsLine());
            if (LocalPlayer.actor != null) sb.AppendLine("player at " + LocalPlayer.actor.Position().ToString("F1") + ", facing " + Facing().ToString("F2") + ", team " + LocalPlayer.actor.team);
            int ok = 0, n = 0; var notOk = new Dictionary<string, int>();
            foreach (var x in VehicleCatalog.All())
            {
                var p = x.Info.prefab; n++;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var plan = Plan(p);
                if (plan.Ok) ok++; else { int k; notOk.TryGetValue(plan.Reason, out k); notOk[plan.Reason] = k + 1; }
                sb.AppendLine(string.Format("{0,-40} {1,-10} foot {2:F1}x{3:F1}x{4:F1} {5,6:F1} ms  {6}", p.name + " @" + VehicleCatalog.Source(x.Info), plan.Kind,
                    plan.HalfExtents.x * 2, plan.HalfExtents.z * 2, plan.HalfExtents.y * 2, sw.Elapsed.TotalMilliseconds, plan.Ok ? "OK " + plan.Where : "NO " + plan.Reason));
            }
            sb.AppendLine(ok + " of " + n + " installed vehicles and turrets placeable here (turrets are counted and refused)");
            foreach (var kv in notOk) sb.AppendLine("  not placeable: " + kv.Value + " x " + kv.Key);
            return sb.ToString();
        }
    }
}
