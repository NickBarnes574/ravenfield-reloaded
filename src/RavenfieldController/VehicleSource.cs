// UX-V01b-1 (Nick 14 Dec): the game side of the vehicle roster and browser.
// - VehicleCatalog: the 14 native slots (Reloaded's display order), installed vehicles and turrets, source-aware keys,
//   real prefab facts, a slot's pool, and the browser items for a slot. Reads GameManager.gameInfo.team[t] only;
//   every change goes through the team editor (the existing owner).
// - VehicleStore: Game.FavoriteVehicles / Game.RecentVehicles (D4), keyed by VehicleQuery.Key, never by name.
// - VehicleArt: progressive vehicle pictures. Lists use 256 px thumbnails, the details 512 px; visible and focused
//   vehicles render first, one per frame, never blocking; category icons until the art exists; the caches are
//   bounded and their measured size is logged ("[VehArt]").
// - VehicleSource: the IBrowserSource for EquipmentList (D5).
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal class VehicleSlotDef
    {
        public string Name; public bool Turret; public VehicleSpawner.VehicleSpawnType V; public TurretSpawner.TurretSpawnType T; public string Group;
        public string Category => Turret ? TacticalIcons.OtherVehicle : TacticalIcons.VehicleCategory(V.ToString());
    }

    internal static class VehicleCatalog
    {
        // Same order and names as the team editor (ground, air, water, turrets).
        public static readonly List<VehicleSlotDef> Slots = new List<VehicleSlotDef>();
        static VehicleCatalog()
        {
            Action<VehicleSpawner.VehicleSpawnType, string, string> v = (t, n, g) => Slots.Add(new VehicleSlotDef { V = t, Name = n, Group = g });
            Action<TurretSpawner.TurretSpawnType, string> tu = (t, n) => Slots.Add(new VehicleSlotDef { Turret = true, T = t, Name = n, Group = "TURRETS" });
            v(VehicleSpawner.VehicleSpawnType.Jeep, "Light vehicle", "GROUND");
            v(VehicleSpawner.VehicleSpawnType.JeepMachineGun, "Armed light vehicle", "GROUND");
            v(VehicleSpawner.VehicleSpawnType.Quad, "Quad bike", "GROUND");
            v(VehicleSpawner.VehicleSpawnType.Tank, "Tank", "GROUND");
            v(VehicleSpawner.VehicleSpawnType.Apc, "APC", "GROUND");
            v(VehicleSpawner.VehicleSpawnType.AttackHelicopter, "Attack helicopter", "AIR");
            v(VehicleSpawner.VehicleSpawnType.TransportHelicopter, "Transport helicopter", "AIR");
            v(VehicleSpawner.VehicleSpawnType.AttackPlane, "Attack plane", "AIR");
            v(VehicleSpawner.VehicleSpawnType.BomberPlane, "Bomber", "AIR");
            v(VehicleSpawner.VehicleSpawnType.AttackBoat, "Attack boat", "WATER");
            v(VehicleSpawner.VehicleSpawnType.Rhib, "Small boat", "WATER");
            tu(TurretSpawner.TurretSpawnType.MachineGun, "Machine gun turret");
            tu(TurretSpawner.TurretSpawnType.AntiTank, "Anti-tank turret");
            tu(TurretSpawner.TurretSpawnType.AntiAir, "Anti-air turret");
        }

        public static VehicleSlotDef SlotFor(bool turret, int type) =>
            Slots.FirstOrDefault(s => s.Turret == turret && (turret ? (int)s.T == type : (int)s.V == type));

        // One row per prefab. Mods often register the same prefab for several types (inventory 14 Dec: 674 registrations,
        // 195 distinct vehicles); MadeFor is the first, Types all of them (the browser's type tags).
        internal class Installed { public VehicleInfo Info; public VehicleSlotDef MadeFor; public List<VehicleSlotDef> Types; public bool Locked; public int Order; }

        // Official defaults, secret vehicles (locked ones flagged: the game hides them until unlocked), loaded mods.
        public static List<Installed> All()
        {
            var list = new List<Installed>();
            var am = ActorManager.instance; var mm = ModManager.instance;
            Action<VehicleInfo, bool, int, bool> add = (vi, turret, type, locked) =>
            {
                if (vi == null || vi.prefab == null) return;
                var slot = SlotFor(turret, type);
                if (slot == null) return;
                var had = list.FirstOrDefault(x => x.Info.prefab == vi.prefab);
                if (had != null) { if (!had.Types.Contains(slot)) had.Types.Add(slot); return; }
                list.Add(new Installed { Info = vi, MadeFor = slot, Types = new List<VehicleSlotDef> { slot }, Locked = locked, Order = list.Count });
            };
            try
            {
                if (am != null)
                {
                    for (int i = 0; i < VehicleSpawner.ALL_VEHICLE_TYPES.Length && i < am.defaultVehiclePrefabs.Length; i++)
                        add(VehicleInfo.GetFromPrefab(am.defaultVehiclePrefabs[i]), false, (int)VehicleSpawner.ALL_VEHICLE_TYPES[i], false);
                    for (int i = 0; i < TurretSpawner.ALL_TURRET_TYPES.Length && i < am.defaultTurretPrefabs.Length; i++)
                        add(VehicleInfo.GetFromPrefab(am.defaultTurretPrefabs[i]), true, (int)TurretSpawner.ALL_TURRET_TYPES[i], false);
                }
                if (mm != null && mm.secretVehicles != null)
                    foreach (ModManager.SecretVehicleUnlocks u in Enum.GetValues(typeof(ModManager.SecretVehicleUnlocks)))
                    {
                        if ((int)u >= mm.secretVehicles.Length) continue;
                        var e = mm.secretVehicles[(int)u];
                        if (e != null) add(e.vehicle, e.isTurret, e.isTurret ? (int)e.turretType : (int)e.vehicleType, !PlayerPrefs.HasKey(u.ToString()));
                    }
                if (mm != null && mm.loadedVehicleData != null)
                    foreach (var e in mm.loadedVehicleData)
                        if (e != null) add(e.vehicle, e.isTurret, e.isTurret ? (int)e.turretType : (int)e.vehicleType, false);
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[Vehicles] catalog: " + ex.Message); }
            return list;
        }

        static bool Official(VehicleInfo vi) => vi.sourceMod == null || vi.sourceMod.isOfficialContent;

        public static string Source(VehicleInfo vi) => Official(vi) ? "Official" : (string.IsNullOrEmpty(vi.sourceMod.title) ? "Mod" : vi.sourceMod.title);

        // D4: source-aware identity (Steamworks is not a build reference: read the id through Traverse).
        public static string Key(VehicleInfo vi)
        {
            if (vi == null || vi.prefab == null) return "";
            ulong ws = 0; string dir = "";
            if (!Official(vi))
            {
                try { ws = HarmonyLib.Traverse.Create(vi.sourceMod).Field("workshopItemId").Field("m_PublishedFileId").GetValue<ulong>(); } catch { }
                dir = vi.sourceMod.directoryName;
            }
            return VehicleQuery.Key(vi.prefab.name, ws, dir, Official(vi));
        }

        public static PrefabFacts Facts(VehicleInfo vi, VehicleSlotDef madeFor)
        {
            var f = new PrefabFacts { MadeFor = madeFor != null ? madeFor.Name : "", Category = madeFor != null ? TacticalIcons.Label(madeFor.Category) : "", Source = Source(vi) };
            try
            {
                var v = vi.prefab.GetComponent<Vehicle>();
                if (v == null) return f;
                f.Aircraft = v.IsAircraft(); f.Watercraft = v.IsWatercraft(); f.Amphibious = v.IsAmphibious(); f.Turret = v.isTurret;
                int seats = 0, weapons = 0;
                foreach (var s in v.seats) { if (s == null) continue; seats++; if (s.weapons != null) weapons += s.weapons.Length; }
                f.Seats = seats; f.Weapons = weapons;
                f.Health = v.maxHealth; f.DamagedBy = (int)v.armorDamagedBy;
            }
            catch { }
            return f;
        }

        static VehicleSlotInfo SlotInfo(int team, VehicleSlotDef s)
        {
            var ti = GameManager.instance.gameInfo.team[team];
            return s.Turret ? ti.turretSlot[s.T] : ti.vehicleSlot[s.V];
        }

        public static List<PoolEntry> Pool(int team, VehicleSlotDef s)
        {
            var l = new List<PoolEntry>();
            try
            {
                var si = SlotInfo(team, s);
                foreach (RarityTier t in RarityTierUtils.AllTiers())
                    foreach (var v in si.GetVehiclesInTier(t)) l.Add(new PoolEntry(Key(v), v.name ?? "", (int)t));
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[Vehicles] pool: " + ex.Message); }
            return l;
        }

        public static List<VehicleInfo> PoolInfos(int team, VehicleSlotDef s)
        {
            var l = new List<VehicleInfo>();
            try { var si = SlotInfo(team, s); foreach (RarityTier t in RarityTierUtils.AllTiers()) l.AddRange(si.GetVehiclesInTier(t)); } catch { }
            return l;
        }

        // Browser items for a slot: every vehicle (or turret) the slot may hold; tags = the native made-for type,
        // so the rail can narrow to the slot's own type. Pool members carry Equipped + their tier as the note.
        public static List<EquipItem> Items(int team, VehicleSlotDef slot)
        {
            var fav = VehicleStore.Favorites; var recent = VehicleStore.Recent;
            var items = new List<EquipItem>();
            VehicleSlotInfo si = null;
            try { si = SlotInfo(team, slot); } catch { }
            foreach (var x in All())
            {
                if (x.MadeFor.Turret != slot.Turret) continue;   // native rule: vehicles and turrets never mix
                var vi = x.Info; string key = Key(vi);
                var f = Facts(vi, x.MadeFor);
                if (x.Types.Count > 1) f.MadeFor = x.Types.Count <= 3 ? string.Join(", ", x.Types.Select(t => t.Name).ToArray()) : x.MadeFor.Name + " and " + (x.Types.Count - 1) + " other types";
                bool inPool = false; RarityTier tier = RarityTier.Common;
                try { inPool = si != null && si.IsAvailable(vi, out tier); } catch { }
                items.Add(new EquipItem
                {
                    Name = vi.name ?? vi.prefab.name, Pack = f.Source, Tags = x.Types.Select(t => t.Name).ToList(),
                    Equipped = inPool, Note = inPool ? VehicleQuery.TierName((int)tier) : null,
                    Favorite = fav.Contains(key), RecentRank = recent.IndexOf(key), Order = x.Order,
                    Restricted = x.Locked, RestrictReason = x.Locked ? "Locked: unlock it in the game first" : "",
                    Ref = vi, Key = key, CustomFacts = VehicleQuery.Facts(f), Seats = f.Seats, Health = f.Health,
                });
            }
            // 0.85.0.97 shots: three different "M1 Abrams" rows from one pack looked identical; name the variant.
            foreach (var g in items.GroupBy(i => i.Name).Where(g => g.Count() > 1))
                foreach (var it in g) { var vi = it.Ref as VehicleInfo; if (vi != null && vi.prefab != null && vi.prefab.name != it.Name) it.Name += " (" + vi.prefab.name + ")"; }
            return items;
        }

        public static List<string> TagOrder() => Slots.Select(s => s.Name).ToList();
    }

    internal static class VehicleStore
    {
        static ConfigEntry<string> favorites, recent;

        public static void Bind(ConfigFile c)
        {
            favorites = c.Bind("Game", "FavoriteVehicles", "", "Favorite vehicles (prefab@source keys separated by |). Toggle with R3 or right-click in the vehicle browser.");
            recent = c.Bind("Game", "RecentVehicles", "", "Recently assigned vehicles, newest first (prefab@source keys separated by |).");
            // Every scene change (a match starting, or back to the menu) frees the vehicle pictures: they are menu-only.
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) =>
            {
                if (mode != UnityEngine.SceneManagement.LoadSceneMode.Single) return;
                if (VehicleArt.Rendered > 0) Plugin.Log.LogInfo(VehicleArt.Report() + " -> released (scene " + sc.name + ")");
                VehicleArt.Release();
            };
        }

        public static HashSet<string> Favorites => VehicleQuery.ParseSet(favorites != null ? favorites.Value : "");
        public static List<string> Recent => EquipmentQuery.ParseRecent(recent != null ? recent.Value : "");
        public static bool ToggleFavorite(string key)
        {
            if (favorites == null || string.IsNullOrEmpty(key)) return false;
            bool on = !Favorites.Contains(key);
            favorites.Value = VehicleQuery.Toggle(favorites.Value, key, on);
            return on;
        }
        public static void PushRecent(string key) { if (recent != null && !string.IsNullOrEmpty(key)) recent.Value = EquipmentQuery.AddRecent(recent.Value, key); }
    }

    internal static class VehicleArt
    {
        public const int ThumbSize = 256, DetailSize = 512, ThumbCap = 160, DetailCap = 4;
        class Art { public Texture2D Tex; public Sprite Sprite; public long Bytes; public float Used; }
        static readonly Dictionary<GameObject, Art> thumbs = new Dictionary<GameObject, Art>(), details = new Dictionary<GameObject, Art>();
        static readonly List<KeyValuePair<GameObject, bool>> queue = new List<KeyValuePair<GameObject, bool>>();   // prefab, detail
        static GameObject pending; static bool pendingDetail; static Texture2D staging; static int pendingFrame;
        static RenderTexture scaler;
        public static Action<GameObject> Ready;      // a picture finished (the browser re-binds that row)
        public static int Rendered; public static double RenderMs;

        static Sprite Get(Dictionary<GameObject, Art> d, GameObject p)
        {
            if (p == null || !d.TryGetValue(p, out var a) || a.Tex == null) return null;
            a.Used = Time.unscaledTime;
            return a.Sprite;
        }
        public static Sprite Thumb(GameObject prefab) => Get(thumbs, prefab);
        public static Sprite Detail(GameObject prefab) => Get(details, prefab) ?? Get(thumbs, prefab);

        // Ask for pictures; later requests win (the most recently visible / focused go first).
        public static void Want(GameObject prefab, bool detail)
        {
            if (prefab == null || (detail ? details : thumbs).ContainsKey(prefab) || (prefab == pending && detail == pendingDetail)) return;
            queue.RemoveAll(kv => kv.Key == prefab && kv.Value == detail);
            queue.Add(new KeyValuePair<GameObject, bool>(prefab, detail));
            if (queue.Count > 64) queue.RemoveAt(0);   // only what is on screen matters
        }

        public static void ClearQueue() => queue.Clear();

        // One step per frame: start a render (the game copies it at the end of the frame), finish it next frame.
        public static void Tick()
        {
            try
            {
                if (pending != null)
                {
                    if (Time.frameCount <= pendingFrame) return;
                    Finish();
                    return;
                }
                if (queue.Count == 0 || GamePreview.instance == null || GamePreview.instance.vehiclePreviewCamera == null) return;
                var kv = queue[queue.Count - 1]; queue.RemoveAt(queue.Count - 1);
                var cam = GamePreview.instance.vehiclePreviewCamera.targetTexture;
                if (cam == null) return;
                if (staging == null || staging.width != cam.width || staging.height != cam.height)
                    staging = new Texture2D(cam.width, cam.height, TextureFormat.ARGB32, false, false);   // the game copies its camera image into this
                var sw = System.Diagnostics.Stopwatch.StartNew();
                GamePreview.RenderVehiclePreview(kv.Key, -1, staging);
                Fit();
                RenderMs += sw.Elapsed.TotalMilliseconds;
                pending = kv.Key; pendingDetail = kv.Value; pendingFrame = Time.frameCount;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[VehArt] render: " + e.Message); pending = null; queue.Clear(); }
        }

        // 0.85.0.99 (Nick's shots): the preview camera sits at a fixed distance, so very large vehicles (Stratocrane,
        // Land Fortress) filled the frame with a fragment. The copy just made is shrunk (preview rig only, put back
        // in Finish) until its bounds fit the camera; the crop in Finish then frames it.
        static Transform fitParent; static Vector3 fitScale;
        public const float MinFit = 0.15f;   // never shrink further: a bad bounds read must not make the vehicle vanish
        // 0.85.0.101 regression (most pictures blank): renderers on inactive objects (destroyed-state meshes, effects)
        // report empty bounds at the world origin, far from the preview rig, so every vehicle was shrunk to nothing.
        // Only visible mesh renderers count now, and the shrink has a floor.
        static bool Counts(Renderer r) =>
            r != null && r.enabled && r.gameObject.activeInHierarchy && (r is MeshRenderer || r is SkinnedMeshRenderer) && r.bounds.size.sqrMagnitude > 0f;
        static void Fit()
        {
            try
            {
                var gp = GamePreview.instance; var cam = gp.vehiclePreviewCamera; var parent = gp.vehiclePreviewParent;
                if (cam == null || parent == null || parent.childCount == 0) return;
                var obj = parent.GetChild(parent.childCount - 1);   // the copy just made (older ones are destroyed at frame end)
                var rs = obj.GetComponentsInChildren<Renderer>(false).Where(Counts).ToArray();
                if (rs.Length == 0) return;
                fitParent = parent; fitScale = parent.localScale;
                float total = 1f;
                for (int pass = 0; pass < 4; pass++)
                {
                    var b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    float worst = 0f; bool behind = false;
                    var p = cam.WorldToViewportPoint(parent.position);
                    for (int i = 0; i < 8; i++)
                    {
                        var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        var v = cam.WorldToViewportPoint(c);
                        if (v.z <= cam.nearClipPlane) { behind = true; break; }
                        worst = Mathf.Max(worst, Mathf.Abs(v.x - p.x), Mathf.Abs(v.y - p.y));
                    }
                    float f = behind ? 0.5f : (worst > 0.45f ? 0.45f / worst : 1f);
                    f = Mathf.Max(f, MinFit / total);
                    if (f >= 0.98f) break;
                    parent.localScale *= f; total *= f;
                }
                if (total < 0.98f) Plugin.Log.LogInfo("[VehArt] fit " + obj.name + " x" + total.ToString("0.00") + " (" + rs.Length + " renderers)");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[VehArt] fit: " + e.Message); }
        }

        static void Finish()
        {
            if (fitParent != null) { fitParent.localScale = fitScale; fitParent = null; }
            var p = pending; bool detail = pendingDetail; pending = null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int size = detail ? DetailSize : ThumbSize;
            if (scaler == null || scaler.width != size) { if (scaler != null) scaler.Release(); scaler = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32); }
            // 0.85.0.97 shots: the game's preview camera does not frame by size (a quad bike filled ~10% of the picture).
            // Find the vehicle's bounds on a small probe (pixels unlike the corner background) and blit only that square.
            var crop = Bounds();
            Graphics.Blit(staging, scaler, new Vector2(crop.width, crop.height), new Vector2(crop.x, crop.y));
            var prev = RenderTexture.active; RenderTexture.active = scaler;
            var tex = new Texture2D(size, size, TextureFormat.ARGB32, false, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply(false, true);   // no CPU copy kept
            RenderTexture.active = prev;
            var a = new Art { Tex = tex, Sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f)), Used = Time.unscaledTime };
            a.Bytes = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
            if (a.Bytes <= 0) a.Bytes = (long)size * size * 4;   // 0.85.0.97: the Profiler reports 0 in release players; ARGB32, no mips, GPU copy only
            var d = detail ? details : thumbs;
            d[p] = a;
            Trim(d, detail ? DetailCap : ThumbCap);
            Rendered++; RenderMs += sw.Elapsed.TotalMilliseconds;
            Ready?.Invoke(p);
        }

        const int ProbeSize = 96;
        static RenderTexture probeRt; static Texture2D probeTex;

        // Normalized square around the non-background pixels, 10% margin; the full picture if nothing stands out.
        static Rect Bounds()
        {
            try
            {
                if (probeRt == null) { probeRt = new RenderTexture(ProbeSize, ProbeSize, 0, RenderTextureFormat.ARGB32); probeTex = new Texture2D(ProbeSize, ProbeSize, TextureFormat.ARGB32, false, false); }
                Graphics.Blit(staging, probeRt);
                var prev = RenderTexture.active; RenderTexture.active = probeRt;
                probeTex.ReadPixels(new Rect(0, 0, ProbeSize, ProbeSize), 0, 0, false);
                RenderTexture.active = prev;
                var px = probeTex.GetPixels32();
                var bg = px[0];
                int x0 = ProbeSize, y0 = ProbeSize, x1 = -1, y1 = -1;
                for (int y = 0; y < ProbeSize; y++)
                    for (int x = 0; x < ProbeSize; x++)
                    {
                        var c = px[y * ProbeSize + x];
                        if (Mathf.Abs(c.r - bg.r) + Mathf.Abs(c.g - bg.g) + Mathf.Abs(c.b - bg.b) < 24) continue;
                        if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
                if (x1 < 0) return new Rect(0, 0, 1, 1);
                float side = Mathf.Max(x1 - x0 + 1, y1 - y0 + 1) * 1.2f;
                side = Mathf.Clamp(side, ProbeSize * 0.25f, ProbeSize);   // never zoom past 4x (tiny vehicles would blur)
                float cx = (x0 + x1 + 1) * 0.5f, cy = (y0 + y1 + 1) * 0.5f;
                float sx = Mathf.Clamp(cx - side * 0.5f, 0, ProbeSize - side), sy = Mathf.Clamp(cy - side * 0.5f, 0, ProbeSize - side);
                return new Rect(sx / ProbeSize, sy / ProbeSize, side / ProbeSize, side / ProbeSize);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[VehArt] crop: " + e.Message); return new Rect(0, 0, 1, 1); }
        }

        static void Trim(Dictionary<GameObject, Art> d, int cap)
        {
            while (d.Count > cap)
            {
                var old = d.OrderBy(kv => kv.Value.Used).First();
                if (old.Value.Sprite != null) UnityEngine.Object.Destroy(old.Value.Sprite);
                if (old.Value.Tex != null) UnityEngine.Object.Destroy(old.Value.Tex);
                d.Remove(old.Key);
            }
        }

        // Measured (Profiler.GetRuntimeMemorySizeLong per texture), not the theoretical size.
        public static string Report() =>
            "[VehArt] thumbs " + thumbs.Count + "/" + ThumbCap + " = " + (thumbs.Values.Sum(a => a.Bytes) / 1024) + " KB, details " + details.Count + "/" + DetailCap + " = " + (details.Values.Sum(a => a.Bytes) / 1024)
            + " KB, rendered " + Rendered + " in " + RenderMs.ToString("0") + " ms CPU (" + (Rendered > 0 ? (RenderMs / Rendered).ToString("0.0") : "0") + " ms each), queue " + queue.Count;

        // Leaving the menus (a match starts): the menu preview rig is gone; free everything.
        public static void Release()
        {
            foreach (var d in new[] { thumbs, details })
            {
                foreach (var a in d.Values) { if (a.Sprite != null) UnityEngine.Object.Destroy(a.Sprite); if (a.Tex != null) UnityEngine.Object.Destroy(a.Tex); }
                d.Clear();
            }
            if (fitParent != null) { fitParent.localScale = fitScale; fitParent = null; }
            queue.Clear(); pending = null;
            if (staging != null) { UnityEngine.Object.Destroy(staging); staging = null; }
            if (scaler != null) { scaler.Release(); UnityEngine.Object.Destroy(scaler); scaler = null; }
            if (probeRt != null) { probeRt.Release(); UnityEngine.Object.Destroy(probeRt); probeRt = null; }
            if (probeTex != null) { UnityEngine.Object.Destroy(probeTex); probeTex = null; }
        }
    }

    internal sealed class VehicleSource : IBrowserSource
    {
        public static readonly VehicleSource Instance = new VehicleSource();
        static readonly BrowserWords words = new BrowserWords
        {
            SearchPrompt = "Search vehicles", AllCaption = "ALL VEHICLES", TagsCaption = "VEHICLE TYPE", AllTagsLabel = "All types",
            FocusCaption = "FOCUSED VEHICLE", CurrentCaption = "IN THIS SLOT NOW", ImpactCaption = "This slot", CurrentWord = "In this slot",
            NoneTitle = "No vehicle selected", NoneMatch = "No vehicles match these filters",
            HiddenCurrent = "Vehicles in this slot are hidden by the filters.  Clear filters", RecentHint = "Vehicles you assign show up here.", Noun = "vehicle",
            MetaTags = 2, HiddenRule = "locked (View shows them)", ShownRule = "locked (shown dimmed)",
        };
        static EquipSort sort = EquipSort.Default;
        public string PoolText = "";                     // the host's slot pool, for the IN THIS SLOT NOW line
        public Func<EquipItem, string> ImpactOf;         // the host's "what A does here" line

        public BrowserWords Words => words;
        public EquipSort[] Sorts => VehicleQuery.Sorts;
        public EquipSort Sort { get => sort; set => sort = value; }

        static GameObject Prefab(EquipItem it) => (it.Ref as VehicleInfo)?.prefab;
        static Sprite Icon(EquipItem it)
        {
            var slot = it.Tags.Count > 0 ? VehicleCatalog.Slots.FirstOrDefault(s => s.Name == it.Tags[0]) : null;
            return Icons.Get(slot != null ? slot.Category : TacticalIcons.OtherVehicle);
        }
        public Sprite Art(EquipItem it)
        {
            var s = VehicleArt.Thumb(Prefab(it));   // the host asks for the visible rows' art (VehicleArt.Want)
            return s ?? Icon(it);
        }
        public Sprite DetailArt(EquipItem it)
        {
            var p = Prefab(it); var s = VehicleArt.Detail(p);
            VehicleArt.Want(p, true);
            return s ?? Icon(it);
        }
        public string Impact(EquipItem it) => ImpactOf != null ? ImpactOf(it) : "";
        public string Compare(EquipItem it, EquipItem current, HashSet<string> typeTags) => "";
        public string CurrentText(IList<EquipItem> items, EquipItem current) => PoolText;
    }
}
