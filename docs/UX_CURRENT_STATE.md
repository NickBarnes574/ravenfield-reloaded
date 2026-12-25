# UX_CURRENT_STATE: Ravenfield: Reloaded

Current-state inventory for the UX refinement phase. **Report only:** nothing here proposes a redesign, and no code, settings or visuals were changed to produce it. It is meant to be read next to Nick's independent UX audit before a unified interaction standard and revised screen designs are approved.

## 0. Baseline, evidence and labels

| Item | Value |
|---|---|
| Build described | **Reloaded 0.74.8** (commit `f2c11d6`, branch `claude/project-thread-p9jafl`, draft PR 62) + **RavenM `3d023d5`**, as published on the `dist` branch (`latest/manifest.json`, 11 Dec 17:05 UTC) and installed on the laptop and Bazzite desktop |
| `main` | 0.68.9 (`0c25044`). Everything from 0.68.10 onward (rename, co-op UI, transitions, perf, cameras) is branch-only today |
| Branches folded into 0.74.8 | co-op 0.71.x (`claude/project-thread-kihljm` / `u7mjce`), loading transitions 0.72.x, performance 0.73.x (PR 63, `gdzjfm`), vehicle cameras 0.74.x (draft PR 62, `p9jafl`) |
| Settings source of truth | Nick's live laptop config `BepInEx/config/nick.ravenfield.controller.cfg` (written by 0.74.8, 263 entries), the Xbox pad profile `nick.ravenfield.controller.profiles/Xbox_Series_X_Controller.txt`, the game's PlayerPrefs (`~/.config/unity3d/SteelRaven7/RavenfieldSteam/prefs`) |
| Code | `src/RavenfieldController/*.cs` at `f2c11d6` (135 files, ~35.9k lines) |
| Game | Assembly-CSharp decompiled with ilspycmd 8.2 (`Options`, `OptionToggle/Dropdown/Slider`) plus the in-game UI dump `BepInEx/ui-dump/31-options.txt` for native labels |
| Recordings | `~/UX_Audit/01_Settings.mp4` (1:53), `02_frontend_and_navigation.mp4` (1:01), `04_deployments_and_loadouts.mp4` (0:53), `05_in-game_interaction.mp4` (1:11). Cited below as `01@0:12` etc. |

Status labels follow the project rule. Every finding in this document is **from code reading, config files and the recordings**. Where a behavior is inferred and not seen running, it says **(not verified in game)**.

### Headline findings

1. **166 Reloaded config entries are registered as Settings rows** across 7 categories, plus **36 native Ravenfield options** pulled into the same screen. With Advanced off, a player sees **96 Reloaded rows** (camera rows show one vehicle type at a time). Another **97 config entries are hidden** (developer switches, stored data, migration leftovers, and 29 orphaned keys still sitting in Nick's file).
2. **The same concept is split across categories in at least 9 places** (aim toggle, crouch toggle, sprint behavior, control hints, hitmarker, deadzones, vehicle health, chase lag, map markers). In three of them a Reloaded row is silently inert when a native row is on, and the UI does not say so.
3. **Per-controller profiles override almost the whole config** (every section except Camera, Settings and Debug, including Interface, HUD, favorites and recent weapons). It is on by default and is the main hidden coupling in settings persistence.
4. **Every value row needs A to enter edit mode on a controller**, including On/Off toggles: A, then left/right, then A or B. Mouse click and keyboard arrows change values directly. The editing state is drawn with the **green** (Success) outline, which the design system reserves for confirmed selection.
5. **Navigation is centrally implemented (MenuNav + KitScreen) but every screen remaps X, Y, View and LB/RB to its own meaning.** View alone has six meanings (More, Settings, Presets, Show not-allowed, Close map, Map/Tactical map).
6. **The pause screen draws two prompt bars**: the sidebar's own uGUI footer and MenuNav's IMGUI hint bar for game screens.
7. **Tactical-map markers escape the map viewport when zoomed** (`05@0:16-0:21`): the map image is clipped by a `RectMask2D`, but the player arrow and some icons are not.
8. **Weapon picker tabs are the game's weapon tags**, which content packs author freely, so functional categories (Grenades, Anti armor) and pack names (PWP, LASERLESS, VANILLA+) share one tab row.
9. **Saving a loadout preset is up to three modal steps** (on-screen keyboard, then an optional army/default dialog, over the presets modal).

---
## 1. Settings inventory

### 1.1 Where settings live and where they are shown

| Surface | Reached from | What it shows | Implementation |
|---|---|---|---|
| **Settings** (frontend tab) | Main menu tab row PLAY / MODS / SETTINGS (LB/RB) | 11 categories: GAME, VIDEO, AUDIO & MUSIC, CONTROLS, AIMING, VEHICLES, HUD & RETICLES, INTERFACE, MATCHES, BUTTON LAYOUT, ABOUT | `SettingsScreen.cs` (`SettingsTab : FrontTab`), rows from the shared registry (`SettingsCore.cs`, `ModSettings.cs`, `GameSettings.cs`), rendered by `SettingsPanel.cs` |
| **Settings** (standalone) | Pause > SETTINGS, or View on the pause menu | The same screen and categories. LB/RB switch categories here instead of frontend tabs | `SettingsTab.OpenStandalone` |
| **Pause > CAMERA** | Pause menu, only while seated in a vehicle | Live per-vehicle camera overrides (distance, height, side, FOVs, aim view) | `CameraTuneScreen.cs`, saved to `BepInEx/config/RavenfieldReloaded.vehicle-cameras.json` |
| **Settings > VEHICLES > Vehicle camera overrides (n)** | Appears only when overrides exist | One row per override, A clears; Clear all | `SettingsScreen.OverrideRows` |
| **Pause > CONTROLS** | Pause menu | Read-only controller reference (INFANTRY / GROUND / HELICOPTER / AIRCRAFT / SQUAD tabs) | `ControlsScreen.cs`, same data as BUTTON LAYOUT (`Layouts.For`) |
| **Settings > BUTTON LAYOUT** | Settings category | The same reference, drawn with IMGUI, one "Showing" value row picks the context | `SettingsScreen.LayoutRows` + `Layouts.DrawPage` |
| **Settings > ABOUT** | Settings category | Version, game build, SDL, controllers, mods, log folder, copy problem report | `SettingsScreen.AboutRows`, `Diagnostics.cs` |
| **Game Options screen** (stock, restyled) | "Resolution and more (game screen)" and "Key bindings (game screen)" route rows | Resolution, key bindings, anything the Reloaded screen doesn't cover | `SettingsTab.OpenGameOptions` → `Options.Show()` |
| **Match settings / Queue settings** | Instant Action hub | Per-match rules and the global auto-advance (see 1.8) | `MatchScreen.cs`, `MapListSettings.cs` |
| **BepInEx ConfigurationManager (F1)** | Optional plugin; installed on Nick's laptop (README step 4) | Every bound entry including hidden, developer and superseded ones | Third party; reads the same cfg |
| **Config files** | Disk | `nick.ravenfield.controller.cfg` (BepInEx), per-pad profile files, camera overrides JSON, `BepInEx/Reloaded/Loadouts/*.txt`, native PlayerPrefs, `RavenM.cfg` | |

### 1.2 Persistence and scope

| Store | Holds | Written | Notes |
|---|---|---|---|
| `BepInEx/config/nick.ravenfield.controller.cfg` | All Reloaded settings (263 entries in Nick's file) | On every change (BepInEx `SaveOnConfigSet`) and on Settings close (`Plugin.Cfg.Save()`) | GUID kept from the old controller mod. Unbound keys from older versions stay as orphans |
| `BepInEx/config/nick.ravenfield.controller.profiles/<pad model>.txt` | A copy of every entry **except sections Camera, Settings, Debug and the key PerControllerProfiles** | When Settings closes and when a different pad model connects | `Profiles.cs`. On connect, the model's file is loaded over the cfg (`Toast "SETTINGS: <PAD>"`). This includes Interface, Hud, Reticles, Game (favorites, recent weapons, filters), Loadout and Keyboard. Nick's Xbox profile holds 141 keys. Known gotcha: before CAM-3 it also held camera keys and silently restored them |
| Native PlayerPrefs (`t_`, `s_`, `d_` keys) | Ravenfield's own options | `Options.Save()` when the Settings screen closes with a native change (`gameDirty`) | Labels and defaults live in the game scene, not in code |
| `RavenfieldReloaded.vehicle-cameras.json` | Per-vehicle camera overrides | On change in Pause > CAMERA | Local only, never synced in co-op |
| `BepInEx/Reloaded/Loadouts/*.txt`, `_memory.txt` | Loadout presets | Presets screen | Not settings, but saved user data |
| `BepInEx/config/RavenM.cfg` | RavenM CE options (`[DevSession]` etc.) | RavenM | Not shown in Reloaded UI. Under `HideRavenMUi`, RavenM's own menus are hidden |

### 1.3 Classification used below

- **Player preference**: a lasting personal choice (sensitivity, invert, HUD size).
- **Session / context**: depends on what you are doing now, or is screen state persisted as a setting (Camera > Editing, map list auto-advance).
- **Compatibility**: chooses between the Reloaded replacement and the stock Ravenfield screen or behavior ("Modern Menus", "Reloaded HUD"...). Useful for troubleshooting, rarely a taste choice.
- **Developer**: diagnostics and test aids.
- **Stored data / legacy**: not a setting (favorites, last used) or kept only to migrate old values.

"Applies" is when a change takes effect, from `ModSettings.Effect` / `MenuOnly` and the code that reads the value. **Advanced** rows are hidden until Y (Show advanced) is pressed (`ModSettings.Advanced`, plus per-element HUD opacity/scale and camera aim distance/height).

### 1.4 Counts

| Category | Reloaded rows registered | Not Advanced | On screen at once (Advanced off) | Native rows |
|---|---|---|---|---|
| GAME | 0 | | | 13 |
| VIDEO | 0 | | | 15 (+ route row) |
| AUDIO & MUSIC | 2 | 2 | 2 | 5 |
| CONTROLS | 19 | 17 | 17 | 3 (mouse) + 2 route rows |
| AIMING | 14 | 7 | 7 | |
| VEHICLES | 62 (42 are per-vehicle-type camera rows, 7 per type) | 42 | 17 (+ overrides) | |
| HUD & RETICLES | 52 | 36 | 36 | |
| INTERFACE | 15 | 15 | 15 | |
| MATCHES | 2 | 2 | 2 | |
| BUTTON LAYOUT, ABOUT | info and action rows | | | |
| **Total** | **166** | **121** | **96** | **36** |

Hidden config entries: **97** (1.7).

### 1.5 Native Ravenfield options in the Settings screen

All native rows are collected at runtime from the game's Options canvases (`GameSettings.Collect`) and **all carry the same description: "Ravenfield's own option."** (`GameSettings.cs:45`, seen at `01@0:12`, `01@0:16`, `01@1:44`). Labels are the game's own `Text`. Defaults are serialized in the game scene, so they are not readable from code; the Settings footer shows them in game (seen: Field of View 85, Difficulty Normal, Quality Level Good, Auto Load Vehicle Mod On). Native values are saved by `Options.Save()` when the Settings screen closes and then applied by the game's `Options.Apply`.

| Display name (game label) | Reloaded category | Game id / PlayerPrefs key | Type | Live value (laptop) | Actual behavior (decompiled `Options.Apply`) | Applies | Overlaps with Reloaded |
|---|---|---|---|---|---|---|---|
| Difficulty | GAME | `d_Difficulty` | dropdown | 1 (Normal) | `AiActorController.LoadParameters` | On Settings close | |
| Bot Names | GAME | `d_BotNames` | dropdown | 0 (Default) | Bot naming scheme | Next spawn of bots *(not verified)* | |
| Field Of View | GAME | `s_Fov` | slider | 85 | Infantry camera FOV | On close | Camera > First/Third-person FOV per vehicle type are relative to or independent of it (VEHICLES) |
| Blood Splats | GAME | `d_BloodSplats` | dropdown | 1 (Reduced) | `BloodParticle.BLOOD_PARTICLE_SETTING` | On close | |
| Hitmarkers | GAME | `t_Hitmarkers` | toggle | On | `IngameUI.showHitmarkers` | On close | **Hud > Show Hitmarker** (Reloaded restyles the game's hitmarker; both must be on) |
| Kill Indicators | GAME | `t_KillIndicator` | toggle | On | Stock kill indicator UI | On close | Hud > Death Card is a different element |
| Show Control Hints | GAME | `t_ControlHints` | toggle | On | Stock keyboard prompt overlay (`KeyboardGlyphGenerator`) | On close | **Controls > Button Hints**, **Hud > Show Prompts** (Reloaded hides the stock prompts while its HUD owns prompts) |
| Toggle Aim | GAME | `t_ToggleAim` | toggle | Off | Game's aim toggle | On close | **Controls > Aim Button** is ignored while this is on |
| Toggle Crouch | GAME | `t_ToggleCrouch` | toggle | **On** | Game's crouch toggle | On close | **Controls > Crouch Button** is ignored while this is on (inert for Nick today) |
| Toggle Sprint | GAME | `t_ToggleSprint` | toggle | Off | Game's sprint toggle | On close | **Controls > Sprint Auto Hold** ignored while on; **Auto Sprint** overlaps |
| Auto Reload | GAME | `t_AutoReload` | toggle | Off | Reload when empty | On close | |
| Endless Instant Action | GAME | `t_NeverendingBattles` | toggle | Off | Match never ends | Next match *(not verified)* | AAR / map-list auto-advance never trigger; caused a co-op AAR gap (COOP-00 Part 3) |
| Auto Load Vehicle Mod | GAME | `t_AutoLoadLastVehicleMod` | toggle | On | Legacy vehicle-mod loading | Next launch *(not verified)* | Mods screen |
| SFX Volume | AUDIO & MUSIC | `s_SfxVolume` | slider | 1 | Mixer volume | On close | |
| Music Volume | AUDIO & MUSIC | `s_MusicVolume` | slider | **0** | Mixer volume | On close | **Menu Music Volume** is multiplied by it, so custom menu music is silent for Nick |
| Music Sting Volume | AUDIO & MUSIC | `s_MusicStingVolume` | slider | 1 | Mixer volume | On close | |
| Audio Output Mix | AUDIO & MUSIC | `d_AudioMix` | dropdown | 0 (Stereo) | `AudioSettings.Reset` (stereo/quad/5.1/7.1) | When the Options screen closes (`UpdateAudioConfig`); resets audio | |
| Max Audio Sources | AUDIO & MUSIC | `d_AudioVoiceCount` | dropdown | 0 (64) | `AudioSettings.Reset` 64/128 voices | As above | |
| Quality Level | VIDEO | `d_Quality` | dropdown | 3 | `QualitySettings.SetQualityLevel` | **Main menu only** (LOCKED in a match) | |
| Full Screen | VIDEO | `t_FullScreen` | toggle | On | Screen mode | **Main menu only** (LOCKED) | Resolution is only on the game screen |
| V Sync | VIDEO | `t_VSync` | toggle | On | | On close | Settings.LoadingFrameCap (hidden perf switch) changes frame caps during loads |
| High Dynamic Range | VIDEO | `t_HDR` | toggle | Off | | On close | |
| Anti Aliasing | VIDEO | `d_AntiAliasing` | dropdown | 0 | | On close | |
| Draw Distance | VIDEO | `d_DrawDistance` | dropdown | 1 (Full) | `maxDrawDistance` 2000/4000 | On close | |
| Terrain Quality | VIDEO | `d_TerrainQuality` | dropdown | 2 (High) | Terrain pixel error | **Next level load** (`isLevelStart`) | |
| Vegetation Density | VIDEO | `d_VegetationDensity` | dropdown | 2 | Terrain detail density | **Next level load** | |
| Vegetation Draw Distance | VIDEO | `d_VegetationDrawDistance` | dropdown | 1 | Terrain detail distance | **Next level load** | |
| Muzzle Flash Light | VIDEO | `d_MuzzleFlashLight` | dropdown | 2 | `MuzzleFlashManager` | On close | |
| Weather Effects | VIDEO | `t_WeatherEffects` | toggle | On | Weather objects on/off | On close | |
| Cloth Physics | VIDEO | `t_ClothPhysics` | toggle | Off | | Next level *(not verified)* | |
| Color Correction | VIDEO | `t_ColorCorrection` | toggle | On | | On close | |
| Ambient Occlusion | VIDEO | `t_AmbientOcclusion` | toggle | Off | | On close | |
| Bloom | VIDEO | `d_Bloom` | dropdown | 1 | | On close | |
| Mouse Sensitivity | CONTROLS (MOUSE) | `s_MouseSensitivity` | slider | 1 | Squared by `GetScaledMouseSensitivity` | On close | Look > Yaw/Pitch Speed are the pad equivalents (AIMING) |
| Heli Sensitivity | CONTROLS (MOUSE) | `s_HelicopterSensitivity` | slider | 1 | Mouse in helicopters | On close | |
| Plane Sensitivity | CONTROLS (MOUSE) | `s_PlaneSensitivity` | slider | 1 | Mouse in planes | On close | |

Native options **not shown** in the Reloaded Settings screen: **Joystick Deadzone** (`s_JoystickDeadzone`, live 0.15; deliberately filtered out in `GameSettings.cs:28`; it sets SteelInput's axis-as-button threshold), **Allow Joystick Binds** (`t_AllowJoystickBinds`, live On), **Sniper Sensitivity** and **Vehicle FOV** (ids exist in `OptionSlider.Id` but no control was found in the Options canvas dump; *not verified* whether this game build shows them), **Resolution** (`OptionResolution`, game screen only) and **key bindings** (game screen only).

### 1.6 Reloaded settings

The tables below are generated from Nick's live 0.74.8 config (descriptions are the in-game help text, verbatim), plus the categorization rules in `ModSettings.cs` and a read of the code that consumes each value. The **Key** column is `Section.Key` in the cfg.

#### CONTROLS (Reloaded rows)

| Display name | Group | Behavior (from description and code) | Type · range · default | Class | Applies | Dependencies / overlaps | Key (source) |
|---|---|---|---|---|---|---|---|
| Sprint Auto Hold *(Advanced)* | Movement | Click the left stick to sprint until you stop moving. Ignored if Ravenfield's own Toggle Sprint option is on. | bool · default **true** | Player preference | Now | Advanced. Ignored when native Toggle Sprint is on (Plugin.cs:485). Overlaps AutoSprint. | `Controls.SprintAutoHold` (Plugin.cs) |
| Map Button | Buttons | Map on the View button: hold to show, or press to toggle. Only used while the tactical map (Tactical Map) is off: then View opens the tactical map. | enum PressMode · Hold, Toggle · default **Hold** | Player preference | Now | Ignored while Controls.TacticalMap is on (then View opens the tactical map). Nick's value Toggle is currently inert. | `Controls.MapButton` (Plugin.cs) |
| Lean Buttons | Buttons | Lean on d-pad left/right: hold, or press to toggle. | enum PressMode · Hold, Toggle · default **Hold** | Player preference | Now |  | `Controls.LeanButtons` (Plugin.cs) |
| Wheel Hold Time *(Advanced)* | Wheels | Seconds to hold Y or LB before the weapon or squad wheel opens. A shorter press is a tap. | float · 0.1–0.6 · default **0.22** | Player preference | Now | Advanced. Tap-vs-hold threshold for Y and LB wheels. | `Controls.WheelHoldTime` (Plugin.cs) |
| Aim Button | Buttons | LT: hold to aim, or press to toggle. Only applies while Ravenfield's own Toggle Aim option is off. | enum PressMode · Hold, Toggle · default **Hold** | Player preference | Now | Ignored when native Toggle Aim (GAME) is on (Plugin.cs:331). Same concept in two categories. | `Controls.AimButton` (Plugin.cs) |
| Crouch Button | Movement | B: hold to crouch, or press to toggle. Only applies while Ravenfield's own Toggle Crouch option is off. | enum PressMode · Hold, Toggle · default **Hold** | Player preference | Now | Ignored when native Toggle Crouch (GAME) is on (Plugin.cs:415). Nick's live prefs have native Toggle Crouch ON, so this row is inert for him. | `Controls.CrouchButton` (Plugin.cs) |
| Hold Crouch For Prone | Movement | Hold B for half a second to go prone. | bool · default **true** | Player preference | Now | Shares B with Crouch Button; Binocular slot also offers 'hold d-pad down = prone'. | `Controls.HoldCrouchForProne` (Plugin.cs) |
| Auto Sprint | Movement | Sprint automatically when the left stick is pushed fully forward. | bool · default **false** | Player preference | Now | Overlaps Sprint Auto Hold and native Toggle Sprint (three sprint behaviors in two categories). | `Controls.AutoSprint` (Plugin.cs) |
| Grenade Slot | Extra loadout slots | An extra loadout slot just for grenades. RB (keyboard: G) throws from it; Y and the mouse wheel skip it when switching weapons. Pick the grenade on the deploy screen. | bool · default **true** | Player preference | Next spawn | Changes the loadout model (extra slot); Hud Extras element and Keyboard.GrenadeKey depend on it. Co-op: local only. | `Controls.GrenadeSlot` (ExtraSlots.cs) |
| Binocular Slot | Extra loadout slots | An extra loadout slot for binoculars. Tap d-pad down (keyboard: B) to raise or lower them, then RT (left click) tags what you look at, like aircraft markers. Hold d-pad down to go prone. | bool · default **true** | Player preference | Next spawn | Extra slot; binocular tagging uses Markers.* settings in VEHICLES. | `Controls.BinocularSlot` (ExtraSlots.cs) |
| Button Hints | Controller | Show what the buttons do in vehicles. On Enter: for a few seconds after getting in or switching seats. Always: whenever you're in a vehicle. | enum HintsMode · Off, OnEnter, Always · default **OnEnter** | Player preference | Now | Vehicle button hints. Overlaps native 'Show Control Hints' (GAME) and Hud.ShowPrompts (HUD & RETICLES): three prompt switches in three categories. | `Controls.ButtonHints` (Layouts.cs) |
| Per Controller Profiles | Controller | Keep separate settings for each controller model (Xbox, PlayStation, 8BitDo...). Changes apply to the controller that's connected. | bool · default **true** | Player preference | Now | Meta-setting: when on, every non-Camera/Settings/Debug key (incl. Interface, Hud, Game favorites/recent) is saved per controller model and reloaded on connect, silently overriding the cfg. | `Controls.PerControllerProfiles` (Profiles.cs) |
| Tactical Map | Tactical map | Replace the game's squad (strategy) map with the Reloaded tactical map: objectives, squad, a map cursor and an order wheel. | bool · default **true** | Compatibility (Reloaded vs stock) | Now | Replaces stock StrategyUi. Makes Controls.MapButton inert. | `Controls.TacticalMap` (Tactical.cs) |
| Tactical Cursor Speed | Tactical map | Tactical map: how fast the right stick moves the map cursor (map widths per second at full tilt). | float · 0.2–1.5 · default **0.6** | Player preference | Now | Inert when Tactical Map off. | `Controls.TacticalCursorSpeed` (Tactical.cs) |
| Tactical Cursor Deadzone | Tactical map | Tactical map: right stick deadzone for the cursor, so stick drift doesn't move it. | float · 0.05–0.4 · default **0.18** | Player preference | Now | Third independent deadzone (Sticks.Deadzone, native Joystick Deadzone). | `Controls.TacticalCursorDeadzone` (Tactical.cs) |
| Tactical Snapping | Tactical map | Tactical map: the cursor snaps to flags, objectives and vehicles near it. | bool · default **true** | Player preference | Now | Inert when Tactical Map off. | `Controls.TacticalSnapping` (Tactical.cs) |
| Tactical Snap Distance | Tactical map | Tactical map: how close (pixels at 1080p) the cursor must come before it snaps. | float · 16–90 · default **40** | Player preference | Now | Unit is pixels at 1080p (implementation unit exposed). | `Controls.TacticalSnapDistance` (Tactical.cs) |
| Enabled | Vibration | Vibrate when firing, taking damage, or when your vehicle is hit. | bool · default **true** | Player preference | Now |  | `Rumble.Enabled` (Plugin.cs) |
| Strength | Vibration | Overall vibration strength. | float · 0–1 · default **0.8** | Player preference | Now | Inert when Rumble off. | `Rumble.Strength` (Plugin.cs) |

#### AIMING (Reloaded rows)

| Display name | Group | Behavior (from description and code) | Type · range · default | Class | Applies | Dependencies / overlaps | Key (source) |
|---|---|---|---|---|---|---|---|
| Yaw Speed | Look speed | Hip-fire turn speed in degrees per second with the right stick fully pushed sideways. | float · 30–600 · default **200** | Player preference | Now | Overlaps native Mouse Sensitivity only for mouse. Pad-only; per-pad profile. | `Look.YawSpeed` (Plugin.cs) |
| Pitch Speed | Look speed | Hip-fire up/down speed in degrees per second at full stick. | float · 30–600 · default **130** | Player preference | Now | Pair with Yaw Speed. Per-pad profile. | `Look.PitchSpeed` (Plugin.cs) |
| Response Curve *(Advanced)* | Look speed | 1 = linear. Higher = slower and finer near the centre, like Battlefield's default curve. | float · 1–4 · default **2.2** | Player preference | Now | Advanced. Per-pad profile. | `Look.ResponseCurve` (Plugin.cs) |
| Aim Down Sights Multiplier *(Advanced)* | Look speed | Extra multiplier while aiming. The game already slows aim to match the zoom. | float · 0.2–2 · default **1** | Player preference | Now | Advanced. Stacks on the game's own zoom-scaled aim slowdown. | `Look.AimDownSightsMultiplier` (Plugin.cs) |
| Turn Boost *(Advanced)* | Look speed | Extra turn speed (0.6 = +60%) after holding the stick fully sideways, for fast 180s. | float · 0–2 · default **0.6** | Player preference | Now | Advanced. TurnBoostDelay and TurnBoostRampTime only matter when > 0. | `Look.TurnBoost` (Plugin.cs) |
| Turn Boost Delay *(Advanced)* | Look speed | Seconds at full sideways stick before the boost starts. | float · 0–1 · default **0.15** | Player preference | Now | Advanced. Inert when Turn Boost = 0. | `Look.TurnBoostDelay` (Plugin.cs) |
| Turn Boost Ramp Time *(Advanced)* | Look speed | Seconds for the boost to reach full strength. | float · 0.05–2 · default **0.4** | Player preference | Now | Advanced. Inert when Turn Boost = 0. | `Look.TurnBoostRampTime` (Plugin.cs) |
| Invert Y | Look speed | Invert vertical look. | bool · default **false** | Player preference | Now | Separate from Vehicles.InvertFlightPitch (aircraft). | `Look.InvertY` (Plugin.cs) |
| Aim Assist | Aim assist | On foot, the right stick slows down while your crosshair is over an enemy, so it's easier to stay on target. | bool · default **true** | Player preference | Now | On foot only. Strength inert when off. | `Look.AimAssist` (AimAssist.cs) |
| Aim Assist Strength | Aim assist | How much the aim slows over enemies. 0 = none, 0.8 = a lot. Stronger while aiming down sights. | float · 0–0.8 · default **0.4** | Player preference | Now | Inert when Aim Assist off. | `Look.AimAssistStrength` (AimAssist.cs) |
| Ignore When Unfocused | Sticks | Ignore the controller while the game window is not focused (two copies on one PC for co-op testing; alt-tab). | bool · default **true** | Developer | Now | Exists for two-copies-on-one-PC co-op testing (description says so). Shown in AIMING > Sticks. | `Sticks.IgnoreWhenUnfocused` (Plugin.cs) |
| Deadzone *(Advanced)* | Sticks | Inner deadzone for both sticks. | float · 0–0.5 · default **0.1** | Player preference | Now | Advanced. Native 'Joystick Deadzone' (s_JoystickDeadzone) exists but is hidden from Settings; it drives SteelInput's axis-as-button threshold, not Reloaded's sticks. | `Sticks.Deadzone` (Plugin.cs) |
| Outer Deadzone *(Advanced)* | Sticks | Stick deflection that counts as fully pushed. | float · 0.6–1 · default **0.95** | Player preference | Now | Advanced. | `Sticks.OuterDeadzone` (Plugin.cs) |
| Swap Sticks | Sticks | Swap the left and right sticks (southpaw). | bool · default **false** | Player preference | Now | Also swaps sticks in menus? Only gameplay read path checked. | `Sticks.SwapSticks` (Plugin.cs) |

#### VEHICLES (Reloaded rows)

| Display name | Group | Behavior (from description and code) | Type · range · default | Class | Applies | Dependencies / overlaps | Key (source) |
|---|---|---|---|---|---|---|---|
| Camera framing | Camera | Third-person vehicle cameras. Adaptive: Reloaded works out a camera distance for each vehicle from its size, so small and large vehicles look alike on screen. Native: the vehicle author's own camera positions. Vehicles Reloaded can't measure reliably always use Native. | enum CameraFraming · Native, Adaptive · default **Adaptive** | Player preference | Next seat entry | Adaptive/Native. Distance rows mean '% of automatic' (Adaptive) or '% of author camera' (Native). Global, not per pad. | `Camera.Framing` (CameraSettings.cs, CameraModel.cs) |
| Smooth camera switches | Camera | Ease the camera between views when you switch seats, toggle first / third person, or get in or out, instead of cutting. Gun sights still cut. | bool · default **true** | Player preference | Now |  | `Camera.SmoothTransitions` (CameraSettings.cs, CameraModel.cs) |
| Editing | Camera | Which vehicle type the rows below change. In a match this starts on the vehicle you're in. | enum VehCategory · Helicopter, Plane, Armored, Light, Boat, Emplacement · default **Helicopter** | Session / context | Now | Not a setting: a view selector that picks which type's rows show; persisted to cfg; set to the current vehicle type when Settings opens in a vehicle. | `Camera.Editing` (CameraSettings.cs, CameraModel.cs) |
| Follow travel | Helicopter (Editing) | Helicopters, third person: the camera looks where the helicopter is going instead of where the nose points, so flying forward doesn't stare at the ground. LT aim still looks down the nose. | bool · default **true** | Player preference | Now | Helicopter Standard chase only. | `Camera.HeliFollowTravel` (CameraSettings.cs) |
| Chase camera lag | All vehicles | Standard chase camera, every vehicle: how far the camera trails behind turns. Fine-tune per class with Advanced. | enum CameraLag · Tight, Normal, Loose · default **Normal** | Player preference | Now | Standard chase only; multiplies the Advanced Vehicles.*CameraLag rows. | `Camera.ChaseLag` (CameraSettings.cs, CameraModel.cs) |
| Enabled | Markers (aircraft and binoculars) | In aircraft, tap LB to place a marker where you're aiming (tap again on a marker to remove it). Double-tap LB to clear all. With binoculars up, RT (or left click) tags in the same way, enemy soldiers included. | bool · default **true** | Player preference | Now | Grouped under VEHICLES but also drives binocular tagging on foot (Controls.BinocularSlot). | `Markers.Enabled` (Plugin.cs) |
| Max Markers *(Advanced)* | Markers (aircraft and binoculars) | Most markers at once. Placing another removes the oldest. | int · 1–10 · default **3** | Player preference | Now | Advanced. | `Markers.MaxMarkers` (Plugin.cs) |
| Show Distance | Markers (aircraft and binoculars) | Show the distance to each marker. | bool · default **true** | Player preference | Now |  | `Markers.ShowDistance` (Plugin.cs) |
| Mark Vehicles | Markers (aircraft and binoculars) | Tapping X on a vehicle (or near an enemy vehicle) marks it and follows it until it's destroyed. | bool · default **true** | Player preference | Now | X-tap vehicle tracking. | `Markers.MarkVehicles` (Plugin.cs) |
| Marker Lifetime *(Advanced)* | Markers (aircraft and binoculars) | Seconds before a marker disappears on its own. 0 = never. | float · 0–300 · default **0** | Player preference | Now | Advanced. | `Markers.MarkerLifetime` (Plugin.cs) |
| Invert Flight Pitch | General | Invert pitch for helicopters and planes. | bool · default **false** | Player preference | Now | Separate from Look.InvertY. | `Vehicles.InvertFlightPitch` (Plugin.cs) |
| Plane Controls | Planes | Planes. Legacy: the game's own camera. Standard: a fluid chase camera (hold RB to orbit). War Thunder: the plane flies toward where you look. Right stick moves the aim, left stick up/down is throttle and left/right rolls by hand, LT zooms for finer aim, hold RB to look around. Gunner seats aim where the camera looks. | enum LandMode · Legacy, Smooth, Modern · default **Smooth** | Player preference | Now (next seat entry for camera) | Legacy/Standard/War Thunder. Decides which camera rows and Advanced lag/assist rows matter. | `Vehicles.PlaneControls` (Plugin.cs) |
| Helicopter Controls | Helicopters | Helicopters. Legacy: the game's own camera. Standard: a fluid chase camera (hold RB to orbit). War Thunder: the nose follows your aim (right stick). Left stick up flies toward it, down backs off, centred hovers, left/right strafes. LT points the guns at the aim. Gunner seats aim where the camera looks. | enum LandMode · Legacy, Smooth, Modern · default **Smooth** | Player preference | Now (next seat entry for camera) | As Plane Controls. Camera.HeliFollowTravel applies to Standard only. | `Vehicles.HelicopterControls` (Plugin.cs) |
| Plane Assist Strength *(Advanced)* | Planes | War Thunder plane controls: how hard the plane steers toward your aim. Lower = gentler, higher = snappier. | float · 1–12 · default **5** | Player preference | Now | Advanced. War Thunder planes only. | `Vehicles.PlaneAssistStrength` (Plugin.cs) |
| Aircraft Camera Lag *(Advanced)* | Aircraft | How far the aircraft chase camera trails behind turns. Higher = looser. | float · 0.05–1.5 · default **0.35** | Player preference | Now | Advanced. Multiplied by Camera.ChaseLag (Tight/Normal/Loose): two lag controls in one category. | `Vehicles.AircraftCameraLag` (Plugin.cs) |
| Land Vehicle Controls | Ground vehicles and boats | Cars, tanks, boats and emplacements. Legacy: the game's own camera. Standard: a fluid chase camera that trails behind turns (right stick orbits in seats without a gun). War Thunder: free orbit camera, the turret turns toward where you look, LT zooms, and heavier driving. | enum LandMode · Legacy, Smooth, Modern · default **Modern** | Player preference | Now (next seat entry for camera) | Covers cars, tanks, boats and emplacements (4 of the 6 camera types). | `Vehicles.LandVehicleControls` (Plugin.cs) |
| Land Camera Lag *(Advanced)* | Ground vehicles and boats | Standard mode only: how far the chase camera trails behind turns. Higher = looser. | float · 0.05–1.5 · default **0.25** | Player preference | Now | Advanced. Standard mode only; multiplied by Camera.ChaseLag. | `Vehicles.LandCameraLag` (Plugin.cs) |
| Chase Camera Recenter Delay *(Advanced)* | General | Seconds after you stop orbiting before the camera swings back behind the vehicle. | float · 0.2–5 · default **1.5** | Player preference | Now | Advanced. | `Vehicles.ChaseCameraRecenterDelay` (Plugin.cs) |
| Land Turret Traverse Speed *(Advanced)* | Ground vehicles and boats | War Thunder mode: how fast the turret turns sideways, in degrees per second. | float · 10–120 · default **40** | Player preference | Now | Advanced. War Thunder ground only. | `Vehicles.LandTurretTraverseSpeed` (Plugin.cs) |
| Land Turret Elevation Speed *(Advanced)* | Ground vehicles and boats | War Thunder mode: how fast the gun moves up and down, in degrees per second. | float · 5–60 · default **20** | Player preference | Now | Advanced. War Thunder ground only. | `Vehicles.LandTurretElevationSpeed` (Plugin.cs) |

#### HUD & RETICLES (Reloaded rows)

| Display name | Group | Behavior (from description and code) | Type · range · default | Class | Applies | Dependencies / overlaps | Key (source) |
|---|---|---|---|---|---|---|---|
| Reloaded Hud | HUD | Show the Reloaded infantry HUD (health, weapon, ammo, grenade and binoculars) on foot. Off = the game's own HUD. Vehicles keep the game's HUD for now. | bool · default **true** | Compatibility (Reloaded vs stock) | Now | Master switch: every Hud.* layout/element row is inert when off (still shown). | `Hud.ReloadedHud` (Hud.cs) |
| Hud Preset | HUD layout | Which HUD elements show. Minimal: ammo only (prompts and hitmarker when needed). Standard: everything. Detailed: Standard plus more as it comes. Custom: your own choice below. | enum HudPreset · Minimal, Standard, Detailed, Custom · default **Standard** | Player preference | Now | Writes the Show/Opacity/Scale rows; editing any of them flips it to Custom. 'Detailed' currently equals Standard ('plus more as it comes'). | `Hud.HudPreset` (Hud.cs) |
| Hud Scale | HUD layout | Size of the whole HUD. | int · 75–150 · default **100** | Player preference | Now |  | `Hud.HudScale` (Hud.cs) |
| Hud Opacity | HUD layout | How solid the HUD panel backgrounds are. | int · 0–100 · default **85** | Player preference | Now | Panel backing only. | `Hud.HudOpacity` (Hud.cs) |
| Safe Area | HUD layout | Extra margin from the screen edges, in percent of the screen (for TVs that cut the edges off). | int · 0–10 · default **0** | Player preference | Now |  | `Hud.SafeArea` (Hud.cs) |
| Vehicle Hud | HUD layout | Vehicle HUD. Minimal: vehicle health and, in armed seats, the weapon. Detailed: also speed, altitude and climb in aircraft (speed only on the ground). Warnings always show. | enum VehicleHudDetail · Minimal, Detailed · default **Minimal** | Player preference | Now | Overlaps Reticles.ShowVehicleStatus. | `Hud.VehicleHud` (Hud.cs) |
| Show Health | HUD elements | Show health. | bool · default **true** | Player preference | Now |  | `Hud.ShowHealth` (Hud.cs) |
| Health Opacity *(Advanced)* | HUD elements | Health: opacity. | int · 20–100 · default **100** | Player preference | Now |  | `Hud.HealthOpacity` (Hud.cs) |
| Health Scale *(Advanced)* | HUD elements | Health: size, on top of the HUD scale. | int · 50–150 · default **100** | Player preference | Now |  | `Hud.HealthScale` (Hud.cs) |
| Show Weapon | HUD elements | Show ammunition and weapon. | bool · default **true** | Player preference | Now |  | `Hud.ShowWeapon` (Hud.cs) |
| Weapon Opacity *(Advanced)* | HUD elements | Ammunition and weapon: opacity. | int · 20–100 · default **100** | Player preference | Now |  | `Hud.WeaponOpacity` (Hud.cs) |
| Weapon Scale *(Advanced)* | HUD elements | Ammunition and weapon: size, on top of the HUD scale. | int · 50–150 · default **100** | Player preference | Now |  | `Hud.WeaponScale` (Hud.cs) |
| Show Objectives | HUD elements | Show objectives and score. | bool · default **true** | Player preference | Now |  | `Hud.ShowObjectives` (Hud.cs) |
| Objectives Opacity *(Advanced)* | HUD elements | Objectives and score: opacity. | int · 20–100 · default **100** | Player preference | Now |  | `Hud.ObjectivesOpacity` (Hud.cs) |
| Objectives Scale *(Advanced)* | HUD elements | Objectives and score: size, on top of the HUD scale. | int · 50–150 · default **100** | Player preference | Now |  | `Hud.ObjectivesScale` (Hud.cs) |
| Show Squad | HUD elements | Show squad status. | bool · default **true** | Player preference | Now |  | `Hud.ShowSquad` (Hud.cs) |
| Squad Opacity *(Advanced)* | HUD elements | Squad status: opacity. | int · 20–100 · default **100** | Player preference | Now |  | `Hud.SquadOpacity` (Hud.cs) |
| Squad Scale *(Advanced)* | HUD elements | Squad status: size, on top of the HUD scale. | int · 50–150 · default **100** | Player preference | Now |  | `Hud.SquadScale` (Hud.cs) |
| Show Extras | HUD elements | Show grenade and binoculars. | bool · default **true** | Player preference | Now |  | `Hud.ShowExtras` (Hud.cs) |
| Extras Opacity *(Advanced)* | HUD elements | Grenade and binoculars: opacity. | int · 20–100 · default **100** | Player preference | Now |  | `Hud.ExtrasOpacity` (Hud.cs) |
| Extras Scale *(Advanced)* | HUD elements | Grenade and binoculars: size, on top of the HUD scale. | int · 50–150 · default **100** | Player preference | Now |  | `Hud.ExtrasScale` (Hud.cs) |
| Show Prompts | HUD elements | Show control prompts. | bool · default **true** | Player preference | Now |  | `Hud.ShowPrompts` (Hud.cs) |
| Prompts Opacity *(Advanced)* | HUD elements | Control prompts: opacity. | int · 20–100 · default **100** | Player preference | Now |  | `Hud.PromptsOpacity` (Hud.cs) |
| Prompts Scale *(Advanced)* | HUD elements | Control prompts: size, on top of the HUD scale. | int · 50–150 · default **100** | Player preference | Now |  | `Hud.PromptsScale` (Hud.cs) |
| Show Hitmarker | HUD elements | Show hitmarker. | bool · default **true** | Player preference | Now |  | `Hud.ShowHitmarker` (Hud.cs) |
| Hitmarker Opacity *(Advanced)* | HUD elements | Hitmarker: opacity. | int · 20–100 · default **100** | Player preference | Now |  | `Hud.HitmarkerOpacity` (Hud.cs) |
| Hitmarker Scale *(Advanced)* | HUD elements | Hitmarker: size, on top of the HUD scale. | int · 50–150 · default **100** | Player preference | Now |  | `Hud.HitmarkerScale` (Hud.cs) |
| Mission Preset | Spec Ops objectives | Spec Ops objectives. Immersive: nothing on screen until you hold View / Tab. Standard: one line, expanding for a few seconds when something changes. Assisted: the full list always. Custom: your own choice below. | enum MissionPreset · Immersive, Standard, Assisted, Custom · default **Standard** | Player preference | Now | Spec Ops only. Writes MissionPanel/Notifications/AutoTrack/Markers; editing them flips to Custom. | `Hud.MissionPreset` (Objectives.cs) |
| Mission Panel | Spec Ops objectives | Spec Ops objective panel. Hidden: only while View / Tab is held. Minimal: the tracked objective in one line. Expanded: the whole list. Dynamic: one line, the whole list for 5 seconds after a change. | enum ObjPanelMode · Hidden, Minimal, Expanded, Dynamic · default **Dynamic** | Player preference | Now | Spec Ops only. Driven by Mission Preset. | `Hud.MissionPanel` (Objectives.cs) |
| Mission Notifications | Spec Ops objectives | Spec Ops: show a notification when an objective is completed, failed or added. | bool · default **true** | Player preference | Now | Spec Ops only. | `Hud.MissionNotifications` (Objectives.cs) |
| Mission Auto Track | Spec Ops objectives | Spec Ops: when the tracked objective is done, track the nearest one left. | bool · default **true** | Player preference | Now | Spec Ops only. | `Hud.MissionAutoTrack` (Objectives.cs) |
| Mission Markers | Spec Ops objectives | Spec Ops world markers. Tracked: an orange diamond with the distance on the tracked objective, and an arrow at the screen edge when it is off screen. All: also a small off-white outline diamond on the other objectives left, while View is held. Off: none. | enum MissionMarkers · Off, Tracked, All · default **All** | Player preference | Now | Spec Ops only. | `Hud.MissionMarkers` (Objectives.cs) |
| Radio Comms | Spec Ops objectives | Spec Ops radio lines in the Reloaded style: under the objectives during play, bottom center in intros and endings. Off = the game's own dialog box. | bool · default **true** | Compatibility (Reloaded vs stock) | Now | Spec Ops only. Reloaded vs stock dialog box. | `Hud.RadioComms` (RadioComms.cs) |
| Radio Script | Spec Ops objectives | Spec Ops radio: Reloaded speakers, portraits and lines (uses your callsign). Off = the game's own names, faces and lines. | bool · default **true** | Compatibility (Reloaded vs stock) | Now | Spec Ops only. Inert-ish when Radio Comms off? (script still replaces lines in stock box: not verified). | `Hud.RadioScript` (RadioComms.cs) |
| Coop Name Tags | Co-op teammates | Co-op teammates: Contextual = name up close (20 m) or when you look at them, diamond further out. Icon only = never names. Always show names = names within marker range. Off = no markers over teammates. | enum NameTags · Contextual, IconOnly, AlwaysShowNames, Off · default **Contextual** | Player preference | Now | Co-op only; local. | `Hud.CoopNameTags` (PlayerTags.cs) |
| Coop Marker Distance | Co-op teammates | Co-op teammates: past this distance (meters) the diamond is hidden. It shrinks and fades over the far half. | float · 50–500 · default **200** | Player preference | Now | Co-op only. Inert when Name Tags = Off. | `Hud.CoopMarkerDistance` (PlayerTags.cs) |
| Coop Marker Show Distance | Co-op teammates | Co-op teammates: show the distance under the diamond. | bool · default **false** | Player preference | Now | Co-op only. | `Hud.CoopMarkerShowDistance` (PlayerTags.cs) |
| Coop Markers Through Obstacles | Co-op teammates | Co-op teammates: keep the diamond when terrain or a building is in the way. | bool · default **false** | Player preference | Now | Co-op only. | `Hud.CoopMarkersThroughObstacles` (PlayerTags.cs) |
| Map Player Markers | Map markers | Maps: Reloaded markers for you (white arrow), co-op teammates (team arrow with their name) and your squad (outlined dots), on the corner map, deploy map, tactical map and big map. | bool · default **true** | Compatibility (Reloaded vs stock) | Now | Affects corner, deploy, tactical and big map. Vehicle icons depend on it. | `Hud.MapPlayerMarkers` (MapMarkers.cs) |
| Map Vehicle Icons | Map markers | Maps: Reloaded vehicle icons (car, tank, helicopter, plane, boat) colored by who is aboard: white = you, outlined = a co-op teammate, team color = AI or empty. Off = the game's own vehicle blips. | bool · default **true** | Compatibility (Reloaded vs stock) | Now | Inert when Map Player Markers off (VehiclesOn = Enabled && icons). | `Hud.MapVehicleIcons` (MapMarkers.cs) |
| Death Card | Death screen | Reloaded death screen: who killed you, with what and from how far, and where you will redeploy. Off keeps the game's kill camera and countdown. | bool · default **true** | Compatibility (Reloaded vs stock) | Now |  | `Hud.DeathCard` (Death.cs) |
| Kill Cam Picture | Death screen | Death screen: show the game's kill camera picture of your killer. | bool · default **true** | Player preference | Now | Inert when Death Card off. | `Hud.KillCamPicture` (Death.cs) |
| Aim Reticle | Reticle style | Marks where the camera is aiming with War Thunder controls. The turret turns toward it. | enum AimReticleStyle · Modern, Cross, Dot, Circle, Chevron, None · default **Modern** | Player preference | Now | War Thunder modes only. | `Reticles.AimReticle` (Reticles.cs) |
| Gun Reticle | Reticle style | Marks where your vehicle's gun is pointing in third person (all vehicles). None hides it. | enum GunReticleStyle · Modern, Ring, RingDot, Cross, Dot, None · default **Modern** | Player preference | Now | Third person, all vehicles. | `Reticles.GunReticle` (Reticles.cs) |
| Reticle Color | Appearance | Colour of both reticles. | enum ReticleColour · White, Green, Yellow, Orange, Red, Cyan, Magenta · default **White** | Player preference | Now | Shared by aim, gun and on-foot reticles. Enum name ReticleColour (UK) in code. | `Reticles.ReticleColor` (Reticles.cs) |
| Reticle Size | Appearance | Size of both reticles. | float · 0.5–2 · default **1** | Player preference | Now | Shared by all reticles. | `Reticles.ReticleSize` (Reticles.cs) |
| Reticle Opacity *(Advanced)* | Appearance | How solid the reticles are. | float · 0.2–1 · default **0.9** | Player preference | Now | Advanced. | `Reticles.ReticleOpacity` (Reticles.cs) |
| Show Reload Progress *(Advanced)* | Appearance | The gun reticle dims and fills back up while the gun reloads. | bool · default **true** | Player preference | Now | Advanced. | `Reticles.ShowReloadProgress` (Reticles.cs) |
| Show Vehicle Status | Appearance | Show your vehicle's health and the weapon's ammo next to the gun reticle. | bool · default **true** | Player preference | Now | Overlaps Hud.VehicleHud (vehicle health shown in two places). | `Reticles.ShowVehicleStatus` (Reticles.cs) |
| Show Range | Appearance | Show the distance to where you're aiming next to the aim reticle. | bool · default **true** | Player preference | Now |  | `Reticles.ShowRange` (Reticles.cs) |
| On Foot Reticle | Reticle style | A crosshair in the middle of the screen while on foot (hip fire). None = the game's own (no crosshair). Uses the reticle color, size and opacity. | enum AimReticleStyle · Modern, Cross, Dot, Circle, Chevron, None · default **None** | Player preference | Now | On-foot element in a group otherwise about vehicles. | `Reticles.OnFootReticle` (Reticles.cs) |
| On Foot Reticle When Aiming | Appearance | Keep the on-foot crosshair while aiming down sights. | bool · default **false** | Player preference | Now | Inert when On Foot Reticle = None. | `Reticles.OnFootReticleWhenAiming` (Reticles.cs) |

#### INTERFACE (Reloaded rows)

| Display name | Group | Behavior (from description and code) | Type · range · default | Class | Applies | Dependencies / overlaps | Key (source) |
|---|---|---|---|---|---|---|---|
| Modern Menus | Menus | Restyle the game's menus (main menu, instant action, options, loadout, deploy, pause) in the same modern look as this panel. Off restores the original look. | bool · default **true** | Compatibility (Reloaded vs stock) | Now (screens re-skin on next open) | Parent of Menu Button Prompts, Rebuilt Screens, Deploy Map Layout, Modern Weapon Picker (dependency only stated in text). | `Interface.ModernMenus` (Skin.cs) |
| Menu Button Prompts | Menus | Show controller button prompts along the bottom of the game's menus. | bool · default **true** | Compatibility (Reloaded vs stock) | Now | Controls MenuNav's IMGUI hint bar on game screens (the duplicate bar on Pause). | `Interface.MenuButtonPrompts` (Skin.cs) |
| Rebuilt Screens | Menus | Use the redesigned pause menu, loadout and deploy screens (needs Modern Menus). Off keeps the game's layout with the modern look. | bool · default **true** | Compatibility (Reloaded vs stock) | Next open | Needs Modern Menus. | `Interface.RebuiltScreens` (Skin.cs) |
| Deploy Map Layout | Menus | Deploy screen with a big map, lettered spawn points and a spawn list (needs Rebuilt Screens). Off keeps the game's layout. | bool · default **true** | Compatibility (Reloaded vs stock) | Next open | Needs Rebuilt Screens. | `Interface.DeployMapLayout` (Deploy.cs) |
| Reloaded Splash | Menus | Show the Ravenfield: Reloaded splash image at startup instead of the game's intro. Put your own image at BepInEx/Reloaded/Images/splash.png (or .jpg) to replace it. | bool · default **true** | Compatibility (Reloaded vs stock) | Next launch |  | `Interface.ReloadedSplash` (Reloaded.cs) |
| Splash Seconds | Menus | How long the startup splash stays up (any key or A skips it). | float · 1–10 · default **4** | Player preference | Next launch | Inert when Reloaded Splash off. | `Interface.SplashSeconds` (Reloaded.cs) |
| Reloaded Loading | Menus | Reloaded loading screen: the map's picture, match details and the game's own progress. It stays up until the deploy screen is ready, so the game's in-between screens never flash. | bool · default **true** | Compatibility (Reloaded vs stock) | Next load |  | `Interface.ReloadedLoading` (Loading.cs) |
| After Action Report | Menus | After a match ends, show the After Action Report (results, Play again / Retry, End game) instead of going straight back to the menu. Map lists get Next map with a countdown and a summary at the end. Campaign keeps its own flow. | bool · default **true** | Compatibility (Reloaded vs stock) | Next match end | MapLists.AutoAdvance countdown behaves differently with it off. | `Interface.AfterActionReport` (Aar.cs) |
| Startup Details | Menus | Startup screen: keep the loading details panel (one row per content loader) open every launch. View on the pad, or M / Tab, shows and hides it. | bool · default **false** | Player preference | Next launch |  | `Interface.StartupDetails` (Startup.cs) |
| Reloaded Startup | Menus | Reloaded startup screen: while the game loads custom content after the splash, show the dark Reloaded screen with the game's own progress instead of its loading dialog. Problems are listed and wait for Continue. | bool · default **true** | Compatibility (Reloaded vs stock) | Next launch |  | `Interface.ReloadedStartup` (Startup.cs) |
| Modern Match Setup | Menus | Instant Action opens the rebuilt match setup (Match with the match queue, Armies & Mutators). Off keeps the game's own Instant Action screen. | bool · default **true** | Compatibility (Reloaded vs stock) | Main menu only | Off = stock Instant Action; Reloaded Match/queue features disappear. | `Interface.ModernMatchSetup` (MatchScreen.cs) |
| Menu Animations | Menus | Short fade when Reloaded screens and tabs open. | bool · default **true** | Player preference | Now |  | `Interface.MenuAnimations` (Frontend.cs) |
| Reloaded Frontend | Menus | Replace the game's main menu with the Reloaded frontend (Home, Play, Content, Settings tabs). | bool · default **true** | Compatibility (Reloaded vs stock) | Main menu only | Description still names old tabs 'Home, Play, Content, Settings' (now Play / Mods / Settings). | `Interface.ReloadedFrontend` (Frontend.cs) |
| Menu Scale | Menus | Size of the Reloaded menus and Settings (bigger for a TV across the room). | int · 85–115 · default **100** | Player preference | Now | Reloaded Kit screens only (not IMGUI overlays or game screens). | `Interface.MenuScale` (Frontend.cs) |
| Modern Weapon Picker | Menus | Equipment browser with search, sorting, favorites, recent picks, a weapon pack filter and a details panel (needs Rebuilt Screens). Off keeps the game's picker. | bool · default **true** | Compatibility (Reloaded vs stock) | Next open | Needs Rebuilt Screens. | `Interface.ModernWeaponPicker` (WeaponPicker.cs) |

#### AUDIO & MUSIC (Reloaded rows)

| Display name | Group | Behavior (from description and code) | Type · range · default | Class | Applies | Dependencies / overlaps | Key (source) |
|---|---|---|---|---|---|---|---|
| Custom Menu Music | Menu music | Play your own main menu music: drop .ogg, .wav or .mp3 files into BepInEx/Reloaded/MenuMusic (they play in name order and loop). With no files the original music plays. | bool · default **true** | Player preference | Next menu | Shown in AUDIO & MUSIC although the key is in [Interface]. | `Interface.CustomMenuMusic` (Reloaded.cs) |
| Menu Music Volume | Menu music | Volume of custom menu music (also follows the game's music volume). | float · 0–1 · default **0.8** | Player preference | Now | Multiplied by native Music Volume (Nick's native Music Volume is 0). | `Interface.MenuMusicVolume` (Reloaded.cs) |

#### MATCHES (Reloaded rows)

| Display name | Group | Behavior (from description and code) | Type · range · default | Class | Applies | Dependencies / overlaps | Key (source) |
|---|---|---|---|---|---|---|---|
| Auto Advance | Map lists | After a map list match ends, start the next map automatically after a countdown (on the After Action Report, from when it opens). Off waits until you pick Next map (or press Enter / hold Y when the report is off). | bool · default **true** | Session / context | Next match end | Overlaps Queue settings 'Auto-advance' (the same global value shown on the Match screen queue card). | `MapLists.AutoAdvance` (MapLists.cs) |
| Countdown Seconds | Map lists | Seconds from the end of a map list match to the next map. | int · 5–60 · default **15** | Session / context | Next match end | Inert when Auto Advance off. | `MapLists.CountdownSeconds` (MapLists.cs) |
#### VEHICLES: per-vehicle-type camera rows (CAM-3)

One **Editing** row (`Camera.Editing`: Helicopter, Plane, Armored, Light vehicle, Boat, Emplacement) chooses which type's 7 rows are shown (`Setting.Visible`); changing it rebuilds the list (`Rebuilds`). In a match it starts on the vehicle you are in. These rows are **global** (excluded from per-pad profiles) and apply on the next camera update. Source: `CameraSettings.cs`, `CameraModel.cs`. Keys: `Camera.<Type>Cam<Field>` for Type in Helicopter, Plane, Armored, Light, Boat, Emplacement (42 entries).

| Display name | Field | Behavior | Type · range · default | Class | Dependencies / overlaps |
|---|---|---|---|---|---|
| Third-person distance | `CamDistance` | % of the automatic distance (Adaptive) or of the author's camera (Native) | float · 0.3–3 · **1** (100%) | Player preference | Meaning changes with Camera framing. Per-vehicle override in Pause > CAMERA wins |
| Third-person height | `CamHeight` | Metres up/down | float · −3–6 · **0** | Player preference | Override wins |
| Third-person FOV | `CamFOV` | Horizontal FOV; 0 = game default | float · 0–150 · **0** | Player preference | Native Field of View (GAME) is the on-foot equivalent |
| First-person FOV | `CamFirstPersonFOV` | Relative to each seat's own view; optics keep their zoom | float · −30–30 · **0** ("Native") | Player preference | |
| Aim zoom (LT) | `CamAimZoom` | Third-person LT zoom as share of FOV | float · 0.2–1 · **0.8** helicopter, **0.45** others | Player preference | |
| Aim distance *(Advanced)* | `CamAimDistance` | Camera distance while aiming, share of third-person distance | float · 0.3–1.5 · **0.6** helicopter, **1** others | Player preference | |
| Aim height *(Advanced)* | `CamAimHeight` | Metres up while aiming | float · −2–6 · **1.25** helicopter, **0** others | Player preference | |
| Aim angle *(Advanced)* | `CamAimAngle` | Degrees the camera swings up over the vehicle while aiming (negative = lower); Standard chase turns the view with it, War Thunder modes move the camera only so the aim stays at screen centre | float · −15–30 · **0** all | Player preference | Added 14 Dec (Nick) |

Two further rows are global but shown in the type groups: **Follow travel** (`Camera.HeliFollowTravel`, helicopter group, table above) and **Chase camera lag** (`Camera.ChaseLag`, "All vehicles").

### 1.7 Hidden, advanced, locked and legacy entries

**Advanced (shown with Y):** 45 rows: look curve and turn boost (5), stick deadzones (2), sprint auto hold, wheel hold time, aircraft/land camera lag, recenter delay, turret speeds (2), plane assist, max markers, marker lifetime, reticle opacity, reload progress, 14 per-element HUD opacity/scale rows, and 12 camera aim distance/height rows. The Advanced state itself is persisted (`Settings.ShowAdvanced`).

**Locked (shown, dimmed with `· LOCKED`, A or left/right explains why):** rows whose `Where = MenuOnly` while in a match (`SettingsCore.CanChange`): **Reloaded Frontend** and **Modern Match Setup** (INTERFACE, `ModSettings.MenuOnly`), and the game's **Quality Level** and **Full Screen** (VIDEO, `GameSettings`: the game greys them out in a match through `Options.disableIngameSelectables`). Seen at `01@0:28`, `01@0:52`, `01@0:56`, `01@1:40`.

**Hidden from the Settings screen** (`ModSettings.HiddenSections` = Game, Loadout, Keyboard, Debug, Settings, Profiles, Layout; `HiddenKeys`; `CameraModel.IsOldKey`; non-bool/number/enum types). All are still editable in the cfg file and in ConfigurationManager (F1):

**Superseded (kept for one-time carry-over)** (37)

| Key | Type · default | Description | Live value (laptop) |
|---|---|---|---|
| `Camera.HeliFirstPersonFOV` | Single · 0 | Replaced in v0.74.4 by Helicopters First-person FOV (per vehicle type). | 71 |
| `Camera.HeliThirdPersonFOV` | Single · 0 | Replaced in v0.74.4. | 90 |
| `Camera.HeliAimFOV` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.HeliThirdPersonDistance` | Single · 1 | Replaced in v0.74.4. | 0.9 |
| `Camera.HeliThirdPersonHeight` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.HeliAimDistance` | Single · 0.6 | Replaced in v0.74.4. | 0.6 |
| `Camera.HeliAimHeight` | Single · 1.25 | Replaced in v0.74.4. | 3 |
| `Camera.PlaneFirstPersonFOV` | Single · 0 | Replaced in v0.74.4 by Planes First-person FOV (per vehicle type). | 0 |
| `Camera.PlaneThirdPersonFOV` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.PlaneAimFOV` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.PlaneThirdPersonDistance` | Single · 1 | Replaced in v0.74.4. | 0.8 |
| `Camera.PlaneThirdPersonHeight` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.PlaneAimDistance` | Single · 1 | Replaced in v0.74.4. | 1 |
| `Camera.PlaneAimHeight` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.GroundFirstPersonFOV` | Single · 0 | Replaced in v0.74.4 by Cars, tanks and emplacements First-person FOV (per vehicle type). | 0 |
| `Camera.GroundThirdPersonFOV` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.GroundAimFOV` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.GroundThirdPersonDistance` | Single · 1 | Replaced in v0.74.4. | 1 |
| `Camera.GroundThirdPersonHeight` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.GroundAimDistance` | Single · 1 | Replaced in v0.74.4. | 1 |
| `Camera.GroundAimHeight` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.BoatFirstPersonFOV` | Single · 0 | Replaced in v0.74.4 by Boats First-person FOV (per vehicle type). | 0 |
| `Camera.BoatThirdPersonFOV` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.BoatAimFOV` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.BoatThirdPersonDistance` | Single · 1 | Replaced in v0.74.4. | 1 |
| `Camera.BoatThirdPersonHeight` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Camera.BoatAimDistance` | Single · 1 | Replaced in v0.74.4. | 1 |
| `Camera.BoatAimHeight` | Single · 0 | Replaced in v0.74.4. | 0 |
| `Vehicles.CustomHelicopterFOV` | Boolean · false | Use your own field of view in helicopters. | true |
| `Vehicles.HelicopterFOV` | Single · 90 | Field of view in helicopters when Custom Helicopter FOV is on. | 90 |
| `Vehicles.HelicopterZoomFOV` | Single · 0 | Field of view when zoomed with LT in helicopters. 0 = the game's normal zoom. | 0 |
| `Vehicles.CustomPlaneFOV` | Boolean · false | Use your own field of view in planes. | false |
| `Vehicles.PlaneFOV` | Single · 90 | Field of view in planes when Custom Plane FOV is on. | 90 |
| `Vehicles.PlaneZoomFOV` | Single · 0 | Field of view when zoomed with LT in planes. 0 = the game's normal zoom. | 0 |
| `Vehicles.LandChaseCameraDistance` | Single · 1 | How far the car and tank camera sits from the vehicle. 1 = normal, lower = closer. Applies instantly. | 1 |
| `Vehicles.LandCameraHeight` | Single · 1.2 | War Thunder mode: how high above the vehicle's roof the camera aims, in metres. Higher keeps the vehicle further below the reticle. | 1.2 |
| `Vehicles.AircraftChaseCameraDistance` | Single · 1 | Third-person aircraft camera distance. 1 = normal, 1.5 = 50% further out. | 0.8 |

**Migration flag / backup** (4)

| Key | Type · default | Description | Live value (laptop) |
|---|---|---|---|
| `Camera.Migrated` | Boolean · false | Set once older camera settings were carried over (v0.67.11). | true |
| `Camera.AdaptiveMigrated` | Boolean · false | Set once distance and height were reset for Adaptive framing (v0.74.2). | true |
| `Camera.PreAdaptive` | String ·  | Distance and height before Adaptive framing (v0.74.2), kept for reference. | Heli distance 0.60 height 0.0; Plane dis |
| `Camera.TypesMigrated` | Boolean · false | Set once the four camera classes were carried over to the six vehicle types (v0.74.4). | true |

**Orphaned (no longer bound by code; BepInEx keeps it in the file)** (29)

| Key | Type · default | Description | Live value (laptop) |
|---|---|---|---|
| `Controls.SquadCallButton` | None ·  |  | Hold |
| `Debug.UiDump` | None ·  |  | true |
| `Debug.LoadoutDiagnostics` | None ·  |  | true |
| `Game.LastPlaylist` | None ·  |  | Playlist 1 |
| `Game.FavouriteWeapons` | None ·  |  |  |
| `Hud.MissionMarker` | None ·  |  | true |
| `Look.SpeedX` | None ·  |  | 14 |
| `Look.SpeedY` | None ·  |  | 10 |
| `Movement.SprintToggle` | None ·  |  | true |
| `Playlists.AutoAdvance` | None ·  |  | true |
| `Playlists.CountdownSeconds` | None ·  |  | 15 |
| `Settings.LoadingPriority` | None ·  |  | Game |
| `Vehicles.HeliAimHeight` | None ·  |  | 0.35 |
| `Vehicles.HeliAimDistance2` | None ·  |  | 0.6 |
| `Vehicles.HeliAimZoom2` | None ·  |  | 0.8 |
| `Vehicles.HeliAimDistance` | None ·  |  | 1.35 |
| `Vehicles.HeliAimZoom` | None ·  |  | 0.65 |
| `Vehicles.AircraftControls` | None ·  |  | Smooth |
| `Vehicles.SmoothAircraftCamera` | None ·  |  | true |
| `Vehicles.SmoothLandCamera` | None ·  |  | false |
| `Vehicles.LandWarThunderCamera` | None ·  |  | true |
| `Vehicles.LandWarThunderAiming` | None ·  |  | true |
| `Vehicles.LandWarThunderDriving` | None ·  |  | true |
| `Vehicles.ThirdPersonCrosshair` | None ·  |  | true |
| `Vehicles.SmoothChaseCamera` | None ·  |  | true |
| `Vehicles.ChaseCameraLag` | None ·  |  | 0.75 |
| `Vehicles.CustomAircraftFOV` | None ·  |  | true |
| `Vehicles.AircraftFOV` | None ·  |  | 90 |
| `Vehicles.AircraftZoomFOV` | None ·  |  | 0 |

**Developer** (8)

| Key | Type · default | Description | Live value (laptop) |
|---|---|---|---|
| `Debug.ShowOverlay` | Boolean · false | Show controller debug info on screen. | false |
| `Debug.OverlayKey` | KeyCode · F8 | Key that toggles the debug overlay. | F8 |
| `Debug.VehicleCameraReport` | Boolean · true | Developer: once per launch, at the first match, write BepInEx/vehicle-camera-report.txt with the measured size of every loaded vehicle (CAM-0). | true |
| `Debug.ComponentGallery` | Boolean · false | Developer only: F9 in a menu opens the UI component gallery (every component in every state). | false |
| `Debug.SaveScreenDumps` | Boolean · false | Developer aid: save each new menu screen's layout and a screenshot to BepInEx/ui-dump. Off unless you're reporting a menu problem. | false |
| `Debug.PerfTrace` | Boolean · false | Developer only: time loading stages and frame stalls and write BepInEx/Reloaded/perf/perf-<time>.log. Takes effect at the next launch. F8 shows the profiler panel. | false |
| `Debug.PerfStallMs` | Single · 50 | Developer only: frames longer than this (ms) are logged as stalls. | 50 |
| `Debug.PerfTag` | String ·  | Developer only: label added to the perf file name (letters, digits, - and _). The launch argument -reloaded-perf-tag <tag> wins. | m2 |

**Stored data / last-used state** (12)

| Key | Type · default | Description | Live value (laptop) |
|---|---|---|---|
| `Game.DefaultConfiguration` | String ·  | Game configuration loaded automatically in Instant Action when the game starts. Empty = vanilla. Set it with the SET AS DEFAULT button next to the configuration picker. |  |
| `Game.SpecOpsCallsign` | String ·  | Spec Ops callsign (set on the deploy screen): what the radio calls your team, and your squad's names (CALLSIGN-1..4). Empty = the game's own name. | RED |
| `Game.LastMapList` | String ·  | Map list shown first when Map Lists opens. | Map list 1 |
| `Game.FavoriteMaps` | String ·  | Favorite maps (scene names separated by \|). Toggle with R3 or right-click in the map browser. |  |
| `Game.RecentMaps` | String ·  | Recently played maps, newest first. | Mountains\|Eagle Base\|Desert Hill\|Glacier |
| `Game.MapFilters` | String ·  | Map library / map browser sort and filters (Y in either screen). |  |
| `Game.ModFilters` | String ·  | MODS sort and filters (Y in Content > Mods). |  |
| `Game.MutatorFilters` | String ·  | Mutator sort and filters on the ARMIES tab (Y). |  |
| `Game.FavoriteWeapons` | String ·  | Favorite weapons (names separated by \|). Toggle with R3, or right-click a card. | XM21\|308 Jaeger |
| `Game.RecentWeapons` | String ·  | Recently picked weapons, newest first (names separated by \|). Shown in the browser's Recent tab. | ERYX\|AMMO BAG\|2011\|ADDER\|XM21\|308 Jaeger |
| `Loadout.GrenadeSlotWeapon` | String ·  | Weapon in the grenade slot. Empty = the first frag grenade found, NONE = nothing. |  |
| `Loadout.BinocularSlotWeapon` | String ·  | Weapon in the binoculars slot. Empty = the first binoculars found, NONE = nothing. | SQUAD LEADER KIT |

**Keyboard binding (no UI)** (2)

| Key | Type · default | Description | Live value (laptop) |
|---|---|---|---|
| `Keyboard.GrenadeKey` | KeyCode · G | Keyboard: quick grenade from the grenade slot (hold to aim, release to throw). | G |
| `Keyboard.BinocularsKey` | KeyCode · B | Keyboard: raise or lower the binoculars. | B |

**Screen state (Y toggles it)** (1)

| Key | Type · default | Description | Live value (laptop) |
|---|---|---|---|
| `Settings.ShowAdvanced` | Boolean · false | Show fine-tuning settings in Settings. | false |

**Developer / performance switch** (4)

| Key | Type · default | Description | Live value (laptop) |
|---|---|---|---|
| `Settings.LoadingFrameCap` | Int32 · 30 | Performance (PERF-1): frame rate cap while mod content or a level loads. 0 = the game's (screen refresh rate), -1 = uncapped, 15-240 = that cap. Uncapped made loading slower on the laptop (R2/R3): the | 30 |
| `Settings.LightMenuScans` | Boolean · true | Performance (PERF-2): cheaper per-frame menu work in Reloaded (focus scope, main menu lookup, menu restyling, hidden pause and deploy screens). | true |
| `Settings.PreloadMenuScene` | Boolean · true | Performance (P16): load the main menu in the background while the startup splash shows, instead of freezing on the splash for several seconds when it ends. | true |
| `Settings.EventSystemGuard` | Boolean · true | Input fix: when a match starts before the game's own UI input system exists (the first seconds of the deploy screen), add a temporary one so mouse and controller work at once. | true |

The 29 orphaned keys are values written by older versions that no code binds any more (for example `Vehicles.SmoothAircraftCamera`, `Vehicles.LandWarThunderCamera`, `Look.SpeedX`, `Game.FavouriteWeapons` with UK spelling, `Playlists.*`, `Settings.LoadingPriority`). BepInEx keeps unbound entries in the file indefinitely; they have no effect.

### 1.8 Overlapping and dependent settings

| Concept | Rows involved (category) | How they interact today | Visible to the player? |
|---|---|---|---|
| Aim toggle | Toggle Aim (GAME, native) · Aim Button (CONTROLS) | Reloaded's row is ignored while the native toggle is on (`Plugin.cs:331`) | Only in the Aim Button description |
| Crouch toggle | Toggle Crouch (GAME) · Crouch Button, Hold Crouch For Prone (CONTROLS) | Crouch Button ignored while native is on (`Plugin.cs:415`). Nick has native On, so his Crouch Button row is inert | Only in description |
| Sprint | Toggle Sprint (GAME) · Sprint Auto Hold *(Advanced)*, Auto Sprint (CONTROLS) | Auto Hold ignored while native is on (`Plugin.cs:485`); Auto Sprint is independent. Three sprint behaviors, two categories, one hidden | Partly |
| Prompts and hints | Show Control Hints (GAME) · Button Hints (CONTROLS) · Show Prompts + opacity/scale (HUD) · Menu Button Prompts (INTERFACE) | Four switches for "show button prompts": stock overlay, vehicle hints, Reloaded HUD prompts, menu hint bar. Reloaded hides the stock overlay while its HUD owns prompts | No |
| Hitmarker | Hitmarkers (GAME) · Show Hitmarker + opacity/scale (HUD) | Reloaded restyles the game's hitmarker; the native toggle gates it, the Reloaded toggle hides it | No |
| Deadzones | Joystick Deadzone (native, hidden) · Deadzone, Outer Deadzone (AIMING, Advanced) · Tactical Cursor Deadzone (CONTROLS) | Three independent deadzones for one stick | No |
| Look sensitivity | Mouse / Heli / Plane Sensitivity (CONTROLS > MOUSE) · Yaw / Pitch Speed, curve, boost (AIMING) | Mouse in CONTROLS, pad in AIMING; no pad sensitivity for vehicles other than the camera modes | Category names only |
| Invert | Invert Y (AIMING) · Invert Flight Pitch (VEHICLES) | Independent | Yes |
| Map button | Map Button (CONTROLS) · Tactical Map (CONTROLS) | Map Button is ignored while Tactical Map is on (default). Nick's "Toggle" is inert | Only in description |
| Vehicle health | Vehicle Hud (HUD > layout) · Show Vehicle Status (HUD > reticles) | Both can show vehicle health | No |
| Chase camera lag | Chase camera lag Tight/Normal/Loose (VEHICLES > All vehicles) · Aircraft Camera Lag, Land Camera Lag *(Advanced)* | Multiplied together; both Standard-mode only | Description of Chase camera lag says "fine-tune per class with Advanced" |
| Vehicle camera behavior | Plane / Helicopter / Land Vehicle Controls (Legacy, Standard, War Thunder) · Camera framing (Native/Adaptive) · 7 per-type rows · Pause > CAMERA overrides | Control mode decides which camera rows matter; framing changes what "100%" means; overrides beat type rows; "Land" control mode covers 4 camera types | No |
| FOV | Field Of View (GAME) · Third-person FOV and First-person FOV per type (VEHICLES) · CAMERA override FOVs | Different reference points (absolute horizontal, relative to seat) | Partly, in descriptions |
| HUD presets | Hud Preset · 7 Show rows (+14 Advanced) | Preset writes the rows; editing a row flips preset to Custom (`HudModel.Detect`). "Detailed" = Standard today | Yes, value changes |
| Spec Ops objectives | Mission Preset · Panel, Notifications, Auto Track, Markers | Same preset pattern; all Spec Ops only, shown in every mode | Partly |
| Master switches | Reloaded Hud → the HUD layout and element rows (25); Modern Menus → Rebuilt Screens → Deploy Map Layout, Modern Weapon Picker; Map Player Markers → Map Vehicle Icons; Death Card → Kill Cam Picture; Reloaded Splash → Splash Seconds; Tactical Map → 4 cursor rows | Children stay visible and editable while the parent is off | No (only "needs X" text in some descriptions) |
| Menu music volume | Music Volume (native, AUDIO) · Menu Music Volume (AUDIO) | Multiplied | In description |
| Auto-advance | Auto Advance, Countdown Seconds (MATCHES) · "Queue settings" card on the Match screen | Same global value in two places | No |
| Markers | Markers (VEHICLES) · Binocular Slot (CONTROLS) | Marker rules also govern binocular tagging on foot, but live under VEHICLES | Description only |
| Per-pad profile | Per Controller Profiles (CONTROLS) | Loads a profile over the cfg on pad connect; covers every category except camera | Toast on connect only |

### 1.9 Settings that may not need to be in the ordinary player interface

Candidates only; nothing has been moved. Grouped by why.

| Reason | Rows |
|---|---|
| **Stock-vs-Reloaded compatibility switches** (useful for troubleshooting, not taste) | Modern Menus, Menu Button Prompts, Rebuilt Screens, Deploy Map Layout, Modern Weapon Picker, Modern Match Setup, Reloaded Frontend, Reloaded Loading, Reloaded Startup, Reloaded Splash, After Action Report, Reloaded Hud, Radio Comms, Radio Script, Death Card, Map Player Markers, Map Vehicle Icons, Tactical Map (11 of the 15 INTERFACE rows are this kind) |
| **Developer or test aids that leaked into player categories** | Ignore When Unfocused (AIMING > Sticks; exists for two copies on one PC), Startup Details |
| **Implementation units exposed** | Tactical Snap Distance (pixels at 1080p), Tactical Cursor Deadzone, Turn Boost Delay / Ramp Time, Wheel Hold Time, Plane Assist Strength, Aircraft / Land Camera Lag (now under Chase camera lag), Splash Seconds |
| **Screen state persisted as a setting** | Camera > Editing (a view selector), Settings.ShowAdvanced |
| **Main-menu-only rows that appear LOCKED in every pause visit** | Reloaded Frontend, Modern Match Setup, Quality Level, Full Screen |
| **Mode-specific rows shown in every context** | 5 Spec Ops objective rows, 2 Spec Ops radio rows, 4 co-op teammate rows |
| **Placeholder option values** | Hud Preset "Detailed" (identical to Standard) |
| **Duplicated by another surface** | BUTTON LAYOUT category (same data as Pause > CONTROLS), Auto Advance / Countdown (also on the queue card) |

---
## 2. Navigation and input architecture

### 2.1 Layers

```
SDL2 gamecontroller (Sdl.cs, Gamepad.cs)  ── polled once per frame, Pressed = edge, Held = level
        │                                     UiInput.cs injects Del/F/M/arrows as X/Y/View/D-pad on Reloaded screens
        ▼
Plugin.Update ── cursor locked (gameplay) ──► gameplay mapping → SteelInput KeyBinds (Plugin.cs), wheels (Wheels.cs),
        │                                     seat stepping, markers, tactical map open
        └──── cursor free (any menu) ───────► MenuNav.Update (MenuNav.cs)
                                                ├─ InputScope.Root(): who owns input (modal Kit screen > pause column > all)
                                                ├─ focus pick / restore / validation every 0.25 s
                                                ├─ direction + key repeat → Kit.Top.OnDirection or spatial Move
                                                ├─ value-row edit mode (A to start)
                                                ├─ LB/RB → Kit.Top.OnTab, else game tab rows
                                                ├─ Start → Kit.Top.OnPrimary, else JumpToPrimary by label
                                                ├─ Kit.Top.OnInput(pad, focus)  ← each screen's own X/Y/View/R3/...
                                                ├─ A → click focus · B → Back() chain
                                                └─ RS → scroll (unless Kit.Top.OwnsRightStick)
```

Reloaded screens are `KitScreen`s (Kit.cs) on their own canvases. Game screens (main menu pages, stock Options, LoadoutUi deploy, IngameMenuUi pause, StrategyUi) are the game's uGUI, restyled by `Skin.cs` / `Screens.cs` / `Deploy.cs`, and navigated by MenuNav's spatial search over visible `Selectable`s.

### 2.2 Central versus per-screen

| Behavior | Central (one implementation) | Per screen |
|---|---|---|
| Focus movement | MenuNav spatial `Move` (same row/column wins, then nearest), auto-scroll into view | 7 screens override `OnDirection` (Settings, Match, Armies, Team editor, Map list settings, MapGrid, Tactical) |
| Focus ring | MenuNav.Draw (IMGUI): Accent outline hugging the card; primary buttons get gap + off-white ring; muted when `MenuNav.Dimmed` (tactical list); green while editing | Selection marks (`Selection.Mark`) are per screen |
| Focus on open | `Kit.Push` saves the opener; each screen picks its first focus in `OnShown`/`Shown` and `MenuNav.RequestFocus` | Every screen |
| Focus on close | `Kit.Pop` restores the opener; MenuNav keeps per-scope focus memory (`scopeFocus`) when a modal opens/closes | Weapon picker `RestoreFocus`, Settings B from rows → category card |
| Input ownership | `InputScope.Root()` (modal Kit screen → its root; pause → its button column); the frame the scope changes is swallowed | Deploy keeps its own shortcuts gated by `InputScope.DeployOwnsInput`; `Kit.JustClosed` guards the pause menu |
| Key repeat | MenuNav: first repeat after 0.40 s, then every 0.11 s, D-pad or left stick (>0.5) | Tactical map cursor, wheels and text entry have their own |
| A | MenuNav: value row → edit mode; text box → activate; else click | Screens consume A in `OnInput` for their own actions (17 screens override `OnInput`) |
| B | MenuNav.Back chain: close dropdown → `Kit.Top.OnBack` → cancel game weapon selection → Options save+close → StrategyUi → pause resume → loadout hide (alive) / pause (not deployed) → main menu back → click any button labeled back/close/cancel/return | 11 screens override `OnBack` |
| LB/RB | MenuNav: `Kit.Top.OnTab`, else the game's Options tabs, else IA config, else a detected tab row | 14 screens override `OnTab`; tactical map uses LB as hold-for-wheel |
| Start / Menu | `Kit.Top.OnPrimary`; on game screens jumps to a button labeled play/deploy/continue/next/start/apply/confirm/done/ok, second press activates | 15 screens override `OnPrimary` |
| X, Y, View, R3, LT/RT | Spec table (CONTROLLER_UX_SPEC 1) | Entirely per screen (see 2.4) |
| Footer prompts | Kit footer from `Prompts()` sorted by `UiRules.Ordered`; game screens get MenuNav's IMGUI `DrawHintBar` | 21 screens build their own prompt list |
| Right stick | MenuNav scroll (vertical 1500 px/s, horizontal 1800) | Tactical owns it (cursor) |
| Keyboard/mouse | `UiInput` (device detection, key injection), `KitRightClick`, mouse hover moves focus | |

### 2.3 Focused, selected and editing states

| State | Rendering | Source |
|---|---|---|
| Focused | Accent outline ring drawn by MenuNav (IMGUI) around the card; the card itself stays its fill | `MenuNav.Draw`, spec 6.1.1 |
| Focused primary button | Charcoal gap + off-white outer ring (Accent button doesn't tint) | spec 6.1.2 |
| Confirmed selection | SelectedSurface fill + green outline + check (`Selection.Mark`) | Deploy spawn row, equipped weapon, mutators on, team picks |
| Navigation-current (tab, Settings category, open list) | Neutral `CardOn` fill; Settings categories add a 4 px **Accent bar** | `SettingsScreen.Select`, `Kit.Tab` |
| **Editing a value** | Ring drawn in **Theme.Success (green)**; footer shows only "Adjust" / "Done" | `MenuNav.Draw` (`Color c = editing ? Theme.Success ...`), seen `01@0:44`, `02@0:16`, `02@0:32` |
| Changed from default | "●" dot before the label (neutral) | `SettingsPanel.Bind` |
| Locked | Dimmed label and value + "· LOCKED" | `SettingsPanel.Bind` |
| Dimmed context (tactical list while the cursor is active) | Ring in TextDisabled | `MenuNav.Dimmed` |

Conflicts: green means both "selected/equipped" and "editing"; Accent means "focus" and also marks the current Settings category.

### 2.4 Button meanings by screen (controller)

| Screen | A | B | X | Y | View | LB / RB | LT / RT | Start | R3 / L3 |
|---|---|---|---|---|---|---|---|---|---|
| Frontend PLAY | Open | Quit (confirm) | | | Quick Play | Tabs | | | |
| Match settings | Change (edit mode) / Change map | Back | Reset row | Map ↔ settings, Settings on card | More | Tabs | | START | R3 Favorite |
| Match queue column | Select | Back | Remove | Grab/move | More | Tabs | | | |
| Armies & mutators | Edit team / pick preset | Back | Search | Sort & filter | Presets | Tabs | | Start match | |
| Team editor | Select / On-off | Done | Search (identity) / How common (weapons) | Switch team | Source (identity) / Search, sort, all at once (weapons) | Tabs | Category | | R3 how common (vehicles) |
| Map browser | Choose | Back | Search | Sort & filter | Random | Tabs | Category | SELECT MAP button | R3 Favorite |
| Settings (frontend) | Change (edit mode) / Open | Categories / Play | Reset (hold: category) | Show/Hide advanced | | Frontend tabs | | | |
| Settings (pause) | same | Categories / Pause menu | same | same | | **Categories** | | | |
| BUTTON LAYOUT | Change (edit mode on "Showing") | Categories | | Show advanced | | Category | | | |
| Pause menu | Select | Resume | | | **Settings** | | | | |
| Pause > CONTROLS | | Close | | | | Context tabs | | | |
| Pause > CAMERA | Change | Back | Reset | 1st/3rd person view | | | LT preview aim view | | |
| Deploy | Select | Back / pause | Jump to loadout | Jump to spawn list (Spec Ops: Mission) | **Presets** | Deployment ↔ Battle plan (game tabs) | Zoom | Deploy | |
| Equipment browser | Equip | Cancel | Search | Weapon pack | **Show not allowed** | Category (weapon tag) tabs | Sort | | R3 Favorite |
| Loadout presets | Apply / Save | Back | Delete | Edit | More | Filter tabs | | Save | |
| On-screen keyboard | Type | Cancel | Delete | Space | | | | Done | L3 Shift |
| Tactical map | Move here (cursor) / select | Close | Hold fire | Follow me | **Close** | LB **hold = order wheel**, RB list tab | Zoom | | R3 center |
| Gameplay (on foot) | Jump | Crouch (hold: prone) | Reload (hold: use) | Next weapon (hold: wheel) | **Map / tactical map** | LB squad (hold: wheel), RB grenade | Aim / Fire | Pause | L3 sprint, R3 kick |

View has six meanings, Y has nine, and LB/RB means frontend tabs, Settings categories, deploy tabs, filter tabs or a hold-wheel depending on screen.

### 2.5 Adjustment modes

- **All Reloaded value rows** (`KitValueRow`, Settings and Match settings) are entered with A: `SettingsPanel.Editable` is true for any row with `Change` and no `Activate`, which includes **On/Off toggles and 2-option choices**. A toggle therefore takes A → left/right → A (or B, or up/down). Decision recorded in CONTROLLER_UX_SPEC 2 (v0.63.0, "left/right must never change a value by accident").
- **Mouse:** click steps +1, right-click steps −1 (`KitRightClick`). **Keyboard:** arrows change the value directly (`SettingsPanel.Direction` returns early only for the pad). So the controller is the only device with a modal edit state.
- The **game's own sliders and number boxes** (stock Options, IA config) use the same MenuNav edit mode.
- **BUTTON LAYOUT** uses the edit mode to page between contexts ("Showing: On foot ›"), where Pause > CONTROLS uses LB/RB tabs for the same content (`01@0:24-0:44` vs `01@0:04`).
- **Direct adjustment** is technically simple: `SettingsPanel.Direction` already implements left/right stepping for keyboard; enabling it for the pad on chosen row kinds (toggles, short choices) is a policy change in one function plus prompts. The risk the edit mode was added for is accidental changes when moving sideways across a row; in the current layouts value rows are in vertical lists where left/right has no navigation target except in Match settings (left goes to the map card), which Y already covers.

### 2.6 Shoulder, D-pad and stick behavior

- D-pad and left stick are equivalent for menu navigation (stick threshold 0.5, dominant axis). Gameplay: D-pad left/right = lean on foot, previous/next seat in vehicles (`SeatStep`, host-arbitrated in co-op); D-pad up hold 0.35 s = loadout; D-pad down tap = binoculars, hold 0.3 s = prone.
- Hold thresholds differ by action: wheel 0.22 s (configurable), D-pad down 0.30 s, D-pad up 0.35 s, B for prone 0.5 s, X reset category 1.0 s, LB double-tap clears markers.
- Right stick: scroll in menus; map cursor in the tactical map; wheel selection in gameplay wheels; camera/aim in gameplay.

### 2.7 Contextual shortcuts

Implemented per screen in `OnInput` (17 screens) and in `MenuNav` for the deploy screen (X/Y jumps, View presets). The spec (CONTROLLER_UX_SPEC 1) says X = item's second action (Reset on setting rows), Y = screen action, View = More. Deviations in 2.4: View = Settings (pause), Presets (deploy), Show not allowed (equipment), Close (tactical), Random (map browser).

### 2.8 Back navigation and focus restoration

- B from a Settings row returns focus to the category card; B on a category closes (standalone) or goes to the PLAY tab (frontend).
- Kit screens restore the opener's focus on close (`Kit.Pop`); MenuNav restores per-scope focus when a modal closes over the pause menu.
- Deploy: B while alive closes the loadout; while not deployed or waiting to respawn opens the pause menu (never skips deploying). `DeployEscapePatch` handles Esc the same way.
- Weapon picker (game glue in `WeaponPicker.cs`) restores focus to the slot that opened it.
- Fallback: when focus is lost MenuNav waits 1.5 s for a requested focus, then picks the top-left item. The spec calls any observed fallback a screen bug.

### 2.9 Input consumption and repeats

- `Gamepad.Pressed` is a per-frame edge; there is **no consume/claim API**. Double handling is prevented by ordering (Kit.Top.OnInput first, `consumed` flag), by `InputScope` (one owner), by swallowing the frame a scope changes, by `Kit.JustClosed` and `SettingsTab.BlocksPauseClose` (one frame), and by `Tactical.OpenedFrame + 1` guards.
- Gameplay and menu input are separated by cursor lock (`MenuNav.MenuMode`), not by an input context stack.
- Keyboard equivalents are injected as pad buttons by `UiInput` so screens handle one path; a test fails if a screen reads those keys directly.
- Text entry (`RenameBox`) remaps X/Y/L3 to delete/space/shift.

---
## 3. Existing UI component infrastructure

### 3.1 Tokens and theme

| Piece | Where | State |
|---|---|---|
| Token file | `docs/ui-design-tokens.json` (colors, spacing, metrics, typography, opacity, motion) | Authoritative values (CLAUDE.md) |
| Generated constants | `Tokens.cs` via `tools/gen_tokens.py`; `TokenTests` checks they are in sync | 23 colors, 7 spacing steps + PageInset/ColumnGap/CardPadding/CardGap, 13 metrics, 8 type sizes, 3 opacities, 1 motion duration |
| Semantic names | `Theme.cs` (Background, Surface, Interactive, InteractiveSelected, SelectedSurface, SelectedOutline, Accent, Success, Warning, Danger, team colors...) with legacy aliases; `Theme.Tactical` sub-palette | One palette for uGUI and IMGUI |
| Ratchets | `tests/color-literals.txt` (8 files), `tests/font-literals.txt` (5 files): per-file ceilings that may only go down | Remaining literals are texture masks, reticle preview, IMGUI overlays |
| Spec | `docs/UI_DESIGN_SYSTEM.md` (rev 0.1 baseline, decisions 6.1.1 focus/selection, 6.1.2 primary focus, 8.4.1 HUD hierarchy, 8.6 frontend IA) and `docs/CONTROLLER_UX_SPEC.md` (v0.39/0.40, updated through v0.63) | The controller spec predates the co-op, camera and transitions work |

### 3.2 Reusable components

| Component | File | What it gives | Used by |
|---|---|---|---|
| `KitScreen` | Kit.cs | Full-screen or modal screen: canvas, header (title + sub), body, footer prompt bar, Push/Pop focus memory, hooks `OnDirection/OnInput/OnTab/OnBack/OnPrimary/Prompts/Tick/OnShown/OnHidden`, `OwnsRightStick` | 21 screens |
| `FrontTab` | Frontend.cs | KitScreen with the PLAY / MODS / SETTINGS tab row and `Kit.Swap` | Play, Mods, Settings |
| `Kit` helpers | Kit.cs | `Button` (Primary/Secondary styles), `MakeCard`, `Tab`, `Label/Txt`, `Img`, `Picture`, `Glyph`, `Prompt`, `VLayout`, `VScroll`, `Grid`, `Fill/Place`, `Restyle`, `SetMenuScale`, sprite helpers (`DotSprite`, `RingSprite`, `OutlineSprite`) | Everywhere in menus |
| `KitList` | Kit.cs | Virtualized/re-bound row list: rows keep identity across refreshes so focus survives | Settings, Match, queue, presets |
| `SettingsPanel` + `SettingDef` + `KitValueRow` | SettingsPanel.cs | Label/value rows, header rows, `‹ value ›` rendering, changed dot, LOCKED, reset, edit-mode contract with MenuNav | Settings, Match settings, Queue settings, Camera tune |
| Settings registry | SettingsCore.cs (pure, tested), ModSettings.cs, GameSettings.cs | One `Setting` model for Reloaded and native options: kind, range, step, format, default, reset, Where (MenuOnly), TakesEffect, Visible, Rebuilds | Settings screen |
| `ActionMenu` | Pickers.cs | Modal list of actions with a message (confirmations, More menus) | ~20 call sites |
| `RenameBox` | Pickers.cs | Modal on-screen keyboard, rules in `KeyboardModel` (tested) | Names, search, callsign, join address |
| `ModePicker`, `MapBrowser` | Pickers.cs | Mode cards; map grid browser with categories, search, sort, favorites | Match, queue, map lists |
| `MapGrid` / `MapDetails` | MapGrid.cs | Map cards, lazy thumbnails, details pane | MapBrowser |
| `EquipmentView` | EquipmentBrowser.cs | Weapon grid + tabs + details, hosted by three screens | Equipment browser, team editor WEAPONS, preset slot browser |
| `ChoiceScreen` | CoopEntry.cs | Two-card choice | Co-op entry |
| `Selection.Mark` | Selection.cs | Confirmed-selection look (fill, outline, check badge) | Deploy, picker, team editor, mutators, maps |
| `PromptModel` + `PromptView` + `Glyphs` | PromptModel.cs (pure, tested), PromptView.cs, Glyphs.cs | Prompt specs ("A", "LB RB", "hold:B", "RB\|G"), device detection (Xbox / PlayStation / keyboard), monochrome glyph art (20 Xbox + 20 PS sprites, white outline stripped), keyboard keycaps | Kit footers, HUD, IMGUI hint bars |
| `ImguiKit` | ImguiKit.cs | IMGUI `HintBar`, `FitLabel` on the same tokens | MenuNav game-screen bar, deploy footer, overlays |
| `Wheel` | Wheel.cs (IMGUI), WheelModel.cs (tested) | Radial hold-and-flick menu, one style per wheel | Weapon, seat, squad, tactical order wheels |
| `Toast` | OnFoot.cs | Transient message | Many |
| `Blackout`, `Loading`, `LoadingBand` | Blackout.cs, Loading.cs | Full-screen curtains | Transitions, loading |
| HUD pieces | Hud.cs, HudModel.cs (tested), VehicleHud.cs, Objectives.cs, Markers.cs, MapMarkers.cs, PlayerTags.cs, Reticles.cs | In-game uGUI and IMGUI overlays | Gameplay |
| `ComponentGallery` | ComponentGallery.cs (F9, `Debug.ComponentGallery`) | Dev gallery; partly redraws components rather than instantiating them (UI component library audit, 11 Dec) | Development |

### 3.3 Layout helpers and scaling

- uGUI: one `CanvasScaler` reference 1920×1080, match height, multiplied by Interface > Menu Scale (85–115%) for Kit screens only.
- IMGUI overlays scale by `Screen.height / 1080f` (13 files repeat this). `GUIUtility.RotateAroundPivot` ignores the GUI matrix scale (fixed for wheels in 0.68.12).
- Page shell: `PageInset 52`, `ColumnGap`, `CardGap 8`, `SettingsRowHeight`, `FooterHeight` tokens. Several screens still position with literal offsets (e.g. Settings: category column 300, rows inset 330, description panel 440/470, preview box rects).
- Ultra-wide and 16:10 layouts are not verified (UI-0 scaling audit, 10 Dec).

### 3.4 Interaction-state rendering

Focus ring is drawn centrally by MenuNav in IMGUI over every canvas, so it is consistent across Reloaded and game screens but cannot be masked by uGUI (MenuNav clips it to a scroll viewport by hand). Selection, changed-dot, locked and disabled looks are drawn per component (Selection.Mark, SettingsPanel.Bind). Editing reuses the focus ring in green. There is no shared enum of row/item states; each component decides from its own flags.

### 3.5 Where common interaction contracts could be set before screen redesigns

Observations only (no proposal of specific designs):

1. **Value-row contract.** `SettingsPanel`/`KitValueRow`/`MenuNav.editing` already centralize value editing. One place decides which row kinds need an edit state, what left/right does, and the edit color.
2. **Button-role table.** X/Y/View/LB-RB meanings are hard-coded in 17 `OnInput` and 21 `Prompts` overrides. A per-screen declaration (role → action → prompt) would make the spec enforceable and prompts automatic.
3. **Prompt ownership.** Kit footers, MenuNav's IMGUI hint bar, `Screens.cs` pause footer and deploy footer are four prompt producers; the pause screen shows two at once.
4. **Hold timing.** Five different hold thresholds (0.22–1.0 s) and a double-tap; one shared hold/tap helper would fix their feel and prompt text.
5. **State vocabulary.** Focus, selected, editing, current (tab/category), changed, locked and disabled are rendered by different code paths; the spec defines focus and selection only.
6. **Settings metadata.** Category, group, Advanced, MenuOnly and TakesEffect live in hand-kept sets in `ModSettings.cs`; dependencies and overlaps (1.8) have no representation, so a row can't be disabled when its parent is off.
7. **Back/focus restore.** Already central (Kit.Push/Pop, scope memory); per-screen code mostly picks the first focus.
8. **Map viewport.** The tactical, deploy and big maps all reparent the game's minimap image; markers are children of it (MapMarkers) or of a separate layer (Tactical marks). One clipping/projection contract for "things on a map" would apply everywhere.

---
## 4. Specific issues from the recorded UX review

Each item: what the recording shows, what the code does, and what drives it. No fixes are proposed here.

### 4.1 Overlapping Game, Aiming, Controls, Vehicles, HUD and Interface settings

- **Seen:** `01@0:08-1:44`. GAME holds native toggles for aim, crouch, sprint, hints and hitmarkers; CONTROLS holds Reloaded rows for the same buttons; AIMING holds stick and look rows; VEHICLES mixes control modes, markers (also used on foot) and cameras; HUD & RETICLES mixes the on-foot HUD, vehicle reticles, Spec Ops objectives, co-op markers, map markers and the death screen; INTERFACE is mostly stock-vs-Reloaded switches.
- **Why:** categories are assigned by **config section**, not by player task (`ModSettings.CategoryOf`: Controls+Rumble → CONTROLS, Look+Sticks → AIMING, Vehicles+Markers+Camera → VEHICLES, Reticles+Hud → HUD & RETICLES, Interface → INTERFACE except two music keys). Native options are assigned by the **game's Options tab** (game tab → GAME minus audio; input tab → CONTROLS > MOUSE). Sections were chosen per release as features landed; keys can't be renamed without migration (saved values and pad profiles).
- **Full list of overlaps:** 1.8.

### 4.2 Locked implementation-level settings in the ordinary Settings interface

- **Seen:** `01@0:52`, `01@0:56` (Modern Match Setup, Reloaded Frontend `· LOCKED`), `01@0:28`, `01@1:40` (Quality Level, Full Screen `· LOCKED`, "Locked: Can only be changed from the main menu.").
- **Why:** `SettingWhere.MenuOnly` keeps the row visible and dimmed in a match so the reason is discoverable (`SettingsCore.CanChange`, `SettingsPanel.Bind`), and the native rows inherit the game's own in-match restriction. The INTERFACE rows are replacement switches (1.9), so the player meets implementation choices (Rebuilt Screens, Deploy Map Layout, Reloaded Startup...) next to taste settings.

### 4.3 Low-information descriptions for native Ravenfield settings

- **Seen:** every native row's description panel reads "Ravenfield's own option." (`01@0:12`, `01@0:16`, `01@1:44`); only the footer adds "Default: …".
- **Why:** `GameSettings.Collect` sets `st.Help = "Ravenfield's own option."` for all of them. The game has no descriptions to borrow (labels are scene `Text`, no tooltip data). What each option actually does is known from the decompile (1.5): e.g. Terrain/Vegetation apply only at the next level load, Audio Mix resets the audio device, Draw Distance is 2000 vs 4000 m, Toggle Aim/Crouch/Sprint disable Reloaded's equivalents.

### 4.4 Unnecessary adjustment modes for basic controls

- **Seen:** On/Off rows and short choices need A first: `02@0:16` (Player team, green outline, footer "Done / Adjust"), `02@0:32` (Time of day), `01@0:44` (BUTTON LAYOUT "Showing").
- **Why:** `SettingsPanel.Editable` makes every `Change` row without `Activate` an edit-mode row, regardless of kind. This was a deliberate v0.63.0 decision so sideways movement never changes a value. Keyboard (arrows) and mouse (click/right-click) change values directly, so only the pad pays the extra presses. Details and feasibility of direct adjustment: 2.5.

### 4.5 The generic START action and its conditional match/queue behavior

- **Seen:** `02@0:04-0:52`. The Match screen's one primary button reads **START** with an empty queue and would read **START (N)** with N queued matches. The page subtitle explains "START plays the queue when it has matches." ARMIES & MUTATORS has its own **START MATCH**.
- **Code:** `MatchScreen.cs:250-348`: `Start()` = `Queue.Empty ? StartMatch() : StartQueue()`; label switches between "START" and "START (n)". `ArmiesScreen.OnPrimary` always calls `MatchScreen.StartMatch()` (plays the draft, never the queue). So the same Menu button does different things on two tabs of the same hub, and on MATCH it ignores the draft once anything is queued.
- **History:** Milestone 01 planned "Start Match (draft only) vs Start Queue (N)"; Nick chose one START on 9 Dec (v0.68.6, UI_DESIGN_SYSTEM 8.6). In co-op the host's START is also gated by guest readiness (`CoopEntryModel.LaunchBlock`).

### 4.6 Mixed functional categories and content-pack tabs in weapon selection

- **Seen:** `04@0:12-0:16`: tabs RECENT, ALL, GRENADES, ANTI ARMOR, EQUIPMENT, PWP, LASERLESS, VANILLA+, RESUPPLY PACK; plus a separate **Pack** filter (Y) and per-card pack captions.
- **Why:** tabs come from `WeaponManager.GetWeaponTagDictionary(slot, defaultTags, ...)` (`WeaponPicker.BuildItems`): the game's weapon **tags**, which each content pack authors. Vanilla tags describe function; many Workshop packs tag weapons with the pack name. `EquipmentQuery.Tabs` adds Favorites/Recent/All and then every tag in game order. Pack identity is separately derived from the weapon's source mod (`SourceName`). The two dimensions (function and source) are therefore mixed by data, and Reloaded has no tag classification.

### 4.7 Multiple dialogs when saving loadout presets

- **Seen:** `04@0:36-0:44`: deploy → View opens LOADOUT PRESETS (modal) → "+ Save current loadout" → NAME THIS PRESET on-screen keyboard (second modal) → back on the presets modal.
- **Code:** `PresetsScreen.SaveFlow`: `RenameBox.Show("Name this preset", suggestion…)`; on Done, if the army is known, a third modal `ActionMenu` "Optional: <name>" offers Done (all armies) / Only for <army> / Only for <army>, as its default. So saving is 2–3 stacked modals over the deploy screen. Applying a preset adds a confirmation `ActionMenu` ("Apply …?"); Edit opens `PresetEditor` → `PresetSlotBrowser` (two more screens).

### 4.8 Map markers rendering outside the tactical map viewport

- **Seen:** `05@0:16-0:22` while zoomed: the player arrow with its view cone and a blue aircraft icon draw above and to the right of the map frame, over the page background.
- **Code facts:** the tactical map borrows the game's minimap `RawImage` into `Map > Minimap Box` under a viewport with `RectMask2D` (`Tactical.cs:178-185`); Tactical's own marks are a sibling under the same viewport; `MapMarkers` puts its layer under the minimap image itself (`MapMarkers.Build`). The game draws player, squad and actor blips into separate render textures (`MinimapUi.playerBlipsImage`, `actorBlipsImage`, `sightConeMaterial`) shown by their own RawImages.
- **Likely causes, not verified in game:** (a) the blip RawImages are not children of the borrowed minimap image, so zoom moves them but the mask doesn't contain them; (b) they use a custom material (sight cone) that ignores UI rect clipping; (c) markers with their own `Canvas` escape `RectMask2D`. Needs a UnityExplorer look at the hierarchy while zoomed.

### 4.9 Radial menu readability against busy environments

- **Seen:** `05@0:32-0:40`: squad and weapon wheels over a bright sky and a vehicle; several labels in disabled grey; the title and the pointed item's description float above the ring with no backing.
- **Code:** `Wheel.cs` (IMGUI): segments are `Surface` at **80% opacity** (`SegmentAlpha 0.8`), open centre, no scene dimming; labels are up to 190 px wide on a ring band of 73 px (R 260 × (1 − 0.72)), so long labels overhang the segment onto the scene; disabled items use `TextDisabled` on the 80% segment; title/description use a 1 px shadow only. Seat wheel 220/0.72, weapon wheel 260/0.65, squad/order 260/0.72. Design rationale (boards Wheel R1-R3, 8 Dec): keep reticle and battlefield visible.

### 4.10 Tactical Map vs Deployment vs Battle Plan

| | Tactical map | Deployment (deploy screen) | Battle plan |
|---|---|---|---|
| Owner | Reloaded screen (`Tactical.cs`) replacing the game's StrategyUi | Game `LoadoutUi` deployment tab, rebuilt by `Deploy.cs`/`Screens.cs` | Game `LoadoutUi` tactics tab (restyled tab only, `Deploy.cs:327`, `ShowTacticsTab` postfix) |
| When | Alive, in play: View (or squad wheel item) | Before first deploy, after death, or Pause/D-pad-up hold to change loadout | On the deploy screen, LB/RB tab |
| Shows | Same game minimap image; objectives or squad list, details, CO-OP PLAYERS, map cursor | Loadout, minimap with lettered spawn points, spawn list, vehicles waiting | The game's strategy map with squad orders ("Always follow player") |
| Actions | Squad orders (hold LB wheel, A move here, Y follow, X hold fire), zoom | Pick loadout and spawn, presets, deploy | Game's squad commands |
| Controls | RS cursor, LS list, LT/RT zoom, B/View close | X loadout, Y spawns, View presets, Start deploy | Mouse-driven game UI; MenuNav spatial nav |

All three render the **same** `MinimapUi.minimap` image (reparented each time), so the map looks alike while purpose, input and owner differ. Battle Plan and the Tactical map both give squad orders with different UIs. A header defect is visible at `05@0:48`: the BATTLE PLAN tab label is clipped at the top-left edge ("ATTLE PLAN").

### 4.11 Duplicated controller prompts on the pause screen

- **Seen:** `01@0:00`, `05@0:04`, `05@1:08`: the sidebar footer shows A Select · B Resume · View Settings, and a second bar at the bottom centre shows A Select · B Resume · View Settings · RS Scroll.
- **Code:** two producers. `Screens.cs:174-180` builds the sidebar "Footer Prompts" (uGUI `Kit.Prompt`). `MenuNav.DrawHintBar` (IMGUI) draws the generic game-screen hint bar whenever a game screen has focus, no Kit screen is open, the pad is in use and `Interface.MenuButtonPrompts` is on; its `paused` branch adds the same Resume/Settings items. Nothing suppresses the IMGUI bar for the rebuilt pause menu.

---
## 5. Technical constraints

### 5.1 Ravenfield (game)

- **Game screens are the game's own uGUI**, scene-bound and driven by the game's scripts (`MainMenu` pages, `Options`, `InstantActionConfigMenu`, `LoadoutUi`, `IngameMenuUi`, `StrategyUi`, `MinimapUi`, `IngameUI`, `VictoryUi`). Reloaded restyles, reparents or hides them with Harmony patches and reflection on private fields. Replacing one fully is possible (frontend, tactical map, equipment browser did), but the game keeps running its logic underneath, so input must be blocked (`UiInputPatches`, `Kit.HideGameOverlays`) and state read back from it.
- **The game re-asserts some UI every frame** (e.g. `GameManager.Update` sets the game-mode canvas `enabled` each frame), so hiding uses CanvasGroup alpha rather than disabling.
- **Native options** have no descriptions, their labels and defaults are scene data (not code), they persist in PlayerPrefs (`t_`/`s_`/`d_`), and `Options.Save()` applies them all at once. Some apply only outside a match (resolution, full screen, quality) or at the next level load (terrain, vegetation); audio mix/voices reset the audio device; `Save()` also hides the Options canvas in a match. Moving or describing native options is presentation only; changing when they apply is not under Reloaded's control.
- **The minimap is one `RawImage`** (plus blip render textures drawn with `GL` and a sight-cone material) that the deploy screen, the game's big map, the tactical map and Battle Plan share by reparenting. Any map-viewport rule has to work with that single image and its blips.
- **Weapon categories are the game's tag system** (`WeaponManager.GetWeaponTagDictionary`); content packs choose tags freely. There is no separate function metadata to classify by.
- **Squad orders, seats, spawning and loadouts are game methods** (`FpsActorController.SquadOrder*`, `LoadoutUi.OnDeployClick`, `Seat`); Reloaded calls them, so UI changes must keep calling the same entry points for co-op and stock behavior to stay intact.
- **Vehicle cameras are authored per mod** (Seat cameras, third-person offsets, inconsistent bounds), which is why camera settings need per-type and per-vehicle layers.
- **Input**: the game reads SteelInput key binds; Reloaded injects pad state into SteelInput for gameplay. Steam Input is off on Nick's machines. Native toggles (aim/crouch/sprint) override Reloaded's hold/toggle rows by design.

### 5.2 Unity 2020.3 (Mono)

- **uGUI + IMGUI only** (no UI Toolkit runtime, no new Input System). Text is legacy `UnityEngine.UI.Text` (Roboto); TMP exists in the game but Reloaded doesn't use it for new UI.
- **IMGUI** (focus ring, wheels, reticles, HUD preview, BUTTON LAYOUT, hint bars) draws above every canvas, can't be masked by `RectMask2D`, and scales by hand (`Screen.height/1080`, 13 files; `GUIUtility.RotateAroundPivot` ignores GUI matrix scale).
- **`RectMask2D`** doesn't clip graphics under a nested `Canvas` or with materials lacking UI clip support.
- **CanvasScaler** reference 1920×1080 matching height: 21:9 widens and 16:10 / 4:3 narrows every Kit layout; these aspects are not verified.
- **Compiler is mcs** (C# ~7, no local functions); everything ships in one DLL with embedded assets.

### 5.3 BepInEx 5

- **ConfigFile is flat** (section, key, type, description, acceptable values). Category, group, Advanced, order, dependencies and "applies when" are Reloaded's own metadata in `ModSettings.cs`. Display names are derived from keys (`Setting.Pretty`) unless mapped.
- **Keys are the save format.** Renaming a key or section needs a migration (several exist: `Camera.Migrated`, `AdaptiveMigrated`, `TypesMigrated`), and old keys linger as orphans. The plugin GUID stays `nick.ravenfield.controller` after the rename so configs and profiles keep loading.
- **Per-controller profiles** copy almost every section, so moving a setting between sections can change whether it is per pad. Camera is excluded since CAM-3; Settings and Debug are excluded.
- **ConfigurationManager (F1)** and the cfg file expose every entry, including hidden ones; anything removed from the player UI stays reachable there.
- Plugins load in one domain; Reloaded must keep working without RavenM (reflection bridge `CoopBridge`).

### 5.4 RavenM CE (co-op)

- **Boundary (decided 10 Dec):** Reloaded owns all co-op UI; RavenM owns networking behind `CoopApi` (v11), found at runtime. RavenM's own UI is hidden (`HideRavenMUi`), its F10 dev panel kept.
- **Host-authoritative match setup:** the guest has no MATCH SETTINGS / ARMIES tabs, sees the host's match read-only, and READY resets when the host changes map/mode/team. Any change to START, queue or match settings has to keep `LaunchBlock` and `CoopMatchInfo` publishing working.
- **Local-only preferences:** camera settings and overrides, HUD, name-tag and marker settings are local and never synced. Seat stepping is host-arbitrated (`SeatStep.Request`), squad orders from the guest go through the host (COOP-04c).
- **Deploy is gated** in co-op (load barrier, Spec Ops insert READY); the deploy button label and behavior change (`READY / CANCEL READY / INSERT`), so deploy-screen redesigns must keep those states.
- **Pause in co-op:** End match as host ends it for everyone (decision 5). Whether pausing stops time during a RavenM session is **not verified** here.
- Lobby data and member data are strings; anything new the guest must see needs a CoopApi field (adds RavenM version coupling).

---

## 6. Open questions and verification gaps

1. Map-marker clipping (4.8): confirm which objects escape the mask with UnityExplorer while zoomed.
2. Sniper Sensitivity, Vehicle FOV and Allow Joystick Binds: confirm whether this game build shows them anywhere.
3. Native defaults for all rows (only four were captured from the recordings).
4. Hud.RadioScript with Radio Comms off: whether the script still replaces lines in the stock box.
5. Pause behavior during co-op sessions.
6. 16:10, 21:9 and 4:3 layouts of Settings, Match and Deploy (not checked).
7. Branch merge state: this report describes 0.74.8 from the camera branch; `main` is 0.68.9. Features from 0.69–0.74 (co-op UI, transitions, perf switches, camera settings) are not on `main` yet.
