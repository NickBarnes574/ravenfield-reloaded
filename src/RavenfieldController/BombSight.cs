// Bomb sight for third-person vehicle reticles (Nick 15 Dec): the bomb reticle sits where a bomb dropped now would land,
// and zooming (LT) turns the third-person camera toward that point instead of straight ahead. The fall follows the
// game's own projectile motion (BombFall, pure + tests); each 0.1 s step is raycast against the level (layer 1, the mask
// the game's BombCamera uses) and the water plane. Computed at most once per frame.
using UnityEngine;

namespace RavenfieldController
{
    internal static class BombSight
    {
        static int frame = -1;
        static bool has;
        static Vector3 point;

        // Where the seat's active weapon's bomb would land, or false (not a bomb, no ground within 30 s, error).
        public static bool Impact(Seat seat, out Vector3 at)
        {
            at = Vector3.zero;
            if (frame == Time.frameCount) { at = point; return has; }
            frame = Time.frameCount; has = false;
            try
            {
                var w = seat != null ? seat.activeWeapon : null;
                if (w == null || Reticles.KindOf(w, seat.vehicle) != VehicleWeaponKind.Bomb) return false;
                var f = Reticles.FactsOf(w);
                if (f == null) return false;
                Transform muzzle = null;
                try { muzzle = (w.GetActiveSubWeapon() ?? w).CurrentMuzzle(); } catch { }
                if (muzzle == null) muzzle = w.transform;
                Vector3 p0 = muzzle.position;
                Vector3 v0 = muzzle.forward * f.Speed + (f.InheritVelocity && seat.vehicle != null ? seat.vehicle.Velocity() : Vector3.zero);
                float gy = Physics.gravity.y * f.Gravity;
                float water = WaterLevel.instance != null ? WaterLevel.GetHeight() : float.NegativeInfinity;
                Vector3 prev = p0;
                for (float t = BombFall.Step; t <= BombFall.MaxTime; t += BombFall.Step)
                {
                    float x, y, z;
                    BombFall.At(p0.x, p0.y, p0.z, v0.x, v0.y, v0.z, gy, t, out x, out y, out z);
                    var next = new Vector3(x, y, z);
                    var seg = next - prev;
                    RaycastHit hit;
                    if (Physics.Raycast(prev, seg, out hit, seg.magnitude, 1, QueryTriggerInteraction.Ignore)) { point = hit.point; has = true; break; }
                    float wc = BombFall.WaterCross(prev.y, next.y, water);
                    if (wc >= 0f) { point = prev + seg * wc; has = true; break; }
                    prev = next;
                }
            }
            catch { has = false; }
            at = point;
            return has;
        }

        // While LT zooms in third person with bombs selected, turn the camera toward the impact point (eased with the
        // zoom). Position is left where the camera mode put it: only the view direction turns, so the aircraft stays
        // in frame above the target. Runs after every third-person camera mode (Extras.OnPreCull).
        static Vector3 smoothed; static bool smoothing;
        public static void AimCamera(Camera cam, Seat seat)
        {
            float e = BombFall.CameraBlend(CamAim.T);
            if (e <= 0f || cam == null) { smoothing = false; return; }
            Vector3 at;
            if (!Impact(seat, out at)) { smoothing = false; return; }
            // The predicted point moves with every wobble of the aircraft: ease the camera's target (~80 ms) so the
            // view doesn't shake; the reticle itself stays on the exact point.
            smoothed = smoothing ? Vector3.Lerp(smoothed, at, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f)) : at;
            smoothing = true;
            var d = smoothed - cam.transform.position;
            if (d.sqrMagnitude < 1f) return;
            var look = Quaternion.LookRotation(d, Vector3.up);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, look, e);
        }
    }
}
