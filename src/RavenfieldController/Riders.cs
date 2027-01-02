// One of the two on a snowmobile, every frame after the animation (RiderModel.cs says what changes). Only the picture: aim, rounds and the AI stay the game's.
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal class Rider
    {
        const float Near = 80f, Settle = .3f;      // further away nobody sees it; how long he takes to sit down
        readonly Q4[] r = new Q4[SoldierMotion.Bones]; readonly V3[] p = new V3[SoldierMotion.Bones]; readonly Quaternion[] set = new Quaternion[SoldierMotion.Bones], were = new Quaternion[SoldierMotion.Bones];
        Actor who; float since; Transform[] bone; V3[] arm; bool wrote, told; Vector3 hipsAt, hipsWere;

        static V3 To(Vector3 v) { return new V3(v.x, v.y, v.z); }
        static Vector3 To(V3 v) { return new Vector3(v.X, v.Y, v.Z); }
        static Q4 To(Quaternion q) { return new Q4(q.x, q.y, q.z, q.w); }
        static Quaternion To(Q4 q) { return new Quaternion(q.X, q.Y, q.Z, q.W); }

        internal void Tick(Seat seat, bool drives, bool yours)
        {
            var a = seat != null && seat.IsOccupied() ? seat.occupant : null;
            if (!ReferenceEquals(a, who)) { who = a; since = Time.time; bone = null; wrote = told = false; if (a != null && a.animator != null && a.animator.isHuman && !SoldierMoves.Skeleton(a, out bone, out arm)) bone = null; }
            if (a == null || bone == null || a.dead || Time.time - since < Settle || drives && (seat.handTargetL == null || seat.handTargetR == null)) return;
            var eye = Camera.main; if (a.aiControlled && (a.skinnedRenderer == null || !a.skinnedRenderer.isVisible || eye != null && (eye.transform.position - bone[0].position).sqrMagnitude > Near * Near)) return;
            if (wrote && Ours()) { bone[0].localPosition = hipsWere; for (int i = 1; i < r.Length; i++) bone[i].localRotation = were[i]; } else { hipsWere = bone[0].localPosition; for (int i = 1; i < r.Length; i++) were[i] = bone[i].localRotation; }      // a frame the animator skipped has our own pose in it
            var root = seat.transform; var turn = Quaternion.Inverse(root.rotation); var at = root.position;
            for (int i = 0; i < r.Length; i++) r[i] = To(turn * bone[i].rotation);
            for (int i = 1; i < r.Length; i++) { var k = bone[SoldierMotion.Parent[i]]; arm[i] = To(Quaternion.Inverse(k.rotation) * (bone[i].position - k.position)); }      // as they are now: the game's reach may stretch his arms
            var hips = To(turn * (bone[0].position - at)); SoldierMotion.Place(hips, r, arm, p); var was = RiderModel.Shoulders(p); var sat = hips; var none = new V3(0f, 0f, 0f);
            RiderModel.Pose(none, drives, yours, drives ? To(turn * (seat.handTargetR.position - at)) : none, drives ? To(turn * (seat.handTargetL.position - at)) : none, ref hips, r, arm, p);
            bone[0].position = at + root.rotation * To(hips); for (int i = 1; i < r.Length; i++) { bone[i].localRotation = To(r[SoldierMotion.Parent[i]].Back * r[i]); set[i] = bone[i].localRotation; }
            hipsAt = bone[0].localPosition; wrote = true; if (told || yours) return; told = true; var now = RiderModel.Shoulders(p);
            Plugin.Log.LogInfo("[Vehicles] " + seat.vehicle.name + (drives ? " driver" : " passenger") + " sits up: hips " + sat.Z.ToString("0.00") + " to " + hips.Z.ToString("0.00") + ", shoulders " + was.Z.ToString("0.00") + " to " + now.Z.ToString("0.00") + " ahead of the seat and " + now.Y.ToString("0.00") + " over it" + (drives ? ", hands " + Vector3.Distance(bone[SoldierMotion.HandL].position, seat.handTargetL.position).ToString("0.000") + " and " + Vector3.Distance(bone[SoldierMotion.HandR].position, seat.handTargetR.position).ToString("0.000") + " m from the grips" : ""));
        }
        static readonly int[] few = { SoldierMotion.Chest, SoldierMotion.HandR - 1, SoldierMotion.HandL - 1 };
        bool Ours() { if (!bone[0].localPosition.Equals(hipsAt)) return false; foreach (int i in few) if (!bone[i].localRotation.Equals(set[i])) return false; return true; }
    }

    // The game's squad leaders give hand signals (an arm up, a wave) whenever they get an order, also behind a driver. Nobody does that on a snowmobile: he holds his gun.
    [HarmonyPatch(typeof(Actor), "CanEmote")]
    internal static class RiderSignals
    {
        static void Postfix(Actor __instance, ref bool __result)
        {
            if (!__result || __instance.seat == null) return; var o = OwnVehicles.Of(__instance.seat.vehicle); if (o is OwnSled) __result = false;
        }
    }
}
