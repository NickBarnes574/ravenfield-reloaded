# Master improvement backlog

The backlog holds 107 items: 12 Complete, 51 Partial, 41 Not started, 1 Infeasible, 1 Rejected and 1 Superseded. An item leaves the active list only when it is Complete, Rejected or Superseded, and the reason stays in its row. Items with no release yet say "Backlog" and are reviewed at every milestone. Sources: **Review** = Nick's v0.35 review and its section 7, **Overview** = the open items and debt in the v0.35 overview, **Proposal** = Nick's modernization proposal (docs/reviews), **Plan** = raised while writing this roadmap.

Target versions follow the design-system renumbering of 7 Dec 2026 (see [roadmaps/03a_DESIGN_SYSTEM.md](roadmaps/03a_DESIGN_SYSTEM.md)).

## Deploy, loadout and equipment

| ID | Item | Source | Status | Target | Notes |
| --- | --- | --- | --- | --- | --- |
| D01 | Deploy screen in Reloaded styling | Proposal, Overview | Partial | v0.44 | v0.44 built: header, captions, score strip (untested) |
| D02 | Spawn ownership, contested and front-line status | Proposal | Partial | v0.44 | v0.44 built: chips, red CONTESTED, marker pulse (untested) |
| D03 | Vehicle availability per spawn | Proposal | Partial | v0.44 | v0.44 built: vehicles by type in the selected panel (untested) |
| D04 | Explicit multi-slot (large gear) occupancy | Proposal | Partial | v0.44 | v0.44 built: double-height LARGE GEAR 4 + 5 row (untested) |
| D05 | Deploy and Respawn made distinct | Proposal | Partial | v0.44 | v0.44 built: red RESPAWN with a confirm (untested) |
| D06 | Map zoom and pan | Proposal | Not started | v0.44 | v0.44 built: LT/RT, Q/E, wheel; follows highlight (untested) |
| D07 | Match and map list info on deploy | Proposal | Not started | v0.44 | v0.44 built: subtitle with map list position (untested) |
| D08 | Deploy layout for all aspect ratios | Proposal | Not started | v0.44 | v0.44 built: columns for 16:10, 16:9, 21:9 (untested) |
| D09 | Remember the preferred spawn | Plan | Not started | Backlog |  |
| D10 | Spec Ops deploy briefing: objectives (tracked first, shared tracker), insertion point, squad, mission progress on the deploy screen | Nick 2026-12-08 | Partial | v0.62 | Boards Briefing 1-3 approved 2026-12-08 (revised from Nick's mockup); v0.62.0 built (untested) |
| E01 | Weapon picker lifecycle bugs | Review | Complete | v0.36 | Manually verified in game |
| E02 | Weapon picker onto KitScreen | Overview | Partial | v0.49 | v0.49.0 built: EquipmentBrowser (KitScreen); v0.49.1: team editor WEAPONS page uses the same EquipmentView (untested) |
| E03 | Weapon search | Review | Partial | v0.49 | v0.49.0 built: X / Del, live, name + pack + tags (untested) |
| E04 | Favorite weapons | Review | Complete | v0.23 | Carried into the new browser |
| E05 | Recent weapons | Proposal | Partial | v0.49 | v0.49.0 built: Recent tab, last 10 picks (Game.RecentWeapons) (untested) |
| E06 | Weapon pack filter | Proposal | Complete | v0.23 | Carried into the new browser |
| E07 | Sorting | Proposal | Partial | v0.49 | v0.49.0 built: LT / Q cycles Default, Name, Damage, Fire rate, Magazine, Reload (untested) |
| E08 | Weapon previews (2D images) | Review | Partial | v0.49 | Details pane has the image |
| E09 | 3D weapon previews | Proposal | Not started | Backlog | Possible with the game's preview renderer |
| E10 | Meaningful weapon stats | Proposal | Partial | v0.49 | v0.49.0 built: stat bars vs the list, "not listed" for missing, compare with equipped (untested) |
| E11 | Clear states: equipped, restricted, missing | Proposal | Partial | v0.49 | v0.49.0 built: equipped = Selected state, not-allowed weapons dimmed with reason (View) (untested); missing pack is v0.50 |
| E12 | Bulk operations on team weapons | Proposal | Partial | v0.49 | v0.49.1 built: View menu on the shared browser (on/off/common for what is shown, reset, copy) (untested) |
| E13 | Vehicle assignment in the browser | Proposal | Built (v0.64.0) | v0.64 | Browser layout, X search, slot counts, R3 how common |
| E14 | Saved loadouts | Review, Proposal | Partial | v0.50 | v0.50.0 presets screen, v0.50.1 slot editor (untested in game) |
| E15 | Validate loadouts against team restrictions | Proposal | Partial | v0.50 | v0.50.0 checks team rules and slot fit per slot (untested in game) |
| E16 | Handle missing modded content in loadouts | Proposal | Partial | v0.50 | v0.50.0 names missing items with pack and Workshop ID (untested in game) |
| E17 | Clipboard import and export of loadout presets | Plan | Not started | Backlog |  |
| E18 | Extra slots apply at once, main slots at next deploy: unify? | Overview | Not started | v0.50 | Open question, decided in v0.46 |

These rows come from Nick's 7 Dec feedback on the presets wireframe:

| ID | Item | Source | Status | Target | Notes |
| --- | --- | --- | --- | --- | --- |
| E19 | Global presets with optional army association; All, Compatible and This army filters | Nick, 7 Dec | Partial | v0.50 | No permanent army ID; key is team file, then team name, then config and side; v0.50.0; key = team file, then custom team name, then side (untested in game) |
| E20 | Optional default loadout per army | Nick, 7 Dec | Partial | v0.50 | v0.50.0 applies at the first deploy screen when fully available (untested in game) |
| E21 | Remember the last used loadout per army or config and team | Nick, 7 Dec | Partial | v0.50 | v0.50.0 per army; focused when the screen opens (untested in game) |
| E22 | Edit, duplicate and change the association of presets | Nick, 7 Dec | Partial | v0.50 | Rename and delete were already planned; v0.50.0 replace with current, rename, duplicate, association; v0.50.1 slot editor (untested in game) |
| E23 | Confirm before applying a preset with unavailable equipment; never change the saved preset | Nick, 7 Dec | Partial | v0.50 | v0.50.0 (untested in game) |
| E24 | Presets survive removed configs and Workshop content | Nick, 7 Dec | Partial | v0.50 | Items saved with pack and Workshop ID; v0.50.0 (untested in game) |

## HUD and tactical

| ID | Item | Source | Status | Target | Notes |
| --- | --- | --- | --- | --- | --- |
| H01 | Infantry HUD: health, ammo, reserve, weapon, fire mode, reload | Proposal | Partial | v0.54 | v0.54.0 on foot; vehicles keep stock until v0.56 |
| H02 | Grenade and binocular slots on the HUD | Review, Proposal | Partial | v0.54 | v0.54.0 chips with glyphs |
| H03 | Objectives, capture and score on the HUD | Proposal | Partial | v0.54 | v0.54.3 bar for Battle/Point Match, capture panel all modes |
| H04 | Squad status and interaction prompts | Proposal | Partial | v0.54 | v0.54.1 squad panel; v0.54.8 game action prompts with pad glyphs |
| H05 | Hit feedback (hitmarker) | Proposal | Partial | v0.54 | v0.54.8 restyled game hitmarker |
| H06 | Kill feed and damage direction redesign | Plan | Not started | Backlog | Stock until after v0.53 |
| H07 | HUD presets Minimal, Standard, Detailed | Proposal | Partial | v0.55 | v0.55.0 presets; Detailed = Standard until more elements exist |
| H08 | Per-element visibility, opacity and scale | Proposal | Partial | v0.55 | v0.55.0 in Settings (opacity/size under Advanced) |
| H09 | Interactive HUD customization preview | Proposal | Partial | v0.55 | v0.55.1 schematic live preview in Settings |
| H10 | UI scale and safe areas for HUD and menus | Proposal | Partial | v0.55 | v0.55.0 HUD scale + safe area; v0.55.1 menu scale (Kit screens) |
| H11 | Keyboard keys for grenade and binoculars in Settings | Overview | Not started | v0.55 | Config file only today |
| H12 | Ground vehicle HUD | Proposal | Partial | v0.56 | v0.56.0 built (untested): vehicle panel, mounted weapon, chips |
| H13 | Aircraft HUD: heading, speed, altitude, throttle | Proposal | Partial | v0.56 | v0.56.0 built (untested): speed, altitude, climb/heading, gear, airbrake, auto-hover; throttle not stored by the game (input only) |
| H14 | Boat HUD | Proposal | Partial | v0.56 | v0.56.0 built (untested): ground layout + speed |
| H15 | Generic HUD fallback for modded vehicles | Proposal | Partial | v0.56 | v0.56.0 built (untested): VEHICLE panel + mounted weapon |
| H16 | Throttle readout for modded vehicles | Proposal | Infeasible | None | The game has no common source for it |
| H17 | Plane attitude ladder | Plan | Not started | Backlog |  |
| T01 | Radial wheels as one family with Reloaded styling | Proposal | Partial | v0.57 | v0.57.0 built (untested): token ring segments, Accent highlight, green check on current, glyph prompts |
| T02 | Markers and objective markers with shared icons | Proposal | Partial | v0.57 | v0.57.0 built (untested): one diamond + chevron family shared with Spec Ops; final icon art still placeholder |
| T03 | Contextual orders | Proposal | Partial | v0.57 | v0.57.0 built (untested): Capture/Defend flag, Board vehicle, Go here, with aim preview; Recruit dimmed without a target |
| T04 | Tactical (strategy) map | Proposal, Overview | Partial | v0.58 | v0.58.0 built (untested): Kit screen around the game minimap, list/map contexts, cursor snapping, edge pan, cursor zoom, order wheel |
| T05 | Squad management | Proposal | Partial | v0.58 | v0.58.0 built (untested): SQUAD list (weapon, health, state), current order + distance, rules of engagement, squad vehicle; Y follow, X hold fire; one shared order record (SquadOrders) |
| T06 | One map component for deploy and tactical | Proposal | Partial | v0.44, v0.58 | v0.58.0 borrows the same game minimap and zoom steps (SpawnModel.ZoomStep) as deploy; not one shared class yet |
| T07 | Several squads at once | Plan | Not started | Backlog |  |
| T08 | Spec Ops mission panel (Hidden/Minimal/Expanded/Dynamic), tracking, notifications, immersion presets | Nick 2026-12-08 | Partial | v0.55.5 | v0.55.5 built (untested): placeholder diamonds until the icon art; sounds not yet |
| T09 | Spec Ops objective world markers and off-screen arrows | Nick 2026-12-08 | Partial | v0.55.8, v0.57 | Tracked marker verified in game (v0.55.9); v0.57.0 built (untested): untracked grey diamonds, Hud.MissionMarkers Off/Tracked/All |
| T10 | Spec Ops objectives on the tactical map, synced list, A tracks | Nick 2026-12-08 | Partial | v0.58 | v0.58.0 built (untested): OBJECTIVES tab first, same tracker as HUD and pause page |
| T11 | Spec Ops objectives reachable with a pad | Nick 2026-12-08 | Partial | v0.54, v0.55.5 | v0.54.1 shows them while the map is open; v0.55.5 hold View (untested) |

## Match lifecycle and frontend

| ID | Item | Source | Status | Target | Notes |
| --- | --- | --- | --- | --- | --- |
| L01 | Match loading screen with map, mode and real progress | Review, Proposal | Partial | v0.59 | v0.59.0 built: Reloaded curtain from Start match to the deploy screen, game progress/status, map picture, teams, map list, controller tip (untested) |
| L02 | Death and respawn screen | Review, Proposal | Partial | v0.59 | v0.59.0 built: death card (killer, weapon, distance, vehicle, kill cam picture, redeploy countdown) replaces the kill camera canvas and countdown text (untested) |
| L03 | Victory and defeat results | Review, Proposal | Partial | v0.60 | Map list countdown overlay since v0.24; v0.60.0 built: After Action Report for single matches (outcome, score or Spec Ops objectives, kills/deaths/streak/vehicles/time), opens ~6 s after the result (untested) |
| L04 | Scoreboard and stats | Proposal, Overview | Partial | v0.60 | v0.62.5 built: After Action Report PERSONAL and SQUAD tabs from GameResultsTracker and scoreboard entries (board AAR 8) (untested) |
| L05 | Map list transitions: next, pause countdown, end session, progress | Proposal | Partial | v0.60 | Skip and end exist since v0.24; v0.62.3 built: map lists in the After Action Report (Next map default + countdown, pause by focus or X, retry keeps the position, list strip, End map list confirm, end-of-list summary in memory; boards AAR 5-7) (untested). v0.62.6 built: per-list rules (countdown, after a victory / defeat: next / retry with attempts / wait, end of list) in MAP LIST SETTINGS (boards Rules 1-3) (untested) |
| L06 | Single match end actions | Proposal | Partial | v0.60 | v0.60.0 built: Play again / Retry / Retry mission (game's RestartLevel, same settings) and End game, one transition per match (untested); Change map and Edit settings: v0.62.4 built (map grid over the report, same GameModeParameters via the restart path; Edit returns to MATCH with the map) (untested) |
| L07 | Startup and content loading screen | Proposal, Nick 8 Dec | Partial | v0.61 | Splash since v0.21; v0.61.0 built: dark Reloaded startup screen over the game's content loading (real bytes/files, loader status, problems list with Continue, version line), boards Startup 1-5 (untested). Next: details panel (View/Tab + setting), random splash from Images/Splash/, content reload from the Mods page; later the match curtain onto the shared component |
| L08 | Stats history across sessions | Plan | Not started | Backlog |  |
| F01 | Shared search, sort, filters, metadata, thumbnail fallbacks | Proposal | Built (maps) | v0.63 | v0.63.1 maps; v0.63.2 presets, mutators, team skins |
| F02 | Team and vehicle previews | Proposal | Built (v0.64.3) | v0.64.3 | IDENTITY team preview + summary; vehicle previews in v0.64.0 details |
| F03 | Vehicles across slot types | Overview | Built (v0.64.1) | v0.64.1 | LT/RT ALL VEHICLES, MADE FOR tag, plain-words note |
| F04 | Team files saved and loaded in the editor | Overview | Built (v0.64.2) | v0.64.2 | TEAM FILES screen, partial loads, save/rename/delete |
| F05 | Mods screen, content organization, profiles | Proposal, Overview | Partial (v0.65.0, v0.65.3) | v0.65 | MODS section + reload bar built; what's inside, profiles next |
| F06 | Home dashboard, favorites, artwork, recent activity | Proposal | Partial | v0.65 | Quick Play card exists |
| F07 | Map list resume and pinned lists | Overview, Proposal | Not started | v0.66 |  |
| F08 | Campaign screens | Proposal, Overview | Partial | v0.67 | Reskinned |
| F09 | Key bindings screen | Proposal, Overview | Partial | v0.67 | Reskinned |
| F10 | Save game configuration in Reloaded UI | Overview | Not started | v0.67 | Uses the game's page |
| F11 | Map editor entry | Proposal | Partial | v0.67 | Route from Content exists |
| F12 | Teams and mutators without the classic Instant Action screen | Overview | Partial | v0.67 | ARMIES tab covers most |
| F13 | Readable text on the game's Options screen | Overview | Partial | v0.67 | Only reached for resolution and key bindings now |
| F14 | Reduced motion | Proposal | Partial | v0.68 | Menu animations can be turned off |
| F15 | Controller-only workflow audit | Proposal | Partial | v0.68 | Controller spec since v0.39 |
| F16 | Contrast mode and color-independent status | Proposal | Not started | v0.68 |  |
| F17 | UI sounds and transitions | Proposal | Partial | v0.69 | Screen fade-in since v0.34 |
| F18 | Lazy loading, thumbnail cache, large libraries | Proposal | Partial | v0.70 | Map thumbnails load lazily |

## Release readiness, presentation and architecture

| ID | Item | Source | Status | Target | Notes |
| --- | --- | --- | --- | --- | --- |
| R01 | Windows and macOS validation | Overview | Not started | v0.71 | Packaged, untested |
| R02 | PlayStation and 8BitDo pads, PS glyphs, profile switching | Overview | Not started | v0.71 |  |
| R03 | Bazzite desktop setup | Overview | Not started | v0.71 |  |
| R04 | README controls table | Overview | Not started | v0.61 |  |
| R05 | Install and recovery instructions | Proposal | Partial | v0.66 | v0.66.0 ABOUT page, problem report, SDL missing bar; reset and safe mode next |
| R06 | Keyboard prompt in the deploy button (empty glyph gap with keyboard and mouse) | Nick, v0.44.3 screenshot | Built | v0.46 | Enter keycap + Enter deploys (untested) |
| R07 | Keyboard and mouse prompt art (keycaps, mouse buttons) to match the Arks pad glyphs; redistributable license | Nick, v0.46 | Not started | Future | Today keycaps are drawn (Thumbnail box + text). Nick has no art yet |
| A01 | Wordmark and imagery | Review, Overview | Not started | v0.69 | Deferred by your choice at v0.30 |
| A02 | Hidden game screens depend on internals | Overview | Partial | Ongoing | Shared input blocking since v0.39 |
| A03 | IMGUI overlays use Theme tokens | Overview, Proposal | Partial | v0.57 | v0.57.0: wheels and markers on tokens (0 color literals); reticles and layout page still have literals |
| A04 | Repo docs: vision, backlog, architecture, design system, regression | Proposal | Partial | Docs PR | controller-spec.md exists |
| A05 | Convert every IMGUI overlay to uGUI | Proposal | Rejected | None | Rejected: reticles and markers stay IMGUI, see Architecture |
| A06 | Unified settings, IMGUI Mod Settings retired | Review | Complete | v0.38 | Manually verified in game |
| A07 | Controller interaction spec | Review | Complete | v0.39 | Manually verified in game |
| A08 | On-screen keyboard | Review | Complete | v0.40 | Manually verified in game |
| A09 | Map lists own their defaults | Review | Complete | v0.41 | Manually verified in game |
| A10 | Pause menu with match info and confirms | Review | Complete | v0.42 | Manually verified in game |
| A11 | Debug aids off by default | Overview | Complete | v0.43 | Manually verified in game |
| A12 | Skin rescans only on change | Overview | Complete | v0.43 | Manually verified in game |
| A13 | Settings registry | Review | Complete | v0.37 | Automated-test verified |
| A14 | Unit tests for pure logic | Review | Complete | v0.36 to v0.43 | 411 checks |
| A15 | Two settings UIs with different categories | Overview | Superseded | v0.38 | Superseded by the unified Settings screen |


## Rules

- Every release PR updates the rows it touches and adds a row for anything raised during the release.
- A row becomes Rejected or Superseded only with a one-line reason and Nick's OK.
- Each milestone review re-reads every Backlog row and either targets it or leaves it, saying so.
- Status words: Complete, Partial, Not started, Infeasible, Rejected, Superseded. Verification labels for releases: Implemented, Built, Manually verified in game, Automated-test verified, Untested.
