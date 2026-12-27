// FS-01a Fire Support native capability probe. DEVELOPER-ONLY: compiled only with FS01_PROBE=1 ./build.sh.
// Runs by itself in every match (Battle, Point Match, Spec Ops, any mode) and writes BepInEx/fs01/probe-<scene>-<time>.txt:
//   setup   (5 s after GameManager.StartGame): mode/map, the classified native projectile catalog (vanilla and Workshop),
//           the vanilla pick per support type (FsProbeModel; never a Workshop substitute) with truthful reasons, smoke
//           assets (layer-23 AI vision occluders), the Skirmish airdrop flyover prefab, clear-sky checks around every
//           flag, RavenM prerequisites (loaded, lobby, host/guest, PrefabTag on the picks), input and radio facts.
//   binoculars (while the player's binoculars are raised, one sample every 1.5 s, max 40): aim ray hit, range,
//           clear-sky verdict, friendlies within 40 m and the designation verdict the FS-01b rules would give.
// READ ONLY. It never instantiates, fires or pools a projectile, never calls UnityEngine.Random, never writes game state
// (only Physics/Water raycasts and component reads on prefabs). Every read is wrapped: a failure only ends the probe.
#if FS01_PROBE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class FsProbe
    {
        static int generation;
        static string file;
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        const int OccluderLayer = 23;     // ActorManager.AI_VISION_OCCLUDER_LAYER
        const int StaticMask = 1;         // SquadLeaderKit.Raycast / Mortar target mask

        static string Dir() { return Path.Combine(BepInEx.Paths.BepInExRootPath, "fs01"); }
        static void Append(StringBuilder sb)
        {
            try { Directory.CreateDirectory(Dir()); File.AppendAllText(file, sb.ToString()); }
            catch (Exception e) { Plugin.Log.LogWarning("[FS01] write failed: " + e.Message); }
        }
        static string M(float v) { return float.IsNaN(v) ? "-" : v.ToString("0.#", Inv); }
        static string V(Vector3 v) { return "(" + M(v.x) + ", " + M(v.y) + ", " + M(v.z) + ")"; }
        static string Clean(string n) { return string.IsNullOrEmpty(n) ? "?" : n.Replace("(Clone)", "").Trim(); }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(GameManager), "StartGame")]
            [HarmonyPostfix]
            static void After()
            {
                try
                {
                    generation++;
                    string scene = "unknown";
                    try { var e = GameManager.instance.lastMapEntry; if (e != null) scene = e.sceneName; } catch { }
                    foreach (var c in Path.GetInvalidFileNameChars()) scene = scene.Replace(c, '_');
                    file = Path.Combine(Dir(), "probe-" + scene + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", Inv) + ".txt");
                    Plugin.Instance.StartCoroutine(Run(generation));
                }
                catch (Exception e) { Plugin.Log.LogWarning("[FS01] probe failed to start: " + e.Message); }
            }
        }

        static IEnumerator Run(int gen)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 5f) { if (gen != generation) yield break; yield return null; }
            var sb = new StringBuilder();
            try { Setup(sb); }
            catch (Exception e) { sb.Append("[FS01] setup failed: " + e + "\n"); Plugin.Log.LogWarning("[FS01] probe failed: " + e.Message); }
            Append(sb);
            int samples = 0; float last = -10f; bool wasUp = false; bool noSlotSaid = false;
            while (gen == generation && samples < 40)
            {
                bool up = false;
                try { up = ExtraSlots.BinocularsUp; } catch { }
                if (up && !wasUp) last = Time.realtimeSinceStartup - 1.0f;   // first sample 0.5 s after raising
                wasUp = up;
                if (up && Time.realtimeSinceStartup - last >= 1.5f)
                {
                    last = Time.realtimeSinceStartup;
                    var s = new StringBuilder();
                    try { Sample(s, ++samples); } catch (Exception e) { s.Append("[binoculars] sample failed: " + e.Message + "\n"); }
                    Append(s);
                }
                if (!noSlotSaid && Time.realtimeSinceStartup - t0 > 20f)
                {
                    noSlotSaid = true;
                    var s = new StringBuilder();
                    try
                    {
                        var a = LocalPlayer.actor;
                        if (a != null && !a.dead && !ExtraSlots.HasBinoculars) s.Append("[binoculars] player has no binoculars in the binocular slot (slot on: " + ExtraSlots.BinocularsOn + ")\n");
                    }
                    catch { }
                    if (s.Length > 0) Append(s);
                }
                yield return null;
            }
            if (gen == generation) { var s = new StringBuilder(); s.Append("[binoculars] 40 samples taken, sampling stopped\n"); Append(s); }
        }

        // ---------------------------------------------------------------- setup snapshot
        static void Setup(StringBuilder sb)
        {
            sb.Append("FS-01a fire support probe (read only), " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + "\n");
            try { var e = GameManager.instance.lastMapEntry; sb.Append("Map: " + (e != null ? e.metaData.displayName + " [" + e.sceneName + "]" : "?") + "\n"); } catch { sb.Append("Map: ?\n"); }
            try { sb.Append("Mode: " + (GameModeBase.activeGameMode != null ? GameModeBase.activeGameMode.GetType().Name : "?") + ", campaign " + GameManager.IsPlayingCampaign() + "\n"); } catch { sb.Append("Mode: ?\n"); }
            try { sb.Append("Mutators: " + string.Join(", ", GameManager.instance.gameInfo.activeMutators.Select(m => m == null ? "?" : m.name).ToArray()) + "\n"); } catch { sb.Append("Mutators: ?\n"); }
            try { sb.Append("Physics.queriesHitBackfaces: " + Physics.queriesHitBackfaces + "\n"); } catch { }

            var all = Catalog(sb);
            Picks(sb, all);
            Smoke(sb, all);
            Skirmish(sb);
            Flags(sb);
            RavenM(sb, all);
            InputFacts(sb);
            Radio(sb);
            sb.Append("== setup done\n");
        }

        static readonly List<GameObject> pickedPrefabs = new List<GameObject>();
        static readonly Dictionary<FsProjectile, GameObject> prefabOf = new Dictionary<FsProjectile, GameObject>();

        static List<FsProjectile> Catalog(StringBuilder sb)
        {
            prefabOf.Clear();
            var seen = new Dictionary<int, FsProjectile>();
            var list = new List<FsProjectile>();
            int weapons = 0, vehicles = 0;
            try
            {
                foreach (var e in WeaponManager.instance.allWeapons)
                {
                    if (e == null || e.prefab == null) continue;
                    weapons++;
                    bool vanilla = e.sourceMod == null || e.sourceMod.isOfficialContent;
                    string mod = vanilla ? "" : (e.sourceMod.title ?? "?");
                    foreach (var w in e.prefab.GetComponentsInChildren<Weapon>(true))
                        Add(list, seen, w, "weapon " + e.name, vanilla, mod, e.type == WeaponManager.WeaponEntry.LoadoutType.SmokeScreen);
                }
            }
            catch (Exception ex) { sb.Append("[catalog] weapons read failed: " + ex.Message + "\n"); }
            try
            {
                foreach (var v in ActorManager.instance.defaultVehiclePrefabs)
                {
                    if (v == null) continue;
                    vehicles++;
                    foreach (var w in v.GetComponentsInChildren<Weapon>(true)) Add(list, seen, w, "vehicle " + Clean(v.name), true, "", false);
                }
                foreach (var v in ActorManager.instance.defaultTurretPrefabs)
                {
                    if (v == null) continue;
                    foreach (var w in v.GetComponentsInChildren<Weapon>(true)) Add(list, seen, w, "turret " + Clean(v.name), true, "", false);
                }
            }
            catch (Exception ex) { sb.Append("[catalog] vehicles read failed: " + ex.Message + "\n"); }
            int loaded = -1;
            try { loaded = Resources.FindObjectsOfTypeAll<Projectile>().Length; } catch { }

            sb.Append("\n[catalog] " + weapons + " weapon entries, " + vehicles + " default vehicles, " + list.Count + " distinct projectile prefabs from them, " + loaded + " Projectile objects loaded in total\n");
            sb.Append("  tier | vanilla | prefab | source | kind | damage | range | balance | force | speed | life | speed*life | grav | audio | impactFx | trail | particles | occluders(L23) | mod\n");
            foreach (var p in list.OrderBy(x => (int)FsProbeModel.Classify(x) == 0 ? 9 : (int)FsProbeModel.Classify(x)).ThenByDescending(x => x.Vanilla).ThenByDescending(x => x.Range))
            {
                var t = FsProbeModel.Classify(p);
                if (t == FsTier.None && p.Kind == FsKind.Other && !p.SmokeWeapon) continue;   // bullets: counted, not listed
                sb.Append("  " + t + " | " + (p.Vanilla ? "yes" : "no") + " | " + p.Prefab + " | " + p.Source + " | " + p.Kind + " | " + M(p.Damage) + " | " + M(p.Range) + " | " + M(p.Balance)
                    + " | " + M(p.Force) + " | " + M(p.Speed) + " | " + M(p.Lifetime) + " | " + M(p.Speed * p.Lifetime) + " | " + M(p.Gravity) + " | " + p.Audio + " | " + p.ImpactFx + " | " + p.Trail
                    + " | " + p.Particles + " | " + p.Occluders + " | " + p.Mod + "\n");
            }
            sb.Append("  (" + list.Count(x => x.Kind == FsKind.Other && !x.SmokeWeapon) + " plain bullet-type projectiles not listed)\n");
            return list;
        }

        static void Add(List<FsProjectile> list, Dictionary<int, FsProjectile> seen, Weapon w, string source, bool vanilla, string mod, bool smoke)
        {
            if (w == null || w.configuration == null || w.configuration.projectilePrefab == null) return;
            var go = w.configuration.projectilePrefab;
            int id = go.GetInstanceID();
            FsProjectile known;
            if (seen.TryGetValue(id, out known)) { known.SmokeWeapon |= smoke; if (vanilla && !known.Vanilla) { known.Vanilla = true; known.Mod = ""; known.Source = source; } return; }
            var proj = go.GetComponent<Projectile>();
            var p = new FsProjectile { Prefab = Clean(go.name), Source = source, Vanilla = vanilla, Mod = mod, SmokeWeapon = smoke };
            if (proj != null && proj.configuration != null)
            {
                p.Speed = proj.configuration.speed; p.Lifetime = proj.configuration.lifetime; p.Gravity = proj.configuration.gravityMultiplier;
            }
            var ep = proj as ExplodingProjectile;
            var gp = proj as GrenadeProjectile;
            if (ep != null)
            {
                p.Kind = FsKind.Exploding;
                var c = ep.explosionConfiguration;
                if (c != null) { p.Damage = c.damage; p.Range = c.damageRange; p.Balance = c.balanceDamage; p.Force = c.force; }
                p.ImpactFx = Has(ep, "impactParticles"); p.Trail = Has(ep, "trailParticles");
            }
            else if (gp != null)
            {
                p.Kind = FsKind.Grenade;
                var c = gp.explosionConfiguration;
                if (c != null) { p.Damage = c.damage; p.Range = c.damageRange; p.Balance = c.balanceDamage; p.Force = c.force; }
                p.ImpactFx = Has(gp, "explosionParticles");
            }
            else p.Kind = FsKind.Other;
            try
            {
                p.Audio = go.GetComponentsInChildren<AudioSource>(true).Any(a => a != null && a.clip != null);
                p.Particles = Particles(go);
                p.Occluders = go.GetComponentsInChildren<Collider>(true).Count(c => c != null && c.gameObject.layer == OccluderLayer);
                if (!p.Trail) p.Trail = go.GetComponentsInChildren<TrailRenderer>(true).Length > 0;
            }
            catch { }
            seen[id] = p; list.Add(p); prefabOf[p] = go;
        }

        // ParticleSystem lives in a module the build does not reference; read it as a plain object.
        static bool Has(object o, string field)
        {
            try { var f = AccessTools.Field(o.GetType(), field); var v = f != null ? f.GetValue(o) as UnityEngine.Object : null; return v != null; } catch { return false; }
        }
        static int Particles(GameObject go)
        {
            return go.GetComponentsInChildren<Component>(true).Count(c => c != null && c.GetType().Name == "ParticleSystem");
        }

        static void Picks(StringBuilder sb, List<FsProjectile> all)
        {
            pickedPrefabs.Clear();
            sb.Append("\n[picks] vanilla only (Nick 14 Dec: no automatic Workshop substitution)\n");
            foreach (FsSupport s in Enum.GetValues(typeof(FsSupport)))
            {
                var pick = FsProbeModel.Pick(all, s);
                if (pick.Choice == null) { sb.Append("  " + s + ": UNAVAILABLE: " + pick.Reason + "\n"); continue; }
                var c = pick.Choice;
                sb.Append("  " + s + ": " + c.Prefab + " from " + c.Source + " (" + pick.Reason + "), damage " + M(c.Damage) + ", range " + M(c.Range) + " m, flight " + M(c.Speed * c.Lifetime)
                    + " m" + (FsProbeModel.LongEnough(c) ? "" : " SHORT (needs low spawn or lifetime handling in FS-01b)") + ", audio " + c.Audio + "\n");
                GameObject go; if (prefabOf.TryGetValue(c, out go)) pickedPrefabs.Add(go);
            }
        }

        static void Smoke(StringBuilder sb, List<FsProjectile> all)
        {
            sb.Append("\n[smoke] smoke-screen weapon rounds (LoadoutType.SmokeScreen)\n");
            var smoke = all.Where(p => p.SmokeWeapon).ToList();
            if (smoke.Count == 0) sb.Append("  none loaded\n");
            foreach (var p in smoke)
            {
                sb.Append("  " + (p.Vanilla ? "vanilla" : "Workshop " + p.Mod) + " | " + p.Prefab + " | " + p.Source + " | " + p.Kind + " | occluders(L23) " + p.Occluders + " | particles " + p.Particles
                    + " | blast damage " + M(p.Damage) + " range " + M(p.Range) + " (ActorManager.Explode alerts AI within 50 m whatever the damage) | life " + M(p.Lifetime) + "\n");
                GameObject go;
                if (prefabOf.TryGetValue(p, out go))
                {
                    try
                    {
                        foreach (var c in go.GetComponentsInChildren<Collider>(true).Where(c => c != null && c.gameObject.layer == OccluderLayer))
                            sb.Append("    occluder " + c.GetType().Name + " on '" + c.gameObject.name + "' active-in-prefab " + c.gameObject.activeSelf + ", bounds " + V(c.bounds.size) + "\n");
                        var gp = go.GetComponent<GrenadeProjectile>();
                        if (gp != null) sb.Append("    grenade: onlyDetonateOnGround " + gp.onlyDetonateOnGround + ", bounciness " + M(gp.bounciness) + ", cleanupTime " + M(gp.cleanupTime) + ", activateOnExplosion " + (gp.activateOnExplosion != null ? gp.activateOnExplosion.name : "none") + "\n");
                    }
                    catch (Exception e) { sb.Append("    read failed: " + e.Message + "\n"); }
                }
            }
        }

        static void Skirmish(StringBuilder sb)
        {
            sb.Append("\n[skirmish flyover] native AirdropAnimation prefab (read only, not instantiated)\n");
            try
            {
                GameObject modePrefab = null;
                if (GameModeInfo.officialSkirmish != null) modePrefab = GameModeInfo.officialSkirmish.prefab;
                if (modePrefab == null && GameManager.instance.officialGameModes != null)
                    foreach (var gm in GameManager.instance.officialGameModes)
                        if (gm != null && gm.prefab != null && gm.prefab.GetComponent<SkirmishMode>() != null) { modePrefab = gm.prefab; break; }
                if (modePrefab == null) { sb.Append("  Skirmish mode prefab not reachable from this mode\n"); return; }
                var sk = modePrefab.GetComponent<SkirmishMode>();
                var ap = sk != null ? sk.airdropPrefab : null;
                if (ap == null) { sb.Append("  SkirmishMode.airdropPrefab is null\n"); return; }
                var anim = ap.GetComponent<AirdropAnimation>();
                sb.Append("  prefab '" + ap.name + "', AirdropAnimation " + (anim != null) + ", renderers " + ap.GetComponentsInChildren<Renderer>(true).Length
                    + ", particle systems " + Particles(ap) + ", cameras " + ap.GetComponentsInChildren<Camera>(true).Length + "\n");
                foreach (var a in ap.GetComponentsInChildren<AudioSource>(true))
                    sb.Append("    audio '" + a.gameObject.name + "' clip " + (a.clip != null ? a.clip.name + " " + M(a.clip.length) + " s" : "none") + ", loop " + a.loop + ", playOnAwake " + a.playOnAwake + "\n");
                if (anim != null)
                    sb.Append("    flightParent " + (anim.flightParent != null ? anim.flightParent.name : "none") + ", smokePuffPrefab " + (anim.smokePuffPrefab != null) + ", camera " + (anim.camera != null)
                        + " (FLIGHT_HEIGHT " + AirdropAnimation.FLIGHT_HEIGHT + ", FLIGHT_SPEED " + AirdropAnimation.FLIGHT_SPEED + ", ETA " + AirdropAnimation.FLIGHT_ETA + " s)\n");
                if (anim != null && anim.flightParent != null)
                    foreach (var r in anim.flightParent.GetComponentsInChildren<Renderer>(true)) sb.Append("    flight renderer '" + r.gameObject.name + "' " + r.GetType().Name + "\n");
            }
            catch (Exception e) { sb.Append("  read failed: " + e.Message + "\n"); }
        }

        // ---------------------------------------------------------------- map compatibility (raycasts only)
        static float DownHit(Vector3 p)
        {
            var origin = p + Vector3.up * FsProbeModel.SkyHeight;
            var ray = new Ray(origin, Vector3.down);
            float best = float.NaN;
            RaycastHit h;
            if (Physics.Raycast(ray, out h, FsProbeModel.SkyHeight + 50f, StaticMask)) best = h.distance;
            RaycastHit w;
            if (WaterLevel.Raycast(ray, out w, FsProbeModel.SkyHeight + 50f) && (float.IsNaN(best) || w.distance < best)) best = w.distance;
            return best;
        }

        static bool UpBlocked(Vector3 p)
        {
            return Physics.Raycast(new Ray(p + Vector3.up * 0.5f, Vector3.up), FsProbeModel.SkyHeight, StaticMask);
        }

        static bool Ground(Vector3 from, float down, out Vector3 point)
        {
            point = from;
            var ray = new Ray(from, Vector3.down);
            RaycastHit h, w;
            bool g = Physics.Raycast(ray, out h, down, StaticMask);
            bool water = WaterLevel.Raycast(ray, out w, down);
            if (!g && !water) return false;
            point = (g && (!water || h.distance <= w.distance)) ? h.point : w.point;
            return true;
        }

        static void Flags(StringBuilder sb)
        {
            sb.Append("\n[map] clear-sky check (ray from " + FsProbeModel.SkyHeight + " m above, slack " + FsProbeModel.SkySlack + " m; plus an upward ray) at each flag and 8 points 40 m around it\n");
            int clear = 0, blocked = 0, none = 0, flags = 0;
            float maxY = float.MinValue, minY = float.MaxValue;
            try
            {
                foreach (var sp in ActorManager.instance.spawnPoints)
                {
                    if (sp == null || flags >= 40) continue;
                    flags++;
                    var c = sp.transform.position;
                    int fc = 0, fb = 0, fn = 0; float worst = 0f;
                    for (int i = -1; i < 8; i++)
                    {
                        Vector3 from = i < 0 ? c + Vector3.up * 2f : c + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 40f + Vector3.up * 60f;
                        Vector3 g;
                        if (!Ground(from, i < 0 ? 30f : 160f, out g)) { fn++; continue; }
                        maxY = Mathf.Max(maxY, g.y); minY = Mathf.Min(minY, g.y);
                        float d = DownHit(g);
                        var v = FsProbeModel.Sky(d, UpBlocked(g));
                        if (v == FsSky.Clear) fc++; else if (v == FsSky.Blocked) { fb++; worst = Mathf.Max(worst, FsProbeModel.BlockerHeight(d)); } else fn++;
                    }
                    clear += fc; blocked += fb; none += fn;
                    sb.Append("  " + (sp.shortName ?? "?") + " " + V(c) + ": clear " + fc + ", blocked " + fb + (fb > 0 ? " (highest blocker " + M(worst) + " m above)" : "") + ", no ground " + fn + "\n");
                }
            }
            catch (Exception e) { sb.Append("  read failed: " + e.Message + "\n"); }
            int total = clear + blocked + none;
            sb.Append("  TOTAL " + flags + " flags, " + total + " points: clear " + clear + ", blocked " + blocked + ", no ground " + none
                + (total > 0 ? " (" + (100 * clear / total) + "% clear)" : "") + (maxY > minY ? ", ground height " + M(minY) + " to " + M(maxY) + " m" : "") + "\n");
            try { sb.Append("  water level " + M(WaterLevel.GetHeight()) + "\n"); } catch { }
        }

        // ---------------------------------------------------------------- RavenM prerequisites
        static void RavenM(StringBuilder sb, List<FsProjectile> all)
        {
            sb.Append("\n[ravenm]\n");
            try
            {
                var net = AccessTools.TypeByName("RavenM.IngameNetManager");
                if (net == null) { sb.Append("  RavenM not loaded (single player): projectile replication not involved\n"); return; }
                var inst = AccessTools.Field(net, "instance") != null ? AccessTools.Field(net, "instance").GetValue(null) : null;
                object isHost = inst != null ? Traverse.Create(inst).Field("IsHost").GetValue() : null;
                object isClient = inst != null ? Traverse.Create(inst).Field("IsClient").GetValue() : null;
                var lobbyT = AccessTools.TypeByName("RavenM.LobbySystem");
                object lobby = lobbyT != null && AccessTools.Field(lobbyT, "instance") != null ? AccessTools.Field(lobbyT, "instance").GetValue(null) : null;
                object inLobby = lobby != null ? Traverse.Create(lobby).Field("InLobby").GetValue() : null;
                sb.Append("  loaded, IsClient " + (isClient ?? "?") + ", IsHost " + (isHost ?? "?") + ", InLobby " + (inLobby ?? "?") + "\n");
                var tagT = AccessTools.TypeByName("RavenM.PrefabTag");
                if (tagT == null) { sb.Append("  PrefabTag type not found\n"); return; }
                foreach (var go in pickedPrefabs) sb.Append("  pick '" + Clean(go.name) + "' PrefabTag " + (go.GetComponent(tagT) != null) + "\n");
                int tagged = 0, totalLoaded = 0;
                foreach (var p in Resources.FindObjectsOfTypeAll<Projectile>()) { totalLoaded++; if (p.GetComponent(tagT) != null) tagged++; }
                sb.Append("  loaded Projectile objects tagged " + tagged + "/" + totalLoaded + " (lobby tags them at GameManager.StartGame only when InLobby)\n");
            }
            catch (Exception e) { sb.Append("  read failed: " + e.Message + "\n"); }
        }

        // ---------------------------------------------------------------- input and radio integration facts
        static void InputFacts(StringBuilder sb)
        {
            sb.Append("\n[input]\n");
            try
            {
                sb.Append("  binocular slot on " + ExtraSlots.BinocularsOn + ", keyboard key " + ExtraSlots.BinocularsKey + ", player has binoculars " + ExtraSlots.HasBinoculars + "\n");
                var a = LocalPlayer.actor;
                if (a != null && a.weapons != null && a.weapons.Length > ExtraSlots.BinocularSlot && a.weapons[ExtraSlots.BinocularSlot] != null)
                {
                    var w = a.weapons[ExtraSlots.BinocularSlot];
                    sb.Append("  binocular item '" + Clean(w.name) + "' native SquadLeaderKit " + (w is SquadLeaderKit) + "\n");
                }
                foreach (var b in new[] { SteelInput.KeyBinds.Call, SteelInput.KeyBinds.Fire, SteelInput.KeyBinds.Aim })
                {
                    string key = "?";
                    try { var gd = SteelInput.GetBindingGlyph(b, false); key = gd.isKeyCode ? gd.keyCode.ToString() : (gd.label ?? ""); } catch { }
                    bool bound = false; try { bound = SteelInput.HasInputBound(b); } catch { }
                    sb.Append("  native bind " + b + ": bound " + bound + ", key " + key + "\n");
                }
                BepInEx.Configuration.ConfigEntry<float> wh;
                if (Plugin.Instance.Config.TryGetEntry<float>(new BepInEx.Configuration.ConfigDefinition("Controls", "WheelHoldTime"), out wh)) sb.Append("  WheelHoldTime " + M(wh.Value) + " s\n");
            }
            catch (Exception e) { sb.Append("  read failed: " + e.Message + "\n"); }
        }

        static void Radio(StringBuilder sb)
        {
            sb.Append("\n[radio]\n");
            try
            {
                bool so = GameModeBase.activeGameMode is SpecOpsMode;
                sb.Append("  IngameDialog " + (IngameDialog.instance != null) + ", talking now " + IngameDialog.IsActorTalking() + ", Spec Ops " + so
                    + " (native SpecOpsDialog owns the dialog slot there), HqRadio level " + HqRadio.Level + "\n");
            }
            catch (Exception e) { sb.Append("  read failed: " + e.Message + "\n"); }
        }

        // ---------------------------------------------------------------- binocular designation samples
        static void Sample(StringBuilder sb, int n)
        {
            var cam = GameManager.GetMainCamera();
            var a = LocalPlayer.actor;
            if (cam == null || a == null) { sb.Append("[binoculars " + n + "] no camera or player\n"); return; }
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit h, w;
            bool g = Physics.Raycast(ray, out h, 999999f, StaticMask);
            bool water = WaterLevel.Raycast(ray, out w);
            bool hit = g || water;
            Vector3 pt = hit ? ((g && (!water || h.distance <= w.distance)) ? h.point : w.point) : Vector3.zero;
            float dist = hit ? Vector3.Distance(cam.transform.position, pt) : float.NaN;
            var sky = FsSky.NoGround; float down = float.NaN;
            int friends = 0, enemies = 0;
            if (hit)
            {
                down = DownHit(pt);
                sky = FsProbeModel.Sky(down, UpBlocked(pt));
                foreach (var o in ActorManager.instance.actors)
                {
                    if (o == null || o.dead || o == a) continue;
                    if (Vector3.Distance(o.Position(), pt) > FsProbeModel.DangerClose) continue;
                    if (o.team == a.team) friends++; else enemies++;
                }
            }
            sb.Append("[binoculars " + n + " +" + M(Time.timeSinceLevelLoad) + " s] hit " + hit + (hit ? " at " + V(pt) + (water && (!g || w.distance < h.distance) ? " (water)" : "") : "")
                + ", range " + M(dist) + " m, sky " + sky + (sky == FsSky.Blocked ? " (blocker " + M(FsProbeModel.BlockerHeight(down)) + " m above)" : "")
                + ", within " + M(FsProbeModel.DangerClose) + " m: friendly " + friends + ", enemy " + enemies + " -> " + FsProbeModel.Designation(hit, dist, sky, friends) + "\n");
        }
    }
}
#endif
