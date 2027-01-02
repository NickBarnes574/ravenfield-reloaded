// LT in first person for the seats the game forgot: those with a camera of their own whose weapon brings no zoom, or that have no weapon (Nick, 2 Jan 2027: "LT doesn't work to zoom in
// in first person mode"). All our helicopters' pilots and copilots, and whoever else sits like that. Gun sights, weapons with an aim view and the plain view from the soldier's own eyes zoom by themselves.
// It also carries the first person FOV setting for those cameras, because both write the same angle. Called by Extras, every frame after the game's cameras.
using UnityEngine;
using M = RavenfieldController.VehicleSightModel;

namespace RavenfieldController
{
    internal static class SeatZoom
    {
        static Camera eye; static float normal, written; static bool sighted;
        public static float Raised { get; private set; }                                          // 0 = LT let go .. 1 = all the way
        public static bool On(Camera c) { return c != null && c == eye; }

        // seat null = nobody sits, or the view is another one.
        public static void Tick(Seat seat, Camera cam, MountedWeapon gun)
        {
            if (seat == null || cam == null || cam != seat.camera || cam == seat.thirdPersonCamera || gun != null && (gun.aimCamera == cam || gun.overrideCamera == cam)) { Leave(); return; }
            if (cam != eye) { Leave(); eye = cam; normal = written = cam.fieldOfView; sighted = HasSight(seat); } else if (!Mathf.Approximately(cam.fieldOfView, written)) normal = cam.fieldOfView;      // somebody else set it
            var a = LocalPlayer.actor; Raised = Mathf.MoveTowards(Raised, Wants(a) ? 1f : 0f, Time.deltaTime / (sighted ? M.SightTime : M.ZoomTime));
            written = CameraModel.FirstFov(CameraSettings.Of(seat.vehicle), normal, M.Zoomed(normal, sighted ? M.SightZoom : M.PilotZoom), cam.aspect, sighted ? M.Into(Raised) : Mathf.SmoothStep(0f, 1f, Raised)); cam.fieldOfView = written;
        }
        // Not Actor.IsAiming: that lets go while a weapon is being changed or loaded, and the sight swung up and down again in the middle of a fight (run of 0.85.20.586).
        static bool Wants(Actor a) { return a != null && a.controller != null && !a.fallenOver && !MenuNav.MenuMode && a.controller.Aiming(); }
        static void Leave() { if (eye != null) eye.fieldOfView = normal; eye = null; Raised = 0f; }

        // A pilot with a real sight on the roof (HeliSpec.SightR): it comes down first, then the view goes into it.
        public static bool HasSight(Seat seat) { var h = Heli(seat); return h != null && h.SightR > 0f && seat.IsDriverSeat(); }
        public static HeliSpec Heli(Seat seat) { var s = Spec(seat); return s != null ? s.Heli : null; }
        public static VehicleSpec Spec(Seat seat) { var own = seat != null && seat.vehicle != null ? seat.vehicle.GetComponent<OwnParts>() : null; return own != null ? VehicleSpec.Of(own.Id) : null; }
    }
}
