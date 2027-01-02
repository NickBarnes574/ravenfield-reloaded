// The Ka-Bar: the kick button stabs an enemy right in front of you. Rules, numbers and the arm's movement: KnifeModel.cs (tested); model: assets/weapons/kabar.bin.
//   - In place of the game's kick (FpsActorController.Kick), with its wait, its pause for your gun and its conditions: on foot, not lying down, not reloading.
//   - Your gun is out of sight for the stab, and a copy of the game's own arm comes up with the knife. In third person the soldier strikes as with any hand weapon.
//   - A quiet kill makes no sound others hear (AiTactics): only soldiers who see it happen raise the alarm.
//   - Like our guns: single player only, off with Game.CustomGuns. Then the button kicks as the game has it. An error ends it until the game restarts.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;
using M = RavenfieldController.KnifeModel;

namespace RavenfieldController
{
    internal static class Knife
    {
        const int Level = 4194305, ViewModel = 18;                        // level geometry and terrain; the layer of what you hold
        static readonly string[] hands = { "Wrench", "Frag", "AR-15" };   // a game weapon to borrow the arm from; the first there is

        static bool failed; static Sprite picture; static Material paint; static Mesh mesh;
        static GameObject arm; static SkinnedMeshRenderer sleeve; static AudioSource voice; static AudioClip swing, hit;
        static readonly List<Renderer> gone = new List<Renderer>();
        static GameObject leg; static float since = -1f; static int stabs;
        static Actor quiet;                                               // dying by a quiet stab right now
        static bool killing;
        static float lookAt; static Actor shown;

        static readonly System.Reflection.FieldInfo kicking = AccessTools.Field(typeof(FpsActorController), "kickAction"), resting = AccessTools.Field(typeof(FpsActorController), "kickCooldownAction");

        static bool On { get { return GunKit.On && !failed; } }
        static void Fail(string what, Exception e) { failed = true; try { Finish(); } catch { } Plugin.Log.LogWarning("[Knife] " + what + ", the game's kick until it restarts: " + e); }

        public static Sprite Picture { get { if (picture == null) { var t = Glyphs.Resource(M.Art); if (t != null) picture = Kit.Sprite(t); } return picture; } }
        internal static bool Killing { get { return killing; } }           // the kill being counted is the knife's (ServiceRecord)
        internal static bool Quietly(Actor a) { return a != null && a == quiet; }

        // ================================================================ who is there
        static bool Ready(FpsActorController c, bool now)
        {
            var a = c != null ? c.actor : null; if (a == null || a.dead || a.fallenOver || a.IsSeated() || a.IsSwimming() || a.IsOnLadder() || a.parachuteDeployed || a.stance == Actor.Stance.Prone || !c.allowKick || !c.inputEnabled) return false;
            return !now || ((TimedAction)resting.GetValue(c)).TrueDone() && (a.activeWeapon == null || !a.activeWeapon.reloading);
        }
        static bool In(Transform eye, Actor a, float slack, out float rank)
        {
            var to = a.CenterPosition() - eye.position; float up = to.y; to.y = 0f; var look = eye.forward; look.y = 0f; float level = Mathf.Max(0f, to.magnitude - slack), beside = Vector3.Angle(to, look); rank = M.Rank(level, beside);
            return M.Reaches(level, up, beside) && !Physics.Linecast(eye.position, a.CenterPosition(), Level, QueryTriggerInteraction.Ignore);
        }
        static Actor Target(FpsActorController c)
        {
            var me = c.actor; Actor best = null; float least = float.MaxValue, rank;
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.dead || a == me || a.team == me.team || a.team < 0 || !a.aiControlled || a.IsSeated() && a.seat.enclosed || (a.Position() - me.Position()).sqrMagnitude > 16f) continue;
                if (In(c.fpCamera.transform, a, 0f, out rank) && rank < least) { best = a; least = rank; }
            }
            return best;
        }
        static bool Unheard(Actor me, Actor a)
        {
            var ai = a.controller as AiActorController; if (ai == null) return false; var way = a.Position() - me.Position(); way.y = 0f; var his = ai.FacingDirection(); his.y = 0f;
            return M.Quiet(ai.IsAlert() || ai.HasSpottedTarget(), Vector3.Dot(way.normalized, his.normalized));
        }

        // The control prompt (Hud): shown when one stab is enough. Ten times a second is often enough.
        internal static string Prompt
        {
            get
            {
                if (Time.unscaledTime < lookAt) return shown != null && !shown.dead ? M.Prompt : null; lookAt = Time.unscaledTime + 0.1f; shown = null;
                try { var c = LocalPlayer.controller; if (On && since < 0f && Ready(c, false) && ActorManager.instance != null) { var a = Target(c); if (a != null && M.Deadly(Unheard(c.actor, a), a.fallenOver)) shown = a; } } catch (Exception e) { Fail("looking for somebody", e); }
                return shown != null ? M.Prompt : null;
            }
        }

        // ================================================================ the arm
        static void Make(FpsActorController c)
        {
            if (arm != null) return;
            var from = hands.Select(n => WeaponManager.instance.allWeapons.FirstOrDefault(e => e != null && e.prefab != null && e.prefab.name == n)).FirstOrDefault(e => e != null); if (from == null) throw new Exception("no arm to borrow");
            var root = new GameObject("Reloaded knife"); root.SetActive(false);        // off, so nothing on the copies wakes up
            try
            {
                var src = from.prefab.GetComponent<Weapon>(); if (src == null || src.arms == null) throw new Exception("no arms on " + from.prefab.name);
                var copy = UnityEngine.Object.Instantiate(from.prefab, root.transform); var arms = copy.GetComponent<Weapon>().arms; var rig = copy.transform.Find("Armature"); if (rig == null || arms == null) throw new Exception("another kind of arms on " + from.prefab.name);
                rig.SetParent(root.transform, false); arms.transform.SetParent(root.transform, false); UnityEngine.Object.DestroyImmediate(copy);
                for (int i = 0; i < M.Bones.Length; i++) { var b = Binoculars.Deep(rig, M.Bones[i]); if (b == null) throw new Exception("no " + M.Bones[i]); var q = M.Turned[i]; b.localRotation = new Quaternion(q[0], q[1], q[2], q[3]); if (i == 0) b.localPosition = V(M.Shoulder); }
                var left = Binoculars.Deep(rig, "Arm.L"); if (left != null) left.localScale = Vector3.zero;
                arms.updateWhenOffscreen = true; arms.enabled = true;
                if (mesh == null) mesh = GunKit.Loose(M.File, M.Piece, v => v); if (paint == null) paint = new Material(GunKit.LoosePaint(M.File)) { name = "Reloaded knife" };
                var k = new GameObject("Reloaded " + M.Name); k.transform.SetParent(root.transform, false); k.transform.localPosition = V(M.Grip); var g = M.GripTurned; k.transform.localRotation = new Quaternion(g[0], g[1], g[2], g[3]);
                k.AddComponent<MeshFilter>().sharedMesh = mesh; var r = k.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = arms.shadowCastingMode; r.receiveShadows = arms.receiveShadows;
                root.transform.SetParent(c.weaponParent, false); foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ViewModel;
                arm = root; sleeve = arms;
            }
            catch { UnityEngine.Object.Destroy(root); throw; }
            Sounds(c, root);
        }
        // Borrowed: a blade's from the game's sword if it is there, else the wrench's. They only play for you; soldiers don't hear them.
        static void Sounds(FpsActorController c, GameObject root)
        {
            var e = new[] { "Resistance Sword", "Wrench" }.Select(n => WeaponManager.instance.allWeapons.FirstOrDefault(x => x != null && x.prefab != null && x.prefab.name == n)).FirstOrDefault(x => x != null); if (e == null) return;
            var w = e.prefab.GetComponent<MeleeWeapon>(); var s = e.prefab.GetComponent<AudioSource>(); if (w != null) hit = w.hitSound != null ? w.hitSound : w.randomHitSounds != null ? w.randomHitSounds.FirstOrDefault() : null; if (s != null) swing = s.clip;
            var go = new GameObject("Reloaded knife sound"); go.transform.SetParent(c.weaponParent, false); voice = go.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = 0f; if (s != null) voice.outputAudioMixerGroup = s.outputAudioMixerGroup;
        }
        static Vector3 V(float[] p) { return new Vector3(p[0], p[1], p[2]); }

        // Your soldier's own sleeves and gloves, as on the gun he holds.
        static void Dress(Actor a)
        {
            var w = a.weapons != null ? a.weapons.FirstOrDefault(x => x != null && x.allowArmMeshReplacement && x.arms != null) : null; if (w == null) return;
            sleeve.sharedMesh = w.arms.sharedMesh; sleeve.sharedMaterials = w.arms.sharedMaterials;
        }
        static void Move()
        {
            var p = M.Pose(since); var turn = Quaternion.Euler(p[3], p[4], p[5]); arm.transform.localRotation = turn; arm.transform.localPosition = new Vector3(p[0], p[1], p[2]) - turn * V(M.Grip);
        }
        static void Finish()
        {
            since = -1f; foreach (var r in gone) if (r != null) r.forceRenderingOff = false; gone.Clear();
            if (leg != null) leg.SetActive(true); leg = null; if (arm != null) arm.SetActive(false);
        }

        // ================================================================ the stab
        static void Begin(FpsActorController c)
        {
            Make(c); Finish(); var a = c.actor;
            foreach (var f in new[] { kicking, resting }) { var t = (TimedAction)f.GetValue(c); t.Start(); f.SetValue(c, t); }
            bool first = c.fpCamera != null && c.fpCamera.enabled; if (c.kickAnimation != null) { leg = c.kickAnimation.gameObject; leg.SetActive(false); }        // the game draws its leg as long as the kick lasts
            if (a.activeWeapon != null) foreach (var r in a.activeWeapon.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; gone.Add(r); }
            since = 0f; if (first) { Dress(a); Move(); arm.SetActive(true); }
            a.PlaySwingAnimation(); if (voice != null && swing != null) voice.PlayOneShot(swing, 0.35f); shown = null;
        }
        static IEnumerator Stab(FpsActorController c, Actor target)
        {
            yield return new WaitForSeconds(M.Hits);
            try { Strike(c, target); } catch (Exception e) { Fail("the stab", e); }
        }
        static void Strike(FpsActorController c, Actor target)
        {
            if (failed || c == null || c.actor == null || c.actor.dead || c.actor.fallenOver) return; var me = c.actor; var eye = c.fpCamera.transform; var way = eye.forward; float rank;
            PlayerFpParent.instance.KickCamera(Vector3.right * 2f);
            if (target == null) { So09Dogs.Stabbed(me, eye.position, way, M.Reach, M.Dog); return; }
            if (target.dead || !In(eye, target, M.Slack, out rank)) { if (stabs++ < 20) Plugin.Log.LogInfo("[Knife] missed"); return; }
            bool silent = Unheard(me, target), deadly = M.Deadly(silent, target.fallenOver); float had = target.health;
            var d = new DamageInfo(deadly && target.hasHeroArmor ? DamageInfo.DamageSourceType.Scripted : DamageInfo.DamageSourceType.Melee, me, null)      // the game's armor for heroes stops everything else
            { healthDamage = M.Damage(deadly, had), balanceDamage = M.Push, point = target.CenterPosition() - way * 0.15f, direction = way, impactForce = way * (deadly ? 40f : 120f) };
            quiet = silent ? target : null; killing = true; try { target.Damage(d); } finally { quiet = null; killing = false; }
            if (voice != null && hit != null) voice.PlayOneShot(hit, 0.4f); Plugin.Rumble(0.35f, 0.15f, 70);
            if (stabs++ < 20) Plugin.Log.LogInfo("[Knife] " + target.name + ": " + (silent ? "quiet" : "he knew") + ", health " + had.ToString("0") + " to " + target.health.ToString("0") + (target.dead ? ", dead" : ""));
        }

        // Every frame, after the animations (GunKit.Tick).
        public static void Tick()
        {
            if (since < 0f) return;
            try
            {
                since += Time.deltaTime; var c = LocalPlayer.controller; if (since >= M.Lasts || arm == null || c == null || c.actor == null || c.actor.dead || c.actor.fallenOver || c.actor.IsSeated()) { Hold(c); return; }
                Move(); bool see = c.fpCamera != null && c.fpCamera.enabled; if (arm.activeSelf != see) arm.SetActive(see);
            }
            catch (Exception e) { Fail("moving the arm", e); }
        }
        // The arm is away, but the game still draws its leg until the kick's time is over.
        static void Hold(FpsActorController c)
        {
            if (arm != null && arm.activeSelf) arm.SetActive(false); foreach (var r in gone) if (r != null) r.forceRenderingOff = false; gone.Clear();
            if (c == null || ((TimedAction)kicking.GetValue(c)).TrueDone()) Finish();
        }

        public static class Patches
        {
            static IEnumerator Nothing() { yield break; }

            [HarmonyPrefix, HarmonyPatch(typeof(FpsActorController), "Kick")]
            static bool Kick(FpsActorController __instance, ref IEnumerator __result)
            {
                if (!On || __instance != LocalPlayer.controller || !Ready(__instance, true)) return true;
                try
                {
                    var a = Target(__instance); var eye = __instance.fpCamera.transform; if (a == null && !So09Dogs.InReach(__instance.actor, eye.position, eye.forward, M.Reach)) return true;
                    Begin(__instance); __result = Stab(__instance, a); return false;
                }
                catch (Exception e) { Fail("starting", e); return true; }
            }
        }

        internal static bool Busy { get { return since >= 0f; } }
    }
}
