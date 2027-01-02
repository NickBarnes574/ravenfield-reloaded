// The crossbow's bolts (GunSpec.Bow): they fly as what they are, stay in what they hit, and you take them back. A soldier is not warned by one that passes him, unless it comes very near.
// Rules: BowModel.cs (tested). They have no colliders. They go with the map, and the oldest go first (BowModel.Most).
using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.BowModel;

namespace RavenfieldController
{
    // On a round that is a bolt of ours; its picture hangs under it, the point at zero.
    internal class BoltRound : MonoBehaviour { public const string Look = "Reloaded bolt"; }

    internal static class Bolts
    {
        const int Ground = 1, Vehicles = 12;
        class Stuck { public Transform T, On; public Actor Man; public HumanBodyBones Bone; public Vector3 At; public Quaternion Turn; public bool Died; }
        static readonly List<Stuck> stuck = new List<Stuck>(); static bool failed;
        static readonly HumanBodyBones[] bones = { HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Spine, HumanBodyBones.Hips, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg };

        internal static bool Is(Projectile p) { return p != null && p.GetComponent<BoltRound>() != null; }

        // The game's bullet, copied (GunKit.Round), becomes a bolt: its own pictures off, ours on.
        internal static void Dress(GameObject round, Mesh mesh, Material paint)
        {
            foreach (var r in round.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            round.AddComponent<BoltRound>(); var go = new GameObject(BoltRound.Look) { layer = round.layer }; go.transform.SetParent(round.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = paint;
        }

        static void Land(Projectile p, Vector3 way, RaycastHit hit)
        {
            var look = p.transform.Find(BoltRound.Look); if (look == null || hit.collider == null) return; int layer = hit.collider.gameObject.layer; bool body = Hitbox.IsHitboxLayer(layer);
            var box = body ? hit.collider.GetComponent<Hitbox>() : null; var man = box != null ? box.parent as Actor : null; if (body && man == null) return;
            var end = M.Ends(body, layer == Vehicles || hit.collider.GetComponentInParent<Vehicle>() != null); var t = UnityEngine.Object.Instantiate(look.gameObject).transform; t.name = "Reloaded stuck bolt"; t.gameObject.SetActive(true); t.localScale = look.lossyScale;
            t.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, UnityEngine.Random.value * 360f); t.position = hit.point + way * (end == M.End.InBody ? M.InMan : end == M.End.Breaks ? 0f : M.InWall);
            if (end == M.End.Breaks) { EmptyTubes.Toss(t, Vector3.Reflect(way, hit.normal) * 2f + Vector3.up, 0.006f, 30f); return; }      // steel: it falls down beside it, bent
            var s = new Stuck { T = t }; 
            if (man != null)
            {
                float near = float.MaxValue; foreach (var b in bones) { var x = Bone(man, b); if (x == null) continue; float d = (x.position - hit.point).sqrMagnitude; if (d < near) { near = d; s.Bone = b; s.On = x; } }
                if (s.On == null) { UnityEngine.Object.Destroy(t.gameObject); return; } s.Man = man; s.Died = man.dead;
            }
            else if (hit.collider.attachedRigidbody != null) s.On = hit.collider.transform;
            if (s.On != null) { s.At = s.On.InverseTransformPoint(t.position); s.Turn = Quaternion.Inverse(s.On.rotation) * t.rotation; }
            stuck.Add(s); if (stuck.Count > M.Most) { if (stuck[0].T != null) UnityEngine.Object.Destroy(stuck[0].T.gameObject); stuck.RemoveAt(0); }
        }
        // The body you see: the walking soldier's, or the one that fell.
        static Transform Bone(Actor a, HumanBodyBones b) { return a.ragdoll != null ? a.ragdoll.HumanBoneTransformActive(b) : null; }

        // Every frame, from GunKit.Tick. spare: your crossbow's, null = you carry none.
        internal static void Tick(Weapon bow, int most)
        {
            if (failed || stuck.Count == 0) return;
            try
            {
                var me = LocalPlayer.actor; int got = 0;
                for (int i = stuck.Count - 1; i >= 0; i--)
                {
                    var s = stuck[i]; if (s.T == null) { stuck.RemoveAt(i); continue; }      // gone with its map
                    if (s.Man != null || !ReferenceEquals(s.On, null))
                    {
                        if (s.Man != null) { if (s.Man.dead) s.Died = true; s.On = s.Died && !s.Man.dead ? null : Bone(s.Man, s.Bone); }      // he is back at another place: not with a bolt in him
                        if (s.On != null && s.On.gameObject.activeInHierarchy) { s.T.position = s.On.TransformPoint(s.At); s.T.rotation = s.On.rotation * s.Turn; }
                        else { s.On = null; s.Man = null; Fall(s.T); }                            // what it was in is gone
                    }
                    if (bow == null || me == null || !M.TakesBack(Vector3.Distance(me.Position(), s.T.position), me.dead, me.IsSeated(), bow.spareAmmo, most)) continue;
                    bow.spareAmmo++; got++; UnityEngine.Object.Destroy(s.T.gameObject); stuck.RemoveAt(i);
                }
                if (got > 0) Toast.Show(got == 1 ? "Bolt picked up" : got + " bolts picked up", 1.5f);
            }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Guns] bolts: " + e); }
        }
        static void Fall(Transform t)
        {
            RaycastHit h; if (!Physics.Raycast(t.position + Vector3.up * 0.5f, Vector3.down, out h, 30f, Ground, QueryTriggerInteraction.Ignore)) return;
            var way = Vector3.ProjectOnPlane(t.forward, h.normal); if (way.sqrMagnitude < 0.01f) way = Vector3.Cross(h.normal, Vector3.right); t.position = h.point + h.normal * 0.012f; t.rotation = Quaternion.LookRotation(way.normalized, h.normal);
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(Projectile), "Hit")]
            static void Hits(Projectile __instance, Ray ray, RaycastHit hitInfo, object __result)
            {
                if (failed || !Is(__instance)) return;
                try { string how = __result.ToString(); if (how == "Stop" || how == "StopNoDecal") Land(__instance, ray.direction, hitInfo); } catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Guns] bolts: " + e); }
            }

            // The game tells every soldier within 5 m of a round's way that he is under fire. A bolt is no bullet: nothing cracks.
            static Projectile passing;
            [HarmonyPrefix, HarmonyPatch(typeof(ActorManager), "RegisterProjectile")]
            static void Leaves(Projectile p) { passing = Is(p) ? p : null; }
            [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), "RegisterProjectile")]
            static void Left() { passing = null; }
            [HarmonyPrefix, HarmonyPatch(typeof(ActorManager), "MarkTakingFire")]
            static bool Warns(AiActorController ai, Vector3 direction, float duration, ref IEnumerator __result)
            {
                if (passing == null || ai == null || ai.actor == null) return true;
                var c = passing.configuration; var at = passing.transform.position - direction * c.speed * duration + Physics.gravity * c.gravityMultiplier * duration * duration * 0.5f;      // direction: from him to you
                if (M.Notices(Vector3.Distance(ai.actor.CenterPosition(), at))) return true;
                __result = Nothing(); return false;
            }
            static IEnumerator Nothing() { yield break; }
        }
    }
}
