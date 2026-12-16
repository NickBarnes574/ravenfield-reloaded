# UX-V01b review: vehicle roster, shared vehicle browser, copy roster

Status: **ACCEPTED** by Nick, 14 Dec 2026 15:31 UTC: all nine verification tests passed; vehicle roster and shared vehicle
browser formally approved (overall design, browser adapter, mixed pools, source-aware ids, copy roster, thumbnail cache,
performance). Accepted build **0.85.0.107** (laptop). Laptop only; co-op and desktop not run. Next: V01c.

## 0. Accepted checkpoint

| | |
|---|---|
| Accepted test build | 0.85.0.107 = UX-05 0.85.0.1 (ec6b2d6) + V01b 0.85.0.106, local branch v01b-test ff7355a, dll sha1 3a3515d1, `builds/checkpoint-v01b-0.85.0.107/` |
| V01b code | `claude/project-thread-134vyk` @ the 0.85.0.106 commit (local tag `checkpoint-v01b-0.85.0.106`), on UX-05b 0.85.0 (ab7545a) |
| Same code on UX-05 0.85.0.2 | test build 0.85.0.108 (e76100e + V01b 0.85.0.106), sha1 254a9639, `builds/0.85.0.108-v01b/` (built, not installed) |
| Rollback | before V01b: UX-05 0.85.0.1 (`builds/0.85.0.1`, da6f8904) or UX-05 0.85.0.2 (`builds/0.85.0.2`, 86eb859a); after V01c starts: this checkpoint |
| Not merged | vehicle work package stays off main until Nick approves the merge (after V01c review) |

Changes after the 0.85.0.99 package (all verified in Nick's capture runs 0.85.0.103 / 0.85.0.105 and the final checks on 0.85.0.107):
- 0.85.0.100: cards keep 4 per row at 16:10, browser title = slot name, details subtitle wraps (max 2 types).
- 0.85.0.102: fix for blank pictures in 0.85.0.101 (renderer-bounds fit counted hidden meshes).
- 0.85.0.104 (Nick 14:33): **picture first**: browser details picture fills the spare height as a 768x512 (3:2) render;
  facts trimmed to Seats / Mounted weapons / Damaged by; roster panel picture fills the space above the buttons. Size fit is
  measured on the picture: render at full size, shrink x0.6 and render again while the vehicle touches the edge (max 3,
  kept per prefab). Measured: tanks/helicopters 1.0, planes/boats 0.6, Mechs/Ratte 0.6-0.36, Land Fortress 0.22.
- 0.85.0.106: roster render fills its box (no backing bars), category icon fallback stays inset.
- Tests: VehicleQuery 53 checks (adds crop/background helpers).

## 1. Builds, commits, rollback

| Build | What | Commit | dll sha1 | State |
|---|---|---|---|---|
| 0.85.0.91 | baseline capture (old VEHICLES tab) = UX-05 0.85.0.1 + audit tooling | local v01a-capture 3f3467e | 2d92cfcb | run 14 Dec 12:29 UTC |
| 0.85.0.95 | first V01b test | v01b-test | 84cf81c4 | hand-tested by Nick |
| 0.85.0.97 | nav + tier-menu fixes | v01b-test | 1d0f4610 | capture tour |
| 0.85.0.99 | picture crop, panel overlap, names, wording | v01b-test | 0b2b871c | capture tour (shots in this zip) |
| 0.85.0.101 | large-vehicle fit, 16:10 cards, short titles | v01b-test 9c3a8d7 | 6a86ffcc | most pictures blank (fixed 0.85.0.103) |
| 0.85.0.103 | blank-picture fix | v01b-test 490a104 | 9d894577 | capture tour |
| 0.85.0.105 | picture-first details, picture-measured fit | v01b-test 15d29e4 | 1084764e | capture tour |
| 0.85.0.107 | roster picture fills box | v01b-test ff7355a | 3a3515d1 | **ACCEPTED** (Nick's nine checks) |

Branch code: `claude/project-thread-134vyk`, 0.85.0.100 = UX-05b 0.85.0 (ab7545a) + V01b. Test builds are the same code merged onto
UX-05 0.85.0.1 (ec6b2d6), which is what the laptop runs (the UX-05 thread agreed each install). Rollback: reinstall UX-05
0.85.0.1 (`builds/0.85.0.1`, sha1 da6f8904), or the UX-05 thread's next build. No UX-05 file other than the version line differs.

## 2. What changed

- **VEHICLES tab = VehicleRoster.** 14 slot cards that stay put, in GROUND / AIR / WATER / TURRETS groups. Each card shows
  the main vehicle's picture (or the category icon until the picture is ready), its name, and "Only this vehicle",
  "Mix of N vehicles", or "None · maps spawn nothing". The slot panel shows the picture, the pool line, every member with its tier,
  the native roll note, and CHANGE VEHICLE / MANAGE POOL / ADD TO MIX.
  - Pad: A = change vehicle, X = manage pool, View = more, Y = other army (slot kept), LB/RB stay the editor tabs.
  - Mouse: click a card = change vehicle, right-click = manage pool.
- **D1 pools.**
  - A single or empty pool is replaced at once. A mixed pool asks first ("Replace with X" / Cancel).
  - Add to mix joins at Common.
  - Manage pool lists each member (row ends in ›). A member opens Common / Uncommon / Rare / Remove / Back.
  - Clear slot asks first, and so does removing the last vehicle.
  - No probability numbers anywhere: only counts per tier and the game's fallback rule in words.
- **Shared vehicle browser (D5).** The UX-04c EquipmentList through a source adapter: same rail, list, details, row pooling,
  search, source picker and sort.
  - Opens on the slot's type tag. One row per prefab, tagged with every type it was made for.
  - Facts are real (seats, mounted weapons, health, damaged by, source).
  - R3 / right-click = favorite (`Game.FavoriteVehicles`); assigning adds to `Game.RecentVehicles`. Both keys are prefab@source.
  - Locked secret vehicles are hidden until View → Show locked.
- **Copy vehicle roster** (View → Copy vehicle roster).
  - Explicit direction with a swap button; turrets are optional and off by default.
  - Before/after per slot, then Cancel / Copy. Copy is disabled when nothing would change.
  - Only vehicle slots, plus turret slots if chosen. Weapons, skins, names and colors are untouched.
- **Pictures.**
  - Rendered through the game's own vehicle preview rig, one per frame, visible rows first, never blocking.
  - Thumbnails are 256 px; the detail picture is 512 px (only the focused one). LRU cache: 160 thumbs, 4 details.
  - Cropped to the vehicle. Very large vehicles are shrunk on the rig until they fit (0.85.0.101).
  - Released on every scene change.

## 3. Deviations (intentional)

1. The browser title is the slot name only. The mode ("Select vehicle" / "Add to mix") is in the subtitle and on the
   primary button: long titles ran under the toolbar at 1280x800.
2. Manage pool and the tier menu are ActionMenus (existing component), not a new pool screen.
3. Roster cards narrow below 300 px at 16:10 to keep 4 per row, rather than wrapping to 3.
4. Same-name vehicles show their prefab name in brackets (e.g. "M1 Abrams (M1 GR)"). It's the only identifier that tells them apart.

## 4. Measurements (laptop, Proton, 475 primaries / 674 vehicle registrations = 194 distinct)

| What | Before (0.85.0.91) | After |
|---|---|---|
| Slot change in VEHICLES | rebuild 350-380 ms (Tank 90 cards), ALL 650 ms | re-bind 6-15 ms |
| Vehicle browser open | n/a | cold 422-456 ms (90 rows), warm 15-37 ms |
| 600-row large library | n/a | cold 842 ms once, warm re-bind 5 ms |
| Picture render | n/a | 19-23 ms CPU each (one per frame) |
| Picture memory | 512 px per vehicle, never freed | measured cap use: 38 thumbs = 9.5 MB + 4 details = 4 MB; worst case 160 thumbs = 40 MB; freed on scene change (logged) |
| Equipment browser regression | UX-04c: warm 56-154 ms | warm 42-77 ms, cold 1.42 s (unchanged, backlog) |

The texture sizes are exact (ARGB32, no mips; the Profiler returns 0 in release players). The row pool figures are the existing
UX-04c upper bound.

**Journeys (Nick, pad, journey log).**
- Replace a single-vehicle slot from its card: before = Right, A (old off), Down, A (new on) = 4.
  After = A, Down, A = **3** (+1 per extra row).
- Add a second vehicle: before = move + A = 2. After = X, Down, A, k moves, A = 4 + k, or View → Add to mix (same count).
  The old grid was faster for adding; replace is the common case per D1.
- Change a tier: X, A on the member, A on the tier = 3 (+ moves). Before: R3 on a card cycled tiers (1 press per step).
- Mixed replace: A, pick, A, Replace = 4 + moves (confirm added by design).

## 5. Coverage (shots 1920x1080 + 1280x800, `shots/0.85.0.99/`)

| State | Shot |
|---|---|
| Missing art (category icons, first frame after release) | 001 / 026 |
| Roster, Eagle / Raven | 002, 025 |
| Xbox / PS4 / KBM glyphs | 003-005, browser 015-016 |
| Single / mixed / empty pool | 006, 007, 010 |
| Manage pool | 008 |
| Assign on a mixed pool / an empty pool | 009, 011 |
| More menu, copy preview | 012, 013 |
| Browser: assign, add to mix, helicopter, turret | 014, 017, 018, 019 |
| Restricted (locked shown dimmed) | 020 |
| Empty search, favorites, source filter | 021, 022, 023 |
| Large library (600 rows) | 024 |
| Nick's large-vehicle shots (Stratocrane, Land Fortress) | nick-*.png, fixed in 0.85.0.101, **unverified** |

Known in these shots, fixed in 0.85.0.101: the fourth roster card is cut off at 1280x800, and the long browser title runs under the toolbar.

## 6. Verification

- **Automated:** all suites pass, VehicleQuery 47 checks (pool lines, assign kinds, confirm texts, copy preview, keys,
  collisions, favorites set).
- **Manually verified in game (Nick, 0.85.0.95-0.85.0.99, laptop):**
  - replace single;
  - add to mix;
  - tier change;
  - mixed replace confirm;
  - copy preview + cancel;
  - Y army switch;
  - focus returns to the slot card after browser / menus;
  - equipment browser (deploy primary: filter, search, source, equip, cancel; team WEAPONS tab);
  - tour fixtures restored the pools exactly (log "restored 14 pool entries").
- **Identity (D4):** no two different prefabs share prefab@source. 17 display names are shared; the variant suffix
  shows them apart.
- **Not verified:**
  - co-op (Nick will test on a later build);
  - desktop (share down);
  - 0.85.0.101 fixes;
  - keyboard-only roster;
  - a legacy army file saved with a mixed pool and loaded again;
  - config presets after vehicle edits;
  - Copy actually applied (only previewed and cancelled).
  The write path is the game's own TeamInfo Add/Remove (same as the old tab and the game's screens), so team files are
  unchanged in format.

## 7. Open items

- Adding a second vehicle takes more inputs than the old grid. Inside the CHANGE VEHICLE browser, the ADD TO MIX button
  (mouse) and View → "Add X to the mix" (pad) skip the manage-pool step. A pad shortcut could make it 1 press; your call.
- The first browser open costs ~0.45 s (row creation). Same cause as the UX-04c cold open; on the Content Loading & Performance backlog.
- Workshop "[EA38+] Vehicle & Turret Spawner" conflict check belongs to V01c (spawner).
- V01c (pause spawner) not started. Placement evidence from Citadel: helicopters found no clear spot within 32 m.

Accepted 14 Dec 15:31 UTC; V01c authorized (see Nick's V01c brief in the thread).
