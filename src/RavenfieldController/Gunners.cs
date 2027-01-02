// The soldier behind one of our mounted guns, every frame after the animation (GunnerModel.cs says what changes). Only the picture: aim, rounds and the AI stay the game's.
using UnityEngine;

namespace RavenfieldController
{
    internal class Gunners
    {
        const float Near = 80f, Settle = .5f;      // further away nobody sees his hands; until then SoldierMoves lets go of him
        readonly GunnerState state = new GunnerState(); readonly Q4[] r = new Q4[SoldierMotion.Bones]; readonly V3[] p = new V3[SoldierMotion.Bones];
        Actor who; float since; Transform[] bone; V3[] arm; bool wrote; Vector3 hipsAt; Quaternion[] set = new Quaternion[SoldierMotion.Bones];

        static V3 To(Vector3 v) { return new V3(v.x, v.y, v.z); }
        static Vector3 To(V3 v) { return new Vector3(v.X, v.Y, v.Z); }
        static Q4 To(Quaternion q) { return new Q4(q.x, q.y, q.z, q.w); }
        static Quaternion To(Q4 q) { return new Quaternion(q.X, q.Y, q.Z, q.W); }

        // After the gun has put the two hand points where they belong in this frame.
        internal void Tick(Seat seat)
        {
            var a = seat != null && seat.IsOccupied() ? seat.occupant : null;
            if (!ReferenceEquals(a, who)) { who = a; since = Time.time; bone = null; wrote = false; state.Began = false; if (a != null && a.animator != null && a.animator.isHuman && !SoldierMoves.Skeleton(a, out bone, out arm)) bone = null; }
            if (a == null || bone == null || a.dead || Time.time - since < Settle || seat.animation != Seat.SitAnimation.Standing || seat.handTargetL == null || seat.handTargetR == null) return;
            var eye = Camera.main; if (a.skinnedRenderer == null || !a.skinnedRenderer.isVisible || eye != null && (eye.transform.position - bone[0].position).sqrMagnitude > Near * Near) { state.Began = false; return; }
            if (wrote && Ours()) return;      // the animator skipped him: this is still our own pose
            var root = a.animator.transform; var turn = Quaternion.Inverse(root.rotation); var at = root.position;
            for (int i = 0; i < r.Length; i++) r[i] = To(turn * bone[i].rotation);
            var hips = To(turn * (bone[0].position - at)); GunnerModel.Pose(state, Time.deltaTime, To(turn * (seat.handTargetR.position - at)), To(turn * (seat.handTargetL.position - at)), ref hips, r, arm, p);
            bone[0].position = at + root.rotation * To(hips); for (int i = 1; i < r.Length; i++) { bone[i].localRotation = To(r[SoldierMotion.Parent[i]].Back * r[i]); set[i] = bone[i].localRotation; }
            hipsAt = bone[0].localPosition; wrote = true;
        }
        static readonly int[] told = { SoldierMotion.Chest, SoldierMotion.HandR - 1, SoldierMotion.HandL - 1 };
        bool Ours() { if (!bone[0].localPosition.Equals(hipsAt)) return false; foreach (int i in told) if (!bone[i].localRotation.Equals(set[i])) return false; return true; }
    }
}
