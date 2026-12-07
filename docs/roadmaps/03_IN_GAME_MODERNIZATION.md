# Roadmap 03: In-game and frontend modernization (v0.44 to v0.64)

> **Renumbered 7 Dec 2026.** The version numbers in this file are the original ones. The design system releases now come first; see [03a_DESIGN_SYSTEM.md](03a_DESIGN_SYSTEM.md) for the new numbers.

Dec 7, 2026 · @Nick

## Summary

The next milestone, **In-game and frontend modernization**, makes the whole run from launch to deploy to play to match end look and behave like the Reloaded frontend. I propose **eleven small releases, v0.44 to v0.54**, in place of the seven in Nick's proposal. Your order holds (deploy, weapon browser, infantry HUD first). The changes:

- **Saved loadouts get their own release (v0.46).** The browser is big enough without them.
- **HUD customization is split out (v0.48).** It ships with HUD scale and safe areas, because every later HUD needs them.
- **Tactical is split in two.** Wheels and markers come first (v0.50), then the strategy map (v0.51), which is the riskiest piece.
- **Match lifecycle is split in two.** Loading and death come first (v0.52), then results and map list transitions (v0.53).

The new design layer this needs is small: an **in-game HUD kit** next to the existing menu Kit, both reading one set of design tokens. It is described under Architecture.

**What needs Nick's review before any code:** the wireframes for v0.44 to v0.48 (deploy, equipment browser, saved loadouts, infantry HUD, HUD settings). They are on the [in-game wireframes canvas](https://claude.ai/artifact/9GLaDg36RXBAgr3FhX1zbp). Later releases (vehicle HUD, tactical, lifecycle screens) get their wireframes before their own release starts, so they can use what we learn from the first ones.

Status labels are the same as before: Implemented, Built, Manually verified in game, Automated-test verified, Untested. Backlog statuses are Complete, Partial, Not started, Infeasible, Rejected and Superseded.

## Where we stand

The consolidation milestone (v0.36 to v0.43) closed every architecture item from the v0.35 review except two: moving the weapon picker onto KitScreen, and restyling the IMGUI overlays with the Theme. Both now sit inside this milestone. What is left from the review is almost entirely the in-match experience, which is what Nick's proposal targets.

| Source | Done since the review | Still open, now in this roadmap |
| --- | --- | --- |
| [v0.35 overview for review](https://claude.ai/artifact/77FuPsKGoGisKfx8H92ecu), known debt | Unified settings, IMGUI Mod Settings retired, controller spec, debug off by default, fewer rescans, README still old | IMGUI overlays off-Theme (v0.50), hidden game screens (ongoing), README (v0.54) |
| v0.35 overview, incomplete features | Settings in pause (v0.38), map list ownership (v0.41) | Deeper deploy redesign (v0.44), team editor slot moves and team files (v0.56), map list resume (v0.59), PS/8BitDo and Win/macOS testing (v0.64) |
| v0.35 overview, still stock or reskinned | Pause menu rebuilt with match info (v0.42), Mod Settings panel gone | HUD (v0.47), squad map (v0.51), loading (v0.52), victory and scoreboard (v0.53), Campaign, Mods page, key bindings, map editor, save config (v0.60) |
| [Consolidation roadmap](https://claude.ai/artifact/XLJhETvYDq6MuRTNdSNfzf), section 7 items | On-screen keyboard ready for search | Search and previews (v0.45), HUD slots (v0.47), loading/death/victory (v0.52, v0.53), saved loadouts (v0.46), imagery (v0.62) |
| Your modernization proposal | Nothing yet | All of it, mapped release by release below |

**What the code can reach.** I checked the game's code for each data source the concepts use.

- **Reliable:** player health, ammo and reserve, weapon name, reload progress, flags and owners, battalions and tickets, elapsed time, and squad members. Per-soldier kills, deaths, flag captures and vehicle kills are on the scoreboard entries, so the results screen can show real stats.
- **Also reliable:** the killer's name (the game's kill camera gets it), and real loading progress, which the game already measures but only draws as a thin bar.
- **Vehicles:** health, ammo, seats and countermeasures are reliable for every vehicle. The game's helicopter and plane HUDs already compute heading and pitch/roll guides. Speed and altitude can be measured from the vehicle's physics body.
- **Not reliable:** throttle exists only for vanilla planes and helicopters, so modded vehicles get the generic fallback.
- **Uncertain:** turret orientation needs a probe per turret type.

**Remaining debt that affects this milestone:**

- The deploy screen still re-uses the game's LoadoutUi and minimap parts. Picks must keep going through LoadoutUi.WeaponSelected, so team restrictions and the v0.36 fixes stay intact.
- Hidden game screens still run under ours.
- Linux is the only platform tested in game.

## Architecture

The consolidation work already gives this milestone most of its foundation. One new piece is needed: an in-game HUD kit beside the menu Kit. Everything else is extended, not rewritten.

**Already in place, reused as is:**

- **Menu Kit:** KitScreen stack, KitList, SettingsPanel, MapGrid, ActionMenu, RenameBox (on-screen keyboard), header tabs and prompt bar.
- **Settings registry:** one definition per setting, used from the frontend and pause. Every new HUD option is a registry entry, not a new screen.
- **Input:** UiInput (last device, key injection), UiRules (prompt order and key names), the controller spec, and MenuNav spatial focus.
- **Pure models with tests:** PauseModel, MapListModel, LoadoutRules and the rest. New screens follow the same split: a pure model with tests, plus a thin Unity view.

**Extended (shared presentation services):**

- **Theme tokens.** Today Theme.cs holds colors. It gains a type scale, spacing, status colors (good, warning, critical) and team colors. A `ThemeGui` helper hands the same tokens to IMGUI code, so wheels, reticles and markers stop carrying their own colors.
- **Icons.** One icon set for objectives, soldiers, vehicle classes, squad orders and team ownership. Each icon is one embedded PNG, usable as a Sprite (uGUI) and a Texture2D (IMGUI). Deploy, HUD, markers and the tactical map all draw from it.
- **Glyphs.** No change: the Xbox/PS art already works for both.
- **UI scale and safe area.** Two registry settings, read by the menu Kit (CanvasScaler) and the HUD kit alike.
- **Game adapters.** Small readers that turn game state into plain fact structs, as PauseMenu's ReadFacts already does: MatchFacts, PlayerFacts, VehicleFacts, SpawnFacts. Views read facts and never touch game objects, which keeps the models testable.

**New: the in-game HUD kit.** One uGUI canvas ("RF Hud") that sits under the Kit screens.

- **Elements.** Each element (health, ammo, objectives and so on) has a screen anchor, plus visibility, opacity and scale from the registry.
- **Updates.** Elements refresh their text only when a value changes, at a fixed rate (10 Hz for most).
- **Widgets.** A few shared ones: StatusPanel, Bar, Counter, Pill, PromptChip.
- **Replacing stock HUD.** The game's IngameUI can hide its 12 elements one at a time (HideElement), so we replace stock parts one by one. Turning ours off brings the stock ones back.

**IMGUI decision.** The new HUD panels use uGUI, not IMGUI. The reasons:

- IMGUI lays out every frame and allocates.
- uGUI scales with the CanvasScaler, fades with a CanvasGroup, and costs nothing when values don't change.

Reticles, markers and the radial wheels stay IMGUI, because they draw shapes at world positions every frame. They adopt Theme tokens and icons through ThemeGui in v0.50. Moving the wheels to uGUI is decided in v0.50 after a performance check, not assumed.

**What we avoid:** a generic widget framework, data binding, or a layout engine. Each new component gets built when a release needs it, and is promoted to the kit only once two screens use it.

## Releases v0.44 to v0.54

Each release starts only once the one before it is Manually verified in game. Every release runs the full regression checklist, plus its own checks below. A release that grows past one testing session gets split.

```
Deploy and loadout:  v0.44 Deploy screen -> v0.45 Equipment browser -> v0.46 Saved loadouts
HUD:                 v0.44 -> v0.47 Infantry HUD -> v0.48 HUD settings, scaling -> v0.49 Vehicle HUD
Tactical:            v0.48 -> v0.50 Wheels and markers -> v0.51 Tactical map
Match lifecycle:     v0.44 -> v0.52 Loading and death -> v0.53 Results, map list flow
All lanes:           -> v0.54 Integration and regression (fixes only)
```

The releases run in version order, one at a time. The lanes show what each one builds on, so a slip in one lane doesn't block another.

### v0.44 Deploy screen

- **Objective:** one Reloaded deploy screen that answers "where do I spawn, with what, and how is the battle going" at a glance.
- **Scope:**
  - Header: DEPLOY, mode and map, score, tickets and time.
  - Loadout column with weapon images. Large gear is shown as one row spanning gear 4 and 5. Grenade and binocular rows are included.
  - Battlefield map: themed spawn icons in team colors, a pulse on contested points, and the selected point marked.
  - Spawn list: owner, contested, front line, and vehicles waiting by type. A selected-location panel sits under it.
  - Map list line ("Map 2 of 5, next: Citadel").
  - DEPLOY is distinct from RESPAWN. Respawn only appears while alive, behind a confirm.
  - Layouts for 16:9, 16:10, 21:9 and short screens.
  - Map zoom and pan, if the probe works.
- **Depends on:** v0.43.
- **Reuses:** Kit, Theme, the MatchFacts reader from the pause menu, LoadoutRules, ExtraSlots, and the spawn-list logic in Deploy.cs.
- **Risks and limits:**
  - The game's LoadoutUi and MinimapUi stay the owners. Picks go through LoadoutUi.WeaponSelected and spawns through MinimapUi.SelectSpawnPoint, so team rules and the v0.36 fixes hold.
  - Maps with no minimap image need a plain fallback.
  - The screen opens the instant you die, so the stock screen must never flash.
  - Zoom depends on the minimap texture resolution.
- **Acceptance:**
  - Every v0.36 loadout check passes.
  - Spawning works at any point with the pad and with the mouse.
  - Spawn statuses match what the game shows.
  - No stock flash on death or match start.
- **Regression tests:**
  - New pure SpawnModel tests: letters, status text, sorting.
  - LoadoutRules tests unchanged.
  - Manual deploy and loadout checklist.
- **Deferred:** loadout presets (v0.46), the new weapon browser (v0.45), and a remembered spawn preference (backlog).

### v0.45 Equipment browser

- **Objective:** one browser component for picking equipment, used by the player loadout and the team editor. It replaces WeaponPicker and moves it onto KitScreen, which closes the last consolidation item.
- **Scope:**
  - Contexts: player slot (equip) and team weapons (enable or disable, with bulk actions).
  - Search with the on-screen keyboard.
  - Favorites and Recent tabs.
  - Pack filter.
  - Sorting by name, type, damage and fire rate.
  - Details pane with real stats: damage, fire rate, magazine, reload, range class.
  - Clear states: equipped, favorite, restricted (with the reason), and from a missing pack.
- **Depends on:** v0.44, for the loadout column it opens from.
- **Reuses:**
  - KitScreen, KitList, RenameBox and the pick preview from v0.36.
  - The game's weapon list and its private ShouldRemoveWeapon check.
  - TeamEditor's weapon tab, which becomes a context of the browser.
- **Risks and limits:**
  - Stats come from Weapon.configuration and projectile damage. Modded weapons can leave them empty, so the pane says "not listed" instead of 0.
  - Previews are the game's 2D weapon images. 3D previews are deferred.
- **Acceptance:**
  - Same picks as v0.36, with the same EQUIPPED and focus behavior.
  - Search finds by name and pack.
  - Team restrictions are honored in all slots.
  - Mouse, keyboard and pad all work.
- **Regression tests:**
  - New pure EquipmentQuery tests: filter, search, sort, states.
  - Full loadout checklist.
  - Team editor weapon checks.
- **Deferred:**
  - Vehicle assignment context (v0.56).
  - 3D weapon previews (backlog).

### v0.46 Saved loadouts

- **Objective:** save, name and apply full loadouts (all seven slots) from the deploy screen. Presets are global by default and can optionally belong to an army.
- **Scope:**
  - The two-column screen from the wireframe: preset list on the left, slot-by-slot compatibility preview on the right.
  - Filters on LB/RB: All presets, Compatible, This army.
  - **Saving:** type a name and press Start. Association and "default for this army" sit under a closed Optional section.
  - **Managing:** edit equipment, rename, duplicate, delete, change association, set or clear the army default. These live in the View menu, with Y for edit and X for delete.
  - **States**, each shown with an icon and a word, never color alone: OK, equipped, restricted, missing, default, in use.
  - **Defaults and memory:** an optional default preset per army. The last used loadout is remembered per army, or per config and team when the army can't be identified.
  - **Applying:** each slot is checked against the team's weapon rules and the game's loadout rules (LoadoutRules). If anything is unavailable, a confirm dialog lists it before applying. Unavailable slots keep the current item. The saved preset is never changed or substituted.
  - Presets survive removed configs and Workshop content. Weapons are saved by name plus source pack and Workshop ID, so a missing item can be named and comes back when the pack is reinstalled.
  - Saved files live in BepInEx/Reloaded/Loadouts.
- **Army identity (checked in the game code):**
  - Ravenfield has no permanent army ID. A team has a name (default EAGLE or RAVEN), and is marked with the team file it was loaded from, if any.
  - The association key, in order: the team file name, then a custom team name, then config plus side for default teams.
  - Global presets need no key, so they stay portable. An association only adds a filter and a default; it never hides a preset from All.
  - Renaming a team or deleting its file leaves its presets in All, marked "army not found".
- **Depends on:** v0.45.
- **Reuses:** RenameBox, ActionMenu, LoadoutRules, the equipment browser (for editing slots), and the key=value file format from map lists.
- **Risks:**
  - Applying a preset is up to seven picks through WeaponSelected, so large gear moves must happen in a safe order. LoadoutRules plans that order and the tests cover it.
  - Matching by team name can collide if two different armies share a name. Team file names are preferred for that reason.
- **Acceptance:**
  - A global preset applies the same way on two maps and on both sides.
  - The filters show the right sets for a team-file army, a renamed army and a default team.
  - A preset with a restricted item asks first, then applies the rest, and the saved file is unchanged.
  - The army default and the last used loadout come back after a game restart.
- **Regression tests:**
  - Pure LoadoutPreset tests: parse and write, association keys, filters, validation states, apply order, missing-pack handling.
  - The loadout checklist.
- **Deferred:** clipboard import and export of presets (backlog E17).

### v0.47 Infantry HUD

- **Objective:** a modern on-foot HUD on the new HUD kit, Standard layout only.
- **Scope:**
  - Health.
  - Weapon, magazine, reserve, fire mode and reload progress.
  - Grenade and binocular slots with counts and button glyphs.
  - Gear slots.
  - Objectives bar: flags with owners, plus the capture state for the flag you are on.
  - Score: tickets, battalions or points.
  - Squad members and the current order.
  - Interaction prompts.
  - A restyled hitmarker.
  - Stock elements are hidden one by one as ours replace them. One switch restores the stock HUD.
- **Depends on:** v0.44, for MatchFacts and the icons.
- **Reuses:** Theme tokens, icons, Glyphs, adapters, and the IngameUI element toggles.
- **Risks and limits:**
  - Frame cost: the budget is under 0.3 ms per frame, measured with the F8 overlay.
  - Weapons with infinite ammo.
  - Game modes with no flags.
  - Ravenscript mods that draw their own HUD.
  - The kill feed and damage direction stay stock in this release.
- **Acceptance:**
  - Every value matches the stock HUD over a full match.
  - Readable at 1080p and on a TV at 3 m.
  - No allocations per frame while values are unchanged.
- **Regression tests:**
  - Pure HudModel tests: formatting, infinite ammo, mode without flags.
  - Manual on-foot checklist.
- **Deferred:** kill feed and damage direction redesign (backlog, after v0.53).

### v0.48 HUD settings and scaling

- **Objective:** players tune the HUD for a desktop, a TV or a handheld without separate versions.
- **Scope:**
  - Presets: Minimal, Standard, Detailed and Custom.
  - Per-element visibility, opacity and scale.
  - Global HUD scale and opacity.
  - Safe-area margins.
  - Menu UI scale, applied to the Kit too.
  - A live preview in Settings, under HUD & RETICLES.
- **Depends on:** v0.47.
- **Reuses:** the settings registry, SettingsPanel, and the reticle preview approach from v0.34.3.
- **Risks:** large scales can make elements overlap, so the kit clamps each anchor area.
- **Acceptance:**
  - Each preset matches its wireframe.
  - Settings persist and apply live in a match.
  - Restore defaults works.
- **Regression tests:**
  - Settings registry tests for the new entries.
  - Manual HUD checks at 3 scales and 2 aspect ratios.
- **Deferred:** contrast, reduced motion and color-independent status (v0.61).

### v0.49 Vehicle HUD

- **Objective:** a vehicle HUD on the same kit, with a generic fallback for any modded vehicle.
- **Scope:**
  - All vehicles: health, weapon, ammo, reload, seat occupancy and countermeasures. This is also the fallback for modded vehicles.
  - Ground: a turret direction indicator relative to the hull.
  - Planes and helicopters: heading, speed, altitude, and throttle where the game exposes it.
  - Boats: speed and passengers.
  - Gunner seats: weapon and ammo, and which way the turret points.
  - Replaces Reticles.DrawStatus.
  - Controls and aiming are untouched.
- **Depends on:** v0.48.
- **Reuses:** the HUD kit, VehicleFacts, the game's HelicopterHud and PlaneHud math, and Reticles.
- **Risks and limits:**
  - Throttle is only readable for vanilla aircraft.
  - Turret direction needs a probe per turret type. If the probe fails for a type, the indicator is left out for it.
  - Speed and altitude come from the physics body, so they are reliable.
- **Acceptance:**
  - Correct values in every vanilla vehicle and two modded ones.
  - No change in how vehicles control.
- **Regression tests:**
  - Pure VehicleHudModel tests: units, fallback choice.
  - Manual vehicle checklist.
- **Deferred:** a full attitude ladder (pitch lines) for planes (backlog).

### v0.50 Wheels and markers

- **Objective:** the weapon, seat and squad wheels and the markers become one family with Reloaded styling.
- **Scope:**
  - Shared ring drawing, theme colors, icons and glyph prompts.
  - A center label showing the highlighted choice.
  - The same open, confirm and cancel rules for every wheel, per the controller spec.
  - Objective and vehicle markers use the shared icons.
  - Contextual orders: the squad wheel offers "get in" when looking at a vehicle.
- **Depends on:** v0.44 (icons), v0.48 (scale).
- **Reuses:** Wheel.cs, Wheels.cs, Markers.cs and ThemeGui.
- **Risks:** a uGUI rewrite of the wheels only if IMGUI costs too much at HUD scale. This is measured first.
- **Acceptance:** every wheel behaves identically to today, apart from its look.
- **Regression tests:**
  - Pure WheelModel tests: sector from stick, cancel zone.
  - Manual on-foot and vehicle checks.
- **Deferred:** none.

### v0.51 Tactical map

- **Objective:** a Reloaded squad and strategy map in place of the stock one.
- **Scope:**
  - A Kit screen over StrategyUi, sharing the MapView from v0.44: icons, zoom and pan.
  - Squad list with each member's state.
  - Orders: go here, follow, hold, get in.
  - Vehicle and objective markers.
- **Depends on:** v0.44, v0.50.
- **Reuses:** MapView, the icons, and the game's squad order calls.
- **Risks and limits:**
  - StrategyUi internals are the least understood part of the game's UI. A probe comes first.
  - If orders can't be driven reliably, the release ships a restyle of the stock map instead. That outcome is marked Partial in the backlog.
- **Acceptance:** every order works from the pad and the mouse, and the squad follows it.
- **Regression tests:**
  - Pure order-state tests.
  - Manual squad checklist.
- **Deferred:** squad management across multiple squads (backlog).

### v0.52 Loading and death

- **Objective:** no stock screens between choosing a match and dying in it.
- **Scope:**
  - **Loading screen:**
    - The map's own image if it has one, else the theme background.
    - Mode, armies, a settings summary and the map list position.
    - A controller tip.
    - Real progress, from the game's own loading steps.
  - **Death screen:**
    - The killer and their weapon.
    - The redeploy countdown.
    - Open deploy screen.
    - The kill cam picture, as an option.
- **Depends on:** v0.44.
- **Reuses:** Kit, MapGrid thumbnails, the MatchSettings summary, KillCamera.Show and SpawnCountdownUi.
- **Risks:** the loading screen is a separate scene that loads while the game is busy, so the overlay must not stall loading.
- **Acceptance:**
  - Progress only moves when the game reports it.
  - No stock flash.
  - Death to deploy takes no longer than vanilla.
- **Regression tests:**
  - Pure LoadingModel tests: summary text, tips.
  - Manual lifecycle checklist.
- **Deferred:** startup and content loading at launch (v0.62, with the branding work).

### v0.53 Results and map list transitions

- **Objective:** match end leads back into the match system instead of a stock banner.
- **Scope:**
  - Victory or defeat, team scores, and your stats: eliminations, deaths, captures, vehicle kills and duration.
  - A scoreboard tab.
  - **Map list runs:** up next with the map image, the countdown with pause and resume, Next match, End session, and the completed and upcoming matches.
  - **Single match:** Play again, Edit match, Add to map list, and Return to frontend.
- **Depends on:** v0.52.
- **Reuses:**
  - The MapLists run and countdown.
  - The scoreboard entries' kill and death counts.
  - The MATCH hub routes.
- **Risks:** VictoryUi and GameManager's end-of-game flow are timing sensitive. The countdown hold already exists from v0.24, which lowers the risk.
- **Acceptance:**
  - Every action lands on the right screen.
  - A five-map run completes with pause and resume.
- **Regression tests:**
  - Pure ResultsModel tests.
  - The map list run checklist.
- **Deferred:** stats history across sessions (backlog).

### v0.54 Integration and regression

- **Objective:** a stable, documented build of everything above.
- **Scope:**
  - The full regression pass.
  - The regression checklist moves into the repo.
  - README controls table brought up to date.
  - A performance pass on long matches.
  - Fixes only, no features.
- **Depends on:** v0.44 to v0.53.
- **Acceptance:** the full checklist passes with the pad and with mouse and keyboard, and the log is clean.

## Phase II: v0.55 to v0.64

Phase II returns to the frontend and to release readiness. It keeps your themes, shifted by four versions. Each release gets the full per-release plan (objective, scope, risks, acceptance, tests, deferred) when it is next in line. That way the plan uses what the in-game work taught us.

| Release | Theme | Scope | Depends on | Main risk |
| --- | --- | --- | --- | --- |
| v0.55 | Content discovery | Shared search, sort and filters for maps, weapons, mods and lists; metadata; thumbnail fallbacks | v0.45 | Slow scans of large Workshop libraries |
| v0.56 | Army customization | Team and vehicle previews, vehicles across slot types, bulk operations, team files saved and loaded in the editor, vehicle context of the browser | v0.45 | Vehicle slot types the game enforces |
| v0.57 | Mod management | Reloaded Mods screen, content grouping, mod profiles | v0.55 | Mods load at startup, so profiles need a restart |
| v0.58 | Home and Play | Personal dashboard, favorites, recent activity, artwork slots | v0.55 | None beyond design |
| v0.59 | Session management | Resume a map list after quitting, pinned lists, recovery when content is missing | v0.53 | Saving run state mid-match |
| v0.60 | Remaining legacy menus | Campaign, scoreboard leftovers, save game configuration, key bindings, map editor entry | v0.54 | Campaign and key binding screens are deep game code; some may stay reskinned |
| v0.61 | Accessibility | Contrast mode, reduced motion, status shown without relying on color, controller-only workflows audit, TV and handheld check | v0.48 | None |
| v0.62 | Branding and presentation | Wordmark, imagery, startup and content loading screen, optional UI sounds, transitions | v0.58 | Art assets need your choice of source |
| v0.63 | Performance | Lazy loading, thumbnail cache, large library tests, UI profiling | v0.55 | None |
| v0.64 | Beta candidate | Windows, macOS, Bazzite; PlayStation and 8BitDo pads; docs; install and recovery guide; full regression | all | Needs those machines and pads |

## Master backlog

The backlog lives in [../MASTER_BACKLOG.md](../MASTER_BACKLOG.md).

## Project documents in the repo

Once you approve this roadmap, I'll adopt your docs/ hierarchy in a docs-only PR. From then on the repo is the source of truth, and docs like this one are review copies.

| File | Holds | Comes from |
| --- | --- | --- |
| PROJECT\_OVERVIEW.md | What the mod is, how to build and install it | README and the v0.35 overview |
| PRODUCT\_VISION.md | The six product areas and the controller-first goal | Your section 9 |
| MASTER\_BACKLOG.md | Every item above, with ID, status, target and reason | This doc's backlog |
| ARCHITECTURE.md | Kit, HUD kit, shared services, adapters, the IMGUI decision | This doc's Architecture section, plus the consolidation review |
| UI\_DESIGN\_SYSTEM.md | Tokens, type scale, icons, components, wireframe links | Theme.cs and the wireframes |
| CONTROLLER\_UX\_SPEC.md | Button meanings, focus, prompts, text entry | Renamed from controller-spec.md |
| REGRESSION\_TESTS.md | The manual checklist and how to run tests/run.sh | The consolidation roadmap's checklist |
| roadmaps/01 to 05 | Foundation, Consolidation, In-game modernization, Frontend polish, Release readiness | Past roadmaps and this one |
| reviews/INITIAL\_UX\_REVIEW.md | Your review, as you send it | Your 7 Dec modernization review (the 14 images and your message), plus the v0.35 review notes |

**How the backlog stays complete:**

- Every release PR updates the backlog rows it touches. It also adds a row for anything raised during the release.
- A row changes to Rejected or Superseded only with a one-line reason and your OK.
- Each milestone review re-reads the Backlog rows and either targets them or leaves them, saying so.
