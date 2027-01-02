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
        static GameObject root, model; static Transform holder; static Camera cam; static RenderTexture rt; static Entry shown; internal static string Note = "";      // how the last model was laid down, for tools/loadout_lab
        static readonly HashSet<Entry> flat = new HashSet<Entry>();               // could not be shown, don't try again
        static Vector3 size; static float yaw = Yaw, pitch = Pitch, yawWanted = Yaw, pitchWanted = Pitch, zoom = 1f, zoomNow = 1f;

        static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("RF Weapon Stand"); root.transform.position = Home; shown = null; model = null; flat.Clear();      // a scene object: gone with the match
            holder = new GameObject("Weapon").transform; holder.SetParent(root.transform, false);
            cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false); cam.enabled = false;
            cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = StageLight.Backdrop; cam.fieldOfView = FieldOfView; cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f; cam.allowHDR = false; cam.allowMSAA = true;
            cam.gameObject.AddComponent<StageLight>().Studio(0.75f);
        }

        public static bool Can(Entry e) { return e != null && e.prefab != null && MatchPreviewRig.Usable && !flat.Contains(e) && !Gadgets.Is(e); }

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
                if (Binoculars.Is(e)) Binoculars.Reskin(copy.transform); if (Javelin.Is(e)) Javelin.Reskin(copy.transform); if (Stinger.Is(e)) Stinger.Reskin(copy.transform); if (Grenades.Is(e)) Grenades.Reskin(copy.transform, e); SquadKit.Reskin(copy.transform, e); Flashbang.Reskin(copy.transform, e); Grapnel.Reskin(copy.transform, e);
                var w = copy.GetComponent<Weapon>(); var body = w != null ? w.thirdPersonTransform : null; if (body == null) return null;
                // Which way it points: the muzzle, read as the game does for the gun in your soldier's hands (slants under 0.4 don't count).
                var fwd = Vector3.forward; var muzzle = w.configuration.muzzles != null ? w.configuration.muzzles.FirstOrDefault(m => m != null) : null;
                if (muzzle != null) { var f = copy.transform.InverseTransformDirection(muzzle.forward); for (int i = 0; i < 3; i++) if (Mathf.Abs(f[i]) < 0.4f) f[i] = 0f; if (f.sqrMagnitude > 0.1f) fwd = f; }
                // Its own third-person muzzle: the model others see is made apart from yours and can lie any way in the prefab. Then it is
                // laid down the way a soldier holds it (Held).
                var others = w.configuration.optionalThirdPersonMuzzles; bool apart = others != null && others.Any(m => m != null && m.IsChildOf(body));
                var held = w.thirdPersonRotation; var second = apart ? null : Second(copy.transform, body, w.configuration.muzzles); bool guns = e.slot == WeaponManager.WeaponSlot.Primary || e.slot == WeaponManager.WeaponSlot.Secondary;
                var hidden = new HashSet<GameObject>((w.cullInThirdPerson ?? new GameObject[0]).Where(g => g != null));
                foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    bool keep = r is MeshRenderer || r is SkinnedMeshRenderer, inside = false;
                    for (var t = r.transform; t != null && t != copy.transform; t = t.parent) { if (hidden.Contains(t.gameObject)) keep = false; if (t == body || second != null && t == second) inside = true; }
                    if (!keep || !inside) r.enabled = false;
                }
                if (MatchPreviewRig.Strip(copy) > 0) return null;
                foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                for (var t = body; t != null && t != copy.transform; t = t.parent) t.gameObject.SetActive(true);
                if (apart) Held(copy.transform, body, held); else copy.transform.localRotation = Quaternion.FromToRotation(fwd, Vector3.forward);
                copy.SetActive(true);
                Bounds b; if (!Box(copy, out b)) return null;
                // Some Workshop guns have a muzzle that points elsewhere and would stand on end or face the wrong way. Then the shape
                // decides: the longest side lies along the barrel with the muzzle in front, and the barrel sits above the middle. Without
                // a muzzle on the gun: as a soldier holds it.
                Note = "box before " + b.size.ToString("F2") + ", points " + fwd.ToString("F2") + (apart ? ", as held" : "") + (second != null ? ", second gun " + second.name : "");
                if (guns && !apart)
                {
                    var room = b; room.Expand(Longest(b.size) * 0.5f); bool there = muzzle != null && room.Contains(muzzle.position); var at = there ? muzzle.position - b.center : Vector3.zero;
                    if (b.size.y > b.size.z * 1.2f || at.z < -0.2f * b.size.z)
                    {
                        Plugin.Log.LogInfo("[Loadout] model of " + e.name + " turned: size " + b.size.ToString("F2") + ", muzzle " + (there ? at.ToString("F2") : "none"));
                        if (there)
                        {
                            int along = b.size.y > b.size.z ? (b.size.y > b.size.x ? 1 : 0) : b.size.z > b.size.x ? 2 : 0, one = (along + 1) % 3, two = (along + 2) % 3, high = b.size[one] > b.size[two] ? one : two;
                            var ahead = Vector3.zero; ahead[along] = at[along] < 0f ? -1f : 1f; var top = Vector3.zero; top[high] = at[high] < 0f ? -1f : 1f;
                            copy.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(ahead, top)) * copy.transform.rotation;
                        }
                        else Held(copy.transform, body, held);
                        if (!Box(copy, out b)) return null;
                    }
                }
                Note += ", box after " + b.size.ToString("F2");
                float longest = Mathf.Max(b.size.x, b.size.y, b.size.z); if (longest < 0.001f) return null;
                copy.transform.localScale *= 1f / longest; if (!Box(copy, out b)) return null;
                copy.transform.position += holder.position - b.center; size = b.size; good = true; return copy;
            }
            finally { if (!good && copy != null) UnityEngine.Object.DestroyImmediate(copy); }
        }

        // As a soldier holds it: the game (Actor.SpawnWeapon) gives the model thirdPersonRotation in place of its own rotation, and in the
        // hand a gun then points along -x with its top along z. On the stand that is z and y.
        static void Held(Transform copy, Transform body, Vector3 held)
        {
            body.SetParent(copy, false); body.localEulerAngles = held; copy.localRotation = Quaternion.Inverse(Quaternion.LookRotation(Vector3.left, Vector3.forward));
        }

        // The other gun of a pair: other players only ever see the one in the body, but a second muzzle sits on a gun beside it, about as
        // detailed as the first.
        static Transform Second(Transform top, Transform body, Transform[] muzzles)
        {
            if (muzzles == null || body.parent == null || !muzzles.Any(m => m != null && m.IsChildOf(body))) return null;
            foreach (var m in muzzles)
            {
                if (m == null || m.IsChildOf(body)) continue;
                var t = m; while (t != null && t != top && t.parent != body.parent) t = t.parent;
                if (t != null && t != top && Points(t) * 2 > Points(body)) return t;
            }
            return null;
        }
        static int Points(Transform t) { return t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Select(f => f.sharedMesh.vertexCount).DefaultIfEmpty(0).Max(); }

        // The room the weapon takes. Starts at its most detailed piece and takes in what touches it; loose pieces (spare rounds, light
        // cones, markers far off) are switched off, or the weapon would be tiny and off center.
        class Piece { public Renderer R; public Bounds B; public int Detail; }
        static bool Box(GameObject g, out Bounds b)
        {
            b = new Bounds(); var all = new List<Piece>(); var baked = new Mesh();
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                var skin = r as SkinnedMeshRenderer; var f = r.GetComponent<MeshFilter>(); var mesh = skin != null ? skin.sharedMesh : f != null ? f.sharedMesh : null;
                if (mesh == null || mesh.vertexCount == 0) { r.enabled = false; continue; }
                var box = r.bounds;
                if (skin != null) { skin.BakeMesh(baked); baked.RecalculateBounds(); box = World(baked.bounds, Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one)); }      // its own bounds are a rough guess
                var m = r.sharedMaterial; bool glass = m == null || m.renderQueue >= 2900; all.Add(new Piece { R = r, B = box, Detail = glass ? 0 : mesh.vertexCount });
            }
            UnityEngine.Object.Destroy(baked); if (all.Count == 0) return false;
            var core = all.OrderByDescending(p => p.Detail).First(); b = core.B; all.Remove(core); bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var p in all.ToList())
                {
                    float size = Longest(b.size); var near = b; near.Expand(size * 0.12f);
                    bool twin = p.Detail > core.Detail / 2 && (p.B.center - b.center).magnitude < size * 1.5f;      // a pair of pistols
                    if (!twin && !near.Intersects(p.B) || p.Detail < 100 && Longest(p.B.size) > size * 2f) continue;
                    if (p.Detail > 0) b.Encapsulate(p.B); all.Remove(p); grew = true;
                }
            }
            foreach (var p in all) p.R.enabled = false;
            return true;
        }
        static float Longest(Vector3 v) { return Mathf.Max(v.x, v.y, v.z); }
        static Bounds World(Bounds b, Matrix4x4 m)
        {
            var o = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++) o.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return o;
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
