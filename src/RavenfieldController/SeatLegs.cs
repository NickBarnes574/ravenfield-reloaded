// The game's sitting soldier has his lower legs straight down, as on a chair. On a bench close to the floor his feet would go through it, so there he lifts his knees a little and stretches his legs forward until his feet
// stand on the floor (`Floor` of the vehicle). Every frame, after the animation; the size he has under a low roof (SeatRoom.cs) is in the bones already.
using UnityEngine;

namespace RavenfieldController
{
    internal class SeatLegs : MonoBehaviour
    {
        const float Near = 80f, Settle = .5f;      // further away nobody sees his feet; how long he takes to sit down
        static readonly HumanBodyBones[] order = { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
        Seat[] seats; Transform body; float[] floor; Actor[] who; float[] since; Transform[][] bone;

        internal static void For(Vehicle v, Transform body, VehicleSpec s)
        {
            if (body == null || s.Floor <= 0f) return; var r = v.gameObject.AddComponent<SeatLegs>(); int n = v.seats.Count; r.body = body;  r.seats = v.seats.ToArray(); r.floor = new float[n]; for (int i = 0; i < n; i++) { int place = s.Manned ? i - (i > 0 ? 1 : 0) : i; r.floor[i] = s.Seats != null && place < s.Seats.Length ? s.FloorOf(place) : s.Floor; } r.who = new Actor[n]; r.since = new float[n]; r.bone = new Transform[n][];
        }

        void LateUpdate()
        {
            if (seats == null) return; var eye = Camera.main; if (eye != null && (eye.transform.position - body.position).sqrMagnitude > Near * Near) return;
            for (int i = 0; i < seats.Length; i++)
            {
                var x = seats[i]; if (x == null || x.animation != Seat.SitAnimation.Chair) continue; var a = x.IsOccupied() ? x.occupant : null; if (!ReferenceEquals(a, who[i])) Change(i, a);
                if (a == null || bone[i] == null || a.dead || Time.time - since[i] < Settle) continue; Leg(x.transform, bone[i], 0, floor[i]); Leg(x.transform, bone[i], 3, floor[i]);
            }
        }
        void Change(int i, Actor a)
        {
            who[i] = a; since[i] = Time.time; bone[i] = null; if (a == null || a.animator == null || !a.animator.isHuman) return;
            var b = new Transform[order.Length]; for (int k = 0; k < b.Length; k++) { b[k] = a.animator.GetBoneTransform(order[k]); if (b[k] == null) return; } bone[i] = b;
        }
        void Leg(Transform seat, Transform[] b, int k, float floor)
        {
            Transform hip = b[k], knee = b[k + 1], foot = b[k + 2]; Vector3 up = body.up, ahead = seat.forward, side = seat.right, thigh = knee.position - hip.position, shin = foot.position - knee.position; float t = thigh.magnitude, l = shin.magnitude; if (t < .1f || l < .1f) return;
            float rise, swing; if (!VehicleSpec.Legs(body.InverseTransformPoint(hip.position).y, t, l, floor, out rise, out swing)) return; var stands = foot.rotation;
            float wide = Mathf.Clamp(Vector3.Dot(thigh, side) / t, -.3f, .3f); var to = (ahead * Mathf.Cos(rise) + up * Mathf.Sin(rise)) * Mathf.Sqrt(1f - wide * wide) + side * wide; hip.rotation = Quaternion.FromToRotation(thigh, to) * hip.rotation;
            to = ahead * Mathf.Sin(swing) - up * Mathf.Cos(swing); knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, to) * knee.rotation; foot.rotation = stands;      // the sole stays flat
        }
    }
}
