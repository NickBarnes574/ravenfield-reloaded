// Optional War Thunder-style land vehicle controls:
//  - Camera: free orbit around the vehicle that stays put when the hull turns (right stick).
//  - Aiming: the turret and gun turn toward where the camera looks, at a limited traverse speed.
//    The centre dot is where you aim; the gun ring shows where the gun points right now.
//  - Driving: throttle and steering ramp in and out for a heavier feel.
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class TankControls
    {
        static Camera cam;
        static Vector3 smoothPivot, pivotVel;

        // The turret can be its own rigidbody joined to the hull, so check more than the hierarchy.
        internal static bool IsOwn(Collider c, Vehicle veh)
        {
            if (c.transform.IsChildOf(veh.transform)) return true;
            if (c.GetComponentInParent<Vehicle>() == veh) return true;
            var rb = c.attachedRigidbody;
            if (rb != null && (rb == veh.rigidbody || rb.GetComponentInParent<Vehicle>() == veh)) return true;
            var a = LocalPlayer.actor;
            return a != null && c.transform.IsChildOf(a.transform);
        }
        const float MaxLookUp = 82f, OrbitLowest = 12f;
        static float roofHeight, baseDist, yaw, pitch, dist, height, baseFov = -1f;
        public static Vector3 AimPoint;
        public static float AimDistance;
        static float aimTime = -10f;
        public static bool AimValid => Time.time - aimTime < 0.25f;
        public static bool CameraActive => cam != null && Time.time - aimTime < 0.25f;

        // Modern camera + aiming: land vehicles, boats and emplacements in Modern land mode; aircraft gunner
        // seats in Modern aircraft mode (plane pilots have their own flight camera).
        public static bool WantsCamera(bool air) => air ? Plugin.Instance.AircraftModern && !ModernFlight.Active : Plugin.Instance.LandModern;
        static bool ModernHere => WantsCamera(Extras.InAircraft());

        // World-space box around the vehicle's solid colliders (turret included).
        static Bounds VehicleBounds(Vehicle veh, Vector3 centre)
        {
            var b = new Bounds(centre, Vector3.one);
            bool any = false;
            foreach (var c in veh.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            // Ignore stray far-away colliders (antennas, attachments) by capping the size.
            if (b.extents.magnitude > 12f) b = new Bounds(centre, new Vector3(6f, 4f, 9f));
            return b;
        }

        public static void Reset()
        {
            if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov;
            cam = null; baseFov = -1f;
        }

        // Called just before the land vehicle's third-person camera renders, with the game's pose.
        public static void Apply(Camera c, Seat seat, Vector3 pos0, Quaternion rot0)
        {
            var veh = seat.vehicle;
            Vector3 rawPivot = VehicleFrame.SmoothCom(veh);   // interpolated (CAM-1); worldCenterOfMass follows the physics step
            if (c != cam)
            {
                smoothPivot = rawPivot; pivotVel = Vector3.zero;
                Reset();
                cam = c; baseFov = c.fieldOfView;
                // The game's chase camera hangs off the gun, so its pose depends on where the gun last pointed.
                // Use only its distance, and start level-ish looking the way the camera faced.
                // Size the orbit from the vehicle itself so the aim line passes over the roof, like War Thunder:
                // the vehicle sits below the reticle instead of under it.
                // Size from the vehicle's own space (CAM-1): no longer depends on its heading, no 12 m cap.
                var vf = VehicleFrame.Get(veh);
                float roof, radius;
                if (vf.Valid)
                {
                    Vector3 com = veh.rigidbody != null ? veh.rigidbody.centerOfMass : Vector3.zero;
                    roof = Mathf.Max(0.8f, (vf.Body.MaxY - com.y) * veh.transform.lossyScale.y);
                    radius = Mathf.Max(1.5f, vf.FootprintRadius * veh.transform.lossyScale.x);
                }
                else
                {
                    Bounds bb = VehicleBounds(veh, rawPivot);
                    roof = Mathf.Max(0.8f, bb.max.y - rawPivot.y);
                    radius = Mathf.Max(1.5f, new Vector2(bb.extents.x, bb.extents.z).magnitude);
                }
                roofHeight = roof;
                baseDist = radius * 2.3f + 1.5f;
                // Adaptive framing (CAM-2): distance from the whole body's size and the camera FOV.
                VehCategory catA; CategoryProfile prA;
                float adaptive = VehicleFrame.AdaptiveDistance(veh, vf, baseFov, out catA, out prA);
                if (adaptive > 0f) baseDist = adaptive;
                height = roof;
                Vector3 f = rot0 * Vector3.forward;
                yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-f.y, -1f, 1f)) * Mathf.Rad2Deg, 2f, 12f);
            }

            float dt = Time.deltaTime;
            // Follow the hull softly so bumps and jumps don't bounce the camera: tight sideways, loose vertically.
            if (dt > 0f)
            {
                Vector3 flat = Vector3.SmoothDamp(new Vector3(smoothPivot.x, 0, smoothPivot.z), new Vector3(rawPivot.x, 0, rawPivot.z), ref pivotVel, 0.04f, Mathf.Infinity, dt);
                float y = Mathf.Lerp(smoothPivot.y, rawPivot.y, 1f - Mathf.Exp(-dt / 0.35f));
                if (Extras.InAircraft()) { flat = new Vector3(rawPivot.x, 0, rawPivot.z); y = rawPivot.y; } // aircraft move too fast to lag
                smoothPivot = new Vector3(flat.x, y, flat.z);
                // Never fall too far behind (teleports, very fast vehicles).
                if ((smoothPivot - rawPivot).sqrMagnitude > 25f) smoothPivot = rawPivot;
            }
            Vector3 pivot = smoothPivot;
            Vector2 look = MenuNav.MenuMode ? Vector2.zero : Plugin.LookDegrees;
            yaw = Mathf.Repeat(yaw + look.x * dt, 360f);
            // Look almost straight up (AA guns, APC autocannons) and well down. The gun itself still stops at
            // its own elevation limits; the gun reticle shows where it really points.
            pitch = Mathf.Clamp(pitch - look.y * dt, -MaxLookUp, 50f);

            Quaternion q = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 fwd = q * Vector3.forward;
            // Per-class distance and height (v0.67.11), blended toward the aim values while LT zooms.
            var cp = CameraSettings.Of(veh);
            float ze = CameraModel.SmoothStep(CamAim.T);
            height = roofHeight + CameraSettings.TankBaseHeight + CameraModel.Height(cp, ze);
            dist = baseDist * CameraModel.Distance(cp, ze); // live, so the setting applies straight away
            // Past a shallow upward angle the camera stops swinging down behind the vehicle (it would dig
            // into the ground) and just tilts up from there.
            // Aim angle swings the orbit position only: the view direction is the aim (the reticle sits at screen centre),
            // so the camera rises over the vehicle and the vehicle sits lower in the frame.
            float orbitPitch = Mathf.Clamp(Mathf.Max(pitch, -OrbitLowest) + CameraModel.Angle(cp, ze), -OrbitLowest, 80f);
            Vector3 orbitFwd = Quaternion.Euler(orbitPitch, yaw, 0f) * Vector3.forward;
            Vector3 pos = pivot + Vector3.up * height - orbitFwd * dist + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * cp.Side;   // side: per-vehicle override (CAM-5)

            // Keep the camera out of its own vehicle, terrain and buildings (CAM-1: sphere cast, pull in at once, ease out).
            Vector3 from = pivot + Vector3.up * Mathf.Max(1f, height * 0.5f);
            pos = CameraClearance.Resolve(c, veh, from, pos, "War Thunder");

            // LT zooms the camera (like War Thunder's zoom), keeping the orbit.
            if (baseFov > 0f) c.fieldOfView = CameraModel.ThirdAimFov(cp, baseFov, c.aspect, CamAim.T);

            c.transform.SetPositionAndRotation(pos, q);

            // Aim point: what's under the centre of the screen, ignoring our own vehicle and anything
            // between the camera and the vehicle.
            float best = 1500f; Vector3 p = pos + fwd * 1000f;
            float minDist = Vector3.Dot(pivot - pos, fwd);
            foreach (var h in Physics.RaycastAll(pos, fwd, 1500f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsOwn(h.collider, veh) || h.distance < minDist) continue;
                if (h.distance < best) { best = h.distance; p = h.point; }
            }
            AimPoint = p;
            AimDistance = best < 1500f ? (p - pivot).magnitude : 0f;
            aimTime = Time.time;
            LogPeriodically();
        }

        // Replaces TankTurret's player input: turn toward the aim point at the configured speeds.
        public static bool TurretInput(TankTurret t, ref Vector2 result)
        {
            if (!ModernHere || !AimValid || t.user == null || t.user != LocalPlayer.actor) return false;
            Transform m = t.CurrentMuzzle();
            if (m == null) return false;
            Vector3 local = m.InverseTransformDirection(AimPoint - m.position);
            float yawErr = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitchErr = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            dbgYawErr = yawErr; dbgPitchErr = pitchErr; dbgTurret = t.GetType().Name; dbgTime = Time.time;
            float dt = Time.deltaTime;
            float yr = Plugin.Instance.TurretTraverse * dt, pr = Plugin.Instance.TurretElevation * dt;
            result = new Vector2(Mathf.Clamp(yawErr * 4f * dt, -yr, yr), Mathf.Clamp(pitchErr * 4f * dt, -pr, pr));
            dbgInput = result;
            LogPeriodically();
            return true;
        }

        // Plain mounted turrets (boat guns, emplacements, door guns) add the input to their bearing (yaw)
        // and pitch joints in degrees per frame: turn toward the aim point at a fast but limited rate.
        public static bool MountedInput(MountedTurret t, ref Vector2 result)
        {
            if (!ModernHere || !AimValid || t.user == null || t.user != LocalPlayer.actor) return false;
            if (t.bearingTransform == null || t.pitchTransform == null) return false;
            Transform m = t.CurrentMuzzle();
            if (m == null) return false;
            Vector3 to = AimPoint - m.position, f = m.forward;
            Vector3 up = t.bearingTransform.up, right = t.pitchTransform.right;
            float yawErr = Vector3.SignedAngle(Vector3.ProjectOnPlane(f, up), Vector3.ProjectOnPlane(to, up), up);
            float pitchErr = Vector3.SignedAngle(Vector3.ProjectOnPlane(f, right), Vector3.ProjectOnPlane(to, right), -right);
            float dt = Time.deltaTime;
            float yr = Mathf.Max(Plugin.Instance.TurretTraverse, 120f) * dt, pr = Mathf.Max(Plugin.Instance.TurretElevation, 80f) * dt;
            float k = Mathf.Min(1f, 15f * dt);
            result = new Vector2(Mathf.Clamp(Mathf.Abs(yawErr) * k > yr ? yawErr : yawErr * k, -yr, yr), Mathf.Clamp(Mathf.Abs(pitchErr) * k > pr ? pitchErr : pitchErr * k, -pr, pr));
            dbgYawErr = yawErr; dbgPitchErr = pitchErr; dbgTurret = "mounted turret"; dbgTime = Time.time; dbgInput = result;
            NotDrivingReason = "";
            return true;
        }

        static float dbgYawErr, dbgPitchErr, dbgTime = -10f;
        static Vector2 dbgInput;
        static string dbgTurret = "";

        public static string DebugText()
        {
            var a = LocalPlayer.actor;
            if (a == null || !a.IsSeated() || a.seat.vehicle == null) return "";
            var seat = a.seat; var v = seat.vehicle;
            var c = LocalPlayer.controller != null ? LocalPlayer.controller.GetActiveCamera() : null;
            string camKind = c == null ? "none" : c == seat.thirdPersonCamera ? (c.GetComponent<ThirdPersonCameraLook>() != null ? "3rd (game look script)" : "3rd (fixed)") : "1st/other";
            float speed = v.rigidbody != null ? v.rigidbody.velocity.magnitude * 3.6f : 0f;
            string s = $"Vehicle: {v.gameObject.name.Replace("(Clone)", "")} [{v.GetType().Name}]  seat weapon: {(seat.activeWeapon != null ? seat.activeWeapon.GetType().Name : "none")}  {speed:0} km/h\n" +
                       $"Camera: {camKind}  WT cam: {(CameraActive ? "active" : "off")}  orbit yaw {yaw:0} pitch {pitch:0}";
            if (Time.time - dbgTime < 0.3f)
                s += $"\nWT aim ({dbgTurret}): yaw error {dbgYawErr:0.0}°  pitch error {dbgPitchErr:0.0}°  input {dbgInput.x:0.00},{dbgInput.y:0.00}";
            else if (ModernHere) s += "\nWT aim: not driving this weapon (" + NotDrivingReason + ")";
            return s;
        }

        // Stabilized turrets (most vanilla tanks and APCs) rotate their aim around the active camera's
        // up/right axes by the input (in degrees). Feed them the angle from where the gun points now to the
        // aim point, limited to the traverse speeds. Measured from the real gun each frame, so no drift.
        static readonly System.Reflection.FieldInfo lookDirField = AccessTools.Field(typeof(MountedStabilizedTurret), "lookDirection");

        // Stabilized turrets (vanilla tanks and APCs) keep a world-space "look direction" and swing the
        // turret and gun to match it every frame (with their own limits). Instead of faking stick input,
        // steer that look direction toward the aim point at the traverse/elevation speeds, and give zero input.
        public static string NotDrivingReason = "";
        // Steering a stabilized turret: called before its Update. Returns true when the mod is aiming it
        // (the plugin then zeroes the look input the turret would otherwise add on top).
        public static bool SteerStabilized(MountedStabilizedTurret t)
        {
            if (!ModernHere) { NotDrivingReason = "aiming setting off"; return false; }
            if (t.user == null || t.user != LocalPlayer.actor) { NotDrivingReason = "not your turret"; return false; }
            if (!AimValid) { NotDrivingReason = "no aim point (Modern camera not active)"; return false; }
            if (t.pitchTransform == null || lookDirField == null) { NotDrivingReason = "turret has no pitch part"; return false; }
            Quaternion cur = t.pitchTransform.rotation; // the game resets its look direction to this every frame
            if (t.useMaxTurnSpeed && t.maxTurnSpeed <= 0f) { lookDirField.SetValue(t, cur); dbgTime = Time.time; NotDrivingReason = ""; return true; }      // nobody at the gun (OwnTank): it stays where it is
            Vector3 f0 = cur * Vector3.forward;
            Vector3 f1 = (AimPoint - t.pitchTransform.position).normalized;
            float yaw0 = Mathf.Atan2(f0.x, f0.z) * Mathf.Rad2Deg, yaw1 = Mathf.Atan2(f1.x, f1.z) * Mathf.Rad2Deg;
            float pit0 = Mathf.Asin(Mathf.Clamp(f0.y, -1f, 1f)) * Mathf.Rad2Deg, pit1 = Mathf.Asin(Mathf.Clamp(f1.y, -1f, 1f)) * Mathf.Rad2Deg;
            float yawErr = Mathf.DeltaAngle(yaw0, yaw1), pitchErr = pit1 - pit0;
            float dt = Time.deltaTime;
            float yr = Plugin.Instance.TurretTraverse * dt, pr = Plugin.Instance.TurretElevation * dt;
            float k = Mathf.Min(1f, 12f * dt); // ease over the last few degrees
            float dy = Mathf.Clamp(Mathf.Abs(yawErr) * k > yr ? yawErr : yawErr * Mathf.Max(k, Mathf.Min(1f, yr / Mathf.Max(0.001f, Mathf.Abs(yawErr)))), -yr, yr);
            float dp = Mathf.Clamp(Mathf.Abs(pitchErr) * k > pr ? pitchErr : pitchErr * Mathf.Max(k, Mathf.Min(1f, pr / Mathf.Max(0.001f, Mathf.Abs(pitchErr)))), -pr, pr);
            Vector3 dir = Quaternion.Euler(-Mathf.Clamp(pit0 + dp, -85f, 85f), yaw0 + dy, 0f) * Vector3.forward;
            lookDirField.SetValue(t, Quaternion.LookRotation(dir, Vector3.up));
            dbgYawErr = yawErr; dbgPitchErr = pitchErr; dbgTurret = "stabilized turret"; dbgTime = Time.time; dbgInput = new Vector2(dy, dp);
            NotDrivingReason = "";
            LogPeriodically();
            return true;
        }

        static float nextLog;
        static void LogPeriodically()
        {
            if (!Plugin.DebugOverlay || Time.unscaledTime < nextLog) return;
            nextLog = Time.unscaledTime + 1f;
            Plugin.Log.LogInfo("[WT] " + DebugText().Replace("\n", " | "));
        }

        public static bool DrivingTurret => Time.time - dbgTime < 0.3f;

        // You are turning a turret by looking: both marks show (TurretSight.cs), zoomed or not.
        public static bool Sighting => CameraActive && ModernHere && DrivingTurret;

        public static void DrawAimDot()
        {
            if (Event.current.type != EventType.Repaint || !Sighting) return;
            if (Reticles.AimModern) { TurretSight.DrawAim(new Vector2(Screen.width / 2f, Screen.height / 2f), Screen.height / 1080f, AimDistance); return; }
            Reticles.DrawAim(new Vector2(Screen.width / 2f, Screen.height / 2f), Screen.height / 1080f, AimDistance);
        }

        // ---- driving ----
        static float throttle, steer;
        public static Vector2 ShapeDriving(Vector2 raw, float dt)
        {
            var a = LocalPlayer.actor;
            Vehicle v = a != null && a.IsSeated() ? a.seat.vehicle : null;
            float speed = v != null && v.rigidbody != null ? v.rigidbody.velocity.magnitude : 0f;
            // Throttle: builds up slowly, lets off a bit quicker; reversing direction passes through zero.
            float tRate = Mathf.Abs(raw.y) > Mathf.Abs(throttle) && Mathf.Sign(raw.y) == Mathf.Sign(throttle) || throttle == 0f ? 1.1f : 2.2f;
            throttle = Mathf.MoveTowards(throttle, raw.y, tRate * dt);
            // Steering: eases in, and is gentler at speed.
            float sTarget = raw.x * Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(speed / 18f));
            steer = Mathf.MoveTowards(steer, sTarget, 2.5f * dt);
            return new Vector2(steer, throttle);
        }
        public static void ResetDriving() { throttle = 0f; steer = 0f; }
    }

    [HarmonyPatch(typeof(MountedStabilizedTurret), "Update")]
    internal static class StabilizedTurretUpdatePatch
    {
        static void Prefix(MountedStabilizedTurret __instance)
        {
            bool steering = false;
            try { steering = TankControls.SteerStabilized(__instance); }
            catch (System.Exception e) { TankControls.NotDrivingReason = "error: " + e.Message; }
            Plugin.SuppressLook = steering;
        }
        static void Postfix() { Plugin.SuppressLook = false; }
    }

    [HarmonyPatch(typeof(MountedTurret), "GetInput")]
    internal static class MountedTurretInputPatch
    {
        static bool Prefix(MountedTurret __instance, ref Vector2 __result)
        {
            try { return !TankControls.MountedInput(__instance, ref __result); }
            catch { return true; }
        }
    }

    [HarmonyPatch(typeof(TankTurret), "GetInput")]
    internal static class TankTurretInputPatch
    {
        static bool Prefix(TankTurret __instance, ref Vector2 __result)
        {
            try { return !TankControls.TurretInput(__instance, ref __result); }
            catch { return true; }
        }
    }
}
