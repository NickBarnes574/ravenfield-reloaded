// Shared runtime step for every third-person vehicle camera mode (CAM-1), plus the vehicle camera diagnostics (CAM-0).
//  - Clearance: keep the camera out of the vehicle's own body (the big-helicopter tail case), then sphere cast from the
//    pivot so it never clips terrain, walls or edges; pull in at once, ease back out (CameraModel.EaseClear).
//  - CamAim: one LT aim-view blend for Standard, War Thunder ground and War Thunder flight.
//  - VehicleCamDiag: F8 page text, world gizmos, and a "[Cam]" log line per vehicle entered.
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal static class CameraClearance
    {
        public const float Radius = 0.25f, MinDistance = 0.5f, OwnMargin = 0.4f;
        static Camera cam;
        static float allowed = -1f;
        static readonly Collider[] overlap = new Collider[32];

        // Last frame, for the diagnostics.
        public static Vector3 From, Desired, Final;
        public static bool InsideOwn, Blocked;
        public static float WantDistance, UsedDistance;
        public static string Path = "";
        public static float When = -10f;

        public static void Reset() { cam = null; allowed = -1f; }

        public static Vector3 Resolve(Camera c, Vehicle veh, Vector3 from, Vector3 desired, string path)
        {
            if (c != cam) { cam = c; allowed = -1f; }
            From = from; Desired = desired; Path = path; When = Time.time;
            Vector3 d = OutOfOwnBody(veh, from, desired, out InsideOwn);
            Vector3 dir = d - from;
            float len = dir.magnitude;
            Blocked = false;
            if (len < 0.1f) { Final = d; WantDistance = UsedDistance = len; return d; }
            dir /= len;
            float want = len;
            foreach (var h in Physics.SphereCastAll(from, Radius, dir, len, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance <= 0f || h.collider == null) continue;          // already overlapping at the pivot
                if (TankControls.IsOwn(h.collider, veh) || IsActor(h.collider)) continue;
                if (h.distance < want) { want = h.distance; Blocked = true; }
            }
            want = Mathf.Max(MinDistance, want);
            allowed = allowed < 0f ? want : CameraModel.EaseClear(allowed, want, Time.deltaTime);
            WantDistance = want;
            UsedDistance = Mathf.Min(len, allowed);
            Final = from + dir * UsedDistance;
            return Final;
        }

        static bool IsActor(Collider c) =>
            (c.attachedRigidbody != null && c.attachedRigidbody.GetComponent<Actor>() != null) || c.GetComponentInParent<Actor>() != null;

        // If the wanted point is inside the vehicle's own geometry, slide it outward along the pivot->camera line to
        // just past the vehicle's outer surface on that line (behind the tail, above the roof).
        static Vector3 OutOfOwnBody(Vehicle veh, Vector3 from, Vector3 p, out bool inside)
        {
            inside = false;
            int n = Physics.OverlapSphereNonAlloc(p, Radius, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (overlap[i] != null && !IsActor(overlap[i]) && TankControls.IsOwn(overlap[i], veh)) { inside = true; break; }
            if (!inside) return p;
            Vector3 dir = p - from;
            if (dir.sqrMagnitude < 1e-4f) dir = -veh.transform.forward;
            dir.Normalize();
            var f = VehicleFrame.Get(veh);
            float reach = f.Valid ? f.Radius * 2f + 4f : 40f;
            var ray = new Ray(p + dir * reach, -dir);
            float best = reach;
            RaycastHit hit;
            foreach (var col in veh.GetComponentsInChildren<Collider>())
            {
                if (col == null || col.isTrigger || !col.enabled || IsActor(col)) continue;
                if (col.Raycast(ray, out hit, reach) && hit.distance < best) best = hit.distance;
            }
            return ray.GetPoint(best) + dir * (Radius + OwnMargin);
        }
    }

    // One LT aim-view blend for every third-person mode (before CAM-1 each mode had its own).
    internal static class CamAim
    {
        public static float T;
        static Camera cam;
        public static void Tick(Camera thirdPerson, bool heli)
        {
            if (thirdPerson == null || thirdPerson != cam) { cam = thirdPerson; T = 0f; return; }
            bool held = Plugin.AimHeld || (!MenuNav.MenuMode && SteelInput.GetButton(SteelInput.KeyBinds.Aim));
            T = CameraModel.AimStep(T, held, heli, Time.deltaTime);
        }
    }

    internal static class VehicleCamDiag
    {
        static Vehicle lastVeh;
        static Seat lastSeat;
        static Material lineMat;

        // A "[Cam]" line per vehicle or seat entered, so the log shows what each vehicle measured.
        public static void Tick(Vehicle veh, Seat seat)
        {
            if (veh == lastVeh && seat == lastSeat) return;
            lastVeh = veh; lastSeat = seat;
            if (veh == null) return;
            var f = VehicleFrame.Get(veh);
            Plugin.Log.LogInfo("[Cam] enter " + veh.name + " key=" + VehicleFrame.KeyOf(veh) + " type=" + veh.GetType().Name +
                " seat=" + (veh.seats != null ? veh.seats.IndexOf(seat) : -1) + " body=" + (f.Valid ? f.Body.ToString() : "none") +
                " conf=" + f.Confidence.ToString("0.00") + " src=" + f.Source + " parts=" + f.Used + "/" + f.Dropped + "/" + f.Skipped +
                " native3rd=" + VehicleFrame.NativeThird(veh, f) + " category=" + CameraSettings.CategoryOf(veh) + " framing=" + CameraSettings.Framing + (f.Notes.Count > 0 ? " notes=" + string.Join("; ", f.Notes.ToArray()) : ""));
        }

        public static string Text()
        {
            var a = LocalPlayer.actor;
            if (a == null || !a.IsSeated() || a.seat.vehicle == null) return "";
            var veh = a.seat.vehicle;
            var f = VehicleFrame.Get(veh);
            var cp = CameraSettings.Of(CameraSettings.ClassOf(veh));
            string s = "Camera: " + VehicleFrame.KeyOf(veh) + "  class " + CameraSettings.ClassOf(veh) +
                "\nBody " + (f.Valid ? f.Body.ToString() : "not measured") + "  confidence " + f.Confidence.ToString("0.00") + " (" + f.Source + ", parts " + f.Used + "/" + f.Dropped + "/" + f.Skipped + ")" +
                "\nNative 3rd: " + VehicleFrame.NativeThird(veh, f) + "  prefs: dist " + (cp.ThirdDistance * 100f).ToString("0") + "%" + ", height " + cp.ThirdHeight.ToString("0.0") + " m, aim " + CamAim.T.ToString("0.00") +
                "\nFraming: " + (VehicleFrame.LastFraming.Length > 0 ? VehicleFrame.LastFraming : CameraSettings.Framing + " (" + CameraSettings.CategoryOf(veh) + ")");
            if (Time.time - CameraClearance.When < 0.3f)
                s += "\n" + CameraClearance.Path + ": wanted " + (CameraClearance.Desired - CameraClearance.From).magnitude.ToString("0.0") + " m, used " + CameraClearance.UsedDistance.ToString("0.0") + " m" +
                    (CameraClearance.InsideOwn ? ", moved out of own body" : "") + (CameraClearance.Blocked ? ", blocked at " + CameraClearance.WantDistance.ToString("0.0") + " m" : ", clear");
            else s += "\nClearance: not active (first person or Legacy)";
            if (f.Notes.Count > 0) s += "\nNotes: " + string.Join("; ", f.Notes.ToArray());
            return s;
        }

        // Body box (Accent), pivot and camera path (Success = clear, Warning = blocked) over the game view.
        // Developer overlay only (F8), so plain GL lines are fine here.
        public static void DrawGizmos()
        {
            if (Event.current.type != EventType.Repaint) return;
            var a = LocalPlayer.actor; var ctrl = LocalPlayer.controller;
            if (a == null || !a.IsSeated() || a.seat.vehicle == null || ctrl == null) return;
            var cam = ctrl.GetActiveCamera();
            if (cam == null) return;
            var veh = a.seat.vehicle;
            var f = VehicleFrame.Get(veh);
            if (lineMat == null) { lineMat = new Material(Shader.Find("Hidden/Internal-Colored")); lineMat.hideFlags = HideFlags.HideAndDontSave; }
            lineMat.SetPass(0);
            GL.PushMatrix(); GL.LoadPixelMatrix();
            GL.Begin(GL.LINES);
            if (f.Valid)
            {
                GL.Color(Theme.Accent);
                var b = f.Body; var t = veh.transform;
                var c = new Vector3[8];
                for (int i = 0; i < 8; i++)
                    c[i] = t.TransformPoint(new Vector3((i & 1) == 0 ? b.MinX : b.MaxX, (i & 2) == 0 ? b.MinY : b.MaxY, (i & 4) == 0 ? b.MinZ : b.MaxZ));
                int[] e = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };
                for (int i = 0; i < e.Length; i += 2) Line(cam, c[e[i]], c[e[i + 1]]);
                Cross(cam, VehicleFrame.Centre(veh, f), 0.5f);
            }
            if (Time.time - CameraClearance.When < 0.3f)
            {
                GL.Color(CameraClearance.Blocked || CameraClearance.InsideOwn ? Theme.Warning : Theme.Success);
                Line(cam, CameraClearance.From, CameraClearance.Desired);
                Cross(cam, CameraClearance.From, 0.3f);
            }
            if (a.seat.thirdPersonCamera != null && cam != a.seat.thirdPersonCamera)
            {
                GL.Color(Theme.TextSecondary);
                Cross(cam, a.seat.thirdPersonCamera.transform.position, 0.4f);
            }
            GL.End();
            GL.PopMatrix();
        }

        static void Cross(Camera cam, Vector3 p, float s)
        {
            Line(cam, p - Vector3.right * s, p + Vector3.right * s);
            Line(cam, p - Vector3.up * s, p + Vector3.up * s);
            Line(cam, p - Vector3.forward * s, p + Vector3.forward * s);
        }

        static void Line(Camera cam, Vector3 a, Vector3 b)
        {
            var sa = cam.WorldToScreenPoint(a); var sb = cam.WorldToScreenPoint(b);
            if (sa.z <= 0f || sb.z <= 0f) return;
            GL.Vertex3(sa.x, sa.y, 0f); GL.Vertex3(sb.x, sb.y, 0f);
        }
    }
}
