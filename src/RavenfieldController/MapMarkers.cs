// Co-op player identification on the maps + Reloaded vehicle icons (Nick 11 Dec, proposal
// https://claude.ai/artifact/P6fmbM8QTmjhTJtkhP3PuA). Everything is a child of the game's minimap image, which the game
// and Reloaded move between the corner map, the deploy map, the tactical map and the big map, so the markers follow it
// everywhere. Local player: white arrow. Human teammates: team-colored arrow, white outline, name. AI squad: outlined
// team dots. Vehicles: the game decides which are shown (we record its BlitVehicle calls and skip its blip) and we
// draw our own icon per kind, in the colors of who is aboard. UX-04 (Nick 13 Dec): soldiers too: the game's actor blips
// lived in their own image that wasn't clipped by the zoomed deploy map, so they are team-colored Reloaded dots now
// (the game still decides who is visible: ActorData.visibleOnMinimap), and the game's blip images are hidden.
// Rules: MapMarkerModel.cs (tests).
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class MapMarkers
    {
        static ConfigEntry<bool> enabled, vehicleIcons;
        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Hud", "MapPlayerMarkers", true, "Maps: Reloaded markers for you (white arrow), co-op teammates (team arrow with their name) and your squad (outlined dots), on the corner map, deploy map, tactical map and big map.");
            vehicleIcons = c.Bind("Hud", "MapVehicleIcons", true, "Maps: Reloaded vehicle icons (car, tank, helicopter, plane, boat) colored by who is aboard: white = you, outlined = a co-op teammate, team color = AI or empty. Off = the game's own vehicle blips.");
        }
        public static bool Enabled => enabled == null || enabled.Value;
        public static bool VehiclesOn => Enabled && (vehicleIcons == null || vehicleIcons.Value);

        class Mark
        {
            public GameObject Go; public RectTransform Rt, Rot;
            public Image Fill, Edge; public GameObject Label; public Text LabelText;
            public bool Used;
        }

        static RectTransform layer;           // our container under the minimap image
        static readonly List<Mark> pool = new List<Mark>();
        static int used;
        static readonly Dictionary<Vehicle, float> seen = new Dictionary<Vehicle, float>();   // vehicle -> last time the game drew it
        static readonly List<Vehicle> stale = new List<Vehicle>();
        static Sprite arrowFill, arrowEdge, dotFill, dotEdge;
        static readonly Dictionary<MapVehicle, Sprite[]> vehicleSprites = new Dictionary<MapVehicle, Sprite[]>();
        static Actor[] humans = new Actor[0];
        static float humansAt;

        // Shared with the tactical map's legend and CO-OP PLAYERS rows (same arrow everywhere).
        public static Sprite ArrowSprite { get { EnsureSprites(); return arrowFill; } }
        public static Sprite ArrowEdgeSprite { get { EnsureSprites(); return arrowEdge; } }
        public static Sprite DotSprite { get { EnsureSprites(); return dotFill; } }

        // Reference sizes (px on a 1080-high canvas) at full size; small maps scale down (MapMarkerModel.Size).
        const float ArrowSize = 26f, DotSize = 12f, VehicleSize = 28f, SoldierSize = 10f;

        // The game's own soldier / player blip images (drawn into render textures over the map): hidden while
        // Reloaded draws the soldiers, shown again when the markers are switched off.
        static void HideGameBlips(MinimapUi mm, bool hide)
        {
            if (mm == null) return;
            if (mm.actorBlipsImage != null && mm.actorBlipsImage.enabled == hide) mm.actorBlipsImage.enabled = !hide;
            if (mm.playerBlipsImage != null && mm.playerBlipsImage.enabled == hide) mm.playerBlipsImage.enabled = !hide;
        }

        // MinimapUi.BlitVehicle prefix: remember that the game shows this vehicle now, and skip its own blip.
        internal static bool OnBlitVehicle(Vehicle vehicle)
        {
            if (!VehiclesOn || vehicle == null) return true;
            seen[vehicle] = Time.unscaledTime;
            return false;
        }

        public static void Tick()
        {
            var mm = MinimapUi.instance;
            if (!Enabled || mm == null || mm.minimap == null || !mm.minimap.gameObject.activeInHierarchy || LocalPlayer.actor == null)
            { if (layer != null) layer.gameObject.SetActive(false); if (mm != null && !Enabled) HideGameBlips(mm, false); return; }
            var map = mm.minimap.rectTransform;
            if (layer == null || layer.parent != map) Build(map);
            // UX-04 deployment refinement (proposal 7): on the deploy screen the objective markers draw above the
            // vehicle icons (layer first among the map's children); elsewhere the icons stay on top as before.
            if (Screens.DeployActive && map.parent == mm.loadoutParent) { if (layer.GetSiblingIndex() != 0) layer.SetAsFirstSibling(); }
            else layer.SetAsLastSibling();
            if (!layer.gameObject.activeSelf) layer.gameObject.SetActive(true);

            // On-screen map height in canvas reference px: picks the marker size for this map.
            var cv = mm.minimap.canvas != null ? mm.minimap.canvas.rootCanvas : null;
            float canvasScale = cv != null ? cv.transform.lossyScale.y : 1f;
            float mapPx = map.rect.height * map.lossyScale.y / Mathf.Max(0.0001f, canvasScale);
            float k = canvasScale / Mathf.Max(0.0001f, map.lossyScale.y);   // local scale that cancels the map's zoom
            float bearing = 0f;
            try { if (MinimapCamera.instance != null && MinimapCamera.instance.camera != null) bearing = MinimapCamera.instance.camera.transform.eulerAngles.y; } catch { }

            if (Time.unscaledTime >= humansAt) { humansAt = Time.unscaledTime + 0.5f; humans = CoopBridge.Active ? CoopBridge.HumanActors : new Actor[0]; }
            var me = LocalPlayer.actor;
            int myTeam = me.team;
            used = 0;

            // Vehicles the game showed in the last half second (its blit pass runs spread over frames).
            if (VehiclesOn)
            {
                RefreshSpawnTypes();
                stale.Clear();
                foreach (var kv in seen)
                {
                    var v = kv.Key;
                    if (v == null || v.dead || Time.unscaledTime - kv.Value > 0.6f) { stale.Add(v); continue; }
                    bool mine = false, human = false;
                    if (v.seats != null)
                        foreach (var s in v.seats)
                        {
                            var o = s != null && s.IsOccupied() ? s.occupant : null;
                            if (o == null) continue;
                            if (o == me) mine = true; else if (Array.IndexOf(humans, o) >= 0) human = true;
                        }
                    var style = MapMarkerModel.VehicleStyle(mine, human, v.ownerTeam, myTeam);
                    var sp = VehicleSprites(KindOf(v));
                    string label = null;
                    if (style == MapStyle.Teammate) label = HumanNameIn(v, me);
                    Place(map, v.transform.position, MapMarkerModel.Rotation(v.transform.eulerAngles.y, bearing), sp[0], sp[1],
                        MapMarkerModel.Size(mapPx, VehicleSize) * k, Fill(style, v.ownerTeam), Edge(style), label, k);
                }
                foreach (var v in stale) seen.Remove(v);
            }

            // Soldiers the game shows on its map (not your squad, not humans, not seated: those have their own marks).
            HideGameBlips(mm, true);
            try
            {
                var am = ActorManager.instance;
                if (am != null && am.actors != null && am.actorData != null)
                {
                    int n = Mathf.Min(am.actors.Count, am.actorData.Count);
                    float ds = MapMarkerModel.Size(mapPx, SoldierSize) * k;
                    for (int i = 0; i < n; i++)
                    {
                        var d = am.actorData[i];
                        if (!d.visibleOnMinimap || d.dead || d.isOnPlayerSquad) continue;
                        var a = am.actors[i];
                        if (a == null || a == me || a.dead || a.IsSeated() || Array.IndexOf(humans, a) >= 0) continue;
                        Place(map, d.position, 0f, dotFill, dotEdge, ds, Screens.TeamColorOf(d.team), Theme.Alpha(Theme.Background, 0.8f), null, k);
                    }
                }
            }
            catch { }

            // SO-07: outposts HQ reported (they may be wrong). Tactical 2.0 unknown contact until you have been there.
            var intel = So07Threat.Marks.Count > 0 ? Icons.Get(TacticalIcons.OtherVehicle) : null;
            if (intel != null)
                foreach (var im in So07Threat.Marks)
                    Place(map, im.Pos, 0f, intel, null, MapMarkerModel.Size(mapPx, VehicleSize) * k, Theme.Danger, Theme.Clear, im.Confirmed ? "Outpost" : "Reported", k);

            // Your squad's AI: outlined team dots (on foot; seated ones ride in their vehicle's icon).
            try
            {
                var sq = LocalPlayer.controller != null ? LocalPlayer.controller.playerSquad : null;
                if (sq != null)
                    foreach (var m in sq.members)
                    {
                        var a = m != null ? m.actor : null;
                        if (a == null || a == me || a.dead || a.IsSeated() || Array.IndexOf(humans, a) >= 0) continue;
                        Place(map, a.Position(), 0f, dotFill, dotEdge, MapMarkerModel.Size(mapPx, DotSize) * k, Screens.TeamColorOf(a.team), Theme.TextPrimary, null, k);
                    }
            }
            catch { }

            // Human teammates, then you on top.
            foreach (var a in humans)
            {
                if (a == null || a == me || !MapMarkerModel.ShowArrow(!a.dead, a.IsSeated())) continue;
                Place(map, a.Position(), MapMarkerModel.Rotation(FacingYaw(a), bearing), arrowFill, arrowEdge,
                    MapMarkerModel.Size(mapPx, ArrowSize) * k, Screens.TeamColorOf(a.team), Theme.TextPrimary, MapMarkerModel.Label(a.name), k);
            }
            if (MapMarkerModel.ShowArrow(!me.dead, me.IsSeated()))
                Place(map, me.Position(), MapMarkerModel.Rotation(FacingYaw(me), bearing), arrowFill, arrowEdge,
                    MapMarkerModel.Size(mapPx, ArrowSize) * k, Theme.TextPrimary, Theme.Alpha(Theme.Background, 0.8f), null, k);

            for (int i = used; i < pool.Count; i++) if (pool[i].Go.activeSelf) pool[i].Go.SetActive(false);
        }

        static string HumanNameIn(Vehicle v, Actor me)
        {
            foreach (var s in v.seats)
            {
                var o = s != null && s.IsOccupied() ? s.occupant : null;
                if (o != null && o != me && Array.IndexOf(humans, o) >= 0) return MapMarkerModel.Label(o.name);
            }
            return null;
        }

        static float FacingYaw(Actor a)
        {
            try { var f = a.controller != null ? a.controller.FacingDirection() : a.transform.forward; return MapMarkerModel.Yaw(f.x, f.z); }
            catch { return a.transform.eulerAngles.y; }
        }

        // Vehicle -> its spawner's type (VehicleSpawner.lastSpawnedVehicle), refreshed every 2 s.
        static readonly Dictionary<Vehicle, string> spawnTypeOf = new Dictionary<Vehicle, string>();
        static VehicleSpawner[] spawners;
        static float spawnersAt;
        static void RefreshSpawnTypes()
        {
            if (Time.unscaledTime < spawnersAt) return;
            spawnersAt = Time.unscaledTime + 2f;
            if (spawners == null || Array.Exists(spawners, x => x == null)) spawners = UnityEngine.Object.FindObjectsOfType<VehicleSpawner>();
            spawnTypeOf.Clear();
            foreach (var vs in spawners)
                if (vs != null && vs.lastSpawnedVehicle != null) spawnTypeOf[vs.lastSpawnedVehicle] = vs.typeToSpawn.ToString();
        }

        // The type of the slot a vehicle was spawned from, null when unknown (tag icons, Markers).
        internal static string SpawnTypeOf(Vehicle v) { RefreshSpawnTypes(); string st; return spawnTypeOf.TryGetValue(v, out st) ? st : null; }

        static MapVehicle KindOf(Vehicle v)
        {
            string st; var own = OwnVehicles.SpecOf(v); if (own != null) return MapMarkerModel.KindOfSpawn(VehicleLooks.Kind(own)) ?? MapVehicle.Car;      // also one that no spawner of the map made
            if (spawnTypeOf.TryGetValue(v, out st)) { var k = MapMarkerModel.KindOfSpawn(st); if (k.HasValue) return k.Value; }
            var names = new List<string>();
            for (var t = v.GetType(); t != null && t != typeof(Vehicle); t = t.BaseType) names.Add(t.Name);
            return MapMarkerModel.Kind(names.ToArray());
        }

        static Color Fill(MapStyle s, int team)
        {
            if (s == MapStyle.Local) return Theme.TextPrimary;
            if (s == MapStyle.Neutral) return Theme.TextSecondary;
            return Screens.TeamColorOf(team);
        }
        // Humans: white edge (you: dark edge around the white fill). AI and empty: a subtle dark edge.
        static Color Edge(MapStyle s)
        {
            if (s == MapStyle.Teammate) return Theme.TextPrimary;
            return Theme.Alpha(Theme.Background, 0.8f);
        }

        static void Place(RectTransform map, Vector3 world, float rot, Sprite fill, Sprite edge, float size, Color fillC, Color edgeC, string label, float k)
        {
            Mark m;
            if (used < pool.Count) m = pool[used]; else { m = NewMark(); pool.Add(m); }
            used++;
            Vector2 n;
            try { n = MinimapCamera.WorldToNormalizedPosition(world); } catch { m.Go.SetActive(false); return; }
            if (n.x < 0f || n.x > 1f || n.y < 0f || n.y > 1f) { m.Go.SetActive(false); return; }
            if (!m.Go.activeSelf) m.Go.SetActive(true);
            m.Rt.anchorMin = m.Rt.anchorMax = n;
            m.Rt.anchoredPosition = Vector2.zero;
            m.Rot.sizeDelta = new Vector2(size, size);   // square: icons never stretch
            m.Rot.localEulerAngles = new Vector3(0, 0, rot);
            m.Fill.sprite = fill; m.Edge.sprite = edge;
            m.Fill.color = fillC; m.Edge.color = edgeC;
            bool hasLabel = !string.IsNullOrEmpty(label);
            if (m.Label.activeSelf != hasLabel) m.Label.SetActive(hasLabel);
            if (hasLabel)
            {
                if (m.LabelText.text != label) m.LabelText.text = label;
                var lrt = (RectTransform)m.Label.transform;
                lrt.localScale = new Vector3(k, k, 1f);
                lrt.anchoredPosition = new Vector2(size / 2f + 4f * k, 0f);
            }
        }

        static Mark NewMark()
        {
            var m = new Mark();
            m.Go = Kit.Child("Mark", layer);
            m.Rt = (RectTransform)m.Go.transform; m.Rt.sizeDelta = Vector2.zero;
            var rot = Kit.Child("Icon", m.Go.transform); m.Rot = (RectTransform)rot.transform;
            m.Rot.anchorMin = m.Rot.anchorMax = new Vector2(0.5f, 0.5f);
            m.Edge = rot.AddComponent<Image>(); m.Edge.raycastTarget = false;
            var f = Kit.Child("Fill", rot.transform);
            Kit.Fill(f, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            m.Fill = f.AddComponent<Image>(); m.Fill.raycastTarget = false;
            // Name pill to the right of the marker (our chip style), never rotated.
            m.Label = Kit.Child("Label", m.Go.transform);
            var lrt = (RectTransform)m.Label.transform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f); lrt.pivot = new Vector2(0f, 0.5f);
            Kit.Img(m.Label, Theme.Alpha(Theme.Surface, 0.85f), true);
            var hl = m.Label.AddComponent<HorizontalLayoutGroup>(); hl.padding = new RectOffset((int)Tokens.Space.S, (int)Tokens.Space.S, 2, 2);
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            hl.childAlignment = TextAnchor.MiddleLeft;
            m.Label.AddComponent<LayoutElement>().preferredHeight = 26f;   // else the pill's rounded sprite sets a taller height and the word sits at its top
            var fit = m.Label.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            m.LabelText = Kit.Txt(Kit.Child("Text", m.Label.transform), "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
            m.Label.SetActive(false);
            return m;
        }

        static void Build(RectTransform map)
        {
            if (layer != null) UnityEngine.Object.Destroy(layer.gameObject);
            pool.Clear();
            var go = Kit.Child("RF Map Markers", map);
            layer = (RectTransform)go.transform;
            Kit.Fill(go, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            EnsureSprites();
        }

        static void EnsureSprites()
        {
            if (arrowFill == null)
            {
                // Arrow pointing up (the facing direction): a notched chevron.
                var arrow = new[] { new[] { V(0.5f, 0.94f), V(0.84f, 0.10f), V(0.5f, 0.30f), V(0.16f, 0.10f) } };
                arrowFill = IconRaster.Sprite(arrow, 0f); arrowEdge = IconRaster.Sprite(arrow, 5f);
                var dot = new[] { IconRaster.Circle(0.5f, 0.5f, 0.30f) };
                dotFill = IconRaster.Sprite(dot, 0f); dotEdge = IconRaster.Sprite(dot, 7f);
            }
        }

        static Vector2 V(float x, float y) => new Vector2(x, y);

        // Reloaded vehicle icons (Nick 11 Dec: redrawn, one family): simple top-down silhouettes, nose up.
        static Sprite[] VehicleSprites(MapVehicle kind)
        {
            Sprite[] s;
            if (vehicleSprites.TryGetValue(kind, out s)) return s;
            Vector2[][] shape;
            switch (kind)
            {
                case MapVehicle.Tank:
                    shape = new[] { Box(0.27f, 0.12f, 0.73f, 0.80f), Box(0.36f, 0.34f, 0.64f, 0.62f), Box(0.465f, 0.55f, 0.535f, 0.97f) };
                    break;
                case MapVehicle.Helicopter:
                    shape = new[] { IconRaster.Circle(0.5f, 0.60f, 0.17f), Box(0.465f, 0.08f, 0.535f, 0.50f), Box(0.36f, 0.06f, 0.64f, 0.13f),
                                    Bar(0.12f, 0.88f, 0.88f, 0.32f, 0.045f), Bar(0.12f, 0.32f, 0.88f, 0.88f, 0.045f) };
                    break;
                case MapVehicle.Plane:
                    shape = new[] { Box(0.455f, 0.06f, 0.545f, 0.94f), new[] { V(0.06f, 0.44f), V(0.94f, 0.44f), V(0.5f, 0.70f) },
                                    new[] { V(0.30f, 0.06f), V(0.70f, 0.06f), V(0.5f, 0.22f) } };
                    break;
                case MapVehicle.Boat:
                    shape = new[] { new[] { V(0.5f, 0.95f), V(0.70f, 0.62f), V(0.70f, 0.08f), V(0.30f, 0.08f), V(0.30f, 0.62f) } };
                    break;
                case MapVehicle.Apc:
                    // Chamfered hull with wheel stubs along both sides, no long gun (a tank has the barrel).
                    shape = new[] { new[] { V(0.30f, 0.10f), V(0.70f, 0.10f), V(0.70f, 0.74f), V(0.60f, 0.90f), V(0.40f, 0.90f), V(0.30f, 0.74f) },
                                    Box(0.24f, 0.16f, 0.76f, 0.26f), Box(0.24f, 0.38f, 0.76f, 0.48f), Box(0.24f, 0.60f, 0.76f, 0.70f) };
                    break;
                case MapVehicle.TransportHeli:
                    // Long body with a rotor at each end.
                    shape = new[] { Box(0.43f, 0.08f, 0.57f, 0.92f),
                                    Bar(0.18f, 0.90f, 0.82f, 0.62f, 0.04f), Bar(0.18f, 0.62f, 0.82f, 0.90f, 0.04f),
                                    Bar(0.18f, 0.38f, 0.82f, 0.10f, 0.04f), Bar(0.18f, 0.10f, 0.82f, 0.38f, 0.04f) };
                    break;
                case MapVehicle.Bomber:
                    // Wide straight wings and a broad tail.
                    shape = new[] { Box(0.44f, 0.06f, 0.56f, 0.92f), Box(0.04f, 0.50f, 0.96f, 0.64f), Box(0.26f, 0.06f, 0.74f, 0.16f) };
                    break;
                case MapVehicle.AttackBoat:
                    shape = new[] { new[] { V(0.5f, 0.96f), V(0.76f, 0.64f), V(0.76f, 0.06f), V(0.24f, 0.06f), V(0.24f, 0.64f) }, Box(0.47f, 0.60f, 0.53f, 0.90f) };
                    break;
                case MapVehicle.Car:
                    shape = new[] { Box(0.32f, 0.10f, 0.68f, 0.84f), new[] { V(0.32f, 0.84f), V(0.68f, 0.84f), V(0.5f, 0.95f) } };
                    break;
                default:
                    shape = new[] { IconRaster.Circle(0.5f, 0.45f, 0.24f), Box(0.465f, 0.5f, 0.535f, 0.95f) };
                    break;
            }
            s = new[] { IconRaster.Sprite(shape, 0f), IconRaster.Sprite(shape, 5f) };
            vehicleSprites[kind] = s;
            return s;
        }

        static Vector2[] Box(float x0, float y0, float x1, float y1) => new[] { V(x0, y0), V(x1, y0), V(x1, y1), V(x0, y1) };
        // A bar of half-width w from a to b (rotor blades).
        static Vector2[] Bar(float ax, float ay, float bx, float by, float w)
        {
            var d = new Vector2(bx - ax, by - ay).normalized; var n = new Vector2(-d.y, d.x) * w;
            return new[] { V(ax, ay) + n, V(bx, by) + n, V(bx, by) - n, V(ax, ay) - n };
        }
    }

    // Polygons (0..1, y up) -> a white alpha-mask sprite: filled (grow 0) or grown by `grow` texels (the outline
    // drawn behind the fill). 64 px, 4x4 supersampled.
    internal static class IconRaster
    {
        const int N = 64;
        public static Vector2[] Circle(float cx, float cy, float r)
        {
            var p = new Vector2[24];
            for (int i = 0; i < p.Length; i++) { float a = i * Mathf.PI * 2f / p.Length; p[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r); }
            return p;
        }

        public static Sprite Sprite(Vector2[][] polys, float grow)
        {
            // Icons keep a margin so the grown outline fits: shapes are drawn into the middle 80%.
            const float pad = 0.1f;
            var cover = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float px = ((x + (sx + 0.5f) / 4f) / N - pad) / (1f - 2f * pad);
                            float py = ((y + (sy + 0.5f) / 4f) / N - pad) / (1f - 2f * pad);
                            foreach (var poly in polys) if (Inside(poly, px, py)) { hit++; break; }
                        }
                    cover[y * N + x] = hit / 16f;
                }
            if (grow > 0f)
            {
                var g = new float[N * N]; int r = Mathf.CeilToInt(grow);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float best = 0f;
                        for (int dy = -r; dy <= r && best < 1f; dy++)
                            for (int dx = -r; dx <= r; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue;
                                float d = Mathf.Sqrt(dx * dx + dy * dy);
                                float w = Mathf.Clamp01(grow + 0.5f - d);
                                best = Mathf.Max(best, cover[yy * N + xx] * w);
                            }
                        g[y * N + x] = best;
                    }
                cover = g;
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < cover.Length; i++) { var px = Color.white; px.a = cover[i]; tex.SetPixel(i % N, i / N, px); }   // white mask, tinted by the Image
            tex.Apply();
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }

        static bool Inside(Vector2[] p, float x, float y)
        {
            bool c = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if (((p[i].y > y) != (p[j].y > y)) && (x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x)) c = !c;
            return c;
        }
    }

    [HarmonyPatch(typeof(MinimapUi), "BlitVehicle")]
    internal static class MapVehiclePatch
    {
        static bool Prefix(Vehicle vehicle) { try { return MapMarkers.OnBlitVehicle(vehicle); } catch { return true; } }
    }
}
