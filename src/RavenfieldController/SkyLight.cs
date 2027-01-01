// Time of day, sky and light on our own maps (Nick, 1 Jan 2027: mornings and evenings with long shadows, a full moon, clouds).
// The looks are in SkyModel.cs; this file puts them into the game. Maps that aren't ours stay as they are.
//   - TimeOfDay sets sun, moon and sky color at the start and again after night vision, always from its own two atmospheres. They are
//     filled in before it starts, so night vision and the reflections follow by themselves.
//   - Clouds, stars, sun and moon are drawn by whichever camera draws the sky, right after it, without depth and without fog, scaled to just inside what
//     that camera can see. Mountains hide them, they never hide anything.
//   - Fog takes the color of the sky in the direction you look, so far mountains melt into it.
//   - Low light needs shadows from further away than the game's 80 m. Changing the quality level puts that back, so Tick sets it again.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace RavenfieldController
{
    internal static class SkyLight
    {
        public static Daytime Chosen = Daytime.Day;      // what the match that starts next was set to

        const float Drift = 0.015f;                      // degrees a second: you see that the clouds moved, not that they move
        const int Seed = 11, Face = 128;
        static ConfigEntry<bool> longShadows;
        static bool failed, hooked; static TimeOfDay owner; static SkyLook look; static float began;
        static readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        sealed class Layer { public Mesh Mesh; public Material Mat; public bool Drifts; }
        static readonly List<Layer> layers = new List<Layer>();
        static float shadowWas, shadowSet; static int cascadesWas;

        public static void Bind(ConfigFile c)
        {
            longShadows = c.Bind("Interface", "LongShadows", true, "Shadows from far away on our own maps, for long shadows in the morning and evening. Costs some performance. Off = the game's own shadow distance.");
        }

        // "Evening" for one of our maps, null for the others.
        public static string Word(MapEntryData map, bool night) { return OwnMaps.Is(map) ? (night ? Daytime.Night : Chosen == Daytime.Night ? Daytime.Day : Chosen).ToString() : null; }

        static void Begin(TimeOfDay t)
        {
            End(); if (failed || t == null || !t.isMapEditorScene || GameManager.instance == null || !OwnMaps.Is(GameManager.instance.lastMapEntry)) return;
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew(); bool night = GameManager.GameParameters().nightMode;
                look = SkyLook.Of(night ? Daytime.Night : Chosen == Daytime.Night ? Daytime.Day : Chosen);
                t.InstantiateSkyboxes(); var light = night ? t.GetMoonlight() : t.GetSunlight();
                light.transform.rotation = Quaternion.LookRotation(-V(look.To)); light.color = C(look.Light); light.intensity = look.Power; light.shadowStrength = look.Shadow; if (light.shadows == LightShadows.None) light.shadows = LightShadows.Soft;
                var a = night ? t.nightAtmosphere : t.editorDayAtmosphere; a.sky = C(look.Sky); a.equator = C(look.Side); a.ground = C(look.Ground); a.fog = C(Rgb.Mix(look.HazeAway, look.HazeToward, 0.35f)); a.fogDensity = look.Haze; a.skyboxMaterial = Box(look);
                RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.sun = light;
                Grade(night);
                Add(SkyShapes.Stars(look, Seed), 2501, false, false); Add(SkyShapes.Disc(look), 2502, false, false); Add(SkyShapes.Streaks(look, Seed), 2503, true, true); Add(SkyShapes.Clouds(look, Seed), 2504, false, true);
                owner = t; began = Time.time; if (!hooked) { hooked = true; Camera.onPreCull += Draw; }
                int tris = 0; foreach (var l in layers) tris += (int)(l.Mesh.GetIndexCount(0) / 3);
                Plugin.Log.LogInfo("[Sky] " + look.Name + ", " + tris + " triangles, ready in " + clock.ElapsedMilliseconds + " ms, shadows " + QualitySettings.shadowDistance + " m before");
            }
            catch (Exception e) { Fail("start", e); }
        }

        static void Fail(string where, Exception e) { failed = true; Plugin.Log.LogWarning("[Sky] stopped (" + where + "): " + e); made.Clear(); End(); }      // the sky on screen keeps its picture

        static void End()
        {
            if (hooked) { Camera.onPreCull -= Draw; hooked = false; }
            owner = null; look = null; layers.Clear(); foreach (var o in made) if (o != null) UnityEngine.Object.Destroy(o); made.Clear(); Shadows(0f);
        }

        // ---------- what is made once ----------
        static Vector3 V(Dir d) { return new Vector3(d.X, d.Y, d.Z); }
        static Color C(Rgb c) { Color o = Color.white; o.r = c.R; o.g = c.G; o.b = c.B; return o; }      // the looks are not the interface's tokens

        static Material Box(SkyLook k)
        {
            var cube = new Cubemap(Face, TextureFormat.RGBAHalf, false) { name = "Reloaded sky", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; made.Add(cube); var px = new Color[Face * Face];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < Face; y++) for (int x = 0; x < Face; x++)
                {
                    var d = SkyLook.Texel(f, (x + 0.5f) / Face * 2f - 1f, (y + 0.5f) / Face * 2f - 1f); px[y * Face + x] = C(k.SkyAt(d));
                }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(false, true); var m = new Material(Shader.Find("Skybox/Cubemap")) { name = "Reloaded sky" }; made.Add(m);
            m.SetTexture("_Tex", cube); m.SetColor("_Tint", Color.gray); m.SetFloat("_Exposure", 1f); m.SetFloat("_Rotation", 0f); return m;
        }

        static void Add(SkyShape s, int queue, bool soft, bool drifts)
        {
            int n = s.At.Count; if (n == 0) return; var v = new Vector3[n]; var c = new Color[n]; var t = new int[n];
            for (int i = 0; i < n; i++) { v[i] = V(s.At[i].Unit); c[i] = C(s.Color[i]); c[i].a = s.Alpha[i]; t[i] = i; }
            var m = new Mesh { name = "Reloaded sky " + queue, indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; made.Add(m); m.vertices = v; m.colors = c; m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f); m.UploadMeshData(true);
            var mat = new Material(Shader.Find("Hidden/Internal-Colored")) { renderQueue = queue }; made.Add(mat);
            mat.SetInt("_SrcBlend", (int)(soft ? BlendMode.SrcAlpha : BlendMode.One)); mat.SetInt("_DstBlend", (int)(soft ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero)); mat.SetInt("_ZWrite", 0); mat.SetInt("_ZTest", (int)CompareFunction.LessEqual); mat.SetInt("_Cull", (int)CullMode.Off); mat.SetColor("_Color", Color.white);
            layers.Add(new Layer { Mesh = m, Mat = mat, Drifts = drifts });
        }

        // The game looks for this component in the scene right after the time of day.
        static void Grade(bool night)
        {
            var g = UnityEngine.Object.FindObjectOfType<LevelColorGrading>(); if (g == null) g = new GameObject("Reloaded color grading").AddComponent<LevelColorGrading>();
            var d = new LevelColorGrading.GradingData { temperature = look.Warm, tint = look.Tint, saturation = look.Saturation, brightness = look.Brightness, contrast = look.Contrast, bloomIntensity = look.Bloom, bloomThreshold = look.BloomFrom };
            g.preset = LevelColorGrading.Preset.Custom; if (night) g.night = d; else g.day = d;
        }

        // ---------- every frame ----------
        static void Draw(Camera c)
        {
            if (look == null || c == null || c.orthographic || c.farClipPlane < 500f) return;
            try
            {
                bool sky = c.clearFlags == CameraClearFlags.Skybox; if (!sky && c.clearFlags != CameraClearFlags.Depth) return;      // a plain background: pictures and maps
                if (!NightVision.isEnabled) { var f = c.transform.forward; RenderSettings.fogColor = C(look.HazeAt(f.x, f.z)); }
                if (!sky || c.cullingMask == 0) return;
                // In play the game draws the sky with a camera of its own ("Background Camera", which sees only layer 19) and the world
                // over it with one that clears nothing but the depth. So: whichever camera draws the sky gets the clouds, on a layer it sees.
                int layer = 0; while ((c.cullingMask & 1 << layer) == 0) layer++;
                var at = c.transform.position; var size = Vector3.one * (c.farClipPlane * 0.95f); float turn = (Time.time - began) * Drift;
                for (int i = 0; i < layers.Count; i++) Graphics.DrawMesh(layers[i].Mesh, Matrix4x4.TRS(at, layers[i].Drifts ? Quaternion.Euler(0f, turn, 0f) : Quaternion.identity, size), layers[i].Mat, layer, c, 0, null, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
            }
            catch (Exception e) { Fail("drawing", e); }
        }

        public static void Tick()
        {
            if (owner == null) { if (look != null) End(); return; }      // the level is gone
            Shadows(longShadows != null && longShadows.Value ? look.Reach : 0f);
        }

        static void Shadows(float want)
        {
            float now = QualitySettings.shadowDistance;
            if (want <= 0f) { if (shadowSet > 0f && now == shadowSet) { QualitySettings.shadowDistance = shadowWas; QualitySettings.shadowCascades = cascadesWas; } shadowSet = 0f; return; }
            if (now == shadowSet || now <= 0f) return;      // ours already, or switched off by somebody
            shadowWas = now; cascadesWas = QualitySettings.shadowCascades; shadowSet = Mathf.Max(now, want); QualitySettings.shadowDistance = shadowSet; QualitySettings.shadowCascades = 4;
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(TimeOfDay), "StartGame"), HarmonyPrefix] static void Start(TimeOfDay __instance) { Begin(__instance); }
            // The game brightens only its own kind of sky for night vision.
            [HarmonyPatch(typeof(TimeOfDay), "ApplyNightvision"), HarmonyPostfix] static void Goggles() { if (look != null && RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure")) RenderSettings.skybox.SetFloat("_Exposure", 2.1f); }
        }
    }
}
