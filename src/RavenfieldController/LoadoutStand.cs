// The other weapons on the loadout screen (Nick, 29 Dec 2026): any weapon of the game or the Workshop as a turning 3D model,
// so it looks like the gun with parts (GunStage in GunScreen.cs). The model is the one other players see you carry: a copy of
// the prefab with only its meshes left (MatchPreviewRig.Strip), turned so the muzzle points right and scaled to one size.
// A weapon that can't be shown that way (no such model, or something on it won't come off) keeps its flat picture.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class LoadoutStand
    {
        const int Layer = MatchPreviewRig.Layer;
        const float FieldOfView = 26f, Yaw = -28f, Pitch = 8f, Margin = 1.12f;     // as GunStage
        static readonly Vector3 Home = new Vector3(800f, 9000f, 0f);
        static GameObject root, model; static Transform holder; static Camera cam; static RenderTexture rt; static Entry shown;
        static readonly HashSet<Entry> flat = new HashSet<Entry>();               // could not be shown, don't try again
        static Vector3 size; static float yaw = Yaw, pitch = Pitch, yawWanted = Yaw, pitchWanted = Pitch, zoom = 1f, zoomNow = 1f;

        static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("RF Weapon Stand"); root.transform.position = Home; shown = null; model = null; flat.Clear();      // a scene object: gone with the match
            holder = new GameObject("Weapon").transform; holder.SetParent(root.transform, false);
            cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false); cam.enabled = false;
            cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Theme.Thumbnail; cam.fieldOfView = FieldOfView; cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f; cam.allowHDR = false; cam.allowMSAA = true;
            cam.gameObject.AddComponent<StageLight>().Studio();
        }

        public static bool Can(Entry e) { return e != null && e.prefab != null && MatchPreviewRig.Usable && !flat.Contains(e); }

        // False = show the flat picture.
        public static bool Show(Entry e)
        {
            Ensure(); if (!Can(e)) { Close(); return false; }
            if (e != shown || model == null)
            {
                if (model != null) { model.SetActive(false); UnityEngine.Object.Destroy(model); model = null; } shown = null;
                try { model = Make(e); } catch (Exception x) { Plugin.Log.LogWarning("[Loadout] model of " + e.name + ": " + x.Message); }
                if (model == null) { flat.Add(e); Close(); return false; }
                shown = e; yaw = yawWanted = Yaw; pitch = pitchWanted = Pitch; zoom = zoomNow = 1f;
            }
            cam.enabled = true; return true;
        }
        public static void Close() { if (cam != null) cam.enabled = false; }

        static GameObject Make(Entry e)
        {
            GameObject copy = null; bool was = e.prefab.activeSelf, good = false;
            try
            {
                e.prefab.SetActive(false);
                try { copy = UnityEngine.Object.Instantiate(e.prefab, holder); } finally { e.prefab.SetActive(was); }
                copy.name = "RF " + e.name; copy.transform.localPosition = Vector3.zero; copy.transform.localRotation = Quaternion.identity;
                var w = copy.GetComponent<Weapon>(); var body = w != null ? w.thirdPersonTransform : null; if (body == null) return null;
                // Which way it points: the muzzle, read as the game does for the gun in your soldier's hands (slants under 0.4 don't count).
                var fwd = Vector3.forward; var muzzle = w.configuration.muzzles != null ? w.configuration.muzzles.FirstOrDefault(m => m != null) : null;
                if (muzzle != null) { var f = copy.transform.InverseTransformDirection(muzzle.forward); for (int i = 0; i < 3; i++) if (Mathf.Abs(f[i]) < 0.4f) f[i] = 0f; if (f.sqrMagnitude > 0.1f) fwd = f; }
                var hidden = new HashSet<GameObject>((w.cullInThirdPerson ?? new GameObject[0]).Where(g => g != null));
                foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    bool keep = r is MeshRenderer || r is SkinnedMeshRenderer, inside = false;
                    for (var t = r.transform; t != null && t != copy.transform; t = t.parent) { if (hidden.Contains(t.gameObject)) keep = false; if (t == body) inside = true; }
                    if (!keep || !inside) r.enabled = false;
                }
                if (MatchPreviewRig.Strip(copy) > 0) return null;
                foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                for (var t = body; t != null && t != copy.transform; t = t.parent) t.gameObject.SetActive(true);
                copy.transform.localRotation = Quaternion.FromToRotation(fwd, Vector3.forward); copy.SetActive(true);
                Bounds b; if (!Box(copy, out b)) return null;
                float longest = Mathf.Max(b.size.x, b.size.y, b.size.z); if (longest < 0.001f) return null;
                copy.transform.localScale *= 1f / longest; if (!Box(copy, out b)) return null;
                copy.transform.position += holder.position - b.center; size = b.size; good = true; return copy;
            }
            finally { if (!good && copy != null) UnityEngine.Object.DestroyImmediate(copy); }
        }

        static bool Box(GameObject g, out Bounds b)
        {
            b = new Bounds(); bool any = false;
            foreach (var r in g.GetComponentsInChildren<Renderer>()) { if (!r.enabled) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return any;
        }

        public static void Turn(float dx, float dy) { yawWanted += dx; pitchWanted = Mathf.Clamp(pitchWanted + dy, -70f, 80f); }
        public static void Zoom(float d) { zoom = Mathf.Clamp(zoom * Mathf.Exp(-d), 0.45f, 1.5f); }

        public static void Tick(RawImage on)
        {
            if (cam == null || !cam.enabled) return;
            var r = on.rectTransform.rect; float s = on.canvas != null ? on.canvas.scaleFactor : 1f; int w = Mathf.Clamp((int)(r.width * s), 64, 2560), h = Mathf.Clamp((int)(r.height * s), 64, 1440);
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            }
            if (cam.targetTexture != rt) cam.targetTexture = rt; if (on.texture != rt) on.texture = rt;
            float k = Kit.Animations ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 9f) : 1f;
            yaw = Mathf.Lerp(yaw, yawWanted, k); pitch = Mathf.Lerp(pitch, pitchWanted, k); zoomNow = Mathf.Lerp(zoomNow, zoom, k);
            // Far enough for the length across the picture and the height up it, whichever needs more, and out of the model itself.
            float up = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad), wide = up * w / h;
            float far = Mathf.Max(Mathf.Max(size.z, size.x) * 0.5f / wide, size.y * 0.5f / up) * Margin + Mathf.Max(size.x, 0.1f);
            var dir = Quaternion.Euler(pitch, -90f + yaw, 0f); cam.transform.localPosition = -(dir * Vector3.forward) * far * zoomNow; cam.transform.localRotation = dir;
        }
    }
}
