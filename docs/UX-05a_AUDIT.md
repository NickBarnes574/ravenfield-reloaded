# UX-05a In-game Interaction: technical reconciliation, current-state audit and plan

Status: **AUDIT AND PLAN ONLY. No UX-05 implementation has started.** Nothing in this package changes gameplay, bindings, settings or saved files. The only code is developer capture tooling (section 1.3). Implementation waits for Nick's approval of the plan (section 11) and the decisions (section 12).

Status labels follow CLAUDE.md: Implemented / Built / Manually verified in game / Automated-test verified / Untested. "Code-read" means the claim comes from reading the code at the baseline commit. It has not been observed in game.

---

## 1. Baseline, build and rollback

### 1.1 Baseline

| | |
|---|---|
| **Baseline (UX-04 checkpoint)** | **0.84.1**, code `2abc6d9` on `claude/project-thread-2jbwut`. UX-04 exit report `bcce3fc` (docs only, `docs/UX-04_EXIT_REPORT.md`). Not merged into main |
| Tested checkpoint DLL | sha1 `569cb920…` (`builds/checkpoint-0.84.1/`, includes Kabar `[Fire]` logging) |
| Rollback | 0.84.1 → 0.83.10 (`135a62e`) → 0.82.22 (`ab3aca9`) → **main `25c0d93`** (0.81.4, UX-03 + Arcade HUD) |
| Co-op side | RavenM fork `claude/project-thread-kihljm` `3d023d5` (COOP-04d seats). ravenfield-coop main is `7f7ee46` (M02). The M03 branch has no PR |
| Machines | Laptop: Windows build under Proton (Ubuntu 26.04), Xbox Series X pad over SDL. Desktop (Bazzite): native Linux, still on 0.83.10. The BazziteShare mount was down during this audit |

### 1.2 Audit build

| | |
|---|---|
| Build | **0.84.1.1** = baseline + capture tooling only. Commit `e95b0a0` on `claude/project-thread-xli58f` |
| DLL | sha1 `260f3f40982280a4557f57bc0e33ac1c56ab7ff6`, `builds/0.84.1.1/`. Installed on the laptop 13 Dec 21:08 UTC (sha1 verified on the device) |
| Tests | `./tests/run.sh` ALL PASSED. The config-key fixture went from 297 to 298 for `Debug.InputTrace` |
| Difference from the checkpoint | Developer tooling only (1.3). No `[Fire]` logging. Do not ship it; UX-05 implementation restarts from the checkpoint |

### 1.3 Capture tooling (developer-only, no gameplay change)

- **Shift+F6 gameplay tour** (`GameplayTour.cs`). Press it in a match while you are alive and the deploy screen is closed. For each `Debug.ReviewResolutions` size (1920×1080, 1280×800) it shoots:
  - the live HUD;
  - the weapon wheel and squad wheel, each plain and highlighted;
  - the real seat wheel when seated, plus labelled **2 / 4 / 7-seat fixtures**;
  - the game's full map;
  - the tactical map: list, map cursor and order wheel, plus the OBJECTIVES tab in Spec Ops;
  - the Spec Ops hold-View panel;
  - the death card with fixture killer facts;
  - the pause menu and every CONTROLS reference tab.

  One glyph pass (Xbox / PS4 / PC) covers the HUD, squad wheel, tactical map, death card and controls reference. The tour opens wheels without running them: they are closed with `Close()`, never `Confirm()`, and the live stick is ignored while the tour holds them. The pause menu is opened and closed with the game's own `IngameMenuUi.Show/Hide`. Resolution and glyph family are restored at the end.
- **Bindings dump**: `BepInEx/ux05a/bindings-<ver>.txt`. It lists every `SteelInput.KeyBinds` entry with the player's keyboard and mouse binding, the Reloaded pad layout for each context, and the Controls / Sticks settings.
- **Input trace** (`Debug.InputTrace`, on in this build): `BepInEx/ux05a/input-trace.txt`. It logs pad button and trigger down/up with hold time and context (foot / seated / dead, menu, deploy, pause, tactical, wheel, death card). It also logs wheel open/release/cancel, tactical map open, View routing and hold-D-pad loadout events.

---

## 2. Current-state implementation assessment

**Evidence used (13 Dec 23:1x UTC run on the laptop, Proton, 0.84.1.1):** 166 tour shots in three passes (Battle on foot, Battle seated as a passenger in a 6-seat Mudskipper, Spec Ops on foot) at 1920×1080 and 1280×800, with the glyph pass (Xbox / PS4 / PC) at 1080 in each pass; `bindings-0.84.1.1.txt`; `input-trace.txt` (195 lines of real play); the BepInEx log. **No gameplay video recordings were made**: the input trace stands in for them (hold times, routing, context per press). **Co-op was not run** (desktop mount down), so section 9 is code-read.

Log: Reloaded 0.84.1.1 loaded, three tours ran (58 / 60 / 62 steps), **no Reloaded warnings or errors**. The 53 exceptions are all game or Workshop code (`Seat.Awake`, `Destructible`, `ClosestPointOnSegment → GetActiveCamera`, Lua `FRBipod`).

Tour artefacts (not defects): the death card is a fixture shown while alive, so the RT Redeploy prompt is missing (the game's `Accepted` flag is true while alive) and the kill-cam box is empty; the order wheel was opened with no squad; the "fullmap" shots show the HUD only (the game's big map did not open from the tour; the full map was not captured).

### 2.1 Ownership map (who owns what during gameplay)

| Surface | Owner (file) | Tech | Notes |
|---|---|---|---|
| Pad polling and gameplay mapping | `Plugin.Map/UpdateView/UpdateWheels/HandleWheelButton`, `Gamepad` (SDL) | per-frame | All tap/hold logic is inline in Plugin, with a separate timer per button and five different thresholds (3.3) |
| Radial wheels (weapon, seat, squad) | `Wheel` (draw + selection), `WheelModel` (pure, tests), `Wheels` (builders) | IMGUI | One component with a style per wheel. Text labels only; no art |
| Tactical map order wheel | `TacticalScreen` owns its own `Wheel` instance | IMGUI on a Kit screen | Same component, centered on the target |
| Tactical map | `TacticalScreen` (KitScreen) + `TacticalModel` (pure) + `SquadOrders` | uGUI around the game's minimap | Replaces `StrategyUi` through a Harmony prefix. StrategyUi stays open, hidden |
| Full map | the game's `MinimapUi` big map (KB.Map), from the squad wheel | game | View closes it first |
| Deploy / loadout | `Screens`/`Deploy*` (UX-04, accepted) | uGUI | Native `LoadoutUi` underneath |
| Death card | `Death` + `DeathModel` | uGUI canvas 4 | Replaces the game's kill-cam canvas. RT = game Fire |
| Pause | `Screens.Pause` (rebuild of the game's `IngameMenuUi`), `PauseMenu`, `PauseModel`, `PauseOrder`, `ControlsScreen` | uGUI | Game buttons kept and restyled |
| Infantry HUD | `Hud` + `HudModel` | uGUI canvas 5 | Health, weapon/ammo/slots, extras chips, squad panel, prompt chip, hitmarker |
| Vehicle HUD | `VehicleHud` + `VehicleModel`, `SeatCaps` | uGUI | Vehicle panel, weapon panel only for real weapons, warnings, telemetry |
| Compass + objectives cluster | `HudCluster` + `CompassModel`/`ClusterModel` | uGUI | **Accepted Arcade HUD, preserve** |
| Spec Ops mission panel | `Objectives` + `ObjectiveModel` | uGUI in the HUD canvas | Hold View (pad) or Tab (keyboard) expands it |
| Radio device | `RadioComms` (restyles the game's `IngameDialog`), `HqRadio` (Battle) | uGUI | **Accepted, preserve.** No routine chatter |
| World markers | `Markers` (aircraft spots), `PlayerTags` (co-op), `Objectives` world marker | IMGUI / uGUI | |
| Map markers | `MapMarkers` (children of the game minimap, used on every map) | uGUI | Shared by deploy, tactical, corner and full map |
| Vehicle reticles | `Reticles` | IMGUI | |
| Button hints overlay | `Layouts` (OnEnter / Always in vehicles) | IMGUI | Table shared with Settings > Layout and Pause > Controls |
| Prompts and glyphs | `PromptModel` (pure), `PromptView` (uGUI), `ImguiKit.HintBar`, `Glyphs` | both | One spec format: `A`, `hold:X`, `LT+RB`, `pad|Key` |

### 2.2 Radial menus

**What exists (code-read):**
- **One component** (`Wheel`) used by four wheels: weapon (Y hold on foot), seat (D-pad up hold in vehicles), squad (LB hold), and the tactical order wheel (LB hold on the map).
- **Look:** IMGUI open-centre ring, charcoal Surface segments at 80% opacity, Accent outline on the highlight, a green check on the current item, TextDisabled for unusable items. The title and the highlighted item's description sit above the ring, and the prompt bar sits below.
  - Size per wheel: weapon 260 px with inner ratio 0.65 and ammo sub-lines; squad 260 px / 0.72; seat 220 px / 0.72; tactical 105 px / 0.72.
  - Scaled by `Screen.height/1080` with a matrix built per wheel. This replaced `RotateAroundPivot` after the 1440p break in COOP-00.
- **Segment generation:** `WheelModel.IndexAt`: N equal segments, item 0 at the top, clockwise, nearest-angle rounding.
- **Dead zone:** fixed **0.5** in `IndexAt`. It is independent of the stick deadzone setting (0.10) and the tactical cursor deadzone.
- **Stick:** face-button wheels (Y) are picked with the **left** stick, so movement is zeroed while open. They must "arm" first: the stick must return under 0.5 once, so a walking stick doesn't pick an item. LB and D-pad wheels use the right stick, and look is zeroed.
- **Hold to open:** `Controls.WheelHoldTime` 0.22 s, on Y, LB and D-pad up. Release confirms.
- **Cancellation:** releasing with the stick centred cancels. The tactical wheel also cancels on B and right-click. **Gameplay wheels have no B cancel.**
- **Rumble** on open and on each highlight change.

**Findings:**

| # | Finding | Severity | Evidence |
|---|---|---|---|
| R1 | **Input leakage while a gameplay wheel is open.** Only look (and movement for left-stick wheels) is zeroed. A (jump), B (crouch), X (reload/use), RT (fire), LT (aim), D-pad (lean/prone/seat step) and R3 (kick) still act. B is not a cancel; it crouches | P1 | Code-read `Plugin.Map`. Trace to confirm |
| R2 | **Disabled-item hover keeps the previous highlight** (`WheelModel.Select`). Sweeping across an unusable item (e.g. "Recruit" with nobody aimed at) and releasing confirms the last *enabled* item, which the stick is no longer pointing at. The description shows the hovered item's reason, but the Accent outline stays on the old one | P1 | Code-read, `WheelTests` |
| R3 | **No hysteresis at segment borders.** Nearest-angle rounding flips at the exact boundary, so the highlight and rumble can chatter with stick noise near a border. Worse with 7 seats (51° segments) | P2 | Code-read. Trace counts highlight changes |
| R4 | **Text-only items.** Weapon art (equipment browser thumbnails, UX-04), vehicle icons (`MapMarkers` icon set) and Lucide order icons exist but the wheels don't use them | P2 (visual) | Shots |
| R5 | **Seat labels are raw object names** (`seat.gameObject.name`, e.g. "Seat (1)", "Gunner Seat", workshop names). Roles (driver / gunner / passenger) come from `SeatCaps` but aren't shown | P2 | Shots `wheel-seats-live` |
| R6 | **Five hold thresholds** across buttons (3.3), so tap vs hold feels inconsistent | P2 | Code-read |
| R7 | **Dead zone 0.5 is not configurable** and differs from the tactical cursor deadzone setting | P3 | Code-read |
| R8 | Wheel items have no stable slot positions. Weapons and seats re-flow by count, and the squad wheel's item set changes with context (Get in / Get out / Hold fire / Fire at will), so muscle memory breaks | P2 | Code-read |
| R9 | **Weapon wheel picked with the left stick** (Nick 8 Dec choice: the right thumb is on Y) stops movement while open. That was intended, but it differs from every other wheel | — (decision kept) | |

**Shared component opportunity:** the selection rules (`WheelModel`) are already pure and shared. A UX-05 radial would:
- keep the one `Wheel` component and its styles;
- add item icons (`IconId` / weapon sprite / vehicle icon), fixed slot layouts per wheel type, hysteresis, a configurable dead zone and "hovered disabled = no selection";
- add one **input lock** while any radial is open (only the stick, the held button and B pass);
- make B cancel everywhere.

IMGUI stays acceptable (CLAUDE.md: frequently updated overlays) as long as it uses the tokens and glyphs. A uGUI rewrite is not needed.

### 2.3 Tactical map

**What exists (code-read, approved boards Tac01-12 / TacR1-3, v0.58):**
- `TacticalScreen` (KitScreen) is built around **the game's own minimap image**. It is the same texture, blips and coordinates as deploy, and the shared `MapMarkers` (player arrows, AI dots, vehicle icons) draw on it everywhere.
- **Left:** Spec Ops OBJECTIVES or SQUAD list, with RB switching tabs. Details sit below the list, and a CO-OP PLAYERS section shows in co-op. **Right:** the map with a legend, flags, objectives, you, the squad, the current order, the cursor and the focus ring.
- **Two contexts:** LS / D-pad = list, RS = map cursor (snapping with hysteresis, `Controls.Tactical*` settings).
- **Orders:** A on the map = Move here. Hold LB = contextual order wheel (Capture / Defend / Go / Board). Y = Follow me, X = Hold fire / Fire at will. LT/RT zoom, R3 centres on you.
- **Mouse:** left click = Move here, right click = order wheel, wheel = zoom. B / Esc / View close.
- **Orders** are the game's own (`FpsActorController.SquadOrder*`), recorded once in `SquadOrders` and shared by the HUD squad panel, squad wheel and tactical map.
- **Enemy visibility:** nothing beyond the stock map. Actor dots come from `ActorData.visibleOnMinimap`, and vehicle icons from the game's own `BlitVehicle` calls. The audit found no path that exposes extra enemy information.
- **Opening:** pad tap View (on press; in Spec Ops on release of a tap), the squad wheel item "Tactical map", or anything that opens `StrategyUi` (prefix). **Keyboard and mouse have no direct key** (the game's M is the full map; see the bindings dump).
- **Live game:** the match keeps running. While the map is open the player can't move (menu mode).

**Findings:**

| # | Finding | Severity |
|---|---|---|
| T1 | **Nick's premise "no direct controller binding for the Tactical Map" doesn't match the code.** Tap View has opened it since v0.58.1 whenever `Controls.TacticalMap` is on (default true; Nick's laptop config: true). It may have been missed because the HUD, Layouts table and prompts still call View **"Map"** (`Layouts.For` → `View = "Map"`, `GamePrompt.PadFor("Map") = "View"`). Fix the labels either way | P1 (labels) |
| T2 | **Battle Plan is unreachable.** The deploy screen's Battle Plan tab was removed in UX-04 (`BattlePlanAllowed = false`). Vanilla opens Battle Plan through the alive loadout, so the team-wide AI attack/defend plan has no Reloaded entry point at all | P1 (lost native feature) |
| T3 | The tactical map uses a smaller wheel (105 px) than the gameplay wheels, with no icons. Same as R4 | P2 |
| T4 | Tactical map rendering is close to the deploy map but not shared: a different frame, legend and zoom code. Deploy has RS/R3 zoom and blurred backdrop + 4 px ring; tactical has LT/RT zoom and R3 centre | P2 (consistency) |
| T5 | No keyboard/mouse key opens the tactical map in gameplay (only the squad wheel, which needs a pad, or the binoculars → StrategyUi) | P2 (KBM parity; preserve KBM binds, so add without changing existing ones, decision D8) |
| T6 | The player can't move while the map is open (menu mode), and the match keeps running | — (decision D9) |

### 2.4 Contextual interactions

**What exists (code-read):**
- **Use / enter vehicle:**
  - On foot: **hold X 0.3 s** (tap X = reload). The HUD prompt chip shows "hold X · Drive <vehicle>" / "Gunner seat · …" / "Passenger seat · …" / "(take over)" / ladders, read from the game's use ray (`InteractModel`).
  - In vehicles: **hold X 0.45 s = get out** (tap = reload). The hold time differs from the on-foot one.
- **Seat switching:** D-pad left/right = previous/next free seat (`SeatStep`, co-op host-arbitrated in RavenM 04d). D-pad up tap = seat 1, hold = seat wheel (swap with AI, taken by player disabled).
- **Recruitment:**
  - LB tap = the game's `Call` (quick squad call). Squad wheel "Recruit" = the aimed soldier (dimmed when nobody is aimed at).
  - Co-op guest recruiting goes through RavenM (`CallToSquad` prefix → host).
- **Prompts:** a single prompt chip. The game's own prompt (`KeyboardGlyphGenerator`: fire mode, explosives, respawn, change loadout…) wins over the interaction prompt. **Overlapping actions** (a vehicle seat and a ladder, or a game prompt and a seat) show only one.
- **Glyphs:** `GamePrompt.PadFor` is a fixed table for the on-foot layout. The keyboard side reads the player's real binding (`SteelInput.GetBindingGlyph`).

**Findings:**

| # | Finding | Severity |
|---|---|---|
| C1 | Hold thresholds: X use 0.30, X exit 0.45, D-pad down prone 0.30, D-pad up loadout 0.35, View panel 0.35, B→prone 0.50, wheels 0.22 | P2 |
| C2 | **Tap actions fire on release** (Y next weapon, LB call, X reload, D-pad up fire mode, D-pad down binoculars). Each tap is delayed by how long the press lasts; reload in particular should feel instant | P2 |
| C3 | `GamePrompt.PadFor` is stale or fixed: `Map → View` (it is the tactical map), `OpenLoadout → hold:DUp`, `Prone → hold:B` (only with HoldCrouchForProne), and it ignores the seated layout and Southpaw | P2 |
| C4 | Loadout / deploy **can't be reached from a vehicle on the pad** (D-pad up is the seat wheel) | P2 (the View proposal fixes it) |
| C5 | R3 sets **Kick and ThirdPersonToggle** together. On foot that's harmless (third-person toggle is vehicle-only), but it should be one mapping per context | P3 |
| C6 | Single prompt chip: no priority rules for two available actions | P3 |

### 2.5 Pause menu

**What exists (code-read):**
- The game's `IngameMenuUi` buttons are rebuilt into a left side panel with three groups (`PauseModel.Group/Order`):
  - RESUME GAME / RESUME DEPLOYMENT · CONTROLS · SETTINGS · OBJECTIVES (Spec Ops)
  - RESTART MATCH|MISSION · NEXT MAP (map list running, **hidden in co-op**) · END MATCH|MISSION|MAP LIST
  - QUIT GAME

  Confirmations with Cancel first and Danger for end/quit. Match info subtitle. The footer shows `A Select · B Resume · View Settings`.
- **Navigation:** MenuNav, scoped to the button column (`InputScope`). B and Start close, and Start passes through to the game's toggle. **View = Settings** (`SettingsTab.OpenStandalone`).
- **CONTROLS reference** (`ControlsScreen`): tabs INFANTRY / GROUND / HELICOPTER / AIRCRAFT / SQUAD. On a pad it shows the pad art with cards from `Layouts.For`; on keyboard and mouse it lists the game's key binds. It opens on the current context.
- **Return routing:** Resume returns to the game or to deploy (RESUME DEPLOYMENT). Settings and Controls return focus to their pause button.
- **Rotation actions:** NEXT MAP and END MAP LIST, with "map N of M" in the confirmations.

**Co-op differences (code-read, RavenM `3d023d5`):**
- The co-op net manager forces `Time.timeScale = 1` every LateUpdate on every client, so **the pause menu does not pause the match in co-op**, for either host or guest. The pause menu doesn't say so.
- **Guest RESTART is silently ignored** (`GuestNoRestart` returns false and only writes a log line). The button is still shown and asks for confirmation.
- **Host END MATCH** ends the match for everyone (decision 5, 11 Dec). **Guest END** leaves the session. NEXT MAP is hidden in co-op.

| # | Finding | Severity |
|---|---|---|
| P1 | Co-op guest RESTART looks available but does nothing | P1 (co-op) |
| P2 | The pause menu doesn't show "match continues" in co-op (time isn't paused) | P2 |
| P3 | The CONTROLS reference and Settings layout tables are the same `Layouts` source as the HUD prompts, so the stale "Map" label is everywhere (T1) | P2 |

### 2.6 Gameplay HUD

**What exists (accepted, preserve):**
- Arcade HUD cluster: compass + objectives, mode-aware (Spec Ops = compass only).
- Health, weapon and ammo with the slot strip, extras chips, squad panel, prompt chip, hitmarker.
- Vehicle HUD (minimal), capture progress, Spec Ops mission panel with notifications and tracked objective, radio device (Spec Ops script + occasional HQ radio in Battle).
- Co-op teammate tags and map arrows.
- Settings: HUD preset (Minimal / Standard / Detailed / Custom), HudScale, HudOpacity, SafeArea, and Show/Opacity/Scale per element. uGUI elements scale with the CanvasScaler (1080 reference, match height). IMGUI overlays (wheels, markers, reticles, hints) scale by `Screen.height/1080` and **ignore HudScale**.

| # | Finding | Severity |
|---|---|---|
| H1 | IMGUI overlays (wheels, aircraft markers, reticles, the button-hints overlay) don't follow HudScale, HudOpacity or SafeArea | P2 |
| H2 | HUD states for vehicles, Spec Ops and death are checked per resolution in the shots (section 3). 21:9 was not captured (no such mode on the laptop) | — |
| H3 | Final HUD styling and gameplay icons were deferred to UX-05 (battlefield-comms D7, UI Kit 2.0 carried-forward list) | scope |

---

## 3. Input mappings and conflicts

### 3.1 Pad, current (0.84.1, Standard layout, code-read + bindings dump)

| Button | On foot | Ground vehicle | Aircraft | Dead / death card | Deploy | Tactical map | Pause |
|---|---|---|---|---|---|---|---|
| LS / L3 | move / sprint | drive | throttle+yaw / roll | — | navigate | list | navigate |
| RS / R3 | look / kick | turret / 1st-3rd | aim / 1st-3rd | — | zoom / zoom levels | cursor / centre | — |
| RT / LT | fire / aim | fire / zoom | fire / zoom | **RT = redeploy** | — (unbound) | zoom | — |
| A | jump | — | — | — | select | Move here (map) | select |
| B | crouch, hold 0.5 = prone | countermeasures | flares | — | back / list | close | resume |
| X | tap reload / **hold 0.3 use** | tap reload / **hold 0.45 exit** | same | — | cycle spawn | hold fire | — |
| Y | tap next weapon / hold 0.22 wheel (LS) | next weapon | next weapon | — | loadout strip | follow me | — |
| LB | tap squad call / hold 0.22 squad wheel | same | tap marker / hold squad wheel | — | prev preset | hold order wheel | — |
| RB | quick grenade | tap next weapon / hold free-look | look around | — | next preset | switch tab | — |
| D-pad ↑ | tap fire mode / **hold 0.35 loadout** | tap seat 1 / hold seat wheel | same | **hold = deploy screen** | navigate | list | navigate |
| D-pad ↓ | prone (binoculars: tap bino / hold prone) | — | — | — | navigate | list | navigate |
| D-pad ←→ | lean | prev / next seat | same | — | navigate | list | navigate |
| **View** | **tap = Tactical map** (Spec Ops: tap on release; **hold 0.35 = objectives panel**) | tap = Tactical map | same | **nothing** (`Tactical.CanOpen` needs alive) | **Presets manager** | close | **Settings** |
| Start | pause | pause | pause | pause | **deploy (one press)** | primary | resume |

### 3.2 Keyboard and mouse

These are the game's own binds, unchanged by Reloaded. The full list is in `bindings-0.84.1.1.txt` from Nick's run. Reloaded-only keys:
- G: grenade;
- on Kit, deploy and startup screens, M = View, F = Y, Del = X, Tab = X, Z/C = LB/RB, Q/E = regions, Enter = primary.

In gameplay the game's **M = full map** and **Tab = scoreboard / objectives** stay. There is no tactical-map key (T5).

From the bindings dump (Nick's config): Use = F, OpenLoadout = Return, Map = M, Call = G, SquadLeaderKit = B, Scoreboard = Tab, Seat 1-7 = F1-F7. **Countermeasures and FireMode are both X** (a duplicate in the game's own defaults, not caused by Reloaded). Settings: MapButton = Toggle, AimButton = Toggle, CrouchButton = Toggle, Deadzone 0.12, TacticalMap = True. Because the tactical map has no keyboard key, its footer shows Kit aliases (Del, F, Tab) that are not gameplay binds; Tab collides with the scoreboard (T5, D8).

### 3.3 Conflicts and hazards

1. **Wheel input leakage** (R1).
2. **Spec Ops hold View** (objectives panel) is the only existing View hold, and it collides with the proposed Hold View = Deployment (section 4).
3. **View means four things today:** gameplay → tactical map, deploy → presets, pause → Settings, Kit screens → "More". The proposal keeps the menu meanings and changes only the gameplay one.
4. **Tap-on-release latency:** every dual-purpose button (Y, LB, X, D-pad ↑/↓, View in Spec Ops) delays its tap.
5. **Five hold thresholds:** 0.22 / 0.30 / 0.35 / 0.45 / 0.50 s.
6. **Mode switches across a held button:** `startFromMenu` guards Start, and MenuNav swallows the frame the input scope changes. No general "consumed until release" latch exists. A hold that opens a screen relies on `Pressed` being a one-frame edge.
7. **No loadout from vehicles on the pad** (C4).
8. **Keyboard hints for pad-only surfaces** show invented keys (wheel hint bar, tactical footer). Either show real binds or hide hints that have no keyboard equivalent.
9. **Trace timing:** hold D-pad ↑ fired OpenLoadout at ~315-350 ms and the release landed inside deploy with no action (good, but by luck of edge handling, not by a latch). Y taps of 100-166 ms switched weapon on release, so tap latency equals the press length.

---

## 4. View button proposal: reconciliation

Nick's proposal: **Tap View = Tactical Map (open/close); Hold View = Deployment and Loadout; View on the death screen = Deployment immediately; View in Deployment = preset manager (unchanged); Start = pause (unchanged); RT on the death screen = redeploy (unchanged).** Keyboard and mouse bindings and native gameplay are preserved.

| Context | Today | Proposed | Conflict / risk | Resolution |
|---|---|---|---|---|
| Gameplay (all modes except Spec Ops) | tap (on **press**) = tactical | tap (on **release** < hold time) = tactical, hold = deploy | The tap must now wait for release (~80-150 ms later) | Resolve on release. Show a hold-progress ring on a HUD View hint after 0.15 s so the hold is discoverable |
| Spec Ops | tap = tactical, **hold 0.35 = objectives panel (peek)** | hold = deploy | **Direct conflict** | **D1:** drop the pad peek. The tactical map opens on OBJECTIVES in Spec Ops, the HUD mission panel stays, and Tab still peeks on the keyboard. Alternative: peek on D-pad ↓ hold. Recommended: drop |
| Seated (vehicles) | tap = tactical, **no loadout on pad** | tap = tactical, hold = deploy | New capability. Deploying while alive is the game's own respawn behavior (same as hold D-pad ↑ on foot today) | Keep native behavior; the deploy button already shows the alive-respawn state |
| Full map open (from squad wheel) | View closes it | View closes it (on press) | none | unchanged |
| Tactical map open | View or B closes (on press) | **View press closes**, no hold | Holding View inside the map shouldn't open deploy over it | Close on press. A hold that started in the map is consumed (latch) |
| Wheel open | View acts (tactical) | View ignored | Part of R1 input lock | Radial input lock |
| Dead, death card | nothing; hold D-pad ↑ = deploy | **View press = deploy at once** (no hold) | The same press must not reach the deploy screen as View = Presets | Consumed-until-release latch, with a test |
| Deploy screen | View = presets | unchanged | Releasing a held View after a hold-open | The latch blocks the release and the rest of the press |
| Pause | View = Settings | unchanged | — | — |
| D-pad ↑ | tap fire mode / hold loadout | **D2:** remove the hold, so fire mode fires on press | Players used to hold D-pad ↑ | Recommend removing it (one way to open deploy, faster fire mode). Alternative: keep it as an alias for one release |
| Death card prompts | `RT Redeploy · hold D↑ Change loadout / Deploy screen` | `RT Redeploy · View Change loadout / Deploy screen` | — | DeathModel.Prompts + tests |
| HUD / Layouts / Controls ref / Settings > Layout | "View = Map", "D↑ hold: loadout" | "View: Tactical map · hold: Deploy" | Labels in five places | Fix in one table (`Layouts`), `GamePrompt.PadFor` (`OpenLoadout → hold:View`, `Map → View`) and DeathModel |
| Settings | `Controls.MapButton` (Hold/Toggle, only with the tactical map off) | MapButton keeps working only with `TacticalMap` off | With TacticalMap off, should hold View open deploy or the game map? | **D3:** with TacticalMap off, View keeps the legacy game-map behavior and hold View still = deploy; MapButton only offers Toggle there |
| Keyboard and mouse | M = full map, game OpenLoadout key, Tab = scoreboard | unchanged | none | Preserved (Nick). Optional tactical key = D8 |
| Co-op | same as solo | same | Deploy while alive in co-op uses the same native path (verified in UX-04c co-op) | No networking change |

**Hold time:** recommend **0.40 s** for View (deliberate: opening deploy while alive kills and respawns the player) and one shared constant for "commit" holds. Wheels keep their 0.22 s.

**Implementation shape (for approval, not built):** a pure `TapHoldModel` (press → pending; release before T → Tap; time ≥ T → Hold, once; any context change → Cancel; consumed until release), unit-tested, and used for View first and then the other dual-purpose buttons.

---

## 5. Representative captures

See `shots/` in the zip. Shots are named `HHMMSS-NNN-<mode>-<state>.jpg` (converted from PNG at quality 88) under `<width>x<height>/`.

| Section | Shots (1080 numbering; 1280×800 has the same states) |
|---|---|
| HUD per mode | 001 Battle foot, 054 Battle seated, 109 Spec Ops; 800: 035, 089, 145 |
| Radials | 002-008, 055-062 (059 = live 6-seat wheel), 110-116 |
| Tactical map | 010-012, 064-066, 118-121 (121 = Spec Ops OBJECTIVES) |
| Spec Ops hold-View panel | 122, 158 |
| Death card (fixture) | 013, 067, 123 |
| Pause + controls reference | 014-019, 068-073, 124-129 |
| Glyph sets | 020-034 (Battle), 074-088 (seated), 130-144 (Spec Ops) |

Logs in the zip: `ux05a/bindings-0.84.1.1.txt`, `ux05a/input-trace.txt`, `log-0.84.1.1.txt`.

---

## 6. Radial states incl. seat counts

Observed (Manually verified in game through the tour, Nick's run):

- **Weapon wheel** (002/003): text-only labels taken raw from the weapon names: "SPEC_HK417", "2 2011", "SQUAD LEADER KIT". Disabled segments are very faint. The title sits right under the top of the screen and has low contrast over bright scenery.
- **Squad wheel** (004/005): same component, centred; center release = cancel (input trace: LB released at centre → `cancel`).
- **Live seat wheel, 6 seats** (059, 800: 094): labels are the raw seat names: "Driver Seat", "Gunner Seat", "Passenger Seat (1)", "(2)", "(3)" and one "Passenger Seat" without a number. The current seat has a check. Labels sit straight over the vehicle with no backing, so they are hard to read against the hull.
- **Fixtures 2 / 4 / 7** (060-062): the ring divides evenly, so slot positions move with the seat count (driver is not always in the same place); at 7 seats the labels crowd but do not overlap at 1080 or 800.
- **Hint bar on keyboard/PC glyphs** shows invented keys for pad-only wheels ("Wheel Pick · F Release to choose · Tab Release…"). On pad glyphs the hint is correct ("Pick · ↑ Release to choose · Center = cancel").
- Code-read issues confirmed by the trace: no B cancel, other buttons still act while a wheel is open (R1), disabled hover keeps the previous selection (R2), no hysteresis (R3), fixed 0.5 dead zone, the Y wheel picks with the left stick.

These feed UX-05c (input lock, icons, fixed slots, seat role labels) and UX-05d (seat naming).

## 7. Tactical map and squad-command workflows

Observed:

- **Battle, no squad** (010/064): left column says "No squad yet. Aim at a friendly soldier, hold LB and pick Recruit." The rest of the column is empty space. The map is the game minimap with Reloaded markers; legend "You · Capture area".
- **Cursor and order wheel** (011/012): the order wheel opens on the target, but near the map edge it is **clipped** (label "Flag G" cut off). It opened with no squad (artefact), which shows the wheel does not check for an empty squad.
- **Spec Ops OBJECTIVES tab** (121, 800: 157): objective list + map with objective marker; the focused objective also appears again as a details card below the list (reads as a duplicate row). Footer on keyboard: "Click Untrack · ↑↓ Select · Del Hold fire · F Follow me · Tab Order here · Esc Close · Wheel Map cursor".
- **Keyboard prompts are pad actions with invented keys**: Del / F / Tab / Wheel are the Kit screen aliases, not real gameplay binds, and Tab is also the game's scoreboard. **View is missing from the footer** even though View closes the map.
- **Stray white arrow** at the top-left corner of the map in every tactical shot, both modes and resolutions. Unidentified; probably a marker with no position yet. Outstanding.
- 1280×800: the layout fits; the map stays square and centred, no clipping apart from the order wheel.
- **Input trace:** View taps of 17-200 ms opened and closed the tactical map correctly in Battle (on press). In Spec Ops the tap opened it on release, and a 1050 ms hold showed the objectives peek and did not open the map, as code-read.
- Battle Plan is unreachable (D4). Guest orders could not be checked (no co-op run).

## 8. Pause and HUD across modes

Observed:

- **HUD on foot** (001/109): Arcade cluster unchanged: compass with flag strip and tickets (Battle) or objective (Spec Ops), squad + health bottom left, weapon card bottom right, Spec Ops Field Comms card top left. Good separation at 1080 and 800.
- **HUD seated as passenger** (054/089): vehicle card "MUDSKIPPER · PASSENGER · 100%" with six seat dots (current filled); weapon card hidden as there is no weapon. Clean.
- **Spec Ops hold-View panel** (122): mission objectives panel replaces the Field Comms card; text "Track another in the pause menu · OBJECTIVES". This is the hold that conflicts with the proposed hold View = deploy (D1).
- **Death card** (013/067/123): killer card top left, "REDEPLOY AT E in 1 s" bottom centre, prompt "Hold [D↑] Change loadout" on pad; the D-pad glyph is tiny and dim. On keyboard it reads "Enter Change loadout". (RT Redeploy is absent only because of the fixture.)
- **Pause** (014/124, 800: 160): left column RESUME / CONTROLS / SETTINGS / (Spec Ops: OBJECTIVES, RESTART MISSION, END MISSION) / QUIT; version footer. The scrim barely dims the game on the right. The KBM footer lacks Settings.
- **Controls reference** (015-019): every tab renders; the pad layout still labels View as **"Map"** and D-pad ↑ hold as loadout. These are the labels UX-05b changes.
- **Glyph sets**: Xbox and PS4 glyphs swap correctly on the HUD, wheel, tactical map, death card and controls reference. PC glyphs show the keyboard aliases noted above (wheel hint, tactical footer).
- Co-op pause differences are code-read only (section 9).

## 9. Co-op interaction differences

| Area | Host | Guest | Source |
|---|---|---|---|
| Squad orders (wheel, tactical map) | The game's own `SquadOrder*` on its squad | Postfixes send `coop_order` (Follow/Move/Enter/Commandeer/Exit/HoldFire/FireAtWill/Recruit) and the **host applies** them to the guest-led squad. Capture/Defend are sent as Move | RavenM `CoopSquads.cs` |
| Recruit | native | `CallToSquad` prefix picks the aimed friendly bot and asks the host | RavenM |
| Seats | native | Host arbitrates same-seat races; a guest can't take a human's seat | RavenM `CoopSeats.cs`, `SeatStep` prefix |
| Tactical map | own squad + CO-OP PLAYERS section | own AI only + CO-OP PLAYERS | `Tactical.ReadCoop` |
| Enemy intel (HQ radio) | hears armor/aircraft intel | does not (temporary limitation, Nick 12 Dec) | `HqRadio` |
| Pause | does **not** stop time | does not stop time; RESTART ignored | `IngameNetManager.LateUpdate`, `GuestNoRestart` |
| End | END MATCH ends it for everyone (confirm) | END leaves the session | M03 decision 5 |
| Next map | hidden | hidden | `Extras` |
| Deploy while alive (hold View) | native | native through RavenM (UX-04c co-op check passed) | |

UX-05 keeps the networking unchanged. Every proposed change is local UI or local input. **Two-machine verification is needed** for: hold View deploy, tactical map orders from the guest, the seat wheel on a guest, and pause labels. The desktop must be on the same build (mount BazziteShare first).

## 10. Reusable components, constraints and risks

**Reuse:**
- Kit / KitControls (Kit 2.0)
- MenuNav + InputScope
- PromptModel / PromptView / ImguiKit.HintBar / Glyphs
- Wheel + WheelModel
- MapMarkers, the game minimap, TacticalModel, SquadOrders
- SeatCaps / SeatStep
- Layouts (one button table)
- EquipmentList thumbnails (weapon art)
- MapMarkers vehicle icon rasters
- Icons (Lucide registry, extensible for UX-05)
- HudCluster (preserve), RadioComms (preserve)

**Constraints:**
- mcs: no local functions.
- New `[HarmonyPatch]` classes must be added to `PatchAll`.
- Native `SteelInput` binds stay authoritative for keyboard and mouse.
- No enemy information beyond `visibleOnMinimap` / `BlitVehicle`.
- No new RavenM packets without approval.
- No squad chatter, no voice (ElevenLabs is out of scope).
- Keep UX-03 / UX-04 screens and the Arcade HUD unchanged.

**Risks:**
1. **Tap/hold re-timing** changes muscle memory. Mitigate with one model, tests and an input-trace check.
2. **Release leaks across screen changes** (death → deploy → presets). Mitigate with the consumed-until-release latch and tests.
3. **IMGUI wheel art:** drawing sprites in IMGUI per frame. Mitigate with cached textures, measured with the existing PerfTrace.
4. **Workshop vehicles** with odd seat names or counts (up to 7+ seats) need fixed-slot layouts to degrade gracefully.
5. **Battle Plan re-entry** touches a native UI that UX-04 hid (D4).
6. **Co-op** can't be verified while the desktop share is down.

## 11. Proposed implementation sequence and acceptance criteria

Small, independently testable releases from the 0.84.1 checkpoint, numbered 0.85.x.

| Release | Scope | Acceptance criteria |
|---|---|---|
| **UX-05b** 0.85.0 Input foundation + View | Pure `TapHoldModel` with tests. View tap = tactical, hold 0.40 = deploy, death View = deploy, tactical/full-map close on press, consumed-until-release latch. D-pad ↑ per D2. Spec Ops peek per D1. Labels in Layouts, PadFor, DeathModel, Controls ref, Settings Layout, with Xbox/PS/KBM glyphs | Trace shows tap < T opens the tactical map on release and hold ≥ T opens deploy exactly once. No presets or Settings open from the same press (test + trace). RT redeploy unchanged. KBM unchanged (bindings dump diff = none). Seated hold View works. Co-op host+guest check |
| **UX-05c** 0.85.1 Radial component | Radial input lock (B cancel; A/X/RT/LT/D-pad/R3 blocked while open), hover-disabled = no selection, hysteresis, configurable dead zone, fixed slot layouts, icons (weapon art, Lucide orders, seat-role icons), one hold constant | `WheelTests` cover hysteresis, disabled hover and the lock. Trace: no jump, crouch or fire events while a wheel is open. Shots 1080/800 + glyph sets. Weapon / squad / seat (2/4/7) / tactical wheels look the same |
| **UX-05d** 0.85.2 Vehicles + interactions | Seat role labels (Driver / Gunner N / Passenger N + vehicle name), unified X use/exit hold, interaction prompt priority (one primary + secondary line), tap actions on press where there is no hold alternative | Enter/exit/switch journeys measured. Prompts correct per device. Workshop vehicle with many seats captured |
| **UX-05e** 0.85.3 Tactical map | Battle Plan entry (D4), shared map frame/zoom with deploy (RS/R3 consistency, D5), optional KBM key (D8), movement while open (D9) | No new enemy info (code review + shots). Orders from pad and mouse. Co-op guest orders reach the host |
| **UX-05f** 0.85.4 Pause | Co-op labels: guest RESTART hidden or explained, "match continues" note. Controls reference reflects new bindings | Host/guest shots. Confirm flows unchanged in solo |
| **UX-05g** 0.85.5 HUD + icons | Final HUD styling pass on the accepted cluster (no structural change); IMGUI overlays follow HudScale/Opacity/SafeArea | Overlap matrix at 16:9 / 16:10 (21:9 if a mode exists). No changes to the compass/objectives design |
| **UX-05h** exit | Exit report, checkpoint, rollback | All of the above verified in game, labelled strictly |

Each release ends with the Shift+F6 tour (extended per release), a zip review and Nick's go.

## 12. Decisions requiring approval

| # | Decision | Recommendation |
|---|---|---|
| D1 | Spec Ops hold View (objectives peek) conflicts with hold View = deploy | Drop the pad peek; the tactical map opens on OBJECTIVES in Spec Ops; Tab keeps the keyboard peek |
| D2 | D-pad ↑ hold = loadout after View takes over | Remove it (fire mode on press) |
| D3 | View behaviour with the tactical map turned off | Tap = legacy game map, hold = deploy |
| D4 | Battle Plan has no entry point since UX-04 | Add it as a tab in the tactical map. Co-op behaviour is checked on two machines before shipping |
| D5 | Tactical map zoom controls differ from deploy (LT/RT vs RS) | Align on deploy (RS zoom, R3 reset), keep LT/RT as aliases |
| D6 | Hold time for View | 0.40 s, plus a HUD hold ring |
| D7 | Wheel visuals | Keep the open-centre ring (approved), add icons, fixed slot positions |
| D8 | Keyboard key for the tactical map | None by default (preserve KBM); optional rebindable key |
| D9 | Movement while the tactical map is open | Keep it as now (stand still); revisit after playtesting |
| D10 | Tap actions on press vs release (reload, next weapon) | On press where no hold alternative exists; dual-purpose buttons stay on release |
