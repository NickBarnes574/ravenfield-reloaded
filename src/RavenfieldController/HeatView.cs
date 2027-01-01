// A heat picture of the world for one camera (the Javelin's sight, the M240B's AN/PAS-13): everything in one green, soldiers and vehicles bright, seen through
// smoke but not through walls or hills. Without a shader of our own, which this game can't load on every computer:
//   - A pane before the camera multiplies the finished picture with green, so only its green is left; the sky gets darker still.
//   - Then the soldiers and vehicles are drawn again on top with the engine's plain color shader, tested against the depth of the world.
//     Part of the picture under them stays, which gives them their shape.
//   - Black and white (the AN/PAS-13, white is hot): the pane and the warm things are gray, and the game's own color grading, the last step of its
//     picture, takes the color out of what is left. Where that is switched off or missing it is green, as in the Javelin.
//   - The low-poly smoke is solid and would hide them, so while this is on it leaves no depth behind: it is drawn after the world and
//     they shine through it. The game's own smoke is see-through and never did.
// Numbers: JavelinModel. Only drawing; nobody sees you any better or worse for it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using M = RavenfieldController.JavelinModel;

namespace RavenfieldController
{
    internal static class HeatView
    {
        struct Warm { public Renderer R; public int Pieces; public float Heat; }

        static Camera cam; static CommandBuffer draw; static Mesh pane; static Material green, sky; static bool active, failed, night, white, gray; static object owner;
        static readonly Dictionary<int, Material> heats = new Dictionary<int, Material>();
        static readonly List<Warm> warm = new List<Warm>(); static float nextLook;

        public static bool On { get { return active; } }

        // who: the sight that asks. Only the one whose picture it is can switch it off. blackAndWhite: white is hot, instead of green.
        public static void Set(object who, Camera on, bool blackAndWhite = false)
        {
            if (on == null && who != owner) return; if (failed) on = null; if (on == cam && active == (on != null) && white == blackAndWhite) { owner = on != null ? who : null; return; }
            owner = on != null ? who : null; white = blackAndWhite; Drain(true);
            if (draw != null && cam != null) cam.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, draw);
            Camera.onPreCull -= Before; warm.Clear(); cam = on; active = on != null; if (!active) { Smoke(false); return; }
            try
            {
                if (draw == null) draw = new CommandBuffer { name = "Reloaded heat view" }; var p = GameManager.GameParameters(); night = p != null && p.nightMode; nextLook = 0f;
                cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha, draw); Camera.onPreCull += Before; Smoke(true);
            }
            catch (Exception e) { Fail(e); }
        }

        static void Fail(Exception e) { failed = true; Plugin.Log.LogWarning("[Heat] off until the game restarts: " + e); Set(owner, null); }

        static void Smoke(bool through)
        {
            var m = LowPolyFx.Painted(); if (m == null || !m.HasProperty("_ZWrite")) return;
            m.SetInt("_ZWrite", through ? 0 : 1); m.renderQueue = through ? (int)RenderQueue.Transparent - 400 : -1;      // behind the sky, before everything see-through
        }

        // The engine's own, as for the sky (SkyLight.cs).
        static Material Plain(string name, BlendMode from, BlendMode to, CompareFunction test, float g, float a)
        {
            var m = new Material(Shader.Find("Hidden/Internal-Colored")) { name = "Reloaded " + name, hideFlags = HideFlags.HideAndDontSave };
            m.SetInt("_SrcBlend", (int)from); m.SetInt("_DstBlend", (int)to); m.SetInt("_ZWrite", 0); m.SetInt("_ZTest", (int)test); m.SetInt("_Cull", (int)(test == CompareFunction.Always ? CullMode.Off : CullMode.Back));
            m.SetColor("_Color", Light(g, a)); return m;
        }
        static Color Light(float g, float a) { Color c = Color.clear; c.g = g; if (gray) c.r = c.b = g; c.a = a; return c; }       // light of the sight's screen, not an interface color

        static Material Heat(float h)
        {
            int n = Mathf.RoundToInt(h * 20f), k = gray ? n + 100 : n; Material m; if (heats.TryGetValue(k, out m) && m != null) return m;
            return heats[k] = Plain("heat " + k, BlendMode.One, BlendMode.SrcAlpha, CompareFunction.LessEqual, n / 20f, M.Shape);
        }

        static Mesh Pane()
        {
            if (pane != null) return pane; const float h = 0.5f;
            return pane = new Mesh { name = "Reloaded pane", hideFlags = HideFlags.HideAndDontSave, vertices = new[] { new Vector3(-h, -h, 0f), new Vector3(-h, h, 0f), new Vector3(h, h, 0f), new Vector3(h, -h, 0f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
        }
        static Matrix4x4 At(float far)
        {
            var t = cam.transform; float high = 2.1f * far * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return Matrix4x4.TRS(t.position + t.forward * far, t.rotation, new Vector3(high * cam.aspect, high, 1f));
        }

        static void Before(Camera c)
        {
            if (c != cam || failed) return;
            try
            {
                if (green == null) { green = Plain("heat world", BlendMode.DstColor, BlendMode.Zero, CompareFunction.Always, 1f, 1f); sky = Plain("heat sky", BlendMode.DstColor, BlendMode.Zero, CompareFunction.LessEqual, M.Sky, 1f); sky.SetInt("_Cull", (int)CullMode.Off); }
                if (Time.time >= nextLook) { nextLook = Time.time + 0.5f; Look(); }
                gray = white && Drain(false); float world = night ? M.WorldNight : gray ? M.WorldGray : M.World; sky.SetColor("_Color", Light(M.Sky, 1f));
                draw.Clear(); draw.DrawMesh(Pane(), At(cam.farClipPlane * 0.985f), sky, 0, 0);
                // Night: a factor above 1 doesn't survive every picture format, so what is over it is added once more (times itself plus one).
                green.SetColor("_Color", Light(Mathf.Min(1f, world), 1f)); draw.DrawMesh(Pane(), At(cam.nearClipPlane * 1.5f), green, 0, 0);
                if (world > 1f) { if (lift == null) lift = Plain("heat night", BlendMode.DstColor, BlendMode.One, CompareFunction.Always, 1f, 1f); lift.SetColor("_Color", Light(Mathf.Min(1f, world - 1f), 1f)); draw.DrawMesh(Pane(), At(cam.nearClipPlane * 1.5f), lift, 0, 0); }
                foreach (var w in warm)
                {
                    if (w.R == null || !w.R.enabled || !w.R.gameObject.activeInHierarchy || !w.R.isVisible) continue;
                    var m = Heat(M.Warm(w.Heat, gray, night)); for (int i = 0; i < w.Pieces; i++) draw.DrawRenderer(w.R, m, i, 0);
                }
            }
            catch (Exception e) { Fail(e); }
        }
        static Material lift;

        // ---- the color of the whole picture. The game's settings for it are in a library we don't build against, so they are reached by name.
        const float NoColor = -100f; static object saturation; static FieldInfo value, used; static float was; static bool wasUsed, colorTold;
        // back: as the game had it. Else without color; false = not possible here. Each time anew: the game changes the settings with a new match.
        static bool Drain(bool back)
        {
            try
            {
                var now = back ? null : Saturation();
                if (saturation != null && saturation != now) { value.SetValue(saturation, was); used.SetValue(saturation, wasUsed); saturation = null; }
                if (now == null) return false;
                if (saturation == null) { value = AccessTools.Field(now.GetType(), "value"); used = AccessTools.Field(now.GetType(), "overrideState"); was = (float)value.GetValue(now); wasUsed = (bool)used.GetValue(now); saturation = now; }
                if ((float)value.GetValue(now) != NoColor) { value.SetValue(now, NoColor); used.SetValue(now, true); }
                return true;
            }
            catch (Exception e) { saturation = null; if (!colorTold) { colorTold = true; Plugin.Log.LogWarning("[Heat] no black and white: " + e.Message); } return false; }
        }
        static object Saturation()
        {
            var all = PostProcessingManager.instance; if (colorTold || all == null || !all.enabled) return null; var last = all.GetComponent<Camera>(); if (last == null || !last.enabled) return null;
            var volume = AccessTools.Field(typeof(PostProcessingManager), "globalVolume").GetValue(all); var profile = AccessTools.Property(volume.GetType(), "profile").GetValue(volume, null);
            foreach (var s in (System.Collections.IEnumerable)AccessTools.Field(profile.GetType(), "settings").GetValue(profile)) if (s.GetType().Name == "ColorGrading") return (bool)AccessTools.Field(s.GetType(), "active").GetValue(s) ? AccessTools.Field(s.GetType(), "saturation").GetValue(s) : null;
            return null;
        }

        // What is warm, twice a second: everybody but you, and every vehicle by what it is doing.
        static void Look()
        {
            warm.Clear(); var all = ActorManager.instance; if (all == null) return; var me = LocalPlayer.actor;
            foreach (var a in all.actors)
            {
                if (a == null || a == me || a.animator == null) continue;
                foreach (var r in a.animator.GetComponentsInChildren<SkinnedMeshRenderer>()) Add(r, M.Body);
                if (a.skinnedRendererRagdoll != null) Add(a.skinnedRendererRagdoll, M.Body);
                if (a.accessoryRenderer != null) foreach (var r in a.accessoryRenderer) if (!(r is SkinnedMeshRenderer)) Add(r, M.Body);
            }
            foreach (var v in all.vehicles)
            {
                if (v == null) continue; float h = M.Warmth(v.IsEmpty(), v.burning || v.dead);
                foreach (var r in v.GetComponentsInChildren<Renderer>()) if (r is MeshRenderer || r is SkinnedMeshRenderer && r.GetComponentInParent<Actor>() == null) Add(r, h);
            }
        }

        static void Add(Renderer r, float heat)
        {
            if (r == null) return; var s = r as SkinnedMeshRenderer; var f = s == null ? r.GetComponent<MeshFilter>() : null; var mesh = s != null ? s.sharedMesh : f != null ? f.sharedMesh : null;
            var m = r.sharedMaterial; if (mesh == null || m == null || m.renderQueue > (int)RenderQueue.GeometryLast) return;      // not its glass or markers
            warm.Add(new Warm { R = r, Pieces = mesh.subMeshCount, Heat = heat });
        }
    }
}
