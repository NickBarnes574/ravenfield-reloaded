# SO-05d: drone models, feed screen and FPV flight (plan, 25 Dec 2026)

Ask (Nick, 25 Dec 16:22 UTC): look at the installed "FPV Kamikaze drones" Workshop mod and bring its drone feed UI,
controls and models into our drones. One model each for FPV, bomb and recon. Bomb drone keeps its simple controls;
the FPV should be fast and nimble.
Status: **APPROVED 25 Dec 16:28 UTC** ("option A", all recommended) **with D2 dropped**: no Workshop model and no switch
for it (Nick: no dependency, must be able to live in the repo). Nick then asked whether we could build off the
Workshop models; no: they are a War Thunder rip, so a modified copy still can't go in the public repo. No suitably
licensed drone model to start from was found, so all three are our own, made in code; the Workshop drone was only a
shape reference (not copied or traced). **BUILT as 0.85.20.29** (ear2gj, on 0.85.20.28). Untested in game.

Deviations from this plan (documented):
- Low-res render-to-texture feed dropped (technically necessary): with the camera rendering into a texture every
  world marker and tag would be projected at the wrong place. The analog look is scanlines + video tears instead.
- OSD font is the game UI font (Roboto, Heading size) drawn on a fixed character grid with an outline; no new font.
- Model paint: tokens where one fits (carbon = Background, metal = Interactive, props = Surface, team light = team
  colors) plus five documented world-paint colors (olive, tan, LiPo blue, motor green, lens) in DroneMeshes.cs.
- Angle mode stick mapping: RS pitch/roll, LS X yaw, LS Y pitch (as planned); keyboard in Angle mode = W/S/A/D tilt,
  mouse yaw, Space/Ctrl climb (the Workshop KBM scheme is used for Acro).
- FPV link range doubled to 600 m (300 m is under 8 s at 40 m/s); battery 75 s.
Previews (not in-game shots): so05d-preview/models-geometry-preview.png (the exact geometry, rendered offline) and
osd-layout-mock.png (layout over one of Nick's reference shots).

## 1. What the Workshop mod actually is

Workshop 3743830702 "FPV Kamikaze drones [PG-7V, TBG-7V]", one bundle `fpv drone.rfc` (13.4 MB, Unity 2020.3.49f1),
inspected read-only from a private scratch copy (never in a repo).

- **A Ravenscript (Lua) weapon mod.** Six weapons: FPV Remote S/G (the controller you hold), FPV PG-7V and FPV TBG-7V
  (the drones, thrown/launched like a weapon), and bot versions. 13 Lua behaviours: FPVControl (flight), FPVHorizonUI,
  FPVSignal, FPVThrottleUI, HUDContent, FPVEffects (rotor spin, sound), FPVStrike (impact), BOTStrike/KVNBot (bot use).
- **Models: only one drone.** The FPV quad (meshes named `vehicle#fuse_0`, `vehicle#prop01_*`, `vehicle#engine*`,
  texture `fpv_kamikaze_drone_1_c`, object `_uav_inf_fpv_strike_drone_shop`). That naming is a War Thunder asset rip,
  which matches the 17 Dec finding (no license; the mod was removed from Steam). It has **no bomb or recon drone model**.
  ("Bomber Drones" / `WingdroneStikerSpawner` in your log is a different mod.)
- **Feed screen ("OSD").** A uGUI canvas of **pre-drawn sprites**, not live text: digit sprites N0..N9, labels
  "Acro", "LOW", "RSSI", "Power 0..90%", and fixed numbers ("24.3v", "4.05", "43.6"). Only the flight timer, signal
  (RSSI/LQ), throttle and mAh change; the voltage and amps lines are static pictures. A horizon line that rolls and
  pitches, a centre crosshair, blinking LOW BATTERY / RSSI LOW warnings, ARMED / DISARMED. Feed camera renders to a
  RenderTexture (low-res look). The horizontal glitch lines in your shots come from that.
- **Flight (FPVControl).** Real acro physics on a Rigidbody: W/S throttle (0-100 %, ramps 80 %/s), A/D yaw, mouse Y
  pitch, mouse X roll, thrust tilted 45° forward, gravity on, drag 0.8, top speed 150 km/h (42 m/s), arm/disarm on L,
  battery 5 min, signal lost at 4 km. Keyboard and mouse only: no controller support.

## 2. Can our drones load its model from your own installed copy?

**Yes, technically, for the FPV only.** When the mod is enabled the game has already loaded its weapons. At launch we
can find the weapon "FPV PG-7V" in the game's weapon list, find the drone object inside it, and copy **only its mesh
renderers** (no Lua, colliders or scripts) onto our drone. Nothing from the mod is ever copied into a repo, build or
the dist branch. If the mod isn't enabled, the copy fails, or its shader renders wrong (custom shaders can break on
native Linux; fine under Proton), we fall back to our own model. Untested until it runs in game.

Caveats: it only helps the FPV (no bomb/recon models exist there), it only works on machines with that mod, and the
model is still a ripped asset, so it should stay a personal, opt-in setting and never be the default.

## 3. Recommended design

### Models (D1)
Our own models, built in code at runtime (our work, no license questions, works for everyone, as today but far more
detailed than the current boxes): a proper low-poly mesh generator (arms, motors, props with blur discs, frame plates).
- **FPV:** 7-inch X quad, open carbon frame, battery strapped on top, camera tilted up, antenna, warhead tube slung
  underneath (like your shot).
- **Bomb:** larger X8 or hex heavy-lifter, landing legs, a drop rack underneath with the bomb visible until released.
- **Recon:** compact folded-arm quad (Mavic-like), gimbal camera under the nose, navigation lights.
Enemy drones use the same three models. Paint stays on design tokens.
Option: also use the Workshop FPV model when that mod is enabled (D2).

### Feed screen (D3)
Our own OSD in the style of your screenshots, drawn live (not pictures), for all three drones:
- flight timer, battery % and a voltage that really drops, signal RSSI + LQ that fall with distance, flight mode
  (ACRO / ANGLE / HOLD), centre crosshair, rolling and pitching horizon line, blinking LOW BATTERY / RSSI LOW, speed
  and height, bomb count (bomb), tag count (recon), impact ring kept for the bomb drone.
- Low-res analog look: the feed renders to a small RenderTexture shown with point filtering, plus glitch lines and
  static as the signal weakens (replaces today's flat static).
- Typography: white monospace characters with a dark outline. This is a documented, diegetic exception to the Kit
  styling (the feed is a camera image, not our UI); the hint bar and glyphs stay standard.

### FPV flight (D4)
A new FPV flight model of our own (not the mod's code): fast and nimble, momentum, banking, gravity.
- **Controller:** RT = throttle (analog), LS X = yaw, RS = pitch and roll, LS Y = pitch too (easier dives), RB =
  detonate, B = back, Y = self-destruct. LT stays "less height": in this model it cuts throttle sharply (air brake).
  This keeps your rule "triggers move up/down" on every drone.
- **Two modes:** Angle (default; self-levels when you let go of RS, max tilt 55°) and Acro (full rotation, no self
  level, like the mod). Toggle in the drone settings.
- Top speed about 40 m/s (mod: 42); today 28.
- Keyboard and mouse: W/S throttle, A/D yaw, mouse pitch and roll, as in the mod.
- No arm/disarm step: motors arm on launch.

### Bomb and recon (D5)
Controls unchanged (RT up, LT down, LS move, RS look, RB drop/tag, R3 zoom). They get the new models and the OSD.

## 4. Decisions for Nick

| # | Question | Recommended |
|---|---|---|
| D1 | Models | Our own code-built models for all three types (FPV, bomb, recon), used by you and the enemy |
| D2 | Workshop FPV model | Optional setting, **off by default**: use it when that mod is enabled, our model otherwise. Never shipped |
| D3 | Feed screen | Our own live OSD in that style for all three drones, low-res feed + glitch lines, monospace white text |
| D4 | FPV flight | New fast FPV flight model; RT throttle, LT air brake, RS pitch/roll, LS yaw; Angle default + Acro option |
| D5 | Bomb / recon controls | Unchanged |

## 5. Releases (one combined build, as before)
1. Models (and the optional Workshop FPV model).
2. OSD feed screen.
3. FPV flight model.
Each is labelled Implemented / Built / Untested until it runs in game. Visual acceptance as in CLAUDE.md, with
screenshots compared against your four reference shots.
