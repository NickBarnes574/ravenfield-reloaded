# UX-04 Deployment refinement: review pack (build 0.82.22)

Status: **ACCEPTED by Nick, 13 Dec 2026 13:24 UTC.** All ten deployment verification tests passed on his machines; he formally approved the deployment pilot. Stable checkpoint: 0.82.22 (`ab3aca9` on `claude/project-thread-2jbwut`, test build dll sha1 `599b3b8a`, copy in the project folder `builds/checkpoint-0.82.22/`). Next: UX-04c Loadout Editor & Equipment Browser (0.83.x).

Source brief: `Reloaded_Deployment_Proposal.zip` (13 Dec 04:21 UTC), copied to `docs/ux/UX-04/deployment-proposal/`.
Its job was to refine the deployment screen, not rebuild it. The proposal's acceptance matrix (DEP, VEH, CAM, PRE, UI, REG)
is answered in section 4.

## 1. Build and evidence

| Item | Value |
|---|---|
| Reviewed build | 0.82.22, branch `claude/project-thread-2jbwut` at `ab3aca9` (26 commits on `main` 25c0d93 = 0.81.4) |
| Installed DLL | local test merge `testbuild-0822` (branch + Kabar `[Fire]` logging 6a3682c), sha1 `599b3b8a0181e7c3b8c78f8bdefc37974c66d72e`, same file on laptop and desktop |
| Automated tests | `CORE=… ./tests/run.sh`: **ALL PASSED**, 45 suites, 5,859 checks (Deploy 102, Preset, MapMarker, Kit, Settings suites included) |
| Capture tour | Shift+F6 on the deploy screen, 13 Dec 13:10 UTC, laptop: 36 shots, 18 at 1920×1080 and 18 at 1280×800, log clean (no Reloaded warnings or exceptions) |
| Before | 0.82.0 baseline tour (12 Dec, `shots/0.82.0-baseline/`) |
| After | `shots/0.82.22/` (this zip) |

Evidence labels used below: **Automated** (pure tests), **Captured** (tour screenshot from this build, checked by me),
**User-reported** (Nick in game during this session, on the build named), **Journey** (Nick's input log), **Untested**.

## 2. What changed (0.82.7 → 0.82.22)

| Area | Change | Files |
|---|---|---|
| Loadout strip | One preset card filling the selector block. LB/RB glyphs sit in its top corners. The icon and the name have fixed places, the name is centred in its column, and "1 / 2" is centred at the bottom. Slot cards show label, image and item name; empty slots read EMPTY. | DeployPresets.cs, Deploy.cs, LoadoutPresets.cs |
| Spawn list | 3-row viewport with chevrons, a proportional thumb and "N more". Taller rows (64 px). Check mark on the selected row, white focus ring. | DeploySpawnPanel.cs, DeployModel.cs (ListView) |
| Selected spawn | Name and status, a full-width still preview, vehicle category tiles with counts and "+N TYPES". | DeploySpawnPanel.cs, DeployModel.cs (VehicleSummary, TacticalIcons) |
| Preview | One still picture per friendly point, rendered once (one per frame) when deploy opens. No live feed, no LIVE label. Dark inner ring and light outer ring. | DeployPreview.cs |
| Map | Blurred, dimmed copy of the map behind it. 4 px dark ring on the map's edge. BATTLEFIELD chip and EAGLE / NEUTRAL / RAVEN legend chip on an overlay above the zoomed map. No name text next to markers. Reloaded soldier dots and vehicle icons (APC, transport heli, bomber, attack boat added). | Deploy.cs, MapMarkers.cs, MapMarkerModel.cs |
| Deploy button | Fill in team color (Eagle #5B9AF5, Raven #E45454), dark label, white glyph. Disabled look and refusal when no point is deployable. | Deploy.cs |
| Focus | White focus outline on deploy only (Nick's decision). Y always lands on the preset card. Deploy reopens on the point you last deployed at, or on the nearest available point if it was lost. | MenuNav.cs, Deploy.cs, DeployModel.cs |
| Layout | Deploy canvas scales with screen height (1920×1080 reference). The game's 16:9 "Screen Fitter" is switched off while deploying, so 16:10 fills the screen. Both are restored on exit. | Deploy.cs |
| Presets | Optional cosmetic icon (`icon=` line), 16 loadout icons, CHOOSE ICON picker in the editor and in the manager's More menu. | PresetIconPicker.cs, PresetEditor.cs, PresetsScreen.cs, LoadoutPresets.cs |
| Fixes | TacticsPoint.UpdateColor null graphic after the Battle Plan tab was removed. A spawn row name that drew nothing (Truncate on a rect shorter than one line). | DeployPatches, Deploy.cs |
| Tour | States: scroll top/middle/bottom, empty, vehicle overflow, Eagle, Raven, loadout region, icon picker. **Xbox, PS4 and PC glyph shots of the deploy page at every resolution** (Nick's standing rule). Display-only fixtures, nothing saved, spawn and resolution restored. | DeployTour.cs, DeploySpawnPanel.cs |

Assets: `assets/icons/loadout/*.png` (16) and `assets/icons/vehicle/*.png` (8), recolored from Nick's proposal icons. Sources are in
`assets/icons/src-reloaded/`, with a row in `docs/design/ASSET_CREDITS.md`.

## 3. Game API mapping

| Shown | Read from |
|---|---|
| Spawn rows, owner, front line, contested | `MinimapUi.minimapSpawnPointButton`, `SpawnPoint.owner`, `SpawnModel` facts |
| Selected / default point | `MinimapUi.selectedSpawnPoint`; default = first front-line friendly (native) |
| Vehicles per point | `VehicleSpawner` per point: `lastSpawnedVehicle` alive and `!lastSpawnedVehicleHasBeenUsed`, 11 `VehicleSpawnType` values mapped to 7 categories + other |
| Score bars / numbers | game mode short score (tickets); bar = current vs best seen this match |
| Timer | `PauseFacts.Seconds` = time played, labelled ELAPSED |
| Soldier dots | `ActorManager.actorData` (visibleOnMinimap, team, position, not dead, not on the player squad, not seated) |
| Deploy | native `LoadoutUi.OnDeployClick` (wave timing, Spec Ops READY and alive respawn confirm unchanged) |

## 4. Acceptance matrix

| ID | Result | Evidence | Notes |
|---|---|---|---|
| DEP-01  0/1/2/3/4/10+ points | Partly verified | Captured: 0 (empty), 2 (Mountain Range), 6 (list fixture) | Panel bounds and the deploy button stay fixed in all three. 1, 3, 4 and 10+ real points not seen; ListView covers them in Automated tests. |
| DEP-02 scroll top/middle/bottom | Verified | Captured both resolutions | Chevrons, thumb, "N more" and the focused row stay visible. Rows are the only focus stops. |
| DEP-03 capture / loss during navigation | Implemented, Untested in game | Automated (InitialRow: lost → nearest available, left-over selection) | 0.82.12 change came from Nick's report on 0.82.11. He hasn't confirmed it yet. |
| DEP-04 map/list sync, overlap, zoom | Partly verified | Captured zoom; User-reported (0.82.11 zoom, chip) | Overlapping F/G markers on Mountain Range stay readable. X cycling is in the journey log, not captured. |
| DEP-05 A, LB/RB, Y, X, View, B | Verified by journey | Journey 0.82.10: A deploy, RB/LB apply, Y → slot, B → list | Y now lands on the preset card (0.82.16, User-reported request, not re-confirmed). |
| DEP-06 return from editor and respawn | Partly verified | Journey: B from the strip returned to G | Respawn restore = DEP-03 (Untested). |
| DEP-07 Eagle/Raven, ready/unavailable | Verified | Captured Eagle, Raven, empty (disabled "NO SPAWN AVAILABLE") | Cooldown doesn't exist natively (deploys go by wave). |
| DEP-08 slots, empty, long names | Partly verified | Captured six slots, "SQUAD LEADER KIT" fits | EMPTY slot and multi-slot items not captured. |
| DEP-09 resolutions | Partly verified | Captured 1920×1080 and 1280×800 (fixed in 0.82.22) | 720p, 1440p, 4K and ultrawide Untested. The canvas scales with height, so 21:9 gets a wider map panel; not checked. |
| DEP-10 match modes | Partly verified | Battle only | ELAPSED replaces REMAINING (Battle has no limit). Spec Ops keeps its briefing panel; not captured this round. |
| VEH-01 0/1/5/6+/unknown | Verified | Automated (Summarize); Captured 0, 2, overflow (9 total, "+3 TYPES") | |
| VEH-02 state changes | Implemented, Untested | | Tiles refresh 4×/s from spawner state. |
| CAM-01 rapid switching | Partly verified | Captured; User-reported 0.82.10 "looks much better" | Pictures are per point, so a switch shows that point's picture immediately. No LIVE label. |
| CAM-02 disabled / failure | Partly verified | Captured placeholder "PREVIEW UNAVAILABLE" (empty state) | Setting off and render failure not exercised. |
| CAM-03 lifecycle | Implemented, Untested | | One camera, released with all pictures on deploy reset. Repeated deploy/death not measured. |
| CAM-04 performance | Measured (CPU only) | Log 0.82.8: live render 13–15 ms CPU per frame. Log 0.82.22: 7 stills in 67 ms total (9.6 ms avg, one per frame, at deploy open), then zero per frame | Live feed dropped for this reason (and Nick asked for a still). FPS and memory not recorded. |
| PRE-01 name + icon | Partly verified | Captured editor ICON row and picker; Automated (icon round trip) | Save/cancel writes not exercised in game. |
| PRE-02 unknown icon, restart | Implemented | Automated (unknown id kept as written, Custom shown) | Restart persistence Untested. |
| PRE-03 preset cycling, team | Partly verified | Journey: LB/RB applied, spawn focus kept G | Team switch Untested. |
| UI-01 mouse/pad, glyphs | Verified | Captured Xbox, PS4, PC glyph sets both resolutions; Journey mouse clicks | Deploy button shows A / Cross / Enter correctly. |
| REG-01 regression | Automated only | 5,859 checks pass | No in-game regression pass of UX-03 screens, HUD or firing this round. See limitation 3. |

## 5. Deviations (intentional)

1. White focus outline on the deploy screen only; orange Kit 2.0 ring everywhere else (Nick, 13 Dec 04:26).
2. Timer shows ELAPSED, not REMAINING: Battle has no time limit, so a countdown would be invented.
3. LT/RT zoom removed. Zoom = RS / R3 / wheel / + −.
4. Still pictures instead of a live spawn camera (13–15 ms CPU per frame measured; Nick asked for a snapshot).
5. Y goes to the loadout strip (preset card first), not a separate editor.
6. Respawning while alive uses the same team-colored button.
7. Tour fixtures (extra rows, empty list, vehicle overflow, team colors) are display-only and never deployable.
8. No name labels on the map (Nick: hard to read, the list has them).
9. No borders on the strip cards (Nick: distracting). Map and preview keep theirs.

## 6. Limitations and open items

1. The setting is still labelled "Live spawn camera" though it now controls the still picture. Rename to "Spawn point picture" next build.
2. Soldier dots and the hidden vanilla blips apply wherever Reloaded map markers are on (minimap and tactical map too), not only on deploy. Worth a look in a match.
3. No in-game regression pass this round for UX-03 screens, HUD compass and HQ radio, or firing. The Kabar `[Fire]` logging is in the build; the rejected sprint change is not.
4. Preset icons are stored in each preset file (`icon=`). Older Reloaded builds ignore the line.
5. Co-op not exercised on the new deploy screen (both machines run the same DLL).

## 7. Shots in this zip

`0.82.22/1920x1080/` and `0.82.22/1280x800/`: deploy, the Xbox / PS4 / PC glyph sets, map zoom, scroll top / middle / bottom, empty,
vehicle overflow, Eagle, Raven, loadout region, primary and gear pickers, preset manager, preset editor, icon picker.
`0.82.0-baseline/`: the before shots from the same tour on 0.82.0.

## 8. Acceptance (13 Dec 2026)

Nick ran the ten deployment verification tests on 0.82.22 and reported all passed (user-reported, manual). He formally approved the
deployment pilot. Items in section 4 marked partial or untested are covered by his pass where his tests exercised them; the open items
in section 6 carry forward:

| Item | Carried to |
|---|---|
| Rename "Live spawn camera" setting to "Spawn point picture" | next UX-04c build |
| Soldier dots replace vanilla blips on every Reloaded minimap | watch in UX-04c play; UX-05 gameplay icons |
| Resolutions beyond 1080p / 1280x800 | UX-07 hardware and resolution validation |
| Preview FPS / memory numbers | UX-07 |
| Co-op on the new deploy screen | UX-04 final validation before merge |

The accepted deployment screen is preserved: UX-04c changes the equipment browser and preset editor, not the deploy layout.
