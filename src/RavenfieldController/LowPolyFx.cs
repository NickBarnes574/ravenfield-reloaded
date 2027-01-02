// Low-poly explosions, smoke and fire in the game (Nick, 29 Dec 2026). Shapes, colors and movement: FxModel.cs.
//
//   - Drawing: five of Unity's particle systems, one for each kind of shape, used as plain drawing lists: we move
//     every puff ourselves and hand the list over each frame. One material (the game's Standard shader, solid, takes
//     light and casts shadows) with one small painted picture; a puff's "lifetime" only says which tile it shows.
//   - Explosions: every explosion goes through ActorManager.Explode, so that is where ours start (Workshop weapons and
//     Reloaded's own strikes, mines and drones included). The effect the round brought along is hidden, never removed:
//     its sound and light stay, and so does everything that hides soldiers from the AI.
//   - Fire and smoke of vehicles, smoke grenades and rocket trails: ours run exactly as long as the game's hidden
//     particles do. Signal smoke (SignalSmoke.cs) asks for its column here.
//   - Only pictures: no colliders, damage or sight. Off = the game's own effects from the next explosion on.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace RavenfieldController
{
    internal static class LowPolyFx
    {
        const int MaxPuffs = 1500;
        const float FarBlast = 170f;        // m from the camera: a simpler explosion
        const float Clock = 1000f;          // the pretend lifetime that picks a tile
        const float Shine = 1.35f;          // how strongly fire shines (brighter than white, so the game's bloom catches it)

        static ConfigEntry<bool> on;
        static bool failed;
        public static bool On { get { return on != null && on.Value && !failed; } }
        public static bool Works { get { return !failed; } }      // the drawing itself, whatever the setting says (Blood.cs)
        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Interface", "LowPolyEffects", true, "Explosions, fire and smoke as solid low-poly shapes, like Reloaded's pictures and intro. Off = the game's own soft effects.");
        }

        static readonly FxSim sim = new FxSim(MaxPuffs, 77);
        public static FxSim Sim { get { return sim; } }

        // ---------------------------------------------------------------- drawing
        static GameObject root; static ParticleSystem puffs, shards, streaks, rings, spikes; static Material material;
        static readonly ParticleSystem.Particle[] a = new ParticleSystem.Particle[MaxPuffs], b = new ParticleSystem.Particle[MaxPuffs], c1 = new ParticleSystem.Particle[MaxPuffs], d1 = new ParticleSystem.Particle[MaxPuffs], e1 = new ParticleSystem.Particle[MaxPuffs];
        static bool drewA, drewB, drewC, drewD, drewE;

        static bool Ready()
        {
            if (root != null) return true;
            root = new GameObject("RL Low-poly effects"); root.transform.position = Vector3.zero;
            Lights.Clear();
            for (int i = 0; i < 4; i++)
            {
                var g = new GameObject("Light"); g.transform.SetParent(root.transform, false);
                var l = g.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.enabled = false;
                l.color = Fire; Lights.Add(new Lamp { L = l });
            }
            fires.Clear();
            for (int i = 0; i < 4; i++)
            {
                var g = new GameObject("Firelight"); g.transform.SetParent(root.transform, false);
                var l = g.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.enabled = false; l.color = Blaze; fires.Add(new FireLamp { L = l });
            }
            if (material == null) material = Paint();
            puffs = List("Puffs", Enumerable.Range(1, 4).Select(i => Shape(FxMesh.Lump(i), "RL puff " + i)).ToArray());
            shards = List("Splinters", Enumerable.Range(4, 2).Select(i => Shape(FxMesh.Shard(i), "RL splinter " + i)).ToArray());
            streaks = List("Sparks", new[] { Shape(FxMesh.Streak(), "RL spark") }); rings = List("Pressure waves", new[] { Shape(FxMesh.Ring(), "RL ring") }); spikes = List("Jets", new[] { Shape(FxMesh.Spike(), "RL jet") });
            foreach (var ps in new[] { streaks, rings }) ps.GetComponent<ParticleSystemRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Plugin.Log.LogInfo("[FX] low-poly effects ready (" + material.shader.name + ", " + QualitySettings.activeColorSpace + ")");
            return true;
        }
        static readonly Color Fire = Rgb(1f, .56f, .22f), Blaze = Rgb(1f, .50f, .17f);
        static Color Rgb(float r, float g, float b) { Color c = Color.white; c.r = r; c.g = g; c.b = b; return c; }     // in-world colors, not UI

        internal static Mesh Shape(FxMesh m, string name)
        {
            int n = m.V.Length; var v = new Vector3[n]; var no = new Vector3[n]; var uv = new Vector2[n]; var ix = new int[n];
            for (int i = 0; i < n; i++) { v[i] = new Vector3(m.V[i].X, m.V[i].Y, m.V[i].Z); ix[i] = i; }
            for (int f = 0; f < n; f += 3)
            {
                var nn = Vector3.Cross(v[f + 1] - v[f], v[f + 2] - v[f]).normalized;
                // the middle of one small square of the tile: no blending with its neighbors
                var t = new Vector2((Mathf.Min(FxPaint.Cell - 1, (int)(m.U[f / 3] * FxPaint.Cell)) + .5f) / FxPaint.Cell, (Mathf.Min(FxPaint.Cell - 1, (int)(m.Down[f / 3] * FxPaint.Cell)) + .5f) / FxPaint.Cell);
                for (int k = 0; k < 3; k++) { no[f + k] = nn; uv[f + k] = t; }
            }
            var mesh = new Mesh { name = name, vertices = v, normals = no, uv = uv };
            mesh.SetTriangles(ix, 0); mesh.RecalculateBounds();
            return mesh;
        }

        static Material Paint()
        {
            // The game's own Standard material, from a primitive: Shader.Find misses it when the game never names it.
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = new Material(tmp.GetComponent<Renderer>().sharedMaterial) { name = "RL Low-poly effects", color = Color.white, hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DestroyImmediate(tmp);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var lit = Picture(); var glow = Picture();
            var pl = new Color[FxPaint.Width * FxPaint.Height]; var pg = new Color[pl.Length]; var o = new float[4];
            for (int r = 0; r < FxPaint.Ramps; r++)
                for (int s = 0; s < FxPaint.Steps; s++)
                    for (int y = 0; y < FxPaint.Cell; y++)
                        for (int x = 0; x < FxPaint.Cell; x++)
                        {
                            FxPaint.At((Ramp)r, (s + .5f) / FxPaint.Steps, (x + .5f) / FxPaint.Cell, (y + .5f) / FxPaint.Cell, o);
                            int at = ((FxPaint.Ramps - 1 - r) * FxPaint.Cell + y) * FxPaint.Width + s * FxPaint.Cell + x;     // tile rows count from the top
                            Color c = Rgb(o[0], o[1], o[2]); if (linear) c = c.linear;
                            Color l = c * (1f - o[3]), g = c * o[3];
                            if (linear) { l = l.gamma; g = g.gamma; }
                            l.a = g.a = 1f; pl[at] = l; pg[at] = g;
                        }
            lit.SetPixels(pl); lit.Apply(); glow.SetPixels(pg); glow.Apply();
            m.mainTexture = lit;
            m.SetFloat("_Glossiness", 0f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_GlossyReflections", 0f); m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            m.SetTexture("_EmissionMap", glow); m.SetColor("_EmissionColor", Color.white * Shine); m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }
        // The same paint for the guns (GunFx.cs).
        internal static Material Painted() { if (material == null) material = Paint(); return material; }
        static Texture2D Picture() { return new Texture2D(FxPaint.Width, FxPaint.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; }

        static ParticleSystem List(string name, Mesh[] shapes)
        {
            var g = new GameObject(name); g.SetActive(false); g.transform.SetParent(root.transform, false);
            var ps = g.AddComponent<ParticleSystem>();
            var main = ps.main; main.playOnAwake = false; main.loop = true; main.maxParticles = MaxPuffs; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSpeed = 0f; main.startLifetime = Clock; main.startRotation3D = true;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var sheet = ps.textureSheetAnimation; sheet.enabled = true; sheet.mode = ParticleSystemAnimationMode.Grid; sheet.numTilesX = FxPaint.Steps; sheet.numTilesY = FxPaint.Ramps;
            sheet.animation = ParticleSystemAnimationType.WholeSheet; sheet.cycleCount = 1; sheet.startFrame = 0f;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh; r.SetMeshes(shapes); r.alignment = ParticleSystemRenderSpace.World; r.sharedMaterial = material;
            r.sortMode = ParticleSystemSortMode.None; r.enableGPUInstancing = false; r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true;
            r.maxParticleSize = 1000f; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            g.SetActive(true); ps.Play();
            return ps;
        }

        // LateUpdate: everything has moved, the camera too.
        public static void Tick()
        {
            if (failed || on == null) return;
            var gm = GameManager.instance;
            if (gm == null || !gm.ingame) { if (sim.Count > 0 || tracks.Count > 0 || root != null) Clear(); return; }
            if (!on.Value && sim.Count == 0 && tracks.Count == 0 && !drewA && !drewB && !drewC && !drewD && !drewE) return;
            try
            {
                Ready();
                float dt = Mathf.Min(Time.deltaTime, .1f);
                if (dt > 0f)
                {
                    if (on.Value) { Vehicles(); Blasts(); } else watched.Clear();      // switched on again: every vehicle is looked at afresh
                    Tracks(dt); Firelight(dt);
                    sim.Step(dt);
                    foreach (var l in Lights) l.Step(dt);
                }
                Draw();
            }
            catch (Exception e)
            {
                failed = true; Clear();
                Plugin.Log.LogWarning("[FX] stopped, the game's own effects from now on: " + e);
            }
        }

        static void Draw()
        {
            int n = 0, m = 0, k = 0, w = 0, j = 0;
            for (int i = 0; i < sim.Count; i++)
            {
                float s = FxSim.SizeAt(ref sim.P[i]); if (s < .004f) continue;
                var p = sim.P[i];
                var q = new ParticleSystem.Particle
                {
                    position = new Vector3(p.X, p.Y, p.Z), startSize = s, startColor = White, randomSeed = p.Seed * 2654435761u, startLifetime = Clock,
                    remainingLifetime = Clock * (1f - (FxPaint.Tile(p.Ramp, p.Step) + .5f) / (FxPaint.Steps * FxPaint.Ramps)),
                    rotation3D = new Vector3(p.Tilt, p.Turn, 0f),
                };
                if (p.Shape == FxShape.Puff) a[n++] = q; else if (p.Shape == FxShape.Shard) b[m++] = q; else if (p.Shape == FxShape.Streak) c1[k++] = q; else if (p.Shape == FxShape.Ring) d1[w++] = q; else e1[j++] = q;
            }
            if (n > 0 || drewA) puffs.SetParticles(a, n);
            if (m > 0 || drewB) shards.SetParticles(b, m);
            if (k > 0 || drewC) streaks.SetParticles(c1, k);
            if (w > 0 || drewD) rings.SetParticles(d1, w);
            if (j > 0 || drewE) spikes.SetParticles(e1, j);
            drewA = n > 0; drewB = m > 0; drewC = k > 0; drewD = w > 0; drewE = j > 0;
        }
        static readonly Color32 White = new Color32(255, 255, 255, 255);

        // Between matches.
        static void Clear()
        {
            told = false; sim.Count = 0; tracks.Clear(); waiting.Clear(); recent.Clear(); watched.Clear(); drewA = drewB = drewC = drewD = drewE = false; nextLook = 0f;
            foreach (var h in hidden) if (h != null) h.enabled = true;
            hidden.Clear(); Lights.Clear(); fires.Clear();
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null; puffs = shards = streaks = rings = spikes = null;
        }

        sealed class Lamp
        {
            public Light L; public float Left, Long, Bright;
            public void Step(float dt)
            {
                if (L == null || !L.enabled) return;
                Left -= dt; if (Left <= 0f) { L.enabled = false; return; }
                float k = Left / Long; L.intensity = Bright * k * k;
            }
        }
        static readonly List<Lamp> Lights = new List<Lamp>();

        // Burning vehicles light up what is around them: the four nearest fires, each fading in and out. No shadows: the light stands inside its
        // own flames and smoke, which would block it, and six more shadow pictures per fire cost too much.
        sealed class FireLamp { public Light L; public Track For; public float On; public bool Drop; }
        static readonly List<FireLamp> fires = new List<FireLamp>(); const float FireSeen = 350f;
        static void Burns(Track t, Vector3 at, float size) { t.GlowAt = at; t.Glow = size; t.GlowFrame = Time.frameCount; }
        static void Firelight(float dt)
        {
            int now = Time.frameCount; float zoom; var eye = Eye(out zoom); bool night = GameManager.GameParameters().nightMode;
            Track want = null; float near = FireSeen;
            foreach (var t in tracks)
            {
                if (t.GlowFrame != now) continue; bool has = false; foreach (var f in fires) has |= f.For == t; if (has) continue;
                float d = Vector3.Distance(eye, t.GlowAt); if (d < near) { near = d; want = t; }
            }
            if (want != null)
            {
                FireLamp free = null, far = null; float most = near * 1.3f + 5f;
                foreach (var f in fires) { if (f.For == null) { free = f; break; } float d = Vector3.Distance(eye, f.For.GlowAt); if (d > most) { most = d; far = f; } }
                if (free != null) { free.For = want; free.On = 0f; free.Drop = false; } else if (far != null) far.Drop = true;      // a much nearer fire gets its lamp once it has faded
            }
            foreach (var f in fires)
            {
                if (f.For == null || f.L == null) continue; bool lit = f.For.GlowFrame == now && !f.Drop && Vector3.Distance(eye, f.For.GlowAt) < FireSeen * 1.1f;
                f.On = Mathf.MoveTowards(f.On, lit ? 1f : 0f, dt * 2f); if (f.On <= 0f && !lit) { f.For = null; f.L.enabled = false; continue; }
                float s = f.For.Glow, seed = f.L.GetInstanceID() % 97;
                f.L.transform.position = f.For.GlowAt + Vector3.up * (s * .7f + .8f) + new Vector3(Mathf.Sin(Time.time * 7.3f + seed), 0f, Mathf.Cos(Time.time * 5.9f + seed)) * s * .08f;
                f.L.range = FxRecipes.FireReach(s); f.L.intensity = FxRecipes.FirePower(s, night) * FxRecipes.Flicker(Time.time, seed) * f.On; f.L.enabled = true;
            }
        }

        // ---------------------------------------------------------------- the game's own effects: hidden, still running
        static readonly HashSet<Renderer> hidden = new HashSet<Renderer>();
        static void Hide(Component ps)
        {
            if (ps == null) return;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null && r.enabled) { r.enabled = false; hidden.Add(r); }
        }
        internal static void HideAll(GameObject g) { if (g != null) foreach (var p in g.GetComponentsInChildren<ParticleSystem>(true)) Hide(p); }
        // Rounds and vehicles are reused by the game: with the switch off they must show their own effect again.
        internal static void ShowAll(GameObject g)
        {
            if (g == null || hidden.Count == 0) return;
            foreach (var p in g.GetComponentsInChildren<ParticleSystem>(true)) { var r = p.GetComponent<ParticleSystemRenderer>(); if (r != null && hidden.Remove(r)) r.enabled = true; }
        }

        // ---------------------------------------------------------------- explosions
        struct Boom { public Vector3 At, N; public float Size, T; public BlastKind Kind; }
        static readonly List<Boom> waiting = new List<Boom>(), recent = new List<Boom>();
        static Vector3 hitNormal = Vector3.up; static int hitFrame = -1; static bool skip; static BlastKind hitKind = BlastKind.Shell;
        // What kind of round it is (charges: C4, Reloaded's mines are made of it). Mods have their own classes: go by the nearest of the game's.
        static string TypeOf(ExplodingProjectile p) { return p is RemoteDetonatedProjectile ? "RemoteDetonatedProjectile" : p is TargetSeekingMissile ? "TargetSeekingMissile" : p is WireGuidedMissile ? "WireGuidedMissile" : p is Rocket ? "Rocket" : ""; }
        static string NameOf(Weapon w) { return w != null ? w.name : ""; }
        static BlastKind KindOf(ExplodingProjectile p) { return FxRecipes.WeaponKind(TypeOf(p), NameOf(p.sourceWeapon), p.explosionConfiguration != null ? p.explosionConfiguration.damageRange : 0f); }
        static readonly HashSet<string> shown = new HashSet<string>(); static float bigAt = -9f; static Vector3 bigWhere;

        const int Ground = 1;       // layer 0: ground, buildings
        internal static void AddBlast(Vector3 at, float size) { bool round = Time.frameCount == hitFrame; AddBlast(at, round ? hitNormal : Vector3.up, size, round ? hitKind : BlastKind.Shell); }
        internal static void AddBlast(Vector3 at, Vector3 n, float size, BlastKind kind)
        {
            if (!On || skip || size <= 0f || float.IsNaN(at.x + at.y + at.z)) return;
            if (waiting.Count < 24) waiting.Add(new Boom { At = at, N = n, Size = size, T = Time.time, Kind = kind });
        }

        // Where the player looks from. Not Camera.main: that can be another camera of the scene, far away, and then every
        // explosion is drawn as a distant one. Watcher: the FX lab's own camera.
        internal static Camera Watcher; static bool told;
        internal static Vector3 Eye(out float zoom)
        {
            var c = LocalPlayer.controller; var cam = Watcher != null ? Watcher : c != null ? c.GetActiveCamera() : null; if (cam == null) cam = Camera.main;
            zoom = cam != null ? Mathf.Clamp01(cam.fieldOfView / 60f) : 1f;
            return cam != null ? cam.transform.position : GameManager.GetPlayerCameraPosition();
        }

        static void Blasts()
        {
            float now = Time.time;
            recent.RemoveAll(b => now - b.T > .35f);
            if (waiting.Count == 0) return;
            waiting.Sort((x, y) => y.Size.CompareTo(x.Size));       // the largest first: smaller ones in the same place belong to it
            float zoom; var eye = Eye(out zoom);
            foreach (var w in waiting)
            {
                if (recent.Any(o => (o.At - w.At).sqrMagnitude < o.Size * o.Size * .3f && w.Size <= o.Size * 1.15f)) continue;
                recent.Add(w);
                float dist = Vector3.Distance(eye, w.At) * zoom;      // through a scope it is closer
                if (!told) { told = true; Plugin.Log.LogInfo("[FX] first explosion: " + w.Kind + ", " + w.Size.ToString("0.0") + " m, " + dist.ToString("0") + " m from the eye" + (dist > FarBlast ? " (simplified)" : "")); }
                bool wet = WaterLevel.IsInWater(w.At + Vector3.down * .3f);
                var hit = new RaycastHit(); bool ground = !wet && Physics.Raycast(w.At + Vector3.up * .3f, Vector3.down, out hit, .8f + w.Size * .35f, Ground);
                FxRecipes.Blast(sim, w.Kind, w.At.x, w.At.y, w.At.z, w.N.x, w.N.y, w.N.z, w.Size, ground, wet, dist > FarBlast || sim.Count > MaxPuffs * .7f, ground ? hit.point.y : float.NaN);
                if (dist < 400f)
                {
                    var l = Lights.OrderBy(k => k.L.enabled ? k.Left : 0f).First();
                    l.L.transform.position = w.At + Vector3.up * w.Size * .5f + w.N * .3f; l.L.range = w.Size * 6f; l.Bright = l.L.intensity = 4.5f; l.Long = l.Left = .75f * Mathf.Sqrt(w.Size / 3f); l.L.enabled = true;
                }
            }
            waiting.Clear();
        }

        // Smoke grenades and other harmless rounds: a cloud of ours only if the game's one is a real, lasting cloud.
        static void Cloud(GameObject g, ParticleSystem main, GameObject also)
        {
            if (main == null) return;
            var all = main.GetComponentsInChildren<ParticleSystem>(true).ToList();
            if (also != null) all.AddRange(also.GetComponentsInChildren<ParticleSystem>(true));
            // The game's smoke grenade: puffs 14 m wide for 44 s. What lasts longest and is wide enough to hide in is the cloud.
            ParticleSystem best = null; float lasts = 0f;
            foreach (var p in all)
            {
                if (!p.emission.enabled || Max(p.emission.rateOverTime) <= 0f || Max(p.main.startSize) < 2.5f || Strange(p)) continue;
                float l = p.main.loop ? 60f : p.main.duration; if (l > lasts) { lasts = l; best = p; }
            }
            Describe(g, all);
            if (best == null || lasts < 5f) return;                 // a flashbang or a script's own effect stays as it is
            float size = Max(best.main.startSize) * Mathf.Max(1f, best.transform.lossyScale.x);
            float reach = Mathf.Clamp(size * .5f, 4.5f, 9f);        // the game's own: 7 m (seen in its pictures; the box that blocks the AI's sight is smaller)
            var ramp = Tint(best.main.startColor);
            Plugin.Log.LogInfo("[FX] smoke cloud " + g.name + ": " + reach.ToString("0.0") + " m to each side");
            foreach (var p in all) Hide(p);
            tracks.Add(new Track { Kind = K.Cloud, Ps = best, At = g.transform, Size = reach, Ramp = ramp, Until = Time.time + 60f });
        }
        // Magic, ghosts and plasma are not fire and smoke: they keep their own look.
        static bool Strange(ParticleSystem p)
        {
            var r = p.GetComponent<ParticleSystemRenderer>(); var m = r != null ? r.sharedMaterial : null; if (m == null) return false;
            string n = m.name.ToLowerInvariant(); return n.Contains("magic") || n.Contains("plasma") || n.Contains("sparkle") || n.Contains("ghost") || n.Contains("lightning");
        }
        internal static bool Strange(ParticleSystem p, bool children) { return p != null && p.GetComponentsInChildren<ParticleSystem>(true).Any(Strange); }
        static float Max(ParticleSystem.MinMaxCurve c) { return c.mode == ParticleSystemCurveMode.Constant ? c.constant : c.mode == ParticleSystemCurveMode.TwoConstants ? c.constantMax : c.curveMultiplier; }
        static Ramp Tint(ParticleSystem.MinMaxGradient g)
        {
            Color c = g.mode == ParticleSystemGradientMode.TwoColors ? g.colorMax : g.mode == ParticleSystemGradientMode.Color ? g.color : Color.white;
            float h, s, v; Color.RGBToHSV(c, out h, out s, out v);
            if (s < .3f) return Ramp.White;
            h *= 360f;
            return h < 14f || h > 335f ? Ramp.Red : h < 40f ? Ramp.Orange : h < 68f ? Ramp.Yellow : h < 170f ? Ramp.Green : h < 255f ? Ramp.Blue : Ramp.Purple;
        }

        // For the log: what the game (or a Workshop mod) shows for each kind of round, once.
        static readonly HashSet<string> described = new HashSet<string>();
        static void Describe(GameObject g, IEnumerable<ParticleSystem> all)
        {
            if (described.Count > 60 || !described.Add(g.name)) return;
            Plugin.Log.LogInfo("[FX] " + g.name + ": " + string.Join("; ", all.Select(p => p.gameObject.name + " life " + Max(p.main.startLifetime).ToString("0.0") + " size " + Max(p.main.startSize).ToString("0.0") + " speed " + Max(p.main.startSpeed).ToString("0.0") + (p.main.loop ? " loop" : "")).ToArray()));
        }

        // ---------------------------------------------------------------- things that go on
        enum K { Burn, Wreck, Damage, Cloud, Signal, Trail }
        sealed class Track { public K Kind; public ParticleSystem Ps; public Transform At; public Component Owner; public float Size, C1, C2, Since, Until; public Ramp Ramp; public Vector3 Last, Hood, Spot; public int Front; public bool Off; public Vector3 GlowAt; public float Glow; public int GlowFrame = -1; }
        static readonly List<Track> tracks = new List<Track>();

        static void Tracks(float dt)
        {
            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                var t = tracks[i];
                bool run = !t.Off && t.At != null && t.At.gameObject.activeInHierarchy && Time.time < t.Until;
                if (run && t.Kind == K.Burn && t.Ps == null) { var v = t.Owner as Vehicle; run = v != null && v.burning && !v.dead; }      // put out
                if (run && t.Kind == K.Trail) { var p = t.Owner as Projectile; run = p != null && p.enabled; }
                if (!run) { tracks.RemoveAt(i); continue; }
                if (!on.Value && t.Kind != K.Signal) { ShowAll(t.At.gameObject); tracks.RemoveAt(i); continue; }
                if (t.Ps != null && !t.Ps.isEmitting && t.Kind != K.Trail) { t.Since = 0f; continue; }      // the game stopped it (repaired, in water, burnt out)
                var a = t.At.position; t.Since += dt;
                if (t.Kind == K.Damage || t.Kind == K.Burn && t.Owner is Vehicle) a = Engine(t, a);
                switch (t.Kind)
                {
                    case K.Damage:
                        // A moving vehicle leaves more smoke, or its trail falls apart into single balls.
                        var hurt = t.Owner as Vehicle; var body = hurt != null ? hurt.transform.position : a; var fly = t.Since > dt && dt > 0f ? Vector3.ClampMagnitude((body - t.Last) / dt, 60f) : Vector3.zero; t.Last = body;      // of the vehicle: its fire may jump from hood to back
                        if ((a - t.Spot).sqrMagnitude > 1f && t.Front == 1 && t.Since > dt && fly.magnitude * dt < .5f) sim.Clear(t.Spot.x, t.Spot.y + t.Size * .4f, t.Spot.z, t.Size * 1.2f); t.Spot = a;
                        float go = Mathf.Min(2.5f, fly.magnitude / 7f), bad = Bad(hurt), fire = hurt != null && !hurt.burning && !hurt.dead ? FxRecipes.EngineFire(bad) : 0f;
                        FxRecipes.DamageSmoke(sim, a.x, a.y, a.z, t.Size, bad, dt * (1f + go), ref t.C1, fly.x, fly.y, fly.z);
                        if (fire > 0f) { float s = t.Size * FxRecipes.FireSize(fire); FxRecipes.Flames(sim, a.x, a.y, a.z, s, dt * (1f + go * .6f), ref t.C2, fly.x, fly.y, fly.z); Burns(t, a, s); }
                        break;
                    case K.Burn:
                    case K.Wreck:
                        FxRecipes.Flames(sim, a.x, a.y, a.z, t.Size * (t.Kind == K.Wreck ? 1f : .8f), dt, ref t.C1); Burns(t, a, t.Size * (t.Kind == K.Wreck ? 1f : .8f));
                        FxRecipes.FireSmoke(sim, a.x, a.y, a.z, t.Size, dt, ref t.C2); break;
                    case K.Cloud: FxRecipes.Screen(sim, t.Ramp, a.x, a.y, a.z, t.Size, dt, t.Since, ref t.C1); break;
                    case K.Signal: FxRecipes.Signal(sim, t.Ramp, a.x, a.y, a.z, t.Size, dt, ref t.C1); break;
                    case K.Trail:
                        var way = a - t.Last; float len = way.magnitude, step = t.Size * 2.2f;
                        if (len > 60f) { t.Last = a; break; }
                        for (int n = 0; len >= step && n < 40; n++) { t.Last += way * (step / len); len -= step; way = a - t.Last; FxRecipes.Trail(sim, t.Last.x, t.Last.y, t.Last.z, t.Size); if (len <= 0f) break; }
                        break;
                }
            }
        }

        // Signal smoke (SignalSmoke.cs): runs until the object goes or Stop is called.
        public static object Signal(Transform at, SignalKind kind)
        {
            if (!On) return null;
            var t = new Track { Kind = K.Signal, At = at, Size = 1f, Until = float.MaxValue, Ramp = kind == SignalKind.Paras ? Ramp.Green : kind == SignalKind.Air ? Ramp.Purple : Ramp.Yellow };
            tracks.Add(t); return t;
        }
        public static void StopSignal(object o) { var t = o as Track; if (t != null) t.Off = true; }

        // Vehicles: looked at four times a second. A vehicle's own fire and smoke particles say when, ours show it.
        static float nextLook; static readonly Dictionary<Vehicle, float> watched = new Dictionary<Vehicle, float>();
        static readonly List<Vehicle> gone = new List<Vehicle>();
        static void Vehicles()
        {
            if (Time.time < nextLook) return; nextLook = Time.time + .25f;
            var am = ActorManager.instance; if (am == null || am.vehicles == null) return;
            foreach (var v in am.vehicles)
            {
                if (v == null) continue;
                if (watched.ContainsKey(v)) { Burning(v); continue; }
                float w = Width(v); watched[v] = w;
                Watch(v, v.smokeParticles, K.Damage, w); Watch(v, v.fireParticles, K.Burn, w);
            }
            gone.Clear(); foreach (var v in watched.Keys) if (v == null) gone.Add(v);
            foreach (var v in gone) watched.Remove(v);
        }
        // Some vehicles (the jeep) have no fire of their own: they only smoke until they blow up. Ours burn.
        static void Burning(Vehicle v)
        {
            if (!v.burning || v.dead || v.fireParticles != null || tracks.Any(t => t.Owner == v && t.Kind == K.Burn)) return;
            tracks.Add(new Track { Kind = K.Burn, At = v.smokeParticles != null ? v.smokeParticles.transform : v.transform, Owner = v, Size = watched[v], Until = float.MaxValue });
        }
        // The game starts the smoke at half health.
        static float Bad(Vehicle v) { return v == null || v.dead ? .4f : Mathf.Clamp01(1f - 2f * v.GetHealthRatio()); }
        static void Watch(Vehicle v, ParticleSystem ps, K kind, float w)
        {
            if (ps == null) return;
            foreach (var p in ps.GetComponentsInChildren<ParticleSystem>(true)) Hide(p);
            tracks.Add(new Track { Kind = kind, Ps = ps, At = ps.transform, Owner = v, Size = w, Until = float.MaxValue });
        }
        // How large its fire and smoke are: from the ground its solid parts cover, so a tank smokes more than a jeep.
        static readonly HashSet<string> sized = new HashSet<string>();
        // The game lets a jeep smoke at its back, but its engine is under the hood (test of 0.85.20.442). A car's smoke and fire come
        // from there, unless you sit in it: they would hide the road. Small ones (quads), long trucks and amphibious ones stay as they are.
        static Vector3 Engine(Track t, Vector3 at)
        {
            var v = t.Owner as Vehicle; if (v == null || t.Front == 2) return at;
            if (t.Front == 0)
            {
                t.Front = 2; if (!(v is Car || v is ArcadeCar) || v.IsAmphibious()) return at;
                var b = Shape(v); var from = Quaternion.Inverse(v.transform.rotation) * (at - v.transform.position);
                if (b.extents.x < .8f || b.extents.z < 1.7f || b.extents.z > 2.9f || from.z > b.center.z) return at;
                var local = new Vector3(b.center.x, b.max.y + .5f, b.center.z + b.extents.z * .62f); var ray = new Ray(v.transform.position + v.transform.rotation * local, -v.transform.up); float best = float.MaxValue;
                foreach (var c in v.GetComponentsInChildren<Collider>()) { RaycastHit hit; if (!c.isTrigger && c.Raycast(ray, out hit, b.size.y + 1f) && hit.distance < best) best = hit.distance; }
                if (best > b.size.y) return at;
                t.Hood = local + Vector3.down * best; t.Front = 1;
            }
            var me = LocalPlayer.actor; if (me != null && me.IsSeated() && me.seat.vehicle == v) return at;
            return v.transform.position + v.transform.rotation * t.Hood;
        }
        static Bounds Shape(Vehicle v)      // in the vehicle's own directions, from its position, metres
        {
            // From the shape of each part, corner by corner: a part's world bounds depend on which way the vehicle faces, and are
            // empty while it is switched off.
            var all = new Bounds(); bool any = false; var back = Quaternion.Inverse(v.transform.rotation);
            foreach (var c in v.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                Vector3 mid, half; var box = c as BoxCollider; var mesh = c as MeshCollider; var ball = c as SphereCollider; var pill = c as CapsuleCollider;
                if (box != null) { mid = box.center; half = box.size * .5f; }
                else if (mesh != null && mesh.sharedMesh != null) { mid = mesh.sharedMesh.bounds.center; half = mesh.sharedMesh.bounds.extents; }
                else if (ball != null) { mid = ball.center; half = Vector3.one * ball.radius; }
                else if (pill != null) { mid = pill.center; half = Vector3.one * pill.radius; half[pill.direction] = Mathf.Max(pill.radius, pill.height * .5f); }
                else continue;
                for (int i = 0; i < 8; i++)
                {
                    var p = back * (c.transform.TransformPoint(mid + Vector3.Scale(half, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))) - v.transform.position);
                    if (any) all.Encapsulate(p); else { all = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            return all;
        }
        static float Width(Vehicle v)
        {
            var all = Shape(v); float x = all.extents.x, z = all.extents.z;
            float w = Mathf.Clamp(Mathf.Sqrt(x * z) * 1.15f, .95f, 3.4f);
            if (sized.Add(v.name)) Plugin.Log.LogInfo("[FX] " + v.name + ": " + x.ToString("0.0") + " x " + z.ToString("0.0") + " m, smoke size " + w.ToString("0.0"));
            return w;
        }

        // Something that was just switched on in place of the whole thing: its explosion, fire and smoke become ours by name
        // (the game's own names, which most mods copy).
        static void Remains(GameObject g)
        {
            var all = g.GetComponentsInChildren<ParticleSystem>(); if (all.Length == 0) return;
            Describe(g, all); bool boom = false, fire = false;
            foreach (var p in all)
            {
                string n = p.gameObject.name.ToLowerInvariant();
                if (Strange(p) || n.Contains("tracer")) continue;
                if (n.Contains("explosion")) { Hide(p); if (!boom) { boom = true; AddBlast(p.transform.position + Vector3.up * .4f, Vector3.up, 2.6f, BlastKind.Fuel); } }
                else if (n.Contains("fire") && !fire) { fire = true; Hide(p); tracks.Add(new Track { Kind = K.Burn, Ps = p, At = p.transform, Size = Mathf.Clamp(Max(p.main.startSize) * .55f, .8f, 3f), Until = Time.time + 60f }); }
                else if (n.Contains("smoke") || n.Contains("damage")) { Hide(p); tracks.Add(new Track { Kind = K.Damage, Ps = p, At = p.transform, Size = Mathf.Clamp(Max(p.main.startSize) * .5f, 1f, 2.6f), Until = Time.time + 60f }); }
            }
        }

        // ---------------------------------------------------------------- hooks
        [HarmonyPatch]
        internal static class Patches
        {
            const float Harmless = 5f;      // the game's own line between a blast and a smoke round (GrenadeProjectile)
            static bool Hurts(ExplodingProjectile.ExplosionConfiguration c) { return c != null && (c.damage > Harmless || c.balanceDamage > Harmless); }

            // Every explosion in the game.
            [HarmonyPatch(typeof(ActorManager), nameof(ActorManager.Explode), new[] { typeof(ExplosionInfo), typeof(bool) })]
            [HarmonyPostfix]
            static void Exploded(ExplosionInfo info)
            {
                if (!On || !Hurts(info.configuration)) return;
                try
                {
                    float range = info.configuration.damageRange; bool round = Time.frameCount == hitFrame;
                    var kind = round ? hitKind : FxRecipes.WeaponKind("", NameOf(info.sourceWeapon), range); float size = FxRecipes.SizeFor(kind, range);
                    if (kind == BlastKind.Big)
                    {
                        if (FxRecipes.InCarpet(Time.time - bigAt, Vector3.Distance(bigWhere, info.point))) { if (range < 19f) { kind = BlastKind.Shell; size = FxRecipes.Carpet; } }
                        else { bigAt = Time.time; bigWhere = info.point; }
                    }
                    string what = NameOf(info.sourceWeapon) + ", range " + range.ToString("0.0");
                    if (shown.Count < 40 && shown.Add(what)) Plugin.Log.LogInfo("[FX] explosion of " + what + ": " + kind + ", " + size.ToString("0.0") + " m");
                    AddBlast(info.point, round ? hitNormal : Vector3.up, size, kind);
                }
                catch { }
            }

            [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
            [HarmonyPrefix]
            static void RoundBefore(ExplodingProjectile __instance, Vector3 up)
            {
                hitNormal = up; hitFrame = Time.frameCount; hitKind = KindOf(__instance);
                try { skip = On && Strange(__instance.impactParticles, true); } catch { skip = false; }
            }

            [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
            [HarmonyPostfix]
            static void Round(ExplodingProjectile __instance)
            {
                hitFrame = -1; bool strange = skip; skip = false;
                try
                {
                    if (strange) return;
                    if (!On) { ShowAll(__instance.gameObject); return; }
                    if (Hurts(__instance.explosionConfiguration))
                    {
                        if (__instance.impactParticles != null) HideAll(__instance.impactParticles.gameObject);
                        HideAll(__instance.activateOnExplosion);
                    }
                    else Cloud(__instance.gameObject, __instance.impactParticles, __instance.activateOnExplosion);
                }
                catch (Exception e) { Once(e); }
            }

            [HarmonyPatch(typeof(GrenadeProjectile), "Explode")]
            [HarmonyPrefix]
            static void GrenadeBefore() { hitNormal = Vector3.up; hitFrame = Time.frameCount; hitKind = BlastKind.Frag; }

            [HarmonyPatch(typeof(GrenadeProjectile), "Explode")]
            [HarmonyPostfix]
            static void Grenade(GrenadeProjectile __instance)
            {
                hitFrame = -1;
                try
                {
                    if (!On) return;
                    if (Hurts(__instance.explosionConfiguration)) { HideAll(__instance.explosionParticles.gameObject); HideAll(__instance.activateOnExplosion); }
                    else Cloud(__instance.gameObject, __instance.explosionParticles, __instance.activateOnExplosion);
                }
                catch (Exception e) { Once(e); }
            }

            // Rockets and missiles: the trail.
            [HarmonyPatch(typeof(ExplodingProjectile), nameof(ExplodingProjectile.StartTravelling))]
            [HarmonyPostfix]
            static void Launched(ExplodingProjectile __instance)
            {
                try
                {
                    if (!On) { ShowAll(__instance.gameObject); return; }
                    var ps = __instance.trailParticles;
                    if (ps == null || Max(ps.main.startLifetime) < .3f || Strange(ps, true)) return;
                    Describe(__instance.gameObject, __instance.GetComponentsInChildren<ParticleSystem>(true));
                    HideAll(ps.gameObject);
                    var gun = __instance.sourceWeapon; if (!ShotPathModel.Smokes(TypeOf(__instance), NameOf(gun), __instance.explosionConfiguration != null ? __instance.explosionConfiguration.damageRange : 0f, __instance.configuration.speed, gun is MountedWeapon, __instance is ProximityFuzeProjectile)) return;      // a shell: GunFx draws its thin line
                    float dmg = __instance.explosionConfiguration != null ? __instance.explosionConfiguration.damageRange : 4f;
                    tracks.Add(new Track { Kind = K.Trail, Ps = ps, At = ps.transform, Owner = __instance, Last = ps.transform.position, Size = KindOf(__instance) == BlastKind.Missile ? .30f : Mathf.Clamp(.10f + dmg * .015f, .13f, .4f), Until = Time.time + 60f });
                }
                catch (Exception e) { Once(e); }
            }

            // The effect scripts and Reloaded's strikes ask for: ours instead (the copy keeps its sound).
            [HarmonyPatch(typeof(ActorManager), nameof(ActorManager.CreateExplosionEffect))]
            [HarmonyPrefix]
            static bool Generic(Vector3 position, Vector3 upDirection, float size)
            {
                if (!On || ActorManager.instance.genericExplosionPrefab == null) return true;
                try
                {
                    var g = UnityEngine.Object.Instantiate(ActorManager.instance.genericExplosionPrefab, position, SMath.LookRotationRespectUp(Vector3.forward, upDirection));
                    g.transform.localScale = Vector3.one * size;
                    HideAll(g);
                    AddBlast(position, upDirection.normalized, Mathf.Clamp(size * 3f, 1.8f, 14f), BlastKind.Shell);
                    return false;
                }
                catch (Exception e) { Once(e); return true; }
            }

            // A vehicle blows up: a blast as wide as it is long, then a burning wreck until the game takes it away.
            [HarmonyPatch(typeof(Vehicle), "Explode")]
            [HarmonyPostfix]
            static void Vehicle(Vehicle __instance)
            {
                try
                {
                    if (!On) { ShowAll(__instance.gameObject); return; }
                    float w; if (!watched.TryGetValue(__instance, out w)) w = Width(__instance);
                    if (__instance.deathParticles != null) { Describe(__instance.gameObject, __instance.GetComponentsInChildren<ParticleSystem>(true)); HideAll(__instance.deathParticles.gameObject); }
                    if (__instance.activateOnDeath != null) foreach (var g in __instance.activateOnDeath) if (g != null) Remains(g);      // torn-off wings and the like
                    var mid = __instance.transform.position + Vector3.up * w * .3f;
                    AddBlast(mid, Vector3.up, w * 1.6f + .6f, BlastKind.Fuel);
                    foreach (var t in tracks) if (t.Owner == __instance) t.Off = true;
                    var at = __instance.fireParticles != null ? __instance.fireParticles.transform : __instance.transform;
                    if (!WaterLevel.IsInWater(at.position)) tracks.Add(new Track { Kind = K.Wreck, At = at, Owner = __instance, Size = w, Until = Time.time + 60f });
                }
                catch (Exception e) { Once(e); }
            }

            // Crates, barrels and buildings: the broken version brings its own explosion, fire and smoke.
            [HarmonyPatch(typeof(Destructible), "Die")]
            [HarmonyPostfix]
            static void Smashed(Destructible __instance)
            {
                try { if (On && __instance.activateOnDeath != null) foreach (var g in __instance.activateOnDeath) if (g != null) Remains(g); }
                catch (Exception e) { Once(e); }
            }

            // Things that go off by themselves once they are switched on.
            [HarmonyPatch(typeof(ExplodeOnActivate), "OnEnable")]
            [HarmonyPostfix]
            static void Broken(ExplodeOnActivate __instance)
            {
                try { if (On && Hurts(__instance.explosion)) HideAll(__instance.gameObject); } catch (Exception e) { Once(e); }
            }

            static bool told;
            static void Once(Exception e) { if (told) return; told = true; Plugin.Log.LogWarning("[FX] " + e); }
        }
    }
}
