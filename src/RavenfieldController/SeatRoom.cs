// The game's soldiers sit about 1.05 m tall over their seat, more than there is under most roofs: in the first run of the Humvee their helmets came out through it (2 Jan 2027).
// Whoever sits under a roof of one of our vehicles gets just as much smaller as it takes, a few percent, until he gets out. Measured on him, so it fits any soldier; the roof comes from the vehicle's boxes.
using UnityEngine;

namespace RavenfieldController
{
    internal class SeatRoom : MonoBehaviour
    {
        const float Helmet = .25f, Settle = .5f, Every = .25f;      // how far a helmet goes up over the head's joint; how long he takes to sit down; how often we look
        Seat[] seats; float[] roof, since, size; Actor[] who; Transform[] hips, heads; Vector3[] full; bool[] told; Transform body; float next;

        internal static void For(Vehicle v, Transform body, VehicleSpec s)
        {
            if (body == null || s.Boxes == null) return; int n = v.seats.Count; var roof = new float[n]; bool any = false;
            for (int i = 0; i < n; i++) { var x = v.seats[i]; roof[i] = -1f; if (x == null || x.animation != Seat.SitAnimation.Chair) continue; var p = body.InverseTransformPoint(x.transform.position); roof[i] = s.RoofOver(new P3(p.x, p.y, p.z)); any |= roof[i] > 0f; }      // who stands at a gun looks out of his hatch
            if (!any) return; var r = v.gameObject.AddComponent<SeatRoom>(); r.body = body; r.seats = v.seats.ToArray(); r.roof = roof; r.since = new float[n]; r.size = new float[n]; r.who = new Actor[n]; r.hips = new Transform[n]; r.heads = new Transform[n]; r.full = new Vector3[n]; r.told = new bool[n];
        }

        void Update()
        {
            if (seats == null || Time.time < next) return; next = Time.time + Every;
            for (int i = 0; i < seats.Length; i++)
            {
                if (roof[i] <= 0f || seats[i] == null) continue; var a = seats[i].IsOccupied() ? seats[i].occupant : null; if (!ReferenceEquals(a, who[i])) Change(i, a);
                if (a == null || hips[i] == null || heads[i] == null || Time.time - since[i] < Settle) continue;
                float low = body.InverseTransformPoint(hips[i].position).y, long_ = (body.InverseTransformPoint(heads[i].position).y - low) / size[i]; if (long_ < .4f || long_ > 1.1f) continue;      // not sitting yet
                float to = VehicleSpec.Shrink(low, long_ + Helmet, roof[i]); if (to < size[i] + .03f && to > size[i] - .01f) continue; size[i] = to; hips[i].localScale = full[i] * to;
                if (!told[i]) { told[i] = true; Plugin.Log.LogInfo("[Vehicles] " + name + " seat " + i + ": helmet at " + (low + long_ + Helmet).ToString("0.00") + " m, roof at " + roof[i].ToString("0.00") + " m, soldier at " + (to * 100f).ToString("0") + " %"); }
            }
        }
        void Change(int i, Actor a)
        {
            Free(i); who[i] = a; since[i] = Time.time; size[i] = 1f; if (a == null || a.animator == null || !a.animator.isHuman) return;
            hips[i] = a.animator.GetBoneTransform(HumanBodyBones.Hips); heads[i] = a.animator.GetBoneTransform(HumanBodyBones.Head); if (hips[i] != null) full[i] = hips[i].localScale;
        }
        void Free(int i) { if (hips[i] != null && size[i] != 1f) hips[i].localScale = full[i]; hips[i] = heads[i] = null; }
        void OnDestroy() { if (seats != null) for (int i = 0; i < seats.Length; i++) Free(i); }
    }
}
