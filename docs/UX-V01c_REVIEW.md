# UX-V01c Single-player Vehicle Spawner: review

Status: **DESIGN APPROVED, FINAL VERIFICATION OPEN** (Nick, 14 Dec 20:49 UTC: architecture, Sandbox pause entry, SPAWN browser context,
placement service, native creation, neutral ownership, lifecycle tracking and the documented deviations approved; no redesign or
optimization requested). Not closed: the final verification list (section F) has no evidence yet. Stopped before V01d and any merge.

## F. Final verification (Nick's 20:49 UTC list): status

The run reported on 0.85.20.7 at 21:31 UTC left no files on the laptop: LogOutput.log, the input trace and the shot folders all
stopped at 20:21 UTC (the 0.85.20.4 retest), so no 0.85.20.7 session was recorded there. Nick (21:32 UTC): no time to re-check,
roll it into future updates. Every item below therefore stays **Untested** and is carried into the next combined test build.

| Check | Status | Aid in the build |
|---|---|---|
| Final interface at 1920x1080 + 1280x800; confirmation layering fix; disabled pause entry | Untested (fix built 0.85.20.3) | Shift+F6 with the spawner open |
| Browsing, cancelling, confirmations create no vehicles | Untested in game (by construction: no code path spawns outside SPAWN) | Spawner tour writes a no-spawn check |
| Preview rig: no vehicle registration, scripts, audio or physics | Code guard 0.85.20.5 (copy only activated when nothing but Transform/MeshFilter/MeshRenderer/SkinnedMeshRenderer is left); 0 component errors on 0.85.20.4 | Tour writes a rig report |
| Ten-total limit in gameplay | Unit tests only | Ctrl+Shift+F6 with the spawner open (explicit: spawns official jeeps until refused) |
| Boat on a map with boat spawners | Untested | |
| Helicopter + aircraft smoke on the final combined build | Verified on 0.85.20.2 only | |
| Match end + restart ledger reset | Untested | `[Spawner] reset` log line |
| Alongside Workshop Vehicle & Turret Spawner mutator | Untested (mutator loaded, not used) | |
| Indoor, obstructed, unusual terrain | Wall/crowd reason confirmed by Nick on 0.85.20.4; indoor/steep untested | |
| Army editor + equipment browser regression | Untested on 0.85.20.x | |
| Co-op restriction, host + guest | Untested (desktop not mounted) | |

### 185/194 probe count

The 0.85.20.2 probe enumerated all 194 installed vehicles **including turret-slot prefabs**, which were then wrongly planned as
ground vehicles because their `Vehicle.isTurret` was off (the browser already refused them). From 0.85.20.3 the turret slot decides
(turrets are counted and refused); the probe now prints a summary of every not-placeable reason.

### Checkpoint and relationship to other work

| Build | Contents | Role |
|---|---|---|
| V01c code 0.85.20.5 (`claude/project-thread-134vyk`) | V01b 0.85.0.106 + UX-05b checkpoint e76100e + V01c | **What V01c acceptance covers** |
| 0.85.20.4 (sha1 c71a9556) | UX-05c 0.85.1.3 d475bf5 + camera aim angle c4bf2f7 + V01c 0.85.20.3 | last build with in-game V01c evidence |
| 0.85.20.7 (sha1 b0d12173, local v01c-test-2 f61292d) | UX-05c 0.85.1.5 83807b8 + c4bf2f7 + V01c 0.85.20.5 | installed 21:00 UTC; no recorded session |
| 0.85.20.8 (sha1 c6d183d3, local v01c-test-3 14ba99e) | 0.85.20.7 + SO-01a probe a1af0f5 (SO01_PROBE=1) | next test build |

The UX-05c radial work and the camera aim angle (c4bf2f7, thread "Add third-person zoom angle") only ride in the combined test
builds so Nick can test everything in one session; **they are not accepted through V01c** and keep their own reviews. The SO-01a
probe is developer-only and read-only.

## 1. Build, commit, rollback

| What | Value |
|---|---|
| V01c code (branch `claude/project-thread-134vyk`) | 0.85.20.3 = `d0cf2f2` (on 0.85.20.1 `a2e5835`, base `7c8a1c0` = V01b 0.85.0.106 + UX-05b checkpoint e76100e) |
| Tested build (installed on laptop, sha verified 20:08 UTC) | **0.85.20.4** = local branch `v01c-test` `8df982c`: UX-05c 0.85.1.3 `d475bf5` + camera aim angle `c4bf2f7` + V01c. dll sha1 `c71a9556`, `builds/0.85.20.4-combined/` |
| Earlier test build | 0.85.20.2 (`bf36333`, sha1 `8cc22448`), Nick's first run 19:57 UTC |
| Rollback | V01b checkpoint 0.85.0.107 (`builds/checkpoint-v01b-0.85.0.107/`, code tag `checkpoint-v01b-0.85.0.106`) |
| Tests | `./tests/run.sh` ALL PASSED (VehicleSpawn 63 checks, Pause extras, VehicleQuery 53, TapHold 49, ...) |

The combined base depends on the UX-05c checkpoint. The UX-05 thread says it will be 0.85.1.3 = `d475bf5` if Nick accepts UX-05c, which is the base used here.

## 2. Implementation summary

- **Rules (pure, tested):** `VehicleSpawnModel`. It covers availability (in a match, not co-op, Battle, alive, on foot) and the kind of vehicle (ground, helicopter, plane, boat, turret). It sets the limits: at most 3 living never-entered vehicles and at most 10 living spawner vehicles. It also holds the slope and water limits, the candidate rings (front first), the placement words and the reasons.
- **Game work:** `SandboxSpawner`.
  - Plans a placement, then checks it again at the moment of spawning.
  - Probes each spot: 5 ground rays, slope, water depth, a room box, soldiers and vehicles, sky clearance for helicopters, and line of sight.
  - Puts planes at friendly airfield spawners and boats at boat spawners.
  - Creates the vehicle the game's own way (`Instantiate(prefab)`; it registers itself) and settles it on the ground.
  - Keeps a ledger of spawned vehicles (entered / removed by the game) and resets it on scene change.
  - Logs `[Spawner]` lines.
- **UI:**
  - Pause menu: SANDBOX › VEHICLE SPAWNER, through the PauseModel extra-section hook agreed with UX-05. It sits after RESTART/END and before QUIT. When unavailable it is greyed out and the caption gives the reason.
  - Browser: the accepted vehicle browser in a SPAWN context. Spawn replaces assign. Turrets and locked vehicles are dimmed with a reason. The facts panel shows the planned location.
  - `SpawnConfirmDialog` shows art, location + distance, validity or the blocking reason, "Neutral until someone gets in", "Empty: no crew", the limits, and CANCEL / SPAWN.
  - In-match art: `MatchPreviewRig` (the menu preview rig doesn't exist in a match).
- **Fixes in 0.85.20.3/4 (from the 0.85.20.2 run):**
  - The confirmation brought the pause panel back over the browser. Fixed with `Kit.AnyFullScreenOpen`.
  - The disabled pause entry was unreadable light grey. It now uses `InteractiveDisabled`.
  - The art rig logged ~9,000 "Can't remove X because Y depends on it" errors. It now strips components dependents-first.
  - Turret-slot prefabs without `isTurret` were planned as ground vehicles. They are now the Turret kind, and the row reason is shorter ("Turrets not supported").

### Deviations (documented)

1. Our spawns don't fire the map spawner's `onVehicleSpawn` event and don't call `SetSpawner`: we didn't spawn from a map spawner. Scripts that hook that event won't see these vehicles.
2. The room check uses the ground layer (mask 1) plus the game's own vehicle/actor sphere check (`SpawnIsBlocked` mask 5376). It is not every layer.
3. In-match art comes from a stripped copy rendered on layer 30, because the menu preview rig doesn't exist in a match.
4. Turrets are unsupported, as briefed. Locked (secret) vehicles stay locked.
5. Spawning happens while paused, and physics settles the vehicle when the game resumes.

## 3. Automated tests

`tests/VehicleSpawnTests.cs` has 63 checks. They cover availability reasons in order, limits (3 unused / 10 total), kind detection, candidate rings and order, slope/water/room/actor judging, picking a site (friendly + nearest), and the direction and distance words. `tests/PauseTests.cs` covers the SANDBOX extra section's order and caption. All pass.

## 4-5. Screenshots and glyphs

These come from the 0.85.20.2 spawner tour (Shift+F6 with the spawner open; it spawns nothing), at 1920×1080 and 1280×800:

- pause entry / greyed out (seated, mode);
- browser all / helicopters / turrets restricted / empty search;
- the Xbox, PS4 and PC glyph sets on the browser and the confirmation;
- confirm ground / heli / plane / boat / blocked fixture.

Files are in `docs/ux/UX-V01/run-0.85.20.2/`. The two fixed visual bugs show in those shots. **No 0.85.20.4 tour was captured**, so the fixed look has not been seen in a screenshot.

## 6. Spawning examples (manual, laptop, Border Highlands)

| Kind | Build | Result |
|---|---|---|
| Plane (P996 Lazer) | 0.85.20.2 | Your team's airfield at C, 33 m (airfield spawner 22); entered; removed by the game 132 s later |
| Helicopter (Gunship ADF) | 0.85.20.2 | In front of you, 19 m; entered and flown |
| Ground: Tank, MBT_Blue, MBT_Red, Tank, Jeep MG | 0.85.20.4 | 8-10 m, front/left/right; entered |
| Ground, nearby spots taken: M1 GR (Workshop) | 0.85.20.4 | Behind you, 33 m |
| Huge: Ratte (38.9 m long) | 0.85.20.4 | In front of you, 27 m; entered and driven |
| Boat | both | Not possible on this map: "This map has no boat spawn" (truthful, nothing created). **Not verified on a map with boat spawns.** |

Probe on Border Highlands (0.85.20.2): 185 of 194 vehicles placeable. The other 9 are boats. Planning takes 0.1-0.2 ms for nearby spots and 13-21 ms for site searches. Browser open: 77-110 ms warm.

## 7. Blocked and unsupported

- Seated: greyed out, "SANDBOX · LEAVE YOUR VEHICLE FIRST" (tour shot; Nick confirmed it in game on 0.85.20.4).
- Unsupported mode: fixture shot.
- Turrets: "Turrets not supported".
- Blocked spot: the fixture shot shows "No clear spot near you: soldiers or vehicles are in the way" and "Nothing will be created". Nick confirmed he got a reason in game on 0.85.20.4.
- Co-op: unavailable by rule (tested only by unit tests and the code path, not in a co-op session).

## 8. Repeats, limits, cleanup

- **Repeats and the unused limit:** Tank, MBT_Blue and MBT_Red brought the count to 3 unused. Nick confirmed the 4th was refused. After he entered MBT_Red, the next spawn worked (M1 GR, unused 3/3, total 4/10).
- **Cleanup:** the game removed entered-then-abandoned vehicles normally after 114-477 s, and the ledger count dropped to match. Nothing occupied was removed by us.
- **Match-end reset:** the code resets on scene load (`[Spawner] reset (scene ...)`). **Not seen in a log yet:** Nick's 0.85.20.4 log ends mid-match.
- **The 10-total limit:** covered by unit tests only. The highest total reached in game was 5.

## 9. Workshop vehicles

- Spawned and entered: MBT_Blue and MBT_Red (Vanilla+), M1 GR (M1 Abrams pack).
- Probed OK: all 185 non-boat vehicles, including Kestrel, Vietnam and LETMS packs.
- Workshop "[EA38+] Vehicle & Turret Spawner" mutator: it is installed and loaded in both runs. No conflict was seen, but it wasn't exercised side by side.
- No claim of universal Workshop compatibility.

## 10. Regressions

- No `Can't remove` errors on 0.85.20.4 (0 lines; ~9,000 on 0.85.20.2).
- Other errors in both logs are the game's or Workshop's own: `Seat.Awake` NRE on weapon spawn, `Destructible.Die` NRE, Lua FRBipod.
- Army config is untouched by the spawner (the SPAWN context has no assign path; footnote "Spawning never changes your army").
- The equipment browser opened normally.
- The UX-05 Shift+F6 tour ran in the same build (its own review covers input).
- Deploy and respawn worked during the runs.
- A separate army-editor regression pass on 0.85.20.4 was **not run**.

## Open items

1. 0.85.20.4 screenshots (one Shift+F6 with the spawner open).
2. Match-end reset seen in a log.
3. A boat on a map with boat spawns.
4. Running alongside the Workshop spawner mutator.
5. The 10-total limit in game.
6. Co-op stays disabled (V01d needs separate approval).
