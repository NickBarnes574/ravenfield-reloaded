// Per-vehicle-class camera settings (v0.67.11, Nick 2026-12-09): helicopters, planes, ground vehicles and boats
// each get a first-person FOV, a third-person FOV and an aim (LT) FOV, plus third-person and aim camera distance
// and height. Unity-free so tests/run.sh checks it; CameraSettings binds the config and the cameras read it.
using System;

namespace RavenfieldController
{
    internal enum CamClass { Helicopter, Plane, Ground, Boat }

    internal struct CamProfile
    {
        public float FirstFov, ThirdFov, AimFov;   // degrees; 0 = the game's / the mode's own
        public float ThirdDistance, ThirdHeight;   // x the mode's normal distance; metres added to its height
        public float AimDistance, AimHeight;       // while aiming: x the third-person distance; metres added
    }

    internal static class CameraModel
    {
        public static readonly string[] Prefix = { "Heli", "Plane", "Ground", "Boat" };
        public static readonly string[] GroupName = { "Helicopter camera", "Plane camera", "Ground vehicle camera", "Boat camera" };

        // Defaults: everything "game / mode default", except the helicopter aim view Nick tuned (v0.67.10.2):
        // camera moved in to 0.6x and raised so the helicopter sits low under the reticle.
        public static CamProfile Defaults(CamClass c)
        {
            var p = new CamProfile { ThirdDistance = 1f, AimDistance = 1f };
            if (c == CamClass.Helicopter) { p.AimDistance = 0.6f; p.AimHeight = 1.25f; }
            return p;
        }

        // Zoom the mode uses when no aim FOV is set, as a share of the third-person FOV.
        public static float DefaultZoomShare(CamClass c) => c == CamClass.Helicopter ? 0.8f : 0.45f;

        // Third-person FOV: ours, else what the game gave the camera.
        public static float ThirdFov(CamProfile p, float game) => p.ThirdFov > 0f ? p.ThirdFov : game;

        // Third-person FOV at aim blend t (0..1).
        public static float ThirdAimFov(CamProfile p, CamClass c, float game, float t)
        {
            float b = ThirdFov(p, game);
            float z = p.AimFov > 0f ? p.AimFov : b * DefaultZoomShare(c);
            return Lerp(b, z, Clamp01(t));
        }

        // First-person FOV at aim blend t: ours or the game's normal / zoom values.
        public static float FirstFov(CamProfile p, float gameNormal, float gameZoom, float t)
        {
            float n = p.FirstFov > 0f ? p.FirstFov : gameNormal;
            float z = p.AimFov > 0f ? p.AimFov : gameZoom;
            return Lerp(n, z, Clamp01(t));
        }

        // Distance multiplier and extra height at aim blend e (already eased).
        public static float Distance(CamProfile p, float e) => p.ThirdDistance * Lerp(1f, p.AimDistance, Clamp01(e));
        public static float Height(CamProfile p, float e) => p.ThirdHeight + p.AimHeight * Clamp01(e);

        // Old settings (before v0.67.11) carried over once.
        public static float OldFov(bool on, float fov) => on ? fov : 0f;

        // LT aim view blend, one for every camera mode (CAM-1): helicopters ease in over ~0.45 s (Nick 2026-12-09),
        // everything else over 0.2 s.
        public const float AimRate = 5f, HeliAimRate = 2.2f;
        public static float AimStep(float t, bool held, bool heli, float dt)
        {
            float rate = (heli ? HeliAimRate : AimRate) * Math.Max(0f, dt), want = held ? 1f : 0f;
            return Math.Abs(want - t) <= rate ? want : t + Math.Sign(want - t) * rate;
        }

        // Camera clearance (CAM-1): pull in at once when something blocks the view, ease back out (time constant
        // ClearOutTime) when it clears, so the camera never pops outward. dt-based, so frame rate doesn't matter.
        public const float ClearOutTime = 0.25f;
        public static float EaseClear(float allowed, float want, float dt)
        {
            if (want <= allowed || dt <= 0f) return want <= allowed ? want : allowed;
            return allowed + (want - allowed) * (1f - (float)Math.Exp(-dt / ClearOutTime));
        }

        public static float SmoothStep(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float t) => t < 0f ? 0f : t > 1f ? 1f : t;
    }
}
