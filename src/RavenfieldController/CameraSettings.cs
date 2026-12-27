// Per-vehicle-class camera settings (v0.67.11): config section "Camera", shown in Settings > VEHICLES as one
// group per class. Pure rules: CameraModel. Replaces the older Vehicles.* FOV / distance / heli-aim settings,
// whose values are carried over once (Camera.Migrated) and which are no longer shown.
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class CameraSettings
    {
        class Entries { public ConfigEntry<float> FirstFov, ThirdFov, AimFov, ThirdDistance, ThirdHeight, AimDistance, AimHeight; }
        static readonly Entries[] byClass = new Entries[4];   // pre-CAM-3 rows: read once by MigrateTypes, hidden
        class TypeEntries { public ConfigEntry<float> Distance, Height, Fov, FirstFov, AimZoom, FirstAimZoom, AimDistance, AimHeight, AimAngle; public ConfigEntry<CamMotion> Motion, ThirdMotion; }
        static readonly TypeEntries[] byType = new TypeEntries[6];
        public const float TankBaseHeight = 1.2f;   // War Thunder ground camera: metres above the roof it aims from (old LandCameraHeight default)

        static ConfigEntry<CameraFraming> framing;
        public static CameraFraming Framing => framing != null ? framing.Value : CameraFraming.Native;
        static ConfigEntry<bool> heliFollowTravel;
        public static bool HeliFollowTravel => heliFollowTravel == null || heliFollowTravel.Value;
        static ConfigEntry<VehCategory> editing;
        public static VehCategory Editing { get => editing != null ? editing.Value : VehCategory.Helicopter; set { if (editing != null) editing.Value = value; } }
        static ConfigEntry<bool> smooth;
        public static bool SmoothTransitions => smooth == null || smooth.Value;
        static ConfigEntry<CameraLag> lag;
        public static float LagScale => CameraModel.LagScale(lag != null ? lag.Value : CameraLag.Normal);

        public static void Bind(ConfigFile c)
        {
            framing = c.Bind("Camera", "Framing", CameraFraming.Adaptive, "Third-person vehicle cameras. Adaptive: Reloaded works out a camera distance for each vehicle from its size, so small and large vehicles look alike on screen. Native: the vehicle author's own camera positions. Vehicles Reloaded can't measure reliably always use Native.");
            CameraModel.EditingType = () => Editing;
            smooth = c.Bind("Camera", "SmoothTransitions", true, "Ease the camera between views when you switch seats, toggle first / third person, or get in or out, instead of cutting. Gun sights still cut.");
            editing = c.Bind("Camera", "Editing", VehCategory.Helicopter, "Which vehicle type the rows below change. In a match this starts on the vehicle you're in.");
            for (int i = 0; i < 4; i++)
            {
                var cls = (CamClass)i;
                string p = CameraModel.Prefix[i], who = Who(cls);
                byClass[i] = new Entries
                {
                    FirstFov = c.Bind("Camera", p + "FirstPersonFOV", 0f, "Replaced in v0.74.4 by " + who + " First-person FOV (per vehicle type)."),
                    ThirdFov = c.Bind("Camera", p + "ThirdPersonFOV", 0f, "Replaced in v0.74.4."),
                    AimFov = c.Bind("Camera", p + "AimFOV", 0f, "Replaced in v0.74.4."),
                    ThirdDistance = c.Bind("Camera", p + "ThirdPersonDistance", 1f, "Replaced in v0.74.4."),
                    ThirdHeight = c.Bind("Camera", p + "ThirdPersonHeight", 0f, "Replaced in v0.74.4."),
                    AimDistance = c.Bind("Camera", p + "AimDistance", cls == CamClass.Helicopter ? 0.6f : 1f, "Replaced in v0.74.4."),
                    AimHeight = c.Bind("Camera", p + "AimHeight", cls == CamClass.Helicopter ? 1.25f : 0f, "Replaced in v0.74.4."),
                };
            }
            foreach (var t in CameraModel.Types)
            {
                var d = CameraModel.Defaults(t);
                string p = t + CameraModel.TypeKey, who = CameraModel.TypeName(t) + "s";
                byType[(int)t] = new TypeEntries
                {
                    Distance = c.Bind("Camera", p + "Distance", d.ThirdDistance, new ConfigDescription(who + ": how far the third-person camera sits behind. 100% = the automatic distance for each vehicle (Adaptive framing) or the author's own camera (Native); lower = closer.", new AcceptableValueRange<float>(0.3f, 3f))),
                    Height = c.Bind("Camera", p + "Height", d.ThirdHeight, new ConfigDescription(who + ": raise or lower the third-person camera, in metres.", new AcceptableValueRange<float>(-3f, 6f))),
                    Fov = c.Bind("Camera", p + "FOV", 0f, new ConfigDescription(who + ": third-person field of view, horizontal like the game's FOV option. Game default = what the game uses.", new AcceptableValueRange<float>(0f, 150f))),
                    AimZoom = c.Bind("Camera", p + "AimZoom", d.AimZoom, new ConfigDescription(who + ": how far LT zooms in third person, as a share of the third-person FOV. Lower = more zoom. First person has its own row.", new AcceptableValueRange<float>(0.2f, 1f))),
                    ThirdMotion = c.Bind("Camera", p + "ThirdMotion", d.ThirdMotion, who + ": third-person camera jolts. A thump when you land a jump or hit something, a little shake on rough ground, and a slight push-back under hard acceleration or G. Eases off while you hold LT. Off = a smooth camera."),
                    FirstFov = c.Bind("Camera", p + "FirstPersonFOV", 0f, new ConfigDescription(who + ": first-person field of view, relative to each seat's own view (Native). Gun sights and optics keep their zoom.", new AcceptableValueRange<float>(-30f, 30f))),
                    FirstAimZoom = c.Bind("Camera", p + "FirstAimZoom", d.FirstAimZoom, new ConfigDescription(who + ": how far LT zooms in first person, compared with each seat's own zoom. Native = the seat's zoom; ×2 = twice the extra magnification; lower = less zoom. Gun sights and optics keep their zoom.", new AcceptableValueRange<float>(0.2f, 3f))),
                    Motion = c.Bind("Camera", p + "Motion", d.Motion, who + ": first-person view motion. The view lifts and dips over bumps and jumps, leans in turns, pitches when braking and accelerating, and feels G-forces in aircraft. Eases off while you hold LT; gun sights never move. Off = a fixed view."),
                    AimDistance = c.Bind("Camera", p + "AimDistance", d.AimDistance, new ConfigDescription(who + ": camera distance while aiming in third person, as a share of the third-person distance. Lower = closer, like aiming down sights.", new AcceptableValueRange<float>(0.3f, 1.5f))),
                    AimHeight = c.Bind("Camera", p + "AimHeight", d.AimHeight, new ConfigDescription(who + ": raise the camera while aiming in third person, in metres, so the vehicle sits lower under the reticle.", new AcceptableValueRange<float>(-2f, 6f))),
                    AimAngle = c.Bind("Camera", p + "AimAngle", d.AimAngle, new ConfigDescription(who + ": swing the camera up over the vehicle while aiming in third person, in degrees, so you look down on it more steeply. Negative = lower and flatter. 0 = the same angle as without aiming.", new AcceptableValueRange<float>(CameraModel.AimAngleMin, CameraModel.AimAngleMax))),
                };
                if (t == VehCategory.Helicopter)
                    heliFollowTravel = c.Bind("Camera", "HeliFollowTravel", true, "Helicopters, third person: the camera looks where the helicopter is going instead of where the nose points, so flying forward doesn't stare at the ground. LT aim still looks down the nose.");
            }
            lag = c.Bind("Camera", "ChaseLag", CameraLag.Normal, "Standard chase camera, every vehicle: how far the camera trails behind turns. Fine-tune per class with Advanced.");
        }

        static string Who(CamClass c)
        {
            switch (c) { case CamClass.Helicopter: return "Helicopters"; case CamClass.Plane: return "Planes"; case CamClass.Boat: return "Boats"; }
            return "Cars, tanks and emplacements";
        }

        // Carries the pre-v0.67.11 values over once.
        public static void Migrate(ConfigFile c, ConfigEntry<bool> heliFovOn, ConfigEntry<float> heliFov, ConfigEntry<float> heliZoom,
            ConfigEntry<bool> planeFovOn, ConfigEntry<float> planeFov, ConfigEntry<float> planeZoom,
            ConfigEntry<float> aircraftDist, ConfigEntry<float> landDist, ConfigEntry<float> landHeight)
        {
            var done = c.Bind("Camera", "Migrated", false, "Set once older camera settings were carried over (v0.67.11).");
            if (done.Value) return;
            var h = byClass[(int)CamClass.Helicopter]; var pl = byClass[(int)CamClass.Plane];
            h.FirstFov.Value = h.ThirdFov.Value = CameraModel.OldFov(heliFovOn.Value, heliFov.Value);
            h.AimFov.Value = heliZoom.Value;
            pl.FirstFov.Value = pl.ThirdFov.Value = CameraModel.OldFov(planeFovOn.Value, planeFov.Value);
            pl.AimFov.Value = planeZoom.Value;
            h.ThirdDistance.Value = pl.ThirdDistance.Value = aircraftDist.Value;
            byClass[(int)CamClass.Ground].ThirdDistance.Value = byClass[(int)CamClass.Boat].ThirdDistance.Value = landDist.Value;
            // War Thunder ground camera: its old height setting (default 1.2 m) is now the base plus Ground height.
            byClass[(int)CamClass.Ground].ThirdHeight.Value = landHeight.Value - TankBaseHeight;
            done.Value = true;
            Plugin.Log.LogInfo("[Camera] carried over older FOV and distance settings");
        }

        // Adaptive framing (CAM-2): the camera distances' meaning changes from "x the author's camera" to "% of the
        // automatic distance", so distance and height reset once to their defaults. The old values stay in the file
        // (Camera.PreAdaptive) and in the log.
        public static void MigrateAdaptive(ConfigFile c)
        {
            var done = c.Bind("Camera", "AdaptiveMigrated", false, "Set once distance and height were reset for Adaptive framing (v0.74.2).");
            var old = c.Bind("Camera", "PreAdaptive", "", "Distance and height before Adaptive framing (v0.74.2), kept for reference.");
            if (done.Value) return;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 4; i++)
            {
                var e = byClass[i]; if (e == null) continue;
                
                sb.Append(CameraModel.Prefix[i]).Append(" distance ").Append(e.ThirdDistance.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(" height ").Append(e.ThirdHeight.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append("; ");
                e.ThirdDistance.Value = 1f; e.ThirdHeight.Value = 0f;
            }
            old.Value = sb.ToString().Trim();
            done.Value = true;
            Plugin.Log.LogInfo("[Camera] Adaptive framing: third-person distance and height reset to defaults (were: " + old.Value + ")");
        }

        // Vehicle type, cached for the last vehicle (it checks every seat's weapons).
        static Vehicle catVeh; static VehCategory catVal;
        public static VehCategory CategoryOf(Vehicle v)
        {
            if (v == null) return VehCategory.Light;
            if (ReferenceEquals(v, catVeh)) return catVal;
            bool heavy = false;
            try
            {
                if (v.seats != null)
                    foreach (var s in v.seats)
                        if (s != null && s.weapons != null)
                            foreach (var w in s.weapons)
                                if (w is TankTurret || w is MountedStabilizedTurret) { heavy = true; break; }
            }
            catch { }
            catVeh = v; catVal = CameraModel.Categorize(v.GetType().Name, v.isTurret, heavy);
            return catVal;
        }

        // The player's current vehicle type, or null when not seated.
        public static VehCategory? Current
        {
            get
            {
                var a = LocalPlayer.actor;
                return a != null && a.IsSeated() && a.seat.vehicle != null ? CategoryOf(a.seat.vehicle) : (VehCategory?)null;
            }
        }

        public static CamProfile Of(VehCategory c)
        {
            var e = byType[(int)c];
            if (e == null) return CameraModel.Defaults(c);
            return new CamProfile
            {
                ThirdFov = e.Fov.Value, FirstFovDelta = e.FirstFov.Value, AimZoom = e.AimZoom.Value,
                FirstAimZoom = e.FirstAimZoom.Value, Motion = e.Motion.Value, ThirdMotion = e.ThirdMotion.Value,
                ThirdDistance = e.Distance.Value, ThirdHeight = e.Height.Value,
                AimDistance = e.AimDistance.Value, AimHeight = e.AimHeight.Value, AimAngle = e.AimAngle.Value,
            };
        }
        // The vehicle's type settings plus its own overrides (CAM-5).
        public static CamProfile Of(Vehicle v) => CamOverrideModel.Apply(Of(CategoryOf(v)), CameraOverrides.For(v));
        public static ConfigEntry<float> TypeEntry(VehCategory t, CamField f)
        {
            var e = byType[(int)t]; if (e == null) return null;
            switch (f)
            {
                case CamField.Distance: return e.Distance; case CamField.Height: return e.Height; case CamField.ThirdFov: return e.Fov;
                case CamField.FirstFov: return e.FirstFov; case CamField.AimZoom: return e.AimZoom; case CamField.AimDistance: return e.AimDistance;
                case CamField.AimHeight: return e.AimHeight; case CamField.FirstAimZoom: return e.FirstAimZoom; case CamField.AimAngle: return e.AimAngle;
            }
            return null;   // Side: per vehicle only; Motion: an enum, see SetType
        }

        // Type setting from the CAMERA panel ("All <type>s"): float rows, plus Motion (a choice stored as its index).
        public static void SetType(VehCategory t, CamField f, float v)
        {
            var e = byType[(int)t]; if (e == null) return;
            if (f == CamField.Motion) { e.Motion.Value = CamOverrideModel.MotionOf(v); return; }
            if (f == CamField.ThirdMotion) { e.ThirdMotion.Value = CamOverrideModel.MotionOf(v); return; }
            var fe = TypeEntry(t, f); if (fe != null) fe.Value = v;
        }
        public static void ResetType(VehCategory t, CamField f)
        {
            var e = byType[(int)t]; if (e == null) return;
            if (f == CamField.Motion) { e.Motion.Value = (CamMotion)e.Motion.DefaultValue; return; }
            if (f == CamField.ThirdMotion) { e.ThirdMotion.Value = (CamMotion)e.ThirdMotion.DefaultValue; return; }
            var fe = TypeEntry(t, f); if (fe != null) fe.Value = (float)fe.DefaultValue;
        }

        // CAM-3: the four old classes' values become the six types' once (Ground -> Armored, Light, Emplacement).
        public static void MigrateTypes(ConfigFile c)
        {
            var done = c.Bind("Camera", "TypesMigrated", false, "Set once the four camera classes were carried over to the six vehicle types (v0.74.4).");
            if (done.Value) return;
            var sb = new System.Text.StringBuilder();
            foreach (var t in CameraModel.Types)
            {
                var o = byClass[(int)CameraModel.OldClassOf(t)]; var n = byType[(int)t];
                if (o == null || n == null) continue;
                var p = CameraModel.FromOld(t, o.FirstFov.Value, o.ThirdFov.Value, o.AimFov.Value, o.ThirdDistance.Value, o.ThirdHeight.Value, o.AimDistance.Value, o.AimHeight.Value);
                n.Distance.Value = p.ThirdDistance; n.Height.Value = p.ThirdHeight; n.Fov.Value = p.ThirdFov; n.FirstFov.Value = p.FirstFovDelta;
                n.AimZoom.Value = p.AimZoom; n.AimDistance.Value = p.AimDistance; n.AimHeight.Value = p.AimHeight;
                sb.Append(t).Append(" dist ").Append(p.ThirdDistance.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(" fov ").Append(p.ThirdFov.ToString("0")).Append("; ");
                if (o.FirstFov.Value > 0f) sb.Append("(old first-person FOV ").Append(o.FirstFov.Value.ToString("0")).Append(" now Native) ");
            }
            done.Value = true;
            Plugin.Log.LogInfo("[Camera] vehicle types: carried over from the 4 classes: " + sb.ToString().Trim());
        }
    }
}
