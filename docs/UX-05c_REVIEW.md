# UX-05c Radial menus: review

Status: **design approved by Nick 14 Dec 20:49 UTC**; refinements in **0.85.1.5** (`83807b8`) are Built but **Untested in game**.
Final acceptance waits for the carried-forward checks in section 0. Stop before UX-05d.

## 0. Update 14 Dec (0.85.1.5)

Nick's 20:49 UTC review approved the design (orange fill, open centre, role seat labels, shared Wheel, fixed squad
slots, input lock, pick distance, hysteresis) and asked for minor refinements plus in-game checks.

| | |
|---|---|
| Build | **0.85.1.5**, commit `83807b8` on `claude/project-thread-xli58f`, dll sha1 `929cc2dae4c054b2ec7deda1be320d72bd165818` (`builds/0.85.1.5/`). Candidate UX-05c checkpoint (wheels only) |
| Changes | weapon art cropped to the picture and drawn 44 px tall (was 30); disabled labels/icons/locks in TextSecondary (was TextDisabled); squad "Map" renamed "Full map" ("Close full map"); Start cancels an open wheel and still opens Pause; death, leaving/losing the vehicle or another vehicle cancels an open wheel (`WheelContext`/`CancelWheel`; before, a seat wheel could stay open after an ejection); trace now says `cancel (disabled <slot>)` and logs the pick distance on open |
| Combined builds | 0.85.20.7 (UX-V01 thread) = `83807b8` + camera aim angle `c4bf2f7` + UX-V01c; installed on the laptop 14 Dec 20:59 UTC. The laptop log/trace show **no game session after that install** (last session 0.85.20.4, ended 20:21 UTC, no wheel opened), so nothing in 0.85.1.5 is verified yet |
| Camera aim angle | `c4bf2f7` (thread "Add third-person zoom angle for vehicles", Settings > Camera > Advanced aim camera > Aim angle, default 0 = no change) rides in the combined builds only. It is **not part of UX-05c** and not accepted through it |
| Log errors | The 9,120 errors in the 0.85.20.2 log ("Can't remove CanvasRenderer/Canvas/Camera/AudioSource/Rigidbody because X depends on it") come from the UX-V01c in-match vehicle preview rig (`VehicleSource.Render` stripped components of an inactive prefab copy in arbitrary order). They sit next to the spawner browser/tour only and appear in none of the UX-05-only runs (0.85.0, 0.85.0.1, 0.85.1.0, 0.85.1.4: 0). Fixed by UX-V01 in `d0cf2f2` (0.85.20.3); Nick's 0.85.20.4 log has 0. Remaining errors are the game's/Workshop's (Seat.Awake NRE, particle sub-mesh, Lua) |

**Carried forward (Untested, Nick 14 Dec 21:32 UTC: "roll it into the future updates")** — run on the next combined build:
1. No squad: open the squad wheel, point at a locked slot, release (trace: `cancel (disabled …)`).
2. Hold RT, open the weapon wheel, release the wheel, keep holding RT: no fire; same with LT: no aim.
3. Open a wheel, press Start: wheel closes (trace `cancel … (Start)`), Pause opens.
4. Seat wheel open, then exit with X or have the vehicle destroyed: wheel closes without a pick (trace `cancel … (context …)`).
5. Pick distance 0.3 / 0.8 / 0.5 (trace `pick distance` on open), selection stable near slot boundaries.
6. Multi-seat vehicle with an AI in a seat: seat wheel roles and occupied/locked seats.
7. Shift+F6 for 1080 + 800 shots of the refined wheels.
Run 0.85.20.9 (14 Dec 21:45-22:07 UTC, combined build on `83807b8`; trace/log `docs/ux/UX-05/run-0.85.20.9/`): two live
squad wheel picks with a real squad (`-> Follow me`, `-> Go here`, pick distance 0.50 logged), tactical close consumed;
no Reloaded errors (NREs are the game's Seat.Awake / AiActorController). Checks 1-7 still not exercised (no disabled
release, Start-with-wheel, context cancel, other pick distances, seat wheel or Shift+F6 in this run).
Co-op (host + guest) when the desktop is available, else documented for UX-05h pending Nick's approval.
Carried to UX-05e as planned: tactical wheel positioning near map edges, no-squad order restrictions, tactical map prompts.

Labels follow CLAUDE.md (Implemented / Built / Manually verified in game / Automated-test verified / Untested).

## 1. Build, commit, rollback

| | |
|---|---|
| Proposed checkpoint | **0.85.1.3**, commit `d475bf5` on `claude/project-thread-xli58f` |
| DLL | sha1 `2231bf5fad0291073b71cc1f7a06d576d0eb158a`, `builds/0.85.1.3/` |
| Builds Nick ran | 0.85.1.0 (`5aafa43`, input checks), 0.85.1.1 (`f8818f2`, tour), 0.85.1.4 (= 0.85.1.3 + camera aim angle `c4bf2f7`, local test branch, sha1 `8daffc61`), **0.85.20.2** combined (= `d475bf5` + `c4bf2f7` + UX-V01c, UX-V01 thread, sha1 `8cc22448`; final tour shots below) |
| History | 0.85.1.0 input lock, cancel, slots, roles, icons, art, wall-clock holds; 0.85.1.1 solid Accent fill + dark text, labels sized per slot, thicker rings; 0.85.1.2 tactical order wheel 190 px, caption under the ring, tour highlights only usable slots; 0.85.1.3 weapon pictures without black boxes |
| Basis / rollback | UX-05b checkpoint 0.85.0.2 (`e76100e`, `builds/checkpoint-0.85.0.2/`) → 0.84.1 → 0.83.10 → 0.82.22 → main `25c0d93` |
| Tests | `./tests/run.sh` ALL PASSED (Wheel 87 checks: hysteresis, dead zone clamp, seat order/labels/icons, WheelLabel, LabelWidth, SplitLabel, KeyAlpha; settings fixtures +1 key) |
| Not merged | No PR. Desktop not updated (BazziteShare mount down). Co-op not run |

## 2. What changed (Implemented, Built)

- **Input lock while a wheel is open** (`Plugin.RadialLock`): B cancels (no crouch, no flares) and is consumed with the wheel button; every other held pad button (A, X, Y, LB, RB, L3, R3, D-pad, View) is consumed until released; RT/LT stay locked until released and pressed again, so nothing fires or aims on close (`Plugin.FireLocked` also guards the grenade/binocular slots). Start is not locked.
- **Selection rules** (`WheelModel`): centre release cancels; pointing at a disabled slot shows its reason and outlines it but never selects it, so releasing there cancels; 8° hysteresis at slot edges; pick distance is a setting (Controls > Wheel pick distance, 0.3-0.8, default 0.5).
- **Fixed slots**: squad wheel always Go / Follow / Recruit / Hold fire / Vehicle / Map / Tactical map; unavailable ones stay in place, disabled with a lock and reason ("no squad", "you're on foot").
- **Seat roles**: driver or pilot first, then gunners, then passengers; labels by role, numbered only when repeated; the game's seat name stays in the description; role icons.
- **Icons and art**: 10 new Lucide icons (flag, compass, plane, steering-wheel, crosshair, user, user-plus, hand, car, map-pin; ASSET_CREDITS updated, 49 total); the weapon wheel shows the game's weapon picture with its black background keyed out (`WheelArt`, cached per picture, wheel only).
- **Look** (Nick 14 Dec): chosen slot = solid Accent fill with dark OnAccent text; labels sized per slot (one line, else two balanced lines, else ellipsis); thicker rings (squad 290, seats 270, weapons 310, tactical order wheel 190 px outer at 1080p); caption + description under the ring.
- **Holds on the real clock**: crouch/prone, X, D-pad, View and wheel holds use `realtimeSinceStartup` (UX-05b found summed frame time running at about half speed).

## 3. Verification

| Check | Status | Evidence |
|---|---|---|
| B cancels a wheel; B and wheel button releases swallowed; no crouch | Manually verified (0.85.1.0) | `[wheel] cancel Weapons (B)`, `up B … (consumed, swallowed)`, `up Y … (consumed, swallowed)` |
| A / X while a wheel is open do nothing | Manually verified (0.85.1.0) | `up A … (consumed, swallowed)`, `up X … (consumed, swallowed)` |
| RT held through open/close: no fire until re-press | Manually verified by Nick (no complaint); trace shows RT edges only | run-0.85.1.0 |
| Centre release cancels (many times) | Manually verified | `release … -> cancel (centre)` |
| Seat wheel picks real seats by role (Attack Helicopter: Gunner, Pilot) | Manually verified | `release Seats · Attack Helicopter -> Gunner / Pilot` |
| Hold timing on the real clock | Manually verified | rt and frame clock agree in all runs (dt ~17 ms at 60 fps); no half-speed holds |
| Labels fit, Accent fill + dark text, no black boxes, 2/4/7 seat fixtures, tactical order wheel readable | Manually verified (screenshots 0.85.20.2, 1080 + 800) | shots/1920x1080, shots/1280x800 |
| Xbox / PS4 / PC glyphs on the squad wheel | Captured | glyphs-*-wheel-squad |
| No Reloaded errors | Verified (logs 0.85.1.0, 0.85.1.4, 0.85.20.2) | errors are game/Workshop only (Lua scripts, particle meshes) |
| Disabled hover + release cancels | Automated-test verified (`Select` -1); not separately traced in game | WheelTests |
| Boundary flicker (hysteresis) | Automated-test verified; not reported in game | WheelTests |
| Pick distance setting | Built; Untested in game | |
| Co-op, desktop | Untested | mount down |

## 4. Deviations and notes

- Chosen slot is a solid Accent fill with dark text (Nick 14 Dec), not the outline of board Wheel R1 or the Kit focus ring. Gameplay wheels and the tactical order wheel only.
- Caption and description sit under the ring (above it covered the objective banner once the rings got thicker).
- Seat fixtures in the tour have role labels but no icons (fixtures only; real seats have icons).
- Very dark parts of a weapon picture can turn see-through with the background key (none seen in the shots).
- Left for UX-05e: tactical order wheel can sit away from a target near the map edge (it is pushed inside the map); tactical footer shows keyboard keys after mouse use; blocking orders with no squad.

## 5. Contents of the zip

This doc, `shots/1920x1080` and `shots/1280x800` from the 0.85.20.2 tour (wheels, tactical, HUD, death card, glyph sets), plus 0.85.1.0 shots for before/after, the input traces and logs of runs 0.85.1.0, 0.85.1.4 and 0.85.20.2.
