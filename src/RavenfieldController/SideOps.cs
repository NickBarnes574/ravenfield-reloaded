// The shared ground of the pilot rescue and the radar sabotage (rules in SideOpsModel.cs): which of the two a mission has,
// places to put things, enemies who guard them, and pieces of the game's own vehicles for wrecks and smoke.
// Single player, Enhanced only. Logs go to BepInEx/so01/enhanced-*.txt. A failure stops only the objective it is in.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.SideOpsModel;

namespace RavenfieldController
{
    internal static class SideOps
    {
        internal const int Ground = 2232321, Level = 4194305, Solid = 5376;      // the game's masks: standing, level + terrain, what blocks a spawning vehicle

        internal static SpecOpsMode So;
        internal static int Density;
        internal static float PlayStart;                     // -1 = you don't have control yet
        static readonly List<Squad> guards = new List<Squad>();
        static uint homeArea;

        public static void Reset()
        {
            So = null; Density = 0; PlayStart = -1f; guards.Clear(); homeArea = 0;
            PilotRescue.Reset(); RadarSabotage.Reset();
        }

        public static void Begin(SpecOpsMode mode, So01Settings s, List<So01Flag> flags, So01Plan plan, bool tiny, bool coop)
        {
            string noPilot = M.Problem(s, s.Pilot, tiny, coop), noRadar = M.Problem(s, s.Radar, tiny, coop);
            if (noPilot != null) So01Director.Write("Pilot rescue: none, " + noPilot);
            if (noRadar != null) So01Director.Write("Radar sabotage: none, " + noRadar);
            if (noPilot != null && noRadar != null) return;
            try
            {
                So = mode; Density = s.Density;
                bool pilot, radar;
                M.Roll(s.Density, noPilot == null, noRadar == null, new System.Random(plan.Seed ^ 0x5111), out pilot, out radar);
                So01Director.Write("Side operations this mission: pilot rescue " + (pilot ? "yes" : "no") + ", radar sabotage " + (radar ? "yes" : "no"));
                homeArea = ImInsertion.AreaAt(mode.attackerSpawnPosition);
                So02Rewards.Bind(mode);
                if (radar) RadarSabotage.Begin(flags, plan);
                if (pilot) PilotRescue.Begin(plan.Seed);
            }
            catch (Exception e) { So01Director.Write("Side operations FAILED in setup, none this mission: " + e); Plugin.Log.LogWarning("[SideOps] setup failed: " + e.Message); PilotRescue.Reset(); RadarSabotage.Reset(); }
        }

        // Every frame from So01Director.Run.
        public static void Update(SpecOpsMode mode)
        {
            if (So == null || mode != So) return;
            if (PlayStart < 0f) { if (!So01Director.Bool(So, "gameIsRunning")) return; PlayStart = Time.time; }
            RadarSabotage.Update();
            PilotRescue.Update();
        }

        internal static bool Exfil { get { return So01Director.Bool(So, "exfiltrationSpawned"); } }

        // Native rule for scenario squads: alert guards rule out a stealth victory.
        public static bool Alert { get { return guards.Any(q => q.isAlert && q.members.Any(m => m != null && m.actor != null && !m.actor.dead)); } }

        public static string Summary() { return PilotRescue.Summary() + RadarSabotage.Summary(); }

        // ---------- places ----------
        internal static bool Drop(Vector3 p, float up, float down, out RaycastHit hit) { return Physics.Raycast(p + Vector3.up * up, Vector3.down, out hit, up + down, Ground, QueryTriggerInteraction.Ignore); }

        // Measures a place and moves it onto the ground. Stops at the first cheap reason against it.
        internal static string Check(ref Vector3 p, bool wreck, float ring, float room)
        {
            var s = new SideSpot();
            Vector3 q;
            s.Gap = So01Director.SnapWalkable(p, out q);
            if (s.Gap >= 0f && So01Director.Ground(p, q) <= 25f) { s.Gap = 0f; p = q; }       // anywhere near is as good
            RaycastHit hit;
            if (Drop(p, 1.5f, 4f, out hit)) p = hit.point; else s.Gap = -1f;
            var at = p;
            s.Insertion = So01Director.Ground(p, So.attackerSpawnPosition);
            s.Objective = So.activeScenarios.Where(x => x != null && x.spawn != null).Select(x => So01Director.Ground(x.spawn.transform.position, at)).DefaultIfEmpty(9999f).Min();
            s.Flag = ActorManager.instance.spawnPoints.Where(x => x != null).Select(x => So01Director.Ground(x.transform.position, at)).DefaultIfEmpty(9999f).Min();
            s.Player = LocalPlayer.actor != null && PlayStart >= 0f ? So01Director.Ground(LocalPlayer.actor.Position(), p) : 9999f;
            var why = M.SpotProblem(s, wreck);
            if (why != null) return why;
            s.SameArea = homeArea == 0 || ImInsertion.AreaAt(p) == homeArea;
            s.Water = WaterLevel.IsInWater(p + Vector3.up * 0.3f);
            if (Drop(p, 60f, 1f, out hit)) s.Roof = hit.point.y - p.y;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * 2f * Mathf.PI;
                s.Slope = Drop(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring, 4f, 5f, out hit) ? Mathf.Max(s.Slope, Mathf.Abs(hit.point.y - p.y)) : 99f;
            }
            s.Clear = !Physics.CheckSphere(p + Vector3.up * (room + 0.8f), room, Solid | Level, QueryTriggerInteraction.Ignore);
            s.Seen = So04Encounters.Seen(p);
            return M.SpotProblem(s, wreck);
        }

        // ---------- enemies ----------
        // A squad that walks to a point and guards it. Returns what was made, null = no room or no unseen place.
        internal static List<Actor> Guard(string what, Vector3 post, int wanted, float min, float max, System.Random rng)
        {
            int n = M.Fit(wanted, So01Director.DefendersCounted(So.defendingTeam), So01ProbeModel.CapSingle);
            if (n < 2) { So01Director.Write("[" + So01Director.Now() + "] " + what + ": no guards, the enemy limit is full"); return null; }
            for (int i = 0; i < 12; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2; float d = min + (float)rng.NextDouble() * (max - min);
                Vector3 q;
                float gap = So01Director.SnapWalkable(post + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * d, out q);
                if (gap < 0f || gap > 8f || Mathf.Abs(q.y - post.y) > 20f || WaterLevel.IsInWater(q) || So04Encounters.Seen(q)) continue;
                if (homeArea != 0 && ImInsertion.AreaAt(q) != homeArea) continue;
                if (LocalPlayer.actor != null && So01Director.Ground(q, LocalPlayer.actor.Position()) < 80f) continue;
                var at = new List<Vector3>();
                for (int k = 0; k < n; k++)
                {
                    Vector3 p; float g = So01Director.SnapWalkable(q + new Vector3((k % 3 - 1) * 2f, 0f, (k / 3) * 2f), out p);
                    at.Add(g >= 0f && g < 3f ? p : q);
                }
                string note;
                var made = So04Encounters.Bots(at, false, true, false, out note);
                try
                {
                    var o = new Order(Order.OrderType.Move, null, null, enabled: true);
                    o.SetOverrideTargetPosition(post);
                    float nd; var sq = new Squad(made, So02Rewards.Nearest(post, out nd), o, null, 0f) { allowRequestNewOrders = false };
                    sq.SetNotAlert(limitSpeed: true);
                    guards.Add(sq);
                }
                catch { foreach (var x in made) try { if (x != null && !x.dead) x.KillSilently(); } catch { } throw; }
                So01Director.Write("[" + So01Director.Now() + "] " + what + ": " + made.Count + " enemies from " + d.ToString("0") + " m away");
                return made;
            }
            So01Director.Write("[" + So01Director.Now() + "] " + what + ": no unseen place for guards");
            return null;
        }

        // ---------- pieces of the game's own vehicles ----------
        // The look of a vehicle without any of its scripts: meshes and solid colliders only, burnt.
        internal static GameObject Wreck(GameObject prefab, Vector3 at, Quaternion turn)
        {
            var root = new GameObject("Reloaded wreck");
            try
            {
                var skip = new HashSet<Renderer>();                       // the coarser copies for far away
                foreach (var g in prefab.GetComponentsInChildren<LODGroup>(true))
                {
                    var l = g.GetLODs();
                    for (int i = 1; i < l.Length; i++) foreach (var r in l[i].renderers) if (r != null && !l[0].renderers.Contains(r)) skip.Add(r);
                }
                Bounds b = new Bounds(); int n = 0;
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    if (n >= 150 || skip.Contains(r) || !r.enabled || !Shown(r.transform, prefab.transform)) continue;
                    var f = r.GetComponent<MeshFilter>(); var s = r as SkinnedMeshRenderer;
                    var mesh = s != null ? s.sharedMesh : r is MeshRenderer && f != null ? f.sharedMesh : null;
                    if (mesh == null) continue;
                    var c = Copy(r.transform, prefab.transform, root.transform);
                    c.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var m = c.AddComponent<MeshRenderer>();
                    m.sharedMaterials = r.sharedMaterials;
                    foreach (var x in m.materials) if (x != null && x.HasProperty("_Color")) x.color = Color.Lerp(x.color, Theme.Background, 0.8f);
                    if (n++ == 0) b = m.bounds; else b.Encapsulate(m.bounds);
                }
                if (n == 0) throw new Exception(prefab.name + " has nothing to show");
                int solid = 0;
                foreach (var c in prefab.GetComponentsInChildren<Collider>(true))
                {
                    if (c.isTrigger || !c.enabled || !Shown(c.transform, prefab.transform)) continue;
                    var box = c as BoxCollider; var cap = c as CapsuleCollider; var mc = c as MeshCollider;
                    if (box != null) { var x = Copy(c.transform, prefab.transform, root.transform).AddComponent<BoxCollider>(); x.center = box.center; x.size = box.size; solid++; }
                    else if (cap != null) { var x = Copy(c.transform, prefab.transform, root.transform).AddComponent<CapsuleCollider>(); x.center = cap.center; x.radius = cap.radius; x.height = cap.height; x.direction = cap.direction; solid++; }
                    else if (mc != null && mc.sharedMesh != null && mc.sharedMesh.isReadable) { var x = Copy(c.transform, prefab.transform, root.transform).AddComponent<MeshCollider>(); x.convex = true; x.sharedMesh = mc.sharedMesh; solid++; }
                }
                if (solid == 0) { var x = root.AddComponent<BoxCollider>(); x.center = b.center; x.size = b.size * 0.6f; }
                root.transform.rotation = turn;
                // Its lowest point a little under the ground.
                float low = float.MaxValue;
                foreach (var r in root.GetComponentsInChildren<Renderer>()) low = Mathf.Min(low, r.bounds.min.y);
                root.transform.position = at + Vector3.down * (low + 0.4f);
                return root;
            }
            catch { UnityEngine.Object.Destroy(root); throw; }
        }

        static bool Shown(Transform t, Transform root) { for (; t != null && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false; return true; }

        static GameObject Copy(Transform from, Transform prefab, Transform root)
        {
            var g = new GameObject(from.name);
            g.transform.SetParent(root, false);
            g.transform.localPosition = prefab.InverseTransformPoint(from.position);
            g.transform.localRotation = Quaternion.Inverse(prefab.rotation) * from.rotation;
            var a = from.lossyScale; var b = prefab.lossyScale;
            g.transform.localScale = new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
            return g;
        }

        // How far it reaches to the sides from a point.
        internal static float Reach(GameObject g, Vector3 from)
        {
            float r = 2f;
            foreach (var x in g.GetComponentsInChildren<Renderer>()) { var b = x.bounds; r = Mathf.Max(r, So01Director.Ground(b.center, from) + Mathf.Min(6f, Mathf.Max(b.extents.x, b.extents.z))); }
            return Mathf.Min(r, 14f);
        }

        // The game's own vehicle fire and smoke, burning on. The particle module isn't in the build's references: reflection.
        internal static void Burn(GameObject vehiclePrefab, Transform on, Vector3 at)
        {
            var v = vehiclePrefab != null ? vehiclePrefab.GetComponent<Vehicle>() : null;
            if (v == null) return;
            foreach (var name in new[] { "smokeParticles", "fireParticles" })
                try
                {
                    var from = AccessTools.Field(typeof(Vehicle), name).GetValue(v) as Component;
                    if (from == null) continue;
                    var g = UnityEngine.Object.Instantiate(from.gameObject, at, from.transform.rotation);
                    g.transform.SetParent(on, true);
                    g.SetActive(true);
                    foreach (var p in g.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetType().Name == "ParticleSystem"))
                    {
                        var main = p.GetType().GetProperty("main").GetValue(p, null);
                        main.GetType().GetProperty("loop").SetValue(main, true, null);
                        p.GetType().GetMethod("Play", Type.EmptyTypes).Invoke(p, null);
                    }
                }
                catch (Exception e) { So01Director.Write("  no " + name + ": " + e.Message); }
        }

        internal static GameObject AnyAircraft(int team, System.Random rng)
        {
            var l = new List<GameObject>();
            foreach (var slot in new[] { VehicleSpawner.VehicleSpawnType.AttackHelicopter, VehicleSpawner.VehicleSpawnType.AttackPlane, VehicleSpawner.VehicleSpawnType.TransportHelicopter })
                foreach (var i in GameManager.instance.gameInfo.team[team].vehicleSlot[slot].All())
                    if (i != null && i.prefab != null && i.prefab.GetComponent<Vehicle>() != null) l.Add(i.prefab);
            return l.Count == 0 ? So.exfilHelicopterPrefab : l[rng.Next(l.Count)];
        }

        internal static void Finish(ObjectiveEntry e, string text, bool done)
        {
            if (e == null) return;
            e.SetText(text);
            if (done) e.SetCompleted(); else e.SetFailed();
            e.DropWorldTarget();                                          // never Remove(): see So08Convoy.Stop
        }
    }
}
