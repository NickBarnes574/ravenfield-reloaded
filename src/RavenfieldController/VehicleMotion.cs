// First-person vehicle motion (Nick 11 Dec), Unity side. VehicleMotionModel does the maths; this samples the
// vehicle's rigidbody every physics step, moves the first-person camera just before it draws (after our other camera
// steps and CameraBlend), and puts it back at the end of the frame, after every camera (sky, view model) has drawn.
// So aiming, physics and the game's own camera scripts never see the offset. Gun sights and optics never move.
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class VehicleMotion
    {
        static readonly VehicleMotionModel model = new VehicleMotionModel();
        static Vehicle sampled; static Vector3 lastVel, lastPos; static bool haveVel;
        static Camera appliedCam; static bool applied;
        static Vector3 savedLocalPos, writtenLocalPos; static Quaternion savedLocalRot, writtenLocalRot;
        static int doneFrame = -1;
        public static MotionPose Last;
        public static string State = "not seated";

        static readonly FieldInfo mwAimField = AccessTools.Field(typeof(MountedWeapon), "aim");
        static readonly FieldInfo fovRatioField = AccessTools.Field(typeof(PlayerFpParent), "fovRatio");

        // Every physics step (Plugin.FixedUpdate).
        public static void Sample()
        {
            var a = LocalPlayer.actor;
            Vehicle v = a != null && a.IsSeated() && a.seat != null ? a.seat.vehicle : null;
            if (v != sampled) { sampled = v; model.Reset(); haveVel = false; }
            if (v == null || v.rigidbody == null) return;
            var rb = v.rigidbody;
            float dt = Time.fixedDeltaTime;
            Vector3 pos = rb.position;
            // Kinematic bodies (a vehicle another machine drives in co-op) report no velocity: use the movement.
            Vector3 vel = rb.isKinematic ? (haveVel && dt > 0f ? (pos - lastPos) / dt : Vector3.zero) : rb.velocity;
            if (haveVel && dt > 0f)
            {
                var t = v.transform;
                Vector3 acc = t.InverseTransformDirection((vel - lastVel) / dt);
                float turn = t.InverseTransformDirection(rb.angularVelocity).y;
                model.Sample(acc.x, acc.y, acc.z, turn, vel.magnitude, dt);
            }
            lastVel = vel; lastPos = pos; haveVel = true;
        }

        // Camera.onPreCull, after Extras.OnPreCull and CameraBlend.PreCull (SkySync runs it early for the sky camera).
        public static void PreCull(Camera cam)
        {
            try
            {
                var ctrl = LocalPlayer.controller; var a = LocalPlayer.actor;
                if (ctrl == null || a == null || cam != ctrl.GetActiveCamera()) return;
                if (Time.frameCount == doneFrame) return;
                doneFrame = Time.frameCount;
                if (!a.IsSeated() || a.seat == null || a.seat.vehicle == null) { State = "not seated"; return; }
                var seat = a.seat;
                if (cam == seat.thirdPersonCamera) { Third(cam, seat); return; }
                if (cam != seat.camera && cam != ctrl.fpCamera) { State = "other camera"; return; }
                var mw = seat.activeWeapon;
                if (mw != null && (mw.overrideCamera == cam || (mw.aimCamera == cam && cam != seat.camera))) { State = "gun sight (still)"; return; }
                var cp = CameraSettings.Of(seat.vehicle);
                float strength = CameraModel.MotionStrength(cp.Motion);
                float level = Riding.Level;      // on a motorcycle your head stays more upright than the bike
                if (strength <= 0f && level == 0f) { State = "off"; return; }
                if (!model.Primed) { State = "waiting for physics"; return; }
                var type = CameraSettings.CategoryOf(seat.vehicle);
                float aimT = AimT(cam, mw, ctrl);
                var p = model.Step(type, strength, aimT, Time.deltaTime); p.Roll -= level;
                Last = p;
                State = CameraModel.TypeName(type) + ", " + cp.Motion + (aimT > 0.01f ? ", LT " + (aimT * 100f).ToString("0") + "%" : "");

                if (VehicleMotionModel.IsScreenView(type, cam == seat.camera))
                {
                    VehicleMotionModel.ScreenShift(p, out shiftX, out shiftY);
                    Remember(cam, true, default(MotionPose), null, false);
                    State += ", screen";
                    Shift(cam);
                    return;
                }

                Transform vt = seat.vehicle.transform, ct = cam.transform;
                savedLocalPos = ct.localPosition; savedLocalRot = ct.localRotation;
                Vector3 off = vt.TransformDirection(new Vector3(p.X, p.Y, p.Z));
                // Body motion turns about the vehicle's axes (a sideways turret seat feels braking as a lean).
                // Unity: + about right = look down; + about up = look right; lean left = - about forward.
                Quaternion r = Quaternion.AngleAxis(p.Yaw, vt.up) * Quaternion.AngleAxis(p.Pitch, vt.right) * Quaternion.AngleAxis(-p.Roll, vt.forward);
                ct.SetPositionAndRotation(ct.position + off, r * ct.rotation);
                writtenLocalPos = ct.localPosition; writtenLocalRot = ct.localRotation;
                appliedCam = cam; applied = true;
                Remember(cam, false, p, vt, false);
            }
            catch { applied = false; }
        }

        // Third person: jolts only (VehicleMotionModel.StepThird), on top of whichever chase camera placed it.
        static void Third(Camera cam, Seat seat)
        {
            var cp = CameraSettings.Of(seat.vehicle);
            float strength = CameraModel.MotionStrength(cp.ThirdMotion);
            if (strength <= 0f) { State = "third person, off"; return; }
            if (!model.Primed) { State = "third person, waiting for physics"; return; }
            var type = CameraSettings.CategoryOf(seat.vehicle);
            float aimT = Mathf.Clamp01(CamAim.T);
            var p = model.StepThird(type, strength, aimT, Time.deltaTime);
            Last = p;
            State = "third person, " + CameraModel.TypeName(type) + ", " + cp.ThirdMotion + (aimT > 0.01f ? ", LT " + (aimT * 100f).ToString("0") + "%" : "");
            Transform vt = seat.vehicle.transform, ct = cam.transform;
            savedLocalPos = ct.localPosition; savedLocalRot = ct.localRotation;
            Vector3 off = vt.TransformDirection(new Vector3(p.X, p.Y, p.Z));
            // Shake turns about the camera's own axes (it's only shake; no body lean in third person).
            Quaternion r = Quaternion.AngleAxis(p.Yaw, ct.up) * Quaternion.AngleAxis(p.Pitch, ct.right) * Quaternion.AngleAxis(-p.Roll, ct.forward);
            ct.SetPositionAndRotation(ct.position + off, r * ct.rotation);
            writtenLocalPos = ct.localPosition; writtenLocalRot = ct.localRotation;
            appliedCam = cam; applied = true;
            Remember(cam, false, p, vt, true);
        }

        // ---------- HUD projection (Nick 16 Dec: objective markers bounced with the camera over bumps) ----------
        // HUD markers are placed in LateUpdate, before this file moves the camera (PreCull), so they sat still while
        // the picture shook. WorldToScreen projects as the camera will be drawn: the last motion pose applied to the
        // camera where it is now (the pose is smoothed, so one frame behind is close), or as-is once it's applied.
        static Camera rememberCam; static int rememberFrame = -10; static bool rememberScreen, rememberThird;
        static MotionPose rememberPose; static Transform rememberVehicle;
        static void Remember(Camera cam, bool screen, MotionPose p, Transform vt, bool third)
        {
            rememberCam = cam; rememberFrame = Time.frameCount; rememberScreen = screen; rememberPose = p; rememberVehicle = vt; rememberThird = third;
        }

        public static Vector3 WorldToScreen(Camera cam, Vector3 world)
        {
            if (cam == null) return Vector3.zero;
            bool recent = cam == rememberCam && Time.frameCount - rememberFrame <= 2;
            bool alreadyOn = (applied && appliedCam == cam) || (shiftFrame == Time.frameCount && shifted.Contains(cam));
            if (!recent || alreadyOn) return cam.WorldToScreenPoint(world);
            if (rememberScreen)
            {
                // Off-centre projection: m02/m12 += 2 * shift moves the picture by -shift of its size.
                var sp = cam.WorldToScreenPoint(world);
                if (sp.z > 0f) { sp.x -= shiftX * cam.pixelWidth; sp.y -= shiftY * cam.pixelHeight; }
                return sp;
            }
            if (rememberVehicle == null) return cam.WorldToScreenPoint(world);
            var ct = cam.transform; var p = rememberPose; var vt = rememberVehicle;
            Vector3 pos = ct.position; Quaternion rot = ct.rotation;
            Vector3 off = vt.TransformDirection(new Vector3(p.X, p.Y, p.Z));
            Quaternion r = rememberThird
                ? Quaternion.AngleAxis(p.Yaw, ct.up) * Quaternion.AngleAxis(p.Pitch, ct.right) * Quaternion.AngleAxis(-p.Roll, ct.forward)
                : Quaternion.AngleAxis(p.Yaw, vt.up) * Quaternion.AngleAxis(p.Pitch, vt.right) * Quaternion.AngleAxis(-p.Roll, vt.forward);
            ct.SetPositionAndRotation(pos + off, r * rot);
            var res = cam.WorldToScreenPoint(world);
            ct.SetPositionAndRotation(pos, rot);
            return res;
        }

        // Screen views: an off-centre projection shifts the whole picture without changing perspective. The sky
        // camera (SkySync) gets the same shift. Both go back to Unity's own projection at the end of the frame.
        static float shiftX, shiftY; static int shiftFrame = -1;
        static readonly System.Collections.Generic.List<Camera> shifted = new System.Collections.Generic.List<Camera>();
        static void Shift(Camera cam)
        {
            shiftFrame = Time.frameCount;
            cam.ResetProjectionMatrix();
            var m = cam.projectionMatrix;
            m.m02 += 2f * shiftX; m.m12 += 2f * shiftY;
            cam.projectionMatrix = m;
            if (!shifted.Contains(cam)) shifted.Add(cam);
        }
        // SkySync: after PreCull(main), the background camera follows a screen shift too.
        public static void ShiftAlso(Camera cam) { if (shiftFrame == Time.frameCount && cam != null) Shift(cam); }

        // End of frame: put the camera back where the game left it, unless something else already moved it
        // (CameraBlend restores its own pose after drawing; then there's nothing of ours left on it).
        public static void Restore()
        {
            if (shifted.Count > 0)
            {
                foreach (var c in shifted) if (c != null) c.ResetProjectionMatrix();
                shifted.Clear();
            }
            if (!applied) return;
            applied = false;
            if (appliedCam == null) return;
            var ct = appliedCam.transform;
            if ((ct.localPosition - writtenLocalPos).sqrMagnitude < 1e-10f && Quaternion.Angle(ct.localRotation, writtenLocalRot) < 0.01f)
            {
                ct.localPosition = savedLocalPos; ct.localRotation = savedLocalRot;
            }
        }

        static readonly WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();
        public static IEnumerator EndOfFrameLoop()
        {
            while (true)
            {
                yield return endOfFrame;
                try { Restore(); } catch { }
            }
        }

        // First-person zoom blend: the seat camera's mounted weapon aim, or the player's own camera's zoom.
        static float AimT(Camera cam, MountedWeapon mw, FpsActorController ctrl)
        {
            if (mw != null && mw.aimCamera == cam && mwAimField != null) return Mathf.Clamp01((float)mwAimField.GetValue(mw));
            var fp = PlayerFpParent.instance;
            if (cam == ctrl.fpCamera && fp != null && fovRatioField != null) return Mathf.Clamp01((float)fovRatioField.GetValue(fp));
            return SeatZoom.On(cam) ? SeatZoom.Raised : 0f;
        }

        public static string DiagLine()
        {
            var p = Last;
            return "\nMotion: " + State + (State.Contains(",") ? "  y " + (p.Y * 100f).ToString("0.0") + " cm, pitch " + p.Pitch.ToString("0.0") + "°, roll " + p.Roll.ToString("0.0") + "°, yaw " + p.Yaw.ToString("0.0") + "°" : "");
        }
    }
}
