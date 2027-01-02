// Ravenfield: Reloaded (formerly Ravenfield Controller): controller-first overhaul for Ravenfield via SDL2 + Harmony.
// The plugin GUID stays "nick.ravenfield.controller" so existing configs, profiles and the co-op version check keep working.
// Gamepad values are added on top of the game's own keyboard/mouse input inside SteelInput,
// so everything that reads SteelInput (on foot, vehicles, turrets, aircraft) sees the controller.
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;

namespace RavenfieldController
{
    [BepInPlugin(Guid, "Ravenfield: Reloaded", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nick.ravenfield.controller";
        public const string Version = "0.85.20.626";

        internal static Plugin Instance;
        internal static bool DebugOverlay => Instance != null && Instance.showOverlay != null && Instance.showOverlay.Value;
        internal static ConfigFile Cfg => Instance != null ? Instance.Config : null;

        // The shared settings registry (Reloaded's config entries; Ravenfield's options join while the Settings tab is open).
        static SettingsRegistry registry; static int registryCount = -1;
        internal static SettingsRegistry Registry
        {
            get
            {
                if (registry == null) registry = new SettingsRegistry();
                var c = Cfg;
                if (c != null && c.Count != registryCount) { ModSettings.Register(registry, c); registryCount = c.Count; }
                return registry;
            }
        }
        internal static SettingsContext SettingsContext
        {
            get { try { return GameManager.instance != null && GameManager.IsIngame(out bool noPlay) && !noPlay ? SettingsContext.InMatch : SettingsContext.Frontend; } catch { return SettingsContext.Frontend; } }
        }
        // Reloaded's settings: the Settings screen on its Controls category.
        internal static void OpenModSettings()
        {
            SettingsTab.OpenStandalone(SettingsLayout.Controls);
        }
        internal static bool SettingsOpen => SettingsTab.StandaloneOpen;
        internal static BepInEx.Logging.ManualLogSource Log;
        internal static Gamepad Pad;
        internal static readonly float[] Values = new float[Enum.GetValues(typeof(KB)).Length];
        internal static readonly bool[] Held = new bool[Values.Length];
        internal static readonly bool[] WasHeld = new bool[Values.Length];
        static int polledFrame = -1;

        public enum PressMode { Hold, Toggle }
        static bool radioErr, coopLoadErr, coopInsertErr, tagsErr, mapErr, hqErr, so03Err;
        public enum LandMode { Legacy, Smooth, Modern }   // shown as Legacy / Standard / War Thunder (ModSettings.OptionLabel); names kept so saved configs load

        ConfigEntry<float> yawSpeed, pitchSpeed, lookCurve, aimSpeedMult, turnBoost, turnBoostDelay, turnBoostRamp, deadzone, outerDeadzone;
        ConfigEntry<bool> padUnfocused;
        ConfigEntry<bool> invertLookY, invertFlightPitch, sprintToggle, showOverlay;
        ConfigEntry<PressMode> mapMode;
        ConfigEntry<float> wheelHoldTime, wheelDeadzone;
        public float WheelHold => wheelHoldTime.Value;
        internal Wheel GameWheel => wheel;   // UX-05a gameplay tour (GameplayTour)
        ConfigEntry<KeyCode> overlayKey;
        ConfigEntry<bool> componentGallery, vehicleCameraReport;
        public bool ComponentGalleryOn => componentGallery != null && componentGallery.Value;

        bool sprintLatched, mapLatched;
        readonly Wheel wheel = new Wheel();
        readonly MenuNav menuNav = new MenuNav();
        ConfigEntry<bool> rumbleOn;
        ConfigEntry<float> rumbleStrength, aircraftFov, aircraftZoomFov, aircraftChase;
        ConfigEntry<bool> aircraftFovOn, southpaw, autoSprint, holdCrouchProne, markersOn, markerDistance;
        ConfigEntry<PressMode> aimMode, crouchMode;
        ConfigEntry<int> maxMarkers;
        ConfigEntry<bool> markVehicles;
        ConfigEntry<LandMode> planeMode, heliMode;
        ConfigEntry<float> flightAssist;
        public bool PlaneModern => planeMode.Value == LandMode.Modern;
        public bool HeliModern => heliMode.Value == LandMode.Modern;
        public bool InvertLook => invertLookY.Value;
        public bool InvertFlightPitch => invertFlightPitch.Value;   // SO-05d: the FPV's Helicopter mode follows it
        // Style for the aircraft the player is in now.
        LandMode AirMode => Extras.InPlane() ? planeMode.Value : heliMode.Value;
        public bool AircraftModern => AirMode == LandMode.Modern;
        public float FlightAssist => flightAssist.Value;
        ConfigEntry<float> markerLifetime, chaseLag, chaseRecenter;
        public bool MarkVehicles => markVehicles.Value;
        public float MarkerLifetime => markerLifetime.Value;
        ConfigEntry<LandMode> landMode;
        ConfigEntry<float> landLag, landDist, landCamHeight;
        public bool SmoothChaseCamera => Extras.InAircraft() ? (AirMode == LandMode.Smooth || (AirMode == LandMode.Modern && !ModernFlight.Active)) : landMode.Value == LandMode.Smooth;
        public float ChaseLag => (Extras.InAircraft() ? chaseLag.Value : landLag.Value) * CameraSettings.LagScale;
        public float ChaseRecenterDelay => chaseRecenter.Value;
        internal static Vector2 OrbitStick;
        internal static Vector2 LookDegrees;
        internal static bool SuppressLook; // set while a turret the mod is steering runs its Update
        ConfigEntry<float> turretTraverse, turretElevation;
        public bool LandModern => landMode.Value == LandMode.Modern;
        public float TurretTraverse => turretTraverse.Value;
        public float TurretElevation => turretElevation.Value;
        ConfigEntry<bool> planeFovOn;
        ConfigEntry<float> planeFov, planeZoomFov;
        // FOV, distance and height per vehicle class: CameraSettings (v0.67.11). The older entries stay bound
        // (hidden) only so their values can be carried over once.
        public int MaxMarkers => maxMarkers.Value;
        public bool ShowMarkerDistance => markerDistance.Value;
        internal static bool MarkersEnabled => Instance != null && Instance.markersOn.Value;
        bool aimLatched, crouchLatched, proneFired, wasSeated;
        float crouchHeldFor, autoSprintTime, markerHeldFor = -1f;
        internal static bool AimHeld;
        bool ltWasHeld;
        Btn wheelButton;
        float xHeldFor = -1f, dUpHeldFor = -1f, dDownHeldFor = -1f;
        bool grenadePad, grenadePadHeld;
        static bool so05Err, fireErr;
#if IM01_PROBE
        bool im01Err;
#endif
        float weaponHeldFor = -1f, squadHeldFor = -1f, seatHeldFor = -1f;
        internal static bool FreeLookActive;
        internal static Vector4 Flight;
        readonly List<KB> pulses = new List<KB>();
        float fullYawTime;

        void Awake()
        {
            Instance = this;
            Log = Logger;
            yawSpeed = Config.Bind("Look", "YawSpeed", 200f, new ConfigDescription("Hip-fire turn speed in degrees per second with the right stick fully pushed sideways.", new AcceptableValueRange<float>(30f, 600f)));
            pitchSpeed = Config.Bind("Look", "PitchSpeed", 130f, new ConfigDescription("Hip-fire up/down speed in degrees per second at full stick.", new AcceptableValueRange<float>(30f, 600f)));
            lookCurve = Config.Bind("Look", "ResponseCurve", 2.2f, new ConfigDescription("1 = linear. Higher = slower and finer near the centre, like Battlefield's default curve.", new AcceptableValueRange<float>(1f, 4f)));
            aimSpeedMult = Config.Bind("Look", "AimDownSightsMultiplier", 1.0f, new ConfigDescription("Extra multiplier while aiming. The game already slows aim to match the zoom.", new AcceptableValueRange<float>(0.2f, 2f)));
            turnBoost = Config.Bind("Look", "TurnBoost", 0.6f, new ConfigDescription("Extra turn speed (0.6 = +60%) after holding the stick fully sideways, for fast 180s.", new AcceptableValueRange<float>(0f, 2f)));
            turnBoostDelay = Config.Bind("Look", "TurnBoostDelay", 0.15f, new ConfigDescription("Seconds at full sideways stick before the boost starts.", new AcceptableValueRange<float>(0f, 1f)));
            turnBoostRamp = Config.Bind("Look", "TurnBoostRampTime", 0.4f, new ConfigDescription("Seconds for the boost to reach full strength.", new AcceptableValueRange<float>(0.05f, 2f)));
            invertLookY = Config.Bind("Look", "InvertY", false, "Invert vertical look.");
            padUnfocused = Config.Bind("Sticks", "IgnoreWhenUnfocused", true, "Ignore the controller while the game window is not focused (two copies on one PC for co-op testing; alt-tab).");
            deadzone = Config.Bind("Sticks", "Deadzone", 0.10f, new ConfigDescription("Inner deadzone for both sticks.", new AcceptableValueRange<float>(0f, 0.5f)));
            outerDeadzone = Config.Bind("Sticks", "OuterDeadzone", 0.95f, new ConfigDescription("Stick deflection that counts as fully pushed.", new AcceptableValueRange<float>(0.6f, 1f)));
            invertFlightPitch = Config.Bind("Vehicles", "InvertFlightPitch", false, "Invert pitch for helicopters and planes.");
            sprintToggle = Config.Bind("Controls", "SprintAutoHold", true, "Click the left stick to sprint until you stop moving. Controller only: Ravenfield's own Toggle Sprint now applies to the keyboard.");
            mapMode = Config.Bind("Controls", "MapButton", PressMode.Hold, "Only used while the tactical map (Tactical Map) is off. Toggle: tap View shows or hides Ravenfield's map, hold View opens deployment. Hold (legacy): the map shows while View is held, and hold D-pad up opens deployment.");
            wheelDeadzone = Config.Bind("Controls", "WheelDeadzone", WheelModel.DefaultDeadzone, new ConfigDescription("How far to push the stick before a wheel item is picked (the centre cancels). Bounded so a wheel can always be cancelled and always be picked.", new AcceptableValueRange<float>(WheelModel.MinDeadzone, WheelModel.MaxDeadzone)));
            wheelHoldTime = Config.Bind("Controls", "WheelHoldTime", 0.22f, new ConfigDescription("Seconds to hold Y or LB before the weapon or squad wheel opens. A shorter press is a tap.", new AcceptableValueRange<float>(0.1f, 0.6f)));
            showOverlay = Config.Bind("Debug", "ShowOverlay", false, "Show controller debug info on screen.");
            overlayKey = Config.Bind("Debug", "OverlayKey", KeyCode.F8, "Key that toggles the debug overlay.");
            vehicleCameraReport = Config.Bind("Debug", "VehicleCameraReport", true, "Developer: once per launch, at the first match, write BepInEx/vehicle-camera-report.txt with the measured size of every loaded vehicle (CAM-0).");
            componentGallery = Config.Bind("Debug", "ComponentGallery", false, "Developer only: F9 in a menu opens the UI component gallery (every component in every state).");
            UxJourney.Bind(Config);
            SettingsInventory.Bind(Config);
            SettingsShots.Bind(Config);
            ReviewShots.Bind(Config);
            CaptureTour.Bind(Config);

            rumbleOn = Config.Bind("Rumble", "Enabled", true, "Vibrate when firing, taking damage, or when your vehicle is hit.");
            rumbleStrength = Config.Bind("Rumble", "Strength", 0.8f, new ConfigDescription("Overall vibration strength.", new AcceptableValueRange<float>(0f, 1f)));
            aircraftFovOn = Config.Bind("Vehicles", "CustomHelicopterFOV", false, "Use your own field of view in helicopters.");
            aircraftFov = Config.Bind("Vehicles", "HelicopterFOV", 90f, new ConfigDescription("Field of view in helicopters when Custom Helicopter FOV is on.", new AcceptableValueRange<float>(40f, 120f)));
            aircraftZoomFov = Config.Bind("Vehicles", "HelicopterZoomFOV", 0f, new ConfigDescription("Field of view when zoomed with LT in helicopters. 0 = the game's normal zoom.", new AcceptableValueRange<float>(0f, 80f)));
            planeFovOn = Config.Bind("Vehicles", "CustomPlaneFOV", false, "Use your own field of view in planes.");
            planeFov = Config.Bind("Vehicles", "PlaneFOV", 90f, new ConfigDescription("Field of view in planes when Custom Plane FOV is on.", new AcceptableValueRange<float>(40f, 120f)));
            planeZoomFov = Config.Bind("Vehicles", "PlaneZoomFOV", 0f, new ConfigDescription("Field of view when zoomed with LT in planes. 0 = the game's normal zoom.", new AcceptableValueRange<float>(0f, 80f)));
            markersOn = Config.Bind("Markers", "Enabled", true, "In aircraft, tap LB to place a marker where you're aiming (tap again on a marker to remove it). Double-tap LB to clear all. With binoculars up, RT (or left click) tags in the same way, enemy soldiers included.");
            maxMarkers = Config.Bind("Markers", "MaxMarkers", 3, new ConfigDescription("Most markers at once. Placing another removes the oldest.", new AcceptableValueRange<int>(1, 10)));
            markerDistance = Config.Bind("Markers", "ShowDistance", true, "Show the distance under your own spots and marked friendly vehicles. Tagged enemies only show an icon.");
            markVehicles = Config.Bind("Markers", "MarkVehicles", true, "Tapping X on a vehicle (or near an enemy vehicle) marks it and follows it until it's destroyed.");
            markerLifetime = Config.Bind("Markers", "MarkerLifetime", 0f, new ConfigDescription("Seconds before a marker disappears on its own. 0 = never.", new AcceptableValueRange<float>(0f, 300f)));
            planeMode = Config.Bind("Vehicles", "PlaneControls", LandMode.Smooth, "Planes. Legacy: the game's own camera. Standard: a fluid chase camera (hold RB to orbit). War Thunder: the plane flies toward where you look. Right stick moves the aim, left stick up/down is throttle and left/right rolls by hand, LT zooms for finer aim, hold RB to look around. Gunner seats aim where the camera looks.");
            heliMode = Config.Bind("Vehicles", "HelicopterControls", LandMode.Smooth, "Helicopters. Legacy: the game's own camera. Standard: a fluid chase camera (hold RB to orbit). War Thunder: the nose follows your aim (right stick). Left stick up flies toward it, down backs off, centred hovers, left/right strafes. LT points the guns at the aim. Gunner seats aim where the camera looks.");
            flightAssist = Config.Bind("Vehicles", "PlaneAssistStrength", 5f, new ConfigDescription("War Thunder plane controls: how hard the plane steers toward your aim. Lower = gentler, higher = snappier.", new AcceptableValueRange<float>(1f, 12f)));
            chaseLag = Config.Bind("Vehicles", "AircraftCameraLag", 0.35f, new ConfigDescription("How far the aircraft chase camera trails behind turns. Higher = looser.", new AcceptableValueRange<float>(0.05f, 1.5f)));
            landMode = Config.Bind("Vehicles", "LandVehicleControls", LandMode.Modern, "Cars, tanks, boats and emplacements. Legacy: the game's own camera. Standard: a fluid chase camera that trails behind turns (right stick orbits in seats without a gun). War Thunder: free orbit camera, the turret turns toward where you look, LT zooms, and heavier driving.");
            landLag = Config.Bind("Vehicles", "LandCameraLag", 0.25f, new ConfigDescription("Standard mode only: how far the chase camera trails behind turns. Higher = looser.", new AcceptableValueRange<float>(0.05f, 1.5f)));
            landDist = Config.Bind("Vehicles", "LandChaseCameraDistance", 1.0f, new ConfigDescription("How far the car and tank camera sits from the vehicle. 1 = normal, lower = closer. Applies instantly.", new AcceptableValueRange<float>(0.5f, 3f)));
            landCamHeight = Config.Bind("Vehicles", "LandCameraHeight", 1.2f, new ConfigDescription("War Thunder mode: how high above the vehicle's roof the camera aims, in metres. Higher keeps the vehicle further below the reticle.", new AcceptableValueRange<float>(0f, 4f)));
            chaseRecenter = Config.Bind("Vehicles", "ChaseCameraRecenterDelay", 1.5f, new ConfigDescription("Seconds after you stop orbiting before the camera swings back behind the vehicle.", new AcceptableValueRange<float>(0.2f, 5f)));
            Riding.Bind(Config);
            turretTraverse = Config.Bind("Vehicles", "LandTurretTraverseSpeed", 40f, new ConfigDescription("War Thunder mode: how fast the turret turns sideways, in degrees per second.", new AcceptableValueRange<float>(10f, 120f)));
            turretElevation = Config.Bind("Vehicles", "LandTurretElevationSpeed", 20f, new ConfigDescription("War Thunder mode: how fast the gun moves up and down, in degrees per second.", new AcceptableValueRange<float>(5f, 60f)));
            aimMode = Config.Bind("Controls", "AimButton", PressMode.Hold, "LT: hold to aim, or press to toggle. Controller only: Ravenfield's own Toggle Aim now applies to the keyboard and mouse.");
            crouchMode = Config.Bind("Controls", "CrouchButton", PressMode.Hold, "B: hold to crouch, or press to toggle. Controller only: Ravenfield's own Toggle Crouch now applies to the keyboard.");
            holdCrouchProne = Config.Bind("Controls", "HoldCrouchForProne", true, "Hold B for half a second to go prone.");
            autoSprint = Config.Bind("Controls", "AutoSprint", false, "Sprint automatically when the left stick is pushed fully forward.");
            southpaw = Config.Bind("Sticks", "SwapSticks", false, "Swap the left and right sticks (southpaw).");
            aircraftChase = Config.Bind("Vehicles", "AircraftChaseCameraDistance", 1.0f, new ConfigDescription("Third-person aircraft camera distance. 1 = normal, 1.5 = 50% further out.", new AcceptableValueRange<float>(0.5f, 3f)));
            CameraSettings.Bind(Config);
            CameraSettings.Migrate(Config, aircraftFovOn, aircraftFov, aircraftZoomFov, planeFovOn, planeFov, planeZoomFov, aircraftChase, landDist, landCamHeight);
            CameraSettings.MigrateAdaptive(Config);
            CameraSettings.MigrateTypes(Config);
            Reticles.Bind(Config);
            VehicleSights.Bind(Config);
            RoleGear.Bind(Config);
            ImInsertion.Bind(Config);
            SoldierKit.Bind(Config); SoldierSides.Bind(Config); SoldierMoves.Bind(Config);
            SquadSwitch.Bind(Config);
            SquadTactics.Bind(Config);
            Pda.Bind(Config);
            Silencers.Bind(Config);
            GunKit.Bind(Config); VehicleKits.Bind(Config);
            LowPolyFx.Bind(Config);
            EdgeSmoothing.Bind(Config);
            SkyLight.Bind(Config);
            ExtraSlots.Bind(Config);
            Layouts.Bind(Config);
            AimAssist.Bind(Config);
            Profiles.Bind(Config);
            UiDump.Bind(Config);
            Skin.Bind(Config);
            Reloaded.Bind(Config);
            Hud.Bind(Config);
            ControlHints.Bind(Config);
            Objectives.Bind(Config);
            RadioComms.Bind(Config);
            HqRadio.Bind(Config);
            HudShots.Bind(Config);
            GameplayTrace.Bind(Config);
            PlayerTags.Bind(Config);
            MapMarkers.Bind(Config);
            Callsign.Bind(Config);
            Tactical.Bind(Config);
            Loading.Bind(Config);
            Death.Bind(Config);
            Aar.Bind(Config);
            Startup.Bind(Config);
            IntroVideo.Bind(Config);
            MenuMusicPlayer.Init();
            MapLists.Bind(Config);
            MatchScreen.Bind(Config);
            Frontend.Bind(Config);
            UiSounds.Bind(Config);
            WeaponPicker.Bind(Config);
            VehicleStore.Bind(Config);   // UX-V01b-1: vehicle favorites / recent
            SandboxPause.Register();     // UX-V01c: SANDBOX > VEHICLE SPAWNER in the pause menu (PauseModel extra section)
            VehiclePause.Register();     // YOUR VEHICLES in the pause menu (vehicle workbench)
            SettingsTab.Bind(Config);
            PerfTrace.Bind(Config);
            PerfFixes.Bind(Config);
            LoadAhead.Bind(Config);
            MenuPreload.Bind(Config);
            EventSystemGuard.Bind(Config);
            Logger.LogInfo("Settings registry: " + Registry.All.Count + " settings");
            Diagnostics.Init();
            Pad = new Gamepad(Logger);
            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Patches));
            harmony.PatchAll(typeof(ConfigFileSavePatch));   // UX-02 save guard: no save writes unapplied settings
            harmony.PatchAll(typeof(PerfFixPatches));   // PERF-1 loading boost (switches in [Settings], off by default)
            harmony.PatchAll(typeof(NoTargetWeaponSwitchPatch));   // the game: no weapon switch for a target that is already gone
            harmony.PatchAll(typeof(MenuPreloadPatches));   // P16 menu scene loads behind the splash
            harmony.PatchAll(typeof(ExtraPatches));
            harmony.PatchAll(typeof(UiInputPatches));
            harmony.PatchAll(typeof(PauseConfirmPatches));
            harmony.PatchAll(typeof(DeployPatches));
            harmony.PatchAll(typeof(RadioPrintPatch));
            harmony.PatchAll(typeof(HqOwnerPatch));     // Arcade HUD revision: HQ radio objective news
            harmony.PatchAll(typeof(HqTargetPatch));    // Arcade HUD revision: HQ radio armor / aircraft intel
            harmony.PatchAll(typeof(Callsign.SpawnPatch));
            harmony.PatchAll(typeof(ExtraSlotPatches));
            harmony.PatchAll(typeof(ObjectiveMapPatch));
            harmony.PatchAll(typeof(MissionEndPatch));
            harmony.PatchAll(typeof(TacticalPatches));
            harmony.PatchAll(typeof(MapVehiclePatch));
            harmony.PatchAll(typeof(SquadOrderPatches));
            harmony.PatchAll(typeof(SquadVehicles.Patches));  // the squad gets in and out with you
            harmony.PatchAll(typeof(Pickup.Patches));         // the helicopter at the end of Spec Ops takes everybody
            harmony.PatchAll(typeof(VehicleYield.Patches));   // friendly soldiers step aside for vehicles
            harmony.PatchAll(typeof(LoadingPatches));
            harmony.PatchAll(typeof(DeployCoverPatch));
            harmony.PatchAll(typeof(So01Director.Patches));   // SO-01b Enhanced Spec Ops (inert unless armed)
            harmony.PatchAll(typeof(ImInsertion.Patches));    // IM-05a helicopter insertion (inert unless chosen in Enhanced)
            harmony.PatchAll(typeof(So04Encounters.Patches)); // explosions near a mine clear it (inert without mines)
            harmony.PatchAll(typeof(Minefields.Patches));     // mines: a soldier kneels while he lays them
            harmony.PatchAll(typeof(So03Drops.Patches));      // SO-03 vehicle drops: smoke marker throw + burst hooks (inert without a pending drop)
            harmony.PatchAll(typeof(So05Drones.Patches));     // SO-05 drones: explosions near a drone damage it (inert without drones)
            harmony.PatchAll(typeof(AiTactics.Patches));      // SO-10 soldier tactics (inert unless Enhanced)
            harmony.PatchAll(typeof(So09Dogs.Patches));       // SO-09 attack dogs: knives and kicks reach them (inert without a dog)
            harmony.PatchAll(typeof(So06Support.Patches));    // SO-06 enemy support flares: FireFlare wind-up and kinds (inert unless Enhanced)
#if SO01_PROBE
            harmony.PatchAll(typeof(So01Probe.Patches));   // SO-01a dev-only native capability probe (read only)
#endif
#if IM01_PROBE
            // IM-01 dev-only immersion probes (timing; tests on F5 twice). A failure here must never stop the mod from loading.
            try { ImProbe.Init(harmony); } catch (Exception e) { im01Err = true; Logger.LogWarning("IM-01 probes off: " + e); }
#endif
#if FS01_PROBE
            harmony.PatchAll(typeof(FsProbe.Patches));     // FS-01a dev-only fire support capability probe (read only)
#endif
            harmony.PatchAll(typeof(DeathPatches));
            harmony.PatchAll(typeof(GunFx.Patches));          // muzzle gas, flames and tracers
            harmony.PatchAll(typeof(ShotPaths.Patches));       // scatter of mounted guns, twisting rockets and missiles
            harmony.PatchAll(typeof(Blasts.Patches));          // rockets, missiles, shells and bombs hurt soldiers further out
            harmony.PatchAll(typeof(SkyLight.Patches));       // time of day, sky and clouds on our own maps
            harmony.PatchAll(typeof(LowPolyFx.Patches));      // low-poly explosions, smoke and fire
            harmony.PatchAll(typeof(Blood.Patches));          // red low-poly blood for both sides
            harmony.PatchAll(typeof(SoldierKit.Patches));      // our own soldiers in the game's list of skins
            harmony.PatchAll(typeof(SoldierSides.Patches));    // which soldiers each side wears, kept over the game's presets
            harmony.PatchAll(typeof(Mounts.Patches));          // our own mounted guns on our own maps
            harmony.PatchAll(typeof(SeatGuns.Patches));        // the player's eyes behind the windshield of our own cars, and bots who don't shoot through it
            harmony.PatchAll(typeof(OwnVehicles.Patches));     // our own vehicles on our own maps, damage by part
            harmony.PatchAll(typeof(OwnPlaces.Patches));       // our guns that don't stand in for one of the game's, in its weapon list
            harmony.PatchAll(typeof(GunKit.Patches));          // your own guns with parts, before the silencers
            harmony.PatchAll(typeof(Binoculars.Patches));     // our own binoculars instead of the squad leader kit
            harmony.PatchAll(typeof(Stinger.Patches));        // our own Stinger instead of the HYDRA, only its looks
            harmony.PatchAll(typeof(EnemyShmel.Patches));      // the enemy's rocket against buildings, and when he may fire it
            harmony.PatchAll(typeof(EnemyIgla.Patches));      // when an enemy takes up his Igla and how often he fires it
            harmony.PatchAll(typeof(Javelin.Patches));        // our own Javelin instead of the SCALPEL
            harmony.PatchAll(typeof(Gadgets.Patches));        // our own C4 and Claymore
            harmony.PatchAll(typeof(Grenades.Patches));       // our own M67 and RGD-5 instead of the frag grenade
            harmony.PatchAll(typeof(Flashbang.Patches));      // our own M84 stun grenade
            harmony.PatchAll(typeof(SquadKit.Patches));       // our own M18, medic bag, ammo can and tool kit
            harmony.PatchAll(typeof(Knife.Patches));          // our own Ka-Bar: the kick button stabs whoever is right in front of you
            harmony.PatchAll(typeof(Scopes.Patches));         // looking through their scopes
            harmony.PatchAll(typeof(VehicleSights.Patches));  // first person in vehicles
            harmony.PatchAll(typeof(Silencers.Patches));      // silencers: yours come with the gun, damage at range
            harmony.PatchAll(typeof(SquadTactics.Patches));   // Spec Ops: orders for single soldiers
            harmony.PatchAll(typeof(SquadSwitch.Patches));    // Spec Ops: switch to a living squadmate
            harmony.PatchAll(typeof(SquadTakeover.Patches));  // Spec Ops: take over the next squadmate when killed
            harmony.PatchAll(typeof(Revive.Patches));         // Spec Ops: revive wounded soldiers, both sides
            harmony.PatchAll(typeof(Toast.Patches));          // the game's overlay text goes into the notification box
            harmony.PatchAll(typeof(ControlHints.Patches));   // first-time hints: a hit is no quiet moment
            harmony.PatchAll(typeof(Beacon.Patches));         // Spec Ops: Use picks up the PDA beacon
            harmony.PatchAll(typeof(SquadMortar.Patches));    // Spec Ops: the seventh squadmate, Use aims the mortar
            harmony.PatchAll(typeof(DroneJammers.Patches));   // Spec Ops: Use plants C4 on a jammer; blasts far away don't reach it
            harmony.PatchAll(typeof(SquadStealth.Patches));   // Spec Ops: bigger squads get noticed sooner
            harmony.PatchAll(typeof(Sight.Patches));   // both teams: nobody sees a person from across the map
            harmony.PatchAll(typeof(SpotIndicators.Patches)); // who is noticing you: ours instead of the game's
            harmony.PatchAll(typeof(VehiclePartEventPatch));   // the game: no error when a vehicle part breaks
            harmony.PatchAll(typeof(RadarSabotage.Patches));  // Spec Ops: Use plants a charge on the radar
            harmony.PatchAll(typeof(SquadPlan.Patches));      // Spec Ops: the squad you chose comes along
            harmony.PatchAll(typeof(SquadRoles.Patches));     // Spec Ops squad specialists: hand out jobs, one-soldier repairs
            harmony.PatchAll(typeof(AarPatches));
            harmony.PatchAll(typeof(MenuMusicPlayer.Patches));   // menu music until you deploy, no map sound before that
            harmony.PatchAll(typeof(ServiceRecord.Patches));  // kills per weapon for the service record
            harmony.PatchAll(typeof(StartupPatches));
            harmony.PatchAll(typeof(DeployEscapePatch));
            harmony.PatchAll(typeof(GamePromptPatches));
            harmony.PatchAll(typeof(FireSupport.CrewPatches));
            harmony.PatchAll(typeof(StabilizedTurretUpdatePatch));
            harmony.PatchAll(typeof(TankTurretInputPatch));
            harmony.PatchAll(typeof(MountedTurretInputPatch));
            MapLists.Patch(harmony);
            LoadAhead.Patch(harmony);   // PERF-01b: unpack several content files at once
            PerfTrace.Init(harmony);   // PERF-0: dev-only, patches nothing unless [Debug] PerfTrace is on
            ExplorerOnDemand.Hold();
            Logger.LogInfo("Ravenfield: Reloaded " + Version + " loaded");
        }

        bool switchErr, silencerErr, scopeErr, binocularErr, javelinErr, stingerErr, gunErr, warmErr;
        void Update()
        {
            PerfTrace.Tick();
            PerfFixes.Tick();
            LoadAhead.Tick();
            ExplorerOnDemand.Tick();
            MenuPreload.Tick();
            EventSystemGuard.Tick();
            UiDump.Tick();
            SettingsInventory.Tick();
            try { ReviewShots.Tick(); } catch (Exception e) { Logger.LogWarning("Review shots: " + e.Message); }
            try { HudShots.Tick(); } catch (Exception e) { Logger.LogWarning("HUD shots: " + e.Message); }
            Skin.Tick();
            try { CoopBridge.Tick(); } catch { }
            try { So03Drops.Tick(); } catch (Exception e) { if (!so03Err) { so03Err = true; Logger.LogWarning("SO-03 drops: " + e); } }
            try { So05Drones.Tick(); } catch (Exception e) { if (!so05Err) { so05Err = true; Logger.LogWarning("SO-05 drones: " + e); } }
            try { FireSupport.Tick(); } catch (Exception e) { if (!fireErr) { fireErr = true; Logger.LogWarning("Fire support: " + e); } }
            Pda.Tick();
            SquadMortar.Tick();
            Revive.Tick();       // before the jobs: someone back up keeps his
            SquadRoles.Tick();   // before the gear: it says who wears what
            try { SquadSwitch.Tick(); } catch (Exception e) { if (!switchErr) { switchErr = true; Logger.LogWarning("Squad switch: " + e); } }
            try { SquadTactics.Tick(); } catch (Exception e) { if (!switchErr) { switchErr = true; Logger.LogWarning("Soldier orders: " + e); } }
            SquadVehicles.Tick();
            VehicleYield.Tick();
            try { Silencers.Tick(); } catch (Exception e) { if (!silencerErr) { silencerErr = true; Logger.LogWarning("Silencers: " + e); } }
            RoleGear.Tick();
            SoldierSides.Tick(); SoldierKit.Tick();   // after the gear: it knows the jobs
            ControlHints.Tick();
#if IM01_PROBE
            if (!im01Err) try { ImProbe.Tick(); } catch (Exception e) { im01Err = true; Logger.LogWarning("IM-01 probes off: " + e); }
#endif
            try { Callsign.CoopTick(); } catch (Exception e) { if (!coopInsertErr) { coopInsertErr = true; Logger.LogWarning("Coop callsign: " + e); } }
            try { CoopInsert.Tick(); } catch (Exception e) { if (!coopInsertErr) { coopInsertErr = true; Logger.LogWarning("Coop insert: " + e); } }
            try { CoopLoad.Tick(); } catch (Exception e) { if (!coopLoadErr) { coopLoadErr = true; Logger.LogWarning("Coop loading: " + e); } }
            if (Input.GetKeyDown(overlayKey.Value)) showOverlay.Value = !showOverlay.Value;
            EnsurePolled();
            UiInput.Tick(Pad);
            MenuMusicPlayer.Tick();   // outside the menus' try: an error there must not leave the map silent
            try
            {
                Extras.EnsurePauseButton(() => SettingsTab.OpenStandalone());
                Screens.Tick();
                Reloaded.Tick();
                IntroVideo.Tick();
                try { Startup.Tick(); } catch (Exception e) { Logger.LogWarning("Startup: " + e); }
                ComponentGallery.HotkeyTick();
                try { MapLists.Tick(); } catch (Exception e) { Logger.LogWarning("Map lists: " + e); }
                try { MatchScreen.UpdateHub(); QuickPlay.Tick(); Frontend.Tick(); } catch (Exception e) { Logger.LogWarning("Match screen: " + e); }
                if (!Startup.BlocksInput && !Blackout.BlocksInput && !IntroVideo.BlocksInput) { Kit.Tick(); KitMotion.Tick(); ModsView.TickGlobal(); }
                else Kit.TickCovered();   // a Mods-page content reload covers the screen (v0.62.2)
                try { WeaponPicker.Tick(); } catch (Exception e) { Logger.LogWarning("Weapon picker: " + e); }
                try { Hud.Tick(); HudMotion.Update(); } catch (Exception e) { Logger.LogWarning("HUD: " + e); }
                try { HqRadio.Tick(); } catch (Exception e) { if (!hqErr) { hqErr = true; Logger.LogWarning("HQ radio: " + e); } }
                try { Loading.Tick(); Blackout.Tick(); Death.Tick(); Aar.Tick(); } catch (Exception e) { Logger.LogWarning("Loading/death: " + e); }
                try { PresetStore.Tick(); } catch (Exception e) { Logger.LogWarning("Presets: " + e); }
                // View in the pause menu also opens Settings.
                if (IngameMenuUi.instance != null && IngameMenuUi.IsOpen() && !Options.IsOpen() && !Kit.AnyOpen && Pad.Pressed(Btn.Back)) SettingsTab.OpenStandalone();
                else if (!Startup.BlocksInput && !Blackout.BlocksInput && !IntroVideo.BlocksInput) menuNav.Update(Pad, Time.unscaledDeltaTime);
                UiSounds.Flush();
            }
            catch (Exception e) { Logger.LogWarning("Menu navigation error: " + e); }
        }

        // Called from patches too, so values are fresh whichever runs first in a frame.
        internal static void EnsurePolled()
        {
            if (polledFrame == Time.frameCount) return;
            polledFrame = Time.frameCount;
            Instance.PollAndMap();
        }

        void PollAndMap()
        {
            Pad.StickDeadzone = deadzone.Value;
            Pad.StickOuter = outerDeadzone.Value;
            Pad.IgnoreUnfocused = padUnfocused.Value;
            Pad.Poll();
            GameplayTrace.Tick(Pad);
            Profiles.Tick(Pad);
            Array.Copy(Held, WasHeld, Held.Length);
            Array.Clear(Values, 0, Values.Length);
            Flight = Vector4.zero;
            Map();
            UpdateSoldierKey();
            // Quick grenade: RB on the pad or the keyboard key, on foot.
            {
                bool kb = !MenuNav.MenuMode && Application.isFocused && !So05Drones.Piloting && !SkyView.Up;
                bool gp = grenadePad || (kb && Input.GetKeyDown(ExtraSlots.GrenadeKey));
                bool gh = grenadePadHeld || (kb && Input.GetKey(ExtraSlots.GrenadeKey));
                grenadePad = grenadePadHeld = false;
                QuickGrenade.Update(gp, gh, Time.unscaledDeltaTime, k => SetB(k, true));
            }
            // Binds held for a short time (some game checks don't run every frame).
            for (int i = 0; i < holdUntil.Length; i++) if (holdUntil[i] > Time.unscaledTime) Values[i] = Mathf.Max(Values[i], 1f);
            for (int i = 0; i < Values.Length; i++) Held[i] = Values[i] > 0.5f;
        }

        void Map()
        {
            Riding.Stick = Vector2.zero;
            if (!Pad.Connected || Pad.Interrupted) CancelView(Pad.Connected ? "focus lost" : "no controller");
            if (!Pad.Connected) return;
            if (MenuNav.MenuMode)
            {
                // Menus are driven by MenuNav; only Start passes through (to close the pause menu).
                if (wheel.IsOpen) wheel.Close();
                CancelView("menu");
                // Start closes the pause menu; on other screens it jumps to the main button (MenuNav).
                if (IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) SetB(KB.TogglePauseMenu, Pad.Held(Btn.Start));
                if (Pad.Held(Btn.Start)) startFromMenu = true;
                return;
            }
            // A Start press that a menu used (DEPLOY, a screen's main action) must not reach the game's pause toggle
            // when gameplay resumes while it is still held: it waits for the release.
            if (startFromMenu && !Pad.Held(Btn.Start)) startFromMenu = false;
            // SO-05: flying a drone: the drone reads the pad itself; the soldier gets nothing but Start (pause).
            if (So05Drones.Piloting || SkyView.Up)
            {
                if (wheel.IsOpen) wheel.Close();
                CancelView(Pda.Showing ? "PDA" : SquadMortar.Showing ? "mortar" : "drone");
                SetB(KB.TogglePauseMenu, Pad.Held(Btn.Start) && !startFromMenu);
                return;
            }

            Vector2 ls = Pad.LeftStick, rs = Pad.RightStick;
            if (southpaw.Value) { var t = ls; ls = rs; rs = t; }

            // Aim (LT): hold, or toggle. UX-02 (0.76.2): the pad's own setting, independent of Ravenfield's Toggle Aim
            // (which now only affects the keyboard and mouse; PadToggleSync keeps the game's toggle state in step).
            var meA = LocalPlayer.actor;
            bool seatedNow = meA != null && meA.IsSeated();
            if (meA == null || meA.dead || seatedNow != wasSeated) { aimLatched = false; crouchLatched = false; }
            wasSeated = seatedNow;
            if (aimMode.Value == PressMode.Toggle)
            {
                if (LtFree && !ltWasHeld) aimLatched = !aimLatched;
                AimHeld = aimLatched;
            }
            else AimHeld = LtFree;
            ltWasHeld = LtFree;
            bool riding = Riding.Yours != null;      // a motorcycle: the triggers are gas and brakes, the right stick leans (Riding.cs)
            if (riding) { AimHeld = false; aimLatched = false; }
            float dt = Time.unscaledDeltaTime;
            // UX-05c: hold timers run on the wall clock (summed frame deltas ran about half speed on the Proton laptop,
            // 0.85.0.1 trace). Aim and look speeds keep the frame delta.
            float now = Time.realtimeSinceStartup;
            float hdt = lastHoldClock > 0f ? Mathf.Clamp(now - lastHoldClock, 0f, 0.1f) : 0f;
            lastHoldClock = now;
            Wheel.Deadzone = wheelDeadzone.Value;
            RadialLock();

            // Movement (game convention: X axes are negative to the right).
            Set(KB.Horizontal, -ls.x);
            Set(KB.Vertical, ls.y);

            // Look: convert stick to degrees per frame, then divide out the game's mouse
            // multiplier (4 x slider^2) so speeds are true degrees/second. The game still applies
            // its own zoom scaling while aiming down sights.
            Vector2 look = Curve(rs, lookCurve.Value);
            if (!seatedNow && !MenuNav.MenuMode) look *= AimAssist.Factor(AimHeld, dt);
            if (Mathf.Abs(rs.x) > 0.9f) fullYawTime += dt; else fullYawTime = 0f;
            float boost = 1f + turnBoost.Value * Mathf.Clamp01((fullYawTime - turnBoostDelay.Value) / turnBoostRamp.Value);
            float ads = AimHeld ? aimSpeedMult.Value : 1f;
            float gameMult = 4f * Mathf.Max(0.01f, Options.GetScaledMouseSensitivity(OptionSlider.Id.MouseSensitivity));
            Set(KB.AimX, -look.x * yawSpeed.Value * boost * ads * dt / gameMult);
            Set(KB.AimY, (invertLookY.Value ? -1f : 1f) * look.y * pitchSpeed.Value * ads * dt / gameMult);

            // Ground vehicles: left stick drives, right stick aims turrets.
            LookDegrees = new Vector2(look.x * yawSpeed.Value * boost * ads, (invertLookY.Value ? -1f : 1f) * look.y * pitchSpeed.Value * ads);
            if (landMode.Value == LandMode.Modern && LocalPlayer.actor != null && LocalPlayer.actor.IsSeated() && !Extras.InAircraft())
            {
                var d = TankControls.ShapeDriving(new Vector2(ls.x, ls.y), dt);
                Set(KB.CarSteer, -d.x);
                Set(KB.CarThrottle, d.y);
            }
            else
            {
                TankControls.ResetDriving();
                Set(KB.CarSteer, -ls.x);
                Set(KB.CarThrottle, ls.y);
            }

            if (riding)
            {
                TankControls.ResetDriving(); Set(KB.CarSteer, -ls.x); Set(KB.CarThrottle, Pad.LeftTrigger > .08f ? -Pad.LeftTrigger : Pad.RightTrigger > .08f ? Pad.RightTrigger : 0f);
                if (!Pad.Held(Btn.RB)) { Riding.Stick = rs; Set(KB.AimX, 0f); Set(KB.AimY, 0f); LookDegrees = Vector2.zero; }
            }

            // Aircraft: left stick = throttle + yaw, right stick = pitch + roll.
            // Added straight to the game's helicopter/plane input vector (yaw, throttle, roll, pitch)
            // rather than through key binds, so mouse-bound flight axes and zoom don't scale it to zero.
            float pitch = (invertFlightPitch.Value ? -1f : 1f) * rs.y;
            Flight = new Vector4(ls.x, ls.y, rs.x, pitch);
            ModernFlight.Update(dt);
            if (ModernFlight.Active)
            {
                // Right stick moves the aim. Planes: left stick = throttle + manual roll. Helicopters: the autopilot
                // does everything from the left stick (forward/back toward the aim, strafe).
                if (ModernFlight.IsHeli) { ModernFlight.HeliStick = new Vector2(ls.x, ls.y); Flight = Vector4.zero; }
                else { ModernFlight.ManualRoll = ls.x; Flight = new Vector4(0f, ls.y, ls.x, 0f); }
            }

            // Free-look in vehicles: hold RB. The camera is freed (no zoom) and snaps back on
            // release; the right stick then moves only the camera, not the aircraft.
            var me = LocalPlayer.actor;
            bool seated = me != null && me.IsSeated();
            FreeLookActive = seated && Pad.Held(Btn.RB) && !wheel.IsOpen;
            if (FreeLookActive) ZeroFlightStick();
            // Right stick orbits the smooth chase camera: always in seats without a weapon (car drivers),
            // otherwise only while free-look (RB) is held.
            bool orbitFree = seated && !Extras.InAircraft() && !SeatCaps.Current.ActiveOffensive;   // a horn is not a gun (v0.67.0)
            OrbitStick = seated && !wheel.IsOpen && (FreeLookActive || orbitFree) ? rs : Vector2.zero;

            // D-pad right on foot is the PDA and its beacon (Pda.Tick; Nick 26 Dec: the D-pad no longer leans, the keyboard still does).

            // Triggers and buttons.
            SetB(KB.Fire, RtFree && !riding);
            if (!PadToggleSync.Drive(PadToggleSync.Aim, OptionToggle.Id.ToggleAim, AimHeld)) SetB(KB.Aim, AimHeld);
            SetB(KB.Jump, Pad.Held(Btn.A));

            // Crouch (B): hold or toggle; holding it a moment goes prone.
            if (Pad.Pressed(Btn.A)) crouchLatched = false;
            bool crouch;
            if (crouchMode.Value == PressMode.Toggle)
            {
                if (Pad.Pressed(Btn.B)) crouchLatched = !crouchLatched;
                crouch = crouchLatched;
            }
            else crouch = Pad.Held(Btn.B);
            if (Pad.Held(Btn.B)) crouchHeldFor += hdt; else { crouchHeldFor = 0f; proneFired = false; }
            if (!seated && holdCrouchProne.Value && crouchHeldFor > 0.5f && !proneFired)
            {
                proneFired = true;
                crouchLatched = false;
                SetB(KB.Prone, true);
            }
            if (!PadToggleSync.Drive(PadToggleSync.Crouch, OptionToggle.Id.ToggleCrouch, crouch)) SetB(KB.Crouch, crouch);
            SetB(KB.Countermeasures, Pad.Held(Btn.B));
            UpdateView(hdt);
            if (seated) VehicleSights.Pad(Pad);
            bool scoping = !seated && Scopes.Pad(Pad, hdt);        // looking through a scope: D-pad up and down zoom
            // In aircraft X places markers; elsewhere it reloads.
            if (seated) HandleSeatedX(hdt);
            else
            {
                // On foot (Battlefield-style): X tap = reload, X hold = use / interact.
                markerHeldFor = -1f;
                if (Pad.Pressed(Btn.X)) xHeldFor = 0f;
                if (xHeldFor >= 0f)
                {
                    if (Pad.Held(Btn.X)) { xHeldFor += hdt; if (xHeldFor > 0.3f) SetB(KB.Use, true); }
                    else { if (xHeldFor <= 0.3f) HoldFor(KB.Reload, 0.2f); xHeldFor = -1f; }
                }
                // RB = quick grenade (run after Map, together with the keyboard key).
                grenadePad = Pad.Pressed(Btn.RB); grenadePadHeld = Pad.Held(Btn.RB);
                // D-pad up: fire mode on press (UX-05 D2). Only the legacy hold-map mode keeps tap = fire mode on release,
                // hold = deployment (there View hold shows the map, D3).
                if (scoping) dUpHeldFor = -1f;
                else if (ViewRouting.DUpHoldDeploys(LegacyHoldMap))
                {
                    if (Pad.Pressed(Btn.DUp)) dUpHeldFor = 0f;
                    if (dUpHeldFor >= 0f)
                    {
                        if (Pad.Held(Btn.DUp)) { dUpHeldFor += hdt; if (dUpHeldFor >= ViewRouting.HoldSeconds) { pulses.Add(KB.OpenLoadout); Pad.Consume(Btn.DUp); GameplayTrace.Note("loadout", "legacy hold DUp -> OpenLoadout (press consumed)"); dUpHeldFor = -1f; } }
                        else { FireMode.Toggle(); dUpHeldFor = -1f; }
                    }
                }
                else
                {
                    dUpHeldFor = -1f;
                    // Spec Ops with squadmates: tap = fire mode on release, hold = soldier wheel (UpdateWheels).
                    if (Pad.Pressed(Btn.DUp) && !SquadSwitch.Available) { FireMode.Toggle(); GameplayTrace.Note("firemode", "DUp press"); }
                }
            }
            bool wheelWas = wheel.IsOpen;     // the sticks were read before this frame's choice closed it (then Gamepad.HoldStick)
            UpdateWheels(hdt);
            if (wheel.IsOpen || wheelWas) { Set(KB.AimX, 0f); Set(KB.AimY, 0f); ZeroFlightStick(); LookDegrees = Vector2.zero; }
            // The Y wheel is picked with the left stick (Nick 2026-12-08: the right thumb is holding Y): stand still meanwhile.
            if ((wheel.IsOpen || wheelWas) && wheel.LeftStick) { Set(KB.Horizontal, 0f); Set(KB.Vertical, 0f); Set(KB.Sprint, 0f); }
            SetB(KB.Kick, Pad.Held(Btn.RStick));
            SetB(KB.ThirdPersonToggle, Pad.Held(Btn.RStick));
            if (seated)
            {
                // D-pad left / right: previous / next seat you can take (Nick 11 Dec, was seat 4 / seat 2; down was seat 3).
                // Up: tap = seat 1, hold = seat wheel (UpdateWheels).
                if (Pad.Pressed(Btn.DRight)) SeatStep.Request(LocalPlayer.actor, 1);
                if (Pad.Pressed(Btn.DLeft)) SeatStep.Request(LocalPlayer.actor, -1);
            }
            else if (scoping) dDownHeldFor = -1f;
            else if (ExtraSlots.HasBinoculars || LeaderGlass.Elsewhere)
            {
                // D-pad down: tap = binoculars up/down, hold = prone.
                if (Pad.Pressed(Btn.DDown)) dDownHeldFor = 0f;
                if (dDownHeldFor >= 0f)
                {
                    if (Pad.Held(Btn.DDown)) { dDownHeldFor += hdt; if (dDownHeldFor > 0.3f) { SetB(KB.Prone, true); dDownHeldFor = -1f; } }
                    else { ExtraSlots.ToggleBinoculars(); dDownHeldFor = -1f; }
                }
            }
            else
            {
                dDownHeldFor = -1f;
                SetB(KB.Prone, Pad.Held(Btn.DDown));
            }
            SetB(KB.Map, mapOut);
            SetB(KB.TogglePauseMenu, Pad.Held(Btn.Start) && !startFromMenu);

            // Sprint: click to latch, released when the stick returns to centre or you aim.
            bool sprintWant;
            if (sprintToggle.Value)
            {
                if (Pad.Pressed(Btn.LStick)) sprintLatched = !sprintLatched;
                if (ls.magnitude < 0.3f || AimHeld) sprintLatched = false;
                sprintWant = sprintLatched;
            }
            else sprintWant = Pad.Held(Btn.LStick);
            if (!PadToggleSync.Drive(PadToggleSync.Sprint, OptionToggle.Id.ToggleSprint, sprintWant)) SetB(KB.Sprint, sprintWant);
            if (sprintLatched || Pad.Held(Btn.LStick)) aimLatched = false;

            if (autoSprint.Value && ls.y > 0.85f && ls.magnitude > 0.95f && !AimHeld)
            {
                autoSprintTime += dt;
                if (autoSprintTime > 0.25f) SetB(KB.Sprint, true);
            }
            else autoSprintTime = 0f;
        }

        // On foot, Y: tap = next weapon, hold = weapon wheel (RB is the quick grenade).
        // LB: tap = the game's quick squad call, hold = squad order wheel.
        void UpdateWheels(float dt)
        {
            foreach (var k in pulses) SetB(k, true);
            pulses.Clear();

            bool canWheel = Wheels.CanOpen();
            var me = LocalPlayer.actor;
            bool seated = me != null && me.IsSeated();
            if (seated)
            {
                // RB is free-look in vehicles (tap still cycles the seat's weapons). D-pad up: tap = seat 1, hold = seat wheel.
                // A quick RB press without moving the right stick still counts as a tap.
                if (weaponHeldFor >= 0f && Pad.RightStick.magnitude > 0.3f) weaponHeldFor = 999f;
                HandleWheelButton(Btn.RB, ref weaponHeldFor, dt, false, KB.NextWeapon, null);
                if (Pad.Pressed(Btn.Y)) pulses.Add(KB.NextWeapon);
                if (VehicleSights.CanZoom) seatHeldFor = -1f;      // D-pad up is the sight's zoom then
                else HandleWheelButton(Btn.DUp, ref seatHeldFor, dt, canWheel, KB.Seat1, () => Wheels.BuildWeaponWheel(wheel, wheelButton.ToString()));
            }
            else
            {
                seatHeldFor = -1f;
                HandleWheelButton(Btn.Y, ref weaponHeldFor, dt, canWheel, KB.NextWeapon, () => Wheels.BuildWeaponWheel(wheel, wheelButton.ToString()));
                if (Scopes.CanZoom) soldierHeldFor = -1f;
                else if (!ViewRouting.DUpHoldDeploys(LegacyHoldMap) && (SquadSwitch.Available || soldierHeldFor >= 0f))
                    HandleWheelButton(Btn.DUp, ref soldierHeldFor, dt, canWheel && SquadSwitch.Available, KB.FireMode, () => SquadSwitch.BuildWheel(wheel, "DUp"), FireMode.Toggle);
            }
            if (seated) soldierHeldFor = -1f;
            // D-pad left on foot: tap = the gun's light (or laser), hold = the gun wheel.
            if (seated) gunHeldFor = -1f;
            else HandleWheelButton(Btn.DLeft, ref gunHeldFor, dt, canWheel, KB.Call, () => Wheels.BuildGunWheel(wheel, "DLeft"), GunKit.Tap);
            // In aircraft, tapping LB spots: place/remove a marker (double-tap clears all). Hold still opens the squad wheel.
            Action lbTap = seated && Extras.InAircraft() && markersOn.Value ? (Action)MarkerTap : null;
            HandleWheelButton(Btn.LB, ref squadHeldFor, dt, canWheel, KB.Call, () => Wheels.BuildSquadWheel(wheel, "LB"), lbTap);

            if (wheel.IsOpen && (GameplayTour.HoldsWheel || SoldierKeyWheel)) { }   // a tour wheel: no live selection, never confirmed
            else if (wheel.IsOpen)
            {
                if (!canWheel) CancelWheel(LocalPlayer.actor == null || LocalPlayer.actor.dead ? "dead" : "menu");
                else if (wheel.UpdateSelection(wheel.LeftStick ? Pad.LeftStick : Pad.RightStick)) Pad.Rumble(0.15f, 0.05f, 25);
            }
        }

        // ---- UX-05c radial input lock (D7) ----
        // While a gameplay wheel is open: B cancels it (nothing runs, the opening button's release is swallowed), and
        // every other button or trigger that goes down is consumed until it is released, so it neither acts while the
        // wheel is open nor fires when the wheel closes (no jump, crouch, reload, fire, seat change, grenade...).
        // Movement keeps working with right-stick wheels; aim and flight sticks are zeroed as before. Start still
        // pauses (the menu closes the wheel without running it).
        float lastHoldClock;
        bool rtLock, ltLock;
        bool RtFree => Pad.RTHeld && !rtLock;
        bool LtFree => Pad.LTHeld && !ltLock;
        internal static bool FireLocked => Instance != null && Instance.rtLock;
        static readonly Btn[] lockable = { Btn.A, Btn.B, Btn.X, Btn.Y, Btn.LB, Btn.RB, Btn.LStick, Btn.RStick, Btn.DUp, Btn.DDown, Btn.DLeft, Btn.DRight, Btn.Back };

        // Something that read the pad itself (the PDA) went away: whatever is held does nothing until it is let go.
        internal static void HoldInputs()
        {
            if (Instance == null || Pad == null || !Pad.Connected) return;
            foreach (var b in lockable) if (Pad.Held(b)) Pad.Consume(b);
            Instance.rtLock = Pad.RTHeld; Instance.ltLock = Pad.LTHeld;
        }

        void RadialLock()
        {
            if (!Pad.RTHeld) rtLock = false;
            if (!Pad.LTHeld) ltLock = false;
            if (!wheel.IsOpen || GameplayTour.HoldsWheel) return;
            if (Pad.Pressed(Btn.B))
            {
                if (!wheel.Back()) CancelWheel("B");      // out of a sub-wheel first
                Pad.Consume(Btn.B);
                Pad.Rumble(0.1f, 0.1f, 30);
            }
            // 0.85.1.5 (Nick 14 Dec): Start cancels the wheel first; the press is not consumed, so Pause still opens.
            else if (Pad.Pressed(Btn.Start)) CancelWheel("Start");
            // A or RB opens the sub-wheel you point at, and chooses once the button was let go.
            else if (Pad.Pressed(Btn.A) && wheelButton != Btn.A || Pad.Pressed(Btn.RB) && wheelButton != Btn.RB)
            {
                if (wheel.Press()) Pad.Rumble(0.15f, 0.05f, 25);
                if (Pad.Pressed(Btn.A)) Pad.Consume(Btn.A);
                if (Pad.Pressed(Btn.RB)) Pad.Consume(Btn.RB);
            }
            // Death, leaving or losing the vehicle, or another vehicle cancels a pending choice (no stale pick, and a
            // seat wheel can't stay open once the D-pad up handler stops running on foot).
            else if (WheelContext() != wheelCtx) CancelWheel("context " + wheelCtx + " -> " + WheelContext());
            else
                foreach (var b in lockable)
                    if (b != wheelButton && Pad.Held(b)) Pad.Consume(b);
            if (Pad.RTHeld) rtLock = true;
            if (Pad.LTHeld) ltLock = true;
        }

        string wheelCtx = "";

        static string WheelContext()
        {
            var me = LocalPlayer.actor;
            if (me == null || me.dead) return "dead";
            if (!me.IsSeated()) return "foot";
            var v = me.seat != null ? me.seat.vehicle : null;
            return v == null ? "seated" : "vehicle " + v.GetInstanceID();
        }

        // Close without running anything; the opening button's release is swallowed.
        void CancelWheel(string why)
        {
            wheel.Cancel(why);
            Pad.Consume(wheelButton);
            ResetWheelHold(wheelButton);
        }

        // Keyboard: hold SquadSwitch.Key = the soldier wheel, the mouse points, release = switch. Runs without a pad too.
        float soldierHeldFor = -1f, gunHeldFor = -1f, gunKeyFor = -1f;
        bool soldierKey; Vector2 soldierAim; KeyCode soldierWith;
        internal static bool WheelOpen => Instance != null && Instance.wheel.IsOpen;
        internal static bool SoldierKeyWheel => Instance != null && Instance.soldierKey && Instance.wheel.IsOpen;
        void UpdateSoldierKey()
        {
            if (soldierKey && !wheel.IsOpen) soldierKey = false;          // closed by something else (B, a menu)
            if (soldierKey)
            {
                if (!Application.isFocused || MenuNav.MenuMode || !Wheels.CanOpen() || WheelContext() != wheelCtx) { wheel.Cancel("keyboard"); soldierKey = false; return; }
                if (wheel.TakeRecentre()) soldierAim = Vector2.zero;      // a sub-wheel opened: point again
                soldierAim = Vector2.ClampMagnitude(soldierAim + new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 0.15f, 1f);
                wheel.UpdateSelection(soldierAim);
                if (Input.GetKeyUp(soldierWith)) { wheel.Confirm(); soldierKey = wheel.IsOpen; }   // it stays open on a sub-wheel: press again to choose
                return;
            }
            if (wheel.IsOpen || MenuNav.MenuMode || !Application.isFocused) { gunKeyFor = -1f; return; }
            // The gun's key does both: a tap is the light, holding it the gun wheel.
            var g = GunKit.TorchKey; bool gunWheel = false;
            if (g != KeyCode.None)
            {
                if (Input.GetKeyDown(g)) gunKeyFor = 0f;
                else if (gunKeyFor >= 0f && Input.GetKey(g)) { gunKeyFor += Time.unscaledDeltaTime; gunWheel = gunKeyFor >= wheelHoldTime.Value; }
                else if (gunKeyFor >= 0f) { gunKeyFor = -1f; GunKit.Tap(); }
                if (gunWheel) gunKeyFor = -1f;
            }
            var k = SquadSwitch.Key;
            bool one = SquadTactics.SingleKey != KeyCode.None && Input.GetKeyDown(SquadTactics.SingleKey);      // the command wheel and single soldiers work the same way
            bool orders = one || SquadTactics.Key != KeyCode.None && Input.GetKeyDown(SquadTactics.Key);
            if (gunWheel) k = g; else if (orders) k = one ? SquadTactics.SingleKey : SquadTactics.Key; else if (k == KeyCode.None || !Input.GetKeyDown(k)) return;
            var me = LocalPlayer.actor;
            if (!Wheels.CanOpen() || me == null) return;
            if (gunWheel) { if (me.IsSeated()) return; Wheels.BuildGunWheel(wheel, ""); }
            else if (one) { if (!SquadTactics.Available) return; Wheels.BuildSoldierWheel(wheel, ""); }
            else if (orders) Wheels.BuildSquadWheel(wheel, "");
            else { if (!SquadSwitch.Available || me.IsSeated()) return; SquadSwitch.BuildWheel(wheel, ""); }
            soldierWith = k;
            if (!wheel.IsOpen) return;
            wheel.Key = k.ToString(); wheel.LeftStick = false;
            soldierAim = Vector2.zero; soldierKey = true; wheelCtx = WheelContext();
        }

        void ResetWheelHold(Btn b)
        {
            if (b == Btn.Y || b == Btn.RB) weaponHeldFor = -1f;
            else if (b == Btn.LB) squadHeldFor = -1f;
            else if (b == Btn.DLeft) gunHeldFor = -1f;
            else if (b == Btn.DUp) seatHeldFor = soldierHeldFor = -1f;
        }

        void HandleWheelButton(Btn b, ref float heldFor, float dt, bool canWheel, KB tapBind, Action open, Action tapAction = null)
        {
            if (Pad.Pressed(b)) heldFor = 0f;
            if (heldFor < 0f) return;
            if (Pad.Held(b))
            {
                heldFor += dt;
                if (!wheel.IsOpen && canWheel && open != null && heldFor >= wheelHoldTime.Value)
                {
                    wheelButton = b;
                    wheelCtx = WheelContext();
                    open();
                    wheel.LeftStick = WheelModel.PickWithLeftStick(b.ToString());
                    if (wheel.IsOpen) Pad.Rumble(0.2f, 0.1f, 40);
                }
                return;
            }
            // Released.
            if (wheel.IsOpen && wheelButton == b) wheel.Confirm();
            else if (heldFor < wheelHoldTime.Value) { if (tapAction != null) tapAction(); else SetB(tapBind, true); }
            heldFor = -1f;
        }

        // In vehicles, X: tap = reload, hold = exit.
        float lastMarkerTap = -10f;
        void HandleSeatedX(float dt)
        {
            if (Pad.Pressed(Btn.X)) markerHeldFor = 0f;
            if (markerHeldFor < 0f) return;
            if (Pad.Held(Btn.X))
            {
                markerHeldFor += dt;
                if (markerHeldFor > 0.45f) { pulses.Add(KB.Use); markerHeldFor = -1f; }
                return;
            }
            markerHeldFor = -1f;
            HoldFor(KB.Reload, 0.2f);
        }

        internal void MarkerTap()
        {
            if (Time.time - lastMarkerTap < 0.35f) { Markers.Clear(); Pad.Rumble(0.3f, 0.3f, 120); lastMarkerTap = -10f; }
            else { Markers.ToggleAtAim(maxMarkers.Value); lastMarkerTap = Time.time; }
        }

        static void ZeroFlightStick()
        {
            Flight.z = 0f; Flight.w = 0f;
        }

        // View (UX-05b, 0.85.0, Nick 13 Dec D1-D3/D6): tap = tactical map (or the game's map with the tactical map off),
        // hold 0.40 s = deployment, on the death card a press = deployment at once. Full map open: a press closes it.
        // Resolved by TapHoldModel (never both); every press that opens or closes something is consumed until release
        // (Gamepad.Consume), so the screen on top never sees its release. Spec Ops has no pad peek any more (D1): the
        // tactical map opens on OBJECTIVES; the keyboard Tab peek and the HUD mission panel stay.
        // Legacy (TacticalMap off + MapButton Hold): the map shows while View is held, and hold D-pad up opens deployment.
        bool mapOut;
        bool startFromMenu;   // Start went down on a menu and is still held (see Map)
        // The game's own big map, from the LB squad wheel (Nick 2026-12-08, v0.58.2: View is the tactical map).
        bool wheelMap;
        public bool GameMapOpen => wheelMap;
        public void ToggleGameMap() { wheelMap = !wheelMap; }
        readonly TapHoldModel viewTap = new TapHoldModel(ViewRouting.HoldSeconds);
        internal static float TourViewHold;   // GameplayTour: show the hold hint at this progress (0 = live)
        internal static float ViewHoldProgress => TourViewHold > 0f ? TourViewHold : Instance != null && Instance.viewTap.Pending && Instance.viewTap.HeldFor >= ViewRouting.IndicatorAfter ? Instance.viewTap.Progress : 0f;
        internal bool LegacyHoldMap => !Tactical.Enabled && mapMode.Value == PressMode.Hold;

        ViewFacts ReadViewFacts()
        {
            var a = LocalPlayer.actor;
            return new ViewFacts
            {
                Dead = a == null || a.dead,
                Seated = a != null && !a.dead && a.IsSeated(),
                Tactical = Tactical.Enabled,
                LegacyHoldMap = LegacyHoldMap,
                FullMapOpen = wheelMap || (!Tactical.Enabled && mapLatched),
                WheelOpen = wheel.IsOpen,
            };
        }

        // A menu took over (pause, deploy, a Kit screen): drop a pending View press without a tap or hold.
        void CancelView(string why)
        {
            if (viewTap.Cancel(Pad.Held(Btn.Back) || Pad.IsConsumed(Btn.Back)) == TapHoldEvent.Cancel) GameplayTrace.Note("view", "cancel (" + why + ")");
        }

        void OpenDeployFromView(string why)
        {
            pulses.Add(KB.OpenLoadout);
            Pad.Consume(Btn.Back);
            GameplayTrace.Note("view", why + " -> OpenLoadout (press consumed)");
        }

        void UpdateView(float dt)
        {
            Objectives.PanelHeld = false;   // D1: no pad peek
            if (GameManager.gameOver) { CancelView("match over"); mapOut = false; return; }
            var f = ReadViewFacts();
            GamePrompt.LegacyHoldMap = f.LegacyHoldMap;
            bool tactical = f.Tactical;
            if (tactical) mapLatched = false; else wheelMap = false;

            if (Pad.Pressed(Btn.Back))
            {
                var act = ViewRouting.OnPress(f);
                switch (act)
                {
                    case ViewAction.Ignore: GameplayTrace.Note("view", "ignored (wheel open)"); break;
                    case ViewAction.OpenDeploy: viewTap.Cancel(true); OpenDeployFromView("death card press"); break;
                    case ViewAction.CloseFullMap:
                        viewTap.Cancel(true); wheelMap = false; mapLatched = false; Pad.Consume(Btn.Back);
                        GameplayTrace.Note("view", "close full map (press consumed)");
                        break;
                }
            }
            if (f.LegacyHoldMap)
            {
                viewTap.Cancel(Pad.Held(Btn.Back));
                mapLatched = false;
                mapOut = Pad.Held(Btn.Back) && !f.Dead && !f.WheelOpen;
                return;
            }
            if (f.WheelOpen) CancelView("wheel open");
            else
            {
                var e = viewTap.Update(Pad.Held(Btn.Back), Time.realtimeSinceStartup, ViewRouting.Context(f));
                if (e == TapHoldEvent.Tap)
                {
                    GameplayTrace.Note("view", "tap after " + Mathf.RoundToInt(viewTap.LastHeld * 1000f) + " ms in " + viewTap.Context);
                    if (ViewRouting.OnTap(f) == ViewAction.OpenTactical) { GameplayTrace.Note("view", "tactical request"); Tactical.Request(); }
                    else { mapLatched = !mapLatched; GameplayTrace.Note("view", mapLatched ? "game map open" : "game map closed"); }
                }
                else if (e == TapHoldEvent.Hold) OpenDeployFromView("hold " + Mathf.RoundToInt(ViewRouting.HoldSeconds * 1000f) + " ms in " + viewTap.Context);
                else if (e == TapHoldEvent.Cancel) GameplayTrace.Note("view", "cancel (context " + viewTap.Context + " -> " + ViewRouting.Context(f) + ")");
            }
            mapOut = tactical ? wheelMap : mapLatched;
        }

        bool Latch(PressMode mode, Btn b, ref bool latched)
        {
            if (mode == PressMode.Hold) { latched = false; return Pad.Held(b); }
            if (Pad.Pressed(b)) latched = !latched;
            return latched;
        }

        internal static void Rumble(float lo, float hi, uint ms)
        {
            if (Instance == null || !Instance.rumbleOn.Value || MenuNav.MenuMode) return;
            float k = Instance.rumbleStrength.Value;
            Pad.Rumble(lo * k, hi * k, ms);
        }

        static Vector2 Curve(Vector2 v, float exponent)
        {
            float m = v.magnitude;
            if (m <= 0f) return Vector2.zero;
            return v / m * Mathf.Pow(Mathf.Clamp01(m), Mathf.Max(0.1f, exponent));
        }

        static void Set(KB bind, float value) => Values[(int)bind] = value;
        static readonly float[] holdUntil = new float[Enum.GetValues(typeof(KB)).Length + 8];
        static void HoldFor(KB bind, float seconds) => holdUntil[(int)bind] = Time.unscaledTime + seconds;
        static void SetB(KB bind, bool held) { if (held) Values[(int)bind] = 1f; }

        bool preCullHooked;

        // First-person vehicle motion samples the vehicle every physics step.
        void FixedUpdate() { try { VehicleMotion.Sample(); } catch { } try { Revive.Pull(); } catch { } }

        void LateUpdate()
        {
            if (!preCullHooked) { Camera.onPreCull += SkySync.PreCull; Camera.onPreCull += Extras.OnPreCull; Camera.onPreCull += CameraBlend.PreCull; Camera.onPreCull += VehicleMotion.PreCull; Camera.onPostRender += CameraBlend.PostRender; StartCoroutine(VehicleMotion.EndOfFrameLoop()); preCullHooked = true; }
            try { Startup.LateTick(); } catch (Exception e) { Logger.LogWarning("Startup: " + e.Message); }
            try { Frontend.LateTick(); } catch (Exception e) { Logger.LogWarning("Frontend cover: " + e.Message); }
            try { ExtraSlots.Tick(MenuNav.MenuMode); }
            catch (Exception e) { Logger.LogWarning("Extra slots: " + e.Message); }
            try { VehicleFrame.TickReport(vehicleCameraReport.Value); } catch { }
            try { Extras.UpdateVehicleCamera(); }
            catch (Exception e) { Logger.LogWarning("Vehicle camera error: " + e.Message); }
            try { Objectives.LateTick(); } catch (Exception e) { Logger.LogWarning("Objective marker: " + e.Message); }
            try { MapMarkers.Tick(); } catch (Exception e) { if (!mapErr) { mapErr = true; Logger.LogWarning("Map markers: " + e); } }
            try { PlayerTags.Tick(); } catch (Exception e) { if (!tagsErr) { tagsErr = true; Logger.LogWarning("Player tags: " + e); } }
            SoldierMoves.Tick();   // right after the animations: guns hang on the hands it moves. Catches its own errors
            MountCrews.Tick();
            try { OwnVehicles.Warm(); } catch (Exception e) { if (!warmErr) { warmErr = true; Logger.LogWarning("Vehicles ahead of the spawner: " + e); } }
            try { GunKit.Tick(); } catch (Exception e) { if (!gunErr) { gunErr = true; Logger.LogWarning("Guns: " + e); } }     // after the animations
            try { Binoculars.Tick(); } catch (Exception e) { if (!binocularErr) { binocularErr = true; Logger.LogWarning("Binoculars: " + e); } }
            try { Javelin.Tick(); } catch (Exception e) { if (!javelinErr) { javelinErr = true; Logger.LogWarning("Javelin: " + e); } }
            try { Stinger.Tick(); } catch (Exception e) { if (!stingerErr) { stingerErr = true; Logger.LogWarning("Stinger: " + e); } }
            EnemyShmel.Tick();      // the same
            EnemyIgla.Tick();      // catches its own errors and stops for good after one
            try { Scopes.Tick(); } catch (Exception e) { if (!scopeErr) { scopeErr = true; Logger.LogWarning("Scopes: " + e); } }
            VehicleSights.Tick();  // catches its own errors and stops for good after one
            GunFx.Tick();          // before the explosions: it adds dust to them
            Blood.Tick();          // the same: spray and drops; catches its own errors and stops for good after one
            LowPolyFx.Tick();      // catches its own errors and stops for good after one
            EdgeSmoothing.Tick();  // the same
            SkyLight.Tick();       // the same
            try { RadioComms.LateTick(); } catch (Exception e) { if (!radioErr) { radioErr = true; Logger.LogWarning("Radio comms: " + e); } }
        }

        void OnGUI()
        {
            PerfBench.DrawBanner();   // PERF-01a: only in a benchmark launch
            if (Loading.HidesOverlays || Blackout.HidesOverlays || IntroVideo.HidesOverlays) { if (showOverlay.Value) PerfTrace.DrawOverlay(); return; }   // the loading curtain or a blackout covers the screen: no wheels, markers or toasts over it
            wheel.Draw();
            if (!MenuNav.MenuMode && (So05Drones.Piloting || So05Drones.FeedShowing))
            {
                // SO-05: flying a drone: the feed HUD replaces the soldier's overlays (markers stay: the recon drone tags).
                So05Drones.DrawGui();
                Markers.Draw(markerDistance.Value);
                SpotIndicators.Draw();
            }
            else if (!MenuNav.MenuMode && Pda.Showing) Pda.DrawGui();
            else if (!MenuNav.MenuMode && SquadMortar.Showing) SquadMortar.DrawGui();
            else if (!MenuNav.MenuMode)
            {
                Markers.Draw(markerDistance.Value);
                SpotIndicators.Draw();
                FireSupport.DrawGui();
                Extras.DrawVehicleCrosshair();
                Reticles.DrawTourCard();
                Crosshair.Draw();
                VehicleSights.DrawGui();
                ImInsertion.DrawGui();
                Revive.DrawGui();
                RadarSabotage.DrawGui();
                DroneJammers.DrawGui();
                Layouts.DrawHints();
                ControlHints.DrawGui();
                float vh = ViewHoldProgress;
                if (vh > 0f) ImguiKit.HoldHint("View|", "Hold: deployment", vh);   // pad only: the keyboard has no hold-View (M stays the game map)
                TankControls.DrawAimDot();
                ModernFlight.DrawReticle();
            }
            if (!MenuNav.MenuMode) Flashbang.DrawGui();      // white over all of the above
            if (MenuNav.MenuMode) SettingsTab.DrawPreview();
            if (MenuNav.MenuMode) ControlsScreen.DrawGui();
            menuNav.Draw();
            Tactical.DrawGui();
            Recorder.Draw();
            Toast.Draw();
            if (!showOverlay.Value) return;
            string text = $"Ravenfield: Reloaded {Version}  ({overlayKey.Value} hides)\n{Pad.Status}\n" +
                (Pad.Connected
                    ? $"{Pad.Name} [{Pad.TypeName}]\nLS {Pad.LeftStick}  RS {Pad.RightStick}  LT {Pad.LeftTrigger:0.00}  RT {Pad.RightTrigger:0.00}\nSprint latched: {sprintLatched}"
                    : "No controller connected");
            string veh = TankControls.DebugText();
            string camText = VehicleCamDiag.Text();   // CAM-0 vehicle camera page
            if (camText.Length > 0) veh = veh.Length > 0 ? veh + "\n" + camText : camText;
            if (veh.Length > 0) text += "\n" + veh;
            float hgt = 100 + (veh.Length > 0 ? 18 * (veh.Split('\n').Length) : 0);
            try { VehicleCamDiag.DrawGizmos(); } catch { }
            GUI.Box(new Rect(10, 10, 720, hgt), "");
            GUI.Label(new Rect(20, 15, 700, hgt - 5), text);
            PerfTrace.DrawOverlay();
        }

        void OnDestroy()
        {
            Profiles.SaveActive();
            if (preCullHooked) { Camera.onPreCull -= SkySync.PreCull; Camera.onPreCull -= Extras.OnPreCull; Camera.onPreCull -= CameraBlend.PreCull; Camera.onPreCull -= VehicleMotion.PreCull; Camera.onPostRender -= CameraBlend.PostRender; }
            Pad?.Close();
        }
    }

    internal static class Patches
    {
        // Allow camera free-look in locked vehicle seats while the free-look button is held,
        // without needing to aim (which would zoom).
        [HarmonyPatch(typeof(FpsActorController), "IsMouseLookEnabled")]
        [HarmonyPostfix]
        static void FreeLook(FpsActorController __instance, ref bool __result)
        {
            if (Plugin.FreeLookActive) { __result = true; return; }
            // Zooming with LT in a pilot/driver seat keeps the camera pointing forward, so the right
            // stick keeps flying the aircraft for precise aiming. Hold RB as well to look around.
            bool locked = (bool)MouseViewLocked.GetValue(__instance);
            if (Plugin.AimHeld && locked) __result = false;
        }

        [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.HelicopterInput))]
        [HarmonyPostfix]
        static void Heli(ref Vector4 __result)
        {
            AddFlight(ref __result);
            if (ModernFlight.Active && !(GameManager.gameOver || LoadoutUi.IsOpen() || IngameMenuUi.IsOpen() || StrategyUi.IsOpen()))
                __result += ModernFlight.Autopilot();
        }

        [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.AirplaneInput))]
        [HarmonyPostfix]
        static void Plane(FpsActorController __instance, ref Vector4 __result)
        {
            AddFlight(ref __result);
            if (ModernFlight.Active && !(GameManager.gameOver || LoadoutUi.IsOpen() || IngameMenuUi.IsOpen() || StrategyUi.IsOpen()))
            {
                __result += ModernFlight.Autopilot(); // the plane clamps the total itself
            }
        }

        static void AddFlight(ref Vector4 result)
        {
            Plugin.EnsurePolled();
            if (GameManager.gameOver || LoadoutUi.IsOpen() || IngameMenuUi.IsOpen() || StrategyUi.IsOpen()) return;
            result += Plugin.Flight;
        }

        static readonly System.Reflection.FieldInfo MouseViewLocked =
            AccessTools.Field(typeof(FpsActorController), "mouseViewLocked");

        // SteelInput's static accessors are marked NoInlining by the preloader patcher,
        // so these hooks see every read the game makes.
        [HarmonyPatch(typeof(SteelInput), nameof(SteelInput.GetAxis))]
        [HarmonyPostfix]
        static void GetAxis(KB input, ref float __result)
        {
            Plugin.EnsurePolled();
            if ((Plugin.SuppressLook || ModernFlight.SuppressLook) && (input == KB.AimX || input == KB.AimY)) { __result = 0f; return; }
            if (So05Drones.Piloting || SkyView.Up) { __result = 0f; return; }   // SO-05: the soldier stands still while you fly a drone
            __result += Plugin.Values[(int)input];
        }

        [HarmonyPatch(typeof(SteelInput), nameof(SteelInput.GetButton))]
        [HarmonyPostfix]
        static void GetButton(KB input, ref bool __result)
        {
            Plugin.EnsurePolled();
            if (input == KB.Fire && (ExtraSlots.SuppressFire || SkyView.SwallowsFire)) { __result = false; return; }
            if ((So05Drones.Piloting || SkyView.Up) && input != KB.TogglePauseMenu || VehiclesScreen.Swallows(input) || RolesScreen.Swallows(input)) { __result = false; return; }
            __result |= Plugin.Held[(int)input];
        }

        [HarmonyPatch(typeof(SteelInput), nameof(SteelInput.GetButtonDown))]
        [HarmonyPostfix]
        static void GetButtonDown(KB input, ref bool __result)
        {
            Plugin.EnsurePolled();
            if (input == KB.Fire && (ExtraSlots.SuppressFire || SkyView.SwallowsFire)) { __result = false; return; }
            if ((So05Drones.Piloting || SkyView.Up) && input != KB.TogglePauseMenu || VehiclesScreen.Swallows(input) || RolesScreen.Swallows(input)) { __result = false; return; }
            int i = (int)input;
            __result |= Plugin.Held[i] && !Plugin.WasHeld[i];
        }

        [HarmonyPatch(typeof(SteelInput), nameof(SteelInput.GetButtonUp))]
        [HarmonyPostfix]
        static void GetButtonUp(KB input, ref bool __result)
        {
            Plugin.EnsurePolled();
            if (input == KB.Fire && (ExtraSlots.SuppressFire || SkyView.SwallowsFire)) { __result = false; return; }
            if ((So05Drones.Piloting || SkyView.Up) && input != KB.TogglePauseMenu || VehiclesScreen.Swallows(input) || RolesScreen.Swallows(input)) { __result = false; return; }
            int i = (int)input;
            __result |= !Plugin.Held[i] && Plugin.WasHeld[i];
        }
    }
}
