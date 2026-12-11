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
        static readonly Entries[] byClass = new Entries[4];
        public const float TankBaseHeight = 1.2f;   // War Thunder ground camera: metres above the roof it aims from (old LandCameraHeight default)

        static ConfigEntry<CameraFraming> framing;
        public static CameraFraming Framing => framing != null ? framing.Value : CameraFraming.Native;
        static ConfigEntry<bool> heliFollowTravel;
        public static bool HeliFollowTravel => heliFollowTravel == null || heliFollowTravel.Value;

        public static void Bind(ConfigFile c)
        {
            framing = c.Bind("Camera", "Framing", CameraFraming.Adaptive, "Third-person vehicle cameras. Adaptive: Reloaded works out a camera distance for each vehicle from its size, so small and large vehicles look alike on screen. Native: the vehicle author's own camera positions.");
            heliFollowTravel = c.Bind("Camera", "HeliFollowTravel", true, "Helicopters, third person: the camera looks where the helicopter is going instead of where the nose points, so flying forward doesn't stare at the ground. LT aim still looks down the nose.");
            for (int i = 0; i < 4; i++)
            {
                var cls = (CamClass)i;
                var d = CameraModel.Defaults(cls);
                string p = CameraModel.Prefix[i], who = Who(cls);
                byClass[i] = new Entries
                {
                    FirstFov = c.Bind("Camera", p + "FirstPersonFOV", 0f, new ConfigDescription(who + ": field of view in first person. 0 = the game's own.", new AcceptableValueRange<float>(0f, 120f))),
                    ThirdFov = c.Bind("Camera", p + "ThirdPersonFOV", 0f, new ConfigDescription(who + ": field of view in third person. 0 = the game's own.", new AcceptableValueRange<float>(0f, 120f))),
                    AimFov = c.Bind("Camera", p + "AimFOV", 0f, new ConfigDescription(who + ": field of view while aiming with LT, first and third person. 0 = the normal zoom.", new AcceptableValueRange<float>(0f, 90f))),
                    ThirdDistance = c.Bind("Camera", p + "ThirdPersonDistance", d.ThirdDistance, new ConfigDescription(who + ": third-person camera distance. 100% = the automatic distance for each vehicle (Adaptive framing) or the author's own (Native); lower = closer.", new AcceptableValueRange<float>(0.3f, 3f))),
                    ThirdHeight = c.Bind("Camera", p + "ThirdPersonHeight", d.ThirdHeight, new ConfigDescription(who + ": raise or lower the third-person camera, in metres.", new AcceptableValueRange<float>(-3f, 6f))),
                    AimDistance = c.Bind("Camera", p + "AimDistance", d.AimDistance, new ConfigDescription(who + ": camera distance while aiming in third person, as a share of the third-person distance. Lower = closer, like aiming down sights.", new AcceptableValueRange<float>(0.3f, 1.5f))),
                    AimHeight = c.Bind("Camera", p + "AimHeight", d.AimHeight, new ConfigDescription(who + ": raise the camera while aiming in third person, in metres, so the vehicle sits lower under the reticle.", new AcceptableValueRange<float>(-2f, 6f))),
                };
            }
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
                var d = CameraModel.Defaults((CamClass)i);
                sb.Append(CameraModel.Prefix[i]).Append(" distance ").Append(e.ThirdDistance.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(" height ").Append(e.ThirdHeight.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append("; ");
                e.ThirdDistance.Value = d.ThirdDistance; e.ThirdHeight.Value = d.ThirdHeight;
            }
            old.Value = sb.ToString().Trim();
            done.Value = true;
            Plugin.Log.LogInfo("[Camera] Adaptive framing: third-person distance and height reset to defaults (were: " + old.Value + ")");
        }

        public static VehCategory CategoryOf(Vehicle v)
        {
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
            return CameraModel.Categorize(v.GetType().Name, v.isTurret, heavy);
        }

        public static CamClass ClassOf(Vehicle v)
        {
            if (v is Helicopter) return CamClass.Helicopter;
            if (v is Airplane) return CamClass.Plane;
            if (v is Boat) return CamClass.Boat;
            return CamClass.Ground;
        }

        // The player's current vehicle class (Ground when not seated).
        public static CamClass Current
        {
            get
            {
                var a = LocalPlayer.actor;
                return a != null && a.IsSeated() && a.seat.vehicle != null ? ClassOf(a.seat.vehicle) : CamClass.Ground;
            }
        }

        public static CamProfile Of(CamClass c)
        {
            var e = byClass[(int)c];
            if (e == null) return CameraModel.Defaults(c);
            return new CamProfile
            {
                FirstFov = e.FirstFov.Value, ThirdFov = e.ThirdFov.Value, AimFov = e.AimFov.Value,
                ThirdDistance = e.ThirdDistance.Value, ThirdHeight = e.ThirdHeight.Value,
                AimDistance = e.AimDistance.Value, AimHeight = e.AimHeight.Value,
            };
        }

        public static CamProfile Profile => Of(Current);
    }
}
