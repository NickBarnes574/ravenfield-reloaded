// Per-vehicle-class camera settings (v0.67.11, Nick 2026-12-09): helicopters, planes, ground vehicles and boats
// each get a first-person FOV, a third-person FOV and an aim (LT) FOV, plus third-person and aim camera distance
// and height. Unity-free so tests/run.sh checks it; CameraSettings binds the config and the cameras read it.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum CamClass { Helicopter, Plane, Ground, Boat }

    // Adaptive framing (CAM-2): how a kind of vehicle is framed. Settings stay per CamClass until CAM-3.
    internal enum VehCategory { Helicopter, Plane, Armored, Light, Boat, Emplacement }
    internal enum CameraFraming { Native, Adaptive }

    internal struct CategoryProfile
    {
        public float Share;      // share of the camera's vertical FOV the vehicle's bounding sphere fills
        public float Elevation;  // degrees above the pivot (Standard camera)
        public float LookUp;     // degrees the camera aims above the pivot, so the vehicle sits a little low
        public float PivotLift;  // pivot height above the body centre, as a share of body height
        public CategoryProfile(float share, float elevation, float lookUp, float lift) { Share = share; Elevation = elevation; LookUp = lookUp; PivotLift = lift; }
    }

    internal enum CameraLag { Tight, Normal, Loose }

    // First-person vehicle motion (Nick 11 Dec): how strongly the view reacts to the vehicle's G-forces and bumps.
    internal enum CamMotion { Off, Low, Medium, High }

    // Per vehicle type camera preferences (CAM-3, Nick 11 Dec: six types, FOV relative to the vehicle's own).
    internal struct CamProfile
    {
        public float ThirdFov;                     // horizontal degrees in third person; 0 = the game's
        public float FirstFovDelta;                // degrees (horizontal) added to each seat's own first-person view
        public float AimZoom;                      // third-person LT zoom: share of the third-person FOV
        public float ThirdDistance, ThirdHeight;   // share of the automatic / author's distance; metres added
        public float AimDistance, AimHeight;       // while aiming: share of the third-person distance; metres added
        public float AimAngle;                     // while aiming: degrees the camera swings up over the vehicle (+) or down (-); 0 = as before
        public float Side;                         // metres to the right (per-vehicle override only, CAM-5)
        public float FirstAimZoom;                 // first-person LT zoom: share of the seat's own magnification gain (1 = Native)
        public CamMotion Motion;                   // first-person G-force / bump motion
        public CamMotion ThirdMotion;              // third-person jolts (lighter: landings, impacts, rough ground, push-back)
    }

    internal static class CameraModel
    {
        // Pre-CAM-3 config prefixes (4 classes), kept for migration and to hide the old rows.
        public static readonly string[] Prefix = { "Heli", "Plane", "Ground", "Boat" };
        public static readonly string[] OldSuffix = { "FirstPersonFOV", "ThirdPersonFOV", "AimFOV", "ThirdPersonDistance", "ThirdPersonHeight", "AimDistance", "AimHeight" };
        // CAM-3 types: config key prefix and group name.
        public static readonly VehCategory[] Types = { VehCategory.Helicopter, VehCategory.Plane, VehCategory.Armored, VehCategory.Light, VehCategory.Boat, VehCategory.Emplacement };
        public static string TypeName(VehCategory c)
        {
            switch (c)
            {
                case VehCategory.Helicopter: return "Helicopter"; case VehCategory.Plane: return "Plane";
                case VehCategory.Armored: return "Armored"; case VehCategory.Light: return "Light vehicle";
                case VehCategory.Boat: return "Boat"; default: return "Emplacement";
            }
        }
        // Old class a type takes its values from in the one-time migration.
        public static CamClass OldClassOf(VehCategory c)
        {
            switch (c) { case VehCategory.Helicopter: return CamClass.Helicopter; case VehCategory.Plane: return CamClass.Plane; case VehCategory.Boat: return CamClass.Boat; }
            return CamClass.Ground;
        }

        // ---------- CAM-3 settings keys (pure, so ModSettings and its tests can use them) ----------
        public const string TypeKey = "Cam";       // CAM-3 keys: <Type>Cam<Row>, e.g. HelicopterCamDistance
        public static Func<VehCategory> EditingType = () => VehCategory.Helicopter;   // set by CameraSettings
        // Row labels for the CAM-3 keys (the group header already names the type).
        public static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            { "Framing", "Camera framing" }, { "SmoothTransitions", "Smooth camera switches" }, { "Editing", "Editing" }, { "ChaseLag", "Chase camera lag" }, { "HeliFollowTravel", "Follow travel" },
            { "CamDistance", "Third-person distance" }, { "CamHeight", "Third-person height" }, { "CamFOV", "Third-person FOV" },
            { "CamFirstPersonFOV", "First-person FOV" }, { "CamAimZoom", "Aim zoom, third person" },
            { "CamFirstAimZoom", "Aim zoom, first person" }, { "CamMotion", "First-person motion" }, { "CamThirdMotion", "Third-person motion" }, { "CamAimDistance", "Aim distance" }, { "CamAimHeight", "Aim height" }, { "CamAimAngle", "Aim angle" },
        };

        // The settings screen shows one type's rows at a time (CAM-3, one Editing row).
        public static VehCategory? TypeOfKey(string key)
        {
            if (key == "HeliFollowTravel") return VehCategory.Helicopter;
            int at = key.IndexOf(TypeKey, StringComparison.Ordinal);
            if (at <= 0) return null;
            foreach (var t in CameraModel.Types) if (key.Substring(0, at) == t.ToString()) return t;
            return null;
        }
        public static bool IsOldKey(string key)
        {
            foreach (var p in CameraModel.Prefix) foreach (var s in CameraModel.OldSuffix) if (key == p + s) return true;
            return false;
        }

        // Defaults: game FOVs and automatic distance, plus the helicopter aim view Nick tuned (v0.67.10.2):
        // camera moved in to 0.6x and raised so the helicopter sits low under the reticle.
        public static CamProfile Defaults(VehCategory c)
        {
            var p = new CamProfile { ThirdDistance = 1f, AimDistance = 1f, AimZoom = DefaultZoomShare(c), FirstAimZoom = 1f, Motion = DefaultMotion(c), ThirdMotion = DefaultThirdMotion(c) };
            if (c == VehCategory.Helicopter) { p.AimDistance = 0.6f; p.AimHeight = 1.25f; }
            return p;
        }

        // First-person motion starts at Medium; emplacements don't move, so Off.
        public static CamMotion DefaultMotion(VehCategory c) => c == VehCategory.Emplacement ? CamMotion.Off : CamMotion.Medium;
        public static CamMotion DefaultThirdMotion(VehCategory c) => c == VehCategory.Emplacement ? CamMotion.Off : CamMotion.Low;
        public static float MotionStrength(CamMotion m) => m == CamMotion.Low ? 0.5f : m == CamMotion.Medium ? 1f : m == CamMotion.High ? 1.7f : 0f;

        // Zoom the LT aim view uses, as a share of the third-person FOV.
        public static float DefaultZoomShare(VehCategory c) => c == VehCategory.Helicopter ? 0.8f : 0.45f;

        // Horizontal <-> vertical FOV (Unity cameras are vertical; the game's FOV option and ours are horizontal).
        public static float HFromV(float v, float aspect) => (float)(2.0 * Math.Atan(Math.Tan(v * Math.PI / 360.0) * aspect) * 180.0 / Math.PI);
        public static float VFromH(float h, float aspect) => (float)(2.0 * Math.Atan(Math.Tan(h * Math.PI / 360.0) / Math.Max(0.1f, aspect)) * 180.0 / Math.PI);

        // Third-person vertical FOV: ours (horizontal setting), else what the game gave the camera.
        public static float ThirdFov(CamProfile p, float gameV, float aspect) => p.ThirdFov > 0f ? VFromH(p.ThirdFov, aspect) : gameV;

        // Third-person vertical FOV at aim blend t (0..1).
        public static float ThirdAimFov(CamProfile p, float gameV, float aspect, float t)
        {
            float b = ThirdFov(p, gameV, aspect);
            float zoom = p.AimZoom > 0.05f ? p.AimZoom : 0.45f;
            return Lerp(b, b * zoom, Clamp01(t));
        }

        // First-person vertical FOV at aim blend t: the seat's own normal and zoom views, widened or narrowed by the
        // offset; the zoom keeps its ratio to the normal view, so sights still magnify the same.
        // First-person aim zoom (Nick 11 Dec): FirstAimZoom scales the seat's own magnification gain, so 1 = Native,
        // 2 = twice the extra magnification, 0.5 = half; the zoomed FOV never goes wider than the normal view.
        public static float FirstFov(CamProfile p, float gameNormalV, float gameZoomV, float aspect, float t)
        {
            float n = gameNormalV, z = gameZoomV;
            if (p.FirstFovDelta != 0f && gameNormalV > 1f)
            {
                float h = HFromV(gameNormalV, aspect) + p.FirstFovDelta;
                h = h < 20f ? 20f : h > 150f ? 150f : h;
                n = VFromH(h, aspect);
                z = gameZoomV * n / gameNormalV;
            }
            if (!ZoomNative(p) && n > 1f && z > 0.5f && z < n)
            {
                double tn = Math.Tan(n * Math.PI / 360.0), tz = Math.Tan(z * Math.PI / 360.0);
                double m = tn / tz, s = Math.Max(0f, p.FirstAimZoom);
                double m2 = Math.Max(1.0, 1.0 + (m - 1.0) * s);
                z = (float)(2.0 * Math.Atan(tn / m2) * 180.0 / Math.PI);
            }
            return Lerp(n, z, Clamp01(t));
        }
        static bool ZoomNative(CamProfile p) => p.FirstAimZoom <= 0f || Math.Abs(p.FirstAimZoom - 1f) < 0.001f;
        // Nothing to change in first person: the seat's own FOV and zoom stand.
        public static bool FirstIsNative(CamProfile p) => p.FirstFovDelta == 0f && ZoomNative(p);

        // Distance multiplier and extra height at aim blend e (already eased).
        public static float Distance(CamProfile p, float e) => p.ThirdDistance * Lerp(1f, p.AimDistance, Clamp01(e));
        public static float Height(CamProfile p, float e) => p.ThirdHeight + p.AimHeight * Clamp01(e);
        // Aim angle (Nick 14 Dec, beside aim distance and height): degrees the camera orbits up around the vehicle at
        // aim blend e, so it looks down on it more steeply (negative = lower, flatter). 0 by default = unchanged.
        public const float AimAngleMin = -15f, AimAngleMax = 30f;
        public static float Angle(CamProfile p, float e) => Math.Max(AimAngleMin, Math.Min(AimAngleMax, p.AimAngle)) * Clamp01(e);

        // Camera transitions (CAM-6): a seat change, first/third person toggle, getting in or out eases from the old
        // view to the new one instead of cutting. Ease-out cubic over BlendTime; skipped for teleports (respawn) and
        // when the old view is stale (menus, death).
        public const float BlendTime = 0.35f, BlendMaxJump = 60f, BlendMaxGap = 0.3f;
        public static float BlendWeight(float elapsed)
        {
            float t = Clamp01(elapsed / BlendTime);
            float u = 1f - t;
            return 1f - u * u * u;   // 0 = old view, 1 = new view
        }
        public static bool ShouldBlend(bool enabled, bool bothViews, float jump, float sinceOld) =>
            enabled && bothViews && jump <= BlendMaxJump && sinceOld <= BlendMaxGap;

        // Camera lag (Standard chase camera): one row for every vehicle.
        public static float LagScale(CameraLag l) => l == CameraLag.Tight ? 0.6f : l == CameraLag.Loose ? 1.6f : 1f;

        // CAM-3 migration: an old class's values as a new type's. Old FOVs were vertical degrees written straight to
        // the camera; third person keeps its look (converted to horizontal at 16:9); first person goes back to the
        // seat's own view (offset 0), since an absolute value overrode every seat alike; the old aim FOV becomes a
        // zoom share when both were set.
        public static CamProfile FromOld(VehCategory c, float firstFov, float thirdFov, float aimFov, float dist, float height, float aimDist, float aimHeight)
        {
            var p = Defaults(c);
            p.ThirdDistance = dist; p.ThirdHeight = height; p.AimDistance = aimDist; p.AimHeight = aimHeight;
            p.ThirdFov = thirdFov > 0f ? (float)Math.Round(HFromV(thirdFov, 16f / 9f)) : 0f;
            if (aimFov > 0f && thirdFov > 0f) { float z = aimFov / thirdFov; p.AimZoom = z < 0.2f ? 0.2f : z > 1f ? 1f : z; }
            return p;
        }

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

        // ---------- Adaptive framing (CAM-2) ----------
        // Calibrated (at 60 deg vertical FOV) against the vehicle authors' own chase cameras in Nick's 11 Dec report,
        // which sit about 2.2 x the body radius away (helicopters 1.9-2.6, planes 1.4-1.6, small cars further).
        public static CategoryProfile Profile(VehCategory c)
        {
            switch (c)
            {
                case VehCategory.Helicopter: return new CategoryProfile(0.80f, 12f, 6f, 0.1f);
                case VehCategory.Plane: return new CategoryProfile(1.05f, 10f, 5f, 0f);
                case VehCategory.Armored: return new CategoryProfile(0.85f, 16f, 7f, 0.25f);
                case VehCategory.Boat: return new CategoryProfile(0.80f, 16f, 7f, 0.25f);
                case VehCategory.Emplacement: return new CategoryProfile(0.80f, 15f, 6f, 0.3f);
                default: return new CategoryProfile(0.75f, 15f, 6f, 0.2f);
            }
        }

        public const float MinGap = 1.5f, MinConfidence = 0.5f;

        // Distance at which the body's bounding sphere fills the category's share of the screen height. Wider FOV ->
        // closer, so the vehicle keeps its size on screen; never closer than the body radius plus MinGap.
        public static float BaselineDistance(VehCategory c, float radius, float vfovDeg)
        {
            if (radius <= 0f) return 0f;
            float fov = Math.Max(30f, Math.Min(100f, vfovDeg <= 0f ? 60f : vfovDeg));
            float half = Profile(c).Share * fov * 0.5f * (float)(Math.PI / 180.0);
            float d = radius / (float)Math.Tan(half);
            return Math.Max(d, radius + MinGap);
        }

        // Adaptive only when chosen and the vehicle measured believably; otherwise the native camera stays.
        // Helicopter follow-travel (CAM-2.1, Nick 11 Dec): the chase camera's pitch follows where the helicopter is
        // going, not where the nose points, so flying forward nose-down doesn't stare at the ground. Hovering: mostly
        // level (a quarter of the nose pitch); full travel pitch from TravelFullSpeed m/s. Degrees, up = positive.
        public const float TravelStartSpeed = 3f, TravelFullSpeed = 15f, TravelMaxPitch = 45f;
        public static float TravelPitch(float nosePitch, float velocityPitch, float speed)
        {
            float k = Clamp01((speed - TravelStartSpeed) / (TravelFullSpeed - TravelStartSpeed));
            float p = nosePitch * 0.25f + (velocityPitch - nosePitch * 0.25f) * k;
            return p < -TravelMaxPitch ? -TravelMaxPitch : p > TravelMaxPitch ? TravelMaxPitch : p;
        }

        public static bool UseAdaptive(CameraFraming framing, bool frameValid, float confidence) =>
            framing == CameraFraming.Adaptive && frameValid && confidence >= MinConfidence;

        // Category from the game's vehicle type (name) and what the vehicle carries.
        public static VehCategory Categorize(string typeName, bool isTurret, bool hasHeavyTurret)
        {
            if (typeName == "Helicopter") return VehCategory.Helicopter;
            if (typeName == "Airplane" || typeName == "Plane") return VehCategory.Plane;
            if (typeName == "Boat") return VehCategory.Boat;
            if (isTurret) return VehCategory.Emplacement;
            if (typeName == "Tank" || hasHeavyTurret) return VehCategory.Armored;
            return VehCategory.Light;
        }

        public static float SmoothStep(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float t) => t < 0f ? 0f : t > 1f ? 1f : t;
    }
}
