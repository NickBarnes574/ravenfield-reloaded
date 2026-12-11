// Vehicle camera frame adapter (CAM-0): turns a vehicle's colliders and meshes into vehicle-local boxes for
// VehicleFrameModel, and caches the answer per vehicle definition (mod + prefab), so it is measured once, from the
// prefab, never per frame. Also writes the developer size report of every loaded vehicle (Debug.VehicleCameraReport).
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

namespace RavenfieldController
{
    internal static class VehicleFrame
    {
        static readonly Dictionary<string, FrameResult> cache = new Dictionary<string, FrameResult>();
        static readonly FrameResult none = new FrameResult();

        public static string KeyOf(Vehicle v)
        {
            if (v == null) return "?";
            GameObject prefab = null; ModInformation mod = null;
            try { if (v.vehicleInfo != null) { prefab = v.vehicleInfo.prefab; mod = v.vehicleInfo.sourceMod; } } catch { }
            return VehicleFrameModel.Key(ModId(mod), prefab != null ? prefab.name : v.gameObject.name);
        }

        static string ModId(ModInformation m)
        {
            if (m == null || m.isOfficialContent) return "";
            return !string.IsNullOrEmpty(m.directoryName) ? m.directoryName : m.title;
        }

        // The cached frame of this vehicle's definition (measured from its prefab when the game knows it).
        public static FrameResult Get(Vehicle v)
        {
            if (v == null) return none;
            string key = KeyOf(v);
            FrameResult r;
            if (cache.TryGetValue(key, out r)) return r;
            GameObject root = null;
            try { if (v.vehicleInfo != null && v.vehicleInfo.prefab != null) root = v.vehicleInfo.prefab; } catch { }
            try { r = Measure(root != null ? root : v.gameObject); }
            catch (System.Exception e) { r = new FrameResult(); r.Notes.Add("measure failed: " + e.Message); }
            cache[key] = r;
            return r;
        }

        public static FrameResult Measure(GameObject rootGo)
        {
            var root = rootGo.transform;
            Matrix4x4 toLocal = root.worldToLocalMatrix;
            var parts = new List<FramePart>();
            foreach (var col in rootGo.GetComponentsInChildren<Collider>(true))
            {
                Bounds lb;
                if (col == null || IsActor(col.transform) || !ColliderBounds(col, out lb)) continue;
                var p = new FramePart(FramePartKind.Collider, ToBox(toLocal * col.transform.localToWorldMatrix, lb));
                p.Trigger = col.isTrigger;
                Flag(ref p, col.transform, root, col.enabled);
                parts.Add(p);
            }
            foreach (var mf in rootGo.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null || IsActor(mf.transform)) continue;
                var mr = mf.GetComponent<Renderer>();
                var p = new FramePart(FramePartKind.Mesh, ToBox(toLocal * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds));
                Flag(ref p, mf.transform, root, mr != null && mr.enabled);
                parts.Add(p);
            }
            foreach (var sm in rootGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (sm == null || IsActor(sm.transform)) continue;
                var p = new FramePart(FramePartKind.Mesh, ToBox(toLocal * sm.transform.localToWorldMatrix, sm.localBounds));
                Flag(ref p, sm.transform, root, sm.enabled);
                parts.Add(p);
            }
            return VehicleFrameModel.Measure(parts);
        }

        static void Flag(ref FramePart p, Transform t, Transform root, bool enabled)
        {
            p.Disabled = !enabled;
            p.Hud = t.gameObject.layer == Seat.LAYER_HUD;
            for (var x = t; x != null; x = x.parent)
            {
                if (!x.gameObject.activeSelf) p.Disabled = true;
                if (x.GetComponent<Rotor>() != null) p.Rotor = true;
                if (x == root) break;
            }
        }

        static bool IsActor(Transform t) => t.GetComponentInParent<Actor>() != null;

        // Collider shape in its own space (works on prefabs too, where Collider.bounds is empty).
        static bool ColliderBounds(Collider c, out Bounds b)
        {
            b = default(Bounds);
            var box = c as BoxCollider; if (box != null) { b = new Bounds(box.center, box.size); return true; }
            var sph = c as SphereCollider; if (sph != null) { b = new Bounds(sph.center, Vector3.one * sph.radius * 2f); return true; }
            var cap = c as CapsuleCollider;
            if (cap != null)
            {
                var s = Vector3.one * cap.radius * 2f;
                s[Mathf.Clamp(cap.direction, 0, 2)] = Mathf.Max(cap.height, cap.radius * 2f);
                b = new Bounds(cap.center, s); return true;
            }
            var mc = c as MeshCollider; if (mc != null && mc.sharedMesh != null) { b = mc.sharedMesh.bounds; return true; }
            return false;
        }

        static Box3 ToBox(Matrix4x4 m, Bounds b)
        {
            Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), mx = -mn;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                var w = m.MultiplyPoint3x4(c);
                mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w);
            }
            return Box3.FromMinMax(mn.x, mn.y, mn.z, mx.x, mx.y, mx.z);
        }

        // World helpers for the cameras.
        public static Vector3 Centre(Vehicle v, FrameResult f) => v.transform.TransformPoint(new Vector3(f.Body.Cx, f.Body.Cy, f.Body.Cz));

        // Interpolated centre of mass: rigidbody.worldCenterOfMass follows the physics step, not the smoothed pose.
        // Adaptive framing (CAM-2): the automatic camera distance for this vehicle at this vertical FOV, before the
        // player's distance %. 0 = use the native camera (Native framing, or the vehicle couldn't be measured well).
        // Last result is kept for the F8 page and the [Cam] log.
        public static string LastFraming = "";
        public static float LastBaseline;
        public static float AdaptiveDistance(Vehicle v, FrameResult f, float vfov, out VehCategory cat, out CategoryProfile prof)
        {
            cat = CameraSettings.CategoryOf(v);
            prof = CameraModel.Profile(cat);
            if (!CameraModel.UseAdaptive(CameraSettings.Framing, f.Valid, f.Confidence))
            {
                LastBaseline = 0f;
                LastFraming = CameraSettings.Framing == CameraFraming.Native ? "Native (setting)" : "Native (fallback: " + (f.Valid ? "low confidence" : "not measured") + ")";
                return 0f;
            }
            float d = CameraModel.BaselineDistance(cat, f.Radius * Scale(v), vfov);
            LastBaseline = d;
            LastFraming = "Adaptive " + cat + " " + d.ToString("0.0") + " m @ " + vfov.ToString("0") + " deg";
            return d;
        }

        public static float Scale(Vehicle v)
        {
            Vector3 s = v.transform.lossyScale;
            return Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
        }

        public static Vector3 SmoothCom(Vehicle v) => v.rigidbody != null ? v.transform.TransformPoint(v.rigidbody.centerOfMass) : v.transform.position;

        // ---------- developer report ----------
        static bool reported;
        public static void TickReport(bool enabled)
        {
            if (reported || !enabled || ActorManager.instance == null || LocalPlayer.actor == null) return;
            reported = true;
            try { WriteReport(); } catch (System.Exception e) { Plugin.Log.LogWarning("[Cam] report failed: " + e.Message); }
        }

        static void WriteReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Ravenfield: Reloaded " + Plugin.Version + " vehicle camera report (CAM-0)");
            sb.AppendLine("key | name | type | body (w x h x l) | centre | confidence | source | used/dropped/skipped | seats | native 3rd-person cameras (distance from body centre, height above it) | notes");
            int n = 0;
            var seen = new HashSet<string>();
            var all = new List<GameObject>();
            try { if (ActorManager.instance.defaultVehiclePrefabs != null) all.AddRange(ActorManager.instance.defaultVehiclePrefabs); } catch { }
            try { if (ActorManager.instance.defaultTurretPrefabs != null) all.AddRange(ActorManager.instance.defaultTurretPrefabs); } catch { }
            try { all.AddRange(ModManager.AllVehiclePrefabs()); } catch { }
            try { all.AddRange(ModManager.AllTurretPrefabs()); } catch { }
            foreach (var go in all)
            {
                if (go == null) continue;
                var v = go.GetComponent<Vehicle>();
                if (v == null) continue;
                var vi = v.vehicleInfo;
                string key = VehicleFrameModel.Key(ModId(vi != null && vi.sourceMod != null ? vi.sourceMod : SafeMod(go)), go.name);
                if (!seen.Add(key)) continue;
                FrameResult f;
                if (!cache.TryGetValue(key, out f)) { f = Measure(go); cache[key] = f; }
                n++;
                sb.Append(key).Append(" | ").Append(v.name).Append(" | ").Append(v.GetType().Name).Append(" | ");
                sb.Append(f.Valid ? f.Body.ToString() : "-").Append(" | ");
                sb.Append(f.Valid ? f.Body.Cx.ToString("0.0") + "," + f.Body.Cy.ToString("0.0") + "," + f.Body.Cz.ToString("0.0") : "-").Append(" | ");
                sb.Append(f.Confidence.ToString("0.00")).Append(" | ").Append(f.Source).Append(" | ");
                sb.Append(f.Used + "/" + f.Dropped + "/" + f.Skipped).Append(" | ").Append(v.seats != null ? v.seats.Count : 0).Append(" | ");
                sb.Append(NativeThird(v, f)).Append(" | ").Append(string.Join("; ", f.Notes.ToArray())).AppendLine();
            }
            string path = Path.Combine(Paths.BepInExRootPath, "vehicle-camera-report.txt");
            File.WriteAllText(path, sb.ToString());
            Plugin.Log.LogInfo("[Cam] report: " + n + " vehicles -> " + path);
        }

        static ModInformation SafeMod(GameObject go) { try { return ModManager.GetVehiclePrefabSourceMod(go); } catch { return null; } }

        // Author's chase cameras, measured from the body centre: "seat: 9.5 m, +3.1 m".
        public static string NativeThird(Vehicle v, FrameResult f)
        {
            if (v.seats == null) return "-";
            var parts = new List<string>();
            var root = v.transform;
            var c = f.Valid ? new Vector3(f.Body.Cx, f.Body.Cy, f.Body.Cz) : Vector3.zero;
            for (int i = 0; i < v.seats.Count; i++)
            {
                var s = v.seats[i];
                if (s == null || s.thirdPersonCamera == null) continue;
                var p = root.InverseTransformPoint(s.thirdPersonCamera.transform.position) - c;
                parts.Add("s" + i + ": " + p.magnitude.ToString("0.0") + " m, " + (p.y >= 0 ? "+" : "") + p.y.ToString("0.0") + " m");
            }
            return parts.Count == 0 ? "none" : string.Join(", ", parts.ToArray());
        }
    }
}
