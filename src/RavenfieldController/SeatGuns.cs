// Nick, 2 Jan 2027, in the Willys jeep: the passenger's rifle and goggles went out through the windshield. Whoever sits behind glass with a gun in his hands points it down between his knees, and lifts it only to shoot.
// Both arms turn together about the line through his shoulders, so the hands stay on the gun. Every frame, after the animation. And the player's own eyes: where the vehicle says (`EyeAhead`), not where the game puts them.
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal class SeatGuns : MonoBehaviour
    {
        const float Near = 120f, Settle = .5f, Down = 42f, Lowers = 120f, Lifts = 400f, After = 1.5f;      // as far as one sees it; degrees; degrees a second; how long it stays up after a shot
        static readonly System.Collections.Generic.Dictionary<Seat, Transform> behind = new System.Collections.Generic.Dictionary<Seat, Transform>();      // the front seats behind glass, and the body each is in
        Seat[] seats; Actor[] who; float[] since, angle; bool[] told; Transform[][] arm; Quaternion[] was, set;

        internal static void For(Vehicle v, Transform body, VehicleSpec s)
        {
            if (body == null || !s.Car || s.Boxes == null) return; int n = v.seats.Count; var list = new Seat[n]; bool any = false;
            for (int i = 1; i < n; i++)
            {
                var x = v.seats[i]; if (x == null || x.animation != Seat.SitAnimation.Chair || !x.CanUsePersonalWeapons() || Vector3.Dot(x.transform.forward, body.forward) < .9f) continue;
                var p = body.InverseTransformPoint(x.transform.position); if (s.GlassAhead(new P3(p.x, p.y + VehicleSpec.EyeHigh, p.z)) > 1.6f) continue; list[i] = x; any = true;
            }
            if (!any) return; var r = v.gameObject.AddComponent<SeatGuns>(); r.who = new Actor[n]; r.since = new float[n]; r.angle = new float[n]; r.told = new bool[n]; r.arm = new Transform[n][]; r.was = new Quaternion[n * 2]; r.set = new Quaternion[n * 2]; r.seats = list; foreach (var x in list) if (x != null) behind[x] = body;
        }

        void OnDestroy() { if (seats != null) foreach (var x in seats) if (!ReferenceEquals(x, null)) behind.Remove(x); }

        // A bot there only shoots past the glass: with his target ahead the barrel would go through the windshield (the lab, 0.85.20.579).
        static bool Clear(AiActorController ai)
        {
            Transform body; var x = ai.actor != null ? ai.actor.seat : null; if (x == null || behind.Count == 0 || !behind.TryGetValue(x, out body) || body == null) return true;
            var to = body.InverseTransformDirection(ai.FacingDirection()); float at = body.InverseTransformPoint(x.transform.position).x; return VehicleSpec.PastGlass(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, at > .1f ? 1 : at < -.1f ? -1 : 0);
        }

        void LateUpdate()
        {
            if (seats == null) return; var eye = Camera.main; if (eye != null && (eye.transform.position - transform.position).sqrMagnitude > Near * Near) return;
            for (int i = 0; i < seats.Length; i++)
            {
                var x = seats[i]; if (x == null) continue; var a = x.IsOccupied() ? x.occupant : null; if (!ReferenceEquals(a, who[i])) Change(i, a); if (a == null || arm[i] == null || a.dead || Time.time - since[i] < Settle) continue;
                bool up = a.activeWeapon == null || Shooting(a); angle[i] = Mathf.MoveTowards(angle[i], up ? 0f : Down, (up ? Lifts : Lowers) * Time.deltaTime);
                Transform l = arm[i][0], r = arm[i][1]; Raw(l, i * 2); Raw(r, i * 2 + 1); var axis = (r.position - l.position).normalized; var right = x.transform.right; float across = Vector3.Dot(axis, right), ahead = Vector3.Dot(Barrel(a, x), x.transform.forward);
                if (!up) Tell(i, a, across, ahead);
                if (across < .4f) { if (ahead < .5f) continue; axis = right; }      // the gun out at the side is no harm; ahead it goes down however far his shoulders are turned to hold it
                var turn = Quaternion.AngleAxis(angle[i], axis); l.rotation = turn * l.rotation; r.rotation = turn * r.rotation; set[i * 2] = l.localRotation; set[i * 2 + 1] = r.localRotation;
            }
        }
        static Vector3 Barrel(Actor a, Seat x) { if (a.activeWeapon == null) return x.transform.forward; var m = a.activeWeapon.configuration.muzzles; var t = m != null && m.Length > 0 && m[0] != null ? m[0] : a.activeWeapon.transform; return t.forward; }
        // Once for each man, when his gun should be down: whether it is.
        void Tell(int i, Actor a, float across, float ahead)
        {
            if (told[i] || angle[i] < Down) return; told[i] = true;
            Plugin.Log.LogInfo("[Vehicles] " + name + " seat " + i + ": gun down " + Down.ToString("0") + " degrees, " + (a.activeWeapon != null ? a.activeWeapon.name : "no gun") + ", shoulders " + across.ToString("0.00") + " across, barrel " + ahead.ToString("0.00") + " ahead" + (across < .4f && ahead < .5f ? ", left alone: it points to the side" : ""));
        }
        // A frame in which the animation stood still has our turn in it already.
        void Raw(Transform t, int k) { if (t.localRotation == set[k]) t.localRotation = was[k]; else was[k] = t.localRotation; }
        static bool Shooting(Actor a) { var ai = a.controller as AiActorController; return ai != null ? Clear(ai) && (ai.RecentlyFired(After) || ai.WantsToFire()) : a.IsAiming() || a.activeWeapon.holdingFire; }
        void Change(int i, Actor a)
        {
            who[i] = a; since[i] = Time.time; angle[i] = 0f; told[i] = false; arm[i] = null; set[i * 2] = set[i * 2 + 1] = new Quaternion(); if (a == null || a.animator == null || !a.animator.isHuman) return;
            var l = a.animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); var r = a.animator.GetBoneTransform(HumanBodyBones.RightUpperArm); if (l != null && r != null) arm[i] = new[] { l, r };
        }

        [HarmonyPatch]
        internal static class Patches
        {
            // After everybody else who has a say in it.
            [HarmonyPatch(typeof(AiActorController), "WantsToFire"), HarmonyPostfix, HarmonyPriority(Priority.Last)]
            static void Waits(AiActorController __instance, ref bool __result) { if (__result && !Clear(__instance)) __result = false; }

            static readonly System.Reflection.FieldInfo root = AccessTools.Field(typeof(FpsActorController), "fpCameraRoot");      // not a FieldRef: mcs never reads through the reference it returns, and the game crashes
            static readonly System.Reflection.FieldInfo tall = AccessTools.Field(typeof(PlayerFpParent), "verticalFov");
            // The game puts the eyes of whoever sits .85 m over the seat and .2 m ahead of it: in a small car that is at the glass, and what is nearer than .2 m isn't drawn.
            [HarmonyPatch(typeof(FpsActorController), "StartSeated")]
            [HarmonyPostfix]
            static void Eyes(FpsActorController __instance, Seat seat)
            {
                if (seat == null || seat.vehicle == null || seat.animation != Seat.SitAnimation.Chair && seat.animation != Seat.SitAnimation.Quad) return; var t = OwnVehicles.Of(seat.vehicle); if (t == null || t.State == null) return; var s = t.State.Spec; bool drives = s.Car && DriverView.Has(s) && seat.vehicle.seats.Count > 0 && seat.vehicle.seats[0] == seat; if (!drives && (s.Saddle || s.EyeAhead == VehicleSpec.EyeUsual)) return;
                var eyes = root == null ? null : root.GetValue(__instance) as Transform; if (eyes == null) return;
                eyes.localPosition = drives && s.Saddle ? OwnVehicles.V(s.Eyes) : new Vector3(0f, VehicleSpec.EyeHigh, s.EyeAhead - (drives ? DriverView.Back : 0f));
                if (drives) { var high = tall == null || __instance.fpParent == null ? 0f : (float)tall.GetValue(__instance.fpParent); eyes.localRotation = Quaternion.Euler(DriverView.Down(s, high > 1f ? high : 54.5f), 0f, 0f); }      // the game looks on from wherever that points
            }
        }
    }
}
