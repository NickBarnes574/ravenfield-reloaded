// The soldier behind one of our mounted guns, every frame after the animation (GunnerModel.cs says what changes). Only the picture: aim, rounds and the AI stay the game's.
using UnityEngine;

namespace RavenfieldController
{
    internal class Gunners
    {
        const float Near = 80f, Settle = .5f;      // further away nobody sees his hands; until then SoldierMoves lets go of him
        readonly GunnerState state = new GunnerState(); readonly Q4[] r = new Q4[SoldierMotion.Bones]; readonly V3[] p = new V3[SoldierMotion.Bones];
        Actor who; float since; Transform[] bone; V3[] arm; bool wrote, told; Vector3 hipsAt, hipsWere; readonly Quaternion[] set = new Quaternion[SoldierMotion.Bones], were = new Quaternion[SoldierMotion.Bones];
        static float lastL, lastR, leans, longL, longR; internal static string Last() { return "set to " + lastL.ToString("0.000") + " and " + lastR.ToString("0.000") + " m, lean " + leans.ToString("0.00") + ", arms " + longL.ToString("0.000") + " and " + longR.ToString("0.000"); }      // for the lab: what was left between hands and grips right after the last pose, and how he leaned

        static V3 To(Vector3 v) { return new V3(v.x, v.y, v.z); }
        static Vector3 To(V3 v) { return new Vector3(v.X, v.Y, v.Z); }
        static Q4 To(Quaternion q) { return new Q4(q.x, q.y, q.z, q.w); }
        static Quaternion To(Q4 q) { return new Quaternion(q.X, q.Y, q.Z, q.W); }

        // After the gun has put the two hand points where they belong in this frame.
        // workL, workR: 0 = that hand is on its grip, 1 = it is elsewhere in the reload.
        internal void Tick(Seat seat, float workL, float workR, float stoop)
        {
            var a = seat != null && seat.IsOccupied() ? seat.occupant : null;
            if (!ReferenceEquals(a, who)) { who = a; since = Time.time; bone = null; wrote = told = false; state.Began = false; if (a != null && a.animator != null && a.animator.isHuman && !SoldierMoves.Skeleton(a, out bone, out arm)) bone = null; }
            if (a == null || bone == null || a.dead || Time.time - since < Settle || seat.animation != Seat.SitAnimation.Standing || seat.handTargetL == null || seat.handTargetR == null) return;
            var eye = Camera.main; if (a.skinnedRenderer == null || !a.skinnedRenderer.isVisible || eye != null && (eye.transform.position - bone[0].position).sqrMagnitude > Near * Near) { state.Began = false; return; }
            // A frame the animator skipped still has our own pose in it, but the gun may have turned: start from the game's pose again.
            if (wrote && Ours()) { bone[0].localPosition = hipsWere; for (int i = 1; i < r.Length; i++) bone[i].localRotation = were[i]; } else { hipsWere = bone[0].localPosition; for (int i = 1; i < r.Length; i++) were[i] = bone[i].localRotation; }
            var root = a.animator.transform; var turn = Quaternion.Inverse(root.rotation); var at = root.position;
            for (int i = 0; i < r.Length; i++) r[i] = To(turn * bone[i].rotation);
            // The lengths as they are now, not as they were when he sat down: the hands ended 5 to 7 cm beside the grips (0.85.20.619), probably because the game's reach may stretch his arms.
            for (int i = 1; i < r.Length; i++) { var k = bone[SoldierMotion.Parent[i]]; arm[i] = To(Quaternion.Inverse(k.rotation) * (bone[i].position - k.position)); }
            var hips = To(turn * (bone[0].position - at)); GunnerModel.Pose(state, Time.deltaTime, To(turn * (seat.handTargetR.position - at)), To(turn * (seat.handTargetL.position - at)), workR, workL, stoop, ref hips, r, arm, p);
            bone[0].position = at + root.rotation * To(hips); for (int i = 1; i < r.Length; i++) { bone[i].localRotation = To(r[SoldierMotion.Parent[i]].Back * r[i]); set[i] = bone[i].localRotation; }
            hipsAt = bone[0].localPosition; wrote = true;
            lastL = Vector3.Distance(bone[SoldierMotion.HandL].position, seat.handTargetL.position); lastR = Vector3.Distance(bone[SoldierMotion.HandR].position, seat.handTargetR.position);
            leans = state.Lean; longL = Long(SoldierMotion.HandL); longR = Long(SoldierMotion.HandR);
            if (!told && workL + workR == 0f && Mathf.Max(lastL, lastR) > .02f) { told = true; Plugin.Log.LogInfo("[Mounts] " + a.name + "'s hands are beside the grips of " + seat.name + ": " + Last()); }
        }
        float Long(int h) { return arm[h - 1].Length + arm[h].Length; }
        static readonly int[] few = { SoldierMotion.Chest, SoldierMotion.HandR - 1, SoldierMotion.HandL - 1 };
        bool Ours() { if (!bone[0].localPosition.Equals(hipsAt)) return false; foreach (int i in few) if (!bone[i].localRotation.Equals(set[i])) return false; return true; }
    }
}
