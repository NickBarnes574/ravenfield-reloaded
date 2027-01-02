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

        // Spawned vehicles keep their prefab's name: name -> the type it was made for ("" = two vehicles with the same name
        // and different types). Read once per level; mods don't change during a match.
        static Dictionary<string, string> madeFor; static int madeForScene = -1;
        public static string MadeForOf(Vehicle v)
        {
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (madeFor == null || madeForScene != scene)
            {
                madeForScene = scene; madeFor = new Dictionary<string, string>();
                foreach (var x in All())
                {
                    if (x.MadeFor.Turret) continue;
                    string t = x.MadeFor.V.ToString(), had;
                    madeFor[x.Info.prefab.name] = madeFor.TryGetValue(x.Info.prefab.name, out had) && had != t ? "" : t;
                }
            }
            string r;
            return madeFor.TryGetValue(v.gameObject.name.Replace("(Clone)", "").Trim(), out r) && r.Length > 0 ? r : null;
        }

        // ---------- the menus: what stands in for the game's vehicles on our maps (Nick, 1 Jan 2027: only our own maps) ----------
        // An army still holds the game's vehicle, as its file does. The lists show ours in its place: name, picture and a line that says so.
        static bool InMenu { get { return GameManager.IsInMainMenu(); } }
        static bool Yours(int team) { int mine = MatchScreen.Current != null ? MatchScreen.Current.Team ?? 0 : 0; return !SoldierWinter.Enemy(team, mine); }
        static bool ownMap; static float ownMapAt = -99f;
        static bool OwnMap { get { if (Time.unscaledTime - ownMapAt > 5f) { ownMapAt = Time.unscaledTime; ownMap = OwnMaps.Any(); } return ownMap; } }
        public static VehicleSpec[] Ours(VehicleInfo vi, int team) { return InMenu && OwnMap && vi != null ? OwnVehicles.Meets(vi.prefab, Yours(team)) : null; }
        public static string Called(VehicleInfo vi, int team) { var of = Ours(vi, team); return of != null ? VehicleLooks.Called(of) : vi.name ?? vi.prefab.name; }
        // Whose picture to ask VehicleArt for.
        public static GameObject Look(VehicleInfo vi, int team) { var of = Ours(vi, team); return of != null ? VehicleArt.Stand(of[0]) : vi != null ? vi.prefab : null; }
        public static GameObject Look(EquipItem it) { return it == null ? null : it.Look as GameObject ?? (it.Ref as VehicleInfo)?.prefab; }
        static void ShowOurs(EquipItem it, VehicleInfo vi, int team, PrefabFacts f)
        {
            var of = Ours(vi, team); if (of == null) return; string game = it.Name; bool one = of.Length == 1;
            it.Name = VehicleLooks.Called(of); it.Look = VehicleArt.Stand(of[0]); it.Pack = f.Source = "Reloaded"; it.Seats = f.Seats = null; it.Health = f.Health = one ? of[0].Health : (float?)null; f.Weapons = null; f.DamagedBy = null;      // the game's numbers say nothing about ours
            f.OurMaps = one ? of[0].Name : "Any of " + VehicleLooks.Listed(of); f.GameMaps = game; it.CustomFacts = VehicleQuery.Facts(f);
        }

        static bool Official(VehicleInfo vi) => vi.sourceMod == null || vi.sourceMod.isOfficialContent;

        public static string Source(VehicleInfo vi) => OwnVehicles.SpecOf(vi.prefab) != null ? "Reloaded" : Official(vi) ? "Official" : (string.IsNullOrEmpty(vi.sourceMod.title) ? "Mod" : vi.sourceMod.title);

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
                    foreach (var v in si.GetVehiclesInTier(t)) l.Add(new PoolEntry(Key(v), v.prefab != null ? Called(v, team) : v.name ?? "", (int)t));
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
                ShowOurs(items[items.Count - 1], vi, team, f);
            }
            // 0.85.0.97 shots: three different "M1 Abrams" rows from one pack looked identical; name the variant.
            foreach (var g in items.GroupBy(i => i.Name).Where(g => g.Count() > 1))
                foreach (var it in g) { var vi = it.Ref as VehicleInfo; if (vi != null && vi.prefab != null && vi.prefab.name != it.Name) it.Name += " (" + vi.prefab.name + ")"; }
            return items;
        }

        // UX-V01c SPAWN context: every installed vehicle, no slot (nothing is equipped); turrets and locked vehicles
        // stay listed but restricted with the reason (View shows them).
        // own: with our vehicles that take no game vehicle's place, so that nothing else in the list leads to them (the match spawner only: armies and drops keep what they can store).
        public static List<EquipItem> SpawnItems(bool own = false)
        {
            var fav = VehicleStore.Favorites; var recent = VehicleStore.Recent;
            var items = new List<EquipItem>();
            var all = All();
            if (own) all = WithOurs(all);
            foreach (var x in all)
            {
                var vi = x.Info; string key = Key(vi);
                var f = Facts(vi, x.MadeFor);
                string why = x.Locked ? "Locked: unlock it in the game first" : x.MadeFor.Turret ? VehicleSpawnModel.KindUnsupported(SpawnKind.Turret) : null;
                items.Add(new EquipItem
                {
                    Name = vi.name ?? vi.prefab.name, Pack = f.Source, Tags = x.Types.Select(t => t.Name).ToList(),
                    Favorite = fav.Contains(key), RecentRank = recent.IndexOf(key), Order = x.Order,
                    Restricted = why != null, RestrictReason = why ?? "",
                    Ref = vi, Key = key, CustomFacts = VehicleQuery.Facts(f), Seats = f.Seats, Health = f.Health,
                });
                if (!own) ShowOurs(items[items.Count - 1], vi, MatchScreen.Current != null && MatchScreen.Current.Team == 1 ? 1 : 0, f);      // the drops are your side's
            }
            foreach (var g in items.GroupBy(i => i.Name).Where(g => g.Count() > 1))
                foreach (var it in g) { var vi = it.Ref as VehicleInfo; if (vi != null && vi.prefab != null && vi.prefab.name != it.Name) it.Name += " (" + vi.prefab.name + ")"; }
            return items;
        }

        // On our own maps: each of the game's that ours stand in for makes room for those, so that what you pick is what comes. Then the truck, which no kind of the game's leads to.
        static List<Installed> WithOurs(List<Installed> all)
        {
            var list = new List<Installed>(); var had = new HashSet<VehicleSpec>();
            foreach (var x in all)
            {
                var of = x.MadeFor.Turret ? null : OwnVehicles.Instead(x.Info.prefab); int n = 0;
                if (of != null) foreach (var s in of) if (had.Contains(s) || AddOurs(list, s, x.MadeFor)) { had.Add(s); n++; }
                if (n == 0) { x.Order = list.Count; list.Add(x); }
            }
            AddOurs(list, VehicleSpec.Lmtv, SlotFor(false, (int)VehicleSpawner.VehicleSpawnType.Jeep)); return list;
        }
        static bool AddOurs(List<Installed> list, VehicleSpec s, VehicleSlotDef slot)
        {
            var prefab = OwnVehicles.Named(s.Id); if (prefab == null) return false;
            list.Add(new Installed { Info = new VehicleInfo(prefab, null) { name = s.Name }, MadeFor = slot, Types = new List<VehicleSlotDef> { slot }, Order = list.Count }); return true;
        }

        public static List<string> TagOrder() => Slots.Select(s => s.Name).ToList();
    }

    internal static class VehicleStore
    {
        // Takes a vehicle out of the match. The game only forgets one that is shot; one that is just destroyed stays in its lists and throws an error every frame.
        internal static void Remove(Vehicle v)
        {
            if (v == null) return;
            try { if (ActorManager.instance != null && ActorManager.instance.vehicles.Contains(v)) ActorManager.DropVehicle(v); } catch (System.Exception e) { Plugin.Log.LogWarning("[Vehicles] removal: " + e.Message); }
            UnityEngine.Object.Destroy(v.gameObject);
        }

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
                SandboxSpawner.Reset("scene " + sc.name);   // UX-V01c: match end / restart: tracking starts empty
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
        public const int ThumbSize = 256, DetailW = 768, DetailH = 512, ThumbCap = 160, DetailCap = 4;   // 0.85.0.104 (Nick): details are a large 3:2 picture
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
                if (queue.Count == 0) return;
                var next = queue[queue.Count - 1]; if (Ours(next.Key, next.Value)) { queue.RemoveAt(queue.Count - 1); Ready?.Invoke(next.Key); return; }
                if (GamePreview.instance == null || GamePreview.instance.vehiclePreviewCamera == null)
                {
                    // UX-V01c: in a match the menu's preview rig is gone; Reloaded's own rig renders a stripped copy.
                    if (!MatchPreviewRig.Usable) return;
                    var mk = queue[queue.Count - 1]; queue.RemoveAt(queue.Count - 1);
                    if (staging == null || staging.width != MatchPreviewRig.Size || staging.height != MatchPreviewRig.Size)
                    {
                        if (staging != null) UnityEngine.Object.Destroy(staging);
                        staging = new Texture2D(MatchPreviewRig.Size, MatchPreviewRig.Size, TextureFormat.ARGB32, false, false);
                        staging.wrapMode = TextureWrapMode.Clamp;
                    }
                    var msw = System.Diagnostics.Stopwatch.StartNew();
                    bool ok = MatchPreviewRig.Render(mk.Key, staging, fitFor.TryGetValue(mk.Key, out var mf) ? mf : 1f);
                    RenderMs += msw.Elapsed.TotalMilliseconds;
                    if (ok) { pending = mk.Key; pendingDetail = mk.Value; pendingFrame = Time.frameCount - 1; }   // already rendered: finish this frame
                    if (pending != null) Finish();
                    return;
                }
                var kv = queue[queue.Count - 1]; queue.RemoveAt(queue.Count - 1);
                var cam = GamePreview.instance.vehiclePreviewCamera.targetTexture;
                if (cam == null) return;
                if (staging == null || staging.width != cam.width || staging.height != cam.height)
                {
                    staging = new Texture2D(cam.width, cam.height, TextureFormat.ARGB32, false, false);   // the game copies its camera image into this
                    staging.wrapMode = TextureWrapMode.Clamp;   // a 3:2 crop of a tall vehicle may reach past the edge: extend the background
                }
                var sw = System.Diagnostics.Stopwatch.StartNew();
                GamePreview.RenderVehiclePreview(kv.Key, -1, staging);
                Fit(kv.Key);
                RenderMs += sw.Elapsed.TotalMilliseconds;
                pending = kv.Key; pendingDetail = kv.Value; pendingFrame = Time.frameCount;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[VehArt] render: " + e.Message); pending = null; queue.Clear(); }
        }

        // A place in the lists for one of ours that isn't made yet (the menus): an empty object that only says whose picture it asks for.
        static readonly Dictionary<GameObject, VehicleSpec> stands = new Dictionary<GameObject, VehicleSpec>();
        public static GameObject Stand(VehicleSpec s)
        {
            foreach (var kv in stands) if (kv.Value == s && kv.Key != null) return kv.Key;
            var go = new GameObject("Reloaded picture of " + s.Id); go.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(go); stands[go] = s; return go;
        }

        // Our own vehicles have finished pictures, all from the same side and in the same light: put on the lists' background, the small one whole across a square.
        static bool Ours(GameObject prefab, bool detail)
        {
            VehicleSpec s; if (!stands.TryGetValue(prefab, out s)) s = OwnVehicles.SpecOf(prefab); var from = s != null ? Glyphs.Once(VehicleLooks.Picture(s)) : null; if (from == null) return stands.ContainsKey(prefab);      // an empty one has nothing to draw
            try
            {
                if (from.width != DetailW || from.height != DetailH) return stands.ContainsKey(prefab);
                var px = from.GetPixels32(); Color32 back = Theme.Thumbnail; int w = detail ? DetailW : ThumbSize, h = detail ? DetailH : ThumbSize, step = detail ? 1 : DetailW / ThumbSize, low = detail ? 0 : (ThumbSize * step - DetailH) / 2; var to = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int r = 0, g = 0, b = 0, n = step * step * 255;
                    for (int j = 0; j < step; j++) for (int i = 0; i < step; i++)
                    {
                        int fy = y * step + j - low, a = 0; var p = back; if (fy >= 0 && fy < DetailH) { p = px[fy * DetailW + x * step + i]; a = p.a; }
                        r += p.r * a + back.r * (255 - a); g += p.g * a + back.g * (255 - a); b += p.b * a + back.b * (255 - a);
                    }
                    var c = back; c.r = (byte)(r / n); c.g = (byte)(g / n); c.b = (byte)(b / n); c.a = 255; to[y * w + x] = c;
                }
                var tex = new Texture2D(w, h, TextureFormat.ARGB32, false, false) { name = "Reloaded picture " + s.Id, wrapMode = TextureWrapMode.Clamp }; tex.SetPixels32(to); tex.Apply(false, true);
                var d = detail ? details : thumbs; d[prefab] = new Art { Tex = tex, Sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f)), Used = Time.unscaledTime, Bytes = (long)w * h * 4 }; Trim(d, detail ? DetailCap : ThumbCap); return true;
            }
            finally { UnityEngine.Object.Destroy(from); }
        }

        // 0.85.0.99 (Nick's shots): the preview camera sits at a fixed distance, so very large vehicles (Stratocrane,
        // Land Fortress) filled the frame with a fragment. The copy just made is shrunk (preview rig only, put back
        // in Finish) until its bounds fit the camera; the crop in Finish then frames it.
        static Transform fitParent; static Vector3 fitScale;
        // Size fit, measured on the picture itself (0.85.0.104). 0.85.0.100-0.85.0.103 estimated it from renderer
        // bounds, which are unreliable for mod vehicles (hidden wreck meshes sit at the world origin, some vehicles
        // carry oversized helper meshes: M1 Abrams hit the floor), so most vehicles came out tiny. Now every vehicle
        // renders at full size first; if it touches the picture edge it is shrunk and rendered again (at most 3 times).
        // The scale found is kept per prefab, so the larger details picture starts at the right size.
        static readonly Dictionary<GameObject, float> fitFor = new Dictionary<GameObject, float>();
        static readonly Dictionary<GameObject, int> fitTries = new Dictionary<GameObject, int>();
        public const float FitStep = 0.6f; public const int FitTriesMax = 3;
        static void Fit(GameObject prefab)
        {
            try
            {
                if (!fitFor.TryGetValue(prefab, out var f) || f >= 0.999f) return;
                var parent = GamePreview.instance.vehiclePreviewParent;
                if (parent == null) return;
                fitParent = parent; fitScale = parent.localScale;
                parent.localScale *= f;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[VehArt] fit: " + e.Message); }
        }

        static void Finish()
        {
            if (fitParent != null) { fitParent.localScale = fitScale; fitParent = null; }
            var p = pending; bool detail = pendingDetail; pending = null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int w = detail ? DetailW : ThumbSize, h = detail ? DetailH : ThumbSize;
            // 0.85.0.97 shots: the game's preview camera does not frame by size (a quad bike filled ~10% of the picture).
            // Find the vehicle's bounds on a small probe (pixels unlike the background) and blit only that area.
            bool touches;
            var crop = Bounds(w / (float)h, out touches);
            if (touches && p != null)
            {
                fitTries.TryGetValue(p, out var n);
                if (n < FitTriesMax)
                {
                    fitTries[p] = n + 1;
                    fitFor[p] = (fitFor.TryGetValue(p, out var f0) ? f0 : 1f) * FitStep;
                    queue.Add(new KeyValuePair<GameObject, bool>(p, detail));   // again, next (last in the queue goes first)
                    Plugin.Log.LogInfo("[VehArt] fit " + p.name + " x" + fitFor[p].ToString("0.00"));
                    RenderMs += sw.Elapsed.TotalMilliseconds;
                    return;
                }
            }
            if (scaler == null || scaler.width != w || scaler.height != h) { if (scaler != null) scaler.Release(); scaler = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32); }
            Graphics.Blit(staging, scaler, new Vector2(crop.width, crop.height), new Vector2(crop.x, crop.y));
            var prev = RenderTexture.active; RenderTexture.active = scaler;
            var tex = new Texture2D(w, h, TextureFormat.ARGB32, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false, true);   // no CPU copy kept
            RenderTexture.active = prev;
            var a = new Art { Tex = tex, Sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f)), Used = Time.unscaledTime };
            a.Bytes = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
            if (a.Bytes <= 0) a.Bytes = (long)w * h * 4;   // 0.85.0.97: the Profiler reports 0 in release players; ARGB32, no mips, GPU copy only
            var d = detail ? details : thumbs;
            d[p] = a;
            Trim(d, detail ? DetailCap : ThumbCap);
            Rendered++; RenderMs += sw.Elapsed.TotalMilliseconds;
            Ready?.Invoke(p);
        }

        const int ProbeSize = 96;
        static RenderTexture probeRt; static Texture2D probeTex;

        // Normalized area (aspect = output width / height in pixels) around the non-background pixels, 10% margin;
        // the full picture if nothing stands out. touches = the vehicle reaches the picture edge (too big for the camera).
        static Rect Bounds(float aspect, out bool touches)
        {
            touches = false;
            try
            {
                if (probeRt == null) { probeRt = new RenderTexture(ProbeSize, ProbeSize, 0, RenderTextureFormat.ARGB32); probeTex = new Texture2D(ProbeSize, ProbeSize, TextureFormat.ARGB32, false, false); }
                Graphics.Blit(staging, probeRt);
                var prev = RenderTexture.active; RenderTexture.active = probeRt;
                probeTex.ReadPixels(new Rect(0, 0, ProbeSize, ProbeSize), 0, 0, false);
                RenderTexture.active = prev;
                var px = probeTex.GetPixels32();
                int last = ProbeSize - 1;
                var cs = new[] { px[0], px[last], px[last * ProbeSize], px[last * ProbeSize + last] };
                var bg = cs[VehicleQuery.Background(cs.Select(c => new int[] { c.r, c.g, c.b }).ToArray())];   // a vehicle covering one corner must not become the background
                int x0 = ProbeSize, y0 = ProbeSize, x1 = -1, y1 = -1;
                for (int y = 0; y < ProbeSize; y++)
                    for (int x = 0; x < ProbeSize; x++)
                    {
                        var c = px[y * ProbeSize + x];
                        if (!VehicleQuery.Differs(c.r, c.g, c.b, bg.r, bg.g, bg.b)) continue;
                        if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
                if (x1 < 0) return new Rect(0, 0, 1, 1);
                touches = x0 == 0 || y0 == 0 || x1 == last || y1 == last;
                float camAspect = staging.width / (float)staging.height;
                var r = VehicleQuery.Crop(x0, y0, x1, y1, ProbeSize, aspect / camAspect);
                return new Rect(r[0], r[1], r[2], r[3]);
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
            fitFor.Clear(); fitTries.Clear();
            queue.Clear(); pending = null;
            if (staging != null) { UnityEngine.Object.Destroy(staging); staging = null; }
            if (scaler != null) { scaler.Release(); UnityEngine.Object.Destroy(scaler); scaler = null; }
            if (probeRt != null) { probeRt.Release(); UnityEngine.Object.Destroy(probeRt); probeRt = null; }
            if (probeTex != null) { UnityEngine.Object.Destroy(probeTex); probeTex = null; }
            MatchPreviewRig.Release();
        }
    }

    // UX-V01c: vehicle pictures inside a match (the spawner's browser). The menu's GamePreview rig exists only in the
    // menu scene, so this renders a stripped copy: the prefab is copied while inactive (no Awake, nothing registers),
    // every component except transforms and mesh renderers is removed, then the copy is shown on layer 30 to an own
    // camera far above the map, read back synchronously and destroyed in the same frame.
    internal static class MatchPreviewRig
    {
        public const int Size = 512, Layer = 30;
        static GameObject root; static Camera cam; static RenderTexture rt;
        static readonly Vector3 Home = new Vector3(0f, 9000f, 0f);

        public static bool Usable
        {
            get
            {
                bool noGameplay;
                return Armory.Open || GameManager.instance != null && GameManager.IsIngame(out noGameplay);
            }
        }

        static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("RF Vehicle Preview Rig");   // a scene object: unloaded with the match
            root.transform.position = Home;
            var cg = new GameObject("Camera"); cg.transform.SetParent(root.transform, false);
            cam = cg.AddComponent<Camera>();
            cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Theme.Thumbnail; cam.fieldOfView = 30f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 3000f;
            cam.allowHDR = false; cam.allowMSAA = true;
            var lg = new GameObject("Light"); lg.transform.SetParent(root.transform, false);
            lg.transform.rotation = Quaternion.Euler(45f, -40f, 0f);
            var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.cullingMask = 1 << Layer; l.intensity = 1.1f; l.shadows = LightShadows.None;
            rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        }

        static readonly System.Type[] Keep = { typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer), typeof(SkinnedMeshRenderer) };

        static int StripRank(Component c)
        {
            if (c is MonoBehaviour) return 0;
            if (c is Rigidbody || c is Camera || c is Canvas || c is AudioSource || c is CanvasRenderer) return 2;
            if (c.GetType().Name == "ParticleSystem") return 2;   // ParticleSystem by name: its module is not referenced
            return 1;
        }

        // Another script on the same object declares [RequireComponent] of this one's type (Text <- AmmoCountUiText).
        static bool Required(Component c)
        {
            var t = c.GetType();
            foreach (var o in c.GetComponents<MonoBehaviour>())
            {
                if (o == null || o == c) continue;
                foreach (RequireComponent r in Attribute.GetCustomAttributes(o.GetType(), typeof(RequireComponent), true))
                    if ((r.m_Type0 != null && r.m_Type0.IsAssignableFrom(t)) || (r.m_Type1 != null && r.m_Type1.IsAssignableFrom(t)) || (r.m_Type2 != null && r.m_Type2.IsAssignableFrom(t))) return true;
            }
            return false;
        }

        // Leaves only transforms and meshes on an inactive copy, so nothing on it can wake up. Returns what could not be removed.
        // Also used for the weapons on the loadout screen (LoadoutStand).
        internal static int Strip(GameObject copy)
        {
            // LOD groups: show only the most detailed level.
            foreach (var g in copy.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null) r.enabled = false;
            }
            // Dependents first, so Unity never refuses a removal ("Can't remove X because Y depends on it" logged
            // thousands of errors in Nick's 0.85.20.2 run): scripts, then joints/colliders/filters, then the
            // components others hang on (Rigidbody, Camera, Canvas, AudioSource, ParticleSystem, CanvasRenderer).
            for (int pass = 0; pass < 6; pass++)
            {
                int rank = pass < 4 ? 0 : pass - 3;   // scripts get four passes: a script one of its neighbours [RequireComponent]s waits
                foreach (var c in copy.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || Keep.Any(k => k.IsInstanceOfType(c)) || StripRank(c) != rank) continue;
                    if (rank == 0 && pass < 3 && Required(c)) continue;
                    try { UnityEngine.Object.DestroyImmediate(c); } catch { }
                }
            }
            // Safety (Nick's V01c review): the copy is only ever activated when nothing but transforms, meshes and
            // mesh renderers is left, so no vehicle script (no Vehicle.Start registration), no audio and no physics
            // can wake up. Anything left = skip the picture and count it.
            int left = 0;
            foreach (var c in copy.GetComponentsInChildren<Component>(true)) if (c != null && !Keep.Any(k => k.IsInstanceOfType(c))) left++;
            return left;
        }

        public static bool Render(GameObject prefab, Texture2D dest, float scale)
        {
            if (prefab == null) return false;
            Ensure();
            GameObject copy = null;
            bool was = prefab.activeSelf;
            try
            {
                prefab.SetActive(false);
                try { copy = UnityEngine.Object.Instantiate(prefab, root.transform); } finally { prefab.SetActive(was); }
                int left = Strip(copy);
                Renders++;
                if (left > 0) { Skipped++; Plugin.Log.LogWarning("[VehArt] match rig " + prefab.name + ": " + left + " components could not be removed; not rendered"); return false; }
                foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.Euler(0f, 150f, 0f);   // three-quarter front view
                copy.transform.localScale = prefab.transform.localScale;
                copy.SetActive(true);
                bool any = false; var b = new Bounds();
                foreach (var r in copy.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (!any) return false;
                float radius = Mathf.Max(0.5f, b.extents.magnitude);
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.2f, scale);
                cam.transform.position = b.center + new Vector3(0f, 0.38f, -1f).normalized * dist;   // in front of and above the vehicle
                cam.transform.LookAt(b.center);
                cam.targetTexture = rt;
                bool fog = RenderSettings.fog;
                RenderSettings.fog = false;
                try { cam.Render(); } finally { RenderSettings.fog = fog; }
                var prev = RenderTexture.active; RenderTexture.active = rt;
                dest.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                dest.Apply(false);
                RenderTexture.active = prev;
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[VehArt] match rig " + prefab.name + ": " + e.Message); return false; }
            finally { if (copy != null) UnityEngine.Object.DestroyImmediate(copy); }
        }

        public static int Renders, Skipped;
        // Rig children left after renders (each copy is destroyed in Render's finally): the camera and the light only.
        public static string Report() => "match rig: " + Renders + " copies stripped, " + Skipped + " skipped (components left), "
            + (root != null ? root.transform.childCount + " objects under the rig (camera + light = 2)" : "rig not built");

        public static void Release()
        {
            if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); rt = null; }
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null; cam = null;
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
            MetaTags = 2, ArtFill = true, FactKeys = new[] { "Seats", "Mounted weapons", "Damaged by" }, HiddenRule = "locked (View shows them)", ShownRule = "locked (shown dimmed)",
        };
        static EquipSort sort = EquipSort.Default;
        public string PoolText = "";                     // the host's slot pool, for the IN THIS SLOT NOW line
        public Func<EquipItem, string> ImpactOf;         // the host's "what A does here" line

        public BrowserWords Words => words;
        public EquipSort[] Sorts => VehicleQuery.Sorts;
        public EquipSort Sort { get => sort; set => sort = value; }

        static GameObject Prefab(EquipItem it) => VehicleCatalog.Look(it);
        static Sprite Icon(EquipItem it)
        {
            var slot = it.Tags.Count > 0 ? VehicleCatalog.Slots.FirstOrDefault(s => s.Name == it.Tags[0]) : null;
            string cat = slot != null ? slot.Category : TacticalIcons.OtherVehicle;
            return Icons.Get(TacticalArt.Large(cat)) ?? Icons.Get(cat);   // Lucide Tactical 2.0 silhouette, else the category icon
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
