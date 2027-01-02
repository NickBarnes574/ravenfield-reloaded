// Soldiers move and hold their guns better (docs/SOLDIER_MOTION.md): every frame, after the game's animator has posed them, this reads
// the skeleton of each soldier near the camera, lets SoldierMotion change the pose and writes it back. Only pictures: aim, bullets,
// speed and the AI stay the game's. Whatever the game does by itself (falling, ladders, swimming, seats, prone, parachutes) is left alone.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class SoldierMoves
    {
        const float Far = 120f;                       // metres as they look on a 60 degree view; beyond it the game's own pose does
        static ConfigEntry<bool> on; static bool failed;
        internal static int Posed;                    // soldiers changed in the last frame, for the labs
        internal static bool Enabled { get { return on != null && on.Value; } set { on.Value = value; } }

        class Body
        {
            public Transform Root; public Transform[] Bone; public V3[] Arm; public Animator Animator;
            public readonly MotionState State = new MotionState(UnityEngine.Random.value * 20f);
            public Weapon Weapon; public GunHold Gun; public int Ammo; public float Shot = -9f; public Vector3 Aim; public bool Paced, Wrote; public Vector3 Hips; public Quaternion Chest; public int Seen; public float Faces;
        }
        static readonly Dictionary<Actor, Body> bodies = new Dictionary<Actor, Body>(); static object match;
        static readonly Q4[] r = new Q4[SoldierMotion.Bones]; static readonly V3[] p = new V3[SoldierMotion.Bones];

        internal static void Bind(ConfigFile c) { on = c.Bind("Interface", "SoldierMotion", true, "Soldiers take longer steps, lean and turn with them, and hold their guns with both hands at the shoulder. Off = the game's own movement."); }

        static V3 To(Vector3 v) { return new V3(v.x, v.y, v.z); }
        static Vector3 To(V3 v) { return new Vector3(v.X, v.Y, v.Z); }
        static Q4 To(Quaternion q) { return new Q4(q.x, q.y, q.z, q.w); }
        static Quaternion To(Q4 q) { return new Quaternion(q.X, q.Y, q.Z, q.W); }

        internal static void Tick()
        {
            if (failed) return;
            try
            {
                Posed = 0; var now = GameModeBase.activeGameMode;
                if (!ReferenceEquals(now, match)) { match = now; bodies.Clear(); }
                if (now == null || ActorManager.instance == null || ActorManager.instance.actors == null) return;
                if (!on.Value) { if (bodies.Count > 0) { foreach (var b in bodies.Values) Pace(b, 1f); bodies.Clear(); } return; }
                if (Time.deltaTime <= 0f) return;
                var cam = GameManager.GetMainCamera(); if (cam == null) cam = Camera.main; if (cam == null) return;
                var eye = cam.transform.position; float fov = cam.fieldOfView;
                foreach (var a in ActorManager.instance.actors) if (a != null) Pose(a, eye, fov);
            }
            catch (Exception e) { failed = true; try { foreach (var b in bodies.Values) Pace(b, 1f); } catch { } FireSupport.Log("Soldier movement stopped, the game's own goes on: " + e); }
        }

        static void Pace(Body b, float speed)
        {
            if (b.Animator == null || b.Animator.speed == 0f || speed == 1f && !b.Paced) return;       // 0 = the game froze him
            b.Animator.speed = speed; b.Paced = speed != 1f;
        }

        static void Pose(Actor a, Vector3 eye, float fov)
        {
            Body b; bodies.TryGetValue(a, out b);
            bool down = a.dead || a.fallenOver || a.ragdoll.state != ActiveRaggy.State.Animate;
            if (down || a.skinnedRenderer == null || !a.skinnedRenderer.isVisible || a.controller == null)
            {
                if (b != null) { Pace(b, 1f); b.Wrote = false; if (down) b.State.On = 0f; else b.State.Began = false; }   // getting up he eases in; coming into view he already moves right
                return;
            }
            if (b == null) { b = Find(a); bodies[a] = b; }
            if (b.Bone == null) return;
            // The animator skips soldiers nobody sees: then this is still our own pose, and changing it twice would twist him.
            if (b.Wrote && b.Bone[0].localPosition.Equals(b.Hips) && b.Bone[SoldierMotion.Chest].localRotation.Equals(b.Chest)) return;
            if (Time.frameCount - b.Seen > 10) { b.State.Began = false; b.Aim = Vector3.zero; } b.Seen = Time.frameCount; float faces = b.Root.eulerAngles.y, turned = b.State.Began ? Mathf.DeltaAngle(b.Faces, faces) : 0f; b.Faces = faces;

            bool own = a.IsSeated() || a.IsOnLadder() || a.IsSwimming() || a.immersedInWater || a.parachuteDeployed || a.stance == Actor.Stance.Prone || !a.getupAction.TrueDone() || a.isFrozen || Pda.HandOut && ReferenceEquals(a, LocalPlayer.actor);
            float looks = SoldierMotion.Looks(Vector3.Distance(eye, b.Root.position), fov); float weight = own || looks > Far ? 0f : 1f;
            if (weight == 0f && b.State.On < 0.02f) { Pace(b, 1f); b.State.On = 0f; b.Wrote = false; return; }

            var w = a.activeWeapon; if (!ReferenceEquals(w, b.Weapon) || w != null && b.Gun == null) { b.Weapon = w; b.Gun = Measure(b, w, a); b.Ammo = w != null ? w.ammo : 0; }
            bool held = w != null && w.unholstered && !w.isHidden; int shots = 0; if (w != null && w.ammo != b.Ammo) { if (w.ammo < b.Ammo) { shots = 1; b.Shot = Time.time; } b.Ammo = w.ammo; }
            var turn = Quaternion.Inverse(b.Root.rotation); var facing = a.controller.FacingDirection(); if (facing.sqrMagnitude < 0.01f) facing = b.Root.forward;
            b.Aim = b.Aim == Vector3.zero ? facing.normalized : Vector3.Slerp(b.Aim, facing.normalized, 1f - Mathf.Exp(-18f * Time.deltaTime));
            var speed = turn * a.Velocity(); speed.y = 0f; if (speed.magnitude > 9f) speed = speed.normalized * 9f;
            bool dazed = Flashbang.Dazed(a), sprint = !dazed && a.controller.UseSprintingAnimation(), crouch = a.stance == Actor.Stance.Crouch, idle = a.controller.IdlePose();
            // A man turns his gun only so far without turning himself.
            var aim = Vector3.RotateTowards(Vector3.forward, turn * b.Aim, 70f * Mathf.Deg2Rad, 0f);
            var m = new MotionInput
            {
                Dt = Time.deltaTime, Turned = turned, Speed = To(speed), Aim = To(aim), Alert = !idle, Sprint = sprint, Crouch = crouch, Shots = shots, Weight = weight, Gun = held ? b.Gun : null, Clip = SoldierMotion.ClipSpeed(To(speed), crouch, sprint),
                Dazed = dazed, Fighting = !dazed && (Time.time - b.Shot < 2f || a.IsAiming() || a.controller.HasSpottedTarget()), Reload = w != null && w.reloading
            };
            Pace(b, own || m.Reload ? 1f : SoldierMotion.Pace(speed.magnitude, m.Clip));

            for (int i = 0; i < r.Length; i++) r[i] = To(turn * b.Bone[i].rotation);
            var hips = To(turn * (b.Bone[0].position - b.Root.position));
            SoldierMotion.Apply(b.State, m, ref hips, r, b.Arm, p);
            if (b.State.On < 0.01f) return;
            b.Bone[0].position = b.Root.position + b.Root.rotation * To(hips);
            for (int i = 1; i < r.Length; i++) b.Bone[i].localRotation = To(r[SoldierMotion.Parent[i]].Back * r[i]);
            b.Wrote = true; b.Hips = b.Bone[0].localPosition; b.Chest = b.Bone[SoldierMotion.Chest].localRotation; Posed++;
        }

        static readonly HumanBodyBones[] order =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot
        };
        // The same bones and lengths for others who pose a soldier (Gunners.cs).
        internal static bool Skeleton(Actor a, out Transform[] bone, out V3[] arm) { var b = Find(a); bone = b.Bone; arm = b.Arm; return bone != null; }
        static bool told;
        // The skeleton under the animator is the game's own whatever skin he wears. If it ever is not, he keeps the game's movement.
        static Body Find(Actor a)
        {
            var b = new Body { Animator = a.animator, Root = a.animator.transform }; var bone = new Transform[order.Length]; var arm = new V3[order.Length]; string wrong = null;
            for (int i = 0; i < bone.Length; i++)
            {
                bone[i] = a.animator.GetBoneTransform(order[i]);
                if (bone[i] == null) { wrong = "no " + order[i]; break; }
                if (i > 0 && bone[i].parent != bone[SoldierMotion.Parent[i]]) { wrong = order[i] + " hangs on " + bone[i].parent.name; break; }
                if (i > 0) arm[i] = To(Vector3.Scale(bone[i].localPosition, bone[i].parent.lossyScale));
            }
            if (wrong == null) { b.Bone = bone; b.Arm = arm; }
            else if (!told) { told = true; FireSupport.Log("Soldier movement: a skeleton of another kind keeps the game's movement (" + wrong + ")"); }
            return b;
        }

        // How the gun lies in the hand: the barrel from its muzzle, up from the place weapons hang on, the length behind the hand from what is drawn.
        static GunHold Measure(Body b, Weapon w, Actor a)
        {
            var g = new GunHold(); if (w == null || w.thirdPersonTransform == null || w.configuration == null || w.IsMountedWeapon()) return g;
            var muzzle = w.CurrentMuzzle(); var hangs = a.controller.WeaponParent(); if (muzzle == null || hangs == null) return g;
            var hand = b.Bone[SoldierMotion.HandR]; if (!hangs.IsChildOf(hand)) return g;
            var frame = Quaternion.LookRotation(muzzle.forward, hangs.forward); var back = Quaternion.Inverse(frame);
            if (Vector3.Angle(muzzle.forward, -hangs.right) > 40f) return g;                           // lies some way of its own: leave it
            var at = back * (muzzle.position - hand.position); float rear = 0f;
            foreach (var f in w.thirdPersonTransform.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue; var box = f.sharedMesh.bounds;
                for (int k = 0; k < 8; k++) { var c = box.center + Vector3.Scale(box.extents, new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1)); rear = Mathf.Min(rear, (back * (f.transform.TransformPoint(c) - hand.position)).z); }
            }
            bool pair = w.configuration.optionalThirdPersonMuzzles != null && w.configuration.optionalThirdPersonMuzzles.Length > 1;   // one in each hand
            g.Kind = pair ? HoldKind.None : GunHold.Sort(w.configuration.pose, !w.IsMeleeWeapon(), at.z, rear); g.InHand = To(Quaternion.Inverse(hand.rotation) * frame); g.Muzzle = To(at); g.Rear = rear;
            return g;
        }
    }
}
