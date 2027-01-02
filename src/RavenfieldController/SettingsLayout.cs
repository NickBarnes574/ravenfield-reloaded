// UX-02 stage C (0.76.3 pilot): the new Settings information architecture, as data. Pure (no Unity), so
// tests/SettingsLayoutTests.cs can prove every Controls/Camera setting is placed exactly once and nothing from the old
// CONTROLS / AIMING / VEHICLES categories is lost. Approved IA (package DESIGN_SPECIFICATION, decision 1):
// Gameplay, Controls, Camera, HUD & Interface, Graphics, Audio + the Support utility. Pilot (Nick 11 Dec): Controls and
// Camera are rebuilt; the other categories keep today's rows under their new names until the pilot is approved.
// Advanced tuning expands in place inside its own group (decision 2: contextual, progressive disclosure); a route
// opens a different page (vehicle type tuning, overrides, button layout) and B comes back one level.
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum PageItemKind { Header, Setting, Route, Expander, Special }

    internal sealed class PageItem
    {
        public PageItemKind Kind;
        public string Text;       // header text, label override, route/expander label
        public string Id;         // setting id (Setting) / special name (Special)
        public string Page;       // route target
        public string Group;      // expander group: advanced rows of this group show while it is expanded
        public bool Advanced;     // shown only while its group's expander is open
        public override string ToString() => Kind + " " + (Id ?? Page ?? Text);
    }

    // One setting's dependency: changeable only while another setting has a given value. The value is kept (spec:
    // "do not reset disabled dependent values"); the row shows LOCKED and A explains.
    internal sealed class SettingDependency
    {
        public string On;         // the setting it depends on
        public object Needs;      // the value it needs (bools; enums compared by name)
        public bool Not;          // ...or must NOT have
        public string Reason;
    }

    internal static class SettingsLayout
    {
        public const string Gameplay = "GAMEPLAY", Controls = "CONTROLS", Camera = "CAMERA", Hud = "HUD & INTERFACE", Graphics = "GRAPHICS", Audio = "AUDIO";
        public const string Support = "SUPPORT & TROUBLESHOOTING";
        public static readonly string[] Categories = { Gameplay, Controls, Camera, Hud, Graphics, Audio, Support };
        // UI Kit 2.0 pilot (UX-03a): the rail icon of each category, by Reloaded icon id (never an upstream file name).
        public static string IconOf(string cat)
        {
            switch (cat)
            {
                case Gameplay: return IconId.Shield;
                case Controls: return IconId.Gamepad2;
                case Camera: return IconId.Camera;
                case Hud: return IconId.SlidersHorizontal;
                case Graphics: return IconId.Monitor;
                case Audio: return IconId.Volume2;
                case Support: return IconId.Info;
                default: return IconId.Settings;
            }
        }
        // 0.76.4 (stage D, Nick approved the pilot 11 Dec): every category is built from pages now.
        public static bool IsPilot(string cat) => Categories.Contains(cat);

        // Pages: a category's root page has the category's name; sub-pages are "<CATEGORY>/<NAME>".
        public const string CameraTypes = "CAMERA/VEHICLE TYPE TUNING", CameraOverrides = "CAMERA/INDIVIDUAL VEHICLE OVERRIDES", ControlsLayout = "CONTROLS/BUTTON LAYOUT";
        // Menu rebuild step 1 (Nick 2 Jan 2027): these two opened the game's own options screen before.
        public const string KeyBinds = "CONTROLS/KEY BINDINGS", ScreenSizes = "GRAPHICS/RESOLUTION";
        public static string Parent(string page) { int i = page.LastIndexOf('/'); return i < 0 ? null : page.Substring(0, i); }
        public static string Title(string page) { int i = page.LastIndexOf('/'); return i < 0 ? page : page.Substring(i + 1); }
        public static string Crumb(string page) => page.Replace("/", "  ›  ");

        // Pilot rows that leave the old Controls/Aiming/Vehicles categories for another new category (CSV "Proposed location").
        public static readonly Dictionary<string, string> Relocated = new Dictionary<string, string>
        {
            { "Controls.GrenadeSlot", Gameplay }, { "Controls.BinocularSlot", Gameplay },
            { "Controls.ButtonHints", Hud },
            { "Markers.Enabled", Hud }, { "Markers.MaxMarkers", Hud }, { "Markers.ShowDistance", Hud }, { "Markers.MarkVehicles", Hud }, { "Markers.MarkerLifetime", Hud },
            { "Controls.TacticalMap", Support }, { "Sticks.IgnoreWhenUnfocused", Support },
        };

        // Where today's categories go while the other four wait for stage D (their rows unchanged).
        public static readonly Dictionary<string, string[]> Interim = new Dictionary<string, string[]>
        {
            { Gameplay, new[] { "GAME", "MATCHES" } },
            { Hud, new[] { "HUD & RETICLES", "INTERFACE" } },
            { Graphics, new[] { "VIDEO" } },
            { Audio, new[] { "AUDIO & MUSIC" } },
            { Support, new[] { "ABOUT" } },
        };

        // The game's own options the pilot moves out of GAME / CONTROLS (MOUSE).
        public static readonly HashSet<string> PilotNative = new HashSet<string>
        {
            "game.slider.Fov", "game.toggle.ToggleAim", "game.toggle.ToggleCrouch", "game.toggle.ToggleSprint",
            "game.slider.MouseSensitivity", "game.slider.HelicopterSensitivity", "game.slider.PlaneSensitivity",
        };

        // Two stores, one effective switch (package: "Hitmarkers one effective On/Off", control hints coordinated):
        // the row shows On only when both gates are on and sets both, so the Reloaded HUD and the game's own HUD
        // (the fallback) agree. Stored values are not changed until the row is used.
        public static readonly Dictionary<string, string[]> Combined = new Dictionary<string, string[]>
        {
            { "Hitmarkers", new[] { "game.toggle.Hitmarkers", "Hud.ShowHitmarker" } },
            { "ControlHints", new[] { "game.toggle.ControlHints", "Hud.ShowPrompts" } },
        };

        // Help for Ravenfield's own options (the game ships none; GameSettings used "Ravenfield's own option.").
        public static readonly Dictionary<string, string> NativeHelp = new Dictionary<string, string>
        {
            { "game.dropdown.Difficulty", "How well bots aim and react. Takes effect in the next match." },
            { "game.dropdown.BotNames", "Where bots get their names from. Takes effect for bots that spawn after Apply." },
            { "game.dropdown.BloodSplats", "How much blood shows when soldiers are hit." },
            { "game.toggle.AutoReload", "Reload by itself when the magazine runs empty." },
            { "game.toggle.NeverendingBattles", "Instant Action matches never end: no victory screen, no After Action Report and the map list never moves on. In co-op the host's setting decides." },
            { "game.toggle.KillIndicator", "Shows a short marker when you kill someone. Separate from hitmarkers and the death screen." },
            { "game.toggle.AutoLoadLastVehicleMod", "Ravenfield's old option that loads the last used vehicle mod by itself at startup. Kept for compatibility." },
            { "game.slider.SfxVolume", "Volume of weapons, vehicles, explosions and the world." },
            { "game.slider.MusicVolume", "Game music. It also scales Reloaded's menu music (see Menu music volume)." },
            { "game.slider.MusicStingVolume", "The short music cues at the start and end of a match and when a point is captured." },
            { "game.dropdown.AudioMix", "How sound is mixed for your speakers or headphones. Applied when you press Apply." },
            { "game.dropdown.AudioVoiceCount", "How many sounds can play at once. Lower helps slow computers; higher keeps distant sounds in big battles." },
            { "game.dropdown.Quality", "Unity quality level: shadows, textures and effects together. Can only change in the menu." },
            { "game.toggle.FullScreen", "Full screen or a window. Can only change in the menu. Resolution has its own list below." },
            { "game.toggle.VSync", "Syncs frames to your display to stop tearing. Can add a little input delay." },
            { "game.dropdown.DrawDistance", "How far away the world is drawn." },
            { "game.toggle.HDR", "High dynamic range lighting." },
            { "game.dropdown.AntiAliasing", "Ravenfield's own filter over the finished picture. It can add to Smooth edges, but it also softens fine detail." },
            { "game.dropdown.TerrainQuality", "Detail of the ground mesh." },
            { "game.dropdown.VegetationDensity", "How much grass and small vegetation is drawn." },
            { "game.dropdown.VegetationDrawDistance", "How far away grass and vegetation is drawn." },
            { "game.dropdown.MuzzleFlashLight", "Whether gunfire lights up its surroundings." },
            { "game.toggle.WeatherEffects", "Rain and other weather effects on maps that have them." },
            { "game.toggle.ClothPhysics", "Moving cloth on flags and uniforms." },
            { "game.toggle.ColorCorrection", "The map's color grading." },
            { "game.toggle.AmbientOcclusion", "Soft shadows where surfaces meet." },
            { "game.dropdown.Bloom", "Glow around bright lights." },
        };

        public static readonly Dictionary<string, SettingDependency> Dependencies = new Dictionary<string, SettingDependency>
        {
            { "Markers.ShowDistance", new SettingDependency { On = "Markers.Enabled", Needs = true, Reason = "Turn on Aircraft and binocular markers first" } },
            { "Markers.MarkVehicles", new SettingDependency { On = "Markers.Enabled", Needs = true, Reason = "Turn on Aircraft and binocular markers first" } },
            { "Markers.MaxMarkers", new SettingDependency { On = "Markers.Enabled", Needs = true, Reason = "Turn on Aircraft and binocular markers first" } },
            { "Markers.MarkerLifetime", new SettingDependency { On = "Markers.Enabled", Needs = true, Reason = "Turn on Aircraft and binocular markers first" } },
            { "Hud.CoopMarkerDistance", new SettingDependency { On = "Hud.CoopNameTags", Needs = "Off", Not = true, Reason = "Teammate markers are off" } },
            { "Hud.CoopMarkerShowDistance", new SettingDependency { On = "Hud.CoopNameTags", Needs = "Off", Not = true, Reason = "Teammate markers are off" } },
            { "Hud.CoopMarkersThroughObstacles", new SettingDependency { On = "Hud.CoopNameTags", Needs = "Off", Not = true, Reason = "Teammate markers are off" } },
            { "MapLists.CountdownSeconds", new SettingDependency { On = "MapLists.AutoAdvance", Needs = true, Reason = "Turn on Auto advance to change the countdown" } },
            { "Interface.MenuMusicVolume", new SettingDependency { On = "Interface.CustomMenuMusic", Needs = true, Reason = "Turn on Reloaded menu music first" } },
            { "Interface.SplashSeconds", new SettingDependency { On = "Interface.ReloadedSplash", Needs = true, Reason = "Turn on the Reloaded splash first" } },
            { "Interface.IntroVideo", new SettingDependency { On = "Interface.ReloadedSplash", Needs = true, Reason = "Turn on the Reloaded splash first" } },
            { "Look.AimAssistStrength", new SettingDependency { On = "Look.AimAssist", Needs = true, Reason = "Turn on Aim assist to change its strength" } },
            { "Rumble.Strength", new SettingDependency { On = "Rumble.Enabled", Needs = true, Reason = "Turn on Vibration to change its strength" } },
            { "Controls.TacticalSnapDistance", new SettingDependency { On = "Controls.TacticalSnapping", Needs = true, Reason = "Turn on Cursor snapping to change its distance" } },
            { "Controls.MapButton", new SettingDependency { On = "Controls.TacticalMap", Needs = false, Reason = "With the tactical map on, tap View opens it and hold View opens deployment; this applies to Ravenfield's own map (Support > compatibility)" } },
        };

        static PageItem H(string t) => new PageItem { Kind = PageItemKind.Header, Text = t };
        static PageItem S(string id, string label = null) => new PageItem { Kind = PageItemKind.Setting, Id = id, Text = label };
        static PageItem A(string group, string id, string label = null) => new PageItem { Kind = PageItemKind.Setting, Id = id, Text = label, Group = group, Advanced = true };
        static PageItem X(string group, string label) => new PageItem { Kind = PageItemKind.Expander, Group = group, Text = label };
        static PageItem R(string page, string label) => new PageItem { Kind = PageItemKind.Route, Page = page, Text = label };
        static PageItem Sp(string name, string label = null) => new PageItem { Kind = PageItemKind.Special, Id = name, Text = label };

        public static List<PageItem> Page(string page)
        {
            switch (page)
            {
                case Controls: return new List<PageItem>
                {
                    H("CONTROLLER PROFILES"),
                    S("Controls.PerControllerProfiles", "Separate controller profiles"),
                    Sp("ProfileEditing", "Editing"),
                    H("CONTROLLER AIMING"),
                    S("Look.YawSpeed", "Horizontal look speed"),
                    S("Look.PitchSpeed", "Vertical look speed"),
                    S("Look.InvertY", "Invert look"),
                    S("Look.AimAssist", "Aim assist"),
                    S("Look.AimAssistStrength", "Aim assist strength"),
                    S("Sticks.SwapSticks", "Swap sticks"),
                    X("aiming", "Advanced aiming & calibration"),
                    A("aiming", "Look.ResponseCurve", "Response curve"),
                    A("aiming", "Look.AimDownSightsMultiplier", "Look speed while aiming"),
                    A("aiming", "Look.TurnBoost", "Turn boost"),
                    A("aiming", "Look.TurnBoostDelay", "Turn boost delay"),
                    A("aiming", "Look.TurnBoostRampTime", "Turn boost ramp time"),
                    A("aiming", "Sticks.Deadzone", "Stick deadzone"),
                    A("aiming", "Sticks.OuterDeadzone", "Outer deadzone"),
                    H("CONTROLLER BUTTONS"),
                    S("Controls.AimButton", "Aim (controller)"),
                    S("Controls.CrouchButton", "Crouch (controller)"),
                    S("Controls.HoldCrouchForProne", "Hold crouch to go prone"),
                    S("Controls.SprintAutoHold", "Click to keep sprinting"),
                    S("Controls.AutoSprint", "Sprint at full stick"),
                    S("Controls.MapButton", "View button (tactical map off)"),
                    X("buttons", "Advanced button timing"),
                    A("buttons", "Controls.WheelHoldTime", "Wheel hold time"),
                    A("buttons", "Controls.WheelDeadzone", "Wheel pick distance"),
                    H("VIBRATION"),
                    S("Rumble.Enabled", "Vibration"),
                    S("Rumble.Strength", "Vibration strength"),
                    H("VEHICLE CONTROLS"),
                    S("Vehicles.PlaneControls", "Plane controls"),
                    S("Vehicles.HelicopterControls", "Helicopter controls"),
                    S("Vehicles.LandVehicleControls", "Ground vehicle controls"),
                    S("Vehicles.RidingHelp", "Riding help (motorcycles)"),
                    S("Vehicles.InvertFlightPitch", "Invert flight pitch"),
                    X("vehicles", "Advanced vehicle tuning"),
                    A("vehicles", "Vehicles.PlaneAssistStrength", "Plane assist strength"),
                    A("vehicles", "Vehicles.LandTurretTraverseSpeed", "Turret traverse speed"),
                    A("vehicles", "Vehicles.LandTurretElevationSpeed", "Turret elevation speed"),
                    H("TACTICAL MAP"),
                    S("Controls.TacticalCursorSpeed", "Cursor speed"),
                    S("Controls.TacticalSnapping", "Cursor snapping"),
                    X("tactical", "Advanced cursor tuning"),
                    A("tactical", "Controls.TacticalCursorDeadzone", "Cursor deadzone"),
                    A("tactical", "Controls.TacticalSnapDistance", "Snap distance"),
                    H("MOUSE & KEYBOARD"),
                    S("game.slider.MouseSensitivity", "Mouse sensitivity"),
                    S("game.slider.HelicopterSensitivity", "Helicopter mouse sensitivity"),
                    S("game.slider.PlaneSensitivity", "Plane mouse sensitivity"),
                    S("game.toggle.ToggleAim", "Toggle aim (keyboard & mouse)"),
                    S("game.toggle.ToggleCrouch", "Toggle crouch (keyboard & mouse)"),
                    S("game.toggle.ToggleSprint", "Toggle sprint (keyboard & mouse)"),
                    R(KeyBinds, "Key bindings"),
                    H("BUTTON REFERENCE"),
                    R(ControlsLayout, "Button layout"),
                };
                case Gameplay: return new List<PageItem>
                {
                    H("GENERAL"),
                    S("game.dropdown.Difficulty", "Bot difficulty"),
                    S("game.dropdown.BotNames", "Bot names"),
                    S("game.toggle.AutoReload", "Auto reload"),
                    S("Interface.RoleGear", "Soldier role gear"),
                    S("Interface.SoldierMotion", "Better soldier movement"),
                    H("EQUIPMENT"),
                    S("Controls.GrenadeSlot", "Grenade slot"),
                    S("Controls.BinocularSlot", "Binocular slot"),
                    H("COMFORT"),
                    S("game.dropdown.BloodSplats", "Blood"),
                    H("MATCH DEFAULTS"),
                    S("MapLists.AutoAdvance", "Auto advance to the next match"),
                    S("MapLists.CountdownSeconds", "Next match countdown"),
                    S("game.toggle.NeverendingBattles", "Endless Instant Action"),
                };
                case Hud: return new List<PageItem>
                {
                    H("HUD LAYOUT"),
                    S("Hud.HudPreset", "HUD preset"),
                    S("Hud.HudScale", "HUD size"),
                    S("Hud.HudOpacity", "Panel opacity"),
                    S("Hud.SafeArea", "Safe area"),
                    S("Hud.VehicleHud", "Vehicle HUD"),
                    H("HUD ELEMENTS"),
                    S("Hud.ShowHealth", "Health"),
                    S("Hud.ShowWeapon", "Ammunition and weapon"),
                    S("Hud.ShowObjectives", "Objectives and score"),
                    S("Hud.ShowSquad", "Squad status"),
                    S("Hud.ShowExtras", "Grenade and binoculars"),
                    S("Hud.ShowCompass", "Compass"),
                    X("elements", "Element size and opacity"),
                    A("elements", "Hud.HealthOpacity", "Health opacity"),
                    A("elements", "Hud.HealthScale", "Health size"),
                    A("elements", "Hud.WeaponOpacity", "Weapon opacity"),
                    A("elements", "Hud.WeaponScale", "Weapon size"),
                    A("elements", "Hud.ObjectivesOpacity", "Objectives opacity"),
                    A("elements", "Hud.ObjectivesScale", "Objectives size"),
                    A("elements", "Hud.SquadOpacity", "Squad opacity"),
                    A("elements", "Hud.SquadScale", "Squad size"),
                    A("elements", "Hud.ExtrasOpacity", "Grenade and binoculars opacity"),
                    A("elements", "Hud.ExtrasScale", "Grenade and binoculars size"),
                    A("elements", "Hud.CompassOpacity", "Compass opacity"),
                    A("elements", "Hud.CompassScale", "Compass size"),
                    H("FEEDBACK"),
                    Sp("Hitmarkers", "Hitmarkers"),
                    S("game.toggle.KillIndicator", "Kill indicators"),
                    Sp("ControlHints", "Control prompts"),
                    S("Controls.ButtonHints", "Vehicle button hints"),
                    S("Hud.FirstTimeHints", "First-time hints"),
                    S("Hud.QuietPanels", "Hide quiet panels"),
                    Sp("HintsAgain", "Show first-time hints again"),
                    X("feedback", "Prompt and hitmarker size"),
                    A("feedback", "Hud.PromptsOpacity", "Prompt opacity"),
                    A("feedback", "Hud.PromptsScale", "Prompt size"),
                    A("feedback", "Hud.HitmarkerOpacity", "Hitmarker opacity"),
                    A("feedback", "Hud.HitmarkerScale", "Hitmarker size"),
                    H("RETICLES"),
                    S("Reticles.AimReticle", "Aim reticle"),
                    S("Reticles.GunReticle", "Gun reticle"),
                    S("Reticles.ThirdPersonUnzoomed", "Vehicle reticle when not zoomed"),
                    S("Reticles.LockMarkers", "Lock-on markers"),
                    S("Reticles.VehicleSights", "Reloaded views inside vehicles"),
                    S("Reticles.SightScreenLook", "Old screen look of the Abrams' sight"),
                    S("Reticles.Crosshair", "Crosshair on foot"),
                    S("Reticles.OnFootReticleWhenAiming", "Crosshair while aiming down sights"),
                    S("Reticles.ReticleColor", "Reticle color"),
                    S("Reticles.ReticleSize", "Reticle size"),
                    S("Reticles.ShowVehicleStatus", "Vehicle status by the reticle"),
                    S("Reticles.ShowRange", "Range by the reticle"),
                    X("reticles", "Advanced reticle options"),
                    A("reticles", "Reticles.ReticleOpacity", "Reticle opacity"),
                    A("reticles", "Reticles.ShowReloadProgress", "Reload progress"),
                    H("MARKERS & MAPS"),
                    S("Markers.Enabled", "Aircraft and binocular markers"),
                    S("Markers.ShowDistance", "Marker distance"),
                    S("Markers.MarkVehicles", "Mark vehicles"),
                    X("markers", "Advanced markers"),
                    A("markers", "Markers.MaxMarkers", "Most markers at once"),
                    A("markers", "Markers.MarkerLifetime", "Marker lifetime"),
                    H("HQ RADIO"),
                    S("Hud.HqRadio", "HQ radio messages"),
                    H("SPEC OPS"),
                    S("Hud.MissionPreset", "Mission help"),
                    X("mission", "Mission help details"),
                    A("mission", "Hud.MissionPanel", "Mission panel"),
                    A("mission", "Hud.MissionNotifications", "Mission notifications"),
                    A("mission", "Hud.MissionAutoTrack", "Track the next objective"),
                    A("mission", "Hud.MissionMarkers", "Mission markers"),
                    H("CO-OP TEAMMATES"),
                    S("Hud.CoopNameTags", "Teammate markers"),
                    X("coop", "Advanced teammate markers"),
                    A("coop", "Hud.CoopMarkerDistance", "Teammate marker range"),
                    A("coop", "Hud.CoopMarkerShowDistance", "Teammate distance"),
                    A("coop", "Hud.CoopMarkersThroughObstacles", "Teammate markers through walls"),
                    H("DEATH SCREEN"),
                    S("Hud.KillCamPicture", "Killer picture"),
                    H("MENUS"),
                    S("Interface.MenuScale", "Menu size"),
                    S("Interface.MenuAnimations", "Menu animations"),
                    S("Interface.MenuButtonPrompts", "Button prompts in Ravenfield's menus"),
                };
                case Graphics: return new List<PageItem>
                {
                    H("DISPLAY & QUALITY"),
                    S("game.dropdown.Quality", "Quality level"),
                    S("game.toggle.FullScreen", "Full screen"),
                    S("game.toggle.VSync", "V-Sync"),
                    S("game.dropdown.DrawDistance", "Draw distance"),
                    R(ScreenSizes, "Resolution"),
                    S("Interface.EdgeSmoothing", "Smooth edges (MSAA)"),
                    S("Interface.LongShadows", "Long shadows on our own maps"),
                    S("Interface.LowPolyEffects", "Low-poly explosions and smoke"),
                    S("Game.CustomGuns", "Our own M4A1, M21, M249, M17, AK-74, Barrett, MP5, Skorpion, Mossberg, AT4, RPG-7, M240B, M16A4, Dragunov, RPD, Makarov, M32, PKM, Mk 18, AS Val, SCAR-H, Saiga-12, Shmel and M24 with parts you choose"),
                    X("detail", "Advanced rendering detail"),
                    A("detail", "game.dropdown.AntiAliasing", "Edge filter (anti-aliasing)"),
                    A("detail", "game.toggle.HDR", "HDR"),
                    A("detail", "game.dropdown.TerrainQuality", "Terrain quality"),
                    A("detail", "game.dropdown.VegetationDensity", "Vegetation density"),
                    A("detail", "game.dropdown.VegetationDrawDistance", "Vegetation draw distance"),
                    A("detail", "game.dropdown.MuzzleFlashLight", "Muzzle flash light"),
                    A("detail", "game.toggle.WeatherEffects", "Weather effects"),
                    A("detail", "game.toggle.ClothPhysics", "Cloth physics"),
                    A("detail", "game.toggle.ColorCorrection", "Color correction"),
                    A("detail", "game.toggle.AmbientOcclusion", "Ambient occlusion"),
                    A("detail", "game.dropdown.Bloom", "Bloom"),
                };
                case Audio: return new List<PageItem>
                {
                    H("SOUND & MUSIC"),
                    S("game.slider.SfxVolume", "Effects volume"),
                    S("game.slider.MusicVolume", "Music volume"),
                    S("game.slider.MusicStingVolume", "Music cue volume"),
                    H("MENU MUSIC"),
                    S("Interface.CustomMenuMusic", "Reloaded menu music"),
                    S("Interface.MenuMusicVolume", "Menu music volume"),
                    Sp("MusicFolder", "Menu music folder"),
                    H("MENU SOUNDS"),
                    S("Interface.MenuSoundVolume", "Menu sound volume"),
                    X("output", "Advanced audio output"),
                    A("output", "game.dropdown.AudioMix", "Output mix"),
                    A("output", "game.dropdown.AudioVoiceCount", "Most sounds at once"),
                };
                case Support: return new List<PageItem>
                {
                    H("CONTENT"),
                    Sp("Mods", "Mods, Workshop and map editor"),
                    Sp("About"),
                    H("COMPATIBILITY & FALLBACK"),
                    S("Interface.ReloadedFrontend", "Reloaded main menu"),
                    S("Interface.ModernMenus", "Modern menu style"),
                    S("Interface.RebuiltScreens", "Rebuilt pause and loadout screens"),
                    S("Interface.ModernMatchSetup", "Reloaded match setup"),
                    S("Interface.ModernWeaponPicker", "Reloaded weapon picker"),
                    S("Interface.DeployMapLayout", "Reloaded deploy map"),
                    S("Interface.DeploySpawnPreview", "Spawn point pictures"),
                    S("Interface.AfterActionReport", "After Action Report"),
                    S("Interface.ReloadedStartup", "Reloaded startup screen"),
                    S("Interface.ReloadedSplash", "Reloaded splash"),
                    S("Interface.ReloadedLoading", "Reloaded loading screen"),
                    S("Hud.ReloadedHud", "Reloaded infantry HUD"),
                    S("Hud.DeathCard", "Reloaded death screen"),
                    S("Hud.MapPlayerMarkers", "Reloaded map markers"),
                    S("Hud.MapVehicleIcons", "Reloaded map vehicle icons"),
                    S("Hud.RadioComms", "Reloaded radio panel"),
                    S("Hud.RadioScript", "Reloaded radio script"),
                    S("Controls.TacticalMap", "Reloaded tactical map"),
                    S("game.toggle.AutoLoadLastVehicleMod", "Auto load last vehicle mod"),
                    H("STARTUP"),
                    S("Interface.IntroVideo", "Intro video"),
                    S("Interface.FasterModLoading", "Faster mod loading"),
                    X("startup", "Startup details"),
                    A("startup", "Interface.SplashSeconds", "Splash length"),
                    A("startup", "Interface.StartupDetails", "Startup details"),
                    H("DIAGNOSTICS"),
                    S("Sticks.IgnoreWhenUnfocused", "Ignore controller when unfocused"),
                    H("RESET"),
                    Sp("ResetAll", "Reset all preferences"),
                };
                case KeyBinds: return new List<PageItem> { Sp("KeyRows") };
                case ScreenSizes: return new List<PageItem> { Sp("SizeRows") };
                case ControlsLayout: return new List<PageItem> { Sp("LayoutShowing", "Showing") };
                case Camera: return new List<PageItem>
                {
                    H("INFANTRY"),
                    S("game.slider.Fov", "Field of view"),
                    H("VEHICLE CAMERAS"),
                    S("Camera.Framing", "Camera framing"),
                    S("Camera.SmoothTransitions", "Smooth camera switches"),
                    S("Camera.ChaseLag", "Chase camera lag"),
                    R(CameraTypes, "Vehicle type tuning"),
                    R(CameraOverrides, "Individual vehicle overrides"),
                    X("chase", "Advanced chase tuning"),
                    A("chase", "Vehicles.AircraftCameraLag", "Aircraft camera lag"),
                    A("chase", "Vehicles.LandCameraLag", "Ground vehicle camera lag"),
                    A("chase", "Vehicles.ChaseCameraRecenterDelay", "Recenter delay"),
                };
                case CameraTypes: return new List<PageItem>
                {
                    S("Camera.Editing", "Vehicle type"),
                    Sp("CameraTypeRows"),
                    X("typeaim", "Advanced aim camera"),
                };
                case CameraOverrides: return new List<PageItem> { Sp("CameraOverrideRows") };
            }
            return new List<PageItem>();
        }

        public static readonly string[] AllPages = { Gameplay, Controls, KeyBinds, ControlsLayout, Camera, CameraTypes, CameraOverrides, Hud, Graphics, ScreenSizes, Audio, Support };

        // Every setting id the pilot pages name (type rows are added by the CameraTypeRows special).
        public static HashSet<string> PilotIds()
        {
            var s = new HashSet<string>();
            foreach (var p in AllPages) foreach (var it in Page(p))
                {
                    if (it.Kind == PageItemKind.Setting) s.Add(it.Id);
                    string[] both; if (it.Kind == PageItemKind.Special && Combined.TryGetValue(it.Id, out both)) foreach (var b in both) s.Add(b);
                }
            return s;
        }

        // Camera type rows (Camera.<Type>Cam<Row>, Camera.HeliFollowTravel): the CameraTypeRows special shows them;
        // the advanced aim rows sit under the "typeaim" expander.
        public static bool IsCameraTypeRow(string id) => id.StartsWith("Camera.") && CameraModel.TypeOfKey(id.Substring(7)) != null;
        public static bool IsCameraTypeAdvanced(string id) => IsCameraTypeRow(id) && (id.EndsWith("CamAimDistance") || id.EndsWith("CamAimHeight") || id.EndsWith("CamAimAngle"));

        // The new category a Reloaded setting belongs to (null: not shown). oldCategory = ModSettings.CategoryOf.
        public static string CategoryFor(string id, string oldCategory)
        {
            if (oldCategory == null) return null;
            string to;
            if (Relocated.TryGetValue(id, out to)) return to;
            if (IsCameraTypeRow(id)) return Camera;
            var home = PageOf(id);
            if (home != null) return Root(home);
            foreach (var kv in Interim) if (kv.Value.Contains(oldCategory)) return kv.Key;
            return null;
        }

        // The page a setting is placed on (combined rows count for both of their stores), or null.
        public static string PageOf(string id)
        {
            foreach (var p in AllPages)
                foreach (var it in Page(p))
                {
                    if (it.Kind == PageItemKind.Setting && it.Id == id) return p;
                    string[] both; if (it.Kind == PageItemKind.Special && Combined.TryGetValue(it.Id, out both) && both.Contains(id)) return p;
                }
            return null;
        }

        public static string Root(string page) { int i = page.IndexOf('/'); return i < 0 ? page : page.Substring(0, i); }

        // Dependency check against current values (bools; anything else compared by its text).
        public static string Blocked(string id, System.Func<string, object> valueOf)
        {
            SettingDependency d;
            if (!Dependencies.TryGetValue(id, out d)) return null;
            var v = valueOf(d.On);
            if (v == null) return null;
            bool ok = d.Needs is bool ? (v is bool && (bool)v == (bool)d.Needs) : string.Equals(v.ToString(), d.Needs.ToString());
            if (d.Not) ok = !ok;
            return ok ? null : d.Reason;
        }
    }
}
