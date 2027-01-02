// The game's soldiers sit about 1.05 m tall over their seat, more than there is under most roofs: in the first run of the Humvee their helmets came out through it (2 Jan 2027).
// Whoever sits under a roof of one of our vehicles gets just as much smaller as it takes, a few percent, until he gets out. Measured on him, so it fits any soldier; the roof comes from the vehicle's boxes.
using UnityEngine;

namespace RavenfieldController
{
    internal class SeatRoom : MonoBehaviour
    {
        const float Helmet = .25f, Settle = .5f, Every = .25f;      // how far a helmet goes up over the head's joint; how long he takes to sit down; how often we look
        Seat[] seats; float[] roof, since, size; Actor[] who; Transform[] hips, heads; Vector3[] full; bool[] told; Transform body; float next; float[] helmet; bool real;

        internal static void For(Vehicle v, Transform body, VehicleSpec s)
        {
            if (body == null || s.Boxes == null) return; int n = v.seats.Count; var roof = new float[n]; bool any = false;
            for (int i = 0; i < n; i++) { var x = v.seats[i]; roof[i] = -1f; if (x == null || x.animation != Seat.SitAnimation.Chair) continue; var p = body.InverseTransformPoint(x.transform.position); roof[i] = s.RoofOver(new P3(p.x, p.y, p.z)); any |= roof[i] > 0f; }      // who stands at a gun looks out of his hatch
            if (!any) return; var r = v.gameObject.AddComponent<SeatRoom>(); r.body = body; r.seats = v.seats.ToArray(); r.roof = roof; r.since = new float[n]; r.size = new float[n]; r.who = new Actor[n]; r.hips = new Transform[n]; r.heads = new Transform[n]; r.full = new Vector3[n]; r.told = new bool[n]; r.helmet = new float[n]; r.real = s.Heli != null;
        }

        void Update()
        {
            if (seats == null || Time.time < next) return; next = Time.time + Every;
            for (int i = 0; i < seats.Length; i++)
            {
                if (roof[i] <= 0f || seats[i] == null) continue; var a = seats[i].IsOccupied() ? seats[i].occupant : null; if (!ReferenceEquals(a, who[i])) Change(i, a);
                if (a == null || hips[i] == null || heads[i] == null || Time.time - since[i] < Settle) continue;
                var on = OwnVehicles.BodyOf(seats[i].transform, body); float low = on.InverseTransformPoint(hips[i].position).y, long_ = (on.InverseTransformPoint(heads[i].position).y - low) / size[i]; if (long_ < .4f || long_ > 1.1f) continue;      // not sitting yet
                if (helmet[i] < 0f) helmet[i] = real ? Top(a, heads[i], size[i]) : Helmet;
                float to = VehicleSpec.Shrink(low, long_ + helmet[i], roof[i]); if (to < size[i] + .03f && to > size[i] - .01f) continue; size[i] = to; hips[i].localScale = full[i] * to;
                if (!told[i]) { told[i] = true; Plugin.Log.LogInfo("[Vehicles] " + name + " seat " + i + ": helmet at " + (low + long_ + helmet[i]).ToString("0.00") + " m (" + helmet[i].ToString("0.00") + " over the head's joint, which is " + (heads[i].position - seats[i].transform.position).magnitude.ToString("0.00") + " m from the seat and " + Vector3.Dot(heads[i].position - seats[i].transform.position, seats[i].transform.forward).ToString("0.00") + " m ahead of it), roof at " + roof[i].ToString("0.00") + " m, soldier at " + (to * 100f).ToString("0") + " %"); }
            }
        }
        void Change(int i, Actor a)
        {
            Free(i); who[i] = a; helmet[i] = -1f; since[i] = Time.time; size[i] = 1f; if (a == null || a.animator == null || !a.animator.isHuman) return;
            hips[i] = a.animator.GetBoneTransform(HumanBodyBones.Hips); heads[i] = a.animator.GetBoneTransform(HumanBodyBones.Head); if (hips[i] != null) full[i] = hips[i].localScale;
        }
        // How far what he wears on his head really goes up over its joint, at full size: glass shows what a metal roof hides. Looked at once for each man.
        float Top(Actor a, Transform head, float size)
        {
            float top = 0f; var at = body.InverseTransformPoint(head.position); var mesh = new Mesh();
            foreach (var r in a.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue; Vector3[] all; var skin = r as SkinnedMeshRenderer;
                if (skin != null) { if (skin.sharedMesh == null) continue; skin.BakeMesh(mesh, true); all = mesh.vertices; }
                else { var f = r.GetComponent<MeshFilter>(); if (!r.transform.IsChildOf(head) || f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue; all = f.sharedMesh.vertices; }
                var m = body.worldToLocalMatrix * r.transform.localToWorldMatrix; foreach (var q in all) { var p = m.MultiplyPoint3x4(q); float x = p.x - at.x, z = p.z - at.z; if (x * x + z * z < .18f * .18f) top = Mathf.Max(top, p.y - at.y); }
            }
            Destroy(mesh); return top <= 0f ? Helmet : Mathf.Clamp(top / size, Helmet, .42f);      // a rod or a lamp on top may stick out
        }
        void Free(int i) { if (hips[i] != null && size[i] != 1f) hips[i].localScale = full[i]; hips[i] = heads[i] = null; }
        void OnDestroy() { if (seats != null) for (int i = 0; i < seats.Length; i++) Free(i); }
    }
}
