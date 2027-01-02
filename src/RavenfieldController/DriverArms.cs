// The player's own arms on the steering wheel (or the handlebar) of our cars, in first person: the game leaves only his shadow there. They are the arms of the soldier he is, whose hands the game already holds on the wheel;
// the rest of him stays hidden. docs/VEHICLES.md, "Hands on the wheel".
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal class DriverArms : MonoBehaviour
    {
        static readonly Dictionary<Mesh, Mesh> cut = new Dictionary<Mesh, Mesh>();      // a soldier's model -> its arms; null = none to be had
        Vehicle v; Actor who; SkinnedMeshRenderer arms; Mesh of; AnimatorCullingMode mode; bool failed;

        internal static void For(Vehicle v, VehicleSpec s) { if (s.Car) v.gameObject.AddComponent<DriverArms>().v = v; }

        void LateUpdate()
        {
            if (failed) return;
            try
            {
                bool see = ClearGlass.LooksOut(v) && v.seats.Count > 0 && LocalPlayer.actor.seat == v.seats[0] && v.seats[0].handTargetL != null; if (!see) { Off(); return; }
                var a = LocalPlayer.actor; var body = a.skinnedRenderer; if (body == null || body.sharedMesh == null || a.animator == null) { Off(); return; }
                if (a != who || body.sharedMesh != of) { Off(); who = a; of = body.sharedMesh; Put(a, body); }
            }
            catch (Exception e) { failed = true; Off(); Plugin.Log.LogWarning("[Vehicles] no arms on the wheel: " + e); }
        }
        void OnDisable() { Off(); }
        void Off()
        {
            if (ReferenceEquals(who, null)) return; if (arms != null) Destroy(arms.gameObject); if (who != null && who.animator != null) who.animator.cullingMode = mode; arms = null; who = null; of = null;
        }
        void Put(Actor a, SkinnedMeshRenderer body)
        {
            mode = a.animator.cullingMode; var mesh = Arms(body, a.animator); if (mesh == null) return; a.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;      // most of him is not drawn: his arms have to move all the same
            var t = new GameObject("Reloaded driver arms") { layer = gameObject.layer }.transform; t.SetParent(body.transform, false); arms = t.gameObject.AddComponent<SkinnedMeshRenderer>();
            arms.sharedMesh = mesh; arms.bones = body.bones; arms.rootBone = body.rootBone; arms.sharedMaterials = body.sharedMaterials; arms.updateWhenOffscreen = true; arms.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;      // his shadow is there already
        }

        // No cuff past the wrist (`DriverView.Cuff`).
        static void Cuffs(Animator rig, Transform[] bones, Matrix4x4[] rest, BoneWeight[] w, Vector3[] v)
        {
            for (int side = 0; side < 2; side++)
            {
                int e = Array.IndexOf(bones, rig.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm)), h = Array.IndexOf(bones, rig.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand));
                if (e < 0 || h < 0 || e >= rest.Length || h >= rest.Length) continue; var elbow = rest[e].inverse.MultiplyPoint3x4(Vector3.zero); var wrist = rest[h].inverse.MultiplyPoint3x4(Vector3.zero); P3 a = new P3(elbow.x, elbow.y, elbow.z), b = new P3(wrist.x, wrist.y, wrist.z);
                for (int i = 0; i < v.Length; i++) { if (w[i].boneIndex0 != e || w[i].weight0 < .9f) continue; var p = DriverView.Cuff(new P3(v[i].x, v[i].y, v[i].z), a, b); v[i] = new Vector3(p.X, p.Y, p.Z); }
            }
        }

        // What hangs on the bones from the shoulders down.
        static Mesh Arms(SkinnedMeshRenderer body, Animator rig)
        {
            var from = body.sharedMesh; Mesh made; if (cut.TryGetValue(from, out made)) return made; cut[from] = null;
            Transform l = rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null, r = rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            if (!from.isReadable || l == null || r == null) { Plugin.Log.LogInfo("[Vehicles] no arms on the wheel for '" + from.name + "': " + (from.isReadable ? "no arm bones" : "its model can't be read")); return null; }
            var bones = body.bones; var arm = new bool[bones.Length]; for (int i = 0; i < arm.Length; i++) arm[i] = bones[i] != null && (bones[i].IsChildOf(l) || bones[i].IsChildOf(r));
            var w = from.boneWeights; var keep = new int[w.Length]; var v = from.vertices; if (w.Length != v.Length) return null; Cuffs(rig, bones, from.bindposes, w, v); var n = from.normals; var uv = from.uv;
            for (int i = 0; i < keep.Length; i++) { var q = w[i]; float on = (arm[q.boneIndex0] ? q.weight0 : 0f) + (arm[q.boneIndex1] ? q.weight1 : 0f) + (arm[q.boneIndex2] ? q.weight2 : 0f) + (arm[q.boneIndex3] ? q.weight3 : 0f); keep[i] = on > .5f ? 0 : -1; }
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var ws = new List<BoneWeight>(); var parts = new List<int[]>(); int total = 0;
            for (int i = 0; i < keep.Length; i++) if (keep[i] == 0) { keep[i] = vs.Count; vs.Add(v[i]); if (n.Length == v.Length) ns.Add(n[i]); if (uv.Length == v.Length) us.Add(uv[i]); ws.Add(w[i]); }
            for (int k = 0; k < from.subMeshCount; k++)
            {
                var t = from.GetTriangles(k); var o = new List<int>(); for (int i = 0; i + 2 < t.Length; i += 3) if (keep[t[i]] >= 0 && keep[t[i + 1]] >= 0 && keep[t[i + 2]] >= 0) { o.Add(keep[t[i]]); o.Add(keep[t[i + 1]]); o.Add(keep[t[i + 2]]); } parts.Add(o.ToArray()); total += o.Count / 3;
            }
            if (total == 0) return null;
            made = new Mesh { name = "Reloaded arms of " + from.name, indexFormat = vs.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; made.SetVertices(vs); if (ns.Count > 0) made.SetNormals(ns); if (us.Count > 0) made.SetUVs(0, us);
            made.boneWeights = ws.ToArray(); made.bindposes = from.bindposes; made.subMeshCount = parts.Count; for (int k = 0; k < parts.Count; k++) made.SetTriangles(parts[k], k, false); made.RecalculateBounds(); DontDestroyOnLoad(made);
            Plugin.Log.LogInfo("[Vehicles] arms on the wheel for '" + from.name + "', " + total + " triangles"); return cut[from] = made;
        }
    }
}
