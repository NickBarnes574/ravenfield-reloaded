// Workshop shader fallback (0.83.1). Many Workshop bundles were built on Windows with DirectX-only shaders, so on
// native Linux (OpenGL) their materials draw pink (Vanilla+ muzzle streaks, Wooded Hills bushes) or not at all
// (Sentry Rock water), and post-processing resources shipped inside a bundle fail every frame
// ("Kernel 'KEyeHistogramClear' not found", "Invalid pass number (1) for Graphics.Blit"), which can stall the camera.
// After content loads and after each scene load this finds materials whose shader can't run here and swaps in the
// game's same-named shader, else the nearest ordinary one (ShaderFallbackModel), else hides them. Post-processing
// resources with broken shaders get the game's own working ones, or lose auto exposure when there are none.
// Every swap is logged as "[Shaders] <pack or map>: ...". Switch: [Settings] WorkshopShaderFallback.
// Post-processing types are reached by reflection: Unity.Postprocessing.Runtime is not a build reference.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RavenfieldController
{
    internal static class ShaderFix
    {
        static ConfigEntry<bool> on;
        static int pendingFrames = -1;
        static string pendingCause = "content";
        static float rescanAt = -1f, nextCountCheck;
        static int lastShaderCount = -1, sweepsTimed;
        static float nextSweep;
        static readonly HashSet<string> leftNames = new HashSet<string>();
        static readonly HashSet<int> handled = new HashSet<int>();   // material instance ids already swapped or hidden
        static readonly List<KeyValuePair<string, bool>> swaps = new List<KeyValuePair<string, bool>>();   // (source, hidden)
        static readonly HashSet<int> fixedResources = new HashSet<int>();

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Settings", "WorkshopShaderFallback", true,
                "Graphics (0.83.1): swap Workshop materials whose shaders only run on DirectX (pink or missing on Linux) for the game's own or the nearest ordinary shader, and keep broken post-processing (auto exposure) from stalling the camera. Swaps are logged as [Shaders].");
        }

        public static void Init()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) { Request("map " + s.name); rescanAt = Time.realtimeSinceStartup + 3f; }

        // From StartupPatches (ModManager.FinalizeLoadedModContent postfix).
        public static void ContentLoaded() { Request("content"); }

        static void Request(string cause) { pendingFrames = 1; pendingCause = cause; }

        public static void Tick()
        {
            if (on == null || !on.Value) return;
            float now = Time.realtimeSinceStartup;
            if (pendingFrames >= 0 && pendingFrames-- == 0) Run(pendingCause);
            if (rescanAt > 0f && now >= rescanAt) { rescanAt = -1f; Run(CurrentMap()); }   // late spawns (vehicles, weapons)
            if (now >= nextCountCheck)
            {
                // New shaders mean new content (a pack loaded, a weapon bundle streamed in): scan again.
                nextCountCheck = now + 2f;
                var all = Resources.FindObjectsOfTypeAll<Shader>();
                int n = all.Length;
                if (n != lastShaderCount) { bool first = lastShaderCount < 0; lastShaderCount = n; if (!first) { Run(CurrentMap()); return; } }
                // Bundle materials load on first use (a weapon drawn, a map prop spawned) without bringing new shaders,
                // so while any DirectX-only shader is loaded, sweep the materials every few seconds.
                if (now >= nextSweep)
                {
                    nextSweep = now + 4f;
                    bool anyBroken = false;
                    foreach (var sh in all) if (sh != null && !sh.isSupported) { anyBroken = true; break; }
                    if (anyBroken)
                    {
                        var t = System.Diagnostics.Stopwatch.StartNew();
                        try { FixMaterials(CurrentMap()); } catch (Exception e) { Plugin.Log.LogWarning("[Shaders] material sweep: " + e); }
                        if (sweepsTimed < 3) { sweepsTimed++; Plugin.Log.LogInfo("[Shaders] material sweep took " + t.Elapsed.TotalMilliseconds.ToString("0.0") + " ms"); }
                    }
                }
            }
        }

        static string CurrentMap() { try { return "map " + SceneManager.GetActiveScene().name; } catch { return "map"; } }

        static void Run(string cause)
        {
            try { FixMaterials(cause); } catch (Exception e) { Plugin.Log.LogWarning("[Shaders] material pass: " + e); }
            try { GuardPostFx(); } catch (Exception e) { Plugin.Log.LogWarning("[Shaders] post-processing guard: " + e); }
            lastShaderCount = Resources.FindObjectsOfTypeAll<Shader>().Length;
        }

        // ---------- materials ----------

        static Dictionary<string, Shader> good;
        static HashSet<string> missing;
        static List<Shader> waterShaders;

        static bool Broken(Shader s) { return s == null || !s.isSupported || s.name == "Hidden/InternalErrorShader"; }

        static Shader Usable(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Shader s;
            if (good.TryGetValue(name, out s)) return s;
            if (missing.Contains(name)) return null;
            s = Shader.Find(name);
            if (s != null && !Broken(s)) { good[name] = s; return s; }
            missing.Add(name);
            return null;
        }

        static void FixMaterials(string cause)
        {
            good = new Dictionary<string, Shader>(); missing = new HashSet<string>(); waterShaders = new List<Shader>();
            foreach (var sh in Resources.FindObjectsOfTypeAll<Shader>())
            {
                if (Broken(sh)) continue;
                if (!good.ContainsKey(sh.name)) good[sh.name] = sh;
                if (ShaderFallbackModel.IsWaterShaderName(sh.name)) waterShaders.Add(sh);
            }
            Dictionary<string, string> owner = null;
            int count = 0, hidden = 0;
            foreach (var mat in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (mat == null) continue;
                var sh = mat.shader;
                if (!Broken(sh) || handled.Contains(mat.GetInstanceID())) continue;
                if (owner == null) owner = BundleOwners();
                string oldName = sh != null ? sh.name : "";
                var kind = ShaderFallbackModel.Classify(oldName, mat.name, mat.renderQueue, SafeHas(mat, "_TintColor"));
                // An internal shader can still come back to the game's own copy when one is loaded.
                Shader own = oldName != "Hidden/InternalErrorShader" ? Usable(oldName) : null;
                if (kind == ShaderKind.Leave && own == null)
                {
                    handled.Add(mat.GetInstanceID());
                    if (leftNames.Add(oldName)) Plugin.Log.LogInfo("[Shaders] '" + mat.name + "' uses internal shader '" + oldName + "' that can't run here; left as is");
                    continue;
                }
                string source = Source(owner, mat.name, cause);
                Shader pick = own;   // the game's own Linux copy
                if (pick == null && kind == ShaderKind.Water && waterShaders.Count > 0) pick = waterShaders[0];
                if (pick == null) foreach (var n in ShaderFallbackModel.Candidates(kind)) { pick = Usable(n); if (pick != null) break; }
                bool hide = false;
                if (pick == null)
                {
                    if (!ShaderFallbackModel.HideWhenUnmatched(kind) || (pick = Usable(ShaderFallbackModel.HideShader)) == null)
                    {
                        handled.Add(mat.GetInstanceID());
                        Plugin.Log.LogInfo("[Shaders] " + source + ": '" + mat.name + "' '" + oldName + "' has no stand-in on this build; left as is");
                        continue;
                    }
                    hide = true;
                }
                int queue = mat.renderQueue;
                mat.shader = pick;
                if (hide)
                {
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.clear);
                    mat.renderQueue = 3000;
                }
                else
                {
                    if (queue > 0 && pick.name != "Standard") mat.renderQueue = queue;   // keep the author's draw order
                    if (pick.name == "Standard") SetUpStandard(mat, ShaderFallbackModel.StandardSetup(kind));
                    if (kind == ShaderKind.Cutout && mat.HasProperty("_Cutoff") && mat.GetFloat("_Cutoff") <= 0f) mat.SetFloat("_Cutoff", 0.5f);
                }
                handled.Add(mat.GetInstanceID());
                swaps.Add(new KeyValuePair<string, bool>(source, hide));
                if (hide) hidden++; else count++;
                Plugin.Log.LogInfo("[Shaders] " + ShaderFallbackModel.Describe(source, mat.name, oldName, pick.name, hide));
            }
            if (count + hidden > 0)
            {
                Plugin.Log.LogInfo("[Shaders] pass after " + cause + ": " + count + " swapped, " + hidden + " hidden. Totals this session:");
                foreach (var l in ShaderFallbackModel.Summary(swaps)) Plugin.Log.LogInfo("[Shaders]   " + l);
            }
        }

        static bool SafeHas(Material m, string p) { try { return m.HasProperty(p); } catch { return false; } }

        // The Standard shader only turns see-through when its blend state and keywords are set by hand.
        static void SetUpStandard(Material m, StandardMode mode)
        {
            if (mode == StandardMode.Cutout)
            {
                m.SetFloat("_Mode", 1f); m.SetOverrideTag("RenderType", "TransparentCutout");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero); m.SetInt("_ZWrite", 1);
                m.EnableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else if (mode == StandardMode.Fade)
            {
                m.SetFloat("_Mode", 2f); m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
        }

        // Material name (lower case) -> mod title, from the asset bundles still loaded. Workshop .rfc/.rfl files are
        // matched to mods by file name. Materials not found (scene-embedded, or the bundle already unloaded) fall
        // back to the scan's cause (the map, or "content").
        static Dictionary<string, string> BundleOwners()
        {
            var map = new Dictionary<string, string>();
            var fileToMod = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var m in ModManager.instance.GetActiveMods())
                    foreach (var f in m.content.GetGameContent())
                        fileToMod[f.Name] = string.IsNullOrEmpty(m.title) ? f.Name : m.title;
            }
            catch { }
            try
            {
                foreach (var b in AssetBundle.GetAllLoadedAssetBundles())
                {
                    if (b == null || b.isStreamedSceneAssetBundle) continue;
                    string who;
                    if (!fileToMod.TryGetValue(b.name ?? "", out who)) who = b.name;
                    string[] names;
                    try { names = b.GetAllAssetNames(); } catch { continue; }
                    foreach (var n in names)
                    {
                        if (!n.EndsWith(".mat", StringComparison.Ordinal)) continue;
                        int slash = n.LastIndexOf('/');
                        string key = n.Substring(slash + 1, n.Length - slash - 5);
                        if (!map.ContainsKey(key)) map[key] = who;
                    }
                }
            }
            catch { }
            return map;
        }

        static string Source(Dictionary<string, string> owner, string matName, string cause)
        {
            string who;
            string key = (matName ?? "").Replace(" (Instance)", "").ToLowerInvariant();
            return owner != null && owner.TryGetValue(key, out who) ? who : cause;
        }

        // ---------- post-processing (PPv2) ----------

        static Type resType;
        static bool resLooked;
        static MethodInfo hasKernel;

        static void GuardPostFx()
        {
            if (!resLooked)
            {
                resLooked = true;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    resType = a.GetType("UnityEngine.Rendering.PostProcessing.PostProcessResources", false);
                    if (resType != null) break;
                }
                hasKernel = typeof(ComputeShader).GetMethod("HasKernel", new[] { typeof(string) });
            }
            if (resType == null) return;
            var all = Resources.FindObjectsOfTypeAll(resType);
            if (all.Length == 0) return;
            UnityEngine.Object best = null;
            foreach (var r in all) if (BrokenShaders(r) == 0 && HistogramOk(r)) { best = r; break; }
            foreach (var r in all)
            {
                if (r == best || fixedResources.Contains(r.GetInstanceID())) continue;
                int bad = BrokenShaders(r);
                bool histOk = HistogramOk(r);
                if (bad == 0 && histOk) continue;
                fixedResources.Add(r.GetInstanceID());
                if (best != null)
                {
                    int n = CopyFrom(r, best, bad > 0);
                    Plugin.Log.LogInfo("[Shaders] post-processing resources '" + r.name + "' (" + bad + " DirectX-only shaders): " + n + " shaders taken from the game's own '" + best.name + "'");
                }
                else
                {
                    // No working set to borrow from: drop auto exposure so the effect switches itself off.
                    ClearCompute(r, "autoExposure"); ClearCompute(r, "exposureHistogram");
                    Plugin.Log.LogInfo("[Shaders] post-processing resources '" + r.name + "': auto exposure turned off (its compute shader can't run here, no working copy loaded)");
                }
            }
        }

        // The nested holders (resources.shaders, resources.computeShaders) and their Shader / ComputeShader fields.
        static IEnumerable<KeyValuePair<object, FieldInfo>> ShaderFields(object res)
        {
            foreach (var hf in resType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                var t = hf.FieldType;
                if (!t.IsClass || t.IsArray || typeof(UnityEngine.Object).IsAssignableFrom(t) || t == typeof(string)) continue;
                var holder = hf.GetValue(res);
                if (holder == null) continue;
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (f.FieldType == typeof(Shader) || f.FieldType == typeof(ComputeShader)) yield return new KeyValuePair<object, FieldInfo>(holder, f);
            }
        }

        static int BrokenShaders(object res)
        {
            int n = 0;
            foreach (var p in ShaderFields(res))
                if (p.Value.FieldType == typeof(Shader)) { var s = p.Value.GetValue(p.Key) as Shader; if (s != null && Broken(s)) n++; }
            return n;
        }

        // The auto exposure histogram is the compute shader seen failing every frame.
        static bool HistogramOk(object res)
        {
            if (hasKernel == null) return true;
            foreach (var p in ShaderFields(res))
            {
                if (p.Value.Name != "exposureHistogram") continue;
                var cs = p.Value.GetValue(p.Key) as ComputeShader;
                if (cs == null) return true;
                try { return (bool)hasKernel.Invoke(cs, new object[] { "KEyeHistogramClear" }); } catch { return true; }
            }
            return true;
        }

        // Copies broken shaders (and, for a DirectX-only set, every compute shader) from the working set by field.
        static int CopyFrom(object dst, object src, bool allCompute)
        {
            var from = new Dictionary<string, object>();
            foreach (var p in ShaderFields(src)) from[p.Key.GetType().Name + "." + p.Value.Name] = p.Value.GetValue(p.Key);
            int n = 0;
            foreach (var p in ShaderFields(dst))
            {
                object v;
                if (!from.TryGetValue(p.Key.GetType().Name + "." + p.Value.Name, out v) || v == null) continue;
                var cur = p.Value.GetValue(p.Key);
                bool replace = p.Value.FieldType == typeof(Shader) ? (cur == null || Broken((Shader)cur)) : (allCompute || p.Value.Name == "exposureHistogram" || p.Value.Name == "autoExposure");
                if (!replace || ReferenceEquals(cur, v)) continue;
                p.Value.SetValue(p.Key, v); n++;
            }
            return n;
        }

        static void ClearCompute(object res, string field)
        {
            foreach (var p in ShaderFields(res)) if (p.Value.Name == field) p.Value.SetValue(p.Key, null);
        }
    }
}
