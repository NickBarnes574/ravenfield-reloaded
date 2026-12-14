// UX-V01a (developer-only audit tooling; not a feature, never shipped in a release). Two read-only probes:
// 1. VehicleTour: Shift + review key (Shift+F6) while the team editor is open shoots the current VEHICLES tab
//    states (Eagle/Raven, vehicle and turret slots, MADE FOR / ALL view, empty search, bulk menu, glyph pass) at
//    every Debug.ReviewResolutions size, and writes BepInEx/uxv01/vehicle-inventory-<ver>.txt (every installed
//    vehicle and turret with real prefab facts, both teams' slot assignments, identity collisions, timings).
//    The team is never changed: the tour only sets view state (slot focus, search text, view chip), restored after.
// 2. DumpMatch: Shift+F6 in a match also writes BepInEx/uxv01/vehicle-match-<map>.txt (game mode, map vehicle
//    spawners, water and pathfinding facts, live vehicles, and a placement probe around the player). It only
//    raycasts and overlap-tests; it never spawns, moves or destroys anything.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace RavenfieldController
{
    internal static class VehicleAudit
    {
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        static string Dir() => Path.Combine(BepInEx.Paths.BepInExRootPath, "uxv01");

        static void Write(string name, StringBuilder sb)
        {
            try
            {
                Directory.CreateDirectory(Dir());
                File.WriteAllText(Path.Combine(Dir(), name), sb.ToString());
                Plugin.Log.LogInfo("[V01a] wrote uxv01/" + name);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[V01a] write " + name + ": " + e.Message); }
        }

        static string F(float v) => v.ToString("0.##", inv);
        static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        // ================= installed vehicles =================
        internal class Found { public VehicleInfo info; public bool turret; public string madeFor; public string origin; }

        // Same sources as the team editor's "made for" lists: official defaults, unlocked secrets, loaded mods.
        internal static List<Found> Installed()
        {
            var list = new List<Found>();
            var am = ActorManager.instance; var mm = ModManager.instance;
            try
            {
                for (int i = 0; i < VehicleSpawner.ALL_VEHICLE_TYPES.Length && am != null && i < am.defaultVehiclePrefabs.Length; i++)
                {
                    var vi = VehicleInfo.GetFromPrefab(am.defaultVehiclePrefabs[i]);
                    if (vi != null) list.Add(new Found { info = vi, madeFor = VehicleSpawner.ALL_VEHICLE_TYPES[i].ToString(), origin = "official" });
                }
                for (int i = 0; i < TurretSpawner.ALL_TURRET_TYPES.Length && am != null && i < am.defaultTurretPrefabs.Length; i++)
                {
                    var vi = VehicleInfo.GetFromPrefab(am.defaultTurretPrefabs[i]);
                    if (vi != null) list.Add(new Found { info = vi, turret = true, madeFor = TurretSpawner.ALL_TURRET_TYPES[i].ToString(), origin = "official" });
                }
                if (mm != null && mm.secretVehicles != null)
                    foreach (ModManager.SecretVehicleUnlocks u in Enum.GetValues(typeof(ModManager.SecretVehicleUnlocks)))
                    {
                        if ((int)u >= mm.secretVehicles.Length) continue;
                        var e = mm.secretVehicles[(int)u];
                        if (e == null || e.vehicle == null) continue;
                        list.Add(new Found { info = e.vehicle, turret = e.isTurret, madeFor = e.isTurret ? e.turretType.ToString() : e.vehicleType.ToString(), origin = PlayerPrefs.HasKey(u.ToString()) ? "secret (unlocked)" : "secret (LOCKED, not offered)" });
                    }
                if (mm != null && mm.loadedVehicleData != null)
                    foreach (var e in mm.loadedVehicleData)
                        if (e != null && e.vehicle != null)
                            list.Add(new Found { info = e.vehicle, turret = e.isTurret, madeFor = e.isTurret ? e.turretType.ToString() : e.vehicleType.ToString(), origin = "mod" });
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[V01a] installed: " + ex.Message); }
            return list;
        }

        static string Source(VehicleInfo vi)
        {
            var m = vi.sourceMod;
            if (m == null || m.isOfficialContent) return "Official";
            string id = "";
            // Reflection: the Steamworks assembly is not a build reference.
            try { var ws = HarmonyLib.Traverse.Create(m).Field("workshopItemId").Field("m_PublishedFileId").GetValue<ulong>(); id = ws != 0 ? " ws:" + ws : " dir:" + m.directoryName; } catch { }
            return (m.title ?? "?") + id;
        }

        static string Tier(int team, Found f)
        {
            try
            {
                var ti = GameManager.instance.gameInfo.team[team];
                var all = new List<string>();
                if (f.turret) { foreach (var t in TurretSpawner.ALL_TURRET_TYPES) if (ti.turretSlot[t].IsAvailable(f.info, out var tier)) all.Add(t + ":" + tier); }
                else { foreach (var t in VehicleSpawner.ALL_VEHICLE_TYPES) if (ti.vehicleSlot[t].IsAvailable(f.info, out var tier)) all.Add(t + ":" + tier); }
                return all.Count == 0 ? "-" : string.Join(" ", all.ToArray());
            }
            catch { return "?"; }
        }

        static string Facts(VehicleInfo vi)
        {
            try
            {
                var v = vi.prefab.GetComponent<Vehicle>();
                if (v == null) return "no Vehicle component";
                int weapons = 0; var roles = new List<string>();
                foreach (var s in v.seats)
                {
                    if (s == null) continue;
                    int w = s.weapons != null ? s.weapons.Length : 0; weapons += w;
                    roles.Add((s.name ?? "seat") + (w > 0 ? "[" + w + "w]" : ""));
                }
                return "class=" + v.GetType().Name + " aircraft=" + v.IsAircraft() + " water=" + v.IsWatercraft() + " amphib=" + v.IsAmphibious()
                    + " seats=" + v.seats.Count + " weapons=" + weapons + " hp=" + F(v.maxHealth) + " armorDamagedBy=" + v.armorDamagedBy
                    + " ai=" + v.aiType + " avoid=" + V(v.avoidanceSize) + " r=" + F(v.CalculateAvoidanceRadius()) + " spawnOffset=" + V(v.spawnPositionOffset)
                    + " seatNames=" + string.Join("|", roles.ToArray());
            }
            catch (Exception e) { return "facts failed: " + e.Message; }
        }

        internal static void DumpInventory(List<string> timings)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# UX-V01a vehicle inventory  ·  Reloaded " + Plugin.Version + "  ·  " + DateTime.UtcNow.ToString("u", inv));
            var all = Installed();
            var gi = GameManager.instance != null ? GameManager.instance.gameInfo : null;
            sb.AppendLine("teams: 0=" + GameManager.instance.GetTeamName(0) + " 1=" + GameManager.instance.GetTeamName(1));
            sb.AppendLine("installed entries: " + all.Count + " (vehicles " + all.Count(f => !f.turret) + ", turrets " + all.Count(f => f.turret) + ")");
            sb.AppendLine();
            sb.AppendLine("## Totals by made-for type");
            foreach (var g in all.GroupBy(f => (f.turret ? "turret " : "vehicle ") + f.madeFor).OrderBy(g => g.Key))
                sb.AppendLine(g.Key + ": " + g.Count() + "  (official " + g.Count(f => f.origin == "official") + ", mod " + g.Count(f => f.origin == "mod") + ", secret " + g.Count(f => f.origin.StartsWith("secret")) + ")");
            sb.AppendLine();
            sb.AppendLine("## Totals by source");
            foreach (var g in all.GroupBy(f => Source(f.info)).OrderByDescending(g => g.Count()))
                sb.AppendLine(g.Count() + "  " + g.Key);
            sb.AppendLine();
            sb.AppendLine("## Identity collisions (same prefab name in more than one source; the game's team files key on prefab name + source)");
            int coll = 0;
            foreach (var g in all.GroupBy(f => f.info.prefab != null ? f.info.prefab.name : "?").Where(g => g.Select(f => Source(f.info)).Distinct().Count() > 1))
            { coll++; sb.AppendLine(g.Key + ": " + string.Join(" / ", g.Select(f => Source(f.info)).Distinct().ToArray())); }
            foreach (var g in all.GroupBy(f => f.info.name ?? "").Where(g => g.Select(f => f.info.prefab).Distinct().Count() > 1))
            { coll++; sb.AppendLine("display name '" + g.Key + "' on " + g.Select(f => f.info.prefab).Distinct().Count() + " prefabs: " + string.Join(" / ", g.Select(f => Source(f.info)).Distinct().ToArray())); }
            if (coll == 0) sb.AppendLine("none");
            sb.AppendLine();
            sb.AppendLine("## Slot contents now (team: type -> vehicles@tier)");
            for (int t = 0; t < 2 && gi != null; t++)
            {
                foreach (var type in VehicleSpawner.ALL_VEHICLE_TYPES)
                {
                    var si = gi.team[t].vehicleSlot[type];
                    var names = new List<string>();
                    foreach (RarityTier r in RarityTierUtils.AllTiers()) foreach (var v in si.GetVehiclesInTier(r)) names.Add((v.name ?? "?") + "@" + r);
                    sb.AppendLine(t + " " + type + ": " + (names.Count == 0 ? "(empty: maps spawn nothing here)" : string.Join(", ", names.ToArray())));
                }
                foreach (var type in TurretSpawner.ALL_TURRET_TYPES)
                {
                    var si = gi.team[t].turretSlot[type];
                    var names = new List<string>();
                    foreach (RarityTier r in RarityTierUtils.AllTiers()) foreach (var v in si.GetVehiclesInTier(r)) names.Add((v.name ?? "?") + "@" + r);
                    sb.AppendLine(t + " turret " + type + ": " + (names.Count == 0 ? "(empty)" : string.Join(", ", names.ToArray())));
                }
            }
            sb.AppendLine();
            sb.AppendLine("## Every entry: madeFor | name | prefab | source | origin | team0 slots | team1 slots | facts");
            foreach (var f in all)
                sb.AppendLine((f.turret ? "T " : "V ") + f.madeFor + " | " + (f.info.name ?? "?") + " | " + (f.info.prefab != null ? f.info.prefab.name : "?") + " | " + Source(f.info) + " | " + f.origin
                    + " | " + Tier(0, f) + " | " + Tier(1, f) + " | " + Facts(f.info));
            sb.AppendLine();
            sb.AppendLine("## Thumbnail render (GamePreview.RenderVehiclePreview, 512x512, the team editor's path)");
            var sw = new Stopwatch();
            int n = 0;
            foreach (var f in all)
            {
                if (n >= 8 || f.info.prefab == null) break;
                try
                {
                    var tex = new Texture2D(512, 512, TextureFormat.ARGB32, false, false);
                    sw.Reset(); sw.Start();
                    GamePreview.RenderVehiclePreview(f.info.prefab, -1, tex);
                    sw.Stop();
                    sb.AppendLine(F((float)sw.Elapsed.TotalMilliseconds) + " ms  " + f.info.name);
                    UnityEngine.Object.Destroy(tex);
                    n++;
                }
                catch (Exception e) { sb.AppendLine("render failed: " + e.Message); break; }
            }
            sb.AppendLine("RuntimePortraitGenerator present in menu: " + (RuntimePortraitGenerator.instance != null));
            if (timings != null && timings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Team editor VEHICLES rebuild timings (tour steps; cards are rebuilt from scratch on every slot change)");
                foreach (var t in timings) sb.AppendLine(t);
            }
            Write("vehicle-inventory-" + Plugin.Version + ".txt", sb);
        }

        // ================= capture tour (team editor open) =================
        static int startW, startH, startTeam;
        static FullScreenMode startMode;
        static readonly List<string> timings = new List<string>();

        static void Step(List<KeyValuePair<string, Action>> p, string name, Action a) { p.Add(new KeyValuePair<string, Action>(name, a)); }

        static void Show(int team, string slot, int view, string search, bool card, string label)
        {
            var te = TeamEditor.Instance;
            if (!te.IsOpen) return;
            while (Kit.Top != null && Kit.Top != te) Kit.Top.Close();
            var sw = Stopwatch.StartNew();
            int cards = te.ReviewVehicles(team, slot, view, search, card);
            sw.Stop();
            timings.Add(label + ": " + cards + " cards, " + F((float)sw.Elapsed.TotalMilliseconds) + " ms @" + Screen.width + "x" + Screen.height);
            ReviewShots.Hold(card ? 1.6f : 0.6f);   // thumbnails render one per frame
        }

        public static bool TryStart()
        {
            if (ReviewShots.Running) return true;
            var te = TeamEditor.Instance;
            if (!te.IsOpen) return false;
            startW = Screen.width; startH = Screen.height; startMode = Screen.fullScreenMode; startTeam = te.ReviewTeam;
            timings.Clear();
            var p = new List<KeyValuePair<string, Action>>();
            foreach (var size in CaptureTour.Sizes())
            {
                int w = size.Key, h = size.Value;
                Step(p, ReviewShots.NoShot + "resolution " + w + "x" + h, () => { Show(0, "Light vehicle", 0, "", false, "first"); Screen.SetResolution(w, h, startMode); ReviewShots.Hold(2.5f); });
                Step(p, "veh-eagle-slots", () => Show(0, "Light vehicle", 0, "", false, "eagle light vehicle slot"));
                Step(p, "veh-eagle-glyphs-xbox", () => { Glyphs.ForceDevice = PromptDevice.Xbox; ReviewShots.Hold(0.4f); });
                Step(p, "veh-eagle-glyphs-ps4", () => { Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.4f); });
                Step(p, "veh-eagle-glyphs-pc", () => { Glyphs.ForceDevice = PromptDevice.Keyboard; ReviewShots.Hold(0.4f); });
                Step(p, ReviewShots.NoShot + "glyphs auto", () => { Glyphs.ForceDevice = null; });
                Step(p, "veh-eagle-tank-slot", () => Show(0, "Tank", 0, "", false, "eagle tank slot"));
                Step(p, "veh-eagle-tank-card", () => Show(0, "Tank", 0, "", true, "eagle tank card"));
                Step(p, "veh-eagle-tank-all-vehicles", () => Show(0, "Tank", 1, "", true, "eagle tank ALL VEHICLES"));
                Step(p, "veh-eagle-tank-search-empty", () => Show(0, "Tank", 0, "zzqx", false, "eagle tank empty search"));
                Step(p, "veh-eagle-attack-heli-card", () => Show(0, "Attack helicopter", 0, "", true, "eagle attack heli card"));
                Step(p, "veh-eagle-small-boat-card", () => Show(0, "Small boat", 0, "", true, "eagle small boat card"));
                Step(p, "veh-eagle-aa-turret-card", () => Show(0, "Anti-air turret", 0, "", true, "eagle AA turret card"));
                Step(p, "veh-eagle-bulk-menu", () => { Show(0, "Tank", 0, "", true, "eagle tank (bulk)"); TeamEditor.Instance.ReviewBulk(); ReviewShots.Hold(0.6f); });
                Step(p, "veh-raven-tank-card", () => Show(1, "Tank", 0, "", true, "raven tank card"));
                Step(p, "veh-raven-slots", () => Show(1, "Light vehicle", 0, "", false, "raven light vehicle slot"));
            }
            Step(p, ReviewShots.NoShot + "inventory", () => DumpInventory(timings));
            Step(p, ReviewShots.NoShot + "restore", Restore);
            ReviewShots.Run(p, Restore);
            Toast.Show("Vehicle capture tour started. Hands off until it says done");
            return true;
        }

        static void Restore()
        {
            try
            {
                Glyphs.ForceDevice = null;
                if (TeamEditor.Instance.IsOpen) { while (Kit.Top != null && Kit.Top != TeamEditor.Instance) Kit.Top.Close(); TeamEditor.Instance.ReviewVehicles(startTeam, "Light vehicle", 0, "", false); }
                if (Screen.width != startW || Screen.height != startH || Screen.fullScreenMode != startMode) Screen.SetResolution(startW, startH, startMode);
                ReviewShots.Hold(1.5f);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[V01a] restore: " + e.Message); }
        }

        // ================= in-match facts (Shift+F6 in a match) =================
        static readonly MethodInfo findClosestNode = HarmonyLib.AccessTools.Method(typeof(PathfindingManager), "FindClosestNode");

        // Nearest walkable node of a graph type, or null. Reflection keeps the A* assembly out of the build refs.
        static Vector3? Nearest(Vector3 p, PathfindingBox.Type type)
        {
            try
            {
                if (PathfindingManager.instance == null || findClosestNode == null) return null;
                var node = findClosestNode.Invoke(PathfindingManager.instance, new object[] { p, type, -1 });
                if (node == null) return null;
                var pos = HarmonyLib.Traverse.Create(node).Field("position").GetValue();
                if (pos == null) return null;
                var t = HarmonyLib.Traverse.Create(pos);
                return new Vector3(t.Field("x").GetValue<int>() * 0.001f, t.Field("y").GetValue<int>() * 0.001f, t.Field("z").GetValue<int>() * 0.001f);
            }
            catch { return null; }
        }

        static float Radius(VehicleSpawner.VehicleSpawnType type)
        {
            try
            {
                var am = ActorManager.instance; int i = Array.IndexOf(VehicleSpawner.ALL_VEHICLE_TYPES, type);
                var v = am.defaultVehiclePrefabs[i].GetComponent<Vehicle>();
                return v.avoidanceSize.magnitude;
            }
            catch { return 5f; }
        }

        public static void DumpMatch()
        {
            var sb = new StringBuilder();
            string map = "unknown";
            try { map = GameManager.instance.lastMapEntry != null ? (GameManager.instance.lastMapEntry.GetName() ?? "unknown") : UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; } catch { }
            sb.AppendLine("# UX-V01a match vehicle facts  ·  Reloaded " + Plugin.Version + "  ·  " + DateTime.UtcNow.ToString("u", inv));
            try
            {
                var gm = GameModeBase.activeGameMode;
                sb.AppendLine("map: " + map + "  scene: " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                sb.AppendLine("mode: " + (gm != null ? gm.GetType().Name + " '" + gm.name + "'" : "none") + "  coop: " + CoopBridge.Active + (CoopBridge.Active ? (CoopBridge.IsHost ? " host" : " guest") : ""));
                sb.AppendLine("timeScale now: " + F(Time.timeScale) + "  player team: " + GameManager.PlayerTeam());
            }
            catch (Exception e) { sb.AppendLine("mode facts failed: " + e.Message); }
            var actor = LocalPlayer.actor;
            Vector3 me = actor != null ? actor.Position() : Vector3.zero;
            sb.AppendLine("player: " + (actor == null ? "none" : (actor.dead ? "dead" : "alive") + " at " + V(me) + (actor.IsSeated() ? " seated in " + actor.seat.vehicle.name : "")));
            sb.AppendLine();
            try
            {
                sb.AppendLine("## Water and pathfinding");
                var wl = WaterLevel.instance;
                sb.AppendLine("WaterLevel: " + (wl == null ? "none" : "height " + F(wl.height) + ", volumes " + (wl.waterVolumes != null ? wl.waterVolumes.Count : 0)));
                sb.AppendLine("boat graphs: " + PathfindingManager.HasAnyBoatGraphs() + "  car graph mask: " + PathfindingManager.carGraphMask + "  boat graph mask: " + PathfindingManager.boatGraphMask);
                sb.AppendLine("spawn points: " + ActorManager.instance.spawnPoints.Length);
            }
            catch (Exception e) { sb.AppendLine("water/path failed: " + e.Message); }
            sb.AppendLine();
            try
            {
                sb.AppendLine("## Map vehicle spawners (type | spawn point owner | respawn | behaviour | prefab override | blocked now | distance)");
                var sps = UnityEngine.Object.FindObjectsOfType<VehicleSpawner>();
                foreach (var g in sps.GroupBy(s => s.typeToSpawn).OrderBy(g => g.Key.ToString())) sb.AppendLine("count " + g.Key + ": " + g.Count());
                foreach (var s in sps.OrderBy(s => (s.transform.position - me).sqrMagnitude))
                {
                    bool blocked = false;
                    try { var pf = ActorManager.instance.defaultVehiclePrefabs[Array.IndexOf(VehicleSpawner.ALL_VEHICLE_TYPES, s.typeToSpawn)].GetComponent<Vehicle>(); blocked = s.SpawnIsBlocked(pf); } catch { }
                    sb.AppendLine(s.typeToSpawn + " | " + (s.spawnPoint != null ? s.spawnPoint.name + " owner " + s.spawnPoint.owner : "no spawn point") + " | " + s.respawnType + " | " + s.spawnBehaviour
                        + " | " + (s.prefab != null ? s.prefab.name : "-") + " | " + blocked + " | " + F(Vector3.Distance(s.transform.position, me)) + " m" + (s.isActiveAndEnabled ? "" : " (disabled)"));
                }
                sb.AppendLine("turret spawners: " + UnityEngine.Object.FindObjectsOfType<TurretSpawner>().Length);
            }
            catch (Exception e) { sb.AppendLine("spawners failed: " + e.Message); }
            sb.AppendLine();
            try
            {
                sb.AppendLine("## Live vehicles (ActorManager.vehicles)");
                var vs = ActorManager.instance.vehicles;
                sb.AppendLine("total " + vs.Count + "  dead " + vs.Count(v => v != null && v.dead) + "  empty " + vs.Count(v => v != null && v.IsEmpty()) + "  from map spawners " + vs.Count(v => v != null && v.spawner != null));
                foreach (var g in vs.Where(v => v != null).GroupBy(v => v.IsAircraft() ? "air" : v.IsWatercraft() ? "water" : v.isTurret ? "turret" : "ground")) sb.AppendLine(g.Key + ": " + g.Count());
            }
            catch (Exception e) { sb.AppendLine("live vehicles failed: " + e.Message); }
            sb.AppendLine();
            if (actor != null && !actor.dead)
            {
                sb.AppendLine("## Placement probe around the player (nothing is spawned)");
                sb.AppendLine("radius from the default prefab's avoidanceSize; geometry = Physics.OverlapSphere all layers except terrain hits below 0.5 m; actors/vehicles = the game's spawner mask 5376");
                var classes = new[] { VehicleSpawner.VehicleSpawnType.Jeep, VehicleSpawner.VehicleSpawnType.Tank, VehicleSpawner.VehicleSpawnType.TransportHelicopter, VehicleSpawner.VehicleSpawnType.AttackPlane, VehicleSpawner.VehicleSpawnType.Rhib };
                var fwd = actor.controller != null ? actor.controller.FacingDirection() : Vector3.forward; fwd.y = 0; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                var ok = new Dictionary<VehicleSpawner.VehicleSpawnType, int>();
                foreach (var c in classes) ok[c] = 0;
                int probes = 0;
                foreach (float dist in new[] { 8f, 12f, 16f, 24f, 32f })
                    for (int a = 0; a < 8; a++)
                    {
                        probes++;
                        var dir = Quaternion.Euler(0, a * 45f, 0) * fwd;
                        var top = me + dir * dist + Vector3.up * 60f;
                        RaycastHit hit;
                        if (!Physics.Raycast(top, Vector3.down, out hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { sb.AppendLine(F(dist) + "m @" + a * 45 + ": no ground"); continue; }
                        var p = hit.point;
                        bool water = WaterLevel.instance != null && WaterLevel.IsInWater(p + Vector3.up * 0.3f, out float depth);
                        var car = Nearest(p, PathfindingBox.Type.Car);
                        var boat = PathfindingManager.HasAnyBoatGraphs() ? Nearest(p, PathfindingBox.Type.Boat) : null;
                        var line = new StringBuilder(F(dist) + "m @" + a * 45 + ": y " + F(p.y) + " slope " + F(Vector3.Angle(hit.normal, Vector3.up)) + "° hit '" + hit.collider.name + "' layer " + hit.collider.gameObject.layer
                            + (water ? " WATER" : "") + " carNode " + (car.HasValue ? F(Vector3.Distance(car.Value, p)) + " m" : "none") + (boat.HasValue ? " boatNode " + F(Vector3.Distance(boat.Value, p)) + " m" : ""));
                        foreach (var c in classes)
                        {
                            float r = Radius(c);
                            var centre = p + Vector3.up * (r * 0.5f + 0.5f);
                            int actors = Physics.OverlapSphere(centre, r, 5376, QueryTriggerInteraction.Ignore).Length;
                            int geo = Physics.OverlapSphere(centre, r, Physics.DefaultRaycastLayers & ~5376, QueryTriggerInteraction.Ignore).Count(col => col != hit.collider);
                            bool slopeOk = Vector3.Angle(hit.normal, Vector3.up) < 20f;
                            bool typeOk = c == VehicleSpawner.VehicleSpawnType.Rhib ? water : !water;
                            bool pass = actors == 0 && geo == 0 && slopeOk && typeOk;
                            if (pass) ok[c]++;
                            line.Append("  " + c + "(r " + F(r) + "): a" + actors + " g" + geo + (pass ? " OK" : ""));
                        }
                        sb.AppendLine(line.ToString());
                    }
                sb.AppendLine("summary of " + probes + " probes: " + string.Join("  ", ok.Select(kv => kv.Key + " " + kv.Value).ToArray()));
            }
            Write("vehicle-match-" + ReviewShots.Safe(map) + ".txt", sb);
        }
    }
}
