# UX-V01a: Vehicle Management & Spawner, technical audit and plan

Status: **audit and plan only. No feature code.** Written 14 Dec 2026 from Nick's `Reloaded_UX-V01_Vehicle_Proposal.zip`
(13 Dec 23:53). Baseline for this audit: UX-05b build 0.85.0 (`ab7545a`, = UX-04 checkpoint 0.84.1 `2abc6d9` + UX-05b).

Evidence labels used below: **Code read** (from Reloaded source or the decompiled EA41 game), **Log** (Nick's laptop
BepInEx log of 13 Dec), **Pending capture** (needs one run of the 0.85.0.90 audit build, section 9).

---

## 0. Summary

1. **The proposal's "one vehicle per slot" model is not how the game works.** Every native slot is a *pool*: any number
   of vehicles, each with a rarity tier (Common / Uncommon / Rare). A map spawner rolls one from the pool each time it
   spawns. An empty pool means maps spawn nothing there for that team. The roster has to show pools truthfully, and
   "Assign" needs a decision (D1).
2. **There are 14 native slots, not 11:** 11 vehicle types and 3 turret types. There is no "AA vehicle", "Ship" or
   "Transport truck" slot (the proposal's illustrative cards). Compatibility is native and simple: any vehicle may go in
   any vehicle slot, any turret in any turret slot, never mixed. "Made for" is what the mod author declared.
3. **The roster and browser can be built from what exists.** The team editor's VEHICLES tab already has the slot list,
   "made for" classification, ALL VEHICLES view, search, details and bulk actions. The UX-04c `EquipmentList`
   (rail, pooled rows, Search / Source / Sort, source popup, nav rules) is reusable once its five weapon-specific hooks
   go behind a small adapter (D5).
4. **Spawning is natively easy, placing safely is the real work.** The game itself spawns with a plain
   `Instantiate(prefab)`; the vehicle registers itself. There is **no team on an empty vehicle** in Ravenfield: it is
   neutral until someone gets in (D6). Planes and boats should only use the map's own plane/boat spawner positions in the
   first pilot (D7).
5. **Co-op looks feasible later with no new packets**: RavenM already replicates any vehicle the host instantiates and
   destroys any vehicle a guest creates locally. The first spawner stays solo-only, as asked.
6. **Overlap with UX-05 is small** and agreed with that thread: pause entry waits for UX-05f, nothing touches the input
   foundation or wheels.

Ten decisions are in section 10. My recommendation for each is marked.

---

## 1. Current architecture (code read)

| Area | Where | What it does today |
|---|---|---|
| Army entry | `ArmiesScreen` (Instant Action > ARMIES & MUTATORS) | Team cards; A opens `TeamEditor.Show(team)` and restores card focus on close |
| Army editor | `TeamEditor` (KitScreen) | LB/RB tabs IDENTITY / WEAPONS / VEHICLES, **Y = switch team** (tab and slot kept), DONE |
| VEHICLES tab | `TeamEditor.BuildVehicles/ShowVehicles` | Left: `KitList` of 14 slots with "N on" counts. Middle: card grid (282×206) of vehicles for the highlighted slot, X search, LT/RT chips MADE FOR THIS SLOT / ALL VEHICLES (ALL TURRETS). Right: details (rendered art, Slot, Made for, Source, Spawns, Also in, plain-words note) |
| Card actions | `ToggleVehicle` / `CycleVehicle` / `VehicleBulk` | A = on/off (on = Common), R3 / right-click = cycle tier, View = bulk menu (turn on/off all shown, reset to official, copy from other team) |
| Pure models | `ArmyModel.cs`: `VehicleFind`, `VehicleSlots`, `TeamFiles` | Search, count lines, tier pills, CanGo, Note, AlsoIn, SortKey. Tests in `tests/ArmyTests.cs` |
| Persistence | writes straight into `GameManager.instance.gameInfo.team[t]` + `InstantActionConfigMenu.SetTeamDirty` | Same as the stock screens. Saved by the game's configuration (.rgc presets via `ConfigPresets`) and team files (.rtc via `TeamFilesScreen`), both native `SerializedTeamInfo` |
| Thumbnails | `GamePreview.RenderVehiclePreview(prefab, -1, tex)` | Menu-only preview rig, one render per frame, cached per prefab for the session in a static dictionary (512×512 ARGB32, about 1 MB each, never freed) |
| Equipment browser | `EquipmentList` + `EquipmentQuery` + `SourcePicker` (UX-04c, accepted) | Rail COLLECTION (All / Favorites / Recent, fixed) + tags (scroll), pooled list rows, header Search / Source / Sort, right detail panel, nav routing, empty state, footnote |
| Pause | `Screens.Pause`, `PauseModel` (UX-05f scope) | Left column RESUME / CONTROLS / SETTINGS / (Spec Ops items) / RESTART / END / QUIT, confirm dialogs |
| Category icons | `TacticalIcons.VehicleIds` (`vehicle.transport`, `apc_ifv`, `tank`, `attack_plane`, `transport_heli`, `attack_heli`, `boat`, `other`) in `assets/icons` | Used by deploy vehicle tiles and map markers. `VehicleCategory(spawnType)` maps all 11 native types |

**Findings in today's VEHICLES tab** (code read; captures pending):
- Every slot highlight rebuilds the whole card grid from scratch (`Kit.Clear` + new cards). Moving down the slot list
  rebuilds once per row passed. The proposal asks for no per-navigation rebuilds.
- There is no "assigned" concept, only on/off per vehicle. Replacing a vehicle is two separate actions (turn the old one
  off, turn the new one on); forgetting the first gives a random mix.
- R3 means "how common" here, but R3 means **Favorite** in the accepted equipment browser and the map browser.
- No favorites, recent, source filter or sort for vehicles. Search only looks inside the highlighted slot, and the default
  MADE FOR view hides vehicles declared for other slots.
- The details panel is good and truthful (Made for, Source, Spawns, Also in) and should be kept.
- Copy vehicles from the other team exists, but runs immediately from the bulk menu, with no preview and no confirm,
  and replaces turrets too.

## 2. Native facts (EA41, decompiled, code read)

### 2.1 Slots and compatibility
- `VehicleSpawner.VehicleSpawnType` (11, in this order): Jeep, JeepMachineGun, Quad, Tank, AttackHelicopter,
  AttackPlane, Rhib, AttackBoat, BomberPlane, TransportHelicopter, Apc. `TurretSpawner.TurretSpawnType`: MachineGun,
  AntiTank, AntiAir. Reloaded shows them in its own order (ground, air, water, turrets) with plain names (Light vehicle,
  Armed light vehicle, Quad bike, Tank, APC, Attack helicopter, Transport helicopter, Attack plane, Bomber, Attack boat,
  Small boat, Machine gun / Anti-tank / Anti-air turret). The roster keeps that order.
- `TeamInfo.vehicleSlot[type]` / `turretSlot[type]` are `VehicleSlotInfo`: lists per `RarityTier`. `IsAvailable(v, out
  tier)`, `RollVehicle(tier, lowest, highest, rollHigher)`, `RemoveVehicle`, `SetVehicleTier`.
- Map spawners: `VehicleSpawner.RollPrefab(team, type, spawnTier, fallback, rollHigherTiers)` per spawn. A spawner can
  carry a fixed `prefab` override (map author's choice) which ignores the team's slot.
- Compatibility: the stock picker lets any vehicle in any vehicle slot and any turret in any turret slot, never mixed
  (army-customization notes, `VehicleSlots.CanGo`). No other restriction exists, so the browser must not invent one.
  "Unavailable" is only: a turret offered to a vehicle slot (never listed), a locked secret vehicle, and a team-file entry
  whose mod is not installed.

### 2.2 Identity, metadata and art
- **Identity**: native team files store `prefab.name` + `sourceMod.directoryName` / `workshopItemId`
  (`SerializedVehicleSwitch`). That pair is the only collision-safe key. Display names can repeat across packs (the
  inventory dump lists real collisions; pending capture). Weapon favorites today are keyed by name only: vehicles must
  not copy that.
- **Real metadata available on every prefab** (`Vehicle` component): display name, source pack (title, Workshop id),
  made-for type, class (`IsAircraft`, `IsWatercraft`, `IsAmphibious`, `isTurret`), seat count and seat names, mounted
  weapons per seat, `maxHealth`, `armorDamagedBy` (the weakest weapon class that can damage it), `aiType`,
  `avoidanceSize` (footprint). **Not available reliably**: speed, handling, armor values, crew roles beyond seat names.
  Those are omitted. Seat role labels should come from UX-05d's seat naming once it lands, not a second copy.
- **Art**: menu = `GamePreview.RenderVehiclePreview` (what the team editor uses). In a match, EA41 added
  `RuntimePortraitGenerator.RenderVehiclePortrait(vehicleInfo, team)` (game's own vehicle portraits); whether its rig is
  present in every match is pending capture. Fallback = the existing `vehicle.*` category icon. No new art.

### 2.3 Creating, placing and cleaning up vehicles
- **Creation**: the game spawns with `Object.Instantiate(prefab, pos, rot)`; the vehicle registers itself
  (`Vehicle.Start` -> `ActorManager.RegisterVehicle`, one frame later). `VehicleSpawner.SpawnVehicleAt(pos, rot, team,
  VehicleInfo)` is the same call (the team argument is unused). Map spawners also add `spawnPositionOffset` and fire
  the Ravenscript `onVehicleSpawn(vehicle, spawner)` event; a scripted spawn without a spawner does not fire it (same as
  Lua's own `VehicleSpawner.SpawnVehicle`).
- **Team**: `Vehicle.ownerTeam = -1` (neutral colors) until someone sits in it, then it takes the occupant's team, and
  goes back to -1 when it is empty again. **An empty vehicle has no team in Ravenfield.** "Assign it to the player's team"
  can only mean "roll it from the player's army" or "pick it from a list"; the spawned vehicle is neutral until entered.
- **Blocking check**: `VehicleSpawner.SpawnIsBlocked` = `Physics.OverlapSphere(position, avoidanceSize.magnitude,
  mask 5376)` (actors and vehicles only, not terrain or buildings). Map spawners wait until clear. A free placement needs
  its own ground, slope, geometry and water checks.
- **Ground / water suitability**: `WaterLevel.IsInWater(pos, out depth)` (sea level + water volumes),
  `PathfindingManager.FindClosestNode(pos, Car|Boat)` (the drivable and boat graphs the AI uses),
  `PathfindingManager.HasAnyBoatGraphs()`. Planes need a runway: the game only spawns planes at map plane spawners.
- **Lifecycle**: destroyed vehicles clean themselves up 24 s after death (`Invoke("Cleanup", 24)`). A vehicle that was
  entered and then left empty starts "auto damage" after 50 s (7 % of max health every 2 s, so about 30 s to destroy).
  **A vehicle nobody ever entered never decays.** Match end unloads the scene, which removes everything. So only unused
  spawns can pile up.
- **Modes**: `GameModeType` = PointMatch, Domination, Skirmish, SpecOps, Haunted, Battle, Test; custom Lua modes are
  `ScriptedGameMode` / `RsGameMode`. No native "sandbox" mode exists; Battle is the closest.
- **Pause**: solo pause sets `timeScale` 0; `Instantiate` and `Start` still run, physics waits until Resume, so a vehicle
  spawned from the pause menu settles when the game resumes. Co-op pause never stops time (RavenM forces timeScale 1).

### 2.4 RavenM (co-op) behavior (code read, `ravenfield-coop` main `7f7ee46`)
- `VehicleCreatedPatch` (Harmony on `Vehicle.Start`): on the **host**, every new vehicle gets an id, is "owned" and is
  sent in `VehicleUpdate` packets. Guests create it from `PrefabCache` (prefab name hash + Workshop id; official vehicles
  and Workshop content are tagged on load). On a **guest**, any vehicle the host didn't announce is destroyed on its first
  frame (`Cleanup`).
- So a **host-side** spawn would most likely replicate to guests with **no new packets**, and a guest-side spawn would
  silently vanish. Secret and locally loaded (non-Workshop) vehicles may not be in a guest's prefab cache. This is the
  basis for the optional V01d host-only pilot; nothing here is verified on two machines.

### 2.5 Library scale (log, partly pending)
- Nick's laptop loaded **136 content files** on 13 Dec, including SteelFront: Project Raven (17), The Cold War
  Collection (20), Vietnam Pack NATO (7), Vanilla+ Aerial Escalation (7), Rolling Thunder (6), APC Variants (6), Kestrels
  Extra Vehicles (4), Silvereyes (3), BlackHawk pack, Shoebill, Liberator Gunship, VTOL, Tiltrotor.
- Exact vehicle and turret counts per slot and per pack, collisions and render times come from the inventory dump
  (pending capture).
- **Also installed: the Workshop mutator "[EA38+] Vehicle & Turret Spawner".** A Reloaded spawner would duplicate part
  of what it offers. The audit run will show whether it is enabled; the pilot must not conflict with it.

## 3. Baseline input journeys (controller, code read; live counts pending)

Start: ARMIES & MUTATORS with the Eagle card focused. k = rows between list positions.

| Journey | Today (pad) | Today (mouse) | Notes |
|---|---|---|---|
| J1 Replace the Eagle tank with a specific mod tank | A (editor), LB (VEHICLES), Down×3 (Tank), Right (first card = official), A (off), move k, A (on), B = **8 + k** | 5 clicks | Two actions for one intent; Right lands by spatial nav (verify) |
| J2 Change three slots | J1 + 2 × (Left, Δ slots, Right, A, move k, A) = **8 + k + 2×(4 + Δ + k)** | 13 clicks | Each slot passed rebuilds the grid |
| J3 Switch army, same slot | **Y = 1** | 1 click (SWITCH TEAM) | Slot kept, focus returns to the slot list |
| J4 Find a known Workshop vehicle by name, put it in the Tank slot | A, LB, Down×3, RT (ALL VEHICLES, if not made for Tank), X, type n letters, confirm, Right, A = **9 + typing** | 6 clicks + typing | Search is per slot; no source filter, favorites or recent |
| J5 Same vehicle again next session | same as J4 | same | No recent list |

Targets for V01b (to be measured on the same build and library, not claimed in advance): J1 ≤ 5 + k with one action
per intent; J3 stays 1; J4 reachable without typing via Favorites / Recent / Source in ≤ 8 presses for any position.

## 4. Reuse map

| Need | Reuse | Change needed |
|---|---|---|
| Roster grid | `Kit` cards, `KitList`/grid nav, `Selection.Mark`, `MenuNav` focus ring, `vehicle.*` icons, `Kit.Round` | New `VehicleRoster` panel inside the existing VEHICLES tab (TeamEditor keeps IDENTITY / WEAPONS) |
| Browser | `EquipmentList` (rail, pooled rows, header controls, nav, empty state, footnote), `SourcePicker`, `EquipmentQuery.List/TagList/EmptyText` | **Adapter (D5)**: today it calls `WeaponPicker.SpriteOf`, `EquipmentQuery.Facts` (weapon stats), `WeaponPicker.EffectLine`, `SetFavorite(Entry)` and a LargeGear special case. Put those five behind `IBrowserSource` (art, facts, impact line, favorite store, slot quirks); the weapon source keeps today's behavior exactly |
| Vehicle query | `VehicleFind`, `VehicleSlots` (`ArmyModel.cs`) | Add `VehicleQuery` (pure, tested): items from slots, made-for tags, source list, sort keys (Name, Source, Seats, Health), facts rows, identity key |
| Favorites / Recent | pattern of `Game.FavoriteMaps` / `Game.FavoriteWeapons` | New keys `Game.FavoriteVehicles`, `Game.RecentVehicles`, keyed `prefabName@workshopId|dir` (D4) |
| Copy roster | `TeamEditor.CopyFromOther(false, true, false)` | Wrap with a preview (per slot: before / after, turrets on or off) and confirm |
| Confirm dialogs | the pause confirm pattern (`PauseModel.*Confirm`, Cancel first) | Spawn confirmation |
| Prompts / glyphs | `Glyphs`, footer prompts, `Gamepad.Consume` (UX-05b latch) | Use only; never modify the latch |

## 5. Proposed design, reconciled with the native model

### 5.1 Roster (VEHICLES tab becomes the roster workspace)
- 14 slot cards in native groups: GROUND (Light vehicle, Armed light vehicle, Quad bike, Tank, APC), AIR (Attack
  helicopter, Transport helicopter, Attack plane, Bomber), WATER (Attack boat, Small boat), TURRETS (3). Each card: slot
  name + category icon, the main vehicle's art and name (first by tier then order), and a truthful line:
  "Only this vehicle", "3 vehicles · random each spawn", or "None · maps spawn nothing here" (Danger text, as today).
- Header: army chips EAGLE | RAVEN with the Y glyph (D3). Switching keeps the slot.
- Right panel: focused slot facts (pool contents with tiers, made for, spawns line) and buttons CHANGE VEHICLE (A),
  MORE (View: add to mix, set how common, remove, reset slot to official, copy roster).
- A opens the browser for that slot; on Assign or B, focus returns to the same slot card.

### 5.2 Browser (two contexts, one implementation)
- `EquipmentList` with a vehicle source. Rail: COLLECTION All / Favorites / Recent (fixed) and VEHICLE TYPE (the native
  types, scrolls). ASSIGN starts filtered to the slot's made-for type, with the existing ALL VEHICLES toggle.
- Header: Search, Source (popup, confirm once), Sort (Name, Source, Seats, Health).
- Rows: art (or category icon), name, source; state markers: green check + tier tag for vehicles in this slot's pool,
  star for favorites, lock + reason for unavailable; focus ring independent (Kit 2.0 D1).
- Detail: art, Category, Made for, Seats (count + names), Weapons, Health, Damaged by, Source; "In this slot now".
  Unknowns omitted.
- ASSIGN: A = the D1 action, once, then back to the roster slot. B = cancel, nothing changed. R3 = favorite (D2).
- SPAWN: same browser, no slot; list = eligible installed vehicles (D7), A = go to confirmation.

### 5.3 Spawner (solo, after V01b review)
- Pause entry VEHICLE SPAWNER, visible only when allowed (D9); otherwise hidden in co-op/Spec Ops with a truthful
  reason if Nick prefers it shown disabled. Integration with UX-05f as one change (agreed with that thread).
- Flow: browser (SPAWN) -> confirmation (vehicle art + name, "Neutral until someone gets in", placement result:
  "In front of you, 18 m" or the blocking reason) -> CONFIRM spawns once -> back to pause with a toast; B at any step
  returns to the previous focus with nothing spawned.
- Placement service (`SpawnPlacement`, pure model + thin Unity adapter, tested with fixtures):
  - Ground and helicopters: candidates 10 to 32 m around the player's facing; ground ray hit, slope < 20°, not in water
    (unless amphibious), car-graph node within a few metres (ground only), no actors/vehicles (mask 5376) and no
    geometry inside the footprint radius (`avoidanceSize`); helicopters need the larger clear radius. Face the player's
    facing. Re-check on Confirm.
  - Boats: only at the map's boat spawner positions (or boat-graph water points with depth) near the player; none ->
    "No water for boats near you on this map".
  - Planes: only at the map's plane spawner positions owned by the player's team and not blocked; none -> "No airfield
    for your team on this map". No mid-air spawns in the pilot.
  - Turrets: not offered in the pilot.
  - Player must be alive and on foot; not in deploy, not dead, not seated.
- Accumulation (D8): count spawner-made vehicles that are alive and never entered; refuse beyond the cap with the reason.
  Entered vehicles follow the game's own abandonment decay. Nothing is ever despawned by Reloaded. Every attempt logs
  `[Spawner] ok|refused <reason>`.
- No army, preset or match setting is touched. No auto-board, crew, enemy/neutral picker, quantity, cursor placement.

## 6. Phased plan

| Release | Scope | Stop |
|---|---|---|
| **V01a** (this) | Audit, tooling build 0.85.0.90 (developer-only, not shipped), captures + inventory + placement probe, baseline journeys | Nick's review of this plan |
| **V01b-1** | Browser foundation: `IBrowserSource` adapter (weapons unchanged), `VehicleQuery` + tests, vehicle favorites/recent store, thumbnail size/memory fix (256 px rows, 512 px detail only) | UX-04c equipment regression checklist passes |
| **V01b-2** | Roster workspace in VEHICLES tab, army chips (Y), slot focus restore, MORE menu (mix, tier, remove, reset) | — |
| **V01b-3** | Browser ASSIGN context, D1 action, D2 favorite, source popup, empty states, measured open/filter timings | — |
| **V01b-4** | Copy roster with preview + confirm (vehicles only, turrets optional) | **Review: roster + browser pilot, shots 1080/800 + glyphs, journeys** — ACCEPTED 14 Dec 15:31 UTC, build 0.85.0.107 (docs/UX-V01b_REVIEW.md sec 0) |
| **V01c** | Solo spawner: pause entry (with UX-05f), SPAWN context, placement service + tests, confirmation, cap, logs | **Review: spawner pilot (ground, heli, boat, plane, blocked cases, repeats, match cleanup)** — REVIEW READY 14 Dec 20:4x UTC (docs/UX-V01c_REVIEW.md, tested build 0.85.20.4) |
| **V01d** (optional) | Host-only co-op feasibility on two machines (no new packets), guest shows a reason | Separate approval |

Build line: V01 test builds always contain the latest UX-05 build (merge, never fork away from it) and are installed
only when the UX-05 thread is not waiting on a test (D10). Same DLL on both machines when co-op is involved.

## 7. Overlap with UX-05 (agreed with the UX-05 thread, 14 Dec 00:05 UTC)

| File / area | UX-05 | UX-V01 | Rule |
|---|---|---|---|
| `Screens.Pause`, `PauseModel` | UX-05f (not started) | V01c entry | V01 proposes the entry to UX-05; one integration change |
| `Gamepad` latch, `TapHoldModel`, `Plugin.UpdateView` | UX-05b | none | Use only |
| `Wheel(s)`, seat wheel, `SeatCaps*` | UX-05c/d | read seat names only | No edits; reuse UX-05d labels when merged |
| `ReviewShots`, tours | GameplayTour | VehicleAudit (dev) | V01 facts file is written before GameplayTour starts |
| `TeamEditor`, `ArmyModel`, `EquipmentList`, `EquipmentQuery` | none | V01b | V01 owns; equipment regression required |
| `Icons` / `vehicle.*` icons, `Kit`, `KitControls` | UX-05c icons | read | New icon ids only by agreement |

## 8. Acceptance criteria (Nick's R1-G2, made testable)

- **R1** Roster shows the 14 native slots in the fixed order with pool state (only / mix of N / none); Y switches army
  with the same slot focused. Automated: `VehicleQuery` slot-order and pool-line tests. Live: shots both armies.
- **R2** A opens the browser scoped to that slot; the D1 action changes only that slot of that army; B, filtering,
  search, source, focus and preview never change `TeamInfo` (test: serialize team before/after browsing = identical).
  Team file + .rgc preset round trip unchanged (save, reload, compare).
- **R3** Copy roster previews every slot change, requires confirm, changes only vehicle (and optionally turret) slots
  of the destination; names, colors, skin, weapons and the source army unchanged; cancel = no change.
- **B1** Collection / type / source / search / sort independent; source popup applies once; measured cold/warm/filter
  times on Nick's library; rows pooled (no rebuild on navigation); long names and missing art handled.
- **B2** Assigned vs focused vs favorite vs unavailable distinct (Kit 2.0 D1); empty or restricted results cannot
  assign/spawn through A, Start, click or any shortcut; details real, unknown omitted; prompts per device; focus returns.
- **S1** Pause entry only in allowed modes; cancel restores pause focus and game state; no input leaks (UX-05b latch).
- **S2** One confirmed spawn = exactly one vehicle (log + `ActorManager.vehicles` count), valid place for its class,
  never seated, no army/preset change; each blocked case gives its reason and spawns nothing; repeats hit the cap with a
  reason; match end removes them.
- **S3** Co-op: entry unavailable with a reason until V01d is approved.
- **G1** Same-build shots 1920×1080 and 1280×800, Xbox/PS4/PC glyph pass, live controller and mouse journeys measured.
- **G2** No regression: army editor, presets, team files, deployment, weapon browser, pause, HUD, UX-05 input.

## 9. Evidence status and the capture run

Built, not installed: **0.85.0.90** = UX-05b 0.85.0 + read-only tooling, commit `18ae2b4` (branch
`claude/project-thread-134vyk`), DLL `builds/0.85.0.90-v01a/` (sha1 `42b73c31`). Tests: all pass. No behavior change
outside developer keys. The UX-05 thread asked me to install only after Nick's 0.85.0 session; its next build replaces it.

What Nick presses (about two minutes, hands off while it runs):
1. Instant Action > ARMIES & MUTATORS > open Eagle > VEHICLES tab > **Shift+F6**. Shoots 13 states × 2 resolutions
   + glyph pass, writes `BepInEx/uxv01/vehicle-inventory-0.85.0.90.txt`. The team is not changed.
2. In a Battle match, alive on foot, **Shift+F6**. Writes `BepInEx/uxv01/vehicle-match-<map>.txt` (spawners, water,
   graphs, live vehicles, placement probe; nothing spawned), then UX-05's gameplay tour runs as usual.
3. Optional: the J1-J4 journeys with the journey log (already on) for live counts.

I then read the files from the laptop and add them, with all shots, to the review zip.

## 10. Decisions for Nick

| # | Question | Recommendation |
|---|---|---|
| D1 | What does Assign (A) do in a slot that is a pool? | **Replace**: the slot becomes exactly that vehicle (Common). Mixed pools stay supported via MORE > Add to mix / How common, and are shown truthfully |
| D2 | R3 in the vehicle browser | **Favorite** (like weapons and maps); "how common" moves to MORE |
| D3 | Army switch in the roster | **Y, as today** (1 press, slot kept); LB/RB stay the editor tabs, matching every other screen |
| D4 | New storage for vehicle favorites/recent | **Approve** `Game.FavoriteVehicles` / `Game.RecentVehicles`, keyed prefab name + source |
| D5 | Browser implementation | **Adapter on EquipmentList** (one browser, weapons unchanged, UX-04c regression run) rather than a copied VehicleList |
| D6 | Team of a spawned vehicle | **Neutral until someone enters (game rule)**, said plainly on the confirmation; no forced team color |
| D7 | Pilot placement scope | **Ground + helicopters near you; boats and planes only at map spawner positions; no turrets** |
| D8 | Accumulation limit | **At most 3 spawned vehicles alive that nobody has entered**; entered ones follow native decay; Reloaded never despawns |
| D9 | Modes | **Battle only** for the pilot; Point Match / Skirmish / Domination after verification; Spec Ops, Haunted, scripted modes, co-op off |
| D10 | Build baseline | **V01 builds always include the latest UX-05 build**, installed only when the UX-05 thread isn't waiting on a test |

## 11. Risks

- **Memory**: vehicle thumbnails are 1 MB each and kept for the session; a 150-vehicle library is about 150 MB. V01b-1
  fixes the size (row 256 px) before the browser lists everything.
- **Cold open**: rendering art is one vehicle per frame on the menu rig; the browser must show the category icon first
  and fill art in, never block.
- **Mod vehicles** may expect a spawner (scripts listening to `onVehicleSpawn`) or carry odd footprints; the placement
  probe and the pilot test real Workshop vehicles (SteelFront mech / land fortress, large aircraft).
- **AI use** of spawner-less vehicles is not verified (AI claims vehicles by spawn point); the pilot logs it. The spawned
  vehicle may be taken by bots of either team.
- **Duplicate functionality** with the installed Workshop spawner mutator.
- **Co-op**: guests would silently lose a locally spawned vehicle; the entry must stay off in co-op until V01d.
- **Parallel work**: two threads, one laptop. Mitigated by D10 and the agreed overlap table.

## 12. Baseline capture (0.85.0.91 on the laptop, 14 Dec 12:29 UTC)

Files: `docs/ux/UX-V01/baseline-0.85.0.91/` (inventory, Citadel match facts, old VEHICLES tab shots at 1920x1080 and 1280x800).

**Library.** 674 type registrations (629 vehicle, 45 turret) but only **195 distinct prefabs**: 131 prefabs are registered
for several types (AAV Blue: 7 types, ADATS: 5). One browser row per prefab is therefore required; V01b now lists each
prefab once and tags it with every type it was made for (0.85.0.94). Per type: Tank 91, Jeep 88, JeepMachineGun 87,
Quad 87, Apc 85, AttackHelicopter 41, TransportHelicopter 40, BomberPlane 39, AttackPlane 38, AttackBoat 17, Rhib 16,
each turret type 15. 20 sources (largest: M1 Abrams MBT Pack 210 registrations, SteelFront 108). 1 locked secret.

**Identity (D4).** No two different prefabs share prefab name + source; the repeated keys are the same prefab under
several types. 17 display names are shared by 2-3 different prefabs (e.g. 'M1A2 SEP Abrams' x3 in one pack,
'RAZORBACK' x2 in Official: Jeep and Jeep MG). The browser shows source + types so these stay distinguishable;
favorites/recent use the prefab@source key.

**Old VEHICLES tab cost.** Cards rebuilt on every slot change: Tank 90 cards 350-380 ms, ALL VEHICLES 171 cards 650-660 ms,
helicopter 41 cards 115-130 ms (both resolutions). V01b keeps 14 persistent cards and re-binds; the browser uses the pooled
EquipmentList (UX-04c: warm opens 56-154 ms on 475 rows).

**Thumbnails.** The audit's direct render timing is void: it destroyed textures before the game's end-of-frame copy
(8 "CopyTexture null destination" errors, audit tooling only). Real per-picture cost and memory now come from VehicleArt.

**Live journey (Nick, pad, old UI).** From the Tank slot: replace RHINO with KODIAK = Right, A (Rhino off), Down, A (Kodiak on)
= 4 inputs plus reaching the slot; adding a second vehicle = 2 more (move, A). Entering the tab from IDENTITY = RB, RB.

**Citadel (Battle, solo).** 8 map vehicle spawners (all "blocked" while their own vehicle sits there), 9 turret spawners,
17 live vehicles all empty. Placement probe, 40 points at 8-32 m around the player: Jeep fits at 23, Tank 16, AttackPlane 3,
TransportHelicopter 0, Rhib 0. Confirms D7: helicopters need a wider search for clear ground (V01c), boats and aircraft only
at map spawners.

**Log.** No Reloaded errors besides the audit render above. Game/Workshop errors as before (Seat.Awake NRE, Lua
HelicopterLandAtAttackTarget, FRBipod).
