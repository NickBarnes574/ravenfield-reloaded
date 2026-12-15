// Modern plane controls (optional, "Modern" aircraft mode), in the style of mouse-aim flight:
// the right stick moves an aim direction in the world, and an autopilot rolls and pulls the plane
// toward it. The left stick still gives throttle and rudder. Hold RB to look around without
// changing the aim. Works in third person (orbit camera behind the aim) and first person.
using UnityEngine;

namespace RavenfieldController
{
    internal static class ModernFlight
    {
        static Vehicle plane;   // the piloted aircraft (Airplane or Helicopter)
        public static bool IsHeli => plane is Helicopter;
        public static Vector2 HeliStick; // left stick while flying a helicopter
        static float aimYaw, aimPitch;      // world aim direction (pitch positive = down, like the camera)
        static float lookYaw, lookPitch;    // free-look camera direction while RB is held
        static bool wasFreeLook;
        static Camera cam;
        static float baseFov = -1f, dist, height;
        static Vector3 pivotLocal;

        public static bool Active { get; private set; }
        public static float ManualRoll; // left stick x: overrides the autopilot's roll while held
        public static bool SuppressLook => Active && !Plugin.FreeLookActive;
        public static Vector3 AimDir => Quaternion.Euler(aimPitch, aimYaw, 0f) * Vector3.forward;

        static Vehicle PilotedPlane()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || !a.IsSeated() || a.seat.vehicle == null) return null;
            var v = a.seat.vehicle;
            if (!(v is Airplane) && !(v is Helicopter)) return null;
            return v.Driver() == a ? v : null;
        }

        // Every frame, from the plugin's input update.
        public static void Update(float dt)
        {
            var p = PilotedPlane();
            if (p != null && !(p is Helicopter ? Plugin.Instance.HeliModern : Plugin.Instance.PlaneModern)) p = null;
            if (p == null) { Active = false; plane = null; ResetCamera(); return; }
            if (p != plane)
            {
                plane = p;
                Vector3 f = p.transform.forward;
                aimYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                aimPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, -85f, 85f);
            }
            Active = true;

            Vector2 look = MenuNav.MenuMode ? Vector2.zero : Plugin.LookDegrees;
            bool free = Plugin.FreeLookActive;
            if (free && !wasFreeLook) { lookYaw = aimYaw; lookPitch = aimPitch; }
            wasFreeLook = free;
            if (free)
            {
                lookYaw = Mathf.Repeat(lookYaw + look.x * dt, 360f);
                lookPitch = Mathf.Clamp(lookPitch - look.y * dt, -80f, 80f);
            }
            else
            {
                float aimSpeed = Plugin.AimHeld ? 0.35f : 0.75f; // calmer than on-foot look; much finer while zoomed
                aimYaw = Mathf.Repeat(aimYaw + look.x * aimSpeed * dt, 360f);
                aimPitch = Mathf.Clamp(aimPitch - look.y * aimSpeed * dt, -85f, 85f);
            }
        }

        // Added to the plane's input vector (yaw, throttle, roll, pitch). Game conventions:
        // yaw + = nose right, roll + = roll right, pitch + = nose down.
        public static Vector4 Autopilot()
        {
            if (plane == null) return Vector4.zero;
            if (IsHeli) return HeliAutopilot((Helicopter)plane);
            var t = plane.transform;
            Vector3 dir = AimDir;
            Vector3 local = t.InverseTransformDirection(dir);
            float sens = Plugin.Instance.FlightAssist;
            float off = Vector3.Angle(t.forward, dir);
            if (local.z < 0f)
            {
                // Aim is behind: roll toward it and pull.
                if (Mathf.Abs(local.x) < 0.2f) local.x = local.x < 0f ? -0.2f : 0.2f;
                local.y = Mathf.Max(local.y, 0.5f);
            }
            float yaw = Mathf.Clamp(local.x * sens, -1f, 1f);
            float pitchUp = Mathf.Clamp(local.y * sens, -1f, 1f);
            float aggressiveRoll = Mathf.Clamp(local.x * sens, -1f, 1f);
            float levelRoll = Mathf.Clamp(t.right.y * 2f, -1f, 1f); // right wing up -> roll right
            float roll = Mathf.Lerp(levelRoll, aggressiveRoll, Mathf.InverseLerp(0f, 10f, off));
            // Manual roll on the left stick takes over from the autopilot (pitch still follows the aim).
            float manual = Mathf.Clamp01((Mathf.Abs(ManualRoll) - 0.1f) / 0.4f);
            roll *= 1f - manual;

            // Damping from the current rotation speed, so it settles instead of wobbling.
            Vector3 av = plane.rigidbody != null ? t.InverseTransformDirection(plane.rigidbody.angularVelocity) : Vector3.zero;
            float vPitch = -pitchUp - av.x * 0.3f;
            float vYaw = yaw * 0.6f - av.y * 0.3f;
            float vRoll = roll + av.z * 0.15f * (1f - manual);
            return new Vector4(Mathf.Clamp(vYaw, -1f, 1f), 0f, Mathf.Clamp(vRoll, -1f, 1f), Mathf.Clamp(vPitch, -1f, 1f));
        }

        // Helicopter: the nose turns to face the aim. Left stick up = fly toward the aim (climbing or
        // diving along it), down = back off, centred = hover in place. Left stick left/right = strafe.
        // Hold LT to point the nose at the aim for shooting. Game conventions as for planes, and
        // throttle (collective) 0 = hover thrust.
        static Vector4 HeliAutopilot(Helicopter h)
        {
            var t = h.transform;
            var rb = h.rigidbody;
            if (rb == null) return Vector4.zero;
            float sens = Plugin.Instance.FlightAssist / 5f;
            Vector3 dir = AimDir;
            Vector3 vel = rb.velocity;
            Vector3 av = t.InverseTransformDirection(rb.angularVelocity);

            // Heading toward the aim.
            float heading = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg;
            float yawErr = Mathf.DeltaAngle(heading, aimYaw);
            float vYaw = Mathf.Clamp(yawErr / 25f * sens, -1f, 1f) - av.y * 0.6f;

            // Wanted velocity.
            Vector3 hf = new Vector3(t.forward.x, 0, t.forward.z).normalized, hr = new Vector3(hf.z, 0, -hf.x);
            Vector3 flatAim = new Vector3(dir.x, 0, dir.z);
            if (flatAim.sqrMagnitude < 0.01f) flatAim = hf; else flatAim.Normalize();
            float fwdStick = HeliStick.y;
            float speed = fwdStick >= 0f ? fwdStick * 65f : fwdStick * 12f;
            Vector3 want = flatAim * speed * Mathf.Sqrt(Mathf.Max(0f, 1f - dir.y * dir.y)) + hr * HeliStick.x * 16f;
            float wantVs = fwdStick > 0.05f ? Mathf.Clamp(dir.y * speed, -15f, 15f) : 0f;

            // Lean (nose down / bank) to get there.
            Vector3 err = want - new Vector3(vel.x, 0, vel.z);
            float eF = Vector3.Dot(err, hf), eR = Vector3.Dot(err, hr);
            float pitchTarget = Mathf.Clamp(eF * 1.2f, -25f, 30f);   // nose down positive
            float rollTarget = Mathf.Clamp(eR * 1.5f, -25f, 25f);    // right positive
            if (Plugin.AimHeld) pitchTarget = Mathf.Clamp(aimPitch, -30f, 45f); // point the guns at the aim
            float pitchNow = Mathf.Asin(Mathf.Clamp(-t.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float rollNow = Mathf.Asin(Mathf.Clamp(-t.right.y, -1f, 1f)) * Mathf.Rad2Deg;
            float vPitch = Mathf.Clamp((pitchTarget - pitchNow) * 0.05f * sens, -1f, 1f) - av.x * 0.5f;
            float vRoll = Mathf.Clamp((rollTarget - rollNow) * 0.05f * sens, -1f, 1f) + av.z * 0.5f;

            // Collective: hold the wanted climb rate.
            float power = 1f;
            try { if (h.engine != null) power = Mathf.Max(0.2f, h.engine.power); } catch { }
            float rf = Mathf.Max(0.5f, h.rotorForce);
            float up = Mathf.Max(0.4f, t.up.y);
            float accel = Mathf.Clamp((wantVs - vel.y) * 1.2f, -8f, 8f);
            float coll = ((9.81f + accel) / up - 9.31f) / rf;
            // The game multiplies all input by engine power afterwards; undo that for the collective.
            coll /= power;

            return new Vector4(Mathf.Clamp(vYaw, -1f, 1f), Mathf.Clamp(coll, -1f, 1f), Mathf.Clamp(vRoll, -1f, 1f), Mathf.Clamp(vPitch, -1f, 1f));
        }

        // ---------- third-person camera ----------
        public static void ApplyCamera(Camera c, Seat seat)
        {
            var veh = seat.vehicle;
            if (c != cam)
            {
                ResetCamera();
                cam = c; baseFov = c.fieldOfView;
                pivotLocal = Vector3.zero;
                // Size from the aircraft's own space (CAM-1), pivot at the body centre instead of the origin.
                var vf = VehicleFrame.Get(veh);
                if (vf.Valid)
                {
                    pivotLocal = new Vector3(vf.Body.Cx, vf.Body.Cy, vf.Body.Cz);
                    dist = Mathf.Clamp(vf.FootprintRadius * veh.transform.lossyScale.x, 3f, 20f) * 2.2f + 4f;
                    height = Mathf.Clamp(vf.Body.MaxY - vf.Body.Cy, 1f, 6f) + 1.5f;
                }
                else
                {
                Vector3 pivot0 = veh.transform.position;
                Bounds b = new Bounds(pivot0, Vector3.one);
                bool any = false;
                foreach (var col in veh.GetComponentsInChildren<Collider>())
                {
                    if (col.isTrigger || !col.enabled) continue;
                    if (!any) { b = col.bounds; any = true; } else b.Encapsulate(col.bounds);
                }
                float radius = Mathf.Clamp(new Vector2(b.extents.x, b.extents.z).magnitude, 3f, 20f);
                dist = radius * 2.2f + 4f;
                height = Mathf.Clamp(b.max.y - pivot0.y, 1f, 6f) + 1.5f;
                }
                // Adaptive framing (CAM-2): distance from the whole body's size and the camera FOV.
                VehCategory catA; CategoryProfile prA;
                float adaptive = VehicleFrame.AdaptiveDistance(veh, vf, baseFov, out catA, out prA);
                if (adaptive > 0f) dist = adaptive;
            }
            Vector3 pivot = veh.transform.TransformPoint(pivotLocal);
            bool free = Plugin.FreeLookActive;
            Quaternion q = free ? Quaternion.Euler(lookPitch, lookYaw, 0f) : Quaternion.Euler(aimPitch, aimYaw, 0f);
            Vector3 fwd = q * Vector3.forward;
            // Per-class distance, height and FOV (v0.67.11), blended toward the aim values while LT zooms.
            var cp = CameraSettings.Of(veh);
            float ze = CameraModel.SmoothStep(CamAim.T);
            // Aim angle swings the orbit position only; the view keeps looking along the aim (reticle at screen centre).
            float ang = CameraModel.Angle(cp, ze);
            Vector3 orbitFwd = ang != 0f ? Quaternion.AngleAxis(ang, q * Vector3.right) * fwd : fwd;
            Vector3 pos = pivot + Vector3.up * (height + CameraModel.Height(cp, ze)) - orbitFwd * dist * CameraModel.Distance(cp, ze);
            pos += q * Vector3.right * cp.Side;   // per-vehicle side offset (CAM-5)
            if (baseFov > 0f) c.fieldOfView = CameraModel.ThirdAimFov(cp, baseFov, c.aspect, CamAim.T);
            // Own body, terrain and buildings (CAM-1; this mode had no collision before).
            pos = CameraClearance.Resolve(c, veh, pivot, pos, "War Thunder flight");
            c.transform.SetPositionAndRotation(pos, q);
        }

        static void ResetCamera()
        {
            if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov;
            cam = null; baseFov = -1f;
        }

        // Aim reticle where the autopilot is steering (in any view).
        public static void DrawReticle()
        {
            if (!Active || plane == null) return;
            var ctrl = LocalPlayer.controller;
            var c = ctrl != null ? ctrl.GetActiveCamera() : null;
            if (c == null) return;
            Vector3 sp = c.WorldToScreenPoint(c.transform.position + AimDir * 1000f);
            if (sp.z <= 0f) return;
            Reticles.DrawAim(new Vector2(sp.x, Screen.height - sp.y), Screen.height / 1080f, 0f);
            // Nose marker when the seat has no gun to show.
            var a = LocalPlayer.actor;
            if (a != null && a.seat != null && !SeatCaps.Current.MountedReticle && c == a.seat.thirdPersonCamera && Reticles.ThirdPersonShown(TacticalArt.Zoomed(CamAim.T)))
            {
                Vector3 np = c.WorldToScreenPoint(plane.transform.position + plane.transform.forward * 1000f);
                if (np.z > 0f)
                {
                    var gp = new Vector2(np.x, Screen.height - np.y);
                    Reticles.DrawGun(gp, Screen.height / 1080f, 1f, VehicleWeaponKind.Gun, TacticalArt.Zoomed(CamAim.T));
                    Reticles.DrawStatus(gp, Screen.height / 1080f, plane, null);
                }
            }
        }
    }
}
