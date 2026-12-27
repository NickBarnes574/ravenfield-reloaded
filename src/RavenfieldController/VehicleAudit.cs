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
            // 0.85.0.91 rendered here into textures destroyed before the asynchronous copy (CopyTexture null errors);
            // the real render cost is measured by VehicleArt (staging texture kept until the copy is done).
            sb.AppendLine("## Distinct vehicles (one browser row per prefab; mods register one prefab for several types)");
            var cat = VehicleCatalog.All();
            sb.AppendLine("distinct: " + cat.Count + " (vehicles " + cat.Count(c => !c.MadeFor.Turret) + ", turrets " + cat.Count(c => c.MadeFor.Turret) + "), registered for more than one type: " + cat.Count(c => c.Types.Count > 1) + ", locked: " + cat.Count(c => c.Locked));
            sb.AppendLine("## Vehicle art cache");
            sb.AppendLine(VehicleArt.Report());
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

        // UX-V01b: the roster workspace. Fixture states (single / mixed / empty) change a slot of the shown team for
        // the shot only: the team's pools are snapshotted first and put back exactly (Restore, also on a failed run).
        // Nothing is marked dirty and nothing is saved.
        class Snap { public VehicleSlotDef Def; public VehicleInfo Info; public RarityTier Tier; }
        static List<Snap> snap; static int snapTeam = -1;

        static void TakeSnap(int t)
        {
            if (snap != null) return;
            snap = new List<Snap>(); snapTeam = t;
            var ti = GameManager.instance.gameInfo.team[t];
            foreach (var d in VehicleCatalog.Slots)
            {
                var si = d.Turret ? ti.turretSlot[d.T] : ti.vehicleSlot[d.V];
                foreach (RarityTier r in RarityTierUtils.AllTiers()) foreach (var v in si.GetVehiclesInTier(r).ToList()) snap.Add(new Snap { Def = d, Info = v, Tier = r });
            }
        }

        static void PutBack()
        {
            if (snap == null) return;
            try
            {
                var ti = GameManager.instance.gameInfo.team[snapTeam];
                foreach (var d in VehicleCatalog.Slots) foreach (var v in VehicleCatalog.PoolInfos(snapTeam, d)) { if (d.Turret) ti.RemoveTurret(d.T, v); else ti.RemoveVehicle(d.V, v); }
                foreach (var e in snap) { if (e.Def.Turret) ti.AddTurret(e.Def.T, e.Tier, e.Info); else ti.AddVehicle(e.Def.V, e.Tier, e.Info); }
                Plugin.Log.LogInfo("[V01b] tour: restored " + snap.Count + " pool entries of team " + snapTeam);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[V01b] tour restore: " + e.Message); }
            snap = null; snapTeam = -1;
        }

        // Sets one slot of team t to n vehicles (made for that kind first), tiers Common, Uncommon, Rare, ...
        static void Fixture(int t, string slotName, int n)
        {
            TakeSnap(t);
            var d = VehicleCatalog.Slots.First(x => x.Name == slotName);
            var ti = GameManager.instance.gameInfo.team[t];
            foreach (var v in VehicleCatalog.PoolInfos(t, d)) { if (d.Turret) ti.RemoveTurret(d.T, v); else ti.RemoveVehicle(d.V, v); }
            var cands = VehicleCatalog.All().Where(i => !i.Locked && i.MadeFor != null && i.MadeFor.Turret == d.Turret)
                .OrderBy(i => i.Types.Contains(d) ? 0 : 1).ThenBy(i => i.Order).Select(i => i.Info).Take(n).ToList();
            for (int i = 0; i < cands.Count; i++) { var r = (RarityTier)Mathf.Min(i, 2); if (d.Turret) ti.AddTurret(d.T, r, cands[i]); else ti.AddVehicle(d.V, r, cands[i]); }
        }

        static void Base(int team, string slot, string label)
        {
            var te = TeamEditor.Instance;
            if (!te.IsOpen) return;
            while (Kit.Top != null && Kit.Top != te) Kit.Top.Close();
            var sw = Stopwatch.StartNew();
            te.ReviewVehicles(team, slot);
            sw.Stop();
            timings.Add(label + ": roster " + F((float)sw.Elapsed.TotalMilliseconds) + " ms @" + Screen.width + "x" + Screen.height);
            ReviewShots.Hold(1.2f);   // card art renders progressively
        }

        static void Browser(int team, string slot, VehicleBrowser.Mode mode, string state, string label)
        {
            Base(team, slot, label);
            var sw = Stopwatch.StartNew();
            TeamEditor.Instance.Roster.ReviewBrowser(mode);
            sw.Stop();
            var v = VehicleBrowser.Instance.view;
            timings.Add(label + ": browser " + (v != null ? v.Items.Count + " items, view " + F((float)v.LastOpenMs) + " ms, " : "") + "open " + F((float)sw.Elapsed.TotalMilliseconds) + " ms");
            if (state != null && v != null) v.TourState(state);
            ReviewShots.Hold(1.6f);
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
                Step(p, ReviewShots.NoShot + "resolution " + w + "x" + h, () => { Base(0, "Light vehicle", "first"); Screen.SetResolution(w, h, startMode); ReviewShots.Hold(2.5f); });
                Step(p, "veh-roster-missing-art", () => { PutBack(); VehicleArt.Release(); Base(0, "Light vehicle", "roster, art released"); ReviewShots.Hold(0.05f); });
                Step(p, "veh-roster-eagle", () => { Base(0, "Light vehicle", "roster eagle"); ReviewShots.Hold(3f); });
                Step(p, "veh-roster-glyphs-xbox", () => { Glyphs.ForceDevice = PromptDevice.Xbox; ReviewShots.Hold(0.4f); });
                Step(p, "veh-roster-glyphs-ps4", () => { Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.4f); });
                Step(p, "veh-roster-glyphs-pc", () => { Glyphs.ForceDevice = PromptDevice.Keyboard; ReviewShots.Hold(0.4f); });
                Step(p, ReviewShots.NoShot + "glyphs auto", () => { Glyphs.ForceDevice = null; });
                Step(p, "veh-roster-single", () => { Fixture(0, "Tank", 1); Base(0, "Tank", "tank single"); });
                Step(p, "veh-roster-mixed", () => { Fixture(0, "Tank", 3); Base(0, "Tank", "tank mixed"); });
                Step(p, "veh-roster-manage-pool", () => { Base(0, "Tank", "tank mixed manage"); TeamEditor.Instance.Roster.ReviewManage(); ReviewShots.Hold(0.6f); });
                Step(p, "veh-browser-assign-mixed", () => Browser(0, "Tank", VehicleBrowser.Mode.Assign, null, "tank mixed assign"));
                Step(p, "veh-roster-empty", () => { Fixture(0, "Tank", 0); Base(0, "Tank", "tank empty"); });
                Step(p, "veh-browser-assign-empty", () => Browser(0, "Tank", VehicleBrowser.Mode.Assign, null, "tank empty assign"));
                Step(p, ReviewShots.NoShot + "restore pools", () => { PutBack(); Base(0, "Tank", "tank restored"); });
                Step(p, "veh-roster-more", () => { Base(0, "Tank", "more"); TeamEditor.Instance.Roster.ReviewMore(); ReviewShots.Hold(0.6f); });
                Step(p, "veh-copy-preview", () => { Base(0, "Tank", "copy"); CopyRosterDialog.Show(0, 1, (a, b, c) => { }, () => { }); ReviewShots.Hold(0.6f); });
                Step(p, "veh-browser-assign", () => Browser(0, "Tank", VehicleBrowser.Mode.Assign, null, "tank assign"));
                Step(p, "veh-browser-glyphs-ps4", () => { Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.4f); });
                Step(p, "veh-browser-glyphs-pc", () => { Glyphs.ForceDevice = PromptDevice.Keyboard; ReviewShots.Hold(0.4f); });
                Step(p, ReviewShots.NoShot + "glyphs auto 2", () => { Glyphs.ForceDevice = null; });
                Step(p, "veh-browser-add-to-mix", () => Browser(0, "Tank", VehicleBrowser.Mode.AddToMix, null, "tank add to mix"));
                Step(p, "veh-browser-heli", () => Browser(0, "Attack helicopter", VehicleBrowser.Mode.Assign, null, "attack heli assign"));
                Step(p, "veh-browser-turret", () => Browser(0, "Anti-air turret", VehicleBrowser.Mode.Assign, null, "AA turret assign"));
                Step(p, "veh-browser-restricted", () => Browser(0, "Tank", VehicleBrowser.Mode.Assign, "restricted", "restricted"));
                Step(p, "veh-browser-search-empty", () => Browser(0, "Tank", VehicleBrowser.Mode.Assign, "empty", "empty search"));
                Step(p, "veh-browser-favorites", () => Browser(0, "Tank", VehicleBrowser.Mode.Assign, "favorites", "favorites fixture"));
                Step(p, "veh-browser-source", () => Browser(0, "Tank", VehicleBrowser.Mode.Assign, "source", "source"));
                Step(p, "veh-browser-large", () => Browser(0, "Tank", VehicleBrowser.Mode.Assign, "large", "large library 600"));
                Step(p, "veh-roster-raven", () => Base(1, "Tank", "raven"));
            }
            Step(p, ReviewShots.NoShot + "inventory", () => { timings.Add("art: " + VehicleArt.Report()); DumpInventory(timings); });
            Step(p, ReviewShots.NoShot + "restore", Restore);
            ReviewShots.Run(p, Restore);
            Toast.Show("Vehicle capture tour started. Hands off until it says done");
            return true;
        }

        // ================= UX-V01c spawner tour (Shift+F6 with the VEHICLE SPAWNER browser open in a match) =================
        // Display only: plans are measured, confirmations shown, nothing is ever spawned and no setting is saved.
        static void SpawnBrowser(string tag, string state, string label)
        {
            while (Kit.Top != null) Kit.Top.Close();
            SandboxSpawner.TourReason = null;
            var sw = Stopwatch.StartNew();
            VehicleBrowser.Instance.ShowSpawn(null, tag);
            var v = VehicleBrowser.Instance.view;
            timings.Add(label + ": spawn browser " + (v != null ? v.Items.Count + " items, view " + F((float)v.LastOpenMs) + " ms, " : "") + "open " + F((float)sw.Elapsed.TotalMilliseconds) + " ms");
            if (state != null && v != null) v.TourState(state);
            ReviewShots.Hold(1.6f);
        }

        static void SpawnConfirm(string tag, SpawnKind kind, bool blocked, string label)
        {
            SpawnBrowser(tag, null, label);
            var sw = Stopwatch.StartNew();
            bool ok = VehicleBrowser.Instance.ReviewConfirm(kind, blocked);
            timings.Add(label + ": confirm " + (ok ? "shown" : "NO " + kind + " listed") + ", plan " + F((float)sw.Elapsed.TotalMilliseconds) + " ms");
            ReviewShots.Hold(1.2f);
        }

        static void PauseOnly(string fixtureReason)
        {
            while (Kit.Top != null) Kit.Top.Close();
            SandboxSpawner.TourReason = fixtureReason;
            ReviewShots.Hold(0.6f);
        }

        public static bool TryStartSpawner()
        {
            if (ReviewShots.Running) return true;
            if (!IngameMenuUi.IsOpen()) return false;
            startW = Screen.width; startH = Screen.height; startMode = Screen.fullScreenMode;
            timings.Clear();
            int vehiclesBefore = UnityEngine.Object.FindObjectsOfType<Vehicle>().Length, spawnedBefore = SandboxSpawner.Spawned;
            int rigBefore = MatchPreviewRig.Renders;
            var p = new List<KeyValuePair<string, Action>>();
            foreach (var size in CaptureTour.Sizes())
            {
                int w = size.Key, h = size.Value;
                Step(p, ReviewShots.NoShot + "resolution " + w + "x" + h, () => { PauseOnly(null); Screen.SetResolution(w, h, startMode); ReviewShots.Hold(2.5f); });
                Step(p, "spawn-pause-entry", () => PauseOnly(null));
                Step(p, "spawn-pause-unavailable-seated", () => PauseOnly("Leave your vehicle first"));
                Step(p, "spawn-pause-unavailable-mode", () => PauseOnly("Only in Battle for now (this is Point Match)"));
                Step(p, "spawn-browser-all", () => SpawnBrowser(null, null, "all"));
                Step(p, "spawn-browser-glyphs-xbox", () => { Glyphs.ForceDevice = PromptDevice.Xbox; ReviewShots.Hold(0.4f); });
                Step(p, "spawn-browser-glyphs-ps4", () => { Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.4f); });
                Step(p, "spawn-browser-glyphs-pc", () => { Glyphs.ForceDevice = PromptDevice.Keyboard; ReviewShots.Hold(0.4f); });
                Step(p, ReviewShots.NoShot + "glyphs auto", () => { Glyphs.ForceDevice = null; });
                Step(p, "spawn-browser-heli", () => SpawnBrowser("Attack helicopter", null, "heli"));
                Step(p, "spawn-browser-turret-restricted", () => SpawnBrowser("Anti-air turret", "restricted", "turrets"));
                Step(p, "spawn-browser-search-empty", () => SpawnBrowser(null, "empty", "empty search"));
                Step(p, "spawn-confirm-ground", () => SpawnConfirm("Tank", SpawnKind.Ground, false, "ground"));
                Step(p, "spawn-confirm-glyphs-xbox", () => { Glyphs.ForceDevice = PromptDevice.Xbox; ReviewShots.Hold(0.4f); });
                Step(p, "spawn-confirm-glyphs-ps4", () => { Glyphs.ForceDevice = PromptDevice.PlayStation; ReviewShots.Hold(0.4f); });
                Step(p, "spawn-confirm-glyphs-pc", () => { Glyphs.ForceDevice = PromptDevice.Keyboard; ReviewShots.Hold(0.4f); });
                Step(p, ReviewShots.NoShot + "glyphs auto 2", () => { Glyphs.ForceDevice = null; });
                Step(p, "spawn-confirm-heli", () => SpawnConfirm("Attack helicopter", SpawnKind.Helicopter, false, "heli"));
                Step(p, "spawn-confirm-plane", () => SpawnConfirm("Attack plane", SpawnKind.Plane, false, "plane"));
                Step(p, "spawn-confirm-boat", () => SpawnConfirm("Attack boat", SpawnKind.Boat, false, "boat"));
                Step(p, "spawn-confirm-blocked-fixture", () => SpawnConfirm("Tank", SpawnKind.Ground, true, "blocked fixture"));
            }
            Step(p, ReviewShots.NoShot + "spawner report", () => { timings.Add("art: " + VehicleArt.Report()); timings.Add("limits: " + SandboxSpawner.LimitsLine());
                // Browsing, cancelling and confirmation dialogs must create no gameplay vehicle (Nick's V01c review).
                int vehiclesAfter = UnityEngine.Object.FindObjectsOfType<Vehicle>().Length;
                timings.Add("no-spawn check: vehicles in scene before " + vehiclesBefore + ", after " + vehiclesAfter + "; spawner created " + (SandboxSpawner.Spawned - spawnedBefore)
                    + " -> " + (vehiclesAfter <= vehiclesBefore && SandboxSpawner.Spawned == spawnedBefore ? "PASS" : "CHECK (the battle itself also spawns and removes vehicles)"));
                timings.Add(MatchPreviewRig.Report() + " (" + (MatchPreviewRig.Renders - rigBefore) + " during this tour)");
                var sb = new StringBuilder(); foreach (var t in timings) sb.AppendLine(t); Write("spawner-tour-" + Plugin.Version + ".txt", sb); });
            Step(p, ReviewShots.NoShot + "restore", RestoreSpawner);
            ReviewShots.Run(p, RestoreSpawner);
            Toast.Show("Spawner capture tour started (nothing is spawned). Hands off until it says done");
            return true;
        }

        // Ctrl+Shift+F6 with the spawner open: the EXPLICIT limit test (Nick's V01c review: verify the ten-total limit in
        // gameplay). It really spawns the official jeep, nearby, through the normal plan / revalidate / spawn path, and
        // counts each one as entered so the 3-unused cap doesn't stop it first, until the spawner refuses. Nothing is
        // removed afterwards: the jeeps stay in the match like any other spawn. Writes uxv01/limit-test-<ver>.txt.
        public static void LimitTest()
        {
            var sb = new StringBuilder();
            sb.AppendLine("UX-V01c limit test, Reloaded " + Plugin.Version + ", " + DateTime.Now.ToString("u"));
            sb.AppendLine("before: " + SandboxSpawner.LimitsLine());
            GameObject prefab = null;
            var am = ActorManager.instance;
            for (int i = 0; am != null && i < VehicleSpawner.ALL_VEHICLE_TYPES.Length && i < am.defaultVehiclePrefabs.Length; i++)
                if (VehicleSpawner.ALL_VEHICLE_TYPES[i] == VehicleSpawner.VehicleSpawnType.Jeep) prefab = am.defaultVehiclePrefabs[i];
            if (prefab == null) { Toast.Show("Limit test: no official jeep found"); return; }
            int made = 0; string stop = null;
            for (int n = 0; n < VehicleSpawnModel.MaxTotal + 2 && stop == null; n++)
            {
                Physics.SyncTransforms();   // the jeep just made must block its own spot for the next plan
                var plan = SandboxSpawner.Plan(prefab);
                if (!plan.Ok) { stop = "plan refused: " + plan.Reason; break; }
                string why;
                var v = SandboxSpawner.Spawn(plan, out why);
                if (v == null) { stop = "spawn refused: " + why; break; }
                SandboxSpawner.MarkEnteredForTest(v);
                made++;
                sb.AppendLine("#" + made + " " + plan.Where + " -> " + SandboxSpawner.LimitsLine());
            }
            sb.AppendLine("stopped after " + made + " new: " + (stop ?? "no refusal (FAIL)"));
            sb.AppendLine("after: " + SandboxSpawner.LimitsLine());
            Write("limit-test-" + Plugin.Version + ".txt", sb);
            Plugin.Log.LogInfo("[Spawner] limit test: " + made + " spawned, " + (stop ?? "never refused"));
            Toast.Show("Limit test: " + made + " jeeps spawned, then " + (stop ?? "no refusal"));
        }

        static void RestoreSpawner()
        {
            try
            {
                SandboxSpawner.TourReason = null;
                Glyphs.ForceDevice = null;
                while (Kit.Top != null) Kit.Top.Close();
                if (Screen.width != startW || Screen.height != startH || Screen.fullScreenMode != startMode) Screen.SetResolution(startW, startH, startMode);
                ReviewShots.Hold(1.5f);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[V01c] restore: " + e.Message); }
        }

        static void Restore()
        {
            try
            {
                PutBack();
                Glyphs.ForceDevice = null;
                if (TeamEditor.Instance.IsOpen) { while (Kit.Top != null && Kit.Top != TeamEditor.Instance) Kit.Top.Close(); TeamEditor.Instance.ReviewVehicles(startTeam, "Light vehicle"); }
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
            // UX-V01c: where every installed vehicle would spawn from here (plans only: nothing is created).
            try { var pr = new StringBuilder(SandboxSpawner.ProbeReport()); Write("spawn-probe-" + ReviewShots.Safe(map) + ".txt", pr); }
            catch (Exception e) { Plugin.Log.LogWarning("[V01c] probe: " + e.Message); }
        }
    }
}
