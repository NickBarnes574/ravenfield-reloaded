// Nick, 2 Jan 2027, in the Willys jeep: the passenger's rifle and goggles went out through the windshield. Whoever sits behind glass with a gun in his hands points it down between his knees, and lifts it only to shoot.
// Both arms turn together about the line through his shoulders, so the hands stay on the gun. Every frame, after the animation. And the player's own eyes: where the vehicle says (`EyeAhead`), not where the game puts them.
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal class SeatGuns : MonoBehaviour
    {
        const float Near = 120f, Settle = .5f, Down = 42f, Lowers = 120f, Lifts = 400f, After = 1.5f;      // as far as one sees it; degrees; degrees a second; how long it stays up after a shot
        Seat[] seats; Actor[] who; float[] since, angle; Transform[][] arm; Quaternion[] was, set;

        internal static void For(Vehicle v, Transform body, VehicleSpec s)
        {
            if (body == null || !s.Car || s.Boxes == null) return; int n = v.seats.Count; var list = new Seat[n]; bool any = false;
            for (int i = 1; i < n; i++)
            {
                var x = v.seats[i]; if (x == null || x.animation != Seat.SitAnimation.Chair || !x.CanUsePersonalWeapons() || Vector3.Dot(x.transform.forward, body.forward) < .9f) continue;
                var p = body.InverseTransformPoint(x.transform.position); if (s.GlassAhead(new P3(p.x, p.y + VehicleSpec.EyeHigh, p.z)) > 1.6f) continue; list[i] = x; any = true;
            }
            if (!any) return; var r = v.gameObject.AddComponent<SeatGuns>(); r.who = new Actor[n]; r.since = new float[n]; r.angle = new float[n]; r.arm = new Transform[n][]; r.was = new Quaternion[n * 2]; r.set = new Quaternion[n * 2]; r.seats = list;
        }

        void LateUpdate()
        {
            if (seats == null) return; var eye = Camera.main; if (eye != null && (eye.transform.position - transform.position).sqrMagnitude > Near * Near) return;
            for (int i = 0; i < seats.Length; i++)
            {
                var x = seats[i]; if (x == null) continue; var a = x.IsOccupied() ? x.occupant : null; if (!ReferenceEquals(a, who[i])) Change(i, a); if (a == null || arm[i] == null || a.dead || Time.time - since[i] < Settle) continue;
                bool up = a.activeWeapon == null || Shooting(a); angle[i] = Mathf.MoveTowards(angle[i], up ? 0f : Down, (up ? Lifts : Lowers) * Time.deltaTime);
                Transform l = arm[i][0], r = arm[i][1]; Raw(l, i * 2); Raw(r, i * 2 + 1); var axis = (r.position - l.position).normalized; if (Vector3.Dot(axis, x.transform.right) < .4f) continue;      // turned far round: he is looking out at the side
                var turn = Quaternion.AngleAxis(angle[i], axis); l.rotation = turn * l.rotation; r.rotation = turn * r.rotation; set[i * 2] = l.localRotation; set[i * 2 + 1] = r.localRotation;
            }
        }
        // A frame in which the animation stood still has our turn in it already.
        void Raw(Transform t, int k) { if (t.localRotation == set[k]) t.localRotation = was[k]; else was[k] = t.localRotation; }
        static bool Shooting(Actor a) { var ai = a.controller as AiActorController; return ai != null ? ai.RecentlyFired(After) || ai.WantsToFire() : a.IsAiming() || a.activeWeapon.holdingFire; }
        void Change(int i, Actor a)
        {
            who[i] = a; since[i] = Time.time; angle[i] = 0f; arm[i] = null; set[i * 2] = set[i * 2 + 1] = new Quaternion(); if (a == null || a.animator == null || !a.animator.isHuman) return;
            var l = a.animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); var r = a.animator.GetBoneTransform(HumanBodyBones.RightUpperArm); if (l != null && r != null) arm[i] = new[] { l, r };
        }

        [HarmonyPatch]
        internal static class Patches
        {
            static readonly System.Reflection.FieldInfo root = AccessTools.Field(typeof(FpsActorController), "fpCameraRoot");      // not a FieldRef: mcs never reads through the reference it returns, and the game crashes
            // The game puts the eyes of whoever sits .85 m over the seat and .2 m ahead of it: in a small car that is at the glass, and what is nearer than .2 m isn't drawn.
            [HarmonyPatch(typeof(FpsActorController), "StartSeated")]
            [HarmonyPostfix]
            static void Eyes(FpsActorController __instance, Seat seat)
            {
                if (seat == null || seat.vehicle == null || seat.animation != Seat.SitAnimation.Chair) return; var t = OwnVehicles.Of(seat.vehicle); if (t == null || t.State == null || t.State.Spec.EyeAhead == VehicleSpec.EyeUsual) return;
                var eyes = root == null ? null : root.GetValue(__instance) as Transform; if (eyes == null) return;
                eyes.localPosition = new Vector3(0f, VehicleSpec.EyeHigh, t.State.Spec.EyeAhead);
            }
        }
    }
}
