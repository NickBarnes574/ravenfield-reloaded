// Modern plane controls (optional, "Modern" aircraft mode), in the style of mouse-aim flight:
// the right stick moves an aim direction in the world, and an autopilot rolls and pulls the plane
// toward it. The left stick still gives throttle and rudder. Hold RB to look around without
// changing the aim. Works in third person (orbit camera behind the aim) and first person.
using UnityEngine;

namespace RavenfieldController
{
    internal static class ModernFlight
    {
        static Airplane plane;
        static float aimYaw, aimPitch;      // world aim direction (pitch positive = down, like the camera)
        static float lookYaw, lookPitch;    // free-look camera direction while RB is held
        static bool wasFreeLook;
        static Camera cam;
        static float baseFov = -1f, zoom, dist, height;

        public static bool Active { get; private set; }
        public static float ManualRoll; // left stick x: overrides the autopilot's roll while held
        public static bool SuppressLook => Active && !Plugin.FreeLookActive;
        public static Vector3 AimDir => Quaternion.Euler(aimPitch, aimYaw, 0f) * Vector3.forward;

        static Airplane PilotedPlane()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || !a.IsSeated() || a.seat.vehicle == null) return null;
            var p = a.seat.vehicle as Airplane;
            return p != null && p.Driver() == a ? p : null;
        }

        // Every frame, from the plugin's input update.
        public static void Update(float dt)
        {
            var p = Plugin.Instance.AircraftModern ? PilotedPlane() : null;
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

        // ---------- third-person camera ----------
        public static void ApplyCamera(Camera c, Seat seat)
        {
            var veh = seat.vehicle;
            Vector3 pivot = veh.transform.position;
            if (c != cam)
            {
                ResetCamera();
                cam = c; baseFov = c.fieldOfView;
                Bounds b = new Bounds(pivot, Vector3.one);
                bool any = false;
                foreach (var col in veh.GetComponentsInChildren<Collider>())
                {
                    if (col.isTrigger || !col.enabled) continue;
                    if (!any) { b = col.bounds; any = true; } else b.Encapsulate(col.bounds);
                }
                float radius = Mathf.Clamp(new Vector2(b.extents.x, b.extents.z).magnitude, 3f, 20f);
                dist = radius * 2.2f + 4f;
                height = Mathf.Clamp(b.max.y - pivot.y, 1f, 6f) + 1.5f;
            }
            float dt = Time.deltaTime;
            bool free = Plugin.FreeLookActive;
            Quaternion q = free ? Quaternion.Euler(lookPitch, lookYaw, 0f) : Quaternion.Euler(aimPitch, aimYaw, 0f);
            Vector3 fwd = q * Vector3.forward;
            Vector3 pos = pivot + Vector3.up * height - fwd * dist * Plugin.Instance.AircraftChaseDistance;
            zoom = Mathf.MoveTowards(zoom, Plugin.AimHeld ? 1f : 0f, dt * 5f);
            if (baseFov > 0f) c.fieldOfView = Mathf.Lerp(baseFov, baseFov * 0.45f, zoom);
            c.transform.SetPositionAndRotation(pos, q);
        }

        static void ResetCamera()
        {
            if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov;
            cam = null; baseFov = -1f; zoom = 0f;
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
            if (a != null && a.seat != null && a.seat.activeWeapon == null && c == a.seat.thirdPersonCamera)
            {
                Vector3 np = c.WorldToScreenPoint(plane.transform.position + plane.transform.forward * 1000f);
                if (np.z > 0f) Reticles.DrawGun(new Vector2(np.x, Screen.height - np.y), Screen.height / 1080f, 1f);
            }
        }
    }
}
