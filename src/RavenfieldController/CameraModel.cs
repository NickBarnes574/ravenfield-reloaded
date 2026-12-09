// Per-vehicle-class camera settings (v0.67.11, Nick 2026-12-09): helicopters, planes, ground vehicles and boats
// each get a first-person FOV, a third-person FOV and an aim (LT) FOV, plus third-person and aim camera distance
// and height. Unity-free so tests/run.sh checks it; CameraSettings binds the config and the cameras read it.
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

        public static float SmoothStep(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float t) => t < 0f ? 0f : t > 1f ? 1f : t;
    }
}
